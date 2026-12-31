// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the two mountain mounts eat once they are somebody's: feeding takes one of it out of the bag for good.</summary>
public sealed class MountainFoodTests
{
    [Theory]
    [InlineData("salamander-ember")]
    [InlineData("salamander-ash")]
    [InlineData("gryphon-gold")]
    [InlineData("gryphon-storm")]
    public void TheyEatRawMeatLikeTheCrocodile(string coat)
    {
        using var both = TwoMounts.Load();
        var foods = CareTicker.FoodListOf(Mounts.Of(coat), false);
        Assert.Equal(CareTicker.FoodListOf(Mounts.All.Single(m => m.Key == "croc"), false), foods);
        Assert.NotEmpty(foods);
    }

    [Fact]
    public void WhatTheWaterComesInIsNeverEaten()
    {
        using var both = TwoMounts.Load();
        var pours = Mounts.Of("salamander-ember").Wild!.Cools!.Containers;
        Assert.NotEmpty(pours);
        Assert.All(Mounts.All, mount => Assert.DoesNotContain(CareTicker.FoodListOf(mount, false), food => pours.Contains(food.Item)));
    }

    [Theory]
    [InlineData("salamander-ember")]
    [InlineData("gryphon-gold")]
    public void ItSaysWhatItEatsInEveryLanguage(string coat)
    {
        using var both = TwoMounts.Load();
        var key = Mounts.Of(coat).Key + ":wild/no-food";
        foreach (var language in new[] { "en", "de", "fr" })
            Assert.NotEqual(Texts.Get(language, "any:wild/no-food"), Texts.Get(language, key));
        Assert.Equal("It eats raw meat. You have none with you.", Texts.Get("en", key));
    }
}
