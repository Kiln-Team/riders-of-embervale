// SPDX-License-Identifier: MIT
// A rider's fire while she is on her feet: the keys, the signs and the fire of the air, and her body stands for it. On the same game as the flights (OwnRideTests.cs).
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnGroundFireTests(ITestOutputHelper output)
{
    private static readonly EntityId Ann = FakeOwn.Ann;

    /// <summary>Ann sits on her, and she stands on level ground.</summary>
    private static FakeOwn Riding(double? step = null)
    {
        var game = new FakeOwn();
        if (step is { } time) game.Step = time;
        Assert.True(game.All.Give(Ann, "b").Ok && game.All.Call(Ann).Ok);
        game.Run(90, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Waits);
        game.AnnAt = game.Dragon.Feet + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        game.Prompt!(Ann);
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        game.Run(10, () => game.Ride.Feet!.IsStanding);
        Assert.True(game.Ride.Feet!.IsStanding);
        game.Yaw = game.Ride.Feet.Yaw;
        game.Dragon.Clips.Clear();
        return game;
    }

    private static float Yaw(FakeOwn game) => game.Ride.Feet!.Yaw;

    /// <summary>A place on the ground so many metres from her, to that side of her nose.</summary>
    private static Vector3 Place(FakeOwn game, float away, float side) => game.Dragon.Feet + Vector3.Transform(Vector3.UnitZ * away, HuntWay.Level(Yaw(game) + side));

    private static void LooksAt(FakeOwn game, Vector3 place) =>
        (game.Yaw, game.Pitch) = OwnAiming.Angles(Vector3.Normalize(place - OwnCamera.AimsRound(game.Dragon.At, game.Dragon.Attitude, game.Dragon.Size)));

    /// <summary>Time passes, and they keep their look on that place. What is shown in it: each state once, as it begins.</summary>
    private static List<string> Runs(FakeOwn game, double seconds, Vector3? place = null, Func<bool>? until = null, Action? each = null)
    {
        List<string> shown = [];
        for (var end = game.Clock + seconds; game.Clock < end - 1e-9 && until?.Invoke() != true;)
        {
            if (place is { } at) LooksAt(game, at);
            game.Run(game.Step);
            if (game.Dragon.Step.Began) shown.Add(game.Dragon.Step.Clip.Shown);
            each?.Invoke();
        }
        return shown;
    }

    private static double Beside(FakeOwn game, Vector3 place) => game.Dragon.Breath is { Burns: true, Meets: { } far } breath ? (FakeOwn.Off(breath.Mouth) + breath.Way * far - place).Length() : double.NaN;

    /// <summary>Held, all of it gathers; with the other key as well it comes and lands where they look, however low or far round her neck reaches; and she stands like a rock.</summary>
    [Theory]
    [InlineData(30, 0)]
    [InlineData(14, 0)]
    [InlineData(70, 0)]
    [InlineData(30, -35)]
    [InlineData(30, 35)]
    [InlineData(22, 50)]
    [InlineData(22, -50)]
    public void StandingSheBurnsWhatTheyLookAt(float away, float side)
    {
        var game = Riding();
        var (feet, yaw, place, bar) = (game.Dragon.Feet, Yaw(game), Place(game, away, side), game.Ride.Wind.Share);
        game.Aims(true);
        var held = Runs(game, 2.2, place);
        Assert.Equal(["hold_stand_on", "hold_stand_full"], held);
        Assert.Equal((OwnDragonShows.Stands, true, false, OwnMark.Ground), (game.Views[^1].Phase, game.Views[^1].Charges, game.Views[^1].Burns, game.Views[^1].Mark));
        Assert.True(game.AimViews[^1].Aims);
        Assert.Contains(game.Dragon.Gathered, g => g.Phase == DragonPhase.Sign);
        Assert.False(game.Dragon.Jet);
        game.Burns();
        List<double> off = [];
        var worst = 0.0;
        var burnt = Runs(game, 6, place, each: () =>
        {
            if (game.Dragon.Breath is not { Burns: true } breath) return;
            off.Add(Beside(game, place));
            Assert.StartsWith("burn_stand", game.Dragon.Step.Clip.Name, StringComparison.Ordinal);
            worst = Math.Max(worst, Math.Acos(Math.Clamp(Vector3.Dot(Seen(game.Dragon), breath.Way), -1, 1)) * 180 / Math.PI);
        });
        output.WriteLine($"{off.Count} steps of fire, beside the place {off.Min():0.0} to {off.Max():0.0} m, her head at worst {worst:0.00} degrees beside it; {string.Join(" ", burnt)}; bar {bar:0.00} to {game.Ride.Wind.Share:0.00}");
        Assert.Equal(["burn_stand_go", "burn_stand_anew", "ride_stand_on"], burnt);
        Assert.InRange(off.Count * game.Step, FakeOwn.Burst - 0.2, FakeOwn.Burst + 0.2);
        Assert.InRange(off.Max(), 0, 1.5);
        Assert.InRange(worst, 0, 0.5);
        Assert.True(game.Flames > 0 && game.Struck.Count > 0);
        Assert.True((game.Dragon.Feet - feet).Length() < 0.05f && MathF.Abs(HuntWay.Off(yaw, Yaw(game))) < 0.1f);
        // Their view goes back behind her, and they read nothing of a fire any more.
        Assert.False(game.AimViews[^1].Aims);
        Assert.Equal((false, false, OwnMark.None), (game.Views[^1].Burns, game.Views[^1].Charges, game.Views[^1].Mark));
        Assert.Equal(RidePose.Rides, game.Poses[^1]);
        Assert.All(game.Poses.SkipWhile(p => p != RidePose.Rides), p => Assert.Equal(RidePose.Rides, p));
    }

    private static Vector3 Seen(FakeOwn.Body her, double turned = 0) => Vector3.Transform(Vector3.Transform(OwnHead.Way((her.Step.Jerks - 3) * DragonTables.RideAim.SideAt1, her.Step.Climb * DragonTables.RideAim.HeightAt1 + DragonTables.RideAim.HeightAt0), HuntWay.Level((float)turned)), her.Told!.Value.Attitude);

    /// <summary>The bar pays for it as in the air, and the other key kept down burns it to the end; then it comes back as she stands, and there is none until enough of it has.</summary>
    [Fact]
    public void ItCostsAsMuchAsInTheAirAndComesBack()
    {
        var game = Riding();
        game.Pitch = -30;
        var bar = game.Ride.Wind.Share;
        Assert.Equal(1, bar, 0.01);
        game.Aims(true).Run(1);
        game.Shoots(keeps: true).Run(1, () => game.Dragon.JetBurns);
        var from = game.Clock;
        game.Run(20, () => !game.Dragon.Jet);
        output.WriteLine($"{game.Clock - from:0.0} s of fire");
        Assert.InRange(game.Clock - from, OwnNumbers.FireLasts - 1, OwnNumbers.FireLasts + 1);
        Assert.True(game.Ride.Wind.Spent);
        // The key is still down: nothing of it until there is breath again.
        Assert.False(game.Ride.Charge.Charges);
        game.Aims(false).Run(4);
        Assert.True(game.Ride.Wind.Share > 0.05);
        Assert.Equal("ride_stand", game.Dragon.Step.Clip.Name);
    }

    /// <summary>Holding right click charges it, letting go fires nothing. However long it was held, her jaws only sink.</summary>
    [Theory]
    [InlineData(0.3)]
    [InlineData(1)]
    [InlineData(2.5)]
    public void LettingGoIsNoFire(double seconds)
    {
        var game = Riding();
        game.Aims(true);
        Assert.Equal(seconds < DragonCharge.Full ? ["hold_stand_on"] : ["hold_stand_on", "hold_stand_full"], Runs(game, seconds));
        game.Aims(false);
        Assert.Equal(["ride_stand_off"], Runs(game, 3, each: () => Assert.False(game.Dragon.Jet)));
        Assert.Equal(DragonPhase.Over, game.Dragon.Gathered[^1].Phase);
        Assert.Empty(game.Struck);
        // And the next one gathers from the beginning.
        game.Aims(true);
        Assert.Equal(["hold_stand_on", "hold_stand_full"], Runs(game, 2));
    }

    /// <summary>What her neck doesn't reach she turns to, a step on the spot at a time, holding it back or burning; her feet stay under her, and the same clip never follows itself.</summary>
    [Theory]
    [InlineData(100)]
    [InlineData(-100)]
    [InlineData(150)]
    [InlineData(-170)]
    public void SheStepsRoundToWhatHerNeckDoesNotReach(float side)
    {
        var game = Riding();
        var (feet, yaw, place) = (game.Dragon.Feet, Yaw(game), Place(game, 30, side));
        game.Aims(true);
        var held = Runs(game, 12, place, () => game.Views[^1].Mark == OwnMark.Ground);
        output.WriteLine($"after {game.Clock:0.0} s turned {HuntWay.Off(yaw, Yaw(game)):0} degrees: {string.Join(" ", held)}");
        Assert.Equal(OwnMark.Ground, game.Views[^1].Mark);
        var name = side < 0 ? "hold_step_left" : "hold_step_right";
        Assert.Contains(name, held);
        Assert.All(held.Zip(held.Skip(1)), s => Assert.NotEqual(s.First, s.Second));
        Assert.InRange(Math.Sign(side) * HuntWay.Off(yaw, Yaw(game)), 15, 145);
        game.Burns().Run(1, () => game.Dragon.JetBurns);
        Runs(game, 0.6, place);
        Assert.InRange(Beside(game, place), 0, 1.5);
        Assert.True((game.Dragon.Feet - feet).Length() < 0.1f, $"{(game.Dragon.Feet - feet).Length()}");
        Runs(game, 6, place);
        Assert.False(game.Dragon.Jet);
        Assert.StartsWith("ride_", game.Dragon.Step.Clip.Shown, StringComparison.Ordinal);
    }

    /// <summary>It is lit in the middle of such a step: it comes at once, and the step goes on under it.</summary>
    [Fact]
    public void InTheMiddleOfAStepItComesToo()
    {
        var game = Riding();
        var (yaw, place) = (Yaw(game), Place(game, 30, 92));
        game.Aims(true);
        Runs(game, 6, place, () => game.Dragon.Step.Clip.Shown == "hold_step_right");
        game.Run(0.5);
        game.Burns();
        var shown = Runs(game, 6, place);
        output.WriteLine(string.Join(" ", shown));
        Assert.Equal("burn_step_right_go", shown[0]);
        Assert.Contains("burn_stand", shown);
        Assert.InRange(HuntWay.Off(yaw, Yaw(game)), 35, 40);   // one step of 36 degrees, and the little that standing turns her
        Assert.StartsWith("ride_stand_", shown[^1], StringComparison.Ordinal);
    }

    /// <summary>Ann rides her at a walk, or in a hurry.</summary>
    private static FakeOwn Walking(PlayerInputButtons keys = 0, double? step = null)
    {
        var game = Riding(step);
        game.Hold(1, 0, keys).Run(8);
        Assert.True(OwnGround.Walks(game.Ride.Feet!.Clip));
        game.Dragon.Jolts = 0;
        return game;
    }

    private static float Pace(FakeOwn game) => new Vector2(game.Dragon.Told!.Value.Velocity.X, game.Dragon.Told.Value.Velocity.Z).Length();

    /// <summary>Walking it comes as quickly as standing, and she walks on under it, straight on and as fast as before: their look is for the fire. It lands where they look all the same.</summary>
    [Theory]
    [InlineData(40, 0)]
    [InlineData(40, 40)]
    [InlineData(40, -40)]
    [InlineData(60, 20)]
    public void WalkingSheBurnsWhatTheyLookAt(float away, float side)
    {
        var game = Walking();
        var (from, yaw, pace, place) = (game.Dragon.Feet, Yaw(game), Pace(game), Place(game, away, side));
        game.Aims(true);
        List<float> paces = [];
        var held = Runs(game, 2, place, each: () => paces.Add(Pace(game)));
        Assert.Equal(["hold_walk_on", "hold_walk_full"], held);
        Assert.True(game.AimViews[^1].Aims && game.Views[^1].Charges);
        game.Burns();
        List<double> off = [];
        var burnt = Runs(game, 1.6, place, each: () =>
        {
            paces.Add(Pace(game));
            if (game.Dragon.Breath is { Burns: true }) off.Add(Beside(game, place));
        });
        output.WriteLine($"{(game.Dragon.Feet - from).Length():0.0} m on, turned {HuntWay.Off(yaw, Yaw(game)):0.0}; pace {pace:0.00}, {paces.Min():0.00} to {paces.Max():0.00}; beside the place {off.Min():0.0} to {off.Max():0.0} m; {string.Join(" ", burnt)}; jolts {game.Dragon.Jolts:0.0}");
        Assert.Equal("burn_walk_go", Assert.Single(burnt));
        Assert.InRange(off.Max(), 0, 2);
        Assert.InRange((game.Dragon.Feet - from).Length(), 3.6 * pace - 0.5, 3.6 * pace + 0.5);
        Assert.InRange(MathF.Abs(HuntWay.Off(yaw, Yaw(game))), 0, 3);
        Assert.InRange(paces.Min(), pace - 0.1f, pace + 0.1f);
        Assert.InRange(paces.Max(), pace - 0.1f, pace + 0.1f);
        // Over, her jaws shut in the same stride, and she goes where they look again.
        var after = Runs(game, 6, place, () => !game.Dragon.Jet && game.Dragon.Step.Clip.Shown.StartsWith("ride_", StringComparison.Ordinal));
        Assert.Equal("ride_walk_on", after[^1]);
        Assert.True(game.Ride.Feet!.IsWalking);
        Assert.All(after, state => Assert.Contains(state, (string[])["burn_walk_anew", "ride_walk_on"]));
    }

    /// <summary>A hurry has no fire: she falls back into her walk at once, in the same stride, and hurries on after it.</summary>
    [Fact]
    public void OutOfAHurrySheWalksForItAndHurriesOn()
    {
        var game = Walking(PlayerInputButtons.Sprint);
        Assert.Equal("walk_hurry_on", game.Ride.Feet!.Clip.Shown);
        var from = game.Clock;
        game.Aims(true);
        var shown = Runs(game, 3, until: () => game.Ride.Charge.Charges);
        var gathers = game.Clock - from;
        shown.AddRange(Runs(game, 1));
        game.Burns();
        shown.AddRange(Runs(game, 8, until: () => game.Ride.Feet.Clip.Shown == "walk_hurry_on"));
        output.WriteLine($"gathers after {gathers:0.00} s; {string.Join(" ", shown)}");
        Assert.InRange(gathers, 0, 0.7);
        Assert.Equal(["walk_ridden_on", "hold_walk_on", "burn_walk_go", "ride_walk_on", "walk_hurry_on"], shown.Where(s => s != "burn_walk_anew"));
    }

    /// <summary>What her neck doesn't reach she turns to in a bend, without a stop; and the keys to the side steer her while they look elsewhere.</summary>
    [Theory]
    [InlineData(110)]
    [InlineData(-110)]
    [InlineData(-165)]
    public void AsSheWalksSheBendsRoundToIt(float side)
    {
        var game = Walking();
        var (yaw, place) = (Yaw(game), Place(game, 60, side));
        game.Aims(true);
        var held = Runs(game, 9, place, () => game.Views[^1].Mark == OwnMark.Ground);
        output.WriteLine($"after {game.Clock:0.0} s turned {HuntWay.Off(yaw, Yaw(game)):0}: {string.Join(" ", held)}");
        Assert.Equal(OwnMark.Ground, game.Views[^1].Mark);
        Assert.Equal(["hold_walk_on", "hold_walk_full"], held);
        Assert.InRange(Math.Sign(side) * HuntWay.Off(yaw, Yaw(game)), Math.Abs(side) - 95, Math.Abs(side) - 40);
        // In the bend her neck has gone round already, and her head goes that much less.
        var row = game.Ride.Feet!.Turn;
        Assert.True(row * Math.Sign(side) > 0.3, $"{row}");
        game.Burns().Run(1, () => game.Dragon.JetBurns);
        Assert.True(game.Dragon.JetBurns);
        var beside = Math.Acos(Math.Clamp(Vector3.Dot(Seen(game.Dragon, OwnHead.Turned(game.Ride.Feet.Turn)), game.Dragon.Breath!.Value.Way), -1, 1)) * 180 / Math.PI;
        Assert.InRange(beside, 0, 3);
        Assert.InRange(Beside(game, place), 0, 2.5);
    }

    [Fact]
    public void TheKeysToTheSideSteerHerWhileTheyAim()
    {
        var game = Walking();
        var (yaw, place) = (Yaw(game), Place(game, 60, 0));
        game.Hold(1, 1).Aims(true);
        Runs(game, 2, place);
        var turned = HuntWay.Off(yaw, Yaw(game));
        game.Hold(1);
        Runs(game, 1, place);
        var on = Yaw(game);
        Runs(game, 1, place);
        output.WriteLine($"turned {turned:0} degrees, then {HuntWay.Off(on, Yaw(game)):0.0}");
        Assert.InRange(turned, 15, 60);
        Assert.InRange(MathF.Abs(HuntWay.Off(on, Yaw(game))), 0, 4);
        Assert.True(game.Ride.Charge.Charges);
    }

    /// <summary>They let go of W, and press it again, all while it burns: she stops and sets off under it.</summary>
    [Fact]
    public void SheStopsAndSetsOffUnderIt()
    {
        var game = Walking();
        game.Pitch = -20;
        game.Aims(true).Run(1);
        game.Shoots(keeps: true).Run(1, () => game.Dragon.JetBurns);
        game.Hold();
        var shown = Runs(game, 5, until: () => game.Ride.Feet!.IsStanding, each: () => Assert.True(game.Dragon.JetBurns));
        shown.AddRange(Runs(game, 0.6, each: () => Assert.True(game.Dragon.JetBurns)));
        game.Hold(1);
        shown.AddRange(Runs(game, 4, until: () => game.Dragon.Step.Clip.Shown == "burn_walk", each: () => Assert.True(game.Dragon.JetBurns)));
        output.WriteLine($"{string.Join(" ", shown)}; jolts {game.Dragon.Jolts:0.0}");
        Assert.Equal(["burn_walk_out", "burn_stand", "burn_walk_in", "burn_walk"], shown);
        Assert.True(game.Dragon.Jolts < 20, $"{game.Dragon.Jolts}");
        // And back again before she has stopped.
        game.Hold();
        shown = Runs(game, 4, until: () => game.Dragon.Step.Clip.Shown == "burn_walk_out");
        game.Run(0.3);
        game.Hold(1);
        shown.AddRange(Runs(game, 1));
        Assert.Contains("burn_walk_back", shown);
    }

    /// <summary>Whoever sets off and aims in the same moment waits for no more than the fade into it.</summary>
    [Fact]
    public void AsSheSetsOffItGathersToo()
    {
        var game = Riding();
        game.Hold(1).Run(2, () => OwnGround.Sets(game.Ride.Feet!.Clip));
        game.Aims(true);
        var from = game.Clock;
        var shown = Runs(game, 3, until: () => OwnGround.Walks(game.Ride.Feet!.Clip));
        output.WriteLine($"{string.Join(" ", shown)}");
        Assert.Equal(["hold_walk_in_on", "hold_walk_in_full", "hold_walk"], shown);
        game.Burns();
        // Lit in the very moment in which she goes over: the fade ends first, and the fire doesn't wait for it.
        shown = Runs(game, 0.6);
        Assert.Equal(["burn_walk_go"], shown);
        Assert.True(game.Dragon.JetBurns);
    }

    /// <summary>Up, or down onto her belly to let them off: it is over in that step, whether it burns or gathers, and what comes next is as without it.</summary>
    [Theory]
    [InlineData(PlayerInputButtons.Jump, true, false)]
    [InlineData(PlayerInputButtons.Jump, false, false)]
    [InlineData(PlayerInputButtons.Sneak, true, false)]
    [InlineData(PlayerInputButtons.Sneak, false, false)]
    [InlineData(PlayerInputButtons.Jump, true, true)]
    [InlineData(PlayerInputButtons.Jump, false, true)]
    [InlineData(PlayerInputButtons.Sneak, true, true)]
    [InlineData(PlayerInputButtons.Sneak, false, true)]
    public void WhatEndsIt(PlayerInputButtons key, bool burns, bool walks)
    {
        var game = walks ? Walking() : Riding();
        game.Pitch = -20;
        game.Aims(true).Run(1);
        if (burns) game.Shoots(keeps: true).Run(1, () => game.Dragon.JetBurns);
        Assert.Equal((burns, !burns), (game.Dragon.JetBurns, game.Ride.Looks.Holds));
        game.Hold(0, 0, key);
        var shown = Runs(game, 0.15);
        game.Hold();
        Assert.False(game.Dragon.Jet);
        Assert.False(game.AimViews[^1].Aims);
        Assert.Equal((false, false, OwnMark.None), (game.Views[^1].Burns, game.Views[^1].Charges, game.Views[^1].Mark));
        if (key == PlayerInputButtons.Jump)
        {
            shown.AddRange(Runs(game, 8, until: () => game.Ride.Phase == OwnPhase.Flies));
            Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
            // They still hold the key: in the air it gathers again.
            game.Run(1);
            Assert.True(game.Ride.Charge.Charges);
        }
        else
        {
            shown.AddRange(Runs(game, 12, until: () => game.Down is not null, each: () => Assert.False(game.Dragon.Jet || game.Ride.Looks.Aims)));
            Assert.NotNull(game.Down);
        }
        output.WriteLine(string.Join(" ", shown));
        // In the air it is another fire; on the ground nothing more of this one.
        Assert.DoesNotContain(shown, s => s.Split('_') is ["burn" or "hold", "stand" or "walk" or "step", ..]);
    }

    /// <summary>No fire and no growl; and their view and signs are for it no longer, once the moment is over in which it stays after any fire.</summary>
    private static void NothingIsLeft(FakeOwn game, FakeOwn.Body her)
    {
        Assert.False(her.Jet || game.Ride.Looks.Holds);
        Assert.True(her.Gathered[^1].Phase is DragonPhase.Over or DragonPhase.Now);
        Assert.Equal((false, false), (game.Views[^1].Burns, game.Views[^1].Charges));
        if (!game.Trace.Contains("ended")) game.Run(OwnNumbers.AimLingers + 0.1);
        Assert.Equal((false, OwnMark.None), (game.AimViews[^1].Aims && !game.Trace.Contains("ended"), game.Views[^1].Mark));
    }

    /// <summary>They die, leave the game, let go or send her home, or the server stops, while it gathers or burns: it is over in that step, and nobody's camera, bar or growl goes on.</summary>
    [Theory]
    [InlineData("died", true)]
    [InlineData("died", false)]
    [InlineData("left", true)]
    [InlineData("left", false)]
    [InlineData("let go", true)]
    [InlineData("let go", false)]
    [InlineData("sent home", true)]
    [InlineData("sent home", false)]
    [InlineData("stopped", true)]
    [InlineData("stopped", false)]
    [InlineData("removed", true)]
    [InlineData("removed", false)]
    public void HoweverTheyComeOffHerItIsOver(string how, bool burns)
    {
        var game = Riding();
        var her = game.Dragon;
        game.Pitch = -20;
        game.Aims(true).Run(1);
        if (burns) game.Shoots(keeps: true).Run(1, () => her.JetBurns);
        Assert.Equal((burns, !burns, true), (her.JetBurns, game.Ride.Looks.Holds, game.AimViews[^1].Aims));
        switch (how)
        {
            case "died": game.Throws(RideReason.Forced); break;
            case "left": game.Throws(RideReason.Disconnected); break;
            case "let go":
                game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.05);
                game.Hold(0, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Jump);
                break;
            case "sent home": game.All.Stop(Ann); break;
            case "stopped": game.All.Reset(); break;
            case "removed": her.Gone = true; break;
        }
        if (how != "stopped") game.Run(0.1);
        // Nobody is there any more who could look or read, or their game has heard that it is over.
        if (her.Gone) Assert.Equal((false, true, OwnDragonView.Nothing), (game.All.Carries(Ann), game.Trace.Contains("ended"), game.Views[^1]));
        else NothingIsLeft(game, her);
        if (how is "stopped" or "removed") return;
        var (struck, gathered) = (game.Struck.Count, her.Gathered.Count);
        game.Hold().Run(6, () => her.Gone);
        Assert.Equal((struck, gathered, false), (game.Struck.Count, her.Gathered.Count, her.Jet));
        // Whoever gets on again with the key up has no fire in their hand.
        if (how is not ("died" or "left")) return;
        game.Aims(false);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        game.Prompt!(Ann);
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        game.Run(3);
        Assert.False(her.Jet || game.Ride.Charge.Aims);
    }

    /// <summary>The map is opened with the key held, and shut again with it up: no fire that nobody asked for. And one that burns ends too.</summary>
    [Fact]
    public void WhereNobodyReadsTheKeysNothingGoesOn()
    {
        var game = Riding();
        game.Pitch = -20;
        game.Aims(true).Run(1);
        game.All.Hear(Ann, new(OwnWord.Breaks));
        game.Run(0.1);
        NothingIsLeft(game, game.Dragon);
        game.Aims(false).Run(4);
        Assert.False(game.Dragon.Jet);
        Assert.Empty(game.Struck);
        game.Aims(true).Run(1);
        game.Shoots(keeps: true).Run(1, () => game.Dragon.JetBurns);
        game.All.Hear(Ann, new(OwnWord.Breaks));
        var from = game.Clock;
        game.Run(8, () => !game.Dragon.Jet);
        Assert.InRange(game.Clock - from, 0, OwnNumbers.FireLeast + 0.1);
        game.Run(0.5);
        NothingIsLeft(game, game.Dragon);
    }

    /// <summary>Their line is silent: a short gap changes nothing; after two seconds it is over, on her feet and in the air, whatever they held. The late word that they let go is no fire, and with the key still down it begins anew.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ASilentLineIsNoHeldKey(bool flies, bool burns)
    {
        var game = flies ? FakeOwn.Flying() : Riding();
        game.Pitch = -20;
        game.Aims(true).Run(1);
        if (burns) game.Shoots(keeps: true).Run(1, () => game.Dragon.JetBurns);
        game.Line = PlayerInputStatus.Stale;
        game.Run(1.5);
        Assert.Equal((burns, !burns), (game.Dragon.JetBurns, game.Ride.Looks.Holds));
        game.Run(0.6);
        NothingIsLeft(game, game.Dragon);
        game.Run(3);
        Assert.False(game.Dragon.Jet);
        // The word comes after all, and then the line.
        if (burns)
        {
            game.All.Hear(Ann, new(OwnWord.Stops));
            game.Line = PlayerInputStatus.Fresh;
            game.Run(1);
            Assert.True(game.Ride.Charge.Charges);
            return;
        }
        var struck = game.Struck.Count;
        game.Aims(false).Run(0.5);
        game.Line = PlayerInputStatus.Fresh;
        game.Run(3);
        Assert.Equal((false, struck), (game.Dragon.Jet, game.Struck.Count));
    }

    /// <summary>A wall right before her, nearer than her neck is long: her mouth would be behind it. The fire comes out on her side and meets that wall, never what is behind it.</summary>
    [Theory]
    [InlineData(3.5f)]
    [InlineData(4.5f)]
    [InlineData(8)]
    [InlineData(9)]
    public void NoFireThroughAWallThatHerNeckIsIn(float away)
    {
        var game = Riding();
        var (feet, yaw, on) = (game.Dragon.Feet, Yaw(game), Vector3.Transform(Vector3.UnitZ, HuntWay.Level(Yaw(game))));
        float Ahead(Vector3 at) => Vector3.Dot(at - feet, on);
        // Half a metre thick and 12 m high.
        game.Rock = at => Ahead(at) is var far && far >= away && far <= away + 0.5f && at.Y - feet.Y < 12;
        game.Pitch = -8;
        game.Aims(true).Run(1);
        game.Burns(2);
        List<OwnBreath> burnt = [];
        Runs(game, 4, each: () => { if (game.Dragon.Breath is { Burns: true } breath) burnt.Add(breath); });
        Assert.NotEmpty(burnt);
        Assert.All(burnt, b => Assert.True(Ahead(FakeOwn.Off(b.Mouth)) < away, $"{Ahead(FakeOwn.Off(b.Mouth))}"));
        output.WriteLine($"her mouth {Ahead(FakeOwn.Off(burnt[^1].Mouth)):0.0} m ahead, the fire meets something after {burnt[^1].Meets:0.0} m");
        // Held back it is expected there already, so that it is known in time what stands there.
        Assert.All(game.Expected, e => Assert.InRange(Ahead(FakeOwn.Off(e.At)), away - 0.6f, away + 0.2f));
        Assert.NotEmpty(game.Struck);
        Assert.All(game.Struck, s =>
        {
            Assert.Equal(OwnStruck.Wall, s.What);
            Assert.InRange(Ahead(FakeOwn.Off(s.At)), away - 0.2f, away + 0.2f);
        });
        // She stays as she is, and doesn't look round for what is right before her.
        Assert.InRange(MathF.Abs(HuntWay.Off(yaw, Yaw(game))), 0, 1);
        // It breaks, by the rules for any other: only that wall is asked for.
        Assert.Equal(OwnNumbers.BlastsInto, game.Dug.Count);
        Assert.All(game.Dug, b => Assert.InRange(Ahead(FakeOwn.Off(b.At)), away - 0.2f, away + 4));
    }

    /// <summary>Straight down before her, to all sides: it burns there, and no bite reaches under any of her feet. A little farther out it digs as ever.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    [InlineData(-65)]
    public void SheNeverDigsUnderHerOwnFeet(float side)
    {
        var game = Riding();
        var (feet, level) = (game.Dragon.Feet, HuntWay.Level(Yaw(game)));
        Vector3[] hers = [.. new Vector3[] { new(3.5f, 0, 3.15f), new(-3.5f, 0, 3.15f), new(1.05f, 0, -1.5f), new(-1.05f, 0, -1.5f) }.Select(f => feet + Vector3.Transform(f, level))];
        (game.Yaw, game.Pitch) = (Yaw(game) + side, -85);
        game.Aims(true).Run(1.7);
        game.Burns().Run(5, () => !game.Dragon.Jet && game.Struck.Count > 0);
        var near = game.Struck.Min(s => DragonPrey.Flat(FakeOwn.Off(s.At) - feet));
        output.WriteLine($"{game.Struck.Count} steps on the ground, the nearest {near:0.0} m from her middle; {game.Dug.Count} blasts");
        Assert.InRange(near, 0, OwnNumbers.KeepsRound);
        Assert.Contains(game.Struck, s => s.Spares);
        foreach (var blast in game.Dug)
            foreach (var foot in hers)
            {
                // As wide as the ball is where the ground was.
                var wide = Math.Sqrt(Math.Max(0, blast.Radius * blast.Radius - Math.Pow(FakeOwn.Off(blast.At).Y - foot.Y, 2)));
                Assert.True(DragonPrey.Flat(FakeOwn.Off(blast.At) - foot) >= wide, $"{FakeOwn.Off(blast.At) - feet} by {wide:0.0} m under {foot - feet}");
            }
        game.Run(3);
        game.Aims(true);
        Runs(game, 1.7, Place(game, 16, side));
        game.Burns();
        var dug = game.Dug.Count;
        Runs(game, 3, Place(game, 16, side));
        Assert.True(game.Dug.Count > dug);
    }

    /// <summary>They look at somebody under her chin, whom her mouth is already past: she burns as near as she can and doesn't go round and round. At her side she turns once and then stays.</summary>
    [Theory]
    [InlineData(0, 3)]
    [InlineData(20, 4)]
    [InlineData(120, 3.5f)]
    public void SheDoesNotChaseWhatIsUnderHerChin(float side, float away)
    {
        var game = Riding();
        var (yaw, place) = (Yaw(game), Place(game, away, side));
        game.Near.Add((new EntityId(900), FakeOwn.World(place), OwnFoeKind.Ordinary));
        game.Aims(true);
        Runs(game, 9, place);
        var turned = HuntWay.Off(yaw, Yaw(game));
        Runs(game, 6, place);
        output.WriteLine($"turned {turned:0}, then {HuntWay.Off(yaw, Yaw(game)):0}");
        Assert.InRange(MathF.Abs(HuntWay.Off(yaw + turned, Yaw(game))), 0, 1);
        Assert.InRange(MathF.Abs(turned), 0, side + 1);
    }

    /// <summary>As she walks she digs nothing where she would still come to a stand.</summary>
    [Fact]
    public void WalkingSheDigsNothingWhereSheWouldStop()
    {
        var game = Walking();
        game.Pitch = -60;
        game.Aims(true).Run(1);
        game.Shoots(keeps: true).Run(1, () => game.Dragon.JetBurns);
        game.Run(2);
        Assert.Contains(game.Struck, s => s.Spares);
        game.Hold();
        var dug = game.Dug.Count;
        Runs(game, 6, until: () => game.Ride.Feet!.IsStanding);
        game.Aims(false);
        var feet = game.Dragon.Feet;
        output.WriteLine($"{dug} blasts before she stops, {game.Dug.Count} in all, the nearest {(game.Dug.Count == 0 ? double.NaN : game.Dug.Min(b => DragonPrey.Flat(FakeOwn.Off(b.At) - feet))):0.0} m from where she stands");
        Assert.All(game.Dug, b => Assert.True(DragonPrey.Flat(FakeOwn.Off(b.At) - feet) > OwnNumbers.KeepsRound - 0.5, $"{FakeOwn.Off(b.At) - feet}"));
    }

    /// <summary>Whoever holds the key as they climb on, or as she lands, waits until she stands.</summary>
    [Fact]
    public void NotBeforeTheySitAndSheStands()
    {
        var game = new FakeOwn();
        Assert.True(game.All.Give(Ann, "b").Ok && game.All.Call(Ann).Ok);
        game.Run(90, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Waits);
        game.AnnAt = game.Dragon.Feet + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        game.Prompt!(Ann);
        game.Aims(true).Run(20, () => game.Ride.Charge.Charges || game.Dragon.Jet);
        Assert.Equal((OwnPhase.Stands, true), (game.Ride.Phase, game.Ride.Feet!.IsStanding));
        Assert.Equal(RidePose.Rides, game.Poses[^1]);
    }

    /// <summary>However they throw the mouse about and press: no number of her graph jumps, standing her feet never leave their place, and nothing is shown that her graph doesn't have. What goes on in the middle of a clip
    /// has no fade: it is always the same picture as before it, and never cuts off another one's fade.</summary>
    [Theory]
    [InlineData(1, 1 / 30.0, false)]
    [InlineData(2, 1 / 60.0, false)]
    [InlineData(3, 1 / 30.0, false)]
    [InlineData(4, 1 / 30.0, true)]
    [InlineData(5, 1 / 60.0, true)]
    [InlineData(6, 1 / 30.0, true)]
    [InlineData(8, 1 / 20.0, true)]
    public void WhateverTheyDoItGoesOver(int seed, double step, bool walks)
    {
        var random = new Random(seed);
        var game = Riding(step);
        var (feet, was, burnt, fast) = (game.Dragon.Feet, (Head: game.Dragon.Step.Jerks, game.Dragon.Step.Climb), 0, 0.0);
        HashSet<string> shown = [];
        var (last, whole, when) = (game.Dragon.Step.Clip.Shown, 0.0, "");
        for (var i = 0; i < 110; i++)
        {
            if (walks) game.Hold(random.Next(4) > 0 ? 1 : random.Next(-1, 1), random.Next(4) == 0 ? random.Next(-1, 2) : 0, random.Next(4) == 0 ? PlayerInputButtons.Sprint : 0);
            (game.Yaw, game.Pitch) = (game.Yaw + random.NextDouble() * 200 - 100, random.NextDouble() * 90 - 70);
            game.Aims(random.Next(4) > 0);
            if (random.Next(2) == 0) game.Shoots(keeps: random.Next(3) > 0);
            foreach (var state in Runs(game, 0.2 + random.NextDouble() * 1.5, each: () =>
            {
                var her = game.Dragon.Step;
                Assert.True(Math.Abs(her.Jerks - was.Head) < 0.35, $"{game.Clock:0.00}: {was.Head} {her.Jerks} {her.Clip.Shown}");
                var (a, b) = (Way(was), Way((her.Jerks, her.Climb)));
                var goes = Math.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1)) * 180 / Math.PI / step;
                if (goes > fast) (fast, when) = (goes, $"{game.Clock:0.00}: {was.Head:0.00} {was.Climb:0.00} to {her.Jerks:0.00} {her.Climb:0.00} in {her.Clip.Shown}, looks {game.Pitch:0}");
                was = (her.Jerks, her.Climb);
                if (game.Dragon.JetBurns) burnt++;
                if (!her.Began) return;
                var (now, fades) = (States.GetProperty(her.Clip.Shown), States.GetProperty(her.Clip.Shown).GetProperty("blendIn").GetDouble());
                if (fades == 0 && her.Clip.Shown.Split('_')[0] is "burn" or "hold" or "ride")
                {
                    Assert.True(Same(States.GetProperty(last), now), $"{game.Clock:0.00}: {last} {her.Clip.Shown}");
                    Assert.True(game.Clock >= whole - 1.5 * step, $"{game.Clock:0.00}: {her.Clip.Shown} cuts off {last}");
                }
                (last, whole) = (her.Clip.Shown, fades == 0 ? whole : game.Clock + fades);
            })) shown.Add(state);
        }
        output.WriteLine($"{burnt * step:0} s of fire, her head at most {fast:0} degrees a second ({when}); {string.Join(" ", shown.Order(StringComparer.Ordinal))}");
        Assert.True(burnt * step > 5);
        Assert.InRange(fast, 0, 450);
        if (walks) Assert.Superset(new HashSet<string> { "hold_walk_on", "burn_walk_go", "ride_walk_on", "burn_walk_out", "burn_walk_in" }, shown);
        else Assert.True((game.Dragon.Feet - feet).Length() < 0.2f, $"{(game.Dragon.Feet - feet).Length()}");
        Assert.All(shown, s => Assert.True(States.TryGetProperty(s, out _), s));

        // The walk alone, or in the row with the turns on the spot: with the same number that is one picture.
        static bool Same(JsonElement one, JsonElement other) => Picture(one) == Picture(other) && Fast(one) == Fast(other) && one.GetProperty("loop").GetBoolean() == other.GetProperty("loop").GetBoolean();
        static string Picture(JsonElement state) => state.TryGetProperty("clip", out var clip) ? clip.GetString()! : state.GetProperty("blend").GetProperty("clips").GetProperty("0").GetString()!;
        static double Fast(JsonElement state) => state.TryGetProperty("speed", out var speed) ? speed.GetDouble() : 1;
        static Vector3 Way((double Head, double Climb) at) => OwnHead.Way((at.Head - 3) * DragonTables.RideAim.SideAt1, at.Climb * DragonTables.RideAim.HeightAt1 + DragonTables.RideAim.HeightAt0);
    }

    private static readonly JsonElement s_graph = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.animations.json"))).RootElement.GetProperty("animations").GetProperty("dragon-moves");
    private static JsonElement States => s_graph.GetProperty("states");

    /// <summary>What the code asks for is in her graph: the clip that burns under all of it, a step as quick as without it, and nothing that would hold her feet still in the middle of one.</summary>
    [Fact]
    public void TheGraphHasAllOfIt()
    {
        var layers = s_graph.GetProperty("layers").EnumerateArray().ToDictionary(l => l.GetProperty("name").GetString()!);
        Assert.All(OwnClipSet.Burning, look => Assert.DoesNotContain("aim_stand_", layers["aim"].GetProperty("states").GetProperty(OwnClipSet.Made.Fire(look).Clip.Shown).GetRawText(), StringComparison.Ordinal));
        foreach (var feet in new[] { OwnGround.Stand, OwnGround.Ridden.WalkOut }.Concat(OwnGround.Ridden.Step))
        {
            var burns = OwnClipSet.Made.OnFeet(feet)!;
            var on = burns.On!;
            Assert.Equal((feet.Seconds, feet.Loops, feet.Fast), (burns.Clip.Seconds, burns.Clip.Loops, burns.Clip.Fast));
            List<(string State, string Breath)> all = [(burns.Clip.Shown, "burn_breath"), (OwnClipSet.HeldBack(burns.Clip.Shown), "burn_breath_full"), (OwnClipSet.LetGo(on), "burn_breath_go")];
            if (feet.Loops) all.AddRange([(OwnClipSet.HeldBack(on), "burn_breath_held"), (OwnClipSet.HeldFull(on), "burn_breath_full"), (OwnClipSet.Anew(on), "burn_breath")]);
            foreach (var (state, breath) in all)
            {
                Assert.Equal((state, burns.Clip.Name, feet.Loops), (state, States.GetProperty(state).GetProperty("clip").GetString(), States.GetProperty(state).GetProperty("loop").GetBoolean()));
                Assert.Equal((state, breath), (state, layers["breath"].GetProperty("states").GetProperty(state).GetProperty("clip").GetString()));
                // Her neck stands steeper than it flies: the same places of the aim, in pictures of their own.
                var aim = layers["aim"].GetProperty("states").GetProperty(state).GetProperty("blend").GetRawText();
                Assert.Equal((state, 42, 42), (state, Regex.Count(aim, "\"aim_"), Regex.Count(aim, "\"aim_stand_")));
            }
            var rests = OwnClipSet.Rests(on);
            foreach (var state in new[] { rests, OwnClipSet.BrokenOff(rests) })
            {
                Assert.Equal((state, feet.Loops ? feet.Name : burns.Clip.Name), (state, States.GetProperty(state).GetProperty("clip").GetString()));
                Assert.Equal((state, "look_ahead"), (state, layers["aim"].GetProperty("states").GetProperty(state).GetProperty("clip").GetString()));
            }
            Assert.Equal("burn_breath_out", layers["breath"].GetProperty("states").GetProperty(rests).GetProperty("clip").GetString());
            // The same picture goes on: no fade. And into a loop that only breathes a fade may hold it for a moment.
            string[] goesOn = feet.Loops ? [OwnClipSet.LetGo(on), OwnClipSet.HeldFull(on), OwnClipSet.Anew(on)] : [OwnClipSet.LetGo(on), rests, OwnClipSet.BrokenOff(rests)];
            Assert.All(goesOn, s => Assert.Equal((s, 0f, true), (s, States.GetProperty(s).GetProperty("blendIn").GetSingle(), States.GetProperty(s).GetProperty("sync").GetBoolean())));
            if (feet.Loops) Assert.True(States.GetProperty(OwnClipSet.HeldBack(on)).GetProperty("blendIn").GetSingle() < DragonCharge.Ready);
            else Assert.All(goesOn.Append(burns.Clip.Shown).Append(OwnClipSet.HeldBack(burns.Clip.Shown)), s => Assert.Equal((s, feet.Fast), (s, States.GetProperty(s).GetProperty("speed").GetSingle())));
        }
    }

    /// <summary>Her walk is the same picture with the fire as without it, at the same pace, and begins with the same fade; and what comes, burns and goes in the middle of it has none, or a foot would stand still.</summary>
    [Fact]
    public void TheGraphHasHerWalkToo()
    {
        var layers = s_graph.GetProperty("layers").EnumerateArray().ToDictionary(l => l.GetProperty("name").GetString()!);
        var steps = OwnGround.Ridden;
        foreach (var feet in new[] { steps.WalkIn, steps.Walk, steps.WalkOff!, steps.WalkOn!, steps.WalkBack! })
        {
            var burns = OwnClipSet.Made.OnFeet(feet)!;
            Assert.Equal((feet.Seconds, feet.Loops, feet.Fast, feet.Fades), (burns.Clip.Seconds, burns.Clip.Loops, burns.Clip.Fast, burns.Clip.Fades));
            var (on, without) = (burns.On!, States.GetProperty(feet.Shown).GetRawText());
            if (feet != steps.WalkOff && feet != steps.WalkOn) Assert.All(new[] { burns.Clip.Shown, OwnClipSet.HeldBack(burns.Clip.Shown) }, s => Assert.Equal((s, without), (s, States.GetProperty(s).GetRawText())));
            // What she is in goes on: out of a hurry, or as she walks on.
            var goes = JsonNode.Parse(States.GetProperty(feet.Loops ? steps.WalkOn!.Shown : feet.Shown).GetRawText())!.AsObject();
            (goes["blendIn"], goes["sync"]) = (0, true);
            List<string> all = [OwnClipSet.HeldBack(on), OwnClipSet.HeldFull(on), OwnClipSet.LetGo(on), OwnClipSet.Rests(on), OwnClipSet.BrokenOff(OwnClipSet.Rests(on))];
            if (feet.Loops) all.Add(OwnClipSet.Anew(on));
            Assert.All(all, s => Assert.True(JsonNode.DeepEquals(goes, JsonNode.Parse(States.GetProperty(s).GetRawText())), s));
            foreach (var state in all.Append(burns.Clip.Shown).Append(OwnClipSet.HeldBack(burns.Clip.Shown)))
            {
                var aim = layers["aim"].GetProperty("states").GetProperty(state);
                if (OwnClipSet.IsRest(state)) Assert.Equal((state, "look_ahead"), (state, aim.GetProperty("clip").GetString()));
                else Assert.Equal((state, 42, 42), (state, Regex.Count(aim.GetRawText(), "\"aim_"), Regex.Count(aim.GetRawText(), "\"aim_walk_")));
            }
        }
        // A turn on the spot and a hurry have none.
        Assert.All(steps.TurnIn.Concat(steps.Turn).Concat(steps.TurnOut).Append(steps.Hurry!).Append(OwnGround.Walk).Append(OwnGround.Lie).Append(OwnGround.TakesOff), feet => Assert.Null(OwnClipSet.Made.OnFeet(feet)));
    }

    /// <summary>On the ground her neck was held far too high. On her feet it goes down into one long bow with a rider of her own on her, and only then: a wild one holds it as she always did. It comes and goes with the
    /// clip under it, so it lies under all she does there, at that clip's own pace; and it is under the layer that turns her head, which has its own place for the reins.</summary>
    [Fact]
    public void HerNeckIsOneBowWhereverSheStandsWithARider()
    {
        var layers = s_graph.GetProperty("layers").EnumerateArray().ToList();
        var at = layers.FindIndex(l => l.GetProperty("name").GetString() == "bow");
        Assert.Equal(("ridden", "additive", "look_ahead"), (layers[at + 1].GetProperty("name").GetString(), layers[at].GetProperty("mode").GetString(), layers[at].GetProperty("reference").GetString()));
        var bows = layers[at].GetProperty("states");
        // Lying she is level, and with somebody on her she takes off in a clip of its own.
        var feet = OwnGround.All.Except([OwnGround.Lie, OwnGround.TakesOff, OwnGround.Rise, OwnGround.RiddenRise]).ToList();
        List<string> all = [.. feet.Select(f => f.Shown)];
        foreach (var burns in feet.Select(OwnClipSet.Made.OnFeet).OfType<OwnShow>())
        {
            var on = burns.On!;
            all.AddRange([burns.Clip.Shown, OwnClipSet.HeldBack(burns.Clip.Shown), OwnClipSet.LetGo(on), OwnClipSet.HeldBack(on), OwnClipSet.HeldFull(on), OwnClipSet.Rests(on), OwnClipSet.BrokenOff(OwnClipSet.Rests(on))]);
        }
        foreach (var state in all.Distinct().Where(s => States.TryGetProperty(s, out _)))
        {
            Assert.True(bows.TryGetProperty(state, out var bow), state);
            var (blend, body) = (bow.GetProperty("blend"), States.GetProperty(state));
            Assert.Equal((state, "ridden"), (state, blend.GetProperty("input").GetString()));
            var shown = blend.GetProperty("clips").EnumerateObject().Select(c => (double.Parse(c.Name, CultureInfo.InvariantCulture), c.Value.GetString()!)).OrderBy(c => c.Item1).ToList();
            // 0 a wild one, 1 to 1.9 somebody who hangs on to her, 3 to 5 her own rider and where they look.
            Assert.Equal([0, 1.9, 3, 5], shown.Select(c => c.Item1));
            Assert.Equal((state, "look_ahead", "look_ahead"), (state, shown[0].Item2, shown[1].Item2));
            Assert.StartsWith("bow_", shown[2].Item2, StringComparison.Ordinal);
            Assert.Equal((state, shown[2].Item2), (state, shown[3].Item2));
            Assert.All(["loop", "speed", "sync"], pace => Assert.Equal((state, pace, Text(body, pace)), (state, pace, Text(bow, pace))));
        }
        // Where she flies or lies it is level already.
        Assert.All(OwnClipSet.Burning.Select(look => OwnClipSet.Made.Fire(look).Clip.Shown).Append(OwnGround.Lie.Shown), s => Assert.False(bows.TryGetProperty(s, out _), s));
        static string Text(JsonElement of, string name) => of.TryGetProperty(name, out var value) ? value.GetRawText() : "";
    }

    /// <summary>In a bend her neck looks to that side by itself, and the head's two numbers are what is left of the way.</summary>
    [Theory]
    [InlineData(0, -20)]
    [InlineData(35, -60)]
    [InlineData(-50, 5)]
    public void TheBendIsTakenOffTheAim(double side, double height)
    {
        var turned = OwnHead.Turned(1);
        Assert.InRange(turned, 8, 16);
        Assert.Equal((-turned, turned), (OwnHead.Turned(-1), OwnHead.Turned(2)));
        Assert.Equal(OwnHead.Numbers(side, height), OwnHead.Numbers(side, height, OwnHead.Turned(0)));
        var (head, climb) = OwnHead.Numbers(side, height, turned);
        var seen = Vector3.Transform(OwnHead.Way(head * DragonTables.RideAim.SideAt1, climb * DragonTables.RideAim.HeightAt1 + DragonTables.RideAim.HeightAt0), HuntWay.Level((float)turned));
        Assert.True((seen - OwnHead.Way(side, height)).Length() < 0.001f, $"{seen}");
    }
}
