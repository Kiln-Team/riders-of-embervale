// SPDX-License-Identifier: MIT
// Down to the ground with her rider: by the key for it from any height, and by flying her there. On the same game as the flights (OwnRideTests.cs).
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnLandingTests(ITestOutputHelper output)
{
    private static readonly EntityId Ann = FakeOwn.Ann;

    /// <summary>Ann on her back in the air, so many metres over even ground, with forward held for a while.</summary>
    private static FakeOwn Up(double high, float forward = 1, PlayerInputButtons keys = 0, double seconds = 5)
    {
        var game = FakeOwn.Flying();
        var ground = game.Dragon.Feet.Y - high;
        game.High = (_, _) => FakeOwn.Home.Y + ground;
        game.Hold(forward, 0, keys).Run(seconds);
        return game;
    }

    private static double Over(FakeOwn game) => game.Dragon.Feet.Y + FakeOwn.Home.Y - game.High(FakeOwn.Home.X + game.Dragon.Feet.X, FakeOwn.Home.Z + game.Dragon.Feet.Z)!.Value;
    private static FakeOwn Sneak(FakeOwn game, float forward = 0)
    {
        game.Hold(forward, 0, PlayerInputButtons.Sneak).Run(0.1);
        return game.Hold(forward);
    }

    /// <summary>The wind of a wild one's storm carries her aside, but how she flies stays their own: with the same keys she goes the same way, as fast, leaned over as far and with as much breath left, only somewhere else.</summary>
    [Fact]
    public void InTheWindSheIsSteeredAsEver()
    {
        List<(Vector3 Goes, Quaternion Attitude, double Speed, double Breath)> Flown(Vector3 wind, out Vector3 at)
        {
            var game = Up(200);
            game.Gale = t => wind * (float)(0.6 + 0.4 * Math.Sin(3 * t));
            List<(Vector3, Quaternion, double, double)> all = [];
            bool Notes()
            {
                all.Add((game.Dragon.Told!.Value.Velocity, game.Dragon.Told.Value.Attitude, game.Ride.Way!.Speed, game.Ride.Wind.Share));
                return false;
            }

            game.Hold(1, 0.7f).Run(4, Notes);
            game.Hold(1, -1, PlayerInputButtons.Sprint).Run(4, Notes);
            game.Hold(0, 0).Run(3, Notes);
            at = game.Dragon.Feet;
            return all;
        }

        var (calm, windy) = (Flown(default, out var there), Flown(new(2.3f, 0, 0), out var aside));
        Assert.Equal(calm, windy);
        output.WriteLine($"carried {(aside - there).X:0.0} m aside in 11 s");
        Assert.InRange((aside - there).X, 8, 20);
    }

    /// <summary>They want down in the middle of a gust. The wind lets go of her a quarter of a second later, over a third of one: she still comes down where she wanted to, and at the first try.</summary>
    [Theory]
    [InlineData(20)]
    [InlineData(60)]
    public void AGustAsSheTurnsToLandDoesNotCarryHerOff(double high)
    {
        (List<string> Tries, Vector3 At) Lands(float wind)
        {
            var game = Up(high);
            var lands = double.PositiveInfinity;
            game.Gale = t => new Vector3(wind, 0, 0) * (1 - (float)Math.Clamp((t - lands - StormShare.Ahead) / StormShare.Takes, 0, 1));
            Sneak(game).Run(40, () =>
            {
                if (!game.Ride.Drifts && double.IsInfinity(lands)) lands = game.Clock;
                return game.Ride.Phase == OwnPhase.Stands;
            });
            Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
            Assert.InRange(Over(game), -0.3, 0.3);
            return (Tries(game), game.Dragon.Feet);
        }

        var (calm, windy) = (Lands(0), Lands(2.3f));
        output.WriteLine($"{high} m: {(windy.At - calm.At).Length():0.0} m beside where she lands without it; {string.Join(" ", windy.Tries)}");
        Assert.Equal(calm.Tries.Count, windy.Tries.Count);
    }

    private static List<string> Tries(FakeOwn game) => [.. game.Trace.Where(l => l.StartsWith("landing ", StringComparison.Ordinal))];

    [Theory]
    [InlineData(60, false)]
    [InlineData(160, false)]
    [InlineData(300, false)]
    [InlineData(300, true)]
    [InlineData(700, true)]
    public void SneakTakesThemDownFromAnyHeight(double high, bool boosts)
    {
        var game = Up(high, 1, boosts ? PlayerInputButtons.Sprint : 0);
        // From up there nobody can tell where the ground is.
        var flat = game.High(0, 0);
        game.High = (_, _) => game.Dragon.At.Y + FakeOwn.Home.Y - flat < 400 ? flat : null;
        game.Dragon.Jolts = 0;
        var (began, steepest, fastest, low) = (game.Clock, 0.0, 0.0, 0.0);
        // Forward is still held: that is no word against it.
        Sneak(game, 1).Run(60, () =>
        {
            if (game.Ride.Way is { } way && game.Ride.Phase == OwnPhase.Flies) (steepest, fastest) = (Math.Min(steepest, way.Path), Math.Max(fastest, way.Speed));
            if (game.Ride.Phase == OwnPhase.Lands && low == 0) low = game.Clock - began;
            return game.Ride.Phase == OwnPhase.Stands;
        });
        output.WriteLine($"{high} m: on her feet after {game.Clock - began:0.0} s, on her way to the place after {low:0.0}; {steepest:0} degrees, {fastest:0} m/s, {game.Dragon.Jolts:0} m/s²; {string.Join(" ", game.Dragon.Clips.TakeLast(12))}");
        foreach (var line in game.Trace.Where(l => l.Contains("land", StringComparison.Ordinal) || l.Contains("stands", StringComparison.Ordinal))) output.WriteLine(line);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange(Over(game), -0.3, 0.3);
        Assert.True(game.Dragon.Lowest + FakeOwn.Home.Y - flat > -0.5);
        Assert.InRange(game.Clock - began, 6, 18 + high / 25);
        if (high >= 300) Assert.InRange(steepest, -52, -35);
        Assert.True(game.Dragon.Jolts < 95, $"{game.Dragon.Jolts}");
        Assert.Empty(game.Lines);
        var tries = Assert.Single(Tries(game));
        Assert.StartsWith($"landing with Sneak from {(high > 400 ? "an unknown height" : "")}", tries, StringComparison.Ordinal);
        Assert.Contains("she comes down at", tries, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("jump")]
    [InlineData("boost")]
    public void JumpOrABoostTakesItBack(string key)
    {
        var game = Sneak(Up(300));
        game.Run(2.5);
        Assert.Equal(OwnLanding.Lands, game.Views[^1].Landing);
        Assert.True(game.Ride.Way!.Path < -30, $"{game.Ride.Way.Path}");
        (key == "jump" ? game.Hold(keys: PlayerInputButtons.Jump) : game.Hold(1, 0, PlayerInputButtons.Sprint)).Run(0.2);
        game.Hold().Run(12);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.InRange(game.Ride.Way.Path, -5, 5);
        Assert.True(Over(game) > 100, $"{Over(game)}");
        Assert.Contains("her rider flies on", Assert.Single(Tries(game)), StringComparison.Ordinal);
        Assert.Empty(game.Lines);
        Assert.Equal(OwnLanding.None, game.Views[^1].Landing);
    }

    private static void Stands(FakeOwn game, string what)
    {
        Assert.True(game.Ride.Phase == OwnPhase.Stands, $"{what}: {game.Ride.Phase}, {string.Join(" / ", game.Trace)}");
        Assert.DoesNotContain(game.Trace, l => l.Contains("flies on", StringComparison.Ordinal));
        Assert.Empty(game.Lines);
    }

    /// <summary>Whoever presses Sneak once more on the way down wants down, however soon after the first time, and however often.</summary>
    [Theory]
    [InlineData(300)]
    [InlineData(23)]
    [InlineData(10)]
    public void SneakOnTheWayDownNeverTakesItBack(double high)
    {
        foreach (var after in new[] { 0.1, 0.4, 0.8, 1.7, 3 })
            foreach (var times in new[] { 1, 6 })
                foreach (var forward in new[] { 0f, 1 })
                {
                    var game = Up(high, forward);
                    for (var i = 0; i < times + 1 && game.Ride.Phase is OwnPhase.Flies or OwnPhase.Lands; i++)
                    {
                        game.Hold(forward, 0, PlayerInputButtons.Sneak).Run(1 / 15.0);
                        if (i < times) game.Hold(forward).Run(after - 1 / 15.0, () => game.Ride.Phase == OwnPhase.Stands);
                    }
                    game.Hold(forward).Run(40, () => game.Ride.Phase == OwnPhase.Stands);
                    Stands(game, $"{high} m, {times} times after {after} s");
                }
    }

    /// <summary>Held for so long and then let go, or held until she stands: she lands, and stands there with them.</summary>
    [Fact]
    public void ASneakThatIsHeldLandsHerToo()
    {
        foreach (var high in new[] { 300.0, 23, 10 })
            foreach (var held in new[] { 0.3, 0.7, 1.7, 3, 60 })
            {
                var game = Up(high);
                game.Hold(1, 0, PlayerInputButtons.Sneak).Run(held, () => game.Ride.Phase == OwnPhase.Stands);
                game.Hold(1).Run(40, () => game.Ride.Phase == OwnPhase.Stands);
                Stands(game, $"{high} m, held for {held} s");
                // And letting go of it on the ground is no press that lets them get off.
                game.Hold().Run(2);
                Stands(game, $"{high} m, held for {held} s, and on the ground");
                Assert.True(game.Ride.Feet!.IsStanding, $"{high} m, {held} s: {game.Ride.Feet.Clip}");
            }
    }

    /// <summary>She has begun by herself because they flew her down, and then they press it: from there on no look up ends it any more either, as in every landing with Sneak. Jump does.</summary>
    [Fact]
    public void SneakAfterSheBeganByHerselfMakesItTheirs()
    {
        foreach (var after in new[] { 0.1, 0.4, 1, 1.7, 3 })
            foreach (var jumps in new[] { false, true })
            {
                var game = Up(45);
                game.Pitch = -28;
                game.Run(20, () => game.Ride.Phase == OwnPhase.Lands);
                game.Run(after);
                Assert.Equal(OwnPhase.Lands, game.Ride.Phase);
                Sneak(game, 1).Run(0.1);
                game.Pitch = 20;
                var goes = game.Ride.Feet!.Part is OwnPart.Nears or OwnPart.Sinks;
                if (jumps) game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.1);
                game.Hold(1).Run(jumps && goes ? 4 : 20, () => game.Ride.Phase == OwnPhase.Stands);
                if (!jumps || !goes) Stands(game, $"after {after} s");
                else
                {
                    Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
                    Assert.Contains(game.Trace, l => l.Contains("flies on (Jump)", StringComparison.Ordinal));
                }
            }
    }

    /// <summary>The keys one flies with all the time are no word against it, before she has a place and on her way there; nor is a boost that they held already.</summary>
    [Theory]
    [InlineData(1, 0, false)]
    [InlineData(-1, 0, false)]
    [InlineData(1, 0, true)]
    public void ForwardBackAndABoostStillHeldDoNot(float forward, float side, bool boosts)
    {
        var sprint = boosts ? PlayerInputButtons.Sprint : 0;
        var game = Up(120, 1, sprint);
        game.Hold(1, 0, PlayerInputButtons.Sneak | sprint).Run(0.1);
        game.Hold(boosts ? 1 : 0, 0, sprint).Run(1);
        game.Hold(forward, side, sprint).Run(30, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Empty(game.Lines);
        Assert.DoesNotContain(game.Trace, l => l.Contains("flies on", StringComparison.Ordinal));
    }

    [Fact]
    public void ABoostHeldFromBeforeCountsOnceItIsPressedAnew()
    {
        var game = Up(300, 1, PlayerInputButtons.Sprint);
        game.Hold(1, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Sprint).Run(0.1);
        game.Hold(1, 0, PlayerInputButtons.Sprint).Run(2);
        Assert.Equal(OwnLanding.Lands, game.Views[^1].Landing);
        game.Hold(1).Run(0.2);
        Assert.Equal(OwnLanding.Lands, game.Views[^1].Landing);
        game.Hold(1, 0, PlayerInputButtons.Sprint).Run(0.2);
        Assert.Equal(OwnLanding.None, game.Views[^1].Landing);
        Assert.Contains("(Shift+W)", Assert.Single(Tries(game)), StringComparison.Ordinal);
    }

    /// <summary>With a side held she turns that way and lands there: from high up, and off her way to a place too.</summary>
    [Theory]
    [InlineData(300)]
    [InlineData(40)]
    public void ASideSteersHerWhileSheGoesDown(double high)
    {
        var game = Up(high);
        Sneak(game).Run(high > 100 ? 2 : 10, () => game.Ride.Phase == OwnPhase.Lands);
        var (from, heading) = (game.Dragon.At, game.Ride.Way!.Heading);
        var turned = 0.0;
        var was = heading;
        game.Hold(0, 1).Run(3, () =>
        {
            if (game.Ride.Phase == OwnPhase.Flies) (turned, was) = (turned + HuntWay.Off((float)was, (float)game.Ride.Way!.Heading), game.Ride.Way.Heading);
            return game.Ride.Phase == OwnPhase.Stands;
        });
        output.WriteLine($"{turned:0} degrees to her right, at {game.Ride.Way!.Speed:0} m/s and {Over(game):0} m");
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Equal(OwnLanding.Lands, game.Views[^1].Landing);
        Assert.True(turned > 25, $"{turned}");
        game.Hold().Run(40, () => game.Ride.Phase == OwnPhase.Stands);
        output.WriteLine($"{game.Dragon.At - from}; {string.Join(" / ", Tries(game))}");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Empty(game.Lines);
    }

    /// <summary>A wood with a clearing every 54 m, just wide enough for her wings. She has to fly on a little until she knows that it stands there.</summary>
    private static void Wood(FakeOwn game, Vector3 from, float ground, float high, float until = 1100)
    {
        for (var x = -300; x <= 300; x += 9)
            for (var z = -60; z <= until; z += 9)
                if (new Vector2(MathF.IEEERemainder(x, 54), MathF.IEEERemainder(z, 54)).Length() > 14)
                    game.Things.Add(new("tree", FakeOwn.World(new(from.X + x - 1, ground, from.Z + z - 1)), FakeOwn.World(new(from.X + x + 1, ground + high, from.Z + z + 1))));
        game.Run(6);
    }

    /// <summary>
    /// How long that takes from forty metres at full speed, until her hind feet are on the ground: 3.75 s of it are her landing itself, and 3 where she comes straight down. A wood with small clearings
    /// has no way in at an angle.
    /// </summary>
    [Theory]
    [InlineData(false, 8.6)]
    [InlineData(true, 10.5)]
    public void FromFortyMetresSheIsDownSoon(bool wood, double within)
    {
        var game = Up(40);
        var (from, ground) = (game.Dragon.At, game.Dragon.Feet.Y - (float)Over(game));
        if (wood) Wood(game, from, ground, 14);
        var (began, comes, down, fastest) = (game.Clock, 0.0, 0.0, 0.0);
        game.Dragon.Jolts = 0;
        Sneak(game, 1).Run(30, () =>
        {
            if (game.Ride.Phase == OwnPhase.Lands && comes == 0) comes = game.Clock - began;
            if (game.Ride.Feet is { Strikes: true } && down == 0) down = game.Clock - began;
            if (game.Ride.Feet is { Part: OwnPart.Sinks } sinks) fastest = Math.Max(fastest, -sinks.Velocity.Y);
            return game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0;
        });
        output.WriteLine($"a place after {comes:0.0} s, her feet down after {down:0.0}, she stands after {game.Clock - began:0.0}; {game.Dragon.Jolts:0} m/s², straight down at up to {fastest:0} m/s; {string.Join(" ", game.Dragon.Clips.TakeLast(6))}; {string.Join(" / ", Tries(game))}");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Contains(game.Dragon.Clips, c => c == "land" || c == "land_beat" && !wood);
        Assert.InRange(down, 4.5, within);
        Assert.True(game.Dragon.Jolts < 95, $"{game.Dragon.Jolts}");
        Assert.True(game.Dragon.Lowest > ground - 0.5);
    }

    /// <summary>Out of Sprint, the key let go: down by hand, with forward still held or reined in. She has to lose her pace first, and that may not take for ever.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-1)]
    public void OutOfSprintSheComesDownByHandAsWell(float forward)
    {
        var game = Up(60, 1, PlayerInputButtons.Sprint, 8);
        Assert.InRange(game.Dragon.Velocity.Length(), OwnNumbers.Boosts - 1.5, OwnNumbers.Boosts + 1);
        var began = game.Clock;
        game.Pitch = forward > 0 ? -27 : -22;
        game.Hold(forward).Run(40, () => game.Ride.Phase == OwnPhase.Stands);
        output.WriteLine($"she stands after {game.Clock - began:0.0} s, {game.Dragon.Jolts:0} m/s²; {string.Join(" / ", Tries(game))}; {string.Join(" ", game.Dragon.Clips.TakeLast(8))}");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange(game.Clock - began, 4, 17);
    }

    /// <summary>
    /// A wood with clearings on this side and a meadow on the other: straight down into the last clearing or at an angle over the trees, whichever is sooner from where she is asked. Neither may be shut
    /// out, and neither takes her longer.
    /// </summary>
    [Fact]
    public void AtTheEdgeOfAWoodSheTakesWhicheverWayIsSooner()
    {
        List<string> ends = [];
        for (var i = 0; i < 6; i++)
        {
            var game = Up(40);
            var (from, ground) = (game.Dragon.At, game.Dragon.Feet.Y - (float)Over(game));
            Wood(game, from, ground, 7, 330);
            if (i > 0) game.Run(0.1 * i);
            var began = game.Clock;
            Sneak(game, 1).Run(30, () => game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0);
            output.WriteLine($"{game.Clock - began:0.0} s, {game.Dragon.At - from}; {string.Join(" / ", Tries(game))}");
            Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
            Assert.InRange(game.Clock - began, 4, 10);
            ends.Add(game.Dragon.Clips.Last(c => c is "land" or "land_beat"));
        }
        Assert.Contains("land_beat", ends);
        Assert.Contains("land", ends);
    }

    // ------------------------------------------------------------------------------------------------------------ deadly Shroud

    /// <summary>All the land lies in Shroud that kills, so deep: she stays over it, goes no farther down, and they read why.</summary>
    [Theory]
    [InlineData(60, 10)]
    [InlineData(300, 10)]
    [InlineData(300, 45)]
    public void IntoDeadlyShroudSheDoesntGo(double high, float deep)
    {
        var game = Up(high);
        var ground = game.Dragon.Feet.Y - (float)Over(game);
        game.Shroud = p => p.Y < ground + deep;
        var (lowest, began) = (double.MaxValue, game.Clock);
        Sneak(game, 1).Run(40, () =>
        {
            lowest = Math.Min(lowest, Over(game) - deep);
            return game.Lines.Count > 0 || game.Ride.Phase != OwnPhase.Flies;
        });
        output.WriteLine($"{game.Clock - began:0.0} s, never nearer to it than {lowest:0} m; {string.Join(" / ", Tries(game))}");
        Assert.Equal("own-dragon/deadly-shroud", Assert.Single(game.Lines));
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        game.Hold(1).Run(10, () =>
        {
            lowest = Math.Min(lowest, Over(game) - deep);
            return false;
        });
        Assert.True(lowest > 3, $"{lowest}");
        Assert.Single(game.Lines);
        Assert.Contains("deadly Shroud", Assert.Single(Tries(game)), StringComparison.Ordinal);
    }

    /// <summary>It ends some way on, or to one side: she lands where they live.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BesideDeadlyShroudSheLandsOutsideIt(bool aside)
    {
        var game = Up(60);
        var from = game.Dragon.At;
        var ground = game.Dragon.Feet.Y - (float)Over(game);
        game.Shroud = p => p.Y < ground + 8 && (aside ? p.X < from.X + 20 : p.Z < from.Z + 170);
        Sneak(game, 1).Run(40, () => game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0);
        output.WriteLine($"{game.Dragon.Feet - from}; {string.Join(" / ", Tries(game))}");
        Assert.Empty(game.Lines);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.False(game.Shroud(game.Dragon.Feet));
    }

    /// <summary>Far off nobody can tell yet what the Shroud is like, and that is no place for her until somebody can. It kills all about but in one direction.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(300)]
    public void WhereNobodyKnowsTheShroudSheDoesntLand(double high)
    {
        var game = Up(high);
        var from = game.Dragon.At;
        var ground = game.Dragon.Feet.Y - (float)Over(game);
        game.Shroud = p => p.Y < ground + 8 && p.Z < from.Z + 500;
        // Loaded no farther than that from her: some of the places ahead of her aren't.
        game.ShroudKnown = p => Flat(p - game.Dragon.At) < 110;
        Sneak(game, 1).Run(60, () => game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0);
        output.WriteLine($"{game.Dragon.Feet - from}; {string.Join(" / ", Tries(game))}");
        Assert.True(game.Ride.Phase != OwnPhase.Stands || !game.Shroud(game.Dragon.Feet), "she stands in it");
        Assert.Equal(game.Ride.Phase == OwnPhase.Stands ? [] : ["own-dragon/deadly-shroud"], game.Lines);
    }

    /// <summary>Nor where nobody ever can: she says so, and they fly on.</summary>
    [Fact]
    public void WhereNobodyEverKnowsItSheDoesntLandEither()
    {
        var game = Up(60);
        game.ShroudKnown = _ => false;
        Sneak(game, 1).Run(40, () => game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0);
        output.WriteLine(string.Join(" / ", Tries(game)));
        Assert.Equal((OwnPhase.Flies, "own-dragon/cant-land"), (game.Ride.Phase, Assert.Single(game.Lines)));
        Assert.Contains("nobody knows the Shroud", Assert.Single(Tries(game)), StringComparison.Ordinal);
    }

    private static float Flat(Vector3 way) => MathF.Sqrt(way.X * way.X + way.Z * way.Z);

    /// <summary>All that a mod may ask in a step is spent now and then: she asks again, and doesn't take it for a no.</summary>
    [Fact]
    public void ASpentStepIsNoAnswerAboutTheShroud()
    {
        var game = Up(60);
        var asked = 0;
        game.ShroudKnown = _ => ++asked % 7 != 1;
        Sneak(game, 1).Run(30, () => game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0);
        output.WriteLine(string.Join(" / ", Tries(game)));
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Empty(game.Lines);
    }

    /// <summary>It rises over the place while she is on her way there: she goes to another one, and nobody dies.</summary>
    [Fact]
    public void ShroudThatComesOverThePlaceSendsHerOn()
    {
        var game = Up(60);
        var ground = game.Dragon.Feet.Y - (float)Over(game);
        Vector3? place = null;
        Sneak(game, 1).Run(40, () =>
        {
            if (place is null && game.Ride.Phase == OwnPhase.Lands)
            {
                place = game.Dragon.At;
                var x = place.Value;
                game.Shroud = p => p.Y < ground + 8 && Flat(p - x) < 170;
            }
            return game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0;
        });
        foreach (var line in game.Trace.Where(l => l.Contains("land", StringComparison.Ordinal) || l.Contains("way down", StringComparison.Ordinal))) output.WriteLine(line);
        Assert.NotNull(place);
        Assert.Contains(game.Trace, l => l.Contains("turns out to kill", StringComparison.Ordinal));
        Assert.True(game.Ride.Phase != OwnPhase.Stands || !game.Shroud(game.Dragon.Feet), "she stands in it");
    }

    /// <summary>The place is good, and the air on the way to it isn't: she breaks off before they are in it.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(300)]
    public void ShroudInTheAirOnTheWayDownTurnsHerBack(double high)
    {
        var game = Up(high);
        var ground = game.Dragon.Feet.Y - (float)Over(game);
        var inside = 0.0;
        Vector3? cloud = null;
        Sneak(game, 1).Run(60, () =>
        {
            // It stands between her and the place, as high as a house, and not on the place.
            if (cloud is null && game.Ride.Phase == OwnPhase.Lands)
            {
                var c = game.Dragon.At + game.Dragon.Velocity * 2.5f;
                cloud = c;
                game.Shroud = p => p.Y < ground + 30 && Flat(p - c) < 16;
            }
            if (cloud is not null && game.Shroud(game.Dragon.At)) inside += 0.05;
            return game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0;
        });
        foreach (var line in game.Trace.Where(l => l.Contains("land", StringComparison.Ordinal) || l.Contains("way down", StringComparison.Ordinal))) output.WriteLine(line);
        output.WriteLine($"{inside:0.0} s in it");
        Assert.NotNull(cloud);
        // It came up right before her, faster than she can turn: she is out of it in a moment.
        Assert.True(inside < 1, $"{inside}");
        Assert.True(game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0, "neither down nor told why not");
    }

    /// <summary>In the mountains: she stands on a slope as far as she can lean with it, and a little beyond. On one of 45 degrees only up on its ridge or down at its foot, where as much rises before her as falls behind her.</summary>
    [Theory]
    [InlineData(5, true, 0)]
    [InlineData(14, true, 0)]
    [InlineData(17, true, 0)]
    [InlineData(27, true, 0)]
    [InlineData(45, false, 0)]
    public void OnASlopeSheLandsAsFarAsSheLeans(double degrees, bool lands, int looks)
    {
        var game = Up(60);
        var (flat, rises) = (game.High(0, 0)!.Value, Math.Tan(degrees * Math.PI / 180));
        // As a roof in ridges of 120 m, or it would rise over her head.
        game.High = (x, _) => flat - 20 + rises * Math.Abs(x % 120 - Math.Sign(x) * 60) - rises * 30;
        Sneak(game, 1).Run(45, () => game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0);
        output.WriteLine($"{game.Ride.Phase}, {Over(game):0.0} m over the ground, {game.Dragon.Jolts:0} m/s²; {string.Join(" / ", Tries(game))}");
        if (!lands)
        {
            var x = game.Dragon.Feet.X;
            Assert.True(game.Ride.Phase != OwnPhase.Stands || Math.Abs(game.High(x + 3, 0)!.Value - game.High(x - 3, 0)!.Value) < 6 * Math.Tan((OwnNumbers.LeansMost + 1) * Math.PI / 180), $"stands on the slope at {x}");
            return;
        }
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange(Over(game), -0.6, 0.6);
        Assert.Contains($"; {looks + 1} looks", Assert.Single(Tries(game)), StringComparison.Ordinal);
    }

    /// <summary>Behind a crest the land falls away: who flies along it isn't taken for landing, who looks down onto it is.</summary>
    [Theory]
    [InlineData(-19, false)]
    [InlineData(-30, false)]
    [InlineData(-38, true)]
    public void AlongALandThatFallsAwayTheyFlyOn(double look, bool lands)
    {
        var game = Up(18);
        var (from, flat, falls) = (game.Dragon.At, game.High(0, 0)!.Value, Math.Tan(14 * Math.PI / 180));
        var goes = Vector3.Normalize(game.Dragon.Velocity with { Y = 0 });
        game.High = (x, z) => flat - falls * Math.Max(0, Vector3.Dot(new((float)(x - FakeOwn.Home.X) - from.X, 0, (float)(z - FakeOwn.Home.Z) - from.Z), goes));
        game.Pitch = look;
        game.Hold(1).Run(5, () => game.Ride.Phase == OwnPhase.Lands);
        output.WriteLine($"{game.Ride.Phase}, {Over(game):0.0} m over the ground; {string.Join(" / ", Tries(game))}");
        Assert.Equal(lands ? OwnPhase.Lands : OwnPhase.Flies, game.Ride.Phase);
    }

    /// <summary>Flown down there by hand: she doesn't land, and they read at once why; not again and again.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void FlownIntoDeadlyShroudTheyHearItAtOnce(float forward)
    {
        var game = Up(45, forward);
        game.Shroud = _ => true;
        game.Pitch = forward > 0 ? -28 : -16;
        var over = double.NaN;
        game.Run(20, () =>
        {
            if (game.Lines.Count > 0) over = Over(game);
            return game.Lines.Count > 0;
        });
        output.WriteLine($"{over:0} m over the ground");
        Assert.Equal("own-dragon/deadly-shroud", Assert.Single(game.Lines));
        Assert.True(over > (forward > 0 ? 4 : 8), $"{over}");
        game.Run(8);
        Assert.Single(game.Lines);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
    }

    /// <summary>Out of a hover she sinks straight down, whatever its height: no way round first.</summary>
    [Theory]
    [InlineData(12, 10)]
    [InlineData(40, 13)]
    [InlineData(120, 18)]
    public void OutOfAHoverSheSinksRightDown(double high, double within)
    {
        var game = Up(high, -1, PlayerInputButtons.Sprint, 7);
        Assert.True(game.Ride.Way!.Stands);
        var (from, over, highest, began) = (game.Dragon.At, Over(game), 0.0, game.Clock);
        game.Dragon.Jolts = 0;
        Sneak(game).Run(40, () =>
        {
            highest = Math.Max(highest, Over(game));
            return game.Ride.Phase == OwnPhase.Stands;
        });
        output.WriteLine($"{over:0} m: {game.Clock - began:0.0} s, {DragonPrey.Flat(game.Dragon.At - from):0} m off, {game.Dragon.Jolts:0} m/s², highest {highest:0}; {string.Join(" ", game.Dragon.Clips.TakeLast(6))}");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(highest < over + 1.5, $"{highest} from {over}");
        Assert.InRange(DragonPrey.Flat(game.Dragon.At - from), 0, 25);
        Assert.True(game.Clock - began < within, $"{game.Clock - began}");
        Assert.True(game.Dragon.Jolts < 95, $"{game.Dragon.Jolts}");
    }

    /// <summary>The look at what stands about never ends: she says so instead of gliding on for ever.</summary>
    [Fact]
    public void WhereNobodySaysWhatStandsThereTheyHearItToo()
    {
        var game = Up(60);
        game.LookTakes = int.MaxValue;
        var began = game.Clock;
        Sneak(game).Run(60, () => game.Lines.Count > 0);
        Assert.Equal("own-dragon/cant-land", Assert.Single(game.Lines));
        Assert.InRange(game.Clock - began, 5, 30);
    }

    [Fact]
    public void SheGoesTheWayTheyLook()
    {
        var game = Up(300);
        game.Yaw = 90;
        Sneak(game).Run(60, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(game.Dragon.At.X > 100, $"{game.Dragon.At}");
    }

    /// <summary>Trees everywhere but on one meadow, some way on.</summary>
    [Theory]
    [InlineData(330, 0, 8)]
    [InlineData(260, 60, 8)]
    [InlineData(330, 0, 121)]
    [InlineData(300, 40, 121)]
    public void WhereThereIsNoRoomSheGoesOnLooking(float ahead, float aside, int takes)
    {
        var game = Up(50);
        // A look at all that stands there takes a busy server two seconds.
        (game.LookTakes, game.Step) = (takes, 1 / 60.0);
        var from = game.Dragon.At;
        Vector3 meadow = new(from.X + aside, game.Dragon.Feet.Y - (float)Over(game), from.Z + ahead);
        for (var x = -420; x <= 420; x += 8)
            for (var z = -300; z <= 900; z += 8)
                if (new Vector3(from.X + x, meadow.Y, from.Z + z) is var tree && Math.Abs(tree.X - meadow.X) > 30 || Math.Abs(from.Z + z - meadow.Z) > 90)
                    game.Things.Add(new("tree", FakeOwn.World(new(from.X + x - 1, meadow.Y, from.Z + z - 1)), FakeOwn.World(new(from.X + x + 1, meadow.Y + 14, from.Z + z + 1))));
        var began = game.Clock;
        Sneak(game).Run(40, () => game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0);
        foreach (var line in Tries(game)) output.WriteLine($"{game.Clock - began:0.0} s, {game.Dragon.Feet - meadow}: {line}");
        Assert.Empty(game.Lines);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange((game.Dragon.Feet - meadow).X, -31, 31);
        // The first row of trees stands up to 8 m behind its edge.
        Assert.InRange((game.Dragon.Feet - meadow).Z, -96, 96);
    }

    /// <summary>What stands down there she sees from up here, and one look at it is enough for all her searches.</summary>
    [Fact]
    public void FromTheAirSheSeesTheTrees()
    {
        var game = Up(100);
        var ground = game.Dragon.Feet.Y - (float)Over(game);
        for (var x = -300; x <= 300; x += 8)
            for (var z = -100; z <= 1000; z += 8)
                game.Things.Add(new("tree", FakeOwn.World(new(game.Dragon.At.X + x - 1, ground, game.Dragon.At.Z + z - 1)), FakeOwn.World(new(game.Dragon.At.X + x + 1, ground + 14, game.Dragon.At.Z + z + 1))));
        Sneak(game).Run(40, () => game.Lines.Count > 0 || game.Ride.Phase != OwnPhase.Flies);
        output.WriteLine($"{game.LooksAround} looks around; {Tries(game).LastOrDefault()}");
        Assert.Equal("own-dragon/cant-land", Assert.Single(game.Lines));
        Assert.InRange(game.LooksAround, 1, 5);
    }

    [Fact]
    public void NoRoomIsSaidOnceAndTheyFlyOn()
    {
        var game = Up(120);
        game.Water = _ => true;
        var from = game.Dragon.At;
        Sneak(game).Run(40, () => game.Lines.Count > 0);
        Assert.Equal("own-dragon/cant-land", Assert.Single(game.Lines));
        output.WriteLine($"{DragonPrey.Flat(game.Dragon.At - from):0} m on; {Tries(game)[0]}");
        Assert.InRange(DragonPrey.Flat(game.Dragon.At - from), 200, 800);
        // Low, and never in the ground.
        Assert.InRange(Over(game), 6, 45);
        game.Hold(1).Run(10);
        Assert.Single(game.Lines);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Contains("no room", Assert.Single(Tries(game)), StringComparison.Ordinal);
    }

    [Fact]
    public void OverHillsSheComesDownAndDoesntFlyIntoThem()
    {
        var game = Up(300);
        // Slopes that are too steep to land on, 60 m up and down.
        game.High = (x, z) => 60 + 30 * Math.Sin(z / 45) + 10 * Math.Sin(x / 30);
        var lowest = double.MaxValue;
        Sneak(game).Run(40, () =>
        {
            if (game.Ride.Phase == OwnPhase.Flies) lowest = Math.Min(lowest, Over(game));
            return game.Lines.Count > 0 || game.Ride.Phase == OwnPhase.Stands;
        });
        output.WriteLine($"{game.Ride.Phase}, never nearer than {lowest:0.0} m; {string.Join(" / ", Tries(game))}");
        Assert.True(lowest > 2, $"{lowest}");
    }

    // ------------------------------------------------------------------------------------------------------ and without the key

    [Theory]
    [InlineData(1, -26)]
    [InlineData(1, -34)]
    [InlineData(0, -18)]
    [InlineData(-1, -25)]
    [InlineData(-1, -10)]
    public void FlownDownOntoEvenGroundSheLands(float forward, double look)
    {
        var game = Up(45, forward);
        game.Pitch = look;
        game.Dragon.Jolts = 0;
        var touched = game.Dragon.Touched;
        game.Run(30, () => game.Ride.Phase == OwnPhase.Stands);
        foreach (var line in game.Trace.TakeLast(3)) output.WriteLine(line);
        output.WriteLine($"{game.Dragon.Jolts:0} m/s², touched {game.Dragon.Touched - touched} times; {string.Join(" ", game.Dragon.Clips.TakeLast(8))}");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange(Over(game), -0.3, 0.3);
        Assert.True(game.Dragon.Jolts < 110, $"{game.Dragon.Jolts}");
        Assert.StartsWith("landing by flying down from", Assert.Single(Tries(game)), StringComparison.Ordinal);
        Assert.Empty(game.Lines);
    }

    /// <summary>Land is hardly ever even. On a rising hillside the ground before her is higher than she is, on a falling one her clip begins with less air under her: both were "no room", and only a meadow as level as a table was one.</summary>
    [Theory]
    [InlineData(5, 1, -26)]
    [InlineData(10, 1, -26)]
    [InlineData(10, 0, -15)]
    [InlineData(10, 0, -22)]
    [InlineData(15, 0, -22)]
    [InlineData(10, -1, -22)]
    [InlineData(-5, 1, -28)]
    [InlineData(-10, 0, -22)]
    [InlineData(-10, 1, -36)]
    [InlineData(-10, -1, -30)]
    public void FlownDownOntoAHillsideSheLands(double degrees, float forward, double look)
    {
        var game = Hillside(degrees);
        game.Pitch = look;
        var from = game.Clock;
        game.Hold(forward).Run(30, () => game.Ride.Phase == OwnPhase.Stands);
        output.WriteLine($"{string.Join("\n", Tries(game))}\n{game.Ride.Phase} {game.Clock - from:0.0} s after they looked down, {Over(game):0.00} m over the ground");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange(Over(game), -0.6, 0.6);
        Assert.StartsWith("landing by flying down from", Assert.Single(Tries(game)), StringComparison.Ordinal);
        Assert.Empty(game.Lines);
    }

    /// <summary>Under a roof of rock what is higher up is the top of the mountain, and no place for one who flies below: only ground at her own height is.</summary>
    [Fact]
    public void ButWhatLiesOverARoofOfRockIsNoPlace()
    {
        var game = Hillside(10);
        game.Hidden = (from, to) => to.Y - from.Y > 15;
        game.Pitch = -28;
        var last = game.Dragon.At.Y;
        game.Hold(1).Run(12, () =>
        {
            if (game.Ride.Phase == OwnPhase.Lands) return true;
            last = game.Dragon.At.Y;
            return false;
        });
        Assert.True(game.Ride.Phase == OwnPhase.Flies || game.Ride.Feet!.Place.Y < last + 15, $"{last} -> {game.Ride.Feet?.Place}");
    }

    /// <summary>Ann in her easy flight 45 m over land that rises before her by so many degrees, or falls.</summary>
    private static FakeOwn Hillside(double degrees)
    {
        var game = FakeOwn.Flying();
        game.Hold(1).Run(5);
        var (at, rises) = (game.Dragon.Feet, Math.Tan(degrees * Math.PI / 180));
        game.High = (_, z) => FakeOwn.Home.Y + at.Y - 45 + (z - FakeOwn.Home.Z - at.Z) * rises;
        return game;
    }

    [Theory]
    [InlineData("fire")]
    [InlineData("boost")]
    [InlineData("steep")]
    [InlineData("level")]
    [InlineData("water")]
    [InlineData("rocks")]
    public void ButNotWhenTheyMeanSomethingElse(string what)
    {
        // From higher up than 45 m she hasn't looked at the land yet when the rocks come to lie there.
        var game = Up(what switch { "steep" => 180, "rocks" => 70, _ => 45 }, 1, what == "boost" ? PlayerInputButtons.Sprint : 0);
        game.Pitch = what switch { "steep" => -80, "level" => Wings.LevelLook, _ => -26 };
        if (what == "fire") game.Fires(true);
        if (what == "water") game.Water = _ => true;
        if (what == "rocks")
            for (var x = -120; x <= 120; x += 5)
                for (var z = -100; z <= 900; z += 5)
                    game.Things.Add(new("rock", FakeOwn.World(new(game.Dragon.At.X + x, (float)(game.High(0, 0)! - FakeOwn.Home.Y), game.Dragon.At.Z + z)), FakeOwn.World(new(game.Dragon.At.X + x + 2, (float)(game.High(0, 0)! - FakeOwn.Home.Y + 2.5), game.Dragon.At.Z + z + 2))));
        var touched = game.Dragon.Touched;
        // Out of a plunge she dive-strikes the ground (never a normal landing); other non-landing cases stay flying.
        game.Run(6, () => game.Ride.Phase != OwnPhase.Flies || what == "steep" && game.Dragon.Touched > touched);
        Assert.Equal(what == "steep" ? OwnPhase.Dives : OwnPhase.Flies, game.Ride.Phase);
        Assert.Empty(game.Lines);
    }

    [Fact]
    public void PulledUpAgainSheFliesOnAndWithAKeyOnTheWayDownToo()
    {
        var game = Up(45);
        game.Pitch = -28;
        game.Run(20, () => game.Ride.Phase == OwnPhase.Lands);
        Assert.Equal(OwnPhase.Lands, game.Ride.Phase);
        Assert.Equal(OwnLanding.Lands, game.Views[^1].Landing);
        game.Pitch = Wings.LevelLook;
        game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold(1).Run(6);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Contains(game.Trace, l => l.Contains("flies on (Jump)", StringComparison.Ordinal));
        Assert.True(Over(game) > 5, $"{Over(game)}");
        Assert.Empty(game.Lines);
    }

    // ------------------------------------------------------------------------------------------ low over the land, forward held

    private static double Rolls(double z, double steep, double long_) => long_ * Math.Tan(steep * Math.PI / 180) / (2 * Math.PI) * Math.Sin(2 * Math.PI * z / long_);

    /// <summary>The best of flying: low over the land for as long as they like, without a boost. A level look, one a little down, and even one that would take her to the ground: she goes along it and doesn't touch it.</summary>
    [Theory]
    [InlineData(5, Wings.LevelLook)]
    [InlineData(12, Wings.LevelLook)]
    [InlineData(24, -12)]
    [InlineData(24, -16)]
    [InlineData(24, -21)]
    [InlineData(60, -21)]
    public void WithForwardHeldTheyFlyLowAsLongAsTheyLike(double high, double look)
    {
        var game = Up(high);
        game.Pitch = look;
        game.Dragon.Jolts = 0;
        var touched = game.Dragon.Touched;
        var (lowest, slowest) = (double.MaxValue, double.MaxValue);
        game.Run(30, () =>
        {
            (lowest, slowest) = (Math.Min(lowest, Over(game)), Math.Min(slowest, game.Dragon.Velocity.Length()));
            return game.Ride.Phase != OwnPhase.Flies;
        });
        output.WriteLine($"{game.Ride.Phase}, lowest {lowest:0.0} m, at the end {Over(game):0.0}; slowest {slowest:0} m/s, {game.Dragon.Jolts:0} m/s²; {string.Join(" / ", Tries(game))}");
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Equal(touched, game.Dragon.Touched);
        Assert.True(lowest > 2, $"{lowest}");
        Assert.InRange(Over(game), 2, look == Wings.LevelLook ? high + 1 : 7);
        Assert.True(slowest > 25, $"{slowest}");
        Assert.True(game.Dragon.Jolts < 95, $"{game.Dragon.Jolts}");
        Assert.Empty(Tries(game));
        Assert.Empty(game.Lines);
    }

    /// <summary>Forward held, five metres up, a level look, and the land rises: she goes up along it as they would fly her, and scrapes along nothing.</summary>
    [Theory]
    [InlineData(5, Wings.LevelLook)]
    [InlineData(12, Wings.LevelLook)]
    [InlineData(20, Wings.LevelLook)]
    [InlineData(12, -18)]
    [InlineData(20, -18)]
    public void OverLandThatRisesSheGoesUpAlongIt(double degrees, double look)
    {
        var game = Up(5);
        var (from, flat, rises) = (game.Dragon.At.Z, game.High(0, 0)!.Value, Math.Tan(degrees * Math.PI / 180));
        // 60 m ahead of her it begins to rise.
        game.High = (_, z) => flat + rises * Math.Max(0, z - FakeOwn.Home.Z - from - 60);
        game.Pitch = look;
        var touched = game.Dragon.Touched;
        var (lowest, highest) = (double.MaxValue, 0.0);
        game.Run(14, () =>
        {
            (lowest, highest) = (Math.Min(lowest, Over(game)), Math.Max(highest, Over(game)));
            return game.Ride.Phase != OwnPhase.Flies;
        });
        output.WriteLine($"{game.Ride.Phase}, {lowest:0.0} to {highest:0.0} m over it, {game.Dragon.Velocity.Length():0} m/s at the end; touched {game.Dragon.Touched - touched} times");
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Equal(touched, game.Dragon.Touched);
        Assert.True(lowest > 1 && highest < 16, $"{lowest} {highest}");
        Assert.Empty(Tries(game));
    }

    /// <summary>Hills one after the other: up and down with them, and never into one.</summary>
    [Theory]
    [InlineData(8, 300)]
    [InlineData(15, 300)]
    [InlineData(12, 160)]
    public void OverHillsTheyGoUpAndDownWithTheLand(double steep, double wide)
    {
        var game = Up(6);
        var (from, flat) = (game.Dragon.At.Z, game.High(0, 0)!.Value);
        game.High = (_, z) => flat + Rolls(Math.Max(0, z - FakeOwn.Home.Z - from), steep, wide);
        game.Pitch = -16;
        var touched = game.Dragon.Touched;
        var (lowest, highest) = (double.MaxValue, 0.0);
        game.Run(30, () =>
        {
            (lowest, highest) = (Math.Min(lowest, Over(game)), Math.Max(highest, Over(game)));
            return game.Ride.Phase != OwnPhase.Flies;
        });
        output.WriteLine($"{game.Ride.Phase}, {lowest:0.0} to {highest:0.0} m over it; touched {game.Dragon.Touched - touched} times, {game.Dragon.Jolts:0} m/s²");
        Assert.Equal((OwnPhase.Flies, touched), (game.Ride.Phase, game.Dragon.Touched));
        Assert.True(lowest > 1, $"{lowest}");
    }

    /// <summary>Over a lake its surface is the land, however deep it is and whatever its bed does: a look down at it with forward held takes her along over it, and not into it.</summary>
    [Theory]
    [InlineData(-21, 2, 0)]
    [InlineData(-21, 12, 0)]
    [InlineData(-32, 12, 0)]
    [InlineData(-21, 50, 0)]
    [InlineData(-21, 12, 20)]
    public void OverALakeTheyFlyAlongTheWater(double look, double deep, double bed)
    {
        var game = FakeOwn.Flying();
        (game.Lake, game.Pitch) = (30, look);
        // Its bed goes up and down by so many degrees, 160 m from one hill to the next, and never out of the water.
        game.High = (_, z) => FakeOwn.Home.Y + 30 - deep + Rolls(z, bed, 160);
        double Air() => game.Dragon.At.Y - DragonNumbers.Turns.Y - 30;
        var touched = game.Dragon.Touched;
        game.Hold(1).Run(8, () => Air() < 6);
        var (least, most) = (double.MaxValue, 0.0);
        game.Run(12, () =>
        {
            (least, most) = (Math.Min(least, Air()), Math.Max(most, Air()));
            return game.Ride.Phase != OwnPhase.Flies;
        });
        output.WriteLine($"{game.Ride.Phase}, {least:0.0} to {most:0.0} m over the water");
        Assert.Equal((OwnPhase.Flies, touched), (game.Ride.Phase, game.Dragon.Touched));
        Assert.True(least > 1 && most < 7, $"{least} to {most}");
    }

    /// <summary>A mountain is still one: she goes up along it no better than with a look up, and who flies at a face of rock meets it.</summary>
    [Fact]
    public void UpAMountainItIsNoLift()
    {
        (double Up, double Speed) Climbs(double look, double steep)
        {
            var game = Up(8);
            var (from, flat, rises) = (game.Dragon.At.Z, game.High(0, 0)!.Value, Math.Tan(steep * Math.PI / 180));
            game.High = (_, z) => flat + rises * Math.Max(0, z - FakeOwn.Home.Z - from - 60);
            game.Pitch = look;
            var at = game.Dragon.Feet.Y;
            game.Run(20);
            return (game.Dragon.Feet.Y - at, game.Dragon.Velocity.Length());
        }
        var (level, looks) = (Climbs(Wings.LevelLook, 50), Climbs(OwnNumbers.Air.LookFor(50), 50));
        output.WriteLine($"level {level.Up:0} m at {level.Speed:0} m/s, a look up {looks.Up:0} m at {looks.Speed:0} m/s");
        Assert.True(level.Up < looks.Up + 5, $"{level} {looks}");
    }

    /// <summary>And right at the ground is a landing: not before she is nearly there, and then without a crash.</summary>
    [Theory]
    [InlineData(60, -26)]
    [InlineData(60, -32)]
    [InlineData(60, -40)]
    [InlineData(140, -40)]
    [InlineData(140, -48)]
    public void ALookRightAtTheGroundLandsHerWhenSheIsNearlyThere(double high, double look)
    {
        var game = Up(high);
        game.Pitch = look;
        game.Dragon.Jolts = 0;
        double began = 0, touched = game.Dragon.Touched, lowest = double.MaxValue, fastest = 0;
        game.Run(30, () =>
        {
            if (game.Ride.Phase == OwnPhase.Flies) (lowest, fastest) = (Math.Min(lowest, Over(game)), Math.Max(fastest, game.Dragon.Velocity.Length()));
            if (began == 0 && game.Views[^1].Landing == OwnLanding.Looks || began == 0 && game.Ride.Phase == OwnPhase.Lands) began = Over(game);
            return game.Ride.Phase == OwnPhase.Stands;
        });
        output.WriteLine($"{game.Ride.Phase}, began {began:0.0} m up, before that never lower than {lowest:0.0}, at up to {fastest:0} m/s; touched {game.Dragon.Touched - touched} times, {game.Dragon.Jolts:0} m/s²; {string.Join(" / ", Tries(game))}");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange(began, 1, OwnNumbers.DrivenBelow + 1);
        Assert.True(lowest > 1, $"{lowest}");
        Assert.True(game.Dragon.Jolts < 110, $"{game.Dragon.Jolts}");
    }

    /// <summary>Out of breath forward does nothing for her: she comes down, and that is a landing and no crawling over the grass.</summary>
    [Fact]
    public void OutOfBreathLowOverTheLandSheLands()
    {
        var game = Up(20, 1, PlayerInputButtons.Sprint, 1);
        for (var spent = false; !spent && game.Clock < 400;)
        {
            game.Hold(1, 0, PlayerInputButtons.Sprint).Run(1);
            spent = game.Ride.Wind.Spent;
        }
        Assert.True(game.Ride.Wind.Spent);
        game.Hold(1).Run(60, () => game.Ride.Phase == OwnPhase.Stands || !game.Ride.Wind.Spent);
        output.WriteLine($"{game.Ride.Phase}, {Over(game):0.0} m, {game.Ride.Wind.Share:0.00} of her breath; {string.Join(" / ", Tries(game))}");
        Assert.True(game.Ride.Phase == OwnPhase.Stands || Over(game) > 3, $"{game.Ride.Phase} {Over(game)}");
    }

    /// <summary>Space and Shift+W always fly on, and Sneak always lands her, forward or not.</summary>
    [Fact]
    public void SneakLandsHerOutOfLowFlightToo()
    {
        var game = Up(8);
        game.Run(5);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Sneak(game, 1).Run(30, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.StartsWith("landing with Sneak", Assert.Single(Tries(game)), StringComparison.Ordinal);
    }

    /// <summary>They dive at the land, and look up over the sky's edge with forward held: that was no landing, however near she was to a place. A level look or a flare is no word against it.</summary>
    [Theory]
    [InlineData(12, 1, true)]
    [InlineData(12, 0, false)]
    [InlineData(Wings.LevelLook, 1, false)]
    [InlineData(Wings.LevelLook, 0, false)]
    public void ALowPassIsNoLandingAndAFlareIs(double look, float forward, bool passes)
    {
        var game = Up(60, forward);
        game.Pitch = -28;
        game.Run(20, () => game.Ride.Phase == OwnPhase.Lands);
        Assert.Equal(OwnPhase.Lands, game.Ride.Phase);
        game.Pitch = look;
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(passes ? OwnPhase.Flies : OwnPhase.Stands, game.Ride.Phase);
        if (passes) Assert.Contains(game.Trace, l => l.Contains("flies on (a look up)", StringComparison.Ordinal));
        Assert.Empty(game.Lines);
    }

    /// <summary>The line says "Sneak: Land", they press it, and in that moment she has begun by herself.</summary>
    [Fact]
    public void SneakJustAsSheBeginsByHerselfIsNoWordAgainstIt()
    {
        var game = Up(45);
        game.Pitch = -28;
        game.Run(20, () => game.Ride.Phase == OwnPhase.Lands);
        Sneak(game, 1).Run(15, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        // And twice in a row it isn't either.
        game = Up(120);
        Sneak(game).Run(0.2);
        Sneak(game).Run(30, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
    }

    /// <summary>Rocks everywhere: she can't, and they have to hear it, once.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void HeldOntoGroundWithNoRoomTheyHearIt(float forward)
    {
        // From so high up she hasn't looked at the land yet when all that comes to stand there.
        var game = Up(70, forward);
        var foot = (float)(game.High(0, 0)!.Value - FakeOwn.Home.Y);
        for (var x = -150; x <= 150; x += 5)
            for (var z = -100; z <= 1200; z += 5)
                game.Things.Add(new("rock", FakeOwn.World(new(game.Dragon.At.X + x, foot, game.Dragon.At.Z + z)), FakeOwn.World(new(game.Dragon.At.X + x + 4, foot + 2.5f, game.Dragon.At.Z + z + 4))));
        game.Pitch = -28;
        game.Run(18);
        output.WriteLine(string.Join(" / ", Tries(game)));
        Assert.Equal("own-dragon/cant-land", Assert.Single(game.Lines));
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
    }

    /// <summary>Nobody can tell how high she is, not even as she lies there: she looks for a place, finds none, and says so.</summary>
    [Fact]
    public void WhereNobodyKnowsTheGroundSheDoesntTryForEver()
    {
        var game = FakeOwn.Flying();
        var flat = game.Dragon.Feet.Y - 200;
        game.High = (_, _) => null;
        game.LiesAt = flat;
        Sneak(game).Run(60, () => game.Lines.Count > 0);
        Assert.Equal("own-dragon/cant-land", Assert.Single(game.Lines));
        output.WriteLine($"{game.Clock:0} s, {Tries(game)[0]}");
        Assert.True(game.Dragon.Feet.Y > flat - 1, $"{game.Dragon.Feet.Y - flat}");
    }

    /// <summary>A lake over deep ground: its surface is what counts, and she stays over it.</summary>
    [Fact]
    public void OverALakeSheLooksForLandFromOverTheWater()
    {
        var game = Up(120);
        var from = game.Dragon.At.Z;
        double bed = game.High(0, 0)!.Value, shore = bed + 50;
        // 50 m of water for 260 m, then a meadow.
        game.High = (_, z) => z - FakeOwn.Home.Z - from < 260 ? bed : shore;
        game.Lake = shore - 1 - FakeOwn.Home.Y;
        game.Water = p => p.Z - from < 260;
        var lowest = double.MaxValue;
        Sneak(game).Run(60, () =>
        {
            if (game.Ride.Phase == OwnPhase.Flies) lowest = Math.Min(lowest, game.Dragon.Feet.Y - game.Lake);
            return game.Ride.Phase == OwnPhase.Stands || game.Lines.Count > 0;
        });
        output.WriteLine($"never nearer to the water than {lowest:0.0} m; {string.Join(" / ", Tries(game))}");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(lowest > 3, $"{lowest}");
        Assert.Empty(game.Lines);
    }

    // --------------------------------------------------------------------------------------------- all of it, from the command

    /// <summary>/horse dragon mine: they sit on her in the air at once. From there everything goes as if she had come to the horn.</summary>
    [Fact]
    public void FromTheCommandToTheGroundOffHerOnAgainAndUp()
    {
        var game = Up(300);
        Sneak(game).Run(60, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Equal(OwnDragonShows.Stands, game.Views[^1].Phase);
        var stood = game.Dragon.Feet;
        game.Yaw = game.Ride.Feet!.Yaw;
        game.Hold(1).Run(6);
        Assert.True(DragonPrey.Flat(game.Dragon.Feet - stood) > 3, $"{DragonPrey.Flat(game.Dragon.Feet - stood)}");
        game.Hold().Run(4);
        Sneak(game).Run(12, () => game.Down is not null);
        Assert.NotNull(game.Down);
        // She waits, however long.
        game.Run(60);
        Assert.True(game.There);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        game.Run(8, () => game.Ride.Feet!.IsLying);
        game.Prompt!(Ann);
        game.Run(15, () => game.Ride.Phase == OwnPhase.Stands && game.Ride.Feet!.IsStanding);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        game.Hold(keys: PlayerInputButtons.Jump).Run(0.1);
        game.Hold().Run(10, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.DoesNotContain("removed", game.Trace);
        Assert.Empty(game.Lines);
        // Borrowed, so none of it is counted against their first flights, and the keys stay on their screen.
        Assert.Equal(0, game.Flights);
        Assert.True(game.Views[^1].Learns);
    }

    /// <summary>Whoever has flown her often enough has no keys on the screen, but the line about landing.</summary>
    [Fact]
    public void OnlyInTheirFirstFlightsTheyReadTheKeys()
    {
        var game = FakeOwn.Flying();
        game.Run(1);
        Assert.True(game.Views[^1].Learns);
        game = new FakeOwn { LearnsFor = 0 };
        Assert.True(game.All.Begin(Ann, "", borrowed: false).Ok);
        game.Run(5, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
        game.Run(1);
        Assert.Equal((OwnDragonShows.Flies, false), (game.Views[^1].Phase, game.Views[^1].Learns));
    }

    [Fact]
    public void LowOverTheGroundTheyReadWhichKeyLandsHer()
    {
        var game = Up(120);
        Assert.Equal(OwnLanding.None, game.Views[^1].Landing);
        game.Pitch = -30;
        game.Run(20, () => Over(game) < OwnNumbers.HintBelow);
        game.Pitch = Wings.LevelLook;
        game.Run(0.5);
        Assert.Equal(OwnLanding.Can, game.Views[^1].Landing);
        // Not over the mark of her fire.
        game.Fires(true).Run(0.5);
        Assert.Equal(OwnLanding.None, game.Views[^1].Landing);
    }
}
