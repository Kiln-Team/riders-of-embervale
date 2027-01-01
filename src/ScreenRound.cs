// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>
/// What only this player's own screen shows, plays and tidies up: neither the world's step nor the game's main thread has to wait for it. With each step of this screen one round is given to the thread
/// beside the game (<see cref="Beside.Screen"/>), and there the jobs run one after the other, each caught by itself. A round that isn't back yet is not waited for: that step gives none, and the next one
/// lets the time of both pass. Never on a dedicated server, for it has no screen.
/// What the jobs own is theirs alone, as long as they run. Whoever else has to touch it, because a world ends or the mod goes, does so through <see cref="Leaves"/>.
/// </summary>
internal sealed class ScreenRound
{
    /// <summary>Milliseconds the game's own thread waits at most for the one job that is under way when a world ends. All of them together take less than one.</summary>
    internal const int Waits = 100;

    private readonly (Alone Alone, Action Does)[] _jobs;
    private readonly Errand _errand;
    private readonly Beside _beside;
    private readonly Func<Logger?> _log;
    /// <summary>Whoever holds it owns what belongs to the jobs.</summary>
    private readonly Lock _gate = new();
    private readonly ConcurrentQueue<Action> _ends = new();
    private volatile bool _stops;
    private double _passed;

    /// <param name="jobs">In the order in which they run.</param>
    internal ScreenRound(Beside beside, Func<Logger?> log, params (Alone Alone, Action Does)[] jobs)
    {
        (_beside, _log, _jobs) = (beside, log, jobs);
        _errand = new(beside, new("What this screen shows", log) { Side = Side.Beside, Counted = false }, Goes);
    }

    /// <summary>One of the jobs of a round.</summary>
    /// <param name="what">As <see cref="Alone.What"/>.</param>
    /// <param name="ends">As that of <see cref="Alone"/>.</param>
    internal static (Alone, Action) Job(string what, Func<Logger?> log, Action does, Action? ends = null) => (new(what, log, ends) { Side = Side.Beside }, does);

    /// <summary>Seconds of this screen since the round before. For the jobs, while they run.</summary>
    internal double Seconds { get; private set; }

    /// <summary>The game's main thread, at each step of this screen.</summary>
    internal void Step(double seconds)
    {
        _passed += seconds;
        _errand.Take();
        if (!_errand.Free)
        {
            // Kiln has ended its thread while the round was waiting there: what nobody will do any more must not hold up the next one.
            if (!_beside.Runs) _beside.Rests();
            return;
        }
        (Seconds, _passed, _stops) = (_passed, 0, false);
        _errand.Go();
    }

    private void Goes()
    {
        lock (_gate)
        {
            foreach (var (alone, does) in _jobs)
            {
                if (_stops) break;
                alone.Does(does);
            }
            Ends();
        }
    }

    /// <summary>
    /// The world ends, or the mod goes: the round that is under way stops after the job it is at, no other begins before the next <see cref="Step"/>, and <paramref name="ends"/> is done with what the jobs
    /// own. At once, on the thread that says so. Should that one job hang, nobody waits for it: then the round itself does it as its last act.
    /// </summary>
    internal void Leaves(Action ends)
    {
        _ends.Enqueue(ends);
        _stops = true;
        _errand.Forget();
        _beside.Rests();
        if (!_gate.TryEnter(Waits)) return;
        try { Ends(); }
        finally { _gate.Exit(); }
    }

    private void Ends()
    {
        while (_ends.TryDequeue(out var end))
        {
            try { end(); }
            catch (Exception e) when (e is not OutOfMemoryException) { _log()?.Error(e, "Something this screen showed may be there until the player leaves the world."); }
        }
    }
}
