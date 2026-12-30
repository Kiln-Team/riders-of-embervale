// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Whose is what a blast would take.</summary>
internal enum OwnLand
{
    /// <summary>The wild, or a ruin.</summary>
    Wild,
    /// <summary>A base where this rider may build.</summary>
    Theirs,
    /// <summary>Somebody else's base, a protected zone, a story place and the like: never.</summary>
    Spared,
    /// <summary>Nobody knows yet what stands there: not now, but it may be known in a moment.</summary>
    NotYet,
}

/// <summary>One bite out of the world, and what was struck there: all that is needed to show it.</summary>
internal readonly record struct OwnBlast(WorldPosition At, float Radius, OwnStruck What);

/// <summary>What came of one breath: how often its jet met the ground and something standing, and what its blasts came to.</summary>
/// <param name="Jumps">So often it went on too far away from where it was for the land between to be dug (over a hollow, or on another slope).</param>
/// <param name="Late">Blasts that never had their turn.</param>
/// <param name="Shallow">Places where nothing was left to take.</param>
/// <param name="Unknown">Places left whole because nobody knew in time what stood there.</param>
/// <param name="First">Seconds from its first touch to its first blast.</param>
/// <param name="UnderHer">So often it met the ground she stands on, which it leaves.</param>
internal readonly record struct OwnBreathDug(int OnGround, int OnWalls, int Blasts, int LeftWhole, int Jumps = 0, int Late = 0, int Shallow = 0, int Unknown = 0, double First = 0, int UnderHer = 0);

/// <summary>What the digging asks the world.</summary>
internal interface IOwnDigWorld
{
    /// <summary>The height of the ground under a place; null: nobody knows.</summary>
    double? Ground(WorldPosition place);
    OwnLand Whose(EntityId rider, WorldPosition at, float radius);
    /// <summary>A breath is over.</summary>
    void Breathed(EntityId rider, in OwnBreathDug came) { }
}

/// <summary>
/// What the fire of all tamed dragons breaks and digs: a trench along the way the jet takes over the ground, and a hole into what stands in its way. It only says where the blasts go. A place goes
/// deeper once in a breath, and never more than <see cref="OwnNumbers.DigsAtMost"/> in all. A blast that can't come at once is left out, not saved up.
/// </summary>
internal sealed class OwnDigs(IOwnDigWorld world)
{
    /// <param name="Of">Where the jet met what this blast is for.</param>
    /// <param name="Way">Where the jet was going, for a wall.</param>
    /// <param name="Asked">Nobody knew then what stood there.</param>
    private readonly record struct Due(WorldPosition At, double When, OwnStruck What, WorldPosition Of, Vector3 Way = default, bool Asked = false);

    /// <summary>What one dragon's jet has been doing.</summary>
    private sealed class Jet
    {
        internal EntityId Rider;
        internal readonly List<Due> Waits = [];
        /// <summary>Where this breath has dug.</summary>
        internal readonly List<WorldPosition> Made = [];
        /// <summary>Where this breath has met something standing.</summary>
        internal readonly List<(WorldPosition At, Vector3 Way)> Tried = [];
        /// <summary>The last place of its way over the ground.</summary>
        internal WorldPosition? Last;
        internal double StruckAt = double.NegativeInfinity, Began;
        internal OwnBreathDug Came;
    }

    private readonly Dictionary<EntityId, Jet> _jets = [];
    /// <summary>How the ground lay before the first blast there, in squares of <see cref="Square"/> metres.</summary>
    private readonly Dictionary<(int, int), WorldPosition> _was = [];
    private readonly Queue<(int, int)> _squares = [];
    /// <summary>Where something standing has been broken through, and the way of the jet there.</summary>
    private readonly List<(WorldPosition At, Vector3 Way)> _holes = [];
    private FireDestroys _destroys = FireDestroys.AlsoBases;
    private double _now;

    private const double Square = 2;

    internal void Strikes(EntityId dragon, EntityId rider, in OwnStrike strike)
    {
        if (!_jets.TryGetValue(dragon, out var jet)) jet = _jets[dragon] = new();
        jet.Rider = rider;
        var dark = _now - jet.StruckAt;
        if (dark > OwnNumbers.BreathEnds)
        {
            jet.Made.Clear();
            jet.Tried.Clear();
        }
        if (dark > OwnNumbers.WayBreaks) jet.Last = null;
        jet.StruckAt = _now;
        if (jet.Came == default) jet.Began = _now;

        if (strike.Spares)
        {
            // Where it goes on from there a trench begins anew.
            (jet.Last, jet.Came) = (null, jet.Came with { UnderHer = jet.Came.UnderHer + 1 });
            return;
        }

        // The side of a trench is no wall: whatever lies below where the ground was is dug like ground.
        jet.Came = strike.What == OwnStruck.Wall ? jet.Came with { OnWalls = jet.Came.OnWalls + 1 } : jet.Came with { OnGround = jet.Came.OnGround + 1 };
        if (strike.What == OwnStruck.Wall && Was(strike.At) < strike.At.Y + OwnNumbers.BelowGround) Breaks(jet, strike);
        else Sweeps(jet, strike.At);
    }

    /// <summary>One step of the server.</summary>
    /// <returns>Its blasts, and whose dragon each is: no more than <see cref="OwnNumbers.BlastsPerStep"/> for all of them together.</returns>
    internal IReadOnlyList<(EntityId Rider, OwnBlast Blast)> Step(double seconds, FireDestroys destroys)
    {
        _now += seconds;
        var opened = destroys > _destroys;
        _destroys = destroys;
        var waiting = 0;
        foreach (var jet in _jets.Values)
        {
            if (jet.Came != default && _now - jet.StruckAt > OwnNumbers.BreathEnds)
            {
                world.Breathed(jet.Rider, jet.Came);
                jet.Came = default;
            }
            if (destroys == FireDestroys.Nothing)
            {
                while (jet.Waits.Count > 0)
                {
                    var due = jet.Waits[0];
                    jet.Waits.RemoveAt(0);
                    Forgets(jet, due);
                }
                continue;
            }
            if (opened) jet.Tried.RemoveAll(h => !jet.Waits.Exists(d => d.What == OwnStruck.Wall && d.Of == h.At));
            bool Late(Due due) => _now > due.When + OwnNumbers.BlastLate;
            while (jet.Waits.FindIndex(d => d.Asked && Late(d)) is >= 0 and var i) jet.Came = jet.Came with { Unknown = jet.Came.Unknown + Forgets(jet, jet.Waits[i]) };
            jet.Came = jet.Came with { Late = jet.Came.Late + jet.Waits.RemoveAll(Late) };
            if (jet.Waits.Count > 0) waiting++;
        }
        if (waiting == 0) return [];
        // Each dragon has its share, so that one does not take all of a step.
        var share = Math.Clamp(OwnNumbers.BlastsPerStep / waiting, 1, OwnNumbers.BlastsPerDragon);
        List<(EntityId, OwnBlast)> blasts = [];
        foreach (var jet in _jets.Values)
        {
            // A refused one counts too: looking costs as well.
            var had = 0;
            for (var i = 0; i < jet.Waits.Count && had < share && blasts.Count < OwnNumbers.BlastsPerStep;)
            {
                var due = jet.Waits[i];
                if (due.When > _now)
                {
                    i++;
                    continue;
                }
                if (Shapes(due) is not { } blast)
                {
                    jet.Waits.RemoveAt(i);
                    jet.Came = jet.Came with { Shallow = jet.Came.Shallow + 1 };
                    continue;
                }
                var whose = world.Whose(jet.Rider, blast.At, blast.Radius);
                if (whose == OwnLand.NotYet)
                {
                    jet.Waits[i++] = due with { Asked = true };
                    continue;
                }
                jet.Waits.RemoveAt(i);
                had++;
                if (whose == OwnLand.Spared || whose == OwnLand.Theirs && destroys != FireDestroys.AlsoBases)
                {
                    jet.Came = jet.Came with { LeftWhole = jet.Came.LeftWhole + 1 };
                    continue;
                }
                if (due.What == OwnStruck.Ground) Remembers(due.At);
                else Remembers(due.Of, due.Way);
                jet.Came = jet.Came with { Blasts = jet.Came.Blasts + 1, First = jet.Came.Blasts == 0 ? _now - jet.Began : jet.Came.First };
                blasts.Add((jet.Rider, blast));
            }
        }
        return blasts;
    }

    internal void Forget(EntityId dragon) => _jets.Remove(dragon);

    internal void Reset()
    {
        _jets.Clear();
        _was.Clear();
        _squares.Clear();
        _holes.Clear();
        _destroys = FireDestroys.AlsoBases;
    }

    // ---------------------------------------------------------------------------------------------------------- the way of it

    private void Breaks(Jet jet, in OwnStrike strike)
    {
        jet.Last = null;
        if (Holed(_holes, strike.At) || Holed(jet.Tried, strike.At)) return;
        jet.Tried.Add((strike.At, strike.Way));
        for (var i = 0; i < OwnNumbers.BlastsInto; i++)
        {
            var on = OwnNumbers.IntoFirst + i * OwnNumbers.IntoApart;
            jet.Waits.Add(new(Along(strike.At, strike.Way, on), _now + i * OwnNumbers.IntoEvery, OwnStruck.Wall, strike.At, strike.Way));
        }
    }

    private static bool Holed(List<(WorldPosition At, Vector3 Way)> holes, WorldPosition at)
    {
        foreach (var (from, way) in holes)
        {
            var off = Between(from, at);
            var on = Vector3.Dot(off, way);
            if (on is > -2 and < 7 && (off - way * on).Length() < OwnNumbers.HoleWide) return true;
        }
        return false;
    }

    private void Sweeps(Jet jet, WorldPosition at)
    {
        if (jet.Last is not { } from || Flat(from, at) > OwnNumbers.BlastFills)
        {
            if (jet.Last is not null) jet.Came = jet.Came with { Jumps = jet.Came.Jumps + 1 };
            jet.Last = at;
            Digs(jet, at);
            return;
        }
        var far = Flat(from, at);
        var steps = (int)(far / OwnNumbers.BlastEvery);
        for (var i = 1; i <= steps; i++)
        {
            var share = i * OwnNumbers.BlastEvery / far;
            var on = new WorldPosition(from.X + (at.X - from.X) * share, from.Y + (at.Y - from.Y) * share, from.Z + (at.Z - from.Z) * share);
            // From a little over the line between the two: what rises in between is met on top.
            var ground = world.Ground(on with { Y = on.Y + 2 });
            if (ground is { } height && Math.Abs(height - on.Y) <= OwnNumbers.BlastDrops)
            {
                on = on with { Y = height };
                Digs(jet, on);
            }
            jet.Last = on;
        }
    }

    private void Digs(Jet jet, WorldPosition at)
    {
        foreach (var made in jet.Made)
            if (Flat(made, at) < OwnNumbers.BlastApart && Math.Abs(made.Y - at.Y) < 3) return;
        jet.Made.Add(at);
        jet.Waits.Add(new(at, _now, OwnStruck.Ground, at));
    }

    /// <summary>Nothing was struck there, as nobody knew in time what stands there or the setting spared it: a jet that stays on it or comes back finds it as if it had never been.</summary>
    /// <returns>How many blasts that were.</returns>
    private int Forgets(Jet jet, Due due)
    {
        if (due.What == OwnStruck.Wall) jet.Tried.RemoveAll(h => h.At == due.Of);
        else
        {
            jet.Made.Remove(due.Of);
            if (jet.Last is { } last && Flat(last, due.Of) < OwnNumbers.BlastApart) jet.Last = null;
        }
        return jet.Waits.RemoveAll(d => d.What == due.What && d.Of == due.Of);
    }

    // ------------------------------------------------------------------------------------------------------------- the blast

    /// <summary>Size and middle by the place, so never a row of balls and never by chance.</summary>
    private OwnBlast? Shapes(in Due due)
    {
        var (a, b, c) = Uneven(due.At);
        var radius = float.Lerp(OwnNumbers.BlastSmall, OwnNumbers.BlastBig, a);
        if (due.What == OwnStruck.Wall) return new(due.At, radius, due.What);
        var height = due.At.Y + float.Lerp(OwnNumbers.BlastLow, OwnNumbers.BlastHigh, b);
        height = Math.Max(height, Was(due.At) - OwnNumbers.DigsAtMost + radius);
        if (due.At.Y - (height - radius) < OwnNumbers.DigsAtLeast) return null;
        return new(new(due.At.X + (c - 0.5f) * 2 * OwnNumbers.BlastAside, height, due.At.Z + (a - 0.5f) * 2 * OwnNumbers.BlastAside), radius, due.What);
    }

    private static (float, float, float) Uneven(WorldPosition at)
    {
        var h = unchecked((uint)(int)Math.Floor(at.X * 2) * 73856093u ^ (uint)(int)Math.Floor(at.Z * 2) * 19349663u);
        h ^= h >> 13;
        h = unchecked(h * 0x5bd1e995u);
        h ^= h >> 15;
        return ((h & 0xff) / 255f, (h >> 8 & 0xff) / 255f, (h >> 16 & 0xff) / 255f);
    }

    /// <summary>How high the ground was at a place: here as it is, or higher as it was beside it before anything was dug.</summary>
    private double Was(WorldPosition at)
    {
        var (x, z) = SquareOf(at);
        var was = at.Y;
        for (var i = x - 1; i <= x + 1; i++)
            for (var j = z - 1; j <= z + 1; j++)
                // Much higher is another floor, not this ground.
                if (_was.TryGetValue((i, j), out var one) && one.Y > was && one.Y - at.Y <= OwnNumbers.DigsAtMost + 2 && Flat(one, at) <= OwnNumbers.BlastBig) was = one.Y;
        return was;
    }

    private void Remembers(WorldPosition at)
    {
        var square = SquareOf(at);
        if (_was.TryGetValue(square, out var one))
        {
            if (Math.Abs(one.Y - at.Y) > OwnNumbers.DigsAtMost + 2) _was[square] = at;
            return;
        }
        _was[square] = at;
        _squares.Enqueue(square);
        if (_squares.Count > OwnNumbers.SquaresKept) _was.Remove(_squares.Dequeue());
    }

    private void Remembers(WorldPosition at, Vector3 way)
    {
        if (_holes.Exists(h => h.At == at && h.Way == way)) return;
        _holes.Add((at, way));
        if (_holes.Count > OwnNumbers.HolesKept) _holes.RemoveAt(0);
    }

    private static (int, int) SquareOf(WorldPosition at) => ((int)Math.Floor(at.X / Square), (int)Math.Floor(at.Z / Square));
    private static double Flat(WorldPosition a, WorldPosition b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    private static Vector3 Between(WorldPosition from, WorldPosition to) => new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));
    private static WorldPosition Along(WorldPosition at, Vector3 way, double on) => new(at.X + way.X * on, at.Y + way.Y * on, at.Z + way.Z * on);
}
