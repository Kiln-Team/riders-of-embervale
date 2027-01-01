// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The running game, for riding and for the blows of a ridden horse.</summary>
internal sealed partial class LiveSaddle(Mod mod, LiveWorld world, Logger log) : ISaddleHost, ISaddleCombatHost, IBlowHost, IPromptHost
{
    private readonly LiveSaddlePresentationHost _presentation = new(log);
    private readonly RiderMover _mover = new(mod, log);
    private readonly HorseHold _hold = new(log);
    private HorseReins? _reins;
    private Prompts? _prompts;
    private readonly HorseShow _show = new(log);
    private readonly HorseTurns _turns = new(log);
    private WallTails? _tails;
    private bool _saidNoHold;

    public bool IsTickThread => Game.IsTickThread;
    public HorseRules Rules => Settings.Rules;
    public IBlowHost Blows => this;
    public IHeatHost Fire { get; } = new LiveHeat(world, log);

    public bool RidingAvailable(out string why)
    {
        why = !Capabilities.Is("identity.entities") ? "Kiln can't tell entities apart here"
            : Capabilities.Is("attachments.player") ? "" : Capabilities.Why("attachments.player") ?? "players can't be carried";
        return why.Length == 0;
    }

    public string? MissingForSeats() => SeatParts.Missing(Capabilities.Get);

    public AttachmentEntity? CaptureEndpoint(EntityId id)
    {
        if (!Capabilities.Is("identity.entities")) return null;
        try { return Attachments.Capture(EntityRef.Of(id)); }
        catch (KilnUnavailableException) { return null; }
    }

    // ----------------------------------------------------------------------------------------------------------- prompt

    public bool TryAddOffer(EntityId horse, string? text, Action<OfferAccepted> accept, double within, out string? reason)
    {
        reason = "prompts are not available";
        if (!Prompts.Available) return false;
        // The game's own word when ours doesn't fit into a prompt.
        if (text is { } own && System.Text.Encoding.UTF8.GetByteCount(own) is 0 or > 63) return false;
        return Prompts.TryAdd(horse, text, accept, out reason, within);
    }

    public void RemoveOffer(EntityId horse)
    {
        if (Prompts.Available) Prompts.Remove(horse);
    }

    /// <summary>Replaces Kiln's <see cref="Offers"/> behind <see cref="Prompts"/> where offline tests have none.</summary>
    internal IPromptHost? PromptHost { get; set; }

    /// <summary>Every prompt on a horse, wild or not, goes through here.</summary>
    internal Prompts Prompts => _prompts ??= new(PromptHost ?? this);

    bool IPromptHost.Available => Offers.Available;
    bool IPromptHost.Exists(EntityId horse) => World.Available && World.Exists(horse);
    bool IPromptHost.Leaves(EntityId horse) => Offers.Status(horse) == OfferStatus.Removing;
    void IPromptHost.Remove(EntityId horse) => Offers.Remove(horse);

    bool IPromptHost.TryAdd(EntityId horse, string? text, Action<OfferAccepted> accept, OfferOptions options, out string? reason)
    {
        var added = Offers.TryAdd(horse, text, OfferVerbs.Sit, accept, out var why, options);
        reason = why;
        return added;
    }

    public string PromptFor(CharacterKey owner, string key) => Texts.For(world.PlayerOf(owner), key);
    public void Speaks(EntityId horse, Mount mount, string key, EntityId reader, bool plays = false) => Prompts.About(horse, mount, key, reader, plays);

    // --------------------------------------------------------------------------------------------------- horse and rider

    public CharacterKey? PlayerCharacterOf(EntityId player) => world.CharacterOf(player) is { IsNone: false } key ? key : null;
    public EntityId PlayerOf(CharacterKey character) => world.PlayerOf(character);
    public bool IsHorseDead(EntityId horse) => TryGetHealth(horse, out var health) && (health.Dead || health.Current <= 0);
    public EntityTransform? TransformOf(EntityId entity) => world.TransformOf(entity);
    public void Tell(EntityId player, StableReply line) => world.Tell(player, line);
    public void Info(string message) => log.Info(message);
    public void Warn(string message) => log.Warn(message);

    public RideSnapshot Board(RideSeat seat, EntityId player) => RideSeats.Board(seat, player);

    private static RideSnapshot Gone(RideSessionId id) => new(id, default, SaddlePolicy.ModId, RideStatus.Refused, RideReason.Stale);

    public RideSnapshot InspectRide(RideSessionId id)
    {
        try { return RideSeats.Inspect(id); }
        catch (InvalidOperationException) { return Gone(id); }
    }

    public RideSnapshot EndRide(RideSessionId id)
    {
        try { return RideSeats.End(id); }
        catch (InvalidOperationException) { return Gone(id); }
    }

    // Kiln's calls for flying are named only behind these two: an older Kiln doesn't have them.
    private LiveDust? _spray;
    public void Spray(AirEffect effect, WorldPosition at, double yawDegrees, double size, double count) =>
        (_spray ??= new(log)).Blow(effect, at, yawDegrees, AirDust.Tint(GroundKind.Water), size, count);
    private LiveFlight? _air;
    public IFlightHost? Air => LiveFlight.Can(log) ? _air ??= new LiveFlight(_show, _turns, log) : null;
    public IDiveHost? Depths => LiveFlight.Can(log) ? _air ??= new LiveFlight(_show, _turns, log) : null;

    public RideSnapshot LetGo(RideSessionId id)
    {
        try { return LiveFlight.LetGo(id); }
        catch (InvalidOperationException) { return Gone(id); }
    }

    // ------------------------------------------------------------------------------------------------------------ input

    private sealed class Reader(PlayerInputSession session) : IPlayerInputReader
    {
        public PlayerInputSample Read() => PlayerStates.InputOf(session);
    }

    public IPlayerInputReader? CaptureInput(EntityId rider) =>
        PlayerStates.InputSessionOf(rider) is { } session ? new Reader(session) : null;

    public bool CanReadMovement(EntityId rider) =>
        (PlayerStates.InputFields & PlayerInputFields.Move) != 0 && PlayerStates.InputSessionOf(rider) is not null;

    public bool DodgeHeld(EntityId rider) => PlayerStates.Available && PlayerStates.Check(rider, PlayerStateId.InputEvade) == true;

    public IDisposable? HoldDodge(EntityId rider)
    {
        if (!Capabilities.Is("kiln.players") || Players.Find(rider) is not { InGame: true } player) return null;
        var can = player.GetActionHoldAvailability(PlayerActions.Dodge);
        try
        {
            if ((can.Available & PlayerActions.Dodge) != 0) return player.HoldActions(PlayerActions.Dodge);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or NotSupportedException) { log.Warn($"The rider's roll can't be held back: {e.Message}"); }
        if (!_saidNoHold) log.Info($"A rider's dodge key may also start their own roll here: {can.Reason}");
        _saidNoHold = true;
        return null;
    }

    public bool JumpAvailable => Capabilities.Is("creature_control.ground.jump");

    private sealed class Driver(CreatureGaitDriver driver) : IGaitDriverHandle
    {
        public uint? RequestedState => driver.RequestedState;
        public double? MeasuredSpeed => driver.MeasuredSpeed;
        public string? Reason => driver.Reason;
        public void Stop() => driver.Stop();
    }

    public IGaitDriverHandle? StartGaits(RideSnapshot ride, string creature)
    {
        if (Blocks.Find(creature, Mounts.CreatureOwner(creature)) is not CreatureHandle horse) return null;
        try
        {
            // Null: the animation declares no gaits by speed, and the game's own locomotion goes on.
            return horse.StartGaits(ride.Id) is { } driver ? new Driver(driver) : null;
        }
        catch (InvalidOperationException e)
        {
            log.Warn($"War Horse {ride.Id.Body} keeps its stock gaits: {e.Message}");
            return null;
        }
    }

    public ISaddleView CreateView(RideSnapshot ride, Mount mount, string? climb, double seconds, bool cameraBlocked, bool bare = false) =>
        new SaddlePresentation(ride, mount, _presentation, climb, seconds, cameraBlocked, bare);

    // ------------------------------------------------------------------------------------------------------- on and off

    /// <summary>Kiln tells of a horse's steering only as it changes: listen from the start.</summary>
    internal void Listen() => _hold.Listen();

    public bool CanMoveRiders => _mover.Ready;
    public MoveAnswer MoveRider(RideSnapshot ride, AttachmentOffset to) => _mover.Move(ride.Rider, ride.Id.Body, to);
    public void ShowWay(RideSnapshot ride, IPlaceWay way)
    {
        if (world.PositionOf(ride.Id.Body) is { } at) RiderWays.Tell(ride.Rider, at, way);
    }
    public bool HoldStill(EntityId horse) => _hold.Hold(horse);
    public bool Drive(in HorseBody horse, in HandlingOrder order) => (_reins ??= new HorseReins(_hold, log)).Drive(horse.Horse, horse.Mount.Reins, order);
    public bool Loosens(EntityId horse) => _hold.Authority(horse) is not null && world.Hold.Loosens(horse);
    public string Says(EntityId horse) => $"{world.Hold.Says(horse)}, {(_hold.Authority(horse) is { } lease ? $"steered by {lease.EffectiveRole}" : "nobody steers it")}";
    public void SwimsAlone(in HorseBody horse) => (_reins ??= new HorseReins(_hold, log)).Swim(horse.Horse, horse.Mount.Reins);
    public bool Show(EntityId horse, Legs legs) => _show.Show(horse, legs);
    public bool Show(EntityId horse, uint state) => _show.Show(horse, state);
    public IDisposable? HushFalls(Func<EntityId, double, bool> harmless)
    {
        try
        {
            return Events.On<EntityFallEvent>(fall =>
            {
                if (!harmless(fall.Entity, fall.Distance)) return;
                fall.Cancel();
                log.Info($"{fall.Entity}: a fall of {fall.Distance:0.0} m, as the game counts it, does no harm.");
            });
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
        {
            Warn($"Animals that leap fall like any other here: {e.Message}");
            return null;
        }
    }
    public void Bend(EntityId horse, double bend, double? brakes = null, double? gait = null, double? slope = null) => _turns.Tell(horse, bend, brakes: brakes, gait: gait, slope: slope);
    public void Crawls(EntityId horse, double bend, double lies, double? gait, double grip, in CrawlBends bends) => _turns.Tell(horse, bend, brakes: lies, gait: gait, slope: grip, bends: bends);
    public void Straightens(EntityId horse, double tail) => _turns.Free(horse, (float)tail);
    public WallTails Tails => _tails ??= new(this);
    public bool Mixes => _turns.Works;
    public void Heard(Call call, EntityId horse) => HorseSounds.Heard(call, horse);
    public void TellWait(EntityId rider, int slot, double seconds) => Kit.TellWait(rider, new((byte)slot, (float)seconds));
    public void TellCharge(EntityId rider, double share, double most, double seconds) => Kit.TellCharge(rider, new(HorseHudMessage.Pack(share), HorseHudMessage.Pack(most), (float)seconds));
    public bool? InAir(EntityId horse) => world.Feet.InAir(horse);
    public bool Swims(EntityId horse) => world.Swims(horse);
    public double? Depth(WorldPosition feet) => world.Depth(feet);
    public bool CanSenseGround => Capabilities.Is("queries.cells") && Queries.CellsAvailable;
    public GroundHeightReading? GroundUnder(WorldPosition from, double down) => world.Land.Under(from, down);
    public (bool Hit, Vector3 Normal)? SpheroidHit(EntityId horse) => world.Collider.Read(horse);
    public bool OnTar(EntityId horse, TarBath bath) => world.Tar.Under(horse, bath);
    public bool InTar(WorldPosition ground) => world.InTar(ground);
    public Probe AwaitsTar(WorldPosition ground) => world.AwaitsTar(ground);
    public double PaceLeft(EntityId horse) => (_reins ??= new HorseReins(_hold, log)).Leaves(horse);
    private readonly HashSet<(SoftGround, int)> _groundsTold = [];
    public (SoftGround Ground, double? Share) SoftGroundOf(EntityId horse)
    {
        if (!Capabilities.Is("abilities.buff_list")) return default;
        // Nothing holds it back, so there is nothing to look up.
        if ((_reins ??= new HorseReins(_hold, log)).Share(horse) is not (< 0.999 and var share)) return default;
        try
        {
            var buffs = Abilities.BuffsOf(horse);
            var ground = GroundGoing.FromBuffs(buffs);
            if (_groundsTold.Count < 12 && _groundsTold.Add((ground, (int)Math.Round(share * 20))))
                log.Info($"War Horse {horse}: the game leaves it {share:P0} of its speed here; {(ground == SoftGround.None ? "no snow or mud of ours, left as it is" : $"{ground}, our own share instead")} (effects {string.Join(" ", buffs.Select(b => $"{b.Id:X8}"))}).");
            return (ground, share);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return default; }
    }
    public Vector3 Blown(EntityId horse, Vector3 goes) => StormWinds.BlowsAt(horse) && world.PositionOf(horse) is { } at ? StormWinds.On(horse, at, goes) : default;
    public double SunkBy(EntityId horse) => world.Tar.Sunk(horse);
    public void LiesIn(EntityId horse, double depth) => world.Tar.Lies(horse, depth);
    public IDisposable? KeepsTarOff(EntityId body, TarBath bath, double after) => world.Tar.KeepsOff(body, bath, after);
    public IDisposable? SwimsInTar(EntityId animal, TarBath bath) => world.Tar.SwimsIn(animal, bath);
    public IDisposable? TurnsInTar(EntityId animal, TarBath bath) => world.Tar.TurnsIn(animal, bath);
    public void Passes() => world.Tar.Passes();

    public void FreeReins(EntityId horse)
    {
        _reins?.Free(horse);
        _show.Free(horse);
        _turns.Free(horse);
    }

    // A horse that nobody rides goes by the same reins, and shows its own states (LiveWild).
    internal bool GoesAtAnySpeed(EntityId horse, Mount mount) => (_reins ??= new HorseReins(_hold, log)).Knows(horse, mount.Reins);
    internal bool HasOwnSpeeds(HorseBody horse) => (_reins ??= new HorseReins(_hold, log)).HasOwn(horse.Horse, horse.Mount.Reins);
    internal bool Drive(EntityId horse, Mount mount, ControlLeaseSnapshot authority, in HandlingOrder order)
    {
        // A wild one may have been in the middle of a fight too.
        world.Hold.Loosens(horse);
        return (_reins ??= new HorseReins(_hold, log)).Drive(horse, mount.Reins, authority, order);
    }
    internal void Straightens(EntityId horse) => _turns.Free(horse);

    /// <summary>Releases any locomotion-state override without disturbing movement speeds.</summary>
    internal void ClearShow(EntityId horse) => _show.Free(horse);

    /// <summary>Temporary steering for an unmounted mount executing one of its own moves (pounce, roll, leap).</summary>
    internal IGuardSteer Steer(HorseBody horse) => new LiveGuardSteer(horse.Horse, horse.Mount, this, log);

    /// <summary>The body is gone, with all it was told.</summary>
    internal void ForgetReins(EntityId horse)
    {
        _reins?.Forget(horse);
        _show.Free(horse);
        _turns.Forget(horse);
    }

    private sealed class LiveGuardSteer(EntityId horse, Mount mount, LiveSaddle saddle, Logger log) : IGuardSteer
    {
        private ControlLeaseId? _lease;
        private ControlLeaseSnapshot? _now;

        public bool? Obeys
        {
            get
            {
                if (!Capabilities.Is("creature_control") || !CreatureControl.Available || horse.Value is < 1024 or > 0x7fffffff) return null;
                if (_lease is not { } lease)
                {
                    var asked = CreatureControl.Acquire(EntityRef.Of(horse), ControlRole.Ridden, CreatureControl.NewRequestId());
                    if (asked.Ok) _lease = asked.Lease;
                    else log.Info($"{horse} can't take steering for a move: {asked.Reason}");
                    return asked.Ok ? false : null;
                }
                _now = CreatureControl.Inspect(lease);
                return _now is not { IsTerminal: false } ? null : _now.CanDrive;
            }
        }

        public bool Drive(in HandlingOrder order) => _now is { CanDrive: true } authority && saddle.Drive(horse, mount, authority, order);
        public bool Show(uint state) => saddle.Show(horse, state);

        public void Dispose()
        {
            SaddleCoordinator.Quietly(() => saddle.FreeReins(horse));
            if (_lease is not { } lease || _now is { IsTerminal: true }) return;
            _lease = null;
            try { _ = CreatureControl.Release(lease); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Info($"{horse} isn't let go after a move: {e.Message}"); }
        }
    }

    public RiderStance StanceOf(EntityId rider)
    {
        if (!PlayerStates.Available || PlayerStates.Read(rider) is not { } now) return RiderStance.None;
        var aims = now.Is(PlayerStateId.InputRangedCombatArm) || now.Is(PlayerStateId.RangedAim) || now.Is(PlayerStateId.RangedAimAndCharge);
        var guards = now.Is(PlayerStateId.InputBlock) || now.Is(PlayerStateId.Blocking);          // a locked target changes nothing in the saddle
        var walks = now.Is(PlayerStateId.WantsToWalk) || now.Is(PlayerStateId.InputWalk);
        return (aims ? RiderStance.Aims : 0) | (guards ? RiderStance.Guards : 0) | (walks ? RiderStance.Walks : 0);
    }
    public bool CanShow(string clip) => _presentation.IsPoseLive(clip);

    public bool Walks(EntityId player) =>
        CaptureInput(player)?.Read() is { Status: PlayerInputStatus.Fresh } keys && (keys.Fields & PlayerInputFields.Move) != 0 && keys.Move.LengthSquared() > 0.02f;

    public IDisposable? HoldWalk(EntityId player) => HoldsWalk(player);

    internal static IDisposable? HoldsWalk(EntityId player)
    {
        if (!Capabilities.Is("kiln.players") || Players.Find(player) is not { InGame: true } who) return null;
        try { return (who.GetActionHoldAvailability(PlayerActions.Movement).Available & PlayerActions.Movement) != 0 ? who.HoldActions(PlayerActions.Movement) : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or NotSupportedException) { return null; }
    }

    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down) => world.Ground(from, down);
    public (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => world.Ground(from, down, waits: true);
    public Probe Clear(WorldPosition from, WorldPosition to) => world.Clear(from, to);
    public Probe AwaitsClear(WorldPosition from, WorldPosition to) => world.Clear(from, to, waits: true);
    public (Probe Found, WorldPosition At) FromAbove(WorldPosition from, double down) => world.FromAbove(from, down);
    public Probe ClearAbove(WorldPosition from, WorldPosition to) => world.ClearAbove(from, to);
    public bool DeepWater(WorldPosition at) => world.DeepWater(at);
    public Probe NothingStands(WorldPosition from, WorldPosition to, EntityId horse, EntityId rider) => world.NothingStands(from, to, horse, rider);
    public IHuntLook Around(WorldPosition min, WorldPosition max) => world.Around(min, max);

    // ------------------------------------------------------------------------------------------------------------- hits

    public bool CombatCapabilityAvailable => Capabilities.Is("kiln.combat");
    public bool HitsAvailable => world.CombatReady && Combat.HitsAvailable;
    public bool TryGetHealth(EntityId entity, out Health health) => world.TryGetHealth(entity, out health);
    public bool CanHurtHorse(EntityId attacker) => Foes.Is(attacker);

    public Task<HitResult> Damage(EntityId target, int amount, EntityId attacker, DamageOptions options) =>
        HitsAvailable ? Combat.Damage(target, amount, attacker, options)
            : Task.FromResult(new HitResult(HitState.Dropped, target, amount, -1, -1, false, 0));

    /// <remarks>No hit: Kiln takes none on a pet that comes from nobody. At nothing left it falls as from any other death.</remarks>
    public void Loses(EntityId body, double share)
    {
        if (share <= 0 || !TryGetHealth(body, out var health) || health.Dead || health.Invulnerable || health.Max <= 0) return;
        try { Combat.SetHealth(body, Math.Max(0, health.Current - Math.Max(1, (int)Math.Round(health.Max * share)))); }
        catch (InvalidOperationException e) { log.Info($"{body} loses no health in the tar or by its crash: {e.Message}"); }
    }

    public IShovedBody? Shoved(EntityId horse) => new LiveShoved(horse, _reins ??= new HorseReins(_hold, log), world.Feet, log);

    RideStatus ISaddleCombatHost.InspectRide(RideSessionId session) => InspectRide(session).Status;

    public IDisposable? SubscribeHurt(IReadOnlyList<EntityId> entities, Action<EntityHurtEvent> handler) =>
        Events.On(handler, EventFilter.ForEntities(entities), EventPriority.Low);

    public int LevelOf(EntityId horse) => world.LevelOf(horse) ?? 1;

    public IReadOnlyList<EntityId> FoesNear(WorldPosition at, double radius) => Foes.Near(at, radius);
    public Around Around() => new(new("The search for creatures round a mount", () => log), Foes.Near);
    public bool IsFoe(EntityId entity) => Foes.Is(entity);
    public WorldPosition? PositionOf(EntityId entity) => world.PositionOf(entity);

    /// <summary>Not the mod's dragons: a sting doesn't stop one of them.</summary>
    public bool MayHold(EntityId foe)
    {
        if (!Capabilities.Is("kiln.creatures") || !Creatures.Available) return false;
        try
        {
            if (Creatures.Of(foe).Inspect() is not { } creature) return false;
            foreach (var name in DragonBook.Names)
                if (Blocks.Find(DragonKinds.CreatureOf(name), HorseKinds.ModId) is CreatureHandle ours && ours.Guid == creature.Template) return false;
            return true;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    public bool MayThrow(EntityId foe)
    {
        // Nobody knows what it is: then it isn't thrown about.
        try { return MayHold(foe) && CreatureRanks.Of(foe) == CreatureRank.Ordinary; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    public ICarried? Carry(EntityId foe, EntityId by) => Carried.Take(foe, by, world, log);

    public void Hold(EntityId foe, double seconds, EntityId by) => Leave("mount-held", foe, seconds, by);
    public void ShowPoisoned(EntityId foe, double seconds, EntityId by) => Leave("mount-poisoned", foe, seconds, by);

    /// <summary>One of the statuses of blocks/moves.json, for so long.</summary>
    private void Leave(string key, EntityId foe, double seconds, EntityId by)
    {
        if (!Capabilities.Is("abilities.buffs") || !Capabilities.Is("abilities.buff_list")) return;
        if (Blocks.Find(key, HorseKinds.ModId) is { } status) _ = Put(status.Id);

        async Task Put(uint id)
        {
            try { await Abilities.RenewBuff(foe, id, TimeSpan.FromSeconds(seconds), world.PositionOf(by) is null ? default : by); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { log.Info($"{foe} didn't get {key}: {e.Message}"); }
        }
    }

    public void Poison(EntityId foe, int amount, EntityId by)
    {
        if (!HitsAvailable || !by.IsPlayer && world.TargetOf(foe) != GuardTarget.Hostile) return;
        // Its rider may have left since: then it counts for nobody.
        try { _ = Combat.DamageOfKind(foe, amount, DamageType.Poison, world.PositionOf(by) is null ? default : by, new DamageOptions { Reaction = HitReaction.None }); }
        catch (InvalidOperationException e) { log.Info($"A War Horse's poison didn't reach {foe}: {e.Message}"); }
    }

    public void Strike(EntityId target, int amount, EntityId attacker, HitReaction reaction, byte pushBack)
    {
        if (!HitsAvailable) return;
        try { _ = Combat.DamageOfKind(target, amount, DamageType.Blunt, attacker, new DamageOptions { Reaction = reaction, PushBack = pushBack }); }
        catch (InvalidOperationException e) { log.Info($"A War Horse's blow at {target} didn't land: {e.Message}"); }
    }

    public double? HealthOf(EntityId foe) => TryGetHealth(foe, out var health) ? health.Dead ? 0 : health.Current : null;
    public IClip? Play(EntityId horse, string sequence) => HorseClips.Play(horse, sequence, HorseClips.Asked);
    public bool KeepsTime => HorseClips.KeepsTime;
    public IClip? PlayFrom(EntityId horse, string sequence, double startsIn) => HorseClips.PlayFrom(horse, sequence, startsIn, HorseClips.Asked);
}
