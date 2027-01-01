// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Where a rider is between the ground and the ground.</summary>
internal enum RidePhase
{
    /// <summary>On the way to the stirrup and up. The horse stands.</summary>
    Climbing,
    Seated,
    /// <summary>The rider wants to get off, and the horse still has to stop.</summary>
    Stopping,
    /// <summary>Out of the saddle and down. The horse stands.</summary>
    Leaving,
}

/// <summary>One player on one horse, from the first step to the stirrup to both feet on the ground. Without a <paramref name="climb"/> the
/// rider sits at once, and gets off where they sit.</summary>
internal sealed partial class Ride(ISaddleHost host, HorseBody horse, CharacterKey character, RideSnapshot start, IPlaceWay? climb, Func<bool> isCurrent,
    Logger log)
{
    /// <summary>"Back" on the stick or key, further than this.</summary>
    private const float BackHeld = -0.4f;
    /// <summary>Metres per second: slower than this the horse stands.</summary>
    internal const double Stands = 0.35;
    /// <summary>Steps in which the world may be asked what stands beside a horse that stands. A place it says nothing of by then is free.</summary>
    internal const int LongestLook = 12;
    /// <summary>Steps without an answer after which a rider counts as one that can't be moved.</summary>
    internal const int StuckAfter = 40;
    /// <summary>Seconds between two looks at how deep the water is.</summary>
    internal const double SoundsEvery = 0.1;
    /// <summary>Seconds the last depth counts when the world doesn't say it any more. Then it is dry.</summary>
    internal const double RemembersFor = 1;
    /// <summary>Seconds a rider who stands on the ground goes on asking the seat to let go.</summary>
    internal const double AsksFor = 1;

    private readonly GaitMeter _gait = new(horse.Mount.Gaits);
    private readonly JumpWatch _jump = new();
    private readonly HorseNumbers _gifts = HorseNumbers.Of(horse.Gifts, horse.Mount);
    private readonly Handling _handling = new(horse.Mount.Reins, horse.Numbers, horse.Mount.Hills);
    private readonly Func<WorldPosition, double, GroundHeightReading?> _groundUnder = host.GroundUnder;
    private readonly GroundSense _ground = new();
    private readonly PathAssist _pathAssist = new();
    private GroundReading _terrain;
    private readonly HorseLegs _legs = new(horse.Mount);
    private readonly Leaping? _leaping = horse.Mount.Leaps is { } leaps ? new(leaps, horse.Numbers.Jump) : null;
    private IPlayerInputReader? _input;
    private readonly OneButton _button = new();
    private IGaitDriverHandle? _driver;
    private IDisposable? _dodgeHold;
    private HorseBlows? _blows;
    /// <summary>The mount key its rider pressed since the last step, and the one of this step; 0 for none.</summary>
    private int _key, _asked;
    /// <summary>The one they hold down, 0 for none, and for how long that is still true.</summary>
    private int _holds;
    private double _holdsFor;
    private Covering? _cover;
    private ulong _activeStep, _lastCrouch, _lastJump;
    private string? _driverWhy;
    private HorseGait _shown;
    private double _time, _placeTime, _asking, _leansLike;
    private IPlaceWay? _way = climb;
    private AttachmentOffset _place = climb?.At(0) ?? horse.Mount.Times.SeatOn(horse.IsBare ? 1 : 0);
    /// <summary>How much of the way from the place in a saddle down to that on the bare back they are (<see cref="MountTimes.SeatOn"/>).</summary>
    private double _low = climb is null && horse.IsBare ? 1 : 0;
    private int _steps, _stuck;
    private Flight? _flight;
    private double _turnShown;
    private double _depth, _soundsIn, _unsaid;
    private bool _swims, _strides;
    /// <summary>How deep it lies in tar, for one that swims there; and what keeps the tar's own effects off its rider (off itself: <see cref="TarHome"/>).</summary>
    private readonly TarDepth? _tar = horse.Mount.Reins.Swimmer?.Tar is { } bath ? new(bath, horse.Mount.Reins.FloatsFrom) : null;
    private IDisposable? _clean;
    /// <summary>Seconds since it floated last.</summary>
    private double _ashore;
    /// <summary>For one that goes under (<see cref="Swimmer.Dive"/>).</summary>
    private Dives? _dive;
    /// <summary>For one that lies level in the water (<see cref="Swimmer.Steady"/>): how much of that it has taken up, 0 to 1.</summary>
    private double _level;
    private bool _inStirrup, _feetDown, _downAfter, _noMore, _taken, _steers, _halts, _toJump, _shows;

    /// <summary>The seat's own name for it. <see cref="Snapshot"/> loses it when Kiln doesn't know the ride any more.</summary>
    internal RideSessionId Id { get; } = start.Id;
    internal HorseBody Horse { get; } = horse;
    internal CharacterKey Character { get; } = character;
    internal EntityId Rider { get; } = start.Rider;
    internal Func<bool> IsCurrent { get; } = isCurrent;
    internal RideSnapshot Snapshot { get; set; } = start;
    internal ISaddleView? View { get; private set; }
    internal bool Begun { get; private set; }
    internal bool Fallen { get; set; }
    /// <summary>The horse's breath; null for one that never tires.</summary>
    internal HorseWind? Wind { get; init; }
    /// <summary>The waits of its key moves, which outlive the ride.</summary>
    internal MoveWaits? Waits { get; init; }
    /// <summary>What tar does to it; null for one that swims there.</summary>
    internal TarPull? Pull { get; init; }
    /// <summary>There is no ground beside it to get off on, or no time: whoever ends the ride leaves its rider where they are.</summary>
    internal bool InPlace => Up || Thrown || Pull is { Deep: true };
    /// <summary>A blow has thrown its rider out of the saddle (<see cref="SaddleCoordinator.ThrowsOff"/>).</summary>
    internal bool Thrown { get; set; }
    /// <summary>Whoever still sits there after that (another mod can refuse it) has taken the blow in the saddle, and stays in it.</summary>
    internal double ThrownTill { get; set; }
    /// <summary>What its moves leave on enemies.</summary>
    internal Ails? Ails { get; init; }
    /// <summary>Somebody else ends this ride, and its rider is told this once the seat lets go.</summary>
    internal StableReply? EndsFor { get; set; }
    internal RidePhase Phase { get; private set; } = climb is null ? RidePhase.Seated : RidePhase.Climbing;
    /// <summary>The rider has sat in the saddle: <see cref="HorseEvents.Mounted"/> was raised.</summary>
    internal bool Sat { get; private set; }
    /// <summary>The climb didn't work: once this ride is over the player gets straight into the saddle.</summary>
    internal bool OnceMore { get; private set; }
    /// <summary>In the air on a flight.</summary>
    internal bool Up => Crawls || _flight is { Up: true } || _dive is { Under: true };
    internal Flight? Flight => _flight;
    internal HeatStore? Heat => Horse.Heat;
    partial void WarmUp(SaddleTick tick, PlayerInputSample sample, EntityTransform body);
    partial void AskStrike(SaddleTick tick, PlayerInputSample sample, EntityTransform body);
    partial void EndHeat();
    /// <summary>One that leaps is in the air, or on its way there: its rider stays on until it is down.</summary>
    internal bool MidLeap => _leaping is { } leaping && (leaping.Leaps || _jump.Airborne);
    internal HorseMoment Moment => new(Horse.Horse, host.PlayerOf(Horse.Owner), Rider);

    internal void Begin(SaddleTick tick, bool cameraBlocked)
    {
        Begun = true;
        _activeStep = tick.Step;
        _input = host.CaptureInput(Rider);
        if (_input?.Read() is { Status: PlayerInputStatus.Fresh } first) _lastCrouch = _lastJump = first.SampleStep;
        _driver = host.StartGaits(Snapshot, Horse.Creature);
        _dodgeHold = host.HoldDodge(Rider);
        if (Horse.Mount.Reins.Swimmer?.Tar is { } bath) _clean = host.KeepsTarOff(Rider, bath, TarDepth.Spares);
        _blows = new HorseBlows(host.Blows, Horse.Mount, Moment, log, Horse.Numbers.Strength, Waits, Ails);
        if (Horse.Mount.KeyMoves.Any(move => move.Held is not null)) _cover = new Covering(move => Waits is null || Waits.Left(move) <= 0, move => Waits?.Starts(move));
        if (Liveries.Flies(Horse.Livery) && host.Air is { } air) _flight = new Flight(air, host, Horse, Wind);
        if (Horse.Mount.Reins.Swimmer is { Dive: { } dive } home && host.Depths is { } depths)
            _dive = new Dives(depths, host, Horse.Horse, new Diving(dive, home, Horse.Mount.Reins.SwimPush, Horse.Mount.Reins.Brakes, Horse.Numbers.Speed), dive.Clip,
                Horse.Mount.Reins.FloatsFrom, Horse.Mount.Reins.Strokes);
        var up = climb as ClimbWay;
        View = host.CreateView(Snapshot, Horse.Mount, up?.Clip, climb?.Seconds ?? 0, cameraBlocked, Horse.IsBare);
        if (climb is null)
        {
            Sits();
            return;
        }
        host.ShowWay(Snapshot, climb);
        HorseEvents.RaiseClimbing(Moment, up?.Side ?? Sides.Of(climb.At(0).Position), up?.StirrupAt ?? climb.Seconds, log);
    }

    private void Sits()
    {
        var first = !Sat;
        (Phase, _way, Sat) = (RidePhase.Seated, null, true);
        View?.Move(null);
        if (first) HorseEvents.RaiseMounted(Moment, log);
        // Somebody who got off and on again is told what still waits.
        if (first && Heat is not null) TellHeatWaits();
        if (first && Waits is { } waits)
            foreach (var move in Horse.Mount.KeyMoves)
                if (waits.Left(move) is > 0 and var left) host.TellWait(Rider, move.Slot, left);
    }

    /// <summary>The rider pressed one of the mount keys: it counts in the next step, or not at all.</summary>
    internal void WantsMove(int slot) => _key = slot;

    /// <summary>The rider holds one of them down, or let it go (0).</summary>
    internal void HoldsMove(int slot) => (_holds, _holdsFor) = (slot, MountHoldWord.Lasts);

    /// <summary>It lies low: from farther than so many metres nobody notices the two; null: it doesn't.</summary>
    internal double? LiesLow => _cover?.Hides;
    /// <summary>It is behind its claws or in its shell.</summary>
    internal bool Guards => _cover is { Guards: true };

    /// <summary>The share of a blow by this enemy that gets through to the two.</summary>
    internal double Lets(EntityId attacker)
    {
        if (_cover is not { Covers: true } cover || host.TransformOf(Horse.Horse) is not { } body || host.TransformOf(attacker)?.Position is not { } from) return 1;
        var aside = Math.IEEERemainder(Math.Atan2(from.X - body.Position.X, from.Z - body.Position.Z) * 180 / Math.PI - body.YawDegrees, 360);
        var share = cover.Lets(aside, out var costs);
        if (costs > 0) Wind?.Spend(costs, WindRules.Of(host.Rules, Horse.Numbers));
        return share;
    }

    /// <summary>The rider wants to get off: by the crouch key or by command.</summary>
    internal void WantsDown()
    {
        if (_flight?.OffPerch() != true) _downAfter = true;
    }

    /// <summary>One step of the ride. True when it should end now.</summary>
    internal bool Tick(SaddleTick tick, bool cameraBlocked)
    {
        (_asked, _key) = (_key, 0);
        if ((_holdsFor -= tick.DeltaSeconds) <= 0) _holds = 0;
        var sample = _button.Of(_input?.Read() ?? default);
        // Up in the air the same key lands (AirReins). On a wall it climbs down first (Descends).
        if (SaddlePolicy.PressedCrouch(tick.Step, _activeStep, ref _lastCrouch, sample) && (!Up || Crawls) && !GoesUnder()) _downAfter = true;
        if (_dive?.Tapped(sample, tick.DeltaSeconds) == true) _downAfter = true;
        if (_noMore || EndsFor is not null)
        {
            if (Phase != RidePhase.Seated) host.HoldStill(Horse.Horse);
            return Asks(tick);
        }
        _time += tick.DeltaSeconds;
        var over = Phase switch
        {
            RidePhase.Climbing => Climbs(),
            RidePhase.Leaving => GetsDown(),
            RidePhase.Stopping => Stops(),
            // Nor off its back on the way down from a wall.
            _ => _downAfter && (Up ? LandsFirst() : !MidLeap && !FromWall && StartsDown()),
        };
        if (over) return Asks(tick);
        Carries(tick, sample, cameraBlocked);
        return _flight is ({ LetsGo: true, Up: true } or { OffOnShelf: true }) && Asks(tick);
    }

    /// <summary>Crouch afloat on one that goes under: held it dives, and only a tap gets off (<see cref="Dives.Tapped"/>).</summary>
    private bool GoesUnder()
    {
        if (_dive is not { } dive || !_swims || _tar is { Bathes: true } || Phase != RidePhase.Seated) return false;
        dive.Crouched();
        return true;
    }

    /// <summary>
    /// Somebody else ends it in the air: true while the body still has to stand up for it (<see cref="Flight.Rights"/>). From then on the ride asks for its end by
    /// itself, whoever wanted it: most of them ask only once.
    /// </summary>
    internal bool Rights()
    {
        if (_flight is not { } flight || !flight.Rights(Snapshot)) return false;
        return _noMore = true;
    }

    internal bool StandsUp => _flight is { StandsUp: true };

    /// <summary>Under water as its ride ends: it stops flying there, and the game's swimming lifts it.</summary>
    internal void LetsUp() => _dive?.LetsUp(Snapshot);

    /// <summary>Told to get off up in the air: it comes down, and then they get off as always.</summary>
    private bool LandsFirst()
    {
        if (Crawls) return false; // Descends sees _downAfter and brings it down first.
        if (_dive is { Under: true }) _dive.ComesUp();
        else if (!_flight!.Land(Snapshot)) _downAfter = false;
        return false;
    }

    /// <summary>Ends the ride, and goes on asking for it: while a move of the rider is on its way the seat doesn't let go.</summary>
    private bool Asks(SaddleTick tick)
    {
        _cover?.Drop();
        _noMore = true;
        _asking += tick.DeltaSeconds;
        return true;
    }

    /// <summary>The seat didn't let go. True when the rider should be told so: not yet while it only takes a step or two.</summary>
    internal bool Refused()
    {
        if ((host.CanMoveRiders || StandsUp) && _asking < AsksFor) return false;
        _flight?.FliesOn();
        (_noMore, _downAfter, _asking, OnceMore) = (false, false, 0, false);
        if (Phase is RidePhase.Climbing or RidePhase.Leaving) Hurry();
        else Phase = RidePhase.Seated;
        return true;
    }

    // ------------------------------------------------------------------------------------------------------- up and down

    private bool Climbs()
    {
        var held = host.HoldStill(Horse.Horse);
        if (_way is ClimbWay way)
        {
            for (; _steps < way.Walk.Steps.Length && _time >= way.Walk.Steps[_steps]; _steps++) HorseEvents.RaiseStepped(Moment, log);
            if (!_inStirrup && _time >= way.StirrupAt)
            {
                _inStirrup = true;
                HorseEvents.RaiseInStirrup(Moment, way.Side, log);
            }
            // Still on their own feet: they stay there.
            if (_downAfter && _time < way.Walk.Seconds) return true;
            // Nothing holds the horse here, and its rider is off already.
            if (!held && _gait.Speed > Stands * 2) Hurry();
        }
        // A long step can outlast the whole climb while the first move is still on its way.
        var sent = _placeTime >= _way!.Seconds;
        if (!Moves(out var there))
        {
            // Not for somebody who wants to get off.
            OnceMore = !_downAfter;
            return true;
        }
        if (_time >= _way.Seconds && (there || sent && _stuck == 0 && _time >= _way.Seconds + 0.5)) Sits();
        return false;
    }

    private void Hurry()
    {
        (Phase, _way, _time, _placeTime, _stuck) = (RidePhase.Climbing, new HurryWay(Horse.Mount, _place), 0, 0, 0);
        _low = 0;
        View?.Move(null);
        host.ShowWay(Snapshot, _way);
    }

    /// <summary>One step along the way. False when this rider can't be moved.</summary>
    private bool Moves(out bool there)
    {
        var time = _way is HurryWay ? _time : CatchUp();
        var to = _way!.At(time);
        var answer = host.MoveRider(Snapshot, to);
        there = answer == MoveAnswer.There && time >= _time;
        if (answer is MoveAnswer.There or MoveAnswer.Sent) (_place, _placeTime, _stuck) = (to, time, 0);
        else if (answer == MoveAnswer.Never || ++_stuck > StuckAfter) return false;
        return true;
    }

    /// <summary>After a server step that took too long the rider isn't thrown to where they should be by now: they get there over the next
    /// few moves. The further behind, the longer those may be.</summary>
    private double CatchUp()
    {
        var most = MountTimes.LongestMove * (1 + 20 * Math.Max(0, _time - _placeTime - 0.051));
        var time = _time;
        while (time - _placeTime > 0.02 && Vector3.Distance(_way!.At(time).Position, _place.Position) > most) time -= 0.003;
        return time;
    }

    private bool StartsDown()
    {
        if (!host.CanMoveRiders || InPlace) return true;
        (Phase, _time) = (RidePhase.Stopping, 0);
        LookAnew();
        return Stops();
    }

    /// <summary>What stands in the ways down, as far as the world has told, and the steps it was asked in.</summary>
    private readonly Dictionary<string, Probe> _stands = [];
    private int _looks;

    private void LookAnew()
    {
        _stands.Clear();
        _looks = 0;
    }

    /// <summary>A horse that goes stops first. True: there is no way down beside it, or it doesn't stop.</summary>
    private bool Stops()
    {
        var late = _time >= MountTimes.LongestStop && !MidLeap;
        // As if the reins were pulled. A horse that can't be steered like that is held.
        _halts = _jump.Airborne || _gait.Speed > Stands;
        if (!_halts || !_steers) host.HoldStill(Horse.Horse);
        if (_halts)
        {
            LookAnew();
            return late;
        }
        if (host.TransformOf(Horse.Horse) is not { } body) return true;
        var room = SaddleRoom.Down(host, Horse.Mount, Horse.Horse, Rider, body, _stands, late || ++_looks > LongestLook, out var way, sits: _low > 0 ? Horse.Mount.Times.SeatOn(_low).Position : default);
        if (way is null)
        {
            if (room == Probe.Later && !late) return false;
            log.Info($"War Horse {Horse.Horse}: no way down beside it after {_looks} looks ({room}): its rider is off where they sit.");
            return true;
        }
        (Phase, _way, _time, _placeTime, _feetDown) = (RidePhase.Leaving, way, 0, 0, false);
        host.ShowWay(Snapshot, way);
        View?.Move(way.Clip);
        View?.GiveCameraBack();
        HorseEvents.RaiseLeavingSeat(Moment, way.Side, log);
        return false;
    }

    private bool GetsDown()
    {
        host.HoldStill(Horse.Horse);
        if (!_feetDown && _way is IWayDown down && _time >= down.FeetDownAt)
        {
            _feetDown = true;
            HorseEvents.RaiseFeetDown(Moment, log);
        }
        return !Moves(out var there) || _time >= _way!.Seconds && (there || _time >= _way.Seconds + 0.3);
    }

    // --------------------------------------------------------------------------------------------------------- the ride

    private void Carries(SaddleTick tick, PlayerInputSample sample, bool cameraBlocked)
    {
        // Needs and server settings change during a ride. Keep its momentum and moves, only refresh the factors.
        if (Horse.Care is { } read)
        {
            var care = read();
            var own = _handling.Own = _gifts.WithCare(care, Horse.Mount.Flies);
            if (_leaping is not null) _leaping.JumpFactor = own.Jump;
            if (_dive is not null) _dive.Diving.SpeedFactor = own.Speed;
            if (_blows is not null) _blows.Strength = own.Strength;
            _flight?.Wings.Refresh(own);
        }
        var gait = _shown;
        RideMotion? ground = null;
        var crawls = false;
        if (Phase == RidePhase.Seated && (Horse.Mount.Clings is not null || Heat is not null || Horse.Mount.Strikes is not null) && host.TransformOf(Horse.Horse) is { } here)
        {
            if (Horse.Mount.Clings is not null && CrawlsOn(tick, sample, here, out var goes, out var motion)) (crawls, gait, ground) = (true, goes, motion);
            if (Heat is not null) WarmUp(tick, sample, here);
            if (Horse.Mount.Strikes is not null) AskStrike(tick, sample, here);
        }
        if (crawls) _dive?.Diving.Breathe(tick.DeltaSeconds);
        else if (_dive is { Busy: true } && host.TransformOf(Horse.Horse) is { } deep && Dives(tick, sample, deep)) gait = HorseGait.Swimming;
        else if (host.TransformOf(Horse.Horse) is { } body && Up) gait = Flies(tick, sample, body);
        else if (host.TransformOf(Horse.Horse) is { } stands)
        {
            body = stands;
            var seen = _gait.Observe(body.Position, tick.Step, tick.DeltaSeconds, body.YawDegrees);
            Sounds(body.Position, tick.DeltaSeconds);
            _terrain = SenseGround(body, sample, tick.DeltaSeconds);
            var crestGrace = !_swims && _terrain.CrestGrace && _handling.Pace >= Horse.Mount.Reins.LeapFrom;
            var air = _jump.Observe(body.Position.Y, tick.DeltaSeconds, _toJump, host.InAir(Horse.Horse), crestGrace);
            air = _pathAssist.Observe(air, body.Position.Y, tick.DeltaSeconds);
            // Water caught it: that is a splash (HorseSplash) and no landing.
            if (_swims) (air, _toJump) = (JumpWatch.Moment.None, false);
            if (air == JumpWatch.Moment.TookOff) HorseEvents.RaiseJumped(Moment, log);
            if (air == JumpWatch.Moment.Landed) HorseEvents.RaiseLanded(Moment, log);
            if (Phase == RidePhase.Seated) Strikes(tick, sample, body, _gait.Speed ?? 0, _swims || Pull is { Sticks: true } ? HorseGait.Swimming : _jump.Airborne ? HorseGait.Airborne : _shown);
            if (TakesOff(tick, ref sample, body)) gait = Flies(tick, sample, body);
            else
            {
                Steers(tick, sample, body, air == JumpWatch.Moment.TookOff);
                gait = _flight is { RunsOut: > 0 } ? RunsOut(tick) : Shows(tick, seen, air, out ground);
                if (_prints is not null) GroundPrints(tick.DeltaSeconds, body, ground);
            }
        }
        TellsCharge();
        if (gait != _shown)
        {
            HorseEvents.RaiseGaitChanged(Moment, _shown, gait, log);
            _shown = gait;
        }
        if (_dive is { Under: false } && !crawls) _dive.Diving.Breathe(tick.DeltaSeconds);
        // What the animal does with them under it costs them none of their own breath.
        if (_blows is { Dunks: true }) host.Depths?.Breathe(Rider);
        // On one that lies level in the water the rider sits as on one that stands, unless it strikes.
        var still = _swims && Horse.Mount.Reins.Swimmer is { Steady: true } && _blows is not { Striking: true };
        View?.Through(_blows is { Striking: true } strikes ? Horse.Mount.Rider.Through(strikes.Shows) : _dive is { Under: true } ? Horse.Mount.Rider.Through(Horse.Mount.Reins.Swimmer?.Dive?.Clip ?? 0)
            : !_shows ? null : CrawlSeat is { } clung ? Horse.Mount.Rider.Through(clung) : (_leaping is { Pushes: true } ? null : Horse.Mount.Rider.Through(_ownState)) ?? Horse.Mount.Rider.Through(_legs.Crossing ? _legs.State : HorseClips.IdOf(_legs.Shows)));
        if (Phase == RidePhase.Seated) LooksAhead(tick.DeltaSeconds);
        View?.Unsaddled(Horse.IsBare);
        View?.Beats(_shows && _ownState == 0 ? _legs.Beat : Beat.None);
        View?.Tick(tick, still ? HorseGait.Standing : gait, still ? RiderAct.None : Act(), cameraBlocked, ground);
        NoteDriver(tick);
    }

    /// <summary>One step of its blows and of the moves its rider has keys for.</summary>
    private void Strikes(SaddleTick tick, in PlayerInputSample sample, EntityTransform body, double speed, HorseGait gait)
    {
        var began = _blows?.Tick(new RideStep(tick.DeltaSeconds, body.Position, body.YawDegrees, speed, gait,
            _cover is not { Shuts: true } && host.DodgeHeld(Rider), (sample.Fields & PlayerInputFields.Move) != 0 && sample.Move.Y < BackHeld, _leaping is { Leaps: true } || _cover is { Shuts: true } ? 0 : _asked, Breath,
            (sample.Fields & PlayerInputFields.Move) != 0 && sample.Move.LengthSquared() > 0.02f));
        if (began is null) return;
        Spends(began);
        host.TellWait(Rider, began.Slot, began.Blow.Cooldown);
    }

    /// <summary>Its great leap came down: the move that comes with it, on whoever is there.</summary>
    private void Pounces(EntityTransform body, double fallen)
    {
        if (Horse.Mount.LeapMove is not { } move || _blows is null) return;
        // It stands as it comes down: how fast it came says nothing about whether it can.
        if (_blows.Pounces(new RideStep(0, body.Position, body.YawDegrees, 0, HorseGait.Standing, false, false, Breath: Breath), move, fallen)) Spends(move);
    }

    private void Spends(KeyMove move)
    {
        if (move.Stamina > 0) Wind?.Spend(move.Stamina, WindRules.Of(host.Rules, _handling.Own));
    }

    /// <summary>The share of its breath there is; all of it where horses don't tire.</summary>
    private double Breath => Wind is { } wind && host.Rules.HorsesTire ? wind.Spent ? 0 : wind.Share : 1;

    /// <summary>
    /// How deep the water is that it stands in, and whether it floats there. The game sets a floating body down as soon as the water is a hair lower than where it took
    /// it up: over an uneven bed it would swim and wade by turns. Here it swims until it stands a good deal higher.
    /// </summary>
    private void Sounds(WorldPosition feet, double seconds)
    {
        var floats = host.Swims(Horse.Horse) || InTar(seconds);
        _unsaid += seconds;
        if ((_soundsIn -= seconds) <= 0 || floats != _swims)
        {
            _soundsIn = SoundsEvery;
            if (host.Depth(feet) is { } depth) (_depth, _unsaid) = (depth, 0);
            else if (_unsaid > RemembersFor) _depth = 0;
        }
        _ashore = floats ? 0 : _ashore + seconds;
        var reins = Horse.Mount.Reins;
        // Only by a depth it was told just now. One that is at home in the water isn't on its feet at once while it is still wet.
        _swims = floats || _swims && _unsaid == 0 && (_depth > reins.SwimsUntil || reins.Swimmer is not null && _depth > 0 && _ashore < Reins.AshoreAfter);
    }

    /// <summary>It lies in tar as in water. There is no bed under it and nothing to see through it: it doesn't dive there.</summary>
    private bool InTar(double seconds) => _tar?.Keeps(host, Horse.Horse, seconds, _cover is { Asked: true } ? Horse.Mount.Reins.Swimmer!.Tar!.Low : 0) == true;

    // -------------------------------------------------------------------------------------------------------- the dive

    /// <summary>One step under water. Its handling, its gaits and its jumps wait until it is up.</summary>
    private bool Dives(SaddleTick tick, in PlayerInputSample sample, EntityTransform body)
    {
        var dive = _dive!;
        var was = dive.Under;
        var reins = Horse.Mount.Reins;
        var home = reins.Swimmer!;
        if (!dive.Step(Snapshot, sample, tick.DeltaSeconds, body, _steers ? Math.Abs(_handling.Pace) : _gait.Speed ?? 0, host.Rules.HorsesTire && Wind is { Spent: true }))
        {
            if (!was) return false;
            Surfaces(sample, body);
            Sprays(home.Splash, body, 1);
            host.Heard(Call.Surfaces, Horse.Horse);
            return false;
        }
        if (!was)
        {
            Sprays(home.Splash, body, 1);
            host.Heard(Call.Dives, Horse.Horse);
        }
        // It neither rears nor kicks down there.
        _blows?.Tick(new RideStep(tick.DeltaSeconds, body.Position, body.YawDegrees, 0, HorseGait.Airborne, host.DodgeHeld(Rider), false));
        _cover?.Drop();
        (_toJump, _steers, _taken, _shows) = (false, false, false, true);
        (_ownState, _ownSince, _ownStrides) = (0, 0, false);
        _turnShown = 0;
        Upright(tick.DeltaSeconds);
        if (Wind is { } wind && home.Dive is { } spec)
            wind.Swim(tick.DeltaSeconds, home.CostAt(dive.Diving.Speed, reins.Walk, spec.Speed, spec.Sprint, _handling.Own.Speed), WindRules.Of(host.Rules, _handling.Own));
        return true;
    }

    /// <summary>Up again: it swims on with the speed it came with.</summary>
    private void Surfaces(in PlayerInputSample sample, EntityTransform body)
    {
        _gait.Reset();
        _jump.Reset();
        _legs.Reset();
        _ground.Reset();
        _pathAssist.Reset();
        _terrain = default;
        (_swims, _soundsIn, _unsaid) = (true, 0, 0);
        (_lastJump, _lastCrouch) = (Math.Max(_lastJump, sample.SampleStep), Math.Max(_lastCrouch, sample.SampleStep));
        _handling.Take(body.YawDegrees, _dive!.Diving.Speed, _lastJump);
        _taken = true;
    }

    /// <summary>On the water's face over its feet.</summary>
    private void Sprays(AirEffect? effect, in EntityTransform body, double strength)
    {
        var amount = HorseEffects.Amount();
        if (effect is null || amount == EffectsAmount.Off) return;
        var at = body.Position with { Y = body.Position.Y + (host.Depth(body.Position) ?? Horse.Mount.Reins.FloatsFrom) };
        host.Spray(effect, at, body.YawDegrees, strength, amount == EffectsAmount.Reduced ? strength * AirTrail.Reduced : strength);
    }

    // ------------------------------------------------------------------------------------------------------- the pegasus

    /// <summary>Whether Jump was held long enough. Until then a press is kept from the horse (<see cref="Flight.Ground"/>).</summary>
    private bool TakesOff(SaddleTick tick, ref PlayerInputSample sample, EntityTransform body)
    {
        if (_flight is not { } flight) return false;
        flight.Runs(tick.DeltaSeconds, _swims);
        if (_strides && flight.RunsOut <= tick.DeltaSeconds)
        {
            _strides = false;
            View?.Fly(null);
        }
        if (Phase != RidePhase.Seated || _downAfter || _blows is { Striking: true } || Pull is { Caught: true }) return false;
        flight.Feel(body.Position.Y, tick.DeltaSeconds);
        if (!flight.Ground(new FlightTick(tick.DeltaSeconds, sample, host.DodgeHeld(Rider), body), Snapshot, ref sample, _steers ? _handling.Pace : _gait.Speed ?? 0, _jump.Airborne, _turnShown, _swims)) return false;
        HorseEvents.RaiseJumped(Moment, log);
        Pushes(flight);
        return true;
    }

    private void Pushes(Flight flight)
    {
        var (push, after) = flight.Pushes;
        if (push != AirPush.None) View?.Push(push, after);
    }

    /// <summary>One step in the air. The horse's own handling, its gaits and its jumps wait until it is down.</summary>
    private HorseGait Flies(SaddleTick tick, in PlayerInputSample sample, EntityTransform body)
    {
        var dodge = host.DodgeHeld(Rider);
        // It neither rears nor kicks up here, and a key still held as it lands begins neither.
        _blows?.Tick(new RideStep(tick.DeltaSeconds, body.Position, body.YawDegrees, 0, HorseGait.Airborne, dodge, false));
        _cover?.Drop();
        var flight = _flight!;
        var flies = flight.Air(new FlightTick(tick.DeltaSeconds, sample, dodge, body), Snapshot);
        if (flight.Touched) host.Heard(Call.Lands, Horse.Horse);
        // Water hurts nobody: a hard dive is seen and felt, and that is all.
        if (flight.Splash > Horse.Mount.Air!.Wings.CrashFrom) View?.Jolt(flight.Splash / Horse.Mount.Air!.Wings.Fastest / 2, 0);
        if (flight.Crash > 0) Crashes(flight.Crash);
        Pushes(flight);
        (_toJump, _steers, _taken, _shows) = (false, false, false, true);
        (_ownState, _ownSince, _ownStrides) = (0, 0, false);
        _turnShown = flight.Picture.Turn;
        if (!flight.StepOntoShelf(Snapshot, ref _place)) Upright(tick.DeltaSeconds);
        View?.Fly(flight.Picture.Seat);
        if (flies) return HorseGait.Airborne;
        Lands(sample, body);
        return _swims ? HorseGait.Swimming : GaitAt(_handling.Pace);
    }

    /// <summary>It is down, on its hooves or in the water: the horse goes on with the speed it came with.</summary>
    private void Lands(in PlayerInputSample sample, EntityTransform body)
    {
        _gait.Reset();
        _jump.Reset();
        _legs.Reset();
        _ground.Reset();
        _pathAssist.Reset();
        _terrain = default;
        // The depth it knew is that of the place it took off from.
        (_swims, _depth, _soundsIn, _unsaid) = (host.Swims(Horse.Horse), 0, 0, 0);
        (_lastJump, _lastCrouch) = (Math.Max(_lastJump, sample.SampleStep), Math.Max(_lastCrouch, sample.SampleStep));
        _handling.Take(body.YawDegrees, _flight!.LandedAt, _lastJump);
        _taken = true;
        _downAfter |= _flight.OffAsOnGround;
        if (!(_strides = _flight.RunsOut > 0)) View?.Fly(null);
        if (!_swims) HorseEvents.RaiseLanded(Moment, log);
    }

    /// <summary>It flew into the ground or into rock, so many m/s straight into it: everybody sees and hears it, and nothing happens to its rider.
    /// Where a server wants that (<see cref="HorseRules.CrashHarm"/>), it costs it a share of its own health.</summary>
    private void Crashes(double hits)
    {
        var shows = _flight!.CrashShows;
        var (how, hitsAt) = (Horse.Mount.Air!.Wings, Horse.Mount.Air!.Looks.CrashHits);
        HorseEvents.RaiseCrashed(Moment, (float)hits, shows, log);
        View?.Jolt(Math.Clamp(hits / how.Fastest, 0, 1), shows ? hitsAt : 0);
        if (shows) View?.Push(AirPush.Hits, hitsAt);
        // What one with a gift for speed is faster than the average one in its dive costs it nothing more: the worst crash kills no healthy one.
        if (host.Rules.CrashHarm) host.Loses(Horse.Horse, how.CrashShare(Math.Min(hits, how.Fastest)));
    }

    /// <summary>The first stride on the ground is still the touchdown's own.</summary>
    private HorseGait RunsOut(SaddleTick tick)
    {
        host.Air?.Show(Horse.Horse, _flight!.Picture with { Turn = 0, Climb = 0 });
        Upright(tick.DeltaSeconds);
        return GaitAt(Math.Abs(_handling.Pace));
    }

    private HorseGait GaitAt(double speed) => Horse.Mount.Gaits.GaitOf(Horse.Mount.Gaits.Band(speed, 0));

    /// <summary>In so many seconds they are down on the bare back, or up from it again: about as long as their body takes from one clip into the other.</summary>
    internal const double SinksIn = 0.3;

    /// <summary>The place they sit in on an animal that doesn't lean. On a bare back it is lower, but not under a body that is lower already; with every change between the two it goes there softly.</summary>
    private AttachmentOffset Seat(double seconds)
    {
        var low = Horse.IsBare && View is not { OnBareBack: true } ? 1 : 0;
        _low += Math.Clamp(low - _low, -Math.Max(0, seconds) / SinksIn, Math.Max(0, seconds) / SinksIn);
        return Horse.Mount.Times.SeatOn(_low);
    }

    /// <summary>In the air the body leans with its rider, so their place is the upright one.</summary>
    private void Upright(double seconds)
    {
        if (!host.CanMoveRiders) return;
        _leansLike *= Math.Exp(-Math.Max(0, seconds) / 0.07);
        var to = Seat(seconds);
        if (to != _place && host.MoveRider(Snapshot, to) is MoveAnswer.There or MoveAnswer.Sent) _place = to;
    }

    /// <summary>The ride of a pegasus is over: why is in the log.</summary>
    internal void NotesItsEnd() => _flight?.Ends(Fallen ? "the pegasus fell" : _flight.LetsGo ? "its rider let go" : EndsFor?.Key ?? $"{Snapshot.Status}, {Snapshot.Reason}");

    /// <summary>The rider's keys go through the horse's own weight (<see cref="Handling"/>). Getting on and off holds it still instead.</summary>
    private void Steers(SaddleTick tick, PlayerInputSample sample, EntityTransform body, bool tookOff)
    {
        _toJump = false;
        var yaw = body.YawDegrees;
        if (Phase != RidePhase.Seated && !(Phase == RidePhase.Stopping && _halts))
        {
            _taken = _steers = false;
            _leaping?.Drop();
            return;
        }
        if (host.Loosens(Horse.Horse) && !_loosened)
        {
            _loosened = true;
            host.Info($"War Horse {Horse.Horse} may go and turn again under its rider: a fight of its own had left it held.");
        }
        // A leap at an enemy goes its own way. Its rider has the reins again after it, at the speed it has then.
        if (Leapt is { } goes)
        {
            _leaping?.Drop();
            _taken = false;
            _steers = host.Drive(Horse, goes);
            _toJump = goes.Jump;
            return;
        }
        if (!_taken)
        {
            _handling.Take(yaw, _gait.Speed ?? 0, _lastJump);
            _ordered = default;
        }
        _taken = true;
        // Nor does it jump out of a move of its rider's keys.
        if (!host.JumpAvailable || _blows is { Moves: true } || _cover is { Most: not null } || Pull is { Sticks: true }) sample = sample with { Pressed = sample.Pressed & ~PlayerInputButtons.Jump };
        // It lies down and creeps on, but never backwards.
        if (_cover is { Most: not null }) sample = sample with { Move = sample.Move with { Y = Math.Max(0, sample.Move.Y) } };
        var leap = Leaps(tick, sample, body.Position.Y, tookOff);
        if (leap.Landed is { } fallen && Phase == RidePhase.Seated) Pounces(body, fallen);
        var autoPath = host.Rules.AutoPathing && !_swims && Phase == RidePhase.Seated && _cover is not { Most: not null } && _blows is not { Busy: true };
        var riderJumped = (leap.Keys.Fields & PlayerInputFields.Jump) != 0 && (leap.Keys.Pressed & PlayerInputButtons.Jump) != 0 || leap.Springs is not null;
        var brakeAccel = 0.75 * Horse.Mount.Reins.PullAtGallop;
        // What it climbs is nothing to stop before or to go round.
        if (_climbs) _terrain = _terrain with { Hazard = GroundHazard.None, AutoHop = false, NudgeSign = 0 };
        var pathCap = PathAssist.BrakingCap(_terrain, _handling.Pace, brakeAccel, riderJumped, autoPath);
        if (_climbs && !riderJumped && Slows < (pathCap ?? double.MaxValue)) pathCap = Slows;
        var leaves = Leaves();
        var soft = leaves == 1 && !_swims ? host.SoftGroundOf(Horse.Horse) : default;
        var groundShare = soft is { Ground: not SoftGround.None, Share: not null }
            ? Horse.Mount.Reins.Ground.Share(soft.Ground, host.Rules.SlowedBySnowAndMud) : 1;
        var order = _handling.Step(new HandlingStep(tick.DeltaSeconds, leap.Keys, host.StanceOf(Rider), GetsOn(tick.DeltaSeconds), yaw, _jump.Airborne,
            _blows is { Busy: true }, Phase != RidePhase.Seated || _cover is { Halts: true }, Wind is { Spent: true }, _depth, _swims, leap.Slower, leap.Springs, _blows?.Most ?? _cover?.Most, leap.Pace, Stroke(tick.DeltaSeconds), leaves,
            Slope: _swims ? 0 : _terrain.Slope, PathCap: pathCap, Ground: groundShare));
        var reinInput = (leap.Keys.Fields & PlayerInputFields.Move) != 0 ? leap.Keys.Move.X : 0;
        var forward = leap.Keys.Status == PlayerInputStatus.Fresh && (leap.Keys.Fields & PlayerInputFields.Move) != 0
            && leap.Keys.Move.Y > Reins.DeadZone && _leaping is not ({ Gathered: not null } or { Leaps: true })
            && Pull is not { Sticks: true };
        var path = host.JumpAvailable ? _terrain : _terrain with { AutoHop = false };
        order = _pathAssist.Apply(order, path, _handling.Pace, reinInput, riderJumped, _jump.Airborne, tick.DeltaSeconds, Horse.Mount, autoPath && forward);
        if (forward && autoPath && !riderJumped && _depth <= Horse.Mount.Reins.WetFrom && _leaves == 1 && _blows is not { Moves: true })
            order = CarryTurn(order, _handling.TurnCarry, tick.DeltaSeconds, _terrain, body.Position, _groundUnder);
        if (!host.JumpAvailable && order.Jump) order = order with { Jump = false };
        if (tookOff && order.Rise is null) order = order with { Lift = Leap.Lift(_handling.Own.Jump) };
        if (leap.Rise is { } rise) order = order with { Rise = rise, Lift = 0 };
        if (leap.Breath > 0) Wind?.Spend(leap.Breath, WindRules.Of(host.Rules, _handling.Own));
        _ordered = order;
        // Take back the game's own slowdown in the same step so the body moves at our mount's share.
        var driven = soft is { Ground: not SoftGround.None, Share: { } gameShare } && !order.Flies && !order.Jump && order.Speed > 0
            ? order with { Speed = order.Speed / Math.Clamp(gameShare, GroundGoing.MinGameShare, 1) } : order;
        _steers = host.Drive(Horse, driven);
        if (!_steers) _pathAssist.Reset();
        // Nobody can slow a horse that Kiln's own seat steers: that one doesn't tire.
        // A leap has had its share of breath already: the way it flies costs nothing more.
        if (_steers && _leaping is not { Leaps: true } && Wind is { } wind) Breathes(wind, tick.DeltaSeconds);
        _toJump = order.Jump;
        NotesNoTurn(tick.DeltaSeconds, yaw);
    }

    /// <summary>Keep the reins and facing exact. Widen only this step's track, and only
    /// with ground under both its destination and the outside shoulder ahead.</summary>
    internal static HandlingOrder CarryTurn(HandlingOrder order, double degrees, double dt, GroundReading terrain,
        WorldPosition feet, Func<WorldPosition, double, GroundHeightReading?> under)
    {
        if (!(Math.Abs(degrees) >= 0.05) || dt is not (> 0 and <= 0.1) || order.Jump || order.Flies || order.Move != order.Look
            || terrain is not { Clearance: >= -0.2 and <= 0.2, Hazard: GroundHazard.None, NudgeSign: 0, AutoHop: false, CrestGrace: false })
            return order;

        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        var move = new Vector2((float)(order.Look.X * cos - order.Look.Y * sin), (float)(order.Look.Y * cos + order.Look.X * sin));
        var step = order.Speed * dt;
        return Supported(step, 0) && Supported(step + 0.6, -Math.CopySign(0.5, degrees)) ? order with { Move = move } : order;

        bool Supported(double ahead, double aside)
        {
            var from = new WorldPosition(feet.X + move.X * ahead + move.Y * aside, feet.Y + 0.6, feet.Z + move.Y * ahead - move.X * aside);
            return under(from, 1.2) is { Ok: true, Found: true, Inside: false } g && Math.Abs(g.Height - feet.Y) <= 0.35;
        }
    }

    /// <summary>For how long its rider has turned its head as far as it goes, and which way its body looked as that began.</summary>
    private double _pulls, _looked;
    private bool _toldNoTurn, _loosened;

    /// <summary>One line in a ride when its body doesn't come round although its rider has steered it that way for a second, with what the game says of the body: before 12-25 nothing said so.</summary>
    private void NotesNoTurn(double seconds, double yaw)
    {
        if (_toldNoTurn) return;
        if (!_steers || _jump.Airborne || _swims || Math.Abs(_handling.Pace) < 1 || Math.Abs(Handling.Off(_handling.Heading, yaw)) < Reins.Lag - 1 || _pulls > 0 && Math.Abs(Handling.Off(yaw, _looked)) > 5) _pulls = 0;
        else if ((_pulls += seconds) >= 1)
        {
            _toldNoTurn = true;
            host.Info(string.Create(CultureInfo.InvariantCulture, $"War Horse {Horse.Horse} ({Horse.Mount.Key}) doesn't turn: steered to {_handling.Heading:0} degrees for a second, it looks to {yaw:0} at {_handling.Pace:0.0} m/s; {host.Says(Horse.Horse)}."));
        }
        if (_pulls <= seconds) _looked = yaw;
    }

    /// <summary>What it was last told to go; and for how long it has stood before something in the wind of a dragon's storm.</summary>
    private HandlingOrder _ordered;
    private double _held;

    /// <summary>
    /// How fast it gets on by itself, for whoever has to know whether something is in its way. The wind of a dragon's storm is no wall: against it it keeps the pace its rider asks for, and only of what the wind leaves of that
    /// it is asked whether it gets there. Null: nobody can tell, for the wind alone holds it. What has just run into something loses all of its pace even so, as anywhere else.
    /// </summary>
    private double? GetsOn(double seconds)
    {
        Vector3 ahead = new(_ordered.Move.X, 0, _ordered.Move.Y);
        var own = (float)(_ordered.Speed * _leaves);
        var push = host.Blown(Horse.Horse, ahead * own);
        if (push == default)
        {
            _held = 0;
            return _gait.Speed;
        }
        var along = Vector3.Dot(push, ahead);
        if (_gait.Way is not { } way || own + along < Reins.StuckSpeed)
        {
            if (_held > Reins.StuckAfter && own > 1.5 * Reins.StuckSpeed) return 0;
            _held = 0;
            return null;
        }
        // Blown aside it doesn't get on.
        var gets = (way - (push - ahead * along)).Length() * own / (own + along);
        _held = gets < own * Reins.StuckShare ? _held + seconds : 0;
        return gets;
    }

    /// <summary>The tar, whoever it is water to: everybody else it holds back.</summary>
    private readonly TarBath? _sticky = TarBath.Known;
    private double _leaves = 1;

    /// <summary>The share of its pace it has in the tar. The game holds a body back for a moment more on the bank: it is asked until it has all of it again.</summary>
    private double Leaves() => _leaves = _leaves < 1 || _sticky is { } tar && host.OnTar(Horse.Horse, tar) ? host.PaceLeft(Horse.Horse) : 1;

    /// <summary>What a leap at an enemy tells its body now; null: nothing of the kind.</summary>
    private HandlingOrder? Leapt => Phase == RidePhase.Seated ? _blows?.Goes : null;

    private GroundReading SenseGround(EntityTransform body, in PlayerInputSample sample, double seconds)
    {
        if (!host.CanSenseGround || _swims || Phase != RidePhase.Seated)
        {
            _ground.Reset();
            _pathAssist.Reset();
            return default;
        }
        var moving = (sample.Fields & PlayerInputFields.Move) != 0 && sample.Move.Y > Reins.DeadZone || Math.Abs(_handling.Pace) >= GroundSense.StillSpeed;
        var brakeAccel = 0.75 * Horse.Mount.Reins.PullAtGallop;
        return _ground.Sense(body.Position, _steers ? _handling.Heading : body.YawDegrees, _handling.Pace, moving, brakeAccel, seconds, Horse.Mount,
            pathing: host.Rules.AutoPathing, airborne: _jump.Airborne, _groundUnder, host.SpheroidHit(Horse.Horse), jumpFactor: _handling.Own.Jump);
    }

    /// <summary>Afloat, one that is at home there works as its own numbers say, everywhere else as any horse does on land.</summary>
    private void Breathes(HorseWind wind, double seconds)
    {
        var rules = WindRules.Of(host.Rules, _handling.Own);
        if (_swims && Horse.Mount.Reins.Swimmer is { } home)
            wind.Swim(seconds, home.CostAt(_handling.Pace, Horse.Mount.Reins.Walk, Horse.Mount.Reins.Swim, _handling.Own.Speed), rules);
        else wind.Carry(seconds, _handling.EffortPace, rules, uphillStrain: _swims ? 0 : _handling.UphillStrain);
    }

    /// <summary>What its rider's screen shows of a leap it gathers itself for; null: nothing.</summary>
    private double? _charge;

    /// <summary>Its rider sees how far it has gathered itself (<see cref="MountCharge"/>): they are told as it begins and as it ends, and their own game counts in between.</summary>
    private void TellsCharge()
    {
        if (_leaping is not { } leaping) return;
        if (leaping.Gathered is { } now)
        {
            if (_charge is null) host.TellCharge(Rider, now.Share, now.Most, now.Seconds);
            _charge = Math.Min(now.Share, now.Most);
        }
        else if (_charge is { } had)
        {
            _charge = null;
            host.TellCharge(Rider, leaping.Leaps ? had : 0, 1, 0);
        }
    }

    /// <summary>What a great leap makes of this step; an animal without one reads the keys as they are.</summary>
    private LeapOrder Leaps(SaddleTick tick, in PlayerInputSample sample, double y, bool tookOff)
    {
        if (_leaping is not { } leaping) return new(sample);
        // Water caught it: that leap is over.
        if (_swims) leaping.Drop();
        var ready = Phase == RidePhase.Seated && !_jump.Airborne && !_swims && !_downAfter && _blows is not { Striking: true } && host.JumpAvailable && Pull is not { Sticks: true };
        return leaping.Step(new LeapStep(tick.DeltaSeconds, sample, ready, _jump.Airborne && !_swims, tookOff, y, Breath, _handling.Pace >= Horse.Mount.Reins.LeapFrom, _handling.Pace,
            _legs.Gait, _legs.StrideAfter(tick.DeltaSeconds)));
    }

    /// <summary>What the horse's body shows, chosen in the step in which it goes so. The rider's pose starts with it: two starts a tenth of a
    /// second apart would leave the rider a sixth of a stride off the saddle.</summary>
    private HorseGait Shows(SaddleTick tick, HorseGait seen, JumpWatch.Moment air, out RideMotion? ground)
    {
        // Steered by Kiln's seat, or by nobody, it goes as it is seen to go.
        var leapt = Leapt;
        var steers = _steers && leapt is null;
        var pace = leapt is { } goes ? goes.Speed * (System.Numerics.Vector2.Dot(goes.Move, goes.Look) < 0 ? -1 : 1) : _steers ? _handling.Pace : (_gait.Speed ?? 0) * (seen == HorseGait.Backing ? -1 : 1);
        _level = Math.Clamp(_level + (_swims && Horse.Mount.Reins.Swimmer is { Steady: true } ? 1 : -1) * tick.DeltaSeconds / LevelsIn, 0, 1);
        var bend = steers ? _handling.Bend * (1 - _level) : 0;
        // While it does something else with its body its legs just go as they are: what they'd do on a bridge nobody would see.
        var free = steers && _leaping is not ({ Gathered: not null } or { Leaps: true }) && _blows is not { Striking: true };
        var legs = _legs.Step(new LegsStep(tick.DeltaSeconds, pace, steers ? _handling.Turn : 0, air, _jump.Airborne, steers ? _handling.HardStop : 0, bend,
            _depth, _swims, free ? _handling.Wants : null, host.Mixes));
        var leaps = _leaping?.Look(legs, _legs.Begins) ?? _leaping?.RunsOn(legs);
        var taken = _blows is { Over: > 0 and var strikes } && host.Show(Horse.Horse, strikes) ? strikes
            : leaps is not null && host.Show(Horse.Horse, leaps.State) ? leaps.State : 0;
        var stroke = taken == 0 ? FastStroke(legs, pace) : null;
        var covers = Covers(tick.DeltaSeconds, pace, taken != 0, stroke is not null);
        var own = taken != 0 ? taken
            : covers != 0 && host.Show(Horse.Horse, covers) ? covers
            : stroke is { } fast && host.Show(Horse.Horse, fast) ? fast : 0;
        if (Heat is not null) own = HeatPose(legs, own);
        _ownSince = own == _ownState ? _ownSince + tick.DeltaSeconds : 0;
        _ownState = own;
        _ownStrides = own != 0 && own == leaps?.State && _leaping is { InStride: true };
        if (_ownState != 0) _strideIn = 0;
        _shows = _ownState != 0 || (_legs.Mixed || _legs.Crossing ? host.Show(Horse.Horse, LegsState()) : host.Show(Horse.Horse, legs));
        var hops = Horse.Mount is { Flies: true, Clips.GoInStep: true } ? HorseTurns.FlyersHop : HorseTurns.ShortHop;
        host.Bend(Horse.Horse, _turnShown = bend, _pathAssist.Stepping ? hops : _leaping?.Lands ?? (Heat is not null || Horse.Mount.Clings is not null ? HeatPoses.OverClimb(TailUpTheRock(), Heat is { Trail: true }) : null), _legs.Number);
        Leans(tick.DeltaSeconds, pace, bend);
        ground = _swims || Phase is not (RidePhase.Seated or RidePhase.Stopping) ? null
            : new RideMotion(pace, _shows && _ownState == 0 && !_jump.Airborne && !_pathAssist.Stepping ? _legs.StrideAfter(0)?.Share : null, air == JumpWatch.Moment.Landed);
        if (_shows || _jump.Airborne) return _legs.Gait;
        return seen != HorseGait.Backing && _driver?.RequestedState is { } state ? HorseClips.GaitOf(state) : seen;
    }

    /// <summary>One step of what lasts as long as a key is held. The state its body shows for it; 0: none.</summary>
    /// <param name="taken">A blow or a leap has the body.</param>
    /// <param name="fast">It is in its fast swimming stroke.</param>
    private uint Covers(double seconds, double pace, bool taken, bool fast)
    {
        // After a blow over a gait the gait begins anew, and its rider's clip with it; not when its legs go on in the stride it was in all the while.
        if (!taken && !fast && _ownState != 0 && _cover is not { Shows: not 0 } && !(_ownStrides && _legs.Anew)) _legs.Again();
        if (_cover is not { } cover) return 0;
        var (holds, before) = (_holds, cover.Shows);
        cover.Step(new CoverStep(seconds, holds == 0 ? null : Horse.Mount.KeyMoves.FirstOrDefault(move => move.Slot == holds && move.Held is not null),
            !taken && Phase == RidePhase.Seated && !_downAfter && !_jump.Airborne && Leapt is null && _blows is not { Striking: true } && !Up,
            _legs.Shows, _legs.Begins, pace, _swims, Breath));
        if (before != 0 && cover.Shows == 0 && !taken && !fast) _legs.Again();
        return cover.Shows;
    }

    private const double LevelsIn = 0.4;
    private bool _fast;
    /// <summary>The state it shows that isn't one of its legs; 0: it shows its legs.</summary>
    private uint _ownState;
    /// <summary>Seconds it has shown it.</summary>
    private double _ownSince;
    /// <summary>It is one that goes on in the stride of its legs.</summary>
    private bool _ownStrides;

    /// <summary>What its stroke adds to its pace in the step that begins now.</summary>
    private double Stroke(double seconds) => !_swims || !_shows || Horse.Mount.Reins.Strokes is not { } strokes ? 0
        : _ownState != 0 ? strokes.At(_ownState, _ownSince + seconds / 2) : strokes.At(HorseClips.IdOf(_legs.Shows), _legs.Since + seconds / 2);

    /// <summary>One that is at home in the water strokes faster from halfway between its two speeds there, if it has a clip for that.</summary>
    private uint? FastStroke(Legs legs, double pace)
    {
        if (legs != Legs.Swim || Horse.Mount.Reins.Swimmer is not { Fast: { } state } home) return null;
        var halfway = home.Halfway(Horse.Mount.Reins.Swim, _handling.Own.Speed);
        _fast = pace > (_fast ? halfway - 0.5 : halfway + 0.5);
        return _fast ? state : null;
    }

    /// <summary>The rider sits where the saddle of the leaning horse is.</summary>
    private void Leans(double seconds, double pace, double bend)
    {
        if (Phase is not (RidePhase.Seated or RidePhase.Stopping) || !host.CanMoveRiders) return;
        _leansLike += (Horse.Mount.Lean.SpeedOf(HorseClips.IdOf(_legs.Shows), pace) - _leansLike) * (1 - Math.Exp(-Math.Max(0, seconds) / 0.07));
        var to = Horse.Mount.Lean.Of(Seat(seconds), _shows ? bend : 0, _leansLike);
        if (to != _place && host.MoveRider(Snapshot, to) is MoveAnswer.There or MoveAnswer.Sent) _place = to;
    }

    private RiderAct Act() => _blows is { Striking: true } blows ? blows.Act : !_shows || _dive is { Under: true } || _clung ? RiderAct.None : _legs.Shows switch
    {
        Legs.LandRunning => RiderAct.LandRunning,
        Legs.LandRunningOff => RiderAct.LandRunningOff,
        Legs.Walk or Legs.Trot or Legs.Canter or Legs.Gallop or Legs.CanterOff or Legs.GallopOff or Legs.Wade or Legs.Swim when _legs.Looks != 0 => _legs.Looks < 0 ? RiderAct.Left : RiderAct.Right,
        Legs.CanterOff or Legs.GallopOff => RiderAct.OffLead,
        Legs.Land => RiderAct.Land,
        Legs.Leap => RiderAct.Leap,
        Legs.Stop => RiderAct.Brake,
        Legs.StopShort => RiderAct.BrakeShort,
        Legs.Tread => RiderAct.Tread,
        _ => RiderAct.None,
    };

    /// <summary>One line each time the driver's reason changes, so that a server's log can be set beside what a rider saw.</summary>
    private void NoteDriver(SaddleTick tick)
    {
        if (_driver is not { } driver || tick.Step % 30 != 0 || driver.Reason == _driverWhy) return;
        _driverWhy = driver.Reason;
        if (_driverWhy is not null) host.Info($"War Horse {Horse.Horse} keeps its stock gaits: {_driverWhy}");
    }

    /// <summary>Gives back what the ride holds of the player's and the horse's control. The pose stays until the player stands on the
    /// ground (<see cref="View"/>). Twice is fine.</summary>
    internal void LetGo()
    {
        EndCrawl();
        EndHeat();
        // Under water nobody would fly it any more.
        if (_dive is { } dive) SaddleCoordinator.Quietly(() => dive.LetsUp(Snapshot));
        _cover?.Drop();
        var (driver, hold, blows) = (_driver, _dodgeHold, _blows);
        (_driver, _dodgeHold, _blows, _input) = (null, null, null, null);
        if (hold is not null) SaddleCoordinator.Quietly(hold.Dispose);
        if (_clean is { } clean) SaddleCoordinator.Quietly(clean.Dispose);
        _clean = null;
        if (blows is not null) SaddleCoordinator.Quietly(blows.Stop);
        if (driver is not null) SaddleCoordinator.Quietly(driver.Stop);
        SaddleCoordinator.Quietly(() => host.FreeReins(Horse.Horse));
        SaddleCoordinator.Quietly(() => host.Tails.Stays(Horse, _wallBehind));
        _gait.Reset();
        _jump.Reset();
        _legs.Reset();
        _ground.Reset();
        _pathAssist.Reset();
        _terrain = default;
    }
}
