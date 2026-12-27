// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>A heavy head on its way: gently off, gently there, not past it, and the same on a server that makes fewer steps.</summary>
public sealed class OwnNeckTests
{
    [Theory]
    [InlineData(13)]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void ItSwingsAndDoesNotJerk(int steps)
    {
        var neck = new OwnNeck(5);
        List<double> way = [0];
        for (var i = 0; i < 3 * steps; i++) way.Add(neck.Step(1.0 / steps, 1));
        double At(double t) => way[(int)Math.Round(t * steps)];
        Assert.All(way.Zip(way.Skip(1)), p => Assert.InRange(p.Second - p.First, 0, 1.45 / steps));
        Assert.True(At(0.1) < 0.03 && At(0.6) is > 0.45 and < 0.65 && At(1.6) > 0.96 && way[^1] is > 0.999 and <= 1.0001, string.Join(" ", way.Select(w => $"{w:0.00}")));
    }

    [Fact]
    public void FromWhereSomethingElseHasPutItItSetsOffAnew()
    {
        var neck = new OwnNeck(5);
        for (var i = 0; i < 12; i++) neck.Step(1 / 30.0, 1);
        neck.Is(-0.5);
        Assert.InRange(neck.Step(1 / 30.0, 0), -0.5, -0.495);
    }
}
