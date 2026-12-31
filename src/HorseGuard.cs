// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Temporary right to steer and animate an unmounted mount while it executes one of its own moves (pounce, roll, leap). Disposed, pet AI takes over again.</summary>
internal interface IGuardSteer : IDisposable
{
    /// <summary>True once the lease can drive, false while waiting a step, null if refused or lost.</summary>
    bool? Obeys { get; }
    bool Drive(in HandlingOrder order);
    bool Show(uint state);
}

internal interface IHorseGuardHost
{
    HorseRules Rules { get; }
    bool CombatReady { get; }
    IDisposable SubscribeHurt(IReadOnlyList<EntityId> entities, Action<EntityHurtEvent> handler);
    bool IsFoe(EntityId entity);
    bool CanDefend(EntityId player) => true;
    bool? IsAwake(EntityId horse);
    (Probe Found, WorldPosition At) Ground(WorldPosition from, double down);
    bool Danger(WorldPosition feet, bool swimming = false);
    void SlamDust(WorldPosition feet, double radius);
    bool Attacks(HorseBody horse, EntityId foe) => true;
    /// <summary>How a mount beside its owner treats this entity: hostile, tamable (retaliate only), or spared.</summary>
    GuardTarget TargetOf(EntityId entity) => IsFoe(entity) ? GuardTarget.Hostile : GuardTarget.Spared;
    /// <summary>Whether the owner is currently sneaking.</summary>
    bool IsSneaking(EntityId player) => false;
    /// <summary>Whether this mount is ordered to stay.</summary>
    bool Stays(HorseBody horse) => false;
    PetOrder? OrderOf(HorseBody horse);
    WorldPosition? PositionOf(EntityId entity);
    EntityId PlayerOf(CharacterKey character);
    EntityId RiderOf(EntityId horse);
    EntityTransform? TransformOf(EntityId entity);
    /// <summary>Whether the horse floats: no hoof reaches the ground.</summary>
    bool Swims(EntityId horse);
    /// <summary>Whether nothing carries the mount right now; null when unknown.</summary>
    bool? InAir(EntityId horse) => null;
    /// <summary>What its last fight has left on its body is taken off (<see cref="FightsHold"/>).</summary>
    bool Loosens(EntityId horse) => false;
    bool TryGetHealth(EntityId entity, out Health health);
    void Heal(EntityId entity, int amount);
    /// <summary>The horse's level, or null while its body is not there yet.</summary>
    int? LevelOf(EntityId horse);
    /// <summary>Sets what the horse's own blows do, as a factor on what its block says. False: try again.</summary>
    bool SetBlows(EntityId horse, double factor);
    /// <summary>Sends the horse at a foe, or calls it back to its owner with <see cref="EntityId.None"/>.</summary>
    void Send(HorseBody horse, EntityId foe);
    /// <summary>Shows a locomotion-override state for a move played out of a gait; false if unavailable.</summary>
    bool Show(EntityId horse, uint state) => false;
    /// <summary>Releases any locomotion-override state started by <see cref="Show"/>.</summary>
    void ClearShow(EntityId horse) { }
    /// <summary>Acquires temporary steering for a movement-driven move (pounce, roll, leap); null if unavailable.</summary>
    IGuardSteer? Steer(HorseBody horse) => null;
    /// <summary>Whether nothing solid blocks a leap line between two points.</summary>
    Probe Clear(WorldPosition from, WorldPosition to) => Probe.Yes;
    void Warn(string message);
}

/// <summary>
/// A mount beside its owner: it goes at what hurts the owner or what the owner hits (within <see cref="Balance.GuardRange"/>), comes back when that
/// is far or dead or when it has strayed past <see cref="Balance.StrayRange"/>, and its wounds close in peace. Only a front block blow goes through Kiln.Pets' attack order.
/// The others keep Follow underneath a steering lease, so the cloned arsenal never runs. Each mount fights with its own moves: behind kicks, offensive <see cref="KeyMove"/>s
/// (standing/moving clip blows, pounces, grabs/rolls) and great leaps with a <see cref="Mount.LeapMove"/>, sharing waits and ailments with riding.
/// </summary>
internal sealed class HorseGuard(IHorseGuardHost host, IBlowHost blows, Logger log, Func<EntityId, MoveWaits>? waits = null, Func<Ails>? ails = null)
{
    private sealed class Charge(HorseBody body, HorseBlows blows, TargetBlows scope)
    {
        internal HorseBody Body { get; } = body;
        internal HorseBlows Blows { get; } = blows;
        internal TargetBlows Scope { get; } = scope;
        internal GaitMeter Gait { get; } = new(body.Mount.Gaits);
        internal ulong GaitStep;
        internal JumpWatch Jump { get; } = new();
        internal EntityId Foe;
        internal bool Retaliates;
        internal IGuardSteer? Steer;
        internal double Best = double.PositiveInfinity, Stalled, RoadIn, WithoutBlow;
        internal EntityId Owner, ListeningOwner;
        internal WorldPosition Takeoff, Landing;
        internal WorldPosition? Via;
        internal double TurnUntil;
        internal bool OtherSide;
        internal bool Driving;
        internal bool Native => Body.Mount.Fights.Front is not null;
        internal double YieldUntil;
        internal double LeaseWaited;
        internal GuardLeap? Leap;
        internal bool OrderedJump;
        internal bool ShowsOver;
        internal double Peace = Balance.PeaceAfter;
        internal int LastHealth = -1;
        internal double Mending;
        internal double BlowsFactor = 1;
        internal double SinceLookMove;
        internal KeyMove[] RearMoves { get; } = [.. body.Mount.KeyMoves.Where(move => move.Behind is not null)];
    }

    /// <summary>Lets an unmounted mount's blows hit its current target even if that target was a tamable animal that attacked the owner first, while still sparing all others.</summary>
    private sealed class TargetBlows(IBlowHost inner, IHorseGuardHost guard, HorseBody body) : IBlowHost
    {
        internal EntityId ActiveFoe { get; set; }

        public HorseRules Rules => inner.Rules;
        public int LevelOf(EntityId horse) => inner.LevelOf(horse);
        public WorldPosition? PositionOf(EntityId entity) => inner.PositionOf(entity);
        // Secondary targets must also have exchanged blows with this owner. Keep the established rear kick.
        internal readonly HashSet<EntityId> Others = [];
        public bool IsFoe(EntityId entity) => !entity.IsNone && (entity == ActiveFoe ||
            (body.Mount.Fights.Behind is not null || Others.Contains(entity)) && guard.TargetOf(entity) == GuardTarget.Hostile);
        public IReadOnlyList<EntityId> FoesNear(WorldPosition at, double radius)
        {
            List<EntityId> hits = [];
            if (body.Mount.Fights.Behind is not null)
            {
                foreach (var one in inner.FoesNear(at, radius))
                    if (one != ActiveFoe && IsFoe(one)) hits.Add(one);
            }
            else
            {
                foreach (var one in Others)
                    if (inner.PositionOf(one) is { } pos && at.DistanceTo(pos) <= radius && IsFoe(one) &&
                        GuardRoad.Clear(guard, at, pos)) hits.Add(one);
            }
            if (!ActiveFoe.IsNone && inner.PositionOf(ActiveFoe) is { } target && at.DistanceTo(target) <= radius)
                hits.Add(ActiveFoe);
            return hits;
        }
        public void Strike(EntityId target, int amount, EntityId attacker, HitReaction reaction, byte pushBack) => inner.Strike(target, amount, attacker, reaction, pushBack);
        public IClip? Play(EntityId horse, string sequence) => inner.Play(horse, sequence);
        public bool KeepsTime => inner.KeepsTime;
        public IClip? PlayFrom(EntityId horse, string sequence, double startsIn) => inner.PlayFrom(horse, sequence, startsIn);
        public double? HealthOf(EntityId foe) => inner.HealthOf(foe);
        public bool MayHold(EntityId foe) => inner.MayHold(foe);
        public void Hold(EntityId foe, double seconds, EntityId by) => inner.Hold(foe, seconds, by);
        public void ShowPoisoned(EntityId foe, double seconds, EntityId by) => inner.ShowPoisoned(foe, seconds, by);
        public void Poison(EntityId foe, int amount, EntityId by) => inner.Poison(foe, amount, by);
        public bool MayThrow(EntityId foe) => inner.MayThrow(foe);
        public ICarried? Carry(EntityId foe, EntityId by) => inner.Carry(foe, by);
    }

    private const double LookEvery = 0.5, LookBehindEvery = 0.25, LeaseTimeout = 0.5;

    private readonly Dictionary<PetId, Charge> _charges = [];
    private readonly Dictionary<EntityId, MoveWaits> _localWaits = [];
    private Ails? _localAils;
    private IDisposable? _hurt;
    private HashSet<EntityId> _watched = [], _wanted = [];
    private double _sinceLook, _clock;

    internal event Action<EntityId>? Attacking;
    internal bool Fights(PetId pet) => _charges.TryGetValue(pet, out var charge) && !charge.Foe.IsNone;

    internal int Count => _charges.Count;
    internal bool Listening => _hurt is not null;

    internal void Add(HorseBody body)
    {
        Remove(body);
        var scope = new TargetBlows(blows, host, body);
        var moveWaits = waits?.Invoke(body.Horse) ?? (_localWaits.TryGetValue(body.Horse, out var kept) ? kept : _localWaits[body.Horse] = new(() => _clock));
        var moveAils = ails?.Invoke() ?? (_localAils ??= new(blows));
        var owner = host.PlayerOf(body.Owner);
        _charges[body.Pet] = new Charge(body, new HorseBlows(scope, body.Mount, new HorseMoment(body.Horse, owner, EntityId.None), log, body.Numbers.Strength, moveWaits, moveAils), scope) { ListeningOwner = owner };
    }

    internal void Remove(HorseBody body)
    {
        if (!_charges.Remove(body.Pet, out var charge)) return;
        StopMove(charge);
    }

    /// <summary>Immediately releases any active unmounted move or steering lease (e.g. a rider begins boarding or the owner orders stay/home).</summary>
    internal void Yield(EntityId horse)
    {
        foreach (var charge in _charges.Values)
            if (charge.Body.Horse == horse)
            {
                if (!charge.Foe.IsNone) charge.YieldUntil = _clock + HorseManners.ListensFor;
                EndFight(charge, recall: false);
                return;
            }
    }

    internal void Reset()
    {
        foreach (var charge in _charges.Values) SaddleCoordinator.Quietly(() => StopMove(charge));
        _charges.Clear();
        _localWaits.Clear();
        _localAils = null;
        _hurt?.Dispose();
        (_hurt, _watched, _sinceLook, _clock) = (null, [], 0, 0);
    }

    internal void Tick(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) return;
        _clock += seconds;
        // When not sharing Ails with SaddleCoordinator (standalone tests), tick our local ailments.
        if (ails is null) _localAils?.Tick(seconds);
        var dt = Math.Min(seconds, 0.5);
        foreach (var charge in _charges.Values)
        {
            if (charge.Foe.IsNone) continue;
            try { Fight(charge, dt); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                EndFight(charge);
                host.Warn($"The mount stops defending its owner: {e.Message}");
            }
        }
        _sinceLook += seconds;
        if (_sinceLook < LookEvery) return;
        var passed = _sinceLook;
        _sinceLook = 0;
        Listen();
        foreach (var charge in _charges.Values)
        {
            // With its rider on it the ride sees to that, at every step.
            if (charge.Foe.IsNone && host.RiderOf(charge.Body.Horse).IsNone)
            {
                // An order can finish after a cancellation, or be skipped while its owner is busy.
                if (charge.Native && host.OrderOf(charge.Body) == PetOrder.Attack) host.Send(charge.Body, EntityId.None);
                host.Loosens(charge.Body.Horse);
            }
            Strengthen(charge);
            Mend(charge, passed);
        }
    }

    /// <summary>One hit that is about to land. Returns its amount for the horse, which a server can make tougher or softer.</summary>
    internal int Seen(EntityId target, EntityId attacker, int amount, bool healing)
    {
        if (healing || amount <= 0) return amount;
        foreach (var charge in _charges.Values)
        {
            var body = charge.Body;
            if (target == body.Horse) return Softened(amount, host.Rules.HealthFactor * body.Toughness(host.Rules));
            var owner = charge.ListeningOwner;
            if (owner.IsNone) continue;
            if (target == owner) Defend(charge, owner, attacker, hurtOwner: true);
            else if (attacker == owner) Defend(charge, owner, target, hurtOwner: false);
        }
        return amount;
    }

    internal static int Softened(int amount, double healthFactor) =>
        healthFactor is > 0 and not 1 ? Math.Max(1, (int)Math.Round(amount / healthFactor)) : amount;

    private bool ValidFoe(EntityId foe, bool retaliates) => host.TargetOf(foe) switch
    {
        GuardTarget.Hostile => true,
        GuardTarget.Tamable => retaliates,
        _ => false,
    };

    private void Defend(Charge charge, EntityId owner, EntityId foe, bool hurtOwner)
    {
        if (foe.IsNone || foe == charge.Foe || charge.YieldUntil > _clock || !host.Rules.HorseDefendsOwner ||
            host.Stays(charge.Body) || !host.RiderOf(charge.Body.Horse).IsNone || !host.CanDefend(owner)) return;
        if (charge.Foe.IsNone && host.IsSneaking(owner)) return;
        if (!Near(owner, charge.Body.Horse, Balance.StrayRange) || !Near(owner, foe) || !ValidFoe(foe, hurtOwner)) return;
        if (!charge.Foe.IsNone)
        {
            if (charge.Scope.Others.Count < 16) charge.Scope.Others.Add(foe);
            return;
        }
        var horse = charge.Body.Horse;
        if (Dead(horse) || Dead(owner) || host.IsAwake(horse) == false ||
            host.PositionOf(horse) is not { } from || host.PositionOf(foe) is not { } to ||
            !GuardRoad.Approach(host, charge.Body, from, to)) return;
        (charge.Owner, charge.Foe, charge.Retaliates, charge.Scope.ActiveFoe) = (owner, foe, hurtOwner, foe);
        (charge.Best, charge.Stalled, charge.RoadIn, charge.SinceLookMove) = (double.PositiveInfinity, 0, 0.2, 0);
        (charge.WithoutBlow, charge.TurnUntil, charge.OtherSide) = (0, 0, false);
        if (charge.Native) host.Send(charge.Body, foe);
        else Attacking?.Invoke(horse);
    }

    private bool Dead(EntityId entity) => host.TryGetHealth(entity, out var h) && (h.Dead || h.Current <= 0);

    private void EndFight(Charge charge, bool recall = true)
    {
        var ordered = !charge.Foe.IsNone && charge.Native;
        (charge.Foe, charge.Retaliates, charge.Scope.ActiveFoe) = (EntityId.None, false, EntityId.None);
        charge.Scope.Others.Clear();
        StopMove(charge);
        if (ordered && recall) host.Send(charge.Body, EntityId.None);
    }

    private void Fight(Charge charge, double seconds)
    {
        var horse = charge.Body.Horse;
        var owner = charge.Owner;
        if (host.Stays(charge.Body))
        {
            EndFight(charge, recall: false);
            return;
        }
        if (!host.RiderOf(horse).IsNone || !host.Rules.HorseDefendsOwner || !host.CanDefend(owner) ||
            Dead(horse) || Dead(owner) || Dead(charge.Foe) || host.IsAwake(horse) == false ||
            host.PositionOf(owner) is not { } here || host.PositionOf(charge.Foe) is not { } targetAt ||
            host.TransformOf(horse) is not { } at || here.DistanceTo(at.Position) > Balance.StrayRange ||
            here.DistanceTo(targetAt) > Balance.GuardRange || !ValidFoe(charge.Foe, charge.Retaliates))
        {
            EndFight(charge);
            return;
        }
        var flat = Pouncing.Flat(at.Position, targetAt);
        var active = charge.Blows.Striking || charge.Leap is { Busy: true };
        if (active || flat > 3.5) charge.WithoutBlow = 0;
        else if (!charge.Native && (charge.WithoutBlow += seconds) > 10)
        {
            EndFight(charge);
            return;
        }
        // Count progress toward the enemy, not distance run in circles. Allow a full slow attack at close range.
        if (flat < charge.Best - 0.5 || active || flat <= 3.5 && Math.Abs(at.Position.Y - targetAt.Y) < 1.5)
            (charge.Best, charge.Stalled) = (flat, 0);
        else if ((charge.Stalled += seconds) >= 6)
        {
            EndFight(charge);
            return;
        }
        // Let the block attack approach first. If it cannot get started, walk
        // the body into range, then release it for the normal rear and kick.
        var help = charge.Native && !active && flat > 6.5 && (charge.Steer is not null || charge.Stalled >= 2);
        if (charge.Native && !help && charge.Steer is not null) StopSteer(charge);
        if (charge.Via is { } via && (flat < 6 || _clock >= charge.TurnUntil || Pouncing.Flat(at.Position, via) < 0.6))
        {
            charge.Via = null;
            charge.RoadIn = 0;
        }
        if ((charge.RoadIn -= seconds) <= 0)
        {
            charge.RoadIn = 0.2;
            if (host.PlayerOf(charge.Body.Owner) != owner || charge.Native && !host.Attacks(charge.Body, charge.Foe) ||
                !active && !Road(charge, at.Position, targetAt, here, !charge.Native || help))
            {
                EndFight(charge);
                return;
            }
        }
        // A moving target can pull the arc away from the landing we checked.
        // Trace from ground level even after takeoff. Limit the check to the arc itself.
        if (active && (charge.Leap is { Busy: true } || charge.Blows.Goes is not null) &&
            charge.Landing.DistanceTo(targetAt) > 0.8 && !host.Swims(horse))
        {
            var span = Pouncing.Flat(charge.Takeoff, targetAt);
            var part = span > 14 ? 14 / span : 1;
            var to = targetAt with { X = double.Lerp(charge.Takeoff.X, targetAt.X, part), Z = double.Lerp(charge.Takeoff.Z, targetAt.Z, part) };
            if (!GuardRoad.Safe(host, charge.Takeoff, to, landing: true))
            {
                EndFight(charge);
                return;
            }
            charge.Landing = targetAt;
        }
        if (active && !GuardRoad.Clear(host, at.Position, targetAt))
        {
            EndFight(charge);
            return;
        }
        var swims = host.Swims(horse);
        charge.Jump.Observe(at.Position.Y, seconds, charge.OrderedJump, host.InAir(horse));
        charge.OrderedJump = false;
        var movedGait = charge.Gait.Observe(at.Position, ++charge.GaitStep, seconds, at.YawDegrees);
        var gait = swims ? HorseGait.Swimming : charge.Jump.Airborne ? HorseGait.Airborne : movedGait;
        var speed = charge.Gait.Speed ?? 0;
        var step = new RideStep(seconds, at.Position, at.YawDegrees, speed, gait, Dodge: false, Back: false);
        charge.Blows.Strength = charge.Body.Numbers.Strength;
        charge.Blows.PreferredPrey = charge.Foe;

        var mount = charge.Body.Mount;
        var jump = mount.GuardJump;
        if (!charge.Native || help)
        {
            // Follow resumes during the wait between moves. Never ask for PetCombat on a body with no block blow.
            if (!help && !active && !CanAttack(charge, mount))
            {
                StopSteer(charge);
                return;
            }
            if (charge.Steer is null) charge.Steer = host.Steer(charge.Body);
            var obeys = charge.Steer?.Obeys;
            if (obeys != true)
            {
                if (obeys is null || charge.Driving || (charge.LeaseWaited += seconds) > LeaseTimeout) EndFight(charge);
                return;
            }
            charge.Driving = true;
        }

        // 2. Running a great leap + LeapMove.
        if (charge.Leap is { Busy: true } leap)
        {
            var running = leap.Tick(step, targetAt, out var fallen);
            charge.Blows.Tick(step);
            if (fallen is { } fell && jump is not null)
            {
                var touch = step with { Seconds = 0, Gait = HorseGait.Standing, Speed = 0 };
                if (!DriveLeap(charge)) return;
                if (jump.BodySlam) host.SlamDust(step.At, jump.Move.Blow.Radius);
                if (charge.Blows.Pounces(touch, jump.Move, fell, jump.BodySlam)) charge.Blows.Tick(touch);
                return;
            }
            if (running && leap.Busy) DriveLeap(charge);
            else StopSteer(charge);
            return;
        }

        // 3. Running a HorseBlows move (kick, claws/sting, pounce, grab/roll).
        if (charge.Blows.Striking)
        {
            if (!charge.Native && charge.Blows.Goes is null && !Approach(charge, step, targetAt, charge.ShowsOver)) return;
            if (charge.ShowsOver && charge.Blows.Over != 0 && !host.Show(horse, charge.Blows.Over))
            {
                StopMove(charge);
                return;
            }
            charge.Blows.Tick(step);
            if (charge.Blows.Striking)
            {
                if (charge.Blows.Goes is not null) DriveBlow(charge);
            }
            else
            {
                if (charge.Steer is not null) StopSteer(charge);
                if (charge.ShowsOver)
                {
                    charge.ShowsOver = false;
                    host.ClearShow(horse);
                }
            }
            return;
        }

        // Idle: keep Blows clock advancing and release any lingering override.
        if (charge.ShowsOver)
        {
            charge.ShowsOver = false;
            host.ClearShow(horse);
        }
        charge.Blows.Tick(step);

        // A foe in reach of the tail needs no turn. Keep facing away through the sweep.
        if (!charge.Native && charge.Via is null && !swims && gait != HorseGait.Airborne)
            foreach (var move in charge.RearMoves)
                if (move.Behind is { } back && charge.Blows.Ready(move) && speed <= back.TopSpeed &&
                    Math.Abs(step.At.Y - targetAt.Y) <= move.Height && Pouncing.Flat(HorseBlows.Ahead(step, back.Ahead), targetAt) <= back.Radius &&
                    GuardRoad.Clear(host, step.At, targetAt) && charge.Blows.Tick(step with { Seconds = 0, Asks = move.Slot, Back = true }) is not null)
                {
                    Drive(charge, new(default, default, 0, false), 0);
                    return;
                }
        if ((!charge.Native || help) && !Approach(charge, step, charge.Via ?? targetAt, true)) return;
        if (charge.Via is not null || help) return;

        // 4. Periodically look for an off-cooldown move that reaches.
        charge.SinceLookMove += seconds;
        if (charge.SinceLookMove < LookBehindEvery) return;
        charge.SinceLookMove = 0;

        // 4a. Behind kick (for mounts that have one).
        if (charge.Body.Mount.Fights.Behind is { } kick && charge.Blows.Ready(kick)
            && charge.Scope.FoesNear(HorseBlows.Ahead(step, kick.Ahead), kick.Radius).Count > 0)
        {
            charge.Blows.Begin(kick, step);
            return;
        }

        if (charge.Native) return;

        // 4b. Offensive KeyMoves (picking one that reaches right now).
        if (jump is null)
        {
            if (PickKeyMove(charge, mount, step, targetAt) is not { } chosen) return;
            if (chosen.Springs is not null || chosen.Grabs is not null)
            {
                if (!swims && !GuardRoad.Safe(host, step.At, targetAt, landing: true) || !GuardRoad.Clear(host, step.At, targetAt))
                {
                    EndFight(charge);
                    return;
                }
                (charge.Takeoff, charge.Landing) = (step.At, targetAt);
                charge.Blows.Tick(step with { Seconds = 0, Asks = chosen.Slot });
                if (charge.Blows.Striking) DriveBlow(charge);
                return;
            }
            // Clip move: use walking/running Over clip when moving if Show is supported, otherwise fall back to standing clip before starting cooldown.
            var moveStep = step;
            var chosenBlow = chosen.From(step.Gait);
            if (chosenBlow.Move.Over)
            {
                if (host.Show(horse, PlayerAnimStates.IdOf(chosenBlow.Move.State))) charge.ShowsOver = true;
                else moveStep = step with { Gait = HorseGait.Standing, Speed = 0 };
            }
            var started = charge.Blows.Tick(moveStep with { Seconds = 0, Asks = chosen.Slot });
            if (started is null && charge.ShowsOver)
            {
                charge.ShowsOver = false;
                host.ClearShow(horse);
            }
            return;
        }

        if (charge.Blows.Ready(jump.Move) && CanLeapTo(jump, step, targetAt))
        {
            (charge.Takeoff, charge.Landing) = (step.At, targetAt);
            charge.Leap = new GuardLeap(jump, charge.Body.Numbers.Jump);
            charge.Leap.Begin(step, targetAt);
            DriveLeap(charge);
        }
    }

    private static bool CanAttack(Charge charge, Mount mount)
    {
        if (mount.GuardJump is { } jump) return charge.Blows.Ready(jump.Move);
        for (var i = 0; i < mount.KeyMoves.Count; i++)
            if (mount.KeyMoves[i].Held is null && charge.Blows.Ready(mount.KeyMoves[i])) return true;
        return false;
    }

    private bool Road(Charge charge, WorldPosition at, WorldPosition target, WorldPosition owner, bool steers)
    {
        if (charge.Via is { } via) return GuardRoad.Approach(host, charge.Body, at, via);
        var straight = GuardRoad.Approach(host, charge.Body, at, target);
        // A running foe can keep its distance on a perfectly good road.
        // Wait for the body itself to stop before stepping around a prop.
        var stopped = charge.Stalled >= (charge.Native ? 2.8 : 0.8) && charge.Gait.Speed is not > 0.75;
        if (!steers || straight && (!stopped || _clock < charge.TurnUntil + 0.5) || host.Swims(charge.Body.Horse))
            return straight;
        if (GuardRoad.Around(host, at, target, owner, charge.OtherSide) is not { } next) return straight;
        (charge.Via, charge.TurnUntil, charge.OtherSide) = (next, _clock + 2, !charge.OtherSide);
        return true;
    }

    private bool Approach(Charge charge, in RideStep step, WorldPosition target, bool walk)
    {
        if (charge.Blows.StrikesBehind) return Drive(charge, new(default, default, 0, false), 0);
        var to = new Vector2((float)(target.X - step.At.X), (float)(target.Z - step.At.Z));
        var flat = to.Length();
        var ahead = flat < 0.01f ? default : to / flat;
        var stop = charge.Via is null ? 2.6 : 0;
        var speed = walk ? Math.Clamp((flat - stop) * 3, 0, Math.Min(7, charge.Body.Mount.Reins.Canter)) : 0;
        if (charge.Via is not null && step.Seconds > 0) speed = Math.Min(speed, flat / step.Seconds);
        return Drive(charge, new(speed > 0 ? ahead : default, ahead, speed, false), 0);
    }

    private void DriveBlow(Charge charge)
    {
        if (charge.Blows.Goes is { } order) Drive(charge, order, charge.Blows.Over);
        else EndFight(charge);
    }

    private bool DriveLeap(Charge charge) => Drive(charge, charge.Leap!.Order, charge.Leap.Look);

    private bool Drive(Charge charge, in HandlingOrder order, uint look)
    {
        if (charge.Steer is not { } steer || look != 0 && !steer.Show(look) || !steer.Drive(order))
        {
            EndFight(charge);
            return false;
        }
        charge.OrderedJump = order.Jump;
        return true;
    }

    private void StopMove(Charge charge)
    {
        if (charge.Blows.Striking) SaddleCoordinator.Quietly(charge.Blows.Stop);
        StopSteer(charge);
        if (charge.ShowsOver)
        {
            charge.ShowsOver = false;
            SaddleCoordinator.Quietly(() => host.ClearShow(charge.Body.Horse));
        }
        charge.Jump.Reset();
    }

    private void StopSteer(Charge charge)
    {
        charge.Via = null;
        charge.Driving = false;
        charge.LeaseWaited = 0;
        charge.OrderedJump = false;
        charge.Leap?.Drop();
        charge.Leap = null;
        if (charge.Steer is { } steer)
        {
            charge.Steer = null;
            SaddleCoordinator.Quietly(steer.Dispose);
        }
    }

    private KeyMove? PickKeyMove(Charge charge, Mount mount, in RideStep step, WorldPosition targetAt)
    {
        KeyMove? best = null;
        var bestScore = double.NegativeInfinity;
        foreach (var move in mount.KeyMoves)
        {
            if (move.Held is not null || !charge.Blows.Ready(move) || !MoveReaches(mount, move, step, targetAt)) continue;
            var score = move.Springs is not null || move.Grabs is not null
                ? 10 + move.Blow.Strength
                : move.Blow.Strength + (move.Holds is not null ? 2 : 0) + (move.Poisons is not null ? 1 : 0);
            if (score > bestScore) (best, bestScore) = (move, score);
        }
        return best;
    }

    private static bool MoveReaches(Mount mount, KeyMove move, in RideStep step, WorldPosition targetAt)
    {
        var flat = Pouncing.Flat(step.At, targetAt);
        var dy = Math.Abs(targetAt.Y - step.At.Y);
        var aside = flat < 0.25 ? 0 : Math.Abs(Math.IEEERemainder(Math.Atan2(targetAt.X - step.At.X, targetAt.Z - step.At.Z) * 180 / Math.PI - step.YawDegrees, 360));
        if (move.Springs is { } springs)
            return step.Gait is not (HorseGait.Airborne or HorseGait.Swimming) && dy <= Pouncing.Steepest && flat <= springs.Reach && aside <= springs.Angle;
        if (move.Grabs is { } grabs)
            return step.Gait != HorseGait.Airborne && (step.Gait == HorseGait.Swimming ? grabs.Water : grabs.Land) is not null && dy <= move.Height && flat <= grabs.Reach && aside <= grabs.Angle;
        var afloat = step.Gait == HorseGait.Swimming && mount.Reins.Swimmer is not { Aims: true };
        if (step.Gait == HorseGait.Airborne || afloat) return false;
        var blow = move.From(step.Gait);
        return step.Speed <= blow.TopSpeed && dy <= move.Height && Pouncing.Flat(HorseBlows.Ahead(step, blow.Ahead), targetAt) <= blow.Radius;
    }

    private bool CanLeapTo(GuardJump jump, in RideStep step, WorldPosition targetAt)
    {
        if (step.Gait is HorseGait.Airborne or HorseGait.Swimming) return false;
        if (Pouncing.Flat(step.At, targetAt) > jump.Ahead + jump.Move.Blow.Ahead + jump.Move.Blow.Radius * 0.5) return false;
        return GuardRoad.Safe(host, step.At, targetAt, landing: true);
    }

    /// <summary>The damage in its block is one number for all levels. The horse has its owner's. Only a block attack needs this factor.</summary>
    private void Strengthen(Charge charge)
    {
        if (!charge.Native || host.LevelOf(charge.Body.Horse) is not { } level) return;
        var factor = Balance.AloneFactor(level, host.Rules.DamageFactor * charge.Body.Numbers.Strength);
        if (Math.Abs(factor - charge.BlowsFactor) > 0.001 && host.SetBlows(charge.Body.Horse, factor)) charge.BlowsFactor = factor;
    }

    private bool Near(EntityId owner, EntityId other, double range = Balance.GuardRange) =>
        host.PositionOf(owner) is { } a && host.PositionOf(other) is { } b && a.DistanceTo(b) <= range;

    private void Mend(Charge charge, double seconds)
    {
        if (!host.TryGetHealth(charge.Body.Horse, out var health) || health.Dead || health.Current <= 0 || health.Max <= 0) return;
        charge.Peace = charge.LastHealth >= 0 && health.Current < charge.LastHealth ? 0 : charge.Peace + seconds;
        charge.LastHealth = health.Current;
        if (charge.Peace < Balance.PeaceAfter || health.Current >= health.Max)
        {
            charge.Mending = 0;
            return;
        }
        charge.Mending += health.Max * host.Rules.HealPerMinutePercent / 100 / 60 * seconds;
        var whole = (int)charge.Mending;
        if (whole <= 0) return;
        charge.Mending -= whole;
        host.Heal(charge.Body.Horse, whole);
        charge.LastHealth = Math.Min(health.Max, health.Current + whole);
    }

    /// <summary>Hears hits on the horses and on and by their owners, and no others.</summary>
    private void Listen()
    {
        var wanted = _wanted;
        wanted.Clear();
        foreach (var charge in _charges.Values)
        {
            wanted.Add(charge.Body.Horse);
            charge.ListeningOwner = host.PlayerOf(charge.Body.Owner);
            if (!charge.ListeningOwner.IsNone) wanted.Add(charge.ListeningOwner);
        }
        if (!host.CombatReady) wanted.Clear();
        if (wanted.SetEquals(_watched)) return;
        try
        {
            var next = wanted.Count == 0 ? null : host.SubscribeHurt([.. wanted], OnHurt);
            _hurt?.Dispose();
            (_hurt, _watched, _wanted) = (next, wanted, _watched);
        }
        catch (KilnUnavailableException e) { host.Warn($"The horses can't hear hits now: {e.Message}"); }
    }

    private void OnHurt(EntityHurtEvent e)
    {
        if (e.Canceled) return;
        try
        {
            var amount = Seen(e.Target, Foes.Attacker(e), e.Amount, (e.Flags & HitFlags.Healing) != 0);
            if (amount != e.Amount) e.Amount = amount;
        }
        catch (Exception x) when (x is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            host.Warn($"A mount could not check the hit: {x.Message}");
        }
    }
}
