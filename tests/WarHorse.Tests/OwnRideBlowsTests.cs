// SPDX-License-Identifier: MIT
// Fighting from the back of one's own dragon: bite on left click, wing swipe, slam, tail lash and gust on the four mount keys, and gust in a hover.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnRideBlowsTests
{
    private static readonly EntityId Ann = FakeOwn.Ann;

    /// <summary>Ann sits on her dragon, standing on level ground and ready to strike.</summary>
    private static FakeOwn RidingOnGround()
    {
        var game = new FakeOwn();
        Assert.True(game.All.Give(Ann, "b").Ok && game.All.Call(Ann).Ok);
        game.Run(90, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Waits);
        game.AnnAt = game.Dragon.Feet + new Vector3(-4, 0, 3);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        game.Prompt!(Ann);
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        game.Run(10, () => game.Ride.Feet!.IsStanding);
        game.Yaw = game.Ride.Feet!.Yaw;
        game.Pitch = 0;
        game.Dragon.Clips.Clear();
        game.BlowHits.Clear();
        game.Signs.Clear();
        game.MoveWaits.Clear();
        game.Pushed.Clear();
        game.Cues.Clear();
        return game;
    }

    private static WorldPosition Rel(FakeOwn game, float right, float ahead, float up = 0)
    {
        var feet = game.Ride.Feet is { } f ? f.Feet : game.Dragon.Feet;
        var yaw = game.Ride.Feet is { } g ? g.Yaw : (float)game.Ride.Way!.Heading;
        return FakeOwn.World(feet + Vector3.Transform(new Vector3(right, up, ahead), HuntWay.Level(yaw)));
    }

    [Fact]
    public void BiteStrikesSingleClosestTargetWithDirectionAndWait()
    {
        var game = RidingOnGround();
        var near = new EntityId(1500);
        var closer = new EntityId(1501);
        game.Near.Add((near, Rel(game, 0, 3.5f), OwnFoeKind.Ordinary));
        game.Near.Add((closer, Rel(game, 0, 6.4f), OwnFoeKind.Ordinary));

        Assert.Equal(OwnMoves.Ground, game.Ride.AvailableMoves);
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(1.3);

        // Single target: squarest target in jaws struck once with pierce damage, dust, sound, and camera shake.
        var (_, hit) = Assert.Single(game.BlowHits);
        Assert.Equal(closer, hit.Target);
        Assert.Equal(OwnBlow.Bite, hit.Blow);
        Assert.Equal(DamageType.Pierce, hit.Kind);
        Assert.Equal(OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Ordinary, game.RiderLevel, 1), hit.Amount);
        Assert.Contains(HuntClips.Timing(HuntBlow.Bite).Clip.Name, game.Dragon.Clips);
        Assert.Contains(game.Signs, s => s.Sign.What == DragonDoes.Bite && s.Sign.Phase == DragonPhase.Now);
        Assert.Contains(game.Pushed, p => p.Push == AirPush.Hits);
        Assert.Contains(DragonKinds.Snarls, game.Cues);

        // Wait (1.5 s): biting immediately again does nothing; after 1.5 s it bites again to the right when looking right.
        game.BlowHits.Clear();
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(0.1);
        Assert.Equal(OwnBlow.None, game.Ride.ActiveBlow);

        game.Run(0.4);
        game.Near.Clear();
        var rightFoe = new EntityId(1502);
        game.Near.Add((rightFoe, Rel(game, 3.6f, 4.2f), OwnFoeKind.Ordinary));
        game.Yaw = game.Ride.Feet!.Yaw + 45;
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(1.2);
        var (_, rightHit) = Assert.Single(game.BlowHits);
        Assert.Equal((rightFoe, OwnBlow.BiteRight), (rightHit.Target, rightHit.Blow));
        Assert.Contains("bite_right", game.Dragon.Clips);
    }

    [Fact]
    public void BiteSnapsUpAtAnOverheadFoe()
    {
        var game = RidingOnGround();
        var flyer = new EntityId(1510);
        game.Near.Add((flyer, Rel(game, 0, HuntFlyers.JawsAhead, HuntFlyers.JawsUp - HuntFlyers.Middle), OwnFoeKind.Ordinary));
        game.Pitch = 25;

        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(1.8);

        var (_, hit) = Assert.Single(game.BlowHits);
        Assert.Equal((flyer, OwnBlow.SnapUp), (hit.Target, hit.Blow));
        Assert.Contains("snap_up", game.Dragon.Clips);
    }

    [Fact]
    public void WingSwipeFollowsLookAlternatesAheadAndHitsAllInReach()
    {
        var game = RidingOnGround();
        var left1 = new EntityId(1520);
        var left2 = new EntityId(1521);
        var right1 = new EntityId(1522);
        game.Near.Add((left1, Rel(game, -6, 0), OwnFoeKind.Ordinary));
        game.Near.Add((left2, Rel(game, -10, -3), OwnFoeKind.Ordinary));
        game.Near.Add((right1, Rel(game, 6, 0), OwnFoeKind.Ordinary));

        // Looking straight ahead: first swipe goes left, hits both left foes, not right foe.
        game.All.AsksMove(Ann, 1);
        game.Run(2.4);

        Assert.Equal([left1, left2], game.BlowHits.Select(h => h.Hit.Target).OrderBy(id => id.Value));
        Assert.Contains("swipe_left", game.Dragon.Clips);
        Assert.Contains(game.Signs, s => s.Sign.What == DragonDoes.Swipe && s.Sign.Phase == DragonPhase.Now);
        Assert.Contains(game.MoveWaits, w => w.Slot == 1 && Math.Abs(w.Seconds - OwnBlows.SwipeWait) < 0.01);

        // Wait out 3 s cooldown, still looking straight ahead: alternates to right swipe.
        game.BlowHits.Clear();
        game.Yaw = game.Ride.Feet!.Yaw;
        game.Run(1.0);
        game.All.AsksMove(Ann, 1);
        game.Run(2.4);
        Assert.Contains("swipe_right", game.Dragon.Clips);
    }

    [Fact]
    public void SlamHitsUnderHandsAndSendsShockwaveRingWithoutDoubleHitting()
    {
        var game = RidingOnGround();
        var close = new EntityId(1530);
        var ringFoe = new EntityId(1531);
        var flying = new EntityId(1532);
        game.Near.Add((close, Rel(game, 1, 3), OwnFoeKind.Ordinary));
        game.Near.Add((ringFoe, Rel(game, 0, 12), OwnFoeKind.Ordinary));
        game.Near.Add((flying, Rel(game, 0, 12, up: 5), OwnFoeKind.Ordinary));

        game.All.AsksMove(Ann, 2);
        game.Run(3.6);

        Assert.Equal(2, game.BlowHits.Count);
        var handHit = Assert.Single(game.BlowHits, h => h.Hit.Target == close).Hit;
        var ringHit = Assert.Single(game.BlowHits, h => h.Hit.Target == ringFoe).Hit;
        Assert.False(handHit.Ring);
        Assert.True(ringHit.Ring);
        Assert.True(handHit.Amount > ringHit.Amount);
        Assert.DoesNotContain(game.BlowHits, h => h.Hit.Target == flying);
        Assert.Contains("slam", game.Dragon.Clips);
        Assert.Contains(game.Signs, s => s.Sign.What == DragonDoes.Slam && s.Sign.Phase == DragonPhase.Now);
        Assert.Contains(game.MoveWaits, w => w.Slot == 2 && Math.Abs(w.Seconds - OwnBlows.SlamWait) < 0.01);
    }

    [Fact]
    public void TailLashHitsBehindAndGustThrowsSmallerEnemiesWithLittleHarm()
    {
        var game = RidingOnGround();
        var behind = new EntityId(1540);
        game.Near.Add((behind, Rel(game, -1, -5), OwnFoeKind.Ordinary));

        game.All.AsksMove(Ann, 3);
        game.Run(2.6);
        var (_, tailHit) = Assert.Single(game.BlowHits);
        Assert.Equal((behind, OwnBlow.LashLeft), (tailHit.Target, tailHit.Blow));
        Assert.Contains("tail_lash_left", game.Dragon.Clips);
        Assert.Contains(game.MoveWaits, w => w.Slot == 3 && Math.Abs(w.Seconds - OwnBlows.TailWait) < 0.01);

        // It is safe to change clips before the tail is home only for the return lash.
        Assert.True(game.Ride.Feet!.IsStriking);
        game.Run(DragonTables.Moment("tail_lash_left", "tailIsHome") - 2.6 + 0.1);
        Assert.False(game.Ride.Feet.IsStriking);

        // Gust hits smaller foe with ThrowIntoAir + big pushback and tiny harm, boss with Light + 0 pushback.
        game.BlowHits.Clear();
        game.Near.Clear();
        var small = new EntityId(1541);
        var boss = new EntityId(1542);
        game.Near.Add((small, Rel(game, 0, 8), OwnFoeKind.Ordinary));
        game.Near.Add((boss, Rel(game, 1, 9), OwnFoeKind.Boss));

        game.All.AsksMove(Ann, 4);
        game.Run(2.4);
        var smallHit = Assert.Single(game.BlowHits, h => h.Hit.Target == small).Hit;
        var bossHit = Assert.Single(game.BlowHits, h => h.Hit.Target == boss).Hit;
        Assert.Equal(HitReaction.ThrowIntoAir, smallHit.Reaction);
        Assert.True(smallHit.PushBack >= 120);
        Assert.True(smallHit.Amount < tailHit.Amount / 4);
        Assert.Equal(HitReaction.Light, bossHit.Reaction);
        Assert.Equal((byte)0, bossHit.PushBack);
        Assert.Contains("gust", game.Dragon.Clips);
        Assert.Contains(game.MoveWaits, w => w.Slot == 4 && Math.Abs(w.Seconds - OwnBlows.GustWait) < 0.01);
    }

    [Fact]
    public void HoverGustWorksInHoverAndNothingWorksInNormalFlight()
    {
        var game = FakeOwn.Flying();
        game.Run(1);
        Assert.Equal(OwnMoves.None, game.Ride.AvailableMoves);
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.All.AsksMove(Ann, 1);
        game.All.AsksMove(Ann, 4);
        game.Run(0.5);
        Assert.Equal(OwnBlow.None, game.Ride.ActiveBlow);

        // Brake to a stand in the air (hover): slot 4 becomes available and blows foes below back.
        game.Hold(forward: -1, keys: PlayerInputButtons.Sprint).Run(8, () => game.Ride.AvailableMoves == OwnMoves.Gust);
        Assert.Equal(OwnMoves.Gust, game.Ride.AvailableMoves);

        var below = new EntityId(1550);
        game.Near.Add((below, FakeOwn.World(game.Dragon.Feet + new Vector3(0, -10, 4)), OwnFoeKind.Ordinary));
        game.Signs.Clear();
        game.BlowHits.Clear();
        game.MoveWaits.Clear();

        // Slots 1..3 and bite still do nothing in hover.
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.All.AsksMove(Ann, 1);
        game.Run(0.1);
        Assert.Equal(OwnBlow.None, game.Ride.ActiveBlow);

        // Slot 4 plays storm_in -> storm_out and hits below with HoverGust.
        game.All.AsksMove(Ann, 4);
        game.Run(3.2);
        var (_, hit) = Assert.Single(game.BlowHits);
        Assert.Equal((below, OwnBlow.HoverGust, HitReaction.ThrowIntoAir), (hit.Target, hit.Blow, hit.Reaction));
        Assert.Contains("storm_in", game.Dragon.Clips);
        Assert.Contains("storm_out", game.Dragon.Clips);
        Assert.Contains(game.Signs, s => s.Sign.What == DragonDoes.Gust && s.Sign.Phase == DragonPhase.Now && s.Sign.Reach >= DragonFeel.FromAbove);
        Assert.Contains(game.MoveWaits, w => w.Slot == 4 && Math.Abs(w.Seconds - OwnBlows.GustWait) < 0.01);
    }

    [Fact]
    public void TakingOffOrTurningMidBlowFinishesCleanlyWithoutCuttingOff()
    {
        var game = RidingOnGround();
        var leaves = OwnBlows.Of(OwnBlow.Slam).Leaves;

        game.All.AsksMove(Ann, 2);
        game.Run(0.3);
        Assert.Equal("slam", game.Ride.Feet!.Clip.Shown);

        // Rider turns away and presses Jump to take off mid-slam: slam finishes to canLeave first, then she crouches and rises.
        game.Yaw = game.Ride.Feet.Yaw + 120;
        game.Hold(keys: PlayerInputButtons.Jump).Run(0.1);
        game.Hold();
        game.Run(leaves - 0.6);
        Assert.Equal("slam", game.Ride.Feet.Clip.Shown);
        Assert.Equal(OwnPart.Ground, game.Ride.Feet.Part);

        game.Run(1.0);
        Assert.True(game.Ride.Phase == OwnPhase.Flies || game.Ride.Feet is { Part: OwnPart.Crouches or OwnPart.Rises or OwnPart.Up });
    }

    [Fact]
    public void BaseProtectionDamageFactorAndMidBlowAbortAreSafe()
    {
        var game = RidingOnGround();
        var foe = new EntityId(1560);
        game.Near.Add((foe, Rel(game, 0, 6.4f), OwnFoeKind.Ordinary));
        game.InBase = _ => true;
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(1.6);
        Assert.Empty(game.BlowHits);

        // Server damage factor 0 deals no harm.
        game.InBase = null;
        game.Rule.DamageFactor = 0;
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(1.6);
        Assert.Empty(game.BlowHits);

        // Rider leaves mid-blow: zero exceptions, blow stops cleanly without landing harm.
        game.Rule.DamageFactor = 1;
        game.All.AsksMove(Ann, 2);
        game.Run(0.3);
        Assert.Equal(OwnBlow.Slam, game.Ride.ActiveBlow);
        game.All.Stop(Ann);
        game.Run(3.0);
        Assert.Empty(game.BlowHits);
    }

    [Fact]
    public void GettingOffDyingSleepingAndPortalMidBlowNeverThrowOrLandLateHarm()
    {
        // Getting off (Sneak -> lies down) waits until canLeave, then lies down and dismounts cleanly.
        var getOff = RidingOnGround();
        getOff.All.AsksMove(Ann, 1);
        getOff.Run(0.2);
        getOff.Hold(keys: PlayerInputButtons.Sneak).Run(0.1);
        getOff.Hold().Run(1.0);
        Assert.Equal("swipe_left", getOff.Ride.Feet!.Clip.Shown);
        getOff.Run(10.0);
        Assert.Equal(OwnPhase.Waits, getOff.Ride.Phase);

        // Voluntary dismount (Sneak+Jump / LetsGo) mid-blow stops harm immediately and returns to Waits.
        var dismount = RidingOnGround();
        dismount.Near.Add((new(1570), Rel(dismount, 1, 3), OwnFoeKind.Ordinary));
        dismount.All.AsksMove(Ann, 2);
        dismount.Run(0.3);
        dismount.Hold(keys: PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.1);
        dismount.Hold().Run(3.0);
        Assert.Equal(OwnPhase.Waits, dismount.Ride.Phase);
        Assert.Empty(dismount.BlowHits);

        // Sleeping body mid-blow recovers without throwing or crashing.
        var sleep = RidingOnGround();
        sleep.All.AsksMove(Ann, 3);
        sleep.Run(0.2);
        sleep.Dragon.Awake = false;
        sleep.Run(1.0);
        sleep.Dragon.Awake = true;
        sleep.Run(2.5);
        Assert.Equal(OwnPhase.Stands, sleep.Ride.Phase);

        // Portal / disconnect (body gone) mid-blow ends cleanly with zero exceptions.
        var portal = RidingOnGround();
        var ride = portal.Ride;
        portal.Near.Add((new(1571), Rel(portal, 1, 3), OwnFoeKind.Ordinary));
        portal.All.AsksMove(Ann, 2);
        portal.Run(0.3);
        portal.Dragon.Gone = true;
        portal.Run(1.0);
        Assert.True(ride.Over);
        Assert.Null(portal.All.RideOf(Ann));
        Assert.Empty(portal.BlowHits);
    }

    [Theory]
    [InlineData(1.0 / 30)]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void SlamFollowsTheClipEvenWhenOneStepCrossesBothHands(double step)
    {
        var game = RidingOnGround();
        game.Step = step;
        var slam = OwnBlows.Of(OwnBlow.Slam);
        game.Near.Add((new(1600), Rel(game, 1, 3), OwnFoeKind.Ordinary));
        game.All.AsksMove(Ann, 2);
        game.Run(step);
        var began = game.Clock;
        game.Run(4, () => game.BlowHits.Count != 0);
        Assert.Single(game.BlowHits);
        Assert.InRange(game.Clock - began, slam.From - 1e-6, slam.From + step + 1e-6);
        Assert.InRange(game.Ride.Feet!.At, slam.From - 1e-6, slam.From + step + 1e-6);
        Assert.Equal(game.Ride.Feet.At, game.Ride.Looks.At, 4);
        Assert.Single(game.Signs, s => s.Sign.Phase == DragonPhase.Now);
        Assert.Single(game.Pushed, p => p.Push == AirPush.Hits);
        Assert.Single(game.Cues, cue => cue == DragonKinds.Slaps);
        game.Run(2);
        Assert.False(game.Ride.Feet.IsStriking);
        Assert.Single(game.BlowHits);
    }

    [Fact]
    public void ASlowSwipeStillTurnsWithHerFeetAndCatchesTheWholeSweep()
    {
        var game = RidingOnGround();
        game.Step = 0.5;
        var yaw = game.Ride.Feet!.Yaw;
        game.Near.Add((new(1601), Rel(game, -6, 0), OwnFoeKind.Ordinary));
        game.All.AsksMove(Ann, 1);
        game.Run(game.Step);
        game.Run(2);
        var turned = DragonTables.At(OwnBlows.Walked(OwnBlow.SwipeLeft), 2).Turned;
        Assert.Equal(turned, HuntWay.Off(yaw, game.Ride.Feet.Yaw), 2);
        var shown = HuntWay.YawOf(Vector3.Transform(Vector3.UnitZ, game.Ride.Feet.Attitude));
        Assert.InRange(HuntWay.Off(yaw, shown), turned - 1, turned + 1);
        Assert.Single(game.BlowHits);
        Assert.Single(game.Signs, s => s.Sign.Phase == DragonPhase.Now);
    }

    [Fact]
    public void ABlowStillMakesItsSoundWhenItMisses()
    {
        var game = RidingOnGround();
        game.All.AsksMove(Ann, 1);
        game.Run(2, () => game.Signs.Any(s => s.Sign.Phase == DragonPhase.Now));
        Assert.Contains(DragonKinds.Slaps, game.Cues);
    }

    [Fact]
    public void SomebodySteppingUnderHerHandsAfterTheFirstImpactIsOnlyHitOnce()
    {
        var game = RidingOnGround();
        game.All.AsksMove(Ann, 2);
        game.Run(3, () => game.Signs.Any(s => s.Sign.Phase == DragonPhase.Now));
        game.Near.Add((new(1602), Rel(game, 3, 3), OwnFoeKind.Ordinary));
        game.Run(2);
        Assert.False(Assert.Single(game.BlowHits).Hit.Ring);
    }

    [Fact]
    public void TheWavePassesUnderAFlyerAndDoesNotHitSomeoneArrivingBehindIt()
    {
        var game = RidingOnGround();
        game.Near.Add((new(1603), Rel(game, 0, 12, 1.5f), OwnFoeKind.Ordinary));
        game.All.AsksMove(Ann, 2);
        game.Run(3, () => game.Signs.Any(s => s.Sign.Phase == DragonPhase.Now));
        game.Run(1);
        game.Near.Add((new(1604), Rel(game, 0, 12), OwnFoeKind.Ordinary));
        game.Run(1);
        Assert.Empty(game.BlowHits);
    }

    [Theory]
    [InlineData("sleep")]
    [InlineData("absent")]
    [InlineData("seat")]
    [InlineData("death")]
    [InlineData("reset")]
    public void LosingTheRiderOrBodyCannotResumeAHalfFinishedBlow(string loss)
    {
        var game = RidingOnGround();
        var ride = game.Ride;
        game.Near.Add((new(1605), Rel(game, 0, 3), OwnFoeKind.Ordinary));
        game.All.AsksMove(Ann, 2);
        game.Run(0.2);
        Assert.Equal(OwnBlow.Slam, ride.ActiveBlow);
        switch (loss)
        {
            case "sleep": game.Dragon.Awake = false; break;
            case "absent": game.TooFar = true; break;
            case "seat": game.SittingInstead = FakeOwn.Ben; break;
            case "death": game.Throws(RideReason.Forced); break;
            case "reset": game.All.Reset(); break;
        }
        game.Run(0.2);
        if (loss == "sleep") game.Dragon.Awake = true;
        game.Run(3);
        Assert.Empty(game.BlowHits);
        Assert.DoesNotContain(game.Signs, s => s.Sign.Phase == DragonPhase.Now);
        Assert.Equal(OwnBlow.None, ride.ActiveBlow);
    }

    [Fact]
    public void KeysWhileAsleepDoNotWaitForHerToWake()
    {
        var game = RidingOnGround();
        game.Dragon.Awake = false;
        game.Run(0.1);
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.All.AsksMove(Ann, 2);
        game.Dragon.Awake = true;
        game.Run(0.2);
        Assert.Empty(game.Signs);
        Assert.Empty(game.MoveWaits);
    }

    [Fact]
    public void OnlyTheFirstMoveOfOneStepStartsAndOnlyForTheRider()
    {
        var game = RidingOnGround();
        game.All.AsksMove(FakeOwn.Ben, 3);
        game.All.AsksMove(Ann, 0);
        game.All.AsksMove(Ann, 5);
        game.All.AsksMove(Ann, 1);
        game.All.AsksMove(Ann, 2);
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(0.1);
        Assert.Equal(OwnBlow.SwipeLeft, game.Ride.ActiveBlow);
        Assert.Single(game.MoveWaits);
        game.Run(4);
        Assert.Single(game.Signs, s => s.Sign.Phase == DragonPhase.Now);
    }

    /// <summary>The bite comes with the press, before anybody knows whether the other button follows. Once it has begun it plays to its end and hits; and with both still down her fire gathers then and comes, without a new press.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RightAfterLeftGathersHerFireOnceTheBiteIsOver(bool holdsBoth)
    {
        var game = RidingOnGround();
        var foe = new EntityId(1503);
        game.Near.Add((foe, Rel(game, 0, 6.4f), OwnFoeKind.Ordinary));
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(0.1);
        Assert.Equal(OwnBlow.Bite, game.Ride.ActiveBlow);
        game.All.Hear(Ann, new(OwnWord.Aims));
        game.All.Hear(Ann, new(OwnWord.Fires));
        game.Run(0.1);
        Assert.Equal((OwnBlow.Bite, false), (game.Ride.ActiveBlow, game.Dragon.JetBurns));
        if (!holdsBoth) game.All.Hear(Ann, new(OwnWord.Stops));
        game.Run(1.1);
        Assert.Equal((foe, OwnBlow.Bite), (Assert.Single(game.BlowHits).Hit.Target, game.BlowHits[0].Hit.Blow));
        game.Run(4, () => game.Dragon.JetBurns);
        // Left let go of meanwhile: it gathers, and waits for the next press.
        Assert.Equal(holdsBoth, game.Dragon.JetBurns);
        if (holdsBoth) return;
        game.All.Hear(Ann, new(OwnWord.Fires));
        game.Run(1, () => game.Dragon.JetBurns);
        Assert.True(game.Dragon.JetBurns);
    }

    /// <summary>Both within one step of the server: it hasn't begun, and it is a shot.</summary>
    [Fact]
    public void RightInTheSameStepIsAShotAndNoBite()
    {
        var game = RidingOnGround();
        foreach (var word in new[] { OwnWord.Bites, OwnWord.Aims, OwnWord.Fires }) game.All.Hear(Ann, new(word));
        game.Run(4, () => game.Dragon.JetBurns);
        Assert.True(game.Dragon.JetBurns);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Bite);
    }

    [Fact]
    public void NoPlayerOrProtectedFlyerCanDivertABite()
    {
        var game = RidingOnGround();
        var overhead = Rel(game, 0, HuntFlyers.JawsAhead, HuntFlyers.JawsUp - HuntFlyers.Middle);
        game.InBase = place => place == overhead;
        game.Near.Add((new(1606), overhead, OwnFoeKind.Ordinary));
        game.Near.Add((FakeOwn.Ben, Rel(game, 0, 6.45f), OwnFoeKind.Ordinary));
        game.Near.Add((new(1607), Rel(game, 0, 6), OwnFoeKind.Ordinary));
        game.All.Hear(Ann, new(OwnWord.Bites));
        game.Run(2);
        Assert.Equal(new EntityId(1607), Assert.Single(game.BlowHits).Hit.Target);
    }

    [Fact]
    public void TheWholeJawIsInTheSearchSphere()
    {
        var bite = RidingOnGround();
        bite.CheckRadius = true;
        bite.Near.Add((new(1608), Rel(bite, 0, HuntFlyers.JawsAhead, HuntFlyers.JawsUp - HuntFlyers.Middle + 1.7f), OwnFoeKind.Ordinary));
        bite.All.Hear(Ann, new(OwnWord.Bites));
        bite.Run(2);
        Assert.Equal(OwnBlow.SnapUp, Assert.Single(bite.BlowHits).Hit.Blow);
    }

    private static FakeOwn Hovering() => FakeOwn.Flying().Hold(forward: -1, keys: PlayerInputButtons.Sprint)
        .Run(8);

    [Fact]
    public void TheWindReachesUpButTheWingDoesNotHitSomebodyFlyingOverIt()
    {
        var game = RidingOnGround();
        var front = new EntityId(1610);
        game.Near.Add((front, Rel(game, 0, 10, 6), OwnFoeKind.Ordinary));
        game.Near.Add((new(1611), Rel(game, 8, 0, 6), OwnFoeKind.Ordinary));
        game.All.AsksMove(Ann, 4);
        game.Run(2);
        Assert.Equal(front, Assert.Single(game.BlowHits).Hit.Target);
    }

    [Fact]
    public void TheGustReachesItsLowerEdgeAtThePushEvenOnASlowServer()
    {
        var game = Hovering();
        Assert.Equal(OwnMoves.Gust, game.Ride.AvailableMoves);
        game.CheckRadius = true;
        game.Step = 0.5;
        game.Near.Add((new(1609), FakeOwn.World(game.Dragon.Feet + new Vector3(10, -23, 2)), OwnFoeKind.Ordinary));
        game.All.AsksMove(Ann, 4);
        game.Run(2);
        Assert.Equal(OwnBlow.HoverGust, Assert.Single(game.BlowHits).Hit.Blow);
        game.Run(3);
        Assert.False(game.Ride.Looks.Gusting);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GustDoesNotFollowHerIntoForwardFlight(bool inProgress)
    {
        var game = Hovering();
        Assert.Equal(OwnMoves.Gust, game.Ride.AvailableMoves);
        game.All.AsksMove(Ann, 4);
        if (inProgress) game.Run(0.2);
        game.Hold(forward: 1).Run(game.Step);
        Assert.Equal(OwnLook.Tip, game.Ride.Looks.Look);
        game.Run(2);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Gust && s.Sign.Phase == DragonPhase.Now);
        Assert.False(game.Ride.Looks.Gusting);
        if (!inProgress) Assert.Empty(game.MoveWaits);
    }
}
