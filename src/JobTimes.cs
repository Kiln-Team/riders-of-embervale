// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace WarHorse;

/// <summary>Whose time a job takes.</summary>
internal enum Side
{
    /// <summary>The game's main thread on a player's own screen: a picture may come late.</summary>
    Screen,
    /// <summary>The world's step: everybody on the server waits.</summary>
    World,
    /// <summary>A thread beside the game's (<see cref="WarHorse.Beside"/>): nobody waits.</summary>
    Beside,
}

/// <summary>What one job of this mod has cost since it was last asked. Written by the thread the job runs on, read by the world's.</summary>
/// <param name="what">The job, as <see cref="Alone.What"/>.</param>
internal sealed class JobCost(string what, Side side)
{
    private long _runs, _ticks, _longest, _bytes;

    internal string What => what;
    internal Side Side => side;

    internal void Add(long ticks, long bytes)
    {
        Interlocked.Increment(ref _runs);
        Interlocked.Add(ref _ticks, ticks);
        Interlocked.Add(ref _bytes, bytes);
        if (ticks > Volatile.Read(ref _longest)) Volatile.Write(ref _longest, ticks);
    }

    /// <summary>What it cost since the last time this was asked.</summary>
    internal JobSum Take() => new(what, side, Interlocked.Exchange(ref _runs, 0), Ms(Interlocked.Exchange(ref _ticks, 0)), Ms(Interlocked.Exchange(ref _longest, 0)), Interlocked.Exchange(ref _bytes, 0) / 1024.0);

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
}

/// <param name="Ms">All its runs together.</param>
/// <param name="Longest">The longest of them, milliseconds.</param>
/// <param name="Kb">What it left to the garbage collector, whose pauses stop the world too.</param>
internal readonly record struct JobSum(string What, Side Side, long Runs, double Ms, double Longest, double Kb);

/// <summary>Where this mod's time goes. Kiln's log only times the mod as a whole, and a player's report then says that something is slow, but not what.</summary>
internal static class JobTimes
{
    /// <summary>A step this long is worth a line by itself, milliseconds; and so much on average.</summary>
    internal const double LongStep = 8, Much = 0.05;

    /// <summary>At most one line for each side in so many seconds.</summary>
    internal const double Every = 300;

    /// <summary>One run in so many is timed. There are some thirty jobs in a step, most of them with nothing to do, and looking at the clock twice took longer than they did.</summary>
    internal const uint OneIn = 16;

    /// <summary>Seconds for which every run is timed after a step that was long: what made it long mostly comes again.</summary>
    internal const double LooksCloser = 60;

    private static volatile bool s_closely;
    /// <summary>Every run is timed.</summary>
    internal static bool Closely { get => s_closely; set => s_closely = value; }

    /// <param name="run">How often the job ran before.</param>
    internal static bool Counts(uint run) => run % OneIn == 0 || s_closely;

    private static readonly ConcurrentDictionary<(string, Side), JobCost> s_all = new();

    internal static JobCost Of(string what, Side side) => s_all.GetOrAdd((what, side), static key => new(key.Item1, key.Item2));

    /// <summary>Every job that ran since this was last asked, the dearest first.</summary>
    internal static List<JobSum> Take() => [.. s_all.Values.Select(j => j.Take()).Where(j => j.Runs > 0).OrderByDescending(j => j.Ms)];

    /// <summary>The line for the log, or null when there is nothing to say.</summary>
    /// <param name="jobs">Those of one side, the dearest first.</param>
    /// <param name="longest">The longest step of the whole mod there, when it is known.</param>
    internal static string? Line(IReadOnlyList<JobSum> jobs, double minutes, double? longest = null)
    {
        if (jobs.Count == 0) return null;
        var steps = jobs.Max(j => j.Runs);
        var (each, kb) = (jobs.Sum(j => j.Ms) / steps, jobs.Sum(j => j.Kb) / steps);
        var top = jobs.MaxBy(j => j.Longest);
        if (each < Much && Math.Max(longest ?? 0, top.Longest) < LongStep) return null;  // beside the game too: it is somebody's processor
        var most = string.Join(", ", jobs.Take(5).Select(j => string.Create(CultureInfo.InvariantCulture, $"{j.What} {j.Ms / steps:0.000}")));
        return string.Create(CultureInfo.InvariantCulture,
            $"Time this mod took {(jobs[0].Side switch { Side.World => "in the world's step", Side.Screen => "on this screen", _ => "beside the game" })} within {minutes:0} min: {each:0.000} ms and {kb:0.0} KB a {(jobs[0].Side == Side.Beside ? "round" : "step")}. Most of it: {most}. The longest {(longest is null ? "job" : $"step {longest:0.0} ms, the longest job")} {top.Longest:0.0} ms: {top.What}.");
    }
}
