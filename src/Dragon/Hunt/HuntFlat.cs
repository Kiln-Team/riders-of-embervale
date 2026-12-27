// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The game's cells round a hunt, half a metre each (<see cref="LiveHuntGround"/>).</summary>
internal interface IHuntCells
{
    /// <summary>The low corner of cell (0, 0, 0), in metres from the bait.</summary>
    Vector3 Corner { get; }
    /// <summary>The cells of a box, x fastest, then y, then z. False: nobody can tell now.</summary>
    bool Read(CellBox box, Span<Voxel> into);
    /// <summary>Writes those the mask says. False: the game said no.</summary>
    bool Write(CellBox box, ReadOnlySpan<Voxel> cells, ReadOnlySpan<bool> mask);
    /// <summary>The floor has just risen here. The game may still let somebody walk into it.</summary>
    void Raised(Vector3 at, float radius) { }
}

/// <summary>Somebody or something that stands or lies on the ground.</summary>
/// <param name="At">Their feet, in metres from the bait.</param>
/// <param name="Loose">It only lies there: nothing is laid over it, but the ground under it may sink.</param>
internal readonly record struct HuntBody(EntityId Who, Vector3 At, bool Loose = false);

/// <summary>
/// Her storm flattens the ground (out/dragon/rage/FLAT.md): with each beat of her wings a wave goes out from under her, and behind it craters, trenches and heaps are a sixth nearer to one even floor,
/// which the sixth beat leaves. The floor is the plane that fits the land as it was best, leaning no more than <see cref="Leans"/>; so far out it goes over into the land as it is. Nowhere is more than
/// <see cref="Most"/> cut or filled. Bases, what is protected, water, the deadly Shroud, what is built, the edge of a cliff and the ground at the trap's posts stay.
/// <para>Nobody is buried: near somebody a wave leaves the ground as it is, and a later one catches up once they have gone on. Who still stands in a hole when all is done is put on the new floor, once.</para>
/// All places are metres from the bait. The ground is laid in squares of 8 by 8 cells, the game's own blocks.
/// </summary>
internal sealed class HuntFlat
{
    /// <summary>So far out from under her the floor is one, in metres; and over so much more it goes into the land as it is. Her crater and the charge afterwards lie 14 to 18 m from there.</summary>
    internal const float Wide = 22, Eases = 5, Far = Wide + Eases;
    /// <summary>No farther is anything cut or filled.</summary>
    internal const float Most = 3;
    /// <summary>So much higher or lower the next cell may be, and the one aslant: 35 degrees, and no step.</summary>
    internal const float Steep = 0.35f, Slant = 0.4f;
    /// <summary>The floor leans no more than this on each metre: 6 degrees.</summary>
    internal const float Leans = 0.105f;
    /// <summary>With so many beats of her wings it is even.</summary>
    internal const int Waves = 6;
    /// <summary>So near somebody nothing is touched, and from there on the ground may get so much higher or lower than they stand on each metre; and so near a thing that lies there nothing is laid.</summary>
    internal const float Keeps = 1.5f, Walk = 0.7f, KeepsLoose = 0.5f;
    /// <summary>So far round each of the trap's posts the ground stays as it is: whoever throws from there stands 1.35 m behind the thrower.</summary>
    internal const float AtPosts = 2.1f;
    /// <summary>Who stands in a hole is put on the floor this long before her wings are still, or so long after the last wave if that comes sooner: it is all done when she comes down. After so long it gives up.</summary>
    internal const double Early = 0.35, Patience = 1.5, GivesUp = 8;
    /// <summary>Who has not got farther than this from one spot in so long stands there; who runs is not put anywhere, for they are gone in a moment.</summary>
    private const float Strays = 0.75f;
    private const double Stood = 0.5;
    private const float Cell = 0.5f;
    /// <summary>So far above and below the land as it was the cells are looked at.</summary>
    private const float Reach = 6;
    private const int Tile = 8, High = (int)(2 * Reach / Cell), Cells = Tile * High * Tile;
    /// <summary>A cell that is this near to where it belongs is left; and what is so much under it has been held back.</summary>
    private const float Same = 0.03f, Short = 0.06f;
    /// <summary>Land that differs by more than this two metres away is a cliff; and what is built this near the land counts for the slopes beside it.</summary>
    private const float Cliff = 3, Level = 1.5f;
    /// <summary>Somebody this far above both the old and new ground doesn't stand on it; and who would be so deep in it is put on top.</summary>
    private const float Stands = 2.5f, Inside = 0.1f, Arrived = 0.3f;
    private const int ReadsPerStep = 8, WritesPerStep = 6, SweepsPerStep = 6, MostSweeps = 300, Vain = 60;
    private const double TriesAgain = 0.25;

    /// <summary>What a column of cells is: outside all of it; laid anew; left as it is, but the slopes beside it go by it; left, and nobody goes by it.</summary>
    private enum Is : byte { Out, Free, Held, Blank }
    private enum Phase { Reads, Plans, Sweeps, Lays, Done }

    private sealed class Square(int x, int z, float away)
    {
        /// <summary>Its first column, and how far from under her its middle is.</summary>
        internal readonly int X = x, Z = z;
        internal readonly float Away = away;
        /// <summary>The cell its window begins at.</summary>
        internal int Bottom;
        internal bool Read, Owes;
        /// <summary>So many waves have gone over it.</summary>
        internal int Done;
        internal double Next;
    }

    private readonly IHuntCells _cells;
    private readonly IHuntGroundWorld _world;
    private readonly Func<Vector3, float?> _land;
    private readonly Vector3 _middle;
    private readonly Vector3[] _posts;
    private readonly int _x0, _z0, _wide, _deep;
    /// <summary>Of each column: how high it was, how high it is to be, and how high it is now; what it is, and what its top is made of.</summary>
    private readonly float[] _was, _to, _now;
    private readonly Is[] _is;
    private readonly byte[] _stuff;
    private readonly List<Square> _squares = [];
    private readonly Voxel[] _buffer = new Voxel[Cells], _part = new Voxel[Cells];
    private readonly bool[] _mask = new bool[Cells], _partMask = new bool[Cells];
    /// <summary>Who has been put on the floor, and how high; and who is only to be sunk under, for they stand on what is to go.</summary>
    private readonly Dictionary<EntityId, float> _lifted = [];
    private readonly HashSet<EntityId> _sunk = [];
    private readonly List<HuntBody> _standing = [];
    /// <summary>The spot each of them was last at when they had got away from the one before, and when that was.</summary>
    private readonly Dictionary<EntityId, (Vector3 At, double Since)> _stood = [];
    private readonly int _beats = Math.Min(Waves, StormCourse.Pushes.Count);
    private Phase _phase;
    private bool _felled;
    private int _read, _vain, _sweeps, _waves = Math.Min(Waves, StormCourse.Pushes.Count), _run;
    private double _stopped = double.PositiveInfinity, _ended = double.NaN;
    private byte _common;

    /// <param name="land">How high the land was before the fight, where anybody knows: nothing is asked for this.</param>
    /// <param name="middle">The ground under her.</param>
    /// <param name="posts">The feet of the trap's posts.</param>
    internal HuntFlat(IHuntCells cells, IHuntGroundWorld world, Func<Vector3, float?> land, Vector3 middle, IEnumerable<Vector3> posts)
    {
        (_cells, _world, _land, _middle, _posts) = (cells, world, land, middle, [.. posts]);
        var corner = cells.Corner;
        static int Block(int cell) => (cell >= 0 ? cell : cell - Tile + 1) / Tile * Tile;
        _x0 = Block(At(middle.X - Far, corner.X));
        _z0 = Block(At(middle.Z - Far, corner.Z));
        _wide = Block(At(middle.X + Far, corner.X)) + Tile - _x0;
        _deep = Block(At(middle.Z + Far, corner.Z)) + Tile - _z0;
        var all = _wide * _deep;
        (_was, _to, _now, _is, _stuff) = (new float[all], new float[all], new float[all], new Is[all], new byte[all]);
        for (var z = 0; z < _deep; z += Tile)
            for (var x = 0; x < _wide; x += Tile)
            {
                var (low, high) = (Centre(x, z), Centre(x + Tile - 1, z + Tile - 1));
                if (Flat(Vector3.Clamp(middle with { Y = 0 }, low, high) - middle) > Far) continue;
                _squares.Add(new(x, z, Flat((low + high) / 2 - middle)));
            }
        _squares.Sort(static (a, b) => a.Away.CompareTo(b.Away));
        static int At(float metres, float corner) => (int)MathF.Floor((metres - corner) / Cell);
    }

    // ------------------------------------------------------------------------------------------------ for the log and the fight

    internal bool Done => _phase == Phase.Done;
    /// <summary>So often the fight has had to look anew: once for each wave that has run out, and once when all is over.</summary>
    internal int Changes { get; private set; }
    /// <summary>The squares that have been written, the cells in them, and how often the game said no.</summary>
    internal (int Writes, int Cells, int Refused) Written { get; private set; }
    internal int Lifted => _lifted.Count;
    /// <summary>Squares that are still not as they should be.</summary>
    internal int Owing => _squares.Count(static s => s.Owes);
    /// <summary>The most milliseconds one step has taken.</summary>
    internal double Longest { get; private set; }
    /// <summary>The second of the storm at which it was all over.</summary>
    internal double Ended => _ended;

    /// <summary>Her wings have stopped: no wave begins after this second. Those that are on their way run out.</summary>
    internal void Stops(double t) => _stopped = Math.Min(_stopped, t);

    /// <summary>Nothing more.</summary>
    internal void GivesItUp() => _phase = Phase.Done;

    /// <summary>How high the floor is there now. Null: nobody has looked, or it is none of its business.</summary>
    internal float? Made(Vector3 at)
    {
        if (Flat(at - _middle) > Far) return null;
        var (x, z) = ((at.X - _cells.Corner.X) / Cell - 0.5f - _x0, (at.Z - _cells.Corner.Z) / Cell - 0.5f - _z0);
        var (i, k) = ((int)MathF.Floor(x), (int)MathF.Floor(z));
        if (i < 0 || k < 0 || i >= _wide - 1 || k >= _deep - 1) return null;
        var one = k * _wide + i;
        foreach (var c in (ReadOnlySpan<int>)[one, one + 1, one + _wide, one + _wide + 1])
            if (_is[c] is Is.Out or Is.Blank) return null;
        var (u, v) = (x - i, z - k);
        return float.Lerp(float.Lerp(_now[one], _now[one + 1], u), float.Lerp(_now[one + _wide], _now[one + _wide + 1], u), v);
    }

    /// <summary>Every column that is laid anew: where, how high it was, how high it is to be and how high it is. For tests and the log.</summary>
    internal IEnumerable<(Vector3 At, float Was, float To, float Now)> Columns()
    {
        for (var c = 0; c < _is.Length; c++)
            if (_is[c] == Is.Free) yield return (Centre(c % _wide, c / _wide), _was[c], _to[c], _now[c]);
    }

    // ------------------------------------------------------------------------------------------------ a step

    /// <param name="t">The second of the storm: below 0 while its sign is on.</param>
    /// <param name="bodies">Who and what is down there now.</param>
    internal void Step(double t, IReadOnlyList<HuntBody> bodies)
    {
        if (_phase == Phase.Done) return;
        var began = Stopwatch.GetTimestamp();
        switch (_phase)
        {
            case Phase.Reads: Reads(); break;
            case Phase.Plans: Plans(); break;
            case Phase.Sweeps: Sweeps(); break;
            case Phase.Lays: Lays(t, bodies); break;
        }
        Longest = Math.Max(Longest, Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    // ------------------------------------------------------------------------------------------------ what is there

    private void Reads()
    {
        for (var n = 0; n < ReadsPerStep && _read < _squares.Count; n++)
        {
            // What can't be told yet is asked again in the next step, before anything farther out; what nobody ever can tell stays.
            if (!Reads(_squares[_read]) && ++_vain < Vain) return;
            (_read, _vain) = (_read + 1, 0);
        }
        if (_read == _squares.Count) _phase = Phase.Plans;
    }

    private bool Reads(Square square)
    {
        var mid = Centre(square.X + Tile / 2, square.Z + Tile / 2);
        mid.Y = _land(mid) ?? _middle.Y;
        _world.Expects(mid);
        if (!_world.Ready(mid)) return false;
        // Half across a square and a little over.
        var whose = _world.Whose(mid, 3);
        if (whose == OwnLand.NotYet) return false;
        var shroud = _world.Deadly(mid with { Y = mid.Y + 0.5f });
        if (shroud is null) return false;
        square.Bottom = (int)MathF.Floor((mid.Y - Reach - _cells.Corner.Y) / Cell);
        if (!_cells.Read(Box(square), _buffer)) return false;
        Span<bool> wet = stackalloc bool[4];
        for (var q = 0; q < 4; q++)
        {
            var (x, z) = (Tile / 4 + q % 2 * Tile / 2, Tile / 4 + q / 2 * Tile / 2);
            var (high, _, _) = Top(square, x, z);
            if (_world.Water(Centre(square.X + x, square.Z + z) with { Y = high + 0.2f }) is not { } there) return false;
            wet[q] = there;
        }
        for (var z = 0; z < Tile; z++)
            for (var x = 0; x < Tile; x++)
            {
                var c = (square.Z + z) * _wide + square.X + x;
                var at = Centre(square.X + x, square.Z + z);
                var (high, stuff, what) = Top(square, x, z);
                (_was[c], _now[c], _to[c], _stuff[c]) = (high, high, high, stuff);
                if (what == Is.Free)
                {
                    if (whose != OwnLand.Wild || shroud == true || wet[(z >= Tile / 2 ? 2 : 0) + (x >= Tile / 2 ? 1 : 0)] || Flat(at - _middle) > Far || AtAPost(at) || AtACliff(at with { Y = high })) what = Is.Held;
                }
                else if (what == Is.Held && Math.Abs(high - (_land(at) ?? mid.Y)) > Level) what = Is.Blank;
                _is[c] = what;
            }
        square.Read = true;
        return true;
    }

    /// <summary>How high the ground of one column of a square is, by the cells just read, what it is made of, and whether it may be laid anew.</summary>
    private (float High, byte Stuff, Is What) Top(Square square, int x, int z)
    {
        var floor = _cells.Corner.Y + square.Bottom * Cell;
        // Something goes higher than is looked at: a rock, a wall.
        if (!_buffer[x + Tile * (High - 1 + High * z)].IsAir) return (floor + High * Cell, 0, Is.Blank);
        for (var y = High - 2; y >= 0; y--)
        {
            var cell = _buffer[x + Tile * (y + High * z)];
            if (cell.IsAir) continue;
            var high = floor + (y + cell.Fill / 255f) * Cell;
            return cell.IsBuilding ? (high, (byte)0, Is.Held) : (high, cell.Material, Is.Free);
        }
        // Nothing at all down there.
        return (floor, 0, Is.Blank);
    }

    private bool AtAPost(Vector3 at)
    {
        foreach (var post in _posts)
            if (Flat(post - at) < AtPosts) return true;
        return false;
    }

    private bool AtACliff(Vector3 at)
    {
        var here = _land(at) ?? at.Y;
        for (var i = 0; i < 8; i++)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI / 4 * i);
            if (_land(at + new Vector3(2 * sin, 0, 2 * cos)) is { } there && Math.Abs(there - here) > Cliff) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------------------------------------ what it is to be

    /// <summary>The plane that fits the land as it was best, and each column's place on it.</summary>
    private void Plans()
    {
        double n = 0, sx = 0, sz = 0, sh = 0, sxx = 0, szz = 0, sxz = 0, sxh = 0, szh = 0;
        Span<int> made = stackalloc int[128];
        for (var c = 0; c < _is.Length; c++)
        {
            if (_is[c] != Is.Free) continue;
            if (_stuff[c] < made.Length) made[_stuff[c]]++;
            var at = Centre(c % _wide, c / _wide);
            if (Flat(at - _middle) > Wide) continue;
            var (x, z, h) = ((double)at.X - _middle.X, (double)at.Z - _middle.Z, (double)(_land(at) ?? _was[c]));
            (n, sx, sz, sh) = (n + 1, sx + x, sz + z, sh + h);
            (sxx, szz, sxz, sxh, szh) = (sxx + x * x, szz + z * z, sxz + x * z, sxh + x * h, szh + z * h);
        }
        for (var i = 1; i < made.Length; i++)
            if (made[i] > made[_common]) _common = (byte)i;
        if (n < 3)
        {
            _phase = Phase.Done;
            return;
        }
        var (mx, mz, mh) = (sx / n, sz / n, sh / n);
        var (a, b, d, e, f) = (sxx / n - mx * mx, sxz / n - mx * mz, szz / n - mz * mz, sxh / n - mx * mh, szh / n - mz * mh);
        var det = a * d - b * b;
        var (east, north) = det > 1e-6 ? ((e * d - f * b) / det, (f * a - e * b) / det) : (0, 0);
        var leans = Math.Sqrt(east * east + north * north);
        if (leans > Leans) (east, north) = (east * Leans / leans, north * Leans / leans);
        for (var c = 0; c < _is.Length; c++)
        {
            if (_is[c] != Is.Free) continue;
            var at = Centre(c % _wide, c / _wide);
            var far = Flat(at - _middle);
            var plane = (float)(mh + east * (at.X - _middle.X - mx) + north * (at.Z - _middle.Z - mz));
            var to = far <= Wide ? plane : float.Lerp(plane, _was[c], (far - Wide) / Eases);
            _to[c] = Math.Clamp(to, _was[c] - Most, _was[c] + Most);
        }
        _phase = Phase.Sweeps;
    }

    /// <summary>Until nowhere a step is left: each column is brought within reach of those beside it, over and over, one way through them and back.</summary>
    private void Sweeps()
    {
        for (var n = 0; n < SweepsPerStep; n++)
        {
            var most = 0f;
            var back = (_sweeps & 1) == 1;
            for (var i = 0; i < _is.Length; i++)
            {
                var c = back ? _is.Length - 1 - i : i;
                if (_is[c] != Is.Free) continue;
                var (x, z) = (c % _wide, c / _wide);
                var (low, high) = (float.MinValue, float.MaxValue);
                for (var dz = -1; dz <= 1; dz++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0 || x + dx < 0 || z + dz < 0 || x + dx >= _wide || z + dz >= _deep) continue;
                        var other = c + dz * _wide + dx;
                        if (_is[other] is Is.Out or Is.Blank) continue;
                        var step = dx != 0 && dz != 0 ? Slant : Steep;
                        (low, high) = (Math.Max(low, _to[other] - step), Math.Min(high, _to[other] + step));
                    }
                var to = low <= high ? Math.Clamp(_to[c], low, high) : (low + high) / 2;
                to = Math.Clamp(to, _was[c] - Most, _was[c] + Most);
                most = Math.Max(most, Math.Abs(to - _to[c]));
                _to[c] = to;
            }
            if (++_sweeps < MostSweeps && most > 0.005f) continue;
            _phase = Phase.Lays;
            return;
        }
    }

    // ------------------------------------------------------------------------------------------------ the waves

    private void Lays(double t, IReadOnlyList<HuntBody> bodies)
    {
        var begun = 0;
        while (begun < _waves && StormCourse.Pushes[begun] <= Math.Min(t, _stopped)) begun++;
        if (_stopped < double.PositiveInfinity) _waves = begun;
        if (_waves == 0)
        {
            if (_stopped < double.PositiveInfinity) Over(t);
            return;
        }
        if (!_felled) Fells();
        // The last wave that comes has run out at this second.
        var last = StormCourse.Pushes[_waves - 1] + (Far + Tile * Cell) / StormCourse.FrontRuns;
        var finishing = t >= last;
        Standing(t, bodies);
        var writes = 0;
        var waits = false;
        foreach (var square in _squares)
        {
            if (!square.Read) continue;
            var reached = 0;
            while (reached < begun && (t - StormCourse.Pushes[reached]) * StormCourse.FrontRuns >= square.Away) reached++;
            var fresh = reached > square.Done;
            // One that all the waves have been over is tried again until whoever held it back has gone on.
            if (!fresh && !(square.Owes && square.Done >= _waves && t >= square.Next))
            {
                waits |= square.Done < _waves || square.Owes;
                continue;
            }
            if (writes >= WritesPerStep)
            {
                waits = true;
                continue;
            }
            square.Next = t + TriesAgain;
            var share = (float)Math.Max(reached, square.Done) / _beats;
            if (!Writes(square, share, ref writes))
            {
                waits = true;
                continue;
            }
            square.Done = Math.Max(reached, square.Done);
            waits |= square.Done < _waves || square.Owes;
        }
        // Once for each wave that has gone all the way out: the fight looks anew.
        var run = 0;
        while (run < begun && (t - StormCourse.Pushes[run]) * StormCourse.FrontRuns >= Far) run++;
        if (run > _run) (_run, Changes) = (run, Changes + 1);
        if (t >= Math.Min(last + Patience, StormCourse.Over - Early)) Lifts(t);
        if (finishing && (!waits || t >= last + GivesUp)) Over(t);
    }

    /// <summary>What grows and stands there goes as before her other blows, with the first wave: blown down, away from her.</summary>
    private void Fells()
    {
        _felled = true;
        // Ring by ring as the wave goes out; and the near ones also where not all of it has been looked at.
        foreach (var (radius, after) in ((float, double)[])[(8, 0.3), (15, 0.8), (Wide, 1.4)]) _world.Breaks(_middle, radius, after, false);
    }

    private void Over(double t)
    {
        (_phase, _ended) = (Phase.Done, t);
        Changes++;
    }

    /// <summary>Those of them who are down on the ground: somebody up in the air keeps nothing as it is.</summary>
    private void Standing(double t, IReadOnlyList<HuntBody> bodies)
    {
        _standing.Clear();
        foreach (var body in bodies)
        {
            if (Flat(body.At - _middle) > Far + Keeps + Most / Walk) continue;
            // A newly dug hole can be deeper than Stands. A jump can clear the old ground without clearing the new.
            if (Column(body.At) is { } c && body.At.Y > Math.Max(_now[c], _to[c]) + Stands) continue;
            _standing.Add(body);
            if (!_stood.TryGetValue(body.Who, out var stood) || Vector3.Distance(body.At, stood.At) > Strays) _stood[body.Who] = (body.At, t);
        }
    }

    private int? Column(Vector3 at)
    {
        var (i, k) = ((int)MathF.Floor((at.X - _cells.Corner.X) / Cell) - _x0, (int)MathF.Floor((at.Z - _cells.Corner.Z) / Cell) - _z0);
        if (i < 0 || k < 0 || i >= _wide || k >= _deep) return null;
        var c = k * _wide + i;
        return _is[c] is Is.Out or Is.Blank ? null : c;
    }

    /// <summary>How high a column may get now for those who stand and lie about it.</summary>
    private float Kept(Vector3 at, float now, float want)
    {
        foreach (var body in _standing)
        {
            var off = Flat(body.At - at);
            // They may already have walked uphill from where we put them. Fill only up to their actual feet.
            if (_lifted.TryGetValue(body.Who, out var put) && body.At.Y >= put - Arrived)
            {
                want = Math.Min(want, Math.Max(now, body.At.Y + Inside + Walk * Math.Max(0, off - Cell)));
                continue;
            }
            if (body.Loose || _sunk.Contains(body.Who))
            {
                if (want <= now) continue;
                var near = body.Loose ? KeepsLoose : Keeps;
                want = off <= near ? now : Math.Min(want, Math.Max(now, body.At.Y + Walk * (off - near)));
                continue;
            }
            if (off <= Keeps) return now;
            var room = Walk * (off - Keeps);
            want = Math.Clamp(want, Math.Min(now, body.At.Y - room), Math.Max(now, body.At.Y + room));
        }
        return want;
    }

    /// <summary>One square, so far on its way. False: the cells can't be told just now.</summary>
    private bool Writes(Square square, float share, ref int writes)
    {
        // Looked at anew: somebody may have dug or built since.
        if (!_cells.Read(Box(square), _buffer)) return false;
        Array.Clear(_mask);
        var (low, high, changed) = (High, -1, 0);
        var owes = false;
        var raised = false;
        var floor = _cells.Corner.Y + square.Bottom * Cell;
        Span<float> will = stackalloc float[Tile * Tile];
        for (var z = 0; z < Tile; z++)
            for (var x = 0; x < Tile; x++)
            {
                var c = (square.Z + z) * _wide + square.X + x;
                will[z * Tile + x] = float.NaN;
                if (_is[c] != Is.Free) continue;
                var (now, _, what) = Top(square, x, z);
                if (what != Is.Free) continue;
                var at = Centre(square.X + x, square.Z + z);
                var want = _was[c] + (_to[c] - _was[c]) * share;
                var kept = Kept(at, now, want);
                owes |= Math.Abs(kept - want) > Short;
                _now[c] = now;
                if (Math.Abs(kept - now) < Same) continue;
                will[z * Tile + x] = kept;
                // What is dug or filled far shows what most of the ground round here is made of, not what lay under it.
                var stuff = _common != 0 && Math.Abs(kept - _was[c]) > 0.75f ? _common : _stuff[c] != 0 ? _stuff[c] : _common;
                if (stuff == 0) continue;
                var up = kept > now;
                raised |= up;
                var surface = (int)MathF.Floor((kept - floor) / Cell);
                var from = Math.Clamp((int)MathF.Floor((Math.Min(now, kept) - floor) / Cell) - 1, 0, High - 1);
                var to = Math.Clamp((int)MathF.Floor((Math.Max(now, kept) - floor) / Cell) + 1, 0, High - 1);
                for (var y = from; y <= to; y++)
                {
                    var i = x + Tile * (y + High * z);
                    var cell = _buffer[i];
                    if (cell.IsBuilding) continue;
                    var fill = (byte)Math.Clamp((int)MathF.Round(((kept - floor) / Cell - y) * 255), 0, 255);
                    // Laying never takes away, and cutting never adds.
                    if (up ? fill < cell.Fill : fill > cell.Fill) continue;
                    var made = fill == 0 ? Voxel.Air : Voxel.Of(cell.IsAir || y >= surface - 1 ? stuff : cell.Material, fill);
                    if (made == cell || made.IsAir && cell.IsAir) continue;
                    _buffer[i] = made;
                    _mask[i] = true;
                    (low, high, changed) = (Math.Min(low, y), Math.Max(high, y), changed + 1);
                }
            }
        square.Owes = owes;
        if (changed == 0) return true;
        // Only the layers in which something changes.
        var layers = high - low + 1;
        for (var z = 0; z < Tile; z++)
            for (var y = 0; y < layers; y++)
            {
                var (from, to) = (Tile * (low + y + High * z), Tile * (y + layers * z));
                _buffer.AsSpan(from, Tile).CopyTo(_part.AsSpan(to));
                _mask.AsSpan(from, Tile).CopyTo(_partMask.AsSpan(to));
            }
        var part = new CellBox(_x0 + square.X, square.Bottom + low, _z0 + square.Z, Tile, layers, Tile);
        writes++;
        if (!_cells.Write(part, _part.AsSpan(0, Tile * layers * Tile), _partMask.AsSpan(0, Tile * layers * Tile)))
        {
            // Not here, then: it stays as it is, and nothing asks again.
            for (var z = 0; z < Tile; z++)
                for (var x = 0; x < Tile; x++)
                    if (_is[(square.Z + z) * _wide + square.X + x] == Is.Free) _is[(square.Z + z) * _wide + square.X + x] = Is.Held;
            square.Owes = false;
            Written = (Written.Writes, Written.Cells, Written.Refused + 1);
            return true;
        }
        for (var z = 0; z < Tile; z++)
            for (var x = 0; x < Tile; x++)
                if (!float.IsNaN(will[z * Tile + x])) _now[(square.Z + z) * _wide + square.X + x] = will[z * Tile + x];
        if (raised) _cells.Raised(Centre(square.X + Tile / 2, square.Z + Tile / 2) with { Y = floor + high * Cell }, Tile * Cell / 2 + Cell);
        Written = (Written.Writes + 1, Written.Cells + changed, Written.Refused);
        return true;
    }

    /// <summary>All the waves are through, and somebody is still in the way. Who stands where the floor is to be higher than their feet is put on it, once; under the others it may sink.</summary>
    private void Lifts(double t)
    {
        // Asked anew at every step: who is in the middle of a jump stands in their hole again a moment later.
        _sunk.Clear();
        foreach (var body in _standing)
        {
            if (body.Loose || _lifted.ContainsKey(body.Who) || t - _stood[body.Who].Since < Stood) continue;
            const float Round = Tile * Cell / 2 + Keeps + Most / Walk;
            if (!_squares.Exists(s => s.Owes && Centre(s.X + Tile / 2, s.Z + Tile / 2) is var mid && Math.Abs(mid.X - body.At.X) < Round && Math.Abs(mid.Z - body.At.Z) < Round)) continue;
            if (TopFor(body.At) is not { } top) continue;
            if (top <= body.At.Y + Inside)
            {
                _sunk.Add(body.Who);
                continue;
            }
            _lifted[body.Who] = top;
            _world.Lifts(body.Who, body.At with { Y = top + 0.05f });
        }
    }

    // Don't lift into a wall, through a ceiling, or beside a column the storm can't see or change.
    // Read the nine columns together, including across square boundaries. The survey can be seconds old.
    private float? TopFor(Vector3 feet)
    {
        if (Column(feet) is not { } middle) return null;
        var bottom = (int)MathF.Floor((feet.Y - _cells.Corner.Y) / Cell) - 3;
        var box = new CellBox(_x0 + middle % _wide - 1, bottom, _z0 + middle / _wide - 1, 3, High, 3);
        var top = float.MinValue;
        for (var dz = -1; dz <= 1; dz++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (Column(feet + new Vector3(dx * Cell, 0, dz * Cell)) is not { } c || _is[c] != Is.Free) return null;
                top = Math.Max(top, _was[c] + (_to[c] - _was[c]) * _waves / _beats);
            }
        if (top <= feet.Y + Inside) return top;
        if (top - feet.Y > Most + Cell || !_cells.Read(box, _buffer.AsSpan(0, 9 * High))) return null;
        for (var z = 0; z < 3; z++)
            for (var x = 0; x < 3; x++)
                for (var y = High - 1; y >= 0; y--)
                {
                    var cell = _buffer[x + 3 * (y + High * z)];
                    if (cell.IsAir) continue;
                    var high = _cells.Corner.Y + (bottom + y + cell.Fill / 255f) * Cell;
                    if (cell.IsBuilding || high > feet.Y + Cell) return null;
                    top = Math.Max(top, high);
                    break;
                }
        return top;
    }

    // ------------------------------------------------------------------------------------------------ the grid

    private CellBox Box(Square square) => new(_x0 + square.X, square.Bottom, _z0 + square.Z, Tile, High, Tile);

    /// <summary>The middle of a column, at height 0.</summary>
    private Vector3 Centre(int x, int z) => new(_cells.Corner.X + (_x0 + x + 0.5f) * Cell, 0, _cells.Corner.Z + (_z0 + z + 0.5f) * Cell);

    private static float Flat(Vector3 off) => MathF.Sqrt(off.X * off.X + off.Z * off.Z);
}
