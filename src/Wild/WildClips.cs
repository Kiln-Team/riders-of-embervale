// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Which clip a wild horse shows for what while somebody is on it. What it does by itself is in <see cref="WildActs"/>.</summary>
internal static class WildClips
{
    /// <summary>It has given up, and pants. After <see cref="HorseClips.GivesUp"/> it goes on with this; null: it just stands there.</summary>
    internal static string? Won(Mount mount) => mount.Habits.Winded?.Sequence;

    // ------------------------------------------------------------------------------------------------------- the bucking

    internal static string Of(BuckThrow kind) => kind switch
    {
        BuckThrow.Left => "buck_left",
        BuckThrow.Right => "buck_right",
        BuckThrow.Back => "buck_up",
        BuckThrow.Hop => "buck_hop",
        _ => "buck",
    };

    /// <summary>What it does at this moment of the bucking, and in how many seconds that begins; less than 0: so long ago. A throw is known a little before it comes, so that horse and rider can begin
    /// it together (<see cref="WildNumbers.Ahead"/>). Null once it is decided.</summary>
    internal static (string Clip, double StartsIn)? Now(Bucking bucking) => (bucking.Phase, bucking.Now) switch
    {
        (BuckPhase.In, _) => (HorseClips.Gathers, bucking.Left - Bucking.SecondsIn),
        (BuckPhase.Gathered, { } next) when bucking.Left <= WildNumbers.Ahead => (Of(next.Kind), bucking.Left),
        (BuckPhase.Gathered, _) => (HorseClips.Waits, -bucking.Into),
        (BuckPhase.Throwing, { } now) => (Of(now.Kind), -bucking.Into),
        _ => null,
    };

    // ---- where Kiln can't start horse and rider together (IBlowHost.KeepsTime): what a ridden one does, and nothing between two throws

    internal static string? StandIn(Mount mount, BuckThrow kind) => kind switch
    {
        BuckThrow.Back => mount.Fights.Front?.Move.Sequence,
        BuckThrow.Hop => null,
        _ => mount.Fights.Behind?.Move.Sequence,
    };

    /// <summary>What its rider does with it.</summary>
    internal static RiderAct ActOf(BuckThrow kind) => kind switch
    {
        BuckThrow.Back => RiderAct.Rear,
        BuckThrow.Hop => RiderAct.None,
        _ => RiderAct.Kick,
    };
}
