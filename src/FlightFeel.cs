// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>
/// How much of a flight's speed a player wants to feel: in the view, which follows it (<see cref="AirCamera"/>), and in what rushes past on their own screen.
/// Calm is for whoever gets sick of it.
/// </summary>
public enum FlightFeel { Full, Calm, Off }

/// <summary>How much of a ride on land is felt in the view. Soft keeps only a little of the change with speed.</summary>
public enum RideFeel { Full, Soft, Off }

/// <summary>On the server, which asks for the rider's view: what each player's own game has said they want.</summary>
internal static class FlightFeels
{
    private static readonly ConcurrentDictionary<EntityId, FlightFeel> Told = [];
    private static readonly ConcurrentDictionary<EntityId, RideFeel> Ground = [];

    internal static FlightFeel Of(EntityId player) => Told.GetValueOrDefault(player, FlightFeel.Full);
    internal static RideFeel RideOf(EntityId player) => Ground.GetValueOrDefault(player, RideFeel.Full);

    // Older servers know only the plain flight names and ignore the new ones.
    internal static string Word(RideFeel feel) => "Ride." + feel;

    /// <summary>Each choice says nothing about the other.</summary>
    internal static void Hear(EntityId player, string said)
    {
        if (said.StartsWith("Ride.", StringComparison.Ordinal))
        {
            if (Enum.TryParse<RideFeel>(said.AsSpan(5), out var ride) && Enum.IsDefined(ride) && Word(ride) == said) Ground[player] = ride;
        }
        else if (Enum.TryParse<FlightFeel>(said, out var feel) && Enum.IsDefined(feel)) Told[player] = feel;
    }

    internal static void Forget(EntityId player)
    {
        Told.TryRemove(player, out _);
        Ground.TryRemove(player, out _);
    }

    internal static void Clear()
    {
        Told.Clear();
        Ground.Clear();
    }
}

/// <summary>
/// On a player's own game: it tells the server at the start of each ride, for that may be another server or another body of theirs, and again when they have
/// changed it. While they ride the server says at least every second or two how their mount is: that is when it looks.
/// </summary>
internal sealed class FeelTeller<T>(Func<T> mine, Func<T, bool> tell) where T : struct, Enum
{
    [Flags]
    private enum Rides : byte { None = 0, Horse = 1, Wild = 2, WildDragon = 4, OwnDragon = 8 }

    private readonly object _gate = new();
    private Rides _rides;
    private T? _told;
    private int _epoch;

    internal void Hears(HorseHudMode mode) => Hears(Rides.Horse, mode == HorseHudMode.Riding);
    internal void Hears(WildHudMessage message) => Hears(Rides.Wild, message.Bucks);
    internal void Hears(DragonRideView view) => Hears(Rides.WildDragon, view.Shows, begins: view.Phase == DragonRidePhase.Boards);
    internal void Hears(OwnDragonView view) => Hears(Rides.OwnDragon, view.Shows, begins: view.Phase == OwnDragonShows.Asks);

    /// <summary>Another server, or none: nothing it was told before is true there.</summary>
    internal void Forget()
    {
        lock (_gate)
        {
            _rides = Rides.None;
            _told = null;
            _epoch++;
        }
    }

    private void Hears(Rides kind, bool rides, bool begins = false)
    {
        int epoch;
        T? told;
        lock (_gate)
        {
            var was = (_rides & kind) != 0;
            _rides = rides ? _rides | kind : _rides & ~kind;
            if (begins) _told = null;
            else if (!rides)
            {
                if (_rides == Rides.None)
                {
                    _told = null;
                    _epoch++;
                }
                return;
            }
            else if (!was) _told = null;
            (epoch, told) = (_epoch, _told);
        }
        var now = mine();
        if (told is { } wasTold && EqualityComparer<T>.Default.Equals(now, wasTold)) return;
        if (!tell(now)) return;
        lock (_gate)
        {
            if (_epoch == epoch && _rides != Rides.None) _told = now;
        }
    }
}
