// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What came of getting on a wild horse.</summary>
internal enum WildRideEnd
{
    /// <summary>They never sat on it.</summary>
    Never,
    /// <summary>They fell, let go, or were gone while it bucked.</summary>
    Threw,
    Won,
    /// <summary>One that runs found no way to run: it lets them off, and nobody is to blame.</summary>
    Stopped,
}

/// <summary>
/// One player on the bare back of a wild horse, from the first step beside it to both feet on the ground: up, the bucking, and down again, in one
/// way or the other. The seat, the ways up and down, the pose and the camera are those of the ridden war horse (<see cref="Ride"/>); the horse
/// stands on its place all the time, and what it does there are clips. Its rider has one for each of them, and both begin in the same picture. An animal with a way of its own to throw them (<see cref="IUnderRider"/>) moves
/// instead, a leopard on its round, and they get off once it is slow enough.
/// </summary>
internal sealed class WildRide(ISaddleHost host, HorseBody horse, EntityId player, CharacterKey character, AttachmentEntity seat, Bucking bucking,
    Func<bool> isCurrent, Logger log)
{
    private enum Phase { Asks, Boards, Climbs, Bucks, Calms, Falls, GetsDown, Ends }

    private readonly Dictionary<string, Probe> _stands = [];
    private SaddleRequest? _request = new(host, player, horse, character, seat, isCurrent, straight: false);
    private RideSnapshot _seat;
    private Phase _phase;
    private IPlayerInputReader? _input;
    private readonly OneButton _button = new();
    private IDisposable? _dodgeHold;
    private IClip? _clip;
    private string? _shown;
    private (double In, string? Clip)? _next;
    private ulong _activeStep, _lastCrouch;
    private double _time, _placeTime;
    /// <summary>As <see cref="_time"/>, but only as long as the game really moved a body meanwhile (<see cref="SaddleTick.Moved"/>), and since when in it they wait for a way down.</summary>
    private double _moved;
    private double? _waits;
    private IPlaceWay? _way;
    private AttachmentOffset _place;
    private BuckMove? _standsIn;
    private BarePose? _sways;
    private RiderAct _act;
    private Probe _room;
    private IWayDown? _off;
    private int _steps, _stuck, _looks, _looksFor = -1;
    private bool _begun, _lifted, _feetDown, _straight, _once, _together, _dropped;
    /// <summary>What it does under them by itself; null for one that bucks on its place.</summary>
    private readonly IUnderRider? _run = bucking.Own?.Under(host, horse, player, bucking);
    /// <summary>How long this player's line takes, where that matters (<see cref="IThrowRow.Hurries"/>); null: there is time enough, and nobody has to know.</summary>
    private readonly LineWatch? _line = bucking.Presses is null && bucking.Own is not { Hurries: true } ? null : new();
    private double _asked = double.NegativeInfinity;

    internal EntityId Player { get; } = player;
    internal CharacterKey Character { get; } = character;
    internal HorseBody Horse { get; } = horse;
    internal Bucking Bucking { get; } = bucking;
    internal ISaddleView? View { get; private set; }
    internal WildRideEnd End { get; private set; }
    /// <summary>Nothing of it is left but the view, which gives the camera back.</summary>
    internal bool Over { get; private set; }
    /// <summary>What it does under them by itself; null for one that bucks on its place.</summary>
    internal IUnderRider? Run => _run;
    /// <summary>The seat has them.</summary>
    internal bool Seated => _seat.Status == RideStatus.Active;
    /// <summary>They sit on it, and it isn't decided yet.</summary>
    internal bool Bucks => _phase == Phase.Bucks;
    /// <summary>They have lost it, and it is on its way with them to where it shakes them off: the bar stays on their screen, empty.</summary>
    internal bool TakesBack => _phase == Phase.Falls && _way is null && _run is { Rides: true, Brings: true };
    /// <summary>They have been told of that.</summary>
    internal bool TakesBackSaid { get; set; }
    /// <summary>They have been told that it gets no further with them.</summary>
    internal bool StoppedSaid { get; set; }
    /// <summary>The number of what is on their screen now, for their game to say back; 0: it needn't.</summary>
    internal byte Number { get; private set; }
    /// <summary>Their game: that one is there.</summary>
    internal void Saw(byte number) => _line?.Answers(number);
    /// <summary>Why nobody got on, or null.</summary>
    internal StableReply? Refused { get; private set; }
    /// <summary>They let go of their own will, by the command instead of the key.</summary>
    internal bool LetsGo { get; set; }

    /// <summary>One step of it.</summary>
    /// <param name="cameraBlocked">Another ride of this player still has the camera.</param>
    internal void Tick(SaddleTick tick, bool cameraBlocked)
    {
        if (Over) return;
        if (_phase == Phase.Asks)
        {
            Board(tick.DeltaSeconds);
            return;
        }
        _seat = host.InspectRide(_seat.Id);
        if (!isCurrent())
        {
            if (_seat.Status is RideStatus.Boarding or RideStatus.Active) LetsThemOff();
            Close();
            return;
        }
        if (_seat.Status is RideStatus.Ended or RideStatus.Refused)
        {
            if (_once)
            {
                Again();
                return;
            }
            // It took them, and gave up before they sat on it.
            if (!_begun && SaddlePolicy.Ended(_seat.Reason) is not null)
            {
                host.Info(SaddlePolicy.NoSeat(Player, Horse.Horse, $"the seat gave up before they sat, {_seat.Reason}"));
                Refused = SaddlePolicy.Refused(_seat.Reason);
            }
            Close();
            return;
        }
        if (_run is not { Rides: true }) host.HoldStill(Horse.Horse);
        if (_seat.Status != RideStatus.Active) return;
        if (!_begun) Begin(tick, cameraBlocked);
        _time += tick.DeltaSeconds;
        _moved += SaddleTick.Moved(tick.DeltaSeconds);
        var sample = _button.Of(_input?.Read() ?? default, stays: false);
        var letsGo = SaddlePolicy.PressedCrouch(tick.Step, _activeStep, ref _lastCrouch, sample) || LetsGo;
        _run?.Hears(sample, host.DodgeHeld(Player));
        // In the air no time runs out.
        if (_run is { Up: true }) (_moved, _waits) = (0, null);
        GoesOn(tick.DeltaSeconds);
        switch (_phase)
        {
            case Phase.Climbs:
                Climbs(letsGo);
                break;
            case Phase.Bucks:
                Holds(tick.DeltaSeconds, sample, letsGo);
                break;
            // Up there it is theirs already, and the key is the one it lands by. Told otherwise it comes down by itself.
            case Phase.Calms when _run is { Up: true }:
                if (LetsGo && _run is SkyRide { Nest: not null, Flight: { } perched } && perched.OffPerch()) LetsGo = false;
                else if (LetsGo) GoesDown(Phase.GetsDown);
                break;
            case Phase.Calms:
                if (letsGo || (_run is null ? _time >= Bucking.SecondsWon : _run.Rested || _run.Lost || _moved >= WildNumbers.RestsMost)) GoesDown(Phase.GetsDown);
                break;
            case Phase.Falls when letsGo && TakesBack:
                GoesDown(Phase.GetsDown);
                break;
            case Phase.Falls:
            case Phase.GetsDown:
                Down();
                break;
        }
        if (_run is { Rides: true }) Runs(tick.DeltaSeconds);
        // While a move of the rider is on its way the seat doesn't let go: again in the next step.
        if (_phase == Phase.Ends)
        {
            // One that moves the body by the seat gives it back first.
            if (_run is { Drops: true }) _run.Ends();
            if (_dropped) Drops();
            else host.EndRide(_seat.Id);
        }
        View?.Sway(_run is { Rides: true } && _way is null ? _run.Pose : _sways);
        View?.Tick(tick, _run is { Rides: true } ? _run.Gait : HorseGait.Standing, _act, cameraBlocked);
    }

    /// <summary>The seat lets them fall without harm. A Kiln that can't ends the ride as any other, from the next step on.</summary>
    private void Drops()
    {
        try { host.LetGo(_seat.Id); }
        catch (Exception e) when (e is KilnUnavailableException or MissingMethodException or TypeLoadException) { _dropped = false; }
    }

    /// <summary>One step of one that runs; where it finds no way, they get off.</summary>
    private void Runs(double seconds)
    {
        _run!.Seated(_seat);
        _run.Shows(_way is null ? View : null);
        // No longer a step than the bucking counts (Holds): a server that hung for two seconds took a tenth of their air with that, and turned a runner right round.
        _run.Step(Math.Min(seconds, WildNumbers.LongestStep), _phase switch { Phase.Bucks => RunPart.Runs, Phase.Calms => RunPart.GivesUp, _ => TakesBack ? RunPart.Brings : RunPart.Stops });
        // Winning at the nest leaves the rider in this seat. A narrow ledge may only have room for their boots.
        if (_phase == Phase.Calms && _run is SkyRide { Nest: not null, Flight: { } flight })
        {
            var seat = Horse.Mount.Times.Seat;
            if (!flight.StepOntoShelf(_seat, ref _place) && _place != seat && host.CanMoveRiders &&
                host.MoveRider(_seat, seat) is MoveAnswer.There or MoveAnswer.Sent) _place = seat;
            if (flight.OffOnShelf)
            {
                (_dropped, _phase) = (flight.Up, Phase.Ends);
                return;
            }
        }
        if (_run.LetsGoNow && _way is null && _phase != Phase.Ends)
        {
            if (_phase == Phase.Bucks && _run.Lost) End = WildRideEnd.Stopped;
            NoWayDown();
            return;
        }
        if (_phase != Phase.Bucks || !_run.Lost) return;
        End = WildRideEnd.Stopped;
        GoesDown(Phase.GetsDown);
    }

    // --------------------------------------------------------------------------------------------------------------- up

    private void Board(double seconds)
    {
        if (!isCurrent())
        {
            Close();
            return;
        }
        try
        {
            var ready = _request!.Ready(seconds);
            if (ready == Probe.Later) return;
            if (ready == Probe.No)
            {
                host.Info(SaddlePolicy.NoSeat(Player, Horse.Horse, "it floats in water or tar"));
                Refused = StableReply.No("ride/not-now");
                Close();
                return;
            }
            _seat = host.Board(_request.Seat, Player);
        }
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException)
        {
            host.Warn($"Nobody can get on the wild horse {Horse.Horse}: {e.Message}");
            Refused = StableReply.No("ride/not-now");
            Close();
            return;
        }
        _request.Done();
        if (_seat.Status is not (RideStatus.Boarding or RideStatus.Active))
        {
            Refused = _request.Refused(_seat.Reason);
            Close();
            return;
        }
        (_way, _phase) = (_request.Way, Phase.Boards);
        _place = _way?.At(0) ?? Horse.Mount.Times.Seat;
    }

    private void Begin(SaddleTick tick, bool cameraBlocked)
    {
        (_begun, _activeStep, _time) = (true, tick.Step, 0);
        _input = host.CaptureInput(Player);
        if (_input?.Read() is { Status: PlayerInputStatus.Fresh } first) _lastCrouch = first.SampleStep;
        _dodgeHold = host.HoldDodge(Player);
        _together = host.Blows.KeepsTime;
        var clip = (_way as ClimbWay)?.Clip;
        if (_together && clip is not null && host.CanShow(Horse.Mount.Rider.Full(WildPoses.Up(clip)))) clip = WildPoses.Up(clip);
        View = host.CreateView(_seat, Horse.Mount, clip, _way?.Seconds ?? 0, cameraBlocked);
        if (_way is null)
        {
            Sits();
            return;
        }
        _phase = Phase.Climbs;
        host.ShowWay(_seat, _way);
    }

    private void Climbs(bool letsGo)
    {
        var way = _way!;
        var sent = _placeTime >= way.Seconds;
        var walk = (way as ClimbWay)?.Walk;
        for (; walk is not null && _steps < walk.Steps.Length && _time >= walk.Steps[_steps]; _steps++) HorseEvents.RaiseStepped(new HorseMoment(Horse.Horse, EntityId.None, Player), log);
        if (!_lifted && _time >= (walk?.Seconds ?? 0) + Horse.Mount.Times.RiseFrom)
        {
            _lifted = true;
            _run?.Lifts();
        }
        // Still on their own feet: they stay there.
        if (letsGo && walk is not null && _time < walk.Seconds) _phase = Phase.Ends;
        else if (!Moves(out var there))
        {
            // This rider can't be moved: straight onto its back.
            _once = !_straight;
            _phase = Phase.Ends;
        }
        else if (_time >= way.Seconds && (there || sent && _stuck == 0 && _time >= way.Seconds + 0.5)) Sits();
    }

    private void Sits()
    {
        View?.Move(null);
        // From here on the horse has thrown whoever isn't on it any more.
        (_phase, _way, _time, _place, End) = (Phase.Bucks, null, 0, Horse.Mount.Times.Seat, WildRideEnd.Threw);
        _run?.Starts();
    }

    /// <summary>The climb didn't work: once more, without one.</summary>
    private void Again()
    {
        LetGo();
        View?.Stop();
        _request = new SaddleRequest(host, Player, Horse, character, seat, isCurrent, straight: true);
        (_once, _straight, _begun, _lifted, _steps, _stuck, _placeTime, _phase) = (false, true, false, false, 0, 0, 0, Phase.Asks);
        // It let go of everything, but it still waits for them.
        _run?.Climbs();
    }

    // ------------------------------------------------------------------------------------------------------- the bucking

    private void Holds(double seconds, in PlayerInputSample sample, bool letsGo)
    {
        // What nobody has heard of the player's keys is no lean.
        var keys = sample.Status == PlayerInputStatus.Fresh && (sample.Fields & PlayerInputFields.Move) != 0 ? sample.Move : default;
        var signed = Bucking.Sign is not null;
        if (_line is not null)
        {
            _line.Step(seconds);
            Bucking.Line = _line.Seconds;
        }
        if (_run is not SkyRide { Nest: not null }) Bucking.Tick(Math.Min(seconds, WildNumbers.LongestStep), keys, _run?.Arrived);
        // With each sign, and a few times before the first one: that one has to be in time too.
        if (_line is not null && (Bucking.Sign is not null ? !signed : Bucking.Phase == BuckPhase.In && _time - _asked >= WildNumbers.AsksLineEvery))
        {
            (_asked, Number) = (_time, (byte)(Number % byte.MaxValue + 1));
            _line.Asks(Number);
        }
        if (Bucking.Phase == BuckPhase.Won)
        {
            (End, _phase, _time, _moved) = (WildRideEnd.Won, Phase.Calms, 0, 0);
            // One that runs brakes and gets its breath by itself.
            if (_run is null && !_together) Shows(WildClips.Won(Horse.Mount));
            else if (_run is null)
            {
                Shows(HorseClips.GivesUp, 0);
                (_next, _sways) = ((Bucking.SecondsWon, WildClips.Won(Horse.Mount)), new BarePose(WildPoses.Of(HorseClips.GivesUp), 0, default));
            }
            _act = RiderAct.None;
        }
        else if (Bucking.Phase == BuckPhase.Fell)
        {
            // The horse finishes what it does.
            _next = _run is null ? (Bucking.Left, null) : null;
            GoesDown(Phase.Falls);
        }
        else if (letsGo)
        {
            Shows(null);
            GoesDown(Phase.GetsDown);
        }
        else
        {
            if (_run is null) Throws();
            // Whoever falls does so in the same step: the way is known before. One that runs is somewhere else by then.
            if (_run is null or { Stays: true } && Bucking is { Loose: true, Now: { } now }) Looks(now.Kind);
        }
    }

    /// <summary>The horse's clip for each part of the row, and its rider's with it.</summary>
    private void Throws()
    {
        if (_together && WildClips.Now(Bucking) is { } now)
        {
            if (now.Clip != _shown) Shows(now.Clip, now.StartsIn);
            _sways = new BarePose(WildPoses.Of(now.Clip), now.StartsIn, Bucking.Lean);
            return;
        }
        var throws = Bucking.Phase == BuckPhase.Throwing ? Bucking.Now : null;
        if (throws == _standsIn) return;
        _standsIn = throws;
        Shows(throws is { } move ? WildClips.StandIn(Horse.Mount, move.Kind) : null);
        _act = throws is { } with && _clip is not null ? WildClips.ActOf(with.Kind) : RiderAct.None;
    }

    /// <param name="clip">Null: what a horse does that stands.</param>
    /// <param name="startsIn">For one of <see cref="HorseClips.Timed"/>: seconds until it begins, less than 0 for so long ago.</param>
    private void Shows(string? clip, double? startsIn = null)
    {
        // The next one first, then the old one goes, in the same step: between two there is no moment in which the horse just stands.
        var old = _clip;
        (_clip, _shown, _next) = (clip is null ? null : startsIn is { } starts ? host.Blows.PlayFrom(Horse.Horse, clip, starts) : host.Blows.Play(Horse.Horse, clip), clip, null);
        if (old is not null) SaddleCoordinator.Quietly(old.Dispose);
    }

    /// <summary>What comes after its clip, once the bucking is decided.</summary>
    private void GoesOn(double seconds)
    {
        if (_next is not { } next) return;
        if (next.In > seconds) _next = next with { In = next.In - seconds };
        else Shows(next.Clip);
    }

    // ------------------------------------------------------------------------------------------------------------- down

    private void GoesDown(Phase how)
    {
        (_phase, _time, _moved, _waits, _way) = (how, 0, 0, null, null);
        _standsIn = null;
        _act = RiderAct.None;
        Down();
    }

    /// <summary>A way down is looked for, over a few steps if it must be. Somebody who falls goes where the throw sends them, if there is room.</summary>
    private void Looks(BuckThrow? thrown)
    {
        var lookFor = thrown is null ? Bucking.Row.Count : Bucking.At;
        if (lookFor != _looksFor)
        {
            (_looksFor, _looks, _off, _room) = (lookFor, 0, null, Probe.Later);
            _stands.Clear();
        }
        if (_room != Probe.Later || host.TransformOf(Horse.Horse) is not { } body) return;
        _room = SaddleRoom.Down(host, Horse.Mount, Horse.Horse, Player, body, _stands, ++_looks > Ride.LongestLook, out _off,
            thrown is not { } kind ? _run?.Near ?? MountSide.Left : kind == BuckThrow.Right != (Bucking.Own?.Across ?? false) ? MountSide.Right : MountSide.Left, falls: _together && thrown is not null);
    }

    /// <summary>The way down, once there is one, and gone. One that runs has to be slow enough for it, and lets them go where there is none: that does no harm.</summary>
    private void Down()
    {
        if (_way is null)
        {
            if (_run is { Up: true }) return;
            if (TakesBack)
            {
                if (_run is { Shakes: true }) Looks(Bucking.Fallen);
                if (_moved < WildNumbers.BringsMost && host.TransformOf(Horse.Horse) is not null) return;
                NoWayDown();
                return;
            }
            // One that doesn't come to a stand, or never holds still enough: nobody is kept on its back for that.
            if (_moved - (_waits ??= _moved) >= WildNumbers.DownMost)
            {
                NoWayDown();
                return;
            }
            if (_run is { Rides: true, Speed: > RunNumbers.GetsOffBelow }) return;
            if (!host.CanMoveRiders || host.TransformOf(Horse.Horse) is null)
            {
                NoWayDown();
                return;
            }
            var way = _run?.Off(_phase == Phase.Falls);
            if (way is not null)
            {
                // It ends where there is no ground: the seat lets them go there.
                _dropped = true;
                HorseEvents.RaiseThrown(new HorseMoment(Horse.Horse, EntityId.None, Player), log);
            }
            else if (_run is { Drops: true })
            {
                NoWayDown();
                return;
            }
            else
            {
                Looks(_phase == Phase.Falls && _run is not { Brought: true } ? Bucking.Fallen : null);
                if ((way = _off) is null)
                {
                    if (_room != Probe.Later || _looks > Ride.StuckAfter) NoWayDown();
                    return;
                }
            }
            if (_phase == Phase.GetsDown && _run is { Rides: true, Quiet: < WildNumbers.SitsFirst }) return;
            (_way, _time, _placeTime, _feetDown, _stuck, _sways) = (way, 0, 0, false, 0, null);
            host.ShowWay(_seat, way);
            View?.Move(WildPoses.Down(way.Clip) is var bare && Horse.Mount.Rider.Bare.Contains(bare) && host.CanShow(Horse.Mount.Rider.Full(bare)) ? bare : way.Clip);
            View?.GiveCameraBack();
        }
        if (!_feetDown && _way is IWayDown down && _time >= down.FeetDownAt)
        {
            _feetDown = true;
            var lands = new HorseMoment(Horse.Horse, EntityId.None, Player);
            if (_way is FallWay || _phase == Phase.Falls && _run is { Brought: true }) HorseEvents.RaiseThrown(lands, log);
            // The nicker that comes with it is for a friend.
            else if (End == WildRideEnd.Won) HorseEvents.RaiseFeetDown(lands, log);
        }
        if (!Moves(out var there) || _time >= _way.Seconds && (there || _time >= _way.Seconds + 0.3)) _phase = Phase.Ends;
    }

    private void NoWayDown()
    {
        _dropped = _run is not null;
        if (_dropped && _phase == Phase.Falls) HorseEvents.RaiseThrown(new HorseMoment(Horse.Horse, EntityId.None, Player), log);
        _phase = Phase.Ends;
    }

    /// <summary>One step along the way, as <see cref="Ride"/> does it. False when this rider can't be moved.</summary>
    private bool Moves(out bool there)
    {
        // After a server step that took too long they get there over the next few moves.
        var most = MountTimes.LongestMove * (1 + 20 * Math.Max(0, _time - _placeTime - 0.051));
        var time = _time;
        while (time - _placeTime > 0.02 && Vector3.Distance(_way!.At(time).Position, _place.Position) > most) time -= 0.003;
        var to = _way!.At(time);
        var answer = host.MoveRider(_seat, to);
        there = answer == MoveAnswer.There && time >= _time;
        if (answer is MoveAnswer.There or MoveAnswer.Sent) (_place, _placeTime, _stuck) = (to, time, 0);
        else if (answer == MoveAnswer.Never || ++_stuck > Ride.StuckAfter) return false;
        return true;
    }

    // ---------------------------------------------------------------------------------------------------------- the end

    /// <summary>The horse is gone, or the world ends: the seat lets go now.</summary>
    internal void Stop()
    {
        if (Over) return;
        if (_phase != Phase.Asks) SaddleCoordinator.Quietly(LetsThemOff);
        Close();
    }

    /// <summary>The seat ends now. In the air it lets them go so that no fall hurts them.</summary>
    private void LetsThemOff()
    {
        if (_run is { Up: true }) host.LetGo(_seat.Id);
        else host.EndRide(_seat.Id);
    }

    private void Close()
    {
        LetGo();
        View?.Stop();
        Over = true;
    }

    /// <summary>Gives back what it holds of the player and the horse. Twice is fine.</summary>
    private void LetGo()
    {
        // Each by itself: whatever goes wrong with one of them, they get their keys back.
        if (_request is { } request) SaddleCoordinator.Quietly(request.Done);
        if (_run is { } run) SaddleCoordinator.Quietly(run.Ends);
        SaddleCoordinator.Quietly(() => Shows(null));
        if (_dodgeHold is { } hold) SaddleCoordinator.Quietly(hold.Dispose);
        (_dodgeHold, _input) = (null, null);
    }
}
