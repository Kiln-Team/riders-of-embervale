// SPDX-License-Identifier: MIT
// The server's rules: core's names and defaults (out/core/SETTINGS.md), read live from the file's object, each with a sentence and,
// for a number, a range that holds its default.
using System.Reflection;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class KitSettingsTests
{
    [Fact]
    public void TheRulesStartAtTheAgreedDefaults()
    {
        var rules = new HorseRules();
        Assert.True(rules.HorsesMustBeTamed);
        Assert.Equal(8, rules.HorsesPerPlayer);
        Assert.Equal(0.6, rules.WildHerds);
        Assert.Equal(1, rules.WildHard);
        Assert.True(rules.WildCanBeHurt);
        Assert.False(rules.FriendsMayRide);
        Assert.True(rules.HorseDefendsOwner);
        Assert.True(rules.HorseTakesRidersHits);
        Assert.True(rules.HorsesTire);
        Assert.Equal(25, rules.GallopSeconds);
        Assert.Equal(12, rules.RecoverSeconds);
        Assert.Equal(1, rules.DamageFactor);
        Assert.Equal(1, rules.HealthFactor);
        Assert.Equal(10, rules.HealPerMinutePercent);
        Assert.Equal(4, rules.ReviveSeconds);
        Assert.Equal(40, rules.ReviveHealthPercent);
        Assert.Equal(5, rules.RestMinutes);
        Assert.Equal(30, rules.RestHealthPercent);
        Assert.Equal(3, rules.CallCooldownSeconds);
        Assert.Equal(100, rules.SoundVolume);
        Assert.Equal(EffectsAmount.Full, rules.EffectsAmount);
        Assert.False(rules.PlainFlight);
        Assert.Equal(BarrelRoll.Both, rules.BarrelRoll);
        Assert.False(rules.CrashHarm);
        Assert.True(rules.AutoPathing);
        Assert.Equal(100, rules.SlowedBySnowAndMud);
        Assert.Equal(FlightStamina.Normal, rules.FlightStamina);
        Assert.Equal((WildDragonsAmount.Rare, DragonsHuntPlayers.Yes), (rules.Dragons.Amount, rules.Dragons.Hunt));
        Assert.True(rules.MountsNeedCare);
        Assert.True(rules.MountsNeedFood);
        Assert.True(rules.MountsNeedWater);
        Assert.True(rules.MountsNeedRest);
        Assert.Equal(100, rules.CareRatePercent);
        Assert.Equal(30, rules.CareMaxDropPercent);
        Assert.Equal(5, rules.CareWellCaredBonusPercent);
        Assert.Equal(3, rules.CareFoodHours);
        Assert.Equal(2, rules.CareWaterHours);
        Assert.Equal(2.5, rules.CareRestHours);
        Assert.Equal(10, rules.CareRestAtHomeMinutes);
        Assert.Equal(40, rules.CareNoPlaceFloorPercent);
        Assert.Equal(16, rules.CareTroughReachMeters);
        Assert.False(rules.MountsCanRunAway);
        Assert.Equal(15, rules.CareRunAwayMinutes);
        Assert.True(rules.MountsGoHomeByThemselves);
        Assert.Equal(150, rules.CareLeaveHomeMeters);
        Assert.True(rules.MountsLiveAtTheirPlace);
        Assert.Equal(12, rules.MountsAtHomeCap);
        Assert.False(rules.MountsWearArmorAtHome);
        Assert.True(rules.MountsMayWanderAtHome);
        Assert.Equal(15, rules.HomeWanderMeters);
        Assert.True(new PlayerSettings().ShowRidingTips);
        Assert.True(new PlayerSettings().ShowHorseOnScreen);
        Assert.True(new PlayerSettings().ShowWhatMyMountNeeds);
        Assert.Equal(FlightFeel.Full, new PlayerSettings().FlightFeel);
        Assert.Equal(RideFeel.Full, new PlayerSettings().RideFeel);
    }

    [Fact]
    public void TheRulesReadTheFileAsItIsNow()
    {
        var current = new HorseSettings();
        var rules = new HorseRules(() => current);
        current = new HorseSettings();
        current.Health.RestTime = 0;
        current.Riding.FriendsMayRide = true;
        current.Riding.AutoPathing = false;
        current.Riding.SlowedBySnowAndMud = 200;
        Assert.Equal(0, rules.RestMinutes);
        Assert.True(rules.FriendsMayRide);
        Assert.False(rules.AutoPathing);
        Assert.Equal(200, rules.SlowedBySnowAndMud);

        rules.DamageFactor = 2.5;
        Assert.Equal(2.5, current.Fighting.HorseDamage);

        current.Sound.HorseCallsAndHornVolume = 40;
        Assert.Equal(40, rules.SoundVolume);

        current.Taming.WildHerds = WildHerdsAmount.None;
        current.Taming.StayingOn = WildDifficulty.Hard;
        Assert.Equal((0, 1.3), (rules.WildHerds, rules.WildHard));

        current.Dragons.WildDragons = WildDragonsAmount.Off;
        current.Dragons.DragonsHuntPlayers = DragonsHuntPlayers.WhenAttacked;
        Assert.Equal(new DragonRules { Amount = WildDragonsAmount.Off, Hunt = DragonsHuntPlayers.WhenAttacked }, rules.Dragons);
        Assert.Same(rules.Dragons, rules.Dragons);
        // The next one that comes has as much health as the page says by then.
        Assert.Equal(1, rules.Dragons.Sturdy);
        current.Dragons.DragonHealth = WildDifficulty.Hard;
        Assert.Equal(1.5, rules.Dragons.Sturdy);
        current.Dragons.DragonHealth = WildDifficulty.Easy;
        Assert.Equal(2 / 3d, rules.Dragons.Sturdy);

        current.Effects.HorseEffects = EffectsAmount.Off;
        Assert.Equal(EffectsAmount.Off, rules.EffectsAmount);

        current.Care.MountsNeedCare = false;
        current.Care.HowFarStatsCanFall = 50;
        current.Care.MountsCanRunAway = true;
        current.Care.HowFarYouCanLeaveIt = 250;
        Assert.False(rules.MountsNeedCare);
        Assert.Equal(50, rules.CareMaxDropPercent);
        Assert.True(rules.MountsCanRunAway);
        Assert.Equal(250, rules.CareLeaveHomeMeters);
        Assert.False(rules.Care.Enabled);
        Assert.Equal(0.5, rules.Care.MaxDrop, 1e-9);
        Assert.True(rules.Care.CanRunAway);
    }

    /// <summary>One table for all armours. A file from before a tier was added, or one that somebody shortened, has the usual numbers for the rest.</summary>
    [Fact]
    public void WhatArmourLetsThroughIsOneTable()
    {
        var settings = new HorseSettings();
        var rules = new HorseRules(settings);
        double[] agreed = [1.25, 1.18, 1.12, 1.06, 1, 0.92, 0.85, 0.78, 0.72];
        Assert.Equal(agreed, Enumerable.Range(0, 9).Select(rules.HitsThroughArmor));
        Assert.Equal(1, rules.HitsThroughArmor(9));
        Assert.Equal(8, HorseArmors.All.Max(a => a.Tier));

        settings.Health.HitsThroughHorseArmor = [2, 0];
        Assert.Equal([2, .. agreed[1..]], Enumerable.Range(0, 9).Select(rules.HitsThroughArmor));
        // The table from before there were legendary armours.
        settings.Health.HitsThroughHorseArmor = [1, 1, 1, 1, 1, 1, 1, 1];
        Assert.Equal((1, 0.72), (rules.HitsThroughArmor(7), rules.HitsThroughArmor(8)));
        settings.Health.HitsThroughHorseArmor = [2, 0];
        Assert.Equal(0.5, HorseArmors.Toughness(null, "bay", rules));
        settings.Health.HitsThroughHorseArmor = null!;
        Assert.Equal(1.25, rules.HitsThroughArmor(0));
        // A change on one server is not the usual number of the next one.
        new HorseSettings().Health.HitsThroughHorseArmor[0] = 9;
        Assert.Equal(1.25, new HorseRules().HitsThroughArmor(0));
    }

    [Fact]
    public void EverySettingHasASentenceAndEveryNumberARangeAroundItsDefault()
    {
        var settings = new HorseSettings();
        var seen = 0;
        foreach (var section in typeof(HorseSettings).GetProperties())
        {
            var values = section.GetValue(settings)!;
            foreach (var property in section.PropertyType.GetProperties())
            {
                var name = $"{section.Name}.{property.Name}";
                seen++;
                Assert.False(string.IsNullOrWhiteSpace(property.GetCustomAttribute<CommentAttribute>()?.Text), name);
                Assert.True(property.GetCustomAttribute<SyncedAttribute>() is not null, $"{name} is not synced");
                if (property.PropertyType != typeof(double) && property.PropertyType != typeof(int)) continue;
                var range = property.GetCustomAttribute<RangeAttribute>();
                Assert.True(range is not null, $"{name} has no range");
                Assert.InRange(Convert.ToDouble(property.GetValue(values)), range!.Min, range.Max);
            }
        }
        Assert.Equal(83, seen);
        Assert.All(typeof(PlayerSettings).GetProperties(), mine =>
        {
            Assert.NotNull(mine.GetCustomAttribute<PersonalAttribute>());
            Assert.False(string.IsNullOrWhiteSpace(mine.GetCustomAttribute<CommentAttribute>()?.Text));
        });
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void TheBuiltModHasSettingsTextForEveryCareChoice(string language)
    {
        var file = Path.Combine(AppContext.BaseDirectory, "WarHorse.mod", "locales", language + ".json");
        Assert.True(File.Exists(file), file);
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
        var config = doc.RootElement.GetProperty("config");
        var riding = config.GetProperty("riding");
        Assert.False(string.IsNullOrWhiteSpace(riding.GetProperty("name").GetString()));
        HasText(riding.GetProperty("autoPathing"));
        HasText(riding.GetProperty("slowedBySnowAndMud"));
        var mountain = config.GetProperty("mountain");
        foreach (var property in typeof(MountainSettings).GetProperties())
            HasText(mountain.GetProperty(System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(property.Name)));
        var care = config.GetProperty("care");
        Assert.False(string.IsNullOrWhiteSpace(care.GetProperty("name").GetString()));
        foreach (var property in typeof(CareSettings).GetProperties())
            HasText(care.GetProperty(System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(property.Name)));
        HasText(config.GetProperty("showWhatMyMountNeeds"));
        var ride = config.GetProperty("rideFeel");
        HasText(ride);
        foreach (var option in Enum.GetNames<RideFeel>())
            Assert.False(string.IsNullOrWhiteSpace(ride.GetProperty("options").GetProperty(option).GetString()));

        static void HasText(System.Text.Json.JsonElement entry)
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty("name").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty("description").GetString()));
        }
    }

    [Fact]
    public void ServerChangesToTheCareThresholdsApplyToTheNextStepAndHud()
    {
        var current = new HorseSettings();
        var rules = new HorseRules(() => current);
        var needs = new CareNeeds(0.59, 0.22, 1);
        Assert.Equal(1, needs.Factors(rules.Care).Health);
        current.Care = System.Text.Json.JsonSerializer.Deserialize<CareSettings>(
            """{"StatsFallBelow":60,"WellCaredAbove":90,"UrgentBelow":25,"GallopRestMultiplier":3,"UnshelteredRestLimit":65,"StayRestLimit":55,"MountsCanRunAway":true,"FinalWarningMinutes":2}""")!;
        Assert.True(needs.Factors(rules.Care).Health < 1);
        Assert.False(new CareNeeds(0.85).Factors(rules.Care).WellCaredFor);
        var flags = HorseHudMessage.PackNeeds(needs.Snapshot, rules.Care);
        Assert.NotEqual(0, flags & HorseHudMessage.WarnFood);
        Assert.NotEqual(0, flags & HorseHudMessage.PulseWater);
        needs.Step(60, new(CareActivity.Out, Straining: true), rules.Care);
        Assert.Equal(1 - 180 / rules.Care.RestLastsSeconds, needs.Rest, 8);
        var tired = new CareNeeds(rest: 0);
        tired.Step(1800, new(CareActivity.Staying, StayingRested: true), rules.Care);
        Assert.Equal(0.55, tired.Rest, 8);
        tired.Step(600, new(CareActivity.AtPlace), rules.Care);
        Assert.Equal(0.65, tired.Rest, 8);
        var hungry = new CareNeeds(food: 0, zeroSeconds: 779);
        Assert.Equal(CareRunawayAlert.FiveMinutesLeft, hungry.Step(1, new(CareActivity.Out), rules.Care).Alert);
    }
}
