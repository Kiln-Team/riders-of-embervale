// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeOwn
{
    internal bool CombatOn = true;
    internal bool OwnerAsleep;
    bool IOwnRideHost.CanDefend(EntityId player) => !OwnerAsleep;
    internal Dictionary<EntityId, GuardTarget> Targets = [];
    internal HashSet<EntityId> Sneaking = [];
    internal List<WorldPosition> ExtraPlayers = [];
    internal int AloneBreathCalls;

    bool IOwnDragonsHost.CombatReady => CombatOn;
    IDisposable? IOwnDragonsHost.SubscribeHurt(IReadOnlyList<EntityId> entities, Action<EntityHurtEvent> handler) => new FakeSub();

    GuardTarget IOwnRideHost.TargetOf(EntityId entity) =>
        Targets.TryGetValue(entity, out var kind) ? kind : Near.Any(n => n.Entity == entity) ? GuardTarget.Hostile : GuardTarget.Spared;

    WorldPosition? IOwnRideHost.PositionOf(EntityId entity) =>
        entity == Ann ? (PlaceOf(Ann)?.At) : Near.FirstOrDefault(n => n.Entity == entity) is { Entity.IsNone: false } found ? found.At : null;

    OwnFoeKind IOwnRideHost.FoeKindOf(EntityId entity) =>
        Near.FirstOrDefault(n => n.Entity == entity) is { Entity.IsNone: false } found ? found.Kind : OwnFoeKind.Ordinary;

    bool IOwnRideHost.IsSneaking(EntityId player) => Sneaking.Contains(player);

    internal bool MissingPlayer;
    IReadOnlyList<WorldPosition>? IOwnRideHost.Bystanders() => MissingPlayer ? null : ExtraPlayers;

    void IOwnRideHost.BreathesAlone(EntityId dragon, OwnBreath? breath)
    {
        if (breath is { Burns: true }) AloneBreathCalls++;
        Bodies[dragon].Breath = breath;
    }
}

/// <summary>The tamed dragon fighting beside her owner on the ground: stands up, walks, turns, keeps off her owner, strikes with OwnBlows, breathes safely without destruction, and returns to lie down.</summary>
public sealed class OwnBesideTests(ITestOutputHelper output)
{
    private static readonly EntityId Ann = FakeOwn.Ann, Ben = FakeOwn.Ben;
    private static readonly EntityId Wolf = new(5001), Wolf2 = new(5002), Tamable = new(5003), WildDragon = new(5004), BeingTamed = new(5005);

    private static FakeOwn LyingBesideOwner()
    {
        var game = new FakeOwn();
        Assert.True(game.All.Give(Ann, "b").Ok);
        Assert.True(game.All.Call(Ann).Ok);
        game.Run(90, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Waits);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        // Move Ann right next to the dragon so she lies down peacefully.
        game.AnnAt = game.Dragon.Feet + new Vector3(-4, 0, 2);
        game.Run(12, () => game.Ride.Feet!.IsLying);
        Assert.True(game.Ride.Feet!.IsLying);
        return game;
    }

    [Fact]
    public void OrdersUseTheDragonsNameAndDescribeDefenseInsteadOfFollowing()
    {
        var game = LyingBesideOwner();
        var dragon = game.StallOf(Ann)!.Chosen!;
        Assert.Null(dragon.Name);
        var stay = game.All.Order(Ann, stay: true)!.Value;
        Assert.Equal("Your dragon waits here.", stay.For(EntityId.None));
        Assert.True(game.Ride.Beside.Stays);

        game.Rule.HorseDefendsOwner = true;
        var defend = game.All.Order(Ann, stay: false)!.Value;
        Assert.False(game.Ride.Beside.Stays);
        Assert.Equal("own-dragon/guards", defend.Key);
        Assert.Equal(new TextKey("own-dragon/name"), Assert.Single(defend.Args));
        Assert.Equal("Your dragon waits here and can defend you nearby.", defend.For(EntityId.None));
        dragon.Name = "Cinder";
        var named = game.All.Order(Ann, stay: false)!.Value;
        Assert.Equal("Cinder", Assert.Single(named.Args));
        Assert.Equal("Cinder waits here and can defend you nearby.", named.For(EntityId.None));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void FollowNeverPromisesDefenseWhenUnavailable(bool enabled, bool combat)
    {
        var game = LyingBesideOwner();
        game.Rule.HorseDefendsOwner = enabled;
        game.CombatOn = combat;
        game.All.Order(Ann, stay: true);
        var reply = game.All.Order(Ann, stay: false)!.Value;
        Assert.False(game.Ride.Beside.Stays);
        Assert.Equal("own-dragon/guard-off", reply.Key);
        Assert.Equal("Your dragon waits here. Defense is off.", reply.For(EntityId.None));
    }

    /// <summary>Standing dragon waiting on the ground, with her current forward frame returned after standing and settling.</summary>
    private static (FakeOwn Game, Vector3 Feet, Quaternion Level) StandingBesideOwner()
    {
        var game = LyingBesideOwner();
        var start = game.Dragon.Feet;
        var initial = HuntWay.Level(game.Ride.Feet!.Yaw);
        // Move Ann outside RisesFrom (16 m) so she stands up cleanly, then read her settled yaw and put Ann safely behind her.
        game.AnnAt = start + Vector3.Transform(new Vector3(0, 0, 20), initial);
        game.Run(8, () => game.Ride.Feet!.IsStanding);
        Assert.True(game.Ride.Feet!.IsStanding);
        var feet = game.Dragon.Feet;
        var level = HuntWay.Level(game.Ride.Feet!.Yaw);
        game.AnnAt = feet + Vector3.Transform(new Vector3(-14, 0, -10), level);
        game.BlowHits.Clear();
        game.Signs.Clear();
        game.Pushed.Clear();
        game.Burnt.Clear();
        game.Struck.Clear();
        game.Flames = 0;
        game.AloneBreathCalls = 0;
        return (game, feet, level);
    }

    private static void AddFoe(FakeOwn game, EntityId id, Vector3 localPos, OwnFoeKind kind = OwnFoeKind.Ordinary, GuardTarget target = GuardTarget.Hostile)
    {
        game.Near.RemoveAll(n => n.Entity == id);
        game.Near.Add((id, FakeOwn.World(localPos), kind));
        game.Targets[id] = target;
    }

    [Fact]
    public void LyingDragonStandsUpWalksTurnsStrikesWithOwnBlowsAndReturnsToLieDown()
    {
        var game = LyingBesideOwner();
        var startFeet = game.Dragon.Feet;
        // Put owner behind/beside dragon and foe 22 m ahead of dragon (within 45 m of owner).
        var forward = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(game.Ride.Feet!.Yaw));
        var right = Vector3.Transform(Vector3.UnitX, HuntWay.Level(game.Ride.Feet!.Yaw));
        game.AnnAt = startFeet - forward * 5 + right * 4;
        game.Run(0.1);
        game.Signs.Clear();
        game.Pushed.Clear();
        var foeAt = startFeet + forward * 22;
        AddFoe(game, Wolf, foeAt);

        game.All.Seen(Ann, Wolf, 15, healing: false);
        Assert.True(game.Ride.Beside.IsFighting);

        // Stands up from lying, walks toward foe, and strikes with OwnBlows.
        game.Run(22, () => game.BlowHits.Count > 0);
        output.WriteLine($"dragon stood, walked {(game.Dragon.Feet - startFeet).Length():0.1} m, blows: {string.Join(", ", game.BlowHits.Select(h => $"{h.Hit.Blow}:{h.Hit.Amount}"))}, clips: {string.Join(" ", game.Dragon.Clips.TakeLast(10))}");

        Assert.False(game.Ride.Feet!.IsLying);
        Assert.True((game.Dragon.Feet - startFeet).Length() > 4, "Dragon should walk toward the distant enemy");
        Assert.NotEmpty(game.BlowHits);
        Assert.All(game.BlowHits, h =>
        {
            Assert.Equal(Ann, h.Rider);
            Assert.Equal(Wolf, h.Hit.Target);
            Assert.True(h.Hit.Amount > 0);
            Assert.NotEqual(OwnBlow.Gust, h.Hit.Blow);
        });
        // Emits visible/felt blow sign without shaking an unmounted owner's camera.
        Assert.NotEmpty(game.Signs);
        Assert.Empty(game.Pushed);

        // Fight ends (foe dies): dragon walks back near her owner and lies down again.
        game.Near.Clear();
        game.Targets.Remove(Wolf);
        game.Run(25, () => game.Ride.Feet!.IsLying);
        output.WriteLine($"returned to {DragonPrey.Flat(game.Dragon.Feet - game.AnnAt):0.1} m from owner, lying={game.Ride.Feet!.IsLying}");
        Assert.False(game.Ride.Beside.IsFighting);
        Assert.True(game.Ride.Feet!.IsLying, $"Expected dragon to return and lie down, clip={game.Ride.Feet.Clip.Name}, dist={DragonPrey.Flat(game.Dragon.Feet - game.AnnAt):0.1}");
        // Zero destruction by herself.
        Assert.Empty(game.Struck);
        Assert.Equal(0, game.Flames);
    }

    [Fact]
    public void FromTheFarSideOfTheFightSheCanStillGetBack()
    {
        var (game, feet, level) = StandingBesideOwner();
        game.AnnAt = feet + Vector3.Transform(new Vector3(-7, 0, -5), level);
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 0, 38), level));
        game.All.Seen(Ann, Wolf, 10, false);
        game.Run(23, () => game.BlowHits.Count > 0);
        Assert.NotEmpty(game.BlowHits);
        Assert.True(Vector3.Distance(game.Dragon.Feet, game.AnnAt) > 24);
        game.Near.Clear();
        game.Run(28, () => game.Ride.Feet!.IsLying);
        Assert.False(game.Ride.Beside.IsActive);
        Assert.True(game.Ride.Feet!.IsLying);
        Assert.InRange(Vector3.Distance(game.Dragon.Feet, game.AnnAt), 5, 10);
    }

    [Fact]
    public void OneUnknownRoofDoesNotKeepHerBreathingAtTheSameSpot()
    {
        var (game, feet, level) = StandingBesideOwner();
        game.AnnAt = feet + Vector3.Transform(new Vector3(-6, 0, -5), level);
        var target = feet + Vector3.Transform(new Vector3(0, 0, 28), level);
        AddFoe(game, Wolf, target);
        game.AirReady = at => at.Y < target.Y + 3;
        game.All.Seen(Ann, Wolf, 1, false);
        game.Run(1);
        game.AirReady = null;
        game.Run(22, () => game.BlowHits.Count > 0);
        Assert.Contains(game.BlowHits, hit => hit.Hit.Target == Wolf && !hit.Hit.Ring);
        Assert.True(Vector3.Distance(game.Dragon.Feet, target) < 12);
    }

    [Fact]
    public void TheNoHitTimeoutDoesNotCancelAVisibleBiteJustBeforeContact()
    {
        var (game, feet, level) = StandingBesideOwner();
        game.Hidden = (_, _) => true;
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 0, 20), level));
        game.All.Seen(Ann, Wolf, 1, false);
        game.Run(15.8);
        Assert.Empty(game.BlowHits);
        game.Hidden = null;
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 0, 5.5f), level));
        game.Run(0.1, () => game.Ride.ActiveBlow != OwnBlow.None);
        Assert.Equal(OwnBlow.Bite, game.Ride.ActiveBlow);
        game.Run(2, () => game.BlowHits.Count > 0);
        Assert.Contains(game.BlowHits, hit => hit.Hit.Target == Wolf && hit.Hit.Blow == OwnBlow.Bite);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhenBlockedAfterClosingSheOnlySendsAWaveThroughAClearGap(bool clear)
    {
        var (game, feet, level) = StandingBesideOwner();
        game.AnnAt = feet + Vector3.Transform(new Vector3(-6, 0, -5), level);
        var target = feet + Vector3.Transform(new Vector3(0, 0, 28), level);
        AddFoe(game, Wolf, target);
        // A low bough stops her shoulders but leaves room for a wave below it.
        // A solid wall of the same width stops the wave as well.
        for (var row = -12; row <= 12; row++)
        {
            var at = feet + Vector3.Transform(new Vector3(row * 1.35f, 0, 15), level);
            game.Things.Add(new("rock", FakeOwn.World(at + new Vector3(-0.8f, clear ? 1.5f : 0, -0.8f)),
                FakeOwn.World(at + new Vector3(0.8f, 5, 0.8f))));
        }
        game.Ride.Feet!.Solids = [.. game.Things];
        game.All.Seen(Ann, Wolf, 1, false);
        game.Run(26, () => game.BlowHits.Count > 0);
        if (clear)
        {
            Assert.InRange(Vector3.Distance(game.Dragon.Feet, target), 13, 23);
            Assert.Contains(game.BlowHits, hit => hit.Hit.Target == Wolf && hit.Hit.Ring && hit.Hit.Blow == OwnBlow.Slam);
        }
        else Assert.Empty(game.BlowHits);
        Assert.Empty(game.Struck);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BesideSlamAimsBetweenTrunksAndStillChecksTheGapAtImpact(bool closes)
    {
        var (game, _, level) = StandingBesideOwner();
        var feet = game.Ride.Feet!;
        var start = feet.Feet;
        var target = start + Vector3.Transform(new Vector3(-2.2f, 0.7f, 22), level);
        game.AnnAt = start + Vector3.Transform(new Vector3(-6, 0, -5), level);
        var foe = FakeOwn.World(target);
        game.High = (x, z) => foe.DistanceTo(new(x, foe.Y, z)) < 1 ? foe.Y - 0.1 : FakeOwn.World(start).Y;
        AddFoe(game, Wolf, target);
        // The line from her feet is clear. The one from between her hands
        // catches the near edge of a tree when she stops six degrees off.
        var tree = start + Vector3.Transform(new Vector3(-0.15f, 0, 4.3f), level);
        var half = new Vector3(0.12f, 4, 0.12f);
        game.Things.Add(new("tree", FakeOwn.World(tree - half), FakeOwn.World(tree + half)));
        feet.Solids = [.. game.Things];
        var hands = start + Vector3.Transform(OwnBlows.Seen(OwnBlow.Slam).At, level);
        Assert.False(feet.Blocked(start + Vector3.UnitY, target + Vector3.UnitY));
        Assert.True(feet.Blocked(hands + Vector3.UnitY, target + Vector3.UnitY));
        game.All.Seen(Ann, Wolf, 1, false);
        Assert.True(game.Ride.TryBesideBlow(OwnBlow.Slam, target));
        game.Run(2.2);
        Assert.True(game.Ride.HasRings);
        if (closes)
        {
            var middle = (start + target) / 2;
            game.Things.Add(new("wall", FakeOwn.World(middle - Vector3.One), FakeOwn.World(middle + Vector3.One * 3)));
            feet.Solids = [.. game.Things];
        }
        game.Run(1.6);
        if (closes) Assert.Empty(game.BlowHits);
        else
        {
            var hit = Assert.Single(game.BlowHits).Hit;
            Assert.True(hit.Ring);
            Assert.Equal(Wolf, hit.Target);
        }
    }

    [Fact]
    public void FailedApproachDoesNotEndTheReturnWalkWhileSheTurnsAfterTheWave()
    {
        var (game, _, level) = StandingBesideOwner();
        var feet = game.Ride.Feet!;
        var start = feet.Feet;
        // The soldier is still ahead of her. The owner is 13.8 m away, almost directly behind.
        game.AnnAt = start + Vector3.Transform(new Vector3(-7.4f, 0, -11.65f), level);
        var target = start + Vector3.Transform(new Vector3(-2.1f, 0, 21.6f), level);
        AddFoe(game, Wolf, target);
        game.All.Seen(Ann, Wolf, 1, false);
        Assert.True(game.Ride.TryBesideBlow(OwnBlow.Slam, target));
        // She cannot take another stride toward the soldier while the ring travels.
        game.Hidden = (from, to) => from.Y > start.Y + 2 && DragonPrey.Flat(to - target) < 1; // Hide the target from her mouth.
        game.Water = at => Vector3.Dot(at - start, Vector3.Transform(Vector3.UnitZ, level)) > 0.2f;
        game.Run(4, () => game.BlowHits.Count > 0);
        Assert.True(Assert.Single(game.BlowHits).Hit.Ring);
        Assert.True(feet.NoWay, $"At impact {feet.Clip.Name}, walks={feet.Walks}, burning={feet.Burns}");
        game.Near.Clear();
        game.Run(32, () => feet.IsLying);
        Assert.True(feet.IsLying, $"Ended in {feet.Clip.Name}, {DragonPrey.Flat(feet.Feet - game.AnnAt):0.0} m away");
        Assert.InRange(DragonPrey.Flat(feet.Feet - game.AnnAt), OwnBeside.OwnerKeepOff, OwnNumbers.LiesFor);
    }

    [Fact]
    public void UsesOwnBlowsForAheadSideBehindAndSharesWaitsWithRiding()
    {
        var (game, feet, level) = StandingBesideOwner();

        // Foe ahead in bite reach + foe to the side -> bite, then swipe/tail/slam while bite waits!
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 0, 5.5f), level));
        AddFoe(game, Wolf2, feet + Vector3.Transform(new Vector3(-7.0f, 0, -1.0f), level));
        game.All.Seen(Ann, Wolf, 10, healing: false);

        game.Run(10);
        var blows = game.BlowHits.Select(h => h.Hit.Blow).Distinct().ToList();
        output.WriteLine($"distinct blows landed: {string.Join(", ", blows)}");
        Assert.NotEmpty(blows);
        Assert.Contains(OwnBlow.Bite, blows);
        Assert.True(blows.Count >= 2, $"Expected multiple blows while bite waits, got: {string.Join(", ", blows)}");
        Assert.DoesNotContain(OwnBlow.Gust, blows);
        Assert.All(game.BlowHits, h => Assert.Equal(Wolf, h.Hit.Target));
        Assert.Equal(OwnBlows.Damage(OwnBlow.Bite, OwnFoeKind.Ordinary, 45, 0.5), game.BlowHits.First(h => h.Hit.Blow == OwnBlow.Bite).Hit.Amount);
        // Blow waits are shared on OwnRide so mounting right after respects them.
        Assert.False(game.Ride.BlowReady(OwnBlowKind.Bite) && game.Ride.BlowReady(OwnBlowKind.Swipe) && game.Ride.BlowReady(OwnBlowKind.Slam));
    }

    [Fact]
    public void BreathesShortBurstEvery12SecondsWhenPlayersClearAndDestroysNothing()
    {
        var (game, feet, level) = StandingBesideOwner();
        // Foe stands 22 m straight ahead on a rock 6 m high (unreachable -> triggers short breath!).
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 6, 22), level));
        game.All.Seen(Ann, Wolf, 10, healing: false);

        // First short breath fires promptly, burns the enemy, destroys nothing.
        game.Run(4.0);
        Assert.True(game.AloneBreathCalls > 0, "Expected autonomous short breath via BreathesAlone");
        Assert.NotEmpty(game.Burnt);
        Assert.Empty(game.Struck); // digs nothing, breaks no buildings
        Assert.Equal(0, game.Flames); // no ground fire patches

        // Wait until breath finishes and check 12 s cooldown holds.
        game.Run(2.0);
        var callsAfterFirst = game.AloneBreathCalls;
        game.Run(8.0);
        Assert.Equal(callsAfterFirst, game.AloneBreathCalls);

        // After ~12 s wait, breathes a second short burst.
        game.Run(6.0);
        Assert.True(game.AloneBreathCalls > callsAfterFirst, "Expected second short breath after ~12 s wait");
        Assert.Empty(game.Struck);
        Assert.Equal(0, game.Flames);
    }

    [Fact]
    public void SparesOwnerAndSecondPlayerFromBreathAndAbortsIfPlayerStepsIntoLine()
    {
        // Pure geometry check first.
        Vector3 mouth = new(0, 4, 5), target = new(0, 1, 25);
        Assert.True(OwnBeside.IsPlayerInFire(mouth, target, [new(0, 0, 15)]));       // owner directly in jet
        Assert.True(OwnBeside.IsPlayerInFire(mouth, target, [new(2, 0, 24)]));       // player near splash
        Assert.False(OwnBeside.IsPlayerInFire(mouth, target, [new(-15, 0, -5)]));    // player safely behind/aside

        // Full dragon test: 2nd player stands between dragon and unreachable enemy -> NO breath!
        var (game, feet, level) = StandingBesideOwner();
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 6, 22), level));
        game.ExtraPlayers.Add(FakeOwn.World(feet + Vector3.Transform(new Vector3(0, 0, 14), level)));
        game.All.Seen(Ann, Wolf, 10, healing: false);

        game.Run(4.0);
        Assert.Equal(0, game.AloneBreathCalls);
        Assert.Empty(game.Burnt);

        // 2nd player moves out of the line -> breath starts -> 2nd player steps back in -> immediately aborts!
        game.ExtraPlayers.Clear();
        game.Run(1.5, () => game.Ride.Beside.BreathBurns);
        Assert.True(game.Ride.Beside.BreathBurns);
        game.ExtraPlayers.Add(FakeOwn.World(feet + Vector3.Transform(new Vector3(0, 0, 14), level)));
        game.Run(0.2);
        Assert.False(game.Ride.Beside.IsBreathing);
    }

    [Fact]
    public void NeverTramplesThroughHerOwner()
    {
        // Owner right in front of her feet -> stops and waits instead of walking through them.
        OwnBeside.AvoidOwner(Vector3.Zero, 0, new(0, 0, 3.5f), new(0, 0, 25), 1, out var walksClose, out _);
        Assert.False(walksClose);

        // Owner further ahead directly on her line -> steers clearly to the side.
        OwnBeside.AvoidOwner(Vector3.Zero, 0, new(0.5f, 0, 9f), new(0, 0, 25), 1, out var walksWide, out var facesWide);
        Assert.True(walksWide);
        Assert.True(MathF.Abs(HuntWay.Off(0, facesWide)) >= 45f, $"Expected wide detour around owner, got {facesWide}");

        // Owner off to the side -> walks straight toward enemy.
        OwnBeside.AvoidOwner(Vector3.Zero, 0, new(-12, 0, 5), new(0, 0, 25), 1, out var walksClear, out var facesClear);
        Assert.True(walksClear);
        Assert.True(MathF.Abs(HuntWay.Off(0, facesClear)) < 5f);
    }

    [Fact]
    public void UnreachableEnemyWithoutLineOfSightMakesDragonStayPut()
    {
        var (game, feet, level) = StandingBesideOwner();

        // Enemy inside a building / behind a wall (high + line of sight blocked).
        game.Hidden = (_, _) => true;
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 6, 22), level));
        game.All.Seen(Ann, Wolf, 10, healing: false);

        var start = game.Dragon.Feet;
        game.Run(5.0);
        Assert.True(game.Ride.Beside.IsUnreachable);
        Assert.Equal(0, game.AloneBreathCalls);
        Assert.True(DragonPrey.Flat(game.Dragon.Feet - start) < 1.0, "Dragon must not walk toward unreachable enemy");
    }

    [Fact]
    public void RespectsReachSafetyRulesStayOrderAndSetting()
    {
        var (game, feet, level) = StandingBesideOwner();

        // Wild dragon & animal being tamed: always spared even if they hurt owner.
        AddFoe(game, WildDragon, game.AnnAt + new Vector3(10, 0, 0), target: GuardTarget.Spared);
        AddFoe(game, BeingTamed, game.AnnAt + new Vector3(8, 0, 0), target: GuardTarget.Spared);
        game.All.Seen(Ann, WildDragon, 40, false);
        game.All.Seen(Ann, BeingTamed, 20, false);
        Assert.False(game.Ride.Beside.IsFighting);

        // Tamable animal: ignored on owner hit, defended if it hits owner first.
        AddFoe(game, Tamable, feet + Vector3.Transform(new Vector3(0, 0, 5.5f), level), target: GuardTarget.Tamable);
        game.All.Seen(Tamable, Ann, 10, false);
        Assert.False(game.Ride.Beside.IsFighting);

        // Owner sneaking before fight begins: ignores hostile hit too.
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 0, 5.5f), level));
        game.Sneaking.Add(Ann);
        game.All.Seen(Wolf, Ann, 10, false);
        game.All.Seen(Ann, Wolf, 10, false);
        Assert.False(game.Ride.Beside.IsFighting);
        game.Sneaking.Remove(Ann);

        // Foe beyond 45 m from owner: ignored.
        AddFoe(game, Wolf2, game.AnnAt + new Vector3(0, 0, 47));
        game.All.Seen(Ann, Wolf2, 10, false);
        Assert.False(game.Ride.Beside.IsFighting);

        // Second player's enemy ignored unless it hurts Ann.
        game.All.Seen(Ben, Wolf, 10, false);
        game.All.Seen(Wolf, Ben, 10, false);
        Assert.False(game.Ride.Beside.IsFighting);

        // HorseDefendsOwner = false applies to the dragon too.
        game.Rule.HorseDefendsOwner = false;
        game.All.Seen(Ann, Wolf, 10, false);
        Assert.False(game.Ride.Beside.IsFighting);
        game.Rule.HorseDefendsOwner = true;

        // Order to stay means stay.
        Assert.NotNull(game.All.Order(Ann, stay: true));
        game.All.Seen(Ann, Wolf, 10, false);
        Assert.False(game.Ride.Beside.IsFighting);
        Assert.NotNull(game.All.Order(Ann, stay: false));

        // Tamable hits owner first -> dragon defends and hits it!
        game.Near.RemoveAll(n => n.Entity == Wolf);
        game.All.Seen(Ann, Tamable, 10, false);
        Assert.True(game.Ride.Beside.IsFighting);
        game.Run(3.0, () => game.BlowHits.Any(h => h.Hit.Target == Tamable));
        Assert.Contains(game.BlowHits, h => h.Hit.Target == Tamable);

        // Dragon takes no harm (OwnRules.CanDie stays false).
        Assert.False(OwnRules.CanDie);
    }

    [Fact]
    public void InterruptionsAndSlowTicksMidBlowAndMidBreathNeverThrow()
    {
        var (game, feet, level) = StandingBesideOwner();

        // Start short breath, then interrupt with slow 0.5 s ticks + mounting prompt!
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 6, 22), level));
        game.All.Seen(Ann, Wolf, 10, false);
        game.Run(1.5, () => game.Ride.Beside.BreathBurns);
        Assert.True(game.Ride.Beside.BreathBurns);

        // Slow 0.5 s ticks mid-breath.
        game.All.Tick(0.5);
        game.All.Tick(0.5);

        // Owner clicks mount prompt right in the middle of combat -> cleanly cancels combat and breath.
        game.Prompt!(Ann);
        Assert.False(game.Ride.Beside.IsActive);
        game.Run(0.5);
        Assert.False(game.Dragon.JetBurns);

        // Start a melee blow, then send dragon home mid-blow -> never throws and lands no late harm.
        var (game2, f2, l2) = StandingBesideOwner();
        AddFoe(game2, Wolf, f2 + Vector3.Transform(new Vector3(0, 0, 5.5f), l2));
        game2.All.Seen(Ann, Wolf, 10, false);
        game2.Run(0.5, () => game2.Ride.ActiveBlow != OwnBlow.None);
        Assert.NotEqual(OwnBlow.None, game2.Ride.ActiveBlow);
        game2.All.HorseCalled(Ann);
        game2.Run(1.5);
        Assert.False(game2.Ride.Beside.IsActive);
        Assert.Equal(OwnBlow.None, game2.Ride.ActiveBlow);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("portal")]
    [InlineData("gone")]
    [InlineData("wall")]
    [InlineData("floor")]
    [InlineData("solid")]
    [InlineData("player")]
    [InlineData("base")]
    [InlineData("taming")]
    public void ABlowChecksAgainAtImpact(string when)
    {
        var (game, feet, level) = StandingBesideOwner();
        var pos = feet + Vector3.Transform(new Vector3(0, 0, 5.5f), level);
        AddFoe(game, Wolf, pos);
        game.All.Seen(Ann, Wolf, 10, false);
        game.Run(1, () => game.Ride.ActiveBlow != OwnBlow.None);
        Assert.NotEqual(OwnBlow.None, game.Ride.ActiveBlow);
        switch (when)
        {
            case "owner": game.OwnerAsleep = true; break;
            case "portal": game.AnnAt += Vector3.UnitY * 80; break;
            case "gone": game.TooFar = true; break;
            case "wall": game.Hidden = (_, _) => true; break;
            case "player": game.MissingPlayer = true; break;
            case "solid":
                var middle = (feet + pos) / 2;
                game.Ride.Feet!.Solids = [new("wall", FakeOwn.World(middle - Vector3.One), FakeOwn.World(middle + new Vector3(1, 4, 1)))];
                break;
            case "floor": AddFoe(game, Wolf, pos + Vector3.UnitY * 3); break;
            case "base": game.InBase = _ => true; break;
            case "taming": game.Targets[Wolf] = GuardTarget.Spared; break;
        }
        game.Run(3);
        Assert.Empty(game.BlowHits);
        Assert.Empty(game.Burnt);
    }

    [Fact]
    public void JetEndsOnTheFirstUnsafeStepAndNeverReachesBeyondTheFight()
    {
        var (game, feet, level) = StandingBesideOwner();
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 6, 22), level));
        AddFoe(game, Wolf2, feet + Vector3.Transform(new Vector3(0, 6, 21), level));
        game.All.Seen(Ann, Wolf, 10, false);
        game.Run(4, () => game.Dragon.JetBurns);
        Assert.True(game.Dragon.JetBurns);
        Assert.InRange(game.Dragon.Breath!.Value.Reach, 1, 26);
        var calls = game.AloneBreathCalls;
        game.ExtraPlayers.Add(FakeOwn.World(feet + Vector3.Transform(new Vector3(0, -10, 14), level)));
        game.All.Tick(0.1);
        Assert.Null(game.Dragon.Breath);
        game.Run(1);
        Assert.Equal(calls, game.AloneBreathCalls);
        Assert.Empty(game.Burnt);
        Assert.Empty(game.Struck);
    }

    [Fact]
    public void DefendingTheOwnerInterruptsDrinkingEvenWithAStaleWaterTarget()
    {
        var (game, feet, level) = StandingBesideOwner();
        game.Rule.MountsNeedCare = true;
        game.LowDrinkTarget = (game.Ride.Body, game.Ride.Feet!.Yaw);
        game.Run(20, () => game.Dragon.Step.Clip.Name == "drink_low");
        Assert.Equal("drink_low", game.Dragon.Step.Clip.Name);
        AddFoe(game, Wolf, feet + Vector3.Transform(new Vector3(0, 0, 18), level));
        game.All.Seen(Ann, Wolf, 15, healing: false);
        Assert.True(game.Ride.Beside.IsFighting);
        game.Run(0.25);
        Assert.False(game.Dragon.Step.Clip.Name.StartsWith("drink_low", StringComparison.Ordinal));
    }
}
