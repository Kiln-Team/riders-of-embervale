// SPDX-License-Identifier: MIT
using System.Diagnostics;
using Kiln;

namespace WarHorse;

/// <summary>
/// One of several jobs in the same handler of Kiln's. Kiln takes a handler away until the game starts again once it has thrown five times in a row, and every job in it goes along: a stick that couldn't be read
/// for the keys of a taming took the fire of one's own dragon and the keys of the trap with it (a player's game, 26 December). So each job is caught by itself, is named once in the log, rests, and is tried
/// again. The others never hear of it. Used by one thread at a time.
/// </summary>
/// <param name="what">What isn't there while it rests, for the log: the beginning of a sentence.</param>
/// <param name="ends">What it has begun and nobody would look after while it rests.</param>
internal sealed class Alone(string what, Func<Logger?> log, Action? ends = null, Func<long>? clock = null)
{
    /// <summary>So long it rests after its first fault, its second in a row and so on, milliseconds. The last one stays.</summary>
    internal static readonly long[] Rests = [1_000, 10_000, 60_000];

    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private long _restsUntil = long.MinValue;
    private int _faults;
    private bool _said;
    private JobCost? _cost;
    private uint _runs;

    internal string What => what;

    /// <summary>Where it runs: its time is counted there (<see cref="JobTimes"/>).</summary>
    internal Side Side { get; init; }

    /// <summary>False for a job that is only the frame round others which are counted by themselves: else their time would be there twice.</summary>
    internal bool Counted { get; init; } = true;

    internal bool Goes => _restsUntil == long.MinValue || _clock() >= _restsUntil;

    /// <returns>It ran to its end.</returns>
    internal bool Does(Action job)
    {
        if (!Goes) return false;
        var counts = Counted && JobTimes.Counts(_runs++);
        var (began, had) = counts ? (Stopwatch.GetTimestamp(), GC.GetAllocatedBytesForCurrentThread()) : default;
        try { job(); }
        catch (Exception e) when (e is not OutOfMemoryException) { return Failed(e); }
        finally { if (counts) (_cost ??= JobTimes.Of(what, Side)).Add(Stopwatch.GetTimestamp() - began, GC.GetAllocatedBytesForCurrentThread() - had); }
        _faults = 0;
        return true;
    }

    /// <summary>The same with what this player holds down in this step.</summary>
    internal bool Does(ref GameInputSample sample, GameInputHandler job)
    {
        if (!Goes) return false;
        try { job(ref sample); }
        catch (Exception e) when (e is not OutOfMemoryException) { return Failed(e); }
        _faults = 0;
        return true;
    }

    private bool Failed(Exception e)
    {
        _restsUntil = _clock() + Rests[Math.Min(_faults++, Rests.Length - 1)];
        try { ends?.Invoke(); }
        catch (Exception again) when (again is not OutOfMemoryException) { }  // the first one is what has to be known
        if (_said) return false;
        _said = true;
        try { log()?.Error(e, $"{what}: that went wrong and is tried again in a while. Everything else goes on."); }
        catch (Exception again) when (again is not OutOfMemoryException) { }  // the mod is going
        return false;
    }
}
