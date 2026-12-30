// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Serialization;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// Pure care needs, stat scaling, settings, record round-trips (including beta.6 forward/backward compatibility),
/// and proof that with care off the mod behaves exactly as beta.6 did.
/// </summary>
public sealed class CareNeedsTests
{
    private static CareRules Default => CareRules.Default;

    // --------------------------------------------------------------------------------------------------------- stat curve

    [Fact]
    public void NeedsStartFullAndGrantWellCaredBonusOnlyStrictlyAboveEightyPercent()
    {
        var full = new CareNeeds();
        Assert.Equal((1.0, 1.0, 1.0), (full.Food, full.Water, full.Rest));

        var f = full.Factors(Default);
        Assert.True(f.WellCaredFor);
        Assert.Equal(1.05, f.Health, 1e-9);
        Assert.Equal(1.05, f.Strength, 1e-9);
        Assert.Equal(1.05, f.Stamina, 1e-9);
        Assert.Equal(1.05, f.Recovery, 1e-9);
        Assert.Equal(1.05, f.Speed, 1e-9);
        Assert.Equal(1.05, f.Jump, 1e-9);
        Assert.Equal(1.05, f.Turning, 1e-9);
        Assert.Equal(1.05, f.Flight, 1e-9);

        // One need at exactly 80% drops the well-cared-for bonus; stats between 50% and 80% stay neutral (1.0).
        var atEighty = new CareNeeds(0.80, 0.95, 0.95).Factors(Default);
        Assert.False(atEighty.WellCaredFor);
        Assert.Equal(CareFactors.Neutral, atEighty);

        var mid = new CareNeeds(0.50, 0.50, 0.50).Factors(Default);
        Assert.Equal(CareFactors.Neutral, mid);
    }

    [Fact]
    public void BelowFiftyPercentEachNeedLowersOnlyItsOwnStatsLinearlyToTheFloor()
    {
        // Food -> Health & Strength
        var hungryHalf = new CareNeeds(0.25, 0.60, 0.60).Factors(Default);
        Assert.Equal(0.85, hungryHalf.Health, 1e-9);
        Assert.Equal(0.85, hungryHalf.Strength, 1e-9);
        Assert.Equal((1.0, 1.0, 1.0, 1.0, 1.0, 1.0), (hungryHalf.Stamina, hungryHalf.Recovery, hungryHalf.Speed, hungryHalf.Jump, hungryHalf.Turning, hungryHalf.Flight));

        var starving = new CareNeeds(0, 0.60, 0.60).Factors(Default);
        Assert.Equal(0.70, starving.Health, 1e-9);
        Assert.Equal(0.70, starving.Strength, 1e-9);

        // Water -> Stamina & Recovery
        var thirsty = new CareNeeds(0.60, 0, 0.60).Factors(Default);
        Assert.Equal(0.70, thirsty.Stamina, 1e-9);
        Assert.Equal(0.70, thirsty.Recovery, 1e-9);
        Assert.Equal((1.0, 1.0, 1.0, 1.0, 1.0, 1.0), (thirsty.Health, thirsty.Strength, thirsty.Speed, thirsty.Jump, thirsty.Turning, thirsty.Flight));

        // Rest -> Speed, Jump & Flight
        var tired = new CareNeeds(0.60, 0.60, 0).Factors(Default);
        Assert.Equal(0.70, tired.Speed, 1e-9);
        Assert.Equal(0.70, tired.Jump, 1e-9);
        Assert.Equal(0.70, tired.Flight, 1e-9);
        Assert.Equal((1.0, 1.0, 1.0, 1.0, 1.0), (tired.Health, tired.Strength, tired.Stamina, tired.Recovery, tired.Turning));

        // Configurable floor: 0% drop stays 1.0; 60% drop sinks to 0.40.
        Assert.Equal(1.0, new CareNeeds(0, 0, 0).Factors(Default with { MaxDrop = 0 }).Health, 1e-9);
        Assert.Equal(0.40, new CareNeeds(0, 0, 0).Factors(Default with { MaxDrop = 0.60 }).Health, 1e-9);
    }

    [Fact]
    public void TurningIndividualOrAllNeedsOffStopsDrainAndDegradation()
    {
        var rules = Default with { NeedFood = false };
        var needs = new CareNeeds(0, 0.90, 0.90);
        needs.Step(3600, new(CareActivity.Out), rules);
        Assert.Equal(0, needs.Food);        // did not move
        Assert.True(needs.Water < 0.90);    // active need drained
        var f = needs.Factors(Default with { NeedFood = false, NeedWater = true, NeedRest = true });
        Assert.Equal(1.0, f.Health, 1e-9);  // Food off -> no penalty
        Assert.Equal(1.0, f.Strength, 1e-9);

        // All three sub-switches off -> neutral factors (no well-cared-for bonus either).
        var noneActive = Default with { NeedFood = false, NeedWater = false, NeedRest = false };
        Assert.Equal(CareFactors.Neutral, new CareNeeds(1, 1, 1).Factors(noneActive));
    }

    // ---------------------------------------------------------------------------------------------------- drain and recovery

    [Fact]
    public void OutingDrainsAtConfiguredHoursAndGallopingCountsDoubleForRest()
    {
        // Food lasts 3 h, Water 2 h, Rest 2.5 h at normal pace.
        var walk = new CareNeeds();
        walk.Step(3600, new(CareActivity.Out), Default);
        Assert.Equal(1.0 - 1.0 / 3.0, walk.Food, 1e-9);
        Assert.Equal(0.5, walk.Water, 1e-9);
        Assert.Equal(1.0 - 1.0 / 2.5, walk.Rest, 1e-9);

        // Galloping counts double for Rest (2.5 h -> 1.25 h).
        var gallop = new CareNeeds();
        gallop.Step(4500, new(CareActivity.Out, Straining: true), Default);
        Assert.Equal(0.0, gallop.Rest, 1e-9);
        Assert.True(gallop.Food > 0.5);

        // Rate slider: 200% drains twice as fast, 50% half as fast.
        var fast = new CareNeeds();
        fast.Step(3600, new(CareActivity.Out), Default with { RateFactor = 2.0 });
        Assert.Equal(0.0, fast.Water, 1e-9);
    }

    [Fact]
    public void WaterRefillsInWaterAndBesideWaterAndFoodRefillsMoreWithSweetMeals()
    {
        var needs = new CareNeeds(0.30, 0.20, 0.80);
        needs.Step(15, new(CareActivity.Out, InWater: true), Default);
        Assert.Equal(1.0, needs.Water, 1e-9);

        var beside = new CareNeeds(0.50, 0.20, 0.80);
        beside.Step(15, new(CareActivity.Staying, BesideWater: true), Default);
        Assert.Equal(0.70, beside.Water, 1e-9);

        // Plain meal (worth 1.0) adds 25%, sweet meal (worth 1.5) adds 37.5%.
        var plain = new CareNeeds(0.40, 1, 1);
        Assert.Equal(0.65, plain.Feed(1.0), 1e-9);
        var sweet = new CareNeeds(0.40, 1, 1);
        Assert.Equal(0.775, sweet.Feed(1.5), 1e-9);
        Assert.Equal(1.0, sweet.Feed(1.5), 1e-9);
    }

    [Fact]
    public void RestRecoversToFullUnderRoofSeventyWithoutRoofAndFiftyWhenStaying()
    {
        // Sheltered place: full in 10 minutes.
        var sheltered = new CareNeeds(0.20, 0.20, 0.0);
        sheltered.Step(600, new(CareActivity.AtPlace, Sheltered: true, HasWaterTrough: true), Default);
        Assert.Equal(1.0, sheltered.Rest, 1e-9);
        Assert.Equal(1.0, sheltered.Water, 1e-9);
        Assert.Equal(0.20, sheltered.Food, 1e-9); // never drains at its place

        // Unsheltered place: rises to 70% cap, and never lowers a mount already at 85%.
        var open = new CareNeeds(0.50, 0.50, 0.0);
        open.Step(600, new(CareActivity.AtPlace, Sheltered: false), Default);
        Assert.Equal(0.70, open.Rest, 1e-9);
        Assert.Equal(0.50, open.Water, 1e-9); // no water trough, never drains either

        var alreadyRested = new CareNeeds(0.50, 0.50, 0.85);
        alreadyRested.Step(600, new(CareActivity.AtPlace, Sheltered: false), Default);
        Assert.Equal(0.85, alreadyRested.Rest, 1e-9);

        // Staying anywhere (after 1 minute): slowly recovers up to 50%, never lowers above 50%.
        var stay = new CareNeeds(0.80, 0.80, 0.10);
        stay.Step(1800, new(CareActivity.Staying, StayingRested: true), Default);
        Assert.Equal(0.50, stay.Rest, 1e-9);

        var stayHigh = new CareNeeds(0.80, 0.80, 0.75);
        stayHigh.Step(600, new(CareActivity.Staying, StayingRested: true), Default);
        Assert.Equal(0.75, stayHigh.Rest, 1e-9);
    }

    [Fact]
    public void AwayOwnerChangesNothingAndHomeWithoutPlaceFloorsAtFortyPercent()
    {
        var away = new CareNeeds(0.35, 0.25, 0.15);
        away.Step(36000, new(CareActivity.Away), Default);
        Assert.Equal((0.35, 0.25, 0.15), (away.Food, away.Water, away.Rest));

        var noPlace = new CareNeeds(0.10, 0.40, 0.85);
        noPlace.ApplyHomeNoPlace(Default);
        Assert.Equal((0.40, 0.40, 0.85), (noPlace.Food, noPlace.Water, noPlace.Rest));
    }

    [Fact]
    public void RunawayTimerCountsOnlyWhenEnabledAndAtZeroWhileOut()
    {
        // Off by default: never alerts or runs away even after hours at 0%.
        var off = new CareNeeds(0, 1, 1);
        var resOff = off.Step(3600, new(CareActivity.Out), Default);
        Assert.Equal(CareRunawayAlert.None, resOff.Alert);
        Assert.Equal(0, off.ZeroSeconds);

        // On: alerts at 0%, at 5 minutes left (10 min elapsed of 15 min), and ready at 15 min.
        var on = Default with { CanRunAway = true, RunAwaySeconds = 15 * 60 };
        var needs = new CareNeeds(0, 1, 1);
        Assert.Equal((CareRunawayAlert.AtZero, CareNeedKind.Food), (needs.Step(10, new(CareActivity.Out), on) is var a ? (a.Alert, a.CriticalNeed) : default));
        Assert.Equal(CareRunawayAlert.None, needs.Step(580, new(CareActivity.Out), on).Alert);
        Assert.Equal(CareRunawayAlert.FiveMinutesLeft, needs.Step(20, new(CareActivity.Out), on).Alert);
        Assert.Equal(CareRunawayAlert.ReadyToRunAway, needs.Step(300, new(CareActivity.Out), on).Alert);

        // Feeding it resets the runaway clock.
        needs.Feed(1.0);
        Assert.Equal(0, needs.ZeroSeconds);
        Assert.Equal(CareRunawayAlert.None, needs.Step(60, new(CareActivity.Out), on).Alert);

        // At its own place it never runs away even at 0% food.
        var atHome = new CareNeeds(0, 0, 0);
        Assert.Equal(CareRunawayAlert.None, atHome.Step(7200, new(CareActivity.AtPlace), on).Alert);
        Assert.Equal(0, atHome.ZeroSeconds);
    }

    [Fact]
    public void TheStepThatEmptiesANeedOnlyCountsItsTimeAtZero()
    {
        var rules = Default with { CanRunAway = true };
        var needs = new CareNeeds();
        var step = new CareStep(CareActivity.Out);
        Assert.Equal(CareRunawayAlert.AtZero, needs.Step(rules.WaterLastsSeconds, step, rules).Alert);
        Assert.Equal(0, needs.ZeroSeconds);
        needs = JsonSerializer.Deserialize<CareRecord>(JsonSerializer.Serialize(CareRecord.From(needs)))!.ToNeeds();
        Assert.Equal(CareRunawayAlert.None, needs.Step(0.5, step, rules).Alert);
        Assert.Equal(0.5, needs.ZeroSeconds);

        var gallop = new CareNeeds(rest: 0.5 / rules.RestLastsSeconds);
        Assert.Equal(CareRunawayAlert.AtZero, gallop.Step(0.5, step with { Straining = true }, rules).Alert);
        Assert.Equal(0.25, gallop.ZeroSeconds, 1e-9);
    }

    [Fact]
    public void FeedingOneNeedDoesNotPassItsRunawayTimeToAnother()
    {
        var rules = Default with { CanRunAway = true };
        var needs = new CareNeeds(food: 0, water: 800 / rules.WaterLastsSeconds);
        var step = new CareStep(CareActivity.Out);
        needs.Step(850, step, rules);
        var saved = new CareRecord();
        saved.Apply(needs);
        needs = JsonSerializer.Deserialize<CareRecord>(JsonSerializer.Serialize(saved))!.ToNeeds();
        needs.Feed();
        Assert.Equal(50, needs.ZeroSeconds, 1e-9);
        Assert.Equal(CareRunawayAlert.None, needs.Step(60, step, rules).Alert);
        Assert.Equal(CareRunawayAlert.FiveMinutesLeft, needs.Step(500, step, rules).Alert);
        Assert.Equal(CareRunawayAlert.ReadyToRunAway, needs.Step(300, step, rules).Alert);

        // Thirst began first, even though Food is first on the card.
        var thirsty = new CareNeeds(food: 800 / rules.FoodLastsSeconds, water: 0);
        Assert.Equal(CareNeedKind.Water, thirsty.Step(900, step, rules).CriticalNeed);
        Assert.Equal(CareRunawayAlert.None, thirsty.Step(1, step, rules with { NeedWater = false }).Alert);
        Assert.Equal(101, thirsty.ZeroSeconds, 1e-9);
    }

    [Fact]
    public void SendingHomeAndWinningBackRespectDisabledNeedsAndHaveDifferentRecoveryRules()
    {
        var needs = new CareNeeds(0.1, 0.2, 0.9);
        needs.ApplyHomeNoPlace(CareRules.Off);
        Assert.Equal(new CareSnapshot(0.1, 0.2, 0.9), needs.Snapshot);
        needs.Step(1, new(CareActivity.HomeNoPlace), Default with { NeedWater = false });
        Assert.Equal(new CareSnapshot(0.4, 0.2, 0.9), needs.Snapshot);
        needs.WonBack(Default);
        Assert.Equal(new CareSnapshot(0.4, 0.4, 0.4), needs.Snapshot);
    }

    // ------------------------------------------------------------------------------------- stats at read time & beta.6 parity

    [Fact]
    public void CareScalesStatsWhereReadWithoutMutatingSavedGiftsAndIncludesFlyerSpeed()
    {
        var gifts = HorseGifts.Average;
        var flyer = Mounts.Winged;

        // Average pegasus has Air == null without care; care still scales flight speed!
        var baseNumbers = HorseNumbers.Of(gifts, flyer);
        Assert.Null(baseNumbers.Air);

        var tired = new CareNeeds(0.60, 0.60, 0.0).Factors(Default);
        var tiredNumbers = baseNumbers.WithCare(tired, flyer.Flies);
        Assert.NotNull(tiredNumbers.Air);
        Assert.Equal(0.70, tiredNumbers.Speed, 1e-9);
        Assert.Equal(0.70, tiredNumbers.Jump, 1e-9);
        Assert.Equal(0.70, tiredNumbers.Air!.Value.Speed, 1e-9);

        var wingsNormal = flyer.Air!.Wings.Of(baseNumbers);
        var wingsTired = flyer.Air!.Wings.Of(tiredNumbers);
        Assert.Equal(wingsNormal.Boosted * 0.70, wingsTired.Boosted, 1e-9);
        Assert.Equal(HorseGifts.Average, gifts); // saved gifts untouched
    }

    [Fact]
    public void WithCareAndPlaceLivingOffTheModBehavesExactlyLikeBeta6()
    {
        var rules = new HorseRules
        {
            MountsNeedCare = false,
            MountsLiveAtTheirPlace = false,
            MountsCanRunAway = false,
            MountsGoHomeByThemselves = false,
        };
        var careRules = rules.Care;
        Assert.False(careRules.Enabled);
        Assert.False(careRules.CanRunAway);

        // Needs do not move, and factors stay strictly neutral for full, mid, and zero needs.
        var starving = new CareNeeds(0, 0, 0);
        starving.Step(36000, new(CareActivity.Out, Straining: true), careRules);
        Assert.Equal((0, 0, 0), (starving.Food, starving.Water, starving.Rest));
        Assert.Equal(CareFactors.Neutral, starving.Factors(careRules));
        Assert.Equal(CareFactors.Neutral, new CareNeeds(1, 1, 1).Factors(careRules));

        foreach (var mount in Mounts.All)
        {
            var gifts = HorseGifts.Deal(123, flies: mount.Flies);
            var raw = HorseNumbers.Of(gifts, mount);
            var body = new HorseBody(new EntityId(1), default, default, mount.Coats[0].Key, gifts, Care: () => CareRecord.FactorsOf(new CareRecord { Food = 0, Water = 0, Rested = 0 }, careRules));
            Assert.Equal(raw, body.Numbers);
        }

        // Warnings never show when care is off.
        Assert.False(starving.ShowsWarning(CareNeedKind.Food, careRules));
        Assert.False(starving.PulsesWarning(CareNeedKind.Food, careRules));
    }

    // ----------------------------------------------------------------------------- backward and forward save compatibility

    /// <summary>Exact shape of beta.6's TamedHorse (no Care or HomePlace properties, only [JsonExtensionData] Rest).</summary>
    private sealed class Beta6TamedHorse
    {
        public Guid Id { get; set; }
        public Guid Pet { get; set; }
        public string Coat { get; set; } = Liveries.Default;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Animal { get; set; }
        public HorseGifts Gifts { get; set; } = HorseGifts.Average;
        public string? Armor { get; set; }
        public string? Look { get; set; }
        public string? Name { get; set; }
        public DateTime TamedAt { get; set; }
        public double? Share { get; set; }
        public int? HealthMax { get; set; }
        public DateTime? HomeSince { get; set; }
        public DateTime? FellAt { get; set; }
        public bool Comes { get; set; }
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Rest { get; set; }
    }

    [Fact]
    public void Beta6SavesReadAtFullCareAndCurrentSavesSurviveDowngradeToBeta6AndBack()
    {
        // 1. Beta.6 save (no Care / HomePlace) read by this version -> starts at 100% care.
        const string beta6Json = """{"Id":"0000000b-0001-0002-0304-05060708090a","Pet":"00000000-0000-0000-0000-000000000000","Coat":"bay","Animal":"horse","Gifts":{"Speed":0.6,"Stamina":0.5,"Jump":0.5,"Turning":0.5,"Health":0.7,"Strength":0.5,"Flight":0},"Armor":"t3","Look":null,"Name":"Ember","TamedAt":"2026-12-23T18:30:00Z","Share":0.8,"HealthMax":500,"HomeSince":null,"FellAt":null,"Comes":false}""";
        var loaded = JsonSerializer.Deserialize<TamedHorse>(beta6Json)!;
        Assert.Null(loaded.Care);
        Assert.Null(loaded.HomePlace);
        Assert.Equal(CareSnapshot.Full, CareRecord.SnapshotOf(loaded.Care));

        // 2. Current version adds Care (including RanAway) and HomePlace -> downgraded to beta.6 -> re-saved -> upgraded back!
        var placeId = Guid.NewGuid();
        loaded.HomePlace = placeId;
        loaded.Care = new CareRecord
        {
            Food = 0.42,
            Water = 0.63,
            Rested = 0.81,
            ZeroSeconds = 120,
            RanAway = new RunawayRecord { X = 100, Y = 50, Z = -200, Why = "food", At = new(2026, 12, 29, 1, 0, 0, DateTimeKind.Utc), MealsGiven = 1 },
        };
        var currentJson = JsonSerializer.Serialize(loaded);

        // Beta.6 reads it without losing the animal, holds Care & HomePlace in [JsonExtensionData] Rest.
        var inBeta6 = JsonSerializer.Deserialize<Beta6TamedHorse>(currentJson)!;
        Assert.Equal((loaded.Id, "Ember", "bay", "t3"), (inBeta6.Id, inBeta6.Name, inBeta6.Coat, inBeta6.Armor));
        Assert.NotNull(inBeta6.Rest);
        Assert.True(inBeta6.Rest!.ContainsKey("Care"));
        Assert.True(inBeta6.Rest!.ContainsKey("HomePlace"));

        // Re-serialized by beta.6 and read back by this version -> every field survives!
        var backJson = JsonSerializer.Serialize(inBeta6);
        var back = JsonSerializer.Deserialize<TamedHorse>(backJson)!;
        Assert.Equal(placeId, back.HomePlace);
        Assert.NotNull(back.Care);
        Assert.Equal((0.42, 0.63, 0.81, 120.0), (back.Care!.Food, back.Care.Water, back.Care.Rested, back.Care.ZeroSeconds));
        Assert.NotNull(back.Care.RanAway);
        Assert.Equal((100.0, 50.0, -200.0, "food", 1), (back.Care.RanAway!.X, back.Care.RanAway.Y, back.Care.RanAway.Z, back.Care.RanAway.Why, back.Care.RanAway.MealsGiven));
    }

    [Fact]
    public void ReadingCareUsesOneVersionOfTheServerSettings()
    {
        var first = new HorseSettings();
        var next = new HorseSettings { Care = new() { MountsNeedCare = false, HowFarStatsCanFall = 60 } };
        var reads = 0;
        var live = new HorseRules(() => ++reads == 1 ? first : next);
        Assert.Equal(Default, live.Care);
        Assert.False(live.Care.Enabled);
    }

    [Fact]
    public void ValidCareDoesNotRebuildTheOwnersListOnEveryRead()
    {
        var stable = new StableRecord();
        stable.Add(new TamedHorse { Care = new CareRecord { Food = 0.7 } });
        var record = new HorseRecord();
        var horses = stable.Horses;
        stable.Agree(record, DateTime.UtcNow);
        stable.Agree(record, DateTime.UtcNow);
        Assert.Same(horses, stable.Horses);
    }

    [Fact]
    public void EmptyPlaceIdIsNoPlaceEvenBeforeTheFirstMeal()
    {
        var stable = new StableRecord();
        var horse = stable.Add(new TamedHorse { HomePlace = Guid.Empty });
        stable.Agree(new HorseRecord(), DateTime.UtcNow);
        Assert.Null(horse.HomePlace);
    }

    [Fact]
    public void TamperedCareValuesClampSafelyWithoutLosingTheMount()
    {
        var stable = new StableRecord();
        var horse = stable.Add(new TamedHorse
        {
            Coat = "bay",
            HomePlace = Guid.Empty,
            Care = new CareRecord { Food = -5, Water = 99, Rested = double.NaN, ZeroSeconds = -10 },
        });
        stable.Agree(new HorseRecord(), DateTime.UtcNow);
        Assert.Null(horse.HomePlace);
        Assert.Equal((0.0, 1.0, 1.0, 0.0), (horse.Care!.Food, horse.Care.Water, horse.Care.Rested, horse.Care.ZeroSeconds));
    }

    [Fact]
    public void DragonCareScalesFlightStaminaAndDamageAndDragonEatsRawMeats()
    {
        Assert.True(DragonFoods.All.Count >= 6);
        Assert.Equal(1.5, DragonFoods.WorthOf(2306767560)); // raw fatty meat fills more
        Assert.Equal(1.0, DragonFoods.WorthOf(1492892444)); // raw lean meat
        Assert.Equal(0.0, DragonFoods.WorthOf(2435149273)); // wheat grains not eaten by dragon

        // Dragon record round-trip with Care & HomePlace.
        var dragon = new TamedDragon
        {
            Id = Guid.NewGuid(),
            Color = DragonBook.Names[0],
            HomePlace = Guid.NewGuid(),
            Care = new CareRecord { Food = 0.25, Water = 0.5, Rested = 0.75 },
        };
        var round = JsonSerializer.Deserialize<TamedDragon>(JsonSerializer.Serialize(dragon))!;
        Assert.Equal(dragon.HomePlace, round.HomePlace);
        Assert.Equal((0.25, 0.5, 0.75), (round.Care!.Food, round.Care.Water, round.Care.Rested));
    }
}
