// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// Default numbers for mount care, stables, auto-return and running away. Everything players can tune lives in
/// <see cref="CareSettings"/> and flows into <see cref="CareRules"/>; constants here are the shared defaults and fixed curve shapes.
/// </summary>
internal static class CareNumbers
{
    // ---- need lifetimes (while out with the owner)
    internal const double DefaultFoodHours = 3.0;
    internal const double DefaultWaterHours = 2.0;
    internal const double DefaultRestHours = 2.5;
    /// <summary>Galloping (or hard straining flight) drains Rest this many times as fast.</summary>
    internal const double GallopRestMultiplier = 2.0;

    // ---- stat curve
    /// <summary>From 100% down to this share stats do not fall.</summary>
    internal const double DegradeBelow = 0.50;
    /// <summary>All enabled needs strictly above this share grant the well-cared-for bonus.</summary>
    internal const double WellCaredAbove = 0.80;
    internal const int DefaultWellCaredBonusPercent = 5;
    internal const int DefaultMaxDropPercent = 30;
    internal const int DefaultRatePercent = 100;

    // ---- HUD warning thresholds
    internal const double WarnBelow = 0.50;
    internal const double PulseBelow = 0.20;

    // ---- recovery
    /// <summary>Minutes at a sheltered place to recover Rest from 0% to 100%.</summary>
    internal const double DefaultRestAtHomeMinutes = 10.0;
    /// <summary>Unsheltered place Rest recovery cap (never lowers a mount that is already above it).</summary>
    internal const double RestUnshelteredCap = 0.70;
    /// <summary>Staying anywhere out in the world: slowly recovers Rest up to this cap.</summary>
    internal const double RestStayCap = 0.50;
    /// <summary>Minutes for Stay-anywhere Rest recovery across a full bar (0% -> 50% takes half this).</summary>
    internal const double RestStayFullMinutes = 30.0;
    /// <summary>Seconds a staying mount stands before it starts resting, and before it lies down.</summary>
    internal const double StayRestAfterSeconds = 60.0;
    internal const double StayLieAfterSeconds = 300.0;

    /// <summary>Seconds at home with a water trough to recover Water from 0% to 100% passively.</summary>
    internal const double WaterTroughSeconds = 5.0 * 60.0;
    /// <summary>Water restored in one drink visit at a water trough.</summary>
    internal const double WaterDrinkBurst = 0.40;
    /// <summary>Seconds standing in water or swimming to fill Water from 0% to 100%.</summary>
    internal const double WaterInWaterSeconds = 15.0;
    /// <summary>Seconds waiting beside water to fill Water from 0% to 100%.</summary>
    internal const double WaterBesideWaterSeconds = 30.0;

    /// <summary>Food restored by a plain meal (worth 1.0). Sweet/preferred foods (worth 1.5) scale proportionally.</summary>
    internal const double PlainMealRestore = 0.25;
    /// <summary>At home, a mount eats from a feed trough once Food is below this share.</summary>
    internal const double TroughEatBelow = 0.85;

    /// <summary>Default minimum percent every need comes back with when sent home without a place (and when won back).</summary>
    internal const int DefaultNoPlaceFloorPercent = 40;

    // ---- troughs, places and bodies at home
    internal const double DefaultTroughReachMeters = 16.0;
    internal const double DefaultHomeWanderMeters = 15.0;
    internal const int DefaultHomeBodyCap = 12;
    internal const double HomeLoadRadius = 90.0;
    internal const double HomeUnloadRadius = 130.0;

    // ---- auto-return home
    internal const double DefaultLeaveHomeMeters = 150.0;
    internal const double LeaveHomeDelaySeconds = 60.0;

    // ---- running away (off by default)
    internal const double DefaultRunAwayMinutes = 15.0;
    internal const double RunAwayFinalWarningSeconds = 5.0 * 60.0;
    internal const double RunAwayMinDistance = 300.0;
    internal const double RunAwayMaxDistance = 600.0;
    internal const double RunAwayMapCircleRadius = 150.0;
    internal const int RunAwayMealsToWinBack = 3;
}
