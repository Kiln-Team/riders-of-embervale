// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// How many riders tame her: thousands of them against the contest alone, each with hands of their own. Nine keys on a recording (12-25) took 0.84 s in the middle, 0.11 s more or less, and one of them was the
/// wrong one; those keys had 1.2 to 1.6 s, and whoever has less time is quicker.
/// </summary>
public sealed class DragonRidersTests
{
    private const double Step = 1 / 30.0, Spread = 0.11;

    /// <param name="wrong">So often they press another key, and so often they let go where they have to hold on.</param>
    internal static double Tame(DragonRideRow row, DragonRideEase ease, double reacts, double wrong, int riders = 1500)
    {
        var tamed = 0;
        Parallel.For(0, riders, n =>
        {
            var (dice, game, script) = (new Random(n), new DragonRideGame(row, ease), new DragonRideScript((ulong)n));
            for (var which = 0; !game.Tamed && !game.Thrown; which++)
            {
                foreach (var ask in DragonRideScript.Asks(script[which]))
                {
                    if (game.Tamed || game.Thrown) break;
                    var prompt = game.Ask(ask.Key);
                    game.Seen(prompt.Id);
                    var at = Math.Max(0.2, reacts + Spread * Math.Sqrt(-2 * Math.Log(1 - dice.NextDouble())) * Math.Cos(2 * Math.PI * dice.NextDouble()));
                    var (key, answer) = (dice.NextDouble() < wrong ? ask.Key == RideKey.Beat ? RideKey.Rein : RideKey.Beat : ask.Key, RideAnswer.None);
                    for (var t = Step; answer == RideAnswer.None; t += Step) answer = game.Step(Step, t >= at ? key : RideKey.None, true);
                    if (game.MustHold && dice.NextDouble() < wrong)
                        while (game.Step(Step, RideKey.None, false) == RideAnswer.None) { }
                }
                if (game.BreakIsDue) game.Rests();
            }
            if (game.Tamed) Interlocked.Increment(ref tamed);
        });
        return tamed / (double)riders;
    }

    private static DragonRideEase Of(string hard, bool longer = false) => DragonRideEase.Of(Enum.Parse<WildDifficulty>(hard), longer);

    /// <summary>A good one finds the key in a little over half a second and errs at one in ten.</summary>
    [Fact]
    public void AGoodRiderTamesHerInAboutTwoOfThreeTries()
    {
        Assert.InRange(Tame(DragonRideRow.Ground, Of("Normal"), 0.55, 0.1), 0.62, 0.8);
        Assert.InRange(Tame(DragonRideRow.Air, Of("Normal"), 0.55, 0.1), 0.55, 0.72);
        // One who never errs does it every time, so it is never luck.
        Assert.Equal(1, Tame(DragonRideRow.Ground, Of("Normal"), 0.55, 0), 0.01);
        Assert.Equal(1, Tame(DragonRideRow.Air, Of("Normal"), 0.55, 0), 0.01);
    }

    [Fact]
    public void WhoeverHasItEasierHasItAsEasyAsEverybodyHadIt()
    {
        foreach (var (row, least) in new[] { (DragonRideRow.Ground, 0.92), (DragonRideRow.Air, 0.9) })
            foreach (var reacts in new[] { 0.55, 0.84 })
                Assert.InRange(Tame(row, Of("Easy"), reacts, 0.1), least, 1);
        // More time helps whoever is slow, not whoever errs: those have one slip more.
        foreach (var hard in new[] { "Normal", "Hard" })
        {
            Assert.InRange(Tame(DragonRideRow.Ground, Of(hard, true), 0.84, 0.05), 0.95, 1);
            Assert.InRange(Tame(DragonRideRow.Air, Of(hard, true), 0.84, 0.05), 0.95, 1);
        }
        Assert.InRange(Tame(DragonRideRow.Air, Of("Easy", true), 1.3, 0.05), 0.97, 1);
    }

    [Fact]
    public void HardIsHarder()
    {
        foreach (var row in new[] { DragonRideRow.Ground, DragonRideRow.Air })
        {
            var (easy, normal, hard) = (Tame(row, Of("Easy"), 0.6, 0.1), Tame(row, Of("Normal"), 0.6, 0.1), Tame(row, Of("Hard"), 0.6, 0.1));
            Assert.True(easy > normal + 0.1 && normal > hard + 0.05, $"{easy:0.00} {normal:0.00} {hard:0.00}");
            // And still somebody does it.
            Assert.True(hard > 0.3, $"{hard:0.00}");
        }
    }
}
