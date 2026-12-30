// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="RunawayLife"/> needs from the running game. Tests implement this without a server.</summary>
internal interface IRunawayHost
{
    bool Ready { get; }
    HorseRules Rules { get; }
    DateTime UtcNow { get; }
    IEnumerable<EntityId> InGamePlayers { get; }
    CharacterKey CharacterOf(EntityId player);
    WorldPosition? PositionOf(EntityId entity);
    IReadOnlyList<TrackedMount> RunawayMountsOf(EntityId player);
    PlaceBook Places { get; }
    TrackedMount? CurrentMount(EntityId player, TrackedMount mount);
    /// <summary>Later while loading, No for unsafe ground, Yes with the terrain height.</summary>
    (Probe Found, WorldPosition At) SampleSafeGround(double x, double z, double fromY, bool arriving = false);
    /// <summary>Despawns any live home body for this mount before runaway triggers, returning where it stood if one existed.</summary>
    (WorldPosition At, double Yaw)? VacateHomeBody(CharacterKey owner, Guid mountId, bool isDragon);
    /// <summary>Returns worn armor safely to the owner (via Owed armor) before the mount leaves.</summary>
    bool ReturnWornArmor(EntityId player, TrackedMount mount);
    /// <summary>Dismisses the out pet or dragon cleanly so it is no longer out while runaway. Returns false if the out mount could not be dismissed right now.</summary>
    Task<bool> DismissOutMountAsync(EntityId player, TrackedMount mount);
    /// <summary>Spawns an unhurtable transient runaway or fleeing body (always bare since armor stays with owner).</summary>
    Task<EntityId> SpawnRunawayBody(string coat, bool isDragon, WorldPosition at, double yaw);
    void DespawnRunawayBody(EntityId body, bool isDragon);
    EntityTransform? TransformOf(EntityId body);
    bool Steer(EntityId body, in WildStep step, bool isDragon, bool fleeing);
    bool IsExact(EntityId body);
    Probe StepClear(WorldPosition origin, double yaw, double distance, Mount mount);
    bool OfferWinBack(EntityId body, TrackedMount mount, Action<EntityId> onFeed, out string? reason);
    bool HasOffer(EntityId body);
    void ClearOffer(EntityId body);
    Task<double?> TakeFeedFromPlayer(EntityId player, IReadOnlyList<(uint Item, double Worth)> foods);
    Marked SendMapMark(EntityId player, string key, WorldPosition at, string label);
    void ClearMapMark(EntityId player, string key);
    void Tell(EntityId player, StableReply reply);
    void NotifyChanged(EntityId player);
    void Warn(string message);
}

/// <summary>
/// Optional runaway mechanic (OFF by default via <see cref="HorseRules.MountsCanRunAway"/>):
/// emits warnings (20%, 0%, 5 min left), runs a neglected unmounted calm mount off out of sight, saves its waiting location
/// in <see cref="CareRecord.RanAway"/> (never losing the record, returning worn armor to the owner), spawns an unhurtable waiting
/// body when the owner approaches, lets ONLY its owner win it back with food (no bucking), and marks a ~150 m search area on the map.
/// </summary>
internal sealed class RunawayLife(IRunawayHost host)
{
    internal const double LoadRadius = 100.0;
    internal const double UnloadRadius = 140.0;
    internal const double FleeDurationSeconds = 8.0;
    internal const double ScanEvery = 1.0;
    private const double SpawnRetrySeconds = 15.0;

    private sealed class WaitingBody(EntityId ownerPlayer, CharacterKey owner, Guid mountId, bool isDragon, Mount mount, string coat, WorldPosition home, ulong seed, RunawayRecord trip)
    {
        internal EntityId OwnerPlayer { get; set; } = ownerPlayer;
        internal CharacterKey Owner => owner;
        internal Guid MountId => mountId;
        internal bool IsDragon => isDragon;
        internal Mount Mount => mount;
        internal string Coat => coat;
        internal WorldPosition Home => home;
        internal RunawayRecord Trip => trip;
        internal WildMind Mind { get; } = new(new WildHorseDeal(0, 0, seed, HorseGifts.Average, coat));
        internal WildWalk Walk { get; } = new(mount);
        internal WildDice Dice { get; } = new(seed);
        internal EntityId Body { get; set; }
        internal WorldPosition At { get; set; } = home;
        internal double Yaw { get; set; }
        internal bool Spawning { get; set; }
        internal bool WarnedAboutOffer { get; set; }
        internal double MissingFor { get; set; }
        internal double IdleTimer { get; set; } = 6.0;
    }

    private sealed class FleeingBody(CharacterKey owner, Guid mountId, EntityId body, bool isDragon, Mount mount, WorldPosition start, double yaw, WildMind mind, WildWalk walk)
    {
        internal CharacterKey Owner => owner;
        internal Guid MountId => mountId;
        internal EntityId Body => body;
        internal bool IsDragon => isDragon;
        internal Mount Mount => mount;
        internal WorldPosition At { get; set; } = start;
        internal double Yaw { get; set; } = yaw;
        internal WildMind Mind => mind;
        internal WildWalk Walk => walk;
        internal double Left { get; set; } = FleeDurationSeconds;
        internal double MissingFor { get; set; }
    }

    private readonly Dictionary<(CharacterKey Owner, Guid MountId, bool IsDragon), WaitingBody> _waiting = [];
    private readonly List<FleeingBody> _fleeing = [];
    private readonly Dictionary<(CharacterKey Owner, Guid MountId, bool IsDragon), Search> _triggering = [];
    private readonly Dictionary<(CharacterKey Owner, Guid MountId, bool IsDragon), double> _spawnRetry = [];
    private readonly HashSet<EntityId> _feedingPlayers = [];
    private double _clock, _nextScan;
    private int _epoch;

    private bool Enabled => host.Rules.MountsCanRunAway && host.Rules.Care.AnyNeedActive;

    internal int WaitingCount => _waiting.Count;
    internal int FleeingCount => _fleeing.Count;

    /// <summary>True while RunawayLife owns a transitioning, fleeing, or waiting body for this mount (blocks HomeLife from spawning a duplicate).</summary>
    internal bool HoldsMount(CharacterKey owner, Guid mountId, bool isDragon)
    {
        var key = (owner, mountId, isDragon);
        return _triggering.GetValueOrDefault(key)?.Departing == true || _waiting.ContainsKey(key) ||
            _fleeing.Exists(f => f.Owner == owner && f.MountId == mountId && f.IsDragon == isDragon);
    }

    internal static string MarkerKeyOf(Guid mountId) => $"runaway-{mountId:N}";

    internal void Reset()
    {
        _epoch++;
        try
        {
            foreach (var w in _waiting.Values.ToArray())
            {
                try { DespawnWaiting(w); }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    host.Warn($"Runaway mount could not be cleared during reset: {e.Message}");
                    w.Body = EntityId.None;
                }
            }
            foreach (var f in _fleeing.ToArray())
            {
                try { host.DespawnRunawayBody(f.Body, f.IsDragon); }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    host.Warn($"Fleeing runaway mount could not be cleared during reset: {e.Message}");
                }
            }
        }
        finally
        {
            _waiting.Clear();
            _fleeing.Clear();
            foreach (var s in _searches) s.Result.TrySetResult(null);
            _searches.Clear();
            _triggering.Clear();
            _spawnRetry.Clear();
            _feedingPlayers.Clear();
            (_clock, _nextScan) = (0, 0);
        }
    }

    /// <summary>Called when a runaway mount is freed for good: despawns waiting/fleeing body and clears any map mark.</summary>
    internal void OnMountFreed(EntityId player, CharacterKey owner, Guid mountId, bool isDragon)
    {
        var key = (owner, mountId, isDragon);
        _spawnRetry.Remove(key);
        if (_triggering.Remove(key, out var pending)) pending.Result.TrySetResult(null);
        if (_waiting.TryGetValue(key, out var w)) DespawnWaiting(w);
        DespawnFleeing(owner, mountId, isDragon);
        if (!player.IsNone) host.ClearMapMark(player, MarkerKeyOf(mountId));
    }

    /// <summary>Sends the one-time runaway warning lines (20%, 0%, 5 minutes left) when <see cref="HorseRules.MountsCanRunAway"/> is ON.</summary>
    internal void OnAlert(EntityId player, TrackedMount mount, CareRunawayAlert alert, CareNeedKind need)
    {
        if (!Enabled) return;
        var key = (alert, need) switch
        {
            (CareRunawayAlert.None, CareNeedKind.Food) => "care/warn-20-food",
            (CareRunawayAlert.None, CareNeedKind.Water) => "care/warn-20-water",
            (CareRunawayAlert.None, CareNeedKind.Rest) => "care/warn-20-rest",
            (CareRunawayAlert.AtZero, CareNeedKind.Food) => "care/warn-0-food",
            (CareRunawayAlert.AtZero, CareNeedKind.Water) => "care/warn-0-water",
            (CareRunawayAlert.AtZero, CareNeedKind.Rest) => "care/warn-0-rest",
            (CareRunawayAlert.FiveMinutesLeft, CareNeedKind.Food) => "care/warn-soon-food",
            (CareRunawayAlert.FiveMinutesLeft, CareNeedKind.Water) => "care/warn-soon-water",
            (CareRunawayAlert.FiveMinutesLeft, CareNeedKind.Rest) => "care/warn-soon-rest",
            _ => "",
        };
        if (key.Length > 0) host.Tell(player, StableReply.No(key, mount.DisplayName).On(mount.Mount));
    }

    /// <summary>Runs a neglected unmounted calm mount off out of sight, saves its waiting location, and returns its armor to the owner.</summary>
    internal async Task TriggerRunawayAsync(EntityId player, TrackedMount mount, CareNeedKind cause)
    {
        if (!host.Ready || !Enabled || mount.Care.HasRunAway || mount.Care.TakingMeal || mount.IsRidden || mount.IsInCombat) return;
        var key = (mount.Owner, mount.Id, mount.IsDragon);
        if (_spawnRetry.ContainsKey(key) || _triggering.ContainsKey(key) || mount.IsDowned) return;
        var search = new Search(player, mount, cause);
        _triggering.Add(key, search);
        bool Current() => _triggering.GetValueOrDefault(key) == search;
        var epoch = _epoch;
        try
        {
            var origin = mount.BodyPosition ?? host.Places.PlaceOf(mount.Owner, mount.Id, mount.IsDragon)?.Position ?? host.PositionOf(player);
            if (origin is null) return;
            StartPass(search, origin.Value, nearHome: false);
            _searches.Enqueue(search);
            if (await search.Result.Task is not { } dest || !Current() || !host.Ready || !StillDue(search)) return;

            // Only now is the body ours. Releasing a home body earlier would hide it during a failed search.
            search.Departing = true;
            var vacated = host.VacateHomeBody(mount.Owner, mount.Id, mount.IsDragon);

            var depart = mount.BodyPosition
                ?? vacated?.At
                ?? host.Places.PlaceOf(mount.Owner, mount.Id, mount.IsDragon)?.Position
                ?? host.PositionOf(player)
                ?? default;
            var ownerPos = host.PositionOf(player) ?? depart;
            var awayYaw = depart.DistanceTo(ownerPos) > 0.5
                ? Flat.Of(ownerPos).Toward(Flat.Of(depart))
                : (vacated?.Yaw ?? (SeedOf(mount.Id) % 360));

            if (mount.IsOut)
            {
                // A last-second hand feed and dismissal must not both take effect.
                mount.Care.TakingMeal = true;
                try
                {
                    if (!await host.DismissOutMountAsync(player, mount)) return;
                }
                finally { mount.Care.TakingMeal = false; }
            }
            if (!Current() || !host.Ready || !Enabled || !host.InGamePlayers.Contains(player) ||
                host.CharacterOf(player) != mount.Owner || mount.Care.HasRunAway) return;

            if (!host.ReturnWornArmor(player, mount)) return;

            // Persist the waiting place before spawning the transient fleeing body.
            mount.Care.RanAway = new RunawayRecord
            {
                X = dest.X,
                Y = dest.Y,
                Z = dest.Z,
                Why = CareNeeds.KeyOf(cause),
                At = host.UtcNow,
                MealsGiven = 0,
            };

            var coat = ResolveCoat(mount);
            var trip = mount.Care.RanAway;
            await SpawnFleeingAsync(mount.Owner, mount.Id, coat, mount.IsDragon, mount.Mount ?? Mounts.Default, depart, awayYaw, epoch, mount.Care, trip);
            if (!Current() || !Enabled || mount.Care.RanAway != trip) return;

            host.Tell(player, StableReply.No("care/ran-away", mount.DisplayName).On(mount.Mount));
            host.NotifyChanged(player);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            host.Warn($"Runaway trigger failed for mount {mount.Id}: {e.Message}");
        }
        finally
        {
            if (Current()) _triggering.Remove(key);
        }
    }

    /// <summary>Marks the ~150 m search area on the owner's map and compass.</summary>
    internal StableReply MarkOnMap(EntityId player, Guid mountId)
    {
        if (!host.Ready) return StableReply.No("horse/not-ready");
        var runaways = host.RunawayMountsOf(player);
        var mount = mountId == Guid.Empty ? runaways.FirstOrDefault() : runaways.FirstOrDefault(m => m.Id == mountId);
        if (mount?.Care.RanAway is not { } rec) return StableReply.No("care/not-runaway");

        var radius = Math.Clamp(host.Rules.CareSection.SearchAreaMeters, 50, 250);
        var circle = CircleCenterFor(mount.Id, rec, radius);
        var label = StableReply.Done("care/mark-label", mount.DisplayName).For(player);
        var marked = host.SendMapMark(player, MarkerKeyOf(mount.Id), circle, label);
        return marked switch
        {
            Marked.Map => StableReply.Done("care/marked-map", mount.DisplayName, radius).On(mount.Mount),
            Marked.Compass => StableReply.Done("care/marked-compass", mount.DisplayName).On(mount.Mount),
            _ => StableReply.No("care/mark-failed", mount.DisplayName).On(mount.Mount),
        };
    }

    /// <summary>Deterministic map circle center offset up to 100 m from the true spot so the true spot is always inside the 150 m circle.</summary>
    internal static WorldPosition CircleCenterFor(Guid mountId, RunawayRecord rec, double searchRadius = CareNumbers.RunAwayMapCircleRadius)
    {
        var dice = new WildDice(WildDice.Mix(SeedOf(mountId), (ulong)rec.At.Ticks));
        var angle = dice.Between(0, 360);
        var radius = dice.Between(20.0, Math.Max(20.0, searchRadius - 50.0));
        var offset = Flat.Of(new WorldPosition(rec.X, rec.Y, rec.Z)).Along(angle, radius);
        return new WorldPosition(offset.X, rec.Y, offset.Z);
    }

    internal void Tick(double seconds)
    {
        if (!host.Ready)
        {
            while (_searches.TryDequeue(out var pending)) pending.Result.TrySetResult(null);
            return;
        }
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        _clock += seconds;

        StepFleeing(seconds);

        if (_clock >= _nextScan)
        {
            _nextScan = _clock + ScanEvery;
            ScanWaiting();
        }

        foreach (var w in _waiting.Values.ToArray())
        {
            if (w.Spawning || w.Body.IsNone) continue;
            StepWaiting(w, seconds);
        }
        StepSearches();
    }

    // ----------------------------------------------------------------------------------------- waiting & win-back

    private void ScanWaiting()
    {
        foreach (var (k, until) in _spawnRetry.ToArray())
            if (_clock >= until) _spawnRetry.Remove(k);

        HashSet<(CharacterKey, Guid, bool)> wanted = [];

        foreach (var player in host.InGamePlayers.ToArray())
        {
            var owner = host.CharacterOf(player);
            if (owner.IsNone || owner.IsAccountOnly) continue;
            var position = host.PositionOf(player);

            foreach (var mount in host.RunawayMountsOf(player))
            {
                if (mount.Care.RanAway is not { } rec) continue;
                // Also handle saves loaded after the server changed its settings.
                if (!Enabled)
                {
                    OnMountFreed(player, owner, mount.Id, mount.IsDragon);
                    mount.Care.RanAway = null;
                    mount.Care.Timers = default;
                    mount.Care.ZeroSeconds = 0;
                    if (mount.HomePlace is null)
                    {
                        var needs = mount.Care.ToNeeds();
                        needs.ApplyHomeNoPlace(host.Rules.Care);
                        mount.Care.Apply(needs);
                    }
                    host.NotifyChanged(player);
                    continue;
                }
                if (position is not { } pos) continue;
                var key = (owner, mount.Id, mount.IsDragon);
                var targetPos = new WorldPosition(rec.X, rec.Y, rec.Z);
                var dist = Flat.Of(pos).To(Flat.Of(targetPos));

                if (_waiting.TryGetValue(key, out var existing))
                {
                    if (existing.Trip != rec)
                    {
                        DespawnWaiting(existing);
                        continue;
                    }
                    existing.OwnerPlayer = player;
                    if (dist <= UnloadRadius)
                    {
                        wanted.Add(key);
                        if (!existing.Body.IsNone && !host.HasOffer(existing.Body)) EnsureOffer(existing, mount);
                    }
                }
                else if (dist <= LoadRadius && !_spawnRetry.ContainsKey(key) && !_triggering.ContainsKey(key) &&
                    !_fleeing.Exists(f => f.Owner == owner && f.MountId == mount.Id && f.IsDragon == mount.IsDragon))
                {
                    // Use the saved column, but the height of the terrain the owner is loading now.
                    if (host.SampleSafeGround(rec.X, rec.Z, rec.Y + 120, arriving: true) is not (Probe.Yes, var ground)) continue;
                    wanted.Add(key);
                    BeginSpawnWaiting(player, mount, targetPos with { Y = ground.Y });
                }
            }
        }

        foreach (var kv in _waiting.ToArray())
            if (!wanted.Contains(kv.Key)) DespawnWaiting(kv.Value);
    }

    private void BeginSpawnWaiting(EntityId ownerPlayer, TrackedMount mount, WorldPosition at)
    {
        var key = (mount.Owner, mount.Id, mount.IsDragon);
        var coat = ResolveCoat(mount);
        var w = new WaitingBody(ownerPlayer, mount.Owner, mount.Id, mount.IsDragon, mount.Mount ?? Mounts.Default, coat, at, SeedOf(mount.Id), mount.Care.RanAway!)
        {
            Spawning = true,
            Yaw = SeedOf(mount.Id) % 360,
        };
        _waiting[key] = w;
        var epoch = _epoch;
        _ = SpawnWaitingAsync(w, mount, epoch);
    }

    private async Task SpawnWaitingAsync(WaitingBody w, TrackedMount mount, int epoch)
    {
        EntityId body;
        try { body = await host.SpawnRunawayBody(w.Coat, w.IsDragon, w.Home, w.Yaw); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            host.Warn($"Runaway mount {w.MountId} could not spawn at {w.Home}: {e.Message}");
            body = EntityId.None;
        }
        w.Spawning = false;
        var key = (w.Owner, w.MountId, w.IsDragon);
        if (epoch != _epoch || !_waiting.TryGetValue(key, out var cur) || cur != w || body.IsNone || mount.Care.RanAway != w.Trip)
        {
            if (!body.IsNone) host.DespawnRunawayBody(body, w.IsDragon);
            if (_waiting.TryGetValue(key, out var c) && c == w)
            {
                if (body.IsNone && epoch == _epoch) _spawnRetry[key] = _clock + SpawnRetrySeconds;
                _waiting.Remove(key);
            }
            return;
        }
        w.Body = body;
        w.At = w.Home;
        EnsureOffer(w, mount);
    }

    private void EnsureOffer(WaitingBody w, TrackedMount mount)
    {
        if (host.OfferWinBack(w.Body, mount, feeder => _ = OnWinBackFeedAsync(feeder, w, mount), out var reason) ||
            w.WarnedAboutOffer) return;
        w.WarnedAboutOffer = true;
        host.Warn($"Runaway mount {w.MountId} on body {w.Body} has no feeding prompt yet: {reason}. Will retry.");
    }

    private async Task OnWinBackFeedAsync(EntityId feeder, WaitingBody w, TrackedMount mount)
    {
        if (!host.Ready || !Enabled || mount.Care.RanAway != w.Trip ||
            !_waiting.TryGetValue((w.Owner, w.MountId, w.IsDragon), out var active) || active != w) return;
        var feederChar = host.CharacterOf(feeder);
        if (feederChar != w.Owner)
        {
            host.Tell(feeder, StableReply.No("care/not-your-runaway", mount.DisplayName).On(mount.Mount));
            return;
        }
        if (!host.RunawayMountsOf(feeder).Any(m => m.Id == w.MountId && m.IsDragon == w.IsDragon && m.Care.RanAway == w.Trip)) return;
        if (mount.Care.TakingMeal || !_feedingPlayers.Add(feeder))
        {
            host.Tell(feeder, StableReply.No("horse/busy").On(mount.Mount));
            return;
        }
        mount.Care.TakingMeal = true;
        var epoch = _epoch;
        try
        {
            var foods = CareTicker.FoodListOf(mount.Mount, mount.IsDragon);
            var worth = await host.TakeFeedFromPlayer(feeder, foods);
            if (epoch != _epoch || !_waiting.TryGetValue((w.Owner, w.MountId, w.IsDragon), out var cur) || cur != w) return;
            if (worth is not { } mealWorth)
            {
                host.Tell(feeder, StableReply.No(mount.IsDragon ? "care/meat-needed" : "wild/no-food").On(mount.Mount));
                return;
            }
            if (mount.Care.RanAway is not { } rec || rec != w.Trip) return;

            var gain = mealWorth >= 1.4 ? 2 : 1;
            rec.MealsGiven = Math.Min(CareNumbers.RunAwayMealsToWinBack, rec.MealsGiven + gain);
            if (rec.MealsGiven < CareNumbers.RunAwayMealsToWinBack)
            {
                host.Tell(feeder, StableReply.Done("care/win-back-progress", mount.DisplayName, rec.MealsGiven, CareNumbers.RunAwayMealsToWinBack).On(mount.Mount));
                return;
            }

            // Won back! Remove runaway body FIRST so HomeLife can never spawn a duplicate beside it, then clear RanAway and restore floor (40%).
            DespawnWaiting(w);
            DespawnFleeing(w.Owner, w.MountId, w.IsDragon);
            mount.Care.RanAway = null;
            var needs = mount.Care.ToNeeds();
            needs.WonBack(host.Rules.Care);
            mount.Care.Apply(needs);
            host.ClearMapMark(feeder, MarkerKeyOf(mount.Id));
            host.NotifyChanged(feeder);
            host.Tell(feeder, StableReply.Done("care/won-back", mount.DisplayName).On(mount.Mount));
        }
        finally
        {
            mount.Care.TakingMeal = false;
            if (epoch == _epoch) _feedingPlayers.Remove(feeder);
        }
    }

    private void StepWaiting(WaitingBody w, double seconds)
    {
        if (host.TransformOf(w.Body) is not { } tf)
        {
            // A lost transient body must release its waiting slot so the next scan can respawn it cleanly.
            w.MissingFor += seconds;
            if (w.MissingFor >= ScanEvery) DespawnWaiting(w);
            return;
        }
        w.MissingFor = 0;
        w.At = tf.Position;
        w.Yaw = tf.YawDegrees;
        if (w.IsDragon)
        {
            host.Steer(w.Body, new WildStep(w.Yaw, w.Yaw, 0, HorseClips.IdleId, 0), isDragon: true, fleeing: false);
            return;
        }

        w.IdleTimer -= seconds;
        if (w.IdleTimer <= 0)
        {
            w.IdleTimer = w.Dice.Between(6.0, 14.0);
            var acts = w.Mount.Wild?.Acts;
            var act = w.Dice.Share() < 0.5 && acts is { Grazing.Count: > 0 } ? acts.Grazing[0] : acts?.Look;
            w.Mind.Do(WildMood.Grazing, w.IdleTimer, act: act);
        }

        var step = w.Walk.Next(seconds, Flat.Of(w.At), w.Yaw, w.Mind,
            yaw => host.StepClear(w.At, yaw, WildNumbers.Stride, w.Mount),
            host.IsExact(w.Body));
        if (!host.Steer(w.Body, step, isDragon: false, fleeing: false))
            w.Walk.Waits();
    }

    private void DespawnWaiting(WaitingBody w)
    {
        var key = (w.Owner, w.MountId, w.IsDragon);
        if (_waiting.TryGetValue(key, out var cur) && cur == w) _waiting.Remove(key);
        if (!w.Body.IsNone)
        {
            var body = w.Body;
            w.Body = EntityId.None;
            try { host.ClearOffer(body); }
            finally { host.DespawnRunawayBody(body, w.IsDragon); }
        }
    }

    private void DespawnFleeing(CharacterKey owner, Guid mountId, bool isDragon)
    {
        for (var i = _fleeing.Count - 1; i >= 0; i--)
        {
            var f = _fleeing[i];
            if (f.Owner == owner && f.MountId == mountId && f.IsDragon == isDragon)
            {
                host.DespawnRunawayBody(f.Body, f.IsDragon);
                _fleeing.RemoveAt(i);
            }
        }
    }

    // ----------------------------------------------------------------------------------------- visible flee

    private async Task SpawnFleeingAsync(CharacterKey owner, Guid mountId, string coat, bool isDragon, Mount mount, WorldPosition start, double awayYaw, int epoch, CareRecord care, RunawayRecord trip)
    {
        var body = await host.SpawnRunawayBody(coat, isDragon, start, awayYaw);
        if (body.IsNone) return;
        if (epoch != _epoch || !_triggering.ContainsKey((owner, mountId, isDragon)) || !Enabled || care.RanAway != trip)
        {
            host.DespawnRunawayBody(body, isDragon);
            return;
        }
        var deal = new WildHorseDeal(0, 0, SeedOf(Guid.NewGuid()), HorseGifts.Average, coat);
        var mind = new WildMind(deal) { Away = true };
        var target = Flat.Of(start).Along(awayYaw, 80.0);
        mind.Do(WildMood.Running, FleeDurationSeconds, goal: target, pace: WildPace.Gallop);
        _fleeing.Add(new FleeingBody(owner, mountId, body, isDragon, mount, start, awayYaw, mind, new WildWalk(mount)));
    }

    private void StepFleeing(double seconds)
    {
        for (var i = _fleeing.Count - 1; i >= 0; i--)
        {
            var f = _fleeing[i];
            f.Left -= seconds;
            if (f.Left <= 0)
            {
                host.DespawnRunawayBody(f.Body, f.IsDragon);
                _fleeing.RemoveAt(i);
                continue;
            }
            if (host.TransformOf(f.Body) is not { } tf)
            {
                f.MissingFor += seconds;
                if (f.MissingFor >= ScanEvery)
                {
                    host.DespawnRunawayBody(f.Body, f.IsDragon);
                    _fleeing.RemoveAt(i);
                }
                continue;
            }
            f.MissingFor = 0;
            f.At = tf.Position;
            f.Yaw = tf.YawDegrees;
            if (f.IsDragon)
            {
                host.Steer(f.Body, new WildStep(f.Yaw, f.Yaw, 18.0, HorseClips.IdleId, 0), isDragon: true, fleeing: true);
                continue;
            }
            var step = f.Walk.Next(seconds, Flat.Of(f.At), f.Yaw, f.Mind,
                yaw => host.StepClear(f.At, yaw, WildNumbers.Stride, f.Mount),
                host.IsExact(f.Body));
            if (!host.Steer(f.Body, step, isDragon: false, fleeing: true))
                f.Walk.Waits();
        }
    }

    // ----------------------------------------------------------------------------------------- spot selection

    // The first ray can start a load. Keep its exact coordinates until Kiln gives an
    // answer or this whole pass expires. Only the runaway service spends this budget.
    private sealed class Search(EntityId player, TrackedMount mount, CareNeedKind cause)
    {
        internal EntityId Player => player;
        internal TrackedMount Mount => mount;
        internal CareNeedKind Cause => cause;
        internal (CharacterKey, Guid, bool) Key => (mount.Owner, mount.Id, mount.IsDragon);
        internal readonly Queue<WorldPosition> Rays = new();
        internal readonly TaskCompletionSource<WorldPosition?> Result = new();
        internal WorldPosition? Best;
        internal double Until;
        internal bool NearHome, Departing;
    }

    private readonly Queue<Search> _searches = new();

    private void StartPass(Search search, WorldPosition origin, bool nearHome)
    {
        search.NearHome = nearHome;
        search.Until = _clock + (nearHome ? 7 : 12);
        search.Rays.Clear();
        var dice = new WildDice(WildDice.Mix(SeedOf(search.Mount.Id), (ulong)host.UtcNow.Ticks));
        var settings = host.Rules.CareSection;
        var min = Math.Clamp(settings.RunawayMinMeters, 100, 600);
        var max = Math.Clamp(settings.RunawayMaxMeters, Math.Max(150, min), 1200);
        for (var i = 0; i < 16; i++)
        {
            var angle = i * (360.0 / 16.0) + dice.Between(-10, 10);
            var dist = nearHome ? 40 + 40 * (i % 3) : dice.Between(min, max);
            var point = Flat.Of(origin).Along(angle, dist);
            search.Rays.Enqueue(new(point.X, origin.Y + 120, point.Z));
        }
    }

    private bool StillDue(Search search)
    {
        var m = search.Mount;
        var rules = host.Rules.Care;
        if (!Enabled || !rules.IsActive(search.Cause) || m.Care.HasRunAway || m.Care.TakingMeal ||
            !host.InGamePlayers.Contains(search.Player) || host.CharacterOf(search.Player) != m.Owner) return false;
        var needs = m.Care.ToNeeds();
        var elapsed = search.Cause switch
        {
            CareNeedKind.Food => needs.Timers.Food,
            CareNeedKind.Water => needs.Timers.Water,
            _ => needs.Timers.Rest,
        };
        if (needs.Of(search.Cause) != 0 || !(elapsed >= Math.Max(60, rules.RunAwaySeconds))) return false;
        var current = host.CurrentMount(search.Player, m);
        return current is { IsRidden: false, IsInCombat: false, IsDowned: false } && current.Care == m.Care &&
            current.LiveBody == m.LiveBody && current.HomePlace == m.HomePlace;
    }

    private void StepSearches()
    {
        // Round robin across owners. Never ask the same question twice in one tick.
        var count = Math.Min(2, _searches.Count);
        for (var i = 0; i < count && _searches.TryDequeue(out var search); i++)
        {
            if (search.Result.Task.IsCompleted) continue;
            try
            {
                if (!StillDue(search))
                {
                    search.Result.SetResult(null);
                    continue;
                }
                var m = search.Mount;
                var ray = search.Rays.Dequeue();
                var (found, ground) = host.SampleSafeGround(ray.X, ray.Z, ray.Y);
                if (found == Probe.Later) search.Rays.Enqueue(ray);
                else if (found == Probe.Yes && (search.Best is null || ground.Y > search.Best.Value.Y))
                    search.Best = ground;

                if (search.Rays.Count == 0 || _clock >= search.Until || !m.IsDragon && search.Best.HasValue)
                {
                    if (search.Best is null && !search.NearHome && host.Places.PlaceOf(m.Owner, m.Id, m.IsDragon) is { } home)
                        StartPass(search, home.Position, nearHome: true);
                    else
                    {
                        if (search.Best is null) _spawnRetry[search.Key] = _clock + SpawnRetrySeconds;
                        search.Result.SetResult(search.Best);
                        continue;
                    }
                }
                _searches.Enqueue(search);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { search.Result.TrySetException(e); }
        }
    }

    private static string ResolveCoat(TrackedMount mount)
    {
        if (mount.Coat is { Length: > 0 } c) return c;
        if (mount.IsDragon) return DragonBook.Names[0];
        return mount.Mount?.Coats[0].Key ?? Liveries.Default;
    }

    private static ulong SeedOf(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes);
        return WildDice.Mix(BitConverter.ToUInt64(bytes[..8]) ^ BitConverter.ToUInt64(bytes[8..]), 0x209A_4A7EUL);
    }
}
