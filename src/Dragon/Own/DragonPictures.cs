// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The part on each player's own game: the numbers a ridden dragon's clips are mixed by come from the server some thirty times a second, and her graph shows each at once. Drawn at twice that rate or
/// more, a turn would go in little steps. So the screen goes after them itself, a little in every picture.
/// </summary>
internal sealed class DragonPictures(Func<double>? clock = null)
{
    /// <summary>Seconds it is behind what the server says; which therefore says it as much sooner (<see cref="OwnLean"/>).</summary>
    internal const double Late = 0.06;
    private const double Quick = 2 / Late, Most = 1 / 120.0;
    /// <summary>A number that goes further at once means something else from now on: nothing between shows.</summary>
    private const double Jumps = 1.2;
    /// <summary>Seconds after which one that wasn't drawn begins anew, and is forgotten.</summary>
    private const double Forgets = 0.3, Drops = 5;
    /// <summary>With somebody on her that number is 3 or more, on the ground and in the air (<see cref="DragonStep.Turned"/>).</summary>
    private const float Sat = 2.9f;

    private struct Number
    {
        internal double At, Fast, Told;
        internal float Wrote;
        internal bool Known;
    }

    private sealed class Body
    {
        internal readonly Number[] Numbers = new Number[DragonKinds.Numbers.Count];
        internal double At = double.NegativeInfinity;
    }

    private static readonly Lazy<uint[]> s_ids = new(static () => [.. DragonKinds.Numbers.Select(n => ActorAnimations.GraphInputId($"{HorseKinds.ModId}:{n}"))]);
    private readonly ConcurrentDictionary<EntityId, Body> _bodies = new();
    private double Now => clock?.Invoke() ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>Whether that is a dragon somebody sits on.</summary>
    internal static bool Carries(in GraphNumbers numbers) => Carries(numbers, s_ids.Value);
    internal static bool Carries(in GraphNumbers numbers, uint[] ids) => numbers.Get(ids[^1]) is >= Sat;

    /// <summary>Just before her graph takes them, in every picture. The game's own threads, one creature at a time.</summary>
    internal void Goes(EntityId dragon, ref GraphNumbers numbers) => Goes(dragon, ref numbers, s_ids.Value);
    internal void Goes(EntityId dragon, ref GraphNumbers numbers, uint[] ids)
    {
        var body = _bodies.GetOrAdd(dragon, static _ => new Body());
        var (now, passed) = (Now, 0.0);
        (passed, body.At) = (now - body.At, now);
        var anew = passed is < 0 or > Forgets;
        for (var i = 0; i < ids.Length; i++)
        {
            if (numbers.Get(ids[i]) is not { } said || !float.IsFinite(said)) continue;
            ref var number = ref body.Numbers[i];
            // What stands there is still our own as long as the server has said nothing new.
            if (!number.Known || said != number.Wrote) number.Told = said;
            if (!number.Known || anew || Math.Abs(number.Told - number.At) > Jumps) (number.At, number.Fast, number.Known) = (number.Told, 0, true);
            else Follow(ref number, passed);
            number.Wrote = (float)number.At;
            numbers.Set(ids[i], number.Wrote);
        }
    }

    /// <summary>The tick thread, now and then: those that are gone.</summary>
    internal void Drop()
    {
        if (_bodies.IsEmpty) return;
        foreach (var (id, body) in _bodies)
            if (Now - Volatile.Read(ref body.At) > Drops) _bodies.TryRemove(new(id, body));
    }

    private static void Follow(ref Number number, double seconds)
    {
        var parts = Math.Max(1, (int)Math.Ceiling(seconds / Most - 1e-6));
        var dt = seconds / parts;
        for (var i = 0; i < parts; i++)
        {
            number.Fast = (number.Fast + dt * Quick * Quick * (number.Told - number.At)) / (1 + 2 * dt * Quick + dt * dt * Quick * Quick);
            number.At += dt * number.Fast;
        }
        if (Math.Abs(number.Told - number.At) < 1e-5 && Math.Abs(number.Fast) < 1e-4) (number.At, number.Fast) = (number.Told, 0);
    }
}
