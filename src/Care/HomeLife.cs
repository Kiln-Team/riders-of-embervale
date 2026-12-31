// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What a stabled mount is currently doing at its home place.</summary>
internal enum HomeRoutine : byte
{
    Standing,
    Looking,
    Grazing,
    Napping,
    Sleeping,
    WalkToFeed,
    EatingAtTrough,
    EatingAtPlace,
    WalkToWater,
    DrinkingAtTrough,
    DrinkingAtPlace,
    ReturningToBed,
    Strolling,
    SunResting,
    YardSoloAct,
    YieldingToPlayer,
    GreetingOwner,
    WaitingToReturn,
    MeetingApproach,
    MeetingAct,
    MeetingTrot,
    MeetingLook,
}

/// <summary>Visual pose hint for ambient home bodies (used by roost bodies and clip fallback resolution).</summary>
internal enum HomeBodyPose : byte { Stand, Look, Graze, Eat, Drink, Nap, Sleep }

/// <summary>Physical posture of a stabled mount, driving the ART-HANDOVER.md transition clip chains.</summary>
internal enum HomePosture : byte
{
    Standing,
    Napping,
    BedRest,
    BedSleep,
    BedFlat,
    Drinking,
    Eating,
}

/// <summary>Role of a queued home clip so pre-lie loops and occasional rest acts interrupt cleanly.</summary>
internal enum HomeClipRole : byte { Transition, PreLie, RestAct }

/// <summary>One queued clip in a home body's posture chain.</summary>
internal readonly record struct QueuedHomeClip(string Clip, double Seconds, HomeClipRole Role, bool NoCut = false);

/// <summary>Stage of an active request to mount a stabled mount right at its home place.</summary>
internal enum HomeMountStage : byte { Waking, SteppingOut, HandingOver }

/// <summary>Pending mount-from-home sequence: wakes up (bed_up_quick), steps out of a narrow stall if needed, then hands the live body over.</summary>
internal sealed class HomeMountRequest(EntityId player, double startedAt, HomeMountStage stage)
{
    internal EntityId Player => player;
    internal double StartedAt { get; set; } = startedAt;
    internal HomeMountStage Stage { get; set; } = stage;
    internal double StepStartedAt { get; set; }
}

/// <summary>What <see cref="HomeLife"/> needs from the running game. Tests implement this without a server.</summary>
internal interface IHomeLifeHost
{
    bool Ready { get; }
    HorseRules Rules { get; }
    bool IsNight { get; }
    IReadOnlyList<WorldPosition> PlayerPositions();
    /// <summary>True if this mount currently has an out/downed/ran-away body or is not allowed to appear at home. Guarantees NEVER two bodies.</summary>
    bool IsMountOut(CharacterKey owner, Guid mountId, bool isDragon);
    bool IsOwnerOnline(CharacterKey owner);
    /// <summary>Online player entity id for <paramref name="owner"/>, or <see cref="EntityId.None"/> when offline.</summary>
    EntityId OwnerPlayerOf(CharacterKey owner) => EntityId.None;
    /// <summary>Current world position of a player or entity; null when unavailable.</summary>
    WorldPosition? PositionOf(EntityId entity) => TransformOf(entity)?.Position;
    /// <summary>Live care record for an online owner's mount; null when owner is offline (needs never change while offline).</summary>
    CareRecord? CareOf(CharacterKey owner, Guid mountId, bool isDragon);
    Task<EntityId> SpawnBody(PlaceEntry place, WorldPosition at, double yaw);
    void DespawnBody(EntityId body, bool isDragon);
    /// <summary>Updates a spawned home body's look when the armor-at-home setting or the mount's saved armor changes.</summary>
    void SyncBodyArmor(EntityId body, PlaceEntry place, bool wearArmor) { }
    EntityTransform? TransformOf(EntityId body);
    bool Steer(EntityId body, in WildStep step, bool isDragon, HomeBodyPose pose);
    /// <summary>Shows a roost body's posture and home clip name (falls back to <see cref="Steer"/> for test doubles).</summary>
    void ShowDragon(EntityId body, double yaw, HomeBodyPose pose, HomePosture posture, string? clipName) =>
        Steer(body, new WildStep(yaw, yaw, 0, HorseClips.IdleId, 0), isDragon: true, pose);
    /// <summary>Moves and animates a ground-walking roost dragon without flying (defaults to <see cref="ShowDragon"/> for simple test doubles).</summary>
    void MoveDragon(EntityId body, double yaw, double speed, double turn, HomeBodyPose pose, HomePosture posture, string? clipName) =>
        ShowDragon(body, yaw, pose, posture, clipName);
    bool IsExact(EntityId body);
    /// <summary>Checks walkable ground + clearance ahead (never walks through walls).</summary>
    Probe StepClear(WorldPosition from, double yaw, double distance, Mount mount);
    /// <summary>Yard walk check: walkable ground, no drop/deep water/tar, voxel ray, headroom and placed colliders (fences, closed doors, props).</summary>
    Probe YardStepClear(WorldPosition from, double yaw, double distance, Mount mount, EntityId self, EntityId placeProp) => StepClear(from, yaw, distance, mount);
    /// <summary>True when <paramref name="at"/> lies inside the mount's home base.</summary>
    bool IsInsideBase(Guid baseId, WorldPosition at) => true;
    bool GrassAt(WorldPosition at) => false;
    /// <summary>True while rain or blizzard falls at <paramref name="at"/> (cached cheaply by the host).</summary>
    bool IsRainingAt(WorldPosition at) => false;
    /// <summary>Checks whether a dragon of scale <paramref name="size"/> has room (body, wings, headroom, firm footing) to stand at <paramref name="at"/> facing <paramref name="yaw"/>.</summary>
    Probe DragonHasRoom(WorldPosition at, double yaw, double size, EntityId self) => Probe.Yes;
    Probe DragonTurnClear(WorldPosition at, double yaw, double size) => Probe.Yes;
    /// <summary>Checks whether a dragon of scale <paramref name="size"/> has room above her shoulders for her wide <c>stretch</c> wings (ART-HANDOVER.md: 7.4 m each side above 2.5 m, 12.8 m high).</summary>
    Probe DragonStretchClear(WorldPosition at, double yaw, double size) => Probe.Yes;
    /// <summary>Checks whether a dragon of scale <paramref name="size"/> can walk cleanly from <paramref name="from"/> along <paramref name="yaw"/> for <paramref name="distance"/> metres without clipping walls or wings.</summary>
    Probe DragonStepClear(WorldPosition from, double yaw, double distance, double size, EntityId self) => StepClear(from, yaw, distance, Mounts.Default);
    /// <summary>World positions of other live mounts (out mounts and other home bodies) to keep clear of when walking a large body.</summary>
    IReadOnlyList<WorldPosition> OtherMountPositions(EntityId except) => [];
    /// <summary>Resolves an optional animation state id by clip name (e.g. bed_sleep, bed_rest, drink, eat_trough, nap), or null when not present yet.</summary>
    uint? StateIdOf(Mount mount, string clipName);
    /// <summary>Resolves an optional wired yard clip state id, or null when not yet wired into the animal's graph.</summary>
    uint? YardStateIdOf(Mount mount, string clipName) => StateIdOf(mount, clipName);
    bool CanTakeFeed(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods);
    Task<double?> TakeFeedFromTrough(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods);
    /// <summary>Offers the owner-only ride prompt on a home mount (Sneak + E stays hand-feeding inside the host callback).</summary>
    bool OfferRide(EntityId body, PlaceEntry place, EntityId ownerPlayer, bool withNeck, Action<EntityId> onMount);
    bool IsNeckPrompt(EntityId body, EntityId prompt) => false;
    /// <summary>Removes the ride prompt (and any dragon neck prompts) from a home body.</summary>
    void ClearRideOffer(EntityId body, bool isDragon) { }
    /// <summary>Early validation before waking or stepping a home mount out; null when allowed.</summary>
    StableReply? CanMountFromHome(EntityId player, PlaceEntry place, EntityId body) => null;
    /// <summary>Hands a standing home mount's living body over to <see cref="HorseKeeper"/> or <see cref="OwnDragons"/> and mounts the owner.</summary>
    void BeginMountFromHome(EntityId player, PlaceEntry place, EntityId body, WorldPosition at, double yaw, string? shownArmor, Func<bool> detach, Action failed) { }
    void Tell(EntityId player, StableReply reply) { }
    void OfferFeed(EntityId body, PlaceEntry place, Action<EntityId> onFeed) { }
    void ClearFeedOffer(EntityId body) { }
    void OnFeedPromptPressed(EntityId player, PlaceEntry place, EntityId body) { }
    void NotifyChanged(CharacterKey owner);
    void Warn(string message);
}

/// <summary>
/// Life at home: spawns visible non-pet bodies of stabled mounts within 90 m of players, despawns beyond 130 m,
/// enforces the hard cap (0..24, default 12), guarantees NEVER two bodies of one mount, and runs natural day/night
/// routines (grazing, looking, napping, sleeping at night, walking over walkable ground to Feed/Water Troughs or
/// eating at its place when blocked) reusing <see cref="WildWalk"/> and <see cref="WildMind"/>.
/// </summary>
internal sealed partial class HomeLife
{
    internal const double ScanEvery = 1.0;
    private const double SpawnRetrySeconds = 15;
    internal const double WakePlayerDistance = 4.5;
    internal const double SameLevelHeight = 2.5;
    internal const double TroughRetryCooldown = 20.0;
    internal const double TroughStandDistance = 1.35;
    internal const double TroughSideOffset = 0.55;
    internal const double EatDrinkDuration = 4.0;

    internal sealed class LiveHomeBody
    {
        internal PlaceEntry Place { get; }
        internal CharacterKey Owner { get; }
        internal Guid MountId { get; }
        internal bool IsDragon { get; }
        internal Mount Mount { get; }
        internal string? Coat { get; }
        internal string? Armor { get; }
        internal double MissingFor { get; set; }
        internal WildMind Mind { get; }
        internal WildWalk Walk { get; }
        // WildDice advances its state in place. A property would roll a fresh copy every time.
        internal WildDice Dice;
        internal EntityId Body { get; set; }
        internal WorldPosition At { get; set; }
        internal double Yaw { get; set; }
        internal HomeRoutine Routine { get; set; }
        internal HomePosture Posture { get; set; }
        internal string? ActiveClip { get; set; }
        internal HomeClipRole ActiveRole { get; set; }
        internal bool ActiveNoCut { get; set; }
        internal double ActiveClipLeft { get; set; }
        internal Queue<QueuedHomeClip> PendingClips { get; } = [];
        internal TaskCompletionSource<(WorldPosition At, double Yaw)?>? VacateWaiter { get; set; }
        internal Func<WorldPosition?>? VacateCallerPos { get; set; }
        internal Dictionary<string, int> LastPreLieLoops { get; } = new(StringComparer.Ordinal);
        internal double NextRestActAt { get; set; }
        internal double FlatDelay { get; set; }
        internal bool IsTransitioning => ActiveClip is not null || PendingClips.Count > 0;
        internal double Timer { get; set; }
        internal double NightDelay { get; set; }
        internal double TroughCooldownUntil { get; set; }
        internal EntityId TargetTroughEntity { get; set; }
        internal WorldPosition TargetPoint { get; set; }
        internal WorldPosition TargetLookAt { get; set; }
        internal Guid TargetTrough { get; set; }
        internal EntityId OfferingOwner { get; set; }
        internal bool OfferingNeck { get; set; }
        internal double RetryOfferAt { get; set; }
        internal HomeMountRequest? MountRequest { get; set; }
        internal bool Spawning { get; set; }
        internal bool WearingArmor { get; set; }
        internal string? ShownArmor { get; set; }
        internal int SlotSide { get; }
        internal double NextDragonProbe, DragonProbeYaw, DragonProbeSize;
        internal bool DragonProbeClear, DragonProbePending;
        internal int DragonDetour;
        internal double NextTurnProbe, TurnSize;
        internal int TurnDirection;
        internal bool TurnClear;
        internal Queue<Flat>? Waypoints { get; set; }
        internal Queue<Flat>? DragonCorners { get; set; }
        internal double DragonWalkSize { get; set; }
        internal double DragonBlockedFor { get; set; }
        internal bool DragonWalkStuck { get; set; }
        internal double WanderDelay { get; set; }
        internal double NextWeatherCheck { get; set; }
        internal bool RainingNow { get; set; }
        internal bool LastingRain { get; set; }
        internal double RainSeconds { get; set; }
        internal double DrySeconds { get; set; }
        internal bool WasTiredForYard { get; set; }
        internal bool WasWandering { get; set; }
        internal int ReturnDetours { get; set; }
        internal double YieldCooldownUntil { get; set; }
        internal double OwnerGreetCooldownUntil { get; set; }
        internal YardMeeting? Meeting { get; set; }
        internal (Flat Goal, double Yaw, double Distance, double Until) ApproachClear { get; set; }
        internal double MeetingCooldownUntil { get; set; }
        internal string? YardClipOverride { get; set; }

        internal LiveHomeBody(PlaceEntry place)
        {
            Place = place;
            Owner = place.Owner;
            MountId = place.MountId;
            IsDragon = place.IsDragon;
            Coat = place.Record.MountCoat;
            Armor = place.Record.MountArmor;
            var coat = Liveries.Known(Coat);
            Mount = Mounts.Of(coat);
            var seed = SeedOf(place.Id);
            Dice = new WildDice(seed);
            var deal = new WildHorseDeal(0, 0, seed, HorseGifts.Average, coat);
            Mind = new WildMind(deal);
            Walk = new WildWalk(Mount);
            At = place.Position;
            Yaw = place.Yaw;
            // Staggered initial state & night delay so adjacent animals never synchronize!
            Routine = HomeRoutine.Standing;
            Posture = HomePosture.Standing;
            Timer = Dice.Between(2.0, 14.0);
            NightDelay = Dice.Between(1.0, 18.0);
            WanderDelay = Dice.Between(3.0, 22.0);
            FlatDelay = Dice.Between(20.0, 45.0);
            SlotSide = (seed & 1) == 0 ? 1 : -1;
        }
    }

    private readonly PlaceBook _places;
    private readonly IHomeLifeHost _host;
    private readonly Dictionary<Guid, LiveHomeBody> _byPlace = [];
    private readonly Dictionary<(CharacterKey Owner, Guid MountId, bool IsDragon), LiveHomeBody> _byMount = [];
    private readonly Dictionary<Guid, double> _spawnRetry = [];
    private double _clock, _nextScan;
    private bool _spawningOne;
    private int _dragonChecksLeft;
    private IReadOnlyList<WorldPosition>? _otherMounts;
    private IReadOnlyList<WorldPosition> OtherMounts => _otherMounts ??= _host.OtherMountPositions(EntityId.None);
    private const double DragonProbeInterval = 0.2;
    private int _epoch;

    internal int ActiveCount => _byPlace.Count;
    internal IReadOnlyCollection<LiveHomeBody> Active => _byPlace.Values;
    /// <summary>Optional test override for wired dragon home clips (defaults to <see cref="DragonHome.Wired"/>).</summary>
    internal IReadOnlySet<string>? DragonClipsWired { get; set; }

    internal HomeLife(PlaceBook places, IHomeLifeHost host)
    {
        _places = places;
        _host = host;
        _places.PlaceLost += OnPlaceChangedOrLost;
        _places.PlaceChanged += OnPlaceChangedOrLost;
    }

    internal bool HasBodyAt(Guid placeId) => _byPlace.TryGetValue(placeId, out var b) && !b.Body.IsNone;

    internal LiveHomeBody? BodyOf(CharacterKey owner, Guid mountId, bool isDragon) =>
        _byMount.GetValueOrDefault((owner, mountId, isDragon));

    /// <summary>A mount's own place yields to its ride prompt. A free bed beside it remains usable.</summary>
    internal bool PlaceYieldsTo(EntityId prop, EntityId prompt) =>
        _places.FindByEntity(prop) is { IsAssigned: true } place &&
        _byPlace.TryGetValue(place.Id, out var live) && !live.OfferingOwner.IsNone &&
        (live.Body == prompt || live.OfferingNeck && _host.IsNeckPrompt(live.Body, prompt));

    /// <summary>
    /// Called immediately before summoning a mount or dragon: despawns any home body so two bodies NEVER exist.
    /// When the caller is within <see cref="HorseKeeper.FarAway"/> metres of the home body, returns its position and yaw
    /// so the mount gets up from its place and walks/trots straight over to its owner!
    /// </summary>
    internal (WorldPosition At, double Yaw)? VacateForCall(CharacterKey owner, Guid mountId, bool isDragon, WorldPosition? callerPos)
    {
        if (!_byMount.TryGetValue((owner, mountId, isDragon), out var live)) return null;
        var at = !live.Body.IsNone && _host.TransformOf(live.Body) is { } tf ? tf.Position : live.At;
        var yaw = !live.Body.IsNone && _host.TransformOf(live.Body) is { } tf2 ? tf2.YawDegrees : live.Yaw;
        Despawn(live);
        if (!isDragon && callerPos is { } who && who.DistanceTo(at) <= HorseKeeper.FarAway)
            return (at, yaw);
        return null;
    }

    /// <summary>
    /// Async vacate used by player calls: if the home body is mid-clip on a <c>no_cut</c> animation (e.g. a 360° turn)
    /// while visible to any player, drops the rest of the ritual and lets that clip finish before vacating so it is never cut in view.
    /// Otherwise vacates immediately like <see cref="VacateForCall"/>.
    /// </summary>
    internal Task<(WorldPosition At, double Yaw)?> VacateForCallAsync(CharacterKey owner, Guid mountId, bool isDragon, Func<WorldPosition?> callerPos)
    {
        if (!_byMount.TryGetValue((owner, mountId, isDragon), out var live))
            return Task.FromResult<(WorldPosition At, double Yaw)?>(null);

        if (live.ActiveClip is not null && live.ActiveNoCut && IsInView(live, _host.PlayerPositions()))
        {
            live.PendingClips.Clear();
            live.Routine = HomeRoutine.Standing;
            live.Posture = HomePosture.Standing;
            live.VacateCallerPos = callerPos;
            live.VacateWaiter ??= new();
            return live.VacateWaiter.Task;
        }

        return Task.FromResult(VacateForCall(owner, mountId, isDragon, callerPos()));
    }

    private bool IsInView(LiveHomeBody live, IReadOnlyList<WorldPosition> players)
    {
        if (live.Body.IsNone || players.Count == 0) return false;
        var settings = _host.Rules.CareSection;
        var loadRadius = Math.Clamp(settings.HomeLoadMeters, 30, 120);
        var unloadRadius = Math.Clamp(settings.HomeUnloadMeters, Math.Max(40, loadRadius + 5), 200);
        return NearestFlat(live.At, players) <= unloadRadius;
    }

    /// <summary>Despawns any live home body right before the mount runs away, returning where it stood so the fleeing body starts there.</summary>
    internal (WorldPosition At, double Yaw)? VacateForRunaway(CharacterKey owner, Guid mountId, bool isDragon)
    {
        if (!_byMount.TryGetValue((owner, mountId, isDragon), out var live)) return null;
        var tf = !live.Body.IsNone ? _host.TransformOf(live.Body) : null;
        var at = tf?.Position ?? live.At;
        var yaw = tf?.YawDegrees ?? live.Yaw;
        Despawn(live);
        return (at, yaw);
    }

    internal void Reset()
    {
        _epoch++;
        try
        {
            // Reset runs before the keeper is torn down. A normal null result would
            // send a waiting caller on to summon a new body into the closing world.
            foreach (var live in _byPlace.Values.ToArray())
            {
                live.VacateWaiter?.TrySetCanceled();
                try { Despawn(live); }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    _host.Warn($"A stabled mount could not be cleared during reset: {e.Message}");
                    live.Body = EntityId.None;
                    live.OfferingOwner = EntityId.None;
                    live.OfferingNeck = false;
                }
            }
        }
        finally
        {
            _meetings.Clear();
            _byPlace.Clear();
            _byMount.Clear();
            _spawnRetry.Clear();
            _yardChecksLeft = YardChecksPerTick;
            (_clock, _nextScan, _nextMeetingScan, _spawningOne) = (0, 0, 0, false);
        }
    }

    internal void Tick(double seconds)
    {
        if (!_host.Ready || !double.IsFinite(seconds) || seconds <= 0) return;
        _clock += seconds;
        _otherMounts = null;
        _dragonChecksLeft = 8;
        _yardChecksLeft = Math.Min(YardChecksPerTick, _yardChecksLeft + seconds * YardChecksPerSecond);
        var rules = _host.Rules;

        // If "Mounts live at their place" is turned off (or cap is 0), immediately clear all home bodies!
        if (!rules.MountsLiveAtTheirPlace || rules.MountsAtHomeCap <= 0)
        {
            if (_byPlace.Count > 0)
                foreach (var live in _byPlace.Values.ToArray()) Despawn(live);
            return;
        }

        // Strict single-body invariant check every tick: if any mount went out, despawn its home body immediately!
        foreach (var live in _byPlace.Values.ToArray())
        {
            if (live.Place.LiveEntity.IsNone || !live.Place.IsAssigned || live.Place.MountId != live.MountId || live.Place.Owner != live.Owner ||
                (!live.IsDragon && !StableBlocks.Fits(live.Place.Kind, live.Mount)) ||
                (live.IsDragon && !StableBlocks.FitsRoost(live.Place.Kind)) ||
                _host.IsMountOut(live.Owner, live.MountId, live.IsDragon))
            {
                Despawn(live);
            }
        }

        // Periodic O(nearby players) load / unload / cap scan.
        if (_clock >= _nextScan)
        {
            _nextScan = _clock + ScanEvery;
            ScanNearby(rules);
        }

        // Step active meetings and discover nearby daytime pairs (O(nearby), capped per player).
        var players = _host.PlayerPositions();
        // Read both partners before choosing or advancing a pair. Last frame's transform can be
        // a whole step away, and the equipment worn this frame decides which clips still fit.
        var bodies = _byPlace.Values.ToArray();
        foreach (var live in bodies)
            if (!live.Spawning && !live.Body.IsNone) RefreshBody(live, seconds, rules);
        StepAllMeetings(seconds, rules, players);

        // Step routines for active spawned bodies.
        foreach (var live in bodies)
        {
            if (live.Spawning || live.Body.IsNone || live.MissingFor > 0) continue;
            StepBody(live, seconds, players, rules);
        }
    }

    // ----------------------------------------------------------------------------------------- load / unload / cap

    private void ScanNearby(HorseRules rules)
    {
        var players = _host.PlayerPositions();
        var cap = Math.Clamp(rules.MountsAtHomeCap, 0, 24);

        var settings = rules.CareSection;
        var loadRadius = Math.Clamp(settings.HomeLoadMeters, 30, 120);
        var unloadRadius = Math.Clamp(settings.HomeUnloadMeters, Math.Max(40, loadRadius + 5), 200);
        // 1. Despawn bodies beyond the outer radius from every player (check both place and current yard spot).
        foreach (var live in _byPlace.Values.ToArray())
        {
            var nearest = Math.Min(NearestFlat(live.Place.Position, players), NearestFlat(live.At, players));
            if (nearest > unloadRadius) Despawn(live);
        }

        if (players.Count == 0 || cap == 0) return;

        foreach (var (id, time) in _spawnRetry.ToArray())
            if (_clock >= time) _spawnRetry.Remove(id);

        // 2. Gather candidate assigned places within the inner radius via spatial grid (never scans world!).
        Dictionary<Guid, (PlaceEntry Place, double Dist)> candidates = [];
        foreach (var p in players)
        {
            foreach (var entry in _places.PlacesNear(p, loadRadius))
            {
                if (entry.LiveEntity.IsNone || !entry.Spec.IsPlace || !entry.IsAssigned || _spawnRetry.ContainsKey(entry.Id)) continue;
                if (!entry.IsDragon && entry.Record.MountCoat is { Length: > 0 } coat && Liveries.Find(coat) is null) continue;
                if (!entry.IsDragon && !StableBlocks.Fits(entry.Kind, Mounts.Of(Liveries.Known(entry.Record.MountCoat)))) continue;
                if (entry.IsDragon && !StableBlocks.FitsRoost(entry.Kind)) continue;
                if (_host.IsMountOut(entry.Owner, entry.MountId, entry.IsDragon)) continue;
                var d = Flat.Of(p).To(Flat.Of(entry.Position));
                if (!candidates.TryGetValue(entry.Id, out var prev) || d < prev.Dist)
                    candidates[entry.Id] = (entry, d);
            }
        }

        // A wanderer can be in view while its bed is outside the load or unload radius.
        foreach (var live in _byPlace.Values)
            candidates[live.Place.Id] = (live.Place, Math.Min(NearestFlat(live.At, players), NearestFlat(live.Place.Position, players)));

        // Apply the cap around each player. Shared bodies count for every nearby viewer,
        // while a distant base keeps its own allowance even when this one is full.
        var counts = new int[players.Count];
        var viewers = new List<int>(players.Count);
        HashSet<Guid> keep = [];
        PlaceEntry? next = null;
        foreach (var (place, _) in candidates.Values.OrderBy(c => c.Dist).ThenBy(c => c.Place.Id))
        {
            viewers.Clear();
            var point = Flat.Of(place.Position);
            var at = _byPlace.TryGetValue(place.Id, out var body) ? Flat.Of(body.At) : point;
            for (var i = 0; i < players.Count; i++)
                if (point.To(Flat.Of(players[i])) <= unloadRadius || at.To(Flat.Of(players[i])) <= unloadRadius) viewers.Add(i);
            if (viewers.Exists(i => counts[i] >= cap)) continue;
            foreach (var i in viewers) counts[i]++;
            keep.Add(place.Id);
            if (next is null && !_byPlace.ContainsKey(place.Id) && !_byMount.ContainsKey((place.Owner, place.MountId, place.IsDragon)))
                next = place;
        }

        foreach (var live in _byPlace.Values.ToArray())
            if (!keep.Contains(live.Place.Id)) Despawn(live);

        // Still start at most one spawn per scan across the whole server.
        if (!_spawningOne && next is not null) BeginSpawn(next);
    }

    private void BeginSpawn(PlaceEntry place)
    {
        var live = new LiveHomeBody(place) { Spawning = true };
        _byPlace[place.Id] = live;
        _byMount[(live.Owner, live.MountId, live.IsDragon)] = live;
        _spawningOne = true;
        var epoch = _epoch;
        _ = SpawnAsync(live, epoch);
    }

    private async Task SpawnAsync(LiveHomeBody live, int epoch)
    {
        var bedPos = BedRestPoint(live.Place, live.Mount);
        var wearingArmor = _host.Rules.MountsWearArmorAtHome;
        EntityId body;
        try
        {
            body = await _host.SpawnBody(live.Place, bedPos, live.Place.Yaw);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _host.Warn($"A stabled mount could not appear at its place: {e.Message}");
            body = EntityId.None;
        }
        finally
        {
            if (epoch == _epoch) _spawningOne = false;
        }

        live.Spawning = false;
        if (epoch != _epoch || !_byPlace.TryGetValue(live.Place.Id, out var current) || current != live ||
            body.IsNone || live.Place.LiveEntity.IsNone || _host.IsMountOut(live.Owner, live.MountId, live.IsDragon) || !_host.Rules.MountsLiveAtTheirPlace)
        {
            if (!body.IsNone) _host.DespawnBody(body, live.IsDragon);
            if (_byPlace.TryGetValue(live.Place.Id, out var cur) && cur == live)
            {
                if (body.IsNone) _spawnRetry[live.Place.Id] = _clock + SpawnRetrySeconds;
                _byPlace.Remove(live.Place.Id);
                _byMount.Remove((live.Owner, live.MountId, live.IsDragon));
            }
            return;
        }
        live.Body = body;
        live.At = bedPos;
        live.Yaw = live.Place.Yaw;
        // SpawnBody chose the look before it yielded. A later change belongs to StepBody's sync.
        live.WearingArmor = wearingArmor;
        live.ShownArmor = live.WearingArmor ? live.Place.Record.MountArmor : null;
    }

    private void Despawn(LiveHomeBody live, bool finishedTurn = false)
    {
        CancelMeeting(live, interrupted: true);
        var waiter = live.VacateWaiter;
        var callerPos = live.VacateCallerPos;
        live.VacateWaiter = null;
        live.VacateCallerPos = null;
        _byPlace.Remove(live.Place.Id);
        if (_byMount.TryGetValue((live.Owner, live.MountId, live.IsDragon), out var cur) && cur == live)
            _byMount.Remove((live.Owner, live.MountId, live.IsDragon));
        live.PendingClips.Clear();
        live.ActiveClip = null;
        live.ActiveRole = HomeClipRole.Transition;
        live.ActiveNoCut = false;
        live.ActiveClipLeft = 0;
        live.Posture = HomePosture.Standing;
        live.MountRequest = null;
        live.Waypoints = null;
        live.DragonCorners = null;
        live.DragonBlockedFor = 0;
        live.DragonWalkStuck = false;
        try
        {
            if (!live.Body.IsNone)
            {
                var body = live.Body;
                var hadOffer = !live.OfferingOwner.IsNone;
                live.Body = EntityId.None;
                live.OfferingOwner = EntityId.None;
                live.OfferingNeck = false;
                try { if (hadOffer) _host.ClearRideOffer(body, live.IsDragon); }
                finally { _host.DespawnBody(body, live.IsDragon); }
            }
            else
            {
                live.OfferingOwner = EntityId.None;
                live.OfferingNeck = false;
            }
            waiter?.TrySetResult(finishedTurn && !live.IsDragon && callerPos?.Invoke() is { } who &&
                who.DistanceTo(live.At) <= HorseKeeper.FarAway ? (live.At, live.Yaw) : null);
        }
        catch (Exception e) when (waiter is not null && e is not OutOfMemoryException)
        {
            // The request owns the reply even if Kiln lost the player during the turn.
            waiter.TrySetException(e);
        }
    }

    // --------------------------------------------------------------------------------------- mounting right at home

    private const double NonDragonWakeCap = 2.0;
    private const double DragonWakeCap = 3.4;
    private const double StallExitClearZ = 2.65;
    private const double StallExitGoalZ = StallExitClearZ + WildNumbers.ArrivedWithin;
    private const double StallExitTimeout = 2.5;
    private const double MountHandoverTimeout = 8.0;
    private const double MountCancelDistance = 12.0;
    private const double DragonMountCancelDistance = 18.0;

    /// <summary>
    /// Called when the owner presses the ride prompt on their mount at home: standing/looking/grazing/eating mounts
    /// hand over at once; lying/sleeping mounts skip long waking and play <c>bed_up_quick</c> (blended, capped at ~2 s / 3.4 s);
    /// inside a Stall with no free side for the rider, the mount steps out the open front first before handover.
    /// </summary>
    internal void RequestMount(EntityId player, Guid placeId, EntityId body)
    {
        if (!_byPlace.TryGetValue(placeId, out var live) || live.Spawning || live.Body.IsNone || live.Body != body) return;
        if (live.VacateWaiter is not null || live.MountRequest is not null) return;
        var ownerPlayer = _host.OwnerPlayerOf(live.Owner);
        if (ownerPlayer.IsNone || player != ownerPlayer) return;
        if (_host.CanMountFromHome(player, live.Place, live.Body) is { } refused)
        {
            if (refused.Key.Length > 0) _host.Tell(player, refused);
            return;
        }

        ClearRideOffer(live);
        CancelMeeting(live, interrupted: true);
        live.Waypoints = null;
        live.DragonCorners = null;

        var needsWake = live.Posture is HomePosture.BedRest or HomePosture.BedSleep or HomePosture.BedFlat
            || live.ActiveClip is "bed_down" or "bed_drop" or "bed_flat_in" or "bed_wake" or "bed_flat_out" or "bed_up" or "bed_up_quick"
            || IsDownClip(live, live.ActiveClip)
            || live.ActiveRole == HomeClipRole.RestAct;

        if (needsWake)
        {
            live.PendingClips.Clear();
            live.Routine = HomeRoutine.Standing;
            live.Posture = HomePosture.Standing;
            if (CanPlay(live, "bed_up_quick"))
            {
                var maxWait = live.IsDragon ? DragonWakeCap : NonDragonWakeCap;
                if (live.ActiveClip == "bed_up_quick")
                {
                    live.ActiveClipLeft = Math.Min(live.ActiveClipLeft, maxWait);
                }
                else
                {
                    live.ActiveClip = "bed_up_quick";
                    live.ActiveRole = HomeClipRole.Transition;
                    live.ActiveNoCut = false;
                    live.ActiveClipLeft = Math.Min(ClipDurationOf(live, "bed_up_quick"), maxWait);
                }
                live.MountRequest = new(player, _clock, HomeMountStage.Waking);
                return;
            }
            live.ActiveClip = null;
            live.ActiveRole = HomeClipRole.Transition;
            live.ActiveNoCut = false;
            live.ActiveClipLeft = 0;
        }
        else if (live.ActiveClip is not null && live.ActiveNoCut)
        {
            live.PendingClips.Clear();
            live.Routine = HomeRoutine.Standing;
            live.Posture = HomePosture.Standing;
            live.MountRequest = new(player, _clock, HomeMountStage.Waking);
            return;
        }
        else
        {
            live.PendingClips.Clear();
            live.ActiveClip = null;
            live.ActiveRole = HomeClipRole.Transition;
            live.ActiveNoCut = false;
            live.ActiveClipLeft = 0;
            live.Routine = HomeRoutine.Standing;
            live.Posture = HomePosture.Standing;
        }

        BeginStepOutOrHandover(live, player);
    }

    private bool MountOwnerNearby(LiveHomeBody live, EntityId player) =>
        _host.OwnerPlayerOf(live.Owner) == player &&
        _host.PositionOf(player) is { } position &&
        live.At.DistanceTo(position) <= (live.IsDragon ? DragonMountCancelDistance : MountCancelDistance);

    private void StepMountRequest(LiveHomeBody live, HomeMountRequest req, double seconds)
    {
        if (!MountOwnerNearby(live, req.Player))
        {
            CancelMountRequest(live);
            return;
        }
        if (req.Stage == HomeMountStage.HandingOver)
        {
            if (_clock - req.StartedAt >= MountHandoverTimeout)
            {
                CancelMountRequest(live);
                return;
            }
            HoldStillForMount(live, null);
            return;
        }

        if (_host.CanMountFromHome(req.Player, live.Place, live.Body) is { } refused)
        {
            CancelMountRequest(live);
            if (refused.Key.Length > 0) _host.Tell(req.Player, refused);
            return;
        }

        if (req.Stage == HomeMountStage.Waking)
        {
            if (live.ActiveClip is { } wakeClip)
            {
                HoldStillForMount(live, wakeClip);
                return;
            }
            BeginStepOutOrHandover(live, req.Player);
            return;
        }

        if (req.Stage == HomeMountStage.SteppingOut)
        {
            var (_, az) = WorldToPlaceLocal(live.Place, Flat.Of(live.At));
            if (az >= StallExitClearZ)
            {
                CompleteMountHandover(live, req.Player);
                return;
            }
            if (_clock - req.StepStartedAt >= StallExitTimeout || live.Mind.Goal is null)
            {
                BlockedStall(live, req.Player);
                return;
            }
            var step = live.Walk.Next(seconds, Flat.Of(live.At), live.Yaw, live.Mind,
                yaw => _host.StepClear(live.At, yaw, WildNumbers.Stride, live.Mount),
                _host.IsExact(live.Body));
            if (!_host.Steer(live.Body, step, isDragon: false, HomeBodyPose.Stand))
                live.Walk.Waits();
        }
    }

    private void BeginStepOutOrHandover(LiveHomeBody live, EntityId player)
    {
        if (NeedsStallStepOut(live, player))
        {
            var goalFlat = PlaceLocalToWorld(live.Place, 0.0, StallExitGoalZ);
            var toward = Flat.Of(live.At).Toward(goalFlat);
            if (_host.StepClear(live.At, toward, 1.5, live.Mount) == Probe.No)
            {
                BlockedStall(live, player);
                return;
            }
            var req = live.MountRequest ??= new(player, _clock, HomeMountStage.SteppingOut);
            req.Stage = HomeMountStage.SteppingOut;
            req.StepStartedAt = _clock;
            live.Mind.Do(WildMood.Wandering, StallExitTimeout + 1.0, goal: goalFlat, pace: WildPace.Walk);
            return;
        }
        CompleteMountHandover(live, player);
    }

    private void BlockedStall(LiveHomeBody live, EntityId player)
    {
        CancelMountRequest(live);
        HoldStillForMount(live, null);
        _host.Tell(player, StableReply.No("horse/no-room").On(live.Mount));
    }

    private void CompleteMountHandover(LiveHomeBody live, EntityId player)
    {
        var req = live.MountRequest ??= new(player, _clock, HomeMountStage.HandingOver);
        req.Stage = HomeMountStage.HandingOver;
        req.StartedAt = _clock;
        ClearRideOffer(live);
        _host.BeginMountFromHome(player, live.Place, live.Body, live.At, live.Yaw, live.ShownArmor,
            detach: () => live.MountRequest == req && _clock - req.StartedAt < MountHandoverTimeout &&
                MountOwnerNearby(live, player) && DetachForHandover(live),
            failed: () => { if (live.MountRequest == req) CancelMountRequest(live); });
    }

    private void HoldStillForMount(LiveHomeBody live, string? clipName)
    {
        if (live.IsDragon)
        {
            _host.ShowDragon(live.Body, live.Yaw, HomeBodyPose.Stand, HomePosture.Standing, clipName ?? "stand");
            return;
        }
        var clipId = clipName is not null ? _host.StateIdOf(live.Mount, clipName) ?? HorseClips.IdleId : HorseClips.IdleId;
        _host.Steer(live.Body, new WildStep(live.Yaw, live.Yaw, 0, clipId, 0), isDragon: false, HomeBodyPose.Stand);
    }

    /// <summary>
    /// Inside a Stall (3.6 m wide, rails at ±1.95 m, back wall at -2.58 m, open front +z): returns true when the mount
    /// should walk out the open front before mounting so the rider never clips a rail or post.
    /// </summary>
    internal bool NeedsStallStepOut(LiveHomeBody live, EntityId player)
    {
        if (live.IsDragon || live.Place.Kind != StablePieceKind.Stall) return false;
        var (ax, az) = WorldToPlaceLocal(live.Place, Flat.Of(live.At));
        if (!(az is > -2.6 and < 2.55 && Math.Abs(ax) < 2.0)) return false;
        if (_host.PositionOf(player) is not { } pPos) return false;
        var (px, pz) = WorldToPlaceLocal(live.Place, Flat.Of(pPos));
        // Player outside the stall rails or standing at the open front: step out to meet them cleanly.
        if (Math.Abs(px) > 1.75 || pz < -2.2 || pz >= 2.25) return true;
        // Player walked inside the stall beside the mount: allow mounting in place only if their side's stirrup clears the rails.
        var rad = live.Yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        var dx = pPos.X - live.At.X;
        var dz = pPos.Z - live.At.Z;
        var mountLocalX = dx * cos - dz * sin;
        var side = mountLocalX <= 0 ? MountSide.Left : MountSide.Right;
        var stand = live.Mount.Times.Stand(side);
        var worldStand = new Flat(
            live.At.X + stand.X * cos + stand.Y * sin,
            live.At.Z - stand.X * sin + stand.Y * cos);
        var (sx, sz) = WorldToPlaceLocal(live.Place, worldStand);
        return Math.Abs(sx) > 1.48 || sz < -2.1 || sz > 2.3;
    }

    private void ClearRideOffer(LiveHomeBody live)
    {
        if (live.OfferingOwner.IsNone) return;
        if (!live.Body.IsNone) _host.ClearRideOffer(live.Body, live.IsDragon);
        live.OfferingOwner = EntityId.None;
        live.OfferingNeck = false;
    }

    private bool DetachForHandover(LiveHomeBody live)
    {
        if (!_byPlace.TryGetValue(live.Place.Id, out var cur) || cur != live || live.Body.IsNone) return false;
        _byPlace.Remove(live.Place.Id);
        if (_byMount.TryGetValue((live.Owner, live.MountId, live.IsDragon), out var m) && m == live)
            _byMount.Remove((live.Owner, live.MountId, live.IsDragon));
        live.MountRequest = null;
        live.PendingClips.Clear();
        live.ActiveClip = null;
        live.ActiveRole = HomeClipRole.Transition;
        live.ActiveNoCut = false;
        live.ActiveClipLeft = 0;
        live.Posture = HomePosture.Standing;
        live.Waypoints = null;
        live.DragonCorners = null;
        live.OfferingOwner = EntityId.None;
        live.OfferingNeck = false;
        live.Body = EntityId.None;
        return true;
    }

    private void CancelMountRequest(LiveHomeBody live)
    {
        if (!_byPlace.TryGetValue(live.Place.Id, out var cur) || cur != live || live.Body.IsNone) return;
        live.MountRequest = null;
        live.Routine = HomeRoutine.Standing;
        live.Mind.Do(WildMood.Looking, 4.0);
    }

    private void OnPlaceChangedOrLost(PlaceEntry entry)
    {
        _spawnRetry.Remove(entry.Id);
        if (!_byPlace.TryGetValue(entry.Id, out var live)) return;
        // If place was deleted or occupant changed, immediately despawn the old body!
        if (!entry.IsAssigned || entry.MountId != live.MountId || entry.Owner != live.Owner || entry.IsDragon != live.IsDragon ||
            entry.Record.MountCoat != live.Coat || entry.Record.MountArmor != live.Armor)
            Despawn(live);
    }

    // ----------------------------------------------------------------------------------------------- routines

    private void RefreshBody(LiveHomeBody live, double seconds, HorseRules horseRules)
    {
        if (_host.TransformOf(live.Body) is not { } tf)
        {
            CancelMeeting(live);
            // A freshly made body can take a few steps to appear. A lost transient must release its slot.
            live.MissingFor += seconds;
            if (live.MissingFor >= ScanEvery) Despawn(live);
            return;
        }
        live.MissingFor = 0;
        live.At = tf.Position;
        live.Yaw = tf.YawDegrees;

        // Keep spawned body's armor look synced if the server setting or saved armor changed.
        var wantedArmor = horseRules.MountsWearArmorAtHome ? live.Place.Record.MountArmor : null;
        if (live.WearingArmor != horseRules.MountsWearArmorAtHome || live.ShownArmor != wantedArmor)
        {
            if (live.ShownArmor != wantedArmor)
            {
                CancelMeeting(live);
                if (live.Routine == HomeRoutine.YardSoloAct)
                {
                    live.PendingClips.Clear();
                    live.ActiveClip = null;
                    live.ActiveClipLeft = 0;
                    SetRoutine(live, HomeRoutine.Standing, 4, canLie: false);
                }
            }
            live.WearingArmor = horseRules.MountsWearArmorAtHome;
            live.ShownArmor = wantedArmor;
            _host.SyncBodyArmor(live.Body, live.Place, live.WearingArmor);
        }
    }

    private void StepBody(LiveHomeBody live, double seconds, IReadOnlyList<WorldPosition> players, HorseRules horseRules)
    {
        var careRules = horseRules.Care;
        var care = _host.CareOf(live.Owner, live.MountId, live.IsDragon);
        var nearestPlayer = NearestPlayer(live.At, players);

        // Offer the owner-only ride prompt on home mounts (Sneak + E stays feeding in the host callback).
        var ownerPlayer = _host.OwnerPlayerOf(live.Owner);
        var dragonMoving = live.IsDragon && (live.Routine is HomeRoutine.WalkToFeed or HomeRoutine.WalkToWater or HomeRoutine.ReturningToBed || IsYardWalkRoutine(live.Routine)) && !live.IsTransitioning;
        var wantsRideOffer = live.VacateWaiter is null && live.MountRequest is null && !ownerPlayer.IsNone;
        var wantsNeck = live.IsDragon && !dragonMoving && !IsMeetingRoutine(live.Routine);
        if (!wantsRideOffer)
        {
            ClearRideOffer(live);
        }
        else if ((live.OfferingOwner != ownerPlayer || live.OfferingNeck != wantsNeck) && _clock >= live.RetryOfferAt)
        {
            ClearRideOffer(live);
            var body = live.Body;
            if (_host.OfferRide(body, live.Place, ownerPlayer, wantsNeck, p => RequestMount(p, live.Place.Id, body)))
            {
                live.OfferingOwner = ownerPlayer;
                live.OfferingNeck = wantsNeck;
            }
            else live.RetryOfferAt = _clock + 0.5;
        }

        var canLie = live.IsDragon ? DragonArmor.CanLieDownIn(live.ShownArmor) : Armour.CanLieDownIn(live.Mount, live.ShownArmor);

        // Advance active transition clips and routine state machine.
        AdvanceClipQueue(live, seconds);

        // A call is waiting for a no_cut clip to finish in view: finish ONLY that clip, then vacate immediately before returning control.
        if (live.VacateWaiter is not null)
        {
            if (live.ActiveClip is null || !live.ActiveNoCut || !IsInView(live, players))
            {
                Despawn(live, finishedTurn: live.ActiveClip is null || !live.ActiveNoCut);
                return;
            }
            if (live.IsDragon)
            {
                _host.ShowDragon(live.Body, live.Yaw, HomeBodyPose.Stand, HomePosture.Standing, live.ActiveClip);
                return;
            }
            if (_host.StateIdOf(live.Mount, live.ActiveClip) is { } noCutId)
                _host.Steer(live.Body, new WildStep(live.Yaw, live.Yaw, 0, noCutId, 0), isDragon: false, HomeBodyPose.Stand);
            return;
        }

        if (live.MountRequest is { } mountReq)
        {
            StepMountRequest(live, mountReq, seconds);
            return;
        }

        if (StepMeetingBody(live, seconds, horseRules, players))
            return;

        UpdateRoutine(live, seconds, care, horseRules, careRules, players, nearestPlayer, canLie);
        if (live.Body.IsNone) return;
        // Trough visits and stepping aside are part of the same trip. Keep checking boundaries and
        // placed objects until the mount is safely home, even when its owner toggles wandering off.
        if (IsYardWalkRoutine(live.Routine) || (live.Routine is HomeRoutine.WalkToFeed or HomeRoutine.WalkToWater &&
            horseRules.MountsMayWanderAtHome && live.Place.WandersAtHome))
            live.WasWandering = true;
        AdvanceClipQueue(live, 0);

        // Produce step via WildWalk (for non-dragon mounts) or ground walk / ambient roost pose (for dragons).
        var pose = PoseFor(live.Routine, canLie);
        if (live.IsDragon)
        {
            if ((live.Routine is HomeRoutine.WalkToFeed or HomeRoutine.WalkToWater or HomeRoutine.ReturningToBed || IsYardWalkRoutine(live.Routine)) && !live.IsTransitioning)
            {
                StepDragonWalk(live, seconds, players, DragonHome.ScaleOf(horseRules), pose);
                return;
            }
            // She already aligned at the trough. A fallback meal at the roost
            // must not snap her around through whatever stopped the walk.
            _host.ShowDragon(live.Body, live.Yaw, pose, live.Posture, DragonClipFor(live, canLie));
            return;
        }

        // Hold position while playing a posture transition clip or solo yard clip so the mount never slides across the floor.
        if (live.ActiveClip is { } active &&
            (live.Routine == HomeRoutine.YardSoloAct ? YardStateOf(live, active) : _host.StateIdOf(live.Mount, active)) is { } activeId)
        {
            var lookYaw = live.Routine is HomeRoutine.EatingAtTrough or HomeRoutine.DrinkingAtTrough
                ? Flat.Of(live.At).Toward(Flat.Of(live.TargetLookAt))
                : live.Yaw;
            _host.Steer(live.Body, new WildStep(lookYaw, lookYaw, 0, activeId, 0), isDragon: false, pose);
            return;
        }

        var wanderRadius = Math.Clamp(horseRules.HomeWanderMeters, 5.0, 40.0);
        var stride = live.Mind.Goal is { } goal ? Math.Min(Flat.Of(live.At).To(goal), WildNumbers.Stride) : WildNumbers.Stride;
        var step = live.Walk.Next(seconds, Flat.Of(live.At), live.Yaw, live.Mind,
            yaw => live.WasWandering
                ? ProbeYardStep(live, yaw, stride, wanderRadius, enforceRadius: true, players, ignorePlayer: null)
                : _host.StepClear(live.At, yaw, WildNumbers.Stride, live.Mount),
            _host.IsExact(live.Body));

        if (live.WasWandering) step = GuardYardStep(live, step, seconds, wanderRadius, players);

        // Override standing clip with sleep/flat/rest/nap/drink/eat clip when stationary.
        if (step.Speed < 0.05 && OverrideClipFor(live, canLie) is { } clipId)
            step = step with { Shows = clipId };

        if (!_host.Steer(live.Body, step, isDragon: false, pose))
            live.Walk.Waits();
    }

    private void UpdateRoutine(LiveHomeBody live, double seconds, CareRecord? care, HorseRules horseRules, in CareRules careRules, IReadOnlyList<WorldPosition> players, double nearestPlayer, bool canLie)
    {
        live.Timer -= seconds;
        var isNight = _host.IsNight;
        var bedPos = BedRestPoint(live.Place, live.Mount);
        var dragonSize = live.IsDragon ? DragonHome.ScaleOf(horseRules) : 1.0;
        var atBed = Flat.Of(live.At).To(Flat.Of(bedPos)) <= (live.IsDragon ? DragonHome.RoostArriveDistance * dragonSize : 1.8);
        var belowBed = live.WasWandering && atBed &&
            Math.Abs(live.At.Y - bedPos.Y) > (live.IsDragon ? DragonHome.MaxStepUp * dragonSize : WildNumbers.StepUp);
        if (belowBed) atBed = false;

        // Owner walks up mid pre-lie ritual (day or night): finish the current loop cleanly and go on to Standing.
        if (live.ActiveClip is not null && live.ActiveRole == HomeClipRole.PreLie && nearestPlayer < WakePlayerDistance && live.Routine != HomeRoutine.Standing)
        {
            SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(4.0, 10.0), canLie, quickWake: true);
            return;
        }

        // Sleeping wakes up when a player comes close (bed_up_quick), morning arrives (bed_up), or deep armor is put on at home.
        if (live.Routine == HomeRoutine.Sleeping)
        {
            if (nearestPlayer < WakePlayerDistance)
            {
                SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(4.0, 10.0), canLie, quickWake: true);
                return;
            }
            if (!isNight)
            {
                SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(4.0, 10.0), canLie, quickWake: false);
                return;
            }
            if (!canLie)
            {
                SetRoutine(live, HomeRoutine.Napping, 60.0, canLie, quickWake: true);
                return;
            }
            // bed_flat* only ever plays bare (ART-HANDOVER.md): if armor was toggled on (even shallow), roll back up to bed_sleep.
            if (live.Posture == HomePosture.BedFlat && live.ShownArmor is not null)
            {
                TransitionPosture(live, HomePosture.BedSleep);
                return;
            }
            // Deep night sleep: bare mounts on animals with bed_flat* may roll flat onto their side after a staggered delay.
            if (live.Posture == HomePosture.BedSleep && !live.IsTransitioning && live.ShownArmor is null && CanPlay(live, "bed_flat"))
            {
                live.FlatDelay -= seconds;
                if (live.FlatDelay <= 0)
                    TransitionPosture(live, HomePosture.BedFlat);
            }
            return;
        }

        // The target already says Standing while bed_wake still needs bed_up. Do not
        // replace that exit with another lie-down when the visitor walks away.
        if (live.Routine is HomeRoutine.Standing or HomeRoutine.WalkToFeed or HomeRoutine.WalkToWater or HomeRoutine.ReturningToBed && live.IsTransitioning)
            return;

        if (live.IsDragon && live.Routine is HomeRoutine.WalkToFeed or HomeRoutine.WalkToWater &&
            live.DragonWalkSize != dragonSize && _places.Find(live.TargetTrough) is { } trough)
        {
            var (near, far) = DragonHome.TroughStandCandidates(trough, live.Place.Position, dragonSize);
            live.TargetPoint = live.TargetPoint.DistanceTo(near) <= live.TargetPoint.DistanceTo(far) ? near : far;
            StartDragonRoute(live, live.TargetPoint, dragonSize);
        }
        else if (live.IsDragon && live.Routine == HomeRoutine.ReturningToBed && live.DragonWalkSize != dragonSize)
            StartDragonRoute(live, BedRestPoint(live.Place, live.Mount), dragonSize);

        // Active walk to Feed Trough
        if (live.Routine == HomeRoutine.WalkToFeed)
        {
            // Abort immediately if the feed visit is no longer valid (care disabled, trough gone/out of reach, already fed or ran away).
            if (care is null || care.HasRunAway || !care.ToNeeds().WantsTroughFood(careRules) || !StillInReach(live))
            {
                AbortTroughWalk(live, atBed, canLie, dragonSize);
                return;
            }
            AdvanceMountWaypoints(live, live.TargetPoint);
            if (ReachedTrough(live, dragonSize, out var wrongFloor))
            {
                if (!TroughStillFree(live, dragonSize, players) || !StartTroughFeed(live, care))
                {
                    AbortTroughWalk(live, atBed, canLie, dragonSize);
                    return;
                }
                live.Waypoints = null;
                live.Mind.Do(WildMood.Looking, EatDrinkDuration, faces: Flat.Of(live.TargetLookAt));
                live.Routine = HomeRoutine.EatingAtTrough;
                TransitionPosture(live, HomePosture.Eating);
                live.Timer = EatDrinkDuration + PendingDuration(live);
                return;
            }
            // Blocked path or walk timeout -> eat at current spot if still valid so the mount never goes hungry, then return home.
            var stuck = live.IsDragon ? live.DragonWalkStuck : live.Mind.Goal is null;
            if (wrongFloor || stuck || live.Timer <= 0)
            {
                if (!StartTroughFeed(live, care))
                {
                    AbortTroughWalk(live, atBed, canLie, dragonSize);
                    return;
                }
                live.Waypoints = null;
                live.Mind.Do(WildMood.Looking, EatDrinkDuration);
                live.Routine = HomeRoutine.EatingAtPlace;
                TransitionPosture(live, HomePosture.Eating);
                live.Timer = EatDrinkDuration + PendingDuration(live);
                return;
            }
            return;
        }

        // Active walk to Water Trough
        if (live.Routine == HomeRoutine.WalkToWater)
        {
            if (care is null || care.HasRunAway || !care.ToNeeds().WantsTroughWater(careRules) || !StillInReach(live))
            {
                AbortTroughWalk(live, atBed, canLie, dragonSize);
                return;
            }
            AdvanceMountWaypoints(live, live.TargetPoint);
            if (ReachedTrough(live, dragonSize, out var wrongFloor))
            {
                if (!TroughStillFree(live, dragonSize, players) || !ApplyDrink(live, care))
                {
                    AbortTroughWalk(live, atBed, canLie, dragonSize);
                    return;
                }
                live.Waypoints = null;
                live.Mind.Do(WildMood.Looking, EatDrinkDuration, faces: Flat.Of(live.TargetLookAt));
                live.Routine = HomeRoutine.DrinkingAtTrough;
                TransitionPosture(live, HomePosture.Drinking);
                live.Timer = EatDrinkDuration + PendingDuration(live);
                return;
            }
            var stuck = live.IsDragon ? live.DragonWalkStuck : live.Mind.Goal is null;
            if (wrongFloor || stuck || live.Timer <= 0)
            {
                if (!ApplyDrink(live, care))
                {
                    AbortTroughWalk(live, atBed, canLie, dragonSize);
                    return;
                }
                live.Waypoints = null;
                live.Mind.Do(WildMood.Looking, EatDrinkDuration);
                live.Routine = HomeRoutine.DrinkingAtPlace;
                TransitionPosture(live, HomePosture.Drinking);
                live.Timer = EatDrinkDuration + PendingDuration(live);
                return;
            }
            return;
        }

        // Returning to bed
        if (live.Routine == HomeRoutine.ReturningToBed)
        {
            AdvanceMountWaypoints(live, bedPos);
            var stuck = live.IsDragon ? live.DragonWalkStuck : live.Mind.Goal is null;
            var arrived = atBed && (live.IsDragon
                ? (live.DragonCorners is not { Count: > 0 } &&
                   (Math.Abs(live.At.Y - bedPos.Y) > DragonHome.MaxStepUp * dragonSize ||
                    Math.Abs(AngleDelta(live.Yaw, live.Place.Yaw)) < 2.0))
                : live.Waypoints is not { Count: > 0 });
            if (arrived || belowBed || stuck || live.Timer <= 0)
            {
                live.Waypoints = null;
                var wrongFloor = live.IsDragon && atBed && Math.Abs(live.At.Y - bedPos.Y) > DragonHome.MaxStepUp * dragonSize;
                if (live.WasWandering && !arrived)
                {
                    HandleBlockedYardReturn(live, players, dragonSize, Math.Clamp(horseRules.HomeWanderMeters, 5.0, 40.0));
                    return;
                }
                if (live.IsDragon && (!atBed || wrongFloor) ||
                    live.Place.Kind == StablePieceKind.Stall && !arrived)
                {
                    // The route can close behind her or end under the roost. Only the transient body is retired.
                    // The next scan starts her at the roost, without repeating the meal.
                    Despawn(live);
                    return;
                }
                live.WasWandering = false;
                live.ReturnDetours = 0;
                if (isNight && nearestPlayer >= WakePlayerDistance)
                {
                    SetRoutine(live, canLie ? HomeRoutine.Sleeping : HomeRoutine.Napping, 60.0, canLie);
                }
                else
                {
                    SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(5.0, 14.0), canLie);
                }
            }
            return;
        }

        // Eating or drinking pause finishing -> exit eat/drink clip then walk back to bed if away from bed.
        if (live.Routine is HomeRoutine.EatingAtTrough or HomeRoutine.DrinkingAtTrough or HomeRoutine.EatingAtPlace or HomeRoutine.DrinkingAtPlace)
        {
            if (live.Timer <= 0)
            {
                if (!atBed && !(horseRules.MountsMayWanderAtHome && live.Place.WandersAtHome && !isNight && !live.LastingRain && !live.WasTiredForYard))
                    WalkBackToBed(live, dragonSize);
                else
                    SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(5.0, 12.0), canLie);
            }
            return;
        }

        // Daytime yard strolling, sun-resting, player courtesy, owner greeting, and weather/tired/toggle-off return.
        if (HandleYardRoutine(live, seconds, care, horseRules, careRules, players, nearestPlayer, canLie, atBed, isNight, dragonSize))
            return;

        // If armor changed while resting on bed, stand up into standing nap/fallback immediately.
        if (live.Routine == HomeRoutine.Napping && !canLie && live.Posture is HomePosture.BedRest or HomePosture.BedSleep or HomePosture.BedFlat)
            TransitionPosture(live, HomePosture.Napping, quick: true);

        if (isNight && live.Routine == HomeRoutine.Napping && !canLie && nearestPlayer < WakePlayerDistance)
        {
            SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(4.0, 10.0), canLie, quickWake: true);
            return;
        }

        // Occasional small rest acts (e.g. kneading while awake in bed_rest, at most every few minutes).
        TryStartRestAct(live, canLie);

        // Nighttime check: staggered delay before heading to bed to sleep (or standing nap if wearing deep armor).
        if (isNight && nearestPlayer >= WakePlayerDistance)
        {
            if (live.NightDelay > 0)
            {
                live.NightDelay -= seconds;
            }
            else if (!atBed)
            {
                WalkBackToBed(live, dragonSize);
                return;
            }
            else if (canLie)
            {
                SetRoutine(live, HomeRoutine.Sleeping, 60.0, canLie);
                return;
            }
            else
            {
                if (live.Routine != HomeRoutine.Napping) SetRoutine(live, HomeRoutine.Napping, 60.0, canLie);
                return;
            }
        }
        else if (!isNight)
        {
            live.NightDelay = live.Dice.Between(1.0, 18.0);
        }

        // Care-driven trough visits (only while owner is online and care enabled).
        if (careRules.Enabled && care is { HasRunAway: false } && _clock >= live.TroughCooldownUntil)
        {
            var needs = care.ToNeeds();
            var wantsFood = !care.TakingMeal && needs.WantsTroughFood(careRules);
            var wantsWater = needs.WantsTroughWater(careRules);
            if (wantsFood || wantsWater)
            {
                // No need to read every chest on every simulation frame if none has a meal.
                live.TroughCooldownUntil = _clock + ScanEvery;
                var foods = CareTicker.FoodListOf(live.Mount, live.IsDragon);
                var reach = Math.Clamp(horseRules.CareTroughReachMeters, 4, 48);
                var (feeds, waters) = _places.TroughsNear(live.Place, reach);
                if (wantsFood)
                {
                    if (live.IsDragon)
                    {
                        PlaceEntry? fallbackTrough = null;
                        WorldPosition fallbackSpot = default;
                        PlaceEntry? walkTrough = null;
                        WorldPosition walkSpot = default;
                        foreach (var f in feeds)
                        {
                            if (f.LiveEntity.IsNone || !_host.CanTakeFeed(f.LiveEntity, foods)) continue;
                            var (spot, canWalk) = PlanDragonTroughVisit(live, f, dragonSize, players);
                            if (fallbackTrough is null) (fallbackTrough, fallbackSpot) = (f, spot);
                            if (canWalk) { (walkTrough, walkSpot) = (f, spot); break; }
                        }
                        if (walkTrough is not null)
                        {
                            StartDragonTroughWalk(live, walkTrough, walkSpot, HomeRoutine.WalkToFeed, dragonSize);
                            return;
                        }
                        if (fallbackTrough is not null)
                        {
                            live.TargetTrough = fallbackTrough.Id;
                            live.TargetTroughEntity = fallbackTrough.LiveEntity;
                            live.TargetLookAt = fallbackTrough.Position;
                            live.TargetPoint = fallbackSpot;
                            if (StartTroughFeed(live, care))
                            {
                                live.Routine = HomeRoutine.EatingAtPlace;
                                TransitionPosture(live, HomePosture.Eating);
                                live.Timer = EatDrinkDuration + PendingDuration(live);
                            }
                            return;
                        }
                    }
                    else if (feeds.FirstOrDefault(f => !f.LiveEntity.IsNone && _host.CanTakeFeed(f.LiveEntity, foods)) is { } feedTrough)
                    {
                        live.TargetTrough = feedTrough.Id;
                        live.TargetTroughEntity = feedTrough.LiveEntity;
                        live.TargetLookAt = feedTrough.Position;
                        live.TargetPoint = StandPointBesideTrough(feedTrough, live.Place.Position, live.SlotSide, live.Mount.Home?.EatStand ?? TroughStandDistance);
                        TransitionPosture(live, HomePosture.Standing);
                        StartMountWalk(live, live.TargetPoint, HomeRoutine.WalkToFeed, returning: false);
                        return;
                    }
                }
                if (wantsWater && waters.Count > 0)
                {
                    if (live.IsDragon)
                    {
                        PlaceEntry? fallbackTrough = null;
                        WorldPosition fallbackSpot = default;
                        PlaceEntry? walkTrough = null;
                        WorldPosition walkSpot = default;
                        foreach (var w in waters)
                        {
                            var (spot, canWalk) = PlanDragonTroughVisit(live, w, dragonSize, players);
                            if (fallbackTrough is null) (fallbackTrough, fallbackSpot) = (w, spot);
                            if (canWalk) { (walkTrough, walkSpot) = (w, spot); break; }
                        }
                        if (walkTrough is not null)
                        {
                            StartDragonTroughWalk(live, walkTrough, walkSpot, HomeRoutine.WalkToWater, dragonSize);
                            return;
                        }
                        if (fallbackTrough is not null)
                        {
                            live.TargetTrough = fallbackTrough.Id;
                            live.TargetTroughEntity = fallbackTrough.LiveEntity;
                            live.TargetLookAt = fallbackTrough.Position;
                            live.TargetPoint = fallbackSpot;
                            if (ApplyDrink(live, care))
                            {
                                live.Routine = HomeRoutine.DrinkingAtPlace;
                                TransitionPosture(live, HomePosture.Drinking);
                                live.Timer = EatDrinkDuration + PendingDuration(live);
                            }
                            return;
                        }
                    }
                    else
                    {
                        var waterTrough = waters[0];
                        live.TargetTrough = waterTrough.Id;
                        live.TargetTroughEntity = waterTrough.LiveEntity;
                        live.TargetLookAt = waterTrough.Position;
                        live.TargetPoint = StandPointBesideTrough(waterTrough, live.Place.Position, live.SlotSide, live.Mount.Home?.DrinkStand ?? TroughStandDistance);
                        TransitionPosture(live, HomePosture.Standing);
                        StartMountWalk(live, live.TargetPoint, HomeRoutine.WalkToWater, returning: false);
                        return;
                    }
                }
            }
        }

        // Daytime idle cycle (staggered per mount).
        if (live.Timer > 0) return;
        var roll = live.Dice.Share();
        var next = roll < 0.30 ? HomeRoutine.Grazing
            : roll < 0.55 ? HomeRoutine.Looking
            : roll < 0.78 ? HomeRoutine.Standing
            : HomeRoutine.Napping;
        SetRoutine(live, next, live.Dice.Between(7.0, 18.0), canLie);
    }

    private void SetRoutine(LiveHomeBody live, HomeRoutine next, double duration, bool canLie, bool quickWake = false)
    {
        if (next == HomeRoutine.Grazing && live.WasWandering && (!TakeYardCheck() || !_host.GrassAt(live.At)))
            next = HomeRoutine.Looking;
        live.Routine = next;
        live.Timer = duration;
        var targetPosture = next switch
        {
            HomeRoutine.Sleeping => canLie ? HomePosture.BedSleep : HomePosture.Napping,
            HomeRoutine.Napping => canLie && (live.IsDragon ? DragonHome.HasClip("bed_rest") : CanPlay(live.Mount, "bed_rest")) ? HomePosture.BedRest : HomePosture.Napping,
            HomeRoutine.EatingAtTrough or HomeRoutine.EatingAtPlace => HomePosture.Eating,
            HomeRoutine.DrinkingAtTrough or HomeRoutine.DrinkingAtPlace => HomePosture.Drinking,
            _ => HomePosture.Standing,
        };
        if (targetPosture == HomePosture.BedSleep && live.Posture != HomePosture.BedSleep && live.Posture != HomePosture.BedFlat)
            live.FlatDelay = live.Dice.Between(20.0, 45.0);
        TransitionPosture(live, targetPosture, quick: quickWake);
        if (next == HomeRoutine.Napping && live.IsTransitioning)
            live.Timer = duration + PendingDuration(live);
        else if (next == HomeRoutine.Standing && live.IsTransitioning)
            live.Timer = Math.Max(duration, PendingDuration(live) + 1.0);
        var acts = live.Mount.Wild?.Acts;
        WildAct? act = next switch
        {
            HomeRoutine.Grazing => acts is { Grazing.Count: > 0 } ? acts.Grazing[(int)(live.Dice.Next() % (ulong)acts.Grazing.Count)] : acts?.Rest,
            HomeRoutine.Looking => acts?.Look,
            HomeRoutine.Napping or HomeRoutine.Sleeping => canLie ? acts?.Rest : null,
            _ => null,
        };
        Flat? faces = live.Place.Kind == StablePieceKind.Stall && next is HomeRoutine.Standing or HomeRoutine.Napping or HomeRoutine.Sleeping
            ? PlaceLocalToWorld(live.Place, 0.0, 5.0)
            : null;
        live.Mind.Do(next == HomeRoutine.Grazing ? WildMood.Grazing : WildMood.Looking, duration, act: act, faces: faces);
    }

    private void WalkBackToBed(LiveHomeBody live, double dragonSize = 1.0)
    {
        TransitionPosture(live, HomePosture.Standing);
        live.Routine = HomeRoutine.ReturningToBed;
        live.DragonBlockedFor = 0;
        live.DragonWalkStuck = false;
        var bedPos = BedRestPoint(live.Place, live.Mount);
        if (live.IsDragon)
        {
            StartDragonRoute(live, bedPos, dragonSize);
            live.Mind.Do(WildMood.Wandering, live.Timer, goal: Flat.Of(bedPos), pace: WildPace.Walk);
        }
        else
        {
            StartMountWalk(live, bedPos, HomeRoutine.ReturningToBed, returning: true);
        }
    }

    private static void StartMountWalk(LiveHomeBody live, WorldPosition goal, HomeRoutine routine, bool returning)
    {
        live.Routine = routine;
        live.Waypoints = null;
        var waypoints = StallWaypoints(live.Place, Flat.Of(live.At), Flat.Of(goal), live.SlotSide, returning);
        live.Timer = 25.0 + waypoints.Count * 6.0 + PendingDuration(live);
        if (waypoints.Count > 0)
        {
            live.Waypoints = new Queue<Flat>(waypoints);
            live.Mind.Do(WildMood.Wandering, live.Timer, goal: live.Waypoints.Peek(), pace: WildPace.Walk);
        }
        else
        {
            live.Mind.Do(WildMood.Wandering, live.Timer, goal: Flat.Of(goal), pace: WildPace.Walk);
        }
    }

    private static void AdvanceMountWaypoints(LiveHomeBody live, WorldPosition finalGoal)
    {
        if (live.IsDragon || live.Waypoints is not { Count: > 0 } wp) return;
        var pos = Flat.Of(live.At);
        var advanced = false;
        while (wp.TryPeek(out var next) && pos.To(next) <= 1.25)
        {
            wp.Dequeue();
            advanced = true;
        }
        if (wp.Count == 0)
        {
            live.Waypoints = null;
            live.Mind.Do(WildMood.Wandering, Math.Max(live.Timer, 10.0), goal: Flat.Of(finalGoal), pace: WildPace.Walk);
        }
        else if (advanced)
        {
            live.Mind.Do(WildMood.Wandering, Math.Max(live.Timer, 10.0), goal: wp.Peek(), pace: WildPace.Walk);
        }
    }

    internal static (double X, double Z) WorldToPlaceLocal(PlaceEntry place, Flat p)
    {
        var rad = place.Yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        var dx = p.X - place.Position.X;
        var dz = p.Z - place.Position.Z;
        return (dx * cos - dz * sin, dx * sin + dz * cos);
    }

    internal static Flat PlaceLocalToWorld(PlaceEntry place, double lx, double lz)
    {
        var rad = place.Yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        return new Flat(
            place.Position.X + lx * cos + lz * sin,
            place.Position.Z - lx * sin + lz * cos);
    }

    /// <summary>
    /// Waypoints to steer a mount out through the Stall's open +z front (3.6 x 4.8 m free inside, walls on -x, +x and -z)
    /// and around its rails to/from troughs on the side or behind. Returns empty for open beds.
    /// </summary>
    internal static List<Flat> StallWaypoints(PlaceEntry place, Flat from, Flat to, int slotSide, bool returning)
    {
        if (place.Kind != StablePieceKind.Stall) return [];
        var (ax, az) = WorldToPlaceLocal(place, from);
        var (bx, bz) = WorldToPlaceLocal(place, to);
        const double gateZ = 3.6;
        const double sideX = 3.4;
        const double backZ = -3.6;
        const double frontClearZ = 2.8;
        const double sideHalfX = 2.4;

        List<(double X, double Z)> local = [];
        if (!returning)
        {
            var inside = az is > -2.6 and < frontClearZ && Math.Abs(ax) < sideHalfX;
            if (inside) local.Add((0.0, gateZ));
            if (bz < frontClearZ && (inside || Math.Sign(ax) != Math.Sign(bx) || Math.Abs(bx) < sideHalfX))
            {
                var side = Math.Abs(bx) >= sideHalfX ? Math.Sign(bx) : (slotSide >= 0 ? 1 : -1);
                if (inside || az >= frontClearZ || Math.Sign(ax) != side)
                    local.Add((side * sideX, gateZ));
                if (bz < -2.6)
                    local.Add((side * sideX, backZ));
            }
        }
        else
        {
            var inside = az is > -2.6 and < 2.6 && Math.Abs(ax) < 1.8;
            if (inside) return [];
            if (az < frontClearZ)
            {
                var side = Math.Abs(ax) >= sideHalfX ? Math.Sign(ax) : (slotSide >= 0 ? 1 : -1);
                if (az < -2.6) local.Add((side * sideX, backZ));
                local.Add((side * sideX, gateZ));
            }
            local.Add((0.0, gateZ));
        }

        List<Flat> world = new(local.Count);
        foreach (var (lx, lz) in local) world.Add(PlaceLocalToWorld(place, lx, lz));
        return world;
    }

    private void StartDragonTroughWalk(LiveHomeBody live, PlaceEntry trough, WorldPosition spot, HomeRoutine routine, double size)
    {
        live.TargetTrough = trough.Id;
        live.TargetTroughEntity = trough.LiveEntity;
        live.TargetLookAt = trough.Position;
        live.TargetPoint = spot;
        live.DragonBlockedFor = 0;
        live.DragonWalkStuck = false;
        TransitionPosture(live, HomePosture.Standing);
        live.Routine = routine;
        StartDragonRoute(live, spot, size);
    }

    private bool TroughStillFree(LiveHomeBody live, double size, IReadOnlyList<WorldPosition> players) =>
        !live.IsDragon || IsDragonSpotFree(live, live.At, live.Yaw, size, players);

    // The trough is a prop, invisible to terrain rays. Leave room for its fixed
    // half-length and for her scaled trunk, including on the way home.
    private static double TroughClearance(double size) => 1.12 + DragonHome.BodyHalfWidth * size;

    private static void StartDragonRoute(LiveHomeBody live, WorldPosition goal, double size)
    {
        live.DragonWalkSize = size;
        live.DragonDetour = 0;
        live.DragonCorners = null;
        var from = Flat.Of(live.At);
        var to = Flat.Of(goal);
        var returning = live.Routine == HomeRoutine.ReturningToBed;
        var route = DragonHome.RoostWaypoints(live.Place, from, to, size, returning);

        var center = Flat.Of(live.TargetLookAt);
        var legFrom = !returning && route.Count > 0 ? route[^1] : from;
        var legTo = returning && route.Count > 0 ? route[0] : to;
        var hasTroughDetour = live.TargetTrough != Guid.Empty && Approaches(legFrom, legTo, center, TroughClearance(size));
        if (hasTroughDetour)
        {
            var end = center.Toward(Flat.Of(live.TargetPoint));
            var offset = DragonHome.TroughStand * size;
            var roost = Flat.Of(live.Place.Position);
            var left = center.Along(end - 90, offset);
            var right = center.Along(end + 90, offset);
            var side = left.To(roost) < right.To(roost) ? left : right;
            var entry = side.Along(end + 180, offset);
            var exit = side.Along(end, offset);
            if (returning)
            {
                route.Insert(0, entry);
                route.Insert(0, exit);
            }
            else
            {
                route.Add(entry);
                route.Add(exit);
            }
        }

        if (route.Count > 0)
        {
            live.DragonCorners = new Queue<Flat>(route);
            var totalDist = 0.0;
            var cursor = from;
            foreach (var p in route)
            {
                totalDist += cursor.To(p);
                cursor = p;
            }
            totalDist += cursor.To(to);
            var speed = Math.Max(0.5, DragonHome.WalkSpeed * Math.Max(size, 0.1));
            var turns = (route.Count + 2) * 120.0 / DragonHome.TurnRate;
            live.Timer = Math.Max(25.0, totalDist / speed * 2.5 + 15.0 + turns) + PendingDuration(live);
        }
        else
        {
            live.Timer = DragonWalkTimeout(live.At, goal, size) + PendingDuration(live);
        }
    }

    private static double DragonWalkTimeout(WorldPosition from, WorldPosition to, double size)
    {
        var dist = Flat.Of(from).To(Flat.Of(to));
        var speed = Math.Max(0.5, DragonHome.WalkSpeed * Math.Max(size, 0.1));
        return Math.Max(25.0, dist / speed * 2.5 + 15.0);
    }

    private (WorldPosition Spot, bool CanWalk) PlanDragonTroughVisit(LiveHomeBody live, PlaceEntry trough, double size, IReadOnlyList<WorldPosition> players)
    {
        var (near, far) = DragonHome.TroughStandCandidates(trough, live.Place.Position, size);
        foreach (var spot in (ReadOnlySpan<WorldPosition>)[near, far])
        {
            var lookYaw = Flat.Of(spot).Toward(Flat.Of(trough.Position));
            if (!IsDragonSpotFree(live, spot, lookYaw, size, players)) continue;
            // Check the first stride along the actual planned exit (e.g. out through the open +z front of the roost).
            var from = Flat.Of(live.At);
            var dest = Flat.Of(spot);
            var firstGoal = DragonHome.RoostWaypoints(live.Place, from, dest, size, returning: false) is { Count: > 0 } wp ? wp[0] : dest;
            var dist = Math.Min(from.To(firstGoal), DragonHome.WalkLookAhead * size);
            if (dist <= DragonHome.ArriveDistance * size ||
                CanStep(live, from.Toward(firstGoal), dist, size, players, planning: true)) return (spot, true);
        }
        return (near, false);
    }

    private bool IsDragonSpotFree(LiveHomeBody live, WorldPosition spot, double yaw, double size, IReadOnlyList<WorldPosition> players)
    {
        var clearance = DragonHome.BystanderClearance * size;
        var flatSpot = Flat.Of(spot);
        if (DragonHome.CrossesRoostObstacles(live.Place, flatSpot, flatSpot, size)) return false;
        for (var i = 0; i < players.Count; i++)
            if (OnSameLevel(spot, players[i]) && flatSpot.To(Flat.Of(players[i])) < clearance) return false;
        foreach (var other in _byPlace.Values)
            if (other != live && !other.Body.IsNone && OnSameLevel(spot, other.At) && flatSpot.To(Flat.Of(other.At)) < clearance) return false;
        var others = OtherMounts;
        for (var i = 0; i < others.Count; i++)
            if (OnSameLevel(spot, others[i]) && flatSpot.To(Flat.Of(others[i])) < clearance) return false;
        return TakeDragonCheck(live) && _host.DragonHasRoom(spot, yaw, size, live.Body) == Probe.Yes;
    }

    private bool ClearOfOthers(LiveHomeBody live, WorldPosition from, double yaw, double distance, double size, IReadOnlyList<WorldPosition> players)
    {
        var clearance = DragonHome.BystanderClearance * size;
        var start = Flat.Of(from);
        var end = start.Along(yaw, distance);
        // The live placement query excludes the whole roost, including its stones.
        if (DragonHome.CrossesRoostObstacles(live.Place, start, end, size)) return false;
        if (live.TargetTrough != Guid.Empty && Approaches(start, end, Flat.Of(live.TargetLookAt), TroughClearance(size))) return false;
        for (var i = 0; i < players.Count; i++)
            if (OnSameLevel(from, players[i]) && Approaches(start, end, Flat.Of(players[i]), clearance)) return false;
        foreach (var other in _byPlace.Values)
            if (other != live && !other.Body.IsNone && OnSameLevel(from, other.At) && Approaches(start, end, Flat.Of(other.At), clearance)) return false;
        var others = OtherMounts;
        for (var i = 0; i < others.Count; i++)
            if (OnSameLevel(from, others[i]) && Approaches(start, end, Flat.Of(others[i]), clearance)) return false;
        return true;
    }

    private bool CanStep(LiveHomeBody live, double yaw, double distance, double size, IReadOnlyList<WorldPosition> players, bool planning = false)
    {
        // Players and other bodies move every frame. Only reuse the terrain
        // result, and only on the heading already checked ahead of this step.
        if (!ClearOfOthers(live, live.At, yaw, distance, size, players)) return false;
        if (live.DragonProbeSize == size && _clock < live.NextDragonProbe && Math.Abs(AngleDelta(live.DragonProbeYaw, yaw)) < 0.1)
            return live.DragonProbeClear;
        if (!TakeDragonCheck(live)) return false;
        var answer = _host.DragonStepClear(live.At, yaw, distance, size, live.Body);
        live.DragonProbeSize = size;
        live.DragonProbeYaw = yaw;
        live.DragonProbePending = answer == Probe.Later;
        live.DragonProbeClear = answer == Probe.Yes;
        // A busy query budget can delay a trip. Keep the destination but
        // don't move or turn aside until a probe has actually answered.
        live.NextDragonProbe = _clock + (live.DragonProbePending ? 0.04 : DragonProbeInterval);
        if (live.DragonProbePending) return planning;
        if (!live.DragonProbeClear) live.DragonDetour = (live.DragonDetour + 1) % 7;
        return live.DragonProbeClear;
    }

    private static bool Approaches(Flat from, Flat to, Flat obstacle, double radius)
    {
        var dx = to.X - from.X;
        var dz = to.Z - from.Z;
        var length2 = dx * dx + dz * dz;
        if (length2 <= 1e-10) return false;
        var t = ((obstacle.X - from.X) * dx + (obstacle.Z - from.Z) * dz) / length2;
        if (t <= 0) return false; // Already next to someone, but moving away.
        var closest = new Flat(from.X + Math.Min(t, 1) * dx, from.Z + Math.Min(t, 1) * dz);
        return closest.To(obstacle) < radius;
    }

    private static bool ReachedTrough(LiveHomeBody live, double size, out bool wrongFloor)
    {
        var distance = Flat.Of(live.At).To(Flat.Of(live.TargetPoint));
        var beside = distance <= (live.IsDragon ? DragonHome.ArriveDistance * size : 1.35);
        // In a multi-storey stable the lower floor may run straight under
        // the stand. Use the blocked-path meal there without turning to it.
        wrongFloor = live.IsDragon && beside && Math.Abs(live.At.Y - live.TargetPoint.Y) > DragonHome.MaxStepUp * size;
        return beside && !wrongFloor && (!live.IsDragon ||
            Math.Abs(AngleDelta(live.Yaw, Flat.Of(live.At).Toward(Flat.Of(live.TargetLookAt)))) < 1);
    }

    private bool CanTurn(LiveHomeBody live, double delta, double seconds, double size)
    {
        if (Math.Abs(delta) < 1) return true;
        if (_clock < live.NextTurnProbe && live.TurnDirection == Math.Sign(delta) && live.TurnSize == size)
            return live.TurnClear;
        if (!TakeDragonCheck(live)) return false;
        var angle = DragonHome.TurnRate * Math.Max(seconds, DragonProbeInterval);
        var next = WrapYaw(live.Yaw + Math.Clamp(delta, -angle, angle));
        live.TurnSize = size;
        live.TurnDirection = Math.Sign(delta);
        live.NextTurnProbe = _clock + DragonProbeInterval;
        return live.TurnClear = _host.DragonTurnClear(live.At, next, size) == Probe.Yes;
    }

    private void StepDragonWalk(LiveHomeBody live, double seconds, IReadOnlyList<WorldPosition> players, double size, HomeBodyPose pose)
    {
        var goal = live.Routine == HomeRoutine.ReturningToBed ? BedRestPoint(live.Place, live.Mount) : live.TargetPoint;
        if (live.DragonCorners is { } corners)
        {
            while (corners.TryPeek(out var point) && point.To(Flat.Of(live.At)) <= DragonHome.ArriveDistance * size)
                corners.Dequeue();
            if (corners.TryPeek(out var next)) goal = new(next.X, live.At.Y, next.Z);
        }
        var dist = Flat.Of(live.At).To(Flat.Of(goal));
        var arrive = live.Routine == HomeRoutine.ReturningToBed && live.DragonCorners is not { Count: > 0 }
            ? DragonHome.RoostArriveDistance * size
            : DragonHome.ArriveDistance * size;
        if (dist <= arrive)
        {
            if (IsYardWalkRoutine(live.Routine))
            {
                live.DragonBlockedFor = 0;
                _host.MoveDragon(live.Body, live.Yaw, 0, 0, pose, HomePosture.Standing, "stand");
                return;
            }
            var look = live.Routine == HomeRoutine.ReturningToBed
                ? live.Place.Yaw
                : Flat.Of(live.At).Toward(Flat.Of(live.TargetLookAt));
            var delta = AngleDelta(live.Yaw, look);
            if (!CanTurn(live, delta, seconds, size)) { WaitForRoom(); return; }
            live.DragonBlockedFor = 0;
            var angle = DragonHome.TurnRate * seconds;
            _host.MoveDragon(live.Body, WrapYaw(live.Yaw + Math.Clamp(delta, -angle, angle)), 0, Math.Sign(delta),
                pose, HomePosture.Standing, delta < 0 ? "turn_left" : "turn_right");
            return;
        }

        var desiredYaw = Flat.Of(live.At).Toward(Flat.Of(goal));
        var probeDist = Math.Min(dist, DragonHome.WalkLookAhead * size);
        ReadOnlySpan<double> turns = [0, 25, -25, 50, -50, 75, -75];
        var goYaw = desiredYaw + turns[live.DragonDetour];
        var nextEnd = Flat.Of(live.At).Along(goYaw, probeDist);
        var outsideYard = live.WasWandering &&
            (!WithinYard(live, Flat.Of(live.At), nextEnd, Math.Clamp(_host.Rules.HomeWanderMeters, 5.0, 40.0)) ||
             !_host.IsInsideBase(live.Place.BaseId, new(nextEnd.X, live.At.Y, nextEnd.Z)));
        if (outsideYard ||
            (!live.DragonProbeClear && live.DragonProbeSize == size && _clock < live.NextDragonProbe) ||
            !CanStep(live, goYaw, probeDist, size, players) ||
            !CanTurn(live, AngleDelta(live.Yaw, goYaw), seconds, size))
        {
            if (!live.DragonProbePending && (_clock >= live.NextDragonProbe || live.DragonBlockedFor == 0 || live.DragonProbeClear))
            {
                live.DragonProbeClear = false;
                live.NextDragonProbe = _clock + DragonProbeInterval;
            }
            WaitForRoom();
            return;
        }

        live.DragonBlockedFor = 0;
        var diff = AngleDelta(live.Yaw, goYaw);
        var maxTurn = DragonHome.TurnRate * seconds;
        var stepTurn = Math.Clamp(diff, -maxTurn, maxTurn);
        var nextYaw = WrapYaw(live.Yaw + stepTurn);

        // Movement follows the checked heading. Do not cut a corner while still turning.
        if (Math.Abs(diff) > maxTurn)
        {
            var clip = diff < 0 ? "turn_left" : "turn_right";
            _host.MoveDragon(live.Body, nextYaw, 0, diff < 0 ? -1 : 1, pose, HomePosture.Standing, clip);
            return;
        }

        if (live.DragonDetour != 0 && _clock + seconds >= live.NextDragonProbe) live.DragonDetour = 0;
        var speed = Math.Min(DragonHome.WalkSpeed * size, dist / Math.Max(seconds, 0.05));
        var turnParam = Math.Clamp(diff / DragonHome.TurnInPlaceFrom, -1, 1);
        _host.MoveDragon(live.Body, nextYaw, speed, turnParam, pose, HomePosture.Standing, "walk");

        void WaitForRoom()
        {
            live.DragonBlockedFor += seconds;
            var patience = live.Routine == HomeRoutine.ReturningToBed ? 4 * DragonHome.BlockedTimeout : DragonHome.BlockedTimeout;
            if (live.DragonBlockedFor >= patience) live.DragonWalkStuck = true;
            _host.MoveDragon(live.Body, live.Yaw, 0, 0, pose, HomePosture.Standing, "stand");
        }
    }

    private static double AngleDelta(double fromDeg, double toDeg)
    {
        var d = (toDeg - fromDeg) % 360.0;
        if (d > 180.0) d -= 360.0;
        if (d < -180.0) d += 360.0;
        return d;
    }

    private static double WrapYaw(double deg)
    {
        deg %= 360.0;
        return deg < 0 ? deg + 360.0 : deg;
    }

    private bool CanPlay(Mount mount, string clip) =>
        (mount.Home is null || mount.Home.HasClip(clip)) && _host.StateIdOf(mount, clip) is not null;

    private bool CanPlay(LiveHomeBody live, string clip) =>
        live.IsDragon ? (DragonClipsWired ?? DragonHome.Wired).Contains(clip) : CanPlay(live.Mount, clip);

    private static double ClipDurationOf(LiveHomeBody live, string clip) =>
        live.IsDragon ? DragonHome.DurationOf(clip) : live.Mount.Home?.DurationOf(clip) ?? 0;

    private void EnqueueIfAvailable(LiveHomeBody live, string clip, HomeClipRole role = HomeClipRole.Transition)
    {
        if (!CanPlay(live, clip)) return;
        var sec = ClipDurationOf(live, clip);
        if (sec > 0) live.PendingClips.Enqueue(new(clip, sec, role));
    }

    private bool EnqueueBeforeLie(LiveHomeBody live)
    {
        if (live.IsDragon || live.Mount.Home?.BeforeLie is not { Count: > 0 } steps) return false;
        // The first clip enters the pose the special descent starts in. Without
        // either end of the sequence, take the ordinary route from idle.
        if (live.Mount.Home.BeforeLieDown is { } down && (!CanPlay(live, steps[0].Clip) || !CanPlay(live, down))) return false;
        var added = false;
        foreach (var step in steps)
        {
            if (!CanPlay(live, step.Clip)) continue;
            var sec = ClipDurationOf(live, step.Clip);
            if (sec <= 0) continue;
            var count = PickPreLieLoops(live, step);
            for (var i = 0; i < count; i++)
            {
                live.PendingClips.Enqueue(new(step.Clip, sec, HomeClipRole.PreLie, step.NoCut));
                added = true;
            }
        }
        return added;
    }

    private string DownClipAfterRitual(LiveHomeBody live) =>
        !live.IsDragon && live.Mount.Home?.BeforeLieDown is { } down && CanPlay(live, down) ? down : "bed_down";

    private static bool IsDownClip(LiveHomeBody live, string? clip) =>
        clip == "bed_down" || (!live.IsDragon && clip is not null && clip == live.Mount.Home?.BeforeLieDown);

    private static int PickPreLieLoops(LiveHomeBody live, PreLieStep step)
    {
        if (step.MaxLoops <= step.MinLoops) return step.MinLoops;
        var span = step.MaxLoops - step.MinLoops + 1;
        int chosen;
        if (live.LastPreLieLoops.TryGetValue(step.Clip, out var prev) && prev >= step.MinLoops && prev <= step.MaxLoops && span > 1)
        {
            var idx = (int)(live.Dice.Next() % (ulong)(span - 1));
            chosen = step.MinLoops + idx;
            if (chosen >= prev) chosen++;
        }
        else
        {
            chosen = step.MinLoops + (int)(live.Dice.Next() % (ulong)span);
        }
        live.LastPreLieLoops[step.Clip] = chosen;
        return chosen;
    }

    private void TryStartRestAct(LiveHomeBody live, bool canLie)
    {
        if (live.IsDragon || live.Mount.Home?.WhileResting is not { Count: > 0 } acts) return;
        if (live.NextRestActAt <= 0)
        {
            var first = acts[0];
            live.NextRestActAt = _clock + live.Dice.Between(first.MinEvery, first.MaxEvery);
            return;
        }
        if (!canLie || live.Posture != HomePosture.BedRest || live.IsTransitioning || _clock < live.NextRestActAt) return;
        List<RestActStep> ready = [];
        foreach (var act in acts)
            if (CanPlay(live, act.Clip) && ClipDurationOf(live, act.Clip) > 0) ready.Add(act);
        if (ready.Count == 0)
        {
            var first = acts[0];
            live.NextRestActAt = _clock + live.Dice.Between(first.MinEvery, first.MaxEvery);
            return;
        }
        var chosen = ready.Count == 1 ? ready[0] : ready[(int)(live.Dice.Next() % (ulong)ready.Count)];
        var sec = ClipDurationOf(live, chosen.Clip);
        live.PendingClips.Enqueue(new(chosen.Clip, sec, HomeClipRole.RestAct));
        live.NextRestActAt = _clock + live.Dice.Between(chosen.MinEvery, chosen.MaxEvery);
        live.Timer = Math.Max(live.Timer, sec + 1.0);
    }

    private void AbortTroughWalk(LiveHomeBody live, bool atBed, bool canLie, double dragonSize = 1.0)
    {
        if (!atBed) WalkBackToBed(live, dragonSize);
        else SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(4.0, 10.0), canLie);
    }

    private void TransitionPosture(LiveHomeBody live, HomePosture target, bool quick = false)
    {
        var current = live.Posture;
        if (current == target) return;

        // Pre-lie clips (e.g. circling and kneading while still on its feet):
        // - Deepening into BedRest/BedSleep/BedFlat keeps the ritual running and appends only the tail after bed_down.
        // - Leaving for Standing or another non-lying posture finishes the current loop cleanly and drops the rest of the lie-down chain.
        if (live.ActiveClip is not null && live.ActiveRole == HomeClipRole.PreLie)
        {
            if (target is HomePosture.BedRest or HomePosture.BedSleep or HomePosture.BedFlat)
            {
                var downClip = DownClipAfterRitual(live);
                List<QueuedHomeClip> kept = [];
                while (live.PendingClips.Count > 0)
                {
                    var item = live.PendingClips.Dequeue();
                    if (item.Role == HomeClipRole.PreLie || item.Clip == downClip) kept.Add(item);
                }
                foreach (var item in kept) live.PendingClips.Enqueue(item);
                if (!kept.Exists(i => i.Clip == downClip)) EnqueueIfAvailable(live, downClip);
                if (target is HomePosture.BedSleep or HomePosture.BedFlat) EnqueueIfAvailable(live, "bed_drop");
                if (target == HomePosture.BedFlat) EnqueueIfAvailable(live, "bed_flat_in");
                live.Posture = target;
                return;
            }
            live.PendingClips.Clear();
            switch (target)
            {
                case HomePosture.Napping:
                    if (CanPlay(live, "nap")) EnqueueIfAvailable(live, "nap_in");
                    break;
                case HomePosture.Drinking:
                    EnqueueIfAvailable(live, "drink_in");
                    break;
                case HomePosture.Eating:
                    EnqueueIfAvailable(live, "eat_trough_in");
                    break;
            }
            live.Posture = target;
            return;
        }

        // Occasional rest act out of bed_rest and back: quick wakes or armor changes cancel immediately; calm transitions follow after it finishes.
        if (live.ActiveClip is not null && live.ActiveRole == HomeClipRole.RestAct)
        {
            live.PendingClips.Clear();
            if (!quick && target is HomePosture.BedSleep or HomePosture.Standing)
            {
                if (target == HomePosture.BedSleep) EnqueueIfAvailable(live, "bed_drop");
                else EnqueueIfAvailable(live, "bed_up");
                live.Posture = target;
                return;
            }
            live.ActiveClip = null;
            live.ActiveRole = HomeClipRole.Transition;
            live.ActiveNoCut = false;
            live.ActiveClipLeft = 0;
            current = HomePosture.BedRest;
        }
        else
        {
            live.PendingClips.Clear();
        }

        // Already lying down and deepening to sleep/flat: let bed_down / before_lie_down finish smoothly and append only the deeper transitions.
        if (IsDownClip(live, live.ActiveClip) && target is HomePosture.BedRest or HomePosture.BedSleep or HomePosture.BedFlat)
        {
            if (target is HomePosture.BedSleep or HomePosture.BedFlat) EnqueueIfAvailable(live, "bed_drop");
            if (target == HomePosture.BedFlat) EnqueueIfAvailable(live, "bed_flat_in");
            live.Posture = target;
            return;
        }

        // If an entering-deeper transition clip is still running (e.g., armor toggled on or player walked up mid-lie-down),
        // cancel it and transition from the posture already reached instead of finishing into the ground.
        if (IsDownClip(live, live.ActiveClip))
        {
            live.ActiveClip = null;
            live.ActiveRole = HomeClipRole.Transition;
            live.ActiveNoCut = false;
            live.ActiveClipLeft = 0;
            current = HomePosture.Standing;
        }
        else switch (live.ActiveClip)
        {
            case "bed_flat_out":
            case "bed_wake":
                // The pending chain may have promised sleep or standing, but
                // either of these exits finishes on the chest in bed_rest.
                current = HomePosture.BedRest;
                break;
            case "nap_in":
            case "drink_in":
            case "eat_trough_in":
                live.ActiveClip = null;
                live.ActiveRole = HomeClipRole.Transition;
                live.ActiveNoCut = false;
                live.ActiveClipLeft = 0;
                current = HomePosture.Standing;
                break;
            case "bed_drop":
                live.ActiveClip = null;
                live.ActiveRole = HomeClipRole.Transition;
                live.ActiveNoCut = false;
                live.ActiveClipLeft = 0;
                current = HomePosture.BedRest;
                break;
            case "bed_flat_in":
                live.ActiveClip = null;
                live.ActiveRole = HomeClipRole.Transition;
                live.ActiveNoCut = false;
                live.ActiveClipLeft = 0;
                current = HomePosture.BedSleep;
                break;
        }
        if (current == target)
        {
            live.Posture = target;
            return;
        }

        // Direct transitions between lying states without getting up (per ART-HANDOVER.md).
        if (current == HomePosture.BedRest && target == HomePosture.BedSleep)
        {
            EnqueueIfAvailable(live, "bed_drop");
            live.Posture = target;
            return;
        }
        if (current == HomePosture.BedSleep && target == HomePosture.BedFlat)
        {
            EnqueueIfAvailable(live, "bed_flat_in");
            live.Posture = target;
            return;
        }
        if (current == HomePosture.BedSleep && target == HomePosture.BedRest)
        {
            EnqueueIfAvailable(live, "bed_wake");
            live.Posture = target;
            return;
        }
        if (current == HomePosture.BedFlat && target == HomePosture.BedRest)
        {
            EnqueueIfAvailable(live, "bed_flat_out");
            live.Posture = target;
            return;
        }
        if (current == HomePosture.BedFlat && target == HomePosture.BedSleep)
        {
            EnqueueIfAvailable(live, "bed_flat_out");
            EnqueueIfAvailable(live, "bed_drop");
            live.Posture = target;
            return;
        }

        // Exit current posture back to Standing.
        var upClip = quick && CanPlay(live, "bed_up_quick") ? "bed_up_quick" : "bed_up";
        switch (current)
        {
            case HomePosture.BedFlat:
                EnqueueIfAvailable(live, "bed_flat_out");
                EnqueueIfAvailable(live, upClip);
                break;
            case HomePosture.BedSleep:
                EnqueueIfAvailable(live, "bed_wake");
                EnqueueIfAvailable(live, upClip);
                break;
            case HomePosture.BedRest:
                EnqueueIfAvailable(live, upClip);
                break;
            case HomePosture.Napping:
                if (CanPlay(live, "nap")) EnqueueIfAvailable(live, "nap_out");
                break;
            case HomePosture.Drinking:
                EnqueueIfAvailable(live, "drink_out");
                break;
            case HomePosture.Eating:
                EnqueueIfAvailable(live, "eat_trough_out");
                break;
        }

        // Enter target posture from Standing.
        switch (target)
        {
            case HomePosture.Napping:
                if (CanPlay(live, "nap")) EnqueueIfAvailable(live, "nap_in");
                break;
            case HomePosture.BedRest:
                EnqueueIfAvailable(live, EnqueueBeforeLie(live) ? DownClipAfterRitual(live) : "bed_down");
                break;
            case HomePosture.BedSleep:
                EnqueueIfAvailable(live, EnqueueBeforeLie(live) ? DownClipAfterRitual(live) : "bed_down");
                EnqueueIfAvailable(live, "bed_drop");
                break;
            case HomePosture.BedFlat:
                EnqueueIfAvailable(live, EnqueueBeforeLie(live) ? DownClipAfterRitual(live) : "bed_down");
                EnqueueIfAvailable(live, "bed_drop");
                EnqueueIfAvailable(live, "bed_flat_in");
                break;
            case HomePosture.Drinking:
                EnqueueIfAvailable(live, "drink_in");
                break;
            case HomePosture.Eating:
                EnqueueIfAvailable(live, "eat_trough_in");
                break;
        }

        live.Posture = target;
    }

    private void AdvanceClipQueue(LiveHomeBody live, double seconds)
    {
        var remaining = seconds;
        while (true)
        {
            if (live.ActiveClip is not null)
            {
                if (remaining <= 0) return;
                if (live.ActiveClipLeft > remaining)
                {
                    live.ActiveClipLeft -= remaining;
                    return;
                }
                remaining -= live.ActiveClipLeft;
                if (live.ActiveClip == "bed_up" && live.Routine is HomeRoutine.YardSoloAct or HomeRoutine.MeetingAct)
                    live.Posture = HomePosture.Standing;
                live.ActiveClip = null;
                live.ActiveRole = HomeClipRole.Transition;
                live.ActiveNoCut = false;
                live.ActiveClipLeft = 0;
            }
            if (live.PendingClips.Count == 0) return;
            var next = live.PendingClips.Dequeue();
            live.ActiveClip = next.Clip;
            live.ActiveRole = next.Role;
            live.ActiveNoCut = next.NoCut;
            live.ActiveClipLeft = next.Seconds > 0 ? next.Seconds : 0.1;
        }
    }

    private static double PendingDuration(LiveHomeBody live)
    {
        var total = live.ActiveClipLeft;
        foreach (var clip in live.PendingClips)
            total += clip.Seconds;
        return total;
    }

    private static string? DragonClipFor(LiveHomeBody live, bool canLie)
    {
        if (live.ActiveClip is { } active) return active;
        return live.Posture switch
        {
            HomePosture.BedSleep when canLie => "bed_sleep",
            HomePosture.BedRest when canLie => "bed_rest",
            HomePosture.Drinking => "drink",
            HomePosture.Eating => "eat_trough",
            _ => "stand",
        };
    }

    private bool StillInReach(LiveHomeBody live) =>
        _places.Find(live.TargetTrough) is { } trough && trough.LiveEntity == live.TargetTroughEntity &&
        trough.Position.DistanceTo(live.Place.Position) <= Math.Clamp(_host.Rules.CareTroughReachMeters, 4, 48);

    private bool StartTroughFeed(LiveHomeBody live, CareRecord? care)
    {
        if (care is null || care.HasRunAway || live.TargetTroughEntity.IsNone ||
            !care.ToNeeds().WantsTroughFood(_host.Rules.Care) || !StillInReach(live))
        {
            live.TroughCooldownUntil = _clock + TroughRetryCooldown;
            return false;
        }
        var foods = CareTicker.FoodListOf(live.Mount, live.IsDragon);
        if (care.TakingMeal || !_host.CanTakeFeed(live.TargetTroughEntity, foods))
        {
            // The last portion may have gone to another visitor during the walk.
            live.TroughCooldownUntil = _clock + ScanEvery;
            return false;
        }
        live.TroughCooldownUntil = _clock + TroughRetryCooldown;
        care.TakingMeal = true;
        var trough = live.TargetTroughEntity;
        var epoch = _epoch;
        _ = TakeAsync();
        return true;

        async Task TakeAsync()
        {
            try
            {
                var worth = await _host.TakeFeedFromTrough(trough, foods);
                if (epoch != _epoch || worth is not { } w || care.HasRunAway) return;
                var needs = care.ToNeeds();
                needs.Feed(w);
                care.Apply(needs);
                _host.NotifyChanged(live.Owner);
            }
            finally
            {
                care.TakingMeal = false;
            }
        }
    }

    private bool ApplyDrink(LiveHomeBody live, CareRecord? care)
    {
        live.TroughCooldownUntil = _clock + TroughRetryCooldown;
        if (care is null || care.HasRunAway || !StillInReach(live)) return false;
        var needs = care.ToNeeds();
        if (!needs.WantsTroughWater(_host.Rules.Care)) return false;
        needs.Drink();
        care.Apply(needs);
        _host.NotifyChanged(live.Owner);
        return true;
    }

    /// <summary>
    /// Computes the standing/lying origin on a bed. On a Straw Bed / Wide Straw Bed, each animal's <see cref="HomeSpecs.BedBack"/>
    /// shifts its origin behind the bed's middle along the bed's yaw so the sleeping muzzle stays on the bed (ART-HANDOVER.md).
    /// </summary>
    internal static WorldPosition BedRestPoint(PlaceEntry place, Mount mount)
    {
        if (place.IsDragon || place.Kind is not (StablePieceKind.StrawBed or StablePieceKind.WideStrawBed)) return place.Position;
        var back = mount.Home?.BedBack ?? 0.0;
        if (back <= 0) return place.Position;
        var rad = place.Yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        return new WorldPosition(place.Position.X - sin * back, place.Position.Y, place.Position.Z - cos * back);
    }

    /// <summary>
    /// Computes the standing point beside a trough (aligned along local X; animal stands on the +Z or -Z side closer
    /// to its bed, offset by ±0.55 m along X so two animals can share one side — matches ART-HANDOVER.md).
    /// </summary>
    internal static WorldPosition StandPointBesideTrough(PlaceEntry trough, WorldPosition from, int slotSide, double standDistance = TroughStandDistance)
    {
        var rad = trough.Yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        // Local +X = (cos, -sin), local +Z = (sin, cos)
        var dx = from.X - trough.Position.X;
        var dz = from.Z - trough.Position.Z;
        var zSign = dx * sin + dz * cos >= 0 ? 1.0 : -1.0;
        var lx = slotSide * TroughSideOffset;
        var lz = zSign * standDistance;
        return new WorldPosition(
            trough.Position.X + lx * cos + lz * sin,
            trough.Position.Y,
            trough.Position.Z - lx * sin + lz * cos);
    }

    private uint? OverrideClipFor(LiveHomeBody live, bool canLie)
    {
        var mount = live.Mount;
        var fallback = mount.Home?.DeepRestFallback;
        return live.Posture switch
        {
            HomePosture.BedFlat when canLie && live.ShownArmor is null =>
                FirstPlayable(mount, "bed_flat", "bed_sleep", "bed_rest"),
            HomePosture.BedSleep when canLie =>
                FirstPlayable(mount, "bed_sleep", "bed_rest", "nap", fallback),
            HomePosture.BedRest when canLie =>
                FirstPlayable(mount, "bed_rest", "nap", "bed_sleep", fallback),
            HomePosture.Napping or HomePosture.BedRest or HomePosture.BedSleep or HomePosture.BedFlat =>
                FirstPlayable(mount, "nap", fallback),
            HomePosture.Drinking => FirstPlayable(mount, "drink"),
            HomePosture.Eating => FirstPlayable(mount, "eat_trough"),
            _ => null,
        };
    }

    private uint? FirstPlayable(Mount mount, params ReadOnlySpan<string?> names)
    {
        foreach (var clip in names)
        {
            if (clip is null) continue;
            // Fallback clips like sit_watch live outside parts.home.clips, so allow deep_rest_fallback directly through StateIdOf.
            if (clip == mount.Home?.DeepRestFallback)
            {
                if (_host.StateIdOf(mount, clip) is { } fb) return fb;
                continue;
            }
            if (CanPlay(mount, clip) && _host.StateIdOf(mount, clip) is { } id) return id;
        }
        return null;
    }

    private static HomeBodyPose PoseFor(HomeRoutine routine, bool canLie) => routine switch
    {
        HomeRoutine.Looking => HomeBodyPose.Look,
        HomeRoutine.Grazing => HomeBodyPose.Graze,
        HomeRoutine.EatingAtTrough or HomeRoutine.EatingAtPlace => HomeBodyPose.Eat,
        HomeRoutine.DrinkingAtTrough or HomeRoutine.DrinkingAtPlace => HomeBodyPose.Drink,
        HomeRoutine.Napping or HomeRoutine.SunResting => HomeBodyPose.Nap,
        HomeRoutine.Sleeping => canLie ? HomeBodyPose.Sleep : HomeBodyPose.Nap,
        _ => HomeBodyPose.Stand,
    };

    private static bool OnSameLevel(WorldPosition a, WorldPosition b) => Math.Abs(a.Y - b.Y) <= SameLevelHeight;

    private static double NearestPlayer(WorldPosition at, IReadOnlyList<WorldPosition> players)
    {
        var best = double.MaxValue;
        for (var i = 0; i < players.Count; i++)
        {
            if (!OnSameLevel(at, players[i])) continue;
            var d = at.DistanceTo(players[i]);
            if (d < best) best = d;
        }
        return best;
    }

    private static double NearestFlat(WorldPosition at, IReadOnlyList<WorldPosition> players)
    {
        var best = double.MaxValue;
        var f = Flat.Of(at);
        for (var i = 0; i < players.Count; i++)
        {
            var d = f.To(Flat.Of(players[i]));
            if (d < best) best = d;
        }
        return best;
    }

    private static ulong SeedOf(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes);
        var a = BitConverter.ToUInt64(bytes[..8]);
        var b = BitConverter.ToUInt64(bytes[8..]);
        return WildDice.Mix(a ^ b, 0x57AB1E_CA2EUL);
    }
}
