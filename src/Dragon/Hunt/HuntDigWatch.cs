// SPDX-License-Identifier: MIT
using System.Globalization;

namespace WarHorse;

/// <summary>
/// How long the server's steps take while her great crater is dug. Our call only asks the game for a blast, and the game takes the cells in a step of its own: the milliseconds of the call say nothing of that. So from the
/// step in which the hole is asked for the next ones are timed, each from the hunt's turn in it to its end, for one line in the log.
/// </summary>
/// <param name="radius">The ball of the hole, in metres.</param>
internal sealed class HuntDigWatch(float radius)
{
    /// <summary>A quarter of a second: hole, bowl and paint are through by then.</summary>
    internal const int Steps = 15;

    private readonly List<string> _asked = [], _steps = [];
    private double _apart;

    /// <summary>What has been asked for in this step.</summary>
    internal void Asks(string what) => _asked.Add(what);

    /// <summary>A step is over.</summary>
    /// <param name="took">Its milliseconds.</param>
    /// <param name="apart">Milliseconds from the beginning of the step before it to its own.</param>
    /// <returns>The line for the log, with the last of them.</returns>
    internal string? Over(double took, double apart)
    {
        // Before the first of them nothing had been asked for.
        if (_steps.Count > 0) _apart = Math.Max(_apart, apart);
        _steps.Add(string.Create(CultureInfo.InvariantCulture, $"{took:0.0}") + (_asked.Count > 0 ? $" ({string.Join(", ", _asked)})" : ""));
        _asked.Clear();
        if (_steps.Count < Steps) return null;
        // Half a metre each way is a cell.
        var cells = 4 / 3.0 * Math.PI * Math.Pow(radius * 2, 3);
        return string.Create(CultureInfo.InvariantCulture, $"The hunt: the hole of her dive, a ball of {radius:0.0} m ({cells:0} cells): from there on the server's steps took {string.Join(", ", _steps)} ms, and one began at most {_apart:0.0} ms after the other");
    }
}
