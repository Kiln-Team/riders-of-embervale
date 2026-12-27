// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What somebody she has thrown looks like: through the air on their back, face down or over a shoulder, down on the ground, and up again; and knocked over where they stand.</summary>
/// <remarks>The movements are art/dragon/tumble.py's. Which one plays when, and from when on it can be broken off, stands in the sequences (art/dragon/throws.py, content/dragon-throws.json): they name these states by their guids.</remarks>
internal static class HuntFalls
{
    // The roll is one of the few states of the game in which no foot is set on the ground.
    private const string Like = "SM_Main/DodgeRoll_FullBody";
    /// <summary>In the air, on the ground after a near throw and after a far one: one for each of the eight ways. And knocked over by a blow from ahead, onto the seat, or from behind, onto a knee and the hands.</summary>
    internal const string Flies = "0f", LandsNear = "0n", LandsFar = "0l", DownBack = "0db", DownFront = "0df";
    /// <summary>Longest in the air on their back, from the push on: over an edge there may be no ground for a long time, and then they fall as the game lets everybody fall, can swim, and can open their glider.</summary>
    internal const double Airborne = 1.2;
    /// <summary>The push begins, and from then on the ground ends the flight, in seconds from the blow (throws.py: PUSHES, WAITS). Before that they may still stand on it.</summary>
    internal const double Pushed = 0.1, Lifted = 0.45;
    /// <summary>Whoever has come down on a rock or a brim and slips off it lies in the air again. So long, some 2.7 m deep, and they fall as the game lets everybody fall.</summary>
    internal const double Slips = 0.45;

    /// <summary>A server that stands still for a moment moves nobody meanwhile: no step of it counts for more than this (lab falls-7).</summary>
    internal const double Step = 0.05;

    /// <summary>What goes on the player's graph, by the names the sequences know, each with its clip and how long it takes to come in.</summary>
    internal static IEnumerable<PlayerAnimState> States =>
    [
        .. Ways.Select(w => State(Flies + w, $"fly_{w * 45}", 0.08f)), .. Ways.Select(w => State(LandsNear + w, $"near_{w * 45}", 0.05f)), .. Ways.Select(w => State(LandsFar + w, $"land_{w * 45}", 0.05f)),
        State(DownBack, "down_back", 0.08f), State(DownFront, "down_front", 0.08f),
    ];

    private static IEnumerable<int> Ways => Enumerable.Range(0, HuntThrows.Ways);
    private static PlayerAnimState State(string name, string clip, float fades) => new(name, SaddleAim.ClipOf("thrown_" + clip), Like) { Loop = false, BlendIn = fades };

    internal static void Define(Logger log)
    {
        try
        {
            var refused = States.Select(s => (s.Name, Made: PlayerAnimStates.Define(s))).Where(d => d.Made.Status is not (PlayerAnimStateStatus.Pending or PlayerAnimStateStatus.Live)).ToArray();
            if (refused.Length > 0) log.Warn($"{refused.Length} of the falls could not be staged, {refused[0].Name} for one: {refused[0].Made.Reason}");
        }
        catch (KilnUnavailableException) { }                                              // RiderStates says it, once the mod is loaded
    }

    /// <summary>How it goes on with somebody in the air.</summary>
    /// <param name="since">Seconds since the blow.</param>
    /// <param name="stood">When they were last on the ground after it, by the same clock; null as long as they have not come down.</param>
    internal static HuntFlight Goes(double since, bool grounded, bool wet, double? stood = null) =>
        since < Lifted ? HuntFlight.Flies : wet ? HuntFlight.Breaks : grounded ? HuntFlight.Lands
            : stood is { } last ? since < last + Slips ? HuntFlight.Lands : HuntFlight.Breaks
            : since < Pushed + Airborne ? HuntFlight.Flies : HuntFlight.Breaks;
}

/// <summary>Still on the way; on the ground, where the sequence goes on by itself; it has to be ended for them, in water or without any ground under them; or no throw of hers runs any more.</summary>
internal enum HuntFlight { Flies, Lands, Breaks, Over }

/// <summary>Somebody she has thrown, step by step, until no throw of hers runs any more.</summary>
/// <remarks>The game doesn't say whether it plays what it is given: while a throw lands it passes over a second one, and over what shall end it (labs 9d and 13b). Both are seen only by what runs in the steps after that.</remarks>
internal sealed class HuntAirborne
{
    /// <summary>So many steps after it was asked for, at the latest, a throw has begun, or it never will. Mostly it is the next one.</summary>
    private const int Begins = 10;
    private double _since;
    private double? _stood;
    private long? _began;
    private int _asked = Begins;

    /// <summary>Since when it should be over, in seconds from the blow, and why. Null: they are where the throw belongs.</summary>
    internal (double Since, bool Wet, bool Stood)? Breaks { get; private set; }
    /// <summary>Seconds since the blow that threw them last.</summary>
    internal double Since => _since;

    /// <summary>In this step they have come down on the ground, for the first time since the blow.</summary>
    internal bool ComesDown { get; private set; }

    /// <summary>A blow throws them once more. Until that has begun, the first one goes on.</summary>
    internal void Again() => _asked = Begins;

    /// <param name="seconds">How long the step took.</param>
    /// <param name="began">When the throw that runs now began, by the game's clock; null: none runs.</param>
    internal HuntFlight Step(double seconds, long? began, bool grounded, bool wet)
    {
        var goes = Math.Min(seconds, HuntFalls.Step);
        ComesDown = false;
        _since += goes;
        if (_asked > 0)
        {
            _asked--;
            if (began is null) return HuntFlight.Flies;
            if (began != _began) (_since, _stood, _asked, Breaks) = (goes, null, 0, null);
        }
        _began = began;
        if (began is null) return HuntFlight.Over;
        var now = HuntFalls.Goes(_since, grounded, wet, _stood);
        ComesDown = now == HuntFlight.Lands && _stood is null;
        if (now == HuntFlight.Lands && grounded) _stood = _since;
        Breaks = now == HuntFlight.Breaks ? Breaks ?? (_since, wet, _stood is not null) : null;
        return now;
    }
}
