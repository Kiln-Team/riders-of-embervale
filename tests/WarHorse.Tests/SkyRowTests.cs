// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Which figures a wild one with wings throws somebody about with, and how many (src/Wild/Air/SkyLife.cs, mounts/pegasus.json).</summary>
public sealed class SkyRowTests
{
    private static SkyLife Life => WildWings.Life.Soars!;
    private static SkyFigure[] Row(HorseRarity rarity, ulong seed) => [.. Life.Row(new WildDice(seed), WildWings.Life.Of(rarity)).Select(move => SkyLife.Of(move))];

    public static TheoryData<int> Rarities => [.. Enum.GetValues<HorseRarity>().Select(rarity => (int)rarity)];

    [Theory]
    [MemberData(nameof(Rarities))]
    public void ItBeginsWithABankAndNeverDoesTheSameTwiceRunning(int kind)
    {
        var rarity = (HorseRarity)kind;
        var of = WildWings.Life.Of(rarity);
        HashSet<SkyFigure> seen = [];
        for (var seed = 1UL; seed <= 200; seed++)
        {
            var row = Row(rarity, seed);
            Assert.Equal(row, Row(rarity, seed));
            Assert.Equal(of.Throws, row.Length);
            Assert.True(row[0] is SkyFigure.BankLeft or SkyFigure.BankRight);
            for (var i = 1; i < row.Length; i++) Assert.NotEqual(row[i - 1], row[i]);
            Assert.DoesNotContain(SkyFigure.None, row);
            seen.UnionWith(row);
        }
        SkyFigure[] all = [SkyFigure.BankLeft, SkyFigure.BankRight, SkyFigure.Climbs, SkyFigure.Drops];
        Assert.Equal([.. all, .. rarity >= HorseRarity.Rare ? [SkyFigure.RollLeft, SkyFigure.RollRight] : Array.Empty<SkyFigure>()], seen.Order());
    }

    /// <summary>The better it is, the more it rolls, and the more often two figures come on each other's heels: a turn and the turn back, or a turn out of a climb. Never at the very beginning, and a roll is by itself.</summary>
    [Theory]
    [InlineData((int)HorseRarity.Common, 0, 0)]
    [InlineData((int)HorseRarity.Uncommon, 0, 0)]
    [InlineData((int)HorseRarity.Rare, 1, 1)]
    [InlineData((int)HorseRarity.Epic, 2, 2)]
    [InlineData((int)HorseRarity.Legendary, 3, 3)]
    public void TheBetterItIsTheMoreItRollsAndTurnsBack(int kind, int rolls, int doubles)
    {
        var of = WildWings.Life.Of((HorseRarity)kind);
        for (var seed = 1UL; seed <= 200; seed++)
        {
            var row = Life.Row(new WildDice(seed), of);
            Assert.Equal(rolls, row.Count(move => SkyLife.Of(move) is SkyFigure.RollLeft or SkyFigure.RollRight));
            Assert.Equal(doubles, row.Count(move => move.Joined));
            for (var i = 0; i < row.Length; i++)
            {
                if (!row[i].Joined) continue;
                Assert.True(i >= 2 && !row[i - 1].Joined);
                Assert.True((SkyLife.Of(row[i - 1]), SkyLife.Of(row[i])) is (SkyFigure.BankLeft, SkyFigure.BankRight) or (SkyFigure.BankRight, SkyFigure.BankLeft) or (SkyFigure.Climbs, SkyFigure.BankLeft or SkyFigure.BankRight));
            }
        }
    }

    // --------------------------------------------------------------------------------------------------- the pace, and a hand

    /// <summary>What a hand takes: it sees the sign, and it presses.</summary>
    private const double Hand = 0.3 + 0.15;

    /// <summary>
    /// A row as a player with such a hand rides it: so long after a sign is on their screen they hold its key, until they answer the next one. <paramref name="line"/> is how long a word takes to their game and back.
    /// </summary>
    /// <param name="sleeps">The throws they do nothing against.</param>
    private static (Bucking Ride, double Least, List<(double Sign, double Counts, bool Joined)> Throws) Rides(ulong seed, HorseRarity rarity, double hand, double line = 0, Func<BuckMove, int, bool>? sleeps = null, Func<Bucking, bool>? until = null)
    {
        const int each = 60;
        var ride = new Bucking(seed, rarity, 1, WildWings.Life) { Line = line };
        Queue<Vector2> keys = new(Enumerable.Repeat(Vector2.Zero, (int)Math.Round((hand + line) * each)));
        List<(double Sign, double Counts, bool Joined)> throws = [];
        var (least, was, counted, sign, t) = (1.0, (Vector2?)null, -1, double.NaN, 0.0);
        while (ride.Phase is not (BuckPhase.Won or BuckPhase.Fell) && until?.Invoke(ride) != true)
        {
            t += 1.0 / each;
            var key = keys.Dequeue();
            ride.Tick(1.0 / each, ride.Now is { } now && sleeps?.Invoke(now, ride.At) == true ? default : key);
            keys.Enqueue(ride.Sign ?? default);
            least = Math.Min(least, ride.Grip);
            if (ride.Sign is { } here && here != was) (sign, throws) = (t, [.. throws, (t, double.NaN, false)]);
            was = ride.Sign;
            if (ride.Holds is null || ride.At == counted) continue;
            counted = ride.At;
            throws[ride.At] = throws[ride.At] with { Counts = t, Joined = ride.Row[ride.At].Joined };
        }
        return (ride, least, throws);
    }

    /// <summary>Never a sign that nobody can answer: whoever sees each of them and presses its key at once never slips, on the server's own machine and far away from it.</summary>
    [Theory]
    [MemberData(nameof(Rarities))]
    public void WhoSeesAndPressesInTimeNeverSlips(int kind)
    {
        foreach (var line in (double[])[0, 0.1, LineWatch.Most])
            for (var seed = 1UL; seed <= 40; seed++)
            {
                var (ride, least, _) = Rides(seed, (HorseRarity)kind, Hand, line);
                Assert.Equal((BuckPhase.Won, 1.0, ride.Row.Count), (ride.Phase, least, ride.Rights));
            }
    }

    /// <summary>Every sign comes the same time before its lean counts, also the second of two on each other's heels, and that one so soon after the first as its file says. From key to key it is about three seconds: before, it
    /// was nearly five, which was far too easy.</summary>
    [Theory]
    [MemberData(nameof(Rarities))]
    public void TheKeysComeFastAndEachWithTheSameWarning(int kind)
    {
        var (rarity, of) = ((HorseRarity)kind, WildWings.Life.Of((HorseRarity)kind));
        List<double> between = [];
        for (var seed = 1UL; seed <= 40; seed++)
        {
            var throws = Rides(seed, rarity, Hand).Throws;
            Assert.Equal(of.Throws, throws.Count);
            Assert.All(throws, one => Assert.Equal(of.Answer, one.Counts - one.Sign, 0.04));
            for (var i = 1; i < throws.Count; i++)
                if (throws[i].Joined) Assert.Equal(Life.DoublesAfter[kind], throws[i].Sign - throws[i - 1].Sign, 0.04);
                else between.Add(throws[i].Sign - throws[i - 1].Sign);
        }
        Assert.All(Life.DoublesAfter, after => Assert.InRange(after, 0.7, 0.9));
        Assert.InRange(between.Min(), 2.4, 3.2);
        Assert.InRange(between.Average(), 2.7, 3.5);
        Assert.InRange(between.Max(), 3.2, 4.4);
    }

    /// <summary>A hand that was quick enough for the best of them before that (their signs came nearly a second ahead) isn't any more.</summary>
    [Theory]
    [InlineData((int)HorseRarity.Epic)]
    [InlineData((int)HorseRarity.Legendary)]
    public void ASlowHandLosesTheBestOfThem(int kind)
    {
        for (var seed = 1UL; seed <= 40; seed++) Assert.Equal(BuckPhase.Fell, Rides(seed, (HorseRarity)kind, 0.95).Ride.Phase);
    }

    /// <summary>
    /// One they let go by is felt, and nobody is off for it; three of them running throw anybody. Two whole ones running lose only a legendary, the others still have a hair of grip left. And whoever is caught out by two
    /// on each other's heels, and misses both, still sits.
    /// </summary>
    [Theory]
    [MemberData(nameof(Rarities))]
    public void ThreeMistakesRunningLoseItAndADoubleAloneDoesNot(int kind)
    {
        var (rarity, of) = ((HorseRarity)kind, WildWings.Life.Of((HorseRarity)kind));
        for (var seed = 1UL; seed <= 40; seed++)
        {
            var one = Rides(seed, rarity, Hand, sleeps: static (_, at) => at == 0, until: static ride => ride.Decided == 1).Ride;
            Assert.Equal(1 - of.Costs, one.Grip, 1e-6);
            Assert.InRange(one.Grip, 0.35, 0.65);
            var three = Rides(seed, rarity, Hand, sleeps: static (_, at) => at < 3).Ride;
            Assert.True(three.Phase == BuckPhase.Fell && three.Decided <= 3, $"row {seed}: {three.Phase} after {three.Decided}, {three.Grip:0.00}");
            var row = new Bucking(seed, rarity, 1, WildWings.Life).Row.ToList();
            if (!row[1].Joined)
            {
                var two = Rides(seed, rarity, Hand, sleeps: static (_, at) => at < 2, until: static ride => ride.Decided == 2).Ride;
                Assert.True(two.Phase == BuckPhase.Fell == (rarity == HorseRarity.Legendary), $"row {seed}: {two.Phase} after two, {two.Grip:0.00}");
            }
            var second = row.FindIndex(static move => move.Joined);
            if (second < 0) continue;
            var both = Rides(seed, rarity, Hand, sleeps: (_, at) => at == second || at == second - 1, until: ride => ride.Decided == second + 1).Ride;
            Assert.True(both.Phase != BuckPhase.Fell && both.Grip is > 0.05 and < 0.35, $"row {seed}: {both.Phase}, {both.Grip:0.00}");
        }
    }

    /// <summary>Two that come too close to each other for the time to answer are a fault of the file, and no ride.</summary>
    [Fact]
    public void DoublesThatNobodyCouldAnswerAreRefused()
    {
        var text = WildWings.Text(static herds => herds["soars"]!["ride"]!["doubles"]!["after"] = new JsonArray(0.9, 0.9, 0.9, 0.6, 0.8));
        var wrong = Assert.Throws<MountFileException>(() => Mount.Read(WildWings.Key, key => key == WildWings.Key ? text : Mounts.Files().GetValueOrDefault(key)));
        Assert.Contains("too soon after each other", wrong.Message);
    }

    [Fact]
    public void OnlyWhatHasWingsSoars()
    {
        var file = (JsonObject)JsonNode.Parse(WildWings.Text())!;
        ((JsonObject)file["parts"]!).Remove("flies");
        var text = file.ToJsonString();
        var wrong = Assert.Throws<MountFileException>(() => Mount.Read(WildWings.Key, key => key == WildWings.Key ? text : Mounts.Files().GetValueOrDefault(key)));
        Assert.Contains("needs flies", wrong.Message);
    }
}
