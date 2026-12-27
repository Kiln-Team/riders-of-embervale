// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How deep a lake is: a look of Kiln's ends after some metres, and a lake doesn't.</summary>
public sealed class WatersTests
{
    /// <summary>As Kiln answers: with the depth, or with how far it looked where the water goes on above that.</summary>
    internal static WaterReading Look(WorldPosition at, double surface, double rise = Queries.MaxWaterRise)
    {
        var deep = surface - at.Y;
        return new(true, null, at, deep > 0, deep > 0 && deep <= rise, Math.Clamp(deep, 0, rise));
    }

    [Theory]
    [InlineData(-3, 0, 1)]
    [InlineData(1.5, 1.5, 1)]
    [InlineData(4, 4, 1)]
    [InlineData(12, 12, 1)]
    [InlineData(16, 16, 1)]
    [InlineData(50, 50, 4)]
    [InlineData(400, 96, 6)]
    public void AsDeepAsItIsHoweverDeep(double deep, double says, int looks)
    {
        var asked = 0;
        Assert.Equal(says, Waters.Over(new(3, 100, 5), at =>
        {
            asked++;
            return Look(at, 100 + deep);
        }), 6);
        Assert.Equal(looks, asked);
    }

    [Fact]
    public void WhatNobodyCanTellIsNoWater() => Assert.Equal(0, Waters.Over(new(3, 100, 5), at => new(false, "WorldNotReady", at, false, false, 0)));

    /// <summary>The look with which it went wrong: four metres, which is what one gets who doesn't say how far.</summary>
    [Fact]
    public void AShortLookGoesOnTooUntilItIsThere() => Assert.Equal(12, Waters.Over(new(3, 100, 5), at => Look(at, 112, 4)), 6);
}
