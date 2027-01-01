// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The running game, for the parts of the <see cref="Herd"/> that look after a horse nobody rides.</summary>
internal sealed partial class LiveWorld(Mod mod, Logger log) : IStableHost, IArrivalHost, IShelterHost, IHorseGuardHost, IMannersHost, IFollowHost
{
    /// <summary>Steps a move is tried again: a body needs a few before the game lets it be moved.</summary>
    private const int MoveTries = 12;

    /// <summary>Set once the herd is made: it is made with this.</summary>
    internal Herd Herd { get; set; } = null!;
    /// <summary>Set alongside <see cref="Herd"/> for unmounted mount moves that steer or show states.</summary>
    internal LiveSaddle? Saddle { get; set; }

    public HorseRules Rules => Settings.Rules;
    public IArmorHost Armors { get; } = new LiveArmors(mod, log);
    public HorseModels Looks => HorseModels.Made;
    public DateTime UtcNow => DateTime.UtcNow;
    public bool Ready => Game.IsTickThread && Lifecycle.IsServerRunning && Capabilities.Is("kiln.players") && Capabilities.Is("kiln.saves") && Saves.WorldDataReady;
    public bool CombatReady => Capabilities.Is("kiln.combat") && Combat.Available;

    // ---------------------------------------------------------------------------------------------------------- players

    /// <summary>Everybody in the game, and everybody with their character.</summary>
    private readonly Once<EntityId[]> _here = new(static () => Capabilities.Is("kiln.players") ? [.. Players.All.Where(p => p.InGame).Select(p => p.Entity)] : []);
    private readonly Once<(EntityId Player, CharacterKey Is)[]> _whoIs = new(static () => Capabilities.Is("kiln.players") ? [.. Players.All.Where(p => p.InGame).Select(p => (p.Entity, CharacterData.KeyOf(p.Entity)))] : []);

    public CharacterKey CharacterOf(EntityId player)
    {
        if (OneStep.Now == 0) return Capabilities.Is("kiln.players") && Players.Find(player) is { InGame: true } ? CharacterData.KeyOf(player) : CharacterKey.None;
        foreach (var (who, character) in _whoIs.Now)
            if (who == player) return character;
        return CharacterKey.None;
    }

    public PlayerRef RefOf(EntityId player) => PlayerRef.Of(player);

    public IEnumerable<EntityId> InGame => _here.Now;

    public EntityId PlayerOf(CharacterKey character)
    {
        if (character.IsNone) return EntityId.None;
        foreach (var (player, known) in _whoIs.Now)
            if (known == character) return player;
        return EntityId.None;
    }

    // Without the world's data there is nothing to keep: a note that is thrown away, and every request is refused anyway (Ready).
    public HorseRecord RecordOf(CharacterKey character) => Capabilities.Is("kiln.saves") ? _records.Of(character) : new HorseRecord();
    public StableRecord StableOf(CharacterKey character) => Capabilities.Is("kiln.saves") ? _stables.Of(character) : new StableRecord();

    // For a note about the horse that is out an empty one stands in: the stable has a copy of what it says (StableRecord.Agree).
    private readonly Notes<HorseRecord> _records = new("The note about the horse whose turn it is", static c => CharacterData.Get<HorseRecord>(c, HorseRecord.Key), HorseRecord.Unreadable, log.Warn);
    private readonly Notes<StableRecord> _stables = new("The stable", static c => CharacterData.Get<StableRecord>(c, StableRecord.Key), StableRecord.Unreadable, log.Warn);

    /// <summary>The world ends.</summary>
    internal void Forget()
    {
        _here.Forget();
        _whoIs.Forget();
        _fills.Clear();
        _lifting.Clear();
        Arrivals.Clear();
        _records.Forget();
        _stables.Forget();
    }

    public void Tell(EntityId player, StableReply line)
    {
        if (line.Key.Length > 0 && Capabilities.Is("kiln.chat")) Chat.Tell(player, line.For(player));
    }

    // ----------------------------------------------------------------------------------------------------------- places

    public EntityTransform? TransformOf(EntityId entity) => World.Available ? World.Transform(entity) : null;
    public WorldPosition? PositionOf(EntityId entity) => World.Available ? World.Position(entity) : null;

    private static Probe Later(string? reason, bool waits = false) => reason is "BudgetExceeded" or "FrameBudget" || waits && reason == "NotLoaded" ? Probe.Later : Probe.No;

    private const string Outside = "OutOfGrid";
    /// <summary>How far down the top of the world is looked for at once.</summary>
    private const double TopStep = 32;
    /// <summary>The world has no voxels below 0 and none from here up: about 1,000 m, and a dragon over a mountain is higher. Kiln doesn't say how high, only that a place is
    /// outside, and that costs nothing. So it is found out the first time somebody asks from up there.</summary>
    private double _top = double.MaxValue;

    private static double Below(double y) => (Math.Ceiling(y / TopStep) - 1) * TopStep;

    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down) => Ground(from, down, false);

    /// <param name="waits">Kiln fetches a piece of the world with the first question about it, and says until then that it isn't loaded, mostly for a step or two: that is Later then, not "no ground".</param>
    internal (Probe Found, WorldPosition At) Ground(WorldPosition from, double down, bool waits)
    {
        if (!Capabilities.Is("queries.ground")) return (Probe.No, default);
        // Kiln looks no further than MaxRayLength at once, and a dragon is higher up than that: the next look begins where the last one ended. A metre less than that,
        // for Kiln measures it once more in the game's floats, and from over 1,024 m down to below it those 256 m are often a little more: an error, and all dragons stop.
        var (y, top, bottom) = (from.Y, _top, Math.Max(from.Y - down, 0.25));
        while ((y = Math.Min(y, top - 0.5)) > bottom)
        {
            var look = Math.Min(y - bottom, Queries.MaxRayLength - 1);
            var answer = Queries.GroundBelow(new(from.X, y, from.Z), look);
            if (answer is { Ok: false, Reason: Outside })
            {
                top = Below(y);
                continue;
            }
            if (!answer.Ok) return (Later(answer.Reason, waits), default);
            _top = top;
            // A ray that starts inside rock ends where it starts: that is no ground to stand on. Further down it is what the last look just didn't reach.
            if (answer.Hit is { } hit)
            {
                Tar.Saw(hit);
                return hit.Distance > 0.01 || y < from.Y ? (Probe.Yes, hit.Position) : (Probe.No, default);
            }
            y -= look;
        }
        return (Probe.No, default);
    }

    /// <summary>What the server has loaded round its players: what a dragon goes by, high up and far away.</summary>
    internal LoadedLand Land { get; init; } = new();

    /// <summary>The ground under a dragon: read directly where it is loaded, else asked for as everywhere.</summary>
    internal double? GroundFar(WorldPosition from, double down) =>
        Land.Ground(from, down) is { } known ? known.Found ? known.Height : null : Ground(from, down) is (Probe.Yes, var ground) ? ground.Y : null;

    /// <summary>The same for one of the wild that flies: where the land isn't loaded it is asked for, and that is Later.</summary>
    internal (Probe Found, WorldPosition At) FromAbove(WorldPosition from, double down) =>
        Land.Ground(from, down) is not { } known ? Ground(from, down, waits: true) : known.Found ? (Probe.Yes, new(from.X, known.Height, from.Z)) : (Probe.No, default);

    /// <summary>What stands in its way, in the same manner.</summary>
    internal Probe ClearAbove(WorldPosition from, WorldPosition to) =>
        Land.Line(from, to) is not { } known ? Clear(from, to, waits: true) : known.Free ? Probe.Yes : Probe.No;

    /// <summary>One look from one place to another, however far they are apart and however high: the last <see cref="Queries.MaxRayLength"/> before the second place, and nothing
    /// over the top of the world. What is left out is the air a dragon comes out of.</summary>
    internal VoxelRayResult Look(WorldPosition from, WorldPosition to)
    {
        const double most = Queries.MaxRayLength - 1;
        var top = _top;
        while (true)
        {
            if (Math.Min(from.Y, to.Y) >= top - 0.5) return new(true, null, null);
            var (a, b) = (Cut(from, to), Cut(to, from));
            var (x, y, z) = (b.X - a.X, b.Y - a.Y, b.Z - a.Z);
            if (Math.Sqrt(x * x + y * y + z * z) is var far && far > most) a = new(b.X - x * most / far, b.Y - y * most / far, b.Z - z * most / far);
            if (Land.Line(a, b) is { } known) return new(true, null, known.Free ? null : new(known.At, Away(a, known.At), 0, 0));
            if (!Capabilities.Is("queries.voxel_ray")) return new(false, "NotLoaded", null);
            var answer = Queries.RaycastVoxels(a, b);
            if (answer is { Ok: false, Reason: Outside } && Below(Math.Max(a.Y, b.Y)) is var lower && lower - 0.5 > Math.Min(a.Y, b.Y))
            {
                top = lower;
                continue;
            }
            if (answer.Reason != Outside) _top = top;
            return answer;
        }

        static double Away(WorldPosition one, WorldPosition other) => Math.Sqrt(Math.Pow(other.X - one.X, 2) + Math.Pow(other.Y - one.Y, 2) + Math.Pow(other.Z - one.Z, 2));

        WorldPosition Cut(WorldPosition one, WorldPosition other)
        {
            if (one.Y <= top - 0.5) return one;
            var share = (top - 0.5 - one.Y) / (other.Y - one.Y);
            return new(one.X + (other.X - one.X) * share, top - 0.5, one.Z + (other.Z - one.Z) * share);
        }
    }

    public Probe Clear(WorldPosition from, WorldPosition to) => Clear(from, to, false);

    /// <param name="waits">As in <see cref="Ground(WorldPosition, double, bool)"/>: what isn't loaded yet is Later, not "something in the way".</param>
    internal Probe Clear(WorldPosition from, WorldPosition to, bool waits)
    {
        if (!Capabilities.Is("queries.voxel_ray")) return Probe.No;
        var answer = Queries.RaycastVoxels(from, to);
        return !answer.Ok ? Later(answer.Reason, waits) : answer.Hit is null ? Probe.Yes : Probe.No;
    }

    /// <summary>The place a rider's body fills on its way from one spot to the other, looked at for the colliders of whatever stands there: one
    /// question to the game's physics. (Kiln's queries for things by their place look at every one in the world, and in a base that takes
    /// longer than a frame.) Kiln answers one such question in a step, for all mods together: Later is a common answer. What can't be looked
    /// at is free.</summary>
    public Probe NothingStands(WorldPosition from, WorldPosition to, EntityId horse, EntityId rider) =>
        NothingStands(from, to, horse, rider, requireClearance: false);

    internal Probe NothingStands(WorldPosition from, WorldPosition to, EntityId horse, EntityId rider, bool requireClearance)
    {
        if (!Capabilities.Is("queries.ground") || !Capabilities.Is("queries.voxel_ray")) return requireClearance ? Probe.No : Probe.Yes;
        if (requireClearance && !Capabilities.Is("queries.placement_exclusions")) return Probe.No;
        // Kiln looks for the ground under the box first, and wants it within half a metre at every corner: so the box begins half of that over it.
        const double off = 0.25, half = 0.2, height = 1.45;
        var middle = new WorldPosition((from.X + to.X) / 2, (from.Y + to.Y) / 2 + off, (from.Z + to.Z) / 2);
        var body = new BodyPlacementRequest(middle, half + Math.Abs(from.X - to.X) / 2, half + Math.Abs(from.Z - to.Z) / 2, height)
        {
            RequiredCoverage = BodyPlacementCoverage.VoxelSupportSamples | BodyPlacementCoverage.VoxelHeadroomSamples | BodyPlacementCoverage.EntityColliders,
        };
        // Exclude both self and rider / roost: if an exclusion cannot be opened right now, wait instead of colliding with it!
        if (Capabilities.Is("queries.placement_exclusions"))
        {
            ConcurrentEntity? one = null, other = null;
            if (!horse.IsNone)
            {
                if (WorldConcurrent.Open(horse) is not { Status: ReadStatus.Ok } opened) return Probe.Later;
                one = opened.Value;
            }
            if (!rider.IsNone)
            {
                if (WorldConcurrent.Open(rider) is not { Status: ReadStatus.Ok } opened) return Probe.Later;
                other = opened.Value;
            }
            body = body with
            {
                Exclusions = (one, other) switch
                {
                    ({ } a, { } b) => new[] { a, b },
                    ({ } a, null) => new[] { a },
                    (null, { } b) => new[] { b },
                    _ => body.Exclusions,
                },
            };
        }
        var answer = Queries.CheckBodyPlacement(body);
        if (requireClearance)
            return answer.Status switch
            {
                BodyPlacementStatus.Candidate => Probe.Yes,
                BodyPlacementStatus.PendingBudget => Probe.Later,
                _ => Probe.No,
            };
        return answer.Status switch
        {
            // Ground that is too steep for the box says nothing of what stands on it. The ground has been looked at already.
            BodyPlacementStatus.Blocked when answer.Reason is not ("NoVoxelSupport" or "VoxelObstruction") => Probe.No,
            BodyPlacementStatus.PendingBudget => Probe.Later,
            _ => Probe.Yes,
        };
    }

    private LiveSolids? _solids;
    public IHuntLook Around(WorldPosition min, WorldPosition max) => (_solids ??= new(static _ => false, log.Warn)).Begin(min, max, apart: true);

    internal HorseFeet Feet { get; } = new();
    internal ColliderSense Collider { get; } = new();
    internal FightsHold Hold { get; } = new();
    internal LiveTar Tar => _tar ??= new(log, LandLists);
    /// <summary>What the game has written down about its land.</summary>
    internal LandLists LandLists => _landLists ??= new(Beside.World, () => log);
    private LandLists? _landLists;
    private LiveTar? _tar;
    public bool Swims(EntityId horse) => Feet.Swims(horse);
    public bool Loosens(EntityId horse) => Hold.Loosens(horse);

    public double? Depth(WorldPosition feet)
    {
        // A game that never says it has no water for us.
        if (!Capabilities.Is("queries.water") || !Queries.WaterAvailable) return 0;
        var water = Queries.WaterDepth(feet);
        return !water.Ok ? null : water.Wet ? water.Depth : 0;
    }

    public bool DeepWater(WorldPosition at) =>
        Capabilities.Is("queries.ground") && Queries.WaterAvailable && Queries.WaterDepth(at) is { Ok: true, Depth: > 1 };

    /// <summary>The ground there is the game's tar, which swallows whoever stands on it. Whoever has just looked for the ground there doesn't need another look.</summary>
    public bool InTar(WorldPosition ground)
    {
        if (TarBath.Known is not { } bath) return false;
        if (Tar.At(ground, bath) is { } known) return known;
        if (!Capabilities.Is("queries.ground")) return false;
        return Queries.GroundBelow(ground with { Y = ground.Y + 0.5 }, 1.5) is { Ok: true, Hit: { } hit } && Tar.Is(hit.Voxel & 0xFF, bath);
    }

    /// <summary>The same where a wrong "no" spoils it. Kiln answers the first question about a piece of the world with "not loaded" and fetches it then: that is Later, not firm ground. One that flies takes the height of
    /// the ground from what is loaded, without a question, and came down on tar (labs wood-15, pools-1).</summary>
    internal Probe AwaitsTar(WorldPosition ground)
    {
        if (TarBath.Known is not { } bath) return Probe.No;
        if (Tar.At(ground, bath) is not { } known)
        {
            var (found, at) = Ground(ground with { Y = ground.Y + 0.5 }, 1.5, waits: true);
            if (found != Probe.Yes) return found;
            known = Tar.At(at, bath) == true;
        }
        return known ? Probe.Yes : Tar.Reads ? Probe.Later : Probe.No;
    }

    public bool? UnderLowRoof(EntityId player, Mount mount)
    {
        if (!Capabilities.Is("queries.voxel_ray") || PositionOf(player) is not { } feet) return null;
        // From above the player's own head, so that a bed or a cart they stand in is no roof. No answer is no roof either.
        var answer = Queries.RaycastVoxels(feet with { Y = feet.Y + 1.9 }, feet with { Y = feet.Y + mount.Headroom + 0.6 });
        return answer.Ok ? answer.Hit is not null : null;
    }

    public OwnerAir? AirOf(EntityId player)
    {
        // A game that doesn't say it at all: then only roofs count.
        if (!PlayerStates.Available) return OwnerAir.No;
        if (PlayerStates.Read(player) is not { } now) return null;
        // Kiln doesn't count the flight of a builder (and of Creative) as being in the air.
        if (now.Is(PlayerStateId.Gliding) || now.Is(PlayerStateId.LocomotionFlying) || now.Is(PlayerStateId.LocomotionBuildingFlying)) return OwnerAir.Flies;
        // Nobody in a saddle has the ground under their feet: a gallop down a hill is no fall.
        return now.Is(PlayerStateId.Airborne) && !Herd.Saddle.Rides.Any(r => r.Rider == player) ? OwnerAir.Falls : OwnerAir.No;
    }

    /// <summary>Nor where they stand in tar, or swim in it on an animal: the one they call would come out in it.</summary>
    public bool RoomFor(EntityId player, string coat) => UnderLowRoof(player, Mounts.Of(coat)) != true && !(TarBath.Known is { } bath && Tar.Under(player, bath));

    public bool OnTheirFeet(EntityId player)
    {
        if (PlayerStates.Available && PlayerStates.Read(player) is { } now && (now.Is(PlayerStateId.Dead) || now.Is(PlayerStateId.LocomotionSwimming) ||
            now.Is(PlayerStateId.FloatingOnWater) || now.Is(PlayerStateId.UnderWater))) return false;
        return PositionOf(player) is not { } feet || !DeepWater(feet);
    }

    // ----------------------------------------------------------------------------------------------------------- horses

    public EntityId RiderOf(EntityId horse) => Herd.Saddle.RiderOf(horse);
    public StableReply Mount(EntityId player, EntityId horse) => Herd.Saddle.Mount(player, horse);
    public void EndRide(EntityId horse, StableReply why) => Herd.Saddle.EndRide(horse, why);

    // The same bit of the body that Kiln wants to see before it hands a body over.
    public bool? IsAwake(EntityId horse) =>
        Capabilities.Is("kiln.creatures") && Creatures.Available && Creatures.Status is { ReadyBit: true } && World.Available && World.Exists(horse)
            ? Creatures.Of(horse).Inspect()?.Ready : null;

    public bool WaitsOutside(PetId pet) => Herd.Shelter.WaitsOutside(pet);
    public void OwnerOrdered(PetId pet) => Herd.Shelter.Forget(pet);
    public PetOrder? OrderOf(HorseBody horse) => PetDesk.Get(horse.Pet)?.RequestedOrder;
    public void Order(HorseBody horse, PetOrder order) => _ = Herd.Keeper.Send(horse, order);
    public void Send(HorseBody horse, EntityId foe) => _ = foe.IsNone ? Herd.Keeper.CallOff(horse) : Herd.Keeper.Send(horse, PetOrder.Attack, foe);

    public Task<bool> ExpectBody(EntityId player, string livery, WorldPosition? at, double? yaw = null) => Herd.Arrival.Expect(player, livery, at, yaw);
    public void ForgetExpected(EntityId player) => Herd.Arrival.Forget(player);
    public void BodyArrived(EntityId player, EntityId horse, string livery) => Herd.Arrival.Arrived(player, horse, livery);
    public bool OnlyBodyOf(EntityId owner, string livery, WorldPosition made) => Herd.Keeper.OnlyBodyOf(owner, livery, made);
    public async Task NextStep() => await mod.Context.Scheduler.NextTick();

    public void Move(EntityId horse, WorldPosition at, double yawDegrees) => _ = MoveSoon(horse, at, yawDegrees);

    private async Task MoveSoon(EntityId horse, WorldPosition at, double yawDegrees)
    {
        string? why;
        try { why = await MoveWhenItCan(Once, NextStep); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { why = e.Message; }
        catch (OperationCanceledException) { return; }
        if (why is not null) log.Info($"War Horse {horse} stays where it is: {why}");

        async Task<string?> Once()
        {
            if (!Teleport.Available) return "this server can't move it";
            // In the step a body is made, the world may not know it yet.
            if (!World.Exists(horse)) return "it is not there";
            var moved = await Teleport.To(horse, at, new TeleportOptions { YawDegrees = yawDegrees });
            return moved.Ok ? null : moved.Reason ?? "the game refused";
        }
    }

    /// <summary>Tries a move for a few steps. Null once it is done, else why it never was.</summary>
    internal static async Task<string?> MoveWhenItCan(Func<Task<string?>> once, Func<Task> nextStep)
    {
        string? why = null;
        for (var i = 0; i < MoveTries; i++)
        {
            why = await once();
            if (why is null) return null;
            await nextStep();
        }
        return why;
    }

    public IDisposable? Hurry(EntityId horse) => Creatures.Available ? new Haste(horse) : null;

    /// <summary>The gallop of a called horse: Kiln.Pets lets it run at 7.5 m/s, this makes 12 of it and shows the gait of that speed.</summary>
    private sealed class Haste : IDisposable
    {
        private const float Factor = 1.6f;
        private readonly EntityId _horse;
        private AnimationLease? _gait;

        internal Haste(EntityId horse)
        {
            _horse = horse;
            if (Capabilities.Is("kiln.creatures")) Creatures.Of(horse).SpeedFactor = Factor;
            if (Capabilities.Is("anim.nonplayer_identity")) _gait = ActorAnimations.OverrideLocomotionStates(horse, null, HorseClips.SprintId).Lease;
        }

        public void Dispose()
        {
            if (_gait is { } gait) ActorAnimations.Release(gait);
            _gait = null;
            if (Capabilities.Is("kiln.creatures") && World.Available && World.Exists(_horse)) Creatures.Of(_horse).SpeedFactor = 1;
        }
    }

    // Kiln keeps the speeds it finds as the body's own and gives those back later: only its real ones may stand there then.
    public ITrot? Trot(HorseBody horse) =>
        Creatures.Available && Capabilities.Is("kiln.creatures") && Capabilities.Is("anim.nonplayer_identity") && Saddle?.HasOwnSpeeds(horse) == true
            ? new Trotting(horse.Horse, log) : null;

    /// <summary>The trot of a follower: its run is no faster than this, and shows the gait in between. Its walk stays its own.</summary>
    private sealed class Trotting : ITrot
    {
        private static bool _told;
        private readonly EntityId _horse;
        private readonly Logger _log;
        private AnimationLease? _gait;

        internal Trotting(EntityId horse, Logger log)
        {
            (_horse, _log) = (horse, log);
            SaddleCoordinator.Quietly(() => _gait = ActorAnimations.OverrideLocomotionStates(horse, null, HorseClips.IdOf(Legs.Trot)).Lease);
        }

        public bool Goes(double speed)
        {
            if (_gait is null) return false;
            try
            {
                Creatures.Of(_horse).TopSpeed = (float)speed;
                return true;
            }
            catch (Exception e) when (e is InvalidOperationException or NotSupportedException or ArgumentException or KeyNotFoundException)
            {
                if (!_told) _log.Info($"Animals don't trot behind their owner here: {e.Message}");
                _told = true;
                return false;
            }
        }

        public void Dispose()
        {
            try
            {
                if (Capabilities.Is("kiln.creatures") && World.Available && World.Exists(_horse)) Creatures.Of(_horse).TopSpeed = null;
            }
            // The body went in this very step, and its speeds with it.
            catch (Exception e) when (e is InvalidOperationException or NotSupportedException or KeyNotFoundException) { }
            if (_gait is { } gait) SaddleCoordinator.Quietly(() => ActorAnimations.Release(gait));
            _gait = null;
        }
    }

    // ----------------------------------------------------------------------------------------------------- health, hits

    public bool TryGetHealth(EntityId entity, out Health health)
    {
        health = default;
        return CombatReady && Combat.TryGetHealth(entity, out health);
    }

    public void SetHealthShare(EntityId horse, double share)
    {
        if (Capabilities.Is("kiln.combat") && TryGetHealth(horse, out var health) && health.Max > 0) Combat.SetHealth(horse, Math.Clamp((int)Math.Round(health.Max * share), 1, health.Max));
    }

    /// <remarks>Without Kiln 33.28 a horse looks like its creature: one of the coats with saddle and bridle, whatever it wears.</remarks>
    public bool SetLook(EntityId horse, Guid? model) => LiveLooks.Can ? LiveLooks.Set(horse, model, log) : LiveLooks.Off(log);

    /// <remarks>Without the second one a horse would stay as it came out of the herd, with no saddle on. Kiln has both from 33.28 on.</remarks>
    public bool TakesBodies => Capabilities.Is(Pets.SummonCapability) && LiveLooks.Can;
    public Task<PetResult> TakeBody(PlayerRef owner, PetId pet, EntityId body, bool keepHealth = true) =>
        Pets.SummonInto(owner, pet, EntityRef.Of(body), PetRequest.New(), new PetSummonIntoOptions { KeepHealth = keepHealth });

    public void Heal(EntityId entity, int amount)
    {
        if (Capabilities.Is("kiln.combat")) Combat.Heal(entity, amount);
    }

    public int? LevelOf(EntityId horse) =>
        Capabilities.Is("kiln.creatures") && Creatures.Available ? Creatures.Of(horse).Inspect()?.Level : null;

    public bool SetBlows(EntityId horse, double factor)
    {
        if (!Capabilities.Is("kiln.creatures") || !Creatures.Available || !World.Exists(horse)) return false;
        try { Creatures.Of(horse).DamageFactor = (float)factor; }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException) { return false; }
        return true;
    }

    public bool Fights(HorseBody horse) => Herd.Guard.Fights(horse.Pet);
    public IDisposable? Play(EntityId horse, string clip, int priority) => HorseClips.Play(horse, clip, priority);

    public bool IsFoe(EntityId entity) => Foes.Is(entity);
    internal Func<WorldPosition, bool> DragonFight { get; set; } = static _ => false;
    public bool CanDefend(EntityId player)
    {
        try
        {
            return Capabilities.Is("kiln.players") && Players.Find(player) is { InGame: true } &&
                PlayerStates.Available && PlayerStates.Read(player) is { } now && !now.Is(PlayerStateId.Sleeping) &&
                !now.Is(PlayerStateId.Dead) && !now.Is(PlayerStateId.Spawning) && PositionOf(player) is { } at && !DragonFight(at);
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            return false;
        }
    }

    public bool Danger(WorldPosition feet, bool swimming = false) => DragonFight(feet) || (!swimming && (!Capabilities.Is("queries.water") || !Queries.WaterAvailable || Depth(feet) is null or > 1)) || AwaitsTar(feet) != Probe.No ||
        !Capabilities.Is("queries.shroud") || Queries.ShroudAt(feet with { Y = feet.Y + 1 }) is not { Ok: true, Deadly: false };

    public bool Attacks(HorseBody body, EntityId foe) => OrderOf(body) == PetOrder.Attack &&
        Helpers.Find(body.Horse) is { } mind && (mind.Target.IsNone || mind.Target == foe);

    private LiveEffects? _dust;
    public void SlamDust(WorldPosition feet, double radius)
    {
        var bursts = HorseEffects.Amount() switch { EffectsAmount.Off => 0, EffectsAmount.Reduced => 4, _ => 8 };
        for (var i = 0; i < bursts; i++)
        {
            var angle = i * Math.Tau / bursts;
            var at = feet with { X = feet.X + Math.Sin(angle) * radius * 0.55, Z = feet.Z + Math.Cos(angle) * radius * 0.55 };
            _ = (_dust ??= new(log)).PlayAt("land-dust", at, angle * 180 / Math.PI, 1, TimeSpan.FromSeconds(1.6));
        }
    }

    internal OwnTargets GuardTargets { get; } = new();
    public GuardTarget TargetOf(EntityId entity)
    {
        try { return GuardTargets.ForGuard(entity); }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            return GuardTarget.Spared;
        }
    }
    public bool IsSneaking(EntityId player) =>
        PlayerStates.Available && PlayerStates.Read(player) is { } now && (now.Is(PlayerStateId.InSneakMode) || now.Is(PlayerStateId.Sneaking));
    public bool Stays(HorseBody horse) => OrderOf(horse) == PetOrder.Stay;
    public bool? InAir(EntityId horse) => Feet.InAir(horse);
    public bool CanSenseGround => Capabilities.Is("queries.cells") && Queries.CellsAvailable;
    public GroundHeightReading? GroundUnder(WorldPosition from, double down) => Land.Under(from, down);
    public (bool Hit, Vector3 Normal)? SpheroidHit(EntityId horse) => Collider.Read(horse);
    public bool Show(EntityId horse, uint state) => Saddle?.Show(horse, state) == true;
    public void ClearShow(EntityId horse) => Saddle?.ClearShow(horse);
    public IGuardSteer? Steer(HorseBody horse) => Saddle?.Steer(horse);
    public IDisposable SubscribeHurt(IReadOnlyList<EntityId> entities, Action<EntityHurtEvent> handler) =>
        Events.On(handler, EventFilter.ForEntities(entities));

    public void Warn(string message) => log.Warn(message);
    public void Info(string message) => log.Info(message);
}
