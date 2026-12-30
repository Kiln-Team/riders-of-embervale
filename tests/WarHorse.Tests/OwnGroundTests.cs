// SPDX-License-Identifier: MIT
// A tamed dragon that comes to the horn, down onto the ground, and all that is done with her there, on the same game as the flights (OwnRideTests.cs).
using System.Numerics;
using System.Reflection;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnGroundTests(ITestOutputHelper output)
{
    private static readonly EntityId Ann = FakeOwn.Ann, Ben = FakeOwn.Ben;

    /// <summary>Ann has a dragon, and calls her.</summary>
    private static FakeOwn Called(Action<FakeOwn>? world = null)
    {
        var game = new FakeOwn();
        world?.Invoke(game);
        Assert.Equal((true, "own-dragon/given"), game.All.Give(Ann, "b") is var given ? (given.Ok, given.Key) : default);
        Assert.Equal((true, "own-dragon/coming"), game.All.Call(Ann) is var called ? (called.Ok, called.Key) : default);
        return game;
    }

    private static FakeOwn Waiting(Action<FakeOwn>? world = null)
    {
        var game = Called(world);
        game.Run(90, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Waits);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        return game;
    }

    /// <summary>Ann goes to her, gets on, and she stands.</summary>
    internal static FakeOwn Riding(Action<FakeOwn>? world = null)
    {
        var game = Waiting(world);
        game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        Assert.True(game.Ride.Feet!.IsLying, $"{game.Ride.Feet.Clip.Name}");
        game.Prompt!(Ann);
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        game.Run(10, () => game.Ride.Feet!.IsStanding);
        Assert.True(game.Ride.Feet!.IsStanding);
        return game;
    }

    private static Vector3 Feet(FakeOwn game) => game.Dragon.Feet;

    [Fact]
    public void SheComesToTheHornLandsAndWaits()
    {
        var game = Called();
        // Behind them and high up, and their horse goes home.
        game.Run(2, () => game.There);
        Assert.InRange(game.Dragon.At.Z, -90, -40);
        Assert.InRange(game.Dragon.At.Y, 60, 85);
        Assert.Equal(1, game.HorsesHome);
        Assert.False(game.All.Carries(Ann));
        var began = game.Clock;
        game.Run(90, () => game.Ride.Phase == OwnPhase.Waits);
        output.WriteLine($"on her feet {game.Clock - began:0.0} s after she came, {DragonPrey.Flat(Feet(game)):0} m from them; clips {string.Join(" ", game.Dragon.Clips)}");
        Assert.InRange(game.Clock - began, 5, 40);
        Assert.InRange(DragonPrey.Flat(Feet(game)), 12, 45);
        Assert.InRange(Feet(game).Y, -0.3, 0.3);
        // Never through the ground, and never with a jerk.
        Assert.True(game.Dragon.Lowest > -0.5, $"{game.Dragon.Lowest}");
        Assert.True(game.Dragon.Jolts < 75, $"{game.Dragon.Jolts}");
        // There she stays, and looks as if she waited.
        var feet = Feet(game);
        // She may turn round to them first.
        game.Run(8);
        game.Run(14, () => game.Dragon.Clips.Contains("waits"));
        Assert.True((Feet(game) - feet).Length() < 8);
        Assert.True(game.Dragon.Clips.Contains("waits"), string.Join(" ", game.Dragon.Clips));
        Assert.Empty(game.Views.Where(v => v.Shows));
        Assert.Empty(game.Lines);
    }

    [Fact]
    public void OnlyHerOwnerGetsOnAndSheLiesDownForThem()
    {
        var game = Waiting();
        game.Run(3);
        Assert.False(game.Ride.Feet!.IsLying);
        game.Prompt!(Ben);
        Assert.Equal("own-dragon/not-yours", Assert.Single(game.Lines));
        // Near her she lies down, and stays down until they have gone some way.
        game.AnnAt = Feet(game) + new Vector3(-5, 0, 2);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        Assert.True(game.Ride.Feet!.IsLying);
        game.AnnAt = Feet(game) + new Vector3(-13, 0, 2);
        game.Run(3);
        Assert.True(game.Ride.Feet!.IsLying);
        game.AnnAt = Feet(game) + new Vector3(-20, 0, 2);
        game.Run(6);
        Assert.False(game.Ride.Feet!.IsLying);
    }

    /// <summary>One gets on her beside her neck, and there the prompt is as well, from when she begins to lie down for as long as she lies: never while she stands or turns, and never once somebody climbs, or she is gone.</summary>
    [Fact]
    public void WhileSheLiesThePromptIsBesideHerNeckToo()
    {
        var game = Waiting();
        game.Run(3);
        Assert.True(game.Prompt is not null && game.AtNeck is null);
        game.AnnAt = Feet(game) + new Vector3(-5, 0, 2);
        game.Run(12, () => game.AtNeck is not null);
        // Not only once she is down: that takes her four seconds.
        Assert.True(game.Prompt is not null && game.AtNeck is not null && !game.Ride.Feet!.IsLying && game.Ride.Feet.GoesToLie);
        var (feet, yaw) = (game.Ride.Feet.Feet, game.Ride.Feet.Yaw);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        // And she lies where she was then.
        Assert.True(Vector3.Distance(feet, game.Ride.Feet.Feet) < 0.05f && Math.Abs(HuntWay.Off(yaw, game.Ride.Feet.Yaw)) < 1);
        game.Run(2 * game.Step);
        Assert.True(game.Prompt is not null && game.AtNeck is not null);
        // Once, and not again in every step.
        game.Run(3);
        Assert.Single(game.AtNecks);
        // They go away, and she gets up.
        game.AnnAt = Feet(game) + new Vector3(-20, 0, 2);
        game.Run(6);
        Assert.True(!game.Ride.Feet!.IsLying && game.AtNeck is null);
        game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
        game.Run(12, () => game.AtNeck is not null);
        // Somebody else reads the same as at her middle, and her owner gets on.
        game.AtNeck!(Ben);
        Assert.Equal("own-dragon/not-yours", Assert.Single(game.Lines));
        // She isn't down yet, and lies down first.
        Assert.False(game.Ride.Feet!.IsLying);
        game.AtNeck!(Ann);
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(game.Prompt is null && game.AtNeck is null);
        Assert.Equal([true, false, true, false], game.AtNecks.Select(one => one.On));
        Assert.Single(game.AtNecks.Select(one => one.Dragon).Distinct());
    }

    /// <summary>The prompt is there from behind her too, for one of them shows for everybody: whoever presses it there reads where to go, once, and can press it again.</summary>
    [Fact]
    public void WhereThereIsNoWayUpTheyReadWhereToGo()
    {
        var game = Waiting();
        // She still stands as they press it, and lies down first: then they are told.
        (game.AnnAt, game.Climb) = (Feet(game) + new Vector3(0, 0, -7), null);
        game.Run(0.1);
        game.Prompt!(Ann);
        game.Run(12, () => game.Lines.Count > 0);
        Assert.Equal("own-dragon/neck", Assert.Single(game.Lines));
        Assert.True(game.Ride.Phase == OwnPhase.Waits && game.Ride.Feet!.IsLying && game.Asked == 0);
        game.Run(2);
        Assert.Single(game.Lines);
        // She lies already: at once.
        game.Prompt!(Ann);
        Assert.Equal(["own-dragon/neck", "own-dragon/neck"], game.Lines);
        game.Run(1);
        Assert.True(game.Ride.Phase == OwnPhase.Waits && game.Lines.Count == 2 && game.Asked == 0);
        // The stable window says the same, and its button is grey.
        Assert.Equal("own-dragon/neck", game.All.WhyNot(Ann)?.Key);
        // Beside her neck it goes on as ever, on whichever side, and she lies still until they sit.
        game.Climb = new(MountSide.Right, 3, 3.5);
        Assert.Null(game.All.WhyNot(Ann));
        // They still walk as they press it: she is asked for once they stand.
        game.Walks = 5;
        game.Prompt!(Ann);
        game.Run(4 * game.Step);
        Assert.True(game.Ride.Phase == OwnPhase.Waits && game.Asked == 0);
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        game.Run(2.8);
        Assert.True(game.Ride.Feet!.IsLying && game.Poses[^1] == RidePose.ClimbsOn);
        game.Run(0.8);
        Assert.NotEqual(RidePose.ClimbsOn, game.Poses[^1]);
        Assert.Equal(2, game.Lines.Count);
    }

    [Fact]
    public void SheWalksWhereTheyLookAndTurnsOnTheSpot()
    {
        var game = Riding();
        Assert.True(game.All.Carries(Ann));
        // Up her side, and up with her as she gets up.
        Assert.Equal([RidePose.ClimbsOn, RidePose.GetsUp, RidePose.Rides], game.Poses.SkipWhile(p => p != RidePose.ClimbsOn).Where((p, i) => i == 0 || p != game.Poses[game.Poses.IndexOf(RidePose.ClimbsOn) + i - 1]));
        Assert.Equal(OwnDragonShows.Stands, game.Views[^1].Phase);
        var (feet, yaw) = (Feet(game), game.Ride.Feet!.Yaw);
        game.Yaw = yaw;
        game.Hold(1).Run(12);
        var way = Feet(game) - feet;
        Assert.InRange(way.Length(), 21, 26);
        Assert.True(MathF.Abs(HuntWay.Off(yaw, HuntWay.YawOf(way))) < 6, $"{HuntWay.YawOf(way)} instead of {yaw}");
        Assert.Contains("walk", game.Dragon.Clips);
        // A little to the side she goes round as she walks.
        game.Yaw = yaw + 60;
        game.Run(9);
        Assert.True(MathF.Abs(HuntWay.Off(game.Ride.Feet.Yaw, yaw + 60)) < 12, $"{HuntWay.Off(yaw, game.Ride.Feet.Yaw)}");
        // Let go: she stops, and stands.
        game.Hold().Run(4.5);
        feet = Feet(game);
        game.Run(2);
        Assert.True((Feet(game) - feet).Length() < 0.1f);
        // To the side alone: round on the spot.
        (yaw, var from) = (game.Ride.Feet.Yaw, Feet(game));
        game.Hold(0, 1).Run(4);
        game.Hold().Run(4);
        Assert.InRange(HuntWay.Off(yaw, game.Ride.Feet.Yaw), 120, 179);
        Assert.True((Feet(game) - from).Length() < 0.1f, $"{(Feet(game) - from).Length()}");
        Assert.InRange(game.Dragon.Lowest, -0.5f, 100);
    }

    /// <summary>W and she goes, faster with Sprint, and she stands soon after they let go.</summary>
    [Fact]
    public void SheSetsOffAtOnceAndHurriesWithSprint()
    {
        var game = Riding();
        game.Yaw = game.Ride.Feet!.Yaw;
        var from = Feet(game);
        game.Hold(1).Run(1.2);
        var first = (Feet(game) - from).Length();
        game.Run(2.5);
        from = Feet(game);
        game.Run(2);
        var walks = (Feet(game) - from).Length() / 2;
        game.Hold(1, 0, PlayerInputButtons.Sprint).Run(1);
        from = Feet(game);
        game.Run(2);
        var hurries = (Feet(game) - from).Length() / 2;
        game.Hold(1).Run(1.5);
        from = Feet(game);
        var began = game.Clock;
        game.Hold().Run(8, () => game.Ride.Feet.IsStanding);
        var (stops, on) = (game.Clock - began, (Feet(game) - from).Length());
        output.WriteLine($"{first:0.00} m in 1.2 s; {walks:0.00} m/s, {hurries:0.00} m/s; stands after {stops:0.0} s and {on:0.0} m; {string.Join(" ", game.Dragon.Clips)}");
        Assert.InRange(first, 0.4, 2);
        Assert.InRange(walks, 2, 2.2);
        Assert.InRange(hurries, 3.05, 3.25);
        Assert.InRange(stops, 1, 4.2);
        Assert.InRange(on, 1, 6);
        // One tap: she goes a step, no more.
        game.Run(2);
        from = Feet(game);
        game.Hold(1).Run(0.3);
        game.Hold().Run(8, () => game.Ride.Feet.IsStanding && game.Clock > began + 12);
        Assert.InRange((Feet(game) - from).Length(), 0.8, 2.6);
    }

    /// <summary>They look behind them and hold W: round on the spot and on from there, without standing in between. Back alone turns her round as well, and a tap to the side a little.</summary>
    [Fact]
    public void SheTurnsRoundAndWalksOnOutOfIt()
    {
        foreach (var side in (float[])[178, -178, 90, -120])
        {
            var game = Riding();
            var yaw = game.Ride.Feet!.Yaw;
            game.Yaw = yaw + side;
            game.Dragon.Clips.Clear();
            var began = game.Clock;
            game.Hold(1).Run(12, () => MathF.Abs(HuntWay.Off(game.Ride.Feet.Yaw, yaw + side)) < 10);
            output.WriteLine($"{side}: {game.Clock - began:0.0} s; {string.Join(" ", game.Dragon.Clips)}");
            Assert.InRange(game.Clock - began, 1, 7);
            Assert.DoesNotContain("stand", game.Dragon.Clips);
            Assert.DoesNotContain("walk_in", game.Dragon.Clips);
            var from = Feet(game);
            game.Run(3);
            Assert.InRange((Feet(game) - from).Length(), 5, 7);
        }
        var back = Riding();
        var (at, was) = (Feet(back), back.Ride.Feet!.Yaw);
        back.Yaw = was + 20;
        back.Hold(-1).Run(9);
        back.Hold().Run(6, () => back.Ride.Feet.IsStanding);
        Assert.InRange(MathF.Abs(HuntWay.Off(back.Ride.Feet.Yaw, was + 200)), 0, 35);
        Assert.True((Feet(back) - at).Length() < 0.1f);
        was = back.Ride.Feet.Yaw;
        back.Hold(0, 1).Run(0.2);
        back.Hold().Run(6, () => back.Ride.Feet.IsStanding && back.Clock > 1);
        back.Run(2);
        output.WriteLine($"a tap: {HuntWay.Off(was, back.Ride.Feet.Yaw):0.0} degrees");
        Assert.InRange(HuntWay.Off(was, back.Ride.Feet.Yaw), 25, 40);
    }

    /// <summary>However they press: her body never starts or stops at a blow, neither along the ground nor in how she turns.</summary>
    [Theory]
    [InlineData(1, 1 / 30.0)]
    [InlineData(2, 1 / 60.0)]
    [InlineData(3, 1 / 20.0)]
    public void NothingSheDoesOnTheGroundIsAJerk(int seed, double step)
    {
        var random = new Random(seed);
        var game = Riding();
        game.Step = step;
        var (feet, yaw, goes, turns) = (Feet(game), game.Ride.Feet!.Yaw, Vector3.Zero, 0f);
        var (hard, quick, fast, said, spun) = (0f, 0f, 0f, "", "");
        for (var i = 0; i < 90; i++)
        {
            if (random.Next(2) == 0) game.Yaw += random.Next(-170, 170);
            game.Hold(random.Next(-1, 2) + random.Next(0, 2), random.Next(-1, 2), random.Next(3) == 0 ? PlayerInputButtons.Sprint : 0);
            for (var n = random.Next(3, 90) / 30.0 / step; n > 0; n--)
            {
                game.Run(step);
                var (now, round) = ((game.Ride.Feet.Feet - feet) / (float)step, HuntWay.Off(yaw, game.Ride.Feet.Yaw) / (float)step);
                if ((now - goes).Length() / (float)step is var h && h > hard) (hard, said) = (h, $"{game.Dragon.Clips[^2]} {game.Dragon.Clips[^1]} {game.Ride.Feet.At:0.00}");
                if (MathF.Abs(round - turns) / (float)step is var q && q > quick) (quick, spun) = (q, $"{game.Dragon.Clips[^2]} {game.Dragon.Clips[^1]} {game.Ride.Feet.At:0.00}");
                fast = MathF.Max(fast, now.Length());
                (feet, yaw, goes, turns) = (game.Ride.Feet.Feet, game.Ride.Feet.Yaw, now, round);
            }
        }
        output.WriteLine($"{hard:0.0} m/s² ({said}), {quick:0} degrees/s² ({spun}), {fast:0.0} m/s");
        Assert.True(hard < 14, $"{hard} {said}");
        Assert.True(quick < 300, $"{quick}");
        Assert.InRange(fast, 3, 3.4);
    }

    /// <summary>
    /// However they press, out of one loop into another: her body goes as her feet do in the picture that is shown, so none of them slides, and the number that says which picture it is never jumps between two clips that
    /// go by it. She stood still for half a second and more at each of these changes, and slid on meanwhile: a fade in the stride ("sync") holds both clips.
    /// </summary>
    [Theory]
    [InlineData(1, 1 / 30.0)]
    [InlineData(2, 1 / 60.0)]
    [InlineData(3, 1 / 20.0)]
    public void HerBodyGoesAsHerFeetDo(int seed, double step)
    {
        var random = new Random(seed);
        var game = Riding();
        game.Step = step;
        var (feet, yaw, was) = (Feet(game), game.Ride.Feet!.Yaw, game.Dragon.Step);
        var (since, slides, spins, jumps, said) = (0.0, 0f, 0f, 0.0, "");
        HashSet<string> seen = [];
        for (var i = 0; i < 90; i++)
        {
            if (random.Next(2) == 0) game.Yaw += random.Next(-170, 170);
            game.Hold(random.Next(0, 5) > 0 ? 1 : 0, random.Next(-1, 2), random.Next(3) == 0 ? PlayerInputButtons.Sprint : 0);
            for (var n = random.Next(3, 90) / 30.0 / step; n > 0; n--)
            {
                game.Run(step);
                var now = game.Dragon.Step;
                since = now.Began ? 0 : since + step;
                if (now.Clip.Joins is not null) seen.Add(now.Clip.Shown);
                if (OwnGround.Reads(was.Clip) && (OwnGround.Reads(now.Clip) || now.Clip == was.Clip) || now.Clip.Joins is not null)
                    if (Math.Abs(now.Turn - was.Turn) / step is var j && j > jumps) (jumps, said) = (j, $"{was.Clip.Shown} {was.Turn:0.00}, {now.Clip.Shown} {now.Turn:0.00}");
                var (went, round) = (((game.Ride.Feet.Feet - feet) with { Y = 0 }).Length() / (float)step, HuntWay.Off(yaw, game.Ride.Feet.Yaw) / (float)step);
                if (now.Clip.Joins is not null && since > 0.3)
                {
                    var (ahead, turned) = OwnGround.Goes((float)now.Turn);
                    (slides, spins) = (MathF.Max(slides, MathF.Abs(went - ahead * now.Clip.Fast * game.Dragon.Size)), MathF.Max(spins, MathF.Abs(round - turned * now.Clip.Fast)));
                }
                (feet, yaw, was) = (game.Ride.Feet.Feet, game.Ride.Feet.Yaw, now);
            }
        }
        output.WriteLine($"beside her feet by {slides:0.000} m/s and {spins:0.00} degrees/s; the number at most {jumps:0.0} a second ({said}); {string.Join(" ", seen.Order())}");
        Assert.InRange(slides, 0, 0.02f);
        Assert.InRange(spins, 0, 0.5f);
        // Two of the four pictures in .7 s at the steepest: and never so far in a step that a player's own game takes it for another number (DragonPictures, Jumps).
        Assert.InRange(jumps, 1, 4.5);
        Assert.True(jumps * step < 0.6, said);
        Assert.Superset(new HashSet<string>(["walk_ridden_on", "walk_hurry_on", "turn_left_ridden_on", "turn_right_ridden_on"]), seen);
    }

    /// <summary>The picture between a walk and a turn on the spot goes on as its share of both.</summary>
    [Fact]
    public void TheRowGoesFromOneTurnOverTheWalkToTheOther()
    {
        var (walk, left, right) = (DragonTables.Of("walk")!.Walks, DragonTables.Of("turn_left")!.Walks, DragonTables.Of("turn_right")!.Walks);
        Assert.Equal((left.Speed, left.Turns), OwnGround.Goes(-OwnGround.OnTheSpot));
        Assert.Equal((right.Speed, right.Turns), OwnGround.Goes(OwnGround.OnTheSpot));
        Assert.Equal((walk.Speed, 0f), OwnGround.Goes(0));
        Assert.Equal((walk.Speed, -walk.Turns), OwnGround.Goes(-1));
        Assert.Equal((walk.Speed / 2, (walk.Turns + right.Turns) / 2), OwnGround.Goes(1.5f));
        // The two are as long as each other, or a mix of them would go by at another pace than either.
        Assert.Equal(DragonTables.Of("walk")!.Seconds, DragonTables.Of("turn_left")!.Seconds);
        Assert.Equal(DragonTables.Of("walk")!.Seconds, DragonTables.Of("turn_right")!.Seconds);
    }

    /// <summary>Her rider used to jitter on her back while she stood. Whatever she has done before it, once she stands she stands still, on a slope and with uneven steps of the server too.</summary>
    [Theory]
    [InlineData(1 / 60.0, 0)]
    [InlineData(1 / 30.0, 0)]
    [InlineData(1 / 60.0, 12)]
    public void SheStandsStillUnderHerRider(double step, double steep)
    {
        var game = Riding();
        game.Step = step;
        var (feet, way) = (Feet(game), Vector3.Transform(Vector3.UnitZ, HuntWay.Level(game.Ride.Feet!.Yaw)));
        game.High = (x, z) => 200 + ((x - FakeOwn.Home.X - feet.X) * way.X + (z - FakeOwn.Home.Z - feet.Z) * way.Z) * Math.Tan(steep * Math.PI / 180);
        float Moves()
        {
            game.Run(12, () => game.Ride.Feet!.IsStanding).Run(3);
            var most = 0f;
            for (var i = 0; i < 40; i++)
            {
                var was = game.Dragon.At;
                game.Run(step);
                most = MathF.Max(most, (game.Dragon.At - was).Length());
            }
            return most;
        }

        var lands = Moves();
        // Round on the spot, and on.
        game.Hold(0, 1).Run(4);
        game.Hold();
        var turned = Moves();
        game.Yaw = game.Ride.Feet.Yaw;
        game.Hold(1).Run(6);
        game.Hold();
        var walked = Moves();
        output.WriteLine($"{lands * 1000:0.0} {turned * 1000:0.0} {walked * 1000:0.0} mm in a step; {string.Join(" ", game.Dragon.Clips)}");
        Assert.InRange(lands, 0, 0.001f);
        Assert.InRange(turned, 0, 0.001f);
        Assert.InRange(walked, 0, 0.001f);
    }

    /// <summary>Something that stands so far to her right and ahead of where she stands now, half as wide as that, from its foot to its top.</summary>
    private static void Stands(FakeOwn game, float right, float ahead, float half, float foot, float top)
    {
        var (feet, level) = (Feet(game), HuntWay.Level(game.Ride.Feet!.Yaw));
        var at = feet + Vector3.Transform(new Vector3(right, 0, ahead), level);
        game.Things.Add(new("thing", FakeOwn.World(at + new Vector3(-half, foot, -half)), FakeOwn.World(at + new Vector3(half, top, half))));
        game.Ride.Feet.Solids = [.. game.Things];
    }

    /// <summary>W held for so long, looking straight on: metres she comes that way, and how near the middle of her comes to anything that is as high as her chest.</summary>
    private static (float Ahead, float Aside, float Nearest) Walks(FakeOwn game, double seconds)
    {
        var (feet, yaw) = (Feet(game), game.Ride.Feet!.Yaw);
        (game.Yaw, var nearest) = (yaw, float.MaxValue);
        game.Dragon.Clips.Clear();
        game.Hold(1);
        for (var end = game.Clock + seconds; game.Clock < end;)
        {
            game.Run(0.1);
            foreach (var thing in game.Things)
                if (OwnBox.Of(FakeOwn.Off(thing.Min), FakeOwn.Off(thing.Max), Feet(game), 0) is { Top: > 2.7f, Foot: < 6 } box) nearest = MathF.Min(nearest, box.Away);
        }
        var way = Vector3.Transform(Feet(game) - feet, Quaternion.Inverse(HuntWay.Level(yaw)));
        return (way.Z, MathF.Abs(way.X), nearest);
    }

    /// <summary>Lab code-41, 24 December: two young hornbeams 1.3 m to her left and 1.8 m to her right, and with W held she stood there and nobody knew at what.</summary>
    [Fact]
    public void SheGoesRoundTreesThatStandInHerWay()
    {
        var game = Riding();
        Stands(game, -1.3f, 10.2f, 0.4f, 0, 6.4f);
        Stands(game, 1.8f, 11.5f, 0.4f, 0, 7.1f);
        var (ahead, aside, nearest) = Walks(game, 25);
        output.WriteLine($"{ahead:0.0} m on, {aside:0.0} m aside, {nearest:0.00} m from the nearest; {string.Join(" ", game.Dragon.Clips)}");
        Assert.InRange(ahead, 36, 44);
        Assert.True(nearest > OwnNumbers.SolidWide - 0.3f, $"{nearest}");
        // She has never stopped, and goes where they look again.
        Assert.DoesNotContain("walk_out", game.Dragon.Clips);
        Assert.InRange(MathF.Abs(HuntWay.Off(game.Ride.Feet!.Yaw, (float)game.Yaw)), 0, 20);
    }

    /// <summary>What she can step over, a crown high over her, and a trunk well beside her are not in her way.</summary>
    [Fact]
    public void WhatIsNotInHerWaySheWalksPast()
    {
        var game = Riding();
        Stands(game, 0, 9, 0.8f, 0, 1);
        Stands(game, 0.5f, 14, 4, 7, 14);
        Stands(game, 3.4f, 17, 0.5f, 0, 9);
        var (ahead, aside, _) = Walks(game, 20);
        Assert.InRange(ahead, 38, 43);
        Assert.InRange(aside, 0, 0.5f);
    }

    /// <summary>The land where they fly has slopes of thirty degrees everywhere. Up or down, she walks there and leans with it; a face of rock she leaves alone.</summary>
    [Theory]
    [InlineData(30, true)]
    [InlineData(-30, true)]
    [InlineData(50, false)]
    [InlineData(-50, false)]
    [InlineData(57, false)]
    [InlineData(-57, false)]
    public void SheWalksUpAndDownAHill(double steep, bool goes)
    {
        var game = Riding();
        var (feet, yaw, tan) = (Feet(game), game.Ride.Feet!.Yaw, Math.Tan(steep * Math.PI / 180));
        var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
        game.High = (x, z) => 200 + Math.Max(0, (x - FakeOwn.Home.X - feet.X) * way.X + (z - FakeOwn.Home.Z - feet.Z) * way.Z - 8) * tan;
        // Longer where she doesn't go up: she turns round at the end of the way along it, and tries again.
        var (ahead, aside, _) = Walks(game, goes ? 20 : 45);
        output.WriteLine($"{ahead:0.0} m on, {aside:0.0} m aside, {Feet(game).Y:0.0} m up; {string.Join(" ", game.Dragon.Clips)}");
        if (!goes)
        {
            // Along the foot of it, but not onto it: a leg of hers may be on it, her middle isn't (lab 74: two metres up a face of rock, with two legs in the air).
            Assert.InRange(Feet(game).Y, -0.5, 0.5);
            return;
        }
        Assert.InRange(ahead, 38, 43);
        var land = game.High(FakeOwn.Home.X + Feet(game).X, FakeOwn.Home.Z + Feet(game).Z)!.Value - 200;
        Assert.InRange(Feet(game).Y - land, -0.35, 0.35);
        var nose = Vector3.Transform(Vector3.UnitZ, game.Dragon.Attitude);
        Assert.Equal(steep, MathF.Asin(nose.Y) * 180 / MathF.PI, 4.0);
    }

    /// <summary>With a wall all round she doesn't set out at all: it would take her seven metres to stand again. Nor does she tread on the spot for ever, and Jump still takes them up.</summary>
    [Fact]
    public void WhereThereIsNoWaySheStands()
    {
        var game = Riding();
        for (var i = 0; i < 40; i++)
        {
            var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 9)) * 7;
            Stands(game, way.X, way.Z, 0.6f, 0, 9);
        }
        var feet = Feet(game);
        Walks(game, 40);
        Assert.True((Feet(game) - feet).Length() < 1, $"{Feet(game) - feet}");
        Assert.DoesNotContain("walk_in", game.Dragon.Clips);
        game.Dragon.Clips.Clear();
        game.Run(12);
        Assert.DoesNotContain(game.Dragon.Clips, clip => clip.StartsWith("step", StringComparison.Ordinal));
        // And they read why.
        Assert.Contains("own-dragon/no-way", game.Lines);
        game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold().Run(8, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
    }

    /// <summary>A broad rock right before her: a step on the spot, and she goes past it.</summary>
    [Fact]
    public void FromTheSpotSheTurnsToWhereSheCanGo()
    {
        var game = Riding();
        Stands(game, 0, 6, 2, 0, 5);
        var (ahead, _, nearest) = Walks(game, 35);
        output.WriteLine($"{ahead:0.0} m on, {nearest:0.00} m from it; {string.Join(" ", game.Dragon.Clips)}");
        Assert.True(ahead > 14, $"{ahead}");
        Assert.True(nearest > OwnNumbers.SolidWide - 0.3f, $"{nearest}");
    }

    /// <summary>Round something she goes by herself, so never into Shroud that kills: there is a tree, and on the nearer side of it is such Shroud.</summary>
    [Fact]
    public void RoundATreeSheDoesntGoIntoDeadlyShroud()
    {
        foreach (var side in (int[])[1, -1])
        {
            var game = Riding();
            var (feet, yaw) = (Feet(game), game.Ride.Feet!.Yaw);
            Stands(game, 0.2f * side, 10, 0.5f, 0, 9);
            float Right(Vector3 at) => Vector3.Transform(at - feet, Quaternion.Inverse(HuntWay.Level(yaw))).X * side;
            game.Shroud = at => Right(at) < -1.2f;
            var most = 0f;
            game.Yaw = yaw;
            game.Hold(1);
            for (var i = 0; i < 200; i++) most = MathF.Min(most, Right(Feet(game.Run(0.1))));
            Assert.True(most > -1.2f, $"{most}");
            Assert.True((Feet(game) - feet).Length() > 15, $"{(Feet(game) - feet).Length()}");
        }
    }

    /// <summary>What stood about the place where she landed is known for forty metres. Farther on she looks again.</summary>
    [Fact]
    public void FarFromWhereSheLandedSheStillSeesTheTrees()
    {
        var game = Riding();
        Stands(game, 0, 70, 0.5f, 0, 9);
        game.Ride.Feet!.Solids = [];
        var (ahead, _, nearest) = Walks(game, 70);
        Assert.InRange(ahead, 135, 150);
        Assert.True(nearest > OwnNumbers.SolidWide - 0.3f, $"{nearest}");
    }

    /// <summary>The number that turns her head is the one of the jerk under a wild one's rider: between the two there must be no way.</summary>
    [Fact]
    public void HerHeadGoesWhereTheyLook()
    {
        var game = Riding();
        var yaw = game.Ride.Feet!.Yaw;
        game.Yaw = yaw + 40;
        game.Hold().Run(2);
        Assert.Equal(4 + 40 / 58.0, 1 + game.Dragon.Step.Jerks, 0.02);
        game.Yaw = yaw - 100;
        var before = game.Dragon.Step.Jerks;
        game.Run(0.5);
        // Heavy: after half a second she isn't half way round.
        Assert.Equal(before - 0.77, game.Dragon.Step.Jerks, 0.08);
        game.Run(2);
        Assert.Equal(3, 1 + game.Dragon.Step.Jerks, 0.001);
        // Behind her there is nothing for her to see, and in the air she looks where she flies.
        game.Yaw = yaw + 175;
        game.Run(2);
        Assert.Equal(4, 1 + game.Dragon.Step.Jerks, 0.005);
        game.Yaw = yaw + 40;
        game.Run(2);
        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold().Run(8, () => game.Ride.Phase == OwnPhase.Flies);
        game.Run(3);
        // She has come round to where they look, but for the last bit.
        Assert.Equal(4, 1 + game.Dragon.Step.Jerks, 0.03);
        Assert.InRange(game.Dragon.Heads.Min(), 2, 3);
        Assert.InRange(game.Dragon.Heads.Max(), 3, 4);
    }

    [Fact]
    public void JumpAndTheyFlyAndSneakAndTheyLand()
    {
        var game = Riding();
        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold().Run(8, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.InRange(game.Dragon.At.Y, 25, 45);
        Assert.InRange(game.Dragon.Velocity.Length(), 14, 30);
        game.Dragon.Jolts = 0;
        // From there as any flight.
        game.Yaw = HuntWay.YawOf(game.Dragon.Velocity);
        game.Hold(1).Run(6);
        Assert.InRange(game.Dragon.Velocity.Length(), 26, 36);
        Assert.Equal(OwnDragonShows.Flies, game.Views[^1].Phase);
        Assert.True(game.Dragon.Jolts < 75, $"{game.Dragon.Jolts}");

        game.Dragon.Clips.Clear();
        var began = game.Clock;
        game.Hold(1, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(1).Run(30, () => game.Ride.Phase == OwnPhase.Stands);
        output.WriteLine($"down after {game.Clock - began:0.0} s; clips {string.Join(" ", game.Dragon.Clips)}; at most {game.Dragon.Jolts:0} m/s²");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange(game.Clock - began, 8, 20);
        Assert.InRange(Feet(game).Y, -0.3, 0.3);
        // At an angle or straight down, whichever is sooner.
        Assert.Contains(game.Dragon.Clips, c => c is "land_beat" or "land");
        Assert.Contains(game.Poses, p => p is RidePose.LandsFast or RidePose.Lands);
        Assert.True(game.Dragon.Jolts < 90, $"{game.Dragon.Jolts}");
        Assert.True(game.All.Carries(Ann));
        Assert.Empty(game.Lines);
    }

    /// <summary>Each pose of theirs on the ground is the one made for what she does, and begins in the same step as that.</summary>
    [Theory]
    [InlineData(1 / 30.0), InlineData(1 / 15.0)]
    public void HerRiderGoesWithWhatSheDoes(double step)
    {
        var game = Waiting(g => g.Step = step);
        game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        List<(double At, string Clip, RidePose Pose)> seen = [];
        bool Sees(Func<bool> over)
        {
            var now = (game.Clock, game.Dragon.Step.Clip.Name, game.Poses.LastOrDefault());
            if (seen.Count == 0 || (seen[^1].Clip, seen[^1].Pose) != (now.Name, now.Item3)) seen.Add(now);
            return over();
        }

        List<RidePose> Poses(int from) => [.. seen.Skip(from).Select(s => s.Pose).Where((p, i) => i == 0 || p != seen[from + i - 1].Pose)];
        double Began(int from, Func<(double At, string Clip, RidePose Pose), bool> what) => seen.Skip(from).First(what).At;
        game.Prompt!(Ann);
        game.Run(20, () => Sees(() => game.Poses.LastOrDefault() == RidePose.Rides));
        output.WriteLine(string.Join("; ", seen.Select(s => $"{s.At:0.00} {s.Clip} {s.Pose}")));
        // Onto her; with her as she gets up, said before the climb is over so that it follows at once; and upright when she stands.
        Assert.Equal([RidePose.ClimbsOn, RidePose.GetsUp, RidePose.Rides], Poses(seen.FindIndex(s => s.Pose == RidePose.ClimbsOn)));
        Assert.Equal(Began(0, s => s.Clip == "lie_out"), Began(0, s => s.Pose == RidePose.GetsUp));
        Assert.Equal("stand", seen[^1].Clip);

        // Walking and turning is all one.
        var from = seen.Count - 1;
        game.Yaw = game.Ride.Feet!.Yaw;
        game.Hold(1).Run(5, () => Sees(() => false));
        game.Hold(0, 1).Run(5, () => Sees(() => false));
        game.Hold().Run(6, () => Sees(() => game.Ride.Feet!.IsStanding));
        Assert.True(seen.Skip(from).Any(s => s.Clip == "walk") && seen.Skip(from).Any(s => s.Clip.StartsWith("turn_", StringComparison.Ordinal)));
        Assert.Equal([RidePose.Rides], Poses(from));

        // Down with her, and as they change their mind up again: from the same second of it as after the climb, for there is one clip for both.
        from = seen.Count - 1;
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1, () => Sees(() => false));
        game.Hold().Run(6, () => Sees(() => game.Dragon.Step.Clip == OwnGround.LieIn));
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1, () => Sees(() => false));
        var rises = double.NaN;
        game.Hold().Run(20, () => Sees(() =>
        {
            if (double.IsNaN(rises) && seen[^1].Pose == RidePose.GetsUp) rises = game.Ride.Feet!.At;
            return seen[^1].Clip == "stand" && seen.Skip(from).Any(s => s.Clip == "lie_out");
        }));
        output.WriteLine(string.Join("; ", seen.Skip(from).Select(s => $"{s.At:0.00} {s.Clip} {s.Pose}")));
        Assert.Equal([RidePose.Rides, RidePose.LiesDown, RidePose.Lies, RidePose.GetsUp, RidePose.Rides], Poses(from));
        Assert.Equal(Began(from, s => s.Clip == "lie_in"), Began(from, s => s.Pose == RidePose.LiesDown));
        // By her own time: in long steps of a busy server she comes less far than the clock.
        Assert.InRange(rises, OwnNumbers.GetsUpFrom - 1e-6, OwnNumbers.GetsUpFrom + step + 1e-6);
        Assert.Equal(("stand", RidePose.Rides), (seen[^1].Clip, seen[^1].Pose));

        // Flat for the leap, from her crouch until she is up in the air, in one.
        from = seen.Count - 1;
        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1, () => Sees(() => false));
        game.Hold(1).Run(8, () => Sees(() => game.Ride.Phase == OwnPhase.Flies));
        Assert.Equal([RidePose.Rides, RidePose.TakesOff], Poses(from).Take(2));
        Assert.Equal(Began(from, s => s.Clip == "ride_take_off"), Began(from, s => s.Pose == RidePose.TakesOff));
        Assert.Equal([RidePose.TakesOff], seen.Skip(from).Where(s => s.Clip == "ride_rise_up").Select(s => s.Pose).Distinct());
    }

    /// <summary>For a wild one that hunts they are in the air from her leap on, and on the ground as long as she lies, stands or crouches.</summary>
    [Fact]
    public void SheIsUpFromHerLeapOn()
    {
        var game = Waiting(_ => { });
        game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        Assert.False(game.Ride.IsAloft);
        game.Prompt!(Ann);
        game.Run(20, () => game.Ride.IsAloft || game.Poses.LastOrDefault() == RidePose.Rides);
        Assert.False(game.Ride.IsAloft);
        // No wind moves her while she is on her feet: they would slide.
        Assert.False(game.Ride.Drifts);
        List<OwnPart> up = [], down = [];
        bool Sees()
        {
            if (game.Ride.Feet is { } feet && game.Ride.Phase == OwnPhase.Stands) (game.Ride.IsAloft ? up : down).Add(feet.Part);
            return game.Ride.Phase == OwnPhase.Flies;
        }

        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1, Sees);
        game.Hold(1).Run(8, Sees);
        Assert.Equal((OwnPhase.Flies, true, true), (game.Ride.Phase, game.Ride.IsAloft, game.Ride.Drifts));
        output.WriteLine($"on the ground: {string.Join(", ", down.Distinct())}; up: {string.Join(", ", up.Distinct())}");
        Assert.DoesNotContain(OwnPart.Rises, down);
        Assert.All(up, part => Assert.Equal(OwnPart.Rises, part));
    }

    /// <summary>
    /// She is still getting up with them, and something comes in between: they want into the air or down again, or they are off her at once. The pose of getting up is over with that, whether their clip of the climb was
    /// still running or not, and the next time they get on it begins as the first time.
    /// </summary>
    [Theory]
    [InlineData(1 / 30.0, 0.2), InlineData(1 / 30.0, 1.5), InlineData(1 / 15.0, 0.2), InlineData(1 / 15.0, 1.5)]
    public void NothingOfGettingUpStaysWhenSomethingComesInBetween(double step, double after)
    {
        FakeOwn GetsUp(FakeOwn game)
        {
            game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
            game.Run(20, () => game.Ride.Feet is { IsLying: true });
            game.Poses.Clear();
            game.Prompt!(Ann);
            game.Run(20, () => game.Dragon.Step.Clip.Name == "lie_out");
            game.Run(after);
            Assert.Equal(("lie_out", OwnPhase.Stands), (game.Dragon.Step.Clip.Name, game.Ride.Phase));
            Assert.Equal([RidePose.ClimbsOn, RidePose.GetsUp], game.Poses);
            game.Poses.Clear();
            return game;
        }

        // Up into the air: flat for the leap as soon as she crouches, and then as ever.
        var up = GetsUp(Waiting(g => g.Step = step));
        up.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        up.Hold(1).Run(12, () => up.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, up.Ride.Phase);
        up.Run(1);
        output.WriteLine($"up: {string.Join(", ", up.Poses)}");
        Assert.Equal(RidePose.TakesOff, up.Poses[0]);
        Assert.DoesNotContain(up.Poses.Skip(1), p => p is RidePose.TakesOff or RidePose.GetsUp or RidePose.Lies or RidePose.ClimbsOn);

        // Down again.
        var down = GetsUp(Waiting(g => g.Step = step));
        down.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        down.Hold().Run(15, () => down.Ride.Phase == OwnPhase.GetsOff);
        down.Run(0.1);
        output.WriteLine($"down: {string.Join(", ", down.Poses)}");
        Assert.Equal(RidePose.GetsOff, down.Poses[^1]);
        Assert.Equal([RidePose.LiesDown, RidePose.GetsOff], down.Poses.Where(p => p != RidePose.Rides));

        // Off her at once, for they died or left the world: nothing is said of them any more. And on again.
        var off = GetsUp(Waiting(g => g.Step = step));
        off.Trace.Clear();
        off.Throws(RideReason.Forced);
        off.Run(3);
        Assert.Empty(off.Poses);
        Assert.Single(off.Trace, t => t == "ended");
        GetsUp(off);
    }

    /// <summary>With somebody on her back she is quick about it: a short crouch, and her first strokes lead straight into those she flies with.</summary>
    [Fact]
    public void WithARiderSheIsUpQuickly()
    {
        var game = Riding();
        game.Dragon.Clips.Clear();
        var (began, stood) = (game.Clock, game.Dragon.At.Y);
        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold(1).Run(2, () => game.Dragon.At.Y > stood + 0.3f);
        var leaves = game.Clock - began;
        game.Run(8, () => game.Ride.Phase == OwnPhase.Flies);
        var flies = game.Clock - began;
        output.WriteLine($"off the ground after {leaves:0.00} s, flies after {flies:0.00} at {game.Dragon.Velocity.Length():0.0} m/s, {game.Dragon.At.Y - stood:0} m up; {game.Dragon.Jolts:0} m/s²");
        Assert.InRange(leaves, 0.45, 0.85);
        Assert.InRange(flies, 2.9, 3.3);
        Assert.InRange(game.Dragon.Velocity.Length(), 20, 26);
        game.Yaw = HuntWay.YawOf(game.Dragon.Velocity);
        game.Run(0.2);
        Assert.Equal(["ride_take_off", "ride_rise_up", "ride_drive"], game.Dragon.Clips);
    }

    [Fact]
    public void OutOfAStandInTheAirSheComesStraightDown()
    {
        var game = FakeOwn.Flying();
        game.Hold(-1, 0, PlayerInputButtons.Sprint).Run(8);
        Assert.True(game.Ride.Way!.Stands);
        var from = game.Dragon.At;
        game.Hold(-1, 0, PlayerInputButtons.Sprint | PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(-1, 0, PlayerInputButtons.Sprint).Run(40, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(DragonPrey.Flat(game.Dragon.At - from) < 30, $"{DragonPrey.Flat(game.Dragon.At - from)}");
        Assert.Contains("land", game.Dragon.Clips);
        // And stands: they sit up.
        game.Hold().Run(8, () => game.Ride.Feet!.IsStanding);
        Assert.Equal([RidePose.Lands, RidePose.Rides], game.Poses.TakeLast(2));
        Assert.InRange(Feet(game).Y, -0.3, 0.3);
    }

    [Fact]
    public void OnTheWayDownTheyThinkBetterOfIt()
    {
        var game = FakeOwn.Flying();
        game.Hold(1).Run(3);
        game.Hold(1, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(1).Run(5, () => game.Ride.Phase == OwnPhase.Lands);
        Assert.Equal(OwnPhase.Lands, game.Ride.Phase);
        game.Run(0.5);
        game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold(1).Run(5);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.InRange(game.Dragon.Velocity.Length(), 24, 40);
        Assert.True(game.Dragon.Jolts < 90, $"{game.Dragon.Jolts}");
    }

    /// <summary>They are put down exactly where their place has come to by then, whatever the ground is like there and whichever side it is on.</summary>
    [Theory]
    [InlineData("higher"), InlineData("lower"), InlineData("wall"), InlineData("rock")]
    public void TheyArePutDownWhereTheirPlaceHasComeTo(string what)
    {
        var game = Riding();
        var (feet, level) = (Feet(game), HuntWay.Level(game.Ride.Feet!.Yaw));
        var left = feet + Vector3.Transform(ClimbsOffWay.Level(MountSide.Left), level);
        if (what is "higher" or "lower") game.High = (x, z) => FakeOwn.Home.Y + (Vector2.Distance(new((float)(x - FakeOwn.Home.X), (float)(z - FakeOwn.Home.Z)), new(left.X, left.Z)) < 1 ? what == "higher" ? 0.6 : -1.2 : 0);
        if (what == "wall") game.Hidden = (_, to) => Vector2.Distance(new(to.X, to.Z), new(left.X, left.Z)) < 0.5f;
        if (what == "rock") game.Things.Add(new("rock", FakeOwn.World(left - new Vector3(0.6f, 0.2f, 0.6f)), FakeOwn.World(left + new Vector3(0.6f, 1.1f, 0.6f))));
        if (what == "rock") game.Ride.Feet.Solids = [.. game.Things];
        GetsOff(game);
        var since = game.Clock;
        game.Run(12, () => game.Down is not null);
        var at = game.Down!.Value.At;
        Assert.InRange(game.Clock - since, ClimbsOffWay.ClipLasts - 0.1, ClimbsOffWay.ClipLasts + 0.2);
        var way = game.WayOff!;
        Assert.Equal(what is "wall" or "rock" ? MountSide.Right : MountSide.Left, way.Side);
        var stands = feet + Vector3.Transform(way.At(ClimbsOffWay.ClipLasts, new(DragonMeasures.Rider, DragonMeasures.RiderTurn)).Position, level);
        Assert.True(Vector3.Distance(at, stands) < 0.05, $"{at}, and their place is at {stands}");
        Assert.Equal(what switch { "higher" => 0.6, "lower" => -1.2, _ => 0 }, at.Y, 0.05);
        Assert.Equal((OwnPhase.Waits, false), (game.Ride.Phase, game.All.Carries(Ann)));
    }

    // Exercise the registered command with the same rider and dragon used by the movement tests.
    private static Func<EntityId, string> DismountCommand(KilnHarness kiln, FakeOwn game)
    {
        var mod = Stand.Start(kiln);
        var commands = new WarHorseMod();
        var world = new FakeWorld();
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(WarHorseMod).GetField("_herd", hidden)!.SetValue(commands, new Herd(world, world, world, world, world, world, world, null!));
        typeof(WarHorseMod).GetField("_own", hidden)!.SetValue(commands, game.All);
        kiln.As(mod, () => Commands.RegisterAll(commands));
        return player =>
        {
            var result = kiln.RunCommand(CommandSource.ForPlayer(player), "dismount");
            Assert.True(result.Ok, result.Error);
            return string.Join("\n", result.Output);
        };
    }

    [Fact]
    public void DismountCommandStopsTheWalkAndClimbsDownOnlyForTheRider()
    {
        using var kiln = new KilnHarness();
        var game = Riding();
        var dismount = DismountCommand(kiln, game);
        game.Hold(1).Run(2);
        Assert.True(game.Ride.Feet!.IsWalking);
        var onFoot = Texts.Get("en", "ride/on-foot");
        Assert.Contains(onFoot, dismount(Ben));
        Assert.DoesNotContain(onFoot, dismount(Ann));
        game.Run(0.3);
        Assert.True(game.HasActiveSeat);
        dismount(Ann); // Repeating the command must not toggle the request off.
        game.Run(15, () => game.Ride.Phase == OwnPhase.GetsOff);
        Assert.Equal(OwnPhase.GetsOff, game.Ride.Phase);
        Assert.True(game.HasActiveSeat);
        game.Run(8, () => game.Ride.Phase == OwnPhase.Waits);
        Assert.Equal((OwnPhase.Waits, false), (game.Ride.Phase, game.HasActiveSeat));
        Assert.NotNull(game.Down);
        Assert.Contains(onFoot, dismount(Ann));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DismountCommandLandsBeforeClimbingOffAndRespectsCancellation(bool cancel)
    {
        using var kiln = new KilnHarness();
        var game = FakeOwn.Flying();
        var dismount = DismountCommand(kiln, game);
        game.Hold(1).Run(3);
        dismount(Ann);
        game.Run(15, () => game.Ride.Phase == OwnPhase.Lands);
        Assert.Equal(OwnPhase.Lands, game.Ride.Phase);
        Assert.True(game.HasActiveSeat);
        Assert.Null(game.Down);
        if (cancel)
        {
            game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.1);
            game.Hold(1).Run(5);
            Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
            game.Hold(1, 0, PlayerInputButtons.Sneak).Run(0.1);
        }
        game.Hold().Run(35, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(game.HasActiveSeat);
        game.Run(15);
        Assert.Equal(cancel ? OwnPhase.Stands : OwnPhase.Waits, game.Ride.Phase);
        Assert.Equal(cancel, game.HasActiveSeat);
    }

    [Fact]
    public void DismountCommandDuringTakeoffReportsBusyAndKeepsTheSeat()
    {
        using var kiln = new KilnHarness();
        var game = Riding();
        var dismount = DismountCommand(kiln, game);
        game.Hold(keys: PlayerInputButtons.Jump).Run(0.1);
        game.Hold().Run(4, () => game.Ride.Feet?.Part == OwnPart.Rises);
        Assert.Equal(OwnPart.Rises, game.Ride.Feet!.Part);
        Assert.Contains(Texts.Get("en", "own-dragon/busy"), dismount(Ann));
        game.Hold(1).Run(15);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.True(game.HasActiveSeat);
    }

    [Fact]
    public void DismountCommandCannotForceAnUnsafeLandingOrAffectTheNextOne()
    {
        using var kiln = new KilnHarness();
        var game = FakeOwn.Flying();
        var dismount = DismountCommand(kiln, game);
        game.Water = _ => true;
        game.Hold(1).Run(3);
        dismount(Ann);
        game.Run(40, () => game.Lines.Count > 0);
        Assert.Equal("own-dragon/cant-land", Assert.Single(game.Lines));
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.True(game.HasActiveSeat);
        game.Water = _ => false;
        game.Hold(1, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(35, () => game.Ride.Phase == OwnPhase.Stands);
        game.Run(15);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(game.HasActiveSeat);
    }

    /// <summary>Sneak, and she lies down for them.</summary>
    private static void GetsOff(FakeOwn game)
    {
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(12, () => game.Ride.Phase == OwnPhase.GetsOff);
        Assert.Equal(OwnPhase.GetsOff, game.Ride.Phase);
    }

    /// <summary>A wall on both sides of her neck, or nobody who can lead them: they are off where they sit, at once, rather than put into the wall.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void WhereNobodyCanStandBesideHerTheyAreOffWhereTheySit(bool walls)
    {
        var game = Riding();
        if (walls) game.Hidden = (from, to) => (from - to).Length() < 5;
        else game.LeadsOff = false;
        GetsOff(game);
        game.Run(0.3);
        Assert.Equal((OwnPhase.Waits, false, null), (game.Ride.Phase, game.All.Carries(Ann), game.Down));
        Assert.Equal(["no way off", "let go", "ended"], game.Trace.TakeLast(3));
        // She stays with them, and they get on again.
        game.Hidden = null;
        game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        game.Prompt!(Ann);
        Assert.Equal(OwnPhase.Stands, game.Run(8, () => game.Ride.Phase == OwnPhase.Stands).Ride.Phase);
    }

    /// <summary>Somebody digs the ground away beside her while they climb down, or builds a wall there.</summary>
    [Theory]
    [InlineData("dug"), InlineData("raised"), InlineData("wall")]
    public void TheLandChangesWhileTheyClimbDown(string what)
    {
        var game = Riding();
        var (feet, level) = (Feet(game), HuntWay.Level(game.Ride.Feet!.Yaw));
        GetsOff(game);
        game.Run(1);
        Assert.Equal(MountSide.Left, game.WayOff!.Side);
        var left = feet + Vector3.Transform(ClimbsOffWay.Level(MountSide.Left), level);
        if (what == "wall") game.Hidden = (_, to) => Vector2.Distance(new(to.X, to.Z), new(left.X, left.Z)) < 0.5f;
        else game.High = (x, z) => FakeOwn.Home.Y + (Vector2.Distance(new((float)(x - FakeOwn.Home.X), (float)(z - FakeOwn.Home.Z)), new(left.X, left.Z)) < 1 ? what == "dug" ? -1.5 : 0.5 : 0);
        game.Run(12, () => game.Down is not null);
        var stands = feet + Vector3.Transform(ClimbsOffWay.Level(what == "wall" ? MountSide.Right : MountSide.Left), level) + Vector3.UnitY * (what switch { "dug" => -1.5f, "raised" => 0.5f, _ => 0 });
        Assert.True(Vector3.Distance(game.Down!.Value.At, stands) < 0.05, $"{game.Down.Value.At} for {stands}");
    }

    /// <summary>Whatever ends it in the middle of the way down: whoever is still in the game stands beside her, once, nobody is carried any more, and nothing of it is left.</summary>
    [Theory]
    [InlineData("sent home"), InlineData("stopped"), InlineData("died"), InlineData("left"), InlineData("body gone")]
    public void TheWayDownBreaksOff(string how)
    {
        var game = Riding();
        var (her, feet, level) = (game.Dragon, Feet(game), HuntWay.Level(game.Ride.Feet!.Yaw));
        GetsOff(game);
        game.Run(1);
        switch (how)
        {
            case "sent home": game.All.Stop(Ann); break;
            case "stopped": game.All.Reset(); break;
            case "died": game.Throws(RideReason.Stale); break;
            case "left": game.Throws(RideReason.Disconnected); break;
            case "body gone": her.Gone = true; break;
        }
        if (how != "stopped") game.Run(3);
        Assert.False(game.All.Carries(Ann));
        if (how is "died" or "left") Assert.Equal((OwnPhase.Waits, null, 0), (game.Ride.Phase, game.Down, game.Trace.Count(t => t is "put down" or "let go")));
        else
        {
            Assert.True(Vector3.Distance(game.Down!.Value.At, feet + Vector3.Transform(ClimbsOffWay.Level(MountSide.Left), level)) < 0.05, $"{game.Down.Value.At}");
            Assert.Equal((1, 0), (game.Trace.Count(t => t == "put down"), game.Trace.Count(t => t == "let go")));
        }
        Assert.Equal(1, game.Trace.Count(t => t == "ended"));
    }

    /// <summary>The game doesn't move them, for something else moves them just then: nobody stays tied to her, whether she waits there or flies off.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void WhomTheGameDoesNotMoveIsLetGoOnceMore(bool sent)
    {
        var game = Riding();
        game.Stays = 1;
        GetsOff(game);
        game.Run(1);
        if (sent) game.All.Stop(Ann);
        game.Run(6, () => game.Trace.Contains("let go"));
        Assert.Equal(["put down", "let go"], game.Trace.Where(t => t is "put down" or "let go"));
        Assert.False(game.All.Carries(Ann));
    }

    /// <summary>If the seat stays active even after the first retry, she keeps letting go until Kiln ends it — unless they get right back on the same seat.</summary>
    [Fact]
    public void WhomTheGameKeepsHoldingIsLetGoUntilKilnEndsTheSeat()
    {
        var game = Riding();
        game.Stays = 2;
        GetsOff(game);
        game.Run(12, () => game.Ride.Phase == OwnPhase.Waits);
        game.Run(5);
        Assert.Equal(["put down", "let go", "let go"], game.Trace.Where(t => t is "put down" or "let go"));
        Assert.False(game.HasActiveSeat);

        var remount = Riding();
        remount.Stays = 2;
        GetsOff(remount);
        remount.Run(12, () => remount.Ride.Phase == OwnPhase.Waits);
        Assert.True(remount.HasActiveSeat);
        remount.AnnAt = Feet(remount) + new Vector3(-4, 0, 3);
        remount.Run(0.5, () => remount.Prompt is not null);
        remount.Prompt!(Ann);
        remount.Run(5);
        Assert.Equal(OwnPhase.Stands, remount.Ride.Phase);
        Assert.True(remount.HasActiveSeat);
        Assert.Equal(["put down"], remount.Trace.Where(t => t is "put down" or "let go"));
    }

    [Fact]
    public void TheyGetOffBesideHerAndSheWaits()
    {
        var game = Riding();
        var (feet, yaw) = (Feet(game), game.Ride.Feet!.Yaw);
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(12, () => game.Down is not null);
        // On her left, with their face to her neck, which lies to her left: where the last picture of their clip has them.
        var (at, looks) = game.Down!.Value;
        var off = Vector3.Transform(at - feet, Quaternion.Conjugate(HuntWay.Level(yaw)));
        Assert.Equal(-1.515, off.X, 0.05);
        Assert.Equal(2.94, off.Z, 0.05);
        Assert.InRange(at.Y, -0.1, 0.1);
        Assert.Equal(40.4, HuntWay.Off(yaw, (float)looks), 1.0);
        // She lies down first, and the climb down begins in the last picture of that: any other pose in between would hold it up.
        Assert.Equal((RidePose.GetsOff, RidePose.LiesDown), (game.Poses[^1], game.Poses[game.Poses.IndexOf(RidePose.GetsOff) - 1]));
        Assert.Equal((OwnPhase.Waits, false), (game.Ride.Phase, game.All.Carries(Ann)));
        Assert.Equal(OwnDragonView.Nothing, game.Views[^1]);
        Assert.Null(game.Dragon.Lease);
        game.Run(3);
        // She lies there as long as they are near, and they can get on again.
        Assert.True(game.Ride.Feet.IsLying);
        game.Prompt!(Ann);
        game.Run(10, () => game.Ride.Feet!.IsStanding);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        // Sneak with Jump is off at once.
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(0, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.1);
        Assert.Equal((OwnPhase.Waits, false), (game.Ride.Phase, game.All.Carries(Ann)));
        Assert.Contains("let go", game.Trace);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeftAloneSheFliesHome(bool borrowed)
    {
        FakeOwn game;
        if (borrowed)
        {
            game = new FakeOwn();
            Assert.True(game.All.Begin(Ann, "a").Ok);
            game.Run(5, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
            var ground = game.Dragon.Feet.Y - 40;
            game.High = (_, _) => FakeOwn.Home.Y + ground;
            game.Hold().Run(3);
            game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
            game.Hold().Run(60, () => game.Ride.Phase == OwnPhase.Stands);
            game.Run(4);
            game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
            game.Hold().Run(15, () => game.Ride.Phase == OwnPhase.Waits);
            game.AnnAt = Feet(game) + new Vector3(25, 0, 0);
            game.Run(10, () => game.Ride.Feet!.IsStanding);
            game.AnnAt = Feet(game) + new Vector3(200, 0, 0);
        }
        else
        {
            game = Waiting(g => g.Rule.MountsGoHomeByThemselves = false);
            // While her owner is in the game, OwnRide alone does not cut off a waiting owned dragon at 80 m / 5 s.
            game.AnnAt = Feet(game) + new Vector3(200, 0, 0);
            game.Run(OwnNumbers.AloneFor + 2);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None), (game.Ride.Phase, game.Ride.End));
            Assert.Empty(game.Lines);
            // Missing player still cleans up even with automatic return off.
            game.TooFar = true;
        }
        var dragon = game.Dragon;
        var startY = dragon.At.Y;
        game.Run(OwnNumbers.AloneFor + 1);
        Assert.Equal((OwnEnd.Alone, "own-dragon/flies-home"), (game.Ride.End, Assert.Single(game.Lines)));
        game.Run(8);
        Assert.True(dragon.At.Y > startY + 20 && !dragon.Gone, $"{dragon.At.Y} vs {startY}");
        game.Run(OwnNumbers.LeavesFor + 5);
        Assert.Equal((0, true), (game.All.Out, dragon.Gone));
        Assert.Null(game.Prompt);
        if (borrowed) return;
        // And they can call her again.
        (game.TooFar, game.AnnAt) = (false, default);
        Assert.True(game.All.CardOf(Ann)!.Calls);
        Assert.True(game.All.Call(Ann).Ok);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void WaitingOwnedDragonStillCleansUpWhenBodyOrWorldIsLost(int how)
    {
        var game = Waiting(g => g.Rule.MountsGoHomeByThemselves = false);
        var dragon = game.Dragon;
        if (how == 0) dragon.Gone = true;
        else if (how == 1) dragon.Awake = false;
        else game.All.Reset();
        game.Run(OwnRide.AsleepMost + 1);
        Assert.Equal((0, true), (game.All.Out, dragon.Gone));
        Assert.Null(game.Prompt);
    }

    [Theory]
    [InlineData(30f, 160f)]
    [InlineData(-30f, -160f)]
    public void FarAboveOrBelowSheStandsUpAndEventuallyFliesHome(float bluff, float high)
    {
        var game = Waiting();
        var host = new HomeReturnTests.DragonReturnHost(game, Ann);
        var hr = new HomeReturn(host);
        var feet = Feet(game);
        game.AnnAt = feet + new Vector3(-5, 0, 2);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        Assert.True(game.Ride.Feet!.IsLying);

        // Climbing 30 m above or below (only 5 m across on the map) makes her rise instead of waiting lain down.
        game.AnnAt = feet + new Vector3(5, bluff, 0);
        HomeReturnTests.StepBoth(game, hr, 6);
        Assert.Equal((OwnPhase.Waits, false), (game.Ride.Phase, game.Ride.Feet!.IsLying));

        // 90 m vertically is still within the default 150 m return distance: she stays waiting past the old 5 s timer.
        game.AnnAt = feet + new Vector3(5, MathF.Sign(high) * 90f, 0);
        HomeReturnTests.StepBoth(game, hr, OwnNumbers.AloneFor + 5);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None), (game.Ride.Phase, game.Ride.End));
        Assert.Empty(game.Lines);
        Assert.Empty(host.Told);

        // Beyond the configured 150 m vertically, HomeReturn sends her home after the configured delay.
        game.AnnAt = feet + new Vector3(5, high, 0);
        HomeReturnTests.StepBoth(game, hr, OwnNumbers.AloneFor + 5);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None), (game.Ride.Phase, game.Ride.End));
        HomeReturnTests.StepBoth(game, hr, game.Rule.ReturnDelaySeconds - OwnNumbers.AloneFor - 3);
        Assert.Equal((OwnPhase.Goes, OwnEnd.Sent), (game.Ride.Phase, game.Ride.End));
        Assert.Equal("care/went-home", Assert.Single(host.Told).Reply.Key);
        Assert.Empty(game.Lines);
    }

    [Fact]
    public void CalledFromFarAwaySheComesAfterThem()
    {
        var game = Waiting();
        Assert.Equal("own-dragon/coming", game.All.Call(Ann) is var near && DragonPrey.Flat(Feet(game)) > OwnNumbers.ComesFrom ? near.Key : "own-dragon/coming");
        game.Run(90, () => game.Ride.Phase == OwnPhase.Waits);
        game.AnnAt = Feet(game) + new Vector3(10, 0, 0);
        Assert.True(game.All.IsBeside(Ann));
        Assert.Equal("own-dragon/here", game.All.Call(Ann).Key);
        // Away from her, and called again: the same one flies over.
        var dragon = game.Dragon;
        game.AnnAt = Feet(game) + new Vector3(70, 0, 40);
        Assert.Equal("own-dragon/coming", game.All.Call(Ann).Key);
        game.Run(120, () => game.Ride.Phase == OwnPhase.Waits);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        Assert.Same(dragon, game.Dragon);
        Assert.InRange(DragonPrey.Flat(Feet(game) - game.AnnAt), 12, 45);
        // Sent home and called back before she has gone.
        Assert.Equal("own-dragon/home", game.All.Home(Ann).Key);
        game.Run(8);
        Assert.Equal("own-dragon/coming", game.All.Call(Ann).Key);
        game.Run(120, () => game.Ride.Phase == OwnPhase.Waits);
        Assert.Same(dragon, game.Dragon);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
    }

    [Fact]
    public void CareOnSwitchingMountsRecoversEvenWhenTheSameDragonTurnsBack()
    {
        var game = Waiting(g => g.Rule.MountsNeedCare = true);
        var dragon = game.Stalls[Ann].Chosen!;
        dragon.Care = new() { Food = 0.1, Water = 0.2, Rested = 0.7 };
        game.All.HorseCalled(Ann);
        game.Run(4);
        Assert.True(game.All.Call(Ann).Ok);
        Assert.Equal(new CareSnapshot(0.4, 0.4, 0.7), dragon.Care.ToNeeds().Snapshot);
        Assert.Equal(0.94, game.Ride.CareNow.Strength, 1e-9);
    }

    [Fact]
    public void OnlyWhoHasOneCanCallHerAndTheirHorseSendsHerHome()
    {
        var game = Waiting();
        Assert.True(game.All.CardOf(Ann)!.Calls && game.All.CardOf(Ben) is null);
        Assert.Equal("own-dragon/none", game.All.Call(Ben).Key);
        // Their horse is called: she flies home, and the window opens on the horse.
        game.All.HorseCalled(Ann);
        Assert.False(game.All.CardOf(Ann)!.Calls);
        Assert.Equal(OwnEnd.Sent, game.Ride.End);
        game.Run(20);
        Assert.Equal(0, game.All.Out);
        // One is all they can have, until they set her free.
        Assert.Equal("own-dragon/full", game.All.Give(Ann, "").Key);
        Assert.Equal("own-dragon/full", game.All.MayTame(Ann)!.Value.Key);
        Assert.Null(game.All.MayTame(Ben));
        Assert.Equal("own-dragon/free", game.All.Free(Ann).Key);
        Assert.Equal("own-dragon/none", game.All.Free(Ann).Key);
        Assert.Null(game.All.MayTame(Ann));
        game.Roof = true;
        game.All.Give(Ann, "");
        Assert.Equal("own-dragon/no-sky", game.All.Call(Ann).Key);
    }

    [Fact]
    public void AmongTreesSheComesDownIntoTheClearing()
    {
        // A wood with one clearing, 25 m off, hardly bigger than she is: no way in along the ground, but open sky over it.
        Vector3 clearing = new(18, 0, 18);
        var game = Called(g =>
        {
            for (var x = -140; x <= 140; x += 8)
                for (var z = -140; z <= 140; z += 8)
                    if ((new Vector3(x, 0, z) - clearing).Length() > 16 * DragonNumbers.MadeAt) g.Things.Add(new("tree", FakeOwn.World(new(x - 1, 0, z - 1)), FakeOwn.World(new(x + 1, 16, z + 1))));
        });
        game.Run(90, () => game.All.RideOf(Ann)?.Phase is null or OwnPhase.Waits);
        output.WriteLine($"{game.Clock:0} s, {Feet(game)}, {string.Join(" ", game.Dragon.Clips)}; {string.Join(" / ", game.Trace)}");
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        Assert.True((Feet(game) - clearing).Length() < 8, $"{Feet(game)}");
        Assert.Contains("land", game.Dragon.Clips);
        Assert.DoesNotContain("land_beat", game.Dragon.Clips);
        // And up again out of it.
        game.All.Home(Ann);
        game.Run(8);
        Assert.InRange(game.Dragon.At.Y, 25, 90);
    }

    [Fact]
    public void WhereThereIsNoRoomSheGivesUpAndSaysSo()
    {
        var game = Called(g => g.Water = _ => true);
        game.Run(20);
        Assert.Equal("own-dragon/no-room", Assert.Single(game.Lines));
        game.Run(OwnNumbers.CirclesFor, () => game.Lines.Count > 1);
        Assert.Equal(["own-dragon/no-room", "own-dragon/gave-up"], game.Lines);
        Assert.Equal(OwnEnd.NoRoom, game.Ride.End);
        game.Run(20);
        Assert.Equal((0, false), (game.All.Out, game.There));
    }

    [Fact]
    public void OnAHillsideSheStandsWithIt()
    {
        // Eight degrees up along X.
        var game = Waiting(g => g.High = (x, _) => 200 + (x - FakeOwn.Home.X) * 0.14);
        Assert.Equal((Feet(game).X * 0.14f), Feet(game).Y, 0.5f);
        game.Run(6);
        var up = Vector3.Transform(Vector3.UnitY, game.Dragon.Attitude);
        Assert.InRange(MathF.Acos(up.Y) * 180 / MathF.PI, 5, 11);
        Assert.True(up.X < 0);
    }

    [Fact]
    public void WhoeverIsTakenOffHerOnTheGroundLeavesHerWaiting()
    {
        var game = Riding();
        game.Throws(RideReason.Forced);
        game.Run(0.2);
        Assert.Equal((OwnPhase.Waits, false), (game.Ride.Phase, game.All.Carries(Ann)));
        Assert.Equal(OwnDragonView.Nothing, game.Views[^1]);
        // No seat for them: they read it, and can try again.
        game.SeatTakes = null;
        game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        game.Prompt!(Ann);
        game.Run(OwnNumbers.BoardsMost + 2);
        Assert.Equal((OwnPhase.Waits, "own-dragon/no-hold"), (game.Ride.Phase, game.Lines[^1]));
        Assert.NotNull(game.Prompt);
        Assert.DoesNotContain("back", game.Trace);
        // The server stops: nothing stays.
        game.All.Reset();
        Assert.Equal((0, false), (game.All.Out, game.There));
        Assert.Null(game.Prompt);
    }

    // ---- how big she is
    [Theory]
    [InlineData(60)]
    [InlineData(80)]
    [InlineData(120)]
    public void OneOfAnotherSizeDoesAllThatSheDoes(int percent)
    {
        var size = percent / 100f;
        var game = Riding(g => Assert.True(g.All.Resize($"{percent}").Ok));
        Assert.Equal(size, game.Dragon.Size);
        Assert.InRange(Feet(game).Y, -0.3, 0.3);
        Assert.True(game.Dragon.Lowest > -0.5, $"{game.Dragon.Lowest}");
        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold().Run(8, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        // As fast as any.
        game.Yaw = HuntWay.YawOf(game.Dragon.Velocity);
        game.Hold(1).Run(6);
        Assert.InRange(game.Dragon.Velocity.Length(), 26, 36);
        game.Hold(1, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(1).Run(30, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        game.Hold().Run(6);
        Assert.InRange(Feet(game).Y, -0.3, 0.3);
        Assert.True(game.Dragon.Lowest > -0.5, $"{game.Dragon.Lowest}");
        Assert.True(game.Dragon.Jolts < 90, $"{game.Dragon.Jolts}");
        var (feet, yaw) = (Feet(game), game.Ride.Feet!.Yaw);
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(12, () => game.Down is not null);
        // Beside her still: as far from her as she is big.
        var off = Vector3.Transform(game.Down!.Value.At - feet, Quaternion.Conjugate(HuntWay.Level(yaw))) / size;
        Assert.Equal(-1.515, off.X, 0.05);
        Assert.Equal(2.94, off.Z, 0.05);
        Assert.InRange(game.Down.Value.At.Y, -0.1, 0.1);
        Assert.Empty(game.Lines);
    }

    [Fact]
    public void HerSizeChangesUnderHerRiderAndOnTheWing()
    {
        var game = Riding(g => g.Seen());
        var asked = game.Camera!.Asked;
        game.Run(2);
        var (feet, far) = (Feet(game), asked[^1].View!.Profile!.Distance);
        game.Trace.Clear();
        Assert.Equal((true, "own-dragon/size", 60), game.All.Resize("60%") is var said ? (said.Ok, said.Key, (int)said.Args[0]!) : default);
        Assert.Equal("sized 0.6 with the seat", Assert.Single(game.Trace, t => t.StartsWith("sized", StringComparison.Ordinal)));
        game.Run(3);
        Assert.True((Feet(game) - feet).Length() < 0.3f, $"{feet} -> {Feet(game)}");
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        // Their view goes nearer, once.
        Assert.Equal(["set", "update"], asked.Select(a => a.What));
        Assert.Equal(far * 0.6f, asked[^1].View!.Profile!.Distance, 0.01f);

        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold(1).Run(12, () => game.Ride.Phase == OwnPhase.Flies);
        game.Run(3);
        var at = Feet(game);
        Assert.True(game.All.Resize("120").Ok);
        Assert.True((Feet(game) - at).Length() < 0.01f);
        game.Run(3);
        Assert.Equal((OwnPhase.Flies, 1.2f), (game.Ride.Phase, game.Dragon.Size));
        // The settings page does the same, and the same number again does nothing.
        game.Rule.DragonSize = 90;
        game.Run(0.1);
        game.All.Resize("90");
        Assert.Equal(["sized 0.6 with the seat", "sized 1.2 with the seat", "sized 0.9 with the seat"], game.Trace.Where(t => t.StartsWith("sized", StringComparison.Ordinal)));
        Assert.True(game.All.Resize("120").Ok);
        game.Run(1);
        Assert.True(game.Dragon.Jolts < 90, $"{game.Dragon.Jolts}");
        Assert.Equal(far * 1.2f, asked[^1].View!.Profile!.Distance, 0.01f);
        Assert.True(game.All.Carries(Ann));
    }

    [Fact]
    public void ASmallerOneLandsWhereABigOneFindsNoRoom()
    {
        // A wood without an end, with one clearing beside them.
        Vector3 clearing = new(18, 0, 18);
        Assert.Null(Lands(120));
        Assert.True((Lands(60)!.Value - clearing).Length() < 8);

        Vector3? Lands(int percent)
        {
            var game = Called(g =>
            {
                Assert.True(g.All.Resize($"{percent}").Ok);
                for (var x = -138; x <= 138; x += 6)
                    for (var z = -138; z <= 138; z += 6)
                        if ((new Vector3(x, 0, z) - clearing).Length() > 7) g.Things.Add(new("tree", FakeOwn.World(new(x - 1.8f, 0, z - 1.8f)), FakeOwn.World(new(x + 1.8f, 16, z + 1.8f))));
            });
            game.Run(60, () => game.All.RideOf(Ann)?.Phase is null or OwnPhase.Waits);
            output.WriteLine($"{percent}: {game.All.RideOf(Ann)?.Phase}, {string.Join(" ", game.Lines)}");
            return game.All.RideOf(Ann)?.Phase == OwnPhase.Waits ? Feet(game) : null;
        }
    }

    [Fact]
    public void HerSizeIsSaidAndHasItsBounds()
    {
        var game = new FakeOwn();
        foreach (var (asks, ok, percent) in new[] { ("", true, 100), ("59", false, 0), ("121", false, 0), ("big", false, 0), ("-70", false, 0), ("70 %", true, 70), (" ", true, 70), ("100", true, 100) })
        {
            var said = game.All.Resize(asks);
            Assert.Equal((ok, ok ? "own-dragon/size" : "own-dragon/sizes"), (said.Ok, said.Key));
            Assert.Equal(ok ? [percent] : [60, 120], said.Args.Cast<int>());
            if (ok) Assert.Equal(percent, game.Rule.DragonSize);
        }
        Assert.Equal(100, new HorseSettings().Dragons.TamedDragonSize);
    }

    [Fact]
    public void HerRidersPlaceGoesWithHerSize()
    {
        var (made, small) = (DragonSeats.SeatOn(default), DragonSeats.SeatOn(default, 0.6f));
        Assert.Equal(made.Offset.Position * 0.6f, small.Offset.Position);
        var (rest, smallRest) = (made.Slot!.Value.Rest!.Value, small.Slot!.Value.Rest!.Value);
        Assert.Equal(rest.Position * 0.6f, smallRest.Position);
        Assert.Equal((made.Offset.Orientation, rest.Orientation, made.Slot.Value.Name), (small.Offset.Orientation, smallRest.Orientation, small.Slot.Value.Name));
    }

    /// <summary>Asked for once as they come onto her back, wherever that is; ours over every landing and every flight; given back once, when they are off.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheirViewStaysOursUntilTheyAreOff(bool inTheAir)
    {
        var game = new FakeOwn().Seen();
        var asked = game.Camera!.Asked;
        void All(double seconds, Func<bool>? until = null) => game.Run(seconds, () =>
        {
            // Not a step in which it isn't ours while they sit on her.
            Assert.True(!game.All.Carries(Ann) || !game.Trace.Contains("begins") || game.Eyes!.Holds(Ann), $"{game.Clock:0.0} s, {game.All.RideOf(Ann)?.Phase}");
            return until?.Invoke() == true;
        });

        if (inTheAir)
        {
            Assert.True(game.All.Begin(Ann, "").Ok);
            All(5, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
        }
        else
        {
            game.All.Give(Ann, "");
            game.All.Call(Ann);
            All(90, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Waits);
            game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
            All(12, () => game.Ride.Feet!.IsLying);
            // She came and landed and lay down, and nobody has touched their view.
            Assert.Empty(asked);
            game.Prompt!(Ann);
            All(20, () => game.Ride.Phase == OwnPhase.Stands && game.Ride.Feet!.IsStanding);
            game.Hold(0, 0, PlayerInputButtons.Jump);
            All(0.1);
            game.Hold();
            All(10, () => game.Ride.Phase == OwnPhase.Flies);
        }
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Equal("set", Assert.Single(asked).What);
        var turns = asked[0].View!.Profile!.RotationMode;

        // Down, up again and down once more, for longer than one lease lasts.
        for (var i = 0; i < 2; i++)
        {
            game.Hold(1);
            All(40);
            game.Hold(1, 0, PlayerInputButtons.Sneak);
            All(0.1);
            game.Hold();
            All(30, () => game.Ride.Phase == OwnPhase.Stands);
            Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
            All(8);
            if (i > 0) break;
            game.Hold(0, 0, PlayerInputButtons.Jump);
            All(0.1);
            game.Hold();
            All(10, () => game.Ride.Phase == OwnPhase.Flies);
        }
        Assert.True(asked.Count > 1);
        Assert.All(asked.Skip(1), a => Assert.Equal("update", a.What));
        Assert.All(asked, a => Assert.Equal(turns, a.View!.Profile!.RotationMode));
        // Never so long without a word that the game takes it back by itself.
        Assert.All(asked.Zip(asked.Skip(1)), a => Assert.InRange(a.Second.At - a.First.At, 0, 100));

        game.Hold(0, 0, PlayerInputButtons.Sneak);
        All(0.1);
        game.Hold();
        All(12, () => game.Down is not null);
        Assert.NotNull(game.Down);
        game.Run(1);
        Assert.Equal("end", asked[^1].What);
        Assert.Single(asked, a => a.What == "end");
        Assert.False(game.Eyes!.Holds(Ann));

        // And on again: a new one.
        game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        game.Prompt!(Ann);
        game.Run(10, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(["set", "end", "set"], asked.Select(a => a.What).Where(w => w != "update"));
        Assert.True(game.Eyes.Holds(Ann));
        Assert.DoesNotContain(game.Camera.Lines, l => l.Contains("camera", StringComparison.Ordinal));
        // She is sent home under them: theirs again.
        game.All.Stop(Ann);
        game.Run(1);
        Assert.False(game.Eyes.Holds(Ann));
    }

    [Fact]
    public void OnABusyServerSheLandsToo()
    {
        var game = new FakeOwn { Step = 0.12 };
        game.All.Give(Ann, "");
        game.All.Call(Ann);
        game.Run(150, () => game.Ride.Phase == OwnPhase.Waits);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        Assert.InRange(Feet(game).Y, -0.5, 0.5);
        Assert.True(game.Dragon.Lowest > -1, $"{game.Dragon.Lowest}");
    }

    [Fact]
    public void TheNoteOfWhoseSheIsOutlivesOtherVersions()
    {
        var stall = new DragonStall();
        var one = stall.Take("a", DragonGifts.Deal(7), new(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(stall.Calls && stall.Full && stall.Chosen == one);
        var text = System.Text.Json.JsonSerializer.Serialize(stall);
        Assert.Contains("\"Color\":\"a\"", text);
        // What a later version adds stays, and one of a kind that this version doesn't know isn't called.
        var later = System.Text.Json.JsonSerializer.Deserialize<DragonStall>(text.Replace("\"Color\":\"a\"", "\"Color\":\"z\",\"Hunger\":3", StringComparison.Ordinal))!;
        Assert.Null(later.Chosen);
        Assert.True(later.Full);
        Assert.Contains("\"Hunger\":3", System.Text.Json.JsonSerializer.Serialize(later));
        Assert.Equal(DragonGifts.Deal(7), one.Gifts);
        Assert.NotEqual(DragonGifts.Deal(8), one.Gifts);
    }

    [Fact]
    public void TheRoostStaysEmptyUntilTheDepartingDragonHasActuallyGone()
    {
        var game = Waiting(g => g.Rule.MountsNeedCare = true);
        var dragon = game.Stalls[Ann].Chosen!;
        dragon.HomePlace = Guid.NewGuid();
        Assert.True(game.All.Home(Ann).Ok);
        game.Run(4);
        Assert.False(game.Ride.Serves);
        Assert.False(game.Ride.Over);
        Assert.True(game.All.AwayFromRoost(dragon.Id));
        game.Run(30);
        Assert.False(game.All.AwayFromRoost(dragon.Id));
    }

    [Fact]
    public void SheNeverRestsAtHomeWhileClimbingFightingOrFlying()
    {
        var game = Waiting(g => g.Rule.MountsNeedCare = true);
        Assert.True(DragonHome.MayRest(game.Ride));

        // Fighting beside owner -> MayRest is false.
        game.Ride.Beside.Heard(new EntityId(999), hurtOwner: true, ownerSneaks: false, defendsOwner: true, GuardTarget.Hostile, 10, 5);
        Assert.True(game.Ride.Beside.IsFighting);
        Assert.False(DragonHome.MayRest(game.Ride));
        game.Ride.Beside.Stop();
        Assert.True(DragonHome.MayRest(game.Ride));

        // Climbing on / carrying / flying -> MayRest is false.
        var riding = Riding();
        Assert.False(DragonHome.MayRest(riding.Ride));
    }

    [Fact]
    public void AnAmbientDragonFacesTheTroughAndLeavesAGoneBodyAlone()
    {
        var game = new FakeOwn();
        EntityId id = new(101);
        var body = game.Bodies[id] = new() { Looks = "b" };
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1);
        var order = new DragonOrder(Vector3.Zero, turn, 0, 0);
        var step = new DragonStep(order, OwnGround.Stand, true, 0, 0, 0, [], []);
        LiveOwnDragons.ShowAmbientStep(game, id, step);
        Assert.Equal(turn, body.Told?.Attitude);
        Assert.Equal(OwnGround.Stand, body.Step.Clip);
        body.Gone = true;
        LiveOwnDragons.ShowAmbientStep(game, id, step with { Order = order with { Velocity = Vector3.UnitY } });
        Assert.Equal(1, body.Orders);
    }

    [Fact]
    public void ADragonToldToStayLiesDownEvenWhenHerOwnerIsFartherAway()
    {
        var game = Waiting(g => g.Rule.MountsNeedCare = true);
        game.AnnAt = Feet(game) + new Vector3(-20, 0, 2);
        game.Ride.OrderBeside(true);
        game.Run(3);
        Assert.False(game.Ride.Feet!.IsLying);
        game.RestingBody = game.Ride.Body;
        game.Run(12, () => game.Ride.Feet!.IsLying);
        Assert.True(game.Ride.Feet!.IsLying);
        game.Ride.OrderBeside(false);
        game.Run(8);
        Assert.False(game.Ride.Feet!.IsLying);
    }

    [Fact]
    public void WaitingDragonPlaysLowDrinkSequenceFacingOpenWaterAndAbortsCleanlyWhenCalled()
    {
        var game = Waiting(g => g.Rule.MountsNeedCare = true);
        game.AnnAt = Feet(game) + new Vector3(-20, 0, 2);
        // Start lying down on Stay, with open water 90 degrees off her current heading -> must stand up, turn to face water, then play drink_low_in -> drink_low -> drink_low_out -> stand.
        game.Ride.OrderBeside(true);
        game.RestingBody = game.Ride.Body;
        game.Run(12, () => game.Ride.Feet!.IsLying);
        Assert.True(game.Ride.Feet!.IsLying);
        var waterYaw = (double)game.Ride.Feet!.Yaw + 90.0;

        game.Dragon.Clips.Clear();
        game.RestingBody = EntityId.None;
        game.LowDrinkTarget = (game.Ride.Body, waterYaw);
        game.Run(20, () => game.Dragon.Step.Clip.Name == "drink_low_in");
        Assert.Equal("drink_low_in", game.Dragon.Step.Clip.Name);
        Assert.False(game.Ride.Feet!.IsLying);
        Assert.True(MathF.Abs(HuntWay.Off(game.Ride.Feet!.Yaw, (float)waterYaw)) <= OwnNumbers.StepsFrom + 1f);

        game.Run(DragonHome.DurationOf("drink_low_in") + 0.5);
        Assert.Equal("drink_low", game.Dragon.Step.Clip.Name);

        // Finished drinking -> exits smoothly through drink_low_out then leaves low-drinking and resumes normal waiting (turning back to Ann / standing).
        game.LowDrinkTarget = null;
        game.Run(0.5);
        Assert.Equal("drink_low_out", game.Dragon.Step.Clip.Name);
        game.Run(DragonHome.DurationOf("drink_low_out") + 0.5);
        Assert.DoesNotContain(game.Dragon.Step.Clip.Name, new[] { "drink_low_in", "drink_low", "drink_low_out" });
        Assert.Contains("drink_low_in", game.Dragon.Clips);
        Assert.Contains("drink_low", game.Dragon.Clips);
        Assert.Contains("drink_low_out", game.Dragon.Clips);

        // Called away mid-drink -> immediately aborts low-drinking and takes off!
        game.LowDrinkTarget = (game.Ride.Body, waterYaw);
        game.Run(25.0, () => game.Dragon.Step.Clip.Name == "drink_low");
        Assert.Equal("drink_low", game.Dragon.Step.Clip.Name);
        Assert.True(game.Ride.ComesAgain());
        game.Run(0.5);
        Assert.NotEqual("drink_low", game.Dragon.Step.Clip.Name);
        Assert.Equal(OwnPhase.Arrives, game.Ride.Phase);

        // With an empty Wired list, she falls back cleanly to Stand without requesting uncooked clips; walk resolves to OwnGround.Walk.
        Assert.Equal(OwnGround.Walk, DragonHome.ResolveClip("walk", HomePosture.Standing));
        var unwired = Waiting(g => g.Rule.MountsNeedCare = true);
        unwired.Ride.HomeClipsWired = new HashSet<string>(StringComparer.Ordinal);
        unwired.AnnAt = Feet(unwired) + new Vector3(-20, 0, 2);
        unwired.Run(10, () => unwired.Ride.Feet!.IsStanding);
        unwired.Dragon.Clips.Clear();
        unwired.LowDrinkTarget = (unwired.Ride.Body, unwired.Ride.Feet!.Yaw);
        unwired.Run(2.0);
        Assert.Equal("stand", unwired.Dragon.Step.Clip.Name);
        Assert.DoesNotContain("drink_low_in", unwired.Dragon.Clips);
        Assert.DoesNotContain("drink_low", unwired.Dragon.Clips);
    }

    [Fact]
    public void ANewShoreEndsTheOldDrinkAndClimbingOnTakesPriorityOverBoth()
    {
        var game = Waiting(g => g.Rule.MountsNeedCare = true);
        game.AnnAt = Feet(game) + new Vector3(-20, 0, 2);
        var yaw = game.Ride.Feet!.Yaw;
        game.LowDrinkTarget = (game.Ride.Body, yaw);
        game.Run(20, () => game.Dragon.Step.Clip.Name == "drink_low");
        Assert.Equal("drink_low", game.Dragon.Step.Clip.Name);
        game.LowDrinkTarget = (game.Ride.Body, yaw + 90);
        game.Run(0.25);
        Assert.Equal("drink_low_out", game.Dragon.Step.Clip.Name);
        game.Run(22, () => game.Dragon.Step.Clip.Name == "drink_low");
        Assert.Equal("drink_low", game.Dragon.Step.Clip.Name);
        Assert.InRange(MathF.Abs(HuntWay.Off(game.Ride.Feet!.Yaw, yaw + 90)), 0, OwnNumbers.StepsFrom + 1);
        game.AnnAt = Feet(game) + new Vector3(-4, 0, 3);
        game.Run(0.25);
        game.Prompt!(Ann);
        game.Dragon.Clips.Clear();
        game.Run(20, () => game.Ride.Phase == OwnPhase.Stands && game.Ride.Feet!.IsStanding);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold(1).Run(8, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.DoesNotContain(game.Dragon.Clips, clip => clip.StartsWith("drink_low", StringComparison.Ordinal));
    }

    private static FakeOwn FromRoost(Action<FakeOwn>? world = null)
    {
        var game = new FakeOwn { SeatTakes = 0.05 };
        Assert.True(game.All.Give(Ann, "b").Ok);
        var dragon = game.StallOf(Ann)!.Chosen!;
        var roostBody = new EntityId(777);
        game.Bodies[roostBody] = new()
        {
            Looks = dragon.Color,
            At = Vector3.Transform(DragonNumbers.Turns, Quaternion.Identity),
            Attitude = Quaternion.Identity,
            Tame = true,
        };
        world?.Invoke(game);
        Assert.True(game.All.MountFromRoost(Ann, dragon.Id, roostBody, FakeOwn.Home, 0, shownArmor: null, () => true).Ok);
        game.Run(1, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        return game;
    }

    [Fact]
    public void BoardingAtHomeSeesNearbyRocksForWalkDismountAndCombat()
    {
        // Walk: freestanding rock 6 m ahead at the roost (only in Things, never written to Feet.Solids).
        var walk = FromRoost(g => g.Things.Add(new("rock", FakeOwn.World(new(-2, 0, 4)), FakeOwn.World(new(2, 5, 8)))));
        var (ahead, _, nearest) = Walks(walk, 35);
        output.WriteLine($"roost walk: {ahead:0.0} m on, {nearest:0.00} m from rock; {string.Join(" ", walk.Dragon.Clips)}");
        Assert.True(ahead > 14, $"{ahead}");
        Assert.True(nearest > OwnNumbers.SolidWide - 0.3f, $"{nearest}");

        // Dismount: rock occupies her left dismount spot at the roost -> chooses the right side.
        var left = ClimbsOffWay.Level(MountSide.Left);
        var dismount = FromRoost(g => g.Things.Add(new("rock", FakeOwn.World(left - new Vector3(0.6f, 0.2f, 0.6f)), FakeOwn.World(left + new Vector3(0.6f, 1.1f, 0.6f)))));
        GetsOff(dismount);
        Assert.Equal(MountSide.Right, dismount.WayOff!.Side);
        Assert.True(dismount.Ride.Feet!.IsTaken(left));

        // Immediate dismount into Waits still completes the local scan so Blocked sees nearby props.
        var waits = FromRoost(g => g.Things.Add(new("rock", FakeOwn.World(new(-1, 0, 3)), FakeOwn.World(new(1, 4, 5)))));
        waits.Hold(0, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.1);
        Assert.Equal(OwnPhase.Waits, waits.Ride.Phase);
        waits.Hold().Run(1);
        Assert.True(waits.Ride.Feet!.Blocked(Vector3.UnitY, new(0, 1, 8)));

        // Empty ground scans once rather than re-scanning every tick.
        var open = FromRoost();
        open.Run(2);
        Assert.Equal(1, open.LooksAround);

        // An unresponsive scan never leaves the rider permanently stuck.
        var stuck = FromRoost(g => g.LookTakes = int.MaxValue);
        var (moved, _, _) = Walks(stuck, OwnNumbers.KnowsWithin + 6);
        Assert.True(moved > 4, $"{moved}");
        GetsOff(stuck);
        Assert.Equal(OwnPhase.GetsOff, stuck.Ride.Phase);
    }
}
