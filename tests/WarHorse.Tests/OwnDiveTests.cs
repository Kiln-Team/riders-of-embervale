// SPDX-License-Identifier: MIT
// Ridden dragon dive strike: triggers, warning and pull-out, crater and climb-out, whole-ground and hard landings,
// water/Shroud/cave/base/cap rules, mid-dive abort safety, harm falloff, camera pullback, and second-player visibility.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnDiveTests
{
    private static readonly EntityId Ann = FakeOwn.Ann;

    /// <summary>Ann flying level with W held at <paramref name="high"/> m over flat ground.</summary>
    private static FakeOwn Up(double high, float forward = 1, PlayerInputButtons keys = 0)
    {
        var game = FakeOwn.Flying();
        game.Hold(forward, 0, keys).Run(5);
        var land = FakeOwn.Home.Y + game.Dragon.Feet.Y - high;
        game.High = (_, _) => land;
        return game;
    }

    private static double Over(FakeOwn game) => game.Dragon.Feet.Y - (game.High(FakeOwn.Home.X + game.Dragon.Feet.X, FakeOwn.Home.Z + game.Dragon.Feet.Z)!.Value - FakeOwn.Home.Y);

    /// <summary>Flies Ann back up to <paramref name="high"/> m over flat ground from standing so she can dive again.</summary>
    private static void ClimbTo(FakeOwn game, double high)
    {
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        game.Pitch = Wings.LevelLook;
        game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.15);
        game.Hold(1).Run(10, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        game.Pitch = Wings.LevelLook;
        game.Hold(1).Run(4);
        var land = FakeOwn.Home.Y + game.Dragon.Feet.Y - high;
        game.High = (_, _) => land;
    }

    // ----------------------------------------------------------------------------------------------- triggers & crater climb-out

    [Theory]
    [InlineData(45, -80, false)]
    [InlineData(60, -75, false)]
    [InlineData(100, -80, false)]
    [InlineData(70, -80, true)]
    public void SteepDiveFrom40mOrMoreStrikesCraterAndClimbsOut(double high, double pitch, bool sprint)
    {
        var game = Up(high, 1, sprint ? PlayerInputButtons.Sprint : 0).Seen();
        game.Pitch = pitch;

        var warned = false;
        var committedAt = double.NaN;
        var struckAt = double.NaN;
        var climbsAt = double.NaN;
        game.Run(12, () =>
        {
            if (game.Ride.DiveWarning) warned = true;
            if (double.IsNaN(committedAt) && game.Ride.Phase == OwnPhase.Dives) committedAt = game.Clock;
            if (double.IsNaN(struckAt) && game.Signs.Any(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now })) struckAt = game.Clock;
            if (double.IsNaN(climbsAt) && game.Signs.Any(s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Sign })) climbsAt = game.Clock;
            return game.Ride.Phase == OwnPhase.Stands;
        });

        Assert.True(warned, "expected dive warning before commit");
        Assert.Contains(game.Views, v => v.Landing == OwnLanding.Dives);
        Assert.True(game.DivePrepares > 0);
        Assert.False(double.IsNaN(committedAt));
        Assert.False(double.IsNaN(struckAt));
        Assert.False(double.IsNaN(climbsAt));
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Empty(game.Lines);

        // Fireball + crater + edge break + climb-out signs all fired in order, no bomb_stuck loop (short crater stay <= 1.5 s).
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign });
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Sign });
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Now });
        Assert.InRange(climbsAt - struckAt, 1.2, 1.6);
        Assert.Contains("bomb_land", game.Dragon.Clips);
        Assert.Contains("bomb_out", game.Dragon.Clips);
        Assert.DoesNotContain("bomb_stuck", game.Dragon.Clips);
        Assert.Contains(game.DiveDigs, d => !d.Edge);
        Assert.Contains(game.DiveDigs, d => d.Edge);

        // Half breath spent, 40 s cooldown active, 1 crater counted.
        Assert.InRange(game.Ride.Wind.Share, 0.35, 0.55);
        Assert.True(game.Ride.DiveLimits.CooldownLeft(game.Clock) > 30);
        Assert.Equal(1, game.Ride.DiveLimits.CratersInLastHour(game.Clock));

        // Camera pulled back for dive and returned to Steers on the rim; rider stayed seated using existing poses only.
        Assert.Equal([true, false], game.DiveViews.Select(v => v.Dives).ToArray());
        Assert.Contains(RidePose.Low, game.Poses);
        Assert.Contains(RidePose.Pulls, game.Poses);
        Assert.True(game.Ride.Carries);
        Assert.InRange(Over(game), -0.4, 0.4);

        // Rider has full ground control on the rim and can immediately take off again.
        game.Pitch = Wings.LevelLook;
        game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.15);
        game.Hold(1).Run(10, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
    }

    // ----------------------------------------------------------------------------------------------- owner's real landings stay landings

    [Theory]
    [InlineData(0, 41)]
    [InlineData(9, 41)]
    [InlineData(0, 15)]
    [InlineData(9, 15)]
    public void OwnersRealLandingsAt41And15MsFrom0And9mStayLandings(double startHeight, double targetSpeed)
    {
        var game = FakeOwn.Flying();
        // Settle at roughly the owner's speed (boosted down to ~41 m/s or braked to ~15 m/s) before starting the landing.
        if (targetSpeed > 36)
        {
            game.Hold(1, 0, PlayerInputButtons.Sprint).Run(1.2);
            game.Hold(1).Run(0.1);
        }
        else
        {
            game.Hold(-1).Run(4);
        }
        var land = FakeOwn.Home.Y + game.Dragon.Feet.Y - Math.Max(startHeight, 0.5);
        game.High = (_, _) => land;
        game.Pitch = targetSpeed > 30 ? -24 : -18;
        game.Hold(targetSpeed > 30 ? 0 : -1).Run(25, () => game.Ride.Phase == OwnPhase.Stands);

        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Bomb);
        Assert.Empty(game.DiveDigs);
        Assert.DoesNotContain(game.Views, v => v.Landing == OwnLanding.Dives);
        Assert.Empty(game.Lines);
    }

    [Theory]
    [InlineData(30, -80, 1)]   // too low (< 40 m start height)
    [InlineData(80, -40, 1)]   // too shallow (flatter than 55 deg)
    [InlineData(80, -80, 0)]   // forward not held (glide only)
    public void ShallowLowOrGlidingDivesNeverTriggerDiveStrike(double high, double pitch, float forward)
    {
        var game = Up(high, forward);
        game.Pitch = pitch;
        game.Run(5, () => game.Ride.Phase == OwnPhase.Dives || game.Dragon.Touched > 0 && Over(game) < 1);
        Assert.NotEqual(OwnPhase.Dives, game.Ride.Phase);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Bomb);
        Assert.Empty(game.DiveDigs);
    }

    // ----------------------------------------------------------------------------------------------- pull-out until 0.5 s before

    [Theory]
    [InlineData("look_up")]
    [InlineData("space")]
    [InlineData("sneak")]
    [InlineData("release_w")]
    [InlineData("fire")]
    public void PullingOutWorksUntilHalfASecondBefore(string how)
    {
        var game = Up(120, 1);
        game.Pitch = -80;
        // Run until dive warning is active (1.5 s before strike), well before the 0.5 s commit point.
        game.Run(6, () => game.Ride.DiveWarning);
        Assert.True(game.Ride.DiveWarning);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign });

        // Pull out cleanly about 0.6–0.9 s before impact.
        game.Run(0.3);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        switch (how)
        {
            case "look_up":
                game.Pitch = 15;
                game.Run(2.5);
                break;
            case "space":
                game.Pitch = Wings.LevelLook;
                game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.15);
                game.Hold(1).Run(2.0);
                break;
            case "sneak":
                game.Pitch = -20;
                game.Hold(1, 0, PlayerInputButtons.Sneak).Run(0.15);
                game.Hold(1).Run(25, () => game.Ride.Phase == OwnPhase.Stands);
                break;
            case "release_w":
                game.Pitch = Wings.LevelLook;
                game.Hold(0).Run(2.5);
                break;
            case "fire":
                game.Aims(true).Run(2.0);
                break;
        }

        Assert.False(game.Ride.DiveWarning);
        Assert.NotEqual(OwnPhase.Dives, game.Ride.Phase);
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Over });
        Assert.DoesNotContain(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Empty(game.DiveDigs);
        Assert.Equal(0, game.Ride.DiveLimits.CooldownLeft(game.Clock));
        if (how == "sneak") Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        else Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
    }

    // ----------------------------------------------------------------------------------------------- breath & cooldown -> drop

    [Fact]
    public void NotEnoughBreathDoesHardLandingDropWithoutHoleAndExplainsWhy()
    {
        var game = Up(90, 1);
        // Drain breath below 50% by breathing fire first.
        game.Fires(true).Run(8.5);
        game.Fires(false).Run(0.5);
        Assert.True(game.Ride.Wind.Share < OwnDive.BreathCost, $"share={game.Ride.Wind.Share}");
        // Reposition 90 m over ground and dive steeply.
        var land = FakeOwn.Home.Y + game.Dragon.Feet.Y - 90;
        game.High = (_, _) => land;
        var foe = new EntityId(1500);
        game.Pitch = -80;
        game.Run(6, () => game.Ride.Phase == OwnPhase.Dives);
        Assert.Equal(OwnPhase.Dives, game.Ride.Phase);
        Assert.Equal(OwnDiveKind.Drop, game.Ride.ActiveDive!.Kind);
        // Place an enemy right at the drop point to verify minor harm.
        game.Near.Add((foe, FakeOwn.World(game.Ride.ActiveDive.Spot + new Vector3(2, 0, 0)), OwnFoeKind.Ordinary));
        game.Run(5, () => game.Ride.Phase == OwnPhase.Stands);

        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Contains("own-dragon/dive-no-breath", game.Lines);
        Assert.Contains("drop", game.Dragon.Clips);
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Drop, Phase: DragonPhase.Now });
        Assert.DoesNotContain(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Empty(game.DiveDigs);
        Assert.Equal(0, game.Ride.DiveLimits.CooldownLeft(game.Clock));
        var hit = Assert.Single(game.DiveStrikes);
        Assert.Equal(foe, hit.Foe);
        Assert.False(hit.Heavy);
        Assert.InRange(hit.Share, 0.3, 0.45);
    }

    [Fact]
    public void CooldownBlocksSecondDiveWithDropUntil40SecondsPass()
    {
        var game = Up(90, 1);
        game.Pitch = -80;
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(1, game.Ride.DiveLimits.CratersInLastHour(game.Clock));

        // Immediately climb back up and dive again within 40 s -> hard landing (drop) with wait line.
        ClimbTo(game, 90);
        game.Signs.Clear();
        game.DiveDigs.Clear();
        game.Lines.Clear();
        game.Pitch = -80;
        game.Run(10, () => game.Ride.Phase == OwnPhase.Stands);

        Assert.Contains("own-dragon/dive-wait", game.Lines);
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Drop, Phase: DragonPhase.Now });
        Assert.DoesNotContain(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Empty(game.DiveDigs);

        // Wait until cooldown expires (> 40 s) and breath recovers -> next dive strikes with crater again!
        ClimbTo(game, 90);
        game.Pitch = Wings.LevelLook;
        game.Hold(0).Run(42);
        var land = FakeOwn.Home.Y + game.Dragon.Feet.Y - 90;
        game.High = (_, _) => land;
        game.Signs.Clear();
        game.Lines.Clear();
        game.Hold(1).Pitch = -80;
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);

        Assert.Empty(game.Lines);
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Contains(game.DiveDigs, d => !d.Edge);
        Assert.Equal(2, game.Ride.DiveLimits.CratersInLastHour(game.Clock));
    }

    // ----------------------------------------------------------------------------------------------- base, water, shroud, cave, 6/hour cap

    /// <summary>Real HuntGround checks base / story / FireDestroys rules: no hole at a base unless AlsoBases + may build.</summary>
    [Theory]
    [InlineData(OwnLand.Theirs, FireDestroys.WildAndRuins, false)]
    [InlineData(OwnLand.Spared, FireDestroys.AlsoBases, false)]
    [InlineData(OwnLand.Wild, FireDestroys.Nothing, false)]
    [InlineData(OwnLand.Theirs, FireDestroys.AlsoBases, true)]
    public void NoHoleAtABaseOrProtectedLandStrikesOnWholeGroundWithoutClimbOut(object landObj, object destroysObj, bool expectsHole)
    {
        var landKind = (OwnLand)landObj;
        var destroys = (FireDestroys)destroysObj;
        var world = new TestGroundWorld(landKind, destroys);
        var hg = new HuntGround(world, null, 1) { NetHangs = false };
        var game = Up(90, 1);
        // Drive HuntGround through PrepareDive + Step just as LiveOwnDragons does during the warning window.
        game.OnPrepareDive = (_, way) =>
        {
            hg.DivesTo(Vector3.Zero, way: way);
            hg.Step(1 / 30.0, []);
        };
        game.DiveHoleCheck = (spot, way) =>
        {
            for (var i = 0; i < 6 && hg.DivesTo(Vector3.Zero, way: way) is null; i++) hg.Step(1 / 30.0, []);
            var depth = hg.DivesTo(Vector3.Zero, out var why, way: way);
            return depth is > 0 ? new(depth.Value, hg.BowlMay(Vector3.Zero, way)) : new(0, false, why);
        };
        var foe = new EntityId(1600);
        game.Pitch = -80;
        game.Run(6, () => game.Ride.Phase == OwnPhase.Dives);
        Assert.Equal(OwnPhase.Dives, game.Ride.Phase);
        Assert.Equal(expectsHole ? OwnDiveKind.Crater : OwnDiveKind.Whole, game.Ride.ActiveDive!.Kind);
        game.Near.Add((foe, FakeOwn.World(game.Ride.ActiveDive.Spot + new Vector3(3, 0, 0)), OwnFoeKind.Ordinary));
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);

        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        // Fireball + full harm happen either way; crater also adds the climb-out hand-slam burst!
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        var hits = game.DiveStrikes.Where(s => s.Foe == foe).ToList();
        Assert.Equal(expectsHole ? 2 : 1, hits.Count);
        Assert.True(hits[0].Heavy);
        Assert.True(hits[0].Share >= 4.0);
        if (expectsHole)
        {
            Assert.Contains(game.DiveDigs, d => !d.Edge);
            Assert.Contains("bomb_out", game.Dragon.Clips);
        }
        else
        {
            Assert.Empty(game.DiveDigs);
            Assert.DoesNotContain("bomb_out", game.Dragon.Clips);
            Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Climbs);
            Assert.Equal(0, game.Ride.DiveLimits.CratersInLastHour(game.Clock));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OverWaterSheAutoPullsOutAndNeverDivesIn(bool deepLake)
    {
        var game = Up(100, 1);
        if (deepLake)
        {
            var surface = game.Dragon.Feet.Y - 100;
            game.High = (_, _) => FakeOwn.Home.Y + surface - 30;
            game.Lake = surface;
        }
        else
        {
            game.Water = _ => true;
        }
        game.Pitch = -80;
        var lowest = double.MaxValue;
        game.Run(6, () =>
        {
            var surface = deepLake ? game.Lake : game.High(0, 0)!.Value - FakeOwn.Home.Y;
            lowest = Math.Min(lowest, game.Dragon.Feet.Y - surface);
            return game.Ride.Phase != OwnPhase.Flies;
        });

        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.True(lowest > 4, $"dipped too close to water: {lowest:0.0} m");
        Assert.DoesNotContain(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Empty(game.DiveDigs);
    }

    [Fact]
    public void OverDeadlyShroudSheRefusesAndPullsOut()
    {
        var game = Up(100, 1);
        game.Shroud = _ => true;
        game.Pitch = -80;
        game.Run(5, () => game.Ride.Phase != OwnPhase.Flies);

        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Contains("own-dragon/dive-shroud", game.Lines);
        Assert.DoesNotContain(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Empty(game.DiveDigs);
    }

    [Theory]
    [InlineData("ceiling")]
    [InlineData("wall_ahead")]
    public void InACaveWithNoRoomToClimbOutSheDoesHardLanding(string obstacle)
    {
        var game = Up(90, 1);
        game.Hidden = obstacle == "ceiling"
            ? (from, to) => to.Y - from.Y > 6
            : (from, to) => Math.Abs(to.Y - from.Y) < 1 && (to - from).Length() > 3;
        game.Pitch = -80;
        game.Run(6, () => game.Ride.Phase == OwnPhase.Dives);
        Assert.Equal(OwnPhase.Dives, game.Ride.Phase);
        Assert.Equal(OwnDiveKind.Drop, game.Ride.ActiveDive!.Kind);
        game.Run(6, () => game.Ride.Phase == OwnPhase.Stands);

        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Contains("own-dragon/dive-no-room", game.Lines);
        Assert.Contains("drop", game.Dragon.Clips);
        Assert.DoesNotContain("bomb_out", game.Dragon.Clips);
        Assert.Empty(game.DiveDigs);
    }

    [Fact]
    public void HourlyCraterCapAllowsSixDigsThenWholeGroundAndLogs()
    {
        var limits = new OwnDiveLimits();
        for (var i = 0; i < OwnDiveLimits.MaxCratersPerHour; i++)
        {
            Assert.True(limits.CanDig(i * 50));
            limits.RecordStrike(i * 50, dug: true);
        }
        Assert.False(limits.CanDig(OwnDiveLimits.MaxCratersPerHour * 50));
        // Whole-ground strikes do not consume crater slots.
        Assert.Equal(6, limits.CratersInLastHour(500));
        // After 1 hour passes from the 1st crater, a slot frees up.
        Assert.True(limits.CanDig(3601));

        // End-to-end through OwnRide: 7th dive in an hour strikes on whole ground and logs why.
        var game = Up(90, 1);
        for (var i = 0; i < OwnDiveLimits.MaxCratersPerHour; i++)
            game.Ride.DiveLimits.RecordStrike(game.Clock - 500 + i * 50, dug: true);
        Assert.Equal(0, game.Ride.DiveLimits.CooldownLeft(game.Clock));
        game.Pitch = -80;
        game.Run(6, () => game.Ride.Phase == OwnPhase.Dives);
        Assert.Equal(OwnDiveKind.Whole, game.Ride.ActiveDive!.Kind);
        game.Run(6, () => game.Ride.Phase == OwnPhase.Stands);

        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Empty(game.DiveDigs);
        Assert.Contains(game.Trace, l => l.Contains("6 craters in the last hour", StringComparison.Ordinal));
    }

    // ----------------------------------------------------------------------------------------------- mid-dive death / leave / portal / dismount

    [Theory]
    [InlineData("warning", "died")]
    [InlineData("descent", "died")]
    [InlineData("crater", "died")]
    [InlineData("crater", "disconnected")]
    [InlineData("crater", "portal")]
    [InlineData("crater", "lets_go")]
    [InlineData("climb_out", "died")]
    [InlineData("crater", "body_gone")]
    public void RiderLeavesDiesPortalsOrBodyLostMidDiveNeverThrowsAndCleansUp(string stage, string eventKind)
    {
        var game = Up(100, 1).Seen();
        game.Pitch = -80;
        switch (stage)
        {
            case "warning":
                game.Run(6, () => game.Ride.DiveWarning);
                Assert.True(game.Ride.DiveWarning);
                break;
            case "descent":
                game.Run(6, () => game.Ride.Phase == OwnPhase.Dives);
                Assert.Equal(OwnPhase.Dives, game.Ride.Phase);
                Assert.False(game.Ride.ActiveDive!.Struck);
                break;
            case "crater":
                game.Run(8, () => game.Ride.ActiveDive is { Struck: true, Climbing: false });
                Assert.True(game.Ride.ActiveDive!.Struck);
                break;
            case "climb_out":
                game.Run(10, () => game.Ride.ActiveDive is { Climbing: true });
                Assert.True(game.Ride.ActiveDive!.Climbing);
                break;
        }

        var ride = game.Ride;
        switch (eventKind)
        {
            case "died": game.Throws(RideReason.Forced); break;
            case "disconnected": game.Throws(RideReason.Disconnected); break;
            case "portal": game.Throws(RideReason.OwnerUnloaded); break;
            case "lets_go": game.Hold(0, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Jump); break;
            case "body_gone": game.Dragon.Gone = true; break;
        }

        game.Run(2);
        // If aborted before strike, Bomb Over must clean up warning VFX/rings.
        if (stage is "warning" or "descent" && eventKind != "body_gone")
            Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Over });

        // Camera pullback must be cleared (or ended cleanly) and dragon must never remain stuck in Dives.
        if (eventKind == "body_gone")
        {
            Assert.Equal(OwnPhase.Over, ride.Phase);
            Assert.Null(game.All.RideOf(Ann));
        }
        else
        {
            Assert.Equal(OwnPhase.Goes, ride.Phase);
            Assert.Equal(eventKind == "lets_go" ? OwnEnd.LetGo : OwnEnd.Broken, ride.End);
            Assert.False(ride.Carries);
            if (stage != "warning") Assert.False(game.DiveViews[^1].Dives);
            // Dragon flies safely up and away, never nose-diving back into the crater.
            Assert.True(game.Dragon.Velocity.Y >= 0, $"velocity after abort: {game.Dragon.Velocity}");
        }
    }

    // ----------------------------------------------------------------------------------------------- harm falloff & spared

    [Fact]
    public void HarmFalloffWithin9mTo14mAndSparedList()
    {
        Assert.Equal(1.0, OwnDive.HarmShare(0, 9, 14), 6);
        Assert.Equal(1.0, OwnDive.HarmShare(9, 9, 14), 6);
        Assert.Equal(0.5, OwnDive.HarmShare(11.5, 9, 14), 6);
        Assert.Equal(0.0, OwnDive.HarmShare(14, 9, 14), 6);
        Assert.Equal(0.0, OwnDive.HarmShare(20, 9, 14), 6);

        var game = Up(90, 1);
        game.Pitch = -80;
        game.Run(6, () => game.Ride.Phase == OwnPhase.Dives);
        var spot = game.Ride.ActiveDive!.Spot;

        EntityId nearOrd = new(1701), edgeOrd = new(1702), midStrong = new(1703), farOrd = new(1704), highOrd = new(1705), boss = new(1706);
        game.Near.Add((nearOrd, FakeOwn.World(spot + new Vector3(3, 0, 0)), OwnFoeKind.Ordinary));
        game.Near.Add((edgeOrd, FakeOwn.World(spot + new Vector3(9, 0, 0)), OwnFoeKind.Ordinary));
        game.Near.Add((midStrong, FakeOwn.World(spot + new Vector3(11.5f, 0, 0)), OwnFoeKind.Strong));
        game.Near.Add((farOrd, FakeOwn.World(spot + new Vector3(15, 0, 0)), OwnFoeKind.Ordinary));
        game.Near.Add((highOrd, FakeOwn.World(spot + new Vector3(2, 8, 0)), OwnFoeKind.Ordinary));
        game.Near.Add((boss, FakeOwn.World(spot + new Vector3(5, 0, 0)), OwnFoeKind.Boss));

        // Kiln reserves 1..1023 for players. Even a bad candidate list must never hurt one.
        game.Near.Add((FakeOwn.Ann, FakeOwn.World(spot), OwnFoeKind.Ordinary));
        game.Near.Add((FakeOwn.Ben, FakeOwn.World(spot), OwnFoeKind.Ordinary));
        game.Near.Add((game.Ride.Body, FakeOwn.World(spot), OwnFoeKind.Ordinary));
        // Step just past impact (0.50 s) before climb-out hand slam.
        game.Run(0.8);
        var hits = game.DiveStrikes.ToDictionary(h => h.Foe);
        Assert.Equal(OwnNumbers.Burns(OwnFoeKind.Ordinary) * OwnDive.DiveBreaths, hits[nearOrd].Share, 3);
        Assert.Equal(OwnNumbers.Burns(OwnFoeKind.Ordinary) * OwnDive.DiveBreaths, hits[edgeOrd].Share, 3);
        Assert.Equal(OwnNumbers.Burns(OwnFoeKind.Strong) * OwnDive.DiveBreaths * 0.5, hits[midStrong].Share, 3);
        Assert.Equal(OwnNumbers.Burns(OwnFoeKind.Boss) * OwnDive.DiveBreaths, hits[boss].Share, 4);
        Assert.All(hits.Values, h => Assert.Equal(Ann, h.Rider));
        Assert.False(hits.ContainsKey(game.Ride.Body));
        Assert.All(hits.Values, h => Assert.True(h.Heavy));
        Assert.False(hits.ContainsKey(farOrd));
        Assert.False(hits.ContainsKey(highOrd));
        Assert.False(hits.ContainsKey(Ann));
        Assert.False(hits.ContainsKey(FakeOwn.Ben));
    }

    // ----------------------------------------------------------------------------------------------- second players & slow server

    [Fact]
    public void SecondPlayersSeeDiveThroughDragonShowDiveSeenAndDiveShow()
    {
        var showHost = new FakeShowHost();
        var show = new DragonShow(showHost);
        var game = Up(90, 1);
        game.OnSign = sign => show.Does(sign);
        game.Pitch = -80;
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);

        Assert.Contains(showHost.Felts, f => f is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign });
        Assert.Contains(showHost.Felts, f => f is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Contains(showHost.Felts, f => f is { What: DragonDoes.Climbs, Phase: DragonPhase.Sign });
        Assert.Contains(showHost.Felts, f => f is { What: DragonDoes.Climbs, Phase: DragonPhase.Now });
        Assert.True(showHost.Jolted > 0, "bystanders should feel impact and climb-out shakes");

        // Feed the Bomb Sign & Now words into a bystander's DiveShow (20 m from strike): flash/sound/FOV fire, NO cutscene film.
        var bombNow = showHost.Felts.First(f => f is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        var bombSign = showHost.Felts.First(f => f is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign });
        var screen = new FakeDiveScreen(bombNow.At with { X = bombNow.At.X + 20 });
        var diveShow = new DiveShow(screen);
        diveShow.Ridden(bombSign);
        diveShow.Step(0, 1);
        Assert.False(diveShow.Runs);
        diveShow.Ridden(bombNow);
        diveShow.Step(0.5, 1);
        diveShow.Step(0.7, 1);
        diveShow.Step(1.2, 1);
        Assert.False(diveShow.Runs);
        Assert.Contains(DiveSeen.Blow, screen.Heard);
        Assert.Contains(DiveSeen.Front, screen.Heard);
        Assert.True(screen.Effects > 0);
        // A warning for another rider cannot cut off this impact. The same dragon can strike again.
        diveShow.Ridden(bombSign with { Body = new(2500) });
        diveShow.Ridden(bombNow with { Body = new(2500) });
        diveShow.Step(1.3, 1);
        diveShow.Ridden(bombNow);
        diveShow.Step(45, 1);
        Assert.Equal(3, screen.Heard.Count(cue => cue == DiveSeen.Blow));
    }

    [Fact]
    public void ShallowOrRefusedCraterDigStillLandsLevelOnRim()
    {
        var game = Up(90, 1);
        game.CraterLowersGround = false;
        game.Pitch = -80;
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.InRange(Over(game), -0.4, 0.4);
    }

    [Fact]
    public void SlowServerStepsCompleteDiveCleanly()
    {
        var game = Up(100, 1);
        game.Step = 0.12;
        game.Pitch = -80;
        game.Run(15, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Now });
        Assert.Contains(game.DiveDigs, d => !d.Edge);
    }

    private static FakeOwn DiveToStand(string kind, Action<FakeOwn>? world = null)
    {
        var game = Up(50, 1);
        if (kind == "whole") game.DiveHoleCheck = (_, _) => new DiveHole(0, false, "rock");
        else if (kind == "drop") game.Ride.DiveLimits.RecordStrike(game.Clock, false);
        world?.Invoke(game);
        game.Pitch = -80;
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        return game;
    }

    [Theory]
    [InlineData("crater", 8)]
    [InlineData("whole", 8)]
    [InlineData("drop", 8)]
    [InlineData("whole", 100)]
    public void FinishingADiveSeesNearbyRocksForWalkAndDismount(string kind, int lookTakes)
    {
        var probe = DiveToStand(kind);
        var (stood, yaw) = (probe.Ride.Feet!.Feet, probe.Ride.Feet.Yaw);
        var level = HuntWay.Level(yaw);

        // Walk: freestanding rock 6 m straight ahead of where the dive ends (only in Things).
        var rockAt = stood + Vector3.Transform(new Vector3(0, 0, 6), level);
        var walk = DiveToStand(kind, g =>
        {
            g.LookTakes = lookTakes;
            g.Things.Add(new("rock", FakeOwn.World(rockAt + new Vector3(-2, 0, -2)), FakeOwn.World(rockAt + new Vector3(2, 5, 2))));
        });
        Assert.True(Vector3.Distance(walk.Ride.Feet!.Feet, stood) < 0.05f, $"{walk.Ride.Feet.Feet} vs {stood}");
        if (lookTakes <= 8) Assert.NotEmpty(walk.Ride.Feet.Solids);
        walk.Yaw = yaw;
        walk.Pitch = Wings.LevelLook;
        walk.Hold(1);
        var nearest = float.MaxValue;
        for (var end = walk.Clock + 35; walk.Clock < end;)
        {
            walk.Run(0.1);
            foreach (var thing in walk.Things)
                if (OwnBox.Of(FakeOwn.Off(thing.Min), FakeOwn.Off(thing.Max), walk.Ride.Feet.Feet, 0) is { Top: > 2.7f, Foot: < 6 } box)
                    nearest = MathF.Min(nearest, box.Away);
        }
        var ahead = Vector3.Transform(walk.Ride.Feet.Feet - stood, Quaternion.Inverse(level)).Z;
        Assert.True(ahead > 14, $"{kind} (takes {lookTakes}): ahead {ahead:0.0}");
        Assert.True(nearest > OwnNumbers.SolidWide - 0.3f, $"{kind} (takes {lookTakes}): nearest {nearest:0.00}");

        // Dismount: freestanding rock occupies her left dismount spot where the dive ends.
        var left = stood + Vector3.Transform(ClimbsOffWay.Level(MountSide.Left), level);
        var dismount = DiveToStand(kind, g =>
        {
            g.LookTakes = lookTakes;
            g.Things.Add(new("rock", FakeOwn.World(left - new Vector3(0.6f, 0.2f, 0.6f)), FakeOwn.World(left + new Vector3(0.6f, 1.1f, 0.6f))));
        });
        Assert.True(Vector3.Distance(dismount.Ride.Feet!.Feet, stood) < 0.05f, $"{dismount.Ride.Feet.Feet} vs {stood}");
        if (lookTakes <= 8) Assert.NotEmpty(dismount.Ride.Feet.Solids);
        dismount.Pitch = Wings.LevelLook;
        dismount.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        dismount.Hold().Run(16, () => dismount.Ride.Phase == OwnPhase.GetsOff);
        Assert.Equal(OwnPhase.GetsOff, dismount.Ride.Phase);
        Assert.Equal(MountSide.Right, dismount.WayOff!.Side);
        Assert.True(dismount.Ride.Feet.IsTaken(left));
    }

    // ----------------------------------------------------------------------------------------------- tiny test doubles

    private sealed class TestGroundWorld(OwnLand land, FireDestroys destroys) : IHuntGroundWorld
    {
        public FireDestroys Destroys => destroys;
        public float? Ground(Vector3 at) => 0;
        public OwnLand Whose(Vector3 at, float radius, HuntDig? place = null) => land;
        public bool? Water(Vector3 at) => false;
        public bool? Deadly(Vector3 feet) => false;
        public void Digs(in HuntDig dig, Action<bool> changed) => changed(true);
        public void Bowls(in HuntDig dig, Func<Vector3, float?> was, Action<bool> changed) => changed(true);
    }

    private sealed class FakeShowHost : IDragonShowHost
    {
        internal readonly List<DragonFeltWord> Felts = [];
        internal int Jolted;
        public double? Ground(WorldPosition from, double down) => 0;
        public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => (default, Quaternion.Identity);
        public float Size(EntityId body) => 1;
        public void Tell(DragonBreathWord word) { }
        public void Tell(DragonFeltWord word) => Felts.Add(word);
        public void Tell(DragonStruckWord word) { }
        public void Tell(DragonCloudWord word) { }
        public EffectsAmount Amount => EffectsAmount.Full;
        public void Tell(EntityId on, DragonLandedWord word) { }
        public void Jolts(WorldPosition at, in FeltShake shake, double hard) => Jolted++;
        public void Jolts(EntityId rider, double metres) => Jolted++;
        public void Tell(DragonBurnsWord word) { }
    }

    private sealed class FakeDiveScreen(WorldPosition here) : IDiveScreen
    {
        internal readonly List<string> Heard = [];
        internal int Effects;
        public WorldPosition? Here() => here;
        public CinemaShots Shots => CinemaShots.All;
        public bool Flashes => true;
        public string? NeedsOwnView() => null;
        public int Presses => 0;
        public void Film(CameraOverride view) { }
        public void FilmEnds() { }
        public bool Films => false;
        public void Bars(bool there) { }
        public ScreenHandle Screen(ScreenEffect effect) => new((uint)++Effects);
        public void Stop(ScreenHandle effect, bool atOnce) { }
        public void Hear(string cue, double volume) => Heard.Add(cue);
        public void Says(string line) { }
    }
}
