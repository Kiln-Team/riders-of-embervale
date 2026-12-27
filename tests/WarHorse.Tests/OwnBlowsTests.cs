// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnBlowsTests
{
    [Fact]
    public void EveryBlowReadsItsClipAndMomentsFromTheClipTables()
    {
        Assert.NotEmpty(OwnBlows.All);
        Assert.NotEmpty(OwnBlows.Ground);

        foreach (var spec in OwnBlows.All)
        {
            Assert.NotNull(DragonTables.Of(spec.Clip.Name));
            Assert.True(spec.From > 0, $"{spec.Blow} has no start moment");
            Assert.True(spec.To >= spec.From, $"{spec.Blow} ends before it starts");
            Assert.True(spec.Leaves > spec.From, $"{spec.Blow} leaves before it strikes");
            Assert.True(spec.Wait > 0, $"{spec.Blow} has no wait");
            Assert.True(spec.Reach > 0, $"{spec.Blow} has no reach");
            if (spec.Out is { } follow) Assert.NotNull(DragonTables.Of(follow.Name));
        }

        // Ground blows take exact timings from HuntClips (no hardcoded seconds).
        foreach (var spec in OwnBlows.Ground)
        {
            var timing = HuntClips.Timing(spec.As);
            Assert.Equal(timing.Clip.Shown, spec.Clip.Shown);
            Assert.Equal(timing.From, spec.From, 6);
            Assert.Equal(timing.To, spec.To, 6);
            Assert.Equal(timing.Leaves, spec.Leaves, 6);
        }
    }

    [Fact]
    public void WaitsMatchWhatWasDecided()
    {
        Assert.Equal(1.5, OwnBlows.Of(OwnBlow.Bite).Wait);
        Assert.Equal(1.5, OwnBlows.Of(OwnBlow.BiteLeft).Wait);
        Assert.Equal(1.5, OwnBlows.Of(OwnBlow.BiteRight).Wait);
        Assert.Equal(1.5, OwnBlows.Of(OwnBlow.SnapUp).Wait);
        Assert.Equal(3.0, OwnBlows.Of(OwnBlow.SwipeLeft).Wait);
        Assert.Equal(3.0, OwnBlows.Of(OwnBlow.SwipeRight).Wait);
        Assert.Equal(4.0, OwnBlows.Of(OwnBlow.LashLeft).Wait);
        Assert.Equal(4.0, OwnBlows.Of(OwnBlow.LashRight).Wait);
        Assert.Equal(8.0, OwnBlows.Of(OwnBlow.Slam).Wait);
        Assert.Equal(10.0, OwnBlows.Of(OwnBlow.Gust).Wait);
        Assert.Equal(10.0, OwnBlows.Of(OwnBlow.HoverGust).Wait);
    }

    [Fact]
    public void HarmOrderingAndScalingMatchTheDesign()
    {
        const int level = 45;
        var bite = OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Ordinary, level, 1);
        var slam = OwnBlows.Damage(OwnBlow.Slam, OwnFoeKind.Ordinary, level, 1);
        var tail = OwnBlows.Damage(OwnBlow.LashLeft, OwnFoeKind.Ordinary, level, 1);
        var swipe = OwnBlows.Damage(OwnBlow.SwipeLeft, OwnFoeKind.Ordinary, level, 1);
        var gust = OwnBlows.Damage(OwnBlow.Gust, OwnFoeKind.Ordinary, level, 1);

        // Bite is strongest against one, slam strong and slow, swipe & tail medium, gust hardly any.
        Assert.True(bite > slam && slam > tail && tail >= swipe && swipe > gust * 4);
        Assert.True(OwnBlows.Of(OwnBlow.Bite).Single);
        Assert.False(OwnBlows.Of(OwnBlow.SwipeLeft).Single);
        Assert.False(OwnBlows.Of(OwnBlow.LashLeft).Single);
        Assert.False(OwnBlows.Of(OwnBlow.Slam).Single);
        Assert.False(OwnBlows.Of(OwnBlow.Gust).Single);

        // Scales with owner level, foe kind, and server factor.
        Assert.True(OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Ordinary, 45, 1) > OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Ordinary, 15, 1));
        Assert.True(OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Ordinary, level, 1) > OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Strong, level, 1));
        Assert.True(OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Strong, level, 1) > OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Boss, level, 1));
        Assert.Equal(0, OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Ordinary, level, 0));
        Assert.Equal(0, OwnBlows.RingDamage(OwnFoeKind.Ordinary, 6, level, 0));
        Assert.True(OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Ordinary, level, 2) > bite);
    }

    [Fact]
    public void GustThrowsSmallerEnemiesHardAndLeavesBossesStanding()
    {
        Assert.Equal(HitReaction.ThrowIntoAir, OwnBlows.ReactionFor(OwnBlow.Gust, OwnFoeKind.Ordinary));
        Assert.True(OwnBlows.PushFor(OwnBlow.Gust, OwnFoeKind.Ordinary) > OwnBlows.PushFor(OwnBlow.Bite, OwnFoeKind.Ordinary));
        Assert.Equal(HitReaction.Heavy, OwnBlows.ReactionFor(OwnBlow.Gust, OwnFoeKind.Strong));
        Assert.Equal(HitReaction.Light, OwnBlows.ReactionFor(OwnBlow.Gust, OwnFoeKind.Boss));
        Assert.Equal((byte)0, OwnBlows.PushFor(OwnBlow.Gust, OwnFoeKind.Boss));
    }

    [Fact]
    public void DirectionPickersFollowLookAndAlternateStraightAhead()
    {
        Assert.Equal(OwnBlow.SnapUp, OwnBlows.BiteFor(0, snapUp: true));
        Assert.Equal(OwnBlow.BiteLeft, OwnBlows.BiteFor(-35, snapUp: false));
        Assert.Equal(OwnBlow.BiteRight, OwnBlows.BiteFor(35, snapUp: false));
        Assert.Equal(OwnBlow.Bite, OwnBlows.BiteFor(10, snapUp: false));

        Assert.Equal(OwnBlow.SwipeLeft, OwnBlows.SwipeFor(-40, lastLeft: true));
        Assert.Equal(OwnBlow.SwipeRight, OwnBlows.SwipeFor(40, lastLeft: false));
        Assert.Equal(OwnBlow.SwipeLeft, OwnBlows.SwipeFor(0, lastLeft: false));
        Assert.Equal(OwnBlow.SwipeRight, OwnBlows.SwipeFor(0, lastLeft: true));

        Assert.Equal(OwnBlow.LashLeft, OwnBlows.TailFor(-40, lastLeft: true));
        Assert.Equal(OwnBlow.LashRight, OwnBlows.TailFor(40, lastLeft: false));
        Assert.Equal(OwnBlow.LashLeft, OwnBlows.TailFor(0, lastLeft: false));
        Assert.Equal(OwnBlow.LashRight, OwnBlows.TailFor(0, lastLeft: true));
    }

    [Fact]
    public void ReachAndHitsRespectGeometryAndSize()
    {
        // Straight bite reaches both under her chin and out at jaw reach.
        Assert.True(OwnBlows.Reaches(OwnBlow.Bite, new(0, 0, 3.5f)));
        Assert.True(OwnBlows.Reaches(OwnBlow.Bite, new(0, 0, 6.4f)));
        Assert.False(OwnBlows.Reaches(OwnBlow.Bite, new(0, 0, -5f)));

        // SnapUp reaches overhead only, not on the ground.
        Assert.True(OwnBlows.Reaches(OwnBlow.SnapUp, new(0, HuntFlyers.JawsUp - HuntFlyers.Middle, HuntFlyers.JawsAhead)));
        Assert.False(OwnBlows.Reaches(OwnBlow.SnapUp, new(0, 0, HuntFlyers.JawsAhead)));

        // Left swipe sweeps across her left flank.
        Assert.True(OwnBlows.Hits(OwnBlow.SwipeLeft, new(-6, 0, 0), 0, 1));
        Assert.False(OwnBlows.Hits(OwnBlow.SwipeLeft, new(6, 0, 0), 0, 1));

        // Tail lash sweeps behind her.
        Assert.True(OwnBlows.Hits(OwnBlow.LashLeft, new(0, 0, -5), 0, 1));
        Assert.False(OwnBlows.Hits(OwnBlow.LashLeft, new(0, 0, 5), 0, 1));

        // Hover gust reaches below and around her, not far away.
        Assert.True(OwnBlows.Reaches(OwnBlow.HoverGust, new(6, -10, 6)));
        Assert.False(OwnBlows.Reaches(OwnBlow.HoverGust, new(30, -10, 0)));

        // Local scales by dragon size: a foe at 12 m on a 2x dragon is at 6 m unscaled.
        var half = OwnBlows.Local(new(0, 0, 3.2f), Vector3.Zero, 0, size: 0.5f);
        Assert.Equal(6.4f, half.Z, 3);
    }

    [Fact]
    public void PickGroundFindsAReadyBlowForAnyAngle()
    {
        var waits = new OwnBlowWaits();
        Assert.Equal(OwnBlow.Bite, OwnBlows.PickGround(new(0, 0, 6), k => waits.Ready(k, 0)));
        Assert.Equal(OwnBlow.SnapUp, OwnBlows.PickGround(new(0, HuntFlyers.JawsUp - HuntFlyers.Middle, HuntFlyers.JawsAhead), k => waits.Ready(k, 0)));
        Assert.Equal(OwnBlow.LashLeft, OwnBlows.PickGround(new(-2, 0, -5), k => waits.Ready(k, 0)));
        Assert.Equal(OwnBlow.SwipeLeft, OwnBlows.PickGround(new(-8, 0, -1), k => waits.Ready(k, 0)));

        // When bite is on cooldown, falls back to another blow that reaches ahead (Slam or Gust).
        waits.Start(OwnBlowKind.Bite, 0);
        Assert.False(waits.Ready(OwnBlowKind.Bite, 1.0));
        Assert.True(waits.Ready(OwnBlowKind.Bite, 1.5));
        var fallback = OwnBlows.PickGround(new(0, 0, 6), k => waits.Ready(k, 0.5));
        Assert.NotEqual(OwnBlow.None, fallback);
        Assert.NotEqual(OwnBlowKind.Bite, OwnBlows.Of(fallback).Kind);
    }

    [Fact]
    public void ClosestTargetPicksTheFoeSquarestInHerJaws()
    {
        OwnFoe far = new(new(1), new(0, 0, 3.0f), OwnFoeKind.Ordinary);
        OwnFoe square = new(new(2), new(0, 0, 6.4f), OwnFoeKind.Ordinary);
        var picked = OwnBlows.ClosestTarget(OwnBlow.Bite, Vector3.Zero, 0, 1, [far, square]);
        Assert.True(picked.HasValue);
        Assert.Equal(square.Entity, picked.Value.Entity);
    }

    [Fact]
    public void SlamRingExpandsHitsGroundedOnceAndSkipsAirborneAndBases()
    {
        var already = new EntityId(1);
        var grounded = new EntityId(2);
        var flying = new EntityId(3);
        var inBase = new EntityId(4);
        OwnFoe[] foes =
        [
            new(already, new(0, 0, 6), OwnFoeKind.Ordinary),
            new(grounded, new(0, 0, 10), OwnFoeKind.Ordinary),
            new(flying, new(0, 5, 10), OwnFoeKind.Ordinary),
            new(inBase, new(10, 0, 0), OwnFoeKind.Ordinary),
        ];
        var ring = new OwnSlamRing(Vector3.Zero, size: 1, [already]);
        List<OwnBlowHit> all = [];
        for (var i = 0; i < 40 && !ring.Over; i++)
            all.AddRange(ring.Step(0.05, foes, ownerLevel: 30, factor: 1, atBase: at => at.X > 5));

        Assert.True(ring.Over);
        var hit = Assert.Single(all);
        Assert.Equal(grounded, hit.Target);
        Assert.True(hit.Ring);
        Assert.True(hit.Amount > 0);
    }

    [Fact]
    public void StandingOnAHighRoofDoesNotBringTheWaveUpToIt()
    {
        var ring = new OwnSlamRing(Vector3.Zero);
        OwnFoe[] foes = [new(new(1612), new(0, 8, 7), OwnFoeKind.Ordinary)];
        Assert.Empty(ring.Step(0.5, foes, 45, 1, ground: _ => 8));
    }

    [Fact]
    public void AHostileSideNeverOverridesTheKindOrAPlayersIdentity()
    {
        EntityId foe = new(3000);
        Assert.True(OwnTargets.MayHit(foe, CreatureKind.Enemy, Faction.WildBeast));
        Assert.False(OwnTargets.MayHit(FakeOwn.Ben, CreatureKind.Enemy, Faction.WildBeast));
        Assert.False(OwnTargets.MayHit(foe, CreatureKind.Animal, Faction.HitAll));
        Assert.False(OwnTargets.MayHit(foe, CreatureKind.Villager, Faction.HitOthers));
        Assert.False(OwnTargets.MayHit(foe, CreatureKind.Enemy, Faction.PlayerAlly));
        Assert.False(OwnTargets.MayHit(foe, CreatureKind.Enemy, Faction.FarmAnimal));
        Assert.True(OwnTargets.Matches("game:WildBeast_1", "game:wildbeast_*"));
        Assert.True(OwnTargets.Matches("companion-blue", "companion-*"));
        Assert.False(OwnTargets.Matches("game:WildBeast_1", "game:wildbeast_2"));
    }
}
