// SPDX-License-Identifier: MIT
using System.Diagnostics;

namespace WarHorse;

/// <summary>Work that has to be done in the game's own step but may take its time: some of it in each, until it is through. What is begun while another piece of work is under way comes after it.</summary>
/// <param name="ms">So many milliseconds of a step, and what was begun then is finished.</param>
internal sealed class Pieces(double ms)
{
    private readonly Queue<IEnumerator<bool>> _due = [];

    internal bool Busy => _due.Count > 0;

    /// <param name="work">Each true it gives is one piece. A false is none: it waits for something, and goes on in the next step.</param>
    internal void Begins(IEnumerable<bool> work) => _due.Enqueue(work.GetEnumerator());

    internal void Drops() => _due.Clear();

    internal void Step()
    {
        if (_due.Count == 0) return;
        var began = Stopwatch.GetTimestamp();
        while (_due.TryPeek(out var work))
        {
            var goes = false;
            // What fails is over: it must not stand in the way of all that comes after it.
            try { goes = work.MoveNext(); }
            finally { if (!goes && _due.Count > 0) _due.Dequeue(); }
            if (goes && !work.Current) return;
            if (Stopwatch.GetElapsedTime(began).TotalMilliseconds >= ms) return;
        }
    }
}
