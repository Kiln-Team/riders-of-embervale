// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Kiln 33.42 bridge for <see cref="PlaceBook"/>: world data, base scans, placed-prop events, roof queries and bed prompts.</summary>
internal sealed class LivePlaces(LiveWorld world, Prompts prompts, Logger log) : IPlaceHost
{
    private const double RoofCheckHeight = 14.0;
    private const double PromptReach = 4.0;

    internal PlaceBook Book => EnsureBook();
    internal Func<EntityId, DragonStall?>? DragonStallOf { get; set; }
    internal Action<EntityId, Guid>? OpenPlacesUi { get; set; }
    internal Action<EntityId, WorldPosition, Quaternion>? FillObserved { get; set; }

    private PlaceBook? _book;
    private bool _listening;

    internal PlaceBook EnsureBook() => _book ??= new PlaceBook(this);

    internal void Listen()
    {
        if (_listening) return;
        _listening = true;
        var book = EnsureBook();

        try
        {
            Events.On<EntityJoinLevelEvent>(e => Guard(() =>
            {
                if (StableBlocks.ByTemplate(e.TemplateName) is not { } spec) return;
                var pos = e.Position ?? world.PositionOf(e.Entity);
                if (pos is null) return;
                var yaw = world.TransformOf(e.Entity)?.YawDegrees ?? 0;
                book.OnPropJoined(e.Entity, spec.Kind, pos.Value, (float)yaw);
            }));

            Events.On<EntityLeaveLevelEvent>(e => Guard(() =>
            {
                book.OnPropLeft(e.Entity);
            }));
        }
        catch (KilnUnavailableException e) { log.Warn($"Placed stable pieces will not be watched on this server: {e.Message}"); }

        try
        {
            Events.On<BasesChangedEvent>(_ => Guard(book.OnBasesChanged));
        }
        catch (KilnUnavailableException e) { log.Warn($"Base changes will not update stable places: {e.Message}"); }
    }

    internal StableReply Assign(EntityId player, Guid placeId, Guid mountId, bool isDragon)
    {
        if (!Ready) return StableReply.No("horse/not-ready");
        if (isDragon)
        {
            if (DragonStallOf?.Invoke(player) is not { Chosen: { } dragon } || dragon.Id != mountId)
                return StableReply.No("stable/not-here");
            return EnsureBook().Assign(player, placeId, dragon.Id, null, isDragon: true, dragon.Name, dragon.Color, dragon.Armor, dragon.WandersAtHome);
        }
        var owner = world.CharacterOf(player);
        if (owner.IsNone || owner.IsAccountOnly) return StableReply.No("horse/not-ready");
        if (world.StableOf(owner).Find(mountId) is not { } horse) return StableReply.No("stable/not-here");
        if (HorseKeeper.Away(horse) is { } away) return away;
        return EnsureBook().Assign(player, placeId, horse.Id, Mounts.Of(horse.Coat), isDragon: false, horse.Name, horse.Coat, horse.Armor, horse.WandersAtHome);
    }

    internal StableReply Unassign(EntityId player, Guid placeId) => EnsureBook().Unassign(player, placeId);

    internal StableReply SetWanders(EntityId player, Guid mountId, bool isDragon, bool wanders)
    {
        if (!Ready) return StableReply.No("horse/not-ready");
        if (!Rules.MountsLiveAtTheirPlace || !Rules.MountsMayWanderAtHome)
            return StableReply.No("place/wander-off-server");
        if (isDragon)
        {
            if (DragonStallOf?.Invoke(player) is not { Chosen: { } dragon } || dragon.Id != mountId)
                return StableReply.No("stable/not-here");
            var reply = EnsureBook().SetWanders(player, dragon.Id, isDragon: true, wanders, null, dragon.Name);
            if (reply.Ok) dragon.WandersAtHome = wanders;
            return reply;
        }
        var owner = world.CharacterOf(player);
        if (owner.IsNone || owner.IsAccountOnly) return StableReply.No("horse/not-ready");
        if (world.StableOf(owner).Find(mountId) is not { } horse) return StableReply.No("stable/not-here");
        if (HorseKeeper.Away(horse) is { } away) return away;
        var mount = Mounts.Of(horse.Coat);
        var res = EnsureBook().SetWanders(player, horse.Id, isDragon: false, wanders, mount, horse.Name);
        if (res.Ok) horse.WandersAtHome = wanders;
        return res;
    }

    internal void ReconcileDragon(CharacterKey owner, DragonStall stall)
    {
        var chosen = stall.Chosen;
        EnsureBook().ReconcileDragon(owner, chosen is null ? null : (chosen.Id, chosen.HomePlace, chosen.Name, chosen.Color, chosen.Armor));
        if (chosen is not null) EnsureBook().SyncWanders(owner, chosen.Id, isDragon: true, chosen.WandersAtHome);
    }

    internal void Tick(double seconds)
    {
        if (!Ready) return;
        EnsureBook().Tick(seconds);
    }

    internal void Reset()
    {
        _search.Forget();
        Looks = false;
        _book?.Reset();
    }

    // -------------------------------------------------------------------------------------------------------- IPlaceHost

    public bool Ready => world.Ready;
    public bool BasesReady => Bases.Available;
    public HorseRules Rules => world.Rules;

    public StablePlacesRecord? Load()
    {
        try { return WorldData.Get<StablePlacesRecord>(StablePlacesRecord.Key); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Warn($"Saved stable places could not be read: {e.Message}");
            return null;
        }
    }

    public bool MayUseBase(EntityId player, WorldPosition at)
    {
        if (!Bases.MayBuildAvailable || !Capabilities.Is("kiln.players")) return false;
        try
        {
            if (Players.Find(player) is not { } p) return false;
            return Bases.At(at) is { } area && Bases.MayBuild(p, area).Allowed;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    public (Guid BaseId, string Name)? BaseAt(WorldPosition at)
    {
        if (!Bases.Available) return null;
        // Let the outer event/tick guard handle read failures. Only an actual "no base" may unlink a mount.
        return Bases.At(at) is { } b ? (b.Id.Value, b.DisplayName) : null;
    }

    public bool? HasRoofOver(WorldPosition at)
    {
        if (!Capabilities.Is("queries.voxel_ray")) return null;
        try
        {
            var from = at with { Y = at.Y + 0.5 };
            var to = at with { Y = at.Y + RoofCheckHeight };
            var hit = world.Look(from, to);
            if (!hit.Ok) return null;
            return hit.Hit is not null;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
    }

    private readonly PropSearch _search = new(Beside.World, () => log);
    private static readonly Dictionary<StablePieceKind, string[]> s_templateOf = StableBlocks.All.ToDictionary(s => s.Kind, s => new[] { s.Template });

    public bool Looks { get; private set; }

    public IReadOnlyList<ObservedProp>? PropsIn(WorldPosition min, WorldPosition max) => Props(min, max, StableBlocks.Templates);

    public IReadOnlyList<ObservedProp>? PropsOf(StablePieceKind kind, WorldPosition min, WorldPosition max) => Props(min, max, s_templateOf[kind]);

    private IReadOnlyList<ObservedProp>? Props(WorldPosition min, WorldPosition max, IReadOnlyList<string> templates)
    {
        if (!Build.Available || !Capabilities.Is("build.read")) return null;
        try
        {
            // Build.Props alone does not distinguish an unloaded tile from an empty one.
            // Only request the tiny local verification box. A whole base can exceed the voxel read limit.
            if (max.DistanceTo(min) <= 3 && !Build.IsLoaded(Build.BoxBetween(min, max))) return null;
            return Observed(StableProps.In(min, max, templates, LiveFeedTroughFills.FillFilter));
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { return null; }
    }

    public IReadOnlyList<ObservedProp>? PropsRound(WorldPosition min, WorldPosition max)
    {
        Looks = false;
        if (!Build.Available || !Capabilities.Is("build.read")) return null;
        try
        {
            var answer = Capabilities.Is("spawn.entities") && StableProps.Ids(StableBlocks.Templates) is { } ids ? _search.Asks(min, max, ids) : PropSearch.Answer.None;
            if (answer == PropSearch.Answer.Later)
            {
                Looks = true;
                return null;
            }
            if (answer == PropSearch.Answer.None) return PropsIn(min, max);
            // What the book knows is read again in this step. So a piece set up since the search began, which its own event has brought into the book, isn't taken for gone.
            var (middle, reach) = StableProps.Round(min, max);
            var known = EnsureBook().PlacesNear(middle, reach).Where(p => !p.LiveEntity.IsNone).Select(p => p.LiveEntity);
            return Observed(StableProps.Of(_search.Found.Concat(known), min, max, StableBlocks.Templates, LiveFeedTroughFills.FillFilter));
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { return null; }
    }

    private List<ObservedProp> Observed(IReadOnlyList<PlacedProp> props)
    {
        List<ObservedProp> found = [];
        foreach (var prop in props)
        {
            if (StableBlocks.IsFeedTroughFillTemplate(prop.TemplateName))
            {
                FillObserved?.Invoke(prop.Entity, prop.Position, prop.Rotation);
                continue;
            }
            if (StableBlocks.ByTemplate(prop.TemplateName) is not { } spec) continue;
            found.Add(new(prop.Entity, spec.Kind, prop.Position, YawOf(prop.Rotation)));
        }
        return found;
    }

    public IReadOnlyList<(Guid BaseId, string Name, WorldPosition Min, WorldPosition Max)> AllBases()
    {
        if (!Bases.Available) return [];
        try { return [.. Bases.All.Select(b => (b.Id.Value, b.DisplayName, b.Min, b.Max))]; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return []; }
    }

    private Once<WorldPosition[]>? _people;
    public IReadOnlyList<WorldPosition> PlayerPositions() =>
        (_people ??= new(() => [.. world.InGame.Select(world.PositionOf).OfType<WorldPosition>()])).Now;

    public CharacterKey CharacterOf(EntityId player) => world.CharacterOf(player);
    public EntityId PlayerOf(CharacterKey character) => world.PlayerOf(character);

    public StableReply? WhyAway(CharacterKey owner, Guid mountId) => HorseKeeper.Away(world.StableOf(owner).Find(mountId));

    public void ClearHorsePlace(CharacterKey owner, Guid mountId, bool isDragon) => SetHorsePlace(owner, mountId, isDragon, null);

    public void SetHorsePlace(CharacterKey owner, Guid mountId, bool isDragon, Guid? placeId)
    {
        if (isDragon)
        {
            if (world.PlayerOf(owner) is { IsNone: false } player && DragonStallOf?.Invoke(player) is { } stall &&
                stall.Dragons.Find(d => d.Id == mountId) is { } dragon)
                dragon.HomePlace = placeId;
            return;
        }
        if (world.StableOf(owner).Find(mountId) is { IsAway: false } horse) horse.HomePlace = placeId;
    }

    public void UpdatePlacePrompt(PlaceEntry place)
    {
        if (place.LiveEntity.IsNone || !place.Spec.IsPlace || !prompts.Available) return;
        var entity = place.LiveEntity;
        var ownerPlayer = place.IsAssigned ? world.PlayerOf(place.Owner) : EntityId.None;
        string? text = FitOfferText(place.IsAssigned
            ? StableReply.Done("place/prompt-taken", place.MountDisplayName).For(ownerPlayer)
            : Texts.For(EntityId.None, "place/prompt-empty"));
        prompts.Remove(entity);
        void Accept(OfferAccepted accepted) => EnsureBook().OnPromptPressed(accepted.Player, accepted.Entity);
        if (!prompts.TryAdd(entity, text, Accept, out _, PromptReach) && text is not null)
            _ = prompts.TryAdd(entity, null, Accept, out _, PromptReach);
    }

    private static string? FitOfferText(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        if (System.Text.Encoding.UTF8.GetByteCount(text) <= 63) return text;
        var len = text.Length;
        while (len > 1 && System.Text.Encoding.UTF8.GetByteCount(text.AsSpan(0, len)) > 60) len--;
        return len > 0 ? text[..len] + "…" : null;
    }

    public void RemovePlacePrompt(EntityId entity)
    {
        if (!entity.IsNone && prompts.Available) prompts.Remove(entity);
    }

    public void OpenPlacesFor(EntityId player, Guid placeId) => OpenPlacesUi?.Invoke(player, placeId);

    public void Tell(EntityId player, StableReply reply) => world.Tell(player, reply);

    public void NotifyChanged(CharacterKey owner)
    {
        if (world.PlayerOf(owner) is { IsNone: false } player) world.Herd?.Keeper.NoteChange(player);
    }

    public void Warn(string message) => log.Warn(message);

    private static float YawOf(Quaternion q)
    {
        var fwd = Vector3.Transform(Vector3.UnitZ, q);
        return (float)(Math.Atan2(fwd.X, fwd.Z) * 180.0 / Math.PI);
    }

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"Stable place update failed: {e.Message}"); }
    }
}
