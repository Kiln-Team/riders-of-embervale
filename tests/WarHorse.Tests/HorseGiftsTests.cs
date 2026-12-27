// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a horse is born with, what that makes of its numbers, and that each place that rides, tires or hits asks for them.</summary>
public sealed class HorseGiftsTests
{
    private static Reins Reins => Mounts.Default.Reins;
    private static Gaits Gaits => Mounts.Default.Gaits;

    private const double Dt = 1 / 30.0;
    private static readonly HorseGifts Worst = new(0, 0, 0, 0, 0, 0), Best = new(1, 1, 1, 1, 1, 1);

    // ------------------------------------------------------------------------------------------------------- the factors

    [Fact]
    public void AverageGiftsChangeNoNumberAtAll()
    {
        Assert.Equal(new HorseNumbers(1, 1, 1, 1, 1, 1, 1), HorseNumbers.Of(HorseGifts.Average));
        // One without gifts: a horse of an older version.
        Assert.Equal(HorseNumbers.Average, HorseNumbers.Of(null));
        Assert.Equal(HorseNumbers.Average, new HorseBody(new EntityId(7), default, default, "bay").Numbers);
    }

    [Fact]
    public void EachGiftWorksOnItsOwnNumberAndMoreIsBetter()
    {
        HorseNumbers worst = HorseNumbers.Of(Worst), best = HorseNumbers.Of(Best);
        Assert.Equal((0.85, 1.15), (worst.Speed, best.Speed));
        Assert.Equal((0.70, 1.50), (worst.Stamina, best.Stamina));
        Assert.Equal((0.80, 1.30), (worst.Jump, best.Jump));
        Assert.Equal((0.85, 1.15), (worst.Turning, best.Turning));
        Assert.Equal((0.75, 1.40), (worst.Health, best.Health));
        Assert.Equal((0.75, 1.40), (worst.Strength, best.Strength));
        Assert.True(worst.Recovery < 1 && best.Recovery > 1);
        // Without wings there is nothing to be good at; with them: AirGiftsTests.
        Assert.Equal((null, null), (HorseNumbers.Of(Worst with { Flight = 0.01 }).Air, HorseNumbers.Of(Best with { Flight = 1 }).Air));

        var fast = HorseNumbers.Of(HorseGifts.Average with { Speed = 0.8 });
        Assert.Equal(1.09, fast.Speed, 1e-9);
        Assert.Equal(HorseNumbers.Average, fast with { Speed = 1 });
    }

    [Fact]
    public void ASaveThatWasTamperedWithMakesNoMonster()
    {
        var odd = HorseNumbers.Of(new HorseGifts(50, -3, double.NaN, double.PositiveInfinity, 2, -1));
        Assert.Equal(HorseNumbers.Of(new HorseGifts(1, 0, .5, 1, 1, 0)), odd);
    }

    /// <summary>The clips' own speeds are the limit: a canter that is faster than this shows a gallop and costs breath, a slower one is a trot.</summary>
    [Fact]
    public void EveryHorseCantersAtItsCanterAndGallopsAtItsGallop()
    {
        foreach (var numbers in new[] { HorseNumbers.Of(Worst), HorseNumbers.Of(Best) })
        {
            Assert.InRange(Reins.Canter * numbers.Speed, Gaits.From(HorseGait.Canter) + 0.05, Gaits.From(HorseGait.Gallop) - 0.05);
            // Also in its sharpest turn, which costs it some of its speed.
            Assert.True(Reins.Gallop * numbers.Speed * (1 - Reins.TurnCosts) > Gaits.Until(HorseGait.Gallop));
        }
    }

    // --------------------------------------------------------------------------------------------------------- the dealing

    [Fact]
    public void TheSameSeedIsTheSameHorse()
    {
        Assert.Equal(HorseGifts.Deal(42), HorseGifts.Deal(42));
        Assert.NotEqual(HorseGifts.Deal(42), HorseGifts.Deal(43));
        // Written down: a wild horse stays the same one from version to version.
        Assert.Equal([0.703307, 0.712711, 0.744864, 0.640293, 0.696802, 0.697969], HorseGifts.Each.Select(gift => Math.Round(gift(HorseGifts.Deal(1)), 6)));
    }

    [Fact]
    public void MostHorsesAreNearTheMiddleAndExceptionalOnesAreRare()
    {
        var many = Enumerable.Range(0, 20000).Select(i => HorseGifts.Deal((ulong)i)).ToArray();
        foreach (var gift in HorseGifts.Each)
        {
            var values = many.Select(gift).ToArray();
            Assert.All(values, v => Assert.InRange(v, 0, 1));
            Assert.InRange(values.Average(), 0.48, 0.52);
            Assert.InRange(values.Count(v => v is > 0.3 and < 0.7) / 20000.0, 0.60, 0.85);
            Assert.InRange(values.Count(v => v > 0.9) / 20000.0, 0.002, 0.03);
        }
        // Nobody finds wings in the grass.
        Assert.All(many, g => Assert.Equal(0, g.Flight));

        double Share(HorseRarity rarity) => many.Count(g => g.Rarity == rarity) / 20000.0;
        Assert.InRange(Share(HorseRarity.Common), 0.50, 0.65);
        Assert.InRange(Share(HorseRarity.Uncommon), 0.20, 0.32);
        Assert.InRange(Share(HorseRarity.Rare), 0.08, 0.16);
        Assert.InRange(Share(HorseRarity.Epic), 0.02, 0.06);
        Assert.InRange(Share(HorseRarity.Legendary), 0.002, 0.015);
        Assert.Equal(HorseRarity.Common, HorseGifts.Average.Rarity);
        Assert.Equal(HorseRarity.Legendary, Best.Rarity);
    }

    [Fact]
    public void ALeadIsDealtBetterThanItsHerd()
    {
        double herd = 0, leads = 0;
        for (ulong i = 0; i < 2000; i++) (herd, leads) = (herd + HorseGifts.Deal(i).Mean, leads + HorseGifts.Deal(i, better: 0.15).Mean);
        Assert.InRange((leads - herd) / 2000, 0.12, 0.16);
    }

    [Fact]
    public void GiftsAreSavedAndAnOlderSaveIsRead()
    {
        var dealt = HorseGifts.Deal(7) with { Flight = 0.4 };
        Assert.Equal(dealt, JsonSerializer.Deserialize<HorseGifts>(JsonSerializer.Serialize(dealt)));
        var old = JsonSerializer.Deserialize<HorseGifts>("""{"Speed":0.6,"Stamina":0.5,"Jump":0.5,"Turning":0.5,"Health":0.5,"Strength":0.5}""")!;
        Assert.Equal((0.6, 0), (old.Speed, old.Flight));
    }

    // --------------------------------------------------------------------------------------------------- where they count

    private static (double Pace, double Turn) Ridden(HorseGifts gifts, bool sprint, float rein, double seconds = 6, bool winded = false, double water = 0)
    {
        var horse = new Handling(Mounts.Default.Reins, HorseNumbers.Of(gifts));
        horse.Take(0, 0, 0);
        double speed = 0;
        for (ulong step = 1; step <= seconds / Dt; step++)
        {
            var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint, step, step,
                new Vector2(rein, 1), Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
            speed = horse.Step(new HandlingStep(Dt, keys, RiderStance.None, speed, horse.Heading, false, false, Winded: winded, Water: water, Swims: water >= 1.85)).Speed;
        }
        return (horse.Pace, horse.Turn);
    }

    [Fact]
    public void AFasterHorseCantersAndGallopsFaster()
    {
        Assert.Equal(12 * 1.15, Ridden(Best, true, 0).Pace, 0.05);
        Assert.Equal(12 * 0.85, Ridden(Worst, true, 0).Pace, 0.05);
        Assert.Equal(7.5 * 1.15, Ridden(Best, false, 0).Pace, 0.05);
        Assert.Equal(7.5 * 0.85, Ridden(Worst, true, 0, winded: true).Pace, 0.05);
    }

    [Fact]
    public void ABetterTurnerTurnsTighterInARun()
    {
        var average = Ridden(HorseGifts.Average, false, 1);
        Assert.Equal(1.15, Ridden(HorseGifts.Average with { Turning = 1 }, false, 1).Turn / average.Turn, 0.02);
        Assert.Equal(0.85, Ridden(HorseGifts.Average with { Turning = 0 }, false, 1).Turn / average.Turn, 0.02);
    }

    /// <summary>Swimming too, where all of them are slow. Wading to its belly each one walks.</summary>
    [Fact]
    public void InTheWaterItsSpeedAndItsTurningCountToo()
    {
        HorseGifts average = HorseGifts.Average, swift = average with { Speed = 1 }, slow = average with { Speed = 0 };
        Assert.Equal(Reins.Swim, Ridden(average, true, 0, water: 2).Pace, 0.05);
        Assert.Equal(Reins.Swim * 1.15, Ridden(swift, true, 0, water: 2).Pace, 0.05);
        Assert.Equal(Reins.Swim * 0.85, Ridden(slow, true, 0, water: 2).Pace, 0.05);
        foreach (var gifts in new[] { swift, slow }) Assert.Equal(Reins.Walk, Ridden(gifts, true, 0, water: 1.1).Pace, 0.05);

        var turns = Ridden(average, true, 1, water: 2).Turn;
        Assert.Equal(Reins.SwimTurn, turns, 0.5);
        Assert.Equal(1.15, Ridden(average with { Turning = 1 }, true, 1, water: 2).Turn / turns, 0.02);
        Assert.Equal(0.85, Ridden(average with { Turning = 0 }, true, 1, water: 2).Turn / turns, 0.02);
    }

    /// <summary>There the hooves stand so long that any other turn than the clip's slides.</summary>
    [Fact]
    public void OnTheSpotAndAtAWalkAllTurnAlike()
    {
        foreach (var speed in (double[])[0, Reins.Walk]) Assert.Equal(Reins.TurnRate(speed), Reins.TurnRate(speed, 1.15));
        Assert.Equal(82 * 1.15, Reins.TurnRate(Reins.Canter, 1.15), 1e-9);
        Assert.Equal(58 * 0.85, Reins.TurnRate(Reins.Gallop, 0.85), 1e-9);
    }

    [Fact]
    public void StaminaDecidesHowLongItGallopsAndHowSoonItRecovers()
    {
        var rules = new HorseRules { GallopSeconds = 20, RecoverSeconds = 40 };
        Assert.Equal(new WindRules(true, 20, 40), WindRules.Of(rules, HorseNumbers.Average));
        var best = WindRules.Of(rules, HorseNumbers.Of(Best));
        Assert.Equal(30, best.Lasts, 1e-9);
        Assert.Equal(40 / HorseNumbers.Of(Best).Recovery, best.Returns, 1e-9);
    }

    [Fact]
    public void EachBodyThatIsOutRestsByItsOwnStamina()
    {
        var winds = new HorseWinds(() => new HorseRules());
        HorseBody strong = new(new EntityId(1), new(1, Guid.NewGuid()), default, "bay", Best), weak = new(new EntityId(2), new(2, Guid.NewGuid()), default, "bay", Worst);
        foreach (var body in new[] { strong, weak })
        {
            winds.Add(body);
            winds.Of(body.Horse)!.Step(1000, WindEffort.Strains, WindRules.Of(new HorseRules()));
        }
        winds.Tick(1);
        for (var i = 0; i < 10; i++) winds.Tick(1);
        Assert.Equal(HorseNumbers.Of(Best).Recovery / HorseNumbers.Of(Worst).Recovery, winds.Of(strong.Horse)!.Share / winds.Of(weak.Horse)!.Share, 0.001);
    }

    [Fact]
    public void ABetterJumperGetsThatMuchHigher()
    {
        // The game's own: up at 9.6 m/s, down at 25 m/s².
        static double Height(double lift) => (Leap.Speed + lift) * (Leap.Speed + lift) / 2 / 25;
        Assert.Equal(0, Leap.Lift(1));
        Assert.Equal(1.3, Height(Leap.Lift(1.3)) / Height(0), 1e-9);
        Assert.Equal(0.8, Height(Leap.Lift(0.8)) / Height(0), 1e-9);
        // The worst one's jump is still seen as one.
        Assert.True(Leap.Speed + Leap.Lift(HorseNumbers.Of(Worst).Jump) > JumpWatch.LeapSpeed + 25 * 0.1);
    }
}
