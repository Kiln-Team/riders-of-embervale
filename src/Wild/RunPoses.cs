// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What one that runs shows while somebody is on it, as far as its rider goes.</summary>
internal enum RunLooks { Stands, Walks, Trots, Canters, Gallops, ThrowsLeft, ThrowsRight, Springs, Flies }

/// <summary>
/// How somebody sits on the back of one that runs with them. The poses of a bucking horse are made for a horse's back. So each look has a clip of its own on the animal's bare back, "bare_" and the name of the
/// clip of its saddle, which is taken as soon as the animal's file names it (rider.bare); until then they sit as under its saddle.
/// </summary>
internal static class RunPoses
{
    internal const string Saddled = "saddle_";

    internal static RunLooks Of(Legs legs) => legs switch
    {
        Legs.Walk or Legs.Wade => RunLooks.Walks,
        Legs.Trot => RunLooks.Trots,
        Legs.Canter or Legs.CanterOff => RunLooks.Canters,
        Legs.Gallop or Legs.GallopOff or Legs.LandRunning or Legs.LandRunningOff => RunLooks.Gallops,
        Legs.Leap or Legs.Hop or Legs.Fall => RunLooks.Flies,
        _ => RunLooks.Stands,
    };

    /// <summary>Its bare clip's name for a clip of its saddle.</summary>
    internal static string Bare(string saddled) => WildPoses.Prefix + (saddled.StartsWith(Saddled, StringComparison.Ordinal) ? saddled[Saddled.Length..] : "sits");

    /// <param name="rider">The clips of the animal's rider.</param>
    /// <param name="side">Which way they lean: -1 to the left, 1 to the right, 0 neither.</param>
    /// <param name="turning">It goes round to its left: a throw has a clip of its own in the turn, "bare_left_round".</param>
    internal static string Of(RiderClips rider, RunLooks looks, int side, bool turning = false)
    {
        var turn = side < 0 ? RiderPose.ToTheLeft : side > 0 ? RiderPose.ToTheRight : "";
        // A throw has a bare clip of its own, by the names of the horse's.
        var thrown = looks switch { RunLooks.ThrowsLeft => BuckThrow.Left, RunLooks.ThrowsRight => BuckThrow.Right, _ => (BuckThrow?)null };
        if (thrown is { } to && WildPoses.Of(WildClips.Of(to)) is var own)
            foreach (var name in (string[])(turning ? [own + "_round", own] : [own, own + "_round"]))
                if (rider.Bare.Contains(name)) return name;
        string[] wanted = looks switch
        {
            RunLooks.Walks => [RiderPose.Walk + turn, RiderPose.Walk],
            RunLooks.Trots => [RiderPose.Trot + turn, RiderPose.Trot, RiderPose.Canter],
            // Under the saddle there is no clip for a throw: the lean of their keys shows in a slower gait's, which also sets it apart from the gallop around it.
            RunLooks.Canters or RunLooks.ThrowsLeft or RunLooks.ThrowsRight => [RiderPose.Canter + turn, RiderPose.Canter, RiderPose.Gallop],
            RunLooks.Gallops => [RiderPose.Gallop + turn, RiderPose.Gallop, RiderPose.Canter],
            RunLooks.Springs => [Saddled + "leap_spring", RiderPose.Leap, RiderPose.Jump],
            RunLooks.Flies => [RiderPose.Leap, RiderPose.Jump],
            _ => [],
        };
        foreach (var pose in wanted.Append(RiderPose.Sit))
        {
            if (rider.Bare.Contains(Bare(pose))) return Bare(pose);
            if (rider.Names.Contains(pose)) return pose;
        }
        return RiderPose.Sit;
    }
}
