// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a dragon who flies low drives off the ground and the water: when, where, and how much of it (<see cref="OwnWash"/>).</summary>
public sealed class OwnWashTests
{
    private const double Step = 1 / 30.0;

    /// <summary>A flight straight along Z over a land of the test's own, thirty steps a second, as the server flies it.</summary>
    private sealed class Flight : IOwnWashStage
    {
        internal readonly record struct Play(double At, string Look, WorldPosition Place, double Yaw, Color Tint, double Size, double Count, WashWords Words);

        internal readonly List<Play> Plays = [];
        internal readonly List<(double At, double Ground, double Water)> Heard = [];
        internal readonly OwnMoments Moments = new();
        internal readonly OwnWash Wash;
        internal EffectsAmount Amount = EffectsAmount.Full;
        /// <summary>The land at a place: what it is, and how high.</summary>
        internal Func<double, double, (GroundKind Kind, double? Y)> Land = static (_, _) => (GroundKind.Earth, 100);
        internal double Clock, Bank, Speed = 35, Size = 1;
        internal int Looks;
        internal WorldPosition Feet = new(500, 109, 0);

        internal Flight(bool bares = true) => Wash = new(this, () => Amount, bares);

        public (GroundKind Kind, double? Y) Below(WorldPosition from, double down)
        {
            Looks++;
            var (kind, y) = Land(from.X, from.Z);
            return y is { } ground && from.Y > ground && from.Y - ground <= down ? (kind, ground) : (GroundKind.Earth, null);
        }

        public void Blow(AirEffect effect, WorldPosition at, double yawDegrees, Color tint, double size, double count, in WashWords words) => Plays.Add(new(Clock, effect.Look, at, yawDegrees, tint, size, count, words));
        public void Sounds(double ground, double water) => Heard.Add((Clock, ground, water));
        internal readonly List<(WorldPosition At, double Hard)> Bent = [];
        public void Bends(WorldPosition at, double hard) => Bent.Add((at, hard));

        internal Flight Fly(double seconds, string clip = "ride_glide", bool knows = true)
        {
            var shown = OwnAirClips.Of(clip)!;
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(-Bank * Math.PI / 180));
            for (var at = Step; at <= seconds + 1e-9; at += Step)
            {
                Clock += Step;
                Feet = Feet with { Z = Feet.Z + Speed * Step };
                double? over = knows && Land(Feet.X, Feet.Z).Y is { } y ? Math.Max(0, Feet.Y - y) : null;
                Moments.Step(Step, new(shown, at % shown.Seconds, Speed, 0, Bank, 1, over ?? double.PositiveInfinity));
                Wash.Step(new(Step, Feet, turn, new(0, 0, (float)Speed), over, Size, Moments, Moments.Clear));
            }
            return this;
        }

        internal Play[] Of(AirEffect effect) => [.. Plays.Where(p => p.Look == effect.Look)];
    }

    // ------------------------------------------------------------------------------------------------- when

    [Fact]
    public void HighOrSlowSheGoesByWithoutATrace()
    {
        Assert.Empty(new Flight { Feet = new(0, 130, 0) }.Fly(3).Plays);
        Assert.Empty(new Flight { Speed = 9 }.Fly(3).Plays);
        Assert.Empty(new Flight().Fly(3, knows: false).Plays);
        Assert.NotEmpty(new Flight().Fly(1).Plays);
    }

    /// <summary>Each play has the pieces for the metres until the next one: as far apart as the shader lays them, whatever her speed, and never more messages than eight a second.</summary>
    [Theory]
    [InlineData(20), InlineData(35), InlineData(57), InlineData(73)]
    public void HerWakesHaveNoGapsAndNoCrowd(double speed)
    {
        var flight = new Flight { Speed = speed }.Fly(4);
        var wakes = flight.Of(OwnWash.Wake);
        Assert.Equal(flight.Plays.Count, wakes.Length);
        foreach (var (one, next) in wakes.Zip(wakes.Skip(1)))
        {
            Assert.InRange(next.At - one.At, OwnWash.Often - 1e-6, OwnWash.Seldom + Step + 1e-6);
            // skim.hlsl: EVERY, OFTEN and OVER.
            Assert.InRange(next.Place.Z - one.Place.Z, 0, Math.Max(OwnWash.Every, OwnWash.Often * speed) * 1.25 + speed * Step);
        }
    }

    [Fact]
    public void TheLowerSheFliesTheMoreOfItThereIs()
    {
        double Hard(double over) => new Flight { Feet = new(0, 100 + over, 0) }.Fly(4).Plays is { Count: > 0 } plays ? plays[^1].Words.Hard : 0;
        var hard = new[] { 27.0, 22, 17, 12, 8 }.Select(Hard).ToArray();
        Assert.Equal(0, hard[0]);
        Assert.Equal(hard.Order(), hard);
        Assert.InRange(hard[^1], 0.95, 1.01);
        // A stroke throws up more of it, for a moment.
        var strokes = new Flight().Fly(6, "ride_beat").Of(OwnWash.Wake).Skip(12).Select(p => p.Words.Hard).ToArray();
        Assert.True(strokes.Max() > strokes.Min() + 0.1);
    }

    // ------------------------------------------------------------------------------------------------- where

    [Fact]
    public void ItRisesOnTheGroundBeforeHerWhereHerRiderSeesIt()
    {
        var flight = new Flight().Fly(2);
        Assert.All(flight.Of(OwnWash.Wake), wake =>
        {
            var her = 35 * wake.At;
            Assert.Equal(100, wake.Place.Y, 3);
            Assert.InRange(wake.Place.Z - her, OwnWash.Before, OwnWash.Before + 0.5 * 35);
            Assert.Equal((0.0, 35f, 12f), (wake.Yaw, wake.Words.Speed, wake.Words.Aside));
        });
        // One as big as half of her: half as far to the sides.
        Assert.All(new Flight { Size = 0.5 }.Fly(2).Of(OwnWash.Wake), wake => Assert.Equal((0.5, 6f), (wake.Size, wake.Words.Aside)));
    }

    [Fact]
    public void ItKeepsToTheGroundOnBothSidesAndLeavesOutWallsAndDrops()
    {
        // A slope down to the right, one metre in four.
        var slope = new Flight { Land = static (x, _) => (GroundKind.Earth, 100 - (x - 500) / 4) }.Fly(2).Of(OwnWash.Wake)[^1].Words;
        Assert.Equal((3f, -3f), (slope.Left, slope.Right));
        Assert.True(slope.LeftHard > slope.RightHard && slope.RightHard > 0);
        // A drop to the right of her, and a cliff to the left.
        var edge = new Flight { Land = static (x, _) => (GroundKind.Earth, x > 505 ? 60 : 100) }.Fly(2).Of(OwnWash.Wake)[^1].Words;
        Assert.True(edge is { LeftHard: > 0.9f, RightHard: 0 });
        var cliff = new Flight { Land = static (x, _) => (GroundKind.Earth, x < 495 ? 112 : 100) }.Fly(2).Of(OwnWash.Wake)[^1].Words;
        Assert.True(cliff is { LeftHard: 0, RightHard: > 0.9f });
        // Nobody knows what is before her: none, and not somewhere in the air.
        Assert.Empty(new Flight { Land = static (_, z) => (GroundKind.Earth, z > 8 ? null : 100) }.Fly(0.5).Plays);
    }

    [Fact]
    public void TheWingThatHangsDownThrowsUpMore()
    {
        var right = new Flight { Bank = 35 }.Fly(2).Of(OwnWash.Wake)[^1].Words;
        var left = new Flight { Bank = -35 }.Fly(2).Of(OwnWash.Wake)[^1].Words;
        Assert.True(right.RightHard > 1.2 && right.LeftHard < 0.6);
        Assert.Equal((right.RightHard, right.LeftHard), (left.LeftHard, left.RightHard));
    }

    // ------------------------------------------------------------------------------------------------- over what

    [Fact]
    public void ItHasTheColourOfTheGroundAndLeavesFlyOnlyWhereSomeGrow()
    {
        foreach (var kind in Enum.GetValues<GroundKind>().Where(k => k != GroundKind.Water))
        {
            var wake = new Flight { Land = (_, _) => (kind, 100) }.Fly(1).Of(OwnWash.Wake)[^1];
            Assert.Equal(OwnWash.Tint(kind), wake.Tint);
            Assert.Equal(kind switch { GroundKind.Grass => 1, GroundKind.Earth => 0.35f, _ => 0 }, wake.Words.Grows);
        }
    }

    [Fact]
    public void OverWaterItIsATroughAndOnAShoreSomeOfBoth()
    {
        var lake = new Flight { Land = static (_, _) => (GroundKind.Water, 100) }.Fly(2);
        Assert.Equal([OwnWash.Trough.Look], lake.Plays.Select(p => p.Look).Distinct());
        Assert.All(lake.Plays, p => Assert.Equal((float)OwnWash.WallsAside, p.Words.Aside));
        var shore = new Flight { Land = static (x, _) => (x < 500.5 ? GroundKind.Water : GroundKind.Sand, 100) }.Fly(2);
        Assert.All(shore.Of(OwnWash.Trough), p => Assert.True(p.Words is { LeftHard: > 0, RightHard: 0 }));
        Assert.All(shore.Of(OwnWash.Wake), p => Assert.True(p.Words is { LeftHard: 0, RightHard: > 0 } && p.Tint == AirDust.Tint(GroundKind.Sand)));
        Assert.Equal(shore.Of(OwnWash.Trough).Length, shore.Of(OwnWash.Wake).Length);
    }

    [Theory]
    [InlineData(40, 1), InlineData(-40, -1)]
    public void ATipThatTouchesTheWaterCutsALineThere(double bank, int side)
    {
        static (GroundKind, double?) Lake(double x, double z) => (GroundKind.Water, 100);
        var cuts = new Flight { Land = Lake, Bank = bank, Feet = new(500, 108, 0) }.Fly(2).Of(OwnWash.Cut);
        Assert.NotEmpty(cuts);
        Assert.All(cuts, cut =>
        {
            Assert.Equal(100, cut.Place.Y, 3);
            Assert.InRange((cut.Place.X - 500) * side, 14, 19);
            Assert.InRange(cut.Place.Z, 35 * cut.At - 2, 35 * cut.At + 2);          // at the tip itself, not before her
        });
        // Not as she flies level, nor higher, nor over the ground.
        Assert.Empty(new Flight { Land = Lake, Feet = new(500, 104, 0) }.Fly(2).Of(OwnWash.Cut));
        Assert.Empty(new Flight { Land = Lake, Bank = bank, Feet = new(500, 116, 0) }.Fly(2).Of(OwnWash.Cut));
        Assert.Empty(new Flight { Bank = bank, Feet = new(500, 108, 0) }.Fly(2).Of(OwnWash.Cut));
    }

    // ------------------------------------------------------------------------------------------------- slow strokes

    [Fact]
    public void ASlowStrokeBlowsTheGroundUnderHerBare()
    {
        var clip = OwnAirClips.Of("ride_hover")!;
        var hover = new Flight { Speed = 0 }.Fly(clip.Seconds * 4, "ride_hover");
        var bared = hover.Of(OwnWash.Bared);
        Assert.Equal(hover.Plays.Count, bared.Length);
        Assert.Equal(clip.Pushes.Count * 4, bared.Length);                                              // one for each stroke
        Assert.All(bared, one => Assert.Equal((hover.Feet.X, 100.0, hover.Feet.Z), (one.Place.X, one.Place.Y, one.Place.Z)));
        // The nearer the harder; from 24 metres on it doesn't reach the ground, and a fast one is over it too soon.
        double Hard(double over, double speed) => new Flight { Speed = speed, Feet = new(0, 100 + over, 0) }.Fly(clip.Seconds * 2, "ride_hover").Of(OwnWash.Bared) is [.., var last] ? last.Words.Hard : 0;
        Assert.True(Hard(5, 0) > Hard(11, 0) && Hard(11, 0) > 0 && Hard(5, 0) > Hard(5, 24) && Hard(5, 24) > 0);
        Assert.Equal((0, 0), (Hard(25, 0), Hard(5, 35)));
        // A wild one has a gust for each of them already.
        Assert.Empty(new Flight(false) { Speed = 0 }.Fly(clip.Seconds * 2, "ride_hover").Plays);
        Assert.NotEmpty(new Flight(false).Fly(2).Plays);
        Assert.Equal([OwnWash.Ringed.Look], new Flight { Speed = 0, Land = static (_, _) => (GroundKind.Water, 100) }.Fly(3, "ride_hover").Plays.Select(p => p.Look).Distinct());
    }

    [Fact]
    public void ThoseStrokesBendTheGrassToo()
    {
        var hover = new Flight { Speed = 0 }.Fly(OwnAirClips.Of("ride_hover")!.Seconds * 4, "ride_hover");
        Assert.Equal(hover.Of(OwnWash.Bared).Select(p => p.Place), hover.Bent.Select(b => b.At));
        Assert.All(hover.Bent, b => Assert.InRange(b.Hard, 0.3, 1));
        // Not of a wild one, whose strokes are said already, nor over water, nor by one who flies past, nor if nobody wants any of it.
        Assert.Empty(new Flight(false) { Speed = 0 }.Fly(3, "ride_hover").Bent);
        Assert.Empty(new Flight { Speed = 0, Land = static (_, _) => (GroundKind.Water, 100) }.Fly(3, "ride_hover").Bent);
        Assert.Empty(new Flight().Fly(3).Bent);
        Assert.Empty(new Flight { Speed = 0, Amount = EffectsAmount.Off }.Fly(3, "ride_hover").Bent);
    }

    // ------------------------------------------------------------------------------------------------- what is heard, and what is wanted

    [Fact]
    public void TheGroundRumblesAndTheWaterHissesAndBothFadeWithHer()
    {
        var flight = new Flight { Land = static (_, z) => (z > 200 ? GroundKind.Water : GroundKind.Earth, 100) }.Fly(4);
        Assert.InRange(flight.Heard.Last(h => h.Ground > 0).Ground, 0.9, 1);
        flight.Fly(4);
        Assert.True(flight.Heard[^1] is { Ground: 0, Water: > 0.9 });
        Assert.InRange(flight.Heard.Count, 2, 40);                                                      // it is not said in every step
        flight.Feet = flight.Feet with { Y = 160 };
        flight.Fly(5);
        Assert.Equal((0.0, 0.0), (flight.Heard[^1].Ground, flight.Heard[^1].Water));
        var many = flight.Heard.Count;
        flight.Fly(3);
        flight.Wash.Ends();
        Assert.Equal(many, flight.Heard.Count);                                                         // silence is said once
    }

    [Fact]
    public void WhoWantsLessSeesLessAndHearsItAllTheSame()
    {
        Assert.All(new Flight { Amount = EffectsAmount.Reduced }.Fly(2).Plays, p => Assert.Equal(AirTrail.Reduced, p.Count));
        var off = new Flight { Amount = EffectsAmount.Off }.Fly(3);
        Assert.Empty(off.Plays);
        Assert.True(off.Heard[^1].Ground > 0.9);
        Assert.Empty(new Flight { Amount = EffectsAmount.Off, Speed = 0 }.Fly(3, "ride_hover").Plays);
    }

    /// <summary>Nothing of it is between her rider's eye and what they aim at but a third; what they hear stays.</summary>
    [Fact]
    public void HerFireLeavesAThirdOfIt()
    {
        var flight = new Flight().Fly(3);
        var (before, loud) = (flight.Of(OwnWash.Wake)[^1].Words.Hard, flight.Heard[^1].Ground);
        flight.Fly(3, "burn_glide");
        Assert.InRange(flight.Of(OwnWash.Wake)[^1].Words.Hard / before, 0.3, 0.36);
        Assert.Equal(loud, flight.Heard[^1].Ground);
        Assert.InRange(flight.Fly(3).Of(OwnWash.Wake)[^1].Words.Hard / before, 0.97, 1.01);
        double Bared(string clip) => new Flight { Speed = 0, Feet = new(500, 105, 0) }.Fly(OwnAirClips.Of(clip)!.Seconds * 3, clip).Of(OwnWash.Bared)[^1].Words.Hard;
        Assert.InRange(Bared("burn_hover") / Bared("ride_hover"), 0.3, 0.36);
    }

    [Fact]
    public void DragonsWhoFlySideBySideShareWhatThereIs()
    {
        WorldPosition At(double x) => new(500 + x, 100, 500);
        Assert.Equal(1, OwnWash.SharedBy(At(0), []));
        Assert.Equal(1, OwnWash.SharedBy(At(0), [At(OwnWash.Together + 1), At(-300)]));
        Assert.Equal(1 / 3.0, OwnWash.SharedBy(At(0), [At(20), At(-30), At(300)]), 6);
        // Five of them make no more than one, whoever is in the middle.
        double[] row = [-36, -18, 0, 18, 36];
        Assert.InRange(row.Sum(x => OwnWash.SharedBy(At(x), row.Where(o => o != x).Select(At))), 1, 1.4);
    }

    /// <summary>What her flight says to it: the height over the land or the lake, what her fire leaves; and nothing any more once she is down.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void ItIsToldEachStepOfALowFlightAndNoneOnTheGround(bool lake)
    {
        var game = FakeOwn.Flying();
        if (lake) (game.Lake, game.High) = (30, static (_, _) => FakeOwn.Home.Y + 10);
        game.Pitch = -21;
        game.Hold(1).Run(10);
        double Over() => game.Dragon.At.Y - DragonNumbers.Turns.Y - (lake ? 30 : 0);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.InRange(Over(), 0, 9);
        Assert.InRange(game.Swept[^1].Height!.Value, Over() - 1.5, Over() + 1.5);
        Assert.True(game.Swept[^1].Moments.Low > 0.8);
        Assert.Equal(1, game.Swept[^1].Leaves, 3);
        game.Pitch = 0;
        game.Fires(true).Run(2.5);
        Assert.InRange(game.Swept[^1].Leaves, 0.3, 0.4);
        if (lake) return;
        game.Fires(false).Run(3);
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(40, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        var said = game.Swept.Count;
        game.Hold().Run(3);
        Assert.Equal(said, game.Swept.Count);
    }

    // ------------------------------------------------------------------------------------------------- the effects

    [Fact]
    public void EveryEffectOfItIsInItsFileAndOverBeforeKilnTakesItAway()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon-low.vfx.json")));
        var all = file.RootElement.GetProperty("vfx");
        Assert.Equal(OwnWash.Effects.Select(e => e.Look).Order(), all.EnumerateObject().Select(e => e.Name).Order());
        foreach (var effect in OwnWash.Effects)
            Assert.All(all.GetProperty(effect.Look).GetProperty("particles").EnumerateArray(), part =>
            {
                var lives = part.GetProperty("lifetime");
                Assert.InRange(lives.ValueKind == JsonValueKind.Array ? lives.EnumerateArray().Max(l => l.GetDouble()) : lives.GetDouble(), 0.1, effect.Lasts);
            });
        // What is said to the shader in metres and seconds is the same on both sides.
        var shader = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "shaders", "skim.hlsl"));
        Assert.Contains(FormattableString.Invariant($"EVERY = {OwnWash.Every:0.0}f, OFTEN = {OwnWash.Often:0.00}f"), shader);
    }
}

internal sealed partial class FakeOwn
{
    /// <summary>What her flight said for what lies below her.</summary>
    internal readonly List<OwnOver> Swept = [];
    public void Sweeps(EntityId dragon, in OwnOver now) => Swept.Add(now);
}
