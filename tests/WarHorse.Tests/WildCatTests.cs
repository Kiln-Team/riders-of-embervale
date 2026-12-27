// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the leopard's file says of her life in the wild (src/Wild/Hunter/HunterLife.cs, src/Wild/RunLife.cs).</summary>
public sealed class WildCatTests
{
    [Fact]
    public void HerFileSaysHowSheHuntsAndHowSheRunsWithSomebody()
    {
        using var _ = WildCat.Lives();
        Assert.Empty(Mounts.Faults);
        var life = WildCat.Life;
        Assert.Equal((1, 1), life.Herd);
        Assert.Equal((3, 3, 2), (life.Hunts!.Misses, life.Hunts.Strikes, life.Hunts.Blows));
        Assert.Equal((1.7, true, 4.0), (life.Hunts.Gathers.Seconds, life.Hunts.Lies.Loops, life.Hunts.Lies.Seconds));
        Assert.Equal(("step_off", 0.55, "startle", "rub"), (life.Hunts.StepsOff!.Name, life.Hunts.StepsOffAt, life.Hunts.Startles!.Name, life.Thanks!.Name));
        Assert.True(life.Bucks);
        // Her throws are made for 12 m/s on a round of 14 m to its middle, and begin and end in her gallop's first picture.
        Assert.Equal((88, 12, 0.6, 0.8), (life.Runs!.Round, life.Runs.Speed, life.Runs.Stride, life.Runs.ThrowsLeft.Seconds));
        // The horse is what it was: it lives in a herd and bucks on its place.
        Assert.Equal((null, null), (Mounts.Default.Wild!.Hunts, Mounts.Default.Wild.Runs));
    }

    /// <summary>A wild animal wears no saddle: its creature of the wild has a model of its own. The coat names it, or all of the animal's coats have it by one pattern.</summary>
    [Fact]
    public void NoWildOneWearsTack()
    {
        var wild = Mounts.All.Where(mount => mount.Wild is not null).ToArray();
        Assert.Contains(Mounts.Default, wild);
        foreach (var mount in wild)
        {
            using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "mounts", mount.Key + ".json")));
            var pattern = file.RootElement.TryGetProperty("blocks", out var blocks) && blocks.TryGetProperty("models", out var models) ? models.GetProperty("wild").GetString() : null;
            Assert.All(mount.Coats, coat => Assert.True(coat.Bare is { } bare ? bare.EndsWith("_bare", StringComparison.Ordinal) : pattern?.StartsWith("models/wild_", StringComparison.Ordinal) == true, $"{mount.Key} {coat.Key}: {coat.Bare ?? pattern ?? "nothing"}"));
        }
    }

    /// <summary>She never kills anybody, and never leaps farther than she can.</summary>
    [Theory]
    [InlineData("leap", "leaves", 0.0, "leaves"), InlineData("leap", "decides", 0.7, "decides"), InlineData("creeps", "farthest", 14.0, "farthest")]
    public void AFaultInItIsSaid(string part, string name, double value, string why)
    {
        using var _ = WildCat.Lives(herds => herds["hunts"]![part]![name] = value);
        Assert.Contains(why, Assert.Single(Mounts.Faults));
    }

    [Fact]
    public void OneThatHuntsIsAlone()
    {
        using var _ = WildCat.Lives(herds => herds["size"] = new JsonArray(2, 3));
        Assert.Contains("alone", Assert.Single(Mounts.Faults));
    }
}
