// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What Kiln must have running before anybody can be seated on an animal. "attachments.player" says only that a rider would be protected,
/// and it says so where nobody can be seated: when Kiln can't follow which body is which at a start, wild horses come and eat, and every "Get on" is refused until the next start.</summary>
internal static class SeatParts
{
    private static readonly string[] Needed = ["attachments.root", "creature_control", "creature_control.ground", "players.input.move"];

    /// <summary>Why nobody can be seated until the game or the server is started again; null: they can be, or Kiln is still getting ready.</summary>
    internal static string? Missing(Func<string, Capability> row)
    {
        foreach (var name in Needed)
            // One that waits for the world comes by itself, and one that Kiln doesn't know says nothing about this start.
            if (row(name) is { State: CapabilityState.Unavailable, Reason: not (CapabilityReason.Session or CapabilityReason.Unknown) } off)
                return $"{name} did not start: {off.ReasonText}";
        return null;
    }

    /// <summary>What somebody reads who wants to get on, or to feed one for it, where nobody can be seated; null: go on.</summary>
    internal static StableReply? Refuses(ISaddleHost host, EntityId player, EntityId body)
    {
        if (host.MissingForSeats() is not { } why) return null;
        host.Info(SaddlePolicy.NoSeat(player, body, why));
        return StableReply.No("ride/start-again");
    }
}
