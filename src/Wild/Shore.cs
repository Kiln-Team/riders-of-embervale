// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>One look at the ground, and at the water over it.</summary>
/// <param name="Found">Later: that piece of the world is still on its way here.</param>
/// <param name="Tar">It isn't water but tar: the ground is its top, and it has no bed.</param>
internal readonly record struct Wetness(Probe Found, WorldPosition At, double Depth, bool Tar = false)
{
    /// <summary>What tar counts as, in metres of water: more than any animal asks for.</summary>
    internal const double Bottomless = 9;

    /// <summary>How high the water stands there, or the ground where there is none.</summary>
    internal double Surface => Tar ? At.Y : At.Y + Depth;

    /// <summary>The ground under a place, looked for from a little above a height that is known.</summary>
    internal static Wetness Of(ISpotHost host, Flat at, double height, bool far, WildLife life)
    {
        var (over, down) = far ? (WildNumbers.SkyOver, WildNumbers.SkyDown) : (WildNumbers.ShoreOver, WildNumbers.ShoreDown);
        var (found, ground, _) = host.Top(at, height + over, down, life);
        if (found != Probe.Yes) return new(found, default, 0);
        if (host.Tar(ground, life)) return new(Probe.Yes, ground, Bottomless, true);
        return host.Depth(ground) is { } depth ? new(Probe.Yes, ground, depth) : default(Wetness) with { Found = Probe.Later };
    }
}

/// <summary>Several looks side by side: the ground comes in pieces, so everything that is open is asked in turn across steps (<see cref="ISpotHost.Top"/>).</summary>
internal sealed class Looks(Flat[] at, double height, bool far, WildLife life)
{
    private readonly Wetness[] _seen = [.. Enumerable.Repeat(default(Wetness) with { Found = Probe.Later }, at.Length)];
    private int _next, _silent;
    private bool _heard;

    internal IReadOnlyList<Wetness> Seen => _seen;
    /// <summary>The ground there doesn't come at all.</summary>
    internal bool InVain => _silent >= WildNumbers.AsksInVain;

    /// <summary>True: everything was seen.</summary>
    /// <param name="left">How many questions to the ground there is time for.</param>
    internal bool Step(ISpotHost host, ref int left)
    {
        for (; _next < _seen.Length; _next++)
        {
            if (_seen[_next].Found != Probe.Later) continue;
            if (left <= 0) return false;
            left--;
            _seen[_next] = Wetness.Of(host, at[_next], height, far, life);
            if (_seen[_next].Found != Probe.Later) _heard = true;
        }
        _next = 0;
        var open = Array.Exists(_seen, static one => one.Found == Probe.Later);
        if (open) _silent = _heard ? 0 : _silent + 1;
        _heard = false;
        return !open;
    }

    internal static Flat[] Round(Flat middle, params ReadOnlySpan<double> far)
    {
        List<Flat> all = [];
        foreach (var metres in far)
            for (var way = 0; way < Ways; way++) all.Add(middle.Along(way * 360.0 / Ways, metres));
        return [.. all];
    }

    internal const int Ways = 8;
}

/// <summary>What is around the place of one that lives at the water: where the land is, and where the deep water.</summary>
internal sealed class Shore(WorldPosition home, WildLife life)
{
    private readonly double _far = life.Waters!.Within > 0 ? life.Waters.Within : WildNumbers.LookApart;
    private readonly MealLife? _meal = life.Waters!.Before > 0 ? life.Islands?.Meal : null;
    private Looks? _here, _looks, _stands, _land;
    private double[] _ways = [];
    private int _before = -1;
    private bool? _inTar;

    internal WorldPosition Home { get; } = home;
    /// <summary>The way it lies, in degrees: to the land, for whoever comes to it.</summary>
    internal double Faces { get; private set; }
    /// <summary>Metres to its nearer looks: so far along <see cref="Faces"/> there is firm ground.</summary>
    internal double Near => _far / 2;
    /// <summary>The nearest place with as much water as it needs; null for one that needs none.</summary>
    internal WorldPosition? Deep { get; private set; }
    /// <summary>The ways, in degrees, on which somebody can walk to it from firm ground (<see cref="WildWaters.Lands"/>). Empty where nobody asks.</summary>
    internal IReadOnlyList<double> WaysIn { get; private set; } = [];
    internal bool InVain => _here is { InVain: true } || _looks is { InVain: true } || _stands is { InVain: true } || _land is { InVain: true };
    /// <summary>It is out in tar, and not at the edge of water. Whoever doesn't say it, as a herd that has only kept the place, has it looked up (<see cref="Look"/>).</summary>
    internal bool InTar { get => _inTar == true; init => _inTar = value; }

    /// <summary>Degrees to either side of the way uphill where there may be a place to stand when there is none right before it.</summary>
    private const double Beside = 20;
    /// <summary>Ways in are looked for so many degrees apart and so many to either side of where it faces, the ground on them in rings so many metres apart from the first one on.</summary>
    internal const double Apart = 20;
    private const int Sides = 3;
    private const double FirstRing = 5, Rings = 2.5;

    /// <summary>Yes: it can live here. No: there is no land to come from, or no deep water, any more.</summary>
    internal Probe Look(ISpotHost host, ref int left)
    {
        if (_inTar is null && life.Waters!.Tar is not null)
        {
            _here ??= new([Flat.Of(Home)], Home.Y, false, life);
            if (!_here.Step(host, ref left)) return _here.InVain ? Probe.No : Probe.Later;
            _inTar = _here.Seen[0].Tar;
        }
        _looks ??= new(Looks.Round(Flat.Of(Home), _far / 2, _far), Home.Y, false, life);
        if (!_looks.Step(host, ref left)) return _looks.InVain ? Probe.No : Probe.Later;
        var (waters, seen) = (life.Waters!, _looks.Seen);
        // Uphill all told, over both rounds: of eight ways alone it would lie askew.
        var (x, z) = (0.0, 0.0);
        for (var i = 0; i < seen.Count; i++)
        {
            if (seen[i].Found != Probe.Yes) continue;
            var (yaw, up) = (WayOf(i), Math.Clamp(seen[i].At.Y - Home.Y, -WildNumbers.StepUp * 2, WildNumbers.StepUp * 2));
            (x, z) = (x + Math.Sin(yaw * Math.PI / 180) * up, z + Math.Cos(yaw * Math.PI / 180) * up);
        }
        var uphill = Math.Atan2(x, z) * 180 / Math.PI;
        // Somebody has to be able to stand before it: the ways where they can, the one nearest to uphill first.
        List<(double Off, double Way)> banks = [];
        for (var i = 0; i < Looks.Ways; i++)
        {
            var one = seen[i];
            if (one.Found != Probe.Yes || one.Depth > waters.Most || Math.Abs(one.At.Y - Home.Y) > _far / 2 * WildNumbers.Wall) continue;
            var off = Math.Abs(Handling.Off(WayOf(i), uphill));
            banks.Add((off, off <= 180.0 / Looks.Ways ? uphill : WayOf(i)));
        }
        if (_meal is { } meal)
        {
            // The way uphill itself was between two looks, and a bank can be a wall that is over within the first of them (isle-1): whoever feeds it stands right there.
            if (_stands is null)
            {
                _ways = [.. banks.OrderBy(static bank => bank.Off).SelectMany((bank, i) => i == 0 ? new[] { bank.Way, bank.Way + Beside, bank.Way - Beside } : [bank.Way])];
                if (_ways.Length == 0) return Probe.No;
                _stands = new([.. _ways.Select(way => meal.Before(Flat.Of(Home), way).At)], Home.Y, false, life);
            }
            if (!_stands.Step(host, ref left)) return _stands.InVain ? Probe.No : Probe.Later;
            for (_before = Math.Max(_before, 0); _before < _ways.Length; _before++, _land = null)
            {
                var place = _stands.Seen[_before];
                if (place.Found != Probe.Yes || place.Depth > meal.Wades || place.At.Y - Home.Y > waters.Before) continue;
                Faces = Handling.Off(_ways[_before], 0);
                if (waters.Lands <= 0) return Probe.Yes;
                _land ??= new(Fan(), Home.Y, false, life);
                if (!_land.Step(host, ref left)) return _land.InVain ? Probe.No : Probe.Later;
                WaysIn = Walks(place, meal.Wades);
                if (WaysIn.Count > 0) return Probe.Yes;
            }
            return Probe.No;
        }
        foreach (var (_, way) in banks.OrderBy(static bank => bank.Off))
        {
            Faces = way;
            if (waters.Within <= 0) return Probe.Yes;
            Deep = Behind(way);
            if (Deep is not null) return Probe.Yes;
            // Uphill is the way out of water. A pool of tar lies in a hollow with ragged banks: any of them will do that has open tar across from it.
            if (!InTar) break;
        }
        return Probe.No;

        // The deepest on the nearer round, else on the far one, and not on the side it looks to.
        WorldPosition? Behind(double faces)
        {
            for (var ring = 0; ring < seen.Count; ring += Looks.Ways)
            {
                Wetness? best = null;
                for (var i = ring; i < ring + Looks.Ways; i++)
                    if (seen[i].Found == Probe.Yes && seen[i].Depth >= waters.Deep && Math.Abs(Handling.Off(WayOf(i), faces)) >= 90 && (best is not { } other || seen[i].At.Y < other.At.Y)) best = seen[i];
                if (best is { } deep) return deep.At;
            }
            return null;
        }

        static double WayOf(int i) => i % Looks.Ways * 360.0 / Looks.Ways;
    }

    private const int Fans = 2 * Sides + 1;

    /// <summary>The ground it faces, from the first ring out to where there has to be land: ring after ring, in each from the one side to the other.</summary>
    private Flat[] Fan()
    {
        List<Flat> all = [];
        for (var far = FirstRing; far < life.Waters!.Lands + Rings / 2; far += Rings)
            for (var i = -Sides; i <= Sides; i++) all.Add(Flat.Of(Home).Along(Faces + i * Apart, far));
        return [.. all];
    }

    /// <summary>From where somebody stands before it outward, ring by ring, straight on or over to the next way beside: no deeper than one can wade and nowhere up or down a wall. The ways that end on firm ground.</summary>
    private double[] Walks(Wetness stands, double wades)
    {
        var (seen, steep) = (_land!.Seen, Rings * WildNumbers.Wall);
        var comes = new bool[Fans];
        for (var ring = 0; ring < seen.Count / Fans; ring++)
        {
            var next = new bool[Fans];
            for (var i = 0; i < Fans; i++)
            {
                var one = seen[ring * Fans + i];
                if (one.Found != Probe.Yes || one.Tar || one.Depth > wades) continue;
                for (var from = Math.Max(i - 1, 0); from <= Math.Min(i + 1, Fans - 1) && !next[i]; from++)
                    next[i] = ring == 0 ? Math.Abs(i - Sides) <= 1 && Math.Abs(one.At.Y - stands.At.Y) <= steep : comes[from] && Math.Abs(one.At.Y - seen[(ring - 1) * Fans + from].At.Y) <= steep;
            }
            comes = next;
        }
        return [.. Enumerable.Range(0, Fans).Where(i => comes[i] && seen[seen.Count - Fans + i].Depth <= 0).Select(i => Handling.Off(Faces + (i - Sides) * Apart, 0))];
    }
}

/// <summary>
/// Looks for the home of one that lives at the water, from some ground on: downhill until the water is as deep as it needs it, then back between the last dry step and the first wet one to
/// where it lies. Nobody has a map of the water, but it lies where the land is lowest. A few looks at the ground in each step, as <see cref="SpotSearch"/> does.
/// </summary>
/// <param name="from">Where it begins.</param>
/// <param name="life">Whose home it is to be.</param>
/// <param name="sky">Only the place is known and not how high the ground is there.</param>
internal sealed class ShoreWalk(WorldPosition from, WildLife life, bool sky = false)
{
    private enum Stage { Begins, Down, Up, Between, Out, Home }

    private readonly WildWaters _waters = life.Waters!;
    private readonly double _wants = life.Waters!.Within > 0 ? life.Waters.Deep : life.Waters.Least;
    private Stage _stage;
    private Looks _looks = new([Flat.Of(from)], from.Y, sky, life);
    private Wetness _at, _dry, _wet;
    private bool _crossed, _far;
    private int _steps;
    private Shore? _shore;

    /// <summary>Its home, once there is one.</summary>
    internal Shore? Found { get; private set; }
    /// <summary>It ended because the ground didn't come.</summary>
    internal bool InVain { get; private set; }

    /// <param name="left">How many questions to the ground there is time for; how many are left after it.</param>
    internal Probe Step(ISpotHost host, ref int left)
    {
        while (true)
        {
            if (_stage == Stage.Home)
            {
                var fits = _shore!.Look(host, ref left);
                if (fits == Probe.Yes && host.Likes(Flat.Of(_shore.Home), life) > 0 && !host.Taken(Flat.Of(_shore.Home), life)) Found = _shore;
                else if (fits == Probe.Yes) fits = Probe.No;
                InVain = _shore.InVain;
                return fits;
            }
            if (!_looks.Step(host, ref left))
            {
                InVain = _looks.InVain;
                return InVain ? Probe.No : Probe.Later;
            }
            if (!Goes()) return Probe.No;
        }
    }

    /// <summary>Everything it asked for is there: what it asks for next. False: there is no home for it here.</summary>
    private bool Goes()
    {
        switch (_stage)
        {
            case Stage.Begins:
                if (_looks.Seen[0] is not { Found: Probe.Yes } first) return false;
                // Known to be good, and still what it was: it lies right there.
                return first.Tar && _waters.Knows(Flat.Of(first.At)) ? Lives(first) : Stands(_looks.Seen[0], Stage.Down);
            case Stage.Down:
                var low = Best(static one => one.At.Y);
                if (low is { } lower && lower.At.Y < _at.At.Y - WildNumbers.ShoreFalls)
                {
                    if (_waters.Most >= _at.Depth && lower.Depth > _waters.Most) (_dry, _wet, _crossed) = (_at, lower, true);
                    return Stands(lower, Stage.Down);
                }
                if (!_far) return Asks(true);
                // The lowest ground there is.
                return _waters.Within <= 0 && _waters.Fits(_at.Depth) && Lives(_at);
            case Stage.Up:
                if (Best(static one => one.Depth > 0 ? one.Depth : -one.At.Y / 1e4) is not { } higher || higher.At.Y <= _at.At.Y + WildNumbers.ShoreFalls) return !_far && Asks(true);
                if (higher.Depth <= _waters.Most) (_dry, _wet, _crossed) = (higher, _at, true);
                return Stands(higher, Stage.Up);
            case Stage.Out:
                return _looks.Seen[0] is { Found: Probe.Yes, Tar: true } out_ && Lives(out_);
            default:
                if (_looks.Seen[0] is not { Found: Probe.Yes } half) return false;
                if (half.Depth <= _waters.Most) _dry = half;
                else _wet = half;
                return Between();
        }
    }

    private bool Stands(Wetness at, Stage goes)
    {
        (_at, _stage) = (at, goes);
        if (++_steps > WildNumbers.ShoreSteps) return false;
        if (goes == Stage.Down && at.Depth >= _wants)
        {
            if (_crossed) return Between();
            if (_waters.Within <= 0 && _waters.Fits(at.Depth)) return Lives(at);
            _stage = Stage.Up;
        }
        else if (goes == Stage.Up && _crossed) return Between();
        return Asks(false);
    }

    /// <summary>All round where it stands: near, or farther off when nothing near leads on.</summary>
    private bool Asks(bool far)
    {
        _far = far;
        _looks = new(Looks.Round(Flat.Of(_at.At), far ? WildNumbers.ShoreFar : WildNumbers.LookApart), _at.At.Y, far, life);
        return true;
    }

    /// <summary>The edge is between two looks: halfway from one to the other, until it knows it well enough.</summary>
    private bool Between()
    {
        var (dry, wet) = (Flat.Of(_dry.At), Flat.Of(_wet.At));
        // A wall down into the water is no shore.
        if (dry.To(wet) <= WildNumbers.ShoreExact)
        {
            if (!_waters.Fits(_dry.Depth) || _dry.At.Y > _wet.Surface + WildNumbers.ShoreExact) return false;
            if (!_wet.Tar) return Lives(_dry);
            // In water it lies at the edge; in tar it lies out in it, where nobody sees more of it than its eyes.
            _stage = Stage.Out;
            _looks = new([wet.Along(dry.Toward(wet), _waters.Tar!.Home)], _wet.At.Y, false, life);
            return true;
        }
        _stage = Stage.Between;
        _looks = new([new((dry.X + wet.X) / 2, (dry.Z + wet.Z) / 2)], Math.Max(_dry.At.Y, _wet.At.Y), dry.To(wet) > WildNumbers.LookApart * 1.5, life);
        return true;
    }

    private bool Lives(Wetness at)
    {
        (_stage, _shore) = (Stage.Home, new(at.At, life) { InTar = at.Tar });
        return true;
    }

    private Wetness? Best(Func<Wetness, double> by)
    {
        Wetness? best = null;
        foreach (var one in _looks.Seen)
            if (one.Found == Probe.Yes && (best is not { } other || by(one) < by(other))) best = one;
        return best;
    }
}
