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
        Assert.Equal(FlightStamina.Normal, rules.FlightStamina);
        Assert.Equal((WildDragonsAmount.Rare, DragonsHuntPlayers.Yes), (rules.Dragons.Amount, rules.Dragons.Hunt));
        Assert.True(new PlayerSettings().ShowRidingTips);
        Assert.True(new PlayerSettings().ShowHorseOnScreen);
        Assert.Equal(FlightFeel.Full, new PlayerSettings().FlightFeel);
    }

    [Fact]
    public void TheRulesReadTheFileAsItIsNow()
    {
        var current = new HorseSettings();
        var rules = new HorseRules(() => current);
        current = new HorseSettings();
        current.Health.RestTime = 0;
        current.Riding.FriendsMayRide = true;
        Assert.Equal(0, rules.RestMinutes);
        Assert.True(rules.FriendsMayRide);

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
        Assert.Equal(34, seen);
        Assert.All(typeof(PlayerSettings).GetProperties(), mine =>
        {
            Assert.NotNull(mine.GetCustomAttribute<PersonalAttribute>());
            Assert.False(string.IsNullOrWhiteSpace(mine.GetCustomAttribute<CommentAttribute>()?.Text));
        });
    }
}
