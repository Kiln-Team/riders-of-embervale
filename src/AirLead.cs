// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>How far one animal may be drawn ahead (parts.flies.looks.lead in its file, and what follows from its nose).</summary>
/// <param name="Bank">The most it banks ahead, in degrees.</param>
/// <param name="Nose">The same for its nose.</param>
/// <param name="ViewForAll">So many degrees beside its way the rider has to look for all of the bank.</param>
/// <param name="Answers">How long the flight takes to lean once it has the input, in seconds. Shorter, it is drawn too far and comes back.</param>
/// <param name="MostClimb">How steep its nose gets, up.</param>
/// <param name="MostDive">And down.</param>
/// <param name="Pivot">What it turns about when it leans (<see cref="AirLooks.Pivot"/>).</param>
internal sealed record AirLeadLimits(double Bank, double Nose, double ViewForAll, double Answers, double MostClimb, double MostDive, Vector3 Pivot);

/// <summary>
/// How far a flying animal may lean ahead of the server on its own rider's screen. What a rider steers comes back as a lean about a tenth of a second plus their ping later;
/// Kiln reckons from their keys and their view what the next answers of the server will change, and draws that at once. It is only a picture: where it flies, what it
/// hits and what everybody else sees stays as it is.
/// </summary>
/// <remarks>Reckoned with Kiln's own sums over whole flights of the pegasus: at a ping of 150 ms the drawn lean is wrong by 8.7 to 10 degrees on average in one turn after the other, and with these
/// numbers by 3.4 to 5; its nose by 5 to 7.6, and by 1.3 to 4.4. At 50 ms it is about half of that.</remarks>
/// <param name="Bank">The most it banks ahead, in degrees.</param>
/// <param name="Nose">The same for its nose.</param>
/// <param name="MostBank">What a held left or right ends in, in this look: it is never drawn past that.</param>
/// <param name="Limits">What is the animal's own; null for none at all.</param>
internal readonly record struct AirLead(double Bank, double Nose, double MostBank, AirLeadLimits? Limits = null)
{
    internal static AirLead Off => default;
    internal bool IsOff => Bank <= 0 && Nose <= 0;

    /// <summary>
    /// The lead for a look. None for what it does by itself: a roll, a take-off, a landing, a crash, a way out of the water or into it. Where it stands or brakes its nose is up
    /// whatever its rider looks at, so there only the bank is led.
    /// </summary>
    internal static AirLead Of(AirLooks looks, AirLook look) => look switch
    {
        AirLook.Glide or AirLook.Soar or AirLook.Flap or AirLook.FlapHard or AirLook.Harder or AirLook.Easier or AirLook.Stoop or AirLook.Tuck or AirLook.Unfurl
            or AirLook.SurgeUp or AirLook.SurgeAgain or AirLook.HitAir or AirLook.HitAirAgain => new(looks.LeadLimits.Bank, looks.LeadLimits.Nose, looks.Of(look).Bank, looks.LeadLimits),
        AirLook.Hover or AirLook.HoverOff or AirLook.Brake or AirLook.ReinIn => new(looks.LeadLimits.Bank, 0, looks.Of(look).Bank, looks.LeadLimits),
        _ => Off,
    };
}
