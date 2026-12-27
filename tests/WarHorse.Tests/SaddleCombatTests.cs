// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class SaddleCombatTests
{
    private static readonly EntityId Rider = new(16);
    private static readonly EntityId Horse = new(2048);
    private static readonly EntityId Enemy = new(3000);
    private static readonly EntityId SpellProjectile = new(4000);
    private static readonly RideSessionId Session = new(1, Horse, 1, 77);

    private readonly FakeWorld _world = new();
    private readonly SaddleCombatEngine _engine;

    public SaddleCombatTests()
    {
        _world.SetHealth(Horse, 100);
        _world.Enemies.Add(Enemy);
        _engine = new SaddleCombatEngine(_world);
    }

    private void Seat(RideStatus status) => _world.Seats[Session] = Snapshot(status);

    private void Ride()
    {
        Seat(RideStatus.Active);
        _engine.Track(Snapshot(), () => true);
    }

    private SaddleHurtContext Hit(SaddleHurtContext hit)
    {
        _engine.ProcessHurt(ref hit);
        return hit;
    }

    private static RideSnapshot Snapshot(RideStatus status = RideStatus.Active) =>
        new(Session, Rider, SaddlePolicy.ModId, status, RideReason.None);

    [Fact]
    public void TheRiderCantHurtTheirOwnHorse()
    {
        Ride();
        Assert.True(Hit(new() { Target = Horse, Attacker = Rider, Amount = 40 }).Canceled);
        Assert.True(Hit(new() { Target = Horse, Attacker = SpellProjectile, OwnerPlayer = Rider, Amount = 35 }).Canceled);
        Seat(RideStatus.Exiting);
        Assert.True(Hit(new() { Target = Horse, Source = Rider, Amount = 20 }).Canceled);
        Assert.False(Hit(new() { Target = Horse, Attacker = Rider, Amount = 25, Flags = HitFlags.Healing }).Canceled);
    }

    [Fact]
    public void AHitOnTheRiderLandsOnTheHorseAndOnlyWhatItCantTakeGoesOn()
    {
        Ride();
        // One swing that meets both: 40 of the horse's 100 are spoken for.
        Assert.False(Hit(new() { Target = Horse, Attacker = Enemy, Source = Enemy, Amount = 40 }).Canceled);
        var rider = Hit(new() { Target = Rider, Attacker = Enemy, Source = SpellProjectile, Amount = 80, Reaction = HitReaction.Medium });
        Assert.False(rider.Canceled);
        Assert.Equal(20, rider.Amount);
        var forwarded = Assert.Single(_world.Forwarded);
        Assert.Equal((Horse, 60, Enemy), (forwarded.Target, forwarded.Amount, forwarded.Attacker));
        Assert.Equal((SpellProjectile, HitReaction.Medium, (byte)0), (forwarded.Options.Source, forwarded.Options.Reaction, forwarded.Options.PushBack));

        // Nothing of the horse is left in this step.
        Assert.Equal(15, Hit(new() { Target = Rider, Attacker = Enemy, Amount = 15 }).Amount);
        Assert.Single(_world.Forwarded);

        // The next step reads its real health again.
        _engine.Tick();
        _world.SetHealth(Horse, 60);
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 50 }).Canceled);
        Assert.Equal(50, _world.Forwarded[1].Amount);
    }

    [Fact]
    public void OneBiteIsOneHitHoweverManyStepsItLasts()
    {
        // Lab 75: a wolf's bite met the rider, was moved and so canceled, and came again in every step it lasted.
        Ride();
        for (var step = 0; step < 5; step++)
        {
            Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 13, Blow = 7 }).Canceled);
            _engine.Tick();
        }
        Assert.Equal(13, Assert.Single(_world.Forwarded).Amount);

        // Its next bite is another one, also when the game gives it the same number.
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 17, Blow = 8 }).Canceled);
        for (var step = 0; step < 12; step++) _engine.Tick();
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 13, Blow = 7 }).Canceled);
        Assert.Equal([13, 17, 13], _world.Forwarded.Select(f => f.Amount));
    }

    [Fact]
    public void OneBiteThatMeetsBothCostsTheHorseItsGreaterHit()
    {
        Ride();
        // The rider first, then the horse, in one step.
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 19, Blow = 7 }).Canceled);
        Assert.True(Hit(new() { Target = Horse, Attacker = Enemy, Amount = 15, Blow = 7 }).Canceled);
        Assert.Equal(19, Assert.Single(_world.Forwarded).Amount);

        // The horse first, then the rider, some steps later.
        var horse = Hit(new() { Target = Horse, Attacker = Enemy, Amount = 11, Blow = 8 });
        Assert.Equal((11, false), (horse.Amount, horse.Canceled));
        _engine.Tick();
        for (var step = 0; step < 4; step++)
        {
            Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 13, Blow = 8 }).Canceled);
            _engine.Tick();
        }
        Assert.Equal([19, 2], _world.Forwarded.Select(f => f.Amount));

        // Two wolves in the same step are two bites.
        Hit(new() { Target = Rider, Attacker = Enemy, Amount = 13, Blow = 9 });
        Hit(new() { Target = Rider, Attacker = Enemy, Amount = 13, Blow = 10 });
        Assert.Equal([19, 2, 13, 13], _world.Forwarded.Select(f => f.Amount));
    }

    [Fact]
    public void OneBiteIsOneHitForATougherHorseToo()
    {
        _world.Rules.HealthFactor = 2;
        Ride();
        for (var step = 0; step < 4; step++)
        {
            Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 20, Blow = 7 }).Canceled);
            _engine.Tick();
        }
        // The game's hit on the horse is softened before it gets here: ten of its health, as many as it lost for its rider.
        Assert.True(Hit(new() { Target = Horse, Attacker = Enemy, Amount = 10, Blow = 7 }).Canceled);
        Assert.Equal(20, Assert.Single(_world.Forwarded).Amount);
    }

    [Fact]
    public void ATougherHorseTakesMoreForItsRider()
    {
        _world.Rules.HealthFactor = 2;
        Ride();
        // 100 health that lose one point for two: 200 of the 230 are its own, and all of its health is spoken for.
        Assert.Equal(30, Hit(new() { Target = Rider, Attacker = Enemy, Amount = 230 }).Amount);
        Assert.Equal(200, Assert.Single(_world.Forwarded).Amount);
        Assert.Equal(10, Hit(new() { Target = Rider, Attacker = Enemy, Amount = 10 }).Amount);
    }

    [Fact]
    public void WhatTheHorseCantTakeStaysTheRiders()
    {
        Ride();
        // Their own bomb, the horse itself, a fall or a trap (nobody's hit), another player.
        Assert.False(Hit(new() { Target = Rider, Attacker = SpellProjectile, OwnerPlayer = Rider, Amount = 30 }).Canceled);
        Assert.False(Hit(new() { Target = Rider, Attacker = Horse, Amount = 10 }).Canceled);
        Assert.False(Hit(new() { Target = Rider, Amount = 10 }).Canceled);
        Assert.False(Hit(new() { Target = Rider, Attacker = new EntityId(17), Amount = 10 }).Canceled);
        Assert.Empty(_world.Forwarded);

        // Protected by another mod, the horse isn't hurt. Its rider is not protected for sitting on it.
        _world.SetHealth(Horse, 100, invulnerable: true);
        Assert.False(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 45 }).Canceled);
        Assert.Empty(_world.Forwarded);
    }

    [Fact]
    public void AServerCanTurnTheShieldOff()
    {
        _world.Rules.HorseTakesRidersHits = false;
        Ride();
        Assert.False(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 45 }).Canceled);
        Assert.Empty(_world.Forwarded);
    }

    [Fact]
    public void AHitTheHorseIsSparedStaysOnTheRider()
    {
        Ride();
        // The engine, or a mod that protects horses, drops it in the same step.
        _world.DamageAnswer = (t, a) => Task.FromResult(new HitResult(HitState.Dropped, t, a, 100, 100, false, 0));
        var hit = Hit(new() { Target = Rider, Attacker = Enemy, Amount = 30 });
        Assert.False(hit.Canceled);
        Assert.Equal(30, hit.Amount);

        // Nothing of its health is spoken for.
        _world.DamageAnswer = null;
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 100 }).Canceled);
        Assert.Equal(100, _world.Forwarded[^1].Amount);
    }

    [Fact]
    public void ARefusedSubscriptionKeepsTheOneThereIsAndTriesAgain()
    {
        Ride();
        _world.RefuseHurtEvents = true;
        var other = new RideSessionId(1, new EntityId(2050), 1, 78);
        _world.Seats[other] = new(other, new EntityId(17), SaddlePolicy.ModId, RideStatus.Active, RideReason.None);
        _engine.Track(_world.Seats[other], () => true);
        Assert.Equal([Rider, Horse], Assert.Single(_world.Listening));

        _world.RefuseHurtEvents = false;
        _engine.Tick();
        Assert.Equal([Rider, Horse, new EntityId(17), new EntityId(2050)], Assert.Single(_world.Listening));
    }

    [Fact]
    public void ASeatThatIsStillBeingTakenDoesNotShieldYet()
    {
        Seat(RideStatus.Boarding);
        _engine.Track(Snapshot(RideStatus.Boarding), () => true);
        Assert.False(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 50 }).Canceled);
        Assert.Empty(_world.Forwarded);
        Seat(RideStatus.Active);
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 50 }).Canceled);
        Assert.Single(_world.Forwarded);
    }

    [Fact]
    public void ResetLeavesNothing()
    {
        Ride();
        _engine.Reset();
        Assert.Equal(0, _engine.TrackedCount);
        Assert.False(_engine.HasActiveSubscriptions);
        Assert.Empty(_world.Listening);
    }
}
