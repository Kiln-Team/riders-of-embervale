// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>How far a ball gets on a straight way.</summary>
/// <param name="Known">The game has loaded all of it.</param>
/// <param name="Inside">It touched something before it moved.</param>
internal readonly record struct Rolled(bool Known, bool Inside, bool Hit, float Metres);

/// <summary>The land as a ball meets it: terrain and buildings.</summary>
internal interface IRollingLand
{
    Rolled Roll(WorldPosition from, Vector3 way, float radius);
}

/// <summary>A place on the way under an animal: where the ball's middle is there.</summary>
/// <param name="S">Metres along the way from its middle, below zero behind it.</param>
/// <param name="At">Along the animal, and along its own up.</param>
/// <param name="Angle">How steep the piece is that ends here, in radians against the animal: over zero it rises toward the head.</param>
internal readonly record struct WayPoint(float S, Vector2 At, float Angle);

/// <summary>Why a way is over before it was as long as asked.</summary>
internal enum WayEnd { None, Blocked, Air, Unknown }

/// <summary>
/// The way over the land in the plane an animal stands in, felt with a ball that rolls along it. A ball rounds every edge and fills every crack that is narrower than it is, and it needs no names for what it comes
/// to: level ground, a lip, the foot of a wall and a cave are all the same two casts, one ahead and one down. What it has felt stays known while the animal goes on along it.
/// </summary>
/// <param name="stride">Metres of one step along the way. The longer, the fewer casts, and the more it takes for the same corner what are two.</param>
internal sealed class RollingBall(IRollingLand land, float radius, float stride = 0.4f)
{
    private const float Turns = MathF.PI / 4, Most = MathF.PI * 0.9f, Touch = 0.004f;
    /// <summary>From the farthest behind to the farthest ahead.</summary>
    private readonly List<WorldPosition> _places = [];
    private readonly List<WorldPosition> _new = [];
    private readonly List<WayPoint> _way = [];
    private int _here;
    internal IReadOnlyList<WayPoint> Way => _way;
    internal float Radius => radius;
    internal WayEnd AheadEnds { get; private set; }
    internal WayEnd BehindEnds { get; private set; }
    internal int Casts { get; set; }
    internal WorldPosition Middle => _places[_here];
    internal WorldPosition PlaceOf(int i) => _places[i];
    internal bool Knows => _places.Count > 1;

    internal void Forget()
    {
        _places.Clear();
        _way.Clear();
    }

    /// <summary>Begins anew at a place.</summary>
    internal void Starts(WorldPosition middle)
    {
        Forget();
        _places.Add(middle);
        _here = 0;
    }

    /// <summary>Feels one side of the way again.</summary>
    /// <param name="angle">How steep the way is right here, against <paramref name="ahead"/>.</param>
    internal void Feel(Vector3 ahead, Vector3 up, float angle, float reach, bool behind)
    {
        _new.Clear();
        if (behind)
        {
            BehindEnds = Roll(Middle, -ahead, up, -angle, reach);
            var here = Middle;
            _places.RemoveRange(0, _here + 1);
            _new.Reverse();
            _here = _new.Count;
            _new.Add(here);
            _places.InsertRange(0, _new);
            return;
        }
        AheadEnds = Roll(Middle, ahead, up, angle, reach);
        _places.RemoveRange(_here + 1, _places.Count - _here - 1);
        _places.AddRange(_new);
    }

    /// <summary>Feels on from where the way it knows ends.</summary>
    /// <param name="reach">Metres ahead from its middle.</param>
    internal void FeelsOn(Vector3 ahead, Vector3 up, float reach)
    {
        var end = _way[^1];
        if (AheadEnds != WayEnd.None || end.S >= reach) return;
        _new.Clear();
        AheadEnds = Roll(_places[^1], ahead, up, end.Angle, reach - end.S);
        _places.AddRange(_new);
    }

    /// <summary>Knows from now on what another one knows.</summary>
    internal void Takes(RollingBall other)
    {
        Forget();
        _places.AddRange(other._places);
        _way.AddRange(other._way);
        (_here, AheadEnds, BehindEnds) = (other._here, other.AheadEnds, other.BehindEnds);
    }

    /// <summary>Goes on along what it knows, or back. How far it got.</summary>
    internal float Moves(float metres)
    {
        var side = metres < 0 ? -1 : 1;
        var (left, at, i) = (Math.Abs(metres), Middle, _here);
        while (left > 0 && i + side >= 0 && i + side < _places.Count)
        {
            var piece = WallSense.Delta(_places[i + side], at);
            var length = piece.Length();
            if (length > left)
            {
                at = WallSense.Add(at, piece * (left / length));
                left = 0;
                break;
            }
            (at, left, i) = (_places[i + side], left - length, i + side);
        }
        // Its old middle stays a place of the way only where the others are far apart.
        if (at != _places[i])
        {
            var to = side > 0 ? i + 1 : i;
            _places.Insert(to, at);
            i = to;
        }
        _here = i;
        for (var k = _places.Count - 2; k > 0; k--)
            if (k != _here && WallSense.Delta(_places[k + 1], _places[k - 1]).LengthSquared() < 0.04f)
            {
                _places.RemoveAt(k);
                if (k < _here) _here--;
            }
        return Math.Abs(metres) - left;
    }

    /// <summary>Its middle has been set right against the land.</summary>
    internal void Settles(WorldPosition middle) => _places[_here] = middle;

    internal void Trims(float behind)
    {
        while (_here > 1 && _way.Count > 1 && _way[1].S < -behind)
        {
            _places.RemoveAt(0);
            _way.RemoveAt(0);
            _here--;
        }
    }

    /// <summary>The way as an animal sees it that lies so.</summary>
    /// <param name="angle">About how steep it is right here.</param>
    internal void Seen(Vector3 ahead, Vector3 up, float angle)
    {
        _way.Clear();
        var middle = Middle;
        for (var i = 0; i < _places.Count; i++)
        {
            var d = WallSense.Delta(_places[i], middle);
            _way.Add(new(0, new(Vector3.Dot(d, ahead), Vector3.Dot(d, up)), 0));
        }
        var (s, a) = (0f, angle);
        for (var i = _here + 1; i < _way.Count; i++)
        {
            (s, a) = Piece(_way[i - 1].At, _way[i].At, s, a, 1);
            _way[i] = _way[i] with { S = s, Angle = a };
        }
        (s, a) = (0, angle);
        for (var i = _here; i > 0; i--)
        {
            (var to, a) = Piece(_way[i - 1].At, _way[i].At, s, a, -1);
            _way[i] = _way[i] with { S = s, Angle = a };
            s = to;
        }
        _way[0] = _way[0] with { S = s, Angle = _way.Count > 1 ? _way[1].Angle : angle };

        static (float, float) Piece(Vector2 from, Vector2 to, float s, float a, int side)
        {
            var d = to - from;
            var length = d.Length();
            return (s + side * length, length < 1e-4f ? a : a + MathF.IEEERemainder(MathF.Atan2(d.Y, d.X) - a, 2 * MathF.PI));
        }
    }

    private WayEnd Roll(WorldPosition at, Vector3 ahead, Vector3 up, float angle, float reach)
    {
        var (x, y, s) = (0f, 0f, 0f);
        while (s < reach)
        {
            var step = s < 1.2f ? Math.Min(stride, 0.25f + 0.5f * Math.Max(0, stride - 0.4f)) : stride;
            var (from, turned) = ((x, y), 0f);
            while (true)
            {
                var free = Cast(x, y, angle, step);
                if (!free.Known) return WayEnd.Unknown;
                if (free.Inside)
                {
                    // It was set down a little too deep.
                    if (!Lifts(angle)) return WayEnd.Blocked;
                    if ((turned += 0.1f) > Most) return WayEnd.Blocked;
                    continue;
                }
                if (!free.Hit)
                {
                    var (ex, ey) = (x + step * MathF.Cos(angle), y + step * MathF.Sin(angle));
                    var to = angle - MathF.PI / 2;
                    var down = Cast(ex, ey, to, 1.4f * step);
                    if (!down.Known) return WayEnd.Unknown;
                    if (!down.Hit) down = Cast(ex, ey, to = angle - 3 * MathF.PI / 4, 2 * step);
                    if (!down.Known) return WayEnd.Unknown;
                    if (!down.Hit) return WayEnd.Air;
                    var far = down.Metres - Touch;
                    (x, y) = (ex + far * MathF.Cos(to), ey + far * MathF.Sin(to));
                    break;
                }
                if (free.Metres > 0.3f * step)
                {
                    (x, y) = (x + (free.Metres - Touch) * MathF.Cos(angle), y + (free.Metres - Touch) * MathF.Sin(angle));
                    break;
                }
                (angle, turned) = (angle + Turns, turned + Turns);
                if (turned > Most) return WayEnd.Blocked;
            }
            var (dx, dy) = (x - from.x, y - from.y);
            var gone = MathF.Sqrt(dx * dx + dy * dy);
            if (gone < 1e-3f) return WayEnd.Blocked;
            s += gone;
            angle += MathF.IEEERemainder(MathF.Atan2(dy, dx) - angle, 2 * MathF.PI);
            _new.Add(Place(x, y));
        }
        return WayEnd.None;

        Rolled Cast(float cx, float cy, float a, float metres)
        {
            Casts++;
            return land.Roll(Place(cx, cy), (ahead * MathF.Cos(a) + up * MathF.Sin(a)) * metres, radius);
        }
        WorldPosition Place(float cx, float cy) => WallSense.Add(at, ahead * cx + up * cy);
        bool Lifts(float a)
        {
            foreach (var by in stackalloc[] { 0.03f, 0.1f, 0.25f })
            {
                Casts++;
                var (nx, ny) = (x - by * MathF.Sin(a), y + by * MathF.Cos(a));
                if (land.Roll(Place(nx, ny), (ahead * MathF.Sin(a) - up * MathF.Cos(a)) * (by + 0.05f), radius) is not { Known: true, Inside: false } back) continue;
                var stays = Math.Max(0, back.Metres - Touch);
                (x, y) = (nx + stays * MathF.Sin(a), ny - stays * MathF.Cos(a));
                return true;
            }
            return false;
        }
    }

    /// <summary>The place so many metres along the way, or its end where it is shorter.</summary>
    internal WayPoint At(float s)
    {
        if (s <= _way[0].S) return _way[0];
        var i = From(s);
        if (i == _way.Count) return _way[^1];
        var (a, b) = (_way[i - 1], _way[i]);
        return new(s, Vector2.Lerp(a.At, b.At, b.S - a.S < 1e-5f ? 1 : (s - a.S) / (b.S - a.S)), b.Angle);
    }

    /// <summary>The first piece of the way that ends no nearer than so many metres on. It is asked for hundreds of times in a step.</summary>
    private int From(float s)
    {
        var (lo, hi) = (1, _way.Count);
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (_way[mid].S < s) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    /// <summary>The mean steepness between two places of the way; past an end of it that goes on as it was.</summary>
    internal float Mean(float from, float to)
    {
        if (_way.Count < 2 || !(to > from)) return At((from + to) / 2).Angle;
        var sum = _way[1].Angle * Math.Max(0, Math.Min(to, _way[0].S) - from) + _way[^1].Angle * Math.Max(0, to - Math.Max(from, _way[^1].S));
        for (var i = From(from); i < _way.Count && _way[i - 1].S < to; i++)
        {
            var piece = Math.Min(to, _way[i].S) - Math.Max(from, _way[i - 1].S);
            if (piece > 0) sum += _way[i].Angle * piece;
        }
        return sum / (to - from);
    }

    /// <summary>How far a point is off the land under the way, over zero on the animal's side of it.</summary>
    internal float Off(Vector2 point)
    {
        var (best, side) = (float.MaxValue, 1f);
        for (var i = 1; i < _way.Count; i++)
        {
            var (a, d) = (_way[i - 1].At, _way[i].At - _way[i - 1].At);
            var length = d.LengthSquared();
            if (length < 1e-8f) continue;
            var t = Vector2.Dot(point - a, d) / length;
            // The first and the last piece go on straight.
            if (i > 1) t = Math.Max(t, 0);
            if (i < _way.Count - 1) t = Math.Min(t, 1);
            var off = point - (a + d * t);
            var far = off.LengthSquared();
            if (far >= best) continue;
            (best, side) = (far, d.X * off.Y - d.Y * off.X);
        }
        return MathF.CopySign(MathF.Sqrt(best), side) + radius;
    }
}
