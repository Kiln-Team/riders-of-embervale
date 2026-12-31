// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="HorseFollow"/> needs of the server world to assist following mounts over ledges, bumps and cliffs.</summary>
internal interface IFollowHost
{
    HorseRules Rules { get; }
    EntityId PlayerOf(CharacterKey character);
    EntityId RiderOf(EntityId horse);
    EntityTransform? TransformOf(EntityId entity);
    PetOrder? OrderOf(HorseBody horse);
    bool CanSenseGround { get; }
    GroundHeightReading? GroundUnder(WorldPosition from, double down);
    (bool Hit, Vector3 Normal)? SpheroidHit(EntityId horse);
    bool? InAir(EntityId horse);
    bool Swims(EntityId horse);
    IGuardSteer? Steer(HorseBody horse);
    /// <summary>Lets one that Kiln.Pets lets run go slower than that, in its trot. Null when its speeds aren't its own right now, or can't be set here.</summary>
    ITrot? Trot(HorseBody horse) => null;
}

/// <summary>
/// Gives unmounted following mounts the same <see cref="GroundSense"/> as ridden ones: hops verified low ledges, bends gently around shoulder
/// boulders/props, and brakes before cliffs without fighting <c>Kiln.Pets</c>' navmesh route around wide walls or buildings.
/// Acquires a brief temporary <see cref="ControlRole.Ridden"/> lease via <see cref="IFollowHost.Steer"/> only during an active local obstruction,
/// and releases immediately (including any pending lease) on boarding, owner command, combat takeover, arrival, or body removal.
/// </summary>
internal sealed class HorseFollow(IFollowHost host, Func<PetId, bool> waitsOutside, Func<PetId, bool> fights)
{
    /// <summary>Sampling interval for unmounted followers (~0.7-1.2 queries/step at 60 Hz).</summary>
    internal const double SenseInterval = 0.10;
    /// <summary>Maximum seconds a single temporary assist lease may be held before yielding back to Kiln.Pets.</summary>
    internal const double MaxLeaseSeconds = 2.0;
    /// <summary>Seconds to wait for a pending lease before giving up.</summary>
    internal const double LeaseTimeout = 0.75;
    /// <summary>Maximum yaw difference (degrees) between mount heading and owner direction; beyond this Kiln.Pets is already detouring around a corner/building.</summary>
    internal const double RouteAlignDeg = 55.0;
    private const double CooldownAfterRelease = 0.40;

    private sealed class Track(HorseBody body)
    {
        internal HorseBody Body { get; } = body;
        internal GroundSense Sense { get; } = new();
        internal PathAssist Assist { get; } = new();
        internal IGuardSteer? Steer;
        internal double ActiveFor, Waited, Cooldown, Heading, UntilLook;
        internal bool InAir;
        internal bool Hopped;
    }

    private readonly Func<WorldPosition, double, GroundHeightReading?> _groundUnder = host.GroundUnder;
    private readonly Dictionary<EntityId, Track> _horses = [];

    internal void Add(HorseBody body)
    {
        Remove(body);
        _horses.Add(body.Horse, new(body));
    }

    internal void Remove(HorseBody body)
    {
        if (_horses.Remove(body.Horse, out var track)) Release(track, 0);
    }

    /// <summary>Immediately releases any active OR pending lease for this mount (boarding, owner order, combat takeover, fall).</summary>
    internal void Yield(EntityId horse)
    {
        if (_horses.TryGetValue(horse, out var track)) Release(track, CooldownAfterRelease);
    }

    internal void Reset()
    {
        foreach (var track in _horses.Values) Release(track, 0);
        _horses.Clear();
    }

    /// <summary>True when this mount currently holds or is acquiring a temporary follow-assist lease (for tests).</summary>
    internal bool HasLease(EntityId horse) => _horses.TryGetValue(horse, out var track) && track.Steer is not null;

    internal void Tick(double seconds)
    {
        if (seconds <= 0) return;
        if (!host.Rules.AutoPathing || !host.CanSenseGround)
        {
            foreach (var track in _horses.Values)
                if (track.Steer is not null) Release(track, 0);
            return;
        }

        foreach (var track in _horses.Values) Step(track, seconds);
    }

    private void Step(Track track, double dt)
    {
        if (track.Cooldown > 0) track.Cooldown = Math.Max(0, track.Cooldown - dt);
        // No lease means no steering or cleanup is waiting. Avoid polling every
        // member of a full stable for transforms, orders and collision data at 60 Hz.
        if (track.Steer is null && (track.UntilLook -= dt) > 1e-6) return;
        track.UntilLook = SenseInterval;
        var body = track.Body;
        var horse = body.Horse;

        // Immediately release if ridden, defending, waiting outside, swimming, not following, or owner unavailable.
        var owner = host.PlayerOf(body.Owner);
        if (owner.IsNone || !host.RiderOf(horse).IsNone || waitsOutside(body.Pet) || fights(body.Pet) || host.Swims(horse) || host.OrderOf(body) != PetOrder.Follow)
        {
            if (track.Steer is not null) Release(track, 0);
            return;
        }
        if (host.TransformOf(horse) is not { } at || host.TransformOf(owner) is not { } ownerAt)
        {
            if (track.Steer is not null) Release(track, 0);
            return;
        }

        var dx = ownerAt.Position.X - at.Position.X;
        var dz = ownerAt.Position.Z - at.Position.Z;
        var dist = double.Hypot(dx, dz);
        var mount = body.Mount;
        if (dist <= mount.Kinds.Follows + 1.2 || dist >= HorseKinds.CatchUp - 3.0)
        {
            if (track.Steer is not null) Release(track, 0);
            return;
        }

        var toOwnerDeg = Math.Atan2(dx, dz) * (180 / Math.PI);
        // If Kiln.Pets is steering along a detour (> 55 deg off direct line to owner), do not fight its route!
        if (Math.Abs(Handling.Off(toOwnerDeg, at.YawDegrees)) > RouteAlignDeg)
        {
            if (track.Steer is not null) Release(track, CooldownAfterRelease);
            return;
        }

        var airborne = host.InAir(horse) == true;
        if (airborne && !track.Hopped)
        {
            if (track.Steer is not null) Release(track, CooldownAfterRelease);
            return;
        }
        // While we steer, the reported yaw includes our last nudge. Preserve the
        // route that Kiln chose rather than adding another five degrees every tick.
        if (track.Steer is null) track.Heading = at.YawDegrees;
        var followSpeed = dist > mount.Kinds.Runs ? mount.Reins.Canter : mount.Reins.Walk;
        var brakeAccel = 0.75 * mount.Reins.PullAtGallop;
        var reading = track.Sense.Sense(
            at.Position, track.Heading, followSpeed, moving: true, brakeAccel, track.Steer is null ? Math.Max(SenseInterval, dt) : dt, mount,
            pathing: true, airborne: airborne, _groundUnder, host.SpheroidHit(horse),
            everySteps: 1, minInterval: track.Steer is not null ? 0 : SenseInterval, jumpFactor: body.Numbers.Jump);

        // Wide impassable wall: let Kiln.Pets' navmesh route around it instead of holding a lease.
        if (reading.Hazard == GroundHazard.Wall)
        {
            if (track.Steer is not null) Release(track, CooldownAfterRelease);
            return;
        }

        var needsAssist = reading.AutoHop || reading.NudgeSign != 0 || reading.Hazard == GroundHazard.Cliff;
        if (track.Steer is null)
        {
            if (!needsAssist || track.Cooldown > 0 || airborne) return;
            track.Steer = host.Steer(body);
            (track.ActiveFor, track.Waited, track.Hopped) = (0, 0, false);
        }

        var obeys = track.Steer?.Obeys;
        if (obeys is null)
        {
            Release(track, CooldownAfterRelease);
            return;
        }
        if (obeys == false)
        {
            if ((track.Waited += dt) > LeaseTimeout) Release(track, CooldownAfterRelease);
            return;
        }

        track.ActiveFor += dt;
        // Release cleanly once clear (after any hop lands) or once time cap is reached.
        if (track.ActiveFor >= MaxLeaseSeconds || (!needsAssist && !airborne && (!track.Hopped || track.ActiveFor >= 0.45)))
        {
            Release(track, CooldownAfterRelease);
            return;
        }

        var moment = !track.InAir && airborne && track.Hopped ? JumpWatch.Moment.TookOff
            : track.InAir && !airborne ? JumpWatch.Moment.Landed : JumpWatch.Moment.None;
        track.InAir = airborne;
        track.Assist.Observe(moment, at.Position.Y, dt);
        if (moment == JumpWatch.Moment.TookOff)
            track.Steer!.Show(HorseClips.IdOf(followSpeed >= mount.Reins.LeapFrom ? Legs.Leap : Legs.Hop));
        var rad = track.Heading * (Math.PI / 180.0);
        var forward = new Vector2((float)Math.Sin(rad), (float)Math.Cos(rad));
        var cap = PathAssist.BrakingCap(reading, followSpeed, brakeAccel, riderJumped: false, enabled: true);
        var speed = cap is { } c ? Math.Min(followSpeed, c) : followSpeed;
        var baseOrder = new HandlingOrder(speed > 0.1 ? forward : Vector2.Zero, forward, speed, Jump: false, Flies: airborne);
        var order = track.Assist.Apply(baseOrder, reading, speed, reinInput: 0, riderJumped: false, airborne, dt, mount, enabled: true);
        if (order.Jump) track.Hopped = true;
        if (!track.Steer!.Drive(order)) Release(track, CooldownAfterRelease);
    }

    private static void Release(Track track, double cooldown)
    {
        if (track.Steer is { } steer)
        {
            track.Steer = null;
            steer.Dispose();
        }
        (track.ActiveFor, track.Waited, track.Hopped, track.Cooldown) = (0, 0, false, Math.Max(track.Cooldown, cooldown));
        track.InAir = false;
        track.UntilLook = 0;
        track.Assist.Reset();
        track.Sense.Reset();
    }
}
