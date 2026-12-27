// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>
/// How much of a flight's speed a player wants to feel: in the view, which follows it (<see cref="AirCamera"/>), and in what rushes past on their own screen.
/// Calm is for whoever gets sick of it.
/// </summary>
public enum FlightFeel { Full, Calm, Off }

/// <summary>On the server, which asks for the rider's view: what each player's own game has said they want.</summary>
internal static class FlightFeels
{
    private static readonly ConcurrentDictionary<EntityId, FlightFeel> Told = [];

    internal static FlightFeel Of(EntityId player) => Told.GetValueOrDefault(player, FlightFeel.Full);

    /// <summary>Anything else than one of the three changes nothing.</summary>
    internal static void Hear(EntityId player, string said)
    {
        if (Enum.TryParse<FlightFeel>(said, out var feel) && Enum.IsDefined(feel)) Told[player] = feel;
    }

    internal static void Forget(EntityId player) => Told.TryRemove(player, out _);
    internal static void Clear() => Told.Clear();
}

/// <summary>
/// On a player's own game: it tells the server at the start of each ride, for that may be another server or another body of theirs, and again when they have
/// changed it. While they ride the server says at least every other second how their horse is: that is when it looks.
/// </summary>
internal sealed class FeelTeller(Func<FlightFeel> mine, Func<FlightFeel, bool> tell)
{
    private bool _rides;
    private FlightFeel? _told;

    internal void Hears(HorseHudMode mode)
    {
        if (!_rides) _told = null;
        _rides = mode == HorseHudMode.Riding;
        if (!_rides) return;
        var now = mine();
        if (now != _told) _told = tell(now) ? now : null;
    }
}
