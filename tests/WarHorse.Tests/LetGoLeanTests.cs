// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>She lies that much more tilted that the one step nobody steers her in brings her to where she lay.</summary>
public sealed class LetGoLeanTests
{
    /// <summary>What Kiln does in such a step (flight_attitude.cpp): the nose and the roll each so much nearer to upright, the heading stays.</summary>
    private static Quaternion Levelled(Quaternion lies, int ticks)
    {
        var (heading, nose, roll) = LetGoLean.Angles(lies);
        var by = Math.Min(ticks, LetGoLean.LevelsMost) * LetGoLean.Levels;
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)Nearer(nose)) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)Nearer(roll));

        double Nearer(double angle) => Math.Abs(angle) <= by ? 0 : angle - Math.CopySign(by, angle);
    }

    private static Quaternion Lies(double heading, double nose, double roll)
        => Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(heading * Math.PI / 180)) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(nose * Math.PI / 180)) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(roll * Math.PI / 180));

    /// <summary>Her head is six metres ahead of her feet.</summary>
    private static Vector3 Head(Quaternion lies) => Vector3.Transform(new Vector3(0, 0, 6), lies);

    [Theory]
    [InlineData(0, 0, 0, 2)]
    [InlineData(140, -9, 0, 2)]
    [InlineData(-70, 12, -5, 2)]
    [InlineData(200, -3, 14, 4)]
    [InlineData(35, 0.8, -0.4, 5)]
    [InlineData(100, -15, 6, 12)]
    [InlineData(100, -15, 6, 40)]
    public void ThatOneStepBringsHerToWhereSheLay(double heading, double nose, double roll, int ticks)
    {
        var lay = Lies(heading, nose, roll);
        var then = Levelled(LetGoLean.Over(lay, ticks / 60.0), ticks);
        Assert.True(Vector3.Distance(Head(lay), Head(then)) < 0.01f, $"{Head(lay)} and {Head(then)}");
        Assert.True(Vector3.Distance(Vector3.Transform(Vector3.UnitX, lay), Vector3.Transform(Vector3.UnitX, then)) < 0.002f);
    }

    /// <summary>Kiln keeps her as she lies since 0.2.0-dev.33.36. Leaning against that would let them go in the air or in the ground; not leaning on an older one, in the ground.</summary>
    [Theory]
    [InlineData("0.2.0-dev.33.35", true)]
    [InlineData("0.2.0-dev.33.34+20261225.069f5e5", true)]
    [InlineData("0.2.0-dev.31.99", true)]
    [InlineData("0.1.9", true)]
    [InlineData("0.2.0-dev.33.36", false)]
    [InlineData("0.2.0-dev.33.36+20261226.c8312aa", false)]
    [InlineData("v0.2.0-dev.33.40", false)]
    [InlineData("0.2.0-dev.34.1", false)]
    [InlineData("0.2.0", false)]
    [InlineData("0.2.1-dev.1.1", false)]
    [InlineData("1.0.0-beta.3", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("33.36", true)]
    [InlineData("0.2.0-dev.local.20261225", true)]
    [InlineData("0.2.0-dev.33", true)]
    public void SheLeansOnlyWhereKilnLevelsHer(string? kiln, bool leans) => Assert.Equal(leans, LetGoLean.Needed(kiln));

    [Theory]
    [InlineData(-10)]
    [InlineData(10)]
    public void AStepOfAnotherLengthLetsThemFallAndNotSink(double nose)
    {
        var lay = Lies(30, nose, 0);
        // Between two and three of them long on average: sometimes it is the one, sometimes the other.
        foreach (var ticks in new[] { 2, 3 })
        {
            var over = Head(Levelled(LetGoLean.Over(lay, 2.5 / 60), ticks)).Y - Head(lay).Y;
            Assert.InRange(over, -0.005f, 0.2f);
        }
    }
}
