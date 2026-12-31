// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Kiln adapter for <see cref="RunawayLife"/>: spawning bare unhurtable runaway/fleeing bodies, map marks and win-back prompts.</summary>
internal sealed class LiveRunaways(LiveWorld world, LiveSaddle saddle, LivePlaces places, LiveCare care, OwnDragons own, LiveOwnDragons nest, Logger log) : IRunawayHost
{
    private const string RunawayTag = "kiln.warhorse.runaway";
    private const long AsksAgainMs = 3000;
    private const int TellsStanding = 10;
    private const double ChestHeight = 1.1;
    private const uint RunawayMarkColor = 0xE8823AFF;

    private sealed class TrackedRunaway(EntityRef entity, Mount mount, bool isDragon)
    {
        internal EntityRef Ref => entity.HasSerial ? entity : entity = EntityRef.Of(entity.Id);
        internal Mount Mount => mount;
        internal bool IsDragon => isDragon;
        internal ControlLeaseId? Lease;
        internal long AsksAt;
        internal WildStep Told;
        internal int Same;
        internal bool Shows = true;
    }

    private readonly Dictionary<EntityId, TrackedRunaway> _bodies = [];
    private IDisposable? _hurtGuard;
    private EntityId[] _guarded = [];
    private RunawayLife? _life;
    private HomeLife? _home;

    internal RunawayLife Life => _life ??= new RunawayLife(this);
    internal void AttachHome(HomeLife home) => _home = home;

    internal void Tick(double seconds)
    {
        Life.Tick(seconds);
        SyncGuard();
    }

    private static bool WorldIsGone => Lifecycle.Phase is ServerPhase.Stopping or ServerPhase.Idle;

    internal void Reset()
    {
        try { _life?.Reset(); }
        finally
        {
            try { _hurtGuard?.Dispose(); }
            catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"Runaway hurt guard cleanup failed: {e.Message}"); }
            _hurtGuard = null;
            _guarded = [];
            foreach (var kv in _bodies.ToArray())
            {
                try { DespawnRunawayBody(kv.Key, kv.Value.IsDragon); }
                catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"Runaway body {kv.Key} cleanup failed: {e.Message}"); }
            }
            _bodies.Clear();
        }
    }

    internal void HandleAlert(EntityId player, TrackedMount mount, CareRunawayAlert alert, CareNeedKind need) =>
        Life.OnAlert(player, mount, alert, need);

    internal void HandleDue(EntityId player, TrackedMount mount, CareNeedKind cause) =>
        _ = Life.TriggerRunawayAsync(player, mount, cause);

    internal StableReply MarkOnMap(EntityId player, Guid mountId) => Life.MarkOnMap(player, mountId);

    // -------------------------------------------------------------------------------------------------- IRunawayHost

    public bool Ready => world.Ready;
    public HorseRules Rules => world.Rules;
    public DateTime UtcNow => world.UtcNow;
    public IEnumerable<EntityId> InGamePlayers => world.InGame;
    public CharacterKey CharacterOf(EntityId player) => world.CharacterOf(player);
    public WorldPosition? PositionOf(EntityId entity) => world.PositionOf(entity);
    public PlaceBook Places => places.Book;

    public IReadOnlyList<TrackedMount> RunawayMountsOf(EntityId player) =>
        care.MountsOf(player, runawaysOnly: true);

    public TrackedMount? CurrentMount(EntityId player, TrackedMount mount) =>
        care.MountsOf(player).FirstOrDefault(m => m.Id == mount.Id && m.IsDragon == mount.IsDragon);

    public (Probe Found, WorldPosition At) SampleSafeGround(double x, double z, double fromY, bool arriving = false)
    {
        var (found, ground) = world.Ground(new WorldPosition(x, fromY, z), 240.0, waits: true);
        if (found != Probe.Yes) return (found, default);
        // Recheck height on arrival. An owner standing on the mark, or building there
        // after departure, must not block recovery of an already saved runaway.
        if (arriving) return (Probe.Yes, ground);
        if (Bases.Available && Bases.At(ground) is not null) return (Probe.No, default);
        var tar = world.AwaitsTar(ground);
        if (tar != Probe.No) return (tar == Probe.Later ? Probe.Later : Probe.No, default);
        if (Queries.WaterAvailable)
        {
            var water = Queries.WaterDepth(ground);
            if (!water.Ok) return (Probe.Later, default);
            if (water.Wet) return (Probe.No, default);
        }
        if (Capabilities.Is("queries.shroud"))
        {
            var shroud = Queries.ShroudAt(ground with { Y = ground.Y + 1 });
            if (!shroud.Ok) return (Probe.Later, default);
            if (shroud.Deadly) return (Probe.No, default);
        }
        return (world.NothingStands(ground, ground, EntityId.None, EntityId.None), ground);
    }

    public (WorldPosition At, double Yaw)? VacateHomeBody(CharacterKey owner, Guid mountId, bool isDragon) =>
        _home?.VacateForRunaway(owner, mountId, isDragon);

    public bool ReturnWornArmor(EntityId player, TrackedMount mount)
    {
        // Dismissal may have yielded. Never strip a replacement with the same ID.
        if (mount.IsDragon)
        {
            if (nest.StallOf(player)?.Chosen is not { } dragon || dragon.Id != mount.Id || dragon.Care != mount.Care) return false;
            if (dragon.Armor is not { Length: > 0 } armor) return true;
            if (Stable.Returns(player, armor) is not null) return false;
            dragon.Armor = null;
            places.Book.SyncMount(mount.Owner, dragon.Id, isDragon: true, dragon.Name, dragon.Color, null);
            return true;
        }
        var stable = world.StableOf(mount.Owner);
        if (stable.Find(mount.Id) is not { } horse || horse.Care != mount.Care) return false;
        if (horse.Armor is not { Length: > 0 } worn) return true;
        stable.Owe(worn);
        horse.Armor = null;
        horse.Look = null;
        places.Book.SyncMount(mount.Owner, horse.Id, isDragon: false, horse.Name, horse.Coat, null);
        return true;
    }

    public async Task<bool> DismissOutMountAsync(EntityId player, TrackedMount mount)
    {
        if (!mount.IsOut) return true;
        try
        {
            if (mount.IsDragon)
                return own.DropForRunaway(player, mount.Id);

            var keeper = world.Herd?.Keeper;
            var live = keeper?.Bodies.FirstOrDefault(b => b.Owner == mount.Owner && b.Id == mount.Id);
            if (live is not { Horse.IsNone: false }) return true;
            if (!world.RiderOf(live.Value.Horse).IsNone) return false;
            if (world.StableOf(mount.Owner).Chosen != mount.Id) return false;
            return (await Stable.SendHome(player)).Ok;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Warn($"Dismissing mount {mount.Id} for runaway failed: {e.Message}");
            return false;
        }
    }

    public async Task<EntityId> SpawnRunawayBody(string coat, bool isDragon, WorldPosition at, double yaw)
    {
        if (isDragon)
        {
            var color = DragonBook.Names.Contains(coat) ? coat : DragonBook.Names[0];
            var body = await nest.SpawnAmbientDragon(color, armor: null, at, yaw);
            if (!body.IsNone) _bodies[body] = new TrackedRunaway(EntityRef.Of(body), Mounts.Default, isDragon: true);
            return body;
        }
        if (!Capabilities.Is("kiln.creatures") || !Creatures.Available || !Spawn.Available) return EntityId.None;
        coat = Liveries.Known(coat);
        if (Blocks.Find(WildKinds.CreatureOf(coat), Mounts.Of(coat).ModId) is not CreatureHandle handle) return EntityId.None;
        try
        {
            var body = await handle.Spawn(at, (float)yaw, new CreatureSpawnOptions { Tag = RunawayTag, Flags = SpawnFlags.Transient, DespawnOnUnload = true });
            if (body.IsNone) return EntityId.None;
            var mount = Mounts.Of(coat);
            _bodies[body] = new TrackedRunaway(EntityRef.Of(body), mount, isDragon: false);
            try
            {
                var creature = Creatures.Of(body);
                creature.Faction = Faction.PlayerAlly;
                creature.Loot.Disabled = true;
                creature.XpFactor = 0;
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or KeyNotFoundException or NotSupportedException) { }
            return body;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Info($"Runaway mount could not spawn at {at}: {e.Message}");
            return EntityId.None;
        }
    }

    public void DespawnRunawayBody(EntityId body, bool isDragon)
    {
        var had = _bodies.Remove(body, out var mine);
        if (isDragon)
        {
            try
            {
                if (!WorldIsGone) saddle.RemoveOffer(body);
                nest.DespawnAmbientDragon(body);
            }
            catch (KilnUnavailableException) when (WorldIsGone) { log.Info("A runaway dragon goes with the world that is being closed."); }
            return;
        }
        if (!had) return;
        try
        {
            if (WorldIsGone)
            {
                saddle.ForgetReins(body);
                return;
            }
            saddle.RemoveOffer(body);
            if (Capabilities.Is("identity.entities") && mine!.Ref.IsAlive) saddle.FreeReins(body);
            else saddle.ForgetReins(body);
            if (mine!.Lease is { } lease && Capabilities.Is("kiln.creature_control")) _ = CreatureControl.Release(lease);
            if (Capabilities.Is("spawn.destroy") && Capabilities.Is("identity.entities")) Spawn.DestroyIfAlive(mine.Ref);
        }
        catch (KilnUnavailableException) when (WorldIsGone)
        {
            saddle.ForgetReins(body);
            log.Info("A runaway mount goes with the world that is being closed.");
        }
    }

    public EntityTransform? TransformOf(EntityId body) =>
        _bodies.TryGetValue(body, out var mine) && mine.Ref.IsAlive ? world.TransformOf(body) : null;

    public bool IsExact(EntityId body) =>
        _bodies.TryGetValue(body, out var mine) && !mine.IsDragon && mine.Shows && saddle.GoesAtAnySpeed(body, mine.Mount);

    public bool Steer(EntityId body, in WildStep step, bool isDragon, bool fleeing)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.Ref.IsAlive) return false;
        if (isDragon)
        {
            if (fleeing) nest.FlyAwayAmbientDragon(body, step.Yaw);
            else nest.ShowAmbientDragon(body, step.Yaw, sleeping: false, began: false);
            return true;
        }
        try
        {
            if (Holds(mine) is not { } state) return false;
            mine.Shows = saddle.Show(body, saddle.Mixes ? step.Shows : Goes.Plain(step.Shows, step.Gait));
            if (step.Bend != 0 || step.Gait is not null) saddle.Bend(body, step.Bend, gait: step.Gait);
            else if (mine.Told.Bend != 0) saddle.Straightens(body);
            mine.Same = step.Speed == 0 && mine.Told.Speed == 0 && Math.Abs(step.Yaw - mine.Told.Yaw) < 0.1 ? mine.Same + 1 : 0;
            mine.Told = step;
            return mine.Same > TellsStanding || saddle.Drive(body, mine.Mount, state, new HandlingOrder(step.Speed > 0 ? Way(step.Way) : Vector2.Zero, Way(step.Yaw), step.Speed, false));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    public Probe StepClear(WorldPosition origin, double yaw, double distance, Mount mount)
    {
        var to = Flat.Of(origin).Along(yaw, distance);
        var (found, ground) = world.Ground(new WorldPosition(to.X, origin.Y + WildNumbers.StepUp, to.Z), 2 * WildNumbers.StepUp);
        if (found != Probe.Yes) return found;
        if (world.DeepWater(ground) || world.InTar(ground)) return Probe.No;
        return world.Clear(origin with { Y = origin.Y + ChestHeight }, ground with { Y = ground.Y + ChestHeight });
    }

    public bool OfferWinBack(EntityId body, TrackedMount mount, Action<EntityId> onFeed, out string? reason)
    {
        reason = "prompts unavailable";
        if (body.IsNone || !saddle.Prompts.Available) return false;
        var ownerPlayer = world.PlayerOf(mount.Owner);
        var key = mount.Mount?.Words["prompt/feed"] ?? "prompt/feed";
        if (mount.Mount is not null) saddle.Speaks(body, mount.Mount, "prompt/feed", EntityId.None);
        void Accept(OfferAccepted a) => onFeed(a.Player);
        return saddle.TryAddOffer(body, Texts.For(ownerPlayer, key), Accept, CareTicker.HandFeedReach, out reason) ||
            saddle.TryAddOffer(body, null, Accept, CareTicker.HandFeedReach, out reason);
    }

    public bool HasOffer(EntityId body) => Offers.Available && Offers.IsActive(body);

    public void ClearOffer(EntityId body)
    {
        if (body.IsNone || WorldIsGone) return;
        try { saddle.RemoveOffer(body); }
        catch (KilnUnavailableException) when (WorldIsGone) { }
    }

    public Task<double?> TakeFeedFromPlayer(EntityId player, IReadOnlyList<(uint Item, double Worth)> foods) =>
        care.TakeFeedFromPlayer(player, foods);

    public Marked SendMapMark(EntityId player, string key, WorldPosition at, string label)
    {
        if (!Capabilities.Is("markers.send")) return Marked.Nowhere;
        try
        {
            var mark = new MarkerSpec(key, at, label, MarkerIcon.None, MarkerSurface.Compass, Priority: 25, Rgba: RunawayMarkColor);
            if (Pin() is { } pin)
            {
                var onMap = mark with { Icon = pin, Surfaces = MarkerSurface.Map | MarkerSurface.Compass };
                if (Markers.Send(player, onMap with { MapLabel = MarkerMapLabel.NativeTooltip }).Ok || Markers.Send(player, onMap).Ok)
                    return Marked.Map;
            }
            return Markers.Send(player, mark).Ok ? Marked.Compass : Marked.Nowhere;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Warn($"Runaway map mark failed: {e.Message}");
            return Marked.Nowhere;
        }
    }

    public void ClearMapMark(EntityId player, string key)
    {
        if (WorldIsGone || !Capabilities.Is("markers.send")) return;
        try { _ = Markers.Unsend(player, key); }
        catch (KilnUnavailableException) when (WorldIsGone) { }
    }

    public void Tell(EntityId player, StableReply reply) => world.Tell(player, reply);
    public void NotifyChanged(EntityId player) => world.Herd?.Keeper.NoteChange(player);
    public void Warn(string message) => log.Warn(message);

    // ------------------------------------------------------------------------------------------------------- internals

    private void SyncGuard()
    {
        var bodies = _bodies.Where(kv => !kv.Value.IsDragon).Select(kv => kv.Key).ToArray();
        if (bodies.SequenceEqual(_guarded) && (_hurtGuard is not null || bodies.Length == 0)) return;
        _hurtGuard?.Dispose();
        _hurtGuard = null;
        _guarded = bodies;
        if (bodies.Length > 0 && world.CombatReady)
        {
            _hurtGuard = Events.On<EntityHurtEvent>(e =>
            {
                if (_bodies.ContainsKey(e.Target)) e.Cancel();
            }, EventFilter.ForEntities(bodies));
        }
    }

    private static MarkerIcon? Pin()
    {
        if (!Capabilities.Is("markers.catalog") || !Markers.Icons.IsReady) return null;
        foreach (var name in (string[])["icon_goal", "icon_chest"])
            if (Markers.Icons.Resolve(name) is { Ok: true, Icon: { } one }) return one.Icon;
        return null;
    }

    private static ControlLeaseSnapshot? Holds(TrackedRunaway mine)
    {
        if (mine.Lease is not { } lease)
        {
            var now = Environment.TickCount64;
            if (now < mine.AsksAt) return null;
            mine.AsksAt = now + AsksAgainMs;
            if (CreatureControl.Acquire(mine.Ref, ControlRole.PetFollow, CreatureControl.NewRequestId()) is { Ok: true } got)
                mine.Lease = got.Lease;
            return null;
        }
        if (CreatureControl.Inspect(lease) is { IsTerminal: false } state) return state.CanDrive ? state : null;
        mine.Lease = null;
        return null;
    }

    private static Vector2 Way(double yaw)
    {
        var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
        return new((float)sin, (float)cos);
    }
}
