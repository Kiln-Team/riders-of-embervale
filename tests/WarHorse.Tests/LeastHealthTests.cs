// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>An animal that somebody tames is beaten, and killed by nobody (src/Wild/LeastHealth.cs).</summary>
public sealed class LeastHealthTests
{
    private static readonly EntityId It = new(40), Other = new(41);
    private readonly LeastHealth _least = new();

    [Theory]
    [InlineData(100, 1000, 100), InlineData(100, 150, 50), InlineData(5000, 1000, 900), InlineData(100, 100, 0), InlineData(100, 40, 0), InlineData(0, 1000, 0), InlineData(100, -1, 0)]
    public void ATenthOfItsHealthIsLeft(int amount, int before, int takes) => Assert.Equal(takes, _least.Takes(It, 7, amount, before, 1000, 0.1));

    [Fact]
    public void SeveralBlowsOfOneMomentDontKillItEither()
    {
        // Each of them tells the health from before the first.
        Assert.Equal(200, _least.Takes(It, 7, 200, 400, 1000, 0.1));
        Assert.Equal(100, _least.Takes(It, 7, 200, 400, 1000, 0.1));
        Assert.Equal(0, _least.Takes(It, 8, 200, 400, 1000, 0.1));
        Assert.Equal(200, _least.Takes(Other, 8, 200, 400, 1000, 0.1));
        // Later its health says it all.
        Assert.Equal(200, _least.Takes(It, 20, 200, 400, 1000, 0.1));
    }
}
