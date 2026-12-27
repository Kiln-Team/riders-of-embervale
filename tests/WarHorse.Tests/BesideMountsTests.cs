// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Every non-dragon mount fighting beside its owner: reach 45/50 m, own moves (pounce, claws/sting, leap-pounce, roll), moving targets, safety rules and interruptions.</summary>
public sealed class BesideMountsTests : IDisposable
{
    private static readonly CharacterKey Owner = new(5, new Guid("22222222-2222-2222-2222-222222222222"));
    private static readonly CharacterKey OtherOwner = new(6, new Guid("33333333-3333-3333-3333-333333333333"));
    private static readonly EntityId Player = new(16), Player2 = new(17), Mount1 = new(2048), Mount2 = new(2049), Foe = new(3000), Foe2 = new(3001), Tamable = new(3200), WildDragon = new(3300), BeingTamed = new(3400);
    private const double Step = 1 / 30.0;

    private readonly FakeWorld _world = new();
    private readonly Moments _moments = new();

    public BesideMountsTests()
    {
        _world.Level = 45;
        _world.CanDrive = true;
        _world.KnowsFeet = true;
        _world.Characters[Player] = Owner;
        _world.Characters[Player2] = OtherOwner;
        _world.Places[Player] = new(0, 0, 0);
        _world.Places[Player2] = new(2, 0, 0);
        _world.Places[Mount1] = new(0, 0, 0);
        _world.Places[Mount2] = new(2, 0, 0);
    }

    public void Dispose() => _moments.Dispose();

    private HorseGuard Setup(string livery, EntityId? bodyId = null, CharacterKey? owner = null)
    {
        var id = bodyId ?? Mount1;
        _world.SetHealth(id, 400, 400);
        var guard = new HorseGuard(_world, _world, null!);
        guard.Add(new HorseBody(id, owner ?? Owner, new PetId(Guid.NewGuid()), livery));
        guard.Tick(0.6);
        return guard;
    }

    private void PutHostile(EntityId entity, double x, double z, int hp = 2000)
    {
        _world.Places[entity] = new(x, 0, z);
        _world.Enemies.Add(entity);
        _world.Targets[entity] = GuardTarget.Hostile;
        _world.SetHealth(entity, hp, hp);
    }

    private void Run(HorseGuard guard, double seconds, Action<double>? each = null)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Step)
        {
            guard.Tick(Step);
            if (_world.GuardSteers.Any(s => !s.Disposed && s.Orders.Count > 0)) _world.Obey(Mount1, Step);
            each?.Invoke(t);
        }
    }

    [Fact]
    public void StoryTemplatesAndOtherPlayersTamingAttemptsStayProtected()
    {
        Assert.True(OwnTargets.Story("Enemy_Scavenger_Ranger04_lore_questEntity"));
        Assert.True(OwnTargets.Story("Enemy_Fogger_Soldier01_lore_knowledgeTrigger"));
        Assert.False(OwnTargets.Story("Enemy_Fogger_Soldier01"));
        var targets = new OwnTargets();
        var first = new TameAttemptId(Guid.NewGuid());
        var next = new TameAttemptId(Guid.NewGuid());
        targets.TamingBegan(Tamable, first);
        targets.TamingBegan(Tamable, next);
        targets.TamingEnded(Tamable, first);
        Assert.True(targets.BeingTamed(Tamable));
        targets.TamingEnded(Tamable, next);
        Assert.False(targets.BeingTamed(Tamable));
    }

    [Fact]
    public void ReachIs45MetresForFoeAnd50MetresForMount()
    {
        Assert.Equal(45, Balance.GuardRange);
        Assert.Equal(50, Balance.StrayRange);

        var guard = Setup("bay");
        // Archer/mage hits a foe at 44 m: mount engages.
        PutHostile(Foe, 0, 44);
        guard.Seen(Foe, Player, 25, false);
        Assert.Equal([(Mount1, Foe)], _world.Sent);

        // Mount stays engaged while 49 m from owner, recalls past 50 m.
        _world.Places[Mount1] = new(0, 0, 49);
        guard.Tick(0.6);
        Assert.Single(_world.Sent);

        _world.Places[Mount1] = new(0, 0, 51);
        guard.Tick(0.6);
        Assert.Equal((Mount1, EntityId.None), _world.Sent[^1]);

        // Foe beyond 45 m is ignored.
        _world.Places[Mount1] = new(0, 0, 0);
        PutHostile(Foe2, 0, 46);
        guard.Seen(Foe2, Player, 25, false);
        Assert.Equal(2, _world.Sent.Count);
    }

    [Fact]
    public void SnowLeopardPouncesAtStationaryAndMovingTargetsAtLevel45()
    {
        var guard = Setup("leopard-snow");
        // The inherited attack and its damage factor stay out of custom moves.
        Assert.Empty(_world.BlowFactors);

        // Moving target running diagonally away from 7 m out.
        PutHostile(Foe, 0, 7.0);
        guard.Seen(Player, Foe, 10, false);
        Run(guard, 2.5, t =>
        {
            if (t < 1.2) _world.Places[Foe] = new(1.5 * t, 0, 7.0 + 2.0 * t);
        });

        var pounce = Mounts.Of("leopard-snow").KeyMoves.Single(m => m.Name == "pounce");
        var hit = Assert.Single(_world.Strikes);
        Assert.Equal((Foe, Balance.Damage(pounce.Blow, 45, 1), Mount1, pounce.Blow.Reaction, pounce.Blow.PushBack), hit);
        Assert.Equal(460, hit.Amount);
        // Steering lease was acquired and cleanly disposed after landing.
        Assert.NotEmpty(_world.GuardSteers);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));

        // Cooldown holds: no second pounce immediately, then pounces again after cooldown and disposes cleanly.
        var strikesBefore = _world.Strikes.Count;
        _world.Places[Mount1] = new(0, 0, 0);
        _world.Yaws[Mount1] = 0;
        _world.Places[Foe] = new(0, 0, 6);
        Run(guard, 1.0);
        Assert.Equal(strikesBefore, _world.Strikes.Count);
        for (var t = 0.0; t < pounce.Blow.Cooldown + 2.5 && _world.Strikes.Count == strikesBefore; t += Step)
        {
            guard.Tick(Step);
            if (_world.GuardSteers.Any(s => !s.Disposed && s.Orders.Count > 0)) _world.Obey(Mount1, Step);
        }
        Assert.True(_world.Strikes.Count > strikesBefore);
        // Foe falls after the second pounce: finish recovery and confirm every steering lease is disposed.
        _world.Enemies.Remove(Foe);
        _world.Targets.Remove(Foe);
        Run(guard, 1.5);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));
    }

    [Fact]
    public void ScorpionStingsWithHoldAndPoisonAndClawsWhileStingWaits()
    {
        var guard = Setup("scorpion-desert");
        Assert.Empty(_world.BlowFactors);

        PutHostile(Foe, 0, 3.0);
        guard.Seen(Player, Foe, 10, false);

        // Opens with sting (hold + poison), then claws while sting is on its 8 s cooldown.
        Run(guard, 7.5);

        var scorpion = Mounts.Of("scorpion-desert");
        var sting = scorpion.KeyMoves.Single(m => m.Name == "sting");
        var claws = scorpion.KeyMoves.Single(m => m.Name == "claws");

        Assert.Contains(_world.Strikes, s => s.Target == Foe && s.Amount == Balance.Damage(sting.Blow, 45, 1));
        Assert.Contains(_world.Strikes, s => s.Target == Foe && s.Amount == Balance.Damage(claws.Blow, 45, 1));
        Assert.Equal(322, Balance.Damage(sting.Blow, 45, 1));
        Assert.Equal(276, Balance.Damage(claws.Blow, 45, 1));
        Assert.NotEmpty(_world.Holds);
        Assert.Equal((Foe, sting.Holds!.Seconds, Mount1), _world.Holds[0]);
        Assert.Equal(sting.Poisons!.Seconds, _world.Poisons.Count);
        Assert.All(_world.Poisons, p => Assert.Equal((Foe, Balance.Poison(sting.Poisons!, 45, 1), Mount1), p));
        // Guard (slot 3, Held != null) is never used as an attack clip.
        Assert.DoesNotContain(_world.Clips, c => c.Name.Contains("guard", StringComparison.Ordinal));
    }

    [Fact]
    public void ScorpionUsesMovingClipsWhenChasingAndFallsBackWithoutShow()
    {
        var guard = Setup("scorpion-desert");
        _world.CanShowLegs = true;
        PutHostile(Foe, 0, 2.7);
        guard.Seen(Player, Foe, 10, false);

        // Move scorpion at 4 m/s along +Z (running gait) with foe staying 2.7 m ahead until moving sting finishes.
        Run(guard, 2.2, t =>
        {
            var z = 4.0 * t;
            _world.Places[Mount1] = new(0, 0, z);
            _world.Places[Foe] = new(0, 0, z + 2.7);
        });
        Assert.NotEmpty(_world.States);
        Assert.NotEmpty(_world.Strikes);
        Assert.True(_world.ClearedShows > 0);

        // Without Show capability, falls back cleanly to standing clip without burning cooldown.
        _world.CanShowLegs = false;
        _world.Strikes.Clear();
        _world.Clips.Clear();
        Run(guard, 2.5, t =>
        {
            _world.Places[Mount1] = new(0, 0, 10 + 2.0 * t);
            _world.Places[Foe] = new(0, 0, 12.7 + 2.0 * t);
        });
        Assert.NotEmpty(_world.Clips);
        Assert.NotEmpty(_world.Strikes);
    }

    [Fact]
    public void FoxLeapsAndSlamsDownOnMovingTargetWithHeightBonus()
    {
        var guard = Setup("fox-red");
        Assert.Empty(_world.BlowFactors);

        PutHostile(Foe, 0, 6.5);
        guard.Seen(Player, Foe, 10, false);
        Run(guard, 2.5, t =>
        {
            if (t < 1.1) _world.Places[Foe] = new(1.0 * t, 0, 6.5 + 1.5 * t);
        });

        var fox = Mounts.Of("fox-red");
        var leapMove = fox.LeapMove!;
        var hit = Assert.Single(_world.Strikes, s => s.Reaction == HitReaction.ThrowIntoAir);
        Assert.Equal(Foe, hit.Target);
        Assert.Equal(Mount1, hit.Attacker);
        Assert.Equal(HitReaction.ThrowIntoAir, hit.Reaction);
        Assert.Equal(leapMove.Blow.PushBack, hit.Push);
        // Fell from at least Leaps.Low (2.2 m): earns LeapBlow height bonus above base 230.
        Assert.True(hit.Amount > Balance.Damage(leapMove.Blow, 45, 1), $"Expected height bonus over 230, got {hit.Amount}");
        Assert.NotEmpty(_world.GuardSteers);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));
    }

    [Fact]
    public void CrocodileSnapsRollsOrdinaryFoesSlipsBossesAndWorksInWater()
    {
        var guard = Setup("croc-swamp");
        Assert.Empty(_world.BlowFactors);

        // 1. Ordinary foe on land: grabs, carries, rolls (4 bites + throw = 506 at L45).
        PutHostile(Foe, 0, 3.2);
        guard.Seen(Player, Foe, 10, false);
        Run(guard, 5.0);

        var total = _world.Strikes.Where(s => s.Target == Foe).Sum(s => s.Amount);
        Assert.Equal(506, total);
        Assert.Equal(HitReaction.ThrowIntoAir, _world.Strikes[^1].Reaction);
        Assert.Single(_world.Hung);
        Assert.True(_world.Hung[0].LetGo);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));

        // 2. Boss/elite (unthrowable) in water: snaps and slips without carrying (2 bites = 184 at L45).
        var roll = Mounts.Of("croc-swamp").KeyMoves.Single(m => m.Name == "roll");
        _world.Strikes.Clear();
        _world.Hung.Clear();
        _world.Afloat.Add(Mount1);
        _world.Water = _ => true;
        _world.Unthrowable.Add(Foe2);
        _world.Enemies.Remove(Foe);
        _world.Targets.Remove(Foe);
        _world.Places[Mount1] = new(0, 0, 0);
        _world.Yaws[Mount1] = 0;
        PutHostile(Foe2, 0, 3.0);
        guard.Tick(0.6); // recalls old foe
        Run(guard, roll.Blow.Cooldown + 0.5);
        guard.Seen(Player, Foe2, 10, false);
        Run(guard, 4.0);

        Assert.Equal(184, _world.Strikes.Where(s => s.Target == Foe2).Sum(s => s.Amount));
        Assert.Empty(_world.Hung);
        Assert.Contains(_world.States, s => s == roll.Grabs!.Water!.Slips.State);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));
    }

    [Theory]
    [InlineData(0.86, -0.26, 0.12, 0.22, 303)]
    [InlineData(0.86, -0.26, 0.13, -1.11, 220)]
    public void SnapReachesTheFoeAtTheBaseOfTheJaws(double x, double z, double tx, double tz, double yaw)
    {
        // Relative positions at the last two attacks in beside-croc-moving.
        var guard = Setup("croc-swamp");
        _world.Places[Mount1] = new(x, 0, z);
        _world.Yaws[Mount1] = yaw;
        PutHostile(Foe, tx, tz);
        guard.Seen(Player, Foe, 10, false);
        Run(guard, 3);
        Assert.Equal(506, _world.Strikes.Where(s => s.Target == Foe).Sum(s => s.Amount));
        Assert.True(Assert.Single(_world.Hung).LetGo);
    }

    [Fact]
    public void CloseSnapStillMissesIfTheFoeDucksBehind()
    {
        var guard = Setup("croc-swamp");
        PutHostile(Foe, 0, 0.9);
        guard.Seen(Player, Foe, 10, false);
        Run(guard, 0.5);
        Assert.Contains(Mounts.Of("croc-swamp").KeyMoves.Single(m => m.Grabs != null).Grabs!.Land!.Rolls.State, _world.States);
        _world.Places[Foe] = new(0, 0, -0.9);
        Run(guard, 2);
        Assert.Empty(_world.Strikes);
        Assert.Empty(_world.Hung);
    }

    [Theory]
    [InlineData("leopard-snow")]
    [InlineData("croc-swamp")]
    [InlineData("scorpion-desert")]
    [InlineData("turtle-moss")]
    public void WalksAroundTheOwnerAndASecondObstructionOnTheWayToAnArchersFoe(string coat)
    {
        var guard = Setup(coat);
        _world.Places[Mount1] = new(-2.92, 0, -7.24);
        PutHostile(Foe, 13.01, 31.41);
        // The live bodies stop at the same place, 0.9 m from the owner. The
        // second obstacle is invisible to a ground ray, like a narrow tree.
        _world.Keeps = p => Math.Sqrt(p.X * p.X + p.Z * p.Z) < 0.95 ||
            Math.Abs(p.X - 6.5) < 1.4 && Math.Abs(p.Z - 16) < 0.7 ? _world.Places[Mount1] : p;
        guard.Seen(Foe, Player, 1, false);
        Run(guard, 24);
        Assert.Contains(_world.Strikes, s => s.Target == Foe);
        Assert.Empty(_world.Sent);
    }

    [Theory]
    [InlineData("bay")]
    [InlineData("pegasus")]
    public void LateCombatStartupGetsToTheFoeAndHandsBackForTheRear(string coat)
    {
        var guard = Setup(coat);
        _world.Places[Mount1] = new(-4.69, 0, -2.38);
        PutHostile(Foe, 13.01, 31.41);
        guard.Seen(Foe, Player, 1, false);
        // Native combat only woke after about four seconds and never advanced.
        Run(guard, 4.5);
        Assert.Equal([(Mount1, Foe)], _world.Sent);
        Run(guard, 6, _ =>
        {
            if (_world.Places[Mount1].DistanceTo(_world.Places[Foe]) < 7)
                _world.Places[Mount1] = new(13.01, 0, 29);
        });
        Assert.InRange(_world.Places[Mount1].DistanceTo(_world.Places[Foe]), 0, 7);
        Assert.True(Assert.Single(_world.GuardSteers).Disposed);
        Assert.Equal([(Mount1, Foe)], _world.Sent);
        _world.Enemies.Clear();
        _world.Targets.Clear();
        guard.Tick(Step);
        Assert.Equal((Mount1, EntityId.None), _world.Sent[^1]);
    }

    [Fact]
    public void SkirtsASeamOfTarAndNeverStepsIntoIt()
    {
        var guard = Setup("turtle-moss");
        PutHostile(Foe, 0, 34);
        _world.Tar = p => Math.Abs(p.X) < 1.6 && p.Z is > 14 and < 17;
        guard.Seen(Foe, Player, 1, false);
        Run(guard, 22, _ => Assert.False(_world.Tar(_world.Places[Mount1])));
        Assert.Contains(_world.Strikes, s => s.Target == Foe);
    }

    [Fact]
    public void ASmallDelayBeforeASlowBodyTurnsDoesNotEndItsFight()
    {
        var guard = Setup("turtle-moss");
        PutHostile(Foe, 0, 34);
        guard.Seen(Foe, Player, 1, false);
        for (var i = 0; i < 10; i++) guard.Tick(0.5);
        Run(guard, 20);
        Assert.Contains(_world.Strikes, s => s.Target == Foe);
    }

    [Fact]
    public void HorseAndPegasusKeepRearAndKick()
    {
        // Horse & Pegasus keep block damage scaling (rear) and behind kick.
        foreach (var coat in (string[])["bay", "pegasus"])
        {
            _world.BlowFactors.Clear();
            _world.Strikes.Clear();
            _world.Clips.Clear();
            var guard = Setup(coat);
            Assert.Equal(Balance.AloneFactor(45, 1), _world.BlowFactors[^1].Factor, 0.001);
            PutHostile(Foe, 0, 3);
            PutHostile(Foe2, 0, -2.2);
            guard.Seen(Player, Foe, 10, false);
            Run(guard, 1.5);
            Assert.Equal(["kick"], _world.Clips.Select(c => c.Name));
            Assert.Equal(230, Assert.Single(_world.Strikes).Amount);
        }

    }

    [Fact]
    public void SlamUsesExistingClipsAtTouchdownAndWaits()
    {
        var guard = Setup("turtle-moss");
        Assert.Empty(_world.BlowFactors);
        PutHostile(Foe, 0, 4);
        PutHostile(Foe2, 1, 4);
        guard.Seen(Player, Foe, 10, false);
        guard.Seen(Player, Foe2, 10, false);
        Run(guard, 0.7);
        Assert.Empty(_world.Dust);
        Assert.Empty(_world.Strikes);
        Assert.Contains(HorseClips.IdOf(Legs.Hop), _world.States);
        Run(guard, 2);
        Assert.Contains(HorseClips.IdOf(Legs.Land), _world.States);
        Assert.Equal(0, Assert.Single(_world.Dust).Y);
        Assert.Equal(2, _world.Strikes.Count);
        Assert.All(_world.Strikes, h => { Assert.Equal(460, h.Amount); Assert.Equal(55, h.Push); });
        Assert.Empty(_world.Sent);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));
        Run(guard, 3);
        Assert.Single(_world.Dust);
        Run(guard, 3);
        Assert.Equal(2, _world.Dust.Count);
    }

    [Fact]
    public void SharedMoveWaitsOutliveBetweenBesideAndRidden()
    {
        double clock = 0;
        var sharedWaits = new MoveWaits(() => clock);
        var sharedAils = new Ails(_world);
        _world.SetHealth(Mount1, 400, 400);
        var guard = new HorseGuard(_world, _world, null!, _ => sharedWaits, () => sharedAils);
        guard.Add(new HorseBody(Mount1, Owner, new PetId(Guid.NewGuid()), "scorpion-desert"));
        guard.Tick(0.6);

        PutHostile(Foe, 0, 3.0);
        guard.Seen(Player, Foe, 10, false);
        for (var i = 0; i < 45; i++)
        {
            clock += Step;
            guard.Tick(Step);
            sharedAils.Tick(Step);
        }

        var sting = Mounts.Of("scorpion-desert").KeyMoves.Single(m => m.Name == "sting");
        Assert.True(sharedWaits.Left(sting) > 5.0, "Sting wait should carry over to a rider who mounts right after");
    }

    [Fact]
    public void RespectsWildDragonsTamablesBeingTamedSneakingSecondPlayerAndStay()
    {
        var guard = Setup("scorpion-desert");
        // 1. Wild dragon is spared even when it hits owner.
        _world.Places[WildDragon] = new(0, 0, 5);
        _world.Targets[WildDragon] = GuardTarget.Spared;
        guard.Seen(Player, WildDragon, 50, false);
        Assert.Empty(_world.Sent);

        // 2. Animal being tamed is spared even when it hits owner (e.g. wild duel/hunt).
        _world.Places[BeingTamed] = new(0, 0, 4);
        _world.Targets[BeingTamed] = GuardTarget.Spared;
        guard.Seen(Player, BeingTamed, 20, false);
        Assert.Empty(_world.Sent);

        // 3. Tamable animal is NOT attacked when owner hits it, YES when it hits owner first.
        _world.Places[Tamable] = new(0, 0, 3.0);
        _world.Targets[Tamable] = GuardTarget.Tamable;
        _world.SetHealth(Tamable, 500, 500);
        guard.Seen(Tamable, Player, 10, false);
        Assert.Empty(_world.Sent);

        // Owner sneaking before fight begins: ignores even hostile hit!
        PutHostile(Foe, 0, 3.0);
        _world.Sneaking.Add(Player);
        guard.Seen(Foe, Player, 10, false);
        guard.Seen(Player, Foe, 10, false);
        Assert.Empty(_world.Sent);
        _world.Sneaking.Remove(Player);

        // Tamable attacks owner first -> mount defends and lands blows on it!
        guard.Seen(Player, Tamable, 10, false);
        Assert.Empty(_world.Sent); // No native attack on a creature without a front blow.
        Run(guard, 1.5);
        Assert.Contains(_world.Strikes, s => s.Target == Tamable);

        // If owner sneaks AFTER fight has already begun, mount does not abort.
        _world.Sneaking.Add(Player);
        guard.Tick(0.6);
        Assert.Empty(_world.Sent); // no native order
        _world.Sneaking.Remove(Player);

        // If someone starts taming the active target mid-fight -> immediately recalls!
        _world.Targets[Tamable] = GuardTarget.Spared;
        guard.Tick(0.6);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));

        // 4. Second player's enemy counts ONLY if it hurts Player 1, never when it hits/is hit by Player 2.
        var sentBefore = _world.Sent.Count;
        guard.Seen(Player2, Foe, 15, false);
        guard.Seen(Foe, Player2, 15, false);
        Assert.Equal(sentBefore, _world.Sent.Count);

        // No fight between two players' mounts.
        _world.Targets[Mount2] = GuardTarget.Spared;
        guard.Seen(Mount2, Player, 10, false);
        guard.Seen(Player, Mount2, 10, false);
        Assert.Equal(sentBefore, _world.Sent.Count);

        // 5. PetOrder.Stay means stay: never starts, and aborts active fight without sending Follow.
        _world.CurrentOrder = PetOrder.Stay;
        guard.Seen(Player, Foe, 10, false);
        Assert.Equal(sentBefore, _world.Sent.Count);

        _world.CurrentOrder = PetOrder.Follow;
        guard.Seen(Player, Foe, 10, false);
        Run(guard, 0.3);
        Assert.False(_world.GuardSteers[^1].Disposed);
        var afterStart = _world.Sent.Count;
        _world.CurrentOrder = PetOrder.Stay;
        guard.Tick(0.6);
        Assert.Equal(afterStart, _world.Sent.Count); // did not override Stay with Follow
    }

    [Fact]
    public void InterruptionsAndSlowTicksMidMoveNeverThrowOrLeakLeases()
    {
        // Mid-grab crocodile interrupted by mounting, Stay, owner leaving, teleport and 0.5 s slow ticks.
        var guard = Setup("croc-swamp");
        PutHostile(Foe, 0, 3.0);
        guard.Seen(Player, Foe, 10, false);
        Run(guard, 0.8); // jaws have shut and carrying Foe
        Assert.Single(_world.Hung);
        Assert.False(_world.Hung[0].LetGo);

        // Rider starts boarding -> Yield immediately drops carried foe and disposes steering lease!
        guard.Yield(Mount1);
        Assert.True(_world.Hung[0].LetGo);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));

        // Slow 0.5 s ticks + owner leaves mid-pounce on leopard.
        _world.GuardSteers.Clear();
        _world.Sent.Clear();
        var leopard = Setup("leopard-snow");
        PutHostile(Foe2, 0, 6.0);
        leopard.Seen(Player, Foe2, 10, false);
        leopard.Tick(0.5);
        leopard.Tick(0.5);
        _world.Characters.Remove(Player); // owner disconnected
        leopard.Tick(0.5);
        leopard.Tick(0.5);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));

        // Portal / teleport > 50 m away mid-leap on fox.
        _world.Characters[Player] = Owner;
        _world.GuardSteers.Clear();
        var fox = Setup("fox-red");
        fox.Seen(Player, Foe2, 10, false);
        Run(fox, 0.4);
        _world.Places[Player] = new(500, 0, 500);
        fox.Tick(0.5);
        fox.Tick(0.5);
        Assert.All(_world.GuardSteers, s => Assert.True(s.Disposed));
    }

    [Theory]
    [InlineData("sleep")]
    [InlineData("dead")]
    [InlineData("body")]
    [InlineData("lost")]
    [InlineData("drive")]
    [InlineData("gone")]
    [InlineData("stay")]
    [InlineData("call")]
    [InlineData("world")]
    [InlineData("wall")]
    [InlineData("veer")]
    public void InterruptedLeapReleasesControlAndCannotLandALateHit(string when)
    {
        var guard = Setup("turtle-moss");
        PutHostile(Foe, 0, 4);
        guard.Seen(Player, Foe, 10, false);
        Run(guard, 0.6);
        var steer = Assert.Single(_world.GuardSteers);
        Assert.False(steer.Disposed);
        switch (when)
        {
            case "sleep": _world.Sleeping.Add(Player); break;
            case "dead": _world.SetHealth(Player, 0); break;
            case "body": _world.SetHealth(Mount1, 0); break;
            case "lost": steer.Lost = true; break;
            case "drive": _world.CanDrive = false; break;
            case "gone": _world.Gone.Add(Foe); break;
            case "stay": _world.CurrentOrder = PetOrder.Stay; break;
            case "call": guard.Yield(Mount1); break;
            case "world": guard.Reset(); break;
            case "veer":
                _world.Places[Foe] = new(3, 0, 4);
                _world.Deadly = p => p.X > 2;
                break;
            case "wall": _world.Sight = (_, _) => Probe.No; break;
        }
        Run(guard, 3);
        Assert.True(steer.Disposed);
        Assert.Single(_world.GuardSteers);
        Assert.Empty(_world.Sent);
        Assert.Empty(_world.Strikes);
        Assert.Empty(_world.Dust);
    }

    [Theory]
    [InlineData("water")]
    [InlineData("tar")]
    [InlineData("shroud")]
    [InlineData("drop")]
    [InlineData("loading")]
    [InlineData("roof")]
    public void UnsafeApproachNeverAsksForMovement(string danger)
    {
        var guard = Setup("leopard-snow");
        switch (danger)
        {
            case "water": _world.Water = _ => true; break;
            case "tar": _world.Tar = _ => true; break;
            case "shroud": _world.Deadly = _ => true; break;
            case "drop": _world.GroundAt = p => (Probe.Yes, p with { Y = -6 }); break;
            case "loading": _world.Loads = true; break;
            case "roof": _world.Sight = (_, _) => Probe.No; break;
        }
        PutHostile(Foe, 0, 44);
        guard.Seen(Foe, Player, 2, false);
        Run(guard, 2);
        Assert.Empty(_world.Sent);
        Assert.Empty(_world.GuardSteers);
    }

    [Fact]
    public void StalledAtAnObstacleOrTryingToReachAFleeingFoeItGivesUp()
    {
        var guard = Setup("fox-red");
        PutHostile(Foe, 0, 44);
        guard.Seen(Foe, Player, 2, false);
        for (var i = 0; i < 14; i++) guard.Tick(0.5);
        Assert.True(Assert.Single(_world.GuardSteers).Disposed);
        Assert.Empty(_world.Sent);
        Assert.Empty(_world.Strikes);
    }

    [Fact]
    public void SlamsMissAndDoNotPullUninvolvedFoesIntoTheFight()
    {
        var guard = Setup("turtle-moss");
        PutHostile(Foe, 0, 4);
        PutHostile(Foe2, 0, 4);
        guard.Seen(Player, Foe, 2, false);
        Run(guard, 0.85);
        _world.Places[Foe] = new(20, 0, 4);
        Run(guard, 1.5);
        Assert.Single(_world.Dust);
        Assert.Empty(_world.Strikes);
        _world.Places[Foe] = new(0, 0, 4);
        Run(guard, 3);
        Assert.Single(_world.Dust);
    }
}
