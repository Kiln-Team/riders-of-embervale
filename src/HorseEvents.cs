// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How a horse is moving, from its measured speed and the seat's authority.</summary>
internal enum HorseGait { Standing, Walk, Trot, Canter, Gallop, Backing, Airborne, Swimming }

/// <summary>A blow the horse deals.</summary>
internal enum HorseBlow { Rear, Kick, Trample, Move }

/// <summary>One horse at one moment. <see cref="Rider"/> is <see cref="EntityId.None"/> with an empty saddle.</summary>
internal readonly record struct HorseMoment(EntityId Horse, EntityId Owner, EntityId Rider)
{
    /// <summary>It only changed its body where it stands: a wild horse is somebody's now, or the other way round. Nobody may see that.</summary>
    internal bool OnTheSpot { get; init; }
}

/// <summary>
/// Things that happen to a horse that no animation clip can know. The gameplay code raises them on the server's tick thread; effects and
/// sounds listen. A listener that throws never stops the others or the ride.
/// </summary>
internal static class HorseEvents
{
    /// <summary>The owner called: with the window's button or the command. The horse may still be far away or at home (then <see cref="HorseMoment.Horse"/> is none).</summary>
    internal static event Action<HorseMoment>? Called;
    /// <summary>The owner's horse will appear at this place in <see cref="ArrivalLead"/> seconds, facing yawDegrees. An owner who leaves in
    /// between, or a summon that is refused, leaves an announcement without a horse.</summary>
    internal static event Action<EntityId, WorldPosition, double>? Arriving;
    internal const double ArrivalLead = 0.45;
    /// <summary>A body appeared: the first summon, a return from home, or a catch-up beside its owner.</summary>
    internal static event Action<HorseMoment>? Arrived;
    /// <summary>The horse is about to go home. Its body is still there.</summary>
    internal static event Action<HorseMoment>? Leaving;
    /// <summary>A player begins to get on: the first step of the walk to the stirrup. <see cref="InStirrup"/> comes this many seconds later.
    /// The times are in <see cref="MountTimes"/>. A climb that is broken off raises nothing more.</summary>
    internal static event Action<HorseMoment, MountSide, double>? Climbing;
    /// <summary>A foot of the walk to the stirrup comes down.</summary>
    internal static event Action<HorseMoment>? Stepped;
    /// <summary>The near foot is in the stirrup and takes the rider's weight.</summary>
    internal static event Action<HorseMoment, MountSide>? InStirrup;
    /// <summary>The rider sits in the saddle.</summary>
    internal static event Action<HorseMoment>? Mounted;
    /// <summary>The rider begins to get off. Between two walls they go back over the croup, and that is called the left. A ride that is cut
    /// short ends without this.</summary>
    internal static event Action<HorseMoment, MountSide>? LeavingSeat;
    /// <summary>Both feet come down beside the horse, or behind it.</summary>
    internal static event Action<HorseMoment>? FeetDown;
    /// <summary>A wild horse has thrown them, and they hit the ground.</summary>
    internal static event Action<HorseMoment>? Thrown;
    /// <summary>The rider stands on the ground and is their own again.</summary>
    internal static event Action<HorseMoment>? Dismounted;
    internal static event Action<HorseMoment, HorseGait, HorseGait>? GaitChanged;
    internal static event Action<HorseMoment>? Jumped;
    internal static event Action<HorseMoment>? Landed;
    /// <summary>A blow landed on <c>target</c> at <c>speed</c> metres per second (0 for a standing blow).</summary>
    internal static event Action<HorseMoment, HorseBlow, EntityId, float>? BlowLanded;
    /// <summary>A pegasus flew into the ground or into rock, so many metres per second straight into it. True: what it shows brings its own dust and sounds.</summary>
    internal static event Action<HorseMoment, float, bool>? Crashed;
    internal static event Action<HorseMoment>? Downed;
    internal static event Action<HorseMoment>? Revived;

    internal static void RaiseCalled(HorseMoment m, Logger log) => Raise(Called, m, log);
    internal static void RaiseArrived(HorseMoment m, Logger log) => Raise(Arrived, m, log);
    internal static void RaiseLeaving(HorseMoment m, Logger log) => Raise(Leaving, m, log);
    internal static void RaiseMounted(HorseMoment m, Logger log) => Raise(Mounted, m, log);
    internal static void RaiseDismounted(HorseMoment m, Logger log) => Raise(Dismounted, m, log);
    internal static void RaiseJumped(HorseMoment m, Logger log) => Raise(Jumped, m, log);
    internal static void RaiseLanded(HorseMoment m, Logger log) => Raise(Landed, m, log);
    internal static void RaiseDowned(HorseMoment m, Logger log) => Raise(Downed, m, log);
    internal static void RaiseRevived(HorseMoment m, Logger log) => Raise(Revived, m, log);

    internal static void RaiseStepped(HorseMoment m, Logger log) => Raise(Stepped, m, log);
    internal static void RaiseFeetDown(HorseMoment m, Logger log) => Raise(FeetDown, m, log);
    internal static void RaiseThrown(HorseMoment m, Logger log) => Raise(Thrown, m, log);
    internal static void RaiseInStirrup(HorseMoment m, MountSide side, Logger log) => Raise(InStirrup, m, side, log);
    internal static void RaiseLeavingSeat(HorseMoment m, MountSide side, Logger log) => Raise(LeavingSeat, m, side, log);

    internal static void RaiseClimbing(HorseMoment m, MountSide side, double secondsToStirrup, Logger log)
    {
        foreach (var listener in Climbing?.GetInvocationList() ?? [])
            Guard(() => ((Action<HorseMoment, MountSide, double>)listener)(m, side, secondsToStirrup), log);
    }

    internal static void RaiseArriving(EntityId owner, WorldPosition at, double yawDegrees, Logger log)
    {
        foreach (var listener in Arriving?.GetInvocationList() ?? [])
            Guard(() => ((Action<EntityId, WorldPosition, double>)listener)(owner, at, yawDegrees), log);
    }

    internal static void RaiseGaitChanged(HorseMoment m, HorseGait from, HorseGait to, Logger log)
    {
        foreach (var listener in GaitChanged?.GetInvocationList() ?? [])
            Guard(() => ((Action<HorseMoment, HorseGait, HorseGait>)listener)(m, from, to), log);
    }

    internal static void RaiseBlowLanded(HorseMoment m, HorseBlow blow, EntityId target, float speed, Logger log)
    {
        foreach (var listener in BlowLanded?.GetInvocationList() ?? [])
            Guard(() => ((Action<HorseMoment, HorseBlow, EntityId, float>)listener)(m, blow, target, speed), log);
    }

    internal static void RaiseCrashed(HorseMoment m, float speed, bool shows, Logger log)
    {
        foreach (var listener in Crashed?.GetInvocationList() ?? [])
            Guard(() => ((Action<HorseMoment, float, bool>)listener)(m, speed, shows), log);
    }

    /// <summary>Drops every listener. Call when the mod unloads.</summary>
    internal static void Reset()
    {
        Called = Arrived = Leaving = Mounted = Dismounted = Jumped = Landed = Downed = Revived = Stepped = FeetDown = Thrown = null;
        Climbing = null;
        InStirrup = LeavingSeat = null;
        Arriving = null;
        GaitChanged = null;
        BlowLanded = null;
        Crashed = null;
    }

    private static void Raise(Action<HorseMoment>? moment, HorseMoment m, Logger log)
    {
        foreach (var listener in moment?.GetInvocationList() ?? [])
            Guard(() => ((Action<HorseMoment>)listener)(m), log);
    }

    private static void Raise(Action<HorseMoment, MountSide>? moment, HorseMoment m, MountSide side, Logger log)
    {
        foreach (var listener in moment?.GetInvocationList() ?? [])
            Guard(() => ((Action<HorseMoment, MountSide>)listener)(m, side), log);
    }

    private static void Guard(Action call, Logger log)
    {
        try { call(); }
        catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"A War Horse listener failed: {e.Message}"); }
    }
}
