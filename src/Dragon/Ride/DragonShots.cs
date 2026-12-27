// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>How much of a ride is shown like a film. A player's own choice.</summary>
public enum CinemaShots { All, Few, None }

/// <summary>One view of a ride: a camera that follows, so it is never late however fast she is, and never in rock.</summary>
/// <param name="At">Seconds after the shot began.</param>
/// <param name="Blend">Seconds in which the picture goes over from the last view to this one. A long one looks like a camera that travels.</param>
/// <param name="Round">The point it looks at, in her own axes from her feet; and <paramref name="Up"/> metres straight up from there.</param>
/// <param name="Away">Metres from that point.</param>
/// <param name="Side">Degrees round her: 0 from behind, 90 from the left, 180 from the front.</param>
/// <param name="Down">Degrees it looks down; below 0 up.</param>
/// <param name="Opens">Degrees the picture is high.</param>
internal readonly record struct RideView(double At, double Blend, Vector3 Round, float Up, float Away, float Side, float Down, float Opens)
{
    /// <summary>It follows the rider instead, and the player turns it.</summary>
    internal bool OfRider { get; init; }
    /// <summary>The player turns it round her.</summary>
    internal bool Turns { get; init; }
    /// <summary>And what is in the middle of it is what they aim at: it is always as far away, and stands still.</summary>
    internal bool Aims { get; init; }
    /// <summary>The same picture of one that is bigger or smaller.</summary>
    internal RideView Of(float size) => OfRider || size == 1 ? this : this with { Round = Round * size, Up = Up * size, Away = Away * size };
    /// <summary>The same picture, however it was reached.</summary>
    internal bool Shows(in RideView other) => this with { At = 0, Blend = 0 } == other with { At = 0, Blend = 0 };
}

/// <summary>What the rider's camera shows when. First tries, all in one table, to be changed after a look at them in the game.</summary>
internal static class DragonShots
{
    /// <summary>What shows all of her stands off by her size; what shows the rider doesn't, for they are as big as ever.</summary>
    private const float Made = DragonNumbers.MadeAt;
    private static readonly Vector3 s_rider = DragonMeasures.Seat + Vector3.Transform(new Vector3(0, 0.45f, 0), DragonMeasures.RiderTurn), s_heads = Vector3.Lerp(DragonMeasures.Seat, DragonMeasures.Head, 0.5f) + new Vector3(0, 0.4f, 0);

    /// <summary>Behind her and above: both wings are in the picture, for they are the sign of what comes. The only view with keys in it.</summary>
    internal static readonly RideView Follows = new(0, 1, DragonNumbers.Turns, 5.5f * Made, 19 * Made, 0, 9, 60);

    /// <summary>The hands take hold; then out to a wide picture as she goes up; at the end behind her.</summary>
    private static readonly RideView[] s_opening =
    [
        new(0, 0.4, s_rider, 0.1f, 4.2f, 150, 4, 50), new(1.4, 2, DragonNumbers.Turns, 6 * Made, 31 * Made, 110, 9, 52), Follows with { At = 3.8, Blend = 2 },
    ];
    /// <summary>From the ground, slowly out of the player's own view: near by, on the side where they climb, with their whole way up in the picture; as they sit, back with them, for she notices them and tears
    /// herself up; and behind her when she leaps. Always round that side of her and never over her, and they are in it all the time. On a hill the first goes up or down with the ground they climb from, or it would look into it.</summary>
    private static RideView[] Climbs(DragonClimb climb)
    {
        var side = climb.Side == MountSide.Left ? -1 : 1;
        return
        [
            Near(side) with { Blend = 1.1, Up = climb.Up }, new(climb.Sits, 1.6, s_lifts, 0, 11.5f, -side * 97, 8, 50), Follows with { At = climb.Sits + LeapsAfter, Blend = 2.2 },
        ];
    }
    /// <summary>Seconds after they sit until she is about to leap; and what the picture goes round until then: a rider who comes up with her from the ground.</summary>
    private const double LeapsAfter = 4.6;
    private static readonly Vector3 s_lifts = new(0, 3.3f, 3);

    /// <summary>The camera beside them as they climb. She lies there: everything is metres from the ground under the seat, to the right of it, up, and ahead along her neck.</summary>
    private static RideView Near(int side)
    {
        Vector3 looks = new(0.2f * side, 1.25f, 0.15f), from = new(4.5f * side, 2.45f, 1.15f);
        var (at, eye) = (On(looks), On(from));
        var off = eye - at;
        return new(0, 0, at, 0, off.Length(), MathF.Atan2(-off.X, -off.Z) * 180 / MathF.PI, MathF.Asin(off.Y / off.Length()) * 180 / MathF.PI, 52);

        static Vector3 On(Vector3 place) => ClimbsOnWay.OnHer(new(place.X, place.Z)) is var flat ? new(flat.X, place.Y, flat.Y) : default;
    }

    /// <summary>From below, straight up against the sky; and past the rider's face with the ground far below while she hangs still at the top.</summary>
    private static readonly RideView[] s_break =
    [
        new(0, 1.2, DragonNumbers.Turns, -1 * Made, 29 * Made, 75, -20, 56), new(2.6, 1.3, s_rider, 0.2f, 5, 160, 34, 52), Follows with { At = 4.4, Blend = 1.3 },
    ];
    /// <summary>From below while she rises for the last time; when she glides, her head and the rider's, slowly nearer, for she looks back: over her left shoulder, so from her right, or her head
    /// would hide the rider. Then back behind her.</summary>
    private static readonly RideView[] s_end =
    [
        new(0, 1.6, DragonNumbers.Turns, 0, 30 * Made, -70, -14, 54), new(3.9, 2, s_heads, 0.3f, 9 * Made, -48, 9, 48), new(6.2, 3, s_heads, 0.3f, 6 * Made, -36, 7, 44), Follows with { At = 9.5, Blend = 1.8 },
    ];
    /// <summary>A second of the fall, from near by, and then the player's own view.</summary>
    private static readonly RideView[] s_falls = [new(0, 0.25, Vector3.Zero, 1.3f, 7, 0, 0, 60) { OfRider = true }];
    internal const double FallsFor = 1.6, FallsBack = 0.9;

    /// <summary>On one's own she goes where they look, so they turn it themselves.</summary>
    internal static readonly RideView Steers = Follows with { Blend = 1.2, Turns = true };

    /// <summary>The views of a shot, one after the other.</summary>
    /// <param name="climb">How they get onto her from the ground. Whoever wants no film keeps their own view until they sit.</param>
    internal static IReadOnlyList<RideView> Of(RideShot shot, CinemaShots wanted, DragonClimb climb = default) => shot switch
    {
        RideShot.Opening when wanted != CinemaShots.None => s_opening,
        RideShot.Climbs => wanted != CinemaShots.None ? Climbs(climb) : [Follows with { At = climb.Sits }],
        RideShot.End when wanted != CinemaShots.None => s_end,
        RideShot.Break when wanted == CinemaShots.All => s_break,
        RideShot.Falls => s_falls,
        RideShot.Steers => [Steers with { At = climb.Sits }],
        _ => [Follows],
    };

    /// <summary>How the view goes along with her speed: it opens and falls back in a dive and a surge, and comes nearer when she stops. The pushes are for <see cref="RideAnswer"/>s.</summary>
    internal static readonly AirCamera Air = new(
        [new(8, -4 * Made, -5), new(18, -1.5 * Made, -2), new(26, 0, 0), new(38, 2.5 * Made, 8, 0.01), new(52, 5 * Made, 16, 0.03)],
        0.7, (0.12, 5, 0.9), (4, 6, 0.6), default, new(0.05, 0.6, 0.08, 0.5), default, new(-0.35, -0.8, 0.06, 0.6), default);
    /// <summary>For whoever gets sick of it.</summary>
    internal static readonly AirCamera Calm = new([new(8, -1.5 * Made, 0), new(26, 0, 0), new(52, 2 * Made, 5)], 1.2, (0.06, 2, 1), default, default, default, default, default, default);

    internal static AirCamera? Along(FlightFeel wanted) => wanted switch { FlightFeel.Full => Air, FlightFeel.Calm => Calm, _ => null };

    /// <summary>A view as Kiln takes it.</summary>
    internal static CameraProfile Profile(in RideView view, EntityId dragon, EntityId rider) => view.OfRider
        ? new CameraProfile(rider, view.Away, view.Round, view.Up)
        : view.Turns ? new CameraProfile(dragon, view.Away, view.Round, view.Up)
        : new CameraProfile(dragon, view.Away, view.Round, view.Up, CameraRotationMode.FollowHeading,
            Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, view.Side * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, view.Down * MathF.PI / 180)));
}

/// <summary>
/// The rider's camera from the seat to the end, one lease on it: each view goes over into the next. The lease ends by itself two minutes after its last change, so whatever happens
/// here the player gets their own camera back. A game that can't show it leaves the ride as it is.
/// </summary>
internal sealed class DragonRideCamera(ISaddlePresentationHost host, EntityId rider, EntityId dragon, CinemaShots wanted)
{
    internal const double RenewAfter = 60, RetrySeconds = 0.5, BackIn = 1;
    internal const int MostRetries = 6;
    /// <summary>Seconds in which the view goes over when its player changes what they want to feel of the flight.</summary>
    internal const double FeelsIn = 0.6;

    private Task<CameraResult>? _pending;
    private CameraLease _lease;
    private IReadOnlyList<RideView> _views = [];
    private RideView? _shown, _asked;
    private double _began, _sent, _again;
    private int _next, _retries;
    private bool _ends, _ending, _given;

    internal EntityId Dragon => dragon;
    /// <summary>How big she is, times what she is made as; and as how big she was shown last.</summary>
    internal float Size { get; set; } = 1;
    private float _shownAs = 1;

    /// <summary>The player's own view is on its way back, or there.</summary>
    internal bool Drained => (_ends || _given) && _lease.Value == 0 && _pending is null;
    internal bool ActiveOrPending => _lease.Value != 0 || _pending is not null;
    /// <summary>What the rider sees now, or sees next.</summary>
    internal RideView? View => _asked ?? _shown;

    internal void Shoot(RideShot shot, DragonClimb climb = default)
    {
        if (_ends || _given) return;
        (_views, _next, _began) = (DragonShots.Of(shot, wanted, climb), 0, host.NowSeconds());
        Tick();
    }

    /// <summary>It goes along with her speed; on a tamed one, which a player flies as they want, more than on a wild one's own course.</summary>
    private static bool Moves(in RideView view) => !view.Aims && (view.Turns || view.Shows(DragonShots.Follows));
    private static AirCamera? Along(in RideView view, FlightFeel feel) => view.Turns ? OwnCamera.Of(feel) : DragonShots.Along(feel);
    /// <summary>What its player wanted of that when it was asked for.</summary>
    private FlightFeel? _felt;
    private readonly List<(double At, AirKick Kick)> _pushes = [];

    /// <summary>A push goes through the view, so many seconds from now, if its player wants such; and a part of it for a small cause.</summary>
    internal void Push(AirPush push, double after = 0, double share = 1)
    {
        if (OwnCamera.Of(host.FlightFeelOf(rider))?.Of(push) is { } kick && kick != default)
            _pushes.Add((host.NowSeconds() + after, kick.Of(share)));
    }

    /// <summary>Where it hangs from now on, until it hears of it again (<see cref="AirHang"/>).</summary>
    internal void Hangs(in AirHung at)
    {
        if (OwnCamera.Of(host.FlightFeelOf(rider))?.Hangs is { Every: > 0 } hangs) _pushes.Add((host.NowSeconds(), hangs.Of(at)));
    }

    /// <summary>The air knocks against her: so much of a whole knock to the right and up.</summary>
    internal void Knocks(double side, double up)
    {
        if (OwnCamera.Of(host.FlightFeelOf(rider))?.Knock is { } knock && knock != default) _pushes.Add((host.NowSeconds(), knock with { Up = knock.Up * up, Side = knock.Up * side }));
    }

    /// <summary>The look of whoever flies their own is for her fire from now on; or for her way again.</summary>
    internal void Aims(bool aims)
    {
        if (_ends || _given) return;
        (_views, _next, _began) = ([aims ? OwnCamera.Aims : DragonShots.Steers with { Blend = OwnCamera.AimsBack }], 0, host.NowSeconds());
        if (aims) Stills();
        Tick();
    }

    /// <summary>Pulls the rider's view farther back and higher for a dive strike and crater, then blends back on the rim.</summary>
    internal void Dives(bool dives)
    {
        if (_ends || _given) return;
        (_views, _next, _began) = ([dives ? OwnCamera.Dive : DragonShots.Steers with { Blend = OwnCamera.DiveBack }], 0, host.NowSeconds());
        if (dives) Stills();
        Tick();
    }

    /// <summary>
    /// What they aim at is in the middle of their picture (<see cref="OwnAiming"/>), and that reckons with a view nothing pushes. What was sent before goes on in it for up to three seconds, metres beside: so it is
    /// taken out again, as quickly as the view goes over to the fire.
    /// </summary>
    private void Stills()
    {
        var now = host.NowSeconds();
        _pushes.Clear();
        if (_lease.Value != 0 && !_ending)
            foreach (var (at, kick) in _runs.OrderByDescending(r => r.Kick.Far))
                if (kick.Against(now - at, OwnCamera.Aims.Blend) is { Far: > StillsFrom } against) host.PushCamera(_lease, against);
        _runs.Clear();
    }

    /// <summary>Metres of a push that nobody misses the mark by.</summary>
    private const double StillsFrom = 0.1;
    /// <summary>Those that go through the view now, and when each was sent.</summary>
    private readonly List<(double At, AirKick Kick)> _runs = [];

    /// <summary>One that comes while the view isn't theirs is over.</summary>
    private void Pushes(double now)
    {
        _runs.RemoveAll(r => now >= r.At + r.Kick.Rises + r.Kick.Falls);
        for (var i = _pushes.Count - 1; i >= 0; i--)
        {
            if (now < _pushes[i].At) continue;
            if (_lease.Value != 0 && !_ends && !_ending)
            {
                host.PushCamera(_lease, _pushes[i].Kick);
                _runs.Add((now, _pushes[i].Kick));
            }
            _pushes.RemoveAt(i);
        }
    }

    /// <summary>The picture answers a key: she jerks away under a right one, and a wrong one throws the rider about.</summary>
    internal void Feels(RideAnswer answer)
    {
        if (_lease.Value == 0 || _ending || DragonShots.Along(host.FlightFeelOf(rider)) is not { } along) return;
        var kick = answer == RideAnswer.Right ? along.Boost : along.Hit;
        if (kick != default) host.PushCamera(_lease, kick);
    }

    internal void Tick()
    {
        var now = host.NowSeconds();
        Pushes(now);
        if (_pending is { } pending)
        {
            if (!pending.IsCompleted) return;
            _pending = null;
            Take(pending, now);
        }
        if (_ends)
        {
            if (_lease.Value == 0 || now < _again) return;
            if (host.CanManageCamera()) (_ending, _pending) = (true, Asked(() => host.EndCamera(_lease)));
            else EndsAgain(now, "nobody can be asked");
            return;
        }
        if (_given || now < _again) return;
        // The latest view that is due: after a slow answer those before it are over.
        RideView? due = null;
        while (_next < _views.Count && now - _began >= _views[_next].At) due = _views[_next++];
        if (due is null && _asked is { } missed) due = missed;
        else if (due is null && _shown is { } same && _lease.Value != 0 && now - _sent > RenewAfter) due = same with { Blend = 0 };
        // They have changed what they want to feel of it, or she is bigger or smaller.
        else if (due is null && _shown is { } other && _lease.Value != 0 && (_shownAs != Size || Moves(other) && _felt != host.FlightFeelOf(rider))) due = other with { Blend = FeelsIn };
        else if (due is { } view && _shown is { } shown && _lease.Value != 0 && view.Shows(shown)) return;
        if (due is not { } goes) return;
        _asked = goes;
        if (_lease.Value == 0 && !host.CanAcquireRemoteCamera(rider))
        {
            Again(now, "this game's camera can't be asked");
            return;
        }
        if (_lease.Value != 0 && !host.CanManageCamera()) return;
        var asks = Asks(goes);
        _sent = now;
        _pending = Asked(() => _lease.Value == 0 ? host.SetCamera(rider, asks) : host.UpdateCamera(_lease, asks));
    }

    /// <summary>What can't even be asked was refused: a camera ends no ride.</summary>
    private static Task<CameraResult> Asked(Func<Task<CameraResult>> asks)
    {
        try { return asks(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return Task.FromException<CameraResult>(e); }
    }

    private CameraOverride Asks(in RideView view)
    {
        _shownAs = Size;
        var profile = host.OutOfRock(DragonShots.Profile(view.Of(Size), dragon, rider));
        // Only behind her: a shot from the side stands still beside her.
        _felt = Moves(view) ? host.FlightFeelOf(rider) : null;
        if (_felt is { } feel) profile = host.Follows(profile, Along(view, feel));
        var falls = view.OfRider;
        return new CameraOverride(Profile: profile, Lens: new CameraLens(view.Opens), Duration: falls ? TimeSpan.FromSeconds(DragonShots.FallsFor + DragonShots.FallsBack) : SaddleCamera.Duration,
            Blend: new CameraBlend(Time(view.Blend), Time(falls ? DragonShots.FallsBack : BackIn)), InputPolicy: CameraInputPolicy.VisualOnly);
    }

    private void Take(Task<CameraResult> pending, double now)
    {
        var result = pending.IsCompletedSuccessfully ? pending.Result : null;
        if (_ending)
        {
            _ending = false;
            if (result is { Ok: true } || Gone(result?.ReasonCode)) _lease = default;
            else EndsAgain(now, Why(pending, result));
            return;
        }
        if (result is { Ok: true })
        {
            (_lease, _shown, _asked, _retries) = (result.Lease, _asked, null, 0);
            // That one is all blend and over by itself.
            if (_shown is { OfRider: true }) (_given, _lease) = (true, default);
            return;
        }
        // The player may see it all the same, when only the answer was lost: then it has to be ended like any other.
        if (result is { MayHaveApplied: true, Lease.Value: not 0 }) _lease = result.Lease;
        else if (Gone(result?.ReasonCode)) _lease = default;
        Again(now, Why(pending, result));
    }

    /// <summary>There is no such lease any more, or nobody who could see it.</summary>
    private static bool Gone(CameraReason? reason) => reason is CameraReason.UnknownLease or CameraReason.PeerUnavailable or CameraReason.TargetUnavailable;

    private static string Why(Task<CameraResult> asked, CameraResult? result) => result is null ? asked.Exception?.GetBaseException().Message ?? "cancelled" : $"{result.ReasonCode} {result.Reason}";

    /// <summary>The end was refused. A lease lasts up to two minutes more, and so long nobody may be left looking at a dragon that is gone: it is asked for again.</summary>
    private void EndsAgain(double now, string why)
    {
        _again = now + RetrySeconds;
        if (++_retries < MostRetries) return;
        host.Info($"The camera of {rider} at the end of the ride: {why}. It ends by itself.");
        _lease = default;
    }

    private void Again(double now, string why)
    {
        _again = now + RetrySeconds;
        if (++_retries < MostRetries) return;
        // The ride goes on in the player's own view.
        if (_retries == MostRetries) host.Info($"The camera of {rider} doesn't show the ride: {why}");
        (_asked, _retries) = (null, 0);
        if (_lease.Value == 0) _views = [];
    }

    /// <summary>The player's own view comes back.</summary>
    internal void Stop()
    {
        if (_ends) return;
        (_ends, _asked, _again, _retries) = (true, null, 0, 0);
        if (_lease.Value != 0 && _pending is { IsCompleted: false } late)
        {
            // The end calls off the change that is on its way, and nobody waits for its answer: there may be no other step, when the server stops or the mod goes.
            _pending = null;
            _ = Forget(late);
        }
        Tick();
    }

    private static async Task Forget(Task<CameraResult> late) => await ((Task)late).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

    private static TimeSpan Time(double seconds) => TimeSpan.FromMilliseconds(Math.Round(1000 * seconds));
}
