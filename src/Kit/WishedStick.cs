// SPDX-License-Identifier: MIT
// How far a player pushes the stick, or the keys for it, for whoever has to know it at every step of their game. The game keeps it in this player's own world, and Kiln reads that world only inside one of its
// tasks or on the server's tick: the handler that is called with a player's keys is neither, and is taken away when it tries. So the handler only wishes for it here, and a task reads it as long as it does.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>This player's stick, as the game has it.</summary>
internal interface IMoveStick
{
    /// <summary>Null: it can't be read right now. Only inside a task of Kiln's: anywhere else Kiln throws.</summary>
    Vector2? Read();
}

/// <param name="opens">The stick, for one task. Null: this game has none that we know.</param>
/// <param name="runs">Begins a task of Kiln's.</param>
/// <param name="world">The world this player is in: with it the reading ends.</param>
internal sealed class WishedStick(Func<IMoveStick?> opens, Func<Func<CancellationToken, Task>, KilnTask> runs, Func<uint> world, Func<long>? clock = null)
{
    /// <summary>Milliseconds: it is read so often, ends so long after the last wish, and what is older than the third isn't told any more, so that no key stays lit.</summary>
    internal const int Every = 8, EndsAfter = 300, Stale = 100;
    /// <summary>After a task that failed, the next one begins no sooner.</summary>
    internal const int RestsFor = 5_000;

    private sealed record Seen(Vector2 Stick, long At);

    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private volatile Seen? _seen;
    private long _wished, _restsUntil = long.MinValue;
    private KilnTask? _reads;
    private volatile bool _known, _none;

    /// <summary>It has been read at least once.</summary>
    internal bool Known => _known;

    /// <summary>The wish for it, and what is known of it: null right after the first one, and where it can't be read. Asks nothing of the game. One thread.</summary>
    internal Vector2? Now()
    {
        var now = _clock();
        Volatile.Write(ref _wished, now);
        Begins(now);
        return _seen is { } seen && now - seen.At <= Stale ? seen.Stick : null;
    }

    private void Begins(long now)
    {
        if (_none || _reads is { State: KilnTaskState.Queued or KilnTaskState.Running } || now < _restsUntil) return;
        if (_reads is { State: KilnTaskState.Faulted })
        {
            (_reads, _restsUntil) = (null, now + RestsFor);
            return;
        }
        _reads = runs(Reads);
    }

    /// <summary>The mod goes, or this player's keys aren't asked for any more.</summary>
    internal void Ends()
    {
        _reads?.Cancel();
        (_reads, _seen) = (null, null);
    }

    /// <summary>Inside the task, until nobody has wished for it for a while or the world is another.</summary>
    private async Task Reads(CancellationToken ends)
    {
        if (opens() is not { } stick)
        {
            _none = true;
            return;
        }
        var here = world();
        try
        {
            while (_clock() - Volatile.Read(ref _wished) < EndsAfter && world() == here)
            {
                // One that can't be read this time leaves the last one: that grows old by itself.
                if (stick.Read() is { } now) (_seen, _known) = (new(now, _clock()), true);
                await Task.Delay(Every, ends);
            }
        }
        finally { _seen = null; }
    }
}
