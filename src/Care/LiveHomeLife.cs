// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Kiln adapter for <see cref="HomeLife"/>: spawns unhurtable non-pet stabled mounts and drives them via <see cref="LiveSaddle"/> / <see cref="LiveOwnDragons"/>.</summary>
internal sealed class LiveHomeLife(LiveWorld world, LiveSaddle saddle, LivePlaces places, LiveCare care, OwnDragons own, LiveOwnDragons nest, Logger log) : IHomeLifeHost
{
    private const string HomeTag = "kiln.warhorse.home";
    private const long AsksAgainMs = 3000;
    private const int TellsStanding = 10;
    private const double ChestHeight = 1.1;

    private sealed class TrackedBody(EntityRef entity, Mount mount, bool isDragon, PlaceEntry place)
    {
        internal EntityRef Ref => entity.HasSerial ? entity : entity = EntityRef.Of(entity.Id);
        internal Mount Mount => mount;
        internal bool IsDragon => isDragon;
        internal PlaceEntry Place => place;
        internal ControlLeaseId? Lease;
        internal long AsksAt;
        internal WildStep Told;
        internal int Same;
        internal bool Shows = true;
        internal HomeBodyPose LastPose = HomeBodyPose.Stand;
        internal double? StrideFloor;
    }

    private readonly Dictionary<EntityId, TrackedBody> _bodies = [];
    private readonly LiveDust _terrain = new(log);
    private readonly Dictionary<(int X, int Z), (double ExpiresAt, bool Raining)> _weatherCache = [];
    private IDisposable? _hurtGuard;
    private EntityId[] _guarded = [];
    private HomeLife? _life;
    private double _weatherClock;
    private int _placementChecksLeft;
    internal Func<CharacterKey, Guid, bool, bool>? HasActiveRunaway { get; set; }

    internal HomeLife Life => _life ??= new HomeLife(places.Book, this);

    internal void Tick(double seconds)
    {
        if (double.IsFinite(seconds) && seconds > 0) _weatherClock += seconds;
        _placementChecksLeft = 1;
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
            catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"Home hurt guard cleanup failed: {e.Message}"); }
            _hurtGuard = null;
            _guarded = [];
            foreach (var kv in _bodies.ToArray())
            {
                try { DespawnBody(kv.Key, kv.Value.IsDragon); }
                catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"Home body {kv.Key} cleanup failed: {e.Message}"); }
            }
            _bodies.Clear();
            _weatherCache.Clear();
            _weatherClock = 0;
        }
    }

    // --------------------------------------------------------------------------------------------------- IHomeLifeHost

    public bool Ready => world.Ready;
    public HorseRules Rules => world.Rules;
    public bool IsNight => care.IsNight;

    public IReadOnlyList<WorldPosition> PlayerPositions() => places.PlayerPositions();

    public bool IsMountOut(CharacterKey owner, Guid mountId, bool isDragon)
    {
        if (HasActiveRunaway?.Invoke(owner, mountId, isDragon) == true) return true;
        if (isDragon)
            return own.AwayFromRoost(mountId) || nest.SavedDragon(owner) is not { } dragon ||
                dragon.Id != mountId || dragon.Care?.HasRunAway == true;
        return world.Herd.Keeper.AwayFromHome(owner, mountId);
    }

    public bool IsOwnerOnline(CharacterKey owner) => !world.PlayerOf(owner).IsNone;
    public EntityId OwnerPlayerOf(CharacterKey owner) => world.PlayerOf(owner);
    public WorldPosition? PositionOf(EntityId entity) => world.PositionOf(entity);

    public CareRecord? CareOf(CharacterKey owner, Guid mountId, bool isDragon)
    {
        var player = world.PlayerOf(owner);
        if (player.IsNone) return null;
        if (isDragon) return nest.StallOf(player)?.Chosen is { } d && d.Id == mountId ? (d.Care ??= new CareRecord()) : null;
        return world.StableOf(owner).Find(mountId) is { } h ? (h.Care ??= new CareRecord()) : null;
    }

    public async Task<EntityId> SpawnBody(PlaceEntry place, WorldPosition at, double yaw)
    {
        var wearArmor = world.Rules.MountsWearArmorAtHome;
        if (place.IsDragon)
        {
            var color = place.Record.MountCoat is { Length: > 0 } c && DragonBook.Names.Contains(c) ? c : DragonBook.Names[0];
            var body = await nest.SpawnAmbientDragon(color, wearArmor ? place.Record.MountArmor : null, at, yaw);
            if (!body.IsNone) _bodies[body] = new TrackedBody(EntityRef.Of(body), Mounts.Default, isDragon: true, place);
            return body;
        }

        if (!Capabilities.Is("kiln.creatures") || !Creatures.Available || !Spawn.Available) return EntityId.None;
        var coat = Liveries.Known(place.Record.MountCoat);
        if (Blocks.Find(HorseKinds.CreatureOf(coat), Mounts.Of(coat).ModId) is not CreatureHandle handle) return EntityId.None;
        try
        {
            var spawnAt = at with { Y = at.Y + 0.05 };
            var body = await handle.Spawn(spawnAt, (float)yaw, new CreatureSpawnOptions { Tag = HomeTag, Flags = SpawnFlags.Transient, DespawnOnUnload = true });
            if (body.IsNone) return EntityId.None;

            var mount = Mounts.Of(coat);
            _bodies[body] = new TrackedBody(EntityRef.Of(body), mount, isDragon: false, place);

            // Bare look by default at home so lying clips never clip large armor into the floor; record keeps armor for when mounted or called.
            ApplyHomeLook(body, coat, place.Record.MountArmor, wearArmor);

            // Peaceful ally, no loot, no XP.
            try
            {
                var creature = Creatures.Of(body);
                creature.Faction = Faction.PlayerAlly;
                creature.Loot.Disabled = true;
                creature.XpFactor = 0;
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or KeyNotFoundException or NotSupportedException)
            {
                log.Debug($"Home body setup for {body}: {e.Message}");
            }
            return body;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Info($"A stabled mount could not spawn at {at}: {e.Message}");
            return EntityId.None;
        }
    }

    private void ApplyHomeLook(EntityId body, string coat, string? savedArmor, bool wearArmor)
    {
        var armor = wearArmor && savedArmor is { Length: > 0 } a ? a : null;
        var model = armor is not null
            ? HorseModels.Made.ModelOn(coat, coat, armor)
            : HorseModels.Made.BareModelOn(coat);
        world.SetLook(body, model);
    }

    public void DespawnBody(EntityId body, bool isDragon)
    {
        var had = _bodies.Remove(body, out var mine);
        if (isDragon)
        {
            try { nest.DespawnAmbientDragon(body); }
            catch (KilnUnavailableException) when (WorldIsGone) { log.Info("A roost dragon goes with the world that is being closed."); }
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
            log.Info("A stabled mount goes with the world that is being closed.");
        }
    }

    public void SyncBodyArmor(EntityId body, PlaceEntry place, bool wearArmor)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.Ref.IsAlive) return;
        if (place.IsDragon)
        {
            var color = place.Record.MountCoat is { Length: > 0 } c && DragonBook.Names.Contains(c) ? c : DragonBook.Names[0];
            _ = nest.Dresses(body, color, wearArmor ? place.Record.MountArmor : null);
            return;
        }
        var coat = Liveries.Known(place.Record.MountCoat);
        ApplyHomeLook(body, coat, place.Record.MountArmor, wearArmor);
    }

    public EntityTransform? TransformOf(EntityId body) =>
        _bodies.TryGetValue(body, out var mine) && mine.Ref.IsAlive ? world.TransformOf(body) : null;

    public bool IsExact(EntityId body) =>
        _bodies.TryGetValue(body, out var mine) && !mine.IsDragon && mine.Shows && saddle.GoesAtAnySpeed(body, mine.Mount);

    public bool Steer(EntityId body, in WildStep step, bool isDragon, HomeBodyPose pose)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.Ref.IsAlive) return false;
        if (isDragon)
        {
            var sleeping = pose is HomeBodyPose.Sleep or HomeBodyPose.Nap;
            var changed = pose != mine.LastPose;
            mine.LastPose = pose;
            nest.ShowAmbientDragon(body, step.Yaw, sleeping, changed);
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

    public void ShowDragon(EntityId body, double yaw, HomeBodyPose pose, HomePosture posture, string? clipName)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.Ref.IsAlive || !mine.IsDragon) return;
        mine.LastPose = pose;
        nest.ShowAmbientDragon(body, yaw, posture, clipName);
    }

    public void MoveDragon(EntityId body, double yaw, double speed, double turn, HomeBodyPose pose, HomePosture posture, string? clipName)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.Ref.IsAlive || !mine.IsDragon) return;
        mine.LastPose = pose;
        nest.MoveAmbientDragon(body, yaw, speed, turn, posture, clipName, mine.StrideFloor);
    }

    public Probe StepClear(WorldPosition origin, double yaw, double distance, Mount mount)
    {
        var to = Flat.Of(origin).Along(yaw, distance);
        var (found, ground) = world.Ground(new WorldPosition(to.X, origin.Y + WildNumbers.StepUp, to.Z), 2 * WildNumbers.StepUp);
        if (found != Probe.Yes) return found;
        if (world.DeepWater(ground) || world.InTar(ground)) return Probe.No;
        return world.Clear(origin with { Y = origin.Y + ChestHeight }, ground with { Y = ground.Y + ChestHeight });
    }

    public Probe YardStepClear(WorldPosition origin, double yaw, double distance, Mount mount, EntityId self, EntityId placeProp)
    {
        if (_placementChecksLeft <= 0) return Probe.Later;
        var path = CheckYardStride(world, origin, yaw, distance, mount, out var ground);
        if (path != Probe.Yes) return path;
        _placementChecksLeft--;
        return world.NothingStands(origin, ground, self, placeProp, requireClearance: true);
    }

    internal static Probe CheckYardStride(IArrivalHost world, WorldPosition origin, double yaw, double distance, Mount mount, out WorldPosition ground)
    {
        // Looking only at the far end misses a strip of water, tar or missing floor in the middle.
        ground = origin;
        var count = Math.Max(1, (int)Math.Ceiling(distance));
        const double step = 0.65;
        for (var i = 1; i <= count; i++)
        {
            var to = Flat.Of(origin).Along(yaw, distance * i / count);
            var (found, next) = world.Ground(new WorldPosition(to.X, ground.Y + step, to.Z), 2 * step);
            if (found != Probe.Yes) return found;
            if (Math.Abs(next.Y - ground.Y) > step || world.DeepWater(next) || world.InTar(next)) return Probe.No;
            ground = next;
        }
        var ray = world.Clear(origin with { Y = origin.Y + ChestHeight }, ground with { Y = ground.Y + ChestHeight });
        if (ray != Probe.Yes) return ray;
        return world.Clear(ground with { Y = ground.Y + 0.8 }, ground with { Y = ground.Y + Math.Max(mount.Headroom, 1.8) });
    }

    public bool GrassAt(WorldPosition at) =>
        _terrain.Below(at with { Y = at.Y + 0.5 }, 1.2) is (GroundKind.Grass, not null);

    public bool IsInsideBase(Guid baseId, WorldPosition at)
    {
        if (baseId == Guid.Empty || WorldIsGone || !Bases.Available) return false;
        try { return Bases.At(at) is { } b && b.Id.Value == baseId; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    public bool IsRainingAt(WorldPosition at)
    {
        if (WorldIsGone || !Capabilities.Is("time.wind")) return false;
        var cell = ((int)Math.Floor(at.X / 32.0), (int)Math.Floor(at.Z / 32.0));
        if (_weatherCache.TryGetValue(cell, out var cached) && _weatherClock < cached.ExpiresAt)
            return cached.Raining;
        try
        {
            var weather = Time.WeatherAt(at);
            var rain = weather is { } w && (w.Rain >= 0.35f || w.Blizzard >= 0.35f);
            if (_weatherCache.Count >= 128) _weatherCache.Clear();
            _weatherCache[cell] = (_weatherClock + 5.0, rain);
            return rain;
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    public Probe DragonHasRoom(WorldPosition at, double yaw, double size, EntityId self) => StandRoom(world, at, yaw, size);

    public Probe DragonTurnClear(WorldPosition at, double yaw, double size) => StandRoom(world, at, yaw, size);

    public Probe DragonStretchClear(WorldPosition at, double yaw, double size)
    {
        var s = Math.Max(size, 0.1);
        var rad = yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        var (rx, rz) = (cos, -sin);
        var side = DragonHome.StretchSideClearance * s;
        var wy = at.Y + (DragonHome.StretchWingMinHeight + 0.3) * s;
        var left = world.Clear(new(at.X, wy, at.Z), new(at.X - side * rx, wy, at.Z - side * rz));
        if (left != Probe.Yes) return left;
        var right = world.Clear(new(at.X, wy, at.Z), new(at.X + side * rx, wy, at.Z + side * rz));
        if (right != Probe.Yes) return right;
        return world.Clear(at with { Y = at.Y + DragonHome.StretchWingMinHeight * s }, at with { Y = at.Y + DragonHome.StretchHeadroom * s });
    }

    internal static Probe StandRoom(IArrivalHost world, WorldPosition at, double yaw, double size)
    {
        var s = Math.Max(size, 0.1);
        var (found, ground) = world.Ground(new WorldPosition(at.X, at.Y + 3.0 * s, at.Z), 6.0 * s);
        if (found != Probe.Yes) return found;
        if (Math.Abs(ground.Y - at.Y) > DragonHome.MaxStepUp * s || world.DeepWater(ground) || world.InTar(ground)) return Probe.No;

        var rad = yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        var (rx, rz) = (cos, -sin); // local right
        var (fx, fz) = (sin, cos);  // local forward
        var bw = DragonHome.BodyHalfWidth * s;
        var bl = DragonHome.BodyHalfLength * s;
        var ww = DragonHome.WingHalfWidth * s;
        var wb = DragonHome.WingBackOffset * s;
        var maxSlope = DragonHome.MaxSpotSlopeHeight * s;

        // Firm, even footing across body footprint.
        ReadOnlySpan<(double X, double Z)> corners = [(bw, 0), (-bw, 0), (0, bl), (0, -bl)];
        foreach (var (lx, lz) in corners)
        {
            var px = ground.X + lx * rx + lz * fx;
            var pz = ground.Z + lx * rz + lz * fz;
            var (cf, cg) = world.Ground(new WorldPosition(px, ground.Y + 3.0 * s, pz), 6.0 * s);
            if (cf != Probe.Yes) return cf;
            if (world.DeepWater(cg) || world.InTar(cg) || Math.Abs(cg.Y - ground.Y) > maxSlope) return Probe.No;
        }

        // Headroom (~5 m high at size 1).
        var headroom = world.Clear(ground with { Y = ground.Y + 0.8 * s }, ground with { Y = ground.Y + DragonHome.Headroom * s });
        if (headroom != Probe.Yes) return headroom;

        // Body width and length clearance.
        var by = ground.Y + DragonHome.BodyCheckHeight * s;
        var bodyAcross = world.Clear(new(ground.X - bw * rx, by, ground.Z - bw * rz), new(ground.X + bw * rx, by, ground.Z + bw * rz));
        if (bodyAcross != Probe.Yes) return bodyAcross;
        var bodyAlong = world.Clear(new(ground.X - bl * fx, by, ground.Z - bl * fz), new(ground.X + bl * fx, by, ground.Z + bl * fz));
        if (bodyAlong != Probe.Yes) return bodyAlong;

        // Folded wing clearance at center and behind origin.
        var wy = ground.Y + DragonHome.WingCheckHeight * s;
        var wingsMid = world.Clear(new(ground.X - ww * rx, wy, ground.Z - ww * rz), new(ground.X + ww * rx, wy, ground.Z + ww * rz));
        if (wingsMid != Probe.Yes) return wingsMid;
        var backX = ground.X - wb * fx;
        var backZ = ground.Z - wb * fz;
        return world.Clear(new(backX - ww * rx, wy, backZ - ww * rz), new(backX + ww * rx, wy, backZ + ww * rz));
    }

    public Probe DragonStepClear(WorldPosition from, double yaw, double distance, double size, EntityId self)
    {
        if (!_bodies.TryGetValue(self, out var body)) return Probe.No;
        var roost = body.Place.LiveEntity;
        if (roost.IsNone) return Probe.Later;
        // Voxel rays miss fences and other placed objects. The placement
        // query must exclude both the dragon and her live roost entity (never a stale spawn-time id).
        var wandering = body.Place.WandersAtHome && Rules.MountsMayWanderAtHome ||
            _life?.BodyOf(body.Place.Owner, body.Place.MountId, true)?.WasWandering == true;
        var result = CheckStride(world, from, yaw, distance, size, out var floor,
            wandering || Capabilities.Is("queries.placement_exclusions") ? (a, b) => world.NothingStands(a, b, self, roost, wandering) : null);
        if (result == Probe.Yes) body.StrideFloor = floor;
        return result;
    }

    internal static Probe CheckStride(IArrivalHost world, WorldPosition from, double yaw, double distance, double size, out double floor,
        Func<WorldPosition, WorldPosition, Probe>? obstacles = null)
    {
        floor = from.Y;
        var s = Math.Max(size, 0.1);
        // A four-metre look ahead can cover several stairs or a hole. Check
        // each foothold and steer to the first one, never to the far landing.
        var maxStep = DragonHome.MaxStepUp * s;
        var samples = Math.Max(1, (int)Math.Ceiling(distance / s));
        var ground = from;
        for (var i = 1; i <= samples; i++)
        {
            var to = Flat.Of(from).Along(yaw, distance * i / samples);
            var above = maxStep + 0.1 * s;
            var (found, next) = world.Ground(new WorldPosition(to.X, ground.Y + above, to.Z), 2 * above);
            if (found != Probe.Yes) return found;
            if (Math.Abs(next.Y - ground.Y) > maxStep || world.DeepWater(next) || world.InTar(next)) return Probe.No;
            if (i == 1)
            {
                floor = next.Y;
                if (obstacles is not null && obstacles(from, next) is var free && free != Probe.Yes) return free;
            }
            ground = next;
        }
        if (Math.Abs(ground.Y - from.Y) > Math.Max(maxStep, OwnNumbers.WalksSteep * distance)) return Probe.No;
        var low = world.Clear(new(from.X, from.Y + 0.7 * s, from.Z), ground with { Y = ground.Y + 0.7 * s });
        if (low != Probe.Yes) return low;

        var rad = yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        var (rx, rz) = (cos, -sin);
        var bw = DragonHome.BodyHalfWidth * s;
        var ww = DragonHome.WingHalfWidth * s;
        var by = DragonHome.BodyCheckHeight * s;
        var wy = DragonHome.WingCheckHeight * s;

        // Body rays (center, left, right).
        foreach (var off in (ReadOnlySpan<double>)[0, -bw, bw])
        {
            var c = world.Clear(
                new(from.X + off * rx, from.Y + by, from.Z + off * rz),
                new(ground.X + off * rx, ground.Y + by, ground.Z + off * rz));
            if (c != Probe.Yes) return c;
        }

        // Wing clearance rays (left, right).
        foreach (var off in (ReadOnlySpan<double>)[-ww, ww])
        {
            var c = world.Clear(
                new(from.X + off * rx, from.Y + wy, from.Z + off * rz),
                new(ground.X + off * rx, ground.Y + wy, ground.Z + off * rz));
            if (c != Probe.Yes) return c;
        }

        // Headroom at destination.
        return world.Clear(ground with { Y = ground.Y + 0.8 * s }, ground with { Y = ground.Y + DragonHome.Headroom * s });
    }

    public IReadOnlyList<WorldPosition> OtherMountPositions(EntityId except)
    {
        List<WorldPosition> list = [];
        if (world.Herd?.Keeper.Bodies is { } horses)
        {
            foreach (var h in horses)
                if (h.Horse != except && world.PositionOf(h.Horse) is { } pos) list.Add(pos);
        }
        foreach (var player in world.InGame)
        {
            if (own.RideOf(player) is { Body.IsNone: false } ride && ride.Body != except && world.PositionOf(ride.Body) is { } pos)
                list.Add(pos);
        }
        return list;
    }

    public uint? StateIdOf(Mount mount, string clipName) => LiveCare.StateIdOf(mount, clipName);
    public uint? YardStateIdOf(Mount mount, string clipName) => mount.Yard?.WiredClipId(clipName);
    public bool CanTakeFeed(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods) => care.CanTakeFeed(trough, foods);
    public Task<double?> TakeFeedFromTrough(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods) => care.TakeFeedFromTrough(trough, foods);

    public bool IsNeckPrompt(EntityId body, EntityId prompt) => nest.IsNeckPrompt(body, prompt);

    public bool OfferRide(EntityId body, PlaceEntry place, EntityId ownerPlayer, bool withNeck, Action<EntityId> onMount)
    {
        if (body.IsNone || ownerPlayer.IsNone || !Offers.Available) return false;
        if (place.IsDragon)
        {
            return nest.OfferRoostDragon(body, ownerPlayer, withNeck, p =>
            {
                if (care.TryFeedHomeOnSneak(p, place, body)) return;
                onMount(p);
            });
        }
        var mount = Mounts.Of(Liveries.Known(place.Record.MountCoat));
        saddle.Speaks(body, mount, "prompt/ride", ownerPlayer);
        void Accept(OfferAccepted accepted)
        {
            if (accepted.Entity != body) return;
            if (care.TryFeedHomeOnSneak(accepted.Player, place, body)) return;
            onMount(accepted.Player);
        }
        return saddle.TryAddOffer(body, Texts.For(ownerPlayer, mount.Words["prompt/ride"]), Accept, mount.Times.Reach, out _) ||
            saddle.TryAddOffer(body, null, Accept, mount.Times.Reach, out _);
    }

    public void ClearRideOffer(EntityId body, bool isDragon)
    {
        if (body.IsNone || WorldIsGone) return;
        try
        {
            if (isDragon) nest.ClearRoostDragonOffer(body);
            else saddle.RemoveOffer(body);
        }
        catch (KilnUnavailableException) when (WorldIsGone) { }
    }

    public StableReply? CanMountFromHome(EntityId player, PlaceEntry place, EntityId body)
    {
        if (place.IsDragon) return own.CanMountFromRoost(player, place.MountId, body);
        if (world.Herd is not { } herd) return StableReply.No("horse/not-ready");
        if (herd.Saddle.Carries(player) || herd.Saddle.SitsElsewhere(player))
            return StableReply.No("horse/get-down-first").On(Mounts.Of(Liveries.Known(place.Record.MountCoat)));
        return herd.Keeper.CanMountFromHome(player, place.MountId);
    }

    public void BeginMountFromHome(EntityId player, PlaceEntry place, EntityId body, WorldPosition at, double yaw, string? shownArmor, Func<bool> detach, Action failed)
    {
        if (place.IsDragon)
        {
            var reply = own.MountFromRoost(player, place.MountId, body, at, yaw, shownArmor, () =>
            {
                if (!_bodies.TryGetValue(body, out var mine) || !mine.Ref.IsAlive || !detach()) return false;
                _bodies.Remove(body);
                nest.DetachAmbientDragon(body);
                return true;
            });
            if (reply.Ok) HorseEffects.BurstAt(at, yaw);
            else
            {
                if (reply.Key.Length > 0) world.Tell(player, reply);
                failed();
            }
            return;
        }

        if (world.Herd?.Keeper is not { } keeper)
        {
            failed();
            return;
        }
        _ = RunHandover();

        async Task RunHandover()
        {
            try
            {
                var reply = await keeper.MountFromHome(player, place.MountId, () => DetachNonDragonBody(body, detach), at, yaw);
                if (!reply.Ok)
                {
                    if (reply.Key.Length > 0) world.Tell(player, reply);
                    failed();
                }
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                log.Warn($"Mounting a stabled mount at home failed: {e.Message}");
                failed();
            }
        }
    }

    private (EntityId Body, Action TakeBack)? DetachNonDragonBody(EntityId body, Func<bool> detach)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.Ref.IsAlive || !detach()) return null;
        _bodies.Remove(body);
        saddle.RemoveOffer(body);
        if (Capabilities.Is("identity.entities") && mine.Ref.IsAlive) saddle.FreeReins(body);
        else saddle.ForgetReins(body);
        if (mine.Lease is { } lease && Capabilities.Is("kiln.creature_control")) _ = CreatureControl.Release(lease);
        SyncGuard();
        var entityRef = mine.Ref;
        return (body, () =>
        {
            if (Capabilities.Is("spawn.destroy") && Capabilities.Is("identity.entities")) Spawn.DestroyIfAlive(entityRef);
        });
    }

    public void Tell(EntityId player, StableReply reply) => world.Tell(player, reply);
    public void NotifyChanged(CharacterKey owner) => places.NotifyChanged(owner);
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

    private static ControlLeaseSnapshot? Holds(TrackedBody mine)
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
