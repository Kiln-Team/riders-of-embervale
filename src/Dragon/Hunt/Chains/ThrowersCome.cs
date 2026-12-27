// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What the log says about the harpoon throwers of one trap: once that they are ready, and once what they wait for if they aren't for too long. Without it a trap that never gets any looks like one from before there were any.</summary>
internal sealed class ThrowersCome
{
    /// <summary>Seconds with somebody near. As a rule they are ready after two or three.</summary>
    internal const double Patience = 30;

    private double _waits;
    private bool _stood, _late;

    /// <summary>In every step while the trap stands.</summary>
    /// <param name="near">Somebody is near enough for them to come. As long as nobody is, they aren't late.</param>
    /// <param name="lacks">What they wait for. Only asked when it is said.</param>
    /// <returns>The rest of a line that begins with the throwers and their place, or nothing.</returns>
    internal string? Step(double seconds, bool near, bool ready, Func<string> lacks)
    {
        if (ready)
        {
            _waits = 0;
            if (_stood) return null;
            _stood = true;
            return "both stand and are ready";
        }
        if (!near || _late || (_waits += seconds) < Patience) return null;
        _late = true;
        return $"aren't ready after {Patience:0} s with somebody near, and the fight goes on without them: {lacks()}";
    }
}
