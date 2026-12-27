// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// The holes she leaves should not be in the way. A player steps up 0.9 m without a jump, and every wall higher than that cost one. So somebody on foot is sent through what her blows
/// leave, straight on in eight directions from many places, and a way out is looked for from every place.
/// </summary>
public sealed class HuntGroundWalkTests
{
    /// <summary>The game's ground is up to 0.35 m off what is reckoned here. So a walk counts as stopped at 0.8 m, and it is counted beside at 0.55, as if all of that went against somebody.</summary>
    private const float Steps = 0.8f, AtWorst = 0.55f;
    private const float Far = 10, Cell = FakeEarth.Cell;
    /// <summary>So many quarters of a metre in a row have to be gentle until somebody stands firm again: two walls with a ledge between them that is no longer than a foot are one.</summary>
    private const int Rests = 2;
    private const int Side = (int)(2 * FakeEarth.Half / Cell) + 1;

    private static readonly (int, int)[] s_ways = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)];

    /// <summary>What has been found. Walks are those that cross torn ground; <paramref name="Caught"/> square metres nobody gets out of without a jump, the others square and cubic metres and metres.</summary>
    private readonly record struct Found(int Walks, int Stopped, int Worst, float Caught, float Torn, float Dug, float Heaped, float Deepest, float Wall)
    {
        public static Found operator +(Found a, Found b) => new(a.Walks + b.Walks, a.Stopped + b.Stopped, a.Worst + b.Worst, a.Caught + b.Caught, a.Torn + b.Torn, a.Dug + b.Dug, a.Heaped + b.Heaped, Math.Max(a.Deepest, b.Deepest), Math.Max(a.Wall, b.Wall));

        internal string Told(string named) => string.Create(CultureInfo.InvariantCulture,
            $"{named}: stopped {Stopped}/{Walks} walks ({100.0 * Stopped / Math.Max(Walks, 1):0.0} %), at {AtWorst} m {Worst} ({100.0 * Worst / Math.Max(Walks, 1):0.0} %); caught {Caught:0.0} m2; torn {Torn:0} m2, dug {Dug:0} m3, heaped {Heaped:0} m3, deepest {Deepest:0.00}, wall {Wall:0.00}");
    }

    private static Found Measure(FakeEarth earth, Vector2 middle, float within, float apart)
    {
        float[,] now = new float[Side, Side], was = new float[Side, Side];
        var (torn, dug, heaped, deepest) = (0, 0f, 0f, 0f);
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++)
            {
                var (x, z) = (i * Cell - FakeEarth.Half, k * Cell - FakeEarth.Half);
                (now[i, k], was[i, k]) = (earth.High(x, z), earth.Was(x, z));
                var by = was[i, k] - now[i, k];
                if (MathF.Abs(by) > 0.15f) torn++;
                (dug, heaped, deepest) = (dug + Math.Max(by, 0) * Cell * Cell, heaped + Math.Max(-by, 0) * Cell * Cell, Math.Max(deepest, by));
            }
        var (walks, stopped, worst) = (0, 0, 0);
        for (var x = middle.X - within; x <= middle.X + within; x += apart)
            for (var z = middle.Y - within; z <= middle.Y + within; z += apart)
            {
                if (Vector2.Distance(new(x, z), middle) > within) continue;
                foreach (var (di, dk) in s_ways)
                {
                    var (crosses, high) = Goes(now, was, Index(x), Index(z), di, dk);
                    if (!crosses) continue;
                    walks++;
                    if (high > Steps) stopped++;
                    if (high > AtWorst) worst++;
                }
            }
        return new(walks, stopped, worst, Caught(now, middle, within), torn * Cell * Cell, dug, heaped, deepest, earth.Wall().High);
    }

    private static int Index(float at) => Math.Clamp((int)MathF.Round((at + FakeEarth.Half) / Cell), 0, Side - 1);

    /// <summary>Straight on: whether that way crosses torn ground, and the highest it goes up at once, over ground steeper than 45 degrees.</summary>
    private static (bool Crosses, float High) Goes(float[,] now, float[,] was, int i, int k, int di, int dk)
    {
        var step = Cell * MathF.Sqrt(di * di + dk * dk);
        var (high, crosses) = (0f, false);
        for (var n = (int)(Far / step); n > 0; n--)
        {
            var (a, b) = (i + di, k + dk);
            if (a < 0 || a >= Side || b < 0 || b >= Side) break;
            high = MathF.Max(high, Up(now, i, k, di, dk, float.MaxValue).High);
            crosses |= MathF.Abs(now[a, b] - was[a, b]) > 0.15f;
            (i, k) = (a, b);
        }
        return (crosses, high);
    }

    /// <summary>The wall that begins there, that way: how high it goes up until one stands firm again (<see cref="Rests"/>), or higher than <paramref name="most"/>, and where its top is. 0: none begins there.</summary>
    private static (float High, int I, int K) Up(float[,] now, int i, int k, int di, int dk, float most)
    {
        var step = Cell * MathF.Sqrt(di * di + dk * dk);
        var (from, high, u, v) = (now[i, k], 0f, i, k);
        for (var (a, b, gentle) = (i, k, 0); gentle < Rests && high <= most && a + di >= 0 && a + di < Side && b + dk >= 0 && b + dk < Side; (a, b) = (a + di, b + dk))
        {
            var up = now[a + di, b + dk] - now[a, b];
            if (up > step * 1.05f) (high, u, v, gentle) = (now[a + di, b + dk] - from, a + di, b + dk, 0);
            else if (high == 0 || up < 0) break;
            else gentle++;
        }
        return (high, u, v);
    }

    /// <summary>Square metres from which no way leads out: somebody walks, any way round, and steps up what is no higher than <see cref="Steps"/>.</summary>
    private static float Caught(float[,] now, Vector2 middle, float within)
    {
        var half = (int)MathF.Ceiling((within + 1) / Cell);
        var side = 2 * half + 1;
        var (i0, k0) = (Index(middle.X) - half, Index(middle.Y) - half);
        var back = new List<int>?[side * side];
        var free = new bool[side * side];
        Queue<int> next = new();
        void Free(int one)
        {
            if (free[one]) return;
            free[one] = true;
            next.Enqueue(one);
        }
        bool Outside(int a, int b) => Vector2.Distance(new(a * Cell - FakeEarth.Half, b * Cell - FakeEarth.Half), middle) >= within;
        for (var a = 0; a < side; a++)
            for (var b = 0; b < side; b++)
            {
                var (i, k) = (i0 + a, k0 + b);
                var here = a * side + b;
                if (i < 0 || i >= Side || k < 0 || k >= Side || Outside(i, k))
                {
                    Free(here);
                    continue;
                }
                foreach (var (di, dk) in s_ways)
                {
                    var (u, v) = (i + di, k + dk);
                    if (u < 0 || u >= Side || v < 0 || v >= Side) continue;
                    // Up a step: all of it at once, to where it is walked on again.
                    if (Up(now, i, k, di, dk, Steps) is { High: > 0 } step)
                    {
                        if (step.High > Steps) continue;
                        (u, v) = (step.I, step.K);
                    }
                    var (c, d) = (u - i0, v - k0);
                    if (c < 0 || c >= side || d < 0 || d >= side) Free(here);
                    else (back[c * side + d] ??= []).Add(here);
                }
            }
        while (next.TryDequeue(out var one))
            foreach (var from in back[one] ?? []) Free(from);
        return free.Count(static f => !f) * Cell * Cell;
    }

    // ---------------------------------------------------------------------------------------------- what is dug

    private static void Blow(HuntGround ground, HuntFloor floor, HuntScar kind, float x, float z, Vector3 way = default, float size = 0, double over = 0, double then = 1)
    {
        ground.Struck(kind, new(x, 0, z), way, size, over);
        HuntGroundTests.Run(ground, floor, then);
    }

    /// <summary>Her dive with its bowl, and she bursts out of it that way.</summary>
    private static void Dives(HuntGround ground, HuntFloor floor, Vector3 way)
    {
        Blow(ground, floor, HuntScar.Dive, 0, 0, way);
        Blow(ground, floor, HuntScar.Edge, 0, 0, way);
    }

    /// <summary>Her line of fire from where she stands at the bait, that way.</summary>
    private static void Breathes(HuntGround ground, HuntFloor floor, Vector3 way) =>
        Blow(ground, floor, HuntScar.Trench, way.X * HuntStroke.LineFrom, way.Z * HuntStroke.LineFrom, way, HuntStroke.LineTo - HuntStroke.LineFrom, 1.3, 4);

    private static Vector3 Way(float degrees) => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(degrees));

    private static FakeEarth Dug(Action<HuntGround, HuntFloor> digs, ulong seed = 3, string land = "even")
    {
        var earth = HuntGroundTests.Land(land);
        var (floor, ground) = HuntGroundTests.Clearing(earth, seed);
        HuntGroundTests.Run(ground, floor, 3);
        digs(ground, floor);
        return earth;
    }

    private static readonly Dictionary<string, (float Within, Action<HuntGround, HuntFloor>[] Digs)> s_kinds = new()
    {
        ["dive"] = (14, [(g, f) => Dives(g, f, Vector3.UnitZ)]),
        ["pounce"] = (14, [(g, f) => Blow(g, f, HuntScar.Pounce, 0, 0, then: 3)]),
        ["fall"] = (14, [(g, f) => Blow(g, f, HuntScar.Fall, 0, 0, then: 3)]),
        ["small (spit, kick, claw, swipe, lash)"] = (16, [(g, f) =>
        {
            Blow(g, f, HuntScar.Spit, -8, -8);
            Blow(g, f, HuntScar.Kick, -8, 8);
            Blow(g, f, HuntScar.Claw, 8, -8, Vector3.UnitX, 1.1f);
            Blow(g, f, HuntScar.Swipe, 0, -4, Vector3.UnitZ, 14);
            Blow(g, f, HuntScar.Lash, 2, 0, -Vector3.UnitZ, 9.5f);
        }]),
        ["trench"] = (22, [(g, f) => Blow(g, f, HuntScar.Trench, -19, 0, Vector3.UnitX, 38, 1.6, 4)]),
        ["two holes"] = (14, [(g, f) => { Blow(g, f, HuntScar.Pounce, 0, 0); Blow(g, f, HuntScar.Pounce, 3, 0, then: 3); },
            (g, f) => { Blow(g, f, HuntScar.Fall, 0, 0); Blow(g, f, HuntScar.Spit, 2.5f, 1, then: 3); },
            (g, f) => { Dives(g, f, Vector3.UnitZ); Blow(g, f, HuntScar.Pounce, 6, -5, then: 3); }]),
        ["three holes"] = (14, [(g, f) => { Blow(g, f, HuntScar.Pounce, 0, 0); Blow(g, f, HuntScar.Fall, 3, 1); Blow(g, f, HuntScar.Slam, 1, -3, then: 3); },
            (g, f) => { Blow(g, f, HuntScar.Fall, 0, 0); Blow(g, f, HuntScar.Fall, 4, 2); Blow(g, f, HuntScar.Fall, -1, 4, then: 3); }]),
        ["trench across a trench"] = (20, [.. new[] { 90f, 60f, 30f }.Select(static deg => (Action<HuntGround, HuntFloor>)((g, f) =>
        {
            Blow(g, f, HuntScar.Trench, -19, 0, Vector3.UnitX, 38, 1.6, 4);
            var way = Way(90 + deg);
            Blow(g, f, HuntScar.Trench, -way.X * 19, -way.Z * 19, way, 38, 1.6, 4);
        }))]),
        ["dive, then her fire out of it"] = (22, [.. Enumerable.Range(0, 8).Select(static i => (Action<HuntGround, HuntFloor>)((g, f) =>
        {
            var way = Way(45 * i);
            Blow(g, f, HuntScar.Dive, 0, 0, way, then: 0.3);
            Breathes(g, f, way);
        }))]),
        ["fall, then her fire out of it"] = (22, [.. Enumerable.Range(0, 8).Select(static i => (Action<HuntGround, HuntFloor>)((g, f) =>
        {
            Blow(g, f, HuntScar.Fall, 0, 0, then: 0.3);
            Breathes(g, f, Way(45 * i));
        }))]),
        ["pounce, then her fire out of it"] = (22, [.. Enumerable.Range(0, 8).Select(static i => (Action<HuntGround, HuntFloor>)((g, f) =>
        {
            Blow(g, f, HuntScar.Pounce, 0, 0, then: 0.3);
            Breathes(g, f, Way(45 * i));
        }))]),
    };

    public static TheoryData<string> Kinds => [.. s_kinds.Keys];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SomebodyOnFootWalksThroughWhatHerBlowsLeave(string named)
    {
        var (within, digs) = s_kinds[named];
        var found = digs.Select(one => Measure(Dug(one), default, within, 1)).Aggregate(default(Found), static (sum, one) => sum + one);
        var told = found.Told(named);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(Gets(found, 1), told);
    }

    /// <summary>
    /// Nobody is stopped, but for a walk in five hundred and a corner of a square metre or two: whole fights do not go quite alike on every machine. And no wall is higher than her great crater's may be.
    /// </summary>
    private static bool Gets(Found found, float corner) => found.Stopped <= found.Walks / 500 && found.Caught <= corner && found.Wall <= HuntGround.GreatWall + 0.05f;

    /// <summary>The fight of 25 December took 497 blasts. Here are whole fights as long as the ground's own test has them.</summary>
    [Theory]
    [InlineData("even", 1ul)]
    [InlineData("even", 2ul)]
    [InlineData("even", 3ul)]
    [InlineData("rolls", 1ul)]
    [InlineData("rolls", 2ul)]
    public void SomebodyOnFootWalksThroughWhatAWholeFightLeaves(string land, ulong seed)
    {
        var earth = HuntGroundTests.Land(land);
        var fight = HuntReviewTests.Fights(seed, 240, 1 / 30.0, earth, () => [HuntReviewTests.Keeps(21, 0, 9), HuntReviewTests.Circles(22, 9), HuntReviewTests.Keeps(23, -4, -9), HuntReviewTests.Circles(24, 16)]);
        var ground = fight.Hunt.Mind.Scarred!;
        var middle = fight.Hunt.Floor!.Middle;
        var found = Measure(earth, new(middle.X, middle.Z), 28, 1.5f);
        var count = ground.Count;
        var told = found.Told($"fight {land} {seed}, {count.Started} blasts, {count.Heaps} heaps, {fight.Hunt.Clock - fight.Began:0} s, longest step {ground.Longest:0.0} ms") + $"; left out: {ground.LeftOut()}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(Gets(found, 2), told);
    }
}
