// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The row of an animal that runs with its rider (src/Wild/Bucking.cs): to one side, to the other, and a leap. The horse's row is what it was.</summary>
public sealed class RunRowTests : IDisposable
{
    private const double Dt = 1.0 / 30;

    private readonly IDisposable _lives = WildCat.Lives();

    public void Dispose() => _lives.Dispose();

    private static Bucking Leopard(ulong seed, HorseRarity rarity = HorseRarity.Common) => new(seed, rarity, 1, WildCat.Life);

    [Fact]
    public void SheThrowsToTheSidesAndLeaps()
    {
        var run = WildCat.Life.Runs!;
        var leaps = 0;
        foreach (var rarity in Enum.GetValues<HorseRarity>())
            for (ulong seed = 0; seed < 60; seed++)
            {
                var row = Leopard(seed, rarity).Row;
                Assert.Equal(WildCat.Life.Of(rarity).Throws, row.Count);
                Assert.Equal(row, Leopard(seed, rarity).Row);
                // She has only just set off with the first.
                Assert.NotEqual(BuckThrow.Leap, row[0].Kind);
                for (var i = 0; i < row.Count; i++)
                {
                    Assert.Contains(row[i].Kind, new[] { BuckThrow.Left, BuckThrow.Right, BuckThrow.Leap });
                    Assert.Equal(row[i].Kind == BuckThrow.Leap ? run.LeapSeconds : 0.8, row[i].Seconds, 1e-9);
                    // Whole strides of her gallop before each.
                    Assert.Equal(0, row[i].Pause / run.Stride % 1, 1e-9);
                    Assert.InRange(row[i].Pause, run.Stride, 2 * run.Stride);
                    if (i > 1) Assert.False(row[i].Kind == row[i - 1].Kind && row[i].Kind == row[i - 2].Kind, $"three alike in row {seed}");
                }
                for (var i = 0; i + run.LeapsEach <= row.Count; i += run.LeapsEach) Assert.Equal(1, row.Skip(i).Take(run.LeapsEach).Count(move => move.Kind == BuckThrow.Leap));
                leaps += row.Count(move => move.Kind == BuckThrow.Leap);
            }
        Assert.True(leaps > 300);
        Assert.InRange(run.LeapSeconds, 0.9, 1.2);
    }

    [Fact]
    public void TheSignOfALeapIsForward() => Assert.Equal(Vector2.UnitY, Bucking.Against(BuckThrow.Leap));

    private static Bucking Played(Bucking ride, Func<Vector2, Vector2> keys)
    {
        for (var i = 0; i < 3000 && ride.Phase is not (BuckPhase.Won or BuckPhase.Fell); i++) ride.Tick(Dt, ride.Sign is { } sign ? keys(sign) : default);
        return ride;
    }

    [Fact]
    public void WhoAnswersEverySignStaysUntilSheGivesUpAndWhoAnswersNoneFalls()
    {
        foreach (var rarity in Enum.GetValues<HorseRarity>())
            for (ulong seed = 0; seed < 20; seed++)
            {
                Assert.Equal(BuckPhase.Won, Played(Leopard(seed, rarity), sign => sign).Phase);
                var fell = Played(Leopard(seed, rarity), _ => default);
                Assert.Equal(BuckPhase.Fell, fell.Phase);
                // Her back hits them up sooner than a horse's does.
                Assert.Equal(fell.Fallen == BuckThrow.Leap ? fell.Into : WildCat.Life.Runs!.Kick, fell.Into, 1e-6);
            }
    }

    /// <summary>Where she can't leap she throws instead, to the side she didn't throw to last.</summary>
    [Fact]
    public void ALeapThatCannotBeBecomesAThrow()
    {
        var ride = Leopard(1);
        var at = ride.Row.ToList().FindIndex(move => move.Kind == BuckThrow.Leap);
        var before = ride.Row[at - 1].Kind;
        while (ride.At < at) ride.Tick(Dt, ride.Sign ?? default);
        Assert.Equal((BuckPhase.Gathered, BuckThrow.Leap), (ride.Phase, ride.Now!.Value.Kind));
        ride.Instead();
        Assert.Equal(before == BuckThrow.Left ? BuckThrow.Right : BuckThrow.Left, ride.Now!.Value.Kind);
        Assert.Equal(0.8, ride.Now!.Value.Seconds);
        Assert.All(ride.Row, move => Assert.True(move.Seconds > 0));
        // A throw that has begun is what it is.
        var other = Leopard(1);
        while (!(other.At == at && other.Phase == BuckPhase.Throwing)) other.Tick(Dt, other.Sign ?? default);
        other.Instead();
        Assert.Equal(BuckThrow.Leap, other.Now!.Value.Kind);
    }

    /// <summary>The horse's row of a seed is what it was before there was a second kind of row, and so are its throws' lengths and kicks.</summary>
    [Fact]
    public void TheHorsesRowIsUnchanged()
    {
        var common = new Bucking(3, HorseRarity.Common, 1).Row;
        Assert.Equal([BuckThrow.Forward, BuckThrow.Right, BuckThrow.Forward, BuckThrow.Forward, BuckThrow.Hop, BuckThrow.Hop], common.Select(move => move.Kind));
        Assert.Equal([0.980117, 0.729147, 0.954489, 1.055487, 0.896425, 1.055412], common.Select(move => Math.Round(move.Pause, 6)));
        Assert.Equal([1.0, 1.05, 1.0, 1.0, 0.8, 0.8], common.Select(move => move.Seconds));
        var best = new Bucking(11, HorseRarity.Legendary, 1).Row;
        Assert.Equal(
            [BuckThrow.Left, BuckThrow.Right, BuckThrow.Forward, BuckThrow.Forward, BuckThrow.Left, BuckThrow.Forward, BuckThrow.Back, BuckThrow.Back, BuckThrow.Right, BuckThrow.Right, BuckThrow.Hop, BuckThrow.Hop],
            best.Select(move => move.Kind));
        Assert.Equal([0.58, 0.58, 0.58, 0.67, 0.58], Enum.GetValues<BuckThrow>().Take(5).Select(Bucking.KicksAt));
    }
}
