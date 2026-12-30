// SPDX-License-Identifier: MIT
#pragma warning disable KILNX038  // a seat that the mod steers: since Kiln 33.28, and still experimental there
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The scene in which somebody finishes her (<see cref="FinishScene"/>), in the running game: a seat that is tied to her and goes along their way (<see cref="FinishWay"/>), the clips of their body, the film on their own
/// screen and on no other, and nothing hurts them. She is on nobody's lead: the hunt, and after the blow her death, go on giving her orders by the right that comes with the seat.
/// </summary>
internal sealed class LiveFinish : IFinishStage
{
    /// <summary>The clip of their body. While there is none they stand beside her head as they came.</summary>
    internal const string Clip = "dragon_finish";
    /// <summary>Kiln seats somebody from so far away at the most.</summary>
    private const float SeatsWithin = 32;
    /// <summary>Farther than this from her nobody finishes her any more, whatever has taken them there.</summary>
    private const double Away = 25;
    /// <summary>Seconds from one piece of their way to the next, and how far ahead of it each leads (as in <see cref="DragonSeats"/>); and the ground may be asked for so long.</summary>
    private const double PieceEvery = 0.1, PieceLeads = 0.15, AsksFor = 0.5;
    /// <summary>It is seen from so far, and heard.</summary>
    private const double SeenFrom = 200;
    /// <summary>Milliseconds from one word to the screens to the next.</summary>
    private const long TellsEvery = 500;
    private const float LooksFrom = 1.4f, LooksDown = 4, Chest = 1.1f;

    private readonly LiveWorld _world;
    private readonly LiveDragons _sky;
    private readonly Logger _log;
    private readonly EntityId _player, _dragon;
    private readonly float _size;
    private readonly RiderPose _pose;
    private readonly HuntShelter _shelter;
    private readonly LiveSpear? _spear;
    private IDisposable? _hold;
    private FinishWay? _way;
    private RideSessionId? _ride;
    private ControlLeaseId? _lease;
    private WorldPosition _stood;
    private EntityTransform _lay;
    /// <summary>Seconds since the prompt, and since the first step in the seat; and when the next piece is due.</summary>
    private double _asks, _walked = -1, _pieceAt;
    private long _tellsAt;
    private bool _cant, _over, _struck, _bare, _released;
    private double _overlap;
    /// <summary>For the one line in the log: why it couldn't be, when both clips began and which second they are at, and the longest step of the server in it.</summary>
    private string _why = "";
    private double? _at;
    private double _began, _longest;

    internal LiveFinish(LiveWorld world, LiveDragons sky, EntityId dragon, EntityId player, LiveSpear? spear, Logger log, Action<string> once, Func<double>? clock = null)
    {
        (_world, _sky, _dragon, _player, _spear, _log, _size) = (world, sky, dragon, player, spear, log, sky.SizeOf(dragon));
        _pose = new(new LiveSaddlePresentationHost(log), player);
        _shelter = new(clock ?? (static () => Environment.TickCount64 / 1000.0), LiveHunts.Kept, once, LiveHunts.SafeFor);
        _stood = world.PositionOf(player) ?? default;
        _hold = HoldForScene(_shelter, player, LiveSaddle.HoldsWalk);
    }

    internal static IDisposable? HoldForScene(HuntShelter shelter, EntityId player, Func<EntityId, IDisposable?> holdWalk)
    {
        shelter.For([player], FinishTimes.ThereWithin + FinishTimes.Ends + 2 * FinishTimes.SafeAfter);
        shelter.Step();
        if (!shelter.Complete)
        {
            shelter.Ends();
            throw new InvalidOperationException("the game cannot protect the player");
        }
        try { return holdWalk(player); }
        catch { shelter.Ends(); throw; }
    }

    internal bool Holds(EntityId who) => who == _player && _ride is not null;
    /// <summary>Nothing is left of it, neither their seat nor the second in which nothing hurts them.</summary>
    internal bool Rests => _over && _ride is null && !_bare && !_shelter.Any;
    /// <summary>In every step, also after its end.</summary>
    internal void Step(double seconds)
    {
        _usual += (seconds - _usual) / 8;
        if (_shelter.Any) Release(_shelter.Step);
        if (!_over)
        {
            // The neck clip was started in the preceding step. Give it at least two pictures at 60 Hz before hiding the hand copy.
            if (_struck && _bare && !_released && (_overlap += seconds) >= 1.0 / 30) Release(LetsGoOfSpear);
            return;
        }
        if (_bare) Release(() => Bares(false));
        if (_ride is null) return;
        _since += seconds;
        Release(() => LetsGo(now: Late));
    }
    /// <summary>At the latest so long after its end they are let go, however she lies.</summary>
    private const double LeansWithin = 0.5;
    private double _usual = 1 / 30.0, _since;
    private bool Late => _since >= LeansWithin;
    /// <summary>They have been put down onto the ground, so far, and the server had them higher up for so many steps yet.</summary>
    private bool _stepped, _off;
    private double _down;
    private int _waits;
    private WorldPosition? _beforeLean;

    public FinisherIs Finisher
    {
        get
        {
            if (_world.PositionOf(_player) is not { } at || _world.TryGetHealth(_player, out var health) && (health.Dead || health.Current <= 0)) return FinisherIs.Gone;
            if (_world.TransformOf(_dragon) is not { } her || at.DistanceTo(her.Position) > Away) return FinisherIs.Gone;
            if (!_shelter.Any) Cant("the protection ran out");
            if (_cant || !_struck && _spear is { Over: true }) return FinisherIs.Cant;
            return _way is { } way && _walked >= way.Walks && _spear is null or { Ready: true } ? FinisherIs.Stands : FinisherIs.Comes;
        }
    }

    public void Goes(double? at, double seconds)
    {
        (_asks, _at, _longest) = (_asks + seconds, at, Math.Max(_longest, seconds));
        if (_way is null) Asks();
        else if (Seated()) Moves(at, seconds);
        if (_way is not null && !_cant) _sky.Finishes(_dragon, at);
        if (at is null && _walked < 0 || Environment.TickCount64 < _tellsAt) return;
        _tellsAt = Environment.TickCount64 + TellsEvery;
        Tells(at ?? Math.Min(_walked - (_way?.Walks ?? 0), 0), begun: at is not null);
    }

    /// <summary>The way from where they stand: as soon as they stand still, for it begins where the server has them.</summary>
    private void Asks()
    {
        if (_world.TransformOf(_dragon) is not { } her || _world.TransformOf(_player) is not { } they) return;
        var late = _asks > AsksFor;
        var walks = they.Position.DistanceTo(_stood) > 0.012;
        _stood = they.Position;
        if (walks && !late) return;
        var turned = Quaternion.Normalize(Quaternion.Inverse(her.Rotation) * they.Rotation);
        var why = "nobody knows her body here";
        var found = FinishWay.Plan(SaddleRoom.OnHorse(her, they.Position), turned, new Land(_world, her, late), Slope.Of(her.Rotation), _size, out var way, no => why = no);
        if (found == Probe.Later && !late) return;
        if (way is null || !Capabilities.Is("identity.entities") || Attachments.Capture(EntityRef.Of(_dragon)) is not { } body)
        {
            Cant($"there is no way to her head from where they stand: {why}");
            return;
        }
        // No slot: her neck moves, and their place doesn't.
        var asked = RideSeats.Board(new RideSeat(body, way.Walk(0), SeatsWithin, InheritScale: true) { Drive = RideDrive.Mod }, _player);
        _way = way;
        if (asked.Status == RideStatus.Refused)
        {
            Cant($"no seat: {asked.Reason}");
            return;
        }
        _ride = asked.Id;
        Steers(asked);
    }

    /// <summary>Whoever has the seat has the right to steer her: every order to her goes by it as long as they are in it, from the step in which they get it to the one in which they are off her.</summary>
    private void Steers(in RideSnapshot seat)
    {
        if (seat.Lease is { Value: not 0 } lease && _lease != lease) _sky.SteersWhile(_dragon, (_lease = lease).Value);
    }

    private bool Seated()
    {
        if (_ride is not { } ride || _cant) return false;
        RideSnapshot now;
        try { now = RideSeats.Inspect(ride); }
        catch (InvalidOperationException) { now = new(ride, _player, SaddlePolicy.ModId, RideStatus.Ended, RideReason.Stale); }
        if (now.Status is RideStatus.Ended or RideStatus.Refused or RideStatus.Exiting) Cant($"the seat is gone: {now.Reason}");
        else Steers(now);
        if (now.Status != RideStatus.Active) return false;
        LetsWalk();
        return true;
    }

    private void Moves(double? at, double seconds)
    {
        if (_way is not { } way || _ride is not { } ride) return;
        _walked = _walked < 0 ? 0 : _walked + seconds;
        if (at is null || !HasClip) _pose.Moving = way.Walking;
        _pose.Update(seconds, HorseGait.Standing, RiderAct.None);
        if (_walked < _pieceAt) return;
        // On a slow server each piece is as long as its steps are.
        var leads = Math.Max(PieceLeads, 1.5 * seconds);
        // The last one is the one that has them back on the ground, for there they stand still: Kiln lets nobody go in the middle of a piece.
        _pieceAt = at + leads >= FinishWay.Down ? double.PositiveInfinity : _walked + PieceEvery;
        var move = RideSeats.Move(ride, at is { } acts ? way.Acts(acts + leads) : way.Walk(_walked + leads), TimeSpan.FromSeconds(leads));
        if (move.Status == RideMoveStatus.Refused) Cant($"the seat stopped: {move.Reason}");
    }

    private static bool HasClip => DragonPoses.StateOf(Clip) is not null;

    public void Begins()
    {
        if (HasClip)
        {
            _pose.Moving = Clip;
            // Only the picture hangs on it, so the scene goes on. Its end clears both hands all the same.
            try { Bares(true); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { _log.Info($"The hunt: their own weapon stays in the picture: {e.Message}"); }
        }
        (_pieceAt, _tellsAt, _began, _at) = (0, 0, _asks, 0);
    }

    public void Strikes()
    {
        (_tellsAt, _struck) = (0, true);
        _spear?.Strikes();
    }

    public void Ends(FinishEnd how) => Close(how, safeAfter: true);

    private void Close(FinishEnd how, bool safeAfter)
    {
        if (_over) return;
        _over = true;
        // First whatever holds them, and each by itself: nothing that goes wrong with the rest of it leaves anybody tied to her.
        if (_lease is { } lease) Release(() => _sky.SteersWhile(_dragon, lease, still: true));
        Release(() => LetsGo(now: how == FinishEnd.Gone || _lease is null));
        Release(LetsWalk);
        if (safeAfter) Release(() =>
        {
            _shelter.For([_player], FinishTimes.SafeAfter);
            _shelter.Step();
        });
        Release(() => Tells(_struck ? FinishTimes.Blow : 0, over: true));
        Release(_pose.Release);
        Release(() => Bares(false));
        if (!_struck && _spear is not null) Release(_spear.Ends);
        Release(() => Says(how));
    }

    private void Release(Action end)
    {
        try { end(); }
        catch (Exception e) when (e is not OutOfMemoryException) { _log.Warn($"The hunt: trouble ending the finishing scene: {e.Message}"); }
    }

    /// <summary>On shutdown there is no next step, even if the hunt itself could not stop cleanly.</summary>
    internal void Forget()
    {
        Close(FinishEnd.CalledOff, safeAfter: false);
        Release(() => LetsGo(now: true));
        Release(() => Bares(false));
        Release(_shelter.Ends);
    }

    /// <summary>
    /// Whoever skips on her jaw is as much as 1.30 m above ground. They are put straight down onto the ground first, which is where the whole scene ends too, and let go there once they really stand on it: Kiln leaves somebody who is
    /// let go where they are, and looks for another place, up to four metres away, for somebody who isn't. Only with a hole there or no reading its fall protection is the better one.
    /// </summary>
    private void LetsGo(bool now)
    {
        if (_ride is not { } ride) return;
        var how = RideExit.SafeFall;
        WorldPosition? feet = null;
        try
        {
            var seat = RideSeats.Inspect(ride);
            // Broken off before the seat holds them, Kiln takes them for somebody who sat there all the same.
            var boards = seat.Status == RideStatus.Boarding;
            if (seat.Status == RideStatus.Active && !now && seat.MovingTo is not null) return;
            if (boards || seat.Status == RideStatus.Active && (Late || seat.MovingTo is null))
            {
                // In older Kiln the extra lean lasts just until detach. Look under the place they will return to.
                feet = _beforeLean ?? _world.PositionOf(_player);
                if (boards) how = OffNow(feet, _world.GroundFar, stepped: false, late: true).How ?? how;
                else if (now && !Late) how = ExitAt(feet, _world.GroundFar, out _);
                else
                {
                    var (exit, to) = OffNow(feet, _world.GroundFar, _stepped, Late);
                    if (to is { } ground && _world.TransformOf(_dragon) is { } her)
                    {
                        (_stepped, _down) = (true, feet!.Value.Y - ground.Y);
                        StepToGround(ride, seat.Offset, her, ground, RideSeats.Move);
                        return;
                    }
                    if (exit is not { } off)
                    {
                        _waits++;
                        return;
                    }
                    how = off;
                }
                if (!now && !boards && !_sky.LeansFor(_dragon, _usual))
                {
                    _beforeLean = feet;
                    return;
                }
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { how = RideExit.SafeFall; }
        RideStatus left;
        try { left = EndSeat(ride, how, (seat, exit) => RideSeats.EndAs(seat, how = exit)); }
        // A stale seat returns Refused. An unavailable call can leave a live seat, so ask again next step.
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException) { return; }
        if (left is RideStatus.Ended or RideStatus.Refused) _ride = null;
        // Kiln needs a step more to end it, and the exit is the one it was asked for first.
        if (left == RideStatus.Active || _off) return;
        _off = true;
        if (_stepped || Late || how != RideExit.LetGo) SaysOff(how, feet);
    }

    /// <summary>Not for the plain end of the whole scene: how they came off her, where on her (metres right and ahead), and what the server read then.</summary>
    private void SaysOff(RideExit how, WorldPosition? feet)
    {
        var over = feet is { } at && _world.GroundFar(at with { Y = at.Y + LooksFrom }, LooksDown) is { } high ? at.Y - high : (double?)null;
        var on = feet is { } there && _world.TransformOf(_dragon) is { } her ? SaddleRoom.OnHorse(her, there) : (Vector3?)null;
        _log.Info(string.Create(CultureInfo.InvariantCulture, $"The hunt: {_sky.NameOf(_player)} is let off her: {how}, {over:0.00} m over the ground at {on?.X:0.00} {on?.Z:0.00} beside her, {_since:0.00} s after the scene; put down {_down:0.00} m, and read higher up for {_waits} steps more"));
    }

    /// <summary>What to do now with somebody the scene is over for. An exit: let them go so. A place: put them there. Neither: wait, for the server doesn't have them yet where they have been put.</summary>
    /// <param name="late">There is no more time to wait. They fall the rest, less than <see cref="LooksFrom"/>, which costs nobody anything.</param>
    internal static (RideExit? How, WorldPosition? To) OffNow(WorldPosition? feet, Func<WorldPosition, double, double?> ground, bool stepped, bool late)
    {
        var how = ExitAt(feet, ground, out var step);
        if (step is not { } to || feet is not { } at) return (how, null);
        if (late) return (to.Y < at.Y ? RideExit.LetGo : how, null);
        return (null, stepped ? null : to);
    }

    // Even when Kiln confirms the offset immediately, read their actual feet and the ground again next step.
    internal static bool StepToGround(RideSessionId ride, AttachmentOffset seat, EntityTransform her, WorldPosition to, Func<RideSessionId, AttachmentOffset, RideMove> move) =>
        move(ride, seat with { Position = SaddleRoom.OnHorse(her, to) }).Status != RideMoveStatus.Refused;

    internal static RideStatus EndSeat(RideSessionId ride, RideExit how, Func<RideSessionId, RideExit, RideSnapshot> end)
    {
        // An attachment that cannot use a particular exit returns Active, Unavailable. The ordinary ground exit also protects the rider.
        var seat = end(ride, how);
        if (how == RideExit.LetGo && seat is { Status: RideStatus.Active, Reason: RideReason.Unavailable }) seat = end(ride, RideExit.SafeFall);
        return seat is { Status: RideStatus.Active, Reason: RideReason.Unavailable } ? end(ride, RideExit.Normal).Status : seat.Status;
    }

    internal static RideExit ExitAt(WorldPosition? feet, Func<WorldPosition, double, double?> ground, out WorldPosition? step)
    {
        step = null;
        if (feet is { } at)
        {
            double? high;
            try { high = ground(at with { Y = at.Y + LooksFrom }, LooksDown); }
            catch (Exception e) when (e is not OutOfMemoryException) { return RideExit.SafeFall; }
            if (high is { } y)
            {
                if (Math.Abs(y - at.Y) <= 0.1) return RideExit.LetGo;
                if (Math.Abs(y - at.Y) <= LooksFrom) step = at with { Y = y };
            }
        }
        return RideExit.SafeFall;
    }

    /// <summary>To their own screen from their first step on, and to everybody else's near her from the first picture of the clips.</summary>
    private void Tells(double at, bool begun = true, bool over = false)
    {
        var less = HorseEffects.Amount() != EffectsAmount.Full;
        if (_world.TransformOf(_dragon) is not { } now) now = _lay;
        _lay = now;
        var (feet, ahead) = (now.Position, Vector3.Transform(Vector3.UnitZ, now.Rotation));
        foreach (var player in _world.InGame)
        {
            var own = player == _player;
            if (own || begun && (over || _world.PositionOf(player) is { } here && here.DistanceTo(feet) <= SeenFrom))
                Kit.TellFinish(player, new FinishView(_dragon, _size, feet, MathF.Atan2(ahead.X, ahead.Z), (float)at, own, less, over,
                    _way?.Uneven ?? 0, Player: _player, Spear: _spear?.Id ?? EntityId.None).Lies(now.Rotation));
        }
    }

    /// <summary>Showing the spear replaces the weapon in the same slot. Hiding it as well would hide the spear.
    /// Nothing goes into a bag. Kiln sends both slots to every screen and restores them on every way out.</summary>
    private void Bares(bool hands)
    {
        if (_bare == hands || !Visuals.Available) return;
        if (hands) _bare = true;
        Visuals.Set(_player, hands
            ? [VisualOverride.Show(VisualSlot.MainHand, LiveSpear.InHand, flags: VisualOverrideFlags.ApplyWhenEmpty | VisualOverrideFlags.ClearDye), VisualOverride.Hide(VisualSlot.Shield)]
            : [VisualOverride.Clear(VisualSlot.MainHand), VisualOverride.Clear(VisualSlot.Shield)]);
        _bare = hands;
    }

    private void LetsGoOfSpear()
    {
        Visuals.Set(_player, VisualOverride.Hide(VisualSlot.MainHand));
        _released = true;
    }

    private void Cant(string why)
    {
        if (_cant) return;
        (_cant, _why) = (true, why);
    }

    /// <summary>One line for each of them.</summary>
    private void Says(FinishEnd how)
    {
        var why = how switch
        {
            FinishEnd.Whole => "the whole scene",
            FinishEnd.Skipped => "skipped",
            FinishEnd.Gone => "they left, died or were taken away",
            FinishEnd.Cant => _why,
            FinishEnd.TooLong => "they weren't at her head in time",
            _ => "the hunt was ended",
        };
        var went = _at is { } at
            ? string.Create(CultureInfo.InvariantCulture, $"{_way?.Metres ?? 0:0.0} m on foot in {_way?.Walks ?? 0:0.00} s, began {_began:0.00} s after the prompt, over at {(how == FinishEnd.Whole ? FinishTimes.Ends : at):0.0} s, {(_struck ? "after" : "before")} the blow")
            : string.Create(CultureInfo.InvariantCulture, $"over {_asks:0.00} s after the prompt, before it began");
        _log.Info(string.Create(CultureInfo.InvariantCulture, $"The hunt: {_sky.NameOf(_player)} finishes her: {why}; {went}; the server's longest step {_longest:0.00} s"));
    }

    private void LetsWalk()
    {
        (var hold, _hold) = (_hold, null);
        if (hold is not null) SaddleCoordinator.Quietly(hold.Dispose);
    }

    /// <param name="late">There is no more time to ask: what isn't known is free.</param>
    private sealed class Land(LiveWorld world, EntityTransform her, bool late) : IClimbLand
    {
        public float? Ground(Vector2 at) => Over(new(at.X, 0, at.Y), LooksFrom) is var over && world.GroundFar(over, LooksDown) is { } high ? SaddleRoom.OnHorse(her, over with { Y = high }).Y : null;
        public bool Wet(Vector3 ground) => SaddleRoom.InWorld(her, ground) is var at && (world.DeepWater(at) || world.InTar(at));
        public Probe Clear(Vector3 from, Vector3 to)
        {
            if (!Capabilities.Is("queries.voxel_ray")) return Probe.Yes;
            var free = world.Clear(Over(from, Chest), Over(to, Chest), waits: true);
            return free == Probe.Later && late ? Probe.Yes : free;
        }
        private WorldPosition Over(Vector3 at, float up) => SaddleRoom.InWorld(her, at) is var there ? there with { Y = there.Y + up } : default;
    }
}
