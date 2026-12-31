// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>A follower that trots: the speed it was given and the gait it shows. Disposing gives both back in the same step.</summary>
internal interface ITrot : IDisposable
{
    /// <summary>Metres per second it goes from now on. False when it can't be told.</summary>
    bool Goes(double speed);
}

/// <summary>
/// A mount trots behind an owner who jogs. Kiln.Pets only lets it walk or run, and a jog lies between the two: it would run up, walk, fall back and run
/// again as long as the owner jogs. While Kiln.Pets lets it run, its run is held at the owner's own pace here, and shows its trot.
/// Only for an animal with a trot and a canter of its own: one without has no gait to go in between.
/// The speed and the gait are never left on it: whatever else takes the animal calls <see cref="Yield"/> first, and every look asks again.
/// </summary>
/// <param name="busy">Something else has it: a fight, a call, a wait outside, a helping hand over a ledge, or it lies there.</param>
internal sealed class HorseTrot(IFollowHost host, Func<HorseBody, bool> busy)
{
    internal const double LooksEvery = 0.1;
    /// <summary>The owner's pace is what they did in so many seconds, and unknown before half of them.</summary>
    internal const double PaceOver = 0.5;
    /// <summary>It goes up to so much faster or slower than its owner to keep its distance, and is told a new speed when it is off by as much.
    /// By as much it may trot beyond the speed at which it begins to canter under a rider.</summary>
    internal const double Gives = 0.5;
    /// <summary>It begins to trot so near the place where it would begin to run. Three times as far behind it needs its run to catch up.</summary>
    internal const double Near = 0.5;
    /// <summary>Seconds before it trots again: an order takes some steps to arrive, and an owner at the border of two gaits makes it no flicker.</summary>
    internal const double Rests = 0.5;

    private sealed class Track(HorseBody body)
    {
        internal HorseBody Body { get; } = body;
        internal Queue<(double At, WorldPosition Place)> Owner { get; } = [];
        internal ITrot? Held;
        internal double Speed, Clock, NextLook, RestsUntil;
        /// <summary>What Kiln.Pets lets it do now: past <see cref="Kinds.Runs"/> it runs, until it is half way in.</summary>
        internal bool Runs;
    }

    private readonly Dictionary<EntityId, Track> _horses = [];

    internal void Add(HorseBody body)
    {
        Remove(body);
        if (body.Mount.Gaits is var gaits && gaits.Has(HorseGait.Trot) && gaits.Has(HorseGait.Canter)) _horses.Add(body.Horse, new(body));
    }

    internal void Remove(HorseBody body)
    {
        if (_horses.Remove(body.Horse, out var track)) Stop(track);
    }

    /// <summary>Something else wants it now: it has its own speeds and gaits back before this returns.</summary>
    internal void Yield(EntityId horse)
    {
        if (!_horses.TryGetValue(horse, out var track)) return;
        Stop(track);
        (track.Runs, track.RestsUntil) = (false, track.Clock + Rests);
    }

    internal void Reset()
    {
        foreach (var track in _horses.Values) Stop(track);
        _horses.Clear();
    }

    internal void Tick(double seconds)
    {
        if (seconds <= 0) return;
        foreach (var track in _horses.Values)
            if ((track.Clock += seconds) >= track.NextLook) Look(track);
    }

    private void Look(Track track)
    {
        var (body, mount) = (track.Body, track.Body.Mount);
        track.NextLook = track.Clock + LooksEvery;
        var owner = host.PlayerOf(body.Owner);
        if (owner.IsNone || !host.RiderOf(body.Horse).IsNone || busy(body) || host.Swims(body.Horse) || host.OrderOf(body) != PetOrder.Follow ||
            host.TransformOf(body.Horse) is not { } at || host.TransformOf(owner) is not { } there)
        {
            Stop(track);
            track.Runs = false;
            track.Owner.Clear();
            return;
        }

        var (away, pace) = (at.Position.DistanceTo(there.Position), PaceOf(track, there.Position));
        var (runs, walks) = (mount.Kinds.Runs, (mount.Kinds.Follows + mount.Kinds.Runs) / 2);
        track.Runs = away > (track.Runs ? walks : runs);
        // Near that place every step counts: a tenth of a second at a run, and everybody sees it start.
        if (track.Held is not null || Math.Abs(away - runs) < 2 * Near) track.NextLook = 0;

        var (least, most) = (mount.Gaits.Until(HorseGait.Trot), mount.Gaits.From(HorseGait.Canter) + Gives);
        if (!track.Runs || pace is not { } goes || goes >= most || away > runs + (track.Held is null ? 1 : 3) * Near)
        {
            Stop(track);
            return;
        }
        // Held as long as Kiln.Pets lets it run, also for an owner who stands by now: let go of in between, it would run the last metre.
        if (track.Held is null && (goes < mount.Gaits.From(HorseGait.Trot) || away < runs - Near || track.Clock < track.RestsUntil)) return;

        var speed = Math.Clamp(goes + Math.Clamp((away - (walks + runs) / 2) / 2, -Gives, Gives), least, most);
        if (track.Held is not null && Math.Abs(speed - track.Speed) < Gives) return;
        track.Held ??= host.Trot(body);
        track.Speed = speed;
        if (track.Held?.Goes(speed) == true) return;
        Stop(track);
        track.RestsUntil = track.Clock + Rests;
    }

    /// <summary>Metres per second over the ground; null while nobody has looked for long enough.</summary>
    private static double? PaceOf(Track track, WorldPosition now)
    {
        var steps = track.Owner;
        steps.Enqueue((track.Clock, now));
        while (track.Clock - steps.Peek().At > PaceOver + 1e-6) steps.Dequeue();
        var (since, from) = steps.Peek();
        return track.Clock - since < PaceOver / 2 ? null : double.Hypot(now.X - from.X, now.Z - from.Z) / (track.Clock - since);
    }

    private static void Stop(Track track)
    {
        if (track.Held is not { } held) return;
        (track.Held, track.RestsUntil) = (null, track.Clock + Rests);
        held.Dispose();
    }
}
