// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The hollow, the direction out over the valley, and the place the front talons can hook.</summary>
internal readonly record struct NestLedge(WorldPosition Home, double Out, WorldPosition Lip)
{
    internal WorldPosition Over(double ahead, double right = 0, double up = 0)
    {
        var point = Flat.Of(Lip).Along(Out, ahead).Along(Out + 90, right);
        return new(point.X, Lip.Y + up, point.Z);
    }
}

/// <summary>Look at all the land around a high point, and go to every edge there is with level ground behind it.
/// The book only needs the middle of the shelf. On a later visit check the same ways there again, in case somebody has dug it away.</summary>
internal sealed class NestSearch(WorldPosition from, WildLife life, bool atHome = false, bool visit = false)
{
    private readonly NestLife _how = life.Nests!;
    private IEnumerator<Flat>? _looks;
    private int _waited, _tries, _silent;
    /// <summary>The ground is looked for from a little over this height.</summary>
    private double _level = from.Y;
    /// <summary>Around a player it also looks for higher and lower ground: they didn't choose the highest point.</summary>
    private readonly double _over = visit ? WildNumbers.SkyOver : WildNumbers.ShoreOver, _down = visit ? WildNumbers.SkyDown : WildNumbers.ShoreDown;
    private NestLedge _candidate;
    private WallSense? _wall;
    private PerchSearch? _grip;
    private (Probe Found, WorldPosition At, bool Earth) _answer;
    /// <summary>The next question isn't about the ground but whether there is shroud in the air here. That takes no look.</summary>
    private WorldPosition? _air;
    private Probe _shroud;
    /// <summary>The next question is whether its way is free between these two places. That takes a look as the ground does.</summary>
    private (WorldPosition From, WorldPosition To)? _way;
    private Probe _free;

    internal NestLedge? Found { get; private set; }
    internal bool InVain => _waited >= WildNumbers.AsksInVain;

    /// <summary>All the way round in sixteenths, from the west on to both sides: as for ridge lift, the prevailing wind comes from there.</summary>
    private static readonly double[] s_ways = [.. Enumerable.Range(0, 16).Select(i => Handling.Off(-90 + (i + 1) / 2 * (i % 2 == 0 ? 22.5 : -22.5), 0))];

    // One MoveNext per answered ray, including the bisection. Never treat unloaded ground as air.
    internal Probe Step(ISpotHost host, ref int left)
    {
        if (_looks is null)
        {
            _looks = Look(host).GetEnumerator();
            if (!_looks.MoveNext()) return Probe.No;
        }
        while (left > 0)
        {
            if (_grip is not null)
            {
                // PerchSearch takes at most six rays per step, spread across three steps.
                if (left < 6) return Probe.Later;
                var feet = _candidate.Over(_how.Grip);
                var into = Vector3.Normalize(WallSense.Delta(_candidate.Lip, feet));
                var result = _grip.Find(feet, into, WildNumbers.LongestStep, out var grip);
                left -= _wall!.Rays;
                if (result == Probe.Later)
                {
                    _waited++;
                    return Probe.Later;
                }
                _waited = 0;
                // In flight it looks again too, from a little further on.
                if (result == Probe.No && ++_tries < WildNumbers.NestTries) return Probe.Later;
                _grip = null;
                if (result == Probe.Yes && grip.Lip.DistanceTo(_candidate.Lip) <= _how.Placed)
                {
                    Found = _candidate with { Lip = grip.Lip };
                    return Probe.Yes;
                }
                if (!_looks.MoveNext()) return Probe.No;
                return Probe.Later;
            }
            if (_air is { } air)
            {
                // Where nobody can tell for a long time that alone doesn't strike off a nest.
                _shroud = host.Shroud(air);
                if (_shroud == Probe.Later && ++_silent < WildNumbers.AsksInVain) return Probe.Later;
                _air = null;
                if (!_looks.MoveNext()) return Probe.No;
                if (Found is not null) return Probe.Yes;
                continue;
            }
            left--;
            if (_way is { } way) _free = host.Free(way.From, way.To);
            else _answer = host.Top(_looks.Current, _level + _over, _down, life);
            if ((_way is null ? _answer.Found : _free) == Probe.Later)
            {
                _waited++;
                return Probe.Later;
            }
            (_waited, _way) = (0, null);
            if (!_looks.MoveNext()) return Probe.No;
            if (Found is not null) return Probe.Yes;
        }
        return Probe.Later;
    }

    /// <summary>That one won't do after all: look for the next.</summary>
    internal void Another() => Found = null;

    private bool Dry(ISpotHost host) => _answer.Found == Probe.Yes && _answer.Earth && !host.Water(_answer.At);
    private bool Below(double y) => _answer.Found == Probe.Yes ? _answer.At.Y <= y : _answer.At == default;

    /// <summary>How high the last look found the ground. Under all it can see that is as deep as it looked, and inside a mountain as high.</summary>
    private double High => _answer.Found == Probe.Yes ? _answer.At.Y : _level + _over - (_answer.At == default ? _down : 0);

    private IEnumerable<Flat> Look(ISpotHost host)
    {
        var origin = Flat.Of(from);
        if (atHome)
        {
            foreach (var way in s_ways)
                foreach (var look in Fits(host, origin, way)) yield return look;
            yield break;
        }

        // The lie of the land first, a look each few metres. Around a player the nearest of it first.
        const double step = WildNumbers.NestStep;
        double[] rings = visit ? WildNumbers.NestVisits : [_how.Search];
        var n = (int)(rings[^1] / step);
        var land = new (double High, bool Dry)[2 * n + 1, 2 * n + 1];
        for (var x = 0; x <= 2 * n; x++)
            for (var z = 0; z <= 2 * n; z++) land[x, z].High = double.NaN;
        List<(Flat Home, double Out)> tried = [];
        HashSet<(int, int, double)> seen = [];
        foreach (var ring in rings)
        {
            for (var x = -n; x <= n; x++)
                for (var z = -n; z <= n; z++)
                {
                    var at = new Flat(origin.X + x * step, origin.Z + z * step);
                    if (origin.To(at) > ring || !double.IsNaN(land[x + n, z + n].High)) continue;
                    _level = from.Y;
                    yield return at;
                    land[x + n, z + n] = (High, Dry(host));
                }
            foreach (var (x, z, way) in Shelves(land, n))
                if (seen.Add((x, z, way)))
                    foreach (var look in Edge(host, new(origin.X + x * step, origin.Z + z * step), land[x + n, z + n].High, way, tried)) yield return look;
        }
    }

    /// <summary>From a level place out to the edge, and along it. Several places lead to the same edge: each stretch of it is looked at once.</summary>
    private IEnumerable<Flat> Edge(ISpotHost host, Flat place, double high, double way, List<(Flat Home, double Out)> tried)
    {
        _level = high;
        // The edge is where it is no longer level with that.
        var (near, far) = (0.0, 2 * _how.Setback);
        while (far - near > WildNumbers.ShoreExact)
        {
            var mid = (near + far) / 2;
            yield return place.Along(way, mid);
            if (High < _level - _how.Even) far = mid;
            else near = mid;
        }

        // Which way it falls there, by the ground all round. Then the edge once more, straight out, and a few steps on to both sides.
        var edge = place.Along(way, (near + far) / 2);
        var falls = Vector2.Zero;
        for (var round = 0; round < 360; round += 45)
        {
            yield return edge.Along(round, WildNumbers.NestAbout);
            var (sin, cos) = Math.SinCos(round * Math.PI / 180);
            falls -= new Vector2((float)sin, (float)cos) * (float)High;
        }
        var straight = Handling.Off(Math.Round(Math.Atan2(falls.X, falls.Y) * 180 / Math.PI / 22.5) * 22.5, 0);
        foreach (var along in WildNumbers.NestAlong)
        {
            (near, far) = (-WildNumbers.NestAbout, WildNumbers.NestAbout);
            var here = edge.Along(straight + 90, along);
            if (tried.Exists(one => one.Out == straight && one.Home.To(here.Along(straight, -_how.Setback)) < WildNumbers.NestAbout / 2)) continue;
            yield return here.Along(straight, far);
            if (High > _level - _how.Face) continue;
            while (far - near > WildNumbers.ShoreExact)
            {
                var mid = (near + far) / 2;
                yield return here.Along(straight, mid);
                if (High < _level - _how.Even) far = mid;
                else near = mid;
            }
            var home = here.Along(straight, (near + far) / 2 - _how.Setback);
            tried.Add((home, straight));
            foreach (var look in Fits(host, home, straight)) yield return look;
        }
    }

    /// <summary>Wherever it is level enough to lie and falls away in front: the most level place first, and of two like that the nearer one.</summary>
    private List<(int X, int Z, double Way)> Shelves((double High, bool Dry)[,] land, int n)
    {
        List<(int X, int Z, double Way, double Uneven)> all = [];
        foreach (var way in s_ways)
        {
            if (way % 45 != 0) continue;
            // The next look on either side and behind, also across the corner, and the one well past an edge.
            (int X, int Z)[] beside = [Next(way - 90, 1.2), Next(way + 90, 1.2), Next(way + 180, 1.2)];
            var before = Next(way, 2 * _how.Setback / WildNumbers.NestStep);
            for (var x = -n; x <= n; x++)
                for (var z = -n; z <= n; z++)
                {
                    if (At(x, z) is not { Dry: true, High: var high } || !(high - At(x + before.X, z + before.Z).High >= _how.Face)) continue;
                    var uneven = new Flat(0, 0).To(new(x, z)) * WildNumbers.NestStep / WildNumbers.NestFar;
                    foreach (var (i, k) in beside)
                        uneven += At(x + i, z + k) is { Dry: true, High: var there } && Math.Abs(there - high) <= WildNumbers.StepUp ? Math.Abs(there - high) : double.PositiveInfinity;
                    if (double.IsFinite(uneven)) all.Add((x, z, way, uneven));
                }
        }
        return [.. all.OrderBy(one => one.Uneven).Select(one => (one.X, one.Z, one.Way))];

        (double High, bool Dry) At(int x, int z) => Math.Abs(x) > n || Math.Abs(z) > n ? (double.NaN, false) : land[x + n, z + n];
        static (int X, int Z) Next(double way, double steps) => new Flat(0, 0).Along(way, steps) is var there ? ((int)Math.Round(there.X), (int)Math.Round(there.Z)) : default;
    }

    /// <summary>Where its ride leads (<see cref="NestRide"/>): the way home over the current, and the round of the banks at the lowest it flies there.</summary>
    private IEnumerable<WorldPosition> Flies(NestLedge ledge)
    {
        yield return ledge.Over(_how.Setback);
        yield return ledge.Over(_how.Current / 2);
        for (var ahead = _how.Current; ahead <= _how.Out; ahead += _how.Radius)
            yield return ledge.Over(ahead, _how.Wide * (ahead - _how.Current) / (_how.Out - _how.Current));
        yield return ledge.Over(_how.Out, _how.Wide);
        var middle = ledge.Over(_how.Out, up: _how.Over - _how.Rise);
        yield return middle;
        for (var way = 0; way < 360; way += 45)
        {
            var on = Flat.Of(middle).Along(way, _how.Wide);
            yield return new(on.X, middle.Y, on.Z);
        }
    }

    /// <summary>The way home with room for its wings: with a rider who steers for the feathers at once, with one who takes their time, and from there in to the ledge.</summary>
    private IEnumerable<(WorldPosition From, WorldPosition To)> Comes(NestLedge ledge)
    {
        var wide = _how.Placed + SkyNumbers.Wide;
        foreach (var up in new[] { -WildNumbers.NestUnder, WildNumbers.NestHigh })
            for (var side = -1; side <= 1; side++)
            {
                var turns = ledge.Over(_how.Out, _how.Wide + side * wide, up);
                var middle = ledge.Over(_how.Out - _how.Wide, side * wide, up);
                var rises = ledge.Over(_how.Current, side * wide, up);
                yield return (turns, middle);
                yield return (middle, rises);
                yield return (turns, rises);
                yield return (rises, ledge.Over(_how.Grip, side * SkyNumbers.Wide, up));
            }
    }

    /// <summary>Whether it can live there, with the edge just so far out this way.</summary>
    private IEnumerable<Flat> Fits(ISpotHost host, Flat home, double yaw)
    {
        var top = home.Along(yaw, _how.Setback);
        if (host.Taken(home, life) || !atHome && !visit && host.Likes(home, life) <= 0) yield break;
        yield return home;
        if (!Dry(host)) yield break;
        var stand = _answer.At;
        if (atHome && Math.Abs(stand.Y - from.Y) > _how.Even) yield break;

        // Solid under both talons, steep immediately in front, then open to the column.
        yield return top.Along(yaw, -_how.Bite);
        if (!Dry(host) || Math.Abs(_answer.At.Y - stand.Y) > WildNumbers.StepUp) yield break;
        var lip = new WorldPosition(top.X, _answer.At.Y, top.Z);
        for (var side = -1; side <= 1; side++)
        {
            var across = top.Along(yaw + 90, side * _how.Bite);
            yield return across.Along(yaw, _how.Within);
            if (!Below(lip.Y - _how.Face)) yield break;
            if (side == 0) continue;
            yield return across.Along(yaw, -_how.Bite);
            if (!Dry(host) || Math.Abs(_answer.At.Y - lip.Y) > _how.Bite) yield break;
        }
        foreach (var far in new[] { _how.Setback, _how.Current / 2, _how.Current, _how.Current + _how.Radius })
        {
            yield return top.Along(yaw, far);
            if (!Below(lip.Y - Math.Min(_how.Drop, far))) yield break;
        }

        // There must also be space to turn back in, to one side of the current. A second
        // ridge right across that approach would keep it circling forever.
        for (var ahead = _how.Current; ahead <= _how.Out; ahead += _how.Radius)
        {
            var side = _how.Wide * (ahead - _how.Current) / (_how.Out - _how.Current);
            yield return top.Along(yaw, ahead).Along(yaw + 90, side);
            if (!Below(lip.Y)) yield break;
        }
        yield return top.Along(yaw, _how.Out).Along(yaw + 90, _how.Wide);
        if (!Below(lip.Y)) yield break;

        // A dry landing, the meat and a way back along either side. Backing off never requires
        // walking out over the edge. A glider can also come straight in from the open side.
        for (var way = 0; way < 360; way += 45)
        {
            yield return home.Along(yaw + way, _how.Room);
            if (!Dry(host) || Math.Abs(_answer.At.Y - stand.Y) > _how.Even) yield break;
        }
        yield return home.Along(yaw + 180, _how.Retreat + _how.Even);
        if (!Dry(host) || Math.Abs(_answer.At.Y - stand.Y) > WildNumbers.StepUp) yield break;
        _candidate = new(stand, yaw, lip);
        // It never takes its rider through the shroud. Above a valley full of it that may be the deadly kind, and two banks are enough for that.
        foreach (var air in Flies(_candidate))
        {
            _air = air;
            yield return top;
            if (_shroud == Probe.Yes) yield break;
        }
        // A ridge between two of the looks above would turn it back each time, until they have had enough.
        foreach (var way in Comes(_candidate))
        {
            _way = way;
            yield return top;
            if (_free == Probe.No) yield break;
        }
        if ((_wall = host.NestWall()) is null)
        {
            Found = _candidate;
            yield return top;
            yield break;
        }
        (_grip, _tries) = (new(_how.Perch, _wall), 0);
        yield return top;
    }
}
