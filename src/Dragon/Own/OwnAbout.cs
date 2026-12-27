// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the look round a tamed dragon's fire asks the world.</summary>
internal interface IOwnAboutWorld
{
    /// <summary>Everything that has a place. Asked for once in a look, in a step of its own.</summary>
    IReadOnlyList<EntityId> All();
    /// <returns>Whether it still has one.</returns>
    bool Stands(EntityId one, out WorldPosition at);
}

/// <summary>
/// What stands where the fire of the tamed dragons comes down. To know it the whole world has to be gone over, some 20 ms in a wood: never in one step, but in bites. So it begins as the fire is held
/// back, and goes on ahead of it: where it will be by the time a look is through. An answer is good for the ground it was asked for and for nothing beyond; there nobody knows anything, until the next.
/// </summary>
internal sealed class OwnAbout(IOwnAboutWorld world)
{
    /// <summary>All that stood in a circle, whatever its height, no earlier than so.</summary>
    private sealed record Circle(WorldPosition Middle, double Since)
    {
        internal readonly List<(EntityId One, WorldPosition At)> Things = [];
    }

    /// <summary>Where one rider's fire comes down, and how that goes over the land.</summary>
    private sealed class Fire
    {
        internal WorldPosition At;
        internal Vector2 Goes;
        internal double When;
    }

    /// <summary>One look under way, for all of them together.</summary>
    private sealed class Look(List<Circle> circles, IReadOnlyList<EntityId> all, double began)
    {
        internal readonly List<Circle> Circles = circles;
        internal readonly IReadOnlyList<EntityId> All = all;
        internal readonly double Began = began;
        internal int Next, Steps = 1;
        internal double Longest;
    }

    private readonly Dictionary<EntityId, Fire> _fires = [];
    /// <summary>The newest first.</summary>
    private readonly List<Circle> _known = [];
    private Look? _look;
    private double _now, _takes = OwnNumbers.AboutTakes;

    /// <summary>The most things in a step, and the most of its time.</summary>
    internal int AStep { get; init; } = OwnNumbers.AboutAStep;
    internal double Bite { get; init; } = OwnNumbers.AboutBite;
    /// <summary>And no more milliseconds than this, however long the step is.</summary>
    internal double Most { get; init; } = double.PositiveInfinity;
    /// <summary>Seconds a look is good for.</summary>
    internal double Kept { get; init; } = OwnNumbers.AboutKept;

    /// <summary>What the last look came to: things gone over, steps, and the longest of them in milliseconds.</summary>
    internal (int Things, int Steps, double Longest) Last { get; private set; }

    /// <summary>A rider's fire comes down there, or would if they lit it now. Said in every step in which one is held back or burns.</summary>
    internal void Expects(EntityId rider, WorldPosition at)
    {
        if (!_fires.TryGetValue(rider, out var fire) || _now - fire.When > OwnNumbers.WayBreaks)
        {
            _fires[rider] = new() { At = at, When = _now };
            return;
        }
        var passed = _now - fire.When;
        if (passed > 0)
        {
            var goes = new Vector2((float)(at.X - fire.At.X), (float)(at.Z - fire.At.Z)) / (float)passed;
            // From one edge of the land to the next it jumps: that is not how fast it goes.
            if (goes.Length() <= OwnNumbers.AboutFastest) fire.Goes = Vector2.Lerp(fire.Goes, goes, (float)Math.Min(1, passed / OwnNumbers.AboutEvens));
        }
        (fire.At, fire.When) = (at, _now);
    }

    internal void Ended(EntityId rider) => _fires.Remove(rider);

    internal void Reset()
    {
        _fires.Clear();
        _known.Clear();
        (_look, _takes) = (null, OwnNumbers.AboutTakes);
    }

    /// <summary>One step of the server.</summary>
    /// <param name="asks">The fire breaks and digs at all here. While it doesn't nothing is looked at, and nothing kept for the moment in which it does again.</param>
    internal void Step(double seconds, bool asks = true)
    {
        if (!asks)
        {
            if (_fires.Count > 0 || _known.Count > 0) Reset();
            return;
        }
        try { Looks(seconds); }
        catch
        {
            // Whatever it had not come to stands there all the same: a look that breaks off says nothing.
            _look = null;
            throw;
        }
    }

    private void Looks(double seconds)
    {
        _now += seconds;
        _known.RemoveAll(c => _now - c.Since > Kept);
        if (_fires.Count > 0)
            foreach (var gone in _fires.Where(f => _now - f.Value.When > OwnNumbers.WayBreaks).Select(f => f.Key).ToArray()) _fires.Remove(gone);
        if (_fires.Count == 0)
        {
            _look = null;
            return;
        }
        var began = Stopwatch.GetTimestamp();
        double Took() => Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        if (_look is not { } look)
        {
            if (Wanted() is not { Count: > 0 } circles) return;
            // She is in the world herself: an empty one is no answer.
            if (world.All() is not { Count: > 0 } all) return;
            _look = new(circles, all, _now) { Longest = Took() };
            return;
        }
        look.Steps++;
        for (var n = 1; look.Next < look.All.Count && n <= AStep; n++)
        {
            var one = look.All[look.Next++];
            if (world.Stands(one, out var at))
                foreach (var circle in look.Circles)
                    if (Flat(circle.Middle, at) < OwnNumbers.AboutRound) circle.Things.Add((one, at));
            if (n % 32 == 0 && Took() > Math.Min(Bite * seconds * 1000, Most)) break;
        }
        look.Longest = Math.Max(look.Longest, Took());
        if (look.Next < look.All.Count) return;
        _known.InsertRange(0, look.Circles);
        // One that took long says more of the next than one that didn't.
        _takes = Math.Max(_now - look.Began, (_now - look.Began + _takes) / 2);
        Last = (look.All.Count, look.Steps, look.Longest);
        _look = null;
    }

    /// <summary>What stands within so many metres of a place, as far as a blast there asks. Null: nobody knows, or not any more.</summary>
    /// <param name="reach">A wider search than the usual blast must still fit entirely inside the look.</param>
    internal IEnumerable<EntityId>? Near(WorldPosition at, double reach)
    {
        foreach (var circle in _known)
            if (Flat(circle.Middle, at) <= OwnNumbers.AboutRound - Math.Max(OwnNumbers.AboutAsks, reach)) return circle.Things.Where(t => Far(t.At, at) < reach).Select(t => t.One);
        return null;
    }

    internal bool Knows(WorldPosition at) => _known.Exists(c => Holds(c, at));

    private static bool Holds(Circle circle, WorldPosition at) => Flat(circle.Middle, at) <= OwnNumbers.AboutRound - OwnNumbers.AboutAsks;

    /// <summary>The circles to look at now, so that it is known in time where the fires will be. None: that is known already.</summary>
    private List<Circle> Wanted()
    {
        List<Circle> wanted = [];
        var soon = _takes + OwnNumbers.AboutEarly;
        foreach (var fire in _fires.Values)
        {
            var then = On(fire.At, fire.Goes * (float)soon);
            if (Knows(fire.At) && _known.Exists(c => Holds(c, then) && _now + soon - c.Since <= Kept)) continue;
            // As far on as it gets while the answer is good, but so that it is known from the first moment too.
            var ahead = On(then, fire.Goes * (float)Math.Min(Kept / 2, OwnNumbers.AboutAhead / Math.Max(1, fire.Goes.Length())));
            wanted.Add(new(ahead, _now));
            // And for whoever holds it there after all, or turns back.
            if (Flat(ahead, fire.At) > OwnNumbers.AboutAhead / 2) wanted.Add(new(fire.At, _now));
        }
        return wanted;
    }

    private static WorldPosition On(WorldPosition at, Vector2 by) => new(at.X + by.X, at.Y, at.Z + by.Y);
    private static double Flat(WorldPosition a, WorldPosition b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    private static double Far(WorldPosition a, WorldPosition b) => Math.Sqrt(Math.Pow(Flat(a, b), 2) + (a.Y - b.Y) * (a.Y - b.Y));
}
