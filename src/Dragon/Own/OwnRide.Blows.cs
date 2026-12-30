// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The blows a ridden dragon gives on the ground and in a hover: keys, reach, harm, looks, sounds and shakes. The table of blows is in <see cref="OwnBlows"/>.</summary>
internal sealed partial class OwnRide
{
    private readonly OwnBlowWaits _blowWaits = new();
    private OwnSlamRing? _ring;
    private Vector3? _waveFrom;
    private HashSet<EntityId> _blowStruck = [];
    private OwnBlow _activeBlow;
    private double _blowBegan, _blowAt;
    private float _blowYaw;
    private DragonPhase _blowSaid = DragonPhase.Over;
    private bool _blowAlone, _lastSwipeLeft, _lastTailLeft;
    private bool _askedBite;
    private int _askedMove;
    private Vector3 _blowFeet;

    /// <summary>The blow currently playing, if any.</summary>
    internal OwnBlow ActiveBlow => _activeBlow;
    internal bool HasRings => _ring is not null;
    internal bool BlowReady(OwnBlowKind kind) => _blowWaits.Ready(kind, _clock);

    /// <summary>Moves possible in her current state, sent to the rider's screen so unavailable moves show no line.</summary>
    internal OwnMoves AvailableMoves
    {
        get
        {
            if (!HasRider || _charge.Aims || _looks.Aims || _looks.Shutting) return OwnMoves.None;
            if (CanStrikeOnGround) return OwnMoves.Ground;
            if (CanHoverGustState) return OwnMoves.Gust;
            return OwnMoves.None;
        }
    }

    private bool HasRider => _asked && _seat.Status == RideStatus.Active && _seat.Id.Body == _body
        && _seat.Rider == Rider && _asleep == 0 && !_reins.IsSilent;
    private bool CanDefendBeside => Serves && Phase == OwnPhase.Waits && !_climbs && _asleep == 0
        && Beside.IsFighting && !Beside.Stays && host.Rules.HorseDefendsOwner;
    private double BlowFactor => host.Rules.DamageFactor * (_blowAlone ? OwnBeside.Harm : 1);
    private bool StillRiding => HasRider && _seenAt is { } here && host.CanStrike(Rider, here, _size);

    private bool CanStrikeOnGround =>
        Phase == OwnPhase.Stands && _in >= _climb.Sits && !_getsOff
        && _feet is { Keeps: true } feet && !feet.IsLying && feet.Clip != OwnGround.LieIn && !OwnGround.GetsUp(feet.Clip);

    private bool CanHoverGustState =>
        Phase == OwnPhase.Flies && _down is null
        && _way is { Stands: true, Rolls: 0 } && _looks.Look == OwnLook.Hover;

    /// <summary>Left click without right click.</summary>
    internal void AsksBite()
    {
        if (_askedMove == 0 && _activeBlow == OwnBlow.None && (AvailableMoves & OwnMoves.Bite) != 0) _askedBite = true;
    }

    /// <summary>One of the four mount-move keys (slots 1 to 4: swipe, slam, tail, gust).</summary>
    internal void AsksMove(int slot)
    {
        if (_askedBite || _askedMove != 0 || _activeBlow != OwnBlow.None || slot is < 1 or > KeyMove.Slots) return;
        if ((AvailableMoves & (OwnMoves)(1 << slot)) != 0) _askedMove = slot;
    }

    /// <summary>Processes a queued bite or move key on the ground.</summary>
    private void AsksOnGround(OwnFeet feet)
    {
        var bite = _askedBite;
        var slot = _askedMove;
        (_askedBite, _askedMove) = (false, 0);
        if (!bite && slot == 0) return;
        if (!CanStrikeOnGround || !StillRiding || feet.IsStriking || feet.Burns || _activeBlow != OwnBlow.None || _charge.Aims || _looks.Lights) return;

        var side = _sight.Yaw is { } y ? HuntWay.Off(feet.Yaw, (float)y) : 0f;
        if (bite)
        {
            if (!_blowWaits.Ready(OwnBlowKind.Bite, _clock)) return;
            var foes = NearFoes(feet.Feet, OwnBlows.SearchRadius(OwnBlow.SnapUp) * _size);
            foes.RemoveAll(foe => ((IOwnFireWorld)this).AtBase(foe.At));
            var snapUp = OwnBlows.HasSnapUpTarget(feet.Feet, feet.Yaw, _size, foes);
            BeginBlow(OwnBlows.BiteFor(side, snapUp), feet.Feet, feet.Yaw, slot: 0);
            return;
        }
        var blow = slot switch
        {
            1 => OwnBlows.SwipeFor(side, _lastSwipeLeft),
            2 => OwnBlow.Slam,
            3 => OwnBlows.TailFor(side, _lastTailLeft),
            4 => OwnBlow.Gust,
            _ => OwnBlow.None,
        };
        if (blow == OwnBlow.None || !_blowWaits.Ready(OwnBlows.Of(blow).Kind, _clock)) return;
        if (BeginBlow(blow, feet.Feet, feet.Yaw, slot))
        {
            if (slot == 1) _lastSwipeLeft = blow == OwnBlow.SwipeLeft;
            else if (slot == 3) _lastTailLeft = blow == OwnBlow.LashLeft;
        }
    }

    /// <summary>Processes a queued move key in the air (only hover gust on slot 4 is possible in the air).</summary>
    private void AsksInAir(Vector3 airFeet, float yaw)
    {
        var slot = _askedMove;
        (_askedBite, _askedMove) = (false, 0);
        if (slot != 4 || !CanHoverGustState || !StillRiding || _looks.Gusting || _activeBlow != OwnBlow.None || _charge.Aims || _looks.Lights) return;
        if (!_blowWaits.Ready(OwnBlowKind.Gust, _clock)) return;
        if (!_looks.StartHoverGust()) return;
        BeginBlow(OwnBlow.HoverGust, airFeet, yaw, slot: 4);
    }

    private bool BeginBlow(OwnBlow blow, Vector3 feet, float yaw, int slot, bool alone = false, Vector3? waveFrom = null)
    {
        var spec = OwnBlows.Of(blow);
        if (alone && (!CanDefendBeside || !spec.Ground || slot != 0)) return false;
        if (spec.Ground && _feet?.StartBlow(blow) != true) return false;
        _blowAlone = alone;
        _waveFrom = waveFrom;
        _blowWaits.Start(spec.Kind, _clock);
        if (slot is >= 1 and <= KeyMove.Slots) host.TellWait(Rider, slot, spec.Wait);
        (_activeBlow, _blowBegan, _blowAt, _blowYaw, _blowFeet, _blowSaid) = (blow, _clock, 0, yaw, feet, DragonPhase.Over);
        _blowStruck = [];
        if (spec.Sound is { } cue) host.Sounds(_body, cue);
        ShowBlow(DragonPhase.Sign, feet, yaw, spec.From);
        return true;
    }

    /// <summary>Advances the running blow and any active slam shockwave rings.</summary>
    private void StepBlows(double seconds, Vector3 feet, float yaw)
    {
        if (_activeBlow == OwnBlow.None && _ring is null) return;
        if (_blowAlone ? !CanDefendBeside : !StillRiding || Phase is not (OwnPhase.Stands or OwnPhase.Flies)
            || _activeBlow == OwnBlow.HoverGust && !_looks.Gusting)
        {
            StopBlow();
            return;
        }
        if (_activeBlow == OwnBlow.None)
        {
            StepRing(seconds);
            return;
        }
        var spec = OwnBlows.Of(_activeBlow);
        var before = _blowAt;
        // Time zero is the frame in which the clip begins. The flight integrator's cap does not slow that clip.
        _blowAt = _clock - _blowBegan;
        _blowFeet = feet;
        var lands = before < spec.From && _blowAt >= spec.From;
        if (lands)
        {
            if (!HuntStroke.IsSwipe(spec.As)) _blowYaw = yaw;
            ShowBlow(DragonPhase.Now, feet, _blowYaw, spec.Falls);
            host.Sounds(_body, DragonKinds.Slaps);
            if (!_blowAlone && !_aiming!.On) host.Pushes(Rider, AirPush.Hits, 0, spec.Shake);
        }

        if (_blowAt >= spec.From && before < spec.To)
        {
            var fromDone = (float)Math.Clamp((before - spec.From) / spec.Falls, 0, 1);
            var toDone = (float)Math.Clamp((_blowAt - spec.From) / spec.Falls, 0, 1);
            LandBlow(spec, feet, fromDone, toDone);
        }
        if (spec.HasRing && lands)
        {
            var origin = _waveFrom ?? feet + Vector3.Transform(OwnBlows.Seen(_activeBlow, _size).At, HuntWay.Level(_blowYaw));
            _ring = new OwnSlamRing(origin, _size, _blowStruck);
            seconds = _blowAt - spec.From;
        }
        StepRing(seconds);

        if (_blowAt >= spec.To) ShowBlow(DragonPhase.Over, feet, _blowYaw, 0);
        if (_blowAt >= spec.Leaves) _activeBlow = OwnBlow.None;
    }

    private void LandBlow(OwnBlowSpec spec, Vector3 feet, float fromDone, float toDone)
    {
        if (spec.Single && _blowStruck.Count > 0) return;
        var foes = NearFoes(feet, OwnBlows.SearchRadius(spec.Blow) * _size);
        if (foes.Count == 0) return;
        var level = Math.Max(1, host.LevelOf(Rider));
        var factor = BlowFactor;

        List<OwnFoe> matching = [];
        foreach (var foe in foes)
        {
            if (_blowStruck.Contains(foe.Entity) || ((IOwnFireWorld)this).AtBase(foe.At)) continue;
            var local = OwnBlows.Local(foe.At, feet, _blowYaw, _size);
            if (!OwnBlows.Hits(spec.Blow, local, fromDone, toDone)) continue;
            // As in the wild fight, the wind reaches higher than a wing. Keep the extra reach up a slope.
            if (spec.Ground && !HuntStroke.IsUpTo(spec.As, local)
                && (((IOwnFireWorld)this).Ground(foe.At + Vector3.UnitY) is not { } floor || foe.At.Y - floor > HuntNumbers.RingUnder)) continue;
            matching.Add(foe);
        }
        if (matching.Count == 0) return;

        if (spec.Single)
        {
            if (OwnBlows.ClosestTarget(spec.Blow, feet, _blowYaw, _size, matching) is { } target)
                ApplyBlowHit(spec, target, feet, level, factor);
            return;
        }
        foreach (var foe in matching) ApplyBlowHit(spec, foe, feet, level, factor);
    }

    private void ApplyBlowHit(OwnBlowSpec spec, in OwnFoe foe, Vector3 feet, int level, double factor)
    {
        if (!_blowStruck.Add(foe.Entity)) return;
        var local = OwnBlows.Local(foe.At, feet, _blowYaw, _size);
        var amount = OwnBlows.Damage(spec.Blow, foe.Kind, level, factor, OwnBlows.Part(spec.Blow, local));
        if (amount <= 0) return;
        Deal(new(foe.Entity, spec.Blow, amount, spec.DamageKind, OwnBlows.ReactionFor(spec.Blow, foe.Kind), OwnBlows.PushFor(spec.Blow, foe.Kind)));
    }

    private void Deal(in OwnBlowHit hit)
    {
        var strength = CareNow.Strength;
        var scaled = strength == 1.0 ? hit : hit with { Amount = Math.Max(1, (int)Math.Round(hit.Amount * strength)) };
        if (_blowAlone)
        {
            Beside.Hit();
            host.StrikeAlone(Rider, scaled, Beside.Retaliates && scaled.Target == Beside.Foe);
        }
        else host.Strike(Rider, scaled);
    }

    private void StepRing(double seconds)
    {
        if (_ring is not { } ring) return;
        var foes = NearFoes(ring.At, (HuntNumbers.RingTo + 4) * _size);
        var world = (IOwnFireWorld)this;
        foreach (var hit in ring.Step(seconds, foes, Math.Max(1, host.LevelOf(Rider)), BlowFactor, world.AtBase, world.Ground))
            Deal(hit);
        if (ring.Over) _ring = null;
    }

    private void ShowBlow(DragonPhase phase, Vector3 feet, float yaw, double seconds)
    {
        if (_activeBlow == OwnBlow.None || phase == _blowSaid || _body.IsNone) return;
        _blowSaid = phase;
        var (what, at, way, reach) = OwnBlows.Seen(_activeBlow, _size);
        var turn = HuntWay.Level(yaw);
        var place = World(_waveFrom ?? feet + Vector3.Transform(at, turn));
        host.Does(new(what, phase, _body, place, Vector3.Transform(way, turn), reach, Seconds: (float)seconds));
    }

    /// <summary>Ends any active blow cleanly when the rider dismounts, dies, leaves, or the body goes away.</summary>
    private void StopBlow()
    {
        (_askedBite, _askedMove, _blowAlone) = (false, 0, false);
        if (_activeBlow != OwnBlow.None)
        {
            ShowBlow(DragonPhase.Over, _blowFeet, _blowYaw, 0);
            _activeBlow = OwnBlow.None;
            _blowStruck.Clear();
        }
        _ring = null;
        _looks.StopGust(_way?.Hovers == true);
    }

    /// <summary>Sends remaining move-key waits to the rider's screen after climbing on.</summary>
    private void TellWaits()
    {
        (int Slot, OwnBlowKind Kind)[] slots = [(1, OwnBlowKind.Swipe), (2, OwnBlowKind.Slam), (3, OwnBlowKind.Tail), (4, OwnBlowKind.Gust)];
        foreach (var (slot, kind) in slots)
            if (_blowWaits.Left(kind, _clock) is var left and > 0.05) host.TellWait(Rider, slot, left);
    }

    private List<OwnFoe> NearFoes(Vector3 center, double radius)
    {
        List<OwnFoe> all = [];
        if (_blowAlone && Phase == OwnPhase.Waits)
        {
            BesideFoes(all, center, radius);
            return all;
        }
        foreach (var (entity, place, kind) in host.Foes(_body, World(center), radius))
            if (!entity.IsNone && !entity.IsPlayer && entity != _body) all.Add(new(entity, Off(place), kind));
        return all;
    }
}
