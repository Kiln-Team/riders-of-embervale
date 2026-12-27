// SPDX-License-Identifier: MIT
using System.IO;
using System.Linq;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Fire a rider holds back: what can be read from it without a bar (<see cref="DragonCharge"/>).</summary>
public sealed class DragonChargeTests
{
    private const double Step = 1 / 60.0;

    private static double[] Every(double from, double to) => [.. Enumerable.Range(0, (int)Math.Round((to - from) / Step)).Select(i => from + i * Step)];

    [Fact]
    public void ItOnlyGrowsAndStaysWhenAllOfItIsThere()
    {
        var far = Every(0, 60).Select(held => DragonCharge.Holds(held).Far).ToArray();
        Assert.Equal(0, far[0]);
        Assert.All(far.Zip(far.Skip(1)), pair => Assert.True(pair.Second >= pair.First));
        Assert.Equal((1f, 2f, 3f), (DragonCharge.Holds(DragonCharge.Ready).Far, DragonCharge.Holds(DragonCharge.Full).Far, far[^1]));
        Assert.All(Every(0, 60), held => Assert.Equal(0, DragonCharge.Holds(held).Down));
        // However long she holds it, it doesn't go out.
        Assert.Equal(1, DragonCharge.Holds(60).Bright, 3);
    }

    /// <summary>From here on letting go does something: one has to see that at a glance, from behind her head and by day.</summary>
    [Fact]
    public void ItFlashesWhenSheCanFireAndAgainWhenAllOfItIsThere()
    {
        foreach (var at in new[] { DragonCharge.Ready, DragonCharge.Full })
        {
            var (before, flash, after) = (DragonCharge.Holds(at - Step).Bright, DragonCharge.Holds(at).Bright, DragonCharge.Holds(at + 0.7).Bright);
            Assert.True(flash > 2 * before, $"{at}: {before} to {flash}");
            Assert.True(after < 0.7 * flash && after > before, $"{at}: {before}, {flash}, {after}");
        }
        Assert.All(Every(0, DragonCharge.Ready), held => Assert.True(DragonCharge.Holds(held).Bright < 0.3));
    }

    [Theory]
    [InlineData(0.5), InlineData(1.1), InlineData(1.6), InlineData(9)]
    public void SheLetsItGoWithAFlashAndThenItIsGone(double held)
    {
        Assert.True(DragonCharge.Ended(held, 0, true) is { } first && first.Bright > DragonCharge.Holds(held + 0.7).Bright && first.Far == DragonCharge.Holds(held).Far);
        Fades(held, true, DragonCharge.Dims);
        Assert.All(Every(0, DragonCharge.Dims), since => Assert.True(DragonCharge.Ended(held, since, true)!.Value.Down > 0));
    }

    [Theory]
    [InlineData(0), InlineData(0.2), InlineData(0.5), InlineData(1.1), InlineData(1.6), InlineData(9)]
    public void BrokenOffItGoesOutWithoutAFlashAndSomeSmokeIsLeft(double held)
    {
        Assert.True(DragonCharge.Ended(held, 0, false)!.Value.Bright <= DragonCharge.Holds(held).Bright);
        Fades(held, false, DragonCharge.SmokesFor);
        Assert.All(Every(0, DragonCharge.SmokesFor), since => Assert.True(DragonCharge.Ended(held, since, false)!.Value.Down < 0));
        // Its light is gone long before the smoke, but it is never told nothing: smoke would be black then.
        Assert.All(Every(DragonCharge.Dims, DragonCharge.SmokesFor), since => Assert.InRange(DragonCharge.Ended(held, since, false)!.Value.Bright, 0.001, 0.01));
    }

    private static void Fades(double held, bool fires, double lasts)
    {
        var bright = Every(0, lasts).Select(since => DragonCharge.Ended(held, since, fires)!.Value.Bright).ToArray();
        Assert.All(bright.Zip(bright.Skip(1)), pair => Assert.True(pair.Second <= pair.First));
        Assert.Null(DragonCharge.Ended(held, lasts, fires));
        Assert.Null(DragonCharge.Ended(held, 100, fires));
    }

    /// <summary>The shader fades what the code can't: its two times are the code's, or pieces would be cut off, or stand in the air after the light went.</summary>
    [Fact]
    public void TheShaderKnowsTheSameTimes()
    {
        var shader = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "shaders", "charge.hlsl"));
        Assert.Contains(FormattableString.Invariant($"DimsFor = {DragonCharge.Dims:0.0#}f"), shader, StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"SmokesFor = {DragonCharge.SmokesFor:0.0#}f"), shader, StringComparison.Ordinal);
    }
}
