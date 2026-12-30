// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The breath by itself: what each effort takes and gives.</summary>
public sealed class HorseWindTests
{
    private static Reins Reins => Mounts.Default.Reins;

    private const double Dt = 1 / 60.0;
    private static readonly WindRules Rules = WindRules.Of(new HorseRules());

    private readonly HorseWind _wind = new(Mounts.Default.Gaits);

    private double Until(WindEffort effort, Func<HorseWind, bool> done, WindRules? rules = null)
    {
        for (var t = 0.0; t < 600; t += Dt)
        {
            if (done(_wind)) return t;
            _wind.Step(Dt, effort, rules ?? Rules);
        }
        return double.PositiveInfinity;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CareCountsCurrentGallopAndPoweredFlightEvenWithUnlimitedStamina(bool limited)
    {
        var rules = Rules with { Limits = limited };
        _wind.Carry(2, Reins.Gallop, rules);
        Assert.True(_wind.Straining);
        _wind.Carry(0.25, 0, rules);
        Assert.False(_wind.Straining);
        _wind.Fly(1, new(1, 0, true), rules);
        Assert.True(_wind.Straining);
        _wind.Fly(0.25, new(0, 0.25, false), rules);
        Assert.False(_wind.Straining);
    }

    private void Empty() => Until(WindEffort.Strains, w => w.Share <= 0);

    [Fact]
    public void AGallopLastsTwentyFiveSeconds()
    {
        Assert.Equal(1, _wind.Share);
        Assert.False(_wind.Spent);
        Assert.InRange(Until(WindEffort.Strains, w => w.Spent), 24.9, 25.1);
        Assert.Equal(0, _wind.Share);
    }

    [Theory]
    [InlineData(WindEffort.Rests, 12)]
    [InlineData(WindEffort.Trots, 17.1)]
    [InlineData(WindEffort.Canters, 25)]
    public void TheEasierItGoesTheSoonerItIsBack(object effort, double seconds)
    {
        Empty();
        Assert.Equal(HorseWind.WaitsFor + seconds, Until((WindEffort)effort, w => w.Share >= 1), 0.1);
    }

    [Fact]
    public void ItWaitsAMomentBeforeItComesBack()
    {
        for (var i = 0; i < 600; i++) _wind.Step(Dt, WindEffort.Strains, Rules);
        var left = _wind.Share;
        for (var i = 0; i < 57; i++) _wind.Step(Dt, WindEffort.Rests, Rules);
        Assert.Equal(left, _wind.Share);
        for (var i = 0; i < 30; i++) _wind.Step(Dt, WindEffort.Rests, Rules);
        Assert.True(_wind.Share > left);
    }

    [Fact]
    public void OnceEmptyItIsSpentUntilThreeTenthsAreBack()
    {
        Until(WindEffort.Strains, w => w.Share < 0.05);
        Assert.False(_wind.Spent);
        Until(WindEffort.Rests, w => w.Share > 0.1);
        Assert.False(_wind.Spent);  // it never ran empty

        Empty();
        Assert.True(_wind.Spent);
        Until(WindEffort.Canters, w => w.Share >= 0.29);
        Assert.True(_wind.Spent);
        Until(WindEffort.Canters, w => w.Share >= HorseWind.BackAt);
        Assert.False(_wind.Spent);
        // Off again with what it has.
        Assert.InRange(Until(WindEffort.Strains, w => w.Spent), 7.3, 7.7);
    }

    [Fact]
    public void TheServerSaysHowLong()
    {
        var rules = new HorseRules { GallopSeconds = 60, RecoverSeconds = 30 };
        Assert.InRange(Until(WindEffort.Strains, w => w.Spent, WindRules.Of(rules)), 59.9, 60.1);
        Assert.InRange(Until(WindEffort.Rests, w => w.Share >= 1, WindRules.Of(rules)), 30.9, 31.1);
    }

    [Fact]
    public void WhereHorsesDoNotTireNothingIsEverMissing()
    {
        var rules = WindRules.Of(new HorseRules { HorsesTire = false });
        Assert.Equal(double.PositiveInfinity, Until(WindEffort.Strains, w => w.Share < 1 || w.Spent || w.Laboured || w.Winded, rules));

        // Switched on in the middle of a ride it begins rested, and switched off it has its breath at once.
        Assert.InRange(Until(WindEffort.Strains, w => w.Spent), 24.9, 25.1);
        _wind.Step(Dt, WindEffort.Canters, rules);
        Assert.False(_wind.Spent);
        Assert.Equal(1, _wind.Share);
    }

    /// <summary>What it is heard and seen by is then no breath at all, so that it blows after a gallop of four seconds as it always did.</summary>
    [Fact]
    public void WhereHorsesDoNotTireItBlowsByTheLengthOfItsGallop()
    {
        var rules = new HorseRules();
        var winds = new HorseWinds(() => rules);
        var body = new HorseBody(new EntityId(7), default, default, Liveries.Default);
        winds.Add(body);
        Assert.Same(winds.Of(body.Horse), winds.Heard(body.Horse));
        rules.HorsesTire = false;
        Assert.Null(winds.Heard(body.Horse));
        Assert.NotNull(winds.Of(body.Horse));
        Assert.Null(winds.Heard(new EntityId(8)));
    }

    [Fact]
    public void ABrokenClockCostsNothing()
    {
        _wind.Step(double.NaN, WindEffort.Strains, Rules);
        _wind.Step(-1, WindEffort.Strains, Rules);
        _wind.Step(1, WindEffort.Strains, new WindRules(true, 0, 0));
        _wind.Step(5, WindEffort.Rests, new WindRules(true, 0, 0));
        Assert.Equal(1, _wind.Share);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2.4, false)]
    [InlineData(4.6, false)]
    [InlineData(7.5, false)]
    [InlineData(-1.6, false)]
    [InlineData(12, true)]
    public void OnlyTheGallopCosts(double pace, bool costs)
    {
        for (var i = 0; i < 600; i++) _wind.Carry(Dt, pace, Rules);
        Assert.Equal(costs, _wind.Share < 1);
    }

    [Fact]
    public void AHorseWithoutARiderRests()
    {
        var winds = new HorseWinds(() => new HorseRules());
        var body = new HorseBody(new EntityId(7), default, default, Liveries.Default);
        winds.Add(body);
        var wind = winds.Of(body.Horse)!;
        for (var i = 0; i < 600; i++)
        {
            wind.Carry(Dt, Reins.Gallop, Rules);
            winds.Tick(Dt);
        }
        Assert.Equal(0.6, wind.Share, 0.01);
        for (var i = 0; i < 600; i++) winds.Tick(Dt);
        Assert.Equal(1, wind.Share);
        winds.Remove(body);
        Assert.Null(winds.Of(body.Horse));
    }

    /// <summary>It was too far away to walk and its owner calls another one instead: that one hasn't run.</summary>
    [Fact]
    public void AnotherHorseOfTheSameOwnerDoesNotGetTheBreathOfTheOneOnItsWay()
    {
        var winds = new HorseWinds(() => new HorseRules());
        HorseBody tired = new(new EntityId(7), default, default, "bay", null, Guid.NewGuid()), other = new(new EntityId(8), default, default, "black", null, Guid.NewGuid());
        winds.Add(tired);
        for (var i = 0; i < 600; i++) winds.Of(tired.Horse)!.Carry(Dt, Reins.Gallop, Rules);
        winds.Remove(tired, comes: true);
        winds.Add(other);
        Assert.Equal(1, winds.Of(other.Horse)!.Share);
        winds.Add(tired with { Horse = new EntityId(9) });
        Assert.Equal(0.6, winds.Of(new EntityId(9))!.Share, 0.01);
    }
}

/// <summary>The breath under a rider: a whole ride on a horse whose body does what it is told.</summary>
[Collection(nameof(HorseEvents))]
public sealed class WindedRideTests : IDisposable
{
    private static Reins Reins => Mounts.Default.Reins;

    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Horse = new(2048);

    private readonly FakeWorld _world = new() { SeatBody = Horse, CanDrive = true };
    private readonly SaddleCoordinator _saddle;
    private readonly HorseWinds _winds;
    private readonly List<double> _speeds = [];
    private ulong _step;

    public WindedRideTests()
    {
        _world.Characters[Rider] = Owner;
        _world.Places[Horse] = new(0, 0, 0);
        _world.SetHealth(Horse, 500, 500);
        var body = new HorseBody(Horse, Owner, default, Liveries.Default);
        _winds = new HorseWinds(() => _world.Rules);
        _winds.Add(body);
        _saddle = new SaddleCoordinator(_world, new SaddleCombatEngine(_world), null!) { WindOf = _winds.Of };
        _saddle.Offer(body);
        GetOn();
    }

    public void Dispose() => HorseEvents.Reset();

    private HorseWind Wind => _winds.Of(Horse)!;

    private void GetOn()
    {
        _world.Press(Rider, Horse);
        _world.SeatAll();
        Go(0.1);
    }

    private void Go(double seconds, float forward = 0, bool sprint = false, Func<bool>? until = null)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
        {
            _step++;
            _world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step,
                new Vector2(0, forward), Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
            var before = _world.Places[Horse];
            _world.Obey(Horse, Dt);
            var after = _world.Places[Horse];
            _speeds.Add(double.Hypot(after.X - before.X, after.Z - before.Z) / Dt);
            _saddle.Tick(new SaddleTick(_step, Dt));
            _winds.Tick(Dt);
        }
    }

    private double Now => _speeds[^1];

    /// <summary>The key stays down all the time: gallop, canter, and gallop again once it has its breath.</summary>
    [Fact]
    public void ItGallopsUntilItIsSpentAndEasesIntoTheCanter()
    {
        Go(40, 1, sprint: true, until: () => Wind.Spent);
        Assert.InRange(_speeds.Count * Dt, 25, 27);
        Assert.Equal(Reins.Gallop, Now, 0.1);

        var from = _speeds.Count;
        Go(3, 1, sprint: true);
        Assert.Equal(Reins.Canter, Now, 0.1);
        // No jolt: it slows as softly as when its rider lets go of the key, and never below the canter.
        var steps = _speeds.Skip(from).Zip(_speeds.Skip(from + 1), (a, b) => a - b).ToArray();
        Assert.All(steps, s => Assert.InRange(s / Dt, -0.5, Reins.Settle + 0.5));
        Assert.All(_speeds.Skip(from), v => Assert.True(v > Reins.Canter - 0.1));

        Go(20, 1, sprint: true, until: () => !Wind.Spent);
        Assert.Equal(HorseWind.BackAt, Wind.Share, 0.01);
        // 3 s went by above; a second of waiting and 7.5 s of canter for the three tenths.
        Assert.InRange((_speeds.Count - from) * Dt, 8, 11);
        Go(2.5, 1, sprint: true);
        Assert.Equal(Reins.Gallop, Now, 0.2);
    }

    [Fact]
    public void ACanterForeverNeverTires()
    {
        Go(60, 1);
        Assert.Equal(1, Wind.Share);
        Assert.Equal(Reins.Canter, Now, 0.1);
    }

    [Fact]
    public void AServerWhereHorsesDoNotTireLetsThemGallop()
    {
        _world.Rules.HorsesTire = false;
        Go(60, 1, sprint: true);
        Assert.Equal(Reins.Gallop, Now, 0.1);
        Assert.False(Wind.Spent);

        // Its owner changes their mind while somebody rides, twice.
        _world.Rules.HorsesTire = true;
        Go(40, 1, sprint: true, until: () => Wind.Spent);
        Go(3, 1, sprint: true);
        Assert.Equal(Reins.Canter, Now, 0.1);
        _world.Rules.HorsesTire = false;
        Go(2.5, 1, sprint: true);
        Assert.Equal(Reins.Gallop, Now, 0.2);
    }

    /// <summary>No refill by hopping off: what it got back is what standing gives it.</summary>
    [Fact]
    public void GettingOffAndOnGivesNothingBack()
    {
        Go(40, 1, sprint: true, until: () => Wind.Spent);
        Go(4, until: () => Now < 0.1);
        _saddle.Dismount(Rider);
        Go(3, until: () => _saddle.RideCount == 0);
        Assert.Equal(0, _saddle.RideCount);
        var left = Wind.Share;
        Assert.InRange(left, 0, 0.6);
        GetOn();
        Assert.Equal(1, _saddle.RideCount);
        Assert.InRange(Wind.Share, left, left + 0.05);
    }

    /// <summary>Where Kiln's own seat steers, the horse can't be slowed: then it doesn't tire either.</summary>
    [Fact]
    public void AHorseThatIsNotSteeredHereDoesNotTire()
    {
        _world.CanDrive = false;
        Go(40, 1, sprint: true);
        Assert.Equal(1, Wind.Share);
    }
}
