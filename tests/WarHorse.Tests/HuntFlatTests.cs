// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The game's cells as a box of them, made from a field of heights. Places are metres from the bait.</summary>
internal sealed class FlatCells : IHuntCells
{
    internal const float Cell = 0.5f;
    private const int Side = 200, Tall = 64;
    private readonly Voxel[] _all = new Voxel[Side * Tall * Side];

    internal FlatCells(Func<float, float, float> high)
    {
        for (var z = 0; z < Side; z++)
            for (var x = 0; x < Side; x++)
            {
                var h = high(Middle(x, Corner.X), Middle(z, Corner.Z));
                for (var y = 0; y < Tall; y++)
                {
                    var fill = (byte)Math.Clamp((int)MathF.Round((h - (Corner.Y + y * Cell)) / Cell * 255), 0, 255);
                    if (fill > 0) _all[Index(x, y, z)] = Voxel.Of(1, fill);
                }
            }
    }

    public Vector3 Corner => new(-50, -16, -50);
    internal Action<Vector3, float>? OnRise;
    public void Raised(Vector3 at, float radius) => OnRise?.Invoke(at, radius);
    internal int Writes { get; private set; }
    /// <summary>The most cells one step has had written, and all of them: the test says when a step begins.</summary>
    internal int InStep { get; set; }
    internal int MostInStep { get; private set; }

    private static float Middle(int i, float corner) => corner + (i + 0.5f) * Cell;
    private static int Index(int x, int y, int z) => (z * Tall + y) * Side + x;
    private static int Column(float at, float corner) => (int)MathF.Floor((at - corner) / Cell);

    public bool Read(CellBox box, Span<Voxel> into)
    {
        for (var z = 0; z < box.SizeZ; z++)
            for (var y = 0; y < box.SizeY; y++)
                for (var x = 0; x < box.SizeX; x++) into[x + box.SizeX * (y + box.SizeY * z)] = _all[Index(box.X + x, box.Y + y, box.Z + z)];
        return true;
    }

    public bool Write(CellBox box, ReadOnlySpan<Voxel> cells, ReadOnlySpan<bool> mask)
    {
        Writes++;
        for (var z = 0; z < box.SizeZ; z++)
            for (var y = 0; y < box.SizeY; y++)
                for (var x = 0; x < box.SizeX; x++)
                {
                    var i = x + box.SizeX * (y + box.SizeY * z);
                    if (!mask[i]) continue;
                    _all[Index(box.X + x, box.Y + y, box.Z + z)] = cells[i];
                    InStep++;
                }
        MostInStep = Math.Max(MostInStep, InStep);
        return true;
    }

    /// <summary>How high the ground of the column there is: the top of the highest cell that holds anything.</summary>
    internal float High(float x, float z)
    {
        var (i, k) = (Column(x, Corner.X), Column(z, Corner.Z));
        for (var y = Tall - 1; y >= 0; y--)
            if (_all[Index(i, y, k)] is { IsAir: false } cell) return Corner.Y + (y + cell.Fill / 255f) * Cell;
        return Corner.Y;
    }

    internal Voxel At(float x, float y, float z) => _all[Index(Column(x, Corner.X), Column(y, Corner.Y), Column(z, Corner.Z))];
    internal void Puts(float x, float y, float z, Voxel cell) => _all[Index(Column(x, Corner.X), Column(y, Corner.Y), Column(z, Corner.Z))] = cell;
}

/// <summary>The running game as far as her storm's floor asks it anything.</summary>
internal sealed class FlatWorld : IHuntGroundWorld
{
    internal Func<Vector3, OwnLand> Land { get; set; } = static _ => OwnLand.Wild;
    internal Func<Vector3, bool> Wet { get; set; } = static _ => false;
    internal List<(EntityId Who, Vector3 To)> Put { get; } = [];
    float? IHuntGroundWorld.Ground(Vector3 at) => null;
    OwnLand IHuntGroundWorld.Whose(Vector3 at, float radius, HuntDig? place) => Land(at);
    bool? IHuntGroundWorld.Water(Vector3 at) => Wet(at);
    bool? IHuntGroundWorld.Deadly(Vector3 feet) => false;
    void IHuntGroundWorld.Digs(in HuntDig dig, Action<bool> changed) => changed(false);
    void IHuntGroundWorld.Lifts(EntityId who, Vector3 to) => Put.Add((who, to));
}

/// <summary>Her storm lays the ground flat (out/dragon/rage/FLAT.md).</summary>
public sealed class HuntFlatTests(ITestOutputHelper output)
{
    private const double Step = 1 / 30.0;
    private static readonly EntityId s_stands = new(7), s_runs = new(8);
    private static string M(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static float Hole(float x, float z, float cx, float cz, float radius, float deep)
    {
        var far = ((x - cx) * (x - cx) + (z - cz) * (z - cz)) / (radius * radius);
        return far < 1 ? -deep * (1 - far) : 0;
    }

    private static float Trench(float x, float z, Vector2 from, Vector2 to)
    {
        var (p, along) = (new Vector2(x, z), to - from);
        var t = Math.Clamp(Vector2.Dot(p - from, along) / along.LengthSquared(), 0, 1);
        var far = (p - (from + along * t)).LengthSquared() / 6.25f;
        return far < 1 ? -1.1f * (1 - far) : 0;
    }

    /// <summary>What a fight leaves: her dive's crater, the holes of her leaps and slams, two lines of her fire and thrown earth.</summary>
    private static float Torn(float x, float z, float land)
    {
        var high = land + Hole(x, z, 11, -9, 7, 3) + Hole(x, z, -12, -6, 3, 1.6f) + Hole(x, z, -4, 13, 2.5f, 1.4f) + Hole(x, z, 3, 4, 2, 1.2f) + Hole(x, z, -15, 11, 3.5f, 1.6f)
            + Trench(x, z, new(-20, 2), new(6, 7)) + Trench(x, z, new(-1, -19), new(2, -3));
        foreach (var (hx, hz) in ((float, float)[])[(19, -9), (10, -18), (-7, -9), (1, 17), (-19, 7), (6, 9)]) high -= Hole(x, z, hx, hz, 4.4f, 1.25f);
        return high;
    }

    private static readonly (string Name, Func<float, float, float> Land)[] s_floors =
    [
        ("a level meadow", static (_, _) => 0),
        ("a slope of 8 degrees", static (x, z) => (x * 0.8f + z * 0.6f) * MathF.Tan(8 * MathF.PI / 180)),
        ("humps of 1.6 m", static (x, z) => 0.8f * MathF.Sin(x / 5) * MathF.Cos(z / 6)),
    ];

    private static (HuntFlat Flat, FlatCells Cells, FlatWorld World) Begins(Func<float, float, float> land, Func<float, float, float>? torn = null, Vector3[]? posts = null)
    {
        var cells = new FlatCells(torn ?? ((x, z) => Torn(x, z, land(x, z))));
        var world = new FlatWorld();
        return (new(cells, world, at => land(at.X, at.Z), default, posts ?? []), cells, world);
    }

    /// <summary>From her sign to the end of it, a thirtieth of a second at a time.</summary>
    private static void Storms(HuntFlat flat, FlatCells cells, Func<double, IReadOnlyList<HuntBody>>? bodies = null, double stops = double.PositiveInfinity)
    {
        for (var t = -StormCourse.Sign; !flat.Done; t += Step)
        {
            Assert.True(t < 30, $"not done after {t:0.0} s");
            if (t >= stops) flat.Stops(stops);
            cells.InStep = 0;
            flat.Step(t, bodies?.Invoke(t) ?? []);
        }
    }

    /// <summary>The columns out to the ring she pushes them into, a half metre apart.</summary>
    private static IEnumerable<Vector2> Inside(float far)
    {
        for (var x = -far + 0.25f; x < far; x += 0.5f)
            for (var z = -far + 0.25f; z < far; z += 0.5f)
                if (x * x + z * z <= far * far) yield return new(x, z);
    }

    /// <summary>The plane that fits those heights best: east, north and in the middle.</summary>
    private static (float East, float North, float Middle) Plane(Func<float, float, float> high)
    {
        double n = 0, h = 0, xx = 0, zz = 0, xh = 0, zh = 0;
        foreach (var at in Inside(HuntFlat.Wide))
        {
            var y = high(at.X, at.Y);
            (n, h, xx, zz, xh, zh) = (n + 1, h + y, xx + at.X * at.X, zz + at.Y * at.Y, xh + at.X * y, zh + at.Y * y);
        }
        return ((float)(xh / xx), (float)(zh / zz), (float)(h / n));
    }

    private static float Stepped(Func<float, float, float> high, float far)
    {
        var most = 0f;
        foreach (var at in Inside(far))
        {
            var here = high(at.X, at.Y);
            most = Math.Max(most, Math.Max(Math.Abs(high(at.X + 0.5f, at.Y) - here), Math.Abs(high(at.X, at.Y + 0.5f) - here)));
        }
        return most;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ATornFloorIsOneEvenFloorWhenHerStormIsOver(int which)
    {
        var (name, land) = s_floors[which];
        var (flat, cells, _) = Begins(land);
        var before = new FlatCells((x, z) => Torn(x, z, land(x, z)));
        Storms(flat, cells);

        var plane = Plane(cells.High);
        float Off(Func<float, float, float> high, Vector2 at) => high(at.X, at.Y) - (plane.Middle + plane.East * at.X + plane.North * at.Y);
        var (was, now) = (Inside(HuntFlat.Wide).Max(at => Math.Abs(Off(before.High, at))), Inside(HuntFlat.Wide).Max(at => Math.Abs(Off(cells.High, at))));
        var (spread, stays) = (Inside(HuntFlat.Wide).Max(at => Off(before.High, at)) - Inside(HuntFlat.Wide).Min(at => Off(before.High, at)),
            Inside(HuntFlat.Wide).Max(at => Off(cells.High, at)) - Inside(HuntFlat.Wide).Min(at => Off(cells.High, at)));
        var (steps, step) = (Stepped(before.High, HuntFlat.Far + 1), Stepped(cells.High, HuntFlat.Far + 1));
        var leans = MathF.Atan(MathF.Sqrt(plane.East * plane.East + plane.North * plane.North)) * 180 / MathF.PI;
        var (writes, changed, refused) = flat.Written;
        output.WriteLine($"{name}: off one plane inside {HuntFlat.Wide} m {M(was)} m before, {M(now)} m after; lowest to highest {M(spread)} and {M(stays)} m; the highest step between cells {M(steps)} and {M(step)} m; it leans {M(leans)} degrees; "
            + $"{changed} cells in {writes} writes, {cells.MostInStep} in the fullest step; longest step {M(flat.Longest)} ms; done {M(flat.Ended)} s into the storm");

        Assert.True(was > 2, $"the floor wasn't torn: {M(was)}");
        // A cell within 3 cm of where it belongs is left as it is.
        Assert.True(now < 0.05f, $"not even: {M(now)} m off its plane");
        Assert.True(leans <= 6.05f, $"it leans {M(leans)} degrees");
        Assert.True(step <= HuntFlat.Steep + 0.01f, $"a step of {M(step)} m");
        Assert.Equal((0, 0), (refused, flat.Owing));
        Assert.True(flat.Ended < StormCourse.Over + 3, $"done only {M(flat.Ended)} s into the storm");
        // Nothing farther cut or filled than it may be, and beyond its edge all is as it was.
        foreach (var at in Inside(HuntFlat.Far + 8))
        {
            var moved = cells.High(at.X, at.Y) - before.High(at.X, at.Y);
            Assert.True(Math.Abs(moved) <= HuntFlat.Most + 0.01f, $"{M(moved)} m at {at}");
            if (at.Length() > HuntFlat.Far + 1) Assert.True(Math.Abs(moved) < 0.01f, $"beyond the edge: {M(moved)} m at {at}");
        }
    }

    /// <summary>Each beat of her wings is a wave: after the first of them the floor is a sixth of the way there, and behind no wave is there a wall.</summary>
    [Fact]
    public void ItComesWaveByWaveAndNeverLeavesAWall()
    {
        var (flat, cells, _) = Begins(static (_, _) => 0);
        var before = new FlatCells((x, z) => Torn(x, z, 0));
        var walls = Stepped(before.High, HuntFlat.Far);
        List<float> deep = [];
        var next = 0;
        for (var t = -StormCourse.Sign; !flat.Done; t += Step)
        {
            cells.InStep = 0;
            flat.Step(t, []);
            Assert.True(t < 30);
            if (next >= HuntFlat.Waves || t < StormCourse.Pushes[next] + HuntFlat.Far / StormCourse.FrontRuns + 0.2) continue;
            next++;
            deep.Add(cells.High(11, -9));
            Assert.True(Stepped(cells.High, HuntFlat.Far) <= walls + 0.02f, $"a wall after wave {next}: {M(Stepped(cells.High, HuntFlat.Far))} m");
        }
        output.WriteLine($"the bottom of her crater after each wave: {string.Join(", ", deep.Select(d => M(d)))} m; it was {M(before.High(11, -9))}");
        Assert.Equal(HuntFlat.Waves, deep.Count);
        Assert.Equal(deep, deep.Order().ToList());
        for (var i = 1; i < deep.Count; i++) Assert.InRange(deep[i] - deep[i - 1], 0.3f, HuntFlat.Most / HuntFlat.Waves + 0.05f);
    }

    [Fact]
    public void WhoStandsInAHoleIsPutOnTopOnceAndWhoRunsNeverIsAndNobodyIsEverInTheGround()
    {
        var (flat, cells, world) = Begins(static (_, _) => 0);
        // One stands still at the bottom of her crater; the other runs round the middle, through craters, trenches and heaps.
        var stands = new Vector3(11, cells.High(11, -9), -9);
        double deepest = 0, asleep = stands.Y;
        var (holds, ran) = (0, 0);
        IReadOnlyList<HuntBody> Bodies(double t)
        {
            if (world.Put.LastOrDefault(p => p.Who == s_stands) is { Who.IsNone: false } put) stands = put.To;
            var angle = (float)(t * 5 / 14);
            var runs = new Vector3(14 * MathF.Cos(angle), 0, 14 * MathF.Sin(angle));
            runs.Y = cells.High(runs.X, runs.Z);
            // Nobody is ever in the ground: it never rises over their feet.
            foreach (var feet in (Vector3[])[stands, runs])
            {
                var over = cells.High(feet.X, feet.Z) - feet.Y;
                deepest = Math.Max(deepest, over);
            }
            ran++;
            if (flat.Owing > 0) holds++;
            return [new(s_stands, stands), new(s_runs, runs)];
        }
        Storms(flat, cells, Bodies);
        var lifted = world.Put.GroupBy(p => p.Who).ToDictionary(g => g.Key, g => g.Count());
        output.WriteLine($"put on top: who stood still {lifted.GetValueOrDefault(s_stands)} times (from {M(asleep)} to {M(stands.Y)} m), who ran {lifted.GetValueOrDefault(s_runs)} times; "
            + $"the ground was at most {M(deepest)} m over anybody's feet; {flat.Owing} squares left; done {M(flat.Ended)} s into the storm; longest step {M(flat.Longest)} ms");
        Assert.Equal(1, lifted.GetValueOrDefault(s_stands));
        Assert.Equal(0, lifted.GetValueOrDefault(s_runs));
        Assert.True(deepest <= 0.11, $"somebody was {M(deepest)} m in the ground");
        Assert.Equal(0, flat.Owing);
        Assert.InRange(stands.Y, -0.3f, 0.4f);
        Assert.InRange(cells.High(11, -9) - stands.Y, -0.2f, 0.05f);
    }

    /// <summary>Whoever stays in a hole that the last wave didn't get to is let be if nothing can put them somewhere: never buried.</summary>
    [Fact]
    public void WhoCannotBeMovedIsNotBuried()
    {
        var (flat, cells, world) = Begins(static (_, _) => 0);
        var feet = new Vector3(11, cells.High(11, -9), -9);
        Storms(flat, cells, _ => [new(s_stands, feet)]);
        Assert.Single(world.Put);
        Assert.InRange(cells.High(11, -9) - feet.Y, -0.01f, 0.05f);
        Assert.True(flat.Owing > 0);
        // Round them it can be walked out: no step higher than 0.4 m, but where the old ground already had one.
        var before = new FlatCells((x, z) => Torn(x, z, 0));
        foreach (var at in Inside(HuntFlat.Wide))
        {
            if ((at - new Vector2(11, -9)).Length() >= 8) continue;
            var (now, was) = (Math.Abs(cells.High(at.X + 0.5f, at.Y) - cells.High(at.X, at.Y)), Math.Abs(before.High(at.X + 0.5f, at.Y) - before.High(at.X, at.Y)));
            Assert.True(now <= Math.Max(0.4f, was) + 0.01f, $"a step of {M(now)} m at {at}, {M(was)} m before");
        }
    }

    /// <summary>No farther than three metres is anything filled: a deeper hole is left that much shallower, and can be walked out of.</summary>
    [Fact]
    public void AHoleDeeperThanThreeMetresIsFilledThreeMetres()
    {
        var (flat, cells, _) = Begins(static (_, _) => 0, static (x, z) => Hole(x, z, 8, 3, 8, 4.5f));
        Storms(flat, cells);
        output.WriteLine($"a hole of 4.5 m: {M(cells.High(8, 3))} m after, the highest step {M(Stepped(cells.High, HuntFlat.Wide))} m");
        Assert.InRange(cells.High(8, 3), -1.6f, -1.45f);
        Assert.True(Stepped(cells.High, HuntFlat.Wide) <= HuntFlat.Steep + 0.01f);
    }

    /// <summary>Who is in the middle of a jump as her wings stop doesn't stand on what is to go: down in their hole again, they are put on the floor.</summary>
    [Fact]
    public void WhoJumpsAsHerWingsStopIsStillPutOnTheFloor()
    {
        var (flat, cells, world) = Begins(static (_, _) => 0);
        // In a hole of 1.2 m; the jump goes higher than the floor will be.
        var stands = new Vector3(3, cells.High(3, 4), 4);
        Storms(flat, cells, t =>
        {
            if (world.Put is [var put, ..]) stands = put.To;
            var up = world.Put.Count == 0 && t > StormCourse.Over - 1 && t < StormCourse.Over ? 1.6f : 0;
            return [new(s_stands, stands + new Vector3(0, up, 0))];
        });
        Assert.Single(world.Put);
        Assert.Equal(0, flat.Owing);
    }

    /// <summary>Who only stands on a heap is let down with it at the end, and isn't moved.</summary>
    [Fact]
    public void WhoStandsOnAHeapIsLetDownAtTheEnd()
    {
        var (flat, cells, world) = Begins(static (_, _) => 0);
        var heap = cells.High(19, -9);
        var feet = new Vector3(19, heap, -9);
        Storms(flat, cells, _ =>
        {
            // The game lets them down as the ground goes.
            feet.Y = MathF.Min(feet.Y, cells.High(19, -9));
            return [new(s_stands, feet)];
        });
        Assert.Empty(world.Put);
        Assert.Equal(0, flat.Owing);
        Assert.True(heap - cells.High(19, -9) > 0.8f, $"the heap stayed: {M(cells.High(19, -9))}");
    }

    [Fact]
    public void WhatIsBuiltOrWetOrSomebodyElsesOrAPostStaysAndSoDoesTheEdgeOfACliff()
    {
        // A drop of five metres runs through the far side, a base lies to the west, a pool to the south, two cells of a wall stand in a crater and a post to the north.
        static float Land(float x, float z) => x < -16 ? -5 : 0;
        var (flat, cells, world) = Begins(Land, posts: [new(0, 0, 18)]);
        world.Land = static at => at.Z < -16 ? OwnLand.Theirs : OwnLand.Wild;
        world.Wet = static at => at.X > 16 && Math.Abs(at.Z) < 4;
        cells.Puts(3, -1.75f, 4, Voxel.Of(155));
        cells.Puts(3, -1.25f, 4, Voxel.Of(155));
        var before = new FlatCells((x, z) => Torn(x, z, Land(x, z)));
        Storms(flat, cells);

        void Stays(float x, float z, string what) => Assert.True(Math.Abs(cells.High(x, z) - before.High(x, z)) < 0.01f, $"{what} at {x} {z}: {M(before.High(x, z))} to {M(cells.High(x, z))}");
        foreach (var x in (float[])[-10, -2, 5, 10])
            for (var z = -24f; z < -18; z += 0.5f) Stays(x, z, "somebody's base");
        for (var x = 18f; x < 22; x += 0.5f) Stays(x, 1, "the pool");
        for (var z = -10f; z < 10; z += 0.5f)
        {
            Stays(-15.75f, z, "the cliff's edge");
            Stays(-16.25f, z, "the cliff's foot");
        }
        Stays(0.25f, 18.25f, "a post");
        // Behind the thrower, where one stands, and a little beyond.
        foreach (var z in (float[])[16.75f, 16.25f]) Stays(0.25f, z, "behind a post");
        Stays(0.75f, 16.25f, "behind a post, to its side");
        Assert.Equal((155, 155), (cells.At(3, -1.75f, 4).Material, cells.At(3, -1.25f, 4).Material));
        // And what is none of these is flat: the crater, though two cells of a wall stand in the ground.
        Assert.InRange(cells.High(11, -9), -0.3f, 0.3f);
    }

    [Fact]
    public void StruckDownHerWavesStopAndTheFloorStaysSmoothedAsFarAsItGot()
    {
        var (flat, cells, _) = Begins(static (_, _) => 0);
        var deep = cells.High(11, -9);
        // Between her second and her third beat.
        Storms(flat, cells, stops: (StormCourse.Pushes[1] + StormCourse.Pushes[2]) / 2);
        output.WriteLine($"struck down after two beats: her crater from {M(deep)} to {M(cells.High(11, -9))} m");
        Assert.InRange(cells.High(11, -9), deep + 0.6f, deep + 1.2f);
        Assert.Equal(0, flat.Owing);

        var (early, ground, _) = Begins(static (_, _) => 0);
        Storms(early, ground, stops: -0.5);
        Assert.Equal((0, 0), (early.Written.Writes, ground.Writes));
    }

    // ------------------------------------------------------------------------------------------------ in a fight

    [Fact]
    public void HerFirstGustBlowsOutThePoolsOfFireOnTheGroundSheLays()
    {
        var earth = new FakeEarth();
        var (hunt, _) = HuntAirTests.Up(1, 2, earth: earth);
        hunt.Until(h => h.Signs.Any(s => s.Sign.What == DragonDoes.Storm), 90);
        var under = hunt.Signs.First(s => s.Sign.What == DragonDoes.Storm).Sign.At;
        var (near, far) = (under + new Vector3(12, 0, -9), under + new Vector3(HuntFlat.Far + 5, 0, 0));
        hunt.Mind.Kindles(near, 30, 3, HuntBlow.Spit);
        hunt.Mind.Kindles(far, 30, 3, HuntBlow.Spit);
        // Until her wings strike they burn on.
        hunt.Until(h => h.Mind.InTheStorm >= StormCourse.Pushes[0] - 0.2, 30);
        Assert.Contains(near, hunt.Mind.PoolsAt);
        Assert.DoesNotContain(hunt.Signs, s => s.Sign.What == DragonDoes.Douses);
        hunt.Until(h => h.Mind.InTheStorm >= StormCourse.Pushes[0] + 0.2, 30);
        Assert.DoesNotContain(near, hunt.Mind.PoolsAt);
        Assert.Contains(far, hunt.Mind.PoolsAt);
        var says = Assert.Single(hunt.Signs, s => s.Sign.What == DragonDoes.Douses).Sign;
        Assert.Equal((under, HuntFlat.Far), (says.At, says.Reach));
    }

    /// <summary>The fake hunt's ground as cells: what is written there is its ground from then on.</summary>
    private sealed class EarthCells(FakeEarth earth) : IHuntCells
    {
        public Vector3 Corner => new(0, 0, 0);
        private static float Middle(int cell) => (cell + 0.5f) * 0.5f;

        public bool Read(CellBox box, Span<Voxel> into)
        {
            for (var z = 0; z < box.SizeZ; z++)
                for (var x = 0; x < box.SizeX; x++)
                {
                    var high = earth.High(Middle(box.X + x), Middle(box.Z + z));
                    for (var y = 0; y < box.SizeY; y++)
                    {
                        var fill = (byte)Math.Clamp((int)MathF.Round((high / 0.5f - (box.Y + y)) * 255), 0, 255);
                        into[x + box.SizeX * (y + box.SizeY * z)] = fill > 0 ? Voxel.Of(1, fill) : Voxel.Air;
                    }
                }
            return true;
        }

        public bool Write(CellBox box, ReadOnlySpan<Voxel> cells, ReadOnlySpan<bool> mask)
        {
            var column = new float[box.SizeY + 1];
            for (var z = 0; z < box.SizeZ; z++)
                for (var x = 0; x < box.SizeX; x++)
                {
                    var (cx, cz) = (Middle(box.X + x), Middle(box.Z + z));
                    var high = earth.High(cx, cz);
                    var changed = false;
                    var top = float.NaN;
                    for (var y = box.SizeY - 1; y >= 0; y--)
                    {
                        var i = x + box.SizeX * (y + box.SizeY * z);
                        var fill = mask[i] ? cells[i].Fill : (byte)Math.Clamp((int)MathF.Round((high / 0.5f - (box.Y + y)) * 255), 0, 255);
                        changed |= mask[i];
                        if (float.IsNaN(top) && fill > 0) top = (box.Y + y + fill / 255f) * 0.5f;
                    }
                    if (!changed) continue;
                    // All of this box's layers gone: it is as low as their lowest.
                    if (float.IsNaN(top)) top = box.Y * 0.5f;
                    foreach (var dx in (float[])[-0.125f, 0.125f])
                        foreach (var dz in (float[])[-0.125f, 0.125f]) earth.Sets(cx + dx, cz + dz, top);
                }
            return true;
        }
    }

    [Theory]
    [InlineData(1ul)]
    [InlineData(2ul)]
    [InlineData(3ul)]
    public void InAFightHerStormLaysTheFloorAndTheFightGoesByIt(ulong seed)
    {
        var earth = new FakeEarth();
        earth.Voxels = new EarthCells(earth);
        var (hunt, _) = HuntAirTests.Up(seed, 2, earth: earth);
        hunt.Until(h => h.Mind.Course.From > 0 && h.Signs.Any(s => s.Sign.What == DragonDoes.Storm), 90);
        var under = hunt.Signs.First(s => s.Sign.What == DragonDoes.Storm).Sign.At;
        // What her fight so far has torn there, and more beside: three holes under where she hangs.
        foreach (var (x, z) in ((float, float)[])[(9, 5), (-11, -4), (4, -13)]) earth.Rises(new(under.X + x, under.Z + z), 3, -1.5f);
        // The game's people stand on the ground they are on, and whoever is put somewhere is there: the fake's don't fall by themselves.
        bool Falls(FakeHunt h)
        {
            foreach (var (who, visitor) in h.Hunters.ToArray())
            {
                var (at, put) = (visitor.At, earth.Lifted.LastOrDefault(l => l.Who == who));
                h.Put(who, at with { Y = put.Who.IsNone ? earth.High(at.X, at.Z) : Math.Max(put.To.Y - 0.05f, earth.High(at.X, at.Z)) });
            }
            return h.Mind.Laid is not null;
        }
        var torn = Inside(HuntFlat.Wide).Count(at => Math.Abs(earth.High(under.X + at.X, under.Z + at.Y) - earth.Was(under.X + at.X, under.Z + at.Y)) > 0.3f);
        hunt.Until(Falls, 40);
        var flat = hunt.Mind.Laid!;
        var rough = flat.Columns().Max(c => Math.Abs(c.Now - c.To));
        output.WriteLine($"seed {seed}: {torn} columns were torn; {flat.Written.Cells} cells in {flat.Written.Writes} writes; {flat.Owing} squares left, {flat.Lifted} put on top; off what was wanted {M(rough)} m at most; longest step {M(flat.Longest)} ms; "
            + hunt.Log.Last(l => l.Line.StartsWith("her storm has laid", StringComparison.Ordinal)).Line);
        Assert.True(torn > 100);
        Assert.True(flat.Written.Cells > 1000);
        // What grows and stands there goes with the first wave.
        Assert.Contains((under, HuntFlat.Wide, false), earth.Broke);
        // The fight knows the new ground: where it was laid nothing counts as a hole any more.
        var scars = hunt.Mind.Scarred!;
        foreach (var (x, z) in ((float, float)[])[(9, 5), (-11, -4), (4, -13)])
        {
            var at = new Vector3(under.X + x, under.Y, under.Z + z);
            if (flat.Made(at) is not { } made) continue;
            Assert.InRange(scars.Now(at)!.Value - made, -0.35f, 0.35f);
            Assert.InRange(scars.First(at)!.Value - made, -0.35f, 0.35f);
        }
        // And the fight goes on on it, to her coming down.
        hunt.Until(HuntStage.Loose, 120);
    }
}
