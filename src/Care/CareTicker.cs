// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What an out mount ordered to Stay (or drinking beside natural water) is doing as time passes.</summary>
internal enum StayRestPhase : byte
{
    None,
    /// <summary>Staying for >= 1 minute: catching its breath / resting up to 50%.</summary>
    Resting,
    /// <summary>Staying for >= 5 minutes (day): lying down.</summary>
    Lying,
    /// <summary>Staying at night (>= 1 minute): sleeping.</summary>
    Sleeping,
    /// <summary>Drinking beside natural water at foot height (<c>drink_low*</c>, only when armor allows).</summary>
    DrinkingLow,
}

/// <summary>Snapshot of one owned mount (horse or dragon) for a single care tick or hand-feeding check.</summary>
internal sealed record TrackedMount(
    Guid Id,
    CharacterKey Owner,
    bool IsDragon,
    Mount? Mount,
    string Coat,
    string? Name,
    CareRecord Care,
    Guid? HomePlace,
    EntityId LiveBody,
    bool IsDowned,
    bool IsRidden,
    bool IsGalloping,
    bool IsStaying,
    bool IsInCombat,
    WorldPosition? BodyPosition,
    bool BodyInWater,
    bool BodyBesideWater,
    string? Armor = null,
    bool DrinkingLow = false,
    double? WaterYaw = null)
{
    internal bool IsOut => !LiveBody.IsNone;
    internal object DisplayName => TextKey.MountName(Name, IsDragon, Mount);
}

/// <summary>What <see cref="CareTicker"/> needs from the running game. Tests implement this without a server.</summary>
internal interface ICareHost
{
    bool Ready { get; }
    HorseRules Rules { get; }
    bool IsNight { get; }
    IEnumerable<EntityId> InGamePlayers { get; }
    CharacterKey CharacterOf(EntityId player);
    IReadOnlyList<TrackedMount> MountsOf(EntityId player);
    PlaceBook Places { get; }
    /// <summary>True when a home body is currently spawned for <paramref name="placeId"/> (so HomeLife handles its trough walks).</summary>
    bool HasHomeBody(Guid placeId);
    /// <summary>True when the Feed Trough entity is loaded and free for a container transaction.</summary>
    bool CanTakeFeed(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods);
    /// <summary>Takes 1 matching food item safely from a Feed Trough container, returning its food worth (or null if none).</summary>
    Task<double?> TakeFeedFromTrough(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods);
    /// <summary>Takes 1 matching food item from a player's bag, returning its food worth (or null if none carried).</summary>
    Task<double?> TakeFeedFromPlayer(EntityId player, IReadOnlyList<(uint Item, double Worth)> foods);
    /// <summary>Shows or clears the Stay resting/lying/sleeping pose on an out mount.</summary>
    void SetStayRestPose(EntityId body, Mount? mount, bool isDragon, StayRestPhase phase, double? waterYaw = null);
    /// <summary>Plays the hand-feeding animation/pose when available.</summary>
    void PlayFedEffect(EntityId player, EntityId body, Mount? mount, bool isDragon);
    void Tell(EntityId player, StableReply reply);
    void NotifyChanged(EntityId player);
    /// <summary>Invoked when a mount's runaway timer fires while unmounted and calm (wired in Step 5b).</summary>
    void OnRunawayDue(EntityId player, TrackedMount mount, CareNeedKind cause);
    /// <summary>Invoked when a runaway warning milestone (20%, 0%, 5 min left) is crossed (wired in Step 5b).</summary>
    void OnRunawayAlert(EntityId player, TrackedMount mount, CareRunawayAlert alert, CareNeedKind need) { }
}

/// <summary>
/// Server-side driver for mount care: ticks Food/Water/Rest (0..1) for every online owner's out mounts and stabled mounts,
/// handles water drinking in/beside water, Stay resting/lying/sleeping, off-screen trough feeding/drinking,
/// once-per-session low-need tips, and feeding by hand anywhere.
/// </summary>
internal sealed class CareTicker(ICareHost host)
{
    /// <summary>Seconds between care updates.</summary>
    internal const double TickEvery = 1.0;
    /// <summary>Minimum seconds between off-screen trough consumption attempts per mount.</summary>
    internal const double OffscreenTroughCooldown = 15.0;
    /// <summary>Maximum distance from a mount to feed it by hand.</summary>
    internal const double HandFeedReach = 4.5;

    private readonly Dictionary<EntityId, (CharacterKey Owner, Guid Mount, double Seconds)> _staySeconds = [];
    private readonly Dictionary<EntityId, (StayRestPhase Phase, bool IsDragon)> _stayPhase = [];
    private readonly Dictionary<(CharacterKey Owner, Guid MountId, bool IsDragon), double> _troughRetryAt = [];
    private readonly HashSet<(EntityId Player, CareNeedKind Kind)> _tipsSent = [];
    private readonly HashSet<(Guid MountId, CareNeedKind Kind)> _warned20 = [];
    private readonly HashSet<EntityId> _feedingPlayers = [];
    private double _clock, _accum;
    private int _epoch;

    /// <summary>Optional pause check so a mount heading home by itself never drains on the way (Step 5b).</summary>
    internal Func<EntityId, bool>? PausesDrain { get; set; }

    internal static IReadOnlyList<(uint Item, double Worth)> FoodListOf(Mount? mount, bool isDragon) =>
        isDragon ? DragonFoods.All : (mount?.Wild ?? Mounts.Default.Wild)?.Food ?? [];

    /// <summary>True when an out mount is currently lying down or sleeping during Stay.</summary>
    internal bool IsStayResting(EntityId body) =>
        !body.IsNone && _stayPhase.TryGetValue(body, out var entry) && entry.Phase is StayRestPhase.Lying or StayRestPhase.Sleeping;

    private void ClearStay()
    {
        foreach (var (body, entry) in _stayPhase)
            if (entry.Phase != StayRestPhase.None) host.SetStayRestPose(body, null, entry.IsDragon, StayRestPhase.None);
        _staySeconds.Clear();
        _stayPhase.Clear();
    }

    internal void Reset()
    {
        ClearStay();
        _troughRetryAt.Clear();
        _epoch++;
        _tipsSent.Clear();
        _warned20.Clear();
        _feedingPlayers.Clear();
        (_clock, _accum) = (0, 0);
    }

    internal void ForgetPlayer(EntityId player)
    {
        _tipsSent.RemoveWhere(k => k.Player == player);
        _feedingPlayers.Remove(player);
    }

    internal void Tick(double seconds)
    {
        if (!host.Ready || !double.IsFinite(seconds) || seconds <= 0) return;
        _clock += seconds;
        _accum += seconds;
        if (_accum < TickEvery) return;
        var dt = _accum;
        _accum = 0;

        var horseRules = host.Rules;
        var rules = horseRules.Care;
        if (!rules.Enabled && !horseRules.MountsLiveAtTheirPlace)
        {
            ClearStay();
            return;
        }
        HashSet<EntityId> liveBodies = [];

        foreach (var player in host.InGamePlayers.ToArray())
        {
            var owner = host.CharacterOf(player);
            if (owner.IsNone || owner.IsAccountOnly) continue;
            var mounts = host.MountsOf(player);
            var changed = false;

            foreach (var m in mounts)
            {
                if (m.Care.HasRunAway) continue;
                if (m.IsOut) liveBodies.Add(m.LiveBody);

                // Stay pose (and natural ground-level water drinking pose) works whenever a mount is out.
                var stayPhase = UpdateStay(m, dt, rules, horseRules.CareSection);

                if (!rules.Enabled) continue;

                if (m.IsOut && !m.IsDowned)
                {
                    if (PausesDrain?.Invoke(m.LiveBody) == true) continue;
                    if (TickOutMount(player, m, stayPhase, dt, rules)) changed = true;
                }
                else if (!m.IsOut && !m.IsDowned)
                {
                    if (TickHomeMount(player, owner, m, dt, horseRules, rules)) changed = true;
                }
            }

            if (changed) host.NotifyChanged(player);
        }

        // Clean up Stay/drinking state for bodies that left the world.
        foreach (var body in _staySeconds.Keys.Concat(_stayPhase.Keys).Distinct().Where(b => !liveBodies.Contains(b)).ToArray())
        {
            _staySeconds.Remove(body);
            if (_stayPhase.Remove(body, out var prev) && prev.Phase != StayRestPhase.None)
                host.SetStayRestPose(body, null, prev.IsDragon, StayRestPhase.None);
        }
    }

    private StayRestPhase UpdateStay(TrackedMount m, double dt, in CareRules rules, CareSettings settings)
    {
        if (!m.IsOut) return StayRestPhase.None;

        // Unmounted, calm, standing beside ground-level water and thirsty -> play drink_low* unless armor clips deeply (e.g. l3 per ART-HANDOVER.md).
        var canDrinkLow = m.IsDragon ? DragonArmor.CanDrinkLowIn(m.Armor) : Armour.CanDrinkLowIn(m.Mount, m.Armor);
        if (!m.IsDowned && !m.IsRidden && !m.IsInCombat && m.BodyBesideWater &&
            rules.Enabled && rules.NeedWater && m.Care.Water < (m.DrinkingLow ? 1 : 0.995) && canDrinkLow)
        {
            _staySeconds.Remove(m.LiveBody);
            if (m.IsDragon || _stayPhase.GetValueOrDefault(m.LiveBody).Phase != StayRestPhase.DrinkingLow)
            {
                _stayPhase[m.LiveBody] = (StayRestPhase.DrinkingLow, m.IsDragon);
                host.SetStayRestPose(m.LiveBody, m.Mount, m.IsDragon, StayRestPhase.DrinkingLow, m.WaterYaw);
            }
            return StayRestPhase.DrinkingLow;
        }

        if (m.IsDowned || !m.IsStaying || m.IsRidden || m.IsInCombat)
        {
            _staySeconds.Remove(m.LiveBody);
            if (_stayPhase.Remove(m.LiveBody, out var prev) && prev.Phase != StayRestPhase.None)
                host.SetStayRestPose(m.LiveBody, m.Mount, m.IsDragon, StayRestPhase.None);
            return StayRestPhase.None;
        }

        var last = _staySeconds.GetValueOrDefault(m.LiveBody);
        var waited = (last.Owner == m.Owner && last.Mount == m.Id ? last.Seconds : 0) + dt;
        _staySeconds[m.LiveBody] = (m.Owner, m.Id, waited);

        var canLie = m.IsDragon ? DragonArmor.CanLieDownIn(m.Armor) : Armour.CanLieDownIn(m.Mount, m.Armor);
        var next = waited < Math.Clamp(settings.StayRestSeconds, 5, 300) ? StayRestPhase.None
            : !canLie ? StayRestPhase.Resting
            : host.IsNight ? StayRestPhase.Sleeping
            : waited >= Math.Clamp(settings.StayLieMinutes, 1, 30) * 60 ? StayRestPhase.Lying
            : StayRestPhase.Resting;

        var before = _stayPhase.GetValueOrDefault(m.LiveBody).Phase;
        if (next != before)
        {
            _stayPhase[m.LiveBody] = (next, m.IsDragon);
            host.SetStayRestPose(m.LiveBody, m.Mount, m.IsDragon, next);
        }
        return next;
    }

    private bool TickOutMount(EntityId player, TrackedMount m, StayRestPhase stayPhase, double dt, in CareRules rules)
    {
        var before = CareRecord.SnapshotOf(m.Care);
        var needs = m.Care.ToNeeds();

        var step = new CareStep(
            Activity: m.IsStaying && !m.IsRidden ? CareActivity.Staying : CareActivity.Out,
            Straining: m.IsGalloping,
            InWater: m.BodyInWater,
            BesideWater: !m.IsRidden && m.BodyBesideWater && (!m.IsDragon || m.DrinkingLow && stayPhase == StayRestPhase.DrinkingLow),
            StayingRested: stayPhase != StayRestPhase.None);

        var result = needs.Step(dt, step, rules);
        m.Care.Apply(needs);

        // One-line helpful tip once per session the first time each need drops below 50%.
        MaybeSendTip(player, m, CareNeedKind.Food, before.Food, needs.Food, rules.NeedFood, rules);
        MaybeSendTip(player, m, CareNeedKind.Water, before.Water, needs.Water, rules.NeedWater, rules);
        MaybeSendTip(player, m, CareNeedKind.Rest, before.Rest, needs.Rest, rules.NeedRest, rules);

        // 20% warning when running away is enabled.
        if (rules.CanRunAway)
        {
            CheckLow20(player, m, CareNeedKind.Food, before.Food, needs.Food, rules.NeedFood, rules);
            CheckLow20(player, m, CareNeedKind.Water, before.Water, needs.Water, rules.NeedWater, rules);
            CheckLow20(player, m, CareNeedKind.Rest, before.Rest, needs.Rest, rules.NeedRest, rules);
        }

        // Runaway alerts (only fire when rules.CanRunAway is true, handled inside CareNeeds).
        if (result.Alert is CareRunawayAlert.AtZero or CareRunawayAlert.FiveMinutesLeft && result.CriticalNeed is { } crit)
            host.OnRunawayAlert(player, m, result.Alert, crit);

        // Trigger runaway only when NOT ridden and NOT in combat ("never runs from under a rider and never in a fight").
        if (result.Alert == CareRunawayAlert.ReadyToRunAway && !m.IsRidden && !m.IsInCombat)
        {
            var cause = result.CriticalNeed ?? needs.FirstEmptyNeed(rules) ?? CareNeedKind.Food;
            host.OnRunawayDue(player, m, cause);
            return true;
        }

        return CardChanged(before, needs, rules);
    }

    // A normal one-second step never changes a bar by half a percent. Compare the
    // percentages on the card so a series of small steps still refreshes the display.
    private static bool CardChanged(CareSnapshot before, CareNeeds after, CareRules rules)
    {
        bool Different(double a, double b) => Math.Round(a * 100) != Math.Round(b * 100)
            || (a > rules.WellCaredAbove) != (b > rules.WellCaredAbove)
            || (a < rules.WarnBelow) != (b < rules.WarnBelow)
            || (a < rules.PulseBelow) != (b < rules.PulseBelow);
        return Different(before.Food, after.Food) || Different(before.Water, after.Water) || Different(before.Rest, after.Rest);
    }

    private bool TickHomeMount(EntityId player, CharacterKey owner, TrackedMount m, double dt, HorseRules horseRules, in CareRules rules)
    {
        var place = host.Places.PlaceOf(owner, m.Id, m.IsDragon);
        if (place is null) return false;

        var before = CareRecord.SnapshotOf(m.Care);
        var needs = m.Care.ToNeeds();

        var hasLiveBody = host.HasHomeBody(place.Id);
        var key = (owner, m.Id, m.IsDragon);
        var checkFood = !hasLiveBody && !m.Care.TakingMeal && needs.WantsTroughFood(rules) && _clock >= _troughRetryAt.GetValueOrDefault(key);
        var checkWater = !hasLiveBody && rules.NeedWater && needs.Water < 1;
        var troughs = checkFood || checkWater
            ? host.Places.TroughsNear(place, Math.Clamp(horseRules.CareTroughReachMeters, 4, 48))
            : default;

        // At its own place: Rest recovers (100% sheltered / 70% unsheltered).
        // When no home body is spawned (owner playing far away), passive Water Trough recovery runs here too.
        var step = new CareStep(
            Activity: CareActivity.AtPlace,
            Sheltered: place.Sheltered,
            HasWaterTrough: checkWater && troughs.Water.Count > 0);
        needs.Step(dt, step, rules);
        m.Care.Apply(needs);

        // Clear 20% warning markers once needs recover above 25%.
        ClearLow20IfRecovered(m.Id, needs);

        // Off-screen Feed Trough consumption when no home body is loaded.
        if (checkFood)
        {
            _troughRetryAt[key] = _clock + OffscreenTroughCooldown;
            var foods = FoodListOf(m.Mount, m.IsDragon);
            var loaded = troughs.Feed.FirstOrDefault(f => !f.LiveEntity.IsNone && host.CanTakeFeed(f.LiveEntity, foods));
            if (loaded is not null) _ = EatOffscreenAsync(player, m, loaded.LiveEntity);
        }

        return CardChanged(before, needs, rules);
    }

    private async Task EatOffscreenAsync(EntityId player, TrackedMount m, EntityId trough)
    {
        m.Care.TakingMeal = true;
        var epoch = _epoch;
        try
        {
            var foods = FoodListOf(m.Mount, m.IsDragon);
            if (foods.Count == 0) return;
            var worth = await host.TakeFeedFromTrough(trough, foods);
            if (epoch == _epoch && worth is { } w && !m.Care.HasRunAway)
            {
                var needs = m.Care.ToNeeds();
                needs.Feed(w);
                m.Care.Apply(needs);
                ClearLow20IfRecovered(m.Id, needs);
                host.NotifyChanged(player);
            }
        }
        finally
        {
            m.Care.TakingMeal = false;
        }
    }

    // --------------------------------------------------------------------------------------------------- hand feeding

    /// <summary>Feeds a player's mount (out or at home) by hand from the player's bag.</summary>
    internal async Task<StableReply> FeedByHandAsync(EntityId player, TrackedMount mount)
    {
        var rules = host.Rules.Care;
        if (!rules.Enabled || !rules.NeedFood) return StableReply.No("care/off");
        if (!host.Ready || mount.Owner.IsNone || host.CharacterOf(player) != mount.Owner ||
            mount.Care.HasRunAway || mount.IsDowned || mount.IsRidden) return StableReply.No("care/no-mount-near");
        if (mount.Care.Food >= 0.995) return StableReply.Done("care/full", mount.DisplayName).On(mount.Mount);
        if (mount.Care.TakingMeal || !_feedingPlayers.Add(player)) return StableReply.No("horse/busy").On(mount.Mount);
        mount.Care.TakingMeal = true;
        var epoch = _epoch;
        try
        {
            var foods = FoodListOf(mount.Mount, mount.IsDragon);
            var worth = await host.TakeFeedFromPlayer(player, foods);
            if (epoch != _epoch) return StableReply.No("horse/not-ready");
            if (worth is not { } w)
                return StableReply.No(mount.IsDragon ? "care/meat-needed" : "wild/no-food").On(mount.Mount);

            var needs = mount.Care.ToNeeds();
            needs.Feed(w);
            mount.Care.Apply(needs);
            ClearLow20IfRecovered(mount.Id, needs);
            if (mount.IsOut) host.PlayFedEffect(player, mount.LiveBody, mount.Mount, mount.IsDragon);
            host.NotifyChanged(player);
            return StableReply.Done("care/fed", mount.DisplayName, (int)Math.Round(needs.Food * 100)).On(mount.Mount);
        }
        finally
        {
            mount.Care.TakingMeal = false;
            if (epoch == _epoch) _feedingPlayers.Remove(player);
        }
    }

    private void MaybeSendTip(EntityId player, TrackedMount m, CareNeedKind kind, double before, double after, bool active, in CareRules rules)
    {
        if (!active || after >= rules.WarnBelow || before < rules.WarnBelow) return;
        if (!_tipsSent.Add((player, kind))) return;
        var key = kind switch
        {
            CareNeedKind.Food => "care/tip-food",
            CareNeedKind.Water => "care/tip-water",
            _ => "care/tip-rest",
        };
        host.Tell(player, StableReply.Done(key, m.DisplayName, new TextKey(Eats.KeyOf(m.Mount, m.IsDragon))).On(m.Mount));
    }

    private void CheckLow20(EntityId player, TrackedMount m, CareNeedKind kind, double before, double after, bool active, in CareRules rules)
    {
        if (!active) return;
        if (after >= rules.PulseBelow + 0.05) { _warned20.Remove((m.Id, kind)); return; }
        if (after < rules.PulseBelow && before >= rules.PulseBelow && _warned20.Add((m.Id, kind)))
            host.OnRunawayAlert(player, m, CareRunawayAlert.None, kind);
    }

    private void ClearLow20IfRecovered(Guid mountId, CareNeeds needs)
    {
        var rules = host.Rules.Care;
        if (needs.Food >= rules.PulseBelow + 0.05) _warned20.Remove((mountId, CareNeedKind.Food));
        if (needs.Water >= rules.PulseBelow + 0.05) _warned20.Remove((mountId, CareNeedKind.Water));
        if (needs.Rest >= rules.PulseBelow + 0.05) _warned20.Remove((mountId, CareNeedKind.Rest));
    }
}
