// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The rider's wider view of horse and rider, as one lease on the player's camera. The lease has an end of its own, two minutes after
/// the last renewal: whatever happens here, the server's death included, the player gets their own camera back.
/// </summary>
internal sealed class SaddleCamera
{
    internal static readonly TimeSpan Duration = TimeSpan.FromSeconds(120);
    internal static readonly TimeSpan RenewAfter = TimeSpan.FromSeconds(60);
    internal const int MaxRetries = 5;
    internal const double RetrySeconds = 0.5;
    /// <summary>From the player's own view to the rider's: as long as the climb, and never a jump. And back while they get off.</summary>
    internal const double ShortestTurn = 0.6, LongestTurn = 1.6, TurnBack = 1.0;
    /// <summary>
    /// A weapon points where the game's own view of the player looks, and this one is only a picture: with it a shot goes past the mark in its middle.
    /// So the player has the game's view for as long as they aim, and for a moment after it, or it would swing to and fro between two shots.
    /// </summary>
    internal const double AimTurn = 0.25, AimRests = 0.7, AimTurnBack = 0.6;

    private readonly ISaddlePresentationHost _host;
    private readonly EntityId _rider;
    /// <summary>How the view goes with the animal's flight; null for one that doesn't fly.</summary>
    private readonly AirMarks? _marks;
    private Task<CameraResult>? _pending;
    private double _startedAt, _retryAt, _aimedAt = double.NegativeInfinity;
    private int _retries;
    private bool _deferred, _ending, _failed, _stopped, _waits;
    /// <summary>For an aim: the view is on its way back to the player; it is with them; and it couldn't be given, so this aim goes without.</summary>
    private bool _giving, _given, _kept;

    private readonly CameraProfile _ground, _air;
    private readonly GroundCamera _steps;
    private (RideFeel For, CameraProfile Profile)? _rides;
    private RideFeel? _riding;
    private bool _plainRide;
    private (FlightFeel For, CameraProfile Profile)? _follows;
    /// <summary>The view that goes along with the speed was refused: for the rest of this ride it is the one that doesn't.</summary>
    private bool _plain;
    /// <summary>The numbers of the view of one that crawls over rock; null for any other animal. It has the same view everywhere, and <see cref="CrawlView"/> says how far back it is and how far down it looks.</summary>
    private readonly CrawlNumbers? _crawls;
    private readonly float _scale;
    private CrawlView? _over;
    private ViewTurns _turns;
    private CrawlFrame? _frame;
    /// <summary>That was refused: for the rest of this ride it is a plain one.</summary>
    private bool _level;
    private ((RideFeel? Ride, CrawlFrame Frame) For, CameraProfile Profile)? _rocks;
    private (FlightFeel? Air, RideFeel? Ride, CrawlFrame? Crawl) _asks, _shows;
    /// <summary>When the lease's own way in is over: a change before that would cut it short.</summary>
    private double _settled, _comesIn;

    /// <summary>It flies: the view keeps to its middle (<see cref="SaddlePolicy.InFlight"/>). It changes over while the animal is level, and nobody sees it.</summary>
    internal bool Flies { get; set; }
    /// <summary>What its player wants of it up there; they can change that while they fly.</summary>
    internal FlightFeel Wanted { get; set; }
    private (FlightFeel? Air, RideFeel? Ride, CrawlFrame? Crawl) Now => Flies ? (Wanted, null, null) : (null, _plainRide ? null : _riding, _frame);

    /// <summary>What it is like over rock now; null for the plain view.</summary>
    internal CrawlFrame? Over => _frame;

    /// <summary>Where one that crawls is in this step, and how it goes on (<see cref="CrawlView"/>).</summary>
    internal void Crawls(in CrawlSeen seen, CrawlAhead way)
    {
        if (_crawls is null || _level || Flies) return;
        // As long as the view isn't there yet, or is on its way there, it stays as it began.
        if (Lease.Value == 0 || _ending || _stopped || _giving || _host.NowSeconds() < _settled) return;
        if (_over is null)
        {
            _over = new(_crawls, way, _turns);
            _over.Starts();
        }
        if (_host.ViewOf(_rider) is not { } view) return;
        if (_over.Step(seen with { Yaw = view.Yaw, Pitch = view.Pitch, Menu = view.Menu })) _frame = _over.Frame;
    }

    /// <summary>The view of one that crawls: from a point over its back, which stands off the rock with it. What it is nearer or farther goes the way of what the speed adds, for Kiln eases that by itself and the mouse feels nothing of it.</summary>
    internal CameraProfile OverRock(RideFeel? feel, CrawlFrame frame)
    {
        if (_rocks is { } made && made.For == (feel, frame)) return made.Profile;
        var v = _crawls!.View;
        var goes = feel is { } wanted ? _steps.Camera(wanted) : null;
        var rows = goes?.BySpeed ?? [new(0, 0, 0), new(_crawls.Rock.From, 0, 0)];
        // The middle comes a little after the animal, and the camera with it: that isn't to look like more room. With the camera near it is on its rider, and stays there.
        var far = Math.Max(1 - frame.Close, 0.001f);
        var camera = new AirCamera([.. rows.Select(r => r with { Back = r.Back - Math.Min(v.LagsMost, v.Lags * r.Speed) * far + frame.Distance - v.Distance })],
            frame.Within > 0 ? frame.Within : v.Within, (-v.Lags * far, v.LagsMost * far, 0.25), default, default, default, default, default, default);
        var (middle, rider) = (_ground.OffsetLocal + Vector3.UnitY * (frame.Out * _scale), new Vector3(0, v.Rider.Y + v.Closes.Over, v.Rider.X) * _scale);
        var profile = _host.Follows(_ground with { OffsetLocal = Vector3.Lerp(middle, rider, frame.Close), OffsetWorldY = _ground.OffsetWorldY * (1 - frame.Close) }, camera);
        if (frame.Down != 0 || frame.Rate != 0) profile = ViewHelp.Down(profile, frame.Down, frame.Rate, v.RestsFor, _turns);
        _rocks = ((feel, frame), profile);
        return profile;
    }
    internal CameraOverride View => _view with { Profile = Flies ? InTheAir(Wanted) : Now.Crawl is { } frame ? OverRock(Now.Ride, frame) : Now.Ride is { } feel ? OnLand(feel) : _ground };
    private CameraProfile OnLand(RideFeel feel)
    {
        if (_rides is not { } rides || rides.For != feel) _rides = rides = (feel, _host.Follows(_ground, _steps.Camera(feel)));
        return rides.Profile;
    }
    private CameraProfile InTheAir(FlightFeel wanted)
    {
        if (_plain) return _air;
        if (_follows is not { } follows || follows.For != wanted) _follows = follows = (wanted, _host.Follows(_air, _marks?.Camera(wanted)));
        return follows.Profile;
    }
    private readonly CameraOverride _view;
    /// <summary>The same view for a lease that already shows it: a renewal in the middle of a gallop starts nothing anew.</summary>
    private CameraOverride Goes => View with { Blend = View.Blend! with { In = TimeSpan.FromMilliseconds(Math.Round(1000 * (_over?.Glides ?? 0))) } };
    /// <summary>The view in the air may still be nearer or wider as the hooves touch: from the one to the other it goes, it doesn't jump.</summary>
    private CameraOverride Lands => View with { Blend = View.Blend! with { In = TimeSpan.FromSeconds(LandsIn) } };
    internal const double LandsIn = 0.6;
    /// <summary>A lease that is all blend and then over by itself: one question instead of two, and the view is back before the bow is drawn.</summary>
    private CameraOverride Gives => View with { Duration = TimeSpan.FromSeconds(AimTurn), Blend = new CameraBlend(TimeSpan.Zero, TimeSpan.FromSeconds(AimTurn)) };
    private CameraOverride Returns => View with { Blend = View.Blend! with { In = TimeSpan.FromSeconds(AimTurnBack) } };
    /// <summary>
    /// A blow shakes the view and is over by itself: this much of its strength from so many seconds on. Kiln fades a shake only over the end of a whole request, so
    /// each of these is a renewal with less of it, four in all.
    /// </summary>
    internal static readonly (double From, double Share)[] Jolts = [(0, 1), (0.12, 0.45), (0.26, 0.15), (0.42, 0)];
    /// <summary>Metres it moves the view at the most, for the softest and the hardest blow, and how often a second.</summary>
    internal const double JoltsLeast = 0.1, JoltsMost = 0.3, JoltHertz = 11;
    /// <summary>The same for the heaviest blow of their own that lands, a great hammer's; a dagger's is a quarter of it. The one number for how much of it is felt.</summary>
    internal const double Landing = 0.08;
    private double _joltAt = double.NegativeInfinity, _jolt, _joltShown;
    private readonly List<(double At, AirKick Kick)> _pushes = [];
    internal CameraLease Lease { get; private set; }
    internal bool ActiveOrPending => Lease.Value != 0 || _pending is not null;
    internal bool Drained => _stopped && !ActiveOrPending;

    internal SaddleCamera(RideSnapshot ride, Mount mount, ISaddlePresentationHost host, double climbSeconds, bool blocked)
    {
        (_host, _rider, _marks) = (host, ride.Rider, mount.Air?.Marks);
        _steps = new(mount);
        var scale = SaddlePolicy.ResolveBodyScale(host.BodyTransform(ride.Id.Body));
        (_scale, _crawls) = (scale, mount.Clings?.Crawl);
        _ground = host.OutOfRock(SaddlePolicy.Steady(BodyFraming.Orbit(ride.Id.Body, mount.CameraBounds, scale, viewAngleDegrees: 55)));
        if (_crawls is { View: var rock }) (_ground, _frame) = (SaddlePolicy.OverRock(_ground, rock, scale), new CrawlFrame(rock.Distance));
        _air = SaddlePolicy.InFlight(_ground, scale, mount.Air?.Looks.Pivot.Y ?? 0);
        _view = new CameraOverride(
            Profile: _ground,
            Duration: Duration,
            Blend: new CameraBlend(Turn(climbSeconds), Turn(TurnBack)),
            InputPolicy: CameraInputPolicy.VisualOnly);
        if (!host.CanAcquireRemoteCamera(_rider))
        {
            // A game that just joined may still be telling the server what its camera can do.
            _deferred = true;
            _retryAt = host.NowSeconds() + RetrySeconds;
            host.Info($"The rider's wider view isn't available for {ride.Id} yet: the player keeps their own camera.");
        }
        else if (blocked) _deferred = true;
        else
        {
            Fresh();
            Submit(() => host.SetCamera(_rider, View), View);
        }
    }

    /// <summary>A lease of its own begins: Kiln starts it from no turn.</summary>
    private void Fresh()
    {
        if (_crawls is null || _level) return;
        (_turns, _over, _frame) = (_host.TurnsOf(_rider), null, new CrawlFrame(_crawls.View.Distance));
    }

    // Kiln takes whole milliseconds.
    private static TimeSpan Turn(double seconds) => TimeSpan.FromMilliseconds(Math.Round(1000 * Math.Clamp(seconds, ShortestTurn, LongestTurn)));

    /// <summary><paramref name="blocked"/>: another ride of this player still gives its camera back. <paramref name="aims"/>: they aim with a ranged weapon.</summary>
    internal void Tick(bool blocked, bool aims = false, RideMotion? ground = null, HorseGait gait = HorseGait.Standing, double seconds = 0)
    {
        var now = _host.NowSeconds();
        if (aims) _aimedAt = now;
        var rests = !_stopped && now - _aimedAt < AimRests;
        if (!rests) _kept = false;
        var feel = !Flies && !_kept && ground.HasValue ? _host.RideFeelOf(_rider) : RideFeel.Off;
        _riding = feel == RideFeel.Off ? null : feel;
        if (!rests && !_stopped && !_failed && !_giving && Lease.Value != 0 && now >= _settled &&
            Now.Ride == RideFeel.Full && _shows.Ride == RideFeel.Full && ground is { } step)
        {
            var kick = _steps.Step(seconds, gait, step);
            if (kick != default) _host.PushCamera(Lease, kick);
        }
        else _steps.Rest();
        Pushes(now);
        if (_pending is { } pending)
        {
            if (!pending.IsCompleted) return;
            _pending = null;
            if (!Take(pending, now)) return;
        }
        if (now < _retryAt) return;
        if (Lease.Value == 0)
        {
            if (rests) return;
            if (_given) _deferred = true;
            if (_stopped || _failed || blocked || !_deferred && _retryAt <= 0) return;
            if (!_host.CanAcquireRemoteCamera(_rider))
            {
                _retryAt = now + RetrySeconds;
                return;
            }
            Fresh();
            var view = _given ? Returns : View;
            (_deferred, _given, _retryAt) = (false, false, 0);
            Submit(() => _host.SetCamera(_rider, view), view);
        }
        else if (_stopped || _failed)
        {
            if (!_ending) _retries = 0;
            _ending = true;
            if (_host.CanManageCamera()) Submit(() => _host.EndCamera(Lease));
            if (_pending is null && !Retry(now, "release")) Lease = default;
        }
        else if (aims && !_kept)
        {
            if (!_host.CanManageCamera()) return;
            _giving = true;
            Submit(() => _host.UpdateCamera(Lease, Gives));
        }
        else if (Shakes(now) is var shakes && shakes != _joltShown && now >= _settled && _host.CanManageCamera())
        {
            _joltShown = shakes;
            var view = shakes > 0 ? Goes with { Shake = new CameraShake((float)shakes, (float)JoltHertz, TimeSpan.Zero, 1) } : Goes;
            Submit(() => _host.UpdateCamera(Lease, view), view);
        }
        else if ((now - _startedAt >= RenewAfter.TotalSeconds || Now != _shows && now >= _settled) && _host.CanManageCamera())
        {
            var view = !Flies && (_shows.Air is not null || _shows.Ride is not null && Now.Ride is null) ? Lands : Goes;
            Submit(() => _host.UpdateCamera(Lease, view), view);
        }
    }

    /// <summary>A blow goes through the view, 0 to 1 hard, so many seconds from now.</summary>
    internal void Jolt(double hard, double after = 0) => (_joltAt, _jolt) = (_host.NowSeconds() + after, hard <= 0 ? 0 : JoltsLeast + (JoltsMost - JoltsLeast) * Math.Min(1, hard));

    /// <summary>A blow of the rider's own lands. One that meets two at once is one jolt, and none takes the place of a harder one that still goes on or is on its way.</summary>
    internal void Meets(double heavy)
    {
        var (now, much) = (_host.NowSeconds(), Landing * (0.25 + 0.75 * Math.Clamp(heavy, 0, 1)));
        if ((now < _joltAt ? _jolt : Shakes(now)) < much) (_joltAt, _jolt) = (now, much);
    }

    /// <summary>A small push goes through the view, so many seconds from now, if its player wants such.</summary>
    internal void Push(AirPush push, double after = 0)
    {
        if (_marks?.Camera(Wanted)?.Of(push) is { } kick && kick != default) _pushes.Add((_host.NowSeconds() + after, kick));
    }

    /// <summary>One that comes while the view isn't theirs is over.</summary>
    private void Pushes(double now)
    {
        for (var i = _pushes.Count - 1; i >= 0; i--)
        {
            if (now < _pushes[i].At) continue;
            if (Lease.Value != 0 && !_stopped && !_failed && !_giving) _host.PushCamera(Lease, _pushes[i].Kick);
            _pushes.RemoveAt(i);
        }
    }

    /// <summary>Metres the view shakes by now.</summary>
    private double Shakes(double now)
    {
        var share = 0.0;
        foreach (var (from, much) in Jolts)
            if (now - _joltAt >= from) share = much;
        return _jolt * share;
    }

    internal void Stop()
    {
        if (_stopped) return;
        (_stopped, _deferred, _retryAt) = (true, false, 0);
        if (!_ending && Lease.Value != 0 && _pending is { IsCompleted: false } renewal)
        {
            // Ending the lease cancels a renewal on its way. Its late answer must not wake this view again.
            (_pending, _giving) = (null, false);
            _ = Forget(renewal);
        }
        // The mod may unload before another step comes: the end goes out now.
        Tick(blocked: true);
    }

    /// <summary>Takes an answer in; false when this step is over with it.</summary>
    private bool Take(Task<CameraResult> pending, double now)
    {
        if (!pending.IsCompletedSuccessfully)
        {
            _host.Warn($"The camera of {_rider} failed: {pending.Exception?.GetBaseException().Message ?? "cancelled"}");
            // A failed renewal doesn't give the earlier lease back.
            if (_ending && !Retry(now, "release")) Lease = default;
            _failed = true;
            return true;
        }
        var result = pending.GetAwaiter().GetResult();
        if (_giving)
        {
            _giving = false;
            if (result.Ok || result.ReasonCode == CameraReason.UnknownLease) (Lease, _given, _retries) = (default, true, 0);
            else
            {
                _kept = true;
                _host.Info($"{_rider} aims with the rider's view: {result.ReasonCode} {result.Reason}");
            }
            return true;
        }
        if (_ending)
        {
            if (!result.Ok && Retryable(result.ReasonCode) && result.ReasonCode != CameraReason.UnknownLease && Retry(now, "release")) return true;
            Lease = default;
            if (!result.Ok) _host.Warn($"The camera of {_rider} at release: {result.ReasonCode} {result.Reason}");
            return true;
        }
        if (result.Ok)
        {
            (Lease, _startedAt, _retries, _retryAt, _deferred, _waits) = (result.Lease, now, 0, 0, false, false);
            (_shows, _settled) = (_asks, now + _comesIn);
            return true;
        }
        // A refused renewal keeps the lease there is. Only an unknown one asks for a new one.
        if (result.MayHaveApplied && result.Lease.Value != 0) Lease = result.Lease;
        else if (result.ReasonCode == CameraReason.UnknownLease) Lease = default;
        if (!_stopped && !result.MayHaveApplied && result.ReasonCode == CameraReason.Busy)
        {
            // Another mod holds the camera, for a big spell for example. It comes free some time during the ride.
            if (!_waits) _host.Info($"The camera of {_rider} is in use: the rider's view waits for it.");
            (_waits, _retryAt) = (true, now + RetrySeconds);
            return false;
        }
        if (!_stopped && !result.MayHaveApplied && Retryable(result.ReasonCode) && Retry(now, result.ReasonCode.ToString())) return false;
        if (!_stopped && !_level && !result.MayHaveApplied && Lease.Value != 0 && _asks.Crawl is not null)
        {
            (_level, _over, _frame) = (true, null, null);
            _host.Info($"The view of {_rider} stays the plain one over rock: {result.ReasonCode} {result.Reason}");
            return true;
        }
        if (!_stopped && !_plainRide && !result.MayHaveApplied && Lease.Value != 0 && _asks.Ride is not null)
        {
            _plainRide = true;
            _host.Info($"The view of {_rider} stays steady on land: {result.ReasonCode} {result.Reason}");
            return true;
        }
        if (!_stopped && !_plain && !result.MayHaveApplied && Lease.Value != 0 && _asks.Air is not (null or FlightFeel.Off))
        {
            // The lease still shows the view from before; the one of the first flights is asked for next.
            (_plain, _follows) = (true, null);
            _host.Info($"The view of {_rider} doesn't follow the flight: {result.ReasonCode} {result.Reason}");
            return true;
        }
        _failed = true;
        if (!_stopped) _host.Warn($"The camera of {_rider} was refused: {result.ReasonCode} {result.Reason}");
        return true;
    }

    private bool Retry(double now, string what)
    {
        if (_retries >= MaxRetries) return false;
        _retries++;
        _retryAt = now + RetrySeconds;
        _host.Info($"The camera of {_rider} ({what}): trying again ({_retries}/{MaxRetries}).");
        return true;
    }

    private static bool Retryable(CameraReason reason) => reason is
        CameraReason.UnknownLease or CameraReason.Negotiation or CameraReason.RateLimit or CameraReason.Busy or CameraReason.AlreadyOwned;

    /// <param name="shows">What the lease shows once that is granted; null when it is given back.</param>
    private void Submit(Func<Task<CameraResult>> submit, CameraOverride? shows = null)
    {
        // The middle of the view on its way off the rock is no such way in: the next request goes on with it.
        if (shows is not null) (_asks, _comesIn) = (Now, _over is null ? shows.Blend!.In.TotalSeconds : 0);
        try { _pending = submit(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
        {
            _failed = true;
            _host.Warn($"The camera of {_rider} is unavailable: {e.Message}");
        }
    }

    private static async Task Forget(Task<CameraResult> renewal) =>
        await ((Task)renewal).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
}
