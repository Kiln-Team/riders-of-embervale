// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

public sealed class DragonFootfallsTests
{
    private static DragonClip Clip(string name) => DragonTables.Of(name) is { } row ? new(name, row.Seconds, row.Loops) : throw new InvalidOperationException(name);

    /// <summary>All that comes down in so many seconds of a clip, looked at step by step as the server does.</summary>
    private static List<Vector3> Down(string name, double seconds)
    {
        var (clip, down) = (Clip(name), new List<Vector3>());
        for (var i = 0; i < (int)Math.Round(seconds * 30); i++) down.AddRange(DragonFootfalls.Between(clip, i / 30.0, (i + 1) / 30.0));
        return down;
    }

    [Fact]
    public void AsSheWalksEachOfHerFourComesDownTwiceInTheLoopAndOverAndOver()
    {
        var two = Down("walk", 2 * Clip("walk").Seconds);
        Assert.Equal([4, 4, 4, 4], two.GroupBy(p => p).Select(g => g.Count()));
        Assert.Equal(8, two.Count(p => p.X < 0));
        // Her wings are her front feet: far ahead and wide, the others under her.
        Assert.Equal(8, two.Count(p => p.Z > 4 && Math.Abs(p.X) > 4));
    }

    [Theory]
    [InlineData("walk_in"), InlineData("walk_out"), InlineData("turn_left"), InlineData("turn_right_in"), InlineData("step_right"), InlineData("burn_walk_out")]
    public void EveryClipThatCarriesHerIsHeard(string name) => Assert.NotEmpty(Down(name, Clip(name).Seconds));

    [Theory]
    [InlineData("stand"), InlineData("land"), InlineData("swipe_left"), InlineData("tail_lash_left")]
    public void WhatABlowOrALandingSetsDownIsSaidByThemselves(string name) => Assert.Empty(Down(name, Clip(name).Seconds));

    [Fact]
    public void ATurnToTheRightIsTheLeftOneInAMirror() =>
        Assert.Equal(Down("turn_left", Clip("turn_left").Seconds).Select(p => p with { X = -p.X }).OrderBy(p => (p.X, p.Z)),
            Down("turn_right", Clip("turn_right").Seconds).OrderBy(p => (p.X, p.Z)));
}
