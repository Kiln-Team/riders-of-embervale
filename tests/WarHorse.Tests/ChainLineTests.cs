// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where every link of a harpoon's chain is on the screen: the numbers of <see cref="ChainPicture"/> through the lines its clips hold (art/harpoon/chain.py, hang and laid; lines.py, hums). In the first game the links
/// between the roller and the drum stood two and a half metres up in the view of whoever had shot, with gaps between them: a clip carries them on along the slope the chain has at the roller.</summary>
public sealed class ChainLineTests
{
    // art/harpoon/chain.py: how the links follow each other, how long one is, where the first one is from the bolt's tail; how high the line runs, where it leaves the roller and where a link is as small as nothing.
    private const double Pitch = 0.302, LinkLong = 0.426, First = -0.154, High = 0.10, Leaves = 1.25, Breech = -0.72, Step = 0.5, Shortest = -0.5;
    private const int Pairs = 83, Lines = 102;
    private static readonly double[] s_slacks = [0, 0.10, 0.25];
    /// <summary>So far over the straight line a link may be.</summary>
    private const double Over = 0.3;

    private static readonly EntityId Dragon = new(73);
    private static readonly WorldPosition Pivot = new(1000, 200, -500);
    private const float Ahead = 0.7f;

    private readonly record struct Pair(double Z, double Y, double Slope, double Size, double One, double Other);
    private static readonly Dictionary<(int, int), Pair[]> s_lines = [];

    private static double Smooth(double x, double from, double to) => Math.Clamp((x - from) / (to - from), 0, 1) is var c ? c * c * (3 - 2 * c) : 0;

    /// <summary>One clip, line_LLL_S: a chain so long that hangs through so much.</summary>
    private static Pair[] Line(int k, int s)
    {
        if (s_lines.TryGetValue((k, s), out var made)) return made;
        var (far, slack) = (Shortest + Step * k, s_slacks[s]);
        var free = Math.Max(far - Leaves, 0);
        var deep = slack * free * Smooth(far, 1.5, 4.5);
        var line = new List<(double Z, double Y)>();
        if (free > 0.01)
            for (var i = 0; i < 260; i++)
            {
                var u = 1 - i / 259.0;
                line.Add((Leaves + free * u, High - 3.75 * deep * u * (1 - u) * (1 + 0.6 * (1 - 2 * u))));
            }
        else line.AddRange([(far, High), (far - 0.01, High)]);
        var along = new double[line.Count];
        for (var i = 1; i < line.Count; i++) along[i] = along[i - 1] + Math.Sqrt(Math.Pow(line[i].Z - line[i - 1].Z, 2) + Math.Pow(line[i].Y - line[i - 1].Y, 2));
        (double Z, double Y) At(double q)
        {
            var i = Array.BinarySearch(along, q);
            i = Math.Clamp(i < 0 ? ~i - 1 : i, 0, line.Count - 2);
            var f = (q - along[i]) / (along[i + 1] - along[i]);
            // Past the roller it goes on as it came there.
            return (line[i].Z + (line[i + 1].Z - line[i].Z) * f, line[i].Y + (line[i + 1].Y - line[i].Y) * f);
        }
        var pairs = new Pair[Pairs];
        for (var i = 0; i < Pairs; i++)
        {
            var q = -First + Pitch / 2 + 2 * Pitch * i;
            var (a, b) = (At(Math.Max(q - Pitch, 0)), At(q + Pitch));
            var z = (a.Z + b.Z) / 2;
            static double Seen(double z) => z > Breech ? 1 : 0.001;
            pairs[i] = new(z, (a.Y + b.Y) / 2, Math.Atan2(a.Y - b.Y, a.Z - b.Z), Seen(z + Pitch), Seen(z + Pitch / 2), Seen(z - Pitch / 2));
        }
        return s_lines[(k, s)] = pairs;
    }

    private static Pair Mix(Pair a, Pair b, double f) =>
        new(a.Z + (b.Z - a.Z) * f, a.Y + (b.Y - a.Y) * f, a.Slope + (b.Slope - a.Slope) * f, a.Size + (b.Size - a.Size) * f, a.One + (b.One - a.One) * f, a.Other + (b.Other - a.Other) * f);

    /// <summary>The links that are to be seen, in the axes the line lies in: how far ahead, how far over the straight one, and how far beside it.</summary>
    /// <param name="trembles">The second of chain_holds, the fine tremble of a stretched chain. Null: another of its motions.</param>
    private static List<Vector3> Links(ChainDrawn drawn, double? trembles)
    {
        var slack = drawn.Slack * ChainNumbers.HangsMost;
        var k = Math.Clamp((int)Math.Floor((drawn.Long - Shortest) / Step), 0, Lines - 2);
        var f = Math.Clamp((drawn.Long - Shortest) / Step - k, 0, 1);
        var s = slack < s_slacks[1] ? 0 : 1;
        var g = Math.Clamp((slack - s_slacks[s]) / (s_slacks[s + 1] - s_slacks[s]), 0, 1);
        var (a, b, c, d) = (Line(k, s), Line(k, s + 1), Line(k + 1, s), Line(k + 1, s + 1));
        var links = new List<Vector3>();
        for (var i = 0; i < Pairs; i++)
        {
            var pair = Mix(Mix(a[i], b[i], g), Mix(c[i], d[i], g), f);
            foreach (var (off, size) in new[] { (Pitch / 2, pair.One), (-Pitch / 2, pair.Other) })
            {
                // It turns the pair along itself: each of the two is where it runs.
                var (beside, over) = trembles is { } t ? Tremble(-First + Pitch / 2 + 2 * Pitch * i - off, drawn.Long - Leaves, t) : default;
                if (pair.Size * size > 0.03) links.Add(new((float)beside, (float)(pair.Y + over - High + Math.Sin(pair.Slope) * off * pair.Size), (float)(pair.Z + Math.Cos(pair.Slope) * off * pair.Size)));
            }
        }
        return links;
    }

    private static (double Beside, double Over) Tremble(double p, double far, double t)
    {
        if (p > far) return default;
        var (q, u, much) = (t / 1.2 * Math.Tau, p / far * Math.PI, Math.Min(far / 16, 1.3));
        return ((0.014 * Math.Sin(2 * u) * Math.Sin(5 * q) + 0.010 * Math.Sin(5 * u) * Math.Sin(11 * q + 1)) * much,
            (0.020 * Math.Sin(u) * Math.Sin(4 * q + 2) + 0.012 * Math.Sin(3 * u) * Math.Sin(9 * q) + 0.006 * Math.Sin(9 * u) * Math.Sin(17 * q)) * much);
    }

    private static List<Vector3> LiesRight(ChainDrawn drawn, double? trembles, string what)
    {
        var links = Links(drawn, trembles);
        Assert.NotEmpty(links);
        var highest = links.MaxBy(l => l.Y);
        Assert.True(highest.Y <= Over, $"{what}: with {drawn.Long:0.0} m out a link stands {highest.Y:0.00} m over the line, {highest.Z:0.0} m ahead of the place the thrower turns about");
        // Farther back it is on the drum, and gets small there.
        for (var i = 1; i < links.Count && links[i].Z > Breech; i++)
            Assert.True(Vector3.Distance(links[i - 1], links[i]) <= LinkLong, $"{what}: with {drawn.Long:0.0} m out two links are {Vector3.Distance(links[i - 1], links[i]):0.00} m apart, {links[i].Z:0.0} m ahead");
        return links;
    }

    private static Vector3 Way(double up) => new(MathF.Sin(0.5f) * (float)Math.Cos(up * Math.PI / 180), (float)Math.Sin(up * Math.PI / 180), MathF.Cos(0.5f) * (float)Math.Cos(up * Math.PI / 180));
    private static HarpoonView View(string does, string chain) =>
        new(1, new(71), new(72), Dragon, Pivot, Ahead) { Does = Enum.Parse<ThrowerDoes>(does), Chained = Enum.Parse<ChainDoes>(chain), Looks = Vector3.UnitZ, Way = Vector3.UnitZ, Strip = Vector3.UnitZ, Taken = true };

    [Theory]
    [InlineData(10)]
    [InlineData(32)]
    [InlineData(48)]
    public void AsItFliesEveryLinkIsOnTheWayToTheBolt(double far)
    {
        foreach (var up in new[] { -15.0, 0, 20, 60 })
        {
            var picture = new ChainPicture((_, _) => null);
            picture.Hears(View("Shoots", "Flies") with { Shot = 1, Way = Way(up) }, 0);
            var longest = 0f;
            for (var t = 1 / 120.0; t * ChainNumbers.BoltFast + ChainBolt.Leaves <= far; t += 1 / 120.0)
            {
                var drawn = picture.Of(t)!.Value;
                Assert.Equal("chain_holds", HarpoonPlay.ChainOf(ThrowerDoes.Shoots, t, true, ChainDoes.Flies, t, 0));
                var links = LiesRight(drawn, t, $"{far} m, {up} degrees, {t:0.000} s after the shot");
                // Who shot looks along it: what swings to the side is a lump beside the line for them. It hangs a little, and that near the thrower.
                Assert.All(links, l => Assert.InRange(l.X, -0.1f, 0.1f));
                var lowest = links.MinBy(l => l.Y);
                Assert.InRange(lowest.Y, -1, 0.05f);
                if (up >= 0 && drawn.Long > 15) Assert.InRange(lowest.Z, (float)Leaves, (float)(Leaves + drawn.Long) / 2);
                longest = Math.Max(longest, drawn.Long);
            }
            Assert.InRange(longest, far - ChainNumbers.BoltLong - 1.5, far);
        }
    }

    /// <summary>From the hit on, as it holds her, as she lies bound and doesn't pull, and as it falls after a miss or lets go of her.</summary>
    [Theory]
    [InlineData("Snaps", 0.25)]
    [InlineData("Holds", 2)]
    [InlineData("Taut", 1)]
    [InlineData("Binds", 2)]
    [InlineData("Falls", HarpoonPlay.HomeIn)]
    [InlineData("Drops", HarpoonPlay.DropsFor)]
    public void WhateverItDoesNoLinkStandsUpBehindTheRoller(string does, double seconds)
    {
        foreach (var far in new[] { 10f, 32f, 48f })
            foreach (var up in new[] { -5.0, 0, 20, 60 })
            {
                var (end, clock) = (Way(up) * far, 0.0);
                var picture = new ChainPicture((_, _) => new(Pivot.X + end.X, Pivot.Y + end.Y, Pivot.Z + end.Z));
                picture.Hears(View("Holds", does == "Drops" ? "Holds" : "None"), clock);
                for (; clock < 0.3; clock += 1 / 60.0) _ = picture.Of(clock);
                var began = clock;
                picture.Hears(View(does == "Falls" ? "Rewinds" : "Holds", does) with { Ended = end, Under = -ChainNumbers.PivotHigh }, clock);
                for (clock += 1 / 60.0; clock < began + seconds; clock += 1 / 60.0) LiesRight(picture.Of(clock)!.Value, null, $"{does}, {far} m, {up} degrees, after {clock - began:0.00} s");
            }
    }
}
