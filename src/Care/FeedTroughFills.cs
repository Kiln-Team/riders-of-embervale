// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Live feed-trough filling prop observed in the world.</summary>
internal readonly record struct ObservedFill(EntityId Entity, WorldPosition Position, Quaternion Rotation);

/// <summary>What <see cref="FeedTroughFills"/> needs from the running game. Tests implement this without a server.</summary>
internal interface IFeedTroughFillHost
{
    bool Ready { get; }
    bool CanEditProps { get; }
    IReadOnlyList<WorldPosition> PlayerPositions();
    /// <summary>True if the trough holds any stackable mount/dragon food, false if not, null if unreadable/uninitialized.</summary>
    bool? HasMountFood(EntityId trough);
    (WorldPosition Position, Quaternion Rotation)? TransformOf(EntityId entity);
    /// <summary>The filling this is, as it stands in this step; null when it is none, or gone.</summary>
    ObservedFill? Fill(EntityId fill);
    /// <summary>Live filling props within <paramref name="radius"/> of <paramref name="at"/>, or null if the area is not loaded. To find them means to go over all there is in the world.</summary>
    IReadOnlyList<ObservedFill>? FillsNear(WorldPosition at, double radius);
    /// <summary>True if any Feed Trough container stands within <paramref name="radius"/> of <paramref name="at"/>, false if none, null if area is not loaded.</summary>
    bool? HasTroughNear(WorldPosition at, double radius);
    /// <summary>Places a non-dropping <c>feed-trough-fill</c> prop at exact <paramref name="position"/> and <paramref name="rotation"/> (<c>InBases</c>, no journal, <c>itemId = uint.MaxValue</c>). Returns <see cref="EntityId.None"/> if refused.</summary>
    EntityId PlaceFill(WorldPosition position, Quaternion rotation);
    /// <summary>Removes a <c>feed-trough-fill</c> prop (<c>InBases</c>, no journal).</summary>
    bool RemoveFill(EntityId fill);
    void Warn(string message);
}

/// <summary>
/// Manages the decorative hay-and-grain filling prop (<c>feed-trough-fill</c>) inside placed Feed Troughs.
/// The Feed Trough container itself is never replaced, moved or modified: its entity id and all player items stay
/// untouched for its entire life. While the trough holds any food a mount or dragon eats, exactly one filling prop sits
/// at the trough's exact position and rotation; when empty, or if the trough is dismantled/destroyed/moved, the filling
/// is removed. Orphaned or duplicate fillings after restarts/crashes are cleaned up, and placement refusals log once
/// without endless retries.
/// </summary>
internal sealed class FeedTroughFills
{
    internal const double CheckRadius = 90.0;
    internal const double ScanEvery = 2.0;
    internal const double MatchDistance = PositionTolerance;
    internal const double PositionTolerance = 0.05;
    internal const float RotationDotThreshold = 0.999f;
    internal const double JoinCheckDelay = 0.5;
    internal const double ChangeCheckDelay = 0.2;
    internal const double OrphanCheckDelay = 1.0;

    private sealed class TrackedFill(EntityId entity, WorldPosition position, Quaternion rotation, Guid placeId)
    {
        internal EntityId Entity { get; } = entity;
        internal WorldPosition Position { get; set; } = position;
        internal Quaternion Rotation { get; set; } = rotation;
        internal Guid PlaceId { get; set; } = placeId;
        internal int Rechecks { get; set; }
    }

    private static readonly Lazy<FrozenSet<uint>> s_allMountFoods = new(BuildMountFoodSet);

    private readonly PlaceBook _places;
    private readonly IFeedTroughFillHost _host;
    private readonly Dictionary<Guid, EntityId> _fillByPlace = [];
    private readonly Dictionary<EntityId, TrackedFill> _liveFills = [];
    private readonly Dictionary<EntityId, Guid> _troughPlaceByEntity = [];
    private readonly Dictionary<Guid, double> _dirtyAt = [];
    // Nothing has happened to these: it is only time to look again.
    private readonly HashSet<Guid> _routine = [];
    private readonly Dictionary<EntityId, double> _orphanCheckAt = [];
    private readonly HashSet<Guid> _placeFailed = [];
    private readonly Dictionary<Guid, bool> _lastHadFood = [];
    private readonly PriorityQueue<(Guid Place, EntityId Fill), double> _pending = new();
    private const int ChecksPerTick = 8;
    private double _clock, _nextScan;

    internal static FrozenSet<uint> AllMountFoods => s_allMountFoods.Value;

    internal FeedTroughFills(PlaceBook places, IFeedTroughFillHost host)
    {
        _places = places;
        _host = host;
        _places.FeedTroughJoined += OnTroughJoined;
        _places.PlaceLost += OnPlaceLost;
    }

    /// <summary>True when <paramref name="itemId"/> is a stackable food eaten by any mount or tamed dragon.</summary>
    internal static bool IsMountFood(uint itemId) => AllMountFoods.Contains(itemId);

    internal EntityId FillOf(Guid placeId) => _fillByPlace.GetValueOrDefault(placeId);

    internal void OnTroughJoined(PlaceEntry place)
    {
        if (place.Kind != StablePieceKind.FeedTrough) return;
        if (!place.LiveEntity.IsNone)
        {
            ForgetFill(place.LiveEntity);
            _troughPlaceByEntity[place.LiveEntity] = place.Id;
        }
        _placeFailed.Remove(place.Id);
        ScheduleDirty(place.Id, _clock + JoinCheckDelay);
    }

    internal void OnFillJoined(EntityId fill, WorldPosition pos, Quaternion rot)
    {
        if (fill.IsNone) return;
        if (_liveFills.TryGetValue(fill, out var existing))
        {
            existing.Position = pos;
            existing.Rotation = rot;
            return;
        }
        _liveFills[fill] = new TrackedFill(fill, pos, rot, Guid.Empty);
        ScheduleOrphan(fill, _clock + OrphanCheckDelay);
    }

    internal void OnEntityLeft(EntityId entity)
    {
        if (entity.IsNone) return;
        if (_liveFills.Remove(entity, out var fill))
        {
            _orphanCheckAt.Remove(entity);
            if (fill.PlaceId != Guid.Empty && _fillByPlace.TryGetValue(fill.PlaceId, out var bound) && bound == entity)
                _fillByPlace.Remove(fill.PlaceId);
            return;
        }
        if (_troughPlaceByEntity.Remove(entity, out var placeId))
        {
            // Schedule an immediate check on the next tick so a dismantled trough's filling disappears right away,
            // while a chunk unload that removes both entities in the same tick removes the fill from _liveFills first.
            if (_fillByPlace.TryGetValue(placeId, out var fillEntity) && _liveFills.ContainsKey(fillEntity))
                ScheduleOrphan(fillEntity, _clock);
        }
    }

    internal void OnTroughChanged(EntityId trough)
    {
        if (trough.IsNone || _places.FindByEntity(trough) is not { Kind: StablePieceKind.FeedTrough } place) return;
        ScheduleDirty(place.Id, _clock + ChangeCheckDelay);
    }

    internal void Reset()
    {
        _fillByPlace.Clear();
        _liveFills.Clear();
        _troughPlaceByEntity.Clear();
        _dirtyAt.Clear();
        _routine.Clear();
        _pending.Clear();
        _orphanCheckAt.Clear();
        _placeFailed.Clear();
        _lastHadFood.Clear();
        (_clock, _nextScan) = (0, 0);
    }

    internal void Tick(double seconds)
    {
        if (!_host.Ready || !double.IsFinite(seconds) || seconds <= 0) return;
        _clock += seconds;

        // Join, transfer and proximity events share the same queue. Bound both
        // expensive reads and stale entries left by a more urgent request.
        if (_clock >= _nextScan)
        {
            _nextScan = _clock + ScanEvery;
            foreach (var pos in _host.PlayerPositions())
                foreach (var entry in _places.PlacesNear(pos, CheckRadius))
                    if (entry.Kind == StablePieceKind.FeedTrough && !entry.LiveEntity.IsNone && !_dirtyAt.ContainsKey(entry.Id))
                    {
                        ScheduleDirty(entry.Id, _clock);
                        _routine.Add(entry.Id);
                    }
        }
        for (var i = 0; i < ChecksPerTick && _pending.TryPeek(out var work, out var due) && due <= _clock; i++)
        {
            _pending.Dequeue();
            if (!work.Fill.IsNone)
            {
                if (!_orphanCheckAt.TryGetValue(work.Fill, out var when) || when != due) continue;
                _orphanCheckAt.Remove(work.Fill);
                CheckFill(work.Fill);
            }
            else
            {
                if (!_dirtyAt.TryGetValue(work.Place, out var when) || when != due) continue;
                _dirtyAt.Remove(work.Place);
                var routine = _routine.Remove(work.Place);
                if (_places.Find(work.Place) is { Kind: StablePieceKind.FeedTrough } place)
                    ReconcileTrough(place, routine);
            }
        }
    }

    private void OnPlaceLost(PlaceEntry entry)
    {
        if (entry.Kind != StablePieceKind.FeedTrough) return;
        _dirtyAt.Remove(entry.Id);
        _routine.Remove(entry.Id);
        _placeFailed.Remove(entry.Id);
        _lastHadFood.Remove(entry.Id);
        // Another trough may already occupy the same place after a rebuild.
        if (_fillByPlace.Remove(entry.Id, out var bound)) ScheduleOrphan(bound, _clock);
        if (_host.FillsNear(entry.Position, MatchDistance) is { } nearby)
            foreach (var f in nearby)
            {
                OnFillJoined(f.Entity, f.Position, f.Rotation);
                ScheduleOrphan(f.Entity, _clock);
            }
    }

    /// <param name="routine">Nobody has said that anything changed here.</param>
    private void ReconcileTrough(PlaceEntry place, bool routine = false)
    {
        if (place.Kind != StablePieceKind.FeedTrough || place.LiveEntity.IsNone) return;
        _troughPlaceByEntity[place.LiveEntity] = place.Id;

        if (_host.HasMountFood(place.LiveEntity) is not { } hasFood) return;
        if (_host.TransformOf(place.LiveEntity) is not { } troughTf) return;
        if (routine && IsAsItWas(place, hasFood, troughTf.Position, troughTf.Rotation)) return;

        // Collect all live fillings associated with this trough (bound + nearby in the loaded tile).
        if (_host.FillsNear(troughTf.Position, MatchDistance) is not { } nearby) return;
        Dictionary<EntityId, ObservedFill> found = [];
        foreach (var f in nearby) found[f.Entity] = f;
        if (_fillByPlace.TryGetValue(place.Id, out var bound) && !bound.IsNone && !found.ContainsKey(bound))
        {
            // A previously bound ID alone does not prove this is a filling.
            // Query the old location only when the container actually moved.
            if (_liveFills.TryGetValue(bound, out var old) && old.Position.DistanceTo(troughTf.Position) > MatchDistance)
            {
                _fillByPlace.Remove(place.Id);
                ScheduleOrphan(bound, _clock);
            }
            else ForgetFill(bound);
        }

        if (!hasFood)
        {
            _placeFailed.Remove(place.Id);
            _lastHadFood[place.Id] = false;
            _fillByPlace.Remove(place.Id);
            foreach (var f in found.Values) RemoveFill(f.Entity);
            return;
        }

        if (_lastHadFood.TryGetValue(place.Id, out var hadBefore) && !hadBefore)
            _placeFailed.Remove(place.Id);
        _lastHadFood[place.Id] = true;

        // Keep at most one filling at the trough's exact position and rotation; remove duplicates or shifted fillings.
        ObservedFill? kept = null;
        foreach (var f in found.Values)
        {
            if (kept is null && SameTransform(f.Position, f.Rotation, troughTf.Position, troughTf.Rotation))
            {
                kept = f;
                continue;
            }
            RemoveFill(f.Entity);
        }

        if (kept is { } valid)
        {
            BindFill(place.Id, valid.Entity, valid.Position, valid.Rotation);
            _placeFailed.Remove(place.Id);
            return;
        }

        if (_placeFailed.Contains(place.Id) || !_host.CanEditProps) return;

        var placed = _host.PlaceFill(troughTf.Position, troughTf.Rotation);
        if (placed.IsNone)
        {
            _placeFailed.Add(place.Id);
            _host.Warn($"Feed trough filling could not be placed at ({troughTf.Position.X:0.#}, {troughTf.Position.Y:0.#}, {troughTf.Position.Z:0.#}); the trough works normally without it.");
            return;
        }
        BindFill(place.Id, placed, troughTf.Position, troughTf.Rotation);
    }

    /// <summary>As much food as the last time, its filling where it belongs, and no other known that lies here: every filling that comes into the world is told of (<see cref="OnFillJoined"/>). Then nobody has to look
    /// for more of them.</summary>
    private bool IsAsItWas(PlaceEntry place, bool hasFood, WorldPosition position, Quaternion rotation)
    {
        if (!_lastHadFood.TryGetValue(place.Id, out var had) || had != hasFood) return false;
        var bound = _fillByPlace.GetValueOrDefault(place.Id);
        foreach (var (entity, fill) in _liveFills)
            if (entity != bound && fill.Position.DistanceTo(position) <= MatchDistance) return false;
        if (bound.IsNone) return !hasFood || _placeFailed.Contains(place.Id);
        return hasFood && _host.Fill(bound) is { } stands && SameTransform(stands.Position, stands.Rotation, position, rotation);
    }

    private void CheckFill(EntityId fillEntity)
    {
        if (!_liveFills.TryGetValue(fillEntity, out var fill)) return;
        if (_host.TransformOf(fillEntity) is not { } liveTf)
        {
            ForgetFill(fillEntity);
            return;
        }
        fill.Position = liveTf.Position;
        fill.Rotation = liveTf.Rotation;

        // If a live Feed Trough in PlaceBook sits right here, let ReconcileTrough decide whether to adopt or remove it.
        PlaceEntry? matchingTrough = null;
        var bestDist = MatchDistance;
        foreach (var entry in _places.PlacesNear(fill.Position, MatchDistance))
        {
            if (entry.Kind != StablePieceKind.FeedTrough || entry.LiveEntity.IsNone) continue;
            if (_host.TransformOf(entry.LiveEntity) is not { } current) continue;
            var d = current.Position.DistanceTo(fill.Position);
            if (d <= bestDist) (matchingTrough, bestDist) = (entry, d);
        }
        if (matchingTrough is not null)
        {
            ReconcileTrough(matchingTrough);
            return;
        }

        // No Feed Trough in PlaceBook: verify against the loaded tile before removing so we never delete in an unloaded tile.
        var hasTrough = _host.HasTroughNear(fill.Position, MatchDistance);
        if (hasTrough is null)
        {
            ScheduleOrphan(fillEntity, _clock + ScanEvery);
            return;
        }
        if (hasTrough == true)
        {
            // A trough is physically present but hasn't joined PlaceBook yet; recheck a few times then stop polling.
            if (++fill.Rechecks <= 3) ScheduleOrphan(fillEntity, _clock + OrphanCheckDelay);
            return;
        }
        RemoveFill(fillEntity);
    }

    private void BindFill(Guid placeId, EntityId fillEntity, WorldPosition pos, Quaternion rot)
    {
        _fillByPlace[placeId] = fillEntity;
        _orphanCheckAt.Remove(fillEntity);
        if (_liveFills.TryGetValue(fillEntity, out var existing))
        {
            existing.Position = pos;
            existing.Rotation = rot;
            existing.PlaceId = placeId;
        }
        else
        {
            _liveFills[fillEntity] = new TrackedFill(fillEntity, pos, rot, placeId);
        }
    }

    private void RemoveFill(EntityId fillEntity)
    {
        if (fillEntity.IsNone) return;
        if (_places.FindByEntity(fillEntity) is not null || _host.CanEditProps && _host.RemoveFill(fillEntity))
            ForgetFill(fillEntity);
        else if (_liveFills.ContainsKey(fillEntity))
            ScheduleOrphan(fillEntity, _clock + ScanEvery);
    }

    private void ForgetFill(EntityId fillEntity)
    {
        _orphanCheckAt.Remove(fillEntity);
        if (_liveFills.Remove(fillEntity, out var fill) && fill.PlaceId != Guid.Empty &&
            _fillByPlace.TryGetValue(fill.PlaceId, out var bound) && bound == fillEntity)
            _fillByPlace.Remove(fill.PlaceId);
    }

    private void ScheduleDirty(Guid placeId, double at)
    {
        _routine.Remove(placeId);
        if (_dirtyAt.TryGetValue(placeId, out var prev) && prev <= at) return;
        _dirtyAt[placeId] = at;
        _pending.Enqueue((placeId, EntityId.None), at);
    }

    private void ScheduleOrphan(EntityId fill, double at)
    {
        if (_orphanCheckAt.TryGetValue(fill, out var prev) && prev <= at) return;
        _orphanCheckAt[fill] = at;
        _pending.Enqueue((Guid.Empty, fill), at);
    }

    private static bool SameTransform(WorldPosition aPos, Quaternion aRot, WorldPosition bPos, Quaternion bRot)
    {
        if (aPos.DistanceTo(bPos) > PositionTolerance) return false;
        var a = Quaternion.Normalize(aRot);
        var b = Quaternion.Normalize(bRot);
        return Math.Abs(Quaternion.Dot(a, b)) >= RotationDotThreshold;
    }

    private static FrozenSet<uint> BuildMountFoodSet()
    {
        HashSet<uint> ids = [];
        foreach (var mount in Mounts.All)
            if (mount.Wild?.Food is { } list)
                foreach (var (item, _) in list) ids.Add(item);
        foreach (var (item, _) in DragonFoods.All) ids.Add(item);
        return ids.ToFrozenSet();
    }
}
