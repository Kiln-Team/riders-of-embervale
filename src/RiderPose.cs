// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the horse does under its rider for a moment, over its gait; left and right: the gait goes round a turn.</summary>
internal enum RiderAct { None, Rear, Kick, Jump, Leap, Land, LandRunning, Brake, BrakeShort, OffLead, LandRunningOff, Left, Right, Tread }

internal interface IPoseHandle
{
    AnimationPlaybackStatus Status { get; }
}

/// <summary>The rider's seat for each gait: which of our clips the player's body holds, and one clean change from one to the next.</summary>
/// <param name="mount">What they sit on; null: the first animal.</param>
internal sealed class RiderPose(ISaddlePresentationHost host, EntityId rider, Mount? mount = null)
{
    internal const string Sit = "saddle", Walk = "saddle_walk", Trot = "saddle_trot", Canter = "saddle_canter", Gallop = "saddle_gallop",
        Rear = "saddle_rear", Kick = "saddle_kick", Jump = "saddle_jump", Leap = "saddle_leap", Land = "saddle_land",
        LandRunning = "saddle_land_run", Brake = "saddle_stop", BrakeShort = "saddle_stop_short",
        CanterOff = "saddle_canter_off", GallopOff = "saddle_gallop_off", LandRunningOff = "saddle_land_run_off",
        Swim = "saddle_swim", Tread = "saddle_tread";
    /// <summary>A gait's pose in a turn is its own with this behind it. In a canter and a gallop the horse is on the inner lead.</summary>
    internal const string ToTheLeft = "_left", ToTheRight = "_right";
    private const string OnTheSpot = "saddle_turn";
    internal const double SwitchSeconds = 0.15;
    internal const double RetrySeconds = 1.0;

    /// <summary>The clips on the player's skeleton (models/rider-clips.glb, cooked), by the GUID art/make_rider_pose.py gives them: those that animals with a horse's back share.</summary>
    internal static IReadOnlyList<(string Name, string Clip)> Clips => [.. Of(mount => mount.Rider.Shared).Select(one => (one.Name, one.On.ClipOf(one.Name)))];
    /// <summary>And those of all others, each under its whole name (<see cref="RiderClips.Full"/>).</summary>
    internal static IReadOnlyList<(string Name, string Clip)> Others => [.. Of(mount => !mount.Rider.Shared).Select(one => (one.On.Full(one.Name), one.On.ClipOf(one.Name)))];

    private static IEnumerable<(RiderClips On, string Name)> Of(Func<Mount, bool> which) =>
        Mounts.All.Where(which).SelectMany(mount => mount.Rider.Names.Select(name => (On: mount.Rider, Name: name))).DistinctBy(one => one.On.Full(one.Name));

    private readonly RiderClips _clips = (mount ?? Mounts.Default).Rider;
    private IPoseHandle? _pose;
    /// <summary>Seconds until a pose that was refused is asked for again; and until the last change is done, which only an answer to a key doesn't wait for.</summary>
    private double _wait, _changes;
    private double _asked, _moves;
    private string? _moved;
    private string _asks = Sit;
    private bool _late;
    private readonly HashSet<string> _refused = [];

    internal string Current { get; private set; } = Sit;
    internal bool Held => _pose is not null;
    /// <summary>The clip that takes the rider up or down right now, over every other pose. The player's own place moves with it (<see cref="IPlaceWay"/>).</summary>
    internal string? Moving { get; set; }
    /// <summary>The pose in the air (<see cref="AirLooks.Seat"/>), over that of any gait; null on the ground.</summary>
    internal string? Air { get; set; }
    /// <summary>How they sit through what only this animal does (<see cref="RiderClips.Through"/>), over that of any gait; null: it does nothing of the kind, or there is no clip for it.</summary>
    internal string? Own { get; set; }
    /// <summary>What they do on a wild horse that bucks, over that of any gait; null on any other.</summary>
    internal BarePose? Bare { get; set; }
    /// <summary>There is no saddle under them on an animal of somebody's own. Up onto its back and in the air they have clips made on it (<see cref="WildPoses"/>); in any other they are where a saddle would be, and it
    /// is their place that is lower then (<see cref="MountTimes.Bare"/>).</summary>
    internal bool Unsaddled { get; set; }
    /// <summary>What begins in the back in this step (<see cref="HorseLegs.Beat"/>).</summary>
    internal Beat Beat { get; set; }
    /// <summary>Another number each time the pose they are in is asked for once more, to begin again.</summary>
    internal byte Again { get; private set; }
    /// <summary>In the gaits that lie in one state nothing begins anew under the rider, so once they are beside the stride of the back they would stay there until it stands: after a blow that threw them about, when
    /// the back alone began again. So their clip begins once more as the back begins a stride, one like the other.</summary>
    private bool _beside, _enters;
    /// <summary>Since when their body is in that state, as far as it was looked at, and seconds since it was asked for.</summary>
    private double? _sits;
    private double _comes;
    /// <summary>Seconds in which their body goes into a pose they are given, if nothing of the game's is in the way.</summary>
    internal const double Comes = 0.2;
    /// <summary>They sit with a quiet back and quiet arms, for a weapon they hold up, in a clip that lies beside that of the ride (<see cref="QuietSeat.Beside"/>).</summary>
    internal bool Quiet
    {
        get => _isQuiet;
        set
        {
            _isQuiet = value;
            Mixes();
        }
    }
    private bool _isQuiet;
    /// <summary>Where the pose lies that they are in, as its lease was told.</summary>
    private RiderClips.Place? _told;
    // The numbers the graph was told last: which way over they came by stays until the next one (RiderRoom.Says).
    private PoseSays _says;

    internal static void Define(BootContext boot, Logger log)
    {
        // Those of the other animals share their places on the graph (RiderRoom).
        foreach (var (on, one) in Of(mount => mount.Rider.Shared))
        {
            var (name, clip) = (on.Full(one), on.ClipOf(one));
            var result = (AirLooks.IsSeat(one) ? on.AirBlendIn : on.FadeOf(one)) is { } fade
                ? PlayerAnimStates.DefinePose(boot, RiderClips.StateFor(name), clip, (float)fade)
                : PlayerAnimStates.DefinePose(boot, RiderClips.StateFor(name), clip);
            if (result.Status != PlayerAnimStateStatus.Pending && !result.Ok)
                log.Warn($"The rider's pose '{name}' could not be staged: {result.Reason}");
        }
    }

    internal static void Report(Logger log)
    {
        var all = Clips.Concat(Others).ToArray();
        var missing = all.Select(c => (c.Name, Info: PlayerAnimStates.Find(SaddlePolicy.ModId, RiderClips.StateFor(c.Name))))
            .Where(p => p.Info is not { Kind: PlayerAnimStateKind.Pose, Status: PlayerAnimStateStatus.Live }).ToArray();
        if (missing.Length == 0) log.Info($"All {all.Length} rider poses are live.");
        else log.Warn($"Rider poses not live here, riders sit without them: {string.Join("; ", missing.Select(m => $"{m.Name} ({m.Info?.Reason ?? "not defined in this boot"})"))}");
    }

    /// <summary>The pose for a gait. One that this game doesn't have falls back to the nearest one it has.</summary>
    internal static string For(HorseGait gait, RiderAct act, Func<string, bool> live)
    {
        string[] wanted = act switch
        {
            RiderAct.Rear => [Rear],
            RiderAct.Kick => [Kick],
            RiderAct.Jump => [Jump],
            RiderAct.Leap => [Leap, Jump],
            RiderAct.Land => [Land],
            RiderAct.LandRunning => [LandRunning, Canter, Gallop],
            RiderAct.LandRunningOff => [LandRunningOff, LandRunning, Canter],
            RiderAct.Left when Of(gait) is { } straight => [straight + ToTheLeft, straight],
            RiderAct.Right when Of(gait) is { } straight => [straight + ToTheRight, straight == Canter ? CanterOff : straight == Gallop ? GallopOff : straight, straight],
            RiderAct.OffLead when gait == HorseGait.Canter => [CanterOff, Canter],
            RiderAct.OffLead when gait == HorseGait.Gallop => [GallopOff, Gallop],
            RiderAct.Brake => [Brake],
            RiderAct.BrakeShort => [BrakeShort, Brake],
            RiderAct.Tread => [Tread],
            _ => gait switch
            {
                HorseGait.Walk or HorseGait.Backing => [Walk],
                HorseGait.Trot => [Trot],
                HorseGait.Canter => [Canter, Gallop, Trot],
                HorseGait.Gallop => [Gallop, Canter, Trot],
                HorseGait.Airborne => [Jump],
                HorseGait.Swimming => [Swim, Tread],
                _ => [],
            },
        };
        return wanted.FirstOrDefault(live) ?? Sit;
    }

    /// <summary>On a horse that floats: the saddle hardly moves, so they aim from the seat of sitting still.</summary>
    internal static bool Floats(string pose) => pose == Tread || pose.StartsWith(Swim, StringComparison.Ordinal);

    /// <summary>One that this game doesn't have falls back to the straight one of the same look, then to that of the glide; on a dragon to that of sitting on her.</summary>
    private string InTheAir(string pose) =>
        Unsaddled && _clips.Bareback(pose) is var bare && IsLive(bare) ? bare : IsLive(pose) ? pose : pose.StartsWith(DragonPoses.Prefix, StringComparison.Ordinal) && IsLive(DragonPoses.Instead(pose)) ? DragonPoses.Instead(pose) : pose.LastIndexOf('_') is var end and > 0 && IsLive(pose[..end]) ? pose[..end] : IsLive(AirLooks.Seats + "glide") ? AirLooks.Seats + "glide" : Sit;

    /// <summary>What only this animal does goes round a bend too, where its rider has a clip for that.</summary>
    private string InTurn(string own, RiderAct act) => act switch
    {
        RiderAct.Left when IsLive(own + ToTheLeft) => own + ToTheLeft,
        RiderAct.Right when IsLive(own + ToTheRight) => own + ToTheRight,
        _ => own,
    };

    private bool IsLive(string pose) => host.IsPoseLive(_clips.Full(pose));

    /// <summary>What it is asked for by. Where an animal's own isn't there they sit as on a horse, for that is better than standing on it.</summary>
    private string Named(string pose) => !IsLive(pose) && host.IsPoseLive(pose) ? pose : _clips.Full(pose);

    /// <summary>The pose they are in, by its whole name.</summary>
    internal string Name => Named(Current);

    private static string GaitOf(string pose) => pose.Split('_')[1];

    // The nearest one of its own, and only without any that of a horse.
    private string Gait(HorseGait gait, RiderAct act) => For(gait, act, IsLive) is var own && IsLive(own) ? own : For(gait, act, host.IsPoseLive);

    private static string? Of(HorseGait gait) => gait switch
    {
        HorseGait.Walk => Walk,
        HorseGait.Trot => Trot,
        HorseGait.Canter => Canter,
        HorseGait.Gallop => Gallop,
        HorseGait.Swimming => Swim,
        _ => null,
    };

    internal void Update(double seconds, HorseGait gait, RiderAct act)
    {
        var passed = double.IsFinite(seconds) && seconds > 0 ? seconds : 0;
        (_wait, _changes) = (Math.Max(0, _wait - passed), Math.Max(0, _changes - passed));
        // How long they are on their way up or down.
        (_moves, _moved) = (Moving == _moved ? _moves + passed : 0, Moving);
        var moving = Unsaddled && Moving is { } up && WildPoses.Up(up) is var climbs && IsLive(climbs) ? climbs : Moving;
        var (wanted, startsIn) = moving is { } move && (IsLive(move) || host.IsPoseLive(move)) ? (move, -_moves)
            : Bare is { } bare && IsLive(bare.Name) ? (bare.Name, bare.StartsIn)
            : (Air is { } air ? InTheAir(air) : Own is { } own && IsLive(own) ? InTurn(own, act) : Waits(Gait(gait, act), seconds), 0);
        // An animal that turns on the spot turns its rider only a little: in the middle of a swing, which any change under it would end, they sit on as they do.
        if (wanted != Current && _pose is not null && Rests(wanted) && Rests(Current) && host.Swings(rider)) (wanted, startsIn) = (Current, 0);
        var alive = _pose is { Status: AnimationPlaybackStatus.Playing or AnimationPlaybackStatus.Waiting };
        if (alive && wanted == Current) Leans();
        // Into the next gait, or round a turn: it is all in the state they are in, and only its numbers are others.
        if (alive && wanted != Current && _told is { } now && _clips.At(wanted) is { } to && to.State == now.State && IsLive(wanted))
        {
            Current = wanted;
            Mixes();
        }
        // A roll goes on into what they make of it in its own timed state: nothing new is asked for, only the number is another, and the clock goes on (RiderRoom).
        if (alive && wanted != Current && _clips.Once.Contains(Current) && _clips.Once.Contains(wanted) && RiderRoom.Of(Named(wanted)) is { Seat.Way: { } way } && IsLive(wanted))
        {
            Current = wanted;
            host.SetPoseInput(_pose!, RiderRoom.Way, way);
        }
        if (alive && wanted == Current && _clips.IsGait(Current)) Follows(passed);
        else _beside = false;
        var again = _beside && Beat != Beat.None && _pose!.Status == AnimationPlaybackStatus.Playing && !host.Swings(rider);
        if (alive && wanted == Current && !again || _wait > 0) return;
        if (_changes > 0 && !DragonPoses.Answers(wanted) && !_clips.KeepsTime(wanted)) return;

        // The next pose first, then the old one goes, in the same step: the rider never stands up in between, and a refusal keeps what is there.
        var (next, reason) = host.RequestPose(rider, Named(wanted), startsIn);
        if (next is null && !alive && wanted != Sit)
        {
            Refused(wanted, reason);
            wanted = Sit;
            (next, reason) = host.RequestPose(rider, Named(wanted), 0);
        }
        if (next is null)
        {
            _wait = RetrySeconds;
            Refused(wanted, reason);
            if (!alive) Release();
            return;
        }
        var old = _pose;
        // On a horse that bucks the next one comes when the horse does the next thing, not a moment later.
        (_pose, Current, _changes) = (next, wanted, WildPoses.Is(wanted) && !Unsaddled ? 0 : SwitchSeconds);
        if (again) Again++;
        (_enters, _sits, _comes, _beside) = (true, host.SitsSince(rider), 0, Beat == Beat.None);
        // It was told where it lies as it was asked for (RiderRoom.Say).
        _told = IsLive(wanted) ? _clips.At(wanted) : null;
        var lies = RiderRoom.Of(Named(wanted));
        _says = RiderRoom.Says(Named(wanted), _says);
        if (lies is { State.Asks: true, Seat.Whose: var whose } && whose != _says.Whose) host.SetPoseInput(next, RiderRoom.Whose, _says.Whose);
        Mixes();
        Leans();
        if (old is not null) Let(old);
    }

    /// <summary>Whether they are still in the stride of the back.</summary>
    private void Follows(double seconds)
    {
        _comes += seconds;
        if (Beat == Beat.Gait) _beside = true;
        var sits = host.SitsSince(rider);
        if (sits == _sits) return;
        // First their body goes into the pose they were given. From then on it was in something else meanwhile, and the pose began anew.
        if (!_enters) _beside = true;
        else if (sits is not null) (_enters, _beside) = (false, _beside || _comes > Math.Max(Comes, 3 * seconds));
        _sits = sits;
    }

    /// <summary>The numbers of the state that holds all their gaits.</summary>
    private void Mixes()
    {
        if (_pose is not { } pose || _told is not { } told || _clips.At(Current) is not { } at) return;
        if (Quiet && _clips.QuietOf(Current) is { } quiet) at = _clips.At(quiet)!.Value;
        if (at.Gait is { } gait && gait != told.Gait) host.SetPoseInput(pose, Goes.Gait, gait);
        if (at.Seat != told.Seat) host.SetPoseInput(pose, Goes.Seat, at.Seat);
        _told = at;
    }

    /// <summary>They sit on an animal that stands, turning on the spot or not.</summary>
    internal static bool Rests(string pose) => pose is Sit or OnTheSpot + ToTheLeft or OnTheSpot + ToTheRight;

    private void Leans()
    {
        // On one of their own nothing throws them about. But the numbers may still be those of the ride that won it.
        if ((Bare is { } bare ? bare.Name == Current ? bare.Lean : (Vector2?)null : Unsaddled && WildPoses.Is(Current) ? Vector2.Zero : null) is not { } lean || _pose is not { } pose) return;
        // A pose has only the numbers it is mixed by.
        var ways = WildPoses.LeansOf(_clips.Full(Current), _clips);
        if (ways.HasFlag(LeanWays.ToTheSide)) host.SetPoseInput(pose, WildPoses.ToTheSide, lean.X);
        if (ways.HasFlag(LeanWays.AheadOrBack)) host.SetPoseInput(pose, WildPoses.AheadOrBack, lean.Y);
    }

    // It is asked for again every second, for as long as they ride: each pose is said once.
    private void Refused(string pose, string? reason)
    {
        if (_refused.Add(pose)) host.Warn($"The rider's pose '{pose}' was refused for {rider}: {reason}");
    }

    // A turn of the horse only leans the rider: in the middle of a swing, which any change under it would end, it waits. The horse is in the same stride with and without it,
    // so the pose can still come at the beginning of a later one.
    private string Waits(string wanted, double seconds)
    {
        var before = _asked;
        (_asks, _asked, _late) = wanted == _asks ? (_asks, _asked + Math.Max(0, seconds), _late) : (wanted, 0, false);
        // Nothing changes under a swing where only a number does.
        if (_clips.IsGait(wanted)) return wanted;
        if (wanted == Current || _pose is null || _clips.StrideOf(wanted) is not { } stride || _clips.StrideOf(Current) is null || GaitOf(wanted) != GaitOf(Current)) return wanted;
        if (host.Swings(rider)) _late = true;
        else if (!_late || AimSeat.Begins(before, _asked, stride) is not null) return wanted;
        return Current;
    }

    /// <summary>The rider's body is the player's own again.</summary>
    internal void Release()
    {
        if (_pose is not { } pose) return;
        _pose = null;
        Let(pose);
    }

    private void Let(IPoseHandle pose)
    {
        try { host.ReleasePose(pose); }
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException) { }
    }
}
