// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="DragonCamera"/> asks of the player's own camera. Tests put their own in its place.</summary>
internal interface IOwnCamera
{
    Task<CameraResult> Set(CameraOverride view);
    Task<CameraResult> Update(CameraLease lease, CameraOverride view, CameraUpdateTiming timing);
    Task<CameraResult> End(CameraLease lease);
    void Kick(CameraLease lease, Vector3 metres, TimeSpan rises, TimeSpan falls);
    /// <summary>How the drawn camera is turned; null: nobody can tell.</summary>
    Quaternion? Looks();
    /// <summary>This game can hold a camera of its own behind the player.</summary>
    bool Follows { get; }
    /// <summary>How many degrees high the picture is; null: nobody can tell.</summary>
    double? Opens() => null;
}

/// <summary>
/// What a dragon does to this player's own view: the shake of her blows, and the room the camera gives her (<see cref="CameraRoom"/>). Kiln gives a mod one camera at a time,
/// so both are in one lease, and so is the film shot of her dive (<see cref="DiveShow"/>): neither ends it while another still wants it. Where the player looks and aims stays as it is. It holds the camera only as long as there is
/// something to show, and gives way to every other: whoever sits in a saddle has the server's view, which has a shake of its own.
/// </summary>
internal sealed class DragonCamera(IOwnCamera camera, Action<string> says)
{
    /// <summary>One lease lasts so long; what goes on longer begins it anew.</summary>
    internal const double Lasts = 2.5;
    /// <summary>Metres below which nobody sees it.</summary>
    private const double Least = 0.003;
    /// <summary>Seconds between two changes of how strong it is, and after a refusal; and a push that comes later than this after its blow is none.</summary>
    private const double Changes = 0.06, Rests = 0.5, Late = 0.15;
    private const double Rises = 0.055, Falls = 0.28;
    /// <summary>A knock that waits longer than this for the camera is none; and it goes and comes back in so many seconds, one that throws slower.</summary>
    private const double KnockWaits = 0.3, Knocks = 0.06, Returns = 0.32, ThrowsFor = 0.09, ReturnsThrown = 0.5;
    /// <summary>Seconds over which the view goes back to the game's own when the camera is given back: the last of the way there.</summary>
    private const double GivesBack = 0.25;

    private Task<CameraResult>? _pending;
    private CameraLease _lease;
    private bool _ends, _off, _noKnock, _noRoom, _thrown, _asksRoom, _again;
    private double _began, _told, _restsUntil, _shown, _metres, _hertz, _push, _pushUntil, _knockUntil, _holdUntil;
    private (float Distance, float Height)? _far, _shownFar;
    private Vector3 _knock;
    private uint _seed;
    /// <summary>The film: what is to be on the screen next, that one is there, and that it has to go.</summary>
    private CameraOverride? _film;
    private bool _films, _cuts, _returns;
    /// <summary>So many degrees wider than the game's own the picture is to be, and was last; and the game's own as that began.</summary>
    private double _wider, _shownWider;
    private double? _opens;

    /// <summary>The view is knocked the way a blow drives this player, once. <see cref="Step"/> gives it the camera it needs.</summary>
    /// <param name="way">In the world, one metre long; zero: down.</param>
    internal void Knock(double now, Vector3 way, double metres, bool thrown)
    {
        if (_off || _noKnock || metres <= 0) return;
        (_knock, _thrown, _knockUntil) = ((way.LengthSquared() > 0.01f ? way : -Vector3.UnitY) * (float)metres, thrown, now + KnockWaits);
    }

    /// <summary>How the view shakes from now on, and a push down once if <paramref name="down"/> isn't 0. Metres 0: it doesn't any more.</summary>
    internal void Shake(double now, double metres, double hertz, double down)
    {
        if (down > 0) (_push, _pushUntil) = (Math.Max(down, _push), now + Late);
        (_metres, _hertz) = (metres, hertz);
    }

    /// <summary>Where the camera is to stand from now on: so many metres from the player, so many above their feet; null: where the game's own does.</summary>
    internal void Stands((double Distance, double Height)? far) =>
        _far = far is { } at ? ((float)Math.Round(at.Distance, 2), (float)Math.Round(at.Height, 2)) : null;

    /// <summary>From now on this is their picture, and nothing shakes or pushes it.</summary>
    internal void Film(CameraOverride view)
    {
        if (_off) return;
        (_film, _films, _cuts) = (view, true, false);
    }

    /// <summary>And from now on what there would be without it, from one picture to the next.</summary>
    internal void FilmEnds()
    {
        if (!_films) return;
        (_film, _films, _cuts) = (null, false, true);
    }

    /// <summary>The film's picture is knocked once, in its own axes: x to its right, y up, z ahead. Nothing else of the fight does that to a film.</summary>
    internal void FilmKicks(Vector3 metres, double rises, double falls)
    {
        if (_off || _noKnock || !_films || _lease.Value == 0) return;
        try { camera.Kick(_lease, metres, Time(rises), Time(falls)); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            _noKnock = true;
            says($"A blow doesn't knock the view in this game: {e.Message}");
        }
    }

    /// <summary>It is there, or on its way. False once it was refused.</summary>
    internal bool Films => _films;

    /// <summary>The view of whoever stands at a harpoon, and that it is there; until when it is on its way there; and that this game can't.</summary>
    private CameraOverride? _sees;
    private bool _behind, _noSees, _entering;
    private double _comesUntil;
    /// <summary>The game hears of it, and says so, a little later than it is asked: so much longer it is left alone on its way.</summary>
    private const double Hears = 0.1;

    /// <summary>From now on this is the view, and her blows shake and knock it as any other, though never far: the harpoon is close beside it. Null: what there would be without it. Said at every step.</summary>
    internal void Sees(CameraOverride? view) => _sees = _off || _noSees || !camera.Follows ? null : view;

    /// <summary>The harpoon kicks as it shoots: in the view's own axes, x to its right, y up, z ahead.</summary>
    internal void Kicks(Vector3 metres, double rises, double falls)
    {
        if (_off || _noKnock || !_behind || _lease.Value == 0 || _ends) return;
        try { camera.Kick(_lease, metres, Time(rises), Time(falls)); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { NoKnock(e.Message); }
    }

    private void NoKnock(string why)
    {
        _noKnock = true;
        says($"A blow doesn't knock the view in this game: {why}");
    }

    /// <summary>The view behind a harpoon comes, goes along with how they turn it, and goes.</summary>
    /// <returns>It has the camera, or is about to.</returns>
    private bool Behind(double now)
    {
        if (_sees is null && !_behind) return false;
        if (_pending is not null) return true;
        if (_sees is not { Blend: { } blend } view)
        {
            _behind = false;
            if (_lease.Value == 0) return true;
            // Slowly back to their own, in the way the view behind it was asked for. The room beside her begins anew after that (LiveBreaths).
            _ends = true;
            _pending = camera.End(_lease);
            return true;
        }
        if (now < _restsUntil) return true;
        if (!_behind || _lease.Value == 0)
        {
            (_behind, _began, _comesUntil) = (true, now, now + blend.In.TotalSeconds + Hears);
            _pending = _lease.Value == 0 ? camera.Set(Shaken(view, now)) : camera.Update(_lease, Shaken(view, now), CameraUpdateTiming.Restart);
            _entering = true;
            return true;
        }
        // Every request begins the way there anew, from the picture that is on the screen, whatever is new in it. So on its way nothing is asked for, and later on only what has no way: there at once, and their mouse turns all of it.
        var ends = now - _began > view.Duration.TotalSeconds - 5;
        if (now < _comesUntil || !ends && !Shakes(now)) return true;
        if (ends) _began = now;
        _pending = camera.Update(_lease, Shaken(view with { Blend = blend with { In = TimeSpan.Zero } }, now), ends ? CameraUpdateTiming.Restart : CameraUpdateTiming.Preserve);
        return true;
    }

    /// <summary>Metres by which her blows shake the view that is there.</summary>
    private double Strong => _behind ? Math.Min(_metres, ChainNumbers.SeesShakes) : _metres;

    /// <summary>How strong it shakes has changed so much that it is seen.</summary>
    private bool Shakes(double now) => now - _told >= Changes && Math.Abs(Strong - _shown) > 0.1 * _shown + 0.002;

    private CameraOverride Shaken(CameraOverride view, double now)
    {
        (_told, _shown) = (now, Strong);
        return view with { Shake = new CameraShake((float)Strong, (float)_hertz, TimeSpan.Zero, _seed) };
    }

    /// <summary>The picture is so many degrees wider than the game's own from now on.</summary>
    internal void Widens(double degrees)
    {
        if (degrees > 0 && _wider <= 0) _opens = _lease.Value == 0 || _shownWider <= 0 ? camera.Opens() : _opens;
        _wider = Math.Max(degrees, 0);
    }

    /// <summary>Something is still to be done: <see cref="Step"/> is wanted.</summary>
    internal bool Busy => !_off && (_films || _cuts || _sees is not null || _behind || Widened > 0 || _lease.Value != 0 || _pending is not null || _far is not null || _metres >= Least || _knockUntil > 0);

    /// <summary>At every step of the player's game as long as something is <see cref="Busy"/>.</summary>
    internal void Step(double now)
    {
        if (_off) return;
        try { Goes(now); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (_returns)
            {
                // A refused replacement leaves the long film lease on screen.
                Stop();
                says($"The camera couldn't stand back after the film: {e.Message}");
            }
            else if (_films || _cuts)
            {
                (_film, _films, _cuts) = (null, false, _films && _lease.Value != 0);
                says($"No film shot of her dive in this game: {e.Message}");
            }
            else if (_sees is not null || _behind)
            {
                (_sees, _behind, _noSees) = (null, false, true);
                says($"No view behind a harpoon in this game: {e.Message}");
            }
            // Without the room the blows still shake: only that part is given up.
            else if (_asksRoom)
            {
                _noRoom = true;
                says($"The camera doesn't stand back near a dragon in this game: {e.Message}");
            }
            else
            {
                _off = true;
                says($"The view doesn't shake with a dragon's blows in this game: {e.Message}");
            }
        }
    }

    /// <summary>The camera is the player's own again: the mod goes, or something went wrong.</summary>
    internal void Stop()
    {
        // A local request can have reached the screen since the last Step.
        // If a film's first lease is still on its way, give it back on the first step that knows its number.
        var arriving = (_films || _cuts || _behind) && _lease.Value == 0 && _pending is { IsCompleted: false } ? _pending : null;
        if (arriving is null && !_ends && _pending is { IsCompletedSuccessfully: true } done)
        {
            var result = done.Result;
            if ((result.Ok || result.MayHaveApplied) && result.Lease.Value != 0) _lease = result.Lease;
        }
        if (_lease.Value != 0 && !_ends)
            try { _ = camera.End(_lease); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { says($"The camera wasn't given back at once: {e.Message}"); }
        (_lease, _pending, _ends) = (default, arriving, false);
        (_metres, _push, _knockUntil, _holdUntil, _far) = (0, 0, 0, 0, null);
        (_film, _films, _cuts, _returns, _wider) = (null, false, arriving is not null, false, 0);
        (_sees, _behind, _entering) = (null, false, false);
    }

    /// <summary>Less than a tenth of a degree nobody sees.</summary>
    private double Widened => _wider >= 0.1 && _opens is not null ? _wider : 0;

    private void Goes(double now)
    {
        _asksRoom = false;
        if (_pending is { IsCompleted: true } done)
        {
            _pending = null;
            Take(done, now);
        }
        if (_films || _cuts)
        {
            // What goes through the view while it isn't theirs is over by the time it is.
            (_push, _knockUntil) = (0, 0);
            if (_pending is not null) return;
            _behind = false;
            if (_films)
            {
                if (_film is not { } film) return;
                (_film, _began) = (null, now);
                _pending = _lease.Value == 0 ? camera.Set(film) : camera.Update(_lease, film, CameraUpdateTiming.Restart);
                return;
            }
            _cuts = false;
            if (_lease.Value == 0) return;
            _returns = true;
            _restsUntil = 0;
            if (Behind(now)) return;
            var back = _noRoom || !camera.Follows ? null : _far;
            if (_metres >= Least || back is not null || Widened > 0)
            {
                _began = now;
                _pending = camera.Update(_lease, Asks(back, now), CameraUpdateTiming.Restart);
            }
            else
            {
                _pending = camera.End(_lease);
                _ends = true;
            }
            return;
        }
        if (_push > 0 && _lease.Value != 0 && !_ends)
        {
            if (now <= _pushUntil) camera.Kick(_lease, new Vector3(0, -(float)(_behind ? Math.Min(_push, ChainNumbers.SeesShakes) : _push), 0), Time(Rises), Time(Falls));
            _push = 0;
        }
        if (_knockUntil > 0 && _lease.Value != 0 && !_ends)
        {
            if (now <= _knockUntil) Kicks(now);
            _knockUntil = 0;
        }
        if (Behind(now)) return;
        if (_pending is not null || now < _restsUntil) return;
        var far = _noRoom || !camera.Follows ? null : _far;
        var something = _metres >= Least || far is not null || Widened > 0;
        if (_lease.Value == 0)
        {
            if (!something && now > _knockUntil)
            {
                _knockUntil = 0;
                return;
            }
            (_seed, _began) = (_seed + 1, now);
            _pending = camera.Set(Asks(far, now));
        }
        // A knock ends with the camera it is on: it is let come back first.
        else if (!something && now > _pushUntil && now > _holdUntil && now > _knockUntil)
        {
            _ends = true;
            _pending = camera.End(_lease);
        }
        else if (now - _began > Lasts - 0.4)
        {
            _began = now;
            _pending = camera.Update(_lease, Asks(far, now), CameraUpdateTiming.Restart);
        }
        // Where it stands goes along at every step; how strong it shakes only as often as that is seen.
        else if (_again || far != _shownFar || Math.Abs(Widened - _shownWider) > 0.05 || Shakes(now))
            _pending = camera.Update(_lease, Asks(far, now), CameraUpdateTiming.Preserve);
    }

    private void Kicks(double now)
    {
        var (rises, falls) = _thrown ? (ThrowsFor, ReturnsThrown) : (Knocks, Returns);
        try
        {
            // The camera is pushed in its own axes: what drives them in the world is turned by how it looks.
            var push = camera.Looks() is { } turned ? Vector3.Transform(_knock, Quaternion.Conjugate(turned)) : new Vector3(0, -_knock.Length(), 0);
            if (_behind && push.Length() > ChainNumbers.SeesShakes) push = Vector3.Normalize(push) * (float)ChainNumbers.SeesShakes;
            camera.Kick(_lease, push, Time(rises), Time(falls));
            _holdUntil = now + rises + falls;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            // The shaking goes on without it.
            _noKnock = true;
            says($"A dragon's blow doesn't knock the view in this game: {e.Message}");
        }
    }

    /// <remarks>No blend in: a request that replaces another would begin it again each time, and the way there would stall. <see cref="CameraRoom"/> makes the way itself.</remarks>
    private CameraOverride Asks((float Distance, float Height)? far, double now)
    {
        (_told, _shown, _shownFar, _asksRoom, _again, _shownWider) = (now, _metres, far, far is not null, false, Widened);
        var profile = far is { } at
            ? new CameraProfile(EntityId.None, at.Distance, Vector3.Zero, at.Height, CameraRotationMode.FreeOrbit, Collision: CameraCollisionPolicy.Closer)
            : null;
        return new(Profile: profile, Lens: Widened > 0 && _opens is { } opens ? new CameraLens((float)Math.Clamp(opens + Widened, 1, 170)) : null, Shake: new CameraShake((float)_metres, (float)_hertz, TimeSpan.Zero, _seed), Duration: Time(Lasts), Priority: -10,
            Blend: new CameraBlend(TimeSpan.Zero, Time(GivesBack)));
    }

    private void Take(Task<CameraResult> done, double now)
    {
        var result = done.IsCompletedSuccessfully ? done.Result : null;
        if (_entering)
        {
            _entering = false;
            // A refused update leaves the previous fight view in place. Retry the whole entry,
            // even if the shake hasn't changed. A slow first frame starts its blend only when drawn.
            if (result is not { Ok: true }) _behind = false;
            else if (_sees?.Blend is { } blend) _comesUntil = Math.Max(_comesUntil, now + blend.In.TotalSeconds);
        }
        if (_returns)
        {
            _returns = false;
            if (result is not { Ok: true } && result?.ReasonCode != CameraReason.UnknownLease)
            {
                // No shake or follow view is worth keeping the film for. End it explicitly.
                _ends = false;
                Stop();
                return;
            }
        }
        if (_ends)
        {
            (_ends, _lease) = (false, default);
            return;
        }
        if (result is { Ok: true })
        {
            _lease = result.Lease;
            return;
        }
        if (_films)
        {
            // Their own view stays, and the dive is seen from below. What was asked for may be there all the same: then it has to go.
            (_film, _films, _cuts) = (null, false, _lease.Value != 0 || result is { MayHaveApplied: true });
            says($"No film shot of her dive: {(result is null ? done.Exception?.GetBaseException().Message ?? "cancelled" : $"{result.ReasonCode} {result.Reason}")}");
        }
        // Refused: somebody else has the camera, or a lease ended by itself. It is asked for again in a moment, also if nothing else changes by then.
        (_restsUntil, _again) = (now + Rests, true);
        // A refused change keeps the lease there is. Only an unknown one is over.
        if (_lease.Value != 0 && result is { MayHaveApplied: false } && result.ReasonCode != CameraReason.UnknownLease) return;
        _lease = default;
        if (result is { MayHaveApplied: true } && result.Lease.Value != 0)
        {
            (_ends, _lease) = (true, result.Lease);
            _pending = camera.End(_lease);
        }
    }

    private static TimeSpan Time(double seconds) => TimeSpan.FromMilliseconds(Math.Round(1000 * seconds));
}

/// <summary>The running game, for <see cref="DragonCamera"/>.</summary>
internal sealed class LiveOwnCamera : IOwnCamera
{
    public Task<CameraResult> Set(CameraOverride view) => Camera.SetLocal(view);
    public Task<CameraResult> Update(CameraLease lease, CameraOverride view, CameraUpdateTiming timing) => Camera.Update(lease, view, timing);
    public Task<CameraResult> End(CameraLease lease) => Camera.End(lease);
    public void Kick(CameraLease lease, Vector3 metres, TimeSpan rises, TimeSpan falls) => Camera.Kick(lease, metres, rises, falls);
    public Quaternion? Looks() => Capabilities.Is("camera.rendered_snapshot") && Camera.GetVisual() is { Ok: true, Snapshot: { } picture } ? picture.Pose.Rotation : null;
    public bool Follows => Capabilities.Is("camera.local_profile");
    public double? Opens() => Capabilities.Is("camera.local_fov") && Capabilities.Is("camera.rendered_snapshot") && Camera.GetVisual() is { Ok: true, Snapshot: { } picture } ? picture.FieldOfViewDegrees : null;
}
