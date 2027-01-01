// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public class StablePropsTests
{
    [Fact]
    public void TheLookRoundABaseIsForEveryPieceAndTheFilling()
    {
        Assert.Equal(StableBlocks.All.Count + 1, StableBlocks.Templates.Count);
        Assert.Equal(StableBlocks.Templates.Count, StableBlocks.Templates.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(StableBlocks.Templates, t => Assert.True(StableBlocks.ByTemplate(t) is not null || StableBlocks.IsFeedTroughFillTemplate(t)));
        Assert.Contains(StableBlocks.FeedTroughFillTemplate, StableBlocks.Templates);
    }

    [Fact]
    public void TheBallHoldsTheWholeBoxAndTheBoxKeepsOutWhatOnlyTheBallHolds()
    {
        WorldPosition min = new(100, 20, -50), max = new(136, 56, -14);
        var (middle, reach) = StableProps.Round(min, max);
        foreach (var x in new[] { min.X, max.X })
            foreach (var y in new[] { min.Y, max.Y })
                foreach (var z in new[] { min.Z, max.Z })
                {
                    WorldPosition corner = new(x, y, z);
                    Assert.True(corner.DistanceTo(middle) <= reach);
                    Assert.True(StableProps.Holds(min, max, corner));
                }
        WorldPosition beside = new(max.X + 1, middle.Y, middle.Z);
        Assert.True(beside.DistanceTo(middle) <= reach);
        Assert.False(StableProps.Holds(min, max, beside));
        Assert.False(StableProps.Holds(min, max, middle with { Y = min.Y - 0.1 }));
        Assert.False(StableProps.Holds(min, max, middle with { Z = max.Z + 0.1 }));
    }

    [Fact]
    public void AFillingNeedsOnlyToBeSavedAndATroughToBePlaced()
    {
        Assert.Equal(PropFlags.Saved, StableProps.Needs(LiveFeedTroughFills.FillFilter));
        Assert.Equal(PropFlags.Placed, StableProps.Needs(PropFilter.Placed));
    }
}
