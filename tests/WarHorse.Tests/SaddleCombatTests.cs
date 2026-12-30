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

    [Theory]
    [InlineData(10, 1.0, 20, 20, 10)]
    [InlineData(10, 1.0, 15, 20, 10)]
    [InlineData(10, 1.0, 6, 20, 10)]
    [InlineData(10, 1.0, 20, 8, 0)]
    [InlineData(10, 1.38, 20, 20, 6)]
    [InlineData(10, 1.38, 6, 20, 6)]
    public void OneBlowOnANearlyFallenHorseLeavesTheSameExcessInEitherOrder(int health, double toughness, int horseHit, int riderHit, int expectedRider)
    {
        int Run(bool horseFirst)
        {
            var world = new FakeWorld();
            world.SetHealth(Horse, health);
            world.Enemies.Add(Enemy);
            world.Seats[Session] = Snapshot();
            var engine = new SaddleCombatEngine(world);
            engine.Track(Snapshot(), () => true, () => toughness);

            var horse = new SaddleHurtContext { Target = Horse, Attacker = Enemy, Amount = horseHit, Blow = 7 };
            var rider = new SaddleHurtContext { Target = Rider, Attacker = Enemy, Amount = riderHit, Blow = 7 };
            if (horseFirst)
            {
                engine.ProcessHurt(ref horse);
                engine.ProcessHurt(ref rider);
            }
            else
            {
                engine.ProcessHurt(ref rider);
                engine.ProcessHurt(ref horse);
            }
            return rider.Canceled ? 0 : rider.Amount;
        }

        Assert.Equal(expectedRider, Run(horseFirst: false));
        Assert.Equal(expectedRider, Run(horseFirst: true));
    }

    [Fact]
    public void AHorseThatFellToABlowStillCountsForItsRidersPartOfThatBlow()
    {
        _world.SetHealth(Horse, 10);
        Ride();
        var horse = Hit(new() { Target = Horse, Attacker = Enemy, Amount = 15, Blow = 7 });
        Assert.Equal((15, false), (horse.Amount, horse.Canceled));

        // By the next step the horse is down; only the excess past its 10 health reaches the rider.
        _engine.Tick();
        _world.SetHealth(Horse, 0);
        var rider = Hit(new() { Target = Rider, Attacker = Enemy, Amount = 20, Blow = 7 });
        Assert.Equal((10, false), (rider.Amount, rider.Canceled));
        Assert.Empty(_world.Forwarded);
    }

    [Fact]
    public void AnInvulnerableHorseHitFirstDoesNotShieldItsRider()
    {
        _world.SetHealth(Horse, 100, invulnerable: true);
        Ride();
        Hit(new() { Target = Horse, Attacker = Enemy, Amount = 20, Blow = 7 });
        var rider = Hit(new() { Target = Rider, Attacker = Enemy, Amount = 20, Blow = 7 });
        Assert.Equal((20, false), (rider.Amount, rider.Canceled));
        Assert.Empty(_world.Forwarded);
    }

    [Theory]
    [InlineData(1.38, 13)]
    [InlineData(2.0, 13)]
    [InlineData(3.0, 13)]
    [InlineData(0.7, 13)]
    public void OneBiteIsOneHitForAnyToughness(double toughness, int amount)
    {
        Seat(RideStatus.Active);
        _engine.Track(Snapshot(), () => true, () => toughness);
        for (var step = 0; step < 5; step++)
        {
            Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = amount, Blow = 7 }).Canceled);
            _engine.Tick();
        }
        Assert.Equal(amount, Assert.Single(_world.Forwarded).Amount);
    }

    [Fact]
    public void AGuardedBlowOnlyAsksCoverOnce()
    {
        Seat(RideStatus.Active);
        var asks = 0;
        var share = 0.25;
        _engine.Track(Snapshot(), () => true, () => 1.38, _ => { asks++; return share; });

        // Repeated rider bite over five steps and the same blow on the horse ask cover once.
        for (var step = 0; step < 5; step++)
        {
            Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 52, Blow = 7 }).Canceled);
            _engine.Tick();
        }
        Assert.True(Hit(new() { Target = Horse, Attacker = Enemy, Amount = 36, Blow = 7 }).Canceled);
        Assert.Equal(1, asks);
        Assert.Equal(13, Assert.Single(_world.Forwarded).Amount);

        // One swing hitting horse first then rider asks cover once.
        var horse = Hit(new() { Target = Horse, Attacker = Enemy, Amount = 20, Blow = 8 });
        Assert.Equal((5, false), (horse.Amount, horse.Canceled));
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 20, Blow = 8 }).Canceled);
        Assert.Equal(2, asks);

        // A guarded blow reduced to zero does not ask cover again on its repeats.
        for (var step = 0; step < 5; step++)
        {
            Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 1, Blow = 9 }).Canceled);
            _engine.Tick();
        }
        Assert.Equal(3, asks);

        // Dropping guard mid-bite does not charge again or let the repeat through.
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 20, Blow = 10 }).Canceled);
        share = 1;
        _engine.Tick();
        Assert.True(Hit(new() { Target = Rider, Attacker = Enemy, Amount = 20, Blow = 10 }).Canceled);
        Assert.Equal(4, asks);
        Assert.Equal([13, 5], _world.Forwarded.Select(f => f.Amount));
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
