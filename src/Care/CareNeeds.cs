// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>The three care needs of a mount or tamed dragon.</summary>
internal enum CareNeedKind { Food, Water, Rest }

/// <summary>Where the mount is for the purpose of ticking its needs.</summary>
internal enum CareActivity
{
    /// <summary>Owner is away from the game: nothing changes.</summary>
    Away,
    /// <summary>Out with the owner (ridden or following).</summary>
    Out,
    /// <summary>Out with the owner and ordered to Stay.</summary>
    Staying,
    /// <summary>At its own assigned place (bed, stall or roost): never drains, only recovers.</summary>
    AtPlace,
    /// <summary>Sent home without an assigned place: never drains, keeps at least the configured floor.</summary>
    HomeNoPlace,
}

/// <summary>Runaway milestones crossed during a care step (only when <see cref="CareRules.CanRunAway"/> is on).</summary>
internal enum CareRunawayAlert
{
    None,
    /// <summary>A need just reached 0% while out.</summary>
    AtZero,
    /// <summary>5 minutes left before the mount runs away.</summary>
    FiveMinutesLeft,
    /// <summary>Time at 0% reached the threshold: the mount will run away once calm and unmounted.</summary>
    ReadyToRunAway,
}

/// <summary>Read-only snapshot of the three needs (0 to 1 each).</summary>
internal readonly record struct CareSnapshot(double Food, double Water, double Rest)
{
    internal static readonly CareSnapshot Full = new(1, 1, 1);

    internal double Of(CareNeedKind kind) => kind switch
    {
        CareNeedKind.Food => Food,
        CareNeedKind.Water => Water,
        _ => Rest,
    };
}

/// <summary>Time continuously empty for each need. Null means not empty, zero means just warned.</summary>
internal readonly record struct CareTimers(double? Food, double? Water, double? Rest)
{
    internal double Longest => Math.Max(Food ?? 0, Math.Max(Water ?? 0, Rest ?? 0));

    internal CareTimers Sound() => new(Valid(Food), Valid(Water), Valid(Rest));
    private static double? Valid(double? seconds) => seconds is >= 0 and < double.PositiveInfinity ? seconds : null;
}

/// <summary>Server care rules reduced to plain numbers so <see cref="CareNeeds"/> has zero dependency on Kiln or config files.</summary>
internal readonly record struct CareRules(
    bool Enabled,
    bool NeedFood,
    bool NeedWater,
    bool NeedRest,
    double RateFactor,
    double MaxDrop,
    double WellCaredBonus,
    double FoodLastsSeconds,
    double WaterLastsSeconds,
    double RestLastsSeconds,
    double RestAtHomeSeconds,
    double NoPlaceFloor,
    bool CanRunAway,
    double RunAwaySeconds,
    double WarnBelow = CareNumbers.WarnBelow,
    double PulseBelow = CareNumbers.PulseBelow,
    double WellCaredAbove = CareNumbers.WellCaredAbove,
    double GallopRestMultiplier = CareNumbers.GallopRestMultiplier,
    double RestStayCap = CareNumbers.RestStayCap,
    double RestUnshelteredCap = CareNumbers.RestUnshelteredCap,
    double FinalWarningSeconds = CareNumbers.RunAwayFinalWarningSeconds)
{
    internal static readonly CareRules Default = new(
        Enabled: true,
        NeedFood: true,
        NeedWater: true,
        NeedRest: true,
        RateFactor: CareNumbers.DefaultRatePercent / 100.0,
        MaxDrop: CareNumbers.DefaultMaxDropPercent / 100.0,
        WellCaredBonus: CareNumbers.DefaultWellCaredBonusPercent / 100.0,
        FoodLastsSeconds: CareNumbers.DefaultFoodHours * 3600.0,
        WaterLastsSeconds: CareNumbers.DefaultWaterHours * 3600.0,
        RestLastsSeconds: CareNumbers.DefaultRestHours * 3600.0,
        RestAtHomeSeconds: CareNumbers.DefaultRestAtHomeMinutes * 60.0,
        NoPlaceFloor: CareNumbers.DefaultNoPlaceFloorPercent / 100.0,
        CanRunAway: false,
        RunAwaySeconds: CareNumbers.DefaultRunAwayMinutes * 60.0);

    internal static readonly CareRules Off = Default with { Enabled = false };

    internal bool AnyNeedActive => Enabled && (NeedFood || NeedWater || NeedRest);

    internal bool IsActive(CareNeedKind kind) => Enabled && kind switch
    {
        CareNeedKind.Food => NeedFood,
        CareNeedKind.Water => NeedWater,
        _ => NeedRest,
    };

    internal static CareRules From(HorseRules rules) => From(rules.CareSection);

    private static CareRules From(CareSettings rules) => new(
        Enabled: rules.MountsNeedCare,
        NeedFood: rules.MountsNeedFood,
        NeedWater: rules.MountsNeedWater,
        NeedRest: rules.MountsNeedRest,
        RateFactor: Math.Clamp(rules.HowFastTheyNeedIt, 25, 400) / 100.0,
        MaxDrop: Math.Clamp(rules.HowFarStatsCanFall, 0, 60) / 100.0,
        WellCaredBonus: Math.Clamp(rules.WellCaredForBonus, 0, 20) / 100.0,
        FoodLastsSeconds: Math.Clamp(rules.FoodLastsHours, 0.5, 24) * 3600.0,
        WaterLastsSeconds: Math.Clamp(rules.WaterLastsHours, 0.5, 24) * 3600.0,
        RestLastsSeconds: Math.Clamp(rules.RestLastsHours, 0.5, 24) * 3600.0,
        RestAtHomeSeconds: Math.Clamp(rules.RestAtHomeMinutes, 1, 60) * 60.0,
        NoPlaceFloor: Math.Clamp(rules.HomeWithoutPlaceFloor, 0, 100) / 100.0,
        CanRunAway: rules.MountsCanRunAway,
        RunAwaySeconds: Math.Clamp(rules.HowLongUntilItRunsAway, 5, 120) * 60.0,
        WarnBelow: Math.Clamp(rules.StatsFallBelow, 25, 75) / 100.0,
        PulseBelow: Math.Clamp(rules.UrgentBelow, 5, 25) / 100.0,
        WellCaredAbove: Math.Clamp(rules.WellCaredAbove, 75, 95) / 100.0,
        GallopRestMultiplier: Math.Clamp(rules.GallopRestMultiplier, 1, 5),
        RestStayCap: Math.Clamp(rules.StayRestLimit, 0, 100) / 100.0,
        RestUnshelteredCap: Math.Clamp(rules.UnshelteredRestLimit, 0, 100) / 100.0,
        FinalWarningSeconds: Math.Clamp(rules.FinalWarningMinutes, 1, 5) * 60.0);
}

/// <summary>What a mount is doing during one care step.</summary>
/// <param name="Activity">Where the mount is relative to its owner and stable.</param>
/// <param name="Straining">Galloping or boosting in flight: drains Rest twice as fast.</param>
/// <param name="InWater">Standing in water or swimming: refills Water quickly.</param>
/// <param name="BesideWater">Waiting beside water: drinks and refills Water.</param>
/// <param name="Sheltered">At home under a roof (or in a Stall / Dragon Roost): Rest refills to 100%, else capped at 70%.</param>
/// <param name="HasWaterTrough">At home within reach of a Water Trough: Water refills.</param>
/// <param name="StayingRested">Staying anywhere out in the world for at least a minute: Rest stops draining and slowly rises to 50%.</param>
internal readonly record struct CareStep(
    CareActivity Activity,
    bool Straining = false,
    bool InWater = false,
    bool BesideWater = false,
    bool Sheltered = false,
    bool HasWaterTrough = false,
    bool StayingRested = false);

/// <summary>
/// Stat multipliers derived from a mount's care needs. Applied where stats are read, never written into <see cref="HorseGifts"/>.
/// With care off (or all three needs between 50% and 80%), every factor is 1.
/// </summary>
internal readonly record struct CareFactors(
    double Health,
    double Strength,
    double Stamina,
    double Recovery,
    double Speed,
    double Jump,
    double Turning,
    double Flight,
    bool WellCaredFor)
{
    internal static readonly CareFactors Neutral = new(1, 1, 1, 1, 1, 1, 1, 1, false);

    internal bool IsNeutral =>
        !WellCaredFor && Health == 1 && Strength == 1 && Stamina == 1 && Recovery == 1 && Speed == 1 && Jump == 1 && Turning == 1 && Flight == 1;
}

/// <summary>Result of one <see cref="CareNeeds.Step"/> call.</summary>
internal readonly record struct CareStepResult(CareRunawayAlert Alert, CareNeedKind? CriticalNeed);

/// <summary>
/// Pure care state machine for one mount or dragon (no game or Kiln dependencies): time and events in, three need values
/// and stat factors out.
/// </summary>
internal sealed class CareNeeds
{
    internal double Food { get; private set; }
    internal double Water { get; private set; }
    internal double Rest { get; private set; }
    internal CareTimers Timers { get; private set; }
    internal double ZeroSeconds => Timers.Longest;

    internal CareNeeds(double food = 1, double water = 1, double rest = 1, double zeroSeconds = 0, CareTimers timers = default)
    {
        Food = Sound(food);
        Water = Sound(water);
        Rest = Sound(rest);
        Timers = timers.Sound();
        // Older records have only the total. Attribute it once, to the first empty need.
        if (Timers == default && double.IsFinite(zeroSeconds) && zeroSeconds > 0)
            Timers = Food == 0 ? new(zeroSeconds, null, null) : Water == 0 ? new(null, zeroSeconds, null)
                : Rest == 0 ? new(null, null, zeroSeconds) : default;
    }

    internal CareSnapshot Snapshot => new(Food, Water, Rest);

    internal double Of(CareNeedKind kind) => kind switch
    {
        CareNeedKind.Food => Food,
        CareNeedKind.Water => Water,
        _ => Rest,
    };

    /// <summary>Sanitizes a saved or external need share into [0, 1]; non-finite defaults to 1 (100%).</summary>
    internal static double Sound(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 1;

    /// <summary>
    /// Advances the three needs by <paramref name="seconds"/> under <paramref name="step"/> and <paramref name="rules"/>.
    /// Does nothing when care is off, when the owner is away, or for non-positive/non-finite steps.
    /// </summary>
    internal CareStepResult Step(double seconds, in CareStep step, in CareRules rules)
    {
        if (!rules.Enabled || !double.IsFinite(seconds) || seconds <= 0 || step.Activity == CareActivity.Away)
            return new(CareRunawayAlert.None, null);

        var rate = Math.Max(0, rules.RateFactor);
        var before = Snapshot;
        var restRate = rate * (step.Activity == CareActivity.Out && step.Straining ? rules.GallopRestMultiplier : 1);

        switch (step.Activity)
        {
            case CareActivity.Out:
                if (rules.NeedFood) Food = Drain(Food, seconds, rules.FoodLastsSeconds, rate);
                if (rules.NeedWater)
                {
                    if (step.InWater) Water = Fill(Water, seconds, CareNumbers.WaterInWaterSeconds, 1);
                    else if (step.BesideWater) Water = Fill(Water, seconds, CareNumbers.WaterBesideWaterSeconds, 1);
                    else Water = Drain(Water, seconds, rules.WaterLastsSeconds, rate);
                }
                if (rules.NeedRest)
                    Rest = Drain(Rest, seconds, rules.RestLastsSeconds, restRate);
                break;

            case CareActivity.Staying:
                if (rules.NeedFood) Food = Drain(Food, seconds, rules.FoodLastsSeconds, rate);
                if (rules.NeedWater)
                {
                    if (step.InWater) Water = Fill(Water, seconds, CareNumbers.WaterInWaterSeconds, 1);
                    else if (step.BesideWater) Water = Fill(Water, seconds, CareNumbers.WaterBesideWaterSeconds, 1);
                    else Water = Drain(Water, seconds, rules.WaterLastsSeconds, rate);
                }
                if (rules.NeedRest)
                {
                    if (step.StayingRested)
                    {
                        if (Rest < rules.RestStayCap)
                            Rest = Fill(Rest, seconds, CareNumbers.RestStayFullMinutes * 60.0, rules.RestStayCap);
                    }
                    else
                    {
                        Rest = Drain(Rest, seconds, rules.RestLastsSeconds, rate);
                    }
                }
                break;

            case CareActivity.AtPlace:
                // At its own place a mount never gets worse; Food rises via Feed() from troughs or by hand.
                if (rules.NeedWater && step.HasWaterTrough)
                    Water = Fill(Water, seconds, CareNumbers.WaterTroughSeconds, 1);
                if (rules.NeedRest)
                {
                    var cap = step.Sheltered ? 1.0 : Math.Max(Rest, rules.RestUnshelteredCap);
                    Rest = Fill(Rest, seconds, rules.RestAtHomeSeconds, cap);
                }
                Timers = default;
                return new(CareRunawayAlert.None, null);

            case CareActivity.HomeNoPlace:
                ApplyHomeNoPlace(rules);
                return new(CareRunawayAlert.None, null);
        }

        if (!rules.CanRunAway)
        {
            Timers = default;
            return new(CareRunawayAlert.None, null);
        }

        var previous = Timers;
        Timers = new(
            rules.NeedFood && Food == 0 ? Elapsed(previous.Food, before.Food, rules.FoodLastsSeconds, rate) : null,
            rules.NeedWater && Water == 0 ? Elapsed(previous.Water, before.Water, rules.WaterLastsSeconds, rate) : null,
            rules.NeedRest && Rest == 0 ? Elapsed(previous.Rest, before.Rest, rules.RestLastsSeconds, restRate) : null);
        if (Timers == default) return new(CareRunawayAlert.None, null);

        var longest = Timers.Longest;
        var (empty, since) = Timers.Food == longest ? (CareNeedKind.Food, previous.Food)
            : Timers.Water == longest ? (CareNeedKind.Water, previous.Water) : (CareNeedKind.Rest, previous.Rest);
        var limit = Math.Max(60.0, rules.RunAwaySeconds);
        var warningAt = limit - rules.FinalWarningSeconds;
        if (longest >= limit)
            return new(CareRunawayAlert.ReadyToRunAway, empty);
        if ((since ?? 0) < warningAt && longest >= warningAt)
            return new(CareRunawayAlert.FiveMinutesLeft, empty);
        return new(since is null ? CareRunawayAlert.AtZero : CareRunawayAlert.None, empty);

        // If the bar emptied during this step, the time it took to drain doesn't count.
        double Elapsed(double? elapsed, double had, double lasts, double speed) =>
            had == 0 ? (elapsed ?? 0) + seconds : Math.Max(0, seconds - had * lasts / speed);
    }

    /// <summary>Feeds the mount one meal (by hand or from a feed trough). Sweet/preferred foods have <paramref name="worth"/> &gt; 1 and fill more.</summary>
    internal double Feed(double worth = 1.0)
    {
        var scale = double.IsFinite(worth) && worth > 0 ? worth : 1.0;
        Food = Math.Clamp(Food + CareNumbers.PlainMealRestore * scale, 0, 1);
        Timers = Timers with { Food = null };
        return Food;
    }

    /// <summary>Gives the mount a drink (e.g. from a water trough).</summary>
    internal double Drink(double amount = CareNumbers.WaterDrinkBurst)
    {
        var add = double.IsFinite(amount) && amount > 0 ? amount : CareNumbers.WaterDrinkBurst;
        Water = Math.Clamp(Water + add, 0, 1);
        Timers = Timers with { Water = null };
        return Water;
    }

    /// <summary>Sent home without a place: comes back with every need at the configured floor (default 40%) or what it had, whichever is more.</summary>
    internal void ApplyHomeNoPlace(in CareRules rules)
    {
        if (!rules.Enabled) return;
        var floor = Math.Clamp(rules.NoPlaceFloor, 0, 1);
        if (rules.NeedFood) Food = Math.Max(Food, floor);
        if (rules.NeedWater) Water = Math.Max(Water, floor);
        if (rules.NeedRest) Rest = Math.Max(Rest, floor);
        Timers = default;
    }

    /// <summary>When won back, every active need starts at the return level (default 40%).</summary>
    internal void WonBack(in CareRules rules)
    {
        var level = Math.Clamp(rules.NoPlaceFloor, 0, 1);
        if (rules.IsActive(CareNeedKind.Food)) Food = level;
        if (rules.IsActive(CareNeedKind.Water)) Water = level;
        if (rules.IsActive(CareNeedKind.Rest)) Rest = level;
        Timers = default;
    }

    /// <summary>Whether the mount wants to eat from a feed trough at home.</summary>
    internal bool WantsTroughFood(in CareRules rules) => rules.Enabled && rules.NeedFood && Food < CareNumbers.TroughEatBelow;

    /// <summary>Whether the mount wants to drink from a water trough at home.</summary>
    internal bool WantsTroughWater(in CareRules rules) => rules.Enabled && rules.NeedWater && Water < CareNumbers.TroughEatBelow;

    /// <summary>Whether the riding HUD should show a warning icon for <paramref name="kind"/>.</summary>
    internal bool ShowsWarning(CareNeedKind kind, in CareRules rules) => rules.IsActive(kind) && Of(kind) < rules.WarnBelow;

    /// <summary>Whether the riding HUD warning icon for <paramref name="kind"/> should pulse.</summary>
    internal bool PulsesWarning(CareNeedKind kind, in CareRules rules) => rules.IsActive(kind) && Of(kind) < rules.PulseBelow;

    /// <summary>Which enabled need is currently at 0%, if any (Food, then Water, then Rest).</summary>
    internal CareNeedKind? FirstEmptyNeed(in CareRules rules)
    {
        if (!rules.Enabled) return null;
        if (rules.NeedFood && Food <= 0) return CareNeedKind.Food;
        if (rules.NeedWater && Water <= 0) return CareNeedKind.Water;
        if (rules.NeedRest && Rest <= 0) return CareNeedKind.Rest;
        return null;
    }

    /// <summary>
    /// Computes stat factors from the three needs under <paramref name="rules"/>:
    /// 100%..50% is neutral (1.0); below 50% drops linearly to <c>1 - MaxDrop</c> at 0%.
    /// All active needs strictly above 80% grant <c>1 + WellCaredBonus</c> on every stat.
    /// When care (or all three needs) is off, returns <see cref="CareFactors.Neutral"/>.
    /// </summary>
    internal CareFactors Factors(in CareRules rules) => Factors(Snapshot, rules);

    internal static CareFactors Factors(in CareSnapshot needs, in CareRules rules)
    {
        if (!rules.AnyNeedActive) return CareFactors.Neutral;

        var maxDrop = Math.Clamp(rules.MaxDrop, 0, 1);
        var food = rules.NeedFood ? StatScale(needs.Food, maxDrop, rules.WarnBelow) : 1.0;
        var water = rules.NeedWater ? StatScale(needs.Water, maxDrop, rules.WarnBelow) : 1.0;
        var rest = rules.NeedRest ? StatScale(needs.Rest, maxDrop, rules.WarnBelow) : 1.0;

        var wellCared = (!rules.NeedFood || needs.Food > rules.WellCaredAbove)
            && (!rules.NeedWater || needs.Water > rules.WellCaredAbove)
            && (!rules.NeedRest || needs.Rest > rules.WellCaredAbove);
        var bonus = wellCared && rules.WellCaredBonus > 0 ? 1.0 + rules.WellCaredBonus : 1.0;

        return new CareFactors(
            Health: food * bonus,
            Strength: food * bonus,
            Stamina: water * bonus,
            Recovery: water * bonus,
            Speed: rest * bonus,
            Jump: rest * bonus,
            Turning: bonus,
            Flight: rest * bonus,
            WellCaredFor: wellCared && bonus > 1.0);
    }

    /// <summary>Linear degradation below 50%: 1.0 at &gt;= 50%, down to <c>1 - maxDrop</c> at 0%.</summary>
    internal static double StatScale(double level, double maxDrop, double threshold = CareNumbers.DegradeBelow)
    {
        var clamped = Sound(level);
        if (clamped >= threshold || maxDrop <= 0) return 1.0;
        var shortfall = (threshold - clamped) / threshold;
        return Math.Max(0.1, 1.0 - maxDrop * shortfall);
    }

    internal static string KeyOf(CareNeedKind kind) => kind switch
    {
        CareNeedKind.Food => "food",
        CareNeedKind.Water => "water",
        _ => "rest",
    };

    private static double Drain(double current, double seconds, double lastsSeconds, double rate)
    {
        if (lastsSeconds <= 0 || rate <= 0) return current;
        return Math.Clamp(current - seconds / lastsSeconds * rate, 0, 1);
    }

    private static double Fill(double current, double seconds, double fullSeconds, double cap)
    {
        if (fullSeconds <= 0 || current >= cap) return current;
        return Math.Min(cap, current + seconds / fullSeconds);
    }
}
