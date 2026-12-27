// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What was measured on the server in two fights of December 26, alone, in the best gear and with every heal they wanted.</summary>
internal static class HuntPace
{
    /// <summary>The health of a Vukah at level 45: she had 168,861 in it, made of 33 of them.</summary>
    internal const double Vukah = 168_861 / 33.0;
    /// <summary>What they did to her in a second on the ground: before she was up, between the two times, and after her dive.</summary>
    private static readonly double[] s_alone = [530, 985, 410];
    /// <summary>The same for each of so many: of four each gets to hit her one and a half times as often as somebody alone.</summary>
    internal static double[] Damage(int players) => [.. s_alone.Select(d => d * (1 + 0.5 * (Math.Min(players, 4) - 1) / 3))];
    /// <summary>How wide a bite is where it breaks even land.</summary>
    internal static float Wide(in HuntDig dig) => dig.Cuts ? 2 * dig.Radius : 2 * MathF.Sqrt(Math.Max(dig.Radius * dig.Radius - dig.At.Y * dig.At.Y, 0));
}

/// <summary>Whole fights against players in the best gear: how long she lasts, and what is left of the ground.</summary>
public sealed class HuntLengthTests
{
    /// <summary>One with a staff; with a second one close to her; and four, one of whom hardly moves.</summary>
    internal static HuntPlayer[] Party(int players) =>
        [.. new[] { HuntReviewTests.Circles(11, 14), HuntReviewTests.Keeps(12, 2.2f, 5.5f), HuntReviewTests.Circles(13, 6), HuntReviewTests.Stays(14, 14, 16) }.Take(players)];

    /// <summary>A whole fight of so many, and what there is to tell of it.</summary>
    internal sealed record Whole(HuntReviewTests.Fight Fight, double[] Parts, int Holes, int Great, int Meteors, int Pits, double Torn, double Near, double Worst)
    {
        internal double Lasts => Parts.Sum();
        internal HuntStage Ends => Fight.Hunt.Mind.Stage;
    }

    internal static Whole Runs(int players, ulong seed)
    {
        var earth = new FakeEarth();
        var fight = HuntReviewTests.Fights(seed, 2700, 1 / 30.0, earth, () => Party(players), damage: HuntPace.Damage(players));
        var middle = fight.Hunt.Floor!.Middle;
        var bites = earth.Dug.Where(static d => !d.Paint && !d.Heap).ToList();
        var strikes = fight.Hunt.Signs.Where(static s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Now }).Select(static s => s.Sign.At).ToList();
        var (all, torn, inner, near) = (0, 0, 0, 0);
        for (var x = -40f; x <= 40; x += 0.5f)
            for (var z = -40f; z <= 40; z += 0.5f)
            {
                if (x * x + z * z > 40 * 40) continue;
                all++;
                // Where most of the fight goes on.
                var close = x * x + z * z <= 26 * 26;
                if (close) inner++;
                var (a, b) = (middle.X + x, middle.Z + z);
                if (!(Math.Abs(a) < FakeEarth.Half && Math.Abs(b) < FakeEarth.Half && Math.Abs(earth.Was(a, b) - earth.High(a, b)) > 0.15f)) continue;
                torn++;
                if (close) near++;
            }
        return new(fight, fight.Parts, bites.Count, bites.Count(static d => HuntPace.Wide(d) >= 3), strikes.Count, strikes.Count(m => bites.Any(d => DragonPrey.Flat(d.At - m) < 0.01f)), (double)torn / all, (double)near / inner, fight.Slow.Count > 0 ? fight.Slow.Max(static s => s.Ms) : 0);
    }

    /// <summary>
    /// The fight is meant to be very hard. With what players in the best gear really do to her she lasts ten to eleven minutes, for one as for four, and her rage is the
    /// longest part of it. The clearing doesn't look worse for it than when she had half as much health (247 bites and 37 % of it for one), but for
    /// the crater she springs out of.
    /// </summary>
    [Theory, InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void AWholeFightTakesTenMinutesAndLeavesNoMoreHoles(int players)
    {
        var all = Enumerable.Range(1, 3).AsParallel().WithDegreeOfParallelism(3).Select(seed => Runs(players, (ulong)seed)).ToList();
        var told = string.Join('\n', all.Select(r => FormattableString.Invariant(
            $"{players}: {r.Parts[0]:0} / {r.Parts[1]:0} / {r.Parts[2]:0} = {r.Lasts:0} s, ends {r.Ends}; {r.Meteors} meteors, {r.Pits} pits; {r.Holes} bites, {r.Great} wide, {r.Torn:P0} of the clearing, {r.Near:P0} of its middle")));
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.All(all, r =>
        {
            Assert.True(r.Ends == HuntStage.Dazed && r.Lasts is > 540 and < 720, told);
            Assert.True(r.Parts[0] > 90 && r.Parts[1] > 90 && r.Parts[2] > r.Parts[0] && r.Parts[2] > r.Parts[1], told);
            Assert.True(r.Pits <= HuntFinale.Holes && r.Holes < 270 && r.Torn < 0.46, told);
            // And no better: nobody should know the place again. With half as much health it was 61 % for one, 55 for two and 54 for four; now 60, 62 and 55 with a fifth fewer holes.
            Assert.True(r.Near > 0.45, told);
        });
    }

    /// <summary>What makes her stagger or choke, what brings her down and how far one blow goes under a step is the same damage as when she had half as much health, or for four a quarter.</summary>
    [Fact]
    public void WhatIsCountedInSharesIsStillTheSameDamage()
    {
        foreach (var (players, had) in ((int, double)[])[(1, 33), (2, 60.5), (3, 88), (4, 110), (5, 132), (8, 198)])
        {
            var (vukahs, worth) = HuntNumbers.Strength(players, new());
            Assert.Equal(HuntNumbers.StaggersAt * had, HuntNumbers.StaggersAt * HuntNumbers.AsMuch(players) * vukahs, 9);
            Assert.Equal(HuntNumbers.Strength(1, new()).Worth, worth);
        }
        Assert.Equal(66, HuntNumbers.Strength(1, new()).Vukahs, 9);
    }
}
