// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using Kiln;

namespace WarHorse;

/// <summary>What a horse is seen doing, as far as its armour cares.</summary>
internal enum HorseBearing { Ground, Air, Water, Lies }

/// <summary>
/// The creatures this screen draws just now, with what the graph of each shows. All of them, the game's own too: a horse with legs alone is known by its
/// foot solver (<see cref="HorseSprings"/>), but the one with wings goes without it, and before its first ride nothing in its graph tells it from
/// another creature. Who asks goes by the model it is drawn with (<see cref="DrawnLooks"/>).
/// </summary>
internal sealed class HorsesInSight(Func<double>? clock = null)
{
    /// <summary>Seconds after which one that isn't drawn any more is out of sight, and after which it is forgotten.</summary>
    internal const double Forgets = 0.5, Drops = 5;
    /// <summary>The engine's own id for a creature that lies dead. Kiln lays a fallen companion's body in it.</summary>
    internal const uint DeadId = 0x5E840C07;

    private sealed class One
    {
        internal double At, Since;
        internal uint State;
    }

    private readonly ConcurrentDictionary<EntityId, One> _seen = new();
    private int _came;
    /// <summary>Goes up each time one comes into sight that wasn't there. Any thread.</summary>
    internal int Came => Volatile.Read(ref _came);
    private double Now => clock?.Invoke() ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>It is drawn in this frame, and its graph shows that. The game's own threads, one creature at a time.</summary>
    internal void See(EntityId creature, uint state)
    {
        var one = _seen.GetOrAdd(creature, static _ => new One());
        var now = Now;
        if (one.At == 0 || one.State != state) Volatile.Write(ref one.Since, now);
        Volatile.Write(ref one.State, state);
        var comes = !(now - one.At < Forgets);
        Volatile.Write(ref one.At, now);
        if (comes) Interlocked.Increment(ref _came);
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>): forgets those that are gone.</summary>
    internal void Round()
    {
        var now = Now;
        foreach (var (id, one) in _seen)
            if (now - Volatile.Read(ref one.At) > Drops) _seen.TryRemove(new(id, one));
    }

    internal IEnumerable<EntityId> All
    {
        get
        {
            var now = Now;
            return _seen.Where(s => now - Volatile.Read(ref s.Value.At) < Forgets).Select(static s => s.Key);
        }
    }

    /// <summary>What it is seen doing; null if this screen hasn't drawn it. Any thread.</summary>
    internal HorseBearing? Bearing(EntityId horse) => _seen.TryGetValue(horse, out var one) ? Of(Volatile.Read(ref one.State)) : null;

    /// <summary>The state its graph shows, and for how many seconds it has; null if this screen hasn't drawn it. Any thread.</summary>
    internal (uint State, double Seconds)? Shown(EntityId creature) => _seen.TryGetValue(creature, out var one) ? (Volatile.Read(ref one.State), Now - Volatile.Read(ref one.Since)) : null;

    internal static HorseBearing Of(uint state) =>
        state == DeadId ? HorseBearing.Lies
        : HorseSprings.InFlight(state) ? HorseBearing.Air
        : HorseClips.Afloat(state) ? HorseBearing.Water
        : HorseBearing.Ground;
}
