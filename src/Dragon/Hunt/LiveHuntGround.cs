// SPDX-License-Identifier: MIT
#pragma warning disable KILNX038  // as for the ride on a wild one (LiveDragonRides)
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The ground of one hunt in the running game: the blasts that dig and blacken it and the earth that is thrown up beside them (<see cref="HuntGround"/> says where; nothing is kept over a restart), whose land a place is, and the trees and rocks that
/// break with it. Bases and what a server protects go by the same rules as for a tamed dragon's fire (<see cref="LiveOwnTrench"/>, <see cref="LiveOwnTrees"/>). Where nobody can tell what is there, nothing
/// happens.
/// </summary>
internal sealed class LiveHuntGround : IHuntGroundWorld
{
    /// <summary>So far round the bait what stands there is known by one look; what is farther out is asked for by itself.</summary>
    private const float Round = 45, Within = 52;
    /// <summary>
    /// That look is good for so many seconds (a tamed dragon's fire goes over new land all the time, this one stays where it is), and takes so many milliseconds of a step at the most: on a server with
    /// long steps it took 7 ms, and was old before the next was through (lab, 12-25). A base is asked for anew with every blast.
    /// </summary>
    private const double LookKept = 12, LookMost = 1.5;
    /// <summary>Seconds after which the trees and rocks round the bait are looked at again, and how high over and under it.</summary>
    private const double LookAgain = 30;
    private const float LookHigh = 25;
    /// <summary>Metres: so deep a place may be wet before it counts as water.</summary>
    private const double Wet = 0.1;

    private readonly LiveWorld _world;
    private readonly LiveDragons _sky;
    private readonly WorldPosition _bait;
    private readonly EntityId _dragon, _rider;
    private readonly string _who;
    private readonly OwnDiveLand? _land;
    private BuildJob? _bowl;
    private bool _ended;
    private readonly Logger _log;
    private readonly LiveOwnTrench _trench;
    private readonly HuntVaults _vaults = new(Cells);
    private readonly LiveOwnTrees _trees;
    private readonly ConcurrentQueue<(Action<bool> Changed, bool Did)> _answers = new();
    private readonly List<EntityId> _down = [];
    private double _looked;
    private bool _refused, _broken;
    private int _dug, _unchanged, _left, _felled, _heaps;
    private HuntGroundCount _count;
    private double _longest;
    private string _worst = "";
    private Func<string>? _leftOut;
    /// <summary>How often each reason has left a place whole, for the first few of them with the place.</summary>
    private readonly Dictionary<string, int> _whole = [];
    /// <summary>The most milliseconds each part of a step has taken: for the line at the end. And what they have taken in this one.</summary>
    private readonly Dictionary<string, double> _parts = [], _step = [];
    /// <summary>Blasts whose props haven't been broken yet: one in each step, the ground comes first.</summary>
    private readonly Queue<(OwnBlast Blast, bool WildOnly)> _props = [];

    /// <summary>While the game digs her great hole; whose steps it hears the end of; and when this one began for the hunt.</summary>
    private HuntDigWatch? _watch;
    private TickEvents? _ticks;
    private long _began;

    /// <param name="around">Begins a look at what stands between two corners.</param>
    /// <param name="rider">The rider for a tamed dragon's dive, so base build rights and terrain damage belong to them; none for a wild dragon fight.</param>
    internal LiveHuntGround(LiveWorld world, LiveDragons sky, Func<WorldPosition, WorldPosition, IHuntLook> around, WorldPosition bait, EntityId dragon, Logger log, EntityId rider = default)
    {
        (_world, _sky, _bait, _dragon, _rider, _log) = (world, sky, bait, dragon, rider, log);
        if (!rider.IsNone) _land = new(Players.Find(rider));
        _who = rider.IsNone ? "The hunt" : "A tamed dragon's dive";
        _trench = new(world, sky, log, static one => new(one) { Kept = LookKept, Most = LookMost }) { Who = _who, Vaults = Vault };
        _trees = new(_trench, around, place => sky.Ground(place), log)
        {
            MayBreak = rider.IsNone ? null : foot => Allowed(foot, OwnNumbers.TreeStands, false),
            Down = tree =>
            {
                _down.Add(tree);
                _felled++;
            },
        };
        _trees.Trees.Counts = static name => OwnTrees.IsTree(name) || OwnTrees.IsRock(name);
        if (rider.IsNone) _trees.Trees.Comes(dragon);
        else _trees.Trees.Begins(dragon, rider);
    }

    public FireDestroys Destroys => Settings.Rules.FireDestroys;

    private bool Allowed(WorldPosition at, float radius, bool wildOnly)
    {
        if (_land is null) return true;
        if (_ended || Destroys == FireDestroys.Nothing) return false;
        try
        {
            return _land.Allowed(at, radius, wildOnly || Destroys != FireDestroys.AlsoBases)
                && (_trench.Whose(_rider, at, radius) switch
                {
                    OwnLand.Wild => true,
                    OwnLand.Theirs => !wildOnly && Destroys == FireDestroys.AlsoBases,
                    _ => false,
                });
        }
        catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException or ArgumentException or NotSupportedException or KeyNotFoundException)
        {
            Broken(e);
            return false;
        }
    }

    public double StepMs => 4;

    private void Times(string part, long from)
    {
        var took = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
        _parts[part] = Math.Max(_parts.GetValueOrDefault(part), took);
        _step[part] = _step.GetValueOrDefault(part) + took;
    }

    public string Spent => string.Join(", ", _step.Where(static p => p.Value >= 0.2).OrderByDescending(static p => p.Value).Select(static p => string.Create(CultureInfo.InvariantCulture, $"{p.Key} {p.Value:0.0}")));

    private T Timed<T>(string part, Func<LiveHuntGround, Vector3, T> asks, Vector3 at)
    {
        var from = Stopwatch.GetTimestamp();
        var said = asks(this, at);
        Times(part, from);
        return said;
    }

    public float? Ground(Vector3 at) => Timed("heights", static (of, at) => of._sky.Ground(of.At(at with { Y = at.Y + 8 })) is { } ground ? (float?)(ground - of._bait.Y) : null, at);

    public void Expects(Vector3 at) => _ = Ready(at);

    public bool Ready(Vector3 at)
    {
        var place = At(at);
        // One look round the bait serves the whole clearing. It has to be asked for in every step, or it is let go.
        var far = at.X * at.X + at.Z * at.Z > Within * Within;
        _trench.Expects(!_rider.IsNone ? _rider : far ? _dragon : EntityId.None, far ? place : _bait);
        return _trench.Knows(place);
    }

    public OwnLand Whose(Vector3 at, float radius, HuntDig? place = null)
    {
        var from = Stopwatch.GetTimestamp();
        var whose = _trench.Whose(_rider, At(at), radius, place);
        Times("whose", from);
        if (whose == OwnLand.Spared)
        {
            // Without the place nobody can say whether it was right to leave it.
            var why = _trench.LastSpared;
            var times = _whole[why] = _whole.GetValueOrDefault(why) + 1;
            if (times <= 3) _log.Info(string.Create(CultureInfo.InvariantCulture, $"{_who}: the ground is left whole for {why}, {at.X:0.0} {at.Y:0.0} {at.Z:0.0} from the {(_land is null ? "bait" : "center")} ({radius:0.0} m round)"));
        }
        return whose;
    }

    public string LastSpared => _trench.LastSpared;

    public bool Precious(Vector3 at, float within)
    {
        var from = Stopwatch.GetTimestamp();
        var near = _trench.Precious(At(at), within);
        Times("precious", from);
        return near;
    }

    public OwnLand Asked(Vector3 at, float radius)
    {
        var whose = Timed("asked", (of, there) => of._trench.Whose(of._rider, of.At(there), radius), at);
        return _land is not null && whose is OwnLand.Wild or OwnLand.Theirs && !Allowed(At(at), radius, false) ? OwnLand.Spared : whose;
    }

    /// <summary>So far over the land a bowl clears what rises there, in metres; and how fast it is cut: it is there within a few steps.</summary>
    internal const float BowlClears = 5;
    private const int BowlCells = 12288;
    private const double BowlMs = 2;

    /// <summary>
    /// A bowl is cut cell by cell, as More Spells' Orbital Strike cuts its own: only the land, nothing that is built, and nothing is ever added. Written as the game's own tools write, so on wild land it is gone after a restart.
    /// </summary>
    public void Bowls(in HuntDig dig, Func<Vector3, float?> was, Action<bool> changed)
    {
        var from = Stopwatch.GetTimestamp();
        try
        {
            if (!(Capabilities.Is("kiln.build") && Build.Available && Build.JobsAvailable) || Build.Grid is not { } grid)
            {
                _answers.Enqueue((changed, false));
                return;
            }
            var (cut, middle, half, size) = (dig, dig.At, dig.Radius, grid.CellSize);
            // Of each column once: how high the bowl's ground is there, from the grid's own zero.
            var floors = new Dictionary<(int, int), float>();
            var (low, high) = (float.MaxValue, float.MinValue);
            var (first, last) = (Build.CellOf(At(middle - new Vector3(half, 0, half))), Build.CellOf(At(middle + new Vector3(half, 0, half))));
            for (var x = first.X; x <= last.X; x++)
                for (var z = first.Z; z <= last.Z; z++)
                {
                    var at = new Vector3((float)(grid.Origin.X + (x + 0.5) * size - _bait.X), middle.Y, (float)(grid.Origin.Z + (z + 0.5) * size - _bait.Z));
                    if (was(at) is not { } land || cut.Floor(land, at) is not { } floor) continue;
                    floors[(x, z)] = (float)(floor + _bait.Y - grid.Origin.Y);
                    (low, high) = (Math.Min(low, floor), Math.Max(high, land));
                }
            if (floors.Count == 0)
            {
                _answers.Enqueue((changed, false));
                return;
            }
            var box = CellBox.FromCorners(Build.CellOf(At(middle with { Y = low })) with { X = first.X, Z = first.Z }, Build.CellOf(At(middle with { Y = high + BowlClears })) with { X = last.X, Z = last.Z });
            BuildJob? job = null;
            long checkedAt = -1;
            Voxel Cuts(CellPos cell, Voxel before)
            {
                if (_land is not null && checkedAt != job!.Progress.CellsProcessed)
                {
                    // Kiln rolls back the job if a later slice is no longer allowed.
                    if (!Allowed(At(middle), half + (float)size, true))
                        throw new InvalidOperationException("The ground here is protected.");
                    checkedAt = job.Progress.CellsProcessed;
                }
                if (before.IsBuilding || before.IsAir || before.Material == 0 || !floors.TryGetValue((cell.X, cell.Z), out var floor)) return before;
                var fill = (byte)Math.Clamp(Math.Round((floor / size - cell.Y) * 255), 0, 255);
                return fill < before.Fill ? Voxel.Of(before.Material, fill) : before;
            }
            job = Build.StartJob(box, Cuts, new BuildOptions
            {
                Actor = _rider,
                Flags = BuildFlags.GameSave | BuildFlags.RespectZones, Label = dig.Level > 0 ? "The place beside a dragon's head" : "The crater of a dragon's dive", CellsPerTick = BowlCells, MillisecondsPerTick = BowlMs, LoadTimeout = TimeSpan.FromSeconds(1),
            });
            if (_land is not null) _bowl = job;
            _ = Cut(job, changed, dig.Level > 0 ? "place beside her head" : "bowl round the crater of her dive");
            _watch?.Asks("bowl");
            Times("bowl", from);
            _props.Enqueue((new(At(middle), dig.Level > 0 ? dig.Level + 1 : Math.Min(half, 8), OwnStruck.Ground), dig.Level > 0));
        }
        catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Broken(e);
            _answers.Enqueue((changed, false));
        }
    }

    private async Task Cut(BuildJob job, Action<bool> changed, string what)
    {
        var did = false;
        try
        {
            var got = await job.Completed;
            did = got.Succeeded;
            if (did) _dug++;
            else _log.Info($"{_who}: no {what}: {got.Reason}");
        }
        catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException or OperationCanceledException) { Broken(e); }
        _answers.Enqueue((changed, did));
    }

    private VaultSays Vault(WorldPosition at, float radius, HuntDig? place)
    {
        if (Build.Grid is not { CellSize: HuntVaults.Cell } grid) return VaultSays.Walls;
        if (place is { } cut) place = cut with { At = cut.At with { Y = (float)(At(cut.At).Y - grid.Origin.Y) } };
        return _vaults.Says(at.X - grid.Origin.X, at.Y - grid.Origin.Y, at.Z - grid.Origin.Z, radius, place);
    }

    /// <summary>What the game's ground is made of there: its own earth and stone, and what is built of blocks.</summary>
    private static bool Cells(int x, int y, int z, int side, int high, Span<byte> into)
    {
        if (!Build.TryRead(new CellBox(x, y, z, side, high, side), out var cells)) return false;
        for (var i = 0; i < cells.Length; i++)
            // Land less than half full is air to whoever stands there; what is built keeps its colour where land keeps how full it is.
            into[i] = cells[i].IsBuilding || cells[i].Fill >= 128 ? cells[i].Material : (byte)0;
        return true;
    }

    public bool? Water(Vector3 at) => Timed("water", static (of, at) => of._land is not null && of._world.InTar(of.At(at)) ? true : of._world.Depth(of.At(at)) is { } deep ? deep > Wet : (bool?)null, at);

    public bool? Deadly(Vector3 feet) => Timed("shroud", static (of, at) => of._sky.Deadly(of.At(at)), feet);

    public void Digs(in HuntDig dig, Action<bool> changed)
    {
        if (!Allowed(At(dig.At), dig.Radius, dig.Heap))
        {
            _answers.Enqueue((changed, false));
            return;
        }
        if (dig.Heap)
        {
            Lays(dig, changed);
            return;
        }
        var at = At(dig.At);
        if (!dig.Paint && dig.Radius > HuntGround.DiveBall - 0.01f) Watches(dig.Radius);
        else _watch?.Asks(dig.Paint ? "paint" : "bite");
        var from = Stopwatch.GetTimestamp();
        try
        {
            // Unowned for the wild fight; owned by the rider for a tamed dive so the game holds it to their rights.
            _ = Answered(Terrain.Damage(at, dig.Radius, TerrainStrength.Tnt, new TerrainDamageOptions { Owner = _rider, Edit = dig.Paint ? TerrainEdit.DecayAdd : TerrainEdit.Remove }), dig.Radius, changed);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Broken(e);
            _answers.Enqueue((changed, false));
            return;
        }
        Times("blast", from);
        if (dig.Paint) return;
        // What stands there and is no part of the ground: furniture, fences, carts.
        _props.Enqueue((new(at, dig.Radius, OwnStruck.Ground), false));
    }

    /// <summary>Her great hole has been asked for: from this step on they are timed.</summary>
    private void Watches(float radius)
    {
        if (_watch is null && Kit.Ticks is { } ticks)
        {
            (_watch, _ticks) = (new(radius), ticks);
            ticks.Post += Over;
        }
        _watch?.Asks("hole");
    }

    private void Over(in TickInfo tick)
    {
        if (_watch?.Over(Stopwatch.GetElapsedTime(_began).TotalMilliseconds, tick.WallDeltaMs) is not { } line) return;
        _log.Info(line);
        WatchesNoMore();
    }

    private void WatchesNoMore()
    {
        _ticks?.Post -= Over;
        (_watch, _ticks) = (null, null);
    }

    internal bool SomeoneUnder(HuntDig dig)
    {
        var place = At(dig.At);
        bool Near(WorldPosition at) => Flat.Of(at).To(Flat.Of(place)) <= dig.Radius + HuntFlat.KeepsLoose;
        return _world.Arrivals.Exists(Near) || _world.InGame.Any(who => _world.PositionOf(who) is not { } at || Near(at));
    }

    /// <summary>
    /// A heap of thrown earth: of what lies there, a little way down. It is written as the game's own tools write (<see cref="BuildFlags.GameSave"/>): on wild land it is gone after a restart, as the holes
    /// are, and it costs no journal on disk.
    /// </summary>
    private void Lays(in HuntDig dig, Action<bool> changed)
    {
        var from = Stopwatch.GetTimestamp();
        try
        {
            // Include people lying down, late arrivals and the destinations of moves still in flight.
            if (!(Capabilities.Is("kiln.build") && Build.Available) || SomeoneUnder(dig) || Earth(dig) is not { } material)
            {
                _answers.Enqueue((changed, false));
                return;
            }
            // Build.Add normally waits up to 20 seconds for unloaded cells. The check above is only good this step.
            // An expired timeout still accepts a loaded box immediately (Build.Load).
            _ = Laid(Build.Add(BuildShape.Sphere(At(dig.At), dig.Radius), material, new BuildOptions
            {
                Actor = _rider, Flags = BuildFlags.GameSave | BuildFlags.RespectZones, Journal = false, LoadTimeout = TimeSpan.FromTicks(-1),
            }), dig, changed);
            _watch?.Asks("heap");
            Times("heap", from);
        }
        catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Broken(e);
            _answers.Enqueue((changed, false));
        }
    }

    /// <summary>The material of the ground a heap is to lie on; null: none that is earth or stone.</summary>
    private byte? Earth(in HuntDig dig)
    {
        foreach (var down in (float[])[0.25f, 0.75f])
        {
            // 1 to 127 are the land's own; what is built of has higher numbers.
            var material = Build.ReadCell(Build.CellOf(At(dig.At with { Y = dig.Lies - down }))).Material;
            if (material is > 0 and < 128) return material;
        }
        return null;
    }

    private async Task Laid(Task<BuildResult> asked, HuntDig dig, Action<bool> changed)
    {
        var did = false;
        try
        {
            var got = await asked;
            did = got.Changed;
            if (did)
            {
                _heaps++;
                Voxels?.Raised(dig.At, dig.Radius);
            }
            else if (got.Refused) _left++;
        }
        catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException or ArgumentException or OperationCanceledException) { Broken(e); }
        _answers.Enqueue((changed, did));
    }

    // ------------------------------------------------------------------------------------------------ her storm's floor

    private Laying? _laying;

    public IHuntCells? Voxels => Capabilities.Is("kiln.build") && Build.Available && Build.Grid is { CellSize: HuntVaults.Cell } grid
        ? _laying ??= new(this, new((float)(grid.Origin.X - _bait.X), (float)(grid.Origin.Y - _bait.Y), (float)(grid.Origin.Z - _bait.Z)))
        : null;

    /// <summary>Cells are written as the game's own tools write them, as the heaps are: on wild land all of it is gone after a restart, and it costs no journal on disk.</summary>
    private sealed class Laying(LiveHuntGround of, Vector3 corner) : IHuntCells
    {
        private static readonly BuildOptions As = new() { Flags = BuildFlags.GameSave | BuildFlags.RespectZones, Journal = false, Label = "A dragon's storm" };

        public Vector3 Corner => corner;
        public void Raised(Vector3 at, float radius) => of._world.Raised(this, of._bait, at, radius);

        public bool Read(CellBox box, Span<Voxel> into)
        {
            var from = Stopwatch.GetTimestamp();
            try { return Build.ReadInto(box, into); }
            catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException or ArgumentException)
            {
                of.Broken(e);
                return false;
            }
            finally { of.Times("floor read", from); }
        }

        public bool Write(CellBox box, ReadOnlySpan<Voxel> cells, ReadOnlySpan<bool> mask)
        {
            var from = Stopwatch.GetTimestamp();
            try
            {
                of._watch?.Asks("floor");
                return !Build.Write(box, cells, As, mask).Refused;
            }
            catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException or ArgumentException)
            {
                of.Broken(e);
                return false;
            }
            finally { of.Times("floor", from); }
        }
    }

    /// <summary>The game's names for a thing that lies about and can be picked up, on this update and the ones before.</summary>
    private static readonly string[] s_pickups = ["PickupItem", "RuntimePickupItem", "DynamicRuntimePickupItem"];
    /// <summary>They are asked for so often, in seconds.</summary>
    private const double LiesKept = 1;
    private readonly List<EntityId> _lies = [];
    private long _liesAt;
    private readonly HuntOwn _own = new(Spawned);

    public void Others(Vector3 middle, float radius, List<HuntBody> into)
    {
        var from = Stopwatch.GetTimestamp();
        var at = At(middle);
        try
        {
            // The fight's last look can be a step old and omits riders. Never teleport an attached
            // player separately from their mount, but keep earth off them and pending destinations too.
            foreach (var who in _world.InGame)
            {
                if (_world.PositionOf(who) is not { } here) continue;
                var i = into.FindIndex(body => body.Who == who);
                if (i >= 0) into[i] = into[i] with { At = Off(here) };
                else if (here.DistanceTo(at) <= radius) into.Add(new(who, Off(here), Loose: true));
            }
            foreach (var here in _world.Arrivals) into.Add(new(EntityId.None, Off(here), Loose: true));
            if (_liesAt == 0 || Stopwatch.GetElapsedTime(_liesAt).TotalSeconds >= LiesKept)
            {
                _liesAt = Stopwatch.GetTimestamp();
                _lies.Clear();
                foreach (var name in s_pickups) _lies.AddRange(Lying(name));
                _own.Forgets();
            }
            // Not under her own net and posts: the ground there is laid like the rest.
            foreach (var one in _own.Others(Kiln.Creatures.Near(at, radius)))
                if (one != _dragon && _world.PositionOf(one) is { } there) into.Add(new(one, Off(there)));
            foreach (var one in _lies)
                if (_world.PositionOf(one) is { } there && Math.Abs(there.X - at.X) <= radius && Math.Abs(there.Z - at.Z) <= radius) into.Add(new(one, Off(there), Loose: true));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Broken(e); }
        Times("about the floor", from);
    }

    /// <summary>Kiln's own list of what was spawned. Without it everybody counts as standing there.</summary>
    private static IEnumerable<(EntityId, Guid, string?)> Spawned()
    {
        try { return Spawn.Tracked.Select(static t => (t.Entity, t.Template, (string?)t.Tag)); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return []; }
    }

    private static IReadOnlyList<EntityId> Lying(string component)
    {
        // Not every update has each of them.
        try { return World.Query(component).Entities; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return []; }
    }

    private Vector3 Off(WorldPosition at) => new((float)(at.X - _bait.X), (float)(at.Y - _bait.Y), (float)(at.Z - _bait.Z));

    public void Lifts(EntityId who, Vector3 to)
    {
        if (_world.CanPut) _ = Lifted(who, At(to));
        else _log.Info($"{_who}: {who} stands in a hole of the old ground, and this server can't put them on the new one");
    }

    private async Task Lifted(EntityId who, WorldPosition to)
    {
        try
        {
            var got = await _world.PutPlayer(who, to);
            if (got is null) return;
            _log.Info(got.Ok ? $"{_who}: {who} stood in a hole of the old ground and was put on the new one" : $"{_who}: {who} couldn't be put on the new ground: {got.Reason}");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or OperationCanceledException) { Broken(e); }
    }

    /// <summary>
    /// What the game says of one blast, a step or two later. It is told in the next step of the hunt. A blast that ran is taken to have changed the ground even where the game says it did not: it says so of
    /// great craters that are plainly there (lab, 12-25), and whoever takes it for whole would throw no earth and not look again.
    /// </summary>
    private async Task Answered(Task<TerrainDamageResult> asked, float radius, Action<bool> changed)
    {
        var did = false;
        try
        {
            var got = await asked;
            did = got.Ran;
            if (!got.Ran)
            {
                _left++;
                if (!_refused) _log.Info($"{_who}: the ground was left whole ({got.Refusal}, {got.Reason})");
                _refused = true;
            }
            else if (!got.Reason.Contains("changed nothing", StringComparison.Ordinal)) _dug++;
            else
            {
                _unchanged++;
                if (radius >= 4) _log.Info(string.Create(CultureInfo.InvariantCulture, $"{_who}: of a blast {radius:0.0} m round the game says: {got.Reason}"));
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Broken(e); }
        _answers.Enqueue((changed, did));
    }

    public void Breaks(Vector3 at, float radius, double after, bool burnt, bool wildOnly = false)
    {
        if (Allowed(At(at), radius, wildOnly)) _trees.Trees.Breaks(_dragon, At(at), radius, after, burnt, wildOnly);
    }

    public void Sums(in HuntGroundCount count, double longest, string worst, Func<string> leftOut) => (_count, _longest, _worst, _leftOut) = (count, longest, worst, leftOut);

    public IReadOnlyList<EntityId> Gone()
    {
        if (_down.Count == 0) return [];
        EntityId[] fell = [.. _down];
        _down.Clear();
        return fell;
    }

    public void Step(double seconds)
    {
        _step.Clear();
        var from = _began = Stopwatch.GetTimestamp();
        while (_answers.TryDequeue(out var one)) one.Changed(one.Did);
        Times("answers", from);
        var destroys = Destroys;
        try
        {
            from = Stopwatch.GetTimestamp();
            _trench.Tick(seconds, destroys);
            Times("about", from);
            if (_vaults.Waiting > 0)
            {
                from = Stopwatch.GetTimestamp();
                _vaults.Step();
                Times("vaults", from);
            }
            if (_props.TryDequeue(out var pending) && destroys != FireDestroys.Nothing)
            {
                from = Stopwatch.GetTimestamp();
                var blast = pending.Blast;
                if (Allowed(blast.At, blast.Radius, pending.WildOnly) && (!pending.WildOnly || _trench.Whose(_rider, blast.At, blast.Radius) == OwnLand.Wild)) _trench.BreaksProps(_rider, blast);
                Times("props", from);
            }
            if (destroys != FireDestroys.Nothing && (_looked -= seconds) <= 0)
            {
                _looked = LookAgain;
                var round = new Vector3(Round, LookHigh, Round);
                from = Stopwatch.GetTimestamp();
                _trees.Trees.Looks(At(-round), At(round));
                Times("looks", from);
            }
            from = Stopwatch.GetTimestamp();
            _trees.Trees.Step(seconds, destroys);
            Times("trees", from);
        }
        catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException or ArgumentException) { Broken(e); }
    }

    /// <summary>The hunt is over: what it did to the land, in one line.</summary>
    internal void Ends()
    {
        _ended = true;
        if (_bowl is { Completed.IsCompleted: false } job)
            try { job.Cancel(); }
            catch (Exception e) when (e is BuildException or KilnUnavailableException or InvalidOperationException) { Broken(e); }
        WatchesNoMore();
        _trees.Trees.Ends(_dragon);
        if (_dug + _unchanged + _left + _felled + _heaps == 0 && _count == default) return;
        var spared = _whole.Count == 0 ? "" : $" ({string.Join(", ", _whole.Select(w => $"{w.Key} {w.Value}"))})";
        var parts = string.Join(", ", _parts.OrderByDescending(p => p.Value).Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Key} {p.Value:0.0}")));
        _log.Info(string.Create(CultureInfo.InvariantCulture,
            $"{_who}: the ground took {_dug + _unchanged} blasts and {_heaps} heaps (of {_unchanged} the game says they changed nothing, {_left} were refused), {_felled} trees and rocks fell. Left out: {_count.HeapsLeft} heaps, {_count.Dropped} for the budget, {_count.Late} too late, {_count.Shallow} with nothing to take, {_count.Water} water, {_count.Shroud} deadly Shroud, {_count.Posts} by the posts, {_count.Base} bases, {_count.Spared} spared land{spared}. By the blow: {_leftOut?.Invoke()}. The longest step of it took {_longest:0.0} ms ({_worst}; at most in one call: {parts})."));
    }

    private void Broken(Exception e)
    {
        if (_broken) return;
        _broken = true;
        _log.Warn($"{_who}: the ground can't be torn up here: {e.Message}");
    }

    private WorldPosition At(Vector3 off) => new(_bait.X + off.X, _bait.Y + off.Y, _bait.Z + off.Z);
}
