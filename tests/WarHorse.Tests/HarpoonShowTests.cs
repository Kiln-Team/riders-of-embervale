// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What one player hears of the harpoon throwers and their chains, and what flies at them there, and when: out of nothing but what the server says of them anyway.</summary>
public sealed class HarpoonShowTests : IHarpoonScreen
{
    private static readonly WorldPosition[] s_pivots = [new(1010, 200, -500), new(990, 200, -500)];
    /// <summary>Where every screen here draws her.</summary>
    private static readonly WorldPosition s_her = new(1000, 212, -480);

    private readonly ChainPicture[] _all = [new((_, _) => s_her), new((_, _) => s_her)];
    private readonly (HarpoonView View, double Since, double ChainSince)?[] _said = new (HarpoonView, double, double)?[2];
    private readonly HarpoonShow _heard;
    private double _clock = 100, _saidAt = double.NegativeInfinity;
    private uint _next = 1;
    private readonly List<(double At, DragonCue Cue, WorldPosition From, double Loud, uint Id)> _played = [];
    private readonly Dictionary<uint, double> _stopped = [];

    /// <summary>These steps don't end on the tenth of a second: what the server says comes one later, and is heard in the one after that.</summary>
    private const double StepsLate = 3 / 60.0 + 1e-6;

    public HarpoonShowTests() => _heard = new(this);

    SoundHandle IHarpoonScreen.Plays(DragonCue cue, WorldPosition from, double loud)
    {
        _played.Add((_clock, cue, from, loud, _next));
        return new(_next++);
    }

    void IHarpoonScreen.Stops(SoundHandle sound, double fades) => _stopped.Add(sound.Value, _clock);

    private readonly List<(double At, string Look, WorldPosition From, Vector3 Way, HarpoonLine Line, double? Lasts, uint Id)> _shown = [];
    private readonly Dictionary<uint, double> _over = [];

    VfxHandle IHarpoonScreen.Shows(string look, WorldPosition at, Vector3 way, in HarpoonLine line, double? lasts)
    {
        _shown.Add((_clock, look, at, way, line, lasts, _next));
        return new(_next++);
    }

    void IHarpoonScreen.Stops(VfxHandle look) => _over.Add(look.Value, _clock);
    /// <summary>The ground is level here, the thrower stands on it.</summary>
    float IHarpoonScreen.Over(WorldPosition at) => (float)(at.Y - 200 + ChainNumbers.PivotHigh);
    (WorldPosition At, Quaternion Turn, Vector3 Goes)? IHarpoonScreen.Her(EntityId dragon) => dragon == new EntityId(73) ? (s_her, Quaternion.Identity, default) : null;

    private List<(double At, string Look, WorldPosition From, Vector3 Way, HarpoonLine Line, double? Lasts, uint Id)> Seen(double began)
    {
        var all = _shown.Select(s => s with { At = s.At - began }).ToList();
        _shown.Clear();
        return all;
    }

    private static Vector3 Between(WorldPosition from, WorldPosition to) => new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));

    /// <summary>The server says it at once.</summary>
    /// <param name="ago">Seconds it has been so already.</param>
    private void Says(int index, ThrowerDoes does, ChainDoes chain, Func<HarpoonView, HarpoonView>? more = null, double ago = 0)
    {
        var view = new HarpoonView((byte)index, new(71), new(72), new(73), s_pivots[index], 0.4f) { Does = does, Chained = chain, Looks = Vector3.UnitZ, Way = Vector3.Normalize(new(0.1f, 0.4f, 1)) };
        var was = _said[index];
        _said[index] = (more is null ? view : more(view), was?.View.Does == does ? was.Value.Since : _clock - ago, was?.View.Chained == chain ? was.Value.ChainSince : _clock - ago);
        Again();
    }

    private void Again()
    {
        for (var i = 0; i < 2; i++)
            if (_said[i] is { } said) _all[i].Hears(said.View with { In = (float)(_clock - said.Since), ChainIn = (float)(_clock - said.ChainSince) }, _clock);
        _saidAt = _clock;
    }

    /// <param name="pull">How hard she pulls at them, by the seconds from here.</param>
    private void For(double seconds, Func<double, float>? pull = null)
    {
        var began = _clock;
        while (_clock < began + seconds)
        {
            _clock += 1 / 60.0;
            if (_clock - _saidAt >= 0.1)
            {
                for (var i = 0; i < 2; i++)
                    if (pull is not null && _said[i] is { } said) _said[i] = said with { View = said.View with { Pull = pull(_clock - began) } };
                Again();
            }
            _heard.Step(_all, _clock);
        }
    }

    /// <summary>What has been heard since the last look, in its order, by the seconds since then.</summary>
    private List<(double At, DragonCue Cue, WorldPosition From, double Loud, uint Id)> Since(double began)
    {
        var all = _played.OrderBy(static p => p.At).Select(p => p with { At = p.At - began }).ToList();
        _played.Clear();
        return all;
    }

    private static readonly DragonCue[] s_shot = [HarpoonShow.Shoots, HarpoonShow.Runs];

    /// <summary>With each jerk it goes up at once and then slowly down (HuntLeash).</summary>
    private static Func<double, float> Jerks(params double[] at) => t => at.Where(a => a <= t).DefaultIfEmpty(double.NaN).Last() is var last && double.IsNaN(last) ? 0.4f : 0.4f + 0.6f * MathF.Exp(-(float)(t - last) * 1.6f);

    /// <summary>What a chain runs along, from the thrower's roller to the place in her: that is where dust and sparks have to be.</summary>
    private static void LiesAlong(int index, WorldPosition from, Vector3 way, HarpoonLine line, bool fromHer)
    {
        var (roller, her) = fromHer ? (new WorldPosition(from.X + way.X * line.Long, from.Y + way.Y * line.Long, from.Z + way.Z * line.Long), from) : (from, new WorldPosition(from.X + way.X * line.Long, from.Y + way.Y * line.Long, from.Z + way.Z * line.Long));
        Assert.InRange(her.DistanceTo(s_her), 0, 0.3);
        Assert.InRange(roller.DistanceTo(s_pivots[index]), HarpoonShow.RollerAt.Length() - 0.01, HarpoonShow.RollerAt.Length() + 0.01);
        // In front of it, on the way to her.
        Assert.True(Vector3.Dot(Vector3.Normalize(Between(s_pivots[index], roller)), Vector3.Normalize(Between(s_pivots[index], s_her))) > 0.99f);
        Assert.Equal(1, way.Length(), 3);
        Assert.Equal(her.Y - 200 + ChainNumbers.PivotHigh, fromHer ? line.High : line.FarHigh, 1.0);
        Assert.Equal(roller.Y - 200 + ChainNumbers.PivotHigh, fromHer ? line.FarHigh : line.High, 1.0);
    }

    [Fact]
    public void WhatFliesAtAChainFliesWhereItIsDrawn()
    {
        Says(0, ThrowerDoes.Loaded, ChainDoes.None, static v => v with { Taken = true, Own = true });
        For(1);
        Assert.Empty(Seen(0));

        // At the click, out of the rail and off the drum, and for as long as the bolt will fly: to her.
        var began = _clock;
        var looks = Vector3.Normalize(Between(s_pivots[0], s_her) - Vector3.UnitY * 0.6f);
        _all[0].Shoots(looks, _clock);
        For(0.15);
        Says(0, ThrowerDoes.Shoots, ChainDoes.Flies, static v => v with { Taken = true, Own = true, Shot = 1 });
        For(0.05);
        var all = Seen(began);
        Assert.Equal([HarpoonShow.Leaves, HarpoonShow.Drum], all.Select(static s => s.Look));
        Assert.All(all, static s => Assert.InRange(s.At, 0, 0.03));
        var far = (float)s_pivots[0].DistanceTo(s_her);
        Assert.InRange(all[0].Line.Long, far - ChainBolt.Leaves - 5, far - ChainBolt.Leaves + 5);
        Assert.Equal((ChainNumbers.BoltFast, ChainNumbers.BoltFalls), (all[0].Line.Goes, all[0].Line.Falls));
        Assert.InRange(all[0].From.DistanceTo(s_pivots[0]), 1.3, 1.4);
        Assert.InRange(all[1].From.Y - s_pivots[0].Y, -0.51, -0.49);
        Assert.Equal(0, all[1].Way.Y);
        Assert.Equal(all[0].Line.Long / ChainNumbers.BoltFast, all[1].Lasts!.Value, 3);
        Assert.False(_over.ContainsKey(all[1].Id));

        // It is home: sparks out of the wound, and a moment later rust and dust off all of the chain.
        began = _clock;
        Says(0, ThrowerDoes.Holds, ChainDoes.Snaps, static v => v with { Shot = 1, Pull = 1 });
        For(0.25);
        Assert.InRange(_over[all[1].Id] - began, 0, StepsLate);
        all = Seen(began);
        Assert.Equal([HarpoonShow.Strikes, HarpoonShow.Snaps], all.Select(static s => s.Look));
        Assert.Equal(0, all[0].From.DistanceTo(s_her), 3);
        Assert.True(Vector3.Dot(all[0].Way, Vector3.Normalize(Between(s_pivots[0], s_her))) > 0.999f);
        LiesAlong(0, all[1].From, all[1].Way, all[1].Line, fromHer: false);

        // As it bursts it tears where the bolt sits.
        Says(0, ThrowerDoes.Holds, ChainDoes.Holds, static v => v with { Shot = 1, Pull = 0.8f, ChainLasts = 12 });
        For(3);
        Assert.Empty(Seen(0));
        began = _clock;
        Says(0, ThrowerDoes.Breaks, ChainDoes.Whips, static v => v with { Shot = 1 });
        For(4);
        var rips = Assert.Single(Seen(began));
        Assert.Equal(HarpoonShow.Rips, rips.Look);
        Assert.InRange(rips.From.DistanceTo(s_her), 0, 0.3);
    }

    [Fact]
    public void AShotThatGoesPastHerLeavesItsTrailAsFarAsItsChainGoes()
    {
        Says(1, ThrowerDoes.Shoots, ChainDoes.Flies, static v => v with { Shot = 1, Way = Vector3.Normalize(new(-1, 0.3f, 0)) });
        For(0.1);
        Assert.Equal(ChainNumbers.BoltFar - ChainBolt.Leaves, Seen(0)[0].Line.Long, 3);
    }

    /// <summary>From the top of her down to the ground on both sides, as she lies there: her root is under the point she turns about.</summary>
    private static void GoesAcross(IReadOnlyList<(WorldPosition From, Vector3 Way, HarpoonLine Line)> all, in HarpoonBonds.Across goes, bool left)
    {
        Assert.Equal(2, all.Count);
        Vector3 mirrors = new(left ? 1 : -1, 1, 1), root = Between(new(0, 0, 0), s_her) - DragonNumbers.Turns;
        foreach (var (one, to) in all.Zip([goes.To, goes.AndTo]))
        {
            Assert.InRange((Between(new(0, 0, 0), one.From) - root - goes.From * mirrors).Length(), 0, 0.01f);
            Assert.InRange((Between(new(0, 0, 0), one.From) + one.Way * one.Line.Long - root - to * mirrors).Length(), 0, 0.01f);
            Assert.Equal((goes.From.Y, 0f), (one.Line.High, one.Line.FarHigh));
        }
    }

    /// <summary>Both at once off both chains as the winches pull; one after the other as she tears free; and in her rage each glows until its own moment, and rains down as it bursts.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BothChainsArePulledTornAndBurntAway(bool left)
    {
        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Holds, static v => v with { ChainLasts = 12 }, 5);
        For(0.5);
        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Pulls, static v => v with { Pull = 1 });
        For(1);
        var all = Seen(0);
        Assert.Equal([HarpoonShow.Snaps, HarpoonShow.Snaps], all.Select(static s => s.Look));
        for (var i = 0; i < 2; i++) LiesAlong(i, all[i].From, all[i].Way, all[i].Line, fromHer: false);

        // Each by itself: along its chain, and over her body, first her neck and then the wing.
        foreach (var i in new[] { 1, 0 })
        {
            Says(i, ThrowerDoes.Holds, ChainDoes.Tears, v => v with { Left = left });
            For(0.25);
            all = Seen(0);
            Assert.All(all, static s => Assert.Equal(HarpoonShow.Rips, s.Look));
            LiesAlong(i, all[0].From, all[0].Way, all[0].Line, fromHer: true);
            GoesAcross([.. all.Skip(1).Select(static s => (s.From, s.Way, s.Line))], i == 1 ? HarpoonBonds.NeckTears : HarpoonBonds.WingTears, left);
        }

        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Binds, static v => v with { ChainLasts = (float)ChainNumbers.GlowsAt });
        For(1);
        Assert.Empty(Seen(0));
        Says(0, ThrowerDoes.Holds, ChainDoes.Glows, static v => v with { ChainLasts = 0.9f, Heat = 0.5f });
        Says(1, ThrowerDoes.Holds, ChainDoes.Glows, static v => v with { ChainLasts = 1.2f, Heat = 0.5f });
        For(0.9);
        var drips = Seen(0);
        Assert.Equal([HarpoonShow.Drips, HarpoonShow.Drips], drips.Select(static s => s.Look));
        Assert.All(drips.Zip([0.9f, 1.2f]), static d => Assert.True(Math.Abs(d.First.Lasts!.Value - d.Second) < 0.06 && Math.Abs(d.First.Line.Goes - d.Second) < 0.06));
        Assert.Empty(_over);
        for (var i = 0; i < 2; i++)
        {
            Says(i, ThrowerDoes.Holds, ChainDoes.Melts, v => v with { Heat = 1, Left = left });
            For(0.3);
            Assert.Equal(drips.Take(i + 1).Select(static d => d.Id), _over.Keys);
            all = Seen(0);
            Assert.All(all, static s => Assert.Equal(HarpoonShow.Bursts, s.Look));
            LiesAlong(i, all[0].From, all[0].Way, all[0].Line, fromHer: true);
            // In her rage the wing goes first.
            GoesAcross([.. all.Skip(1).Select(static s => (s.From, s.Way, s.Line))], i == 0 ? HarpoonBonds.WingBursts : HarpoonBonds.NeckBursts, left);
        }
        Assert.Equal(2, _over.Count);
    }

    [Fact]
    public void EveryLookOfOursIsMadeAndEveryOneThatIsMadeIsShown()
    {
        using var made = JsonDocument.Parse(File.ReadAllText(Path.Combine(HarpoonPosesTests.Root, "blocks", "harpoon.vfx.json")), new() { CommentHandling = JsonCommentHandling.Skip });
        Assert.Equal(made.RootElement.GetProperty("vfx").EnumerateObject().Select(static v => v.Name).Order(StringComparer.Ordinal), HarpoonShow.Looks.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void OneChainFromItsCoverToItsEnd()
    {
        var began = _clock;
        Says(0, ThrowerDoes.Wakes, ChainDoes.None);
        For(1.6);
        Says(0, ThrowerDoes.Stands, ChainDoes.None);
        For(1);
        Says(0, ThrowerDoes.Winds, ChainDoes.None, static v => v with { Taken = true, Own = true });
        For(1.2);
        Says(0, ThrowerDoes.Loaded, ChainDoes.None, static v => v with { Taken = true, Own = true });
        For(1);
        var all = Since(began);
        Assert.Equal([HarpoonShow.Wakes, HarpoonShow.Winds], all.Select(static p => p.Cue));
        Assert.All(all, static p => Assert.Equal((s_pivots[0], 1), (p.From, p.Loud)));
        Assert.InRange(all[1].At - 2.6, 0, 0.05);

        // The shooter hears it at the click, long before the server has a word of it; and only once.
        began = _clock;
        _all[0].Shoots(Vector3.UnitZ, _clock);
        For(0.15);
        Says(0, ThrowerDoes.Shoots, ChainDoes.Flies, static v => v with { Taken = true, Own = true, Shot = 1 });
        For(0.25);
        Says(0, ThrowerDoes.Holds, ChainDoes.Snaps, static v => v with { Shot = 1, Pull = 1 });
        For(0.25, Jerks(0));
        Says(0, ThrowerDoes.Holds, ChainDoes.Holds, static v => v with { Shot = 1, Pull = 0.8f, ChainLasts = 12 });
        For(9, Jerks(-0.25, 2.8, 5.4, 8.7));
        all = Since(began);
        Assert.Equal([.. s_shot, HarpoonShow.Hits, HarpoonShow.Tight, HarpoonShow.Strains, HarpoonShow.Strains, HarpoonShow.Strains], all.Select(static p => p.Cue));
        Assert.InRange(all[0].At, 0, 0.03);
        // The chain runs until the bolt is home, and no longer.
        Assert.InRange(_stopped[all[1].Id] - began - 0.4, 0, StepsLate);
        Assert.InRange(all[2].At - 0.4, 0, StepsLate);
        Assert.InRange(all[2].From.DistanceTo(s_her), 0, 0.1);
        Assert.InRange(all[3].At - all[2].At, 0.15, 0.25);
        Assert.InRange(all[3].From.DistanceTo(s_pivots[0]), 3.4, 4);
        foreach (var (heard, jerk) in all.Skip(4).Zip([2.8, 5.4, 8.7])) Assert.InRange(heard.At - 0.65 - jerk, 0, 0.15 + StepsLate);
        // One groan at a time in one chain: the next one takes the place of the last.
        Assert.InRange(_stopped[all[4].Id] - began - all[5].At, -0.001, 0.001);

        // It bursts at the post, and its end comes over the ground.
        began = _clock;
        Says(0, ThrowerDoes.Breaks, ChainDoes.Whips, static v => v with { Shot = 1 });
        For(4);
        var burst = Since(began);
        Assert.Equal([HarpoonShow.Breaks, HarpoonShow.Whips], burst.Select(static p => p.Cue));
        Assert.InRange(burst[1].At + HarpoonShow.WhipStrikes - ChainNumbers.WhipSign - ChainNumbers.WhipGoes, 0, StepsLate);
        Assert.InRange(_stopped[all[6].Id] - began, 0, StepsLate);
    }

    [Fact]
    public void AMissFallsAndIsWoundUpAgainByWhoeverStandsThere()
    {
        Says(1, ThrowerDoes.Loaded, ChainDoes.None, static v => v with { Taken = true, Shot = 4 });
        For(1);
        var began = _clock;
        Says(1, ThrowerDoes.Shoots, ChainDoes.Flies, static v => v with { Taken = true, Shot = 5 });
        For(0.5);
        Says(1, ThrowerDoes.Shoots, ChainDoes.Falls, static v => v with { Taken = true, Shot = 5, Ended = new(3, 20, 38), Under = -2 });
        For(0.2);
        Says(1, ThrowerDoes.Rewinds, ChainDoes.Falls, static v => v with { Taken = true, Shot = 5, Ended = new(3, 20, 38), Under = -2 });
        For(2);
        var all = Since(began);
        // They wind it already while the chain still falls.
        Assert.Equal([.. s_shot, HarpoonShow.Winds, HarpoonShow.Falls], all.Select(static p => p.Cue));
        Assert.InRange(all[2].At - 0.7 - HarpoonPlay.WoundIn, 0, StepsLate);
        Assert.InRange(all[3].At - 0.5, HarpoonShow.FallsAfter, HarpoonPlay.FallsFor);
        // Half way along it, on the ground.
        Assert.Equal((s_pivots[1].X + 1.5, s_pivots[1].Y - 2, s_pivots[1].Z + 19), (all[3].From.X, all[3].From.Y, all[3].From.Z));

        // The next one with another number is another shot.
        began = _clock;
        Says(1, ThrowerDoes.Shoots, ChainDoes.Flies, static v => v with { Taken = true, Shot = 6 });
        For(0.2);
        Assert.Equal(s_shot, Since(began).Select(static p => p.Cue));
    }

    [Fact]
    public void TwoTearHerDownGroanInTurnsAndTearOneAfterTheOther()
    {
        Says(0, ThrowerDoes.Holds, ChainDoes.Holds, static v => v with { ChainLasts = 12, Pull = 0.4f }, 5);
        Says(1, ThrowerDoes.Shoots, ChainDoes.Flies, static v => v with { Shot = 1 });
        For(0.3);
        var began = _clock;
        _played.Clear();
        // The second one goes tight at once with the first: that one has been tight for long, and nobody jerks at it.
        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Taut, static v => v with { Pull = 1, ChainLasts = 0.6f });
        For(0.6);
        var all = Since(began);
        Assert.Equal([HarpoonShow.Hits, HarpoonShow.Tight], all.Select(static p => p.Cue));
        Assert.InRange(all[1].From.DistanceTo(s_pivots[1]), 3.4, 4);

        began = _clock;
        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Pulls, static v => v with { Pull = 1 });
        For(3);
        all = Since(began);
        Assert.Equal([(HarpoonShow.Pulls, s_pivots[0], 1), (HarpoonShow.Pulls, s_pivots[1], HarpoonShow.Softer)], all.Select(static p => (p.Cue, p.From, p.Loud)));
        Assert.InRange(all[1].At - all[0].At, 0.3, 0.37);

        began = _clock;
        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Binds);
        For(7, static t => MathF.Max(0, 1 - 4 * (float)Math.Abs(t % 3 - 1)));
        all = Since(began);
        Assert.Equal([s_pivots[0], s_pivots[1], s_pivots[0]], all.Select(static p => p.From));
        Assert.All(all, static p => Assert.Equal(HarpoonShow.Strains, p.Cue));

        began = _clock;
        Says(1, ThrowerDoes.Holds, ChainDoes.Tears);
        For(0.25);
        Says(0, ThrowerDoes.Holds, ChainDoes.Tears);
        For(3);
        all = Since(began);
        Assert.Equal([(HarpoonShow.Tears, 1), (HarpoonShow.TearsToo, HarpoonShow.Softer)], all.Select(static p => (p.Cue, p.Loud)));
        Assert.InRange(all[1].At - all[0].At, 0.22, 0.3);
        Assert.All(all, static p => Assert.InRange(p.From.DistanceTo(s_her), 0, 0.2));
    }

    /// <summary>Her rage has music of its own. Only the two bursts are heard over it, the second one with her roar.</summary>
    [Fact]
    public void InHerRageNothingIsHeardButTheTwoBursts()
    {
        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Binds, ago: 5);
        For(1);
        _played.Clear();
        var began = _clock;
        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Binds, static v => v with { ChainLasts = (float)ChainNumbers.GlowsAt });
        For(3, static t => MathF.Max(0.4f, 1 - 4 * (float)Math.Abs(t - 1)));
        for (var i = 0; i < 2; i++) Says(i, ThrowerDoes.Holds, ChainDoes.Glows, static v => v with { Heat = 0.5f, Pull = 0.7f });
        For(3, static t => 0.5f + (float)t / 6);
        Assert.Empty(Since(began));
        began = _clock;
        Says(1, ThrowerDoes.Holds, ChainDoes.Melts, static v => v with { Heat = 1 });
        For(0.3);
        Says(0, ThrowerDoes.Holds, ChainDoes.Melts, static v => v with { Heat = 1 });
        For(3);
        var all = Since(began);
        Assert.Equal([(HarpoonShow.Tears, HarpoonShow.Softer), (HarpoonShow.TearsToo, 1)], all.Select(static p => (p.Cue, p.Loud)));
        Assert.InRange(all[1].At - all[0].At, 0.27, 0.34);
    }

    [Fact]
    public void WhoeverComesLaterHearsNothingOfWhatHasBeen()
    {
        Says(0, ThrowerDoes.Breaks, ChainDoes.Whips, ago: 1.4);
        Says(1, ThrowerDoes.Rewinds, ChainDoes.Falls, static v => v with { Taken = true, Shot = 9 }, 3);
        For(3);
        Assert.Empty(_played);
        // Nor one that flies already.
        Says(1, ThrowerDoes.Shoots, ChainDoes.Flies, static v => v with { Shot = 10 }, 0.6);
        For(0.2);
        Assert.Empty(_played);
    }

    /// <summary>However it ends, nothing goes on: the server is silent, the throwers are gone, the world is left.</summary>
    [Fact]
    public void NothingGoesOnOnceTheyAreGone()
    {
        for (var how = 0; how < 3; how++)
        {
            Says(0, ThrowerDoes.Shoots, ChainDoes.Flies, static v => v with { Shot = 1 });
            For(0.1);
            var runs = _played.Last(static p => p.Cue == HarpoonShow.Runs).Id;
            Assert.DoesNotContain(runs, _stopped.Keys);
            Assert.True(_heard.Any);
            Goes(how);
            Assert.False(_heard.Any);
            Assert.Contains(runs, _stopped.Keys);
            // Nor is a fall heard that was still to come.
            Says(0, ThrowerDoes.Holds, ChainDoes.Drops);
            For(0.2);
            _played.Clear();
            Goes(how);
            For(1);
            Assert.Empty(_played);
        }

        void Goes(int how)
        {
            var view = _said[0]!.Value.View;
            _said[0] = null;
            if (how == 0) _all[0].Hears(view with { Over = true }, _clock);
            else _all[0].Forgets();
            if (how == 2) _heard.End();
            else if (_heard.Any) _heard.Step(_all, _clock += 1 / 60.0);
        }
    }
}
