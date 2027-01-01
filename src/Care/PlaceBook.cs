// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="PlaceBook"/> needs from the running game. Tests implement this without a server.</summary>
internal interface IPlaceHost
{
    bool Ready { get; }
    bool BasesReady { get; }
    HorseRules Rules { get; }
    StablePlacesRecord? Load();
    bool MayUseBase(EntityId player, WorldPosition at);
    (Guid BaseId, string Name)? BaseAt(WorldPosition at);
    /// <summary>True if a roof is above <paramref name="at"/>, false if open sky, null if chunk not loaded yet.</summary>
    bool? HasRoofOver(WorldPosition at);
    /// <summary>Placed stable props in the box, or null if the area could not be inspected right now (chunks unloaded or service unavailable).</summary>
    IReadOnlyList<ObservedProp>? PropsIn(WorldPosition min, WorldPosition max);
    /// <summary>The same for one kind of piece and a small box.</summary>
    IReadOnlyList<ObservedProp>? PropsOf(StablePieceKind kind, WorldPosition min, WorldPosition max) => PropsIn(min, max);
    /// <summary>The same for a large box, looked through beside the world's step. Null with <see cref="Looks"/>: the answer isn't there yet; ask for the same box in the next step.</summary>
    IReadOnlyList<ObservedProp>? PropsRound(WorldPosition min, WorldPosition max) => PropsIn(min, max);
    /// <summary>The box last asked for with <see cref="PropsRound"/> is still being looked through.</summary>
    bool Looks => false;
    IReadOnlyList<(Guid BaseId, string Name, WorldPosition Min, WorldPosition Max)> AllBases();
    IReadOnlyList<WorldPosition> PlayerPositions();
    CharacterKey CharacterOf(EntityId player);
    /// <summary>What its owner reads of a mount whose kind isn't known here just now; null for any other.</summary>
    StableReply? WhyAway(CharacterKey owner, Guid mountId) => null;
    EntityId PlayerOf(CharacterKey character);
    void ClearHorsePlace(CharacterKey owner, Guid mountId, bool isDragon);
    void SetHorsePlace(CharacterKey owner, Guid mountId, bool isDragon, Guid? placeId);
    void UpdatePlacePrompt(PlaceEntry place);
    void RemovePlacePrompt(EntityId entity);
    void OpenPlacesFor(EntityId player, Guid placeId);
    void Tell(EntityId player, StableReply reply);
    void NotifyChanged(CharacterKey owner);
    void Warn(string message);
}

/// <summary>
/// All stable places (beds, stalls, roosts) and troughs in one world: discovery, assignment, teardown, base removal,
/// backup-restore reconciliation, and spatial indexing. Every per-tick operation is bounded by nearby players or pending
/// verifications, never by the total number of places in the world.
/// </summary>
internal sealed class PlaceBook(IPlaceHost host)
{
    /// <summary>Coarse spatial grid cell size, metres.</summary>
    internal const double CellSize = 64.0;
    /// <summary>Two props of the same kind within this distance match the same saved place.</summary>
    internal const double MatchDistance = 0.6;
    /// <summary>When a prop despawns while a player is within this distance, verify whether it was torn down.</summary>
    internal const double TeardownPlayerRadius = 90.0;
    /// <summary>Seconds to wait after a prop leaves while a player is near before confirming teardown.</summary>
    internal const double TeardownVerifySeconds = 0.5;
    /// <summary>Seconds between roof checks for beds near an active player.</summary>
    internal const double RoofRecheckSeconds = 8.0;
    /// <summary>Seconds between checking if a player entered an unreconciled base.</summary>
    internal const double BaseScanEvery = 2.0;

    private readonly Dictionary<Guid, PlaceEntry> _byId = [];
    private readonly Dictionary<EntityId, PlaceEntry> _byEntity = [];
    private readonly Dictionary<(CharacterKey Owner, Guid MountId, bool IsDragon), PlaceEntry> _byMount = [];
    private readonly Dictionary<(int X, int Z), List<PlaceEntry>> _grid = [];
    private readonly Dictionary<Guid, double> _pendingTeardown = [];
    private readonly HashSet<Guid> _reconciledBases = [];

    private StablePlacesRecord? _record;
    private double _clock, _nextBaseScan;
    private bool _checkedOrphanBases;
    private int _nextVisitor;

    /// <summary>Raised when a place is removed (torn down or base gone) or reassigned so home bodies can despawn cleanly.</summary>
    internal event Action<PlaceEntry>? PlaceLost;
    /// <summary>Raised when a place's assignment or shelter changes.</summary>
    internal event Action<PlaceEntry>? PlaceChanged;
    /// <summary>Raised when a Feed Trough joins the loaded world (placement, chunk load, or restart).</summary>
    internal event Action<PlaceEntry>? FeedTroughJoined;

    internal int Count => _byId.Count;
    internal IReadOnlyCollection<PlaceEntry> All => _byId.Values;

    /// <summary>Loads world data lazily once the world is ready.</summary>
    internal bool EnsureLoaded()
    {
        if (_record is not null) return true;
        if (!host.Ready) return false;
        var loaded = host.Load();
        if (loaded is null) return false;
        _record = loaded;
        _record.Places ??= [];
        List<PlaceRecord> keep = [];
        foreach (var rec in _record.Places)
        {
            if (rec is null) continue;
            rec.Sanitize();
            if (StableBlocks.ByBlock(rec.Block) is not { } spec) continue;
            if (_byId.ContainsKey(rec.Id)) continue;
            if (spec.HasOwnRoof) rec.Sheltered = true;
            var entry = new PlaceEntry(rec, spec);
            // Enforce 1-to-1 mount-to-place uniqueness on load.
            if (entry.IsAssigned && _byMount.ContainsKey((entry.Owner, entry.MountId, entry.IsDragon)))
                rec.ClearAssignment();
            IndexAdd(entry);
            keep.Add(rec);
        }
        _record.Places = keep;
        return true;
    }

    internal void Reset()
    {
        foreach (var entry in _byId.Values)
            if (!entry.LiveEntity.IsNone) host.RemovePlacePrompt(entry.LiveEntity);
        _byId.Clear();
        _byEntity.Clear();
        _byMount.Clear();
        _grid.Clear();
        _pendingTeardown.Clear();
        _reconciledBases.Clear();
        _record = null;
        _nextVisitor = 0;
        _box = null;
        (_clock, _nextBaseScan, _checkedOrphanBases) = (0, 0, false);
    }

    // ----------------------------------------------------------------------------------------------- discovery & lifecycle

    /// <summary>A placed stable prop entered the loaded world (placed by a player or streamed in).</summary>
    internal PlaceEntry? OnPropJoined(EntityId entity, StablePieceKind kind, WorldPosition at, float yaw)
    {
        if (!EnsureLoaded() || entity.IsNone) return null;
        if (_byEntity.TryGetValue(entity, out var existing))
        {
            if (existing.Kind == kind && existing.Position.DistanceTo(at) <= MatchDistance)
                return existing;
            OnPropLeft(entity); // An entity id reused after streaming belongs to the new prop.
        }
        var spec = StableBlocks.Of(kind);
        var match = FindNearMatch(kind, at);
        var baseInfo = host.BaseAt(at);
        // The bounds of a merged base can include gaps outside every altar zone.
        if (baseInfo is null && host.BasesReady) return null;
        if (match is null)
        {
            var rec = new PlaceRecord
            {
                Id = Guid.NewGuid(),
                Block = spec.Block,
                X = at.X,
                Y = at.Y,
                Z = at.Z,
                Yaw = yaw,
                BaseId = baseInfo?.BaseId ?? Guid.Empty,
                BaseName = baseInfo?.Name ?? "",
                Sheltered = spec.HasOwnRoof,
            };
            _record!.Places.Add(rec);
            match = new PlaceEntry(rec, spec);
            IndexAdd(match);
        }
        else
        {
            _pendingTeardown.Remove(match.Id);
            match.Record.Yaw = yaw;
            if (baseInfo is { } info)
            {
                match.Record.BaseId = info.BaseId;
                match.Record.BaseName = info.Name;
            }
            if (spec.HasOwnRoof) match.Record.Sheltered = true;
        }

        match.LiveEntity = entity;
        _byEntity[entity] = match;
        RefreshRoof(match, force: true);
        if (spec.IsPlace) host.UpdatePlacePrompt(match);
        if (kind == StablePieceKind.FeedTrough) FeedTroughJoined?.Invoke(match);
        return match;
    }

    /// <summary>A placed stable prop left the loaded world (torn down or chunk streamed out).</summary>
    internal void OnPropLeft(EntityId entity)
    {
        if (!_byEntity.Remove(entity, out var entry)) return;
        entry.LiveEntity = EntityId.None;
        if (entry.Spec.IsPlace) host.RemovePlacePrompt(entity);
        // Only schedule teardown verification if a player is currently nearby (otherwise the chunk simply unloaded).
        if (AnyPlayerNear(entry.Position, TeardownPlayerRadius))
            _pendingTeardown[entry.Id] = _clock + TeardownVerifySeconds;
    }

    /// <summary>Bases changed (altars removed or overlapping bases merged/split).</summary>
    internal void OnBasesChanged()
    {
        if (!EnsureLoaded()) return;
        _reconciledBases.Clear();
        _checkedOrphanBases = false;
        // What is looked through now may be the area of before.
        _box = null;
        if (!host.BasesReady) return;
        // Kiln can keep the id while changing an altar's footprint. Recheck on this event, never per step.
        foreach (var entry in _byId.Values.ToArray()) Reanchor(entry);
        _checkedOrphanBases = true;
    }

    // Base ids alone are insufficient: a moved or split altar can leave part of its former area uncovered.
    private void Reanchor(PlaceEntry entry)
    {
        if (host.BaseAt(entry.Position) is { } other)
        {
            entry.Record.BaseId = other.BaseId;
            entry.Record.BaseName = other.Name;
        }
        else RemovePlace(entry, notifyOwner: true);
    }

    /// <summary>
    /// Reconciles one loaded base against its actual placed props: adds newly discovered pieces, rebinds live entities,
    /// and queues missing pieces for local verification after a backup restore or a teardown while the mod was off.
    /// </summary>
    internal void ReconcileBase(Guid baseId, string baseName, WorldPosition min, WorldPosition max, IReadOnlyList<ObservedProp> liveProps)
    {
        if (!EnsureLoaded()) return;
        ReconcileBox(min, max, liveProps);
        _reconciledBases.Add(baseId);
    }

    private void ReconcileBox(WorldPosition min, WorldPosition max, IReadOnlyList<ObservedProp> liveProps)
    {
        var center = new WorldPosition((min.X + max.X) / 2, (min.Y + max.Y) / 2, (min.Z + max.Z) / 2);
        var candidates = PlacesNear(center, FlatDistance(center, max) + 1);
        var seen = liveProps.Select(p => p.Entity).ToHashSet();
        foreach (var entry in candidates)
        {
            var at = entry.Position;
            if (at.X < min.X || at.X > max.X || at.Y < min.Y || at.Y > max.Y || at.Z < min.Z || at.Z > max.Z) continue;
            if (entry.LiveEntity.IsNone || seen.Contains(entry.LiveEntity)) continue;
            OnPropLeft(entry.LiveEntity);
        }
        foreach (var prop in liveProps)
            OnPropJoined(prop.Entity, prop.Kind, prop.Position, prop.Yaw);
    }

    /// <summary>
    /// O(nearby players + pending teardowns) tick: confirms teardowns, reconciles newly visited bases once, and updates
    /// roofs only for nearby unsheltered beds. Never loops over all places in the world.
    /// </summary>
    internal void Tick(double seconds)
    {
        if (!EnsureLoaded() || !double.IsFinite(seconds) || seconds <= 0) return;
        _clock += seconds;

        if (_pendingTeardown.Count > 0)
        {
            foreach (var (id, due) in _pendingTeardown.ToArray())
            {
                if (_clock < due) continue;
                _pendingTeardown.Remove(id);
                if (!_byId.TryGetValue(id, out var entry) || !entry.LiveEntity.IsNone) continue;
                // Confirm still absent right here while a player is nearby.
                if (!AnyPlayerNear(entry.Position, TeardownPlayerRadius)) continue;
                VerifyAbsent(entry);
                // Each is a look over all entities: one a step, and the others in the next ones.
                break;
            }
        }

        // The next base that a player stands at is looked through at once, as soon as this one is.
        if (_box is { } box && LooksThrough(box) && box.BaseId is not null) _nextBaseScan = _clock;
        if (_clock < _nextBaseScan) return;
        _nextBaseScan = _clock + BaseScanEvery;

        var players = host.PlayerPositions();
        if (players.Count == 0) return;

        // Wait for a player and the base service before deciding which saved places still have a base.
        if (!_checkedOrphanBases && host.BasesReady)
        {
            foreach (var entry in _byId.Values.ToArray()) Reanchor(entry);
            _checkedOrphanBases = true;
        }

        // Reconcile any base a player is standing close to that hasn't been checked this session yet.
        var bases = _box is null ? host.AllBases() : [];
        if (bases.Count > 0)
        {
            bool scannedBase = false;
            foreach (var b in bases)
            {
                if (_reconciledBases.Contains(b.BaseId)) continue;
                var center = new WorldPosition((b.Min.X + b.Max.X) * 0.5, (b.Min.Y + b.Max.Y) * 0.5, (b.Min.Z + b.Max.Z) * 0.5);
                var reach = Math.Sqrt(Math.Pow(b.Max.X - b.Min.X, 2) + Math.Pow(b.Max.Z - b.Min.Z, 2)) * 0.5 + 32.0;
                if (!players.Any(p => FlatDistance(p, center) <= reach)) continue;
                scannedBase |= LooksThrough(new(b.BaseId, b.Name, b.Min, b.Max));
                if (_box is not null) break;
            }

            // Kiln can place a prop after the initial base scan without a usable join event.
            // Revisit a single nearby box per interval, rotating through visitors. A missing
            // prop still goes through VerifyAbsent, so an unloaded tile cannot unlink a mount.
            if (!scannedBase && _box is null)
            {
                if (_nextVisitor >= players.Count) _nextVisitor = 0;
                var p = players[_nextVisitor++];
                const int radius = 18;
                var min = new WorldPosition(p.X - radius, p.Y - radius, p.Z - radius);
                var max = new WorldPosition(p.X + radius, p.Y + radius, p.Z + radius);
                if (bases.Any(b => b.Min.X <= max.X && b.Max.X >= min.X && b.Min.Y <= max.Y && b.Max.Y >= min.Y &&
                                   b.Min.Z <= max.Z && b.Max.Z >= min.Z))
                    LooksThrough(new(null, "", min, max));
            }
        }

        // Verify missing props and refresh roofs only around online players.
        HashSet<Guid> checkedHere = [];
        foreach (var pos in players)
        {
            foreach (var entry in PlacesNear(pos, TeardownPlayerRadius))
            {
                if (!checkedHere.Add(entry.Id)) continue;
                if (entry.LiveEntity.IsNone)
                {
                    _pendingTeardown.TryAdd(entry.Id, _clock + TeardownVerifySeconds);
                    continue;
                }
                if (!entry.Spec.IsPlace || entry.Spec.HasOwnRoof) continue;
                if (_clock - entry.RoofCheckedAt >= RoofRecheckSeconds) RefreshRoof(entry, force: false);
            }
        }
    }

    /// <summary>A box that is looked through: a whole base that was not yet checked, or with no base's id the surroundings of a player.</summary>
    private readonly record struct Box(Guid? BaseId, string Name, WorldPosition Min, WorldPosition Max);

    /// <summary>The one that is under way beside the step; asked for again in every step until its answer is there.</summary>
    private Box? _box;

    /// <returns>What stands in it is in the book now.</returns>
    private bool LooksThrough(Box box)
    {
        var props = host.PropsRound(box.Min, box.Max);
        _box = props is null && host.Looks ? box : null;
        if (props is null) return false;
        if (box.BaseId is { } id) ReconcileBase(id, box.Name, box.Min, box.Max, props);
        else ReconcileBox(box.Min, box.Max, props);
        return true;
    }

    // While a pack is absent its mount still owns its place. Its record stays untouched.
    private static bool MissingAnimal(PlaceEntry place) => place.IsAssigned && !place.IsDragon &&
        place.Record.MountCoat is { Length: > 0 } coat && Liveries.Find(coat) is null;

    // ----------------------------------------------------------------------------------------------- give / take / release

    /// <summary>Gives <paramref name="placeId"/> to one of <paramref name="player"/>'s mounts (or dragon).</summary>
    internal StableReply Assign(EntityId player, Guid placeId, Guid mountId, Mount? mount, bool isDragon, string? mountName, string? mountCoat, string? mountArmor, bool wanders = false)
    {
        if (!EnsureLoaded()) return StableReply.No("horse/not-ready");
        var owner = host.CharacterOf(player);
        if (owner.IsNone || owner.IsAccountOnly) return StableReply.No("horse/not-ready");
        if (mountId == Guid.Empty) return StableReply.No("stable/not-here");
        if (!_byId.TryGetValue(placeId, out var place) || !place.Spec.IsPlace) return StableReply.No("place/not-found");
        if (!host.MayUseBase(player, place.Position)) return StableReply.No("place/no-permission");

        if (isDragon)
        {
            if (!StableBlocks.FitsRoost(place.Kind)) return StableReply.No("place/needs-roost");
        }
        else
        {
            if (mount is null) return StableReply.No("stable/not-here");
            if (place.Spec.IsRoost) return StableReply.No("place/roost-only");
            if (!StableBlocks.Fits(place.Kind, mount)) return StableReply.No("place/too-small", TextKey.MountName(mountName, isDragon, mount)).On(mount);
        }

        // Another player's mount already lives here: never steal their bed.
        if (place.IsAssigned && place.Owner != owner)
            return StableReply.No("place/taken", place.Record.MountName is { Length: > 0 } other ? other : new TextKey("place/someone-mount"));

        if (MissingAnimal(place)) return host.WhyAway(place.Owner, place.MountId) ?? StableReply.No("stable/not-here");

        // Already assigned to this exact mount: refresh cached appearance and confirm.
        if (place.IsAssigned && place.Owner == owner && place.MountId == mountId && place.IsDragon == isDragon)
        {
            place.Record.MountName = mountName;
            place.Record.MountCoat = mountCoat;
            place.Record.MountArmor = mountArmor;
            place.Record.WandersAtHome = wanders;
            host.SetHorsePlace(owner, mountId, isDragon, place.Id);
            if (!place.LiveEntity.IsNone) host.UpdatePlacePrompt(place);
            return StableReply.Done("place/given", place.MountDisplayName, PlaceTitleKey(place.Kind)).On(mount);
        }

        // If the same player had another mount on this bed, free that mount's link first.
        if (place.IsAssigned && place.Owner == owner)
        {
            var prev = (place.Owner, place.MountId, place.IsDragon);
            _byMount.Remove(prev);
            place.Record.ClearAssignment();
            host.ClearHorsePlace(prev.Owner, prev.MountId, prev.IsDragon);
            PlaceChanged?.Invoke(place);
        }

        // If this mount already lived at a different place, vacate the old place first (strict 1-to-1).
        if (_byMount.TryGetValue((owner, mountId, isDragon), out var oldPlace) && oldPlace.Id != place.Id)
        {
            _byMount.Remove((owner, mountId, isDragon));
            oldPlace.Record.ClearAssignment();
            if (!oldPlace.LiveEntity.IsNone) host.UpdatePlacePrompt(oldPlace);
            PlaceChanged?.Invoke(oldPlace);
        }

        place.Record.Assign(owner, mountId, isDragon, mountName, mountCoat, mountArmor, wanders);
        _byMount[(owner, mountId, isDragon)] = place;
        host.SetHorsePlace(owner, mountId, isDragon, place.Id);
        RefreshRoof(place, force: true);
        if (!place.LiveEntity.IsNone) host.UpdatePlacePrompt(place);
        PlaceChanged?.Invoke(place);
        host.NotifyChanged(owner);
        return StableReply.Done("place/given", place.MountDisplayName, PlaceTitleKey(place.Kind)).On(mount);
    }

    /// <summary>Takes a mount off its place, leaving the place empty.</summary>
    internal StableReply Unassign(EntityId player, Guid placeId)
    {
        if (!EnsureLoaded()) return StableReply.No("horse/not-ready");
        var owner = host.CharacterOf(player);
        if (owner.IsNone || owner.IsAccountOnly) return StableReply.No("horse/not-ready");
        if (!_byId.TryGetValue(placeId, out var place) || !place.Spec.IsPlace) return StableReply.No("place/not-found");
        if (!place.IsAssigned) return StableReply.Done("place/already-empty");
        if (place.Owner != owner) return StableReply.No("place/taken", place.Record.MountName is { Length: > 0 } other ? other : new TextKey("place/someone-mount"));

        if (MissingAnimal(place)) return host.WhyAway(place.Owner, place.MountId) ?? StableReply.No("stable/not-here");
        var prev = (place.Owner, place.MountId, place.IsDragon);
        _byMount.Remove(prev);
        place.Record.ClearAssignment();
        host.ClearHorsePlace(prev.Owner, prev.MountId, prev.IsDragon);
        if (!place.LiveEntity.IsNone) host.UpdatePlacePrompt(place);
        PlaceChanged?.Invoke(place);
        host.NotifyChanged(owner);
        return StableReply.Done("place/emptied");
    }

    /// <summary>Called when a mount (or dragon) is freed: leaves its place empty.</summary>
    internal void ReleaseMount(CharacterKey owner, Guid mountId, bool isDragon)
    {
        if (!EnsureLoaded() || owner.IsNone || mountId == Guid.Empty) return;
        if (!_byMount.Remove((owner, mountId, isDragon), out var place)) return;
        place.Record.ClearAssignment();
        if (!place.LiveEntity.IsNone) host.UpdatePlacePrompt(place);
        PlaceChanged?.Invoke(place);
        host.NotifyChanged(owner);
    }

    /// <summary>Updates cached name, coat and armor on a mount's assigned place (after Rename / Dress / SetLivery).</summary>
    internal void SyncMount(CharacterKey owner, Guid mountId, bool isDragon, string? name, string? coat, string? armor)
    {
        if (!EnsureLoaded() || owner.IsNone || mountId == Guid.Empty) return;
        if (!_byMount.TryGetValue((owner, mountId, isDragon), out var place)) return;
        if (place.Record.MountName == name && place.Record.MountCoat == coat && place.Record.MountArmor == armor) return;
        place.Record.MountName = name;
        place.Record.MountCoat = coat;
        place.Record.MountArmor = armor;
        if (!place.LiveEntity.IsNone) host.UpdatePlacePrompt(place);
        PlaceChanged?.Invoke(place);
    }

    /// <summary>Syncs the per-mount home wandering choice onto its assigned place without despawning a live body.</summary>
    internal void SyncWanders(CharacterKey owner, Guid mountId, bool isDragon, bool wanders)
    {
        if (!EnsureLoaded() || owner.IsNone || mountId == Guid.Empty) return;
        if (!_byMount.TryGetValue((owner, mountId, isDragon), out var place)) return;
        if (place.Record.WandersAtHome == wanders) return;
        place.Record.WandersAtHome = wanders;
        host.NotifyChanged(owner);
    }

    /// <summary>Sets whether one of <paramref name="player"/>'s mounts may stroll around its place by day.</summary>
    internal StableReply SetWanders(EntityId player, Guid mountId, bool isDragon, bool wanders, Mount? mount = null, string? mountName = null)
    {
        if (!EnsureLoaded()) return StableReply.No("horse/not-ready");
        var owner = host.CharacterOf(player);
        if (owner.IsNone || owner.IsAccountOnly) return StableReply.No("horse/not-ready");
        if (mountId == Guid.Empty) return StableReply.No("stable/not-here");
        if (!host.Rules.MountsLiveAtTheirPlace || !host.Rules.MountsMayWanderAtHome)
            return StableReply.No("place/wander-off-server");
        if (!_byMount.TryGetValue((owner, mountId, isDragon), out var place))
            return StableReply.No("place/not-found");
        place.Record.WandersAtHome = wanders;
        host.NotifyChanged(owner);
        var who = TextKey.MountName(mountName ?? place.Record.MountName, isDragon, mount);
        return StableReply.Done(wanders ? "place/wander-on" : "place/wander-off", who).On(mount);
    }

    /// <summary>
    /// Bidirectional reconciliation for one owner's character save against world places.
    /// Heals any divergence from a crash between world save and character save, or from another player tearing down a bed while this owner was offline.
    /// </summary>
    internal void ReconcileOwner(CharacterKey owner, IReadOnlyList<(Guid Id, Guid? HomePlace, string? Name, string? Coat, string? Armor)> horses, (Guid Id, Guid? HomePlace, string? Name, string? Coat, string? Armor)? dragon)
    {
        ReconcileHorses(owner, horses);
        ReconcileDragon(owner, dragon);
    }

    internal void ReconcileHorses(CharacterKey owner, IReadOnlyList<(Guid Id, Guid? HomePlace, string? Name, string? Coat, string? Armor)> horses)
    {
        if (!EnsureLoaded() || owner.IsNone) return;
        foreach (var h in horses)
        {
            var home = PlaceOf(owner, h.Id, false)?.Id;
            if (h.HomePlace != home) host.SetHorsePlace(owner, h.Id, false, home);
            SyncMount(owner, h.Id, false, h.Name, h.Coat, h.Armor);
        }
        var horseIds = horses.Select(h => h.Id).ToHashSet();
        foreach (var entry in _byId.Values.Where(p => p.IsAssigned && !p.IsDragon && p.Owner == owner).ToArray())
        {
            if (horseIds.Contains(entry.MountId)) continue;
            _byMount.Remove((owner, entry.MountId, false));
            entry.Record.ClearAssignment();
            if (!entry.LiveEntity.IsNone) host.UpdatePlacePrompt(entry);
            PlaceChanged?.Invoke(entry);
        }
    }

    internal void ReconcileDragon(CharacterKey owner, (Guid Id, Guid? HomePlace, string? Name, string? Coat, string? Armor)? dragon)
    {
        if (!EnsureLoaded() || owner.IsNone) return;
        if (dragon is { } d)
        {
            var home = PlaceOf(owner, d.Id, true)?.Id;
            if (d.HomePlace != home) host.SetHorsePlace(owner, d.Id, true, home);
            SyncMount(owner, d.Id, true, d.Name, d.Coat, d.Armor);
        }
        var dragonId = dragon?.Id ?? Guid.Empty;
        foreach (var entry in _byId.Values.Where(p => p.IsAssigned && p.IsDragon && p.Owner == owner).ToArray())
        {
            if (dragonId != Guid.Empty && entry.MountId == dragonId) continue;
            _byMount.Remove((owner, entry.MountId, true));
            entry.Record.ClearAssignment();
            if (!entry.LiveEntity.IsNone) host.UpdatePlacePrompt(entry);
            PlaceChanged?.Invoke(entry);
        }
    }

    /// <summary>Player pressed the prompt on a bed/stall/roost.</summary>
    internal void OnPromptPressed(EntityId player, EntityId propEntity)
    {
        if (!EnsureLoaded() || !_byEntity.TryGetValue(propEntity, out var place) || !place.Spec.IsPlace) return;
        if (!host.MayUseBase(player, place.Position))
        {
            host.Tell(player, StableReply.No("place/no-permission"));
            return;
        }
        var owner = host.CharacterOf(player);
        if (place.IsAssigned && place.Owner != owner)
        {
            host.Tell(player, StableReply.No("place/taken", place.Record.MountName is { Length: > 0 } other ? other : new TextKey("place/someone-mount")));
            return;
        }
        host.OpenPlacesFor(player, place.Id);
    }

    // ---------------------------------------------------------------------------------------------------------- queries

    internal PlaceEntry? Find(Guid placeId) => EnsureLoaded() && _byId.TryGetValue(placeId, out var entry) ? entry : null;
    internal PlaceEntry? FindByEntity(EntityId entity) => _byEntity.GetValueOrDefault(entity);
    internal PlaceEntry? PlaceOf(CharacterKey owner, Guid mountId, bool isDragon) =>
        EnsureLoaded() && !owner.IsNone && mountId != Guid.Empty && _byMount.TryGetValue((owner, mountId, isDragon), out var entry) ? entry : null;

    /// <summary>All bed/stall/roost places visible to <paramref name="player"/> (their own assigned places + empty places in bases they can build in).</summary>
    internal IReadOnlyList<PlaceEntry> PlacesForPlayer(EntityId player)
    {
        if (!EnsureLoaded()) return [];
        var owner = host.CharacterOf(player);
        if (owner.IsNone || owner.IsAccountOnly) return [];
        return [.. _byId.Values
            .Where(p => p.Spec.IsPlace && ((p.IsAssigned && p.Owner == owner) || (!p.IsAssigned && host.MayUseBase(player, p.Position))))
            .OrderBy(p => p.BaseName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => (int)p.Kind)
            .ThenBy(p => p.Id)];
    }

    /// <summary>Spatial grid lookup: returns all places and troughs within <paramref name="radius"/> metres (horizontal).</summary>
    internal List<PlaceEntry> PlacesNear(WorldPosition at, double radius)
    {
        List<PlaceEntry> result = [];
        if (_byId.Count == 0 || radius < 0) return result;
        var minX = CellOf(at.X - radius);
        var maxX = CellOf(at.X + radius);
        var minZ = CellOf(at.Z - radius);
        var maxZ = CellOf(at.Z + radius);
        var r2 = radius * radius;
        for (var cx = minX; cx <= maxX; cx++)
            for (var cz = minZ; cz <= maxZ; cz++)
                if (_grid.TryGetValue((cx, cz), out var bucket))
                    foreach (var entry in bucket)
                        if (FlatDistanceSq(entry.Position, at) <= r2) result.Add(entry);
        return result;
    }

    /// <summary>Feed and water troughs within <paramref name="reach"/> metres (3D distance) of <paramref name="place"/>.</summary>
    internal (List<PlaceEntry> Feed, List<PlaceEntry> Water) TroughsNear(PlaceEntry place, double reach)
    {
        List<PlaceEntry> feed = [], water = [];
        foreach (var other in PlacesNear(place.Position, reach))
        {
            if (other.Position.DistanceTo(place.Position) > reach) continue;
            if (other.Kind == StablePieceKind.FeedTrough) feed.Add(other);
            else if (other.Kind == StablePieceKind.WaterTrough) water.Add(other);
        }
        feed.Sort((a, b) => a.Position.DistanceTo(place.Position).CompareTo(b.Position.DistanceTo(place.Position)));
        water.Sort((a, b) => a.Position.DistanceTo(place.Position).CompareTo(b.Position.DistanceTo(place.Position)));
        return (feed, water);
    }

    /// <summary>The i18n text key for a stable piece kind's display name.</summary>
    internal static TextKey PlaceTitleKey(StablePieceKind kind) => new(kind switch
    {
        StablePieceKind.StrawBed => "place/piece-straw-bed",
        StablePieceKind.WideStrawBed => "place/piece-wide-straw-bed",
        StablePieceKind.Stall => "place/piece-stall",
        StablePieceKind.Roost => "place/piece-roost",
        StablePieceKind.FeedTrough => "place/piece-feed-trough",
        _ => "place/piece-water-trough",
    });

    // -------------------------------------------------------------------------------------------------------- internals

    private void VerifyAbsent(PlaceEntry entry)
    {
        var at = entry.Position;
        var min = new WorldPosition(at.X - MatchDistance, at.Y - MatchDistance, at.Z - MatchDistance);
        var max = new WorldPosition(at.X + MatchDistance, at.Y + MatchDistance, at.Z + MatchDistance);
        if (host.PropsOf(entry.Kind, min, max) is not { } props) return;
        foreach (var prop in props)
            if (prop.Kind == entry.Kind && prop.Position.DistanceTo(at) <= MatchDistance)
                OnPropJoined(prop.Entity, prop.Kind, prop.Position, prop.Yaw);
        if (entry.LiveEntity.IsNone) RemovePlace(entry, notifyOwner: true);
    }

    private void RemovePlace(PlaceEntry entry, bool notifyOwner)
    {
        var wasAssigned = entry.IsAssigned;
        var owner = entry.Owner;
        var mountId = entry.MountId;
        var isDragon = entry.IsDragon;
        var mountName = wasAssigned ? entry.MountDisplayName : null;

        _pendingTeardown.Remove(entry.Id);
        if (!entry.LiveEntity.IsNone)
        {
            _byEntity.Remove(entry.LiveEntity);
            if (entry.Spec.IsPlace) host.RemovePlacePrompt(entry.LiveEntity);
            entry.LiveEntity = EntityId.None;
        }
        IndexRemove(entry);
        _record?.Places.Remove(entry.Record);

        if (wasAssigned)
        {
            entry.Record.ClearAssignment();
            host.ClearHorsePlace(owner, mountId, isDragon);
            if (notifyOwner && host.PlayerOf(owner) is { IsNone: false } player)
                host.Tell(player, StableReply.Done("place/lost", mountName));
            host.NotifyChanged(owner);
        }
        PlaceLost?.Invoke(entry);
    }

    private void RefreshRoof(PlaceEntry entry, bool force)
    {
        if (!entry.Spec.IsPlace) return;
        if (entry.Spec.HasOwnRoof)
        {
            entry.Record.Sheltered = true;
            return;
        }
        if (!force && _clock - entry.RoofCheckedAt < RoofRecheckSeconds) return;
        entry.RoofCheckedAt = _clock;
        if (host.HasRoofOver(entry.Position) is { } roof)
        {
            var changed = entry.Record.Sheltered != roof;
            entry.Record.Sheltered = roof;
            if (changed && entry.IsAssigned)
            {
                PlaceChanged?.Invoke(entry);
                host.NotifyChanged(entry.Owner);
            }
        }
    }

    private PlaceEntry? FindNearMatch(StablePieceKind kind, WorldPosition at)
    {
        PlaceEntry? best = null;
        var bestDist = MatchDistance;
        foreach (var entry in PlacesNear(at, MatchDistance))
        {
            if (entry.Kind != kind || !entry.LiveEntity.IsNone) continue;
            var d = entry.Position.DistanceTo(at);
            if (d <= bestDist) (best, bestDist) = (entry, d);
        }
        return best;
    }

    private bool AnyPlayerNear(WorldPosition at, double radius)
    {
        var r2 = radius * radius;
        foreach (var p in host.PlayerPositions())
            if (FlatDistanceSq(p, at) <= r2) return true;
        return false;
    }

    private void IndexAdd(PlaceEntry entry)
    {
        _byId[entry.Id] = entry;
        if (entry.IsAssigned) _byMount[(entry.Owner, entry.MountId, entry.IsDragon)] = entry;
        var cell = (CellOf(entry.Position.X), CellOf(entry.Position.Z));
        if (!_grid.TryGetValue(cell, out var bucket)) _grid[cell] = bucket = [];
        bucket.Add(entry);
    }

    private void IndexRemove(PlaceEntry entry)
    {
        _byId.Remove(entry.Id);
        if (entry.IsAssigned) _byMount.Remove((entry.Owner, entry.MountId, entry.IsDragon));
        var cell = (CellOf(entry.Position.X), CellOf(entry.Position.Z));
        if (_grid.TryGetValue(cell, out var bucket))
        {
            bucket.Remove(entry);
            if (bucket.Count == 0) _grid.Remove(cell);
        }
    }

    private static int CellOf(double coord) => (int)Math.Floor(coord / CellSize);
    private static double FlatDistanceSq(WorldPosition a, WorldPosition b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);
    private static double FlatDistance(WorldPosition a, WorldPosition b) => Math.Sqrt(FlatDistanceSq(a, b));
}
