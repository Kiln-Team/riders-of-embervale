// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the legendary armours show once: prints under the hooves, light at a beat of the wings; and what is there only in the air, or only on the ground.</summary>
public sealed partial class ArmorShowTests
{
    private const string Armor = "l1";
    private static readonly ArmorOnce Print = new(Armor, "print", ArmorMoment.Step, null, new(0, 0.02f, 0), Quaternion.Identity, 2) { From = HorseGait.Canter },
        Flare = new(Armor, "flare", ArmorMoment.Beat, Slot.Generic02, default, Quaternion.Identity, 0.5),
        Kicked = new(Armor, "kick", ArmorMoment.Kick, Slot.Pelvis, default, Quaternion.Identity, 0.5);

    /// <summary>A show of its own, on a horse that goes ahead (along z) and up by <paramref name="rise"/> metres a metre.</summary>
    private sealed class Path(ArmorShowTests of, IReadOnlyList<ArmorRow> rows, IReadOnlyList<ArmorOnce> once, double rise = 0) : IShowPlayer
    {
        internal readonly List<(double At, ArmorOnce Row, (WorldPosition At, Quaternion Turn)? Ground, ShowWord Word)> Seen = [];
        internal ShowWord Word;
        internal double Way, High = 50, Speed, Metres;
        internal HorseBearing? Bears = HorseBearing.Ground;
        private ArmorShow? _show;
        internal ArmorShow Show => _show ??= new(this, rows, () => of._amount, once: once);

        internal void Run(double seconds, Action? each = null)
        {
            for (var i = 0; i < Math.Round(seconds / Frame); i++)
            {
                of._now += Frame;
                Way += Speed * Frame;
                High += Speed * Frame * rise;
                Show.Tick(Frame);
                each?.Invoke();
            }
        }

        public EntityTransform? Where(EntityId horse) => new EntityTransform(new(1000, High, Way), Quaternion.Identity, Vector3.One);
        HorseBearing? IShowPlayer.Bears(EntityId horse) => Bears;
        double IShowPlayer.Metres(EntityId horse) => Metres;
        public void Once(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word) => Seen.Add((of._now, row, ground, word));
        public void Post(Action step) => Show.Step(of._now);
        public VfxHandle Begin(EntityId horse, ArmorRow row, ShowWord word)
        {
            Word = word;
            return new(1);
        }
        public bool Plays(VfxHandle effect) => true;
        public void Tell(VfxHandle effect, ShowWord word) => Word = word;
        public void Alive(VfxHandle effect, int count) { }
        public void End(VfxHandle effect) { }
    }

    [Fact]
    public void AHoofLeavesItsPrintWhereItCameDown()
    {
        var on = new Path(this, [], [Print]) { Speed = 10 };
        on.Show.Wears(Horse, Armor, false);
        on.Run(1);
        on.Show.Moves(Horse, ArmorMoment.Step, HorseGait.Trot, new(1000.2, 50.3, on.Way));       // this one begins at the canter
        on.Show.Moves(Second, ArmorMoment.Step, HorseGait.Gallop, new(1000.2, 50.3, on.Way));    // wears nothing
        on.Show.Moves(Horse, ArmorMoment.Step, HorseGait.Gallop, new(1000.2, 50.3, on.Way + 1));
        on.Run(Frame);
        var ground = Assert.Single(on.Seen).Ground!.Value;
        // On the ground the horse goes on, not as high as the hoof was heard.
        Assert.Equal((1000.2, 50.02), (ground.At.X, ground.At.Y), new Close());
        Assert.InRange(ground.At.Z - on.Way, 0.5, 1.01);
        Assert.Equal(new(1, 1, 1), on.Seen[0].Word);
    }

    /// <summary>Up a hill a print lies on the hill: ahead of the horse it is higher, and it is tilted as the way is.</summary>
    [Theory]
    [InlineData(0.3)]
    [InlineData(-0.3)]
    public void OnAHillAPrintLiesOnTheHill(double rise)
    {
        var on = new Path(this, [], [Print], rise) { Speed = 8 };
        on.Show.Wears(Horse, Armor, false);
        on.Run(2);
        var (way, high) = (on.Way, on.High);
        on.Show.Moves(Horse, ArmorMoment.Step, HorseGait.Gallop, new(1000, high, way + 1.2));
        on.Run(Frame);
        var (at, turn) = Assert.Single(on.Seen).Ground!.Value;
        Assert.Equal(high + (at.Z - way) * rise + 0.02, at.Y, 0.05);
        var ahead = Vector3.Transform(Vector3.UnitZ, turn);
        Assert.Equal(rise, ahead.Y / ahead.Z, 0.02);
        Assert.InRange(Vector3.Transform(Vector3.UnitY, turn).Y, 0.9f, 1f);
        // It keeps to that where it stands still.
        on.Speed = 0;
        on.Run(3);
        on.Show.Moves(Horse, ArmorMoment.Step, HorseGait.Gallop, new(1000, on.High, on.Way));
        on.Run(Frame);
        ahead = Vector3.Transform(Vector3.UnitZ, on.Seen[1].Ground!.Value.Turn);
        Assert.Equal(rise, ahead.Y / ahead.Z, 0.02);
    }

    [Fact]
    public void NoPrintIsShownFarOffInTheAirOrOnceThereAreTooMany()
    {
        var on = new Path(this, [], [Print]);
        on.Show.Wears(Horse, Armor, true);
        void Steps(int hooves)
        {
            for (var i = 0; i < hooves; i++) on.Show.Moves(Horse, ArmorMoment.Step, HorseGait.Gallop, new(1000, 50, 0));
            on.Run(Frame);
        }
        on.Metres = ArmorShow.StepsFar + 1;
        Steps(3);
        on.Metres = 0;
        on.Bears = HorseBearing.Air;
        on.Run(Frame);
        Steps(3);
        on.Bears = HorseBearing.Water;
        on.Run(Frame);
        Steps(3);
        Assert.Empty(on.Seen);
        on.Bears = HorseBearing.Ground;
        on.Run(Frame);
        Steps(ArmorShow.Most + 20);
        Assert.Equal(ArmorShow.Most, on.Seen.Count);
        on.Run(Print.Seconds + Frame);                   // those are gone
        Steps(3);
        Assert.Equal(ArmorShow.Most + 3, on.Seen.Count);
    }

    /// <summary>A beat of the wings is heard before they press hardest, and the two layers of its sound are no two beats.</summary>
    [Fact]
    public void ABeatOfTheWingsIsSeenOnceAndAsTheyPressHardest()
    {
        var on = new Path(this, [], [Flare]) { Bears = HorseBearing.Air };
        on.Show.Wears(Horse, Armor, true);
        on.Run(1);
        var from = _now;
        on.Show.Moves(Horse, ArmorMoment.Beat, HorseGait.Airborne, null);
        on.Show.Moves(Horse, ArmorMoment.Beat, HorseGait.Airborne, null);
        on.Run(0.1);
        Assert.Empty(on.Seen);
        on.Run(0.6);
        var seen = Assert.Single(on.Seen);
        Assert.InRange(seen.At - from, ArmorShow.BeatAfter, ArmorShow.BeatAfter + 2.5 * Frame);
        Assert.Null(seen.Ground);
        on.Show.Moves(Horse, ArmorMoment.Beat, HorseGait.Airborne, null);
        on.Run(0.6);
        Assert.Equal(2, on.Seen.Count);
    }

    [Fact]
    public void WhatIsSeenOnceGoesByTheAmountAndNotOnAFallenHorse()
    {
        var on = new Path(this, [], [Kicked, Print]);
        on.Show.Wears(Horse, Armor, false);
        on.Run(Frame);
        void Kick()
        {
            on.Seen.Clear();
            on.Show.Happens(Horse, ArmorMoment.Kick);
            on.Run(0.5);
        }
        Kick();
        Assert.Equal(new(1, 1, 1), Assert.Single(on.Seen).Word);
        _amount = EffectsAmount.Reduced;
        Kick();
        Assert.Equal(new(0.5, 0.5, 1), Assert.Single(on.Seen).Word);
        _amount = EffectsAmount.Off;
        Kick();
        Assert.Empty(on.Seen);
        _amount = EffectsAmount.Full;
        on.Show.Happens(Horse, ArmorMoment.Fell);
        Kick();
        on.Show.Moves(Horse, ArmorMoment.Step, HorseGait.Gallop, new(1000, 50, 0));
        on.Run(1);
        Assert.Empty(on.Seen);
    }

    /// <summary>What runs over the ground stops coming as it takes off, and what trails from the wings is there only in the air, by how fast it flies.</summary>
    [Fact]
    public void SomeOfItIsOnlyInTheAirAndSomeOnlyOnTheGround()
    {
        double Count(bool air, HorseBearing bears, double speed)
        {
            var on = new Path(this, [new(Armor, "wake", Slot.Root, default, Quaternion.Identity) { Speed = (6, 16), Drives = Drives.Count, Air = air }], [], rise: 1) { Bears = bears, Speed = speed };
            on.Show.Wears(Horse, Armor, true);
            on.Run(2);
            return on.Word.Count;
        }
        // It climbs as steeply as it goes ahead: 10 m/s ahead are 14 through the air.
        Assert.Equal(0.81, Count(true, HorseBearing.Air, 10), 0.03);
        Assert.Equal(1, Count(true, HorseBearing.Air, 20), 0.01);            // far faster than any horse runs
        Assert.Equal(0, Count(true, HorseBearing.Ground, 10));
        Assert.Equal(0, Count(false, HorseBearing.Air, 10));
        Assert.InRange(Count(false, HorseBearing.Ground, 10), 0.3, 1);
        // The bottom is two metres below one that swims.
        Assert.Equal(0, Count(false, HorseBearing.Water, 10));
        Assert.Equal(0, Count(true, HorseBearing.Water, 10));
    }

    private sealed class Close : IEqualityComparer<(double, double)>
    {
        public bool Equals((double, double) a, (double, double) b) => Math.Abs(a.Item1 - b.Item1) < 0.001 && Math.Abs(a.Item2 - b.Item2) < 0.001;
        public int GetHashCode((double, double) of) => 0;
    }
}
