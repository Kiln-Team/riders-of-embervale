// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The light of the chains as her rage burns them away.</summary>
public class ChainLooksTests
{
    [Fact]
    public void ColdIronGivesNoLightAndNothingStrangeComesOutOfStrangeNumbers()
    {
        foreach (var cold in new[] { 0, -1, float.NaN, float.NegativeInfinity }) Assert.Equal(Color.Black, ChainLooks.Heat(cold));
        Assert.Equal(ChainLooks.Heat(1), ChainLooks.Heat(5));
        Assert.Equal(255, ChainLooks.Heat(1).R);
    }

    [Fact]
    public void ItGrowsWithoutAStepFromRedOverOrangeToNearlyWhite()
    {
        var was = Color.Black;
        for (var i = 1; i <= 200; i++)
        {
            var now = ChainLooks.Heat(i / 200f);
            Assert.True(now.R >= was.R && now.G >= was.G && now.B >= was.B, $"darker at {i / 200f}");
            Assert.True(now.R >= now.G && now.G >= now.B, $"not the colour of hot iron at {i / 200f}");
            Assert.True(now.R - was.R <= 12, $"a step at {i / 200f}");
            was = now;
        }
        var (red, orange, white) = (ChainLooks.Heat(0.3f), ChainLooks.Heat(0.75f), ChainLooks.Heat(1));
        Assert.True(red.G < red.R * 0.25f && orange.G > orange.R * 0.3f && orange.G < orange.R * 0.6f && white.G > white.R * 0.6f);
    }
}
