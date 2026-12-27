// SPDX-License-Identifier: MIT
#pragma warning disable KILNX038  // a seat that the mod steers, a slot that carries the rider: since Kiln 33.28, and still experimental there
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A lent dragon under a rider. Her voice comes from her body: a sound at a place would stay behind them.</summary>
/// <param name="seen">What there is to see of it, for the moments that have a voice.</param>
internal sealed class LentDragon(DragonLoan loan, Action<DragonCue> sounds, Action<DragonMoment> seen) : IHuntSteed
{
    internal string Name => loan.Name;
    public EntityId Body => loan.Body;
    public DragonBody? Now => loan.Now;
    public bool Over => loan.Over;
    public ControlLeaseId? Rider { get => loan.Rider; set => loan.Rider = value; }
    /// <summary>The spikes in the rider's lap lie down.</summary>
    internal bool Ridden { set => loan.Ridden = value; }
    /// <summary>How she flies, as of the last order.</summary>
    public Vector3 Velocity => loan.Last?.Velocity ?? Vector3.Zero;
    public double Health { get => loan.Health; set => loan.Health = value; }
    public Func<EntityId, double, WorldPosition?, double>? Takes { set => loan.Takes = value; }
    public bool Lingers => loan.Lingers;
    public int MadeFor => loan.MadeFor;
    public bool Dies(IReadOnlyCollection<EntityId> by) => Dies(by, HuntClips.Killed);
    public bool Dies(IReadOnlyCollection<EntityId> by, DragonDeath how) => loan.Dies(by, how);

    public bool Fly(in DragonOrder order) => loan.Fly(order);
    public void Waits() => loan.Waits();

    public void Show(in DragonStep step)
    {
        foreach (var moment in step.Moments)
            if (VoiceOf(moment) is { } cue)
            {
                sounds(cue);
                seen(moment);
            }
        loan.Show(step.Moments.Any(m => VoiceOf(m) is not null) ? step with { Moments = [.. step.Moments.Where(m => VoiceOf(m) is null)] } : step);
    }

    internal static DragonCue? VoiceOf(DragonMoment moment) => moment switch
    {
        DragonMoment.Roars => DragonKinds.Roar,
        DragonMoment.TipsOver => DragonKinds.Tips,
        DragonMoment.Beats => DragonKinds.Beat,
        DragonMoment.BreaksOff => DragonKinds.Passes,
        _ => null,
    };

    public void GiveBack() => loan.GiveBack();
    /// <summary>She is tamed, and somebody has her body.</summary>
    internal void Goes() => loan.Gone(keepBody: true);
}

/// <summary>The rides in the running game.</summary>
internal sealed class LiveDragonRides(LiveWorld world, WildDragons dragons, Func<EntityId, bool> sits, Logger log) : IDragonRidesHost
{
    /// <summary>A camera that is left over after a ride has this long to give the view back.</summary>
    private const double CameraGoesIn = 4;

    /// <summary>What there is to see of the one that is ridden (<see cref="LiveDragons.Signs"/>).</summary>
    internal Action<EntityId, DragonMoment> Seen { get; init; } = static (_, _) => { };

    private readonly LiveSaddlePresentationHost _shows = new(log);
    private readonly HashSet<string> _said = [];
    private readonly List<(EntityId Rider, DragonRideCamera Camera, double Since)> _leaving = [];
    private (EntityId Rider, LentDragon Steed, DragonRideCamera Camera, RiderPose Pose)? _now;
    private DragonSeats? _seats;
    private DragonSeats Seats => _seats ??= new(world, log) { Moves = Moves };
    /// <summary>How they get onto her from the ground, and whether that way leads them now.</summary>
    private DragonClimb _climb = DragonClimb.Beside;
    private double _clock;
    private bool _placed;

    /// <summary>The wild ones and the horses leave this player's view alone as long as it is ours.</summary>
    internal bool HoldsCamera(EntityId rider) => _now is { } now && now.Rider == rider && now.Camera.ActiveOrPending || _leaving.Any(l => l.Rider == rider && l.Camera.ActiveOrPending);

    internal void Tick(double seconds)
    {
        _clock += seconds;
        Seats.Tick(seconds);
        if (_now is { } now)
        {
            now.Camera.Tick();
            if (now.Pose.Air is not null || now.Pose.Moving is not null) now.Pose.Update(seconds, HorseGait.Standing, RiderAct.None);
        }
        _leaving.RemoveAll(l =>
        {
            if (_clock - l.Since > CameraGoesIn) l.Camera.Stop();
            l.Camera.Tick();
            return l.Camera.Drained;
        });
    }

    /// <summary>Nothing here goes on. Every view that is still ours is given back now, and nobody's is held any more.</summary>
    internal void Reset()
    {
        List<DragonRideCamera> left = [.. _leaving.Select(l => l.Camera)];
        if (_now is { } now) left.Add(now.Camera);
        _leaving.Clear();
        _now = null;
        _seats?.Forget();
        foreach (var camera in left) camera.Stop();
    }

    /// <summary>Whoever keeps the tamed ones: takes one over with her rider, by her colour, and with the rider's view and pose. False: they don't.</summary>
    internal Func<EntityId, string, DragonHandover, DragonRideCamera, RiderPose, bool> Keeper { get; set; } = static (_, _, _, _, _) => false;

    public bool Keeps(EntityId rider, in DragonHandover her)
    {
        if (_now is not { } now || now.Rider != rider || !Keeper(rider, now.Steed.Name, her, now.Camera, now.Pose)) return false;
        _now = null;
        // The world's record: this one is gone from the wild.
        now.Steed.Goes();
        return true;
    }

    // --------------------------------------------------------------------------------------------------------- the way in

    public WildDifficulty Hard => Settings.Rules.DragonHard;
    public ulong Seed() => (ulong)Random.Shared.NextInt64();
    public WorldPosition? PlaceOf(EntityId player) => world.PositionOf(player);
    public StableReply? Refuses(EntityId player) =>
        sits(player) ? StableReply.No("horse/get-down-first")
        : world.TryGetHealth(player, out var health) && (health.Dead || health.Current <= 0) ? StableReply.No("ride/not-now")
        : !Capabilities.Is("creature_control.flight.ridden") || !Capabilities.Is("attachments.player") || !Teleport.Available ? StableReply.No("dragon-ride/needs-kiln") : null;

    public StableReply Call(EntityId player) => dragons.Call(player, new(DragonVisit.Look, Height: DragonNumbers.Height));
    public bool Comes => dragons.Lives;
    public void Answer(EntityId player, StableReply line) => world.Tell(player, line);

    public IDragonSteed? Lend(string why)
    {
        if (dragons.Lend(why) is not { } loan) return null;
        return new LentDragon(loan, cue => SoundOf(loan.Body, cue), moment => Seen(loan.Body, moment));
    }

    public void Begins(EntityId rider, IDragonSteed steed, RideTaste taste)
    {
        _placed = false;
        _now = (rider, (LentDragon)steed, new DragonRideCamera(_shows, rider, steed.Body, taste.Cinema), new RiderPose(_shows, rider));
    }

    public void Ended(EntityId rider, RideEnd how)
    {
        if (_now is not { } now) return;
        _now = null;
        now.Pose.Release();
        now.Steed.Ridden = false;
        // The view of the fall ends by itself.
        if (how != RideEnd.Thrown) now.Camera.Stop();
        if (!now.Camera.Drained) _leaving.Add((rider, now.Camera, _clock));
    }

    public void Put(EntityId player, WorldPosition at) => Seats.Put(player, at);

    public Probe Reaches(EntityId dragon, EntityId rider) => Seats.Climbs(dragon, rider, lies: false, 1, out _);
    public bool IsNear(EntityId dragon, EntityId rider) => Seats.Reaches(dragon, rider, lies: false);

    /// <summary>The way that was found just before she was taken over. Without one they sit on her at once.</summary>
    public DragonClimb Climbs(EntityId dragon, EntityId rider) => _climb = Seats.Planned(rider) ?? DragonClimb.AtOnce;

    public RideSnapshot? Board(EntityId dragon, EntityId rider) => _now is { } now ? Seats.Board(dragon, rider, now.Steed.Velocity) : null;

    private void Moves(EntityId rider, string? clip)
    {
        if (_now is { } now && now.Rider == rider) now.Pose.Moving = clip;
    }

    // ---------------------------------------------------------------------------------------------------------- the ride

    public RideSnapshot Inspect(RideSessionId ride)
    {
        var now = Seats.Inspect(ride);
        if (!_placed && now.Status == RideStatus.Active)
        {
            if (_now is { } ridden) ridden.Steed.Ridden = true;
            Placed(now);
        }
        return now;
    }

    /// <summary>Once for each ride, for the log: where the rider really sits, seen from her feet.</summary>
    private void Placed(in RideSnapshot now)
    {
        _placed = true;
        var slot = Attachments.Capture(EntityRef.Of(now.Id.Body)) is { } body ? RideSeats.SlotPlace(body, DragonMeasures.SeatSlot) : null;
        log.Info(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{now.Rider} sits on the dragon at {now.Placed.Position:0.00}, turned by {Tilt(now.Placed.Orientation):0} degrees; she carries them at {slot?.Position ?? default:0.00} ({DragonMeasures.SeatJoint}, {DragonMeasures.Joint:0.00} at rest)"));
    }

    private static double Tilt(Quaternion turn) => Math.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, turn).Y, -1, 1)) * 180 / Math.PI;

    public void LetGo(RideSessionId ride) => Seats.LetGo(ride);

    public PlayerInputSample Keys(EntityId rider) => PlayerStates.Available && PlayerStates.InputSessionOf(rider) is { } session ? PlayerStates.InputOf(session) : default;
    public double? Ground(WorldPosition place) => world.GroundFar(place, 400);
    public void Tell(EntityId rider, DragonRideView view) => Kit.TellRider(rider, view);
    public void Say(string line) => log.Info($"The dragon: {line}");

    // ----------------------------------------------------------------------------------------------- what is seen and heard

    public void Shoot(EntityId rider, RideShot shot) => _now?.Camera.Shoot(shot, _climb);

    public void Pose(EntityId rider, RidePose pose)
    {
        // What they do on the way up is led with their place (DragonSeats), and goes over into this one.
        if (_now is { } now) now.Pose.Air = DragonPoses.Of(pose == RidePose.ClimbsOn ? RidePose.Lies : pose);
    }

    public void Feels(EntityId rider, RideAnswer answer)
    {
        if (_now is not { } now) return;
        now.Camera.Feels(answer);
        SoundOf(now.Steed.Body, answer == RideAnswer.Right ? DragonKinds.Pain : DragonKinds.Passes);
    }

    public void Sounds(DragonCue cue)
    {
        if (_now is { } now) SoundOf(now.Steed.Body, cue);
    }

    private void SoundOf(EntityId body, DragonCue cue) => BodySounds.Play(body, cue, line => Once(cue.Cue, line));

    private void Once(string about, string line)
    {
        if (_said.Add(about)) log.Warn(line);
    }
}
