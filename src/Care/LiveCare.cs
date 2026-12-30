// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Shared safe container food-taking lock + Kiln bridge for <see cref="CareTicker"/>.</summary>
internal sealed class LiveCare(LiveWorld world, LiveSaddle saddle, LivePlaces places, OwnDragons own, LiveOwnDragons nest, Logger log) : ICareHost
{
    private HashSet<EntityId> _troughsBusy = [];
    private CareTicker? _ticker;
    private HomeLife? _home;
    internal Action<EntityId, TrackedMount, CareNeedKind>? RunawayHandler { get; set; }
    internal Action<EntityId, TrackedMount, CareRunawayAlert, CareNeedKind>? RunawayAlertHandler { get; set; }
    internal Action<EntityId>? FeedTroughChanged { get; set; }

    internal CareTicker Ticker => _ticker ??= new CareTicker(this);
    internal void AttachHome(HomeLife home) => _home = home;

    internal void Tick(double seconds) => Ticker.Tick(seconds);
    internal void Reset()
    {
        _ticker?.Reset();
        _troughsBusy = [];
    }

    internal void ForgetPlayer(EntityId player) => _ticker?.ForgetPlayer(player);
    internal bool IsStayResting(EntityId body) => _ticker?.IsStayResting(body) == true;

    /// <summary>Feeds the player's nearest mount (out mount, waiting dragon, or home body at its place) by hand.</summary>
    internal async Task<StableReply> FeedNearestAsync(EntityId player)
    {
        if (!Ready) return StableReply.No("horse/not-ready");
        if (world.PositionOf(player) is not { } pos) return StableReply.No("horse/not-ready");
        var mounts = MountsOf(player);
        TrackedMount? best = null;
        var bestDist = CareTicker.HandFeedReach;

        foreach (var m in mounts)
        {
            if (m.Care.HasRunAway || m.IsDowned || m.IsRidden) continue;
            WorldPosition? target = m.IsOut ? m.BodyPosition : null;
            if (target is null && m.HomePlace is { } pid && _home?.BodyOf(m.Owner, m.Id, m.IsDragon) is { Body.IsNone: false } homeBody)
                target = world.PositionOf(homeBody.Body) ?? homeBody.At;
            if (target is not { } at) continue;
            var d = pos.DistanceTo(at);
            if (d <= bestDist) (best, bestDist) = (m, d);
        }

        if (best is null) return StableReply.No("care/no-mount-near");
        return await Ticker.FeedByHandAsync(player, best);
    }

    /// <summary>Sneak + E beside an out mount: intercepts mounting and feeds it by hand when care and food are enabled.</summary>
    internal bool TryFeedHorseOnSneak(EntityId player, HorseBody body)
    {
        var rules = world.Rules.Care;
        if (!rules.Enabled || !rules.NeedFood || !world.IsSneaking(player)) return false;
        var owner = world.CharacterOf(player);
        if (owner != body.Owner) return false;
        var found = MountsOf(player).FirstOrDefault(m => !m.IsDragon && m.Id == body.Id);
        if (found is null || found.LiveBody != body.Horse || found.Care.HasRunAway) return false;
        _ = FeedAndTellAsync(player, found);
        return true;
    }

    /// <summary>Sneak + E beside a waiting tamed dragon: intercepts mounting and feeds raw meat by hand.</summary>
    internal bool TryFeedDragonOnSneak(EntityId player, EntityId dragonBody)
    {
        var rules = world.Rules.Care;
        if (!rules.Enabled || !rules.NeedFood || !world.IsSneaking(player)) return false;
        var found = MountsOf(player).FirstOrDefault(m => m.IsDragon && m.LiveBody == dragonBody);
        if (found is null || found.Care.HasRunAway) return false;
        _ = FeedAndTellAsync(player, found);
        return true;
    }

    /// <summary>Sneak + E beside a mount at home: intercepts mounting and feeds it by hand when care and food are enabled.</summary>
    internal bool TryFeedHomeOnSneak(EntityId player, PlaceEntry place, EntityId body)
    {
        var rules = world.Rules.Care;
        if (!rules.Enabled || !rules.NeedFood || !world.IsSneaking(player)) return false;
        var owner = world.CharacterOf(player);
        if (owner.IsNone || owner != place.Owner) return false;
        if (body.IsNone || _home?.BodyOf(owner, place.MountId, place.IsDragon)?.Body != body) return false;
        var found = MountsOf(player).FirstOrDefault(m => !m.IsOut && m.Id == place.MountId && m.IsDragon == place.IsDragon);
        if (found is null || found.Care.HasRunAway) return false;
        _ = FeedAndTellAsync(player, found);
        return true;
    }

    /// <summary>E prompt directly on a hungry home body at its stable place.</summary>
    internal void OnHomeFeedPrompt(EntityId player, PlaceEntry place, EntityId body)
    {
        var owner = world.CharacterOf(player);
        if (owner.IsNone || owner != place.Owner)
        {
            world.Tell(player, StableReply.No("place/taken", place.Record.MountName is { Length: > 0 } n ? n : new TextKey("place/someone-mount")));
            return;
        }
        if (body.IsNone || _home?.BodyOf(owner, place.MountId, place.IsDragon)?.Body != body) return;
        var found = MountsOf(player).FirstOrDefault(m => !m.IsOut && m.Id == place.MountId && m.IsDragon == place.IsDragon);
        if (found is null) return;
        _ = FeedAndTellAsync(player, found);
    }

    private async Task FeedAndTellAsync(EntityId player, TrackedMount mount)
    {
        try
        {
            var reply = await Ticker.FeedByHandAsync(player, mount);
            if (reply.Key.Length > 0) world.Tell(player, reply);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Warn($"Hand feeding failed: {e.Message}");
        }
    }

    // --------------------------------------------------------------------------------------------------------- ICareHost

    public bool Ready => world.Ready;
    public HorseRules Rules => world.Rules;
    public bool IsNight => Capabilities.Is("kiln.time") && Time.TryGetState(out var now) && !now.IsDay;
    public IEnumerable<EntityId> InGamePlayers => world.InGame;
    public CharacterKey CharacterOf(EntityId player) => world.CharacterOf(player);
    public PlaceBook Places => places.Book;
    public bool HasHomeBody(Guid placeId) => _home?.HasBodyAt(placeId) == true;

    // Feeding and searching for runaways need records, not water probes.
    IReadOnlyList<TrackedMount> ICareHost.MountsOf(EntityId player) =>
        MountsOf(player, checkWater: world.Rules.Care is { Enabled: true, NeedWater: true });

    internal IReadOnlyList<TrackedMount> MountsOf(EntityId player, bool runawaysOnly = false, bool checkWater = false)
    {
        var owner = world.CharacterOf(player);
        if (owner.IsNone || owner.IsAccountOnly) return [];
        List<TrackedMount> list = [];

        var stable = world.StableOf(owner);
        if (!stable.IsUnread)
        {
            var keeper = world.Herd?.Keeper;
            foreach (var h in stable.Horses)
            {
                if (h.IsAway || h.IsUnread || runawaysOnly && h.Care?.HasRunAway != true) continue;
                var care = h.Care ??= new CareRecord();
                var foundBody = keeper?.Bodies.FirstOrDefault(b => b.Owner == owner && b.Id == h.Id);
                var hasBody = foundBody is { Horse.IsNone: false };
                var liveEntity = hasBody ? foundBody!.Value.Horse : EntityId.None;
                if (!hasBody && keeper?.AwayFromHome(owner, h.Id) == true && !care.HasRunAway) continue;
                var pos = hasBody ? world.PositionOf(liveEntity) : null;
                var ridden = hasBody && !world.RiderOf(liveEntity).IsNone;
                var staying = hasBody && world.Stays(foundBody!.Value);
                var fighting = hasBody && world.Fights(foundBody!.Value);
                var galloping = ridden && world.Herd?.Winds.Of(liveEntity) is { Straining: true };
                var mount = Mounts.Of(h.Coat);
                var inWater = checkWater && !liveEntity.IsNone && (world.Swims(liveEntity) || (pos is { } p && world.Depth(p) > 0.08));
                var besideWater = checkWater && !inWater && pos is { } bp && !ridden && FindWaterBeside(bp, Math.Max(2.5, mount.Home?.DrinkLowStand ?? 2.5)) is not null;

                list.Add(new TrackedMount(
                    h.Id, owner, IsDragon: false, mount, h.Coat, h.Name, care, h.HomePlace,
                    liveEntity, h.FellAt is not null, ridden, galloping, staying, fighting, pos, inWater, besideWater, h.Armor));
            }
        }

        if (nest.StallOf(player) is { IsUnread: false, Chosen: { } dragon })
        {
            if (runawaysOnly && dragon.Care?.HasRunAway != true) return list;
            var care = dragon.Care ??= new CareRecord();
            var ride = own.RideOf(player);
            var isOut = ride is { Borrowed: false, Serves: true };
            if (!isOut && own.AwayFromRoost(dragon.Id) && !care.HasRunAway) return list;
            var liveEntity = isOut ? ride!.Body : EntityId.None;
            var pos = !liveEntity.IsNone ? world.PositionOf(liveEntity) : null;
            var ridden = isOut && ride!.Carries;
            var canRest = isOut && ride!.CanRestAtHome;
            var staying = canRest && ride!.Beside.Stays;
            var fighting = isOut && !ridden && ride!.Beside.IsFighting;
            var galloping = ridden && ride!.IsAloft && ride.Wind.Straining;
            var inWater = checkWater && pos is { } p && world.Depth(p) > 0.1;
            var waterSpot = checkWater && !inWater && pos is { } bp && canRest && (care.Water < 0.995 || care.Water < 1 && ride!.IsDrinkingLow)
                ? FindWaterBeside(bp, DragonHome.DrinkLowStand * ride!.Size, ride.Size) : null;
            double? waterYaw = waterSpot is { } ws && pos is { } dp ? Flat.Of(dp).Toward(Flat.Of(ws)) : null;

            list.Add(new TrackedMount(
                dragon.Id, owner, IsDragon: true, null, dragon.Color, dragon.Name, care, dragon.HomePlace,
                liveEntity, IsDowned: false, ridden, galloping, staying, fighting, pos, inWater, waterYaw.HasValue, dragon.Armor,
                DrinkingLow: waterYaw is { } yaw && ride!.DrinkingToward(yaw), WaterYaw: waterYaw));
        }

        return list;
    }

    public bool CanTakeFeed(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods) =>
        !_troughsBusy.Contains(trough) && MealIn(trough, foods) is not null;

    private (ItemSelection Slot, double Worth)? MealIn(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods)
    {
        if (trough.IsNone || foods.Count == 0 || !Items.Available || !World.Available ||
            !ItemCosts.StacksAvailable || !World.Exists(trough)) return null;
        try
        {
            if (Items.Read(trough) is not { Initialized: true } contents) return null;
            foreach (var (item, worth) in foods)
                foreach (var slot in contents.Slots)
                    if (slot.Item == new ItemId(item) && slot.Count > 0 && slot.ItemEntity.IsNone)
                        return (ItemSelection.Of(EntityRef.Of(trough), slot), worth);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Debug($"Feed trough read failed on {trough}: {e.Message}");
        }
        return null;
    }

    // A player can change an open chest between the read and the debit. Bind payment to this
    // exact chest, slot, item and count. If the selection has changed, wait for another visit.
    public async Task<double?> TakeFeedFromTrough(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods)
    {
        var busy = _troughsBusy;
        if (!busy.Add(trough)) return null;
        var changed = false;
        try
        {
            if (MealIn(trough, foods) is not { } meal) return null;
            var paid = await ItemCosts.Take(meal.Slot, 1, Guid.NewGuid());
            if (paid.Committed || paid.Uncertain)
            {
                changed = true;
                return meal.Worth;
            }
            return null;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Debug($"Feed trough take failed on {trough}: {e.Message}");
            return null;
        }
        finally
        {
            busy.Remove(trough);
            if (changed) FeedTroughChanged?.Invoke(trough);
        }
    }

    public async Task<double?> TakeFeedFromPlayer(EntityId player, IReadOnlyList<(uint Item, double Worth)> foods)
    {
        if (foods.Count == 0 || !Capabilities.Is(ItemCosts.StacksCapability) || !ItemCosts.StacksAvailable) return null;
        try
        {
            // Prefer sweet/rich foods last or first? Match taming order so predictable; players carrying sweet food get the bonus when it's first or only food.
            foreach (var (item, worth) in foods)
            {
                if (ItemCosts.Choose(EntityRef.Of(player), new ItemId(item)) is not { } choice) continue;
                var paid = await ItemCosts.Take(choice, 1, Guid.NewGuid());
                if (paid.Committed || paid.Uncertain) return worth;
            }
            return null;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Warn($"Hand feeding from {player} failed: {e.Message}");
            return null;
        }
    }

    public void SetStayRestPose(EntityId body, Mount? mount, bool isDragon, StayRestPhase phase, double? waterYaw = null)
    {
        if (body.IsNone) return;
        if (isDragon)
        {
            nest.SetLowDrink(body, phase == StayRestPhase.DrinkingLow, waterYaw);
            return;
        }
        if (phase == StayRestPhase.None)
        {
            saddle.ClearShow(body);
            return;
        }
        var target = mount ?? Mounts.Default;
        var fallback = target.Home?.DeepRestFallback;
        if (phase == StayRestPhase.DrinkingLow)
        {
            if (StateIdOf(target, "drink_low") is { } lowId) saddle.Show(body, lowId);
            return;
        }
        if (phase == StayRestPhase.Resting)
        {
            var napId = StateIdOf(target, "nap") ?? (fallback is not null ? StateIdOf(target, fallback) : null);
            if (napId is { } id) saddle.Show(body, id);
            else saddle.ClearShow(body);
            return;
        }
        var stateId = phase == StayRestPhase.Sleeping
            ? (StateIdOf(target, "bed_sleep") ?? StateIdOf(target, "bed_rest") ?? target.Wild?.Acts.Rest?.Id)
            : (StateIdOf(target, "bed_rest") ?? StateIdOf(target, "nap") ?? (fallback is not null ? StateIdOf(target, fallback) : null) ?? target.Wild?.Acts.Rest?.Id);
        if (stateId is { } poseId) saddle.Show(body, poseId);
    }

    public void PlayFedEffect(EntityId player, EntityId body, Mount? mount, bool isDragon)
    {
        if (isDragon || body.IsNone || mount is null) return;
        if (mount.Voice.CueOf(Call.Trusts) is { } cue) HorseSounds.Say(body, cue);
        var eat = mount.Wild?.Acts.EatHand;
        if (eat is not null) _ = HorseClips.Play(body, eat.Name, HorseClips.OfItself);
    }

    public void Tell(EntityId player, StableReply reply) => world.Tell(player, reply);
    public void NotifyChanged(EntityId player) => world.Herd?.Keeper.NoteChange(player);
    public void OnRunawayDue(EntityId player, TrackedMount mount, CareNeedKind cause) => RunawayHandler?.Invoke(player, mount, cause);
    public void OnRunawayAlert(EntityId player, TrackedMount mount, CareRunawayAlert alert, CareNeedKind need) => RunawayAlertHandler?.Invoke(player, mount, alert, need);

    internal static uint? StateIdOf(Mount mount, string clipName)
    {
        // Care and yard clips wired into this animal's animation graph (parts.home.wired / parts.yard.wired).
        if (mount.Home?.WiredClipId(clipName) is { } homeId) return homeId;
        if (mount.Yard?.WiredClipId(clipName) is { } yardId) return yardId;
        var full = $"{mount.Key}_{clipName}";
        if (mount.Wild?.Acts.All.FirstOrDefault(a => a.Name == clipName || a.Name == full) is { } act) return act.Id;
        if (mount.Wild?.Hunts?.Sitting is { } hs && (hs.Name == clipName || hs.Name == full)) return hs.Id;
        if (mount.Wild?.Steals?.Sits is { } ts && (ts.Name == clipName || ts.Name == full)) return ts.Id;
        if (mount.Moves.FirstOrDefault(m => m.Clip == clipName || m.Sequence == full) is { } move) return PlayerAnimStates.IdOf(move.State);
        return null;
    }

    private WorldPosition? FindWaterBeside(WorldPosition feet, double reach, double? dragonSize = null)
    {
        if (!Capabilities.Is("queries.water") || !Queries.WaterAvailable) return null;
        return FindWaterAround(feet, reach, world.Depth, world.Clear, dragonSize);
    }

    internal static WorldPosition? FindWaterAround(WorldPosition feet, double reach, Func<WorldPosition, double?> depthAt,
        Func<WorldPosition, WorldPosition, Probe>? clear = null, double? dragonSize = null)
    {
        const double diag = 0.7071067811865475;
        ReadOnlySpan<(double X, double Z)> dirs =
            [(1, 0), (-1, 0), (0, 1), (0, -1), (diag, diag), (diag, -diag), (-diag, diag), (-diag, -diag)];
        ReadOnlySpan<double> rings = dragonSize.HasValue || reach > 3.0 ? [reach, reach * 0.75, reach * 0.45] : [reach];
        foreach (var r in rings)
            foreach (var (dx, dz) in dirs)
            {
                var spot = new WorldPosition(feet.X + dx * r, feet.Y, feet.Z + dz * r);
                if (depthAt(spot) is not > 0.05) continue;
                if (dragonSize is { } size && clear is not null &&
                    clear(feet with { Y = feet.Y + DragonHome.BodyCheckHeight * size }, spot with { Y = spot.Y + 0.15 * size }) != Probe.Yes)
                    continue;
                return spot;
            }
        return null;
    }
}
