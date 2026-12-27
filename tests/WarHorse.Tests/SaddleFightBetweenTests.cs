// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>What comes for one step between a swing and the very same once more: whoever hits, turns their head and hits again, or strikes with their fists, sees every blow.</summary>
public sealed class SaddleFightBetweenTests
{
    /// <summary>Every swing has one. It is another one, and for the same hands: a screen that misses that step shows it in place of the blow.</summary>
    [Fact]
    public void AnotherSwingOfTheSameHandsComesBetween()
    {
        foreach (var swing in SaddleFight.States.Select(s => s.Name).Where(n => !n.Contains("guard", StringComparison.Ordinal)))
        {
            var other = SaddleFight.Between(swing);
            Assert.NotNull(other);
            Assert.NotEqual(swing, other);
            Assert.Contains(other, SaddleFight.States.Select(s => s.Name));
            Assert.Equal(Hands(swing), Hands(other));
        }
    }

    /// <summary>A guard is held and never begins again over itself.</summary>
    [Fact]
    public void NothingComesBetweenTwoGuards() =>
        Assert.All(SaddleFight.States.Where(s => s.Name.Contains("guard", StringComparison.Ordinal)), s => Assert.Null(SaddleFight.Between(s.Name)));

    /// <summary>Its mark says whether an attack has its swing yet. A game that took none of ours for that would take the step between for the blow, and the blow would never come.</summary>
    [Fact]
    public void WithoutAMarkNothingComesBetween()
    {
        var marked = new Strike(1, 2, 3, 9, 1, false, (3, 1, 1));
        Assert.Equal((0u, 3u), marked.Layer(BlowSide.Ahead, 1));
        Assert.Equal((9u, 1u), marked.Layer(BlowSide.Ahead, 3));
        Assert.Equal((0u, 1u), (marked with { Mark = 0 }).Layer(BlowSide.Ahead, 1));
    }

    private static string Hands(string swing) => swing.Contains("kni", StringComparison.Ordinal) ? "knife" : swing.Contains("_both", StringComparison.Ordinal) ? "both" : "one";
}
