// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The running game, for the horses in the wild.</summary>
internal sealed partial class LiveWild(LiveWorld world, LiveSaddle saddle, Logger log) : IWildHost, IWildRefundHost
{
    /// <summary>What a creature near a herd thinks of its horses is told again before it is forgotten.</summary>
    private const double PeaceWithin = 60, PeaceLasts = 10;
    /// <summary>One look for players' helpers does for all animals that are so near to each other, metres.</summary>
    private const double SameLook = 20;
    private const long AsksAgainMs = 3000, CleansAgainMs = 500, SaysWhyMs = 60_000, SettledMs = 1000;

    private sealed class Body(EntityRef entity, Mount mount) : OurBody(entity)
    {
        internal Mount Mount => mount;
        internal ControlLeaseId? Lease;
        internal long AsksAt;
        /// <summary>What it was told last, and in how many steps the same: one that stands isn't told so again and again.</summary>
        internal WildStep Told;
        internal int Same;
        internal bool Shows = true;
        /// <summary>It has taken off for a leap, and has been told to take its feet down again.</summary>
        internal bool Flies, Lands;
        /// <summary>Somebody has sat on it, and it hasn't been looked at since whether that left it in the air.</summary>
        internal bool Rode;
        /// <summary>For one that flies with nobody on it (<see cref="Wings"/>).</summary>
        internal IFlightHost? Wings;
        /// <summary>Why the game didn't let it take off the last time.</summary>
        internal FlightResult? Stays;
        internal readonly List<Held> Holds = [];
        /// <summary>How deep it lies in tar, for one that is at home there, and when it was looked at last.</summary>
        internal readonly TarDepth? Tar = mount.Reins.Swimmer?.Tar is { } bath ? new(bath, mount.Reins.FloatsFrom) : null;
        internal long TarAt;
        /// <summary>What the tar does to others never comes to it, whatever it does there. It ends with its body.</summary>
        internal IDisposable? Clean;
        internal long CleansAt;
    }

    /// <summary>A thing that hangs on a body. The game can take it only some steps after the body is there.</summary>
    private sealed class Held(Body body, CreatureVisualHandle look) : IDisposable
    {
        private CreatureVisualAttachment? _hangs;

        internal void Hangs()
        {
            if (_hangs is null && CreatureVisuals.Available) _hangs = look.Attach(body.Ref);
        }

        public void Dispose()
        {
            if (!body.Holds.Remove(this)) return;
            // Kiln has taken it away already where its body is gone.
            if (_hangs is { } hangs && CreatureVisuals.Available) _ = hangs.Remove();
            _hangs = null;
        }
    }

    /// <summary>One more step in which it can hang there. That it doesn't is no reason not to go on.</summary>
    private void Hangs(Body mine)
    {
        try
        {
            foreach (var held in mine.Holds) held.Hangs();
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            mine.Holds.Clear();
            log.Warn($"What a wild animal carries can't be shown: {e.Message}");
        }
    }

    /// <summary>One that stands is told so for this many steps.</summary>
    private const int TellsStanding = 10;

    private readonly Dictionary<EntityId, Body> _bodies = [];
    private readonly Dictionary<CharacterKey, uint> _ids = [];
    private HerdBook? _book;
    private WildRefunds? _refunds;
    private WildRefunds Refunds => _refunds ??= new(this);
    private IReadOnlyList<WildVisitor> _visitors = [];
    private IReadOnlyList<PlayerBase> _bases = [];
    private readonly Dictionary<WildLife, Place[]> _places = [];
    private IDisposable? _hits;
    /// <summary>Creatures that were put into the world to go for one of these animals (<see cref="LiveRaid"/>).</summary>
    private readonly HashSet<EntityId> _raiders = [];
    private readonly RaiderSpoils _spoils = new();
    private IDisposable? _drops;
    private bool _saidNoRaid;
    private IReadOnlyList<EntityId> _guarded = [];
    private long _missingSince, _basesAt, _noneSaidAt;
    private int _peace;
    private readonly Pieces _truce = new(0.15);
    private readonly CrowdSearch _crowd = new("The search for creatures near wild animals", () => log);
    private bool _saidWhy, _saidHelper;

    /// <summary>The share of a hit that counts (<see cref="WildHerds.Counts"/>).</summary>
    internal Func<EntityId, EntityId, double> Counts { get; set; } = static (_, _) => 1;
    /// <summary>What one takes of a blow at the most: body, amount, health before it and in full (<see cref="WildHerds.MostOf"/>).</summary>
    internal Func<EntityId, int, int, int, int> MostOf { get; set; } = static (_, amount, _, _) => amount;

    public HorseRules Rules => Settings.Rules;

    public HerdBook? Book
    {
        get
        {
            if (!world.Ready) return null;
            if (Missing() is { } why)
            {
                // Some of it is only there a little after the world is.
                var now = Environment.TickCount64;
                if (_missingSince == 0) _missingSince = now;
                if (!_saidWhy && now - _missingSince > SaysWhyMs)
                {
                    _saidWhy = true;
                    log.Warn($"No horses in the wild here: {why}.");
                }
                return null;
            }
            _missingSince = 0;
            return SavedBook(create: true);
        }
    }

    private HerdBook? SavedBook(bool create)
    {
        if (!world.Ready) return null;
        if (_book is { } book) return book;
        try
        {
            if (create) return _book = new HerdBook(WorldData.Get<WildRecord>("wild"));
            return WorldData.TryGet<WildRecord>("wild", out var saved) && saved is not null ? _book = new HerdBook(saved) : null;
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or KilnUnavailableException)
        {
            if (!_saidWhy) log.Warn($"No horses in the wild here, what the world has saved of them can't be read: {e.Message}");
            _saidWhy = true;
            return null;
        }
    }

    internal void Tick(double seconds)
    {
        world.LandLists.Begins();
        Refunds.Tick(seconds);
    }
    internal void Stopping() => _refunds?.Stopping();

    private string? Missing()
    {
        if (!Capabilities.Is("kiln.creatures") || !Creatures.Available || !Spawn.Available) return "Kiln can't make creatures";
        if (!CreatureControl.Available) return "Kiln can't steer creatures";
        if (!Capabilities.Is("queries.ground") || !Capabilities.Is("queries.voxel_ray") || !Capabilities.Is("queries.water")) return "Kiln can't look at the ground";
        if (!KnowsTheMap) return "Kiln doesn't know the parts of the map";
        if (!Capabilities.Is("world.places") || !Places.Ready) return "Kiln doesn't know the places of the map";
        if (!Capabilities.Is(ItemCosts.StacksCapability) || !ItemCosts.StacksAvailable) return "a player's food can't be taken";
        if (!Offers.Available) return "creatures can't have prompts";
        if (!saddle.RidingAvailable(out var why)) return why;
        return Blocks.Find(WildKinds.CreatureOf(Liveries.Default), HorseKinds.ModId) is CreatureHandle ? null : "the mod's own files for them are missing";
    }

    /// <summary>The world ends: nothing here is true in the next one.</summary>
    internal void Forget()
    {
        _refunds?.Reset();
        _hits?.Dispose();
        _drops?.Dispose();
        _drops = null;
        _spoils.Clear();
        (_hits, _guarded, _book, _bases, _visitors, _basesAt, _missingSince, _saidHelper) = (null, [], null, [], [], 0, 0, false);
        _places.Clear();
        foreach (var mine in _bodies.Values) LeaveTar(mine);
        _bodies.Clear();
        _ids.Clear();
        _raiders.Clear();
        _truce.Drops();
        _crowd.Forget();
        _leftovers.Forget();
        (_been, _tidied) = (new(), null);
    }

    // ---------------------------------------------------------------------------------------------------------- players

    public IReadOnlyList<WildVisitor> Visitors()
    {
        List<WildVisitor> all = [];
        foreach (var player in world.InGame)
        {
            if (world.CharacterOf(player) is not { IsNone: false } character || world.PositionOf(player) is not { } at) continue;
            if (!_ids.TryGetValue(character, out var id)) _ids[character] = id = (uint)_ids.Count + 1;
            // Where the game doesn't tell, they walk upright with empty hands, and look where their body faces.
            all.Add(PlayerStates.Available && PlayerStates.Read(player) is { } now
                ? new(player, id, at, !now.Is(PlayerStateId.Dead), now.Is(PlayerStateId.InSneakMode) || now.Is(PlayerStateId.Sneaking), Fights(now), now.Is(PlayerStateId.InShroud), LooksOf(player), Away(now), now.Is(PlayerStateId.Dodging), FacesOf(player))
                : new(player, id, at, Looks: LooksOf(player), Faces: FacesOf(player)));
        }
        Tidies(all);
        return _visitors = all;
    }

    private static bool Fights(PlayerSnapshot now) =>
        now.Is(PlayerStateId.Attacking) || now.Is(PlayerStateId.HeavyAttack) || now.Is(PlayerStateId.JumpAttack) || now.Is(PlayerStateId.Casting) ||
        now.Is(PlayerStateId.RangedAim) || now.Is(PlayerStateId.RangedAimAndCharge) || now.Is(PlayerStateId.RangedFire) || now.Is(PlayerStateId.InRangeCombat);

    /// <summary>Off their feet or off the open ground.</summary>
    private static bool Away(PlayerSnapshot now) =>
        now.Is(PlayerStateId.Gliding) || now.Is(PlayerStateId.HangGliding) || now.Is(PlayerStateId.LocomotionHangGliding) || now.Is(PlayerStateId.LocomotionFlying) || now.Is(PlayerStateId.LocomotionBuildingFlying) ||
        now.Is(PlayerStateId.FloatingOnWater) || now.Is(PlayerStateId.UnderWater) || now.Is(PlayerStateId.LocomotionSwimming) || now.Is(PlayerStateId.LocomotionDiving) || now.Is(PlayerStateId.InBase);

    private Vector3 LooksOf(EntityId player)
    {
        try
        {
            if (PlayerStates.Available && PlayerStates.AimOf(player) is { } aim && aim.Direction.LengthSquared() > 0.5f) return Vector3.Normalize(aim.Direction);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Debug($"Where a player looks: {e.Message}"); }
        return world.TransformOf(player) is { } body ? Vector3.Transform(Vector3.UnitZ, body.Rotation) : default;
    }

    /// <summary>The way their body faces, in degrees: they may look over their shoulder as they run.</summary>
    private double? FacesOf(EntityId player) =>
        world.TransformOf(player) is { } body && Vector3.Transform(Vector3.UnitZ, body.Rotation) is var ahead && ahead.X * ahead.X + ahead.Z * ahead.Z > 0.01f ? Math.Atan2(ahead.X, ahead.Z) * 180 / Math.PI : null;

    public void Tell(EntityId player, StableReply line) => world.Tell(player, line);

    /// <summary>The key of the mark of /horse find among this mod's markers, and its gold.</summary>
    private const string FindMark = "find";
    private const uint Gold = 0x9A732BFF;

    public Marked Marks(EntityId player, WorldPosition at, string text)
    {
        if (!Capabilities.Is("markers.send")) return Marked.Nowhere;
        try
        {
            var mark = new MarkerSpec(FindMark, at, text, MarkerIcon.None, MarkerSurface.Compass, Priority: 20, Rgba: Gold);
            if (Pin() is { } pin)
            {
                var onMap = mark with { Icon = pin, Surfaces = MarkerSurface.Map | MarkerSurface.Compass };
                // With the text in the map's tooltip where their Kiln can show that, else without it.
                if (Markers.Send(player, onMap with { MapLabel = MarkerMapLabel.NativeTooltip }).Ok || Markers.Send(player, onMap).Ok) return Marked.Map;
            }
            return Markers.Send(player, mark).Ok ? Marked.Compass : Marked.Nowhere;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Warn($"The mark of /horse find couldn't be set: {e.Message}");
            return Marked.Nowhere;
        }
    }

    public void Unmarks(EntityId player)
    {
        if (Capabilities.Is("markers.send")) _ = Markers.Unsend(player, FindMark);
    }

    /// <summary>One of the game's own pins for the map. None on a server that hasn't heard from a player's game yet which there are.</summary>
    private static MarkerIcon? Pin()
    {
        if (!Capabilities.Is("markers.catalog") || !Markers.Icons.IsReady) return null;
        foreach (var name in (string[])["icon_goal", "icon_chest"])
            if (Markers.Icons.Resolve(name) is { Ok: true, Icon: { } one }) return one.Icon;
        return null;
    }
    public void TooQuick(EntityId player) => Tell(player, Stable.HintAboutHerds(player));
    public bool Rides(EntityId player) => world.Herd.Saddle.Carries(player);
    public StableReply MayTame(EntityId player) => Stable.MayTame(player);
    public void Warn(string message) => log.Warn(message);
    public void Info(string message) => log.Info(message);

    /// <summary>Why the last one that was won up there didn't get into its stable: it is tried in every step, and said once.</summary>
    private string? _winsNot;

    public Guid? Wins(EntityId player, WildHorse horse)
    {
        try
        {
            var id = Stable.Wins(player, horse);
            if (id is not null) _winsNot = null;
            return id;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
        {
            if (_winsNot != e.Message) log.Warn($"A horse that was won in the air didn't get into its stable yet: {e.Message}");
            _winsNot = e.Message;
            return null;
        }
    }

    public async Task<TameResult> Take(EntityId player, WildHorse horse)
    {
        try { return await Stable.Take(PlayerRef.Of(player), horse); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
        {
            log.Warn($"A tamed horse didn't get into its stable: {e.Message}");
            return new(StableReply.No("horse/try-again"));
        }
    }

    public async Task<WildMeal?> TakeMeal(EntityId player, WildLife life)
    {
        try
        {
            var owner = world.CharacterOf(player);
            var era = Refunds.Era;
            foreach (var (item, worth) in life.Food)
            {
                if (ItemCosts.Choose(EntityRef.Of(player), new ItemId(item)) is not { } choice) continue;
                var paid = await ItemCosts.Take(choice, 1, Guid.NewGuid());
                if (paid.Committed) return Refunds.Meal(paid, worth, item, owner, era);
                // It may have left the bag and it may not: the horse has it, and nobody gets two for one.
                if (paid.Uncertain) return Refunds.UncertainMeal(paid, worth, item, owner);
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { log.Warn($"A wild horse couldn't be fed: {e.Message}"); }
        return null;
    }

    public bool Carries(EntityId player, WildLife life)
    {
        try { return life.Food.Any(food => ItemCosts.Choose(EntityRef.Of(player), new ItemId(food.Item)) is not null); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return false; }
    }

    bool IWildRefundHost.Ready => world.Ready;
    HerdBook? IWildRefundHost.Book(bool create) => SavedBook(create);
    bool IWildRefundHost.CanReturn => Capabilities.Is(ItemCosts.StacksCapability) && ItemCosts.StacksAvailable;
    EntityId IWildRefundHost.PlayerOf(CharacterKey character) => world.PlayerOf(character);
    EntityRef IWildRefundHost.RefOf(EntityId player)
    {
        try { return EntityRef.Of(player); }
        catch (KilnUnavailableException) { return EntityRef.None; }
    }
    bool IWildRefundHost.IsAlive(EntityRef holder)
    {
        try { return !holder.IsNone && Capabilities.Is("identity.entities") && holder.IsAlive; }
        catch (KilnUnavailableException) { return false; }
    }
    Task<CostReceipt> IWildRefundHost.Refund(CostReceipt paid, Guid requestId, EntityRef? holder) =>
        holder is { IsNone: false } to && (paid.Selection is null || to != paid.Selection.InventoryOwner)
            ? ItemCosts.Refund(paid, requestId, to)
            : ItemCosts.Refund(paid, requestId);
    ItemArrival IWildRefundHost.Arrival(EntityRef holder, Guid requestId) => ItemCosts.Arrival(holder, requestId);
    Task<CostReceipt> IWildRefundHost.Give(EntityRef holder, ItemId item, int count, Guid requestId) => ItemCosts.Give(holder, item, count, requestId);

    // ------------------------------------------------------------------------------------------------------- the country

    /// <summary>Kiln reads the map at the first question about it, and its capability says "pending" till then: ask the map itself, never the capability first.</summary>
    internal static bool KnowsTheMap => Biomes.Available;

    public double Likes(Flat at, WildLife life) => LikesOf(at, life);

    internal static double LikesOf(Flat at, WildLife life)
    {
        if (!KnowsTheMap) return 0;
        // A place that was picked by hand is in the land it likes, whatever the map calls the middle of a lake.
        if (life.Waters?.Knows(at) == true) return 1;
        try { return life.Likes(Biomes.At(new(at.X, 0, at.Z))); }
        catch (KilnUnavailableException) { return 0; }   // a region this build of the game has no name for
    }

    public Biome? BiomeAt(Flat at)
    {
        if (!KnowsTheMap) return null;
        try { return Biomes.At(new(at.X, 0, at.Z)); }
        catch (KilnUnavailableException) { return null; }
    }

    private IReadOnlyList<PlayerBase> Bases(long now)
    {
        if (_basesAt == 0 || now - _basesAt > SettledMs) (_bases, _basesAt) = (Capabilities.Is("kiln.build") && Build.Available ? Build.Bases : [], now);
        return _bases;
    }

    public bool Taken(Flat at, WildLife life)
    {
        var now = Environment.TickCount64;
        foreach (var one in Bases(now))
        {
            if (one.Abandoned) continue;
            var (x, z) = (Math.Max(0, Math.Abs(at.X - one.Center.X) - one.Half.X), Math.Max(0, Math.Abs(at.Z - one.Center.Z) - one.Half.Z));
            if (Math.Sqrt(x * x + z * z) < WildNumbers.FromBases) return true;
        }
        if (!Capabilities.Is("world.places")) return true;
        if (!_places.TryGetValue(life, out var places)) _places[life] = places = [.. Places.All.Where(p => life.Avoids.Contains(p.Category))];
        var known = life.Waters?.Knows(at) == true || life.Cools?.At(at) is not null;
        return places.Any(p => Flat.Of(p.Position).To(at) < Around(p.Radius, known));
    }

    /// <summary>How far from the middle of a village or a camp they keep. A place's reach is where a player discovers it, and that can be a whole lake: from one that is known to be good only its middle counts,
    /// where somebody or something stands.</summary>
    internal static double Around(double radius, bool known) => known ? Math.Min(radius, WildNumbers.Middle) + WildNumbers.FromPlaces : radius + WildNumbers.FromPlaces;

    public (Probe Found, WorldPosition At, bool Earth) Top(Flat at, double from, double down, WildLife life, MakesDo? makesDo = null)
    {
        // Rock would be taken for earth before the game's list of materials is read, and the book keeps what was found.
        if (!Capabilities.Is("queries.ground") || Digs() is { IsCompleted: false }) return (Probe.Later, default, false);
        var answer = Queries.GroundBelow(new(at.X, from, at.Z), down);
        // Over the top of the world is nothing. What isn't loaded yet is looked at again, as what there was no time for.
        if (!answer.Ok) return (answer.Reason == "OutOfGrid" ? Probe.No : Probe.Later, default, false);
        if (answer.Hit is not { } hit) return (Probe.No, default, false);
        if (life.Cools is { } cool && ((hit.Voxel & 255) == cool.Lava || (hit.Voxel & 255) >= 128)) return (Probe.No, default, false);
        world.Tar.Saw(hit);
        // A ray that starts inside rock ends where it starts.
        return hit.Distance > 0.01 ? (Probe.Yes, hit.Position, IsEarth(hit, life, makesDo)) : (Probe.No, new(at.X, from, at.Z), false);
    }

    /// <summary>The game's list of what one digs out of each material: read once, in the background.</summary>
    private Task<VoxelMaterialCatalog>? Digs() => world.LandLists.Grounds;

    /// <summary>By what one digs out of it, else by what no player builds with.</summary>
    private bool IsEarth(VoxelRayHit hit, WildLife life, MakesDo? makesDo = null) =>
        HorseCountry.IsEarth(hit, life, Digs() is { IsCompletedSuccessfully: true, Result: { Available: true } all } ? cell => all.Get(cell)?.LootItem.Value : null, makesDo);

    public bool Tar(WorldPosition ground, WildLife life) => life.Waters?.Tar is not null && world.InTar(ground);
    /// <summary>Tar as well: whoever isn't at home in it keeps out of it, and has no home there.</summary>
    public bool Water(WorldPosition at) => world.InTar(at) || Capabilities.Is("queries.water") && Queries.WaterDepth(at) is { Ok: true, Depth: > WildNumbers.Wades };
    public double? Depth(WorldPosition ground) => world.Depth(ground);
    public Probe Shroud(WorldPosition ground) => Fog(ground with { Y = ground.Y + 1 }, static known => known.InShroud);
    public Probe Deadly(WorldPosition at) => Fog(at, static known => known.Deadly);
    private static Probe Fog(WorldPosition at, Func<ShroudReading, bool> what)
    {
        if (!Capabilities.Is("queries.shroud")) return Probe.No;
        try { return Queries.ShroudAt(at) is { Ok: true } known ? what(known) ? Probe.Yes : Probe.No : Probe.Later; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return Probe.No; }
    }

    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down) => world.Ground(from, down);
    public (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => world.Ground(from, down, waits: true);
    public Probe Clear(WorldPosition from, WorldPosition to) => world.Clear(from, to);
    public Probe AwaitsClear(WorldPosition from, WorldPosition to) => world.Clear(from, to, waits: true);
    public (Probe Found, WorldPosition At) FromAbove(WorldPosition from, double down) => world.FromAbove(from, down);
    public Probe ClearAbove(WorldPosition from, WorldPosition to) => world.ClearAbove(from, to);

    // ----------------------------------------------------------------------------------------------------------- bodies

    public async Task<EntityId> Make(string coat, WorldPosition at, double yawDegrees)
    {
        if (Blocks.Find(WildKinds.CreatureOf(coat), Mounts.Of(coat).ModId) is not CreatureHandle horse) return EntityId.None;
        try
        {
            // Never in a save: the book says which horses there are, and a server without the mod has none.
            var body = await horse.Spawn(at, (float)yawDegrees, new CreatureSpawnOptions { Tag = WildKinds.Tag, Flags = SpawnFlags.Transient, DespawnOnUnload = true });
            if (body.IsNone) return body;
            Track(body, Mounts.Of(coat));
            return body;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // It is tried again every few seconds, and the reason mostly stays the same.
            var now = Environment.TickCount64;
            if (_noneSaidAt == 0 || now - _noneSaidAt > SaysWhyMs) log.Info($"A wild horse didn't come: {e.Message}");
            _noneSaidAt = now;
            return EntityId.None;
        }
    }

    internal void Track(EntityId body, Mount mount)
    {
        if (_bodies.TryGetValue(body, out var old)) LeaveTar(old);
        _bodies[body] = new Body(EntityRef.Of(body), mount);
        world.Herd.Saddle.Sinks(body, mount);
    }

    public void Forget(EntityId body) => LetGo(body);

    private Body? LetGo(EntityId body)
    {
        if (!_bodies.Remove(body, out var mine)) return null;
        LeaveTar(mine);
        world.Herd.Saddle.SinksNoMore(body);
        // A world that is being closed says nothing of its entities any more.
        if (Capabilities.Is("identity.entities") && mine.Ref.IsAlive) saddle.FreeReins(body);
        else saddle.ForgetReins(body);
        (mine.Told, mine.Same, mine.Shows) = (default, 0, true);
        if (mine.Lease is { } lease && Capabilities.Is("kiln.creature_control")) _ = CreatureControl.Release(lease);
        return mine;
    }

    public Action? HandOver(EntityId body)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.IsAlive) return null;
        LetGo(body);
        // The lease has ended, so it asks for another one.
        (mine.Lease, mine.AsksAt) = (null, 0);
        return () =>
        {
            if (_bodies.TryGetValue(body, out var old) && !ReferenceEquals(old, mine)) LeaveTar(old);
            _bodies[body] = mine;
            world.Herd.Saddle.Sinks(body, mine.Mount);
            if (Capabilities.Is("identity.entities") && mine.Ref.IsAlive) CleanTar(body, mine, Environment.TickCount64);
        };
    }

    public void Remove(EntityId body)
    {
        if (LetGo(body) is not { } mine) return;
        // By its serial: an entity's number can belong to somebody else by now.
        if (Capabilities.Is("spawn.destroy") && Capabilities.Is("identity.entities")) Spawn.DestroyIfAlive(mine.Ref);
    }

    /// <summary>In tar its place is the top of it, as in all that is asked of the ground: how deep it lies there is <see cref="Lies"/>.</summary>
    public EntityTransform? TransformOf(EntityId body) => _bodies.TryGetValue(body, out var mine) && mine.IsAlive && world.TransformOf(body) is { } at
        ? mine.Tar is { Depth: > 0 and var deep } ? at with { Position = at.Position with { Y = at.Position.Y + deep } } : at : null;
    public bool IsDead(EntityId body) => TransformOf(body) is not null && saddle.IsHorseDead(body);
    public double ShareOf(EntityId body) => world.TryGetHealth(body, out var health) && health.Max > 0 ? Math.Clamp((double)health.Current / health.Max, 0, 1) : 1;

    public bool IsExact(EntityId body) => _bodies.TryGetValue(body, out var mine) && mine.Shows && saddle.GoesAtAnySpeed(body, mine.Mount);

    public void Rest(EntityId body)
    {
        if (!_bodies.TryGetValue(body, out var mine)) return;
        saddle.FreeReins(body);
        (mine.Told, mine.Same, mine.Rode) = (default, 0, true);
        mine.Tar?.LetsGo();
    }

    public bool CanLeap => CreatureControl.Available && Capabilities.Is("creature_control.flight") && Capabilities.Is("creature_control.flight.landing");

    /// <summary>The limits of a leap, which its orders don't keep to. Never the creature's own: Kiln takes those from the speed its body has just now,
    /// and one that came to a stand slowly couldn't take off any more (prowl-34).</summary>
    private static FlightProfile LeapsWithin(Reins reins) => new((float)reins.Gallop, 4, 20, 24);

    public LeapAnswer Leap(EntityId body, in ProwlOrder order)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.IsAlive) return LeapAnswer.Refused;
        if (mine.Holds.Count > 0) Hangs(mine);
        try
        {
            if (mine.Lease is not { } lease || CreatureControl.Inspect(lease) is not { CanDrive: true } state) return LeapAnswer.Refused;
            if (!mine.Flies)
            {
                var off = CreatureControl.TakeOff(state, new FlightTakeOff { Style = TakeOffStyle.Running, Profile = LeapsWithin(mine.Mount.Reins) });
                if (off.Result != FlightResult.Accepted)
                {
                    if (mine.Stays != off.Result) log.Info($"A wild animal {body} doesn't take off: {off.Result} ({off.Phase}).");
                    mine.Stays = off.Result;
                    return LeapAnswer.Refused;
                }
                (mine.Flies, mine.Lands, mine.Stays) = (true, false, null);
            }
            (mine.Shows, mine.Told, mine.Same) = (saddle.Show(body, order.Shows), default, 0);
            if (order.Lands && !mine.Lands) mine.Lands = CreatureControl.Land(state, new FlightLanding { Style = LandingStyle.Running }).Ok;
            var way = Way(order.Yaw);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(order.Yaw * Math.PI / 180)) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-order.Nose * Math.PI / 180));
            CreatureControl.DriveFlightVelocity(state, new FlightVelocity(order.Velocity, new Vector3(way.X, 0, way.Y)) { Attitude = turn, Pivot = new Vector3(0, 1, 0) });
            return CreatureControl.ReadFlight(state).Phase is FlightPhase.Grounded or FlightPhase.TimedOut or FlightPhase.LostAuthority ? LeapAnswer.Grounded : LeapAnswer.Airborne;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Debug($"A wild animal's leap: {e.Message}");
            return LeapAnswer.Refused;
        }
    }

    public void Harm(EntityId player, EntityId body, double share, double leaves)
    {
        try
        {
            if (!world.TryGetHealth(player, out var health) || health.Max <= 0) return;
            var harm = (int)HunterLeap.Harm(health.Current, health.Max, share, leaves);
            if (harm > 0) _ = Combat.Damage(player, harm, body, new DamageOptions { Reaction = _posed.ContainsKey(player) ? HitReaction.None : HitReaction.Medium });
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { log.Warn($"A wild animal's leap did no harm: {e.Message}"); }
    }

    public void Strike(EntityId player, EntityId body, double share, double leaves)
    {
        _ = Strikes();

        async Task Strikes()
        {
            try
            {
                if (!world.TryGetHealth(player, out var health) || health.Max <= 0) return;
                var harm = (int)HunterLeap.Harm(health.Current, health.Max, share, leaves);
                // By the kind of it, so armour counts as against any other foe.
                if (harm > 0) await Combat.DamageOfKind(player, harm, DamageType.Pierce, body);
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { log.Warn($"A wild animal's blow did no harm: {e.Message}"); }
        }
    }

    private sealed class Laid(VfxHandle look) : IDisposable
    {
        public void Dispose()
        {
            if (Vfx.Available) Vfx.Stop(look, true);
        }
    }

    private static readonly string[] s_numbers = [.. Enumerable.Range(0, 8).Select(i => $"number{i}")];

    public IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within, IReadOnlyList<float>? numbers = null) => Lay(effect, at, turn, within, 1, numbers);
    public IDisposable? Mark(string key, WorldPosition at, Quaternion turn, double within, float brightness) => Lay(key, at, turn, within, brightness);

    private IDisposable? Lay(string effect, WorldPosition at, Quaternion turn, double within, float brightness, IReadOnlyList<float>? numbers = null)
    {
        try
        {
            // A server can't ask the game whether it knows an effect; for a block of the mod's own it can.
            if (!Vfx.Available || Blocks.Find(effect, Mounts.EffectOwner(effect)) is null) return null;
            VfxParams? told = brightness == 1 ? null : new VfxParams().Set("brightness", brightness);
            for (var i = 0; i < Math.Min(numbers?.Count ?? 0, s_numbers.Length); i++) told = (told ?? new VfxParams()).Set(s_numbers[i], numbers![i]);
            var look = Vfx.PlayAt(HorseLooks.Id(effect), at, turn, 1, told, Vfx.UntilStopped, (float)within + 10);
            return look.IsNone ? null : new Laid(look);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Debug($"Tracks in the wild: {e.Message}");
            return null;
        }
    }

    public IDisposable? Holds(EntityId body, string look)
    {
        if (!_bodies.TryGetValue(body, out var mine) || Blocks.Find(look, HorseKinds.ModId) is not CreatureVisualHandle found) return null;
        Held held = new(mine, found);
        mine.Holds.Add(held);
        return held;
    }

    /// <summary>The things that stand there now.</summary>
    private readonly HashSet<EntityId> _things = [];
    /// <summary>The kinds of things that this mod puts anywhere: those of wild animals, and what a trap for a dragon is made of. Nobody can build any of them.</summary>
    internal static HashSet<string> Kinds() => [.. Mounts.All.SelectMany(mount => mount.Wild?.Plays?.Things ?? []), .. TrapParts.All];
    private readonly Lazy<string[]> _kinds = new(static () => [.. Kinds()]);
    /// <summary>What stands for somebody else's sake: the pieces of a trap (<see cref="LiveHunts"/>).</summary>
    internal Func<EntityId, bool> OthersKeep { get; set; } = static _ => false;
    private BasesSeen _been = new();
    private long _tidiesAt;
    private readonly PropSearch _leftovers = new(Beside.World, () => log);
    /// <summary>The base that is being looked through.</summary>
    private PlayerBase? _tidied;

    /// <summary>
    /// The game keeps nothing of ours outside a base. But where somebody has built one round a thicket or a trap, it is there again after a restart, and nobody knows it any more; the animal itself never comes back so near to a
    /// base, and a new trap is hardly ever laid in the same place. So each base is looked through once, beside the step: to read all that is built in one took the step up to sixty milliseconds.
    /// </summary>
    private void Tidies(IReadOnlyList<WildVisitor> visitors)
    {
        var now = Environment.TickCount64;
        if (now < _tidiesAt) return;
        _tidiesAt = now + 1000;
        try { _tidied ??= _been.Due(Bases(now), visitors, now); }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { log.Debug($"The bases: {e.Message}"); }
        if (_tidied is not { } home) return;
        var half = home.Half;
        WorldPosition from = new(home.Center.X - half.X, home.Center.Y - half.Y, home.Center.Z - half.Z), to = new(home.Center.X + half.X, home.Center.Y + half.Y, home.Center.Z + half.Z);
        var left = 0;
        try
        {
            var answer = Capabilities.Is("spawn.entities") && StableProps.Ids(_kinds.Value) is { } ids ? _leftovers.Asks(from, to, ids) : PropSearch.Answer.None;
            if (answer == PropSearch.Answer.Later) return;
            left = OurThing.Clears(answer == PropSearch.Answer.Here ? StableProps.Of(_leftovers.Found, from, to, _kinds.Value, PropFilter.All) : StableProps.In(from, to, _kinds.Value, PropFilter.All),
                kind => _kinds.Value.Contains(kind), thing => _things.Contains(thing) || OthersKeep(thing));
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { log.Debug($"What is left in a base: {e.Message}"); }
        _tidied = null;
        if (left > 0) log.Info($"{left} things of wild animals or of traps had been kept in a base through a restart, and are gone now.");
    }

    private sealed class Prop(OurThing thing, HashSet<EntityId> all, Logger log) : IDisposable
    {
        private bool _gone;

        public void Dispose()
        {
            if (_gone) return;
            _gone = true;
            all.Remove(thing.Entity);
            try { thing.Goes(); }
            catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { log.Warn($"A thing of a wild animal's is still there: {e.Message}"); }
        }
    }

    public IDisposable? Stands(string thing, WorldPosition at, Quaternion turn)
    {
        try
        {
            var prop = Build.PlaceProp(thing, at, turn, uint.MaxValue, new BuildOptions { Journal = false, Label = "a wild animal's" });
            if (prop.IsNone) return null;
            _things.Add(prop);
            return new Prop(OurThing.Of(prop, at), _things, log);
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or ArgumentException or InvalidOperationException)
        {
            log.Warn($"{thing} can't be put there: {e.Message}");
            return null;
        }
    }

    public void Bursts(string effect, WorldPosition at, double much)
    {
        try
        {
            if (!Vfx.Available || Blocks.Find(effect, Mounts.EffectOwner(effect)) is null) return;
            _ = Vfx.PlayAt(HorseLooks.Id(effect), at, parameters: new VfxParams().Set("count", (float)much).Set("speed", (float)much));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { log.Debug($"{effect}: {e.Message}"); }
    }

    public bool Steer(EntityId body, in WildStep step)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.IsAlive) return false;
        if (mine.Holds.Count > 0) Hangs(mine);
        try
        {
            Lies(body, mine, step);
            if (Holds(mine) is not { } state) return false;
            if (mine.Flies || mine.Rode) ComesDown(body, mine, state);
            // The look and the way belong together: hooves that go by one and a body that goes by the other slide.
            mine.Shows = saddle.Show(body, saddle.Mixes ? step.Shows : Goes.Plain(step.Shows, step.Gait));
            if (step.Bend != 0 || step.Gait is not null) saddle.Bend(body, step.Bend, gait: step.Gait);
            else if (mine.Told.Bend != 0) saddle.Straightens(body);
            mine.Same = step.Speed == 0 && mine.Told.Speed == 0 && step.Yaw == mine.Told.Yaw ? mine.Same + 1 : 0;
            mine.Told = step;
            return mine.Same > TellsStanding || saddle.Drive(body, mine.Mount, state, new HandlingOrder(step.Speed > 0 ? Way(step.Way) : Vector2.Zero, Way(step.Yaw), step.Speed, false));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    /// <summary>The right to steer it, asked for as long as it takes; null: not in this step.</summary>
    private static ControlLeaseSnapshot? Holds(Body mine)
    {
        if (mine.Lease is not { } lease)
        {
            // Held as long as it lives, also while it stands: what steers a creature without it is the creature's own head.
            var now = Environment.TickCount64;
            if (now < mine.AsksAt) return null;
            mine.AsksAt = now + AsksAgainMs;
            if (CreatureControl.Acquire(mine.Ref, ControlRole.PetFollow, CreatureControl.NewRequestId()) is { Ok: true } got) mine.Lease = got.Lease;
            return null;
        }
        if (CreatureControl.Inspect(lease) is { IsTerminal: false } state) return state.CanDrive ? state : null;
        mine.Lease = null;
        return null;
    }

    /// <summary>It goes on its feet again: a leap is over. Where its time was up before the ground came, off an edge or in a server that hung, Kiln would hold it up there for good, and no step on foot would
    /// move it: so its flight ends where it is, and it falls. The same after a ride whose rider is gone from one step to the next (left the server, died): nobody can end that ride's flight any more.</summary>
    private void ComesDown(EntityId body, Body mine, ControlLeaseSnapshot state)
    {
        var (flew, after) = (mine.Flies, mine.Rode ? "ride" : mine.Wings is null ? "leap" : "flight");
        (mine.Flies, mine.Rode) = (false, false);
        if (!HangsInTheAir(CreatureControl.ReadFlight(state).Phase)) return;
        // Not in this step: it is asked again in the next.
        if (CreatureControl.Land(state, new FlightLanding { Style = LandingStyle.Drop }).Ok) log.Info($"A wild animal {body} was still in the air as its {after} was over: it falls from there.");
        else (mine.Flies, mine.Rode) = (flew, after == "ride");
    }

    internal static bool HangsInTheAir(FlightPhase phase) => phase is FlightPhase.TakingOff or FlightPhase.Airborne or FlightPhase.Landing or FlightPhase.Suspended;

    /// <summary>One more step in the tar, if it is in it: afloat, or as much deeper as it wants to be.</summary>
    private void Lies(EntityId body, Body mine, in WildStep step)
    {
        if (mine.Tar is not { } tar) return;
        var now = Environment.TickCount64;
        var seconds = mine.TarAt == 0 ? 0 : Math.Min(0.2, (now - mine.TarAt) / 1000.0);
        mine.TarAt = now;
        // In the step it is made in it can't be spared yet.
        CleanTar(body, mine, now);
        tar.Keeps(saddle, body, seconds, step.Sinks, step.Rests);
    }

    private void CleanTar(EntityId body, Body mine, long now)
    {
        if (mine.Clean is null && mine.Mount.Reins.Swimmer?.Tar is { } bath && now >= mine.CleansAt)
            (mine.CleansAt, mine.Clean) = (now + CleansAgainMs, world.Tar.SwimsIn(body, bath));
    }

    private static void LeaveTar(Body mine)
    {
        if (mine.Clean is { } clean) SaddleCoordinator.Quietly(clean.Dispose);
        (mine.Clean, mine.CleansAt) = (null, 0);
    }

    private static Vector2 Way(double yaw)
    {
        var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
        return new((float)sin, (float)cos);
    }

    // ------------------------------------------------------------------------------------------------------ out of the hand

    private sealed class OpenHand(EntityId player, AnimationLease? pose) : IOpenHand
    {
        private bool _shows, _over;

        /// <summary>Only this is seen in it, whatever they carry there themselves: a sword or a horn would be back in the open hand under its lips.</summary>
        internal void Holds(uint item)
        {
            if (!Visuals.Available) return;
            Visuals.Set(player, item != 0 ? VisualOverride.Show(VisualSlot.MainHand, new ItemId(item), flags: VisualOverrideFlags.ApplyWhenEmpty, priority: InTheHand)
                : VisualOverride.Hide(VisualSlot.MainHand, priority: InTheHand));
            _shows = true;
        }

        public void Empty()
        {
            if (_shows && !_over) Holds(0);
        }

        public void Dispose()
        {
            if (_over) return;
            _over = true;
            if (_shows && Visuals.Available) Visuals.Clear(player, VisualSlot.MainHand);
            if (pose is not null) ActorAnimations.Release(pose);
        }
    }

    /// <summary>Which of our poses were refused here, and why: each stands in the log once, by its whole name, and that has the animal in it.</summary>
    private readonly HashSet<(string Pose, string Why)> _refused = [];

    private string Refused(EntityId player, string pose, string why)
    {
        if (_refused.Add((pose, why))) log.Warn($"The pose '{pose}' was refused for {player}: {why}");
        return $"the pose '{pose}' was refused: {why}";
    }

    public (IOpenHand? Hand, string? WhyNot) HoldsOut(EntityId player, uint item, string pose)
    {
        // Without the pose nobody holds anything out, and the horse takes it as it did before.
        if (!saddle.CanShow(pose)) return (null, Refused(player, pose, "it isn't live here"));
        OpenHand? hand = null;
        try
        {
            var asked = WildPoses.Request(player, pose, 0);
            if (asked.Lease is not { } lease) return (null, Refused(player, pose, asked.Reason ?? "Kiln says no more"));
            hand = new OpenHand(player, lease);
            RiderRoom.Say(lease, pose);
            hand.Holds(item);
            return (hand, null);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or MissingMethodException)
        {
            log.Debug($"A hand for a wild horse: {e.Message}");
            // They hold it out already, only with nothing to be seen in it: it is still taken back at the end.
            return (hand, hand is null ? e.Message : null);
        }
    }

    // ------------------------------------------------------------------------------------------------------ on their back

    /// <summary>Who shows a pose of <see cref="Poses"/>, and how many: the next one comes before the last one goes.</summary>
    private readonly Dictionary<EntityId, int> _posed = [];

    private sealed class Posed(LiveWild wild, EntityId player, AnimationLease pose) : IDisposable
    {
        private bool _over;

        public void Dispose()
        {
            if (_over) return;
            _over = true;
            if (wild._posed[player] > 1) wild._posed[player]--;
            else wild._posed.Remove(player);
            ActorAnimations.Release(pose);
        }
    }

    public IDisposable? Poses(EntityId player, string pose, double startsIn)
    {
        if (!saddle.CanShow(pose))
        {
            Refused(player, pose, "it isn't live here");
            return null;
        }
        Posed? shown = null;
        try
        {
            var asked = WildPoses.Request(player, pose, startsIn);
            if (asked.Lease is not { } lease)
            {
                Refused(player, pose, asked.Reason ?? "Kiln says no more");
                return null;
            }
            _posed[player] = _posed.GetValueOrDefault(player) + 1;
            shown = new Posed(this, player, lease);
            RiderRoom.Say(lease, pose);
            return shown;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or MissingMethodException)
        {
            log.Debug($"A player thrown down by a wild animal: {e.Message}");
            // Without its number it would be another animal's pose.
            if (shown is not null) SaddleCoordinator.Quietly(shown.Dispose);
            return null;
        }
    }

    public void Puts(EntityId player, WorldPosition at, double yaw)
    {
        _ = Moves();

        async Task Moves()
        {
            try
            {
                if (Teleport.Available && await Teleport.To(player, at, new TeleportOptions { YawDegrees = yaw }) is { Ok: false } no) log.Debug($"{player} doesn't face the animal that threw them down: {no.Reason}");
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or OperationCanceledException) { log.Debug($"{player} doesn't face the animal that threw them down: {e.Message}"); }
        }
    }

    /// <summary>Over what another mod shows in a hand: this is gone again after a second.</summary>
    private const int InTheHand = 10;

    public void Sound(EntityId who, string cue) => HorseSounds.Say(who, cue);

    public void Offer(EntityId body, string? key, EntityId reader, double within, bool plays, Action<EntityId> accept)
    {
        saddle.RemoveOffer(body);
        if (key is null) return;
        if (_bodies.GetValueOrDefault(body)?.Mount is { } mount)
        {
            saddle.Speaks(body, mount, key, reader, plays);
            key = mount.Words[key];
        }
        void Accept(OfferAccepted a) => accept(a.Player);
        if (saddle.TryAddOffer(body, Texts.For(reader, key), Accept, within, out var reason) ||
            saddle.TryAddOffer(body, null, Accept, within, out reason)) return;
        if (!_saidWhy)
        {
            _saidWhy = true;
            log.Warn($"No prompt on the wild horse {body}: {reason}");
        }
    }

    public IRaid? Raids(EntityId body, EntityId feeder)
    {
        if (Capabilities.Is("kiln.creatures") && Creatures.Available && Spawn.Available && Capabilities.Is("spawn.destroy"))
        {
            // Of their own level, where the game tells it: the game's own are of the level of their country.
            var level = PlayerStates.Available ? PlayerStates.Read(feeder)?.Level : null;
            // From before the first of them can die: Kiln looks only for the bags of those who died while somebody listened.
            if (world.CombatReady)
                _drops ??= Events.On<EntityDropsEvent>(e =>
                {
                    if (_spoils.Takes(e.Victim, LiveRaid.Known(e.Victim), Environment.TickCount64)) e.Cancel();
                }, EventPriority.High);
            return new LiveRaid(world, body, level, _raiders, _spoils, Seen, log);
        }
        if (!_saidNoRaid) log.Info("No enemies come for a wild animal here: this Kiln can't make creatures and take them away again.");
        _saidNoRaid = true;
        return null;
    }

    /// <summary>Whether somebody has this place before their eyes: it is close to them, or they look that way and nothing stands between. What the game doesn't tell counts as seen.</summary>
    private bool Seen(WorldPosition at)
    {
        const double close = 12, wide = 0.25;
        foreach (var who in _visitors)
            if (who.At.DistanceTo(at) <= close || (who.Looks == default || IslandMind.Faces(who, at, wide)) && world.Clear(who.At with { Y = who.At.Y + IslandMind.Eyes }, at with { Y = at.Y + 1 }, waits: true) != Probe.No) return true;
        return false;
    }

    // ------------------------------------------------------------------------------------------------- hits, and who hunts

    /// <summary>
    /// The share of a hit that counts. Kiln hands over every hit one of these animals has to do with, also those it deals itself: they are for whoever is hit, and nothing is taken from them here.
    /// What a player's summon deals does nothing, and the herds never hear of it: Kiln puts it down to the player, and a wolf of theirs drove an animal off for the day.
    /// </summary>
    internal static double Share(IReadOnlyList<EntityId> guarded, EntityId target, in WildBlow blow, Func<EntityId, EntityId, double> counts) =>
        !guarded.Contains(target) ? 1 : Helpers.Deals(blow) ? 0 : counts(target, blow.Owner);

    public void Guard(IReadOnlyList<EntityId> bodies, IReadOnlyList<WorldPosition> herds, EntityId arrived = default)
    {
        if (!bodies.SequenceEqual(_guarded) || _hits is null && bodies.Count > 0 && world.CombatReady)
        {
            _hits?.Dispose();
            (_hits, _guarded) = (null, bodies);
            if (bodies.Count > 0 && world.CombatReady)
            {
                FollowsOwners();
                _hits = Events.On<EntityHurtEvent>(e =>
                {
                    var counts = Share(bodies, e.Target, bodies.Contains(e.Target) ? BlowOf(e) : default, Counts);
                    if (counts <= 0)
                    {
                        e.Cancel();
                        return;
                    }
                    if (counts < 1) e.Amount = Math.Max(1, (int)Math.Round(e.Amount * counts));
                    // A blow of 0 is a blow all the same: it still notices it.
                    if (bodies.Contains(e.Target) && MostOf(e.Target, e.Amount, e.HealthBefore, e.HealthMax) is var most && most < e.Amount) e.Amount = most;
                }, EventFilter.ForEntities(bodies));
            }
        }
        if (bodies.Count == 0 || !Factions.Available || !Capabilities.Is("kiln.creatures") || !Capabilities.Is("kiln.npcai")) return;
        // One has just come into the world. Its first blow counts already, but only its own neighbours need another look.
        if (!arrived.IsNone) _truce.Begins(Truce([arrived], []));
        else if (!_truce.Busy) _truce.Begins(Truce(bodies, _peace++ % 2 == 0 ? herds : []));
    }

    public void Passes()
    {
        try { _truce.Step(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Debug($"Creatures near wild animals: {e.Message}"); }
    }

    /// <summary>
    /// Nothing in the wild hunts them: each creature that comes near a herd is told so, and forgets it when it is gone. And no summon, pet or companion of a player goes for one of them by itself; that is asked
    /// where the animals are and not where they live, for one that was set free, or follows somebody, is far from there. Only for these pairs, one way: neither the game's own animals nor anybody else's
    /// creatures notice. Asking one creature what it is takes as long as a whole herd's thinking, and there are dozens: so it is one after the other, a few in each step.
    /// </summary>
    private IEnumerable<bool> Truce(IReadOnlyList<EntityId> bodies, IReadOnlyList<WorldPosition> herds)
    {
        List<WorldPosition> places = [];
        foreach (var one in bodies)
            if (world.PositionOf(one) is { } at && !places.Exists(l => l.DistanceTo(at) <= SameLook)) places.Add(at);
        List<Bystander>? near = null;
        if (_crowd.Asks(herds, places, PeaceWithin))
        {
            while (_crowd.Out) yield return false;
            near = _crowd.Takes();
        }
        near ??= Crowd(herds, places);
        yield return true;
        foreach (var (who, home, beside) in near)
        {
            Calms(who, home, beside, bodies);
            yield return true;
        }
    }

    /// <summary>What a creature has that is on somebody's side.</summary>
    internal const string OfASide = "Faction";

    /// <summary>The same as <see cref="CrowdSearch"/>, in the step itself.</summary>
    private static List<Bystander> Crowd(IReadOnlyList<WorldPosition> herds, List<WorldPosition> places)
    {
        List<Bystander> near = [];
        foreach (var who in World.Find(OfASide))
        {
            if (who.IsPlayer || !World.TryGetPosition(who, out var at)) continue;
            var (home, beside) = (false, false);
            foreach (var herd in herds) home |= herd.DistanceTo(at) <= PeaceWithin;
            foreach (var place in places) beside |= place.DistanceTo(at) <= PeaceWithin;
            if (home || beside) near.Add(new(who, home, beside));
        }
        return near;
    }

    private void Calms(EntityId who, bool home, bool beside, IReadOnlyList<EntityId> bodies)
    {
        // Not between those that have come for one of them and what they came for.
        if (_raiders.Contains(who)) return;
        try
        {
            if (Creatures.Of(who).Inspect() is not { } creature || Creatures.Template(creature.Template) is not { } kind || kind.Flags.HasFlag(CreatureFlags.Weakspot)) return;
            var helps = beside && !_guarded.Contains(who) && Helpers.Is(creature);
            if (!helps && !(home && Foes.Is(creature))) return;
            foreach (var body in bodies)
                if (body != who) Factions.RelatePair(who, body, Relation.Neutral, PeaceLasts);
            // That doesn't take a target from it that it has already.
            if (helps && bodies.Contains(creature.Target)) Creatures.Of(who).ForgetTarget(creature.Target);
        }
        // One of the two is gone since.
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException) { log.Debug($"A creature near wild animals: {e.Message}"); }
    }

    /// <summary>Kiln notes from here on who has called what, or the first totem of a session is nobody's.</summary>
    private void FollowsOwners()
    {
        try { Abilities.EnableOwnerResolution(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Debug($"Whose summons these are: {e.Message}"); }
    }

    /// <summary>Who really deals a blow at one of these animals.</summary>
    private WildBlow BlowOf(EntityHurtEvent e)
    {
        HitCause? cause = null;
        try { cause = Abilities.CauseOf(e); }
        catch (Exception x) when (x is KilnUnavailableException or InvalidOperationException) { log.Debug($"What struck a wild animal: {x.Message}"); }
        // A wound that goes on bleeding may name the player alone, and what made it only as where it comes from.
        var by = e.Attacker.IsPlayer && cause is { OriginEntity: { IsNone: false, IsPlayer: false } from } && Helpers.Find(from) is { HasAi: true } ? from : e.Attacker;
        var creature = Helpers.Find(by);
        WildBlow blow = new(by, e.OwnerPlayer, creature is { HasAi: true } ? creature.Faction : null, cause?.Kind == HitCauseKind.Summon);
        if (!_saidHelper && Helpers.Deals(blow))
        {
            _saidHelper = true;
            log.Info($"A player's helper struck a wild animal, and that does nothing: {creature?.TemplateName ?? cause?.TemplateName ?? "unknown"} ({by}) at {_bodies.GetValueOrDefault(e.Target)?.Mount.Key ?? "one"} {e.Target}. Said once in each world.");
        }
        return blow;
    }
}
