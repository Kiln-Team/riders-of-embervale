// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The stabs over its own back (src/Wild/Stabs), and the measure of a player's line (src/Wild/LineWatch.cs).</summary>
public sealed class StabsTests : IDisposable
{
    private readonly IDisposable _lives = WildSting.Lives();

    public void Dispose() => _lives.Dispose();

    private static StabLife Life => WildSting.Life.Stabs!;
    private static BuckMove[] Row(ulong seed, HorseRarity rarity = HorseRarity.Common) => Life.Row(new WildDice(seed), WildSting.Life.Of(rarity));
    private static Bucking Sits(ulong seed, HorseRarity rarity = HorseRarity.Common, double hard = 1) => new(seed, rarity, hard, WildSting.Life);

    /// <summary>On through the row, with the keys that the answer gives for each moment.</summary>
    private static bool Until(Bucking on, Func<bool> done, Func<Vector2>? keys = null)
    {
        for (var t = 0.0; t < 60 && !done(); t += 1 / 30.0) on.Tick(1 / 30.0, keys?.Invoke() ?? default);
        return done();
    }

    [Fact]
    public void ThreeStabsEachSoonerThanTheOneBefore()
    {
        foreach (var rarity in Enum.GetValues<HorseRarity>())
        {
            var row = Row(3, rarity);
            Assert.Equal(3, row.Length);
            Assert.True(row[0].Pause > row[1].Pause && row[1].Pause > row[2].Pause);
            Assert.All(row, stab => Assert.Equal(1.4, stab.Seconds));
            Assert.All(row, stab => Assert.True(stab.Kind is BuckThrow.Left or BuckThrow.Right));
        }
    }

    [Fact]
    public void BothSidesComeAndNeverOneThreeTimes()
    {
        var kinds = Enumerable.Range(0, 60).Select(seed => string.Concat(Row((ulong)seed).Select(s => s.Kind == BuckThrow.Left ? 'l' : 'r'))).ToArray();
        Assert.DoesNotContain("lll", kinds);
        Assert.DoesNotContain("rrr", kinds);
        Assert.Equal(6, kinds.Distinct().Count());
        Assert.Equal(Row(7), Row(7));
    }

    [Fact]
    public void WhoAnswersEveryStabHasWonAfterThree()
    {
        foreach (var rarity in Enum.GetValues<HorseRarity>())
        {
            var on = Sits(4, rarity);
            Assert.True(Until(on, () => on.Phase is BuckPhase.Won or BuckPhase.Fell, () => on.Sign ?? default));
            Assert.Equal((BuckPhase.Won, 3, 1.0), (on.Phase, on.Row.Count, on.Done));
            Assert.Equal((3, true), (on.Decided, on.Well));
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 0)]
    public void TheTwoCommonestForgiveOneMistakeAndStabOnceMoreForIt(int rarity, int forgives)
    {
        // Only the first ones aren't answered.
        foreach (var misses in new[] { forgives, forgives + 1 })
        {
            var on = Sits(4, (HorseRarity)rarity);
            Assert.True(Until(on, () => on.Phase is BuckPhase.Won or BuckPhase.Fell, () => on.At >= misses ? on.Sign ?? default : default));
            Assert.Equal(misses > forgives ? BuckPhase.Fell : BuckPhase.Won, on.Phase);
            Assert.Equal((on.Phase == BuckPhase.Fell ? misses : on.Row.Count, on.Phase == BuckPhase.Won), (on.Decided, on.Well));
            if (misses > forgives) Assert.Equal(on.Row[on.At].Kind, on.Fallen);
            else Assert.Equal(3 + misses, on.Row.Count);
        }
    }

    [Fact]
    public void TheShareOfItThatIsDoneNeverGoesBack()
    {
        var on = Sits(4);
        var done = 0.0;
        Assert.True(Until(on, () =>
        {
            Assert.True(on.Done >= done, $"{on.Done} after {done}");
            done = on.Done;
            return on.Phase == BuckPhase.Won;
        }, () => on.At != 1 ? on.Sign ?? default : default));
        Assert.Equal(1, done);
    }

    /// <summary>The tail is there at 0.7 s. A body takes a moment to get out of its way, so whoever presses in the last tenth is struck.</summary>
    [Theory]
    [InlineData(0.05, true)]
    [InlineData(0.5, true)]
    [InlineData(0.65, false)]
    public void OnePressInTimeIsEnough(double at, bool stands)
    {
        var on = Sits(4, HorseRarity.Legendary);
        Assert.True(Until(on, () => on.Phase == BuckPhase.Throwing));
        var pressed = false;
        Assert.True(Until(on, () => on.Stood is not null || on.Phase == BuckPhase.Fell, () =>
        {
            if (pressed || on.Into < at) return default;
            pressed = true;
            return Bucking.Against(on.Row[0].Kind)!.Value;
        }));
        Assert.Equal(stands, on.Phase != BuckPhase.Fell);
    }

    [Fact]
    public void ASlowLineGetsItsSignSooner()
    {
        double Sign(double line)
        {
            var on = Sits(4, HorseRarity.Legendary);
            on.Line = line;
            Assert.True(Until(on, () => on.Sign is not null));
            return (on.Phase == BuckPhase.Gathered ? on.Left : -on.Into) + Life.Counts.From;
        }
        var (quick, slow) = (Sign(0), Sign(0.2));
        Assert.InRange(quick, 0.5, 0.54 + 1e-6);
        Assert.InRange(slow - quick, 0.15, 0.25);
    }

    [Fact]
    public void EverybodyHasHalfASecondAtLeastFromTheSignOn()
    {
        foreach (var rarity in Enum.GetValues<HorseRarity>())
        {
            var kind = WildSting.Life.Of(rarity);
            Assert.InRange(kind.Answer, 0.5, 1);
            // The sign of one doesn't come while the last stab is still there.
            Assert.True(kind.PauseLeast + Life.Counts.From >= kind.Answer, $"{rarity}");
        }
    }

    // ------------------------------------------------------------------------------------------------------------- the keys

    [Fact]
    public void OnePressLastsUntilTheStabIsOver()
    {
        var keys = new StabKeys();
        Assert.Equal(default, keys.Step(default, 0, true, false));
        Assert.Equal(Vector2.UnitX, keys.Step(Vector2.UnitX, 0, true, false));
        Assert.Equal(Vector2.UnitX, keys.Step(default, 0, true, false));
        Assert.Equal(Vector2.UnitX, keys.Step(default, 0, false, false));
        // The next one is another one.
        Assert.Equal(default, keys.Step(default, 1, true, false));
    }

    [Fact]
    public void TheLastPressCounts()
    {
        var keys = new StabKeys();
        keys.Step(Vector2.UnitX, 0, true, false);
        Assert.Equal(-Vector2.UnitX, keys.Step(-Vector2.UnitX, 0, true, false));
        Assert.Equal(-1, keys.Side);
    }

    [Fact]
    public void AKeyThatIsHeldAlreadyCountsAsTheSignComes()
    {
        var keys = new StabKeys();
        Assert.Equal(Vector2.UnitX, keys.Step(Vector2.UnitX, 0, false, false));
        Assert.Equal(0, keys.Side);
        keys.Step(Vector2.UnitX, 0, true, false);
        Assert.Equal(1, keys.Side);
    }

    [Fact]
    public void APressThatComesTooLateIsNone()
    {
        var keys = new StabKeys();
        Assert.Equal(default, keys.Step(Vector2.UnitX, 0, true, true));
        Assert.Equal(0, keys.Side);
        keys.Step(Vector2.UnitX, 1, true, false);
        Assert.Equal(Vector2.UnitX, keys.Step(-Vector2.UnitX, 1, true, true));
    }

    [Fact]
    public void AheadAndAHalfPushAreNoLean()
    {
        var keys = new StabKeys();
        Assert.Equal(default, keys.Step(Vector2.UnitY, 0, true, false));
        Assert.Equal(default, keys.Step(new(0.3f, 0), 0, true, false));
        Assert.Equal(0, keys.Side);
    }

    // ------------------------------------------------------------------------------------------------------------- the line

    [Fact]
    public void ASlowLineIsMeasuredWithTheSignsThemselves()
    {
        var line = new LineWatch();
        Assert.Equal(0, line.Seconds);
        line.Asks(1);
        line.Step(0.1);
        line.Answers(1);
        Assert.Equal(0.1, line.Seconds, 6);
        line.Asks(2);
        line.Step(0.05);
        line.Answers(2);
        // The slowest of the last ones.
        Assert.Equal(0.1, line.Seconds, 6);
    }

    [Fact]
    public void NoWordOrAWrongOneGivesNoTimeAndNoneGivesMoreThanTheMost()
    {
        var line = new LineWatch();
        line.Answers(0);
        line.Asks(1);
        line.Step(0.1);
        line.Answers(7);
        Assert.Equal(0, line.Seconds);
        line.Step(60);
        line.Answers(1);
        Assert.Equal(LineWatch.Most, line.Seconds);
        // Said twice.
        line.Answers(1);
        Assert.Equal(LineWatch.Most, line.Seconds);
    }
}
