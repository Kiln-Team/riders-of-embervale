// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Kiln 33.42 adapter for <see cref="FeedTroughFills"/>: places and removes the non-dropping filling prop inside filled Feed Troughs.</summary>
internal sealed class LiveFeedTroughFills(LiveWorld world, LivePlaces places, LiveCare care, Logger log) : IFeedTroughFillHost
{
    // Kiln gives the filling no UsedItem, so it is Saved but never Placed.
    // Both the base scan and the local check must see it after a reload.
    internal static PropFilter FillFilter => PropFilter.Saved;

    private static readonly BuildOptions s_buildOptions = new()
    {
        Flags = BuildFlags.InBases,
        Journal = false,
        KeepFilledContainers = true,
        Label = "feed trough fill",
    };

    private FeedTroughFills? _fills;
    private bool _listening;

    internal FeedTroughFills Fills => _fills ??= new FeedTroughFills(places.Book, this);

    internal void Listen()
    {
        if (_listening) return;
        _listening = true;
        var fills = Fills;
        care.FeedTroughChanged = fills.OnTroughChanged;
        places.FillObserved = fills.OnFillJoined;

        try
        {
            Events.On<EntityJoinLevelEvent>(e => Guard(() =>
            {
                if (!StableBlocks.IsFeedTroughFillTemplate(e.TemplateName)) return;
                var tf = TransformOf(e.Entity);
                var pos = tf?.Position ?? e.Position;
                if (pos is null) return;
                fills.OnFillJoined(e.Entity, pos.Value, tf?.Rotation ?? Quaternion.Identity);
            }));

            Events.On<EntityLeaveLevelEvent>(e => Guard(() => fills.OnEntityLeft(e.Entity)));
        }
        catch (KilnUnavailableException e) { log.Debug($"Feed trough fill entity events unavailable: {e.Message}"); }

        try
        {
            Events.On<ContainerTransferEvent>(e => Guard(() =>
            {
                if (!e.From.IsNone) fills.OnTroughChanged(e.From);
                if (!e.To.IsNone) fills.OnTroughChanged(e.To);
            }));
        }
        catch (KilnUnavailableException e) { log.Debug($"Feed trough transfer events unavailable: {e.Message}"); }
    }

    internal void Tick(double seconds)
    {
        if (!Ready) return;
        Fills.Tick(seconds);
    }

    internal void Reset() => _fills?.Reset();

    // ------------------------------------------------------------------------------------------------ IFeedTroughFillHost

    public bool Ready => world.Ready;
    public bool CanEditProps => Capabilities.Is("kiln.build") && Build.Available;
    public IReadOnlyList<WorldPosition> PlayerPositions() => places.PlayerPositions();

    public bool? HasMountFood(EntityId trough)
    {
        if (trough.IsNone || !Capabilities.Is("kiln.items") || !Items.Available || !World.Available || !World.Exists(trough))
            return null;
        try
        {
            if (Items.Read(trough) is not { Initialized: true } inv) return null;
            for (var i = 0; i < inv.Slots.Count; i++)
            {
                var s = inv.Slots[i];
                if (s.Count > 0 && s.ItemEntity.IsNone && FeedTroughFills.IsMountFood(s.Item.Value))
                    return true;
            }
            return false;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    public (WorldPosition Position, Quaternion Rotation)? TransformOf(EntityId entity)
    {
        if (entity.IsNone) return null;
        if (Capabilities.Is("kiln.build") && Build.Available)
        {
            try
            {
                if (Build.Prop(entity) is { } prop) return (prop.Position, prop.Rotation);
            }
            catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { }
        }
        if (world.TransformOf(entity) is { } tf) return (tf.Position, tf.Rotation);
        return null;
    }

    public IReadOnlyList<ObservedFill>? FillsNear(WorldPosition at, double radius)
    {
        if (!Capabilities.Is("kiln.build") || !Build.Available || !Capabilities.Is("build.read")) return null;
        try
        {
            var min = new WorldPosition(at.X - radius, at.Y - radius, at.Z - radius);
            var max = new WorldPosition(at.X + radius, at.Y + radius, at.Z + radius);
            if (!Build.IsLoaded(Build.BoxBetween(min, max))) return null;
            List<ObservedFill> list = [];
            foreach (var prop in Build.Props(min, max, FillFilter))
            {
                if (!StableBlocks.IsFeedTroughFillTemplate(prop.TemplateName)) continue;
                if (prop.Position.DistanceTo(at) <= radius)
                    list.Add(new(prop.Entity, prop.Position, prop.Rotation));
            }
            return list;
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException)
        {
            return null;
        }
    }

    public bool? HasTroughNear(WorldPosition at, double radius)
    {
        if (!Capabilities.Is("kiln.build") || !Build.Available || !Capabilities.Is("build.read")) return null;
        try
        {
            var min = new WorldPosition(at.X - radius, at.Y - radius, at.Z - radius);
            var max = new WorldPosition(at.X + radius, at.Y + radius, at.Z + radius);
            if (!Build.IsLoaded(Build.BoxBetween(min, max))) return null;
            foreach (var prop in Build.Props(min, max, PropFilter.Placed))
            {
                if (StableBlocks.ByTemplate(prop.TemplateName) is { Kind: StablePieceKind.FeedTrough } &&
                    prop.Position.DistanceTo(at) <= radius)
                    return true;
            }
            return false;
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException)
        {
            return null;
        }
    }

    public EntityId PlaceFill(WorldPosition position, Quaternion rotation)
    {
        if (!Capabilities.Is("kiln.build") || !Build.Available) return EntityId.None;
        try
        {
            // itemId = uint.MaxValue -> gives nothing back and drops nothing if ever destroyed.
            return Build.PlaceProp(StableBlocks.FeedTroughFillTemplate, position, rotation, uint.MaxValue, s_buildOptions);
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException or ArgumentException)
        {
            log.Debug($"Feed trough fill placement failed: {e.Message}");
            return EntityId.None;
        }
    }

    public bool RemoveFill(EntityId fill)
    {
        if (fill.IsNone || !Capabilities.Is("kiln.build") || !Build.Available) return false;
        try
        {
            // Streaming can reuse the id. Never give the removal API a container.
            if (Build.Prop(fill) is not { } current) return !World.Exists(fill);
            if (!StableBlocks.IsFeedTroughFillTemplate(current.TemplateName)) return true;
            var res = Build.TryRemoveProp(fill, s_buildOptions);
            return res.Ok || res.Refusal == PropRemoveRefusal.NotFound;
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException or ArgumentException)
        {
            log.Debug($"Feed trough fill removal failed for {fill}: {e.Message}");
            return false;
        }
    }

    public void Warn(string message) => log.Warn(message);

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"Feed trough fill watch failed: {e.Message}"); }
    }
}
