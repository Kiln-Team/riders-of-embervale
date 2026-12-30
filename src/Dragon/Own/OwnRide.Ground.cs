// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What she does by herself: she comes when she is called, looks for a place and lands, waits there, lets her owner on and off, and walks with them. How her body goes is in <see cref="OwnFeet"/>.</summary>
internal sealed partial class OwnRide
{
    /// <summary>A way that nobody could fly at first is tried again so often, and good for so long.</summary>
    private const double TriesEvery = 0.25, WaysLast = 25;
    /// <summary>Whoever got down by themselves is off her seat after so long at the latest.</summary>
    internal const double OffWithin = 1.5;

    /// <summary>Null: she flies by <see cref="_way"/>.</summary>
    private OwnFeet? _feet;
    private OwnRoom? _room;
    private OwnThings? _things;
    private IReadOnlyList<OwnWayIn> _ways = [];
    private IReadOnlyList<HuntSolid> _solids = [];
    private OwnBoxes? _boxes;
    private Vector3 _lookedFrom;
    private double _looksAt, _waysAt, _triedAt, _circled, _alone, _tickedAt;
    /// <summary>How they got onto her from the ground, by the seconds they are on her; nothing after a landing.</summary>
    private DragonClimb _climb;
    /// <summary>Her rider wants down to the ground, or flies her there; null: neither.</summary>
    private OwnDown? _down;
    /// <summary>Seconds they have been flying her down for; and until when that is no landing, because they have only just flown on.</summary>
    private double _flown, _flownAt;
    /// <summary>Seconds they have been looking up again out of such a landing; and when they last read that there is no room.</summary>
    private double _pulls, _kills, _saidNo = double.NegativeInfinity;
    /// <summary>They were in Shroud that kills already when she found the place: then every way out of it is a good one.</summary>
    private bool _wasIn;
    /// <summary>They steer her while she goes down by herself: she looks for a place once they let go. And so long on her way to one, until she leaves it.</summary>
    private bool _turnsOff, _goesOn;
    private double _steers;
    private string? _noLanding;
    private OwnLanding _hint;
    /// <summary>The ground below her where the engine doesn't tell, looked for again every so many seconds.</summary>
    private const double GroundEvery = 0.2;
    private double _groundAt = double.NegativeInfinity;
    private double? _ground;
    private double _deep;
    /// <summary>How high the lake below her lies; null: there is none, or Shroud that kills lies higher.</summary>
    private double? _level;
    /// <summary>Her rider wants to get off; wants on; and she flies up only to land nearer to them.</summary>
    private bool _getsOff, _climbs, _nearer;
    // Taken accepts the request before she lies down and enters Climbs.
    internal bool CanLeaveAlone => Phase == OwnPhase.Waits && !_climbs && !Beside.IsFighting;
    /// <summary>Calm on the ground and safe for rest/sleep/drink care poses: never while climbing on, fighting, returning from a fight, or flying.</summary>
    internal bool CanRestAtHome => Phase == OwnPhase.Waits && !_climbs && !Beside.IsActive && !Carries && !IsAloft;
    private bool _offers, _called;
    /// <summary>So many times in a row there was no room about them.</summary>
    private int _noRoom;
    private (RideSessionId Seat, double Since)? _left;
    /// <summary>Where her rider looks from her back, and where her head is by now: -1 far to the left, 1 far to the right.</summary>
    private double _sees, _head;
    private readonly OwnNeck _neck = new(OwnNumbers.HeadQuick);
    private readonly DragonLowDrink _lowDrink = new();
    internal bool IsDrinkingLow => CanRestAtHome && _lowDrink.Phase == DragonLowDrinkPhase.Drinking;
    internal bool DrinkingToward(double yaw) => IsDrinkingLow && _feet is { } feet &&
        MathF.Abs(HuntWay.Off(feet.Yaw, (float)yaw)) <= OwnNumbers.StepsFrom;

    internal OwnFeet? Feet => _feet;
    private float _size = 1;
    /// <summary>How big she is, times what she is made as. Only an admin's try-out changes it; how fast she flies and turns stays the same.</summary>
    internal float Size
    {
        get => _size;
        set
        {
            if (value == _size) return;
            _size = value;
            // The places she has found are those for the size she had.
            (_room, _ways, _last) = (null, [], null);
            if (_feet is { } feet) feet.Size = value;
            if (!_body.IsNone) host.Sizes(_body, value, _asked ? _seat.Id : null);
        }
    }
    /// <summary>The point she turns about, from her feet.</summary>
    private Vector3 Turns => DragonNumbers.Turns * _size;
    /// <summary>Metres from her to somebody, as long as she waits on her feet; null: she doesn't.</summary>
    internal double? WaitsFrom(WorldPosition who) => Phase == OwnPhase.Waits && _feet is { Part: OwnPart.Ground } feet ? World(feet.Feet).DistanceTo(who) : null;

    /// <summary>Where her body was seen in the last step.</summary>
    private WorldPosition? _seenAt;
    /// <summary>Metres to somebody from her, on the ground or over them; null: she isn't out by herself.</summary>
    internal double? FarFrom(WorldPosition who) => Serves && !Carries && _seenAt is { } at ? at.DistanceTo(who) : null;

    /// <summary>Her owner calls her though she is out.</summary>
    /// <returns>False: she is as good as gone.</returns>
    internal bool ComesAgain()
    {
        if (_body.IsNone || Phase is OwnPhase.Over) return Phase == OwnPhase.Comes;
        if (Phase == OwnPhase.Waits)
        {
            _lowDrink.Reset();
            StopBeside();
            StopBlow();
            _feet!.TakeOff();
            _nearer = true;
            Go(OwnPhase.Arrives);
        }
        else if (Phase == OwnPhase.Goes)
        {
            End = OwnEnd.None;
            if (_feet is null) Circles(_attitude);
            else
            {
                // Her feet may still be on the ground.
                _nearer = _feet.Part is OwnPart.Crouches or OwnPart.Rises;
                _feet.Stays();
                Go(OwnPhase.Arrives);
            }
        }
        (_circled, _alone, _looksAt, _noRoom) = (0, 0, 0, 0);
        return true;
    }

    // --------------------------------------------------------------------------------------------------------------- she comes

    /// <summary>Behind whoever calls, so that nobody sees her begin; and she looks at them.</summary>
    private (WorldPosition From, double Yaw) OutOfSight()
    {
        var behind = yawDegrees + 180 + ((int)(rider.Value % 7) - 3) * 12;
        var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level((float)behind)) * (float)OwnNumbers.CallsFrom;
        return (World(way), behind + 180);
    }

    private void Circles(Quaternion attitude)
    {
        _feet = new OwnFeet(this, _ordered, attitude, _looks.Clip, _looks.At) { Solids = _solids, Size = _size };
        Go(OwnPhase.Arrives);
        if (_called) return;
        _called = true;
        host.Sounds(_body, DragonKinds.Roar);
    }

    private void Arrives(Vector3 at)
    {
        var feet = _feet!;
        if (feet.Part == OwnPart.Ground && !_nearer)
        {
            (_circled, _ways, _room, _climbs) = (0, [], null, false);
            Go(OwnPhase.Waits);
            return;
        }
        if (IsForgotten(out var owner, out _)) return;
        feet.Middle = owner;
        if (feet.Part != OwnPart.Circles) return;
        if ((_circled += _clock - _tickedAt) > OwnNumbers.CirclesFor)
        {
            Ends(OwnEnd.NoRoom);
            return;
        }
        if (_ways.Count > 0)
        {
            // They have gone on, or stand where she would.
            if (_clock - _waysAt > WaysLast || DragonPrey.Flat(owner - _ways[0].Feet) is var off && (off > OwnNumbers.LandsOff[^1] + 12 || off < 8)) _ways = [];
            else if (_clock - _triedAt >= TriesEvery)
            {
                _triedAt = _clock;
                if (feet.TryLand(at, _ways, OwnNumbers.NearPulls + OwnNumbers.NearPullsMore * (float)Math.Min(_clock - _waysAt, OwnNumbers.NearPulls))) _ways = [];
                return;
            }
            else return;
        }
        if (_room is null)
        {
            if (_clock < _looksAt && (owner - _lookedFrom).Length() < OwnNumbers.LooksAfter) return;
            (_lookedFrom, _looksAt) = (owner, _clock + OwnNumbers.LooksAgain);
            _room = new OwnRoom(this, OwnRoom.Around(owner, (float)(host.PlaceOf(Rider)?.Yaw ?? 0), _noRoom), size: _size) { Rough = OwnNumbers.Rough(_noRoom) };
        }
        if (_room.Step() is not { } found) return;
        _solids = feet.Solids = _room.Solids ?? [];
        if (found) (_ways, _waysAt, _triedAt, _noRoom) = (_room.Ways, _clock, double.NegativeInfinity, 0);
        else if (++_noRoom == 2)
        {
            host.Answer(Rider, StableReply.No("own-dragon/no-room"));
            host.Say($"no room to land about {World(owner)}: of {_room.LookedAt} places {_room.WereEven} were even, {_solids.Count} things stand there");
        }
        (_room, _looksAt) = (null, _clock + OwnNumbers.LooksAgain);
    }

    /// <summary>Her owner has left the game, or a borrowed dragon was left far off, for a while: she flies home. Waiting owned dragons follow <see cref="HomeReturn"/> while their owner is in the game.</summary>
    /// <param name="owner">Where they are.</param>
    private bool IsForgotten(out Vector3 owner, out double far)
    {
        (owner, far) = host.PlaceOf(Rider) is { } place && Off(place.At) is var there ? (there, World(_feet!.Feet).DistanceTo(place.At)) : (_lookedFrom, double.PositiveInfinity);
        var gone = double.IsPositiveInfinity(far) || Borrowed && Phase == OwnPhase.Waits && far > OwnNumbers.AloneFrom;
        _alone = gone ? _alone + (_clock - _tickedAt) : 0;
        if (_alone < OwnNumbers.AloneFor) return false;
        Ends(OwnEnd.Alone);
        return true;
    }

    // -------------------------------------------------------------------------------------------------------- she waits for them

    private void Waits(double seconds)
    {
        var feet = _feet!;
        if (IsForgotten(out var owner, out var far)) return;
        feet.Carries = false;
        if (_climbs || Beside.IsActive && (!double.IsFinite(far) || !host.CanDefend(Rider)
            || Vector3.Distance(feet.Feet, owner) > Balance.StrayRange))
        {
            StopBeside();
            StopBlow();
        }
        else if (Beside.IsActive)
        {
            if (WaitsForSolids)
            {
                (feet.Fights, feet.Lies, feet.Walks, feet.Hurries, feet.Faces) = (true, false, false, false, null);
                Offers(true);
                AtNeck(false);
                return;
            }
            var foeAt = Beside.IsFighting && host.PositionOf(Beside.Foe) is { } pos && !host.AtBase(pos) ? Off(pos) : (Vector3?)null;
            var foeKind = foeAt.HasValue ? host.TargetOf(Beside.Foe) : GuardTarget.Spared;
            _bystanders.Clear();
            _bystanders.Add(owner);
            var players = host.Bystanders();
            if (players is not null)
                for (var i = 0; i < players.Count; i++) _bystanders.Add(Off(players[i]));
            feet.Bystanders = _bystanders;
            if (Beside.Step(new OwnBeside.Context(
                seconds, _clock, feet, _size, owner, foeAt, foeKind, _bystanders,
                HasAloneFire, players is not null && host.Rules.HorseDefendsOwner,
                _besideClear ??= ClearBeside, _besideReady ??= BlowReady, _besideTry ??= TryBesideBlow,
                _activeBlow, HasRings, _besideStop ??= StopBlow)))
            {
                Offers(true);
                AtNeck(false);
                return;
            }
        }
        feet.Bystanders = [];
        (feet.Fights, feet.Walks, feet.Hurries) = (false, false, false);
        var (wantsDrink, drinkYaw) = CanRestAtHome ? host.LowDrinkOf(_body) : default;
        if (!CanRestAtHome) _lowDrink.Reset();
        if (wantsDrink || _lowDrink.IsActive)
        {
            // Stand on four feet facing open water for drink_low_in -> drink_low -> drink_low_out.
            feet.Lies = false;
            if (_lowDrink.IsActive) feet.Faces = null;
            else if (drinkYaw is { } wy)
            {
                var waterOff = MathF.Abs(HuntWay.Off(feet.Yaw, (float)wy));
                feet.Faces = waterOff > OwnNumbers.StepsFrom ? (float)wy : null;
            }
            else feet.Faces = null;
        }
        else
        {
            // As near as that she lies down, so that they can get on; and stays down until they have gone some way.
            feet.Lies = _climbs || far < (feet.Lies ? OwnNumbers.RisesFrom : OwnNumbers.LiesFor)
                || (Beside.Stays && CanRestAtHome && host.IsStayResting(_body));
            var to = HuntWay.YawOf(owner - feet.Feet);
            var off = MathF.Abs(HuntWay.Off(feet.Yaw, to));
            feet.Faces = !feet.Lies && (off > OwnNumbers.LooksAfterFrom || feet.Faces is not null && off > OwnNumbers.StepsFrom) ? to : null;
        }
        Offers(true);
        // As she begins to lie down: whoever walked up to her neck meanwhile had only the one at her middle for four seconds. What they press then waits until she lies.
        AtNeck(feet.GoesToLie);
        if (!_climbs) return;
        if (far > OwnNumbers.RisesFrom + 4) _climbs = false;
        else if (feet.IsLying)
        {
            var way = host.Climbs(_body, Rider, out var climb);
            if (way == Probe.Later) return;
            (_climbs, _given, _asked) = (false, false, false);
            if (way == Probe.No)
            {
                host.Answer(Rider, s_neck);
                return;
            }
            _climb = climb;
            Offers(false);
            Go(OwnPhase.Climbs);
        }
    }

    private bool HasAloneFire => !_wind.Spent && (Beside.BreathBurns || _wind.Share >= OwnNumbers.FireNeeds);

    private void Offers(bool on)
    {
        if (!on) AtNeck(false);
        if (_offers == on || _body.IsNone) return;
        _offers = on;
        host.Offers(_body, Rider, on ? Taken : null);
    }

    /// <summary>The dragon who has them now; none.</summary>
    private EntityId _atNeck;
    private void AtNeck(bool on)
    {
        if (on != _atNeck.IsNone) return;
        // Her body may be lost by now: what stands beside it goes all the same.
        var her = on ? _body : _atNeck;
        _atNeck = on ? _body : EntityId.None;
        if (!her.IsNone) host.OffersAtNeck(her, Rider, on ? Taken : null);
    }

    /// <summary>There is no way onto her from where they stand.</summary>
    private static readonly StableReply s_neck = StableReply.No("own-dragon/neck");

    /// <summary>Somebody used the prompt on her.</summary>
    internal void Taken(EntityId who)
    {
        if (Phase != OwnPhase.Waits) return;
        if (who != Rider) host.Answer(who, StableReply.No("own-dragon/not-yours"));
        else if (host.Refuses(who) is { } why) host.Answer(who, why);
        // Said at once: they press it from behind her as well.
        else if (NoWayUp is { } where) host.Answer(who, where);
        else
        {
            Beside.Stays = false;
            StopBeside();
            StopBlow();
            _climbs = true;
        }
    }

    /// <summary>She lies there for her rider, and they don't get on her from where they stand: where they do. Null: they do, or she doesn't lie yet.</summary>
    internal StableReply? NoWayUp => Phase == OwnPhase.Waits && _feet is { IsLying: true } && !host.Reaches(_body, Rider) ? s_neck : null;

    // ----------------------------------------------------------------------------------------------- with her rider on the ground

    /// <summary>/dismount asks for the usual climb down, landing first if needed. Repeating it never cancels the request.</summary>
    internal bool RequestDismount()
    {
        if (Phase == OwnPhase.GetsOff) return true;
        if (Phase == OwnPhase.Stands && _in >= _climb.Sits && _feet is { Part: OwnPart.Ground } feet) feet.Stays();
        else if (Phase is not (OwnPhase.Flies or OwnPhase.Lands)) return false;
        _getsOff = true;
        return true;
    }

    private void Obeys(double passes)
    {
        var feet = _feet!;
        feet.Carries = true;
        var keys = _reins.Read(host.Keys(Rider), passes, false, RollKey.None);
        // Until they sit she lies still.
        if (_in < _climb.Sits)
        {
            feet.Lies = true;
            return;
        }
        if (keys.LetsGo)
        {
            LetsGo();
            IsAlone(false);
            return;
        }
        var wish = keys.Wish;
        _sight = wish;
        var round = HuntWay.Off(feet.Yaw, (float)wish.Yaw);
        _sees = MathF.Abs(round) > OwnNumbers.HeadFrom ? 0 : Math.Clamp(round / OwnNumbers.HeadTurns, -1, 1);
        if (wish.Beats)
        {
            _getsOff = false;
            feet.TakeOff();
        }
        // A second time: they stay.
        else if (keys.Lands && feet.Part == OwnPart.Ground)
        {
            feet.Stays();
            _getsOff = !_getsOff;
        }
        feet.Lies = _getsOff;
        feet.Walks = !_getsOff && !WaitsForSolids && wish.Forward > 0.3;
        feet.Hurries = wish.Sprint;
        feet.Faces = _getsOff ? null
            : feet.Walks ? (float?)wish.Yaw + MathF.Atan2((float)wish.Side, (float)wish.Forward) * 180 / MathF.PI
            // Back: she stops, and turns round to them on the spot if they go on.
            : wish.Forward < -0.3 ? feet.IsWalking ? null : (float)wish.Yaw + 180
            // On the spot, for as long as they hold it.
            : Math.Abs(wish.Side) > 0.3 && Math.Abs(wish.Forward) <= 0.3 ? feet.Yaw + 90 * Math.Sign(wish.Side) : null;
        if (_getsOff && feet.IsLying && !WaitsForSolids)
        {
            Go(OwnPhase.GetsOff);
            _leads = host.ClimbsOff(_body, Rider, _seat.Id, at => feet.IsTaken(Off(at)));
        }
        // She never just stands there and nobody knows why.
        _noWay = feet.NoWay ? _noWay + passes : 0;
        if (_noWay >= OwnNumbers.NoWayFor && _clock >= _noWayAgain)
        {
            _noWayAgain = _clock + OwnNumbers.NoWayAgain;
            host.Answer(Rider, StableReply.No("own-dragon/no-way"));
        }
    }

    /// <summary>Where they look, for her fire; nobody: nowhere.</summary>
    private AirWish _sight;

    /// <summary>
    /// Her rider's fire while she is on her feet, by the keys and the rules of the air: standing, and in a walk that goes on under it, though not in a hurry. What her neck doesn't reach she turns to, a step on the
    /// spot at a time, or in a bend as she walks. None while she lies down or gets up, goes up, or while somebody gets on or off: then it is over at once.
    /// </summary>
    private void Fires(double passes, double seconds, OwnFeet feet)
    {
        if (Phase == OwnPhase.Waits)
        {
            _charge.Ends();
            if (!feet.Keeps || feet.IsStriking)
            {
                _aiming!.Ends();
                _looks.Shuts();
                (feet.Burns, _sight, _course) = (false, default, null);
                return;
            }
            var aimsAlone = Beside.IsBreathing;
            if (!aimsAlone && !_aiming!.On && !_looks.Aims && !_looks.Shutting)
            {
                (feet.Burns, _sight, _course) = (false, default, null);
                return;
            }
            _aiming!.Reaches = OwnBeside.BreathRangeMax * _size;
            var aloneSide = _aiming.Stands(seconds, aims: aimsAlone, walks: false);
            feet.Burns = aimsAlone || _looks.Aims || _looks.Shutting;
            if (aloneSide != 0 && aimsAlone) feet.Faces = feet.Yaw + aloneSide * OwnNumbers.AimStep;
            return;
        }
        if (Phase != OwnPhase.Stands || _in < _climb.Sits || _getsOff || !feet.Keeps)
        {
            _aiming!.Ends();
            _charge.Ends();
            _looks.Shuts();
            (feet.Burns, _sight, _course) = (false, default, null);
            Views();
            return;
        }
        var has = HasFire;
        _charge.Step(passes, has && !feet.IsStriking, feet.IsReady, has && feet.IsStriking);
        _aiming!.Reaches = _charge.Reaches;
        var side = _aiming.Stands(seconds, _charge.Aims, feet.Walks);
        // Whatever is ahead of her already, but nearer than her mouth, no turn brings before it: she would go round and round.
        var aimed = _aiming.Target - feet.Feet;
        if (DragonPrey.Flat(aimed) < OwnNumbers.UnderHerNeck * _size && MathF.Abs(HuntWay.Off(feet.Yaw, HuntWay.YawOf(aimed))) < OwnNumbers.NeckSide) side = 0;
        Views();
        feet.Burns = _charge.Aims || _looks.Aims || _looks.Shutting;
        if (!feet.Burns)
        {
            _course = null;
            return;
        }
        var turns = side == 0 ? (float?)null : feet.Yaw + side * OwnNumbers.AimStep;
        if (!feet.Walks)
        {
            (feet.Faces, _course) = (turns, null);
            return;
        }
        // Their look belongs to the fire now and not to her way, as in the air: she walks straight on, but for the keys to the side.
        turns ??= Math.Abs(_sight.Side) > 0.3 ? feet.Yaw + MathF.Atan2((float)_sight.Side, (float)_sight.Forward) * 180 / MathF.PI : null;
        _course = turns is null ? _course ?? feet.Yaw : null;
        (feet.Hurries, feet.Faces) = (false, turns ?? _course);
    }
    /// <summary>The way she walks while they aim; null: they don't, or she is turning.</summary>
    private float? _course;

    /// <summary>
    /// What she holds back can be lit, and once it burns it goes on to the last of her breath; but she begins with none that would be over at once. And none for somebody whose line has been silent for a while:
    /// the word that they have let go may never come.
    /// </summary>
    private bool HasFire => !_wind.Spent && !_reins.IsSilent && (_charge.Charges || _charge.Fires || _wind.Share >= OwnNumbers.FireNeeds);

    /// <summary>On her feet she can stand or turn with her head in a wall: then her fire comes out on this side of it.</summary>
    private Vector3 Before(Vector3 at, Quaternion attitude, Vector3 mouth)
    {
        var neck = at + Vector3.Transform((DragonMeasures.Joint - DragonNumbers.Turns) * _size, attitude);
        return ((IOwnFireWorld)this).Meets(neck, mouth).At is { } wall ? Vector3.Lerp(wall, neck, Math.Min(1, 0.3f / Math.Max(0.01f, (neck - wall).Length()))) : mouth;
    }

    /// <summary>Ground she stands on, or would come to a stand on: her fire burns there, but it doesn't take it from under her feet. Whatever is higher than one bite is no ground of hers.</summary>
    private bool IsUnderHer(Vector3 place)
    {
        if (_feet is not { } feet || place.Y - feet.Feet.Y > OwnNumbers.BlastBig) return false;
        var off = place - feet.Feet;
        var on = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(feet.Yaw));
        if (feet.IsWalking) off -= on * Math.Clamp(Vector3.Dot(off, on), 0, OwnNumbers.StopsWithin * _size);
        return DragonPrey.Flat(off) < OwnNumbers.KeepsRound * _size;
    }
    /// <summary>Degrees by which her head makes up for the bend she walks in.</summary>
    private double _bends;

    /// <summary>What stands where she has walked to: the look for a place to land goes only some way round that.</summary>
    private void LooksAbout(OwnFeet feet)
    {
        if (!ReferenceEquals(feet, _about.Of)) _about = (feet, feet.Feet, null, null);
        if (_about.Look is null && (_about.Until is not null || DragonPrey.Flat(feet.Feet - _about.From) >= OwnNumbers.WalksAbout * _size))
            (_about.From, _about.Look) = (feet.Feet, LooksRound(feet.Feet));
        if (_about.Look is { } look && look.Next() is { } all)
            (_solids, feet.Solids, _about.Look, _about.Until) = (all, all, null, null);
        else if (_about.Until is { } until && _clock >= until)
            _about.Until = null;
    }

    /// <summary>Standing without a landing search: obtain local solid objects on the spot before walking or climbing off.</summary>
    private void NeedSolids(OwnFeet feet) => _about = (feet, feet.Feet, null, _clock + OwnNumbers.KnowsWithin);

    private IHuntLook LooksRound(Vector3 at)
    {
        Vector3 round = new(OwnNumbers.WalksRoundabout, 40, OwnNumbers.WalksRoundabout);
        return ((IOwnLand)this).Around(at - round, at + round);
    }

    private bool WaitsForSolids => _about.Until is not null;
    private (OwnFeet? Of, Vector3 From, IHuntLook? Look, double? Until) _about;
    private double _noWay, _noWayAgain;

    /// <summary>One step of her head on its way to there.</summary>
    private double Heads(double seconds, double to)
    {
        // Something else had it since: the fire, or the turn she flew.
        if (_neck.At != _head) _neck.Is(_head);
        return DragonStep.Turned(_head = _neck.Step(seconds, to));
    }

    /// <summary>There is a way down beside her, and they are on it.</summary>
    private bool _leads;

    /// <summary>They climb down her side, and stand there. Where there is no way down they are off where they sit, at once.</summary>
    private void GetsOff()
    {
        _feet!.Lies = true;
        if (_leads && _in < ClimbsOffWay.ClipLasts) return;
        LetsGo();
        IsAlone(false);
    }

    private void LetsGo()
    {
        host.LetGo(_seat.Id);
        _left = (_seat.Id, _clock);
    }

    /// <summary>Nobody sits on her any more, or never came to, and she stays where she is.</summary>
    private void IsAlone(bool fails)
    {
        StopBlow();
        if (fails)
        {
            if (_asked && _seat.Status is RideStatus.Boarding or RideStatus.Active) LetsGo();
            host.Answer(Rider, StableReply.No("own-dragon/no-hold"));
        }
        host.Steers(_body, null);
        if (_given) host.Ended(Rider);
        (_given, _asked, _getsOff, _climbs, _alone, _pose) = (false, false, false, false, 0, null);
        Beside.Stays = false;
        StopBeside();
        if (_jet) host.Breathes(_body, null);
        _jet = false;
        _fire = null;
        _charge.Forgets();
        Go(OwnPhase.Waits);
    }

    /// <summary>Being let go ends their ride. Where it doesn't, for the game didn't move them, they are let go until Kiln says the seat has ended.</summary>
    private void IsOff(bool now = false)
    {
        if (_left is not { } seat) return;
        // A remount on the same dragon can get the very same seat back from Kiln: never end what carries them now.
        if (_asked && Carries && _seat.Id == seat.Seat)
        {
            _left = null;
            return;
        }
        var status = host.Inspect(seat.Seat).Status;
        if (status is RideStatus.Ended or RideStatus.Refused)
        {
            _left = null;
            return;
        }
        if (status is RideStatus.Boarding or RideStatus.Active && (now || _clock - seat.Since >= OffWithin))
        {
            host.LetGo(seat.Seat);
            _left = now ? null : (seat.Seat, _clock);
        }
    }

    // -------------------------------------------------------------------------------------------------- down with her rider, and up

    /// <summary>Metres of air under her feet, from the engine or, higher up, from the land itself; null: nobody can tell.</summary>
    private double? Under(in DragonBody body, Vector3 at)
    {
        if (_clock - _groundAt >= GroundEvery)
        {
            (_groundAt, _ground) = (_clock, ((IOwnLand)this).Ground(at));
            // Over a lake its surface is what she comes down to.
            var water = _ground is { } bed ? Math.Max(0, host.WaterOver(World(at with { Y = (float)bed }))) : 0;
            // And going down by herself she keeps out of Shroud that kills.
            _deep = _down is { Asked: true } && _ground is { } land ? Math.Max(water, DeadlyOver(at with { Y = (float)land })) : water;
            _level = water > 0 && _deep == water ? _ground + water : null;
        }
        // Lying on something that nobody can measure she is down, too.
        if ((body.OverGround ?? at.Y - Turns.Y - _ground) is { } over)
            // The lake lies as high as in the last look, though its bed has gone up or down under her since then.
            return Math.Max(0, _level is { } level ? Math.Min(over, at.Y - Turns.Y - level) : over - _deep);
        return _way!.OnGround ? 0 : null;
    }

    /// <summary>How high Shroud that kills lies over that ground; 0: there is none.</summary>
    private double DeadlyOver(Vector3 ground)
    {
        var over = 0f;
        foreach (var high in OwnNumbers.DeadlyOver)
        {
            if (((IOwnLand)this).Deadly(ground + Vector3.UnitY * high) != true) break;
            over = high;
        }
        return over;
    }

    /// <summary>Sneak: down to the ground, from wherever they are.</summary>
    private void WantsDown(in AirWish keys, double? over)
    {
        Gives(null);
        // Nobody holds the keys for standing still while they press this one: as good as standing is enough.
        _down = new(true, keys, over, _way!.Speed, _way.Speed < OwnNumbers.Stands);
    }

    /// <summary>They pressed something to fly on.</summary>
    private void FliesOn(string key)
    {
        Gives($"her rider flies on ({key})");
        _flownAt = _clock + OwnNumbers.FlownAgain;
    }

    /// <summary>Nothing comes of this landing any more, or it is over.</summary>
    /// <param name="why">For the log; null: nobody has to know.</param>
    private void Gives(string? why)
    {
        if (_down is { } down && why is not null) host.Say(down.Tells(why));
        // If this landing was refused or cancelled, a later one must leave them in the saddle.
        if (_down is { Asked: true }) _getsOff = false;
        (_down, _room, _ways, _flown) = (null, null, [], 0);
    }

    /// <summary>Without a key for it: they fly her down onto the ground, slowly enough, and there is a place.</summary>
    private void IsFlownDown(in AirWish keys, double passes, Vector3 at, double? over)
    {
        _noLanding = Flown(keys, over) ?? (_down is null && !_way!.OnGround && over > OwnNumbers.FlownThere && Follows(keys, at) ? "her rider follows the land down" : null);
        _flown = _noLanding is null ? Math.Min(_flown + passes, 2 * OwnNumbers.FlownFor) : _flown - passes * (_down is not null && Pushes(keys) ? 2 * OwnNumbers.FlownFor / OwnNumbers.FlownKeeps : 1);
        if (_down is null && _flown >= OwnNumbers.FlownFor) _down = new(false, keys, over, _way!.Speed, false);
        // A gust or a bump of the land is no change of mind.
        else if (_flown <= 0) Gives(_down is { Since: > 1 } ? $"given up, {_noLanding}" : null);
    }

    /// <summary>Forward is held, and she has the breath for it: they fly on, and no landing begins but by a look right at the ground. Out of breath it does nothing for her, and then she comes down as without it.</summary>
    private bool Drives(in AirWish keys) => keys.Forward > Reins.BackPull && !_wind.Spent;

    /// <summary>Her rider looks down to where they want to go.</summary>
    private bool Pushes(in AirWish keys) => OwnNumbers.Air.Asked(keys.Pitch) < -(Drives(keys) ? OwnNumbers.DrivenDown : OwnNumbers.FlownDown);

    /// <summary>
    /// The air she has to see to while they fly her low over the land with forward held: she doesn't scrape along it, and out of a look right at it she rounds out in the last moment, for a landing takes her longer to
    /// find than the way down. With a boost they see to it themselves, and in a dive.
    /// </summary>
    private double? Skims(in AirWish keys, double? high, in DragonBody body, Vector3 at)
    {
        if (high is not { } here || here >= OwnNumbers.SkimsBelow || !Drives(keys) || keys.Surges || OwnNumbers.Air.Asked(keys.Pitch) < -OwnNumbers.FlownSteep) return null;
        return OverGround(body, at, here);
    }

    /// <summary>The land falls away before her, and her rider looks down no steeper than that: they fly along it.</summary>
    private bool Follows(in AirWish keys, Vector3 at)
    {
        var ahead = (_ordered with { Y = 0 }) * OwnNumbers.FlownAlong;
        IOwnLand land = this;
        if (ahead.Length() < 5 || land.Ground(at) is not { } here || land.Ground(at + ahead + Vector3.UnitY * 10) is not { } there) return false;
        var falls = Math.Atan2(here - there, ahead.Length()) * 180 / Math.PI;
        return falls > 0 && OwnNumbers.Air.Asked(keys.Pitch) > -(Drives(keys) ? OwnNumbers.DrivenDown : OwnNumbers.FlownDown) - falls;
    }

    /// <summary>Why this is no landing; null: it is one.</summary>
    private string? Flown(in AirWish keys, double? over)
    {
        var way = _way!;
        // Out of speed at a mountain she strikes herself off (<see cref="OwnWay.Parts"/>): then that is what she does, and not a landing in turn with it.
        if (way.Parts) _flownAt = Math.Max(_flownAt, _clock + (Pushes(keys) ? OwnNumbers.FlownStruck : OwnNumbers.FlownAgain));
        if (_charge.Aims || _aiming!.On || _looks.Lights || _clock < _flownAt) return "her fire or her rider keeps her up";
        if (over is not { } high) return "the ground isn't known";
        if (keys.Surges || way.Speed > OwnNumbers.FlownFast) return "too fast";
        if (way.Path < -OwnNumbers.FlownSteep) return "too steep";
        if (keys.Beats || keys.Beating || way.Lift > 0.5 || Math.Abs(way.Rolls) > 0) return "a beat or a roll";
        var sinks = -_ordered.Y;
        // Along the ground already, or there in a moment. With forward held only when she is nearly there, reckoned for when it has lasted long enough to be a landing; however slowly she still sinks, for she rounds out by herself.
        if (!way.OnGround && high > OwnNumbers.FlownThere && (Drives(keys) ? high - Math.Max(0, sinks) * OwnNumbers.FlownFor > OwnNumbers.DrivenBelow
            : high > OwnNumbers.FlownBelow || sinks < 1 || high > sinks * OwnNumbers.FlownWithin)) return "not on her way to the ground";
        return Pushes(keys) || high < OwnNumbers.FlownLow && !Drives(keys) ? null : "her rider doesn't ask her down";
    }

    /// <summary>A step on her way to the ground, as long as she flies.</summary>
    private void LooksForRoom(double passes, Vector3 at, Quaternion attitude, double? over)
    {
        var down = _down!;
        var fastest = down.Asked ? OwnNumbers.NearFastest : (float)OwnNumbers.FlownFast;
        // Waiting to hear what stands about there counts too, or she would glide on for ever where that never comes.
        var low = over < OwnNumbers.LandsBelow && _way!.Speed <= fastest;
        if (_turnsOff) (_room, _ways, low) = (null, [], false);
        var looks = _room is not null || _ways.Count > 0 || low && Things.Knows;
        // With forward held she keeps herself off the ground: then as low as that is there.
        var there = _way!.OnGround || over < (_way.Skims is null ? OwnNumbers.FlownThere : OwnNumbers.SkimsThere);
        down.Passes(passes, looks || low && down.Since > OwnNumbers.KnowsWithin, there);
        // While none of those leads her there she looks on: she is somewhere else in every step.
        if (looks && (_ways.Count == 0 || _clock - _waysAt > OwnNumbers.LooksOnAfter))
        {
            _room ??= new OwnRoom(this, down.Places(at, _ordered, (float)_way!.Heading, (float)(over ?? 0), _size), _way.Stands, _size) { Ridden = true, Squeezes = down.Squeezes, TakesAny = down.TakesAny, More = OwnNumbers.RoomMore, Rough = down.Rough, FlownFrom = down.Asked || _way.Speed < OwnNumbers.Stands ? null : at };
            if (_room.Step() is { } found)
            {
                down.Saw(_room);
                if (found) (_ways, _solids, _boxes, _waysAt) = (_room.Ways, _room.Solids!, _room.Boxes, _clock);
                else if (_ways.Count == 0) down.Again();
                _room = null;
            }
        }
        // Her fire goes out first.
        if (_ways.Count > 0 && !_looks.Lights && !_aiming!.On)
        {
            OwnFeet feet = new(this, _ordered, attitude, _looks.Clip, _looks.At) { Solids = _solids, Boxes = _boxes, Carries = true, Size = _size, Squeezes = down.Squeezes };
            // With somebody on her back she is flown harder than she would by herself: they asked for this place, and it goes by.
            if (feet.TryLand(at, _ways, OwnNumbers.RiddenPulls + 3 * OwnNumbers.NearPullsMore * (float)Math.Min(down.Looked, OwnNumbers.WayLasts), (float)Math.Clamp((over ?? 12) / 2, 0.3, OwnNumbers.RiddenKeeps), fastest + 1))
            {
                host.Say(down.Tells($"she comes down at {World(feet.Place)}"));
                (_feet, _room, _ways, _flown, _pulls, _steers, _kills) = (feet, null, [], 0, 0, 0, 0);
                _wasIn = host.Deadly(World(at)) == true;
                Go(OwnPhase.Lands);
                return;
            }
            if (_clock - _waysAt > OwnNumbers.WayLasts)
            {
                _ways = [];
                down.Again();
            }
        }
        if (down.Deadly && (down.Asked || _clock - _saidNo >= OwnNumbers.SaysNoAgain))
        {
            _saidNo = _clock;
            // By herself she goes no farther down there. Flown there by hand she can only say it.
            if (down.Asked) Gives("none, the Shroud down there kills");
            host.Answer(Rider, StableReply.No("own-dragon/deadly-shroud"));
            return;
        }
        // Who flies her onto the ground and stays there wants to land, key or no key: they have to hear why she doesn't.
        if (down.Asked ? down.Looked <= OwnNumbers.LandsMost : !there || down.Looked <= OwnNumbers.FlownLooks || _clock - _saidNo < OwnNumbers.SaysNoAgain) return;
        _saidNo = _clock;
        Gives("no room");
        host.Answer(Rider, StableReply.No("own-dragon/cant-land"));
    }

    /// <summary>
    /// The way down asks again and again: whatever was known when the place was chosen, her rider isn't taken into Shroud that kills. At the place, where they are, and where they are going to be.
    /// </summary>
    private bool Kills(OwnFeet feet, Vector3 at)
    {
        if (_clock < _kills) return false;
        _kills = _clock + GroundEvery;
        IOwnLand land = this;
        if (land.Deadly(feet.Place) == true) return true;
        if (_wasIn) return false;
        var soon = at + _ordered * OwnNumbers.LooksOn;
        return land.Deadly(at) == true || land.Deadly(soon with { Y = Math.Max(soon.Y, feet.Place.Y) }) == true;
    }

    /// <summary>On her way to the place.</summary>
    private void ComesDown(double passes, Vector3 at)
    {
        var feet = _feet!;
        var keys = _reins.Read(host.Keys(Rider), passes, false, RollKey.None);
        // Whoever presses Sneak on the way down wants down. Where she has begun by herself it is a landing with Sneak from here on, and no look up ends it any more.
        if ((keys.Lands || _getsOff) && _down is { Asked: false }) _down = new(true, keys.Wish, Math.Max(0, at.Y - Turns.Y - feet.Place.Y), _way!.Speed, false);
        var key = _reins.IsLate ? null : _down?.TakesBack(keys.Wish);
        if (key is null && _down is { Asked: false })
        {
            _pulls = OwnDown.PullsOut(keys.Wish) ? _pulls + passes : 0;
            if (_pulls >= OwnNumbers.PullsFor) key = "a look up";
        }
        var kills = feet.Part is OwnPart.Nears or OwnPart.Sinks && Kills(feet, at);
        // Not there, then: she flies on with them until they let go, and looks again.
        _steers = _down is { Asked: true } && feet.Part == OwnPart.Nears && OwnDown.Steers(keys.Wish) ? _steers + passes : 0;
        if (keys.LetsGo) Ends(OwnEnd.LetGo);
        else if (feet.Part == OwnPart.Ground)
        {
            host.Say($"she stands at {World(feet.Feet)} with her rider, {_in:0.0} s after that");
            // They sit already: nothing of climbing on.
            (_down, _climb) = (null, default);
            Go(OwnPhase.Stands);
        }
        else if (kills && feet.BreaksOff())
        {
            host.Say("on the way down the Shroud turns out to kill there: on to another place");
            if (_down is { Asked: true })
            {
                _down.Spoils(feet.Place);
                _goesOn = true;
            }
            else
            {
                (_saidNo, _flownAt) = (_clock, _clock + OwnNumbers.FlownAgain);
                host.Answer(Rider, StableReply.No("own-dragon/deadly-shroud"));
            }
        }
        else if (key is not null && feet.BreaksOff())
        {
            host.Say($"on the way down her rider flies on ({key})");
            _flownAt = _clock + OwnNumbers.FlownAgain;
        }
        else if (_steers >= OwnNumbers.PullsFor && feet.BreaksOff())
        {
            host.Say("on the way down her rider steers her to another place");
            _down!.GoesOn();
            _goesOn = true;
        }
    }

    /// <summary>What they read about it.</summary>
    private OwnLanding Hints(double? over)
    {
        if (Phase == OwnPhase.Lands) return _feet is { Part: OwnPart.Nears or OwnPart.Sinks } ? OwnLanding.Lands : OwnLanding.None;
        if (Phase != OwnPhase.Flies) return OwnLanding.None;
        if (_diveWarn is not null) return OwnLanding.Dives;
        if (_down is { Asked: true }) return OwnLanding.Lands;
        // They see it from the first moment on: whoever doesn't know that she lands flies on.
        if (_down is not null) return OwnLanding.Looks;
        // Once it is there it stays a little longer: over hills it would come and go.
        return over < OwnNumbers.HintBelow * (_hint == OwnLanding.Can ? 1.4 : 1) && !_aiming!.On && !_charge.Aims ? OwnLanding.Can : OwnLanding.None;
    }

    /// <summary>One step without her rider's keys for the air.</summary>
    private void ByHerself(double passes, double seconds, Vector3 at, in DragonBody body)
    {
        _tickedAt = _clock - passes;
        if (_feet!.Part is OwnPart.Ground or OwnPart.Crouches) LooksAbout(_feet);
        switch (Phase)
        {
            case OwnPhase.Arrives: Arrives(at); break;
            case OwnPhase.Waits: Waits(passes); break;
            case OwnPhase.Climbs:
                _feet!.Lies = _climb.Sits > 0;
                Boards();
                break;
            case OwnPhase.Stands: Obeys(passes); break;
            case OwnPhase.GetsOff: GetsOff(); break;
            case OwnPhase.Lands: ComesDown(passes, at); break;
        }
        var feet = _feet!;
        Fires(passes, seconds, feet);
        AsksOnGround(feet);
        if (Phase == OwnPhase.Goes)
        {
            feet.Lies = feet.Walks = false;
            feet.Faces = null;
            feet.TakeOff();
            feet.BreaksOff();
        }
        var was = feet.Part;
        var order = feet.Step((float)seconds, at, body.OverGround, (float)passes);
        (_ordered, _attitude) = (order.Velocity, order.Attitude);
        host.Fly(_body, order);
        StepBlows(passes, feet.Feet, feet.Yaw);
        var alone = Phase == OwnPhase.Waits;
        var held = alone ? (Beside.BreathHolds ? (double?)Beside.BreathHeld : null) : (_charge.Charges ? (double?)_charge.Held : null);
        var fires = alone ? Beside.BreathBurns : _charge.Fires;
        var shown = _looks.OnFeet(feet.IsStriking ? passes : seconds, feet.Clip, feet.Began, held, fires);
        var wasLowDrinking = _lowDrink.IsActive;
        var (wantsDrink, drinkYaw) = Phase == OwnPhase.Waits && CanRestAtHome ? host.LowDrinkOf(_body) : default;
        var alignedToWater = drinkYaw is not { } wy || MathF.Abs(HuntWay.Off(feet.Yaw, (float)wy)) <= OwnNumbers.StepsFrom;
        var canDriveLowDrink = Phase == OwnPhase.Waits && CanRestAtHome && feet.Part == OwnPart.Ground && feet.IsStanding && !feet.Lies && !feet.IsWalking && !feet.IsStriking && !_looks.Aims;
        var (lowClipName, lowBegan) = _lowDrink.Step(passes, canDriveLowDrink, wantsDrink, alignedToWater, drinkYaw, HomeClipsWired);
        if (lowClipName is not null)
        {
            var lowClip = DragonHome.ResolveClip(lowClipName, HomePosture.Drinking, HomeClipsWired);
            shown = (lowClip, lowBegan && lowClip.Name == lowClipName);
        }
        else if (wasLowDrinking)
        {
            shown = (shown.Clip, true);
        }
        Gathers(alone ? Beside.BreathHeld : null);
        // When her fire is out, what she has lit burns on.
        if (alone) BurnsBeside(seconds, at, order.Attitude);
        else Burns(seconds, at, order.Attitude, _sight);
        var rules = host.Rules;
        _wind.Fly(seconds, _looks.Burns ? new AirEffort(seconds * rules.GallopSeconds / OwnNumbers.FireLasts, 0, false) : new AirEffort(0, seconds, false), Breathing(rules), _way!.Toll.Back);
        if (feet.Pushes) host.Sounds(_body, DragonKinds.Beat);
        if (Phase is OwnPhase.Lands or OwnPhase.Stands)
        {
            _feel.Grounds(seconds, new(OwnAirClips.Of(shown.Clip.Name), feet.At, order.Velocity.Length(), order.Pitch, order.Bank, 1), feet.Began, feet.Part == OwnPart.Rises && was != OwnPart.Rises,
                feet.Part == OwnPart.Lands && feet.At >= OwnGround.Touches(feet.Clip) && feet.At - seconds < OwnGround.Touches(feet.Clip));
            Feels();
        }
        var stands = feet.Part is OwnPart.Ground or OwnPart.Crouches;
        _bends = !_looks.Aims ? 0 : Handling.Toward(_bends, OwnClipSet.Walks(_looks.Clip) ? OwnHead.Turned(feet.Turn) : 0, OwnNumbers.AimBends * seconds);
        (double Head, double Climb)? points = _looks.Aims ? OwnHead.Numbers(_poses.Side, _poses.Height, _bends) : null;
        var (turn, climb) = _looks.OnFeet(seconds, stands ? feet.Turn : Math.Clamp(order.Bank / DragonClips.FullTurn, -1, 1), stands ? 0 : Math.Clamp(order.Pitch / DragonClips.FullClimb, -1, 1), points?.Climb);
        // While she burns her head is where the fire goes. Otherwise it goes along with their look, and from there the next fire begins.
        if (points is { } to) _head = to.Head;
        var heads = points is null ? Heads(seconds, Phase == OwnPhase.Stands && stands && !feet.Lies && !feet.IsStriking ? _sees : 0) : DragonStep.Turned(_head);
        // And from as high as it is by now: it may still be on its way back from the last one.
        if (points is null) _poses = (OwnHead.SideMost * _head, OwnHead.HeightOf(climb));
        host.Show(_body, new(order, shown.Clip, shown.Began, turn, climb, 0, [], []) { Jerks = heads });
        if (feet.Part == OwnPart.Up) IsUp(feet, order);
        else if (Phase is OwnPhase.Lands or OwnPhase.Stands or OwnPhase.GetsOff || Phase == OwnPhase.Climbs && _asked)
        {
            _sits.Forget();
            Sits((Phase == OwnPhase.GetsOff ? RidePose.GetsOff
                // She gets up before the clip of their climb is over. What comes after it is said by then: it begins as that ends, with nothing in between.
                : OwnGround.GetsUp(feet.Clip) && (_in < _climb.Ends || _pose is { Pose: RidePose.GetsUp }) ? RidePose.GetsUp
                : Phase == OwnPhase.Climbs && _climb.Ends > 0 || Phase == OwnPhase.Stands && _in < _climb.Ends ? RidePose.ClimbsOn
                : feet.Seats, false));
        }
        _hint = Hints(null);
        Tell();
    }

    /// <summary>She is in the air again, and nothing leads her down or up any more.</summary>
    private void IsUp(OwnFeet feet, in DragonOrder order)
    {
        _looks.GoesOn(feet.Clip, feet.At);
        _lean.From(Math.Clamp(order.Bank / DragonClips.FullTurn, -1, 1), _head);
        // Fire lit in this very moment goes out from where her head is now, and not from where it was before she went down.
        _poses = (OwnHead.SideMost * _head, OwnHead.Rests);
        (_nearer, _last) = (false, null);
        if (!_goesOn) (_down, _getsOff, _flownAt) = (null, false, Math.Max(_flownAt, _clock + OwnNumbers.FlownAgain));
        _goesOn = false;
        _about = default;
        if (Phase is OwnPhase.Arrives or OwnPhase.Waits)
        {
            Circles(order.Attitude);
            return;
        }
        _way = new OwnWay(order.Velocity, order.Attitude, clips, order.Bank);
        _feet = null;
        if (Phase == OwnPhase.Goes) _in = 0;
        else Go(OwnPhase.Flies);
    }

    // --------------------------------------------------------------------------------------------------------------- the land

    double? IOwnLand.Ground(Vector3 place) => ((IOwnFireWorld)this).Ground(place);
    bool? IOwnLand.Clear(Vector3 from, Vector3 to) => host.Clear(World(from), World(to));
    bool IOwnLand.Wet(Vector3 ground) => host.Wet(World(ground));
    bool? IOwnLand.Deadly(Vector3 ground) => host.Deadly(World(ground));
    IHuntLook IOwnLand.Around(Vector3 min, Vector3 max) => Things.Around(min, max, Off);
    private OwnThings Things => _things ??= new((min, max) => host.Around(World(min), World(max)));
    Vector3 IOwnLand.Off(WorldPosition at) => Off(at);
}
