// SPDX-License-Identifier: MIT
using System.Diagnostics;

namespace WarHorse;

/// <summary>
/// For what both the game's own threads touch, as they draw a picture, and the round of this screen that runs beside them (<see cref="ScreenRound"/>). The round holds such a thing for some millionths of a
/// second; but the system may take its processor away just then, and a picture would wait for it. So the game's threads try for a moment and then leave this one picture out: the next one goes on from where
/// the last one was. The round itself may wait, nobody waits for it.
/// </summary>
internal static class Briefly
{
    /// <summary>Millionths of a second.</summary>
    internal const double Waits = 50;
    private static readonly long s_waits = (long)(Waits * Stopwatch.Frequency / 1e6);

    /// <summary>True: it is ours until <see cref="Lock.Exit"/>.</summary>
    internal static bool Enter(Lock gate)
    {
        if (gate.TryEnter()) return true;
        var until = Stopwatch.GetTimestamp() + s_waits;
        do
        {
            Thread.SpinWait(20);
            if (gate.TryEnter()) return true;
        }
        while (Stopwatch.GetTimestamp() < until);
        return false;
    }
}
