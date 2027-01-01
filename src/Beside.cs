// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>
/// A thread of this mod's own beside the game's: what only thinks, and what only this screen shows, needs none of the time in which the world stands still for everybody. There are two, one for the
/// world of this server (<see cref="World"/>) and one for this player's own screen (<see cref="Screen"/>), so nothing on a screen ever waits for the thinking of a herd. Each does what it is given one after
/// the other, in order. What it is given is an <see cref="Errand"/>.
/// It is a task of Kiln's (docs/kiln/modding/tasks.md). Where Kiln has none, everything is done at once where it was asked for, as it was before.
/// </summary>
internal sealed class Beside(string name)
{
    internal const string Capability = "tasks.pool";

    /// <summary>For the world of this server: herds, homes, places. Nothing of the game's may be asked for or changed here but what Kiln allows on any thread (<c>[AnyThread]</c>, <c>WorldConcurrent</c>).</summary>
    internal static readonly Beside World = new("riders-world");
    /// <summary>For this player's own screen. A sound or an effect begun here is this screen's alone, as one of the game's main thread is.</summary>
    internal static readonly Beside Screen = new("riders-screen");

    private readonly ConcurrentQueue<Errand> _due = new();
    private readonly SemaphoreSlim _calls = new(0);
    /// <summary>The thread of the world before may still be at its last errand when the next one begins.</summary>
    private readonly SemaphoreSlim _turn = new(1);
    private readonly Lock _gate = new();
    private Func<Func<KilnTaskContext, Task>, KilnTask>? _starts;
    private KilnTask? _task;
    private Logger? _log;
    private bool _said;

    /// <summary>It has a thread of its own; else everything is done where it is asked for.</summary>
    internal bool Runs { get { lock (_gate) return _task is { State: KilnTaskState.Queued or KilnTaskState.Running }; } }

    internal void Begins(ModContext context)
    {
        lock (_gate)
        {
            (_log, _said) = (context.Log, false);
            _starts = work => context.Tasks.Run(name, work, new KilnTaskOptions(LongRunning: true));
        }
    }

    /// <summary>The world it worked for ends. What it is at ends by itself, and what nobody began is dropped. With the next errand it begins anew.</summary>
    internal void Rests()
    {
        lock (_gate)
        {
            _task?.Cancel();
            _task = null;
        }
        while (_due.TryDequeue(out var errand)) errand.Drops();
    }

    /// <summary>The mod goes: from here on everything is done where it is asked for.</summary>
    internal void Ends()
    {
        lock (_gate) _starts = null;
        Rests();
    }

    internal void Does(Errand errand)
    {
        if (!Ready())
        {
            errand.Runs();
            return;
        }
        _due.Enqueue(errand);
        _calls.Release();
    }

    /// <summary>It has a thread of its own, or gets one now: for what is only worth doing there, because in the game's own step it would take longer than the plain way.</summary>
    internal bool Ready()
    {
        lock (_gate)
        {
            if (_task is { State: KilnTaskState.Queued or KilnTaskState.Running }) return true;
            if (_starts is not { } starts) return false;
            try
            {
                if (!Capabilities.Is(Capability)) return Without(Capabilities.Why(Capability) ?? "Kiln doesn't say why");
                _task = starts(Loop);
                return true;
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return Without(e.Message); }
        }
    }

    private bool Without(string why)
    {
        _starts = null;
        if (!_said) _log?.Info($"Riders of Embervale thinks in the game's own steps here, and not beside them: {why}");
        _said = true;
        return false;
    }

    private async Task Loop(KilnTaskContext task)
    {
        await _turn.WaitAsync(task.Cancellation);
        try
        {
            while (true)
            {
                // What was dropped leaves a call without an errand.
                await _calls.WaitAsync(task.Cancellation);
                if (_due.TryDequeue(out var errand)) errand.Runs();
            }
        }
        finally { _turn.Release(); }
    }
}

/// <summary>
/// One piece of work that is done beside the game's threads (<see cref="Beside"/>), again and again. Whoever gives it goes on at once and looks in a later step whether it is <see cref="Done"/>: the game never
/// waits for it. In between, all it reads and writes is its own. So: on the step, when it is <see cref="Free"/>, put copies of what it needs where it finds them, and <see cref="Go"/>. In the next step, if
/// <see cref="Take"/> says so, use what it found, and give it the next piece.
/// </summary>
/// <param name="alone">Catches what goes wrong, counts its time, and lets it rest after a fault. This errand's alone.</param>
/// <param name="work">Runs on the thread beside, or at once where there is none.</param>
internal sealed class Errand(Beside beside, Alone alone, Action work)
{
    private const int Idle = 0, Away = 1, Unwanted = 2, Back = 3;
    private int _state;

    /// <summary>Nothing of it is under way and nothing waits to be taken: whoever gives it may fill in what it needs.</summary>
    internal bool Free => Volatile.Read(ref _state) == Idle && alone.Goes;
    /// <summary>It is under way.</summary>
    internal bool Out => Volatile.Read(ref _state) is Away or Unwanted;
    /// <summary>It is back with what it found.</summary>
    internal bool Done => Volatile.Read(ref _state) == Back;

    /// <summary>Gives it away. False, and nothing happens, while the last one is still away or its results are not taken.</summary>
    internal bool Go()
    {
        if (!alone.Goes || Interlocked.CompareExchange(ref _state, Away, Idle) != Idle) return false;
        beside.Does(this);
        return true;
    }

    /// <summary>True once for each piece that is done: what it found may be used now.</summary>
    internal bool Take() => Interlocked.CompareExchange(ref _state, Idle, Back) == Back;

    /// <summary>Nobody wants the result any more, for the world ends or what it was about is gone. What is under way may still read what it was given until it is <see cref="Free"/>.</summary>
    internal void Forget()
    {
        if (!Take()) Interlocked.CompareExchange(ref _state, Unwanted, Away);
    }

    internal void Runs()
    {
        // Taken back before it began.
        if (Volatile.Read(ref _state) == Unwanted)
        {
            Volatile.Write(ref _state, Idle);
            return;
        }
        var found = alone.Does(work);
        if (!found || Interlocked.CompareExchange(ref _state, Back, Away) != Away) Volatile.Write(ref _state, Idle);
    }

    /// <summary>Nobody will do it.</summary>
    internal void Drops() => Volatile.Write(ref _state, Idle);
}
