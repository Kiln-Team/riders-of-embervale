// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary><see cref="AirLead"/> in Kiln's words. A Kiln that doesn't know them yet stumbles over this method when it is called, and over nothing else.</summary>
internal static class LiveAirLead
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Set(RideSessionId ride, in AirLead lead) => _ = RideSeats.SetFlightLead(ride, Of(lead));

    internal static FlightLead Of(in AirLead lead) => lead.IsOff || lead.Limits is not { } most ? FlightLead.Off : new FlightLead
    {
        Bank = (float)lead.Bank,
        Nose = (float)lead.Nose,
        // A turn that is drawn early turns the game's own camera, and with that the flight.
        Turn = 0,
        MostBank = (float)lead.MostBank,
        MostClimb = (float)most.MostClimb,
        MostDive = (float)most.MostDive,
        ViewForFullBank = (float)most.ViewForAll,
        Answer = TimeSpan.FromSeconds(most.Answers),
        Pivot = most.Pivot,
    };
}
