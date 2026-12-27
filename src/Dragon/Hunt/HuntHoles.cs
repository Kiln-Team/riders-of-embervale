// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Numerics;

namespace WarHorse;

/// <summary>
/// Where her dive could dig its crater: every place of the clearing on which she could come down is asked, a few in each step while she is still busy with something else up there. So she knows the nearest one when she needs
/// it. Only the very nearest was asked before, and where that was spared there was no dive at all (12-25: two fights, none).
/// </summary>
internal sealed class HuntHoles(HuntGround ground, HuntFloor floor)
{
    /// <summary>So many are asked in a step, as long as that has taken no more milliseconds than this; and one that nobody can tell of yet is asked again after so many seconds.</summary>
    private const int PerStep = 2;
    private const double StepMs = 1.5, Again = 0.5;
    /// <summary>What has been said of one is good for so many seconds, for somebody may walk or build there: then it is only asked whose land it is now, for trying out the hole costs a millisecond. And until something is dug so near to it: then all of it is asked anew.</summary>
    private const double Kept = 25;
    private const float Beside = 8;
    /// <summary>A place that is torn already counts as so much farther away.</summary>
    private const float Torn = 6;

    private sealed class Hole(Vector3 at)
    {
        internal readonly Vector3 At = at;
        internal float? Deep;
        internal string Why = "";
        internal double Until, Next;
        /// <summary>The ground there is still as it was when the hole was tried out.</summary>
        internal bool Tried;
    }

    private List<Hole>? _all;
    private int _bites;
    private double _now;

    /// <summary>All of them, and those nobody has been able to say anything about.</summary>
    internal int All => _all?.Count ?? 0;
    internal int Unknown => _all?.Count(static h => h.Deep is null) ?? 0;
    internal int Good => _all?.Count(static h => h.Deep > 0) ?? 0;

    /// <summary>The ground is other now: where she could dig is looked for anew.</summary>
    internal void Forgets() => (_all, _bites) = (null, 0);

    /// <param name="prey">Where they are: what is near to one of them is asked first.</param>
    internal void Step(double seconds, IReadOnlyList<Vector3> prey)
    {
        _now += seconds;
        if (!floor.Known) return;
        _all ??= [.. floor.Places().Select(static at => new Hole(at))];
        if (_bites > ground.Bites) _bites = ground.Bites;
        for (; _bites < ground.Bites; _bites++)
        {
            var (at, radius) = ground.Bite(_bites);
            foreach (var hole in _all)
                if (DragonPrey.Flat(hole.At - at) < radius + Beside) (hole.Until, hole.Tried) = (0, false);
        }
        var began = Stopwatch.GetTimestamp();
        for (var n = 0; n < PerStep && (n == 0 || Stopwatch.GetElapsedTime(began).TotalMilliseconds < StepMs); n++)
        {
            Hole? next = null;
            var least = double.MaxValue;
            foreach (var hole in _all)
            {
                if (_now < hole.Next || hole.Deep is not null && _now < hole.Until) continue;
                // First whatever hasn't been asked at all.
                var far = (hole.Deep is null ? 0.0 : 1000) + Nearest(hole.At, prey);
                if (far < least) (next, least) = (hole, far);
            }
            if (next is null) return;
            Asks(next);
        }
    }

    private static double Nearest(Vector3 at, IReadOnlyList<Vector3> prey)
    {
        var least = double.MaxValue;
        foreach (var one in prey) least = Math.Min(least, DragonPrey.Flat(one - at));
        return least;
    }

    private void Asks(Hole hole)
    {
        var had = hole.Tried && hole.Deep > 0 ? hole.Deep : null;
        if (ground.DivesTo(Old(hole.At), out var why, had) is not { } deep) hole.Next = _now + Again;
        else (hole.Deep, hole.Why, hole.Until, hole.Next, hole.Tried) = (deep, why, _now + Kept, 0, true);
    }

    /// <summary>The earth that lies there now is swept away by her crater: she falls on the old land, and lies as deep under that as there is a hole.</summary>
    private Vector3 Old(Vector3 at) => floor.First(at) is { } was ? at with { Y = was } : at;

    /// <summary>Every place she may dig at, the nearest to somebody first. As long as nobody can tell of any, those that haven't been told of: they are asked again before she falls.</summary>
    internal IReadOnlyList<Vector3> Near(Vector3 prey, float within)
    {
        if (_all is null) return [];
        List<(Vector3 At, double Far)> good = [], unknown = [];
        foreach (var hole in _all)
        {
            var far = DragonPrey.Flat(hole.At - prey);
            if (hole.Deep is 0 || far > within || floor.Dug(hole.At) is var dug && dug > HuntGround.TornInto) continue;
            (hole.Deep is null ? unknown : good).Add((Old(hole.At), far + (dug > HuntGround.DivesInto ? Torn : 0)));
        }
        return [.. (good.Count > 0 ? good : unknown).OrderBy(static h => h.Far).Select(static h => h.At)];
    }

    /// <summary>It has been said of that place that it may be dug.</summary>
    internal bool WasGood(Vector3 at) => _all?.Find(h => DragonPrey.Flat(h.At - at) < 0.1)?.Deep > 0;

    /// <summary>That one has been asked just now, and may not be dug.</summary>
    internal void No(Vector3 at, string why)
    {
        if (_all?.Find(h => DragonPrey.Flat(h.At - at) < 0.1) is { } hole) (hole.Deep, hole.Why, hole.Until) = (0, why, _now + Kept);
    }

    /// <summary>Why there is none, for the log: how many places there are, each reason with its number, and the place that was nearest to somebody.</summary>
    internal string Told(Vector3 prey)
    {
        if (_all is not { Count: > 0 }) return "no ground she could come down on";
        var near = _all.MinBy(h => DragonPrey.Flat(h.At - prey))!;
        var whys = string.Join(", ", _all.GroupBy(static h => h.Deep switch { null => "nobody can tell yet", > 0 => "free", _ => h.Why }).OrderByDescending(static g => g.Count()).Select(static g => $"{g.Count()} {g.Key}"));
        return FormattableString.Invariant($"{_all.Count} places: {whys}; the nearest, {DragonPrey.Flat(near.At - prey):0} m off at ({near.At.X:0.0} {near.At.Y:0.0} {near.At.Z:0.0}): {(near.Deep switch { null => "nobody can tell yet", > 0 => "free", _ => near.Why })}");
    }
}
