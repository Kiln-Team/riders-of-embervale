// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The dragons a player's own game draws, and which clip each one flies in. The server says nothing of it: the state of her graph names the clip, and since when it shows is counted here.
/// </summary>
internal sealed class DragonsAloft(Func<double>? clock = null)
{
    /// <summary>Seconds without a picture after which nobody knows what she does, and after which she is forgotten.</summary>
    private const double Forgets = 0.5, Drops = 5;
    /// <summary>Every dragon's graph gets this number, and no other animal's has it.</summary>
    private static readonly Lazy<uint> s_look = new(static () => ActorAnimations.GraphInputId($"{HorseKinds.ModId}:{DragonKinds.Numbers[2]}"));

    /// <summary>What she flies in; written as a whole, for another thread reads it.</summary>
    private sealed record Shown(uint State, OwnAirClip? Clip, double Began);
    private sealed class One
    {
        internal volatile Shown Shows = new(0, null, 0);
        internal double At = double.NegativeInfinity;
    }

    private readonly ConcurrentDictionary<EntityId, One> _all = new();
    private double Now => clock?.Invoke() ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    internal static bool IsDragon(in GraphNumbers numbers) => numbers.Get(s_look.Value) is not null;

    /// <summary>What her graph shows in this picture. The game's own threads, one creature at a time.</summary>
    internal void See(EntityId dragon, uint state)
    {
        var (one, now) = (_all.GetOrAdd(dragon, static _ => new One()), Now);
        var was = now - one.At > Forgets ? new(0, null, 0) : one.Shows;
        if (state != was.State)
        {
            var began = now;
            // Its fire goes out, or a rest ends: the same flight goes on in another clip, as far through as this one was (OwnLooks.Step).
            if (OwnAirClips.Shown(state) is not { } next) one.Shows = new(state, null, now);
            else
            {
                if (next.GoesOn && was.Clip is { } before) began -= (before.Loops ? (now - was.Began) % before.Seconds / before.Seconds : Math.Min(1, (now - was.Began) / before.Seconds)) * next.Clip.Seconds;
                one.Shows = new(state, next.Clip, began);
            }
        }
        Volatile.Write(ref one.At, now);
    }

    internal bool Is(EntityId dragon) => _all.TryGetValue(dragon, out var one) && Now - Volatile.Read(ref one.At) < Forgets;

    /// <summary>The clip she flies in, and the seconds since it began; null on the ground, and for one that isn't drawn.</summary>
    internal (OwnAirClip Clip, double At)? Of(EntityId dragon)
    {
        if (!_all.TryGetValue(dragon, out var one)) return null;
        var now = Now;
        return now - Volatile.Read(ref one.At) < Forgets && one.Shows is { Clip: { } clip } shows ? (clip, now - shows.Began) : null;
    }

    internal bool AnyFlies
    {
        get
        {
            foreach (var (_, one) in _all)
                if (one.Shows.Clip is not null && Now - Volatile.Read(ref one.At) < Forgets) return true;
            return false;
        }
    }

    /// <summary>The tick thread, now and then: those that are gone.</summary>
    internal void Drop()
    {
        foreach (var (id, one) in _all)
            if (Now - Volatile.Read(ref one.At) > Drops) _all.TryRemove(new(id, one));
    }
}
