// SPDX-License-Identifier: MIT
using System.Reflection;
using Kiln;

namespace WarHorse;

/// <summary>
/// Kiln's soft turn of the view (<see cref="CameraProfile.Turn"/>), asked for in this one place. The one of 33.46 and 1.0.3 waits while the mouse moves and takes no more than 85 degrees. A later one can go on meanwhile and takes more, for a player who
/// looks up against it. The mod is built for both: what only the later one has is found by its name, and used only where the player's own game says it has it too.
/// </summary>
internal static class ViewHelp
{
    internal const float Few = 85, Many = 165;
    private static readonly PropertyInfo? s_looking = LookingIn(typeof(CameraTurn));
    /// <summary>How much of the turn goes on while the mouse moves, 0 to 1; null: this Kiln has no such number.</summary>
    internal static PropertyInfo? LookingIn(Type turn) => turn.GetProperty("WhileLooking") is { CanWrite: true } p && p.PropertyType == typeof(float) ? p : null;
    /// <summary>camera.local_turn_while_looking among what a player's game tells the server of its camera.</summary>
    private static readonly CameraCapability s_later = Enum.TryParse<CameraCapability>("LocalTurnWhileLooking", out var bit) ? bit : 0;

    /// <summary>What the game of the player can do that has these.</summary>
    internal static ViewTurns Of(CameraCapability has) => !has.HasFlag(CameraCapability.LocalTurn) ? default
        : s_looking is not null && s_later != 0 && has.HasFlag(s_later) ? new(Many, true) : new(Few, false);

    /// <summary>The view looks so many degrees further down than the player does, and gets there at so many degrees a second. 0: back to where the player has it, the same soft way.</summary>
    internal static CameraProfile Down(CameraProfile view, float degrees, float rate, double rests, ViewTurns can)
    {
        if (!can.Any) return view;
        var turn = new CameraTurn
        {
            PitchDegrees = Math.Clamp(-degrees, -can.Most, can.Most), DegreesPerSecond = Math.Clamp(rate, 5, 90), RestsFor = TimeSpan.FromMilliseconds(Math.Round(1000 * Math.Clamp(rests, 0, 5))),
        };
        if (can.WhileLooking) s_looking?.SetValue(turn, 1f);
        return view with { Turn = turn };
    }
}
