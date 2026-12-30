// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Ground as a field of heights that the blasts really take balls out of, as the game takes its cells. Places are metres from the bait.</summary>
internal sealed class FakeEarth : IHuntGroundWorld, IHuntPlace
{
    internal const float Cell = 0.25f, Half = 52;
    private const int Side = (int)(2 * Half / Cell) + 1;
    private readonly float[,] _now = new float[Side, Side], _was = new float[Side, Side];
    private readonly List<(HuntDig Dig, Action<bool> Changed)> _sent = [];

    /// <param name="land">How high the land is, x and z metres from the bait.</param>
    internal FakeEarth(Func<float, float, float>? land = null)
    {
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++) _now[i, k] = _was[i, k] = land?.Invoke(i * Cell - Half, k * Cell - Half) ?? 0;
    }

    internal List<HuntDig> Dug { get; } = [];
    internal List<HuntGroundMoment> Shown { get; } = [];
    internal List<(Vector3 At, float Radius, bool Burnt)> Broke { get; } = [];
    internal HashSet<EntityId> Fallen { get; } = [];
    /// <summary>Set for a place: what is there.</summary>
    internal Func<Vector3, OwnLand> Land { get; set; } = static _ => OwnLand.Wild;
    internal Func<Vector3, bool> Wet { get; set; } = static _ => false;
    internal Func<Vector3, bool> Shroud { get; set; } = static _ => false;
    internal bool Refuses { get; set; }
    /// <summary>So many seconds after the game has said that it did something its ground shows it.</summary>
    internal double Follows { get; set; }
    private readonly List<(HuntDig Dig, double Left)> _follows = [];
    /// <summary>Milliseconds the ground may take in a step. 0: each step is used up before it has begun.</summary>
    public double StepMs { get; set; } = double.PositiveInfinity;
    /// <summary>Somebody else digs there, or fills it up: so much higher everywhere so far round.</summary>
    internal void Rises(Vector2 at, float radius, float by)
    {
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++)
                if (new Vector2(i * Cell - Half - at.X, k * Cell - Half - at.Y).Length() < radius) _now[i, k] += by;
    }
    public FireDestroys Destroys { get; set; } = FireDestroys.WildAndRuins;

    internal float High(float x, float z) => At(_now, x, z);
    internal float Was(float x, float z) => At(_was, x, z);

    private static float At(float[,] of, float x, float z)
    {
        var (i, k) = (Math.Clamp((int)MathF.Round((x + Half) / Cell), 0, Side - 1), Math.Clamp((int)MathF.Round((z + Half) / Cell), 0, Side - 1));
        return of[i, k];
    }

    float? IHuntGroundWorld.Ground(Vector3 at) => High(at.X, at.Z);
    /// <summary>Set: her storm can lay it flat (<see cref="EarthCells"/>).</summary>
    internal IHuntCells? Voxels { get; set; }
    IHuntCells? IHuntGroundWorld.Voxels => Voxels;
    /// <summary>The ground of one square of the grid is so high from now on.</summary>
    internal void Sets(float x, float z, float high)
    {
        var (i, k) = ((int)MathF.Round((x + Half) / Cell), (int)MathF.Round((z + Half) / Cell));
        if (i >= 0 && k >= 0 && i < Side && k < Side) _now[i, k] = high;
    }
    /// <summary>And so far round it, if that matters.</summary>
    internal Func<Vector3, float, OwnLand>? Wide { get; set; }
    OwnLand IHuntGroundWorld.Whose(Vector3 at, float radius, HuntDig? place) => Wide?.Invoke(at, radius) ?? Land(at);
    bool? IHuntGroundWorld.Water(Vector3 at) => Wet(at);
    /// <summary>Where a chest, an altar or a villager stands.</summary>
    internal List<Vector3> Chests { get; } = [];
    bool IHuntGroundWorld.Precious(Vector3 at, float within) => Chests.Exists(c => (c - at).Length() < within);
    bool? IHuntGroundWorld.Deadly(Vector3 feet) => Shroud(feet);
    /// <summary>A busy server: it does what it is asked for only so many seconds later.</summary>
    internal double Answers { get; set; }
    private readonly List<(Action Does, double Left)> _asked = [];
    void IHuntGroundWorld.Digs(in HuntDig dig, Action<bool> changed)
    {
        var one = dig;
        if (Answers > 0) _asked.Add((() => _sent.Add((one, changed)), Answers));
        else _sent.Add((one, changed));
    }
    /// <summary>Set: no bowl comes, as if the game had said no to it.</summary>
    internal bool NoBowls { get; set; }
    internal List<HuntDig> Cut { get; } = [];
    void IHuntGroundWorld.Bowls(in HuntDig dig, Func<Vector3, float?> was, Action<bool> changed)
    {
        Cut.Add(dig);
        var one = dig;
        if (Answers > 0) _asked.Add((() => _bowls.Add((one, was, changed)), Answers));
        else _bowls.Add((one, was, changed));
    }

    private readonly List<(HuntDig Dig, Func<Vector3, float?> Was, Action<bool> Changed)> _bowls = [];

    /// <summary>The game cuts it in the step after, too.</summary>
    private void Cuts(HuntDig dig, Func<Vector3, float?> was, Action<bool> changed)
    {
        if (NoBowls || Refuses)
        {
            changed(false);
            return;
        }
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++)
            {
                var at = new Vector3(i * Cell - Half, 0, k * Cell - Half);
                if (was(at) is { } land && dig.Floor(land, at) is { } floor) _now[i, k] = Math.Min(_now[i, k], floor);
            }
        changed(true);
    }
    internal Action<Vector3, float, double, bool>? OnBreaks { get; set; }
    internal Action<double>? OnStep { get; set; }
    void IHuntGroundWorld.Breaks(Vector3 at, float radius, double after, bool burnt, bool wildOnly)
    {
        Broke.Add((at, radius, burnt));
        OnBreaks?.Invoke(at, radius, after, burnt);
    }
    void IHuntGroundWorld.Shows(in HuntGroundMoment moment) => Shown.Add(moment);
    internal List<(EntityId Who, Vector3 To)> Lifted { get; } = [];
    void IHuntGroundWorld.Lifts(EntityId who, Vector3 to) => Lifted.Add((who, to));
    IReadOnlyList<EntityId> IHuntGroundWorld.Gone()
    {
        var gone = Fallen.ToList();
        Fallen.Clear();
        return gone;
    }

    /// <summary>The game takes the ball in the step after.</summary>
    void IHuntGroundWorld.Step(double seconds)
    {
        OnStep?.Invoke(seconds);
        foreach (var asked in _asked.ToArray())
        {
            _asked.Remove(asked);
            if (asked.Left > seconds) _asked.Add((asked.Does, asked.Left - seconds));
            else asked.Does();
        }
        foreach (var bowl in _bowls.ToArray())
        {
            _bowls.Remove(bowl);
            Cuts(bowl.Dig, bowl.Was, bowl.Changed);
        }
        foreach (var (dig, left) in _follows.ToArray())
        {
            _follows.Remove((dig, left));
            if (left > seconds) _follows.Add((dig, left - seconds));
            else if (dig.Heap) Lays(dig);
            else Takes(dig);
        }
        foreach (var (dig, changed) in _sent.ToArray())
        {
            _sent.Remove((dig, changed));
            if (Refuses)
            {
                changed(false);
                continue;
            }
            Dug.Add(dig);
            if (Follows > 0 && !dig.Paint)
            {
                _follows.Add((dig, Follows));
                changed(true);
                continue;
            }
            var had = Watches < 9 && !dig.Paint ? Wall(dig.At, dig.Radius + 3).High : 0;
            if (dig.Heap) Lays(dig);
            else if (!dig.Paint) Takes(dig);
            if (Watches < 9 && !dig.Paint && Wall(dig.At, dig.Radius + 3) is var has && has.High > Watches && has.High > had + 0.01f)
                Walled.Add($"{Dug.Count}. {(dig.Heap ? "heap" : "ball")} r {dig.Radius:0.00} {dig.At:0.00}: {had:0.00} to {has.High:0.00} at {has.At:0.0}, was {Was(has.At.X, has.At.Y):0.00} is {High(has.At.X, has.At.Y):0.00}");
            changed(true);
        }
    }

    /// <summary>What each blast has really taken off the middle of its place.</summary>
    internal List<(float Radius, float By, string Why)> Lowered { get; } = [];

    private void Takes(HuntDig dig)
    {
        var had = High(dig.At.X, dig.At.Z);
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++)
            {
                var (x, z) = (i * Cell - Half - dig.At.X, k * Cell - Half - dig.At.Z);
                var off = x * x + z * z;
                if (off >= dig.Radius * dig.Radius) continue;
                var half = MathF.Sqrt(dig.Radius * dig.Radius - off);
                if (dig.At.Y + half >= _now[i, k] - 0.01f && dig.At.Y - half < _now[i, k]) _now[i, k] = dig.At.Y - half;
            }
        Lowered.Add((dig.Radius, had - High(dig.At.X, dig.At.Z), $"{dig.At:0.0} was {Was(dig.At.X, dig.At.Z):0.00} had {had:0.00} bottom {dig.At.Y - dig.Radius:0.00}"));
    }

    private void Lays(HuntDig dig)
    {
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++)
            {
                var (x, z) = (i * Cell - Half - dig.At.X, k * Cell - Half - dig.At.Z);
                var off = x * x + z * z;
                if (off >= dig.Radius * dig.Radius) continue;
                var half = MathF.Sqrt(dig.Radius * dig.Radius - off);
                if (dig.At.Y + half <= _now[i, k]) continue;
                // It is filled up there all the same, and hangs.
                if (dig.At.Y - half > _now[i, k] + 0.01f) Hangs++;
                _now[i, k] = dig.At.Y + half;
            }
    }

    /// <summary>So many places had thrown earth hanging over them, with air under it.</summary>
    internal int Hangs { get; private set; }

    /// <summary>How much higher than it was the ground is anywhere, metres.</summary>
    internal (float By, Vector2 At) Raised()
    {
        var (most, at) = (0f, Vector2.Zero);
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++)
                if (_now[i, k] - _was[i, k] is var by && by > most) (most, at) = (by, new(i * Cell - Half, k * Cell - Half));
        return (most, at);
    }

    internal float Deepest()
    {
        var most = 0f;
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++) most = Math.Max(most, _was[i, k] - _now[i, k]);
        return most;
    }

    /// <summary>Somebody on foot gets from there so far away, rising no more than 45 degrees anywhere.</summary>
    internal bool WalksOut(Vector3 from, float far)
    {
        var start = ((int)MathF.Round((from.X + Half) / Cell), (int)MathF.Round((from.Z + Half) / Cell));
        HashSet<(int, int)> been = [start];
        Queue<(int, int)> next = new([start]);
        while (next.TryDequeue(out var here))
        {
            var (i, k) = here;
            if (new Vector2(i * Cell - Half - from.X, k * Cell - Half - from.Z).Length() >= far) return true;
            foreach (var (di, dk) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)])
            {
                var (a, b) = (i + di, k + dk);
                if (a < 0 || a >= Side || b < 0 || b >= Side || _now[a, b] - _now[i, k] > Cell * MathF.Sqrt(di * di + dk * dk) * 1.05f || !been.Add((a, b))) continue;
                next.Enqueue((a, b));
            }
        }
        return false;
    }

    /// <summary>So much of the ground within that far of the middle, square metres, one only gets out of by jumping: on foot no way leads from there to the land outside that is nowhere steeper than 45 degrees.</summary>
    internal (float All, Vector2 At) Pits(float within)
    {
        var free = new bool[Side, Side];
        Queue<(int, int)> next = new();
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++)
                if (new Vector2(i * Cell - Half, k * Cell - Half).Length() >= within)
                {
                    free[i, k] = true;
                    next.Enqueue((i, k));
                }
        while (next.TryDequeue(out var here))
        {
            var (i, k) = here;
            foreach (var (di, dk) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)])
            {
                var (a, b) = (i + di, k + dk);
                // From there to here.
                if (a < 0 || a >= Side || b < 0 || b >= Side || free[a, b] || _now[i, k] - _now[a, b] > Cell * MathF.Sqrt(di * di + dk * dk) * 1.05f) continue;
                free[a, b] = true;
                next.Enqueue((a, b));
            }
        }
        var (caught, at) = (0, Vector2.Zero);
        for (var i = 0; i < Side; i++)
            for (var k = 0; k < Side; k++)
                if (!free[i, k]) (caught, at) = (caught + 1, new(i * Cell - Half, k * Cell - Half));
        return (caught * Cell * Cell, at);
    }

    /// <summary>The highest wall: what one rises without a break over ground steeper than 45 degrees, metres, in eight directions.</summary>
    internal (float High, Vector2 At) Wall() => Wall(default, Half - 6);

    /// <summary>Each blast that leaves a wall higher than this, and higher than there was, is written down.</summary>
    internal float Watches { get; set; } = float.PositiveInfinity;
    internal List<string> Walled { get; } = [];

    private (float High, Vector2 At) Wall(Vector3 round, float within)
    {
        var (worst, there) = (0f, Vector2.Zero);
        int From(float at) => Math.Clamp((int)MathF.Floor((at - within + Half) / Cell), 0, Side - 1);
        int To(float at) => Math.Clamp((int)MathF.Ceiling((at + within + Half) / Cell) + 1, 1, Side);
        var (left, right, low, high) = (From(round.X), To(round.X), From(round.Z), To(round.Z));
        foreach (var (di, dk) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)])
        {
            var step = Cell * MathF.Sqrt(di * di + dk * dk);
            // Every line of that direction: it begins where the one before would be outside.
            for (var i = left; i < right; i++)
                for (var k = low; k < high; k++)
                {
                    var (a, b) = (i - di, k - dk);
                    if (a >= left && a < right && b >= low && b < high) continue;
                    var rises = 0f;
                    for (var (x, z) = (i, k); x + di >= left && x + di < right && z + dk >= low && z + dk < high; x += di, z += dk)
                    {
                        var up = _now[x + di, z + dk] - _now[x, z];
                        rises = up > step * 1.05f ? rises + up : 0;
                        if (rises > worst) (worst, there) = (rises, new((x + di) * Cell - Half, (z + dk) * Cell - Half));
                    }
                }
        }
        return (worst, there);
    }

    // ---- the floor looks at the same field
    double? IHuntPlace.Ground(WorldPosition place) => FakeHunt.Bait.Y + ((float)(place.X - FakeHunt.Bait.X), (float)(place.Z - FakeHunt.Bait.Z)) switch
    {
        var (x, z) when Beyond is { } land && (MathF.Abs(x) > Half || MathF.Abs(z) > Half) => land(x, z),
        var (x, z) => High(x, z),
    };
    /// <summary>The land farther out than it can be dug here. Null: as it is at the edge.</summary>
    internal Func<float, float, float>? Beyond { get; init; }
    bool? IHuntPlace.Clear(WorldPosition from, WorldPosition to) => true;
    bool? IHuntPlace.Deadly(WorldPosition feet) => false;
    bool IHuntPlace.NearBase(WorldPosition place) => false;
    IHuntLook IHuntPlace.Around(WorldPosition min, WorldPosition max) => new Look(Stands);
    void IHuntPlace.Blocks(in HuntSolid by) { }
    internal HuntSolid[] Stands { get; set; } = [];
    private sealed class Look(HuntSolid[] all) : IHuntLook { public IReadOnlyList<HuntSolid>? Next() => all; }
}

public sealed class HuntGroundTests
{
    private const double Step = 1 / 30.0;

    /// <summary>A clearing with a trap whose posts stand out of the way, looked at, and its ground.</summary>
    internal static (HuntFloor Floor, HuntGround Ground) Clearing(FakeEarth earth, ulong seed = 3, bool net = false)
    {
        var posts = new[] { new WorldPosition(FakeHunt.Bait.X + 6, FakeHunt.Bait.Y, FakeHunt.Bait.Z - 15), new WorldPosition(FakeHunt.Bait.X - 6, FakeHunt.Bait.Y, FakeHunt.Bait.Z - 15) };
        var floor = new HuntFloor(earth, new HuntTrap(FakeHunt.Bait, Vector3.UnitZ, 0, posts, posts[0]));
        for (var i = 0; i < 200 && !floor.Known; i++) floor.Look();
        Assert.True(floor.Known);
        return (floor, new HuntGround(earth, floor, seed) { NetHangs = net });
    }

    internal static void Run(HuntGround ground, HuntFloor floor, double seconds, params Vector3[] players)
    {
        for (var t = 0.0; t < seconds; t += Step)
        {
            ground.Step(Step, players);
            floor.Look();
        }
    }

    /// <summary>How far to each side of a place the ground is more than a finger's width lower than it was, and how much at most, metres.</summary>
    private static (float Wide, float Deep) Measured(FakeEarth earth, Vector3 at, Vector3 across)
    {
        var (from, to, deep) = (0f, 0f, 0f);
        foreach (var side in (int[])[1, -1])
            for (var far = 0f; far < 12; far += FakeEarth.Cell)
            {
                var spot = at + across * far * side;
                var less = earth.Was(spot.X, spot.Z) - earth.High(spot.X, spot.Z);
                deep = Math.Max(deep, less);
                if (less < 0.1f) break;
                if (side > 0) to = far;
                else from = far;
            }
        return (from + to, deep);
    }

    [Theory]
    [InlineData("Dive", 15.6f, 2.75f)]
    [InlineData("Pounce", 5f, 1.5f)]
    [InlineData("Slam", 5f, 1.5f)]
    [InlineData("Fall", 7f, 1.6f)]
    [InlineData("Spit", 3f, 1f)]
    [InlineData("Kick", 2.5f, 0.8f)]
    public void EachBlowLeavesItsCraterAsWideAndDeepAsThePlanHasIt(string named, float wide, float deep)
    {
        var kind = Enum.Parse<HuntScar>(named);
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        ground.Struck(kind, new(4, 0, 6));
        Run(ground, floor, 3);
        var measured = Measured(earth, new(4, 0, 6), Vector3.UnitX);
        TestContext.Current.TestOutputHelper?.WriteLine($"{kind}: {measured.Wide:0.0} m wide, {measured.Deep:0.00} m deep, {earth.Dug.Count} blasts");
        Assert.InRange(measured.Deep, deep - 0.15f, deep + 0.15f);
        // With its cracks the great one is wider than its bowl; all the others are wider than their blow (HuntGround.Wider).
        var broad = kind == HuntScar.Dive ? wide : wide * HuntGround.Wider;
        Assert.InRange(measured.Wide, broad - 1, broad + (kind == HuntScar.Dive ? 2 : 0.5f));
        Assert.InRange(earth.Wall().High, 0, HuntGround.GreatWall + 0.1f);
        Assert.Contains(earth.Shown, m => m.What == HuntGroundWord.CraterOpens);
        Assert.NotEmpty(earth.Broke);
    }

    [Theory]
    [InlineData(0f, 1f, 3UL)]
    [InlineData(1f, 0f, 4UL)]
    [InlineData(-0.6f, -0.8f, 5UL)]
    [InlineData(0.8f, -0.6f, 11UL)]
    public void WhereSheBurstsOutTheGroundAheadStaysWholeAndOneWalksOutBesideHer(float x, float z, ulong seed)
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth, seed);
        var middle = new Vector3(3, 0, 4);
        var way = Vector3.Normalize(new(x, 0, z));
        var aside = Vector3.Cross(Vector3.UnitY, way);
        ground.Struck(HuntScar.Dive, middle, way);
        Run(ground, floor, 2);
        // On even land the lip stays: cut off, it would be a wall of its own.
        ground.Struck(HuntScar.Edge, middle, way);
        Run(ground, floor, 2);
        // Ahead of her the ground stays whole from 4.5 m of the crater's middle on: where her hind feet stand and where her hands strike.
        foreach (var (on, side) in ((float, float)[])[(4.6f, 0), (4.6f, 1.5f), (5.1f, -1.5f), (7, 3.7f), (7, -3.7f), (7, 0), (8, 0)])
        {
            var spot = middle + way * on + aside * side;
            Assert.True(earth.Was(spot.X, spot.Z) - earth.High(spot.X, spot.Z) < 0.05f, $"dug {on} ahead, {side} aside");
        }
        // And to one side of her the wall has become a slope: from the bottom to the meadow nowhere steeper than one walks.
        bool Walked(Vector3 to)
        {
            for (var on = 0f; on < 8; on += 0.5f)
            {
                var (here, next) = (middle + to * on, middle + to * (on + 0.5f));
                if (earth.High(next.X, next.Z) - earth.High(here.X, here.Z) > 0.6f) return false;
            }
            return true;
        }
        Assert.True(Walked(aside) || Walked(-aside));
        Assert.True(earth.WalksOut(middle, 8));
        Assert.InRange(earth.Wall().High, 0, HuntGround.GreatWall + 0.02f);
    }

    /// <summary>The meteor: her great crater, fourteen burning rocks in four seconds, and the edge she breaks on her way out.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(120)]
    public void AMeteorFitsIntoTheBudgetAndOneWalksOutOfItsCrater(int gone)
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        WildDice dice = new(17);
        // What a fight has taken before it.
        for (var i = 0; ground.Count.Started < gone && i < 400; i++)
        {
            ground.Struck(HuntScar.Spit, new((float)dice.Between(-25, 25), 0, (float)dice.Between(-25, -12)));
            Run(ground, floor, 1.5);
        }
        var had = ground.Count;
        var (before, shown) = (earth.Dug.Count, earth.Shown.Count);
        var middle = new Vector3(2, 0, 2);
        ground.Struck(HuntScar.Dive, middle, Vector3.UnitZ);
        Run(ground, floor, 2.5);
        for (var i = 0; i < 14; i++)
        {
            var at = middle + Vector3.Transform(new Vector3(0, 0, (float)dice.Between(6, 22)), HuntWay.Level((float)dice.Between(-180, 180)));
            ground.Struck(HuntScar.Spit, at);
            Run(ground, floor, 0.3);
            if (i == 3) ground.Struck(HuntScar.Edge, middle, Vector3.UnitZ);
        }
        Run(ground, floor, 3);
        var craters = earth.Shown.Skip(shown).Count(m => m is { What: HuntGroundWord.CraterOpens, Size: 3 * HuntGround.Wider });
        TestContext.Current.TestOutputHelper?.WriteLine($"meteor after {had.Started} bites: {earth.Dug.Count - before} bites, {craters} of 14 rocks dug, {ground.Count.Late - had.Late} late, {ground.Count.Dropped - had.Dropped} left out for the budget, {ground.Count.Shallow - had.Shallow} with nothing left to take");
        Assert.Equal(had.Late, ground.Count.Late);
        Assert.InRange(craters, gone == 0 ? 12 : 8, 14);
        Assert.True(earth.WalksOut(middle, 8));
    }

    [Fact]
    public void ATrenchRunsItsWholeLengthAndIsBurnt()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        ground.Struck(HuntScar.Trench, new(-20, 0, 5), Vector3.UnitX, 36, 1.5);
        Run(ground, floor, 0.75);
        // It runs with her fire: its far end comes later.
        Assert.Equal(0, earth.Was(14, 5) - earth.High(14, 5), 2);
        Run(ground, floor, 4);
        var (shallow, deep, wide, narrow) = (99f, 0f, 0f, 99f);
        for (var x = -19f; x <= 15; x += 0.5f)
        {
            var at = Measured(earth, new(x, 0, 5), Vector3.UnitZ);
            (shallow, deep, wide, narrow) = (Math.Min(shallow, -earth.High(x, 5)), Math.Max(deep, at.Deep), Math.Max(wide, at.Wide), Math.Min(narrow, at.Wide));
        }
        TestContext.Current.TestOutputHelper?.WriteLine($"trench: {shallow:0.00} to {deep:0.00} m deep, {narrow:0.0} to {wide:0.0} m wide, {earth.Dug.Count} blasts, {earth.Dug.Count(d => d.Paint)} of them paint");
        Assert.InRange(shallow, 0.6f, 1.15f);
        Assert.InRange(deep, 1, 1.15f);
        Assert.InRange(narrow, 3, 4.5f);
        Assert.InRange(wide, 4.5f, 5.25f);
        Assert.InRange(earth.Wall().High, 0, HuntGround.Wall + 0.1f);
        Assert.Contains(earth.Dug, d => d.Paint);
        Assert.Contains(earth.Broke, b => b.Burnt);
    }

    [Fact]
    public void ATrenchThatRunsIntoAHollowDigsItsBottomToo()
    {
        // Four metres down and whole again over twenty metres ahead of her: her feet, where the blow comes from, are far over its bottom.
        var earth = new FakeEarth(static (_, z) => -Math.Clamp(Math.Min(z - 8, 32 - z) * 0.5f, 0, 4));
        var (floor, ground) = Clearing(earth);
        ground.Struck(HuntScar.Trench, Vector3.Zero, Vector3.UnitZ, 45, 1.3);
        Run(ground, floor, 6);
        var bites = earth.Dug.Where(d => d is { Paint: false, Heap: false }).ToArray();
        Assert.True(bites.Length >= 12, $"{bites.Length} bites");
        foreach (var bite in bites)
            Assert.True(bite.At.Y - bite.Radius < earth.Was(bite.At.X, bite.At.Z) - 0.3f, $"the bite {bite.At.Z:0.0} m ahead is in the air: its bottom at {bite.At.Y - bite.Radius:0.00}, the ground at {earth.Was(bite.At.X, bite.At.Z):0.00}");
        Assert.True(earth.Was(0, 20) - earth.High(0, 20) >= 0.9f, $"at the bottom of the hollow it went down {earth.Was(0, 20) - earth.High(0, 20):0.00} m");
    }

    private sealed class BreakWood(List<HuntSolid> stand) : IOwnTreesWorld
    {
        internal readonly List<(EntityId Tree, bool Burnt)> Fallen = [];
        public IHuntLook Around(WorldPosition min, WorldPosition max) => new Look(stand);
        public OwnLand Whose(EntityId rider, WorldPosition foot) => OwnLand.Wild;
        public bool Fells(EntityId dragon, EntityId rider, EntityId tree, bool planted, bool burnt)
        {
            Fallen.Add((tree, burnt));
            return true;
        }
        private sealed class Look(List<HuntSolid> all) : IHuntLook { public IReadOnlyList<HuntSolid>? Next() => all; }
    }

    [Fact]
    public void WhereHerFireBreaksOffTheTrenchStops()
    {
        var dragon = new EntityId(1);
        var (nearTree, farRock) = (new EntityId(101), new EntityId(102));
        WorldPosition At(float x, float z) => new(FakeHunt.Bait.X + x, FakeHunt.Bait.Y, FakeHunt.Bait.Z + z);
        HuntSolid Solid(EntityId id, string name, float x, float z) => new(name, new(FakeHunt.Bait.X + x - 0.5, FakeHunt.Bait.Y, FakeHunt.Bait.Z + z - 0.5), new(FakeHunt.Bait.X + x + 0.5, FakeHunt.Bait.Y + 6, FakeHunt.Bait.Z + z + 0.5), id);
        var wood = new BreakWood([Solid(nearTree, "Grassland_Tree_02", -11, 5), Solid(farRock, "Scatter_Grassland_Rock_03", 13, 5)]);
        var trees = new OwnTrees(wood) { Counts = static name => OwnTrees.IsTree(name) || OwnTrees.IsRock(name) };
        trees.Comes(dragon);
        trees.Looks(new(FakeHunt.Bait.X - 45, FakeHunt.Bait.Y - 25, FakeHunt.Bait.Z - 45), new(FakeHunt.Bait.X + 45, FakeHunt.Bait.Y + 25, FakeHunt.Bait.Z + 45));
        var earth = new FakeEarth
        {
            OnBreaks = (at, radius, after, burnt) => trees.Breaks(dragon, At(at.X, at.Z), radius, after, burnt),
            OnStep = seconds => trees.Step(seconds, FireDestroys.WildAndRuins),
        };
        var (floor, ground) = Clearing(earth);
        // Let OwnTrees finish its look and age it so immediate breaks fall right away.
        Run(ground, floor, 2);
        ground.Struck(HuntScar.Trench, new(-20, 0, 5), Vector3.UnitX, 36, 1.5);
        Run(ground, floor, 0.5);
        // An unrelated gob's scorch must stay when her stream breaks off.
        ground.Struck(HuntScar.Spit, new(0, 0, -10));
        ground.BreaksOff();
        Run(ground, floor, 4);
        Assert.Equal(0, earth.Was(10, 5) - earth.High(10, 5), 2);
        Assert.True(earth.High(-19, 5) < -0.9f);
        var trenchPaint = earth.Dug.Where(static d => d.Paint && MathF.Abs(d.At.Z - 5) < 1).ToArray();
        Assert.Equal(2, trenchPaint.Length);
        Assert.All(trenchPaint, p => Assert.True(p.At.X < -6, $"burnt past the end at {p.At}"));
        Assert.Contains(earth.Dug, static d => d.Paint && MathF.Abs(d.At.Z + 10) < 1);
        var trenchBroke = earth.Broke.Where(static b => MathF.Abs(b.At.Z - 5) < 1).ToArray();
        Assert.Equal(2, trenchBroke.Count());
        Assert.All(trenchBroke, b => Assert.True(b.Burnt && b.At.X < -6, $"broke past the end at {b.At}"));
        Assert.Equal([(nearTree, true)], wood.Fallen);
    }

    [Fact]
    public void WhereHerGroundFireBreaksOffItStopsToo()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        ground.Struck(HuntScar.Fan, default, Vector3.UnitZ);
        Run(ground, floor, 0.2);
        ground.BreaksOff();
        Run(ground, floor, 2);
        Assert.InRange(earth.Dug.Count(static d => d.Paint), 1, 4);
        Assert.InRange(earth.Broke.Count, 1, 4);

        // Choked mid-way through a ground line of fire: trench, scorch and tree breaks stop where the flames did.
        var lineEarth = new FakeEarth();
        var hunt = new FakeHunt(seed: 3, clearing: true, land: lineEarth);
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        hunt.Hunters.Clear();
        hunt.Put(FakeHunt.Ada, hunt.Beside(-20, -20));
        hunt.Until(h => h.Mind.Blow == HuntBlow.None && h.Mind.Moving == HuntMove.None, 20);
        hunt.Put(FakeHunt.Ada, hunt.Beside(0, 18));
        for (var i = 0; i < 90 && hunt.Mind.Order(new(HuntBlow.Line, null), FakeHunt.Ada) != HuntDo.Begins; i++) hunt.Step();
        Assert.Equal(HuntBlow.Line, hunt.Mind.Blow);
        var stroke = HuntStroke.Of(HuntBlow.Line);
        var (dugBefore, brokeBefore) = (lineEarth.Dug.Count, lineEarth.Broke.Count);
        hunt.For(stroke.Sign + 0.4);
        Assert.Equal(HuntBlow.Line, hunt.Mind.Blow);
        var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(hunt.Mind.Way!.Yaw));
        var start = hunt.Feet + way * HuntStroke.LineFrom;
        var jaws = HuntStroke.JetAt(HuntBlow.Line, stroke.Sign + 0.35).From;
        var throat = hunt.Feet + Vector3.Transform(jaws, HuntWay.Level(hunt.Mind.Way.Yaw));
        hunt.Hit(FakeHunt.Ada, HuntNumbers.ChokesAt * hunt.Mind.AsMuch * 1.2, throat);
        hunt.Step();
        Assert.Equal(HuntBlow.None, hunt.Mind.Blow);
        hunt.For(4);
        float Along(Vector3 at) => Vector3.Dot((at - start) with { Y = 0 }, way);
        var linePaint = lineEarth.Dug.Skip(dugBefore).Where(static d => d.Paint).ToArray();
        var lineBroke = lineEarth.Broke.Skip(brokeBefore).Where(static b => b.Burnt).ToArray();
        Assert.NotEmpty(linePaint);
        Assert.NotEmpty(lineBroke);
        Assert.All(linePaint, p => Assert.True(Along(p.At) < 18, $"ground line burnt {Along(p.At):0.0} m along"));
        Assert.All(lineBroke, b => Assert.True(Along(b.At) < 18, $"ground line broke {Along(b.At):0.0} m along"));
        var far = start + way * 30;
        Assert.Equal(0, lineEarth.Was(far.X, far.Z) - lineEarth.High(far.X, far.Z), 2);
    }

    /// <summary>Caught by a harpoon halfway through a flying fire run: what the flames reached stays scorched and broken, and the rest of the strip stays whole.</summary>
    [Fact]
    public void HarpoonedMidFireRunTheRestOfTheStripStaysWhole()
    {
        var caught = 0;
        EntityId[] gunners = [FakeHunt.Ada, FakeHunt.Bo];
        for (ulong seed = 1; seed <= 8 && caught == 0; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 1, Step);
            hunt.Armed = true;
            hunt.Dry = true;
            hunt.Put(FakeHunt.Cy, hunt.Beside(14, 22));
            hunt.Until(h => h.Mind.Throwers.Count == 2 && h.Mind.Throwers[0].Does == ThrowerDoes.Stands, 40);
            for (var i = 0; i < 2; i++)
            {
                hunt.Put(gunners[i], hunt.Mind.Throwers[i].Foot);
                hunt.Hunters[gunners[i]] = hunt.Hunters[gunners[i]] with { Rolls = true };
            }
            hunt.Step();
            for (var i = 0; i < 2; i++) hunt.Mind.TakesThrower(gunners[i], i);
            for (var end = hunt.Clock + 60; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Up && caught == 0;)
            {
                if (hunt.Mind.InTheAir == HuntUp.Burns)
                {
                    var began = hunt.Clock;
                    var (dugBefore, brokeBefore) = (earth.Dug.Count, earth.Broke.Count);
                    var cracks = hunt.Signs.Where(s => s.At >= began - 3 && s.Sign is { What: DragonDoes.Cracks, Phase: DragonPhase.Sign }).ToArray();
                    if (cracks.Length < 2) break;
                    var way = cracks[0].Sign.Way;
                    var from = cracks[0].Sign.At - way * (HuntNumbers.CracksEvery / 2);
                    var far = from + way * 33;
                    var farWas = earth.High(far.X, far.Z);
                    hunt.For(0.35);
                    if (hunt.Mind.InTheAir != HuntUp.Burns) break;
                    var her = hunt.Feet + Vector3.Transform(DragonNumbers.Turns, hunt.Now!.Value.Attitude);
                    var shot = false;
                    for (var i = 0; i < 2; i++)
                    {
                        var t = hunt.Mind.Throwers[i];
                        if (t.Does != ThrowerDoes.Loaded || (her - t.Pivot).Length() >= ChainNumbers.BoltFar - 4) continue;
                        var aim = Vector3.Normalize(her + hunt.Mind.Way!.Velocity * ((her - t.Pivot).Length() / ChainNumbers.BoltFast) - t.Pivot);
                        hunt.Mind.Shoots(gunners[i], ChainBolt.LooksFor(aim), 0);
                        shot = true;
                        break;
                    }
                    if (!shot)
                    {
                        hunt.Until(h => h.Mind.InTheAir != HuntUp.Burns, 3);
                        continue;
                    }
                    hunt.Until(h => h.Mind.IsTied == HuntTied.One || h.Mind.InTheAir != HuntUp.Burns, 0.8);
                    if (hunt.Mind.IsTied != HuntTied.One) continue;
                    var ranFor = hunt.Clock - began;
                    if (ranFor >= 1.0) break;
                    caught++;
                    var reached = (float)(ranFor * HuntNumbers.StripSpeed);
                    hunt.For(4);
                    float Along(Vector3 at) => Vector3.Dot((at - from) with { Y = 0 }, way);
                    var stripPaint = earth.Dug.Skip(dugBefore).Where(static d => d.Paint).ToArray();
                    var stripBroke = earth.Broke.Skip(brokeBefore).Where(static b => b.Burnt).ToArray();
                    Assert.NotEmpty(stripPaint);
                    Assert.NotEmpty(stripBroke);
                    Assert.All(stripPaint, p => Assert.True(Along(p.At) <= reached + 3, $"seed {seed}: strip painted {Along(p.At):0.0} m along after {ranFor:0.00} s ({reached:0.0} m)"));
                    Assert.All(stripBroke, b => Assert.True(Along(b.At) <= reached + 3, $"seed {seed}: strip broke {Along(b.At):0.0} m along after {ranFor:0.00} s ({reached:0.0} m)"));
                    Assert.Equal(farWas, earth.High(far.X, far.Z), 2);
                    break;
                }
                hunt.Step();
            }
        }
        Assert.True(caught > 0, "never caught her mid-strip");
    }

    [Fact]
    public void SwipesAndLashesLeaveFurrowsAndBurntGroundIsOnlyPaint()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        ground.Struck(HuntScar.Swipe, new(0, 0, 0), Vector3.UnitX);
        Run(ground, floor, 2);
        Assert.All(earth.Dug, d => Assert.InRange(d.At.X, 3, 15));
        var furrows = earth.Dug.Count;
        Assert.Equal(5, furrows);
        ground.Struck(HuntScar.Lash, new(0, 0, 0), -Vector3.UnitZ);
        Run(ground, floor, 2);
        Assert.Equal(furrows + 5, earth.Dug.Count);
        // All of them behind her.
        Assert.All(earth.Dug.Skip(furrows), d => Assert.True(d.At.Z < 3, $"{d.At}"));
        Assert.InRange(earth.Deepest(), 0.45f, 0.75f);
        var before = earth.Deepest();
        ground.Struck(HuntScar.Fan, new(0, 0, 0), Vector3.UnitZ);
        ground.Struck(HuntScar.Burnt, new(3, 0, 3));
        Run(ground, floor, 3);
        Assert.Equal(before, earth.Deepest());
        Assert.Equal(10, earth.Dug.Count(d => d.Paint));
    }

    [Fact]
    public void AClawScrapesShallowAlongItsWayAndTheFireUnderHerOnlyBlackens()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        var way = Vector3.Normalize(new(0.8f, 0, -0.6f));
        ground.Struck(HuntScar.Claw, new(-4, 0, 4), way, 1.1f);
        Run(ground, floor, 1);
        Assert.Equal(2, earth.Dug.Count);
        Assert.InRange(earth.Deepest(), 0.4f, 0.55f);
        // Along its way and not beside it.
        Assert.All(earth.Dug, d => Assert.InRange(Vector3.Distance(d.At with { Y = 0 }, new Vector3(-4, 0, 4) + way * 0.6f), 0, 0.6f));
        Assert.Contains(earth.Shown, m => m.What == HuntGroundWord.FurrowOpens);
        ground.Struck(HuntScar.Cloud, new(10, 0, 0));
        Run(ground, floor, 1);
        Assert.Equal(1, earth.Dug.Count(d => d.Paint));
        Assert.InRange(earth.Deepest(), 0.4f, 0.55f);
        Assert.Contains(earth.Broke, b => b is { Burnt: true, Radius: >= 8 });
    }

    /// <summary>Her great hole is a ball of 15,000 cells, the black round it one of 10,000: the server's step that gets one of them gets nothing else. Also where earth thrown up before is swept away with it.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void HerGreatHoleAndTheBowlHaveAStepOfTheirOwn(bool slow)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var earth = new FakeEarth();
            var (floor, ground) = Clearing(earth, seed);
            for (var i = 0; i < 4; i++) ground.Struck(HuntScar.Pounce, new(9 * MathF.Cos(1.5f * i), 0, 9 * MathF.Sin(1.5f * i)));
            Run(ground, floor, 3);
            // Where trying it out uses each step up, what is found comes in the next one.
            if (slow) earth.StepMs = 0;
            ground.Struck(HuntScar.Dive, default);
            var (holes, bowls, paints, cut) = (0, 0, 0, false);
            for (var t = 0.0; t < 2; t += Step)
            {
                var (dug, bowl) = (earth.Dug.Count, earth.Cut.Count);
                ground.Step(Step, []);
                // The game takes in this step what it got in the one before.
                var got = earth.Dug.Skip(dug).ToArray();
                if (cut) Assert.Empty(got);
                if (got.Any(d => d is { Paint: false, Heap: false, Radius: > 7 })) (holes, _) = (holes + 1, Assert.Single(got));
                paints += got.Count(d => d.Paint);
                cut = earth.Cut.Count > bowl;
                if (cut) bowls++;
            }
            Assert.Equal((1, 1), (holes, bowls));
            // The black is the last of it all: with no time left in any step it may come later than this.
            Assert.True(paints == 1 || slow, $"seed {seed}: painted {paints} times");
        }
    }

    /// <summary>What the log says of it: each step with what was asked for in it, and the longest time between two.</summary>
    [Fact]
    public void TheLogSaysHowLongTheStepsTookInWhichTheGameDugHerHole()
    {
        HuntDigWatch watch = new(HuntGround.DiveBall);
        watch.Asks("hole");
        // What was before the first of them is no matter of the hole's.
        Assert.Null(watch.Over(3.04, 99));
        Assert.Null(watch.Over(12.5, 16.7));
        watch.Asks("bite");
        watch.Asks("paint");
        Assert.Null(watch.Over(4, 21.26));
        for (var i = 3; i < HuntDigWatch.Steps - 1; i++) Assert.Null(watch.Over(3, 16.7));
        var line = watch.Over(3, 16.7);
        Assert.StartsWith("The hunt: the hole of her dive, a ball of 7.7 m (15", line);
        Assert.Contains("steps took 3.0 (hole), 12.5, 4.0 (bite, paint), 3.0, ", line);
        Assert.EndsWith("3.0 ms, and one began at most 21.3 ms after the other", line);
    }

    [Fact]
    public void NeverMoreThanThreeInAStepAndNoGreatBlowIsLeftOutForTheBudget()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        WildDice dice = new(5);
        var most = 0;
        // Twelve minutes in which she does nothing but tear the ground up, far more than a fight does.
        for (var t = 0.0; t < 720; t += Step)
        {
            if (dice.Whole(1, 40) == 1)
                ground.Struck((HuntScar)dice.Whole(0, 10), new((float)dice.Between(-25, 25), 0, (float)dice.Between(-25, 25)), Vector3.UnitX);
            var had = ground.Count.Started;
            ground.Step(Step, []);
            most = Math.Max(most, ground.Count.Started - had);
        }
        TestContext.Current.TestOutputHelper?.WriteLine($"{ground.Count}, at most {most} in a step");
        Assert.InRange(most, 1, HuntGround.PerStep);
        Assert.InRange(ground.Count.Started, HuntGround.MostAFight, HuntGround.MostEver);
        Assert.True(ground.Count.Dropped > 0);
        foreach (var great in (string[])["Dive", "Pounce", "Slam", "Fall", "Spit", "Trench", "Edge"])
            if (ground.Count.Started < HuntGround.MostEver) Assert.DoesNotContain($"{great} dropped", ground.LeftOut());
    }

    [Fact]
    public void WhenTheBudgetRunsShortPaintAndCracksGoFirstAndTheGreatCratersStillCome()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        for (var i = 0; i < 6; i++) ground.Struck(HuntScar.Fan, new(0, 0, -20), Vector3.UnitZ);
        for (var i = 0; i < 8; i++) ground.Struck(HuntScar.Trench, new(-24, 0, -20 + 5 * i), Vector3.UnitX, 45, 0);
        Run(ground, floor, 3);
        var spent = earth.Dug.Count;
        ground.Struck(HuntScar.Dive, new(10, 0, 10));
        ground.Struck(HuntScar.Pounce, new(-10, 0, 10));
        Run(ground, floor, 3);
        Assert.Contains(earth.Shown, m => m is { What: HuntGroundWord.CraterOpens, Size: >= HuntGround.DiveWide });
        Assert.Contains(earth.Shown, m => m is { What: HuntGroundWord.CraterOpens, Size: 5 * HuntGround.Wider });
        // Paint was dropped while trenches were still dug.
        Assert.True(earth.Dug.Count(d => d.Paint) < 30, $"{earth.Dug.Count(d => d.Paint)} paint of {spent}");
        Assert.True(ground.Count.Dropped > 20);
    }

    [Fact]
    public void FortyRandomCratersNeverGoDeeperThanFourMetresAndLeaveNoWall()
    {
        var bad = new List<string>();
        for (ulong seed = 1; seed <= 8; seed++)
        {
            // Every other one on rolling land.
            var earth = new FakeEarth(seed % 2 == 0 ? (x, z) => 0.8f * MathF.Sin(x / 6) + 0.6f * MathF.Cos(z / 5) : null);
            earth.Watches = HuntGround.GreatWall + 0.03f;
            var (floor, ground) = Clearing(earth, seed);
            WildDice dice = new(seed * 31);
            for (var i = 0; i < 40; i++)
            {
                var kind = (HuntScar)dice.Whole(0, 5);
                // Crowded, so that they lie in each other.
                ground.Struck(kind, new((float)dice.Between(-14, 14), 0, (float)dice.Between(-12, 16)));
                Run(ground, floor, 2);
            }
            var (wall, at) = earth.Wall();
            var deep = earth.Deepest();
            TestContext.Current.TestOutputHelper?.WriteLine($"seed {seed}: deepest {deep:0.00}, highest wall {wall:0.00} at {at}, {ground.Count}");
            // On rolling land the floor knows the ground three metres apart, and the measure is that much off.
            if (deep > HuntGround.Deepest + (seed % 2 == 0 ? 0.1f : 0.05f)) bad.Add($"seed {seed}: {deep:0.00} m deep");
            // Nothing that a jump doesn't get over.
            if (wall > HuntGround.GreatWall + (seed % 2 == 0 ? 0.2f : 0.03f)) bad.Add($"seed {seed}: a wall of {wall:0.00} m at {at}; {string.Join("; ", earth.Walled.TakeLast(6))}");
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad));
    }

    [Fact]
    public void UnderSomebodysFeetItGoesNoDeeperThanTheyClimbOutOf()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        var stands = new Vector3(5, 0, 8);
        for (var i = 0; i < 6; i++)
        {
            ground.Struck(HuntScar.Dive, stands + new Vector3(i % 3, 0, i % 2));
            Run(ground, floor, 2, stands with { Y = earth.High(stands.X, stands.Z) });
        }
        // Out of the bowl of her great crater one walks; it is only the hole in it that may not be too deep for whoever stands there.
        Assert.InRange(-earth.High(stands.X, stands.Z), 1, HuntGround.BowlDeep + 0.05f);
        Assert.True(earth.WalksOut(stands, 14));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(8UL)]
    [InlineData(23UL)]
    public void TheEarthThrownUpLiesLowRoundAGreatCraterAndNoneWhereSheComesOut(ulong seed)
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth, seed);
        var (middle, way) = (new Vector3(3, 0, 4), Vector3.UnitZ);
        ground.Struck(HuntScar.Dive, middle, way);
        Run(ground, floor, 3);
        var heaps = earth.Dug.Where(d => d.Heap).ToArray();
        Assert.InRange(heaps.Length, 5, 11);
        Assert.Equal(heaps.Length, ground.Count.Heaps);
        Assert.All(heaps, h =>
        {
            var off = (h.At - middle) with { Y = 0 };
            Assert.InRange(h.At.Y + h.Radius - h.Lies, 0.49f, 1.01f);
            // Outside the crater, whose edge has its middle behind her, and not ahead of her.
            var edge = off + way * HuntGround.BowlBehind;
            Assert.True(edge.Length() > HuntGround.BowlWide / 2, $"{edge.Length()} from the middle of the edge");
            Assert.True(Vector3.Dot(Vector3.Normalize(edge), way) <= 0.71f, $"ahead: {off}");
        });
        // Higher than the meadow was, somewhere round it.
        Assert.Contains(heaps, h => earth.High(h.At.X, h.At.Z) > 0.4f);
        Assert.InRange(earth.Wall().High, 0, HuntGround.GreatWall + 0.02f);
        Assert.True(earth.WalksOut(middle, 9));
    }

    /// <summary>In the lab earth stood five metres high beside a rock: a heap is the top of a ball, and at the edge of a ledge the rest of it came out of the side and hung over the land below.</summary>
    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    public void ThrownEarthLiesLowAtTheEdgeAndAtTheFootOfRocksToo(ulong seed)
    {
        var earth = Land("ledges");
        var (floor, ground) = Clearing(earth, seed);
        for (var z = -20f; z <= 20; z += 8)
        {
            // Along the edge of the high rock, along its foot, at the lower one, and on open land.
            ground.Struck(HuntScar.Slam, new(-11.5f, 0, z));
            ground.Struck(HuntScar.Fall, new(-2, 0, z + 3));
            Run(ground, floor, 2);
            ground.Struck(z < 0 ? HuntScar.Dive : HuntScar.Fall, new(6, 0, z + 1), Vector3.UnitZ);
            ground.Struck(HuntScar.Slam, new(15.5f, 0, z - 2));
            Run(ground, floor, 2);
        }
        var (by, at) = earth.Raised();
        Assert.True(by <= HuntGround.HeapHigh && earth.Hangs == 0, $"{by:0.00} m higher at {at}, was {earth.Was(at.X, at.Y):0.00}; hangs in {earth.Hangs} places");
        // And there is some all the same.
        Assert.True(ground.Count.Heaps >= 15, $"{ground.Count.Heaps} heaps, {ground.Count.HeapsLeft} left out");
    }

    [Fact]
    public void ATrenchThrowsItsEarthToBothSides()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        ground.Struck(HuntScar.Trench, new(-20, 0, 5), Vector3.UnitX, 36, 1.5);
        Run(ground, floor, 6);
        var heaps = earth.Dug.Where(d => d.Heap).ToArray();
        Assert.InRange(heaps.Count(h => h.At.Z > 7), 3, 8);
        Assert.InRange(heaps.Count(h => h.At.Z < 3), 3, 8);
        Assert.Equal(0, heaps.Count(h => h.At.Z is > 3 and < 7));
        Assert.InRange(earth.Wall().High, 0, HuntGround.Wall + 0.1f);
    }

    [Fact]
    public void NoEarthIsThrownOntoAPlayerABaseOrIntoWater()
    {
        var feet = new Vector3(4.9f, 0, 0);
        // Each no nearer than her crater reaches, and well where the earth of it would come down.
        var earth = new FakeEarth { Wet = at => at.Z > 5.55f && at.Y < 0.5f, Land = at => at.X < -5.55f ? OwnLand.Theirs : OwnLand.Wild };
        earth.Destroys = FireDestroys.AlsoBases;
        var (floor, ground) = Clearing(earth);
        for (var i = 0; i < 6; i++)
        {
            ground.Struck(HuntScar.Fall, default);
            Run(ground, floor, 2, feet);
        }
        var heaps = earth.Dug.Where(d => d.Heap).ToArray();
        Assert.NotEmpty(heaps);
        Assert.All(heaps, h =>
        {
            Assert.True(h.At.X >= -5.55f, $"in a base: {h.At}");
            Assert.True(h.At.Z <= 5.55f, $"in water: {h.At}");
            Assert.True(Vector2.Distance(new(h.At.X, h.At.Z), new(feet.X, feet.Z)) > 1.2f, $"on somebody: {h.At}");
        });
        Assert.True(ground.Count.HeapsLeft > 0);
    }

    [Fact]
    public void TheHeapsOfAFightHaveAnEndAndComeOneAStep()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        WildDice dice = new(5);
        var most = 0;
        for (var t = 0; t < 30 * 600; t++)
        {
            if (t % 90 == 0) ground.Struck(HuntScar.Fall, new((float)dice.Between(-30, 30), 0, (float)dice.Between(-12, 30)));
            var had = ground.Count.Heaps;
            ground.Step(Step, []);
            floor.Look();
            most = Math.Max(most, ground.Count.Heaps - had);
        }
        Assert.Equal(1, most);
        Assert.InRange(ground.Count.Heaps, 30, HuntGround.MostHeaps);
    }

    /// <summary>The ball of the widest tear has 3.25 m, that of a pounce or a slam 3.46.</summary>
    private const float Tears = 3.35f;

    [Fact]
    public void WaterShroudPostsBasesAndProtectedGroundAreLeftWhole()
    {
        var earth = new FakeEarth
        {
            Wet = at => at.X > 15 && at.Y < -0.1f,
            Shroud = at => at.X < -15,
            Land = at => at.Z > 20 ? OwnLand.Theirs : at.Z < -22 ? OwnLand.Spared : OwnLand.Wild,
        };
        var (floor, ground) = Clearing(earth, net: true);
        foreach (var at in (Vector3[])[new(16, 0, 0), new(-18, 0, 0), new(0, 0, 24), new(0, 0, -25), new(6, 0, -14)]) ground.Struck(HuntScar.Pounce, at);
        Run(ground, floor, 6);
        Assert.Empty(earth.Dug);
        var count = ground.Count;
        Assert.Equal((1, 1, 1, 1, 1), (count.Water, count.Shroud, count.Base, count.Spared, count.Posts));
        // The server may say that bases burn too; and once the net is gone the posts keep nothing.
        ground.NetHangs = false;
        ground.Struck(HuntScar.Pounce, new(0, 0, 24));
        ground.Struck(HuntScar.Pounce, new(6, 0, -14));
        earth.Destroys = FireDestroys.AlsoBases;
        Run(ground, floor, 2);
        // The two craters; the ground tears open from them, a little narrower than they are.
        Assert.Equal(2, earth.Dug.Count(d => !d.Heap && d.Radius > Tears));
        Assert.InRange(earth.Dug.Count(d => !d.Heap && d.Radius < Tears), 5, 10);
        earth.Destroys = FireDestroys.Nothing;
        ground.Step(Step, []);
        ground.Struck(HuntScar.Pounce, new(0, 0, 0));
        Run(ground, floor, 2);
        Assert.Equal(0, ground.Queued);
    }

    [Fact]
    public void TheFloorLooksAgainAndKnowsTheNewGroundInASecond()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        ground.Struck(HuntScar.Dive, new(3, 0, 4));
        var steps = 0;
        while (earth.Dug.Count == 0 || floor.Waiting > 0 || !floor.IsDug)
        {
            ground.Step(Step, []);
            floor.Look();
            Assert.True(++steps < 90, $"still {floor.Waiting} to look at");
        }
        TestContext.Current.TestOutputHelper?.WriteLine($"known after {steps} steps");
        var worst = 0f;
        for (var x = -2f; x <= 8; x += 0.5f)
            for (var z = -1f; z <= 9; z += 0.5f) worst = Math.Max(worst, Math.Abs(floor.Height(new(x, 0, z))!.Value - earth.High(x, z)));
        Assert.InRange(worst, 0, 0.6f);
        Assert.InRange(floor.Dug(new(3, 0, 4)), 2.6f, 3);
        Assert.Equal(0, floor.Dug(new(20, 0, 4)));
        // She stands in it and walks through it as over any ground.
        Assert.True(floor.Bears(new(3, 0, 4)));
        Assert.True(floor.Leads(new(-12, 0, 4), new(15, 0, 4)));
        Assert.True(floor.Near(new(3, 0, 4), 2) is { } lands && lands.Y < -2);
    }

    /// <summary>Wherever she may stand or fall the floor knows how high it was, and how deep her crater there is: at the rim of the clearing too, or she would lie on top of it.</summary>
    [Fact]
    public void AtTheRimOfTheClearingACraterIsKnownToo()
    {
        var (first, _) = Clearing(new());
        List<Vector3> rim = [];
        for (var x = -30f; x <= 30; x += 3)
            for (var z = -30f; z <= 30; z += 3)
                if (first.Middle + new Vector3(x, 0, z) is var at && first.Bears(at))
                {
                    Assert.NotNull(first.First(at));
                    if (!first.Bears(at + new Vector3(x < 0 ? -3 : 3, 0, z < 0 ? -3 : 3))) rim.Add(at);
                }
        Assert.True(rim.Count > 40);
        foreach (var at in rim.Where((_, i) => i % 6 == 0))
        {
            var earth = new FakeEarth();
            var (floor, ground) = Clearing(earth);
            ground.Struck(HuntScar.Dive, at);
            Run(ground, floor, 1.2);
            Assert.True(floor.Dug(at) > 2.6f, $"{at - floor.Middle}: {floor.Dug(at):0.00} of {-earth.High(at.X, at.Z):0.00} m");
        }
    }

    /// <summary>The game says that a blast has come before its own ground shows it. Her floor is looked at again once it does: where nothing else was dug beside it after that, her feet and her fire were on the ground as it had been (lab f3: 1.5 m over the end of a trench, 0.7 m under a heap).</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(0.2)]
    public void HerFloorKnowsTheGroundAsABlastHasLeftItAlsoWhereTheGameShowsItLater(double follows)
    {
        var earth = new FakeEarth { Follows = follows };
        var (floor, ground) = Clearing(earth);
        ground.Struck(HuntScar.Trench, floor.Middle - Vector3.UnitZ * 15, Vector3.UnitZ, 30, 1.3);
        Run(ground, floor, 8);
        var off = earth.Dug.Where(d => !d.Paint).Select(d => (d.At, d.Heap, Off: floor.Height(d.At)!.Value - earth.High(d.At.X, d.At.Z))).ToArray();
        Assert.True(off.Count(o => !o.Heap) > 5 && off.All(o => Math.Abs(o.Off) < 0.5f), string.Join("; ", off.Select(o => $"{(o.Heap ? "heap" : "ball")} {o.At:0.0} {o.Off:0.00}")));
    }

    [Fact]
    public void WhereTheGameChangesNothingNothingIsTakenForDug()
    {
        var earth = new FakeEarth { Refuses = true };
        var (floor, ground) = Clearing(earth);
        ground.Struck(HuntScar.Pounce, new(3, 0, 4));
        Run(ground, floor, 2);
        Assert.False(floor.IsDug);
        Assert.Equal(0, ground.Now(new(3, 0, 4)));
        Assert.Equal(1, ground.Count.Unchanged);
    }

    [Fact]
    public void UnderAHeavyBlowTheGroundTearsOpenToWhereItIsWhole()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        // One half of the clearing is torn already.
        for (var x = -26f; x <= 0; x += 3)
        {
            for (var z = -24f; z <= 24; z += 3) ground.Struck(HuntScar.Kick, new(x, 0, z));
            Run(ground, floor, 10);
        }
        var before = earth.Dug.Count;
        ground.Struck(HuntScar.Slam, new(-3, 0, 0));
        Run(ground, floor, 3);
        var torn = earth.Dug.Skip(before).Where(d => d is { Heap: false, Paint: false, Radius: < Tears }).ToArray();
        Assert.InRange(torn.Length, 3, 5);
        Assert.All(torn, d => Assert.True(d.At.X > 0, $"{d.At}"));
        // Refused, a blow leaves nothing: no crack without its crater.
        earth.Refuses = true;
        ground.Struck(HuntScar.Slam, new(10, 0, 10));
        Run(ground, floor, 3);
        Assert.Equal(1, ground.Count.Unchanged);
    }

    /// <summary>Even; rolling as a meadow is; and with humps no longer than a few steps.</summary>
    internal static FakeEarth Land(string kind) => new(kind switch
    {
        "rolls" => static (x, z) => 0.8f * MathF.Sin(x / 6) + 0.6f * MathF.Cos(z / 5),
        // Rock five metres and two and a half straight up out of a slope, and a bank of 35 degrees.
        "ledges" => static (x, z) => 0.05f * z + (x + 2 * MathF.Sin(z / 4) < -7 ? 5 : 0) + (x + 1.5f * MathF.Cos(z / 3) > 11 ? 2.5f : 0) + 0.7f * Math.Max(z - 14, 0),
        "humps" => static (x, z) => 0.8f * MathF.Sin(x / 9) + 0.35f * MathF.Sin(x * 1.4f + 1) + 0.3f * MathF.Cos(z * 1.7f) + 0.5f * MathF.Cos(z / 7),
        _ => null,
    });

    /// <summary>"The terrain itself should be absolutely destroyed and unrecognizable when the fight is done": and still nobody is caught in it.</summary>
    [Theory]
    [InlineData("even", 0.85f)]
    [InlineData("rolls", 0.85f)]
    [InlineData("humps", 1.2f)]
    public void AfterAWholeFightTheLandCannotBeRecognizedAndOneWalksOutOfItEverywhere(string kind, float wall)
    {
        List<string> told = [], bad = [];
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var earth = Land(kind);
            var fight = HuntReviewTests.Fights(seed, 240, 1 / 30.0, earth, () => [HuntReviewTests.Keeps(21, 0, 9), HuntReviewTests.Circles(22, 9), HuntReviewTests.Keeps(23, -4, -9), HuntReviewTests.Circles(24, 16)]);
            var ground = fight.Hunt.Mind.Scarred!;
            var middle = fight.Hunt.Floor!.Middle;
            var paint = earth.Dug.Where(static d => d.Paint).ToArray();
            var (all, dug, whole) = (0, 0, 0);
            for (var x = -26f; x <= 26; x += 0.5f)
                for (var z = -26f; z <= 26; z += 0.5f)
                {
                    if (x * x + z * z > 26 * 26) continue;
                    all++;
                    var (a, b) = (middle.X + x, middle.Z + z);
                    var other = Math.Abs(earth.Was(a, b) - earth.High(a, b)) > 0.15f;
                    if (other) dug++;
                    else if (!paint.Any(p => DragonPrey.Flat(p.At - new Vector3(a, 0, b)) < p.Radius)) whole++;
                }
            var (high, pits, left) = (earth.Wall(), earth.Pits(44), ground.LeftOut());
            told.Add($"{kind} {seed}: {fight.Hunt.Clock - fight.Began:0} s, torn up {100.0 * dug / all:0} %, as it was {100.0 * whole / all:0} %; highest wall {high.High:0.00}, deepest {earth.Deepest():0.00}, no way out on foot from {pits.All:0.0} m2; {ground.Count}; left out: {left}");
            // Whenever all of her comes down there is a great crater, however torn the ground is by then.
            foreach (var (when, bomb) in fight.Hunt.Signs.Where(static s => s.Sign.What == DragonDoes.Bomb && s.Sign.Phase == DragonPhase.Now).Select(static s => (s.At, s.Sign.At)))
                if (!earth.Dug.Any(d => d is { Paint: false, Heap: false, Radius: > 7 } && DragonPrey.Flat(d.At - bomb) < 1.6)) bad.Add($"{kind} {seed}: she fell on {bomb:0.0} at {when:0} s and made no crater");
            // Six minutes with four of them, her health running down by the clock. She has only so many bites for all of her health (HuntNumbers.DigsInAll), so this shorter fight leaves less than it did (60 to 64 %) when they had no end.
            // What a fight of its real length leaves is as much as ever: HuntLengthTests holds that.
            if (dug < 0.35 * all) bad.Add($"{kind} {seed}: only {100.0 * dug / all:0} % torn up");
            if (whole > 0.47 * all) bad.Add($"{kind} {seed}: {100.0 * whole / all:0} % as it was");
            if (high.High > wall) bad.Add($"{kind} {seed}: a wall of {high.High:0.00} m at {high.At}");
            // Among humps the middle of a heap may lie a hand higher than the ground it was measured at.
            if (earth.Raised() is var up && up.By > HuntGround.HeapHigh + (kind == "humps" ? 0.05f : 0) || earth.Hangs > 0) bad.Add($"{kind} {seed}: thrown earth {up.By:0.00} m high at {up.At}, hangs in {earth.Hangs} places");
            if (earth.Deepest() > HuntGround.Deepest + 0.25f) bad.Add($"{kind} {seed}: {earth.Deepest():0.00} m deep");
            // Where one doesn't walk out one jumps: nowhere is a wall higher than that. But that is no more than a corner somewhere.
            if (pits.All > 12) bad.Add($"{kind} {seed}: {pits.All:0} m2 round {pits.At} nobody walks out of");
            if (ground.Count.Late > 0) bad.Add($"{kind} {seed}: {ground.Count.Late} too late");
            foreach (var great in (string[])["Dive", "Pounce", "Slam", "Fall", "Spit", "Trench", "Edge"])
                if (left.Contains($"{great} dropped", StringComparison.Ordinal)) bad.Add($"{kind} {seed}: {great} dropped");
        }
        foreach (var one in told) TestContext.Current.TestOutputHelper?.WriteLine(one);
        Assert.True(bad.Count == 0, string.Join('\n', bad.Concat(told)));
    }

    [Fact]
    public void AStepThatIsUsedUpPutsABlastOffAndLosesNone()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        // While she hangs in the net the land is gone over; then the server has no time left at all.
        Run(ground, floor, 15);
        earth.StepMs = 0;
        ground.Struck(HuntScar.Pounce, new(4, 0, 6));
        ground.Struck(HuntScar.Slam, new(-9, 0, 6));
        ground.Struck(HuntScar.Trench, new(-10, 0, -10), Vector3.UnitX, 20, 0.5);
        var most = 0;
        for (var t = 0.0; t < 8; t += Step)
        {
            var had = earth.Dug.Count;
            ground.Step(Step, []);
            floor.Look();
            most = Math.Max(most, earth.Dug.Count - had);
        }
        Assert.Equal(1, most);
        Assert.Equal((0, 0), (ground.Count.Late, ground.Queued));
        Assert.InRange(earth.Was(4, 6) - earth.High(4, 6), 1.35f, 1.65f);
        Assert.InRange(earth.Was(-9, 6) - earth.High(-9, 6), 1.35f, 1.65f);
        for (var x = -9f; x <= 9; x++) Assert.True(earth.Was(x, -10) - earth.High(x, -10) > 0.6f, $"the trench at {x}");
    }

    /// <summary>
    /// What the game has there goes before what has been reckoned: the first lab's later bites were a third as deep as they should have been. But where it has sunk since the land was looked at, a blow goes no deeper
    /// than so far under that (<see cref="HuntGround.DeepestHole"/>).
    /// </summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(-0.6f)]
    [InlineData(0.8f)]
    public void WhereTheGroundIsNotAsReckonedABlowStillDigsAsDeepUnderIt(float by)
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        Run(ground, floor, 20);
        earth.Rises(new(6, 6), 9, by);
        ground.Struck(HuntScar.Pounce, new(6, 0, 6));
        Run(ground, floor, 0.2);
        var deep = Math.Min(1.5f, HuntGround.DeepestHole + Math.Min(by, 0));
        Assert.InRange(by - earth.High(6, 6), deep - 0.2f, deep + 0.2f);
    }

    /// <summary>On a gentle slope that has sunk since the land was looked at her great hole is as deep under it as on one that hasn't: its rim is where its ball meets the ground, not where the ball is widest.</summary>
    [Fact]
    public void WhereASlopeHasSunkHerGreatHoleIsAsDeepUnderIt()
    {
        float Deep(float by)
        {
            var earth = new FakeEarth(static (_, z) => 0.2f * z) { NoBowls = true };
            var (floor, ground) = Clearing(earth);
            Run(ground, floor, 20);
            earth.Rises(new(6, 6), 14, by);
            ground.Struck(HuntScar.Dive, new(6, 0, 6), Vector3.UnitX);
            Run(ground, floor, 0.2);
            return earth.Was(4.5f, 6) + by - earth.High(4.5f, 6);
        }
        Assert.InRange(Deep(-0.5f), Deep(0) - 0.1f, Deep(0) + 0.1f);
    }

    /// <summary>Where nothing has been dug yet her hole is as deep as her clips have her lie in it, where she lies: a little behind the place she falls on.</summary>
    [Fact]
    public void OnWholeGroundSheLiesAsDeepAsHerClipsHaveIt()
    {
        var earth = new FakeEarth { NoBowls = true };
        var (floor, ground) = Clearing(earth);
        Run(ground, floor, 3);
        var said = ground.DivesTo(new(4, 0, 6), Vector3.UnitZ)!.Value;
        Assert.InRange(said, HuntWay.Lies, HuntGround.DiveDeep);
        ground.Struck(HuntScar.Dive, new(4, 0, 6), Vector3.UnitZ);
        Run(ground, floor, 1);
        Assert.InRange(-earth.High(4, 6 - HuntWay.LiesBehind), said - 0.05f, said + 0.05f);
    }

    [Fact]
    public void LateInALongFightHerGreatCraterStillOpens()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        WildDice dice = new(9);
        for (var i = 0; i < 400; i++)
        {
            ground.Struck(HuntScar.Kick, new((float)dice.Between(-26, -6), 0, (float)dice.Between(-26, 26)));
            Run(ground, floor, 0.6);
        }
        Assert.True(ground.Count.Started > 200, $"{ground.Count}");
        Assert.True(ground.DivesTo(new(14, 0, 8)) >= 2.4f);
        ground.Struck(HuntScar.Dive, new(14, 0, 8));
        Run(ground, floor, 1);
        Assert.InRange(earth.Was(14, 8) - earth.High(14, 8), 2.4f, 3);
    }

    /// <summary>In one dive of five there was no great crater: her own gobs had torn the place up while she climbed.</summary>
    [Fact]
    public void WhereHerGobsHaveTornItUpMeanwhileHerGreatCraterStillOpens()
    {
        var earth = new FakeEarth();
        var (floor, ground) = Clearing(earth);
        Vector3 at = new(4, 0, 6);
        Run(ground, floor, 3);
        Assert.True(ground.DivesTo(at) >= 2.4f);
        ground.Struck(HuntScar.Spit, at);
        ground.Struck(HuntScar.Spit, at + new Vector3(3, 0, 1));
        Run(ground, floor, 1);
        // She would rather choose another one now, but she is on her way.
        Assert.True(floor.Dug(at) > HuntGround.DivesInto);
        var said = ground.DivesTo(at, Vector3.UnitZ)!.Value;
        // From where the gobs have sunk its middle, and that is no more than a hand's width.
        Assert.InRange(said, 2.4f, HuntGround.DiveDeep + 0.2f);
        ground.Struck(HuntScar.Dive, at);
        Run(ground, floor, 1);
        // Where she lies it is as deep as was said.
        Assert.InRange(-earth.High(at.X, at.Z - HuntWay.LiesBehind), said - 0.05f, said + 0.05f);
        earth.Destroys = FireDestroys.Nothing;
        Assert.Equal(0, ground.DivesTo(new(-10, 0, -10)));
    }

    [Fact]
    public void OfAHeapHalfTakenByACraterNothingIsLeftStandingAtItsRim()
    {
        // Heaps lie all round where she comes down, at every distance from her crater's rim.
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var earth = new FakeEarth { Watches = HuntGround.GreatWall + 0.03f };
            var (floor, ground) = Clearing(earth, seed);
            for (var i = 0; i < 6; i++)
            {
                ground.Struck(HuntScar.Fall, new(8 * MathF.Cos(i), 0, 8 * MathF.Sin(i)));
                Run(ground, floor, 2);
            }
            ground.Struck(HuntScar.Dive, new(0, 0, 0));
            Run(ground, floor, 3);
            Assert.True(earth.Wall().High <= HuntGround.GreatWall + 0.05f, $"seed {seed}: {earth.Wall()}; {string.Join("; ", earth.Walled)}");
        }
    }

    /// <summary>The game says how high the ground is under a place, not over it: up a hillside it has to be asked from higher up.</summary>
    [Fact]
    public void TheLandIsKnownUpAHillsideToo()
    {
        static float High(Vector3 at) => Math.Max(0, 1.5f * (at.X - 10));
        HuntLand land = new(at => at.Y + 8 >= High(at) ? High(at) : null, static _ => null, default);
        for (var i = 0; i < 1000 && !land.Done; i++) land.Step(double.PositiveInfinity);
        Assert.True(land.Done);
        Assert.True(land.Knows(new(30, 0, 0), 6));
        Assert.Equal(30, land.High(new(30, 0, 0.5f))!.Value, 0.01f);
        // Farther out it is asked for when it is wanted.
        Assert.False(land.Knows(new(0, 0, 70), 6));
        Assert.Null(land.High(new(0, 0, 70)));
        for (var i = 0; i < 10; i++) land.Step(double.PositiveInfinity);
        Assert.True(land.Knows(new(0, 0, 70), 6));
        Assert.Equal(0, land.High(new(0.5f, 0, 70.5f)));
    }

    [Fact]
    public void WhatFallsIsNoLongerInHerWay()
    {
        var one = new EntityId(77);
        var earth = new FakeEarth { Stands = [new("Tree_Oak", new(FakeHunt.Bait.X + 8, FakeHunt.Bait.Y - 1, FakeHunt.Bait.Z + 8), new(FakeHunt.Bait.X + 10, FakeHunt.Bait.Y + 20, FakeHunt.Bait.Z + 10), one)] };
        var (floor, ground) = Clearing(earth);
        Assert.False(floor.Bears(new(9, 0, 9)));
        earth.Fallen.Add(one);
        ground.Step(Step, []);
        Assert.True(floor.Bears(new(9, 0, 9)));
    }

    /// <summary>Where her line of fire runs through a crater she has fallen into, a piece of it bursts on the bottom: it gets whoever is down there, and whoever stands beside it is as far from it as on the meadow.</summary>
    [Fact]
    public void ALineOfFireGetsWhoeverIsDownInHerGreatCrater()
    {
        var (down, got, beside) = (0, 0, 0);
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = new FakeHunt(seed: seed, clearing: true, land: new FakeEarth());
            hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
            hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
            hunt.Until(HuntStage.Loose);
            hunt.Hunters.Clear();
            // Whoever has only just come is spared for a moment.
            (hunt.Hunters[FakeHunt.Bo], hunt.Hunters[FakeHunt.Cy]) = (new(FakeHunt.Bo, "", hunt.Beside(-25, -25)), new(FakeHunt.Cy, "", hunt.Beside(25, -25)));
            hunt.Until(h => h.Mind.Blow == HuntBlow.None && h.Mind.Moving == HuntMove.None, 20);
            hunt.Put(FakeHunt.Ada, hunt.Beside(0, 18));
            hunt.Mind.Scarred!.Struck(HuntScar.Dive, hunt.Beside(0, 27));
            for (var i = 0; i < 90 && hunt.Mind.Order(new(HuntBlow.Line, null), FakeHunt.Ada) != HuntDo.Begins; i++) hunt.Step();
            HuntSign? deep = null;
            for (var (end, seen) = (hunt.Clock + 8, hunt.Signs.Count); hunt.Clock < end && deep is null; hunt.Step())
                for (; seen < hunt.Signs.Count; seen++)
                    if (hunt.Signs[seen].Sign is { What: DragonDoes.Erupts, Phase: DragonPhase.Sign } sign && hunt.Floor!.Dug(sign.At) > HuntNumbers.PoolHigh + 0.1f) deep ??= sign;
            if (deep is not { } piece) continue;
            down++;
            // Her jet has gone out before they are there: it gets whoever is under it, and two at the same moment are one.
            hunt.For(piece.Seconds - 0.15);
            hunt.Put(FakeHunt.Bo, piece.At);
            hunt.Put(FakeHunt.Cy, piece.At + new Vector3(piece.Way.Z, 0, -piece.Way.X) * (HuntNumbers.SeamWide + 0.4f));
            hunt.For(0.4);
            if (hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Bo && h.Harm.Blow == HuntBlow.Line && h.Harm.From == piece.At)) got++;
            if (hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Cy)) beside++;
        }
        Assert.True(down >= 3 && got == down && beside == 0, $"{down} pieces on the bottom, {got} got somebody there, {beside} somebody beside it");
    }

    /// <summary>Her feet know the ground thirty metres round the middle of the clearing, and her line of fire runs farther. Up a slope out there it still burns on the ground, and gets whoever stands on it: in lab f2 it lay five metres under them.</summary>
    [Theory]
    [InlineData(0.3f)]
    [InlineData(-0.3f)]
    public void HerLineOfFireLiesOnTheGroundAlsoWhereHerFeetDontKnowIt(float slope)
    {
        var (far, got, off) = (0, 0, 0);
        for (ulong seed = 1; seed <= 4; seed++)
        {
            FakeEarth earth = new((x, z) => Math.Clamp(Math.Max(Math.Abs(x), Math.Abs(z)) - 20, 0, 40) * slope);
            var hunt = new FakeHunt(seed: seed, clearing: true, land: earth);
            hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
            hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
            hunt.Until(HuntStage.Loose);
            hunt.Hunters.Clear();
            hunt.Hunters[FakeHunt.Bo] = new(FakeHunt.Bo, "", hunt.Beside(-20, -20));
            hunt.Until(h => h.Mind.Blow == HuntBlow.None && h.Mind.Moving == HuntMove.None, 20);
            // Forward first: from where she was all of her line lies on ground that her feet know.
            hunt.Put(FakeHunt.Ada, hunt.Beside(0, 20));
            if (hunt.Mind.Order(new(HuntBlow.Leap, null), FakeHunt.Ada) != HuntDo.Begins) continue;
            hunt.Until(h => h.Mind.Blow == HuntBlow.None && h.Mind.Moving == HuntMove.None, 10);
            hunt.Put(FakeHunt.Ada, hunt.Beside(0, 18));
            // Where her trench takes something the ground is looked at again, and her feet know it from then on. Not where it takes nothing.
            earth.Refuses = true;
            for (var i = 0; i < 90 && hunt.Mind.Order(new(HuntBlow.Line, null), FakeHunt.Ada) != HuntDo.Begins; i++) hunt.Step();
            HuntSign? last = null;
            for (var (end, seen) = (hunt.Clock + 8, hunt.Signs.Count); hunt.Clock < end && last is null; hunt.Step())
                for (; seen < hunt.Signs.Count; seen++)
                {
                    if (hunt.Signs[seen].Sign is not { What: DragonDoes.Erupts, Phase: DragonPhase.Sign } sign) continue;
                    // The crater of her leap may be in the way.
                    if (sign.At.Y - earth.Was(sign.At.X, sign.At.Z) is < -2.2f or > 0.6f) off++;
                    if (hunt.Floor!.First(sign.At) is null && Math.Abs(earth.Was(sign.At.X, sign.At.Z)) > HuntNumbers.PoolHigh + 1) last ??= sign;
                }
            if (last is not { } piece) continue;
            far++;
            hunt.For(piece.Seconds - 0.15);
            hunt.Put(FakeHunt.Bo, piece.At with { Y = earth.High(piece.At.X, piece.At.Z) });
            hunt.For(0.4);
            if (hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Bo && h.Harm.Blow == HuntBlow.Line && h.Harm.From == piece.At)) got++;
        }
        Assert.True(far >= 3 && got == far && off == 0, $"{far} pieces far up or down there, {got} got somebody; {off} lay under the ground or over it");
    }

    // ---------------------------------------------------------------------------------------------- with her in it

    /// <summary>So far from where it began, and she is in another place. And so long she is in one place at most by the fight's own rules, dug or not: a leap is the way out of a place, and it rests.</summary>
    private const float SamePlace = 4;
    private const double StaysAtMost = 30;

    /// <summary>The fight as in the hunt, over ground that is torn up: she goes on walking, leaping and striking, her feet on the new ground; and whoever stands in a hole is still struck.</summary>
    [Fact]
    public void SheFightsOnInWhatSheHasMadeAndNeverGetsStuck()
    {
        Dictionary<HuntBlow, int> blows = [];
        HashSet<HuntMove> moves = [];
        var (stuck, breathing, struckBelow, deepest, lowest, airborne) = (0.0, 0.0, 0, 0f, 0f, 0.0);
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var earth = new FakeEarth();
            var hunt = new FakeHunt(seed: seed, clearing: true, land: earth);
            hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
            hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
            hunt.Until(HuntStage.Loose);
            WildDice dice = new(seed * 41);
            for (var i = 0; i < 40; i++)
            {
                var spot = new Vector3((float)dice.Between(-20, 20), 0, (float)dice.Between(-20, 20));
                hunt.Mind.Scarred!.Struck((HuntScar)dice.Whole(0, 5), spot);
                hunt.For(0.3);
            }
            (Vector3 Ada, Vector3 Bo) to = (hunt.At(5, 5), hunt.At(-5, -5));
            hunt.Put(FakeHunt.Ada, hunt.At(6, 12));
            hunt.Put(FakeHunt.Bo, hunt.At(-14, 4));
            var (spotWas, since, breath, last) = (hunt.Mind.Way!.Feet, 0.0, 0.0, HuntBlow.None);
            var stood = spotWas;
            for (var t = 0.0; t < 180 && hunt.Mind.Stage == HuntStage.Loose && !hunt.Mind.Over; t += Step)
            {
                if (dice.Whole(1, 60) == 1) to.Ada = new((float)dice.Between(-20, 20), 0, (float)dice.Between(-20, 20));
                if (dice.Whole(1, 60) == 1) to.Bo = new((float)dice.Between(-20, 20), 0, (float)dice.Between(-20, 20));
                foreach (var (who, there) in ((EntityId, Vector3)[])[(FakeHunt.Ada, to.Ada), (FakeHunt.Bo, to.Bo)])
                {
                    var from = hunt.Hunters[who].At with { Y = 0 };
                    var way = there - from;
                    var at = way.Length() > 1 ? from + Vector3.Normalize(way) * 5 * (float)Step : from;
                    // They walk on what there is.
                    hunt.Put(who, at with { Y = earth.High(at.X, at.Z) });
                }
                var harmed = hunt.Harmed.Count;
                hunt.Step();
                if (hunt.Harmed.Count > harmed && hunt.Harmed[^1].Harm.Who is var hit && hunt.Hunters[hit].At.Y < -1) struckBelow++;
                var feet = hunt.Mind.Way!.Feet;
                if (hunt.Mind.Way.Part is HuntPart.Stands or HuntPart.Goes)
                {
                    var under = feet.Y - earth.High(feet.X, feet.Z);
                    lowest = Math.Min(lowest, under);
                    airborne = Math.Max(airborne, under);
                    deepest = Math.Max(deepest, -feet.Y);
                }
                if (hunt.Mind.Blow != last && hunt.Mind.Blow != HuntBlow.None) blows[hunt.Mind.Blow] = blows.GetValueOrDefault(hunt.Mind.Blow) + 1;
                last = hunt.Mind.Blow;
                moves.Add(hunt.Mind.Moving);
                // In one place: she stands no farther from where that began, has not leapt from it, and is not on a walk. Her breath holds her longer than anything else she does, and is counted beside it.
                if (hunt.Mind.Moving is HuntMove.WalksIn or HuntMove.Walks or HuntMove.WalksOut) { }
                else if (HuntStroke.IsFire(hunt.Mind.Blow)) breath += Step;
                else since += Step;
                if (hunt.Mind.Way.Part == HuntPart.Stands)
                {
                    if (Vector3.Distance(feet with { Y = 0 }, spotWas with { Y = 0 }) > SamePlace || Vector3.Distance(feet with { Y = 0 }, stood with { Y = 0 }) > SamePlace) (spotWas, since, breath) = (feet, 0, 0);
                    stood = feet;
                }
                (stuck, breathing) = (Math.Max(stuck, since), Math.Max(breathing, since + breath));
            }
            Assert.True(earth.Deepest() <= HuntGround.Deepest + 0.05f);
        }
        TestContext.Current.TestOutputHelper?.WriteLine($"longest on one spot {stuck:0.0} s apart from her breath, {breathing:0.0} s with it, struck in a hole {struckBelow} times, her feet down to {deepest:0.0} m, off the ground {lowest:0.00} to {airborne:0.00} m, moves {string.Join(' ', moves)}, blows {string.Join(' ', blows.Select(b => $"{b.Key} {b.Value}"))}");
        Assert.True(blows.GetValueOrDefault(HuntBlow.Leap) >= 6, "she leaps");
        Assert.Contains(HuntMove.WalksIn, moves);
        Assert.InRange(stuck, 0, StaysAtMost);
        Assert.True(struckBelow > 0);
        Assert.InRange(deepest, 0.8f, HuntGround.Deepest + 0.1f);
    }

    [Fact]
    public void SheSinksIntoWhatIsDugUnderHerAndLeansWithIt()
    {
        var earth = new FakeEarth();
        var hunt = new FakeHunt(clearing: true, land: earth);
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        hunt.Hunters.Clear();
        hunt.For(1);
        var feet = hunt.Mind.Way!.Feet;
        // A crater ahead of her: her head end goes down.
        var ahead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(hunt.Mind.Way.Yaw));
        hunt.Mind.Scarred!.NetHangs = false;
        hunt.Mind.Scarred!.Struck(HuntScar.Fall, feet + ahead * 3.5f);
        hunt.For(3);
        var under = earth.High(feet.X, feet.Z);
        Assert.InRange(hunt.Mind.Way.Feet.Y - under, -0.3f, 0.3f);
        var nose = Vector3.Transform(Vector3.UnitZ, hunt.Flown[^1].Attitude).Y;
        Assert.True(nose < -0.05f, $"nose {nose:0.00}");
        // Her feet stay where they stand while she leans.
        Assert.InRange(Vector3.Distance(hunt.Feet with { Y = 0 }, hunt.Mind.Way.Feet with { Y = 0 }), 0, 0.2f);
    }

    /// <summary>In the lab she lay dazed on a slope as if it were level, with her head a metre deep in it, and nobody got to her. Nobody had dug there.</summary>
    [Theory, InlineData(0.12f, 0.12f), InlineData(-0.17f, 0), InlineData(0, 0.17f), InlineData(0.268f, 0), InlineData(-0.19f, -0.19f), InlineData(0, 0.268f), InlineData(0, -0.268f)]
    public void WhereSheLiesDazedSheLiesAlongTheSlope(float right, float ahead)
    {
        var earth = new FakeEarth((x, z) => right * x + ahead * z);
        var hunt = new FakeHunt(clearing: true, land: earth);
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        hunt.Hunters.Clear();
        for (var i = 0; i < 200 && hunt.Mind.Stage != HuntStage.Dazed; i++)
        {
            _ = hunt.Hit(FakeHunt.Bo, 0.05);
            hunt.For(0.2);
        }
        Assert.Equal(HuntStage.Dazed, hunt.Mind.Stage);
        hunt.For(2);
        Assert.False(hunt.Floor!.IsDug);
        Assert.True(hunt.Rests);
        var (feet, attitude) = (hunt.Mind.Way!.Feet, hunt.Flown[^1].Attitude);
        foreach (var part in (Vector3[])[new(-0.89f, 0, 5.41f), new(0, 0, -4), new(-3, 0, 0), new(3, 0, 0)])
        {
            var at = feet + Vector3.Transform(part, attitude);
            Assert.InRange(at.Y - earth.High(at.X, at.Z), -0.3f, 0.3f);
        }
        // Whoever finishes her there stands on that ground beside her head, on foot and at the end, and nowhere over it or in it.
        Hill hill = new(feet, attitude, earth);
        Vector3 start = new(-3.4f, 0, 5.2f);
        start.Y = hill.Ground(new(start.X, start.Z))!.Value;
        var why = "";
        Assert.True(FinishWay.Plan(start, Quaternion.Identity, hill, Slope.Of(attitude), 1, out var way, no => why = no) == Probe.Yes, why);
        for (var t = 0.0; t < way!.Walks; t += 0.05) Stands(way.Walk(t).Position);
        for (var t = 0.0; t < FinishTimes.Ends; t += 0.05)
            if (t is < FinishWay.OnHer - 0.5 or > FinishWay.Down) Stands(way.Acts(t).Position);

        void Stands(Vector3 on)
        {
            var at = feet + Vector3.Transform(on, attitude);
            Assert.InRange(at.Y - earth.High(at.X, at.Z), -0.15f, 0.15f);
        }
    }

    private sealed class Hill(Vector3 feet, Quaternion attitude, FakeEarth earth) : IClimbLand
    {
        /// <summary>In her own metres, as <see cref="FinishWay"/> asks: how far up or down along her own up the ground is.</summary>
        public float? Ground(Vector2 at)
        {
            var over = feet + Vector3.Transform(new(at.X, 0, at.Y), attitude);
            return Vector3.Transform(over with { Y = earth.High(over.X, over.Z) } - feet, Quaternion.Inverse(attitude)).Y;
        }
        public bool Wet(Vector3 ground) => false;
        public Probe Clear(Vector3 from, Vector3 to) => Probe.Yes;
    }
}
