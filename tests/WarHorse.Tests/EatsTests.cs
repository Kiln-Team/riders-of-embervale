// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a mount eats is what the game says it eats, for each one there is.</summary>
public sealed class EatsTests
{
    private static string Of(Mount mount, string language = "en") => Texts.Get(language, mount.Words[Eats.KeyOf(mount, false)]);

    [Fact]
    public void EachSaysItsOwnFood()
    {
        using var both = TwoMounts.Load();
        foreach (var mount in Mounts.All)
        {
            var said = Of(mount);
            Assert.True(CareTicker.FoodListOf(mount, false).Count > 0, mount.Key);
            Assert.Equal(mount.Key switch
            {
                "horse" or "pegasus" => "It eats grain, vegetables, fruit and sugar.",
                "turtle" => "It eats water plants, such as algae or raw taro.",
                _ => "It eats raw meat.",
            }, said);
            Assert.All(new[] { "de", "fr" }, language => Assert.NotEqual(said, Of(mount, language)));
        }
        Assert.Equal(Eats.Meat, Eats.KeyOf(null, true));
    }

    [Fact]
    public void TheFoxEatsEveryRawMeat()
    {
        var fox = CareTicker.FoodListOf(Mounts.All.Single(m => m.Key == "fox"), false);
        Assert.Equal(CareTicker.FoodListOf(Mounts.All.Single(m => m.Key == "leopard"), false), fox);
    }

    [Theory]
    [InlineData("turtle", "Moss is getting hungry. It eats water plants, such as algae or raw taro. Feed it by hand, or put some in a Feed Trough at its stable.")]
    [InlineData("scorpion", "Moss is getting hungry. It eats raw meat. Feed it by hand, or put some in a Feed Trough at its stable.")]
    [InlineData("horse", "Moss is getting hungry. It eats grain, vegetables, fruit and sugar. Feed it by hand, or put some in a Feed Trough at its stable.")]
    public void TheHungerMessageSaysIt(string animal, string expected)
    {
        var mount = Mounts.All.Single(m => m.Key == animal);
        Assert.Equal(expected, StableReply.Done("care/tip-food", "Moss", new TextKey(Eats.KeyOf(mount, false))).On(mount).For(EntityId.None));
    }
}
