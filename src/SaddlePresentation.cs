// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a rider sees of the ride on themselves: pose and camera. It ends whole, whatever ended the ride.</summary>
internal interface ISaddleView
{
    EntityId Rider { get; }
    /// <summary>Stopped, and the player has their own camera back.</summary>
    bool Drained { get; }
    bool CameraActiveOrPending { get; }
    void Tick(SaddleTick tick, HorseGait gait, RiderAct act, bool cameraBlocked, RideMotion? ground = null);
    /// <summary>A clip that takes the rider up or down, over whatever the horse does; null once they sit.</summary>
    void Move(string? clip);
    /// <summary>The rider's pose while the horse flies; null on the ground.</summary>
    void Fly(string? pose);
    /// <summary>Where one that crawls over rock is in this step, on its feet too: how far back the view is and how far down it looks goes by that (<see cref="CrawlView"/>).</summary>
    void Crawls(in CrawlSeen seen, CrawlAhead way) { }
    /// <summary>What only this animal does has a pose of its own (<see cref="RiderPose.Own"/>); null: it goes as any other.</summary>
    void Through(string? pose);
    /// <summary>Whether there is a saddle under them (<see cref="RiderPose.Unsaddled"/>).</summary>
    void Unsaddled(bool bare);
    /// <summary>Their body is in a clip made on the bare back, which holds it that much lower by itself: their place is that of the saddle then (<see cref="MountTimes.Bare"/>).</summary>
    bool OnBareBack { get; }
    /// <summary>What begins in the back in the step that comes (<see cref="RiderPose.Beat"/>).</summary>
    void Beats(Beat beat);
    /// <summary>What the rider does on a horse that bucks, in every step of it; null on any other.</summary>
    void Sway(BarePose? pose);
    /// <summary>A blow goes through the rider's view, so many seconds from now: 0 for none, 1 for the hardest.</summary>
    void Jolt(double hard, double after);
    /// <summary>A blow of their own lands: a small jolt, 0 to 1 for how heavy it is.</summary>
    void Meets(double heavy);
    /// <summary>A stroke of the wings, a take-off or a landing: a small push, as much of it as they want (<see cref="AirCamera"/>).</summary>
    void Push(AirPush push, double after);
    /// <summary>The rider gets off: their own view comes back while they do.</summary>
    void GiveCameraBack();
    void Stop();
}

internal interface ISaddlePresentationHost
{
    EntityTransform? BodyTransform(EntityId body);
    bool IsPoseLive(string name);
    /// <param name="rider">Whose.</param>
    /// <param name="name">The pose.</param>
    /// <param name="startsIn">For one of <see cref="WildPoses"/>: seconds until it begins, less than 0 for so long ago. The others begin when they are seen.</param>
    (IPoseHandle? Lease, string? Reason) RequestPose(EntityId rider, string name, double startsIn);
    void SetPoseInput(IPoseHandle lease, string input, float value);
    void ReleasePose(IPoseHandle lease);
    bool CanAcquireRemoteCamera(EntityId rider);
    bool CanManageCamera();
    /// <summary>This view as the game can show it: it comes nearer where the ground, rock or a building is in its way. Whoever looks up from the saddle would have it in the ground.</summary>
    CameraProfile OutOfRock(CameraProfile view);
    /// <summary>How this player's game turns a view further than they look.</summary>
    ViewTurns TurnsOf(EntityId rider) => default;
    /// <summary>Where they look by themselves, in degrees round and down, and whether a menu fills their screen; null: nobody knows.</summary>
    (double Yaw, double Pitch, bool Menu)? ViewOf(EntityId rider) => null;
    Task<CameraResult> SetCamera(EntityId rider, CameraOverride view);
    Task<CameraResult> UpdateCamera(CameraLease lease, CameraOverride view);
    Task<CameraResult> EndCamera(CameraLease lease);
    /// <summary>What this player wants to feel of a flight.</summary>
    FlightFeel FlightFeelOf(EntityId rider);
    RideFeel RideFeelOf(EntityId rider) => FlightFeels.RideOf(rider);
    /// <summary>The view goes along with the speed by itself as <paramref name="view"/> says. Null keeps it steady.</summary>
    CameraProfile Follows(CameraProfile air, AirCamera? view);
    void PushCamera(CameraLease lease, in AirKick kick);
    /// <summary>What they do with a ranged weapon in this step, and which way they look from this horse.</summary>
    AimNow AimOf(EntityId rider, EntityId horse, in MountBody body);
    /// <summary>There is room for them to stand up; without it the game lets nobody aim.</summary>
    bool HasRoom(EntityId rider);
    /// <summary>They are in the middle of a swing, which a change of the legs would end.</summary>
    bool Swings(EntityId rider);
    /// <summary>Since when their body has been in the state it is in, without anything of the game's in between; the clock is the host's own. Null: it isn't in one of ours, or nobody knows.</summary>
    double? SitsSince(EntityId rider);
    /// <summary>What their body shows from now on, whatever they aim with (<see cref="SaddleAim"/>).</summary>
    void Shows(EntityId rider, in AimShown shown);
    double NowSeconds();
    void Info(string message);
    void Warn(string message);
}

internal sealed class SaddlePresentation : ISaddleView
{
    private readonly ISaddlePresentationHost _host;
    private readonly RiderPose _pose;
    private readonly RideSnapshot _ride;
    private readonly Mount _mount;
    private readonly MountBody _body, _bareBody;
    private SaddleCamera _camera;
    private readonly AimSeat _aim = new();
    private readonly QuietSeat _quiet;
    private readonly AimWatch _watch = new();
    private readonly EntityId _horse;
    private AimShown _shown;
    private bool _stopped;

    internal SaddlePresentation(RideSnapshot ride, Mount mount, ISaddlePresentationHost host, string? climb = null, double seconds = 0, bool cameraBlocked = false, bool bare = false)
    {
        (Rider, _horse, _ride, _mount, _host) = (ride.Rider, ride.Id.Body, ride, mount, host);
        (_body, _bareBody) = (MountBody.Of(mount), MountBody.Of(mount, bare: true));
        _quiet = new QuietSeat(mount.Rider);
        _pose = new RiderPose(host, ride.Rider, mount) { Moving = climb, Unsaddled = bare };
        _pose.Update(0, HorseGait.Standing, RiderAct.None);
        _camera = new SaddleCamera(ride, mount, host, seconds, cameraBlocked);
    }

    public EntityId Rider { get; }
    public bool Drained => _stopped && _camera.Drained;
    public bool CameraActiveOrPending => _camera.ActiveOrPending;
    internal RiderPose Pose => _pose;
    internal SaddleCamera Camera => _camera;

    public void Tick(SaddleTick tick, HorseGait gait, RiderAct act, bool cameraBlocked, RideMotion? ground = null)
    {
        if (_stopped)
        {
            _camera.Tick(cameraBlocked);
            return;
        }
        _pose.Update(tick.DeltaSeconds, gait, act);
        var now = _host.AimOf(Rider, _horse, _pose.Unsaddled ? _bareBody : _body);
        // Nobody aims from the back of a horse that bucks.
        if (_pose.Moving is null && _pose.Bare is null)
        {
            // With a quiet seat of their own beside the clip the weapon goes up at any moment, as on one that stands.
            var sits = RiderPose.Rests(_pose.Current) || _mount.Rider.QuietOf(_pose.Current) is not null;
            _aim.Step(new AimStep(tick.DeltaSeconds, sits ? RiderPose.Sit : _pose.Current, now.Aims || now.Arms.Swing() ? now.Arms : AimArms.None, now.Aside, now.Up));
            Note(_watch.Step(tick.DeltaSeconds, now, () => _host.HasRoom(Rider)));
            // The seats for aiming have the shape of a horse's back. On an animal of another shape they have some of their own, and where one is missing they stay in the riding clip and the weapon lies over that.
            var rides = _pose.Name;
            var seat = _mount.Rider.Shared ? _aim.Body : _quiet.Step(_pose.Current, _aim.Held is not null) ?? (_aim.Body is null ? null : rides);
            _pose.Quiet = _quiet.Beside;
            Show(new AimShown(rides, seat, _aim.Held, _aim.Turned, now.Arms.Swing() ? now.Arms : AimArms.None, _pose.Again));
        }
        else Rises(_pose.Bare is null ? "they got off" : "the horse bucks");
        // Their view went back when they got off, but the seat didn't let go of them and they sit again.
        if (_pose.Moving is null && _camera.Drained) _camera = new SaddleCamera(_ride, _mount, _host, 0, cameraBlocked);
        if (_camera.Flies) _camera.Wanted = _host.FlightFeelOf(Rider);
        _camera.Tick(cameraBlocked, now.Aims, ground, gait, tick.DeltaSeconds);
    }

    private void Show(in AimShown shown)
    {
        if (shown == _shown) return;
        _host.Shows(Rider, _shown = shown);
    }

    /// <summary>Their body is the game's own from here on.</summary>
    private void Rises(string why)
    {
        Note(_watch.Ends(why));
        _quiet.Leaves();
        _pose.Quiet = false;
        Show(default);
    }

    private void Note(string? line)
    {
        if (line is not null) _host.Info($"{Rider} in the saddle: their aim {line}.");
    }

    public void Move(string? clip) => _pose.Moving = clip;
    public void Through(string? pose) => _pose.Own = pose;
    public void Unsaddled(bool bare) => _pose.Unsaddled = bare;
    // Whoever aims is in the seat for that, which was made in a saddle.
    public bool OnBareBack => _shown.Seat is null && WildPoses.Is(_pose.Current);
    public void Beats(Beat beat) => _pose.Beat = beat;
    public void Crawls(in CrawlSeen seen, CrawlAhead way) => _camera.Crawls(seen, way);
    public void Fly(string? pose) => (_pose.Air, _camera.Flies) = (pose, pose is not null);
    public void Sway(BarePose? pose) => _pose.Bare = pose;
    public void Jolt(double hard, double after) => _camera.Jolt(hard, after);
    public void Meets(double heavy) => _camera.Meets(heavy);
    public void Push(AirPush push, double after) => _camera.Push(push, after);
    public void GiveCameraBack() => _camera.Stop();

    public void Stop()
    {
        if (_stopped) return;
        _stopped = true;
        Rises("the ride ended");
        _pose.Release();
        _camera.Stop();
    }
}

internal sealed class LiveSaddlePresentationHost(Logger log) : ISaddlePresentationHost
{
    private sealed class LivePoseHandle(AnimationLease lease) : IPoseHandle
    {
        internal AnimationLease Lease { get; } = lease;
        public AnimationPlaybackStatus Status => Lease.Status;
    }

    public EntityTransform? BodyTransform(EntityId body) => World.Available ? World.Transform(body) : null;

    public bool IsPoseLive(string name) =>
        PlayerAnimStates.Find(SaddlePolicy.ModId, RiderClips.StateFor(name)) is { Kind: PlayerAnimStateKind.Pose, Status: PlayerAnimStateStatus.Live } && RiderRoom.Shows(name);

    public (IPoseHandle? Lease, string? Reason) RequestPose(EntityId rider, string name, double startsIn)
    {
        // In a state that others share it would be somebody else's, where the graph can't be told whose.
        if (!RiderRoom.Shows(name)) return (null, "the numbers of a pose are off on this game");
        var result = WildPoses.Request(rider, name, startsIn);
        if (!result.Ok || result.Lease is not { } lease) return (null, result.Reason);
        RiderRoom.Say(lease, name);
        return (new LivePoseHandle(lease), null);
    }

    public void SetPoseInput(IPoseHandle lease, string input, float value)
    {
        if (lease is LivePoseHandle live) WildPoses.Set(live.Lease, input, value);
    }

    public void ReleasePose(IPoseHandle lease)
    {
        if (lease is LivePoseHandle live) ActorAnimations.Release(live.Lease);
    }

    private static bool RemoteCamera =>
        Capabilities.Is("camera.service") && Capabilities.Is("camera.server") && Capabilities.Is("camera.remote");

    public bool CanAcquireRemoteCamera(EntityId rider) =>
        RemoteCamera && Kiln.Camera.GetCapabilities(CameraEndpoint.Remote, rider).HasFlag(CameraCapability.LocalProfile);

    public bool CanManageCamera() => Capabilities.Is("camera.service");

    public ViewTurns TurnsOf(EntityId rider) => RemoteCamera ? ViewHelp.Of(Kiln.Camera.GetCapabilities(CameraEndpoint.Remote, rider)) : default;

    public (double Yaw, double Pitch, bool Menu)? ViewOf(EntityId rider)
    {
        if (!PlayerStates.Available || PlayerStates.InputSessionOf(rider) is not { } session ||
            PlayerStates.InputOf(session) is not { Status: PlayerInputStatus.Fresh } keys || !(keys.Look.LengthSquared() > 0.5f)) return null;
        var look = Vector3.Normalize(keys.Look);
        return (Math.Atan2(look.X, look.Z) * 180 / Math.PI, -Math.Asin(Math.Clamp(look.Y, -1, 1)) * 180 / Math.PI, PlayerStates.Read(rider) is { } now && now.Is(PlayerStateId.InFullScreenUi));
    }

    // An older Kiln takes no request that asks for it.
    public CameraProfile OutOfRock(CameraProfile view) => Enum.IsDefined(CameraCollisionPolicy.Closer) ? view with { Collision = CameraCollisionPolicy.Closer } : view;

    // Kiln up to 33.29 refuses a first request whose view goes by her speed, leads or tilts ("the camera transport refused the request"), but takes the same as a change.
    public Task<CameraResult> SetCamera(EntityId rider, CameraOverride view) =>
        !RemoteCamera ? Unavailable(default)
        : LiveAirCamera.Follows && LiveAirCamera.Plain(view) is { } plain ? FirstPlain(Kiln.Camera.Set(rider, plain), lease => UpdateCamera(lease, view))
        : Kiln.Camera.Set(rider, view);

    /// <summary>The plain view first, and the whole one as soon as it is there. If only the second is refused, the plain one stays: its lease mustn't get lost.</summary>
    internal static async Task<CameraResult> FirstPlain(Task<CameraResult> plain, Func<CameraLease, Task<CameraResult>> whole)
    {
        var there = await plain;
        if (!there.Ok) return there;
        try { return await whole(there.Lease) is { Ok: true } all ? all : there; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or OperationCanceledException) { return there; }
    }

    public Task<CameraResult> UpdateCamera(CameraLease lease, CameraOverride view) =>
        Capabilities.Is("camera.service") ? Kiln.Camera.Update(lease, view, CameraUpdateTiming.Restart) : Unavailable(lease);

    public Task<CameraResult> EndCamera(CameraLease lease) =>
        Capabilities.Is("camera.service") ? Kiln.Camera.End(lease) : Unavailable(lease);

    public FlightFeel FlightFeelOf(EntityId rider) => FlightFeels.Of(rider);

    public CameraProfile Follows(CameraProfile air, AirCamera? view)
    {
        if (view is not null && LiveAirCamera.Follows) return LiveAirCamera.Of(air, view);
        return air;
    }

    private bool _saidPush;
    /// <summary>One that doesn't come is only missed: nothing waits for it.</summary>
    public void PushCamera(CameraLease lease, in AirKick kick)
    {
        if (!LiveAirCamera.Pushes) return;
        string? why;
        try { why = LiveAirCamera.Push(lease, kick) is { Ok: false } no ? $"{no.ReasonCode} {no.Reason}" : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { why = e.Message; }
        if (why is null || _saidPush) return;
        _saidPush = true;
        log.Info($"A push of the rider's view didn't come: {why}");
    }

    private static Task<CameraResult> Unavailable(CameraLease lease) =>
        Task.FromResult(new CameraResult(false, "camera unavailable", CameraReason.ClientCapability, lease, 0, CameraCommitScope.None));

    public AimNow AimOf(EntityId rider, EntityId horse, in MountBody body)
    {
        if (!PlayerStates.Available || PlayerStates.Read(rider) is not { } now) return default;
        var aims = now.Is(PlayerStateId.RangedAim) || now.Is(PlayerStateId.RangedAimAndCharge) || now.Is(PlayerStateId.RangedFire) || now.Is(PlayerStateId.RangedFireEaseOut);
        var wants = now.Is(PlayerStateId.InputBlock) || now.Is(PlayerStateId.InputRangedCombatArm);
        var arms = SaddleAim.ArmsOf(rider);
        if (!aims && !wants && !arms.Swing()) return new(false, false, AimArms.None, 0, 0, 0, now.Health ?? 0);
        var (aside, up) = (0.0, 0.0);
        if ((aims || arms.Swing()) && PlayerStates.InputSessionOf(rider) is { } session && PlayerStates.InputOf(session) is { Status: PlayerInputStatus.Fresh } keys && keys.Look.LengthSquared() > 0.5f &&
            BodyTransform(horse) is { } under)
        {
            aside = Math.IEEERemainder(Math.Atan2(keys.Look.X, keys.Look.Z) * 180 / Math.PI - under.YawDegrees, 360);
            up = Math.Asin(Math.Clamp(keys.Look.Y, -1, 1)) * 180 / Math.PI;
            if (arms.Swing() && BodyTransform(rider) is { } seat) RiderReach.Sits(rider, seat, under.YawDegrees, aside, body.Scaled(SaddlePolicy.ResolveBodyScale(under)), now.Action?.Sequence ?? 0);
        }
        return new(wants, aims, arms, aside, up, PlayerStates.EquipmentOf(rider)?.Held.Id ?? 0, now.Health ?? 0);
    }

    public bool HasRoom(EntityId rider) => SaddleAim.HasRoom(rider);
    public bool Swings(EntityId rider) => SaddleAim.Swings(rider);
    public double? SitsSince(EntityId rider) => SaddleAim.SitsSince(rider);
    public void Shows(EntityId rider, in AimShown shown) => SaddleAim.Tell(rider, shown);

    public double NowSeconds() => Stopwatch.GetElapsedTime(0, Stopwatch.GetTimestamp()).TotalSeconds;

    public void Info(string message) => log.Info(message);
    public void Warn(string message) => log.Warn(message);
}
