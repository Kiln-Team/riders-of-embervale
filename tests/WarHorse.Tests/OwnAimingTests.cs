// SPDX-License-Identifier: MIT
// How a rider aims the fire of their dragon: what is in the middle of their picture burns, and how she flies has nothing to do with where they look.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnAimingTests(ITestOutputHelper output)
{
    /// <summary>Over level land, 200 high, so many metres up; they hold a key or none.</summary>
    private static FakeOwn Flying(double up = 40, float forward = 1, PlayerInputButtons keys = 0)
    {
        var game = FakeOwn.Flying();
        game.Hold(forward, 0, keys).Run(4);
        var under = FakeOwn.Home.Y + game.Dragon.Feet.Y - up;
        game.High = (_, _) => under;
        return game;
    }

    private static float Land(FakeOwn game) => (float)(game.High(0, 0)!.Value - FakeOwn.Home.Y);
    private static OwnBreath Breath(FakeOwn game) => game.Dragon.Breath!.Value;
    private static Vector3 Mouth(FakeOwn game) => FakeOwn.Off(Breath(game).Mouth);

    /// <summary>Where the middle of the picture meets the land, worked out by itself.</summary>
    private static Vector3 Middle(FakeOwn game)
    {
        var her = game.Dragon;
        var pivot = OwnCamera.AimsRound(her.At, her.Attitude, her.Size);
        var look = OwnAiming.Of(game.Yaw, game.Pitch);
        return pivot + look * ((pivot.Y - Land(game)) / -look.Y);
    }

    [Theory]
    [InlineData(0, -35)]
    [InlineData(50, -45)]
    [InlineData(-60, -38)]
    [InlineData(20, -55)]
    public void WhatIsInTheMiddleOfTheirPictureBurns(double yaw, double pitch)
    {
        var game = Flying(32);
        (game.Yaw, game.Pitch) = (game.Yaw + yaw, pitch);
        game.Fires(true).Run(1.5);
        Assert.True(game.Dragon.JetBurns);
        var end = Mouth(game) + Breath(game).Way * Breath(game).Meets!.Value;
        // One step of hers is between what was worked out and where she is now.
        var (off, side) = ((end - Middle(game)).Length(), game.Ride.Aiming!);
        Assert.True(off < 3, $"{off:0.0} m off, {(end - Mouth(game)).Length():0} m away, her neck {side.Side:0.0} to the side, {side.Up:0.0} up, {side.Mark}");
        Assert.InRange((FakeOwn.Off(game.Struck[^1].At) - end).Length(), 0, 0.2);
        Assert.Equal((OwnStruck.Ground, OwnMark.Ground), (game.Struck[^1].What, game.Views[^1].Mark));
    }

    /// <summary>In level flight, fast, and standing in the air: a look down is no way to go.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(-1, 1)]
    public void SheKeepsHerCourseAndHerHeightWhileTheyAim(int forward, int sprints)
    {
        var game = Flying(60, forward, sprints == 1 ? PlayerInputButtons.Sprint : 0);
        var (high, way) = (game.Dragon.At.Y, game.Yaw);
        game.Pitch = -60;
        game.Yaw += 55;
        game.Fires(true).Run(5);
        Assert.InRange(game.Dragon.At.Y - high, -4, 4);
        var flat = game.Dragon.Velocity;
        if (forward > 0) Assert.InRange(Handling.Off(Math.Atan2(flat.X, flat.Z) * 180 / Math.PI, way), -3, 3);
        Assert.InRange(game.Dragon.At.Y - Land(game), 40, 80);
    }

    [Fact]
    public void OutOfADiveSheComesLevelByHerselfAndTheyGoOnAiming()
    {
        var game = Flying(300);
        game.Pitch = -60;
        game.Run(1.6);
        var fell = game.Dragon.Velocity.Y;
        Assert.True(fell < -10);
        game.Fires(true).Run(0.5);
        Assert.True(game.Dragon.JetBurns);
        game.Run(5);
        Assert.InRange(game.Dragon.Velocity.Y, -3, 3);
    }

    /// <summary>Further round than her neck goes she turns after it, gently, and stops when it is enough.</summary>
    [Fact]
    public void BeyondHerNeckSheTurns()
    {
        var game = Flying(25);
        var way = game.Yaw;
        (game.Yaw, game.Pitch) = (way + 130, -35);
        game.Aims(true).Run(0.8);
        Assert.Equal(OwnMark.Hidden, game.Views[^1].Mark);
        game.Run(6);
        var goes = Math.Atan2(game.Dragon.Velocity.X, game.Dragon.Velocity.Z) * 180 / Math.PI;
        Assert.InRange(Handling.Off(goes, way), 45, 85);
        Assert.Equal(OwnMark.Ground, game.Views[^1].Mark);
    }

    /// <summary>The middle of their picture on one place on the ground, as it was so many steps ago: their look takes a moment to the server.</summary>
    private static (double Yaw, double Pitch) LookAt(FakeOwn game, Vector3 place)
    {
        var her = game.Dragon;
        var (side, up) = OwnAiming.Angles(Vector3.Normalize(place - OwnCamera.AimsRound(her.At, her.Attitude, her.Size)));
        return (side, up);
    }

    /// <summary>Whoever plays keeps the mark on somebody while she flies at them: that place goes by under her, faster and faster, and the fire has to stay on it and not trail behind.</summary>
    [Theory]
    [InlineData(28, 0, 0, 1, 1.5)]
    [InlineData(28, 0, 3, 1, 3)]
    [InlineData(28, 0, 5, 1, 4.2)]
    [InlineData(28, 12, 0, 1, 1.5)]
    [InlineData(40, 0, 0, 0, 1.5)]
    // A busy server makes twenty steps a second, or fewer.
    [InlineData(28, 0, 0, 1, 2, 20)]
    [InlineData(28, 0, 0, 0, 2, 20)]
    [InlineData(28, 0, 2, 0, 3, 20)]
    [InlineData(28, 0, 0, 0, 2, 13)]
    public void TheFireStaysOnAPlaceSheFliesOver(double up, float beside, int late, int sprints, double off, int steps = 30)
    {
        var game = Flying(up, 1, sprints == 1 ? PlayerInputButtons.Sprint : 0);
        var place = new Vector3(game.Dragon.At.X + beside, Land(game), game.Dragon.At.Z + 160);
        game.Near.Add((new(50), FakeOwn.World(place), OwnFoeKind.Ordinary));
        // All of it is there when they are near enough to let it go.
        var speed = game.Dragon.Velocity.Length();
        game.Run(9, () => place.Z - game.Dragon.At.Z < 85 + speed * (DragonCharge.Full + 0.1));
        var shot = false;
        Queue<(double, double)> looks = new();
        List<double> offs = [];
        game.Step = 1.0 / steps;
        game.Aims(true);
        // As long as her neck reaches it.
        while (place.Z - game.Dragon.At.Z > up * 0.6)
        {
            if (!shot && place.Z - game.Dragon.At.Z < 85) shot = game.Shoots(keeps: true) is not null;
            looks.Enqueue(LookAt(game, place));
            if (looks.Count > late) (game.Yaw, game.Pitch) = looks.Dequeue();
            game.Run(game.Step);
            if (game.Dragon.Breath is { Burns: true, Meets: { } far } breath && game.Struck.Count > 0) offs.Add(DragonPrey.Flat(Mouth(game) + breath.Way * far - place));
        }
        offs.Sort();
        Assert.True(offs.Count > 4 && offs[offs.Count / 2] < off, $"{up} up, {beside} beside, {late} late: {offs.Count} looks, the middle one {offs[offs.Count / 2]:0.0} m off, the worst {offs[^1]:0.0} m");
        // At 56 m/s that is well under a second of it, at 35 a whole one.
        Assert.InRange(game.Burnt.Sum(b => b.Burn.Share), sprints == 1 ? 0.15 : steps < 20 ? 0.2 : 0.35, 3);
    }

    /// <summary>With nobody there who would hold the mark: a bare place on the ground, and a look that comes a fifth of a second late. Where that is known she burns the place they saw in the middle of their picture.</summary>
    [Fact]
    public void ASlowConnectionDoesntPutTheFireBeyondThePlace()
    {
        var (quick, slow, known) = (Off(0, null), Off(6, null), Off(6, 0.2));
        output.WriteLine($"{quick:0.0} m off, late {slow:0.0}, late and known {known:0.0}");
        Assert.True(slow > quick + 3, $"nothing to mend: {quick:0.0} and {slow:0.0} m");
        Assert.True(known < quick + 0.7, $"{known:0.0} m off, with no delay {quick:0.0}");
        // A delay that is said of a look that isn't late: no further off than the way she flies in that time, and never more than in 0.3 s.
        Assert.InRange(Off(0, 30), 0, Off(0, 0.3) + 0.01);

        static double Off(int late, double? told)
        {
            var game = Flying(40);
            game.Slow = told;
            var place = new Vector3(game.Dragon.At.X, Land(game), game.Dragon.At.Z + 160);
            game.Run(9, () => place.Z - game.Dragon.At.Z < 85 + game.Dragon.Velocity.Length() * (DragonCharge.Full + 0.1));
            var shot = false;
            Queue<(double, double)> looks = new();
            List<double> offs = [];
            game.Aims(true);
            while (place.Z - game.Dragon.At.Z > 24)
            {
                if (!shot && place.Z - game.Dragon.At.Z < 85) shot = game.Shoots(keeps: true) is not null;
                looks.Enqueue(LookAt(game, place));
                if (looks.Count > late) (game.Yaw, game.Pitch) = looks.Dequeue();
                game.Run(game.Step);
                if (game.Dragon.Breath is { Burns: true, Meets: { } far } breath) offs.Add(DragonPrey.Flat(Mouth(game) + breath.Way * far - place));
            }
            offs.Sort();
            Assert.True(offs.Count > 4, $"{offs.Count} looks");
            return offs[offs.Count / 2];
        }
    }

    [Fact]
    public void WhereSheWasAMomentAgo()
    {
        OwnPlaces been = new();
        for (var i = 0; i <= 30; i++) been.Goes(i / 30.0, new(0, 0, i), new(0, 5, i));
        Assert.Equal((new Vector3(0, 0, 30), new Vector3(0, 5, 30)), been.Ago(0));
        Assert.Equal(been.Ago(0), been.Ago(double.NaN));
        Assert.Equal(27, been.Ago(0.1).At.Z, 3);
        // Between two steps, for both.
        Assert.Equal(25.5, been.Ago(0.15).At.Z, 3);
        Assert.Equal(new Vector3(0, 5, been.Ago(0.15).At.Z), been.Ago(0.15).Pivot);
        // Never further back than that, however slow it is.
        Assert.Equal(30 - 30 * OwnNumbers.AimLate, been.Ago(5).At.Z, 3);
        // And no further than she has been.
        OwnPlaces new_ = new();
        new_.Goes(4, new(1, 2, 3), default);
        Assert.Equal(new Vector3(1, 2, 3), new_.Ago(0.2).At);
        // Put somewhere else she hasn't been between the two, nor there before.
        been.Goes(31 / 30.0, new(0, 0, 400), new(0, 5, 400));
        Assert.Equal((new Vector3(0, 0, 400), new Vector3(0, 5, 400)), been.Ago(0.3));
        been.Goes(32 / 30.0, new(0, 0, 402), new(0, 5, 402));
        Assert.Equal(400, been.Ago(0.3).At.Z, 3);
        // But a server that stood still for a second hasn't put her anywhere: she flew on, in a dive too.
        been.Goes(2 + 2 / 30.0, new(0, -(float)OwnNumbers.Fastest, 402), default);
        Assert.Equal(-OwnNumbers.Fastest * 0.8, been.Ago(0.2).At.Y, 3);
    }

    /// <summary>The delay is measured every ten seconds. One that fell into a hitch doesn't count, a slower connection does at the second one, a better one at once.</summary>
    [Fact]
    public void OneBadMeasurementDoesntMoveTheirLook()
    {
        OwnDelay late = new();
        var clock = 0.0;
        Assert.Equal(0, For(15, null, false));
        Assert.Equal(0.06, For(10, 0.06, false), 6);
        Assert.Equal(0.06, For(10, 0.9, false), 6);
        Assert.Equal(0.07, For(12, 0.07, false), 6);
        // For good.
        Assert.Equal(0.07, For(10, 0.2, false), 6);
        Assert.Equal(0.2, For(3, 0.21, false), 6);
        // Better, while they aim: within the second in which it is asked for, but gently.
        Assert.InRange(For(1.1, 0.05, true), 0.2 - 1.1 * OwnNumbers.LateGoes, 0.2 - 0.05 * OwnNumbers.LateGoes);
        Assert.Equal(0.05, For(3, 0.05, true), 6);
        // Never more than that, and never less than nothing.
        Assert.Equal(OwnNumbers.AimLate, For(15, 30, false), 6);
        Assert.Equal(0, For(2, double.NaN, false));
        Assert.Equal(0.1, For(2, 0.1, false), 6);
        // The connection is gone, and what was known of it.
        Assert.Equal(0, For(2, null, false));
        Assert.Equal(0.25, For(2, 0.25, false), 6);

        double For(double seconds, double? told, bool aims)
        {
            for (var i = 0; i < Math.Round(seconds * 30); i++)
            {
                clock += 1 / 30.0;
                if (late.Asks(clock)) late.Told(told);
                late.Step(1 / 30.0, aims);
            }
            return late.Seconds;
        }
    }

    /// <summary>Whoever plays on their own server, and whoever nobody knows the delay of: to the last digit as if there were no such thing. And fire that nobody aims goes by no delay at all.</summary>
    [Fact]
    public void WithoutADelayNothingChanges()
    {
        var (none, own) = (Way(null, true), Way(0, true));
        Assert.True(none.Count > 40);
        Assert.Equal(none, own);
        Assert.NotEqual(none, Way(0.2, true));
        Assert.Equal(Way(null, false), Way(0.2, false));

        static List<Vector3> Way(double? told, bool aims)
        {
            var game = Flying(40);
            game.Slow = told;
            game.Pitch = -30;
            if (aims) game.Aims(true).Run(1);
            List<Vector3> all = [];
            for (var i = 0; i < 90; i++)
            {
                if (i == 10 && aims) game.Shoots(keeps: true);
                game.Yaw += 0.3;
                game.Run(game.Step);
                all.Add(game.Dragon.At);
                if (game.Dragon.Breath is { } breath) all.Add(breath.Way);
            }
            return all;
        }
    }

    /// <summary>A measurement that is suddenly another one while they aim at a bare place: the fire doesn't leap, neither when the number is a hitch nor when the connection has got better.</summary>
    [Theory]
    [InlineData(0.05, 0.3)]
    [InlineData(0.3, 0.05)]
    public void ADelayThatJumpsDoesntThrowTheFire(double before, double after)
    {
        var (still, jumps) = (Most(before, before), Most(before, after));
        output.WriteLine($"degrees in one step: {still:0.00}, and with the jump {jumps:0.00}");
        Assert.True(jumps < still + 0.15, $"{jumps:0.00} degrees in one step, without the jump {still:0.00}");

        static double Most(double before, double after)
        {
            var game = Flying(40);
            game.Slow = before;
            game.Run(2);
            game.Pitch = -35;
            game.Aims(true).Run(1.5);
            game.Shoots(keeps: true);
            game.Run(0.4);
            Assert.True(game.Dragon.JetBurns);
            game.Slow = after;
            var (most, was) = (0.0, Breath(game).Way);
            for (var i = 0; i < 40 && game.Dragon.JetBurns; i++)
            {
                game.Run(game.Step);
                if (game.Dragon.Breath is not { } breath) break;
                most = Math.Max(most, Math.Acos(Math.Clamp(Vector3.Dot(breath.Way, was), -1, 1)) * 180 / Math.PI);
                was = breath.Way;
            }
            return most;
        }
    }

    /// <summary>Standing in the air she gets her fire to whatever lies round her, on every side: what her neck doesn't reach she turns to.</summary>
    [Fact]
    public void StandingInTheAirSheBurnsWhateverTheyLookAt()
    {
        List<string> bad = [];
        foreach (var away in (int[])[13, 16, 25, 45])
            for (var side = -165; side <= 180; side += 30)
            {
                var game = Flying(26, -1, PlayerInputButtons.Sprint);
                game.Run(3);
                var from = game.Dragon.At;
                var place = from + away * OwnAiming.Of(game.Yaw + side, 0);
                place.Y = Land(game);
                game.Near.Add((new(50), FakeOwn.World(place), OwnFoeKind.Ordinary));
                var end = new Vector3(float.MaxValue);
                (game.Yaw, game.Pitch) = LookAt(game, place);
                game.Fires(true).Run(8, () =>
                {
                    // Her breath may be over before the time is.
                    if (game.Dragon.Breath is { Burns: true, Meets: { } far } breath) end = Mouth(game) + breath.Way * far;
                    (game.Yaw, game.Pitch) = LookAt(game, place);
                    return false;
                });
                // Sixteen metres away and twenty-six down is steeper than her neck goes: there they are in the splash, and thirteen metres away they burn beside the jet. And right behind her a good part of the breath is over before she has turned round.
                if (DragonPrey.Flat(end - place) > (away < 15 ? 9 : away < 20 ? 4.5 : 2) || game.Burnt.Sum(b => b.Burn.Share) < (away < 15 ? 0.6 : 0.9)) bad.Add($"{away} m away, {side} to the side: ends {DragonPrey.Flat(end - place):0.0} m off, took {game.Burnt.Sum(b => b.Burn.Share):0.00}, {game.Ride.Aiming!.Mark}, neck {game.Ride.Aiming.Side:0} {game.Ride.Aiming.Up:0}");
            }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>However they throw the mouse about, her neck is a neck: never faster than it can, never further, and it comes to rest without swinging.</summary>
    [Fact]
    public void HerNeckIsQuickButNoGunTurret()
    {
        var game = Flying(50);
        game.Pitch = -40;
        game.Fires(true).Run(1);
        var random = new Random(5);
        var burnt = 0;
        for (var i = 0; i < 60; i++)
        {
            (game.Yaw, game.Pitch) = (game.Yaw + random.NextDouble() * 120 - 60, random.NextDouble() * 100 - 80);
            for (var n = 0; n < 8; n++)
            {
                var before = game.Dragon.Breath;
                game.Run(game.Step);
                if (before is not { Burns: true } last || game.Dragon.Breath is not { Burns: true } now) continue;
                burnt++;
                // Her body turns too, under her neck.
                Assert.InRange(MathF.Acos(Math.Clamp(Vector3.Dot(last.Way, now.Way), -1, 1)) * 180 / MathF.PI / game.Step, 0, OwnNumbers.NeckFastest + 75);
                Assert.InRange(game.Ride.Aiming!.Side, -OwnNumbers.NeckSide - 0.1, OwnNumbers.NeckSide + 0.1);
                Assert.InRange(game.Ride.Aiming.Up, -OwnNumbers.NeckDown - 0.1, 2 * OwnNumbers.NeckUp + 0.1);
            }
        }
        Assert.True(burnt > 200, $"{burnt} steps with fire");
    }

    /// <summary>Her head goes after the mouse in a smooth curve. Thrown over in one picture, or drawn over in a fifth of a second.</summary>
    [Theory]
    [InlineData(40, 0)]
    [InlineData(-60, 0)]
    [InlineData(15, 0)]
    [InlineData(40, 0.2)]
    [InlineData(-55, 0.35)]
    public void HerHeadSwingsRoundAfterTheMouse(double by, double within)
    {
        var game = Flying(50);
        game.Pitch = -30;
        game.Aims(true).Run(2);
        var from = (game.Yaw, Side: game.Ride.Aiming!.Side);
        List<double> way = [0];
        HashSet<OwnMark> marks = [];
        for (var t = 0.0; t < 2.5; t += game.Step)
        {
            game.Yaw = from.Yaw + by * (within > 0 ? Math.Min(1, (t + game.Step) / within) : 1);
            game.Run(game.Step);
            way.Add((game.Ride.Aiming!.Side - from.Side) * Math.Sign(by));
            marks.Add(game.Views[^1].Mark);
        }
        var ends = way[^1];
        double At(double t) => way[(int)Math.Round(t / game.Step)] / ends;
        var fast = way.Zip(way.Skip(1), (a, b) => (b - a) / game.Step).ToList();
        var told = $"{ends:0.0} degrees: {At(0.1):0.00} {At(0.2):0.00} {At(0.4):0.00} {At(0.8):0.00} {At(1.2):0.00} {At(1.6):0.00}, {fast.Max():0} a second, {way.Max() - ends:0.0} past";
        output.WriteLine(told);
        Assert.InRange(ends, Math.Abs(by) * 0.8, Math.Abs(by) * 1.2);
        // Gently off, there soon, and not past it.
        Assert.True(At(0.1) < 0.09 && At(0.2) < 0.25 && At(1.2) > 0.85 && At(1.6) > 0.95, told);
        // So far down a degree of her neck is a little more on the compass, and what goes by under her comes on top.
        Assert.True(way.Max() < ends + 1.5 + 0.03 * ends && fast.Max() <= OwnNumbers.NeckFastest / Math.Cos(game.Pitch * Math.PI / 180) + 15 && fast.Min() > -10, told);
        Assert.All(fast.Zip(fast.Skip(1)), p => Assert.True(Math.Abs(p.Second - p.First) / game.Step < 900, $"{told}: {p}"));
        // And the mark stays what it is while her head is on its way.
        Assert.True(marks.SetEquals([OwnMark.Ground]), string.Join(" ", marks));
    }

    /// <summary>Her nose is high then, and what they want to burn is below her.</summary>
    [Fact]
    public void StandingInTheAirSheReachesWhatIsBelowHer()
    {
        var game = Flying(32, -1, PlayerInputButtons.Sprint);
        Assert.True(game.Dragon.Velocity.Length() < 3);
        game.Pitch = -55;
        game.Fires(true).Run(1.5);
        var end = Mouth(game) + Breath(game).Way * Breath(game).Meets!.Value;
        Assert.InRange((end - Middle(game)).Length(), 0, 2);
        Assert.Equal(OwnMark.Ground, game.Views[^1].Mark);
        // In every pose the limits leave room, and the pose of the clip itself is among them.
        for (var nose = -75; nose <= 45; nose += 5)
        {
            var (least, most) = OwnAiming.Limits(nose);
            Assert.True(most - least >= 30 && least <= -OwnNumbers.NeckDown && least >= -90, $"{nose}: {least} to {most}");
        }
    }

    /// <summary>In a cave the point their view goes round may be in the rock over her.</summary>
    [Fact]
    public void UnderARoofTheirLookBeginsBelowIt()
    {
        var game = Flying(20);
        game.RoofAt = game.Dragon.At.Y + 3;
        game.Pitch = -50;
        game.Fires(true).Run(1.5);
        Assert.Equal(OwnMark.Ground, game.Views[^1].Mark);
        Assert.InRange(Breath(game).Way.Y, -1, -0.4);
    }

    [Fact]
    public void AStillMouseIsAStillJet()
    {
        var game = Flying();
        game.Pitch = -35;
        game.Fires(true).Run(1);
        List<double> sides = [];
        for (var i = 0; i < 60; i++)
        {
            game.Run(game.Step);
            sides.Add(game.Ride.Aiming!.Side);
        }
        Assert.InRange(sides.Max() - sides.Min(), 0, 0.5);
    }

    [Fact]
    public void WhatTheMarkSays()
    {
        var game = Flying();
        game.Fires(true).Run(1);
        Assert.Equal(OwnMark.Far, game.Views[^1].Mark);
        game.Pitch = -40;
        game.Run(1);
        Assert.Equal(OwnMark.Ground, game.Views[^1].Mark);
        // Somebody a little beside the middle: the fire goes to them.
        var middle = Middle(game) + new Vector3(1.2f, 0, 30 * 0.7f);
        game.Near.Add((new(50), FakeOwn.World(middle), OwnFoeKind.Ordinary));
        Assert.Contains(OwnMark.Creature, Marks(game, 1.4));
        Assert.Equal(new EntityId(50), game.Burnt[0].Burn.Entity);
        // A wall before her.
        game.Near.Clear();
        game.Pitch = -10;
        game.Run(4, () => !game.Dragon.JetBurns).Run(4, () => game.Dragon.JetBurns);
        game.WallAt = game.Dragon.At.Z + 75;
        Assert.Contains(OwnMark.Wall, Marks(game, 0.8));
        Assert.Equal(OwnStruck.Wall, game.Struck[^1].What);
        // Nobody aims any more.
        game.WallAt = null;
        game.Fires(false).Run(6);
        Assert.Equal(OwnMark.None, game.Views[^1].Mark);

        static HashSet<OwnMark> Marks(FakeOwn game, double seconds)
        {
            var from = game.Views.Count;
            game.Run(seconds);
            return [.. game.Views.Skip(from).Select(v => v.Mark)];
        }
    }

    /// <summary>The view goes over with the key and not with the flame, stays through short breaths, and comes back once.</summary>
    [Fact]
    public void TheViewGoesOverAndBack()
    {
        var game = Flying();
        var began = game.Clock;
        game.Aims(true).Run(0.1);
        Assert.Equal((true, 1), (game.AimViews[^1].Aims, game.AimViews.Count));
        Assert.InRange(game.AimViews[^1].At - began, 0, 0.05);
        Assert.True(!game.Dragon.Jet && game.Dragon.Gathered.Count == 1);
        for (var i = 0; i < 4; i++) game.Aims(false).Run(0.2).Aims(true).Run(0.4);
        Assert.Single(game.AimViews);
        Assert.False(game.Dragon.Jet);
        game.Run(1).Burns().Run(0.2);
        Assert.True(game.Dragon.JetBurns);
        game.Run(6);
        Assert.Equal([true, false], game.AimViews.Select(v => v.Aims));
        // And she goes where they look again.
        var way = game.Yaw += 90;
        game.Run(5);
        Assert.InRange(Handling.Off(Math.Atan2(game.Dragon.Velocity.X, game.Dragon.Velocity.Z) * 180 / Math.PI, way), -4, 4);
    }

    [Fact]
    public void OnTheWayDownToTheGroundNobodyAims()
    {
        var game = Flying(25);
        game.Pitch = -40;
        game.Fires(true).Run(1);
        game.Fires(false).Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(20, () => game.Views[^1].Phase == OwnDragonShows.Stands);
        Assert.False(game.AimViews[^1].Aims);
        Assert.Equal(OwnMark.None, game.Views[^1].Mark);
        Assert.False(game.Dragon.Jet);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    public void ASmallerOneAimsAsWell(float size)
    {
        // The point the view goes round and the one it is worked out from are the same.
        var her = Quaternion.Normalize(Quaternion.CreateFromYawPitchRoll(0.6f, 0.2f, 0.3f));
        var view = OwnCamera.Aims.Of(size);
        Vector3 feet = new(10, 50, 20), turns = feet + Vector3.Transform(DragonNumbers.Turns * size, her);
        var camera = feet + Vector3.Transform(view.Round, her) + Vector3.UnitY * view.Up;
        Assert.InRange((camera - OwnCamera.AimsRound(turns, her, size)).Length(), 0, 0.001);
    }
}
