// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal interface IBlowHost
{
    HorseRules Rules { get; }
    int LevelOf(EntityId horse);
    /// <summary>Goes through every creature of the world: not for each step.</summary>
    IReadOnlyList<EntityId> FoesNear(WorldPosition at, double radius);
    /// <summary>For one who looks again and again: who is there may come a step or two later, and not all of them are foes.</summary>
    Around Around() => new(null, FoesNear);
    bool IsFoe(EntityId entity);
    WorldPosition? PositionOf(EntityId entity);
    void Strike(EntityId target, int amount, EntityId attacker, HitReaction reaction, byte pushBack);
    /// <summary>Plays one of the horse's own clips once; null when this game can't.</summary>
    IClip? Play(EntityId horse, string sequence);
    /// <summary>Whether a horse and its rider can begin a clip in the same picture.</summary>
    bool KeepsTime { get; }
    /// <summary>Plays one of <see cref="HorseClips.Timed"/>, beginning in so many seconds; less than 0: so long ago.</summary>
    IClip? PlayFrom(EntityId horse, string sequence, double startsIn);
    /// <summary>What is left of its health, 0 for a dead one; null: it is gone, or nobody knows.</summary>
    double? HealthOf(EntityId foe) => null;
    /// <summary>Whether it can be held fast at all. Bosses shrug it off by the status itself.</summary>
    bool MayHold(EntityId foe) => true;
    /// <summary>It stands where it is for so long.</summary>
    void Hold(EntityId foe, double seconds, EntityId by) { }
    /// <summary>It is seen to be poisoned for so long; the harm is done by <see cref="Poison"/>.</summary>
    void ShowPoisoned(EntityId foe, double seconds, EntityId by) { }
    void Poison(EntityId foe, int amount, EntityId by) { }
    /// <summary>Whether it can be taken along and thrown: no boss, no elite, none of the mod's dragons. The others stand like a tree.</summary>
    bool MayThrow(EntityId foe) => true;
    /// <summary>It hangs on this animal from now on; null: this game can't, and it stays where it stands.</summary>
    ICarried? Carry(EntityId foe, EntityId by) => null;
}

/// <summary>Where the horse is and what its rider asks for in one step.</summary>
/// <param name="Asks">The mount key its rider pressed, 0 for none (<see cref="KeyMove.Slot"/>).</param>
/// <param name="Breath">The share of its breath there is.</param>
/// <param name="Moves">Its rider wants to go somewhere.</param>
internal readonly record struct RideStep(double Seconds, WorldPosition At, double YawDegrees, double Speed, HorseGait Gait, bool Dodge, bool Back, int Asks = 0,
    double Breath = 1, bool Moves = false);

/// <summary>
/// The blows of one horse. Ridden: the rider's dodge key, which has nothing to do in a saddle, makes it rear, or kick out behind with
/// "back" held, and a canter or gallop tramples what stands in the way. Another animal does what its file says in place of these (<see cref="Fights"/>), and may have moves with
/// keys of their own (<see cref="KeyMove"/>). The attack buttons stay with the rider's own weapon. Every hit
/// counts as the rider's, so experience and anger go where they belong. A horse alone rears by its own AI (blocks/creatures.json) and
/// kicks here, at what stands behind it (<see cref="HorseGuard"/>): those hits are its own.
/// </summary>
/// <param name="strength">The horse's own (<see cref="HorseNumbers.Strength"/>).</param>
/// <param name="waits">The waits of its key moves, which outlive the ride; null: they end with it.</param>
/// <param name="ails">What its moves leave on enemies, which outlives the ride too.</param>
internal sealed partial class HorseBlows(IBlowHost host, Mount mount, HorseMoment who, Logger log, double strength = 1, MoveWaits? waits = null, Ails? ails = null)
{
    internal double Strength { get; set; } = strength;

    private readonly Dictionary<EntityId, double> _trampled = [];
    private IReadOnlyList<EntityId> _about = [];
    private Around? _around;
    private double _lookAgain;
    private readonly Dictionary<HorseBlow, double> _ready = [];
    private double _now;
    private Blow? _blow;
    /// <summary>The key move that runs; null for a rear and a kick.</summary>
    private KeyMove? _move;
    private MoveWaits? _waits = waits;
    private readonly Ails _ails = ails ?? new(host);
    private double _since, _fallen;
    private bool _runs, _landed, _held;
    private IClip? _clip;
    /// <summary>The leap at an enemy that runs, with whom it is at and what they had left before the blow; null: none does.</summary>
    private Pouncing? _pounce;
    private EntityId _prey;
    private double _had;
    /// <summary>The snap that runs, and who hangs in the jaws; null: none.</summary>
    private Grabbing? _grab;
    private ICarried? _carried;
    private AttachmentOffset _taken;
    /// <summary>Seconds a blow waits for its clip, which waits for whatever the body is doing (a stagger).</summary>
    private const double ClipWait = 0.25;
    /// <summary>At a gallop it looks for foes this often and this far: what it can reach until it looks again.</summary>
    private const double LookEvery = 0.5, LookRange = 12;

    /// <summary>The state of the clip it strikes with; 0: it doesn't, or that has none.</summary>
    internal uint Shows => _pounce is { } pounce ? pounce.Seat : _grab is { } grab ? grab.Look : _blow is { Move.Clip.Length: > 0 } blow ? PlayerAnimStates.IdOf(blow.Move.State) : 0;
    /// <summary>What the rider's body does along with the horse.</summary>
    internal RiderAct Act => _blow?.Kind switch { HorseBlow.Rear => RiderAct.Rear, HorseBlow.Kick => RiderAct.Kick, _ => RiderAct.None };
    internal bool Striking => _blow is not null || _pounce is not null || _grab is not null;
    /// <summary>The animal rolls its prey under water, and its rider with it (<see cref="Grabbing.Dunks"/>).</summary>
    internal bool Dunks => _grab is { Dunks: true };
    /// <summary>It rears or kicks: its legs are taken.</summary>
    internal bool Busy => _blow is not null && _move is null;
    /// <summary>Metres per second it goes at most while a key move runs; null while none does.</summary>
    internal double? Most => _move is not null && _blow is { TopSpeed: < double.PositiveInfinity } blow ? blow.TopSpeed : null;
    /// <summary>A move of its rider's keys runs.</summary>
    internal bool Moves => _move is not null;
    internal bool StrikesBehind => _move?.Behind is { } back && back == _blow;
    /// <summary>Where a leap at an enemy or a snap at one takes it in this step, whatever its rider's keys say; null: they have the reins.</summary>
    internal HandlingOrder? Goes => _pounce?.Order ?? _grab?.Order;
    /// <summary>The state its body shows in place of the gait's while it strikes out of a gait (<see cref="Move.Over"/>); 0: it doesn't.</summary>
    internal uint Over => _pounce is { } pounce ? pounce.Look : _grab is { } grab ? grab.Look : _blow is { Move: { Over: true } move } ? PlayerAnimStates.IdOf(move.State) : 0;
    internal bool Ready(Blow blow) => !Striking && _ready.GetValueOrDefault(blow.Kind) <= _now;
    /// <summary>This key move is an attack whose wait is over and nothing else is running.</summary>
    internal bool Ready(KeyMove move) => !Striking && move.Held is null && Waits.Left(move) <= 0;
    /// <summary>Whom an animal fighting beside its owner prefers to pounce on or grab when it is in reach; none when ridden.</summary>
    internal EntityId PreferredPrey { get; set; }
    internal MoveWaits Waits => _waits ??= new(() => _now);

    /// <returns>The key move that began in this step, if one did.</returns>
    internal KeyMove? Tick(in RideStep step)
    {
        _now += step.Seconds;
        // Without a shared one it is this one's to keep going.
        if (ails is null) _ails.Tick(step.Seconds);
        var pressed = step.Dodge && !_held;
        _held = step.Dodge;
        if (_pounce is not null)
        {
            Leaps(step);
            return null;
        }
        if (_grab is not null)
        {
            Rolls(step);
            return null;
        }
        if (_blow is { } blow)
        {
            _since += step.Seconds;
            // Its legs run on under it in the gait it struck out of. Once it has landed there is no need for that any more: one that stops or falls into another gait does so.
            if (blow.Move.Over && _landed && _move!.From(step.Gait) != blow)
            {
                End();
                return null;
            }
            // Without the clip nobody sees the blow coming, neither friend nor foe: until it runs, or once it is cut off, nothing lands.
            if (!_runs || !_landed && _clip?.State == ClipState.Over)
            {
                if (!_runs && _clip!.State == ClipState.Runs) (_runs, _since) = (true, 0);
                else if (_clip!.State == ClipState.Over || _since > ClipWait)
                {
                    if (!_runs)
                    {
                        if (_move is null) _ready.Remove(blow.Kind);
                        else Waits.Forgets(_move);
                    }
                    End();
                }
                return null;
            }
            if (!_landed && _since >= blow.HitAt)
            {
                _landed = true;
                Land(blow, step);
            }
            if (_since >= blow.Lasts) End();
            return null;
        }
        if (step.Asks > 0 && Does(step) is { } move) return move;
        if (pressed && (step.Back ? mount.Fights.Behind ?? mount.Fights.Front : mount.Fights.Front) is { } wanted) Begin(wanted, step);
        else if (who.Rider.IsNone == false && !pressed && step.Gait is HorseGait.Canter or HorseGait.Gallop && mount.Fights.Trample is { } trample) Trample(step, trample);
        return null;
    }

    /// <summary>The move of the key that was pressed, if it has one there, its wait is over, it has the breath and can do it as it goes.</summary>
    private KeyMove? Does(in RideStep step)
    {
        var asked = step.Asks;
        var move = mount.KeyMoves.FirstOrDefault(m => m.Slot == asked);
        if (move is null or { Held: not null } || Waits.Left(move) > 0 || move.Stamina > step.Breath
            || !(move.Springs is { } springs ? Springs(springs, step, move) : move.Grabs is { } grabs ? Grabs(grabs, step, move) : Begin(step.Back && move.Behind is { } back ? back : move.From(step.Gait), step, move))) return null;
        Waits.Starts(move);
        return move;
    }

    /// <summary>A great leap came down: the move that comes with it, if somebody is there for it, its wait is over and it has the breath.</summary>
    /// <param name="fallen">Metres it came down.</param>
    internal bool Pounces(in RideStep step, KeyMove move, double fallen, bool evenOnMiss = false)
    {
        if (Waits.Left(move) > 0 || move.Stamina > step.Breath || !evenOnMiss && !Within(Ahead(step, move.Blow.Ahead), move.Blow.Radius, move.Height).Any()
            || !Begin(move.Blow, step, move)) return false;
        _fallen = fallen;
        Waits.Starts(move);
        return true;
    }

    /// <summary>The ride is over: a blow that hasn't landed doesn't.</summary>
    internal void Stop()
    {
        End();
        _trampled.Clear();
    }

    /// <param name="move">The key move it belongs to, which counts its wait itself.</param>
    internal bool Begin(Blow blow, in RideStep step, KeyMove? move = null)
    {
        if (_blow is not null) return false;
        var afloat = step.Gait == HorseGait.Swimming && mount.Reins.Swimmer is not { Aims: true };
        if (step.Gait == HorseGait.Airborne || afloat || step.Speed > blow.TopSpeed || move is null && _ready.GetValueOrDefault(blow.Kind) > _now) return false;
        // A move without a clip yet begins all the same; one with a clip that can't be shown doesn't.
        IClip? clip = null;
        if (blow is { Move.Over: false, Sequence.Length: > 0 } && (clip = host.Play(who.Horse, blow.Sequence)) is null) return false;
        (_blow, _move, _clip, _since, _runs, _landed) = (blow, move, clip, 0, clip is null || clip.State == ClipState.Runs, false);
        if (move is null) _ready[blow.Kind] = _now + blow.Cooldown;
        return true;
    }

    private void End()
    {
        (_blow, _move, _pounce, _grab) = (null, null, null, null);
        LetsGo();
        _clip?.Dispose();
        _clip = null;
    }

    // --------------------------------------------------------------------------------------------------- a leap at somebody

    private bool Springs(Spring how, in RideStep step, KeyMove move)
    {
        if (_blow is not null || step.Gait is HorseGait.Airborne or HorseGait.Swimming) return false;
        _prey = Prey(how.Reach, how.Angle, step);
        (_move, _pounce) = (move, new Pouncing(how));
        _pounce.Begin(step, host.PositionOf(_prey));
        return true;
    }

    /// <summary>Whom it means: the preferred foe if in reach, else the nearest ahead, one to the side counting for farther than it is.</summary>
    private EntityId Prey(double reach, double angle, RideStep step)
    {
        if (!PreferredPrey.IsNone && PreferredPrey != who.Horse && PreferredPrey != who.Rider && host.IsFoe(PreferredPrey)
            && host.PositionOf(PreferredPrey) is { } wanted && Math.Abs(wanted.Y - step.At.Y) <= Pouncing.Steepest
            && Pouncing.Flat(step.At, wanted) <= reach
            && Math.Abs(Math.IEEERemainder(Math.Atan2(wanted.X - step.At.X, wanted.Z - step.At.Z) * 180 / Math.PI - step.YawDegrees, 360)) <= angle)
            return PreferredPrey;
        var (best, least) = (EntityId.None, double.PositiveInfinity);
        foreach (var foe in host.FoesNear(step.At, reach))
        {
            if (foe == who.Horse || foe == who.Rider || !host.IsFoe(foe) || host.PositionOf(foe) is not { } at || Math.Abs(at.Y - step.At.Y) > Pouncing.Steepest) continue;
            var aside = Math.Abs(Math.IEEERemainder(Math.Atan2(at.X - step.At.X, at.Z - step.At.Z) * 180 / Math.PI - step.YawDegrees, 360));
            var far = Pouncing.Flat(step.At, at) * (1 + aside / angle);
            if (aside <= angle && far < least) (best, least) = (foe, far);
        }
        return best;
    }

    private void Leaps(in RideStep step)
    {
        var (pounce, move, how) = (_pounce!, _move!, _move!.Springs!);
        if (pounce.Tick(step, _prey.IsNone ? null : host.PositionOf(_prey)))
        {
            EntityId[] there = [.. Within(Ahead(step, how.Near), move.Blow.Radius, move.Height).Where(foe => foe != who.Horse && foe != who.Rider)];
            if (there.Length == 0) pounce.Ends(how.Misses, open: false);
            else
            {
                if (!there.Contains(_prey)) _prey = there[0];
                _had = host.HealthOf(_prey) ?? 0;
                var amount = Land(move.Blow, step);
                pounce.Ends(_had > 0 && _had <= amount ? how.Fells : how.Meets, open: true);
            }
        }
        // The game says what became of the enemy a step or two later. One that said nothing by then stands as it was thought to.
        else if (pounce.Open)
        {
            var has = host.HealthOf(_prey);
            if (has is null or <= 0) pounce.Ends(how.Fells, open: false);
            else if (has < _had) pounce.Ends(how.Meets, open: false);
            else if (pounce.Since >= Pouncing.Answers) pounce.Ends(how.Meets, open: false);
        }
        if (!pounce.Busy) End();
    }

    // ---------------------------------------------------------------------------------------------------- jaws that hold somebody

    private bool Grabs(Grab how, in RideStep step, KeyMove move)
    {
        if (Striking || step.Gait == HorseGait.Airborne || (step.Gait == HorseGait.Swimming ? how.Water : how.Land) is not { } way) return false;
        _prey = Prey(how.Reach, how.Angle, step);
        (_move, _grab) = (move, new Grabbing(how, way, _prey.IsNone ? GrabEnd.Misses : host.MayThrow(_prey) ? GrabEnd.Rolls : GrabEnd.Slips));
        _grab.Begin(step, host.PositionOf(_prey));
        return true;
    }

    private void Rolls(in RideStep step)
    {
        var (grab, move, how) = (_grab!, _move!, _move!.Grabs!);
        var at = _prey.IsNone ? null : host.PositionOf(_prey);
        grab.Tick(step, at);
        while (grab.Happens() is { } moment)
        {
            if (moment == GrabMoment.Bites)
            {
                // Whoever got away meanwhile: the jaws have shut on nothing, and the animal is as it was.
                if (at is not { } there || !InJaws(step, there, grab.Ahead, how) || Math.Abs(there.Y - step.At.Y) > move.Height)
                {
                    End();
                    return;
                }
                if (grab.End == GrabEnd.Rolls)
                {
                    host.Hold(_prey, grab.Lasts, By);
                    if ((_carried = host.Carry(_prey, who.Horse)) is { } carried) _taken = carried.From;
                }
                Bites(move, 1, grab.End == GrabEnd.Rolls ? HitReaction.None : move.Blow.Reaction, grab.End == GrabEnd.Rolls ? (byte)0 : move.Blow.PushBack);
            }
            else if (moment == GrabMoment.Hits) Bites(move, 1, HitReaction.None, 0);
            else if (grab.End == GrabEnd.Slips) Bites(move, 1, move.Blow.Reaction, move.Blow.PushBack);
            else
            {
                LetsGo();
                Bites(move, how.Throw / move.Blow.Strength, HitReaction.ThrowIntoAir, how.Push);
            }
        }
        // One that died of it falls out of the jaws. The game has its body then.
        if (_carried is not null && host.HealthOf(_prey) is null or <= 0) LetsGo();
        _carried?.To(grab.Place(_taken));
        if (grab.Over) End();
    }

    private bool InJaws(in RideStep step, WorldPosition there, double ahead, Grab how)
    {
        if (Pouncing.Flat(Ahead(step, ahead), there) <= how.Catches) return true;
        // On its own it cannot back up to put a close attacker at the tip.
        // Count the length of the jaws too, still inside the forward snap.
        if (!who.Rider.IsNone) return false;
        var (sin, cos) = Math.SinCos(step.YawDegrees * Math.PI / 180);
        var x = there.X - step.At.X;
        var z = there.Z - step.At.Z;
        var along = x * sin + z * cos;
        return along > 0 && along < ahead && Math.Abs(x * cos - z * sin) <= how.Catches &&
            along >= Pouncing.Flat(step.At, there) * Math.Cos(how.Angle * Math.PI / 180);
    }

    private EntityId By => who.Rider.IsNone ? who.Horse : who.Rider;

    /// <summary>What one turn takes from whoever it has. Nobody strikes the dead.</summary>
    private void Bites(KeyMove move, double times, HitReaction reaction, byte push)
    {
        if (host.HealthOf(_prey) is <= 0) return;
        Hit(_prey, HorseBlow.Move, Balance.Damage(move.Blow, host.LevelOf(who.Horse), host.Rules.DamageFactor * Strength * times * (who.Rider.IsNone ? 0.5 : 1)), reaction, push, 0);
    }

    private void LetsGo()
    {
        var held = _carried;
        _carried = null;
        held?.Dispose();
    }

    /// <returns>What it takes from each.</returns>
    private int Land(Blow blow, in RideStep step)
    {
        var level = host.LevelOf(who.Horse);
        var factor = host.Rules.DamageFactor * Strength;
        var amount = Balance.Damage(blow, level, factor * (_move?.AfterLeap?.Times(_fallen) ?? 1));
        var at = Ahead(step, blow.Ahead);
        foreach (var foe in _move is { } move ? Within(at, blow.Radius, move.Height) : host.FoesNear(at, blow.Radius))
        {
            Hit(foe, blow.Kind, amount, blow.Reaction, blow.PushBack, 0);
            if (_move is { } ailing && foe != who.Horse && foe != who.Rider)
                _ails.Leaves(foe, ailing, level, factor, who.Rider.IsNone ? who.Horse : who.Rider);
        }
        return amount;
    }

    /// <summary>The foes around a point as far as a move says: so far to the sides, so far above and below.</summary>
    private IEnumerable<EntityId> Within(WorldPosition at, double radius, double height)
    {
        foreach (var foe in host.FoesNear(at, Math.Sqrt(radius * radius + height * height)))
            if (host.PositionOf(foe) is { } there && Math.Abs(there.Y - at.Y) <= height && Math.Sqrt(Math.Pow(there.X - at.X, 2) + Math.Pow(there.Z - at.Z, 2)) <= radius)
                yield return foe;
    }

    private void Trample(in RideStep step, Trample how)
    {
        _around ??= host.Around();
        if (_lookAgain <= _now)
        {
            _around.Looks(step.At, LookRange);
            _lookAgain = _now + LookEvery;
        }
        if (_around.Takes() is { } about) _about = about;
        var chest = Ahead(step, how.Ahead);
        foreach (var foe in _about)
        {
            if (foe == who.Horse || foe == who.Rider || _trampled.TryGetValue(foe, out var again) && again > _now) continue;
            if (host.PositionOf(foe) is not { } at || at.DistanceTo(chest) > how.Radius) continue;
            if (!host.IsFoe(foe))
            {
                // To ask what it is takes long: not in each step beside it.
                _trampled[foe] = _now + LookEvery;
                continue;
            }
            _trampled[foe] = _now + how.Again;
            Hit(foe, HorseBlow.Trample, Balance.TrampleDamage(mount, step.Speed, host.LevelOf(who.Horse), host.Rules.DamageFactor * Strength),
                Balance.TrampleReaction(mount.Gaits, step.Speed), Balance.TramplePush(step.Speed), (float)step.Speed);
        }
        if (_trampled.Count > 32)
            foreach (var (foe, again) in _trampled.ToArray())
                if (again <= _now) _trampled.Remove(foe);
    }

    private void Hit(EntityId foe, HorseBlow blow, int amount, HitReaction reaction, byte pushBack, float speed)
    {
        if (foe == who.Horse || foe == who.Rider || amount <= 0) return;
        host.Strike(foe, amount, who.Rider.IsNone ? who.Horse : who.Rider, reaction, pushBack);
        HorseEvents.RaiseBlowLanded(who, blow, foe, speed, log);
    }

    internal static WorldPosition Ahead(in RideStep step, double metres)
    {
        var yaw = step.YawDegrees * Math.PI / 180;
        return new WorldPosition(step.At.X + Math.Sin(yaw) * metres, step.At.Y + 0.6, step.At.Z + Math.Cos(yaw) * metres);
    }
}
