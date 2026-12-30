// SPDX-License-Identifier: MIT
// Riding HUD need warning flags and badges for horses and tamed dragons: quiet above 50%, visible below 50%, pulsing below 20%, off when care or personal setting is off.
using Kiln;
using Xunit;
using static WarHorse.Tests.WildHudTests;

namespace WarHorse.Tests;

public sealed class HorseHudCareTests
{
    private static readonly EntityId Owner = new(1), Horse = new(100);

    private sealed class Host : IHorseHudHost
    {
        public HorseState State = HorseState.None;
        public EntityId MountOwner;
        public CareRules Care { get; set; } = CareRules.Default;
        public IEnumerable<EntityId> Players => [Owner];
        public HorseState StateOf(EntityId player) => player == Owner ? State : HorseState.None;
        public EntityId MountOwnerOf(EntityId player) => player == Owner ? MountOwner : EntityId.None;
        public HorseWind? WindOf(EntityId horse) => null;
        public bool Tires => true;
        public CareRules CareRules => Care;
        public string? ClipOf(EntityId horse) => null;
        public bool Fights(EntityId horse) => false;
        public bool Comes(EntityId horse) => false;
        public bool WaitsOutside(EntityId horse) => false;
        public bool Send(EntityId player, HorseHudMessage message) => true;
    }

    [Fact]
    public void PackNeedsFollowsThresholdsAndRespectsCareRules()
    {
        var rules = CareRules.Default;
        // All >= 50%: completely quiet.
        Assert.Equal((byte)0, HorseHudMessage.PackNeeds(new CareSnapshot(0.50, 0.75, 1.0), rules));
        // Below 50%: warn bits set, no pulse bits.
        var warn = HorseHudMessage.PackNeeds(new CareSnapshot(0.49, 0.30, 0.80), rules);
        Assert.Equal((byte)(HorseHudMessage.WarnFood | HorseHudMessage.WarnWater), warn);
        // Below 20%: both warn and pulse bits set.
        var pulse = HorseHudMessage.PackNeeds(new CareSnapshot(0.19, 0.60, 0.05), rules);
        Assert.Equal((byte)(HorseHudMessage.WarnFood | HorseHudMessage.PulseFood | HorseHudMessage.WarnRest | HorseHudMessage.PulseRest), pulse);
        // Individual need off: never warns for it.
        Assert.Equal((byte)0, HorseHudMessage.PackNeeds(new CareSnapshot(0.10, 0.90, 0.90), rules with { NeedFood = false }));
        // Care off entirely: always 0.
        Assert.Equal((byte)0, HorseHudMessage.PackNeeds(new CareSnapshot(0.0, 0.0, 0.0), CareRules.Off));
    }

    [Fact]
    public void HorseHudServerSendsNeedFlagsOnlyWhileRidingAndRoundTripsWire()
    {
        var host = new Host
        {
            MountOwner = Owner,
            State = new HorseState
            {
                Where = HorseWhereabouts.Ridden,
                Rider = Owner,
                Horse = Horse,
                Health = 400,
                HealthMax = 400,
                Distance = 0,
                Care = new CareSnapshot(0.45, 0.12, 0.80),
            },
        };
        var server = new HorseHudServer(host);
        var riding = server.Of(Owner);
        Assert.Equal((byte)(HorseHudMessage.WarnFood | HorseHudMessage.WarnWater | HorseHudMessage.PulseWater), riding.NeedFlags);

        // Wire round-trip preserves NeedFlags.
        var w = new NetWriter();
        riding.Encode(w);
        var r = new NetReader(w.ToArray());
        Assert.Equal(riding, HorseHudMessage.Decode(ref r));

        // On foot (Near): no riding need flags.
        host.MountOwner = EntityId.None;
        host.State = host.State with { Where = HorseWhereabouts.Out, Rider = EntityId.None, Distance = 5 };
        Assert.Equal((byte)0, server.Of(Owner).NeedFlags);

        // Care off: 0 even while riding.
        host.MountOwner = Owner;
        host.Care = CareRules.Off;
        host.State = host.State with { Where = HorseWhereabouts.Ridden, Rider = Owner, Distance = 0 };
        Assert.Equal((byte)0, server.Of(Owner).NeedFlags);
    }

    [Fact]
    public void OwnDragonHudDrawsNeedBadgesOnlyWhenLowAndEnabledAndPulsesBelow20()
    {
        var painter = new OwnDragonPainter(k => Texts.Get("en", k));
        var clean = OwnDragonPanel.SampleModel(0.7);
        var basePen = new Pen();
        painter.Breath(basePen, clean, showNeeds: true);
        var baseCount = basePen.All.Count;

        // With NeedFlags == 0, nothing extra is drawn.
        var quietPen = new Pen();
        painter.Breath(quietPen, clean, showNeeds: false);
        Assert.Equal(baseCount, quietPen.All.Count);

        // With Food low (warn) and Rest critical (pulse): badges drawn to the right of BreathWidth only when showNeeds is true.
        var flags = (byte)(HorseHudMessage.WarnFood | HorseHudMessage.WarnRest | HorseHudMessage.PulseRest);
        var model = new OwnDragonModel();
        for (var i = 0; i < 20; i++)
            model.Step(new OwnDragonView { Phase = OwnDragonShows.Flies, Stamina = 200, NeedFlags = flags }, 0.05);

        var offPen = new Pen();
        painter.Breath(offPen, model, showNeeds: false);
        Assert.DoesNotContain(offPen.All, d => d.At.X > OwnDragonPainter.BreathWidth);

        var onPen = new Pen();
        painter.Breath(onPen, model, showNeeds: true);
        var badges = onPen.All.Where(d => d.At.X > OwnDragonPainter.BreathWidth).ToList();
        Assert.NotEmpty(badges);

        // Wire round-trip on OwnDragonView preserves NeedFlags.
        var view = new OwnDragonView { Phase = OwnDragonShows.Flies, Stamina = 180, NeedFlags = flags };
        var w = new NetWriter();
        view.Encode(w);
        var r = new NetReader(w.ToArray());
        Assert.Equal(view, OwnDragonView.Decode(ref r));

        // PulseAlpha oscillates strictly below 1 when pulsing and stays 1 when not pulsing.
        Assert.Equal(1.0, HorseHudPainter.PulseAlpha(false, 1.23));
        var minA = Enumerable.Range(0, 60).Select(t => HorseHudPainter.PulseAlpha(true, t * 0.05)).Min();
        var maxA = Enumerable.Range(0, 60).Select(t => HorseHudPainter.PulseAlpha(true, t * 0.05)).Max();
        Assert.InRange(minA, 0.44, 0.50);
        Assert.InRange(maxA, 0.96, 1.01);
    }
}
