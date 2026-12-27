// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the horse does to foes, ridden or beside its owner, and how its wounds close.</summary>
public sealed class FightTests : IDisposable
{
    private static Blow Rear => Mounts.Default.Fights.Front!;
    private static Blow Kick => Mounts.Default.Fights.Behind!;
    private static Trample Trample => Mounts.Default.Fights.Trample!;

    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Player = new(16), Horse = new(2048), Foe = new(3000), Foe2 = new(3001), Villager = new(3100);
    private const double Step = 1 / 30.0;

    private readonly FakeWorld _world = new();
    private readonly Moments _moments = new();
    private readonly HorseBlows _blows;

    public FightTests()
    {
        _world.Characters[Player] = Owner;
        _world.Places[Player] = new(0, 0, 0);
        _world.Places[Horse] = new(0, 0, 0);
        _blows = new HorseBlows(_world, Mounts.Default, new HorseMoment(Horse, Player, Player), null!);
    }

    public void Dispose() => _moments.Dispose();

    private void Put(EntityId foe, double x, double z)
    {
        _world.Places[foe] = new(x, 0, z);
        _world.Enemies.Add(foe);
    }

    private void Ride(double seconds, double speed = 0, HorseGait gait = HorseGait.Standing, bool dodge = false, bool back = false)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Step) _blows.Tick(new RideStep(Step, new(0, 0, 0), 0, speed, gait, dodge, back));
    }

    // ------------------------------------------------------------------------------------------------------------ rider

    [Fact]
    public void DodgeRearsAndTheHoovesLandInFrontWhenTheClipSaysSo()
    {
        Put(Foe, 0, Rear.Ahead);
        Put(Foe2, 0, Kick.Ahead);
        Ride(Step, dodge: true);
        Assert.True(_blows.Striking);
        Assert.Equal(RiderAct.Rear, _blows.Act);
        Assert.Equal(["rear"], _world.Clips.Select(c => c.Name));
        Ride(Rear.HitAt - 3 * Step, dodge: true);
        Assert.Empty(_world.Strikes);
        Ride(3 * Step, dodge: true);
        var strike = Assert.Single(_world.Strikes);
        Assert.Equal((Foe, Balance.Damage(Rear, 12, 1), Player, HitReaction.Heavy, Rear.PushBack), strike);
        Assert.Equal(["Rear hits"], _moments.Names);

        Ride(Rear.Lasts);
        Assert.False(_blows.Striking);
        Assert.Equal(RiderAct.None, _blows.Act);
        Assert.True(_world.Clips[0].Clip.Disposed);
        Assert.Single(_world.Strikes);
    }

    [Fact]
    public void BackAndDodgeKicksWhatIsBehind()
    {
        Put(Foe, 0, Rear.Ahead);
        Put(Foe2, 0, Kick.Ahead);
        Ride(0.3, dodge: true, back: true);
        Assert.Equal(RiderAct.Kick, _blows.Act);
        Ride(Kick.Lasts, dodge: true, back: true);
        Assert.Equal(RiderAct.None, _blows.Act);
        Assert.Equal(["kick"], _world.Clips.Select(c => c.Name));
        Assert.Equal(Foe2, Assert.Single(_world.Strikes).Target);
        Assert.Equal((HorseBlow.Kick, Foe2, 0f), Assert.Single(_moments.Blows));
    }

    [Fact]
    public void OnePressIsOneBlowAndEachBlowRests()
    {
        Ride(20, dodge: true);
        Assert.Single(_world.Clips);
        Ride(Step);
        Ride(Rear.Lasts + Step, dodge: true);
        Assert.Equal(2, _world.Clips.Count);
        // It still rests from the rear, but it can kick.
        Ride(Step);
        Ride(Step, dodge: true);
        Assert.Equal(2, _world.Clips.Count);
        Ride(Step);
        Ride(Step, dodge: true, back: true);
        Assert.Equal(["rear", "rear", "kick"], _world.Clips.Select(c => c.Name));
    }

    [Theory]
    [InlineData(11, nameof(HorseGait.Gallop))]
    [InlineData(0, nameof(HorseGait.Airborne))]
    [InlineData(0, nameof(HorseGait.Swimming))]
    public void NoRearAtAGallopInTheAirOrSwimming(double speed, string gait)
    {
        Ride(1, speed, Enum.Parse<HorseGait>(gait), dodge: true);
        Assert.Empty(_world.Clips);
    }

    [Fact]
    public void WithoutTheClipThereIsNoBlow()
    {
        _world.ClipsWork = false;
        Put(Foe, 0, 2);
        Ride(3, dodge: true);
        Assert.Empty(_world.Strikes);
    }

    [Fact]
    public void ABlowLandsWithItsClipAndNotWithoutIt()
    {
        Put(Foe, 0, 2);
        _world.ClipsStart = ClipState.Waiting;
        Ride(Step, dodge: true);
        Ride(0.2);
        _world.Clips[0].Clip.State = ClipState.Runs;
        Ride(Rear.HitAt - Step);
        Assert.Empty(_world.Strikes);
        Ride(3 * Step);
        Assert.Single(_world.Strikes);
        Ride(10);

        // A clip that never starts costs nothing: the next press may try again.
        Ride(Step, dodge: true);
        Ride(1);
        Assert.False(_blows.Striking);
        Ride(Step, dodge: true);
        Assert.Equal(3, _world.Clips.Count);

        // Knocked out of it half way.
        _world.Clips[2].Clip.State = ClipState.Runs;
        Ride(1);
        _world.Clips[2].Clip.State = ClipState.Over;
        Ride(3);
        Assert.Single(_world.Strikes);
        Assert.All(_world.Clips, c => Assert.True(c.Clip.Disposed));
    }

    [Fact]
    public void ABlowThatHasNotLandedWhenTheRideEndsNeverDoes()
    {
        Put(Foe, 0, 2);
        Ride(1, dodge: true);
        _blows.Stop();
        Assert.True(_world.Clips[0].Clip.Disposed);
        Ride(2);
        Assert.Empty(_world.Strikes);
    }

    [Fact]
    public void AGallopTramplesEachFoeOnceInAWhileAndOnlyFoes()
    {
        Put(Foe, 0, 1.5);
        Put(Foe2, 0.5, 2);
        _world.Places[Villager] = new(0, 0, 1);
        Ride(Trample.Again - 2 * Step, 11, HorseGait.Gallop);
        Assert.Equal([Foe, Foe2], _world.Strikes.Select(s => s.Target).OrderBy(e => e.Value));
        Ride(4 * Step, 11, HorseGait.Gallop);
        Assert.Equal(4, _world.Strikes.Count);
        Assert.DoesNotContain(_world.Strikes, s => s.Target == Villager || s.Target == Player || s.Target == Horse);
        Assert.All(_moments.Blows, b => Assert.Equal((HorseBlow.Trample, 11f), (b.Blow, b.Speed)));
    }

    [Fact]
    public void AGallopFindsWhomItMeetsWithoutLookingThroughTheWorldEachStep()
    {
        // Ten seconds at 12 m/s, past one foe after eight.
        Put(Foe, 0, 96);
        double z = 0, met = 0;
        for (var t = 0.0; t < 10; t += Step, z += 12 * Step)
        {
            _blows.Tick(new RideStep(Step, new(0, 0, z), 0, 12, HorseGait.Gallop, Dodge: false, Back: false));
            if (met == 0 && _world.Strikes.Count > 0) met = z;
        }
        Assert.Single(_world.Strikes);
        Assert.Equal(96 - Trample.Ahead - Trample.Radius, met, 12 * Step + 0.01);
        Assert.InRange(_world.Searched, 1, 21);
    }

    [Fact]
    public void AFoeThatDiedOrChangedSidesUnderwayIsNotTrampled()
    {
        Put(Foe, 0, 6);
        Ride(Step, 11, HorseGait.Gallop);
        _world.Enemies.Remove(Foe);
        _world.Places[Foe] = new(0, 0, 1.5);
        Ride(0.4, 11, HorseGait.Gallop);
        Assert.Empty(_world.Strikes);
    }

    [Theory]
    [InlineData(nameof(HorseGait.Walk), 1.6)]
    [InlineData(nameof(HorseGait.Trot), 5)]
    public void AWalkOrTrotHurtsNobody(string gait, double speed)
    {
        Put(Foe, 0, 1.5);
        Ride(3, speed, Enum.Parse<HorseGait>(gait));
        Assert.Empty(_world.Strikes);
    }

    [Fact]
    public void FasterAndHigherHitsHarderAndZeroTurnsItOff()
    {
        Assert.True(Balance.TrampleDamage(Mounts.Default, 12, 15, 1) > Balance.TrampleDamage(Mounts.Default, 6.5, 15, 1));
        Assert.True(Balance.TrampleDamage(Mounts.Default, 12, 25, 1) > Balance.TrampleDamage(Mounts.Default, 12, 15, 1));
        Assert.True(Balance.TramplePush(12) > Balance.TramplePush(6.5));
        Assert.True(Balance.Damage(Rear, 15, 1) > Balance.Damage(Kick, 15, 1));
        Assert.Equal(2 * Balance.Damage(Kick, 20, 1), Balance.Damage(Kick, 20, 2), 1.0);
        Assert.Equal(0, Balance.Damage(Kick, 20, 0));
        _world.Rules.DamageFactor = 0;
        Put(Foe, 0, 1.5);
        Ride(3, 11, HorseGait.Gallop);
        Assert.Empty(_world.Strikes);
    }

    /// <summary>docs/BALANCE.md: a player's hit with a weapon of their level, from the game's own numbers.</summary>
    private static double PlayersHit(int level) => 1.728 * (int)(1.5 * level + 10) * Math.Pow(1 + level / 100.0, 4);

    [Fact]
    public void AStrikeIsTheSameSmallShareOfAPlayersHitAtEveryLevel()
    {
        for (var level = 1; level <= 60; level++) Assert.InRange(Balance.Strike(level) / PlayersHit(level), 0.36, 0.43);
        // Both blows and the trample as often as they come: a fifth of a player who hits once a second.
        foreach (var level in (int[])[10, 15, 20, 25])
        {
            var each = Balance.Damage(Rear, level, 1) / Rear.Cooldown + Balance.Damage(Kick, level, 1) / Kick.Cooldown;
            Assert.InRange(each / PlayersHit(level), 0.1, 0.25);
        }
    }

    // ------------------------------------------------------------------------------------------------- beside its owner

    [Fact]
    public void ItsOwnBlowsGrowWithItsLevelAndFollowTheSetting()
    {
        _world.Level = 0;   // its body is not there yet
        var guard = Guard();
        Assert.Empty(_world.BlowFactors);
        _world.Level = 24;
        _world.RefuseBlows = true;
        guard.Tick(1);
        _world.RefuseBlows = false;
        guard.Tick(1);
        guard.Tick(1);
        var (horse, factor) = Assert.Single(_world.BlowFactors);
        Assert.Equal(Horse, horse);
        Assert.Equal(Balance.Strike(24) / Balance.Strike(Balance.BlockLevel), factor, 0.001);
        _world.Rules.DamageFactor = 0;
        guard.Tick(1);
        Assert.Equal(0, _world.BlowFactors[^1].Factor);
    }

    private HorseGuard Guard()
    {
        _world.SetHealth(Horse, 100);
        var guard = new HorseGuard(_world, _world, null!);
        guard.Add(new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay"));
        guard.Tick(1);
        return guard;
    }

    [Fact]
    public void ItGoesAtWhatHurtsItsOwnerAndAtWhatItsOwnerHits()
    {
        var guard = Guard();
        Assert.Equal([Horse, Player], Assert.Single(_world.Listening).OrderByDescending(e => e.Value));
        Put(Foe, 5, 0);
        Put(Foe2, 6, 0);
        guard.Seen(Player, Foe, 10, false);
        Assert.Equal([(Horse, Foe)], _world.Sent);
        // It stays with the first one until that is dead.
        guard.Seen(Foe2, Player, 10, false);
        Assert.Single(_world.Sent);
        _world.Enemies.Remove(Foe);
        guard.Tick(1);
        Assert.Equal((Horse, EntityId.None), _world.Sent[^1]);
        guard.Seen(Foe2, Player, 10, false);
        Assert.Equal((Horse, Foe2), _world.Sent[^1]);
    }

    [Fact]
    public void AloneItKicksOnlyWhatStandsBehindItAndOnlyInAFight()
    {
        var guard = Guard();
        Put(Foe, 0, 2);
        Put(Foe2, 0, -2.4);
        Fight(2);
        Assert.Empty(_world.Clips);

        guard.Seen(Player, Foe, 10, false);
        Fight(2);
        Assert.Equal(["kick"], _world.Clips.Select(c => c.Name));
        Assert.Equal((Foe2, Balance.Damage(Kick, 12, 1), Horse, Kick.Reaction, Kick.PushBack), Assert.Single(_world.Strikes));
        Fight(Kick.Cooldown);
        Assert.Equal(2, _world.Clips.Count);
        _world.Places[Foe2] = new(0, 0, 2.4);
        var searched = _world.Searched;
        Fight(6);
        Assert.Equal(2, _world.Clips.Count);
        Assert.InRange(_world.Searched - searched, 1, 25);

        // Somebody gets on in the middle of one: from then on it is theirs.
        _world.Places[Foe2] = new(0, 0, -2.4);
        Fight(0.3);
        Assert.Equal(3, _world.Clips.Count);
        _world.Riders[Horse] = Player;
        Fight(Step);
        Assert.True(_world.Clips[2].Clip.Disposed);
        Fight(1);
        Assert.Equal(3, _world.Clips.Count);
        Assert.True(_world.Clips[2].Clip.Disposed);

        void Fight(double seconds)
        {
            for (var t = 0.0; t < seconds - 1e-9; t += Step) guard.Tick(Step);
        }
    }

    [Fact]
    public void ItLeavesVillagersHealingFarFoesAndRiddenHorsesAlone()
    {
        var guard = Guard();
        _world.Places[Villager] = new(3, 0, 0);
        Put(Foe, Balance.GuardRange + 5, 0);
        guard.Seen(Villager, Player, 10, false);
        guard.Seen(Player, Villager, 10, true);
        guard.Seen(Foe, Player, 10, false);
        Put(Foe, 5, 0);
        _world.Riders[Horse] = Player;
        guard.Seen(Player, Foe, 10, false);
        _world.Riders.Clear();
        _world.Rules.HorseDefendsOwner = false;
        guard.Seen(Player, Foe, 10, false);
        Assert.Empty(_world.Sent);
    }

    [Theory]
    [InlineData("far")]
    [InlineData("strayed")]
    [InlineData("ridden")]
    [InlineData("setting")]
    public void ItComesBackWhenTheFightIsOver(string why)
    {
        var guard = Guard();
        Put(Foe, 5, 0);
        guard.Seen(Player, Foe, 10, false);
        if (why == "far") _world.Places[Foe] = new(Balance.GuardRange + 1, 0, 0);
        if (why == "strayed") _world.Places[Horse] = new(Balance.StrayRange + 1, 0, 0);
        if (why == "ridden") _world.Riders[Horse] = Player;
        if (why == "setting") _world.Rules.HorseDefendsOwner = false;
        guard.Tick(1);
        Assert.Equal((Horse, EntityId.None), _world.Sent[^1]);
        guard.Tick(1);
        Assert.Equal(2, _world.Sent.Count);
    }

    [Fact]
    public void WoundsCloseInPeaceAndNotInAFight()
    {
        var guard = Guard();
        _world.SetHealth(Horse, 50);
        guard.Tick(1);
        for (var t = 0; t < Balance.PeaceAfter - 1; t++) guard.Tick(1);
        Assert.Equal(50, _world.Healths[Horse].Current);
        // 10 % of 100 in a minute.
        for (var t = 0; t < 61; t++) guard.Tick(1);
        Assert.InRange(_world.Healths[Horse].Current, 59, 61);

        _world.SetHealth(Horse, 40);
        for (var t = 0; t < Balance.PeaceAfter - 1; t++) guard.Tick(1);
        Assert.Equal(40, _world.Healths[Horse].Current);
        for (var t = 0; t < 60 * 10; t++) guard.Tick(1);
        Assert.Equal(100, _world.Healths[Horse].Current);
    }

    [Theory]
    [InlineData(1, 40, 40)]
    [InlineData(2, 40, 20)]
    [InlineData(0.5, 40, 80)]
    [InlineData(5, 1, 1)]
    public void AServerMakesTheHorseTougherOrSofter(double factor, int hit, int takes)
    {
        var guard = Guard();
        _world.Rules.HealthFactor = factor;
        Assert.Equal(takes, guard.Seen(Horse, Foe, hit, false));
        Assert.Equal(hit, guard.Seen(Player, Foe, hit, false));
    }

    [Fact]
    public void ItHearsOnlyItsOwnPeopleAndNobodyWhenItIsHome()
    {
        var guard = Guard();
        var body = new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay");
        _world.RefuseHurtEvents = true;
        guard.Add(body with { Horse = new EntityId(2049) });
        guard.Tick(1);
        // Refused: what it has stays, and the next look asks again.
        Assert.Equal(2, Assert.Single(_world.Listening).Count);
        Assert.Single(_world.Warnings);
        _world.RefuseHurtEvents = false;
        guard.Tick(1);
        Assert.Equal(3, Assert.Single(_world.Listening).Count);
        guard.Reset();
        Assert.Empty(_world.Listening);
        Assert.Equal(0, guard.Count);
    }
}

/// <summary>A horse's own strength and health in a fight.</summary>
public sealed class GiftedFightTests
{
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Player = new(16), Horse = new(2048), Foe = new(3000);
    private const double Step = 1 / 30.0;
    private readonly FakeWorld _world = new();

    public GiftedFightTests()
    {
        _world.Characters[Player] = Owner;
        _world.Places[Player] = _world.Places[Horse] = new(0, 0, 0);
    }

    [Fact]
    public void AStrongHorseHitsHarderUnderItsRider()
    {
        _world.Places[Foe] = new(0, 0, Mounts.Default.Fights.Trample!.Ahead);
        _world.Enemies.Add(Foe);
        foreach (var strength in (double[])[1, 1.4, 0.75])
        {
            _world.Strikes.Clear();
            new HorseBlows(_world, Mounts.Default, new HorseMoment(Horse, Player, Player), null!, strength).Tick(new RideStep(Step, new(0, 0, 0), 0, 12, HorseGait.Gallop, false, false));
            Assert.Equal(Balance.TrampleDamage(Mounts.Default, 12, 12, strength), Assert.Single(_world.Strikes).Amount);
        }
        Assert.Equal((int)Math.Round(Balance.Strike(12) * Mounts.Default.Fights.Trample!.Fast * 1.4), Balance.TrampleDamage(Mounts.Default, 12, 12, 1.4));
    }

    [Fact]
    public void AHealthyHorseLosesLessToTheSameHit()
    {
        _world.Rules.HealthFactor = 2;
        var guard = new HorseGuard(_world, _world, null!);
        guard.Add(new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay", HorseGifts.Average with { Health = 1 }));
        Assert.Equal((int)Math.Round(100 / 2.8), guard.Seen(Horse, Foe, 100, healing: false));
    }

    [Fact]
    public void AloneItHitsByItsStrengthToo()
    {
        var guard = new HorseGuard(_world, _world, null!);
        guard.Add(new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay", HorseGifts.Average with { Strength = 1 }));
        guard.Tick(1);
        Assert.Equal((Horse, 1.4), (_world.BlowFactors[^1].Horse, Math.Round(_world.BlowFactors[^1].Factor, 6)));
    }
}
