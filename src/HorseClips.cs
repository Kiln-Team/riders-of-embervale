// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>How far a clip is that was asked for: it starts once the body's own action lets it.</summary>
internal enum ClipState { Waiting, Runs, Over }

internal interface IClip : IDisposable
{
    ClipState State { get; }
}

/// <summary>
/// The clips of the horse that code starts, and what its legs show under a rider. All are states of the graph "warhorse-moves"
/// (blocks/animations.json); a state's GUID comes from its name, so a test checks each one.
/// </summary>
internal static class HorseClips
{
    internal const string Rear = "rear", Kick = "kick", Rise = "rise", Winded = "idle_winded", Look = "idle_look", Graze = "idle_graze";
    /// <summary>A wild horse with somebody on its back: before the first throw, between two, and after the last one.</summary>
    internal const string Gathers = "buck_in", Waits = "buck_set", GivesUp = "buck_won";

    /// <summary>Played on a body that stands, as an action of its own: the game's legs wait until it is over. All of all animals (<see cref="Move"/>).</summary>
    internal static IReadOnlyList<(string Name, Guid State, double Seconds)> All =>
        [.. Mounts.All.SelectMany(mount => mount.Moves).DistinctBy(move => move.Sequence).Select(move => (move.Sequence, move.State, move.Seconds))];

    /// <summary>The bucking (art/anim/taming.py). These states are on the server's clock ("timed" in the blocks), so that the rider's pose can begin with them. The seconds are the clips' own; "buck_set" goes round
    /// for as long as the longest pause.</summary>
    internal static readonly IReadOnlyList<(string Name, Guid State, double Seconds)> Timed =
    [
        (Gathers, new("3db125f3-d18b-558e-9173-c1f9a839ad18"), Bucking.SecondsIn),
        (Waits, new("1005a2c1-6783-5d8c-8e29-8e276808686c"), 1.2),
        (WildClips.Of(BuckThrow.Forward), new("ca45e042-ed40-533c-b509-d2df84687dca"), Bucking.SecondsOf(BuckThrow.Forward)),
        (WildClips.Of(BuckThrow.Left), new("ae24d502-e2ad-5577-931a-856667f13395"), Bucking.SecondsOf(BuckThrow.Left)),
        (WildClips.Of(BuckThrow.Right), new("d6264b16-d6ca-566a-a09b-10e1675c9dce"), Bucking.SecondsOf(BuckThrow.Right)),
        (WildClips.Of(BuckThrow.Back), new("a5389b6f-9257-571e-8e1e-236c34491d06"), Bucking.SecondsOf(BuckThrow.Back)),
        (WildClips.Of(BuckThrow.Hop), new("00653bba-a1a9-5c91-b918-064c935dac54"), Bucking.SecondsOf(BuckThrow.Hop)),
        (GivesUp, new("538e0573-9873-5bcd-a9c7-eb0befe2b7db"), Bucking.SecondsWon),
    ];
    /// <summary>And those of other animals, whose rider has to answer them to a tenth of a second: the stabs over its own back (<see cref="StabRide"/>), and the held rolls, which begin part of the way in (<see cref="BaitRider"/>). "timed" in their blocks too.</summary>
    internal static IReadOnlyList<(string Name, Guid State, double Seconds)> TimedOfOthers =>
        [.. Mounts.All.Select(mount => mount.Wild?.Stabs).OfType<StabLife>().SelectMany(stabs => new[] { stabs.Left, stabs.Right }).Concat(BaitRide.Timed).DistinctBy(act => act.Name).Select(act => (act.Name, act.State, act.Seconds))];
    /// <summary>A timed clip is asked for so long before it begins, and holds its last picture so long at most until the next one is there.</summary>
    private const double AroundIt = WildNumbers.Ahead + 0.5;

    /// <summary>Blows and jumps win over what the horse does of itself.</summary>
    internal const int OfItself = 0, Asked = 10;

    /// <summary>Of the first animal.</summary>
    internal static double Seconds(string name) => Mounts.Default.Moves.First(move => move.Clip == name).Seconds;

    internal static void Define(BootContext boot, Logger log)
    {
        Mounts.Tell(log);
        foreach (var (name, state, seconds) in All)
            if (!ActorAnimations.DefineSequence(boot, name, state, TimeSpan.FromSeconds(seconds))) log.Warn($"The horse's clip '{name}' could not be staged.");
        try { DefineTimed(boot, log); }
        catch (MissingMethodException) { }                       // A Kiln before 33.28 (WildPoses).
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DefineTimed(BootContext boot, Logger log)
    {
        foreach (var (name, state, seconds) in Timed.Concat(TimedOfOthers))
            if (!ActorAnimations.DefineTimedSequence(boot, name, state, TimeSpan.FromSeconds(seconds + AroundIt))) log.Warn($"The horse's clip '{name}' could not be staged.");
    }

    private sealed class Playing(AnimationLease lease) : IClip
    {
        public ClipState State => lease.Status switch
        {
            AnimationPlaybackStatus.Waiting => ClipState.Waiting,
            AnimationPlaybackStatus.Playing => ClipState.Runs,
            _ => ClipState.Over,
        };
        public void Dispose() => ActorAnimations.Release(lease);
    }

    /// <summary>Plays one on a horse; null when this game can't, or can't yet.</summary>
    internal static IClip? Play(EntityId horse, string clip, int priority)
    {
        if (!Capabilities.Is("anim.nonplayer_identity")) return null;
        return ActorAnimations.Play(horse, clip, priority).Lease is { } lease ? new Playing(lease) : null;
    }

    /// <summary>Kiln starts the clips of <see cref="Timed"/>, and a player's pose with them, at one moment of the server's clock.</summary>
    internal static bool KeepsTime => Capabilities.Is("anim.nonplayer_identity") && Capabilities.Is("anim.pose_numbers");

    /// <summary>One of <see cref="Timed"/>, beginning in so many seconds; less than 0: so long ago.</summary>
    internal static IClip? PlayFrom(EntityId horse, string clip, double startsIn, int priority) => KeepsTime && Request(horse, clip, startsIn, priority).Lease is { } lease ? new Playing(lease) : null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static AnimationRequest Request(EntityId horse, string clip, double startsIn, int priority) =>
        ActorAnimations.PlayFrom(horse, clip, AnimationStart.In(TimeSpan.FromSeconds(startsIn)), priority);

    // ------------------------------------------------------------------------------------------- what the legs show under a rider

    /// <summary>Seconds of one stride of a gait of the first animal (<see cref="Clips.StrideOf"/>); null for what is none.</summary>
    internal static double? StrideOf(Legs legs) => Mounts.Default.Clips.StrideOf(legs);

    // The engine's own ids for the states every graph has.
    internal const uint IdleId = 0x1490BED7, WalkId = 0x1A8DBBBB, RunId = 0x28689701, SprintId = 0x25369C6D;

    /// <summary>The states the engine has no word for: they are ours.</summary>
    internal static readonly IReadOnlyDictionary<Legs, (string Name, Guid State)> Ours = new Dictionary<Legs, (string, Guid)>
    {
        [Legs.TurnLeft] = ("turn_left", new("50893f06-adca-55ff-a6fc-9a03ed146cef")),
        [Legs.TurnRight] = ("turn_right", new("c64376a5-1342-5b64-b75c-3654b5e34ac4")),
        [Legs.Trot] = ("trot", new("8b5c78aa-9845-5e1f-a588-7dab727b34fc")),
        [Legs.CanterOff] = ("canter_off", new("9c934ec5-10e7-58fb-ac71-e97b1fdda4b6")),
        [Legs.GallopOff] = ("gallop_off", new("e258b2b6-7aad-5dfb-80c9-7071b44034e8")),
        [Legs.Leap] = ("leap", new("ae6df1b8-46f3-58f6-a762-fa429d7b2920")),
        [Legs.Hop] = ("jump", new("464d2941-3635-5fc7-9a4e-ec469c6631b8")),
        [Legs.Fall] = ("jump_air", new("f2dc3a8c-42cb-5363-ab89-8dcff6784488")),
        [Legs.LandRunning] = ("land_run", new("6624ba15-8149-516c-b321-760c7388fcce")),
        [Legs.LandRunningOff] = ("land_run_off", new("89f2172a-0f91-5af3-bcd7-855f3be271e1")),
        [Legs.Land] = ("land", new("ca83c4d4-bdca-5487-97b4-f7afe3fa5acd")),
        [Legs.Stop] = ("stop", new("da348fcc-493f-5916-94b7-828aec71ea96")),
        [Legs.StopShort] = ("stop_short", new("facea6db-4d05-5b72-bb57-71f16138abdf")),
        [Legs.Wade] = ("wade", new("9f2cee26-16ed-5e35-9b1c-0e44a74af32b")),
        [Legs.Swim] = ("swim", new("b0a9d113-6a66-5c63-9c71-c46d073dc996")),
        [Legs.Tread] = ("tread", new("60627da8-f4ee-580b-ab59-b68253928973")),
    };

    private static readonly uint[] Ids = [.. Enum.GetValues<Legs>().Select(legs => legs switch
    {
        Legs.Stand => IdleId,
        Legs.Walk => WalkId,
        Legs.Canter => RunId,
        Legs.Gallop => SprintId,
        _ => PlayerAnimStates.IdOf(Ours[legs].State),
    })];

    internal static uint IdOf(Legs legs) => Ids[(int)legs];

    /// <summary>A state in which no hoof reaches the ground for the water: swimming, treading, and the strokes of one that is at home there.</summary>
    internal static bool Afloat(uint state)
    {
        if (state == IdOf(Legs.Swim) || state == IdOf(Legs.Tread)) return true;
        foreach (var mount in Mounts.All)
            if (mount.Reins.Swimmer?.Owns(state) == true) return true;
        return false;
    }

    /// <summary>What a state of the graph shows; null for one that isn't of the legs, or has more than one gait in it (<see cref="Goes.Plain"/>).</summary>
    internal static Legs? LegsOf(uint state) => Array.IndexOf(Ids, state) is var at and >= 0 ? (Legs)at : null;

    /// <summary>The name of the clip, as the graph and the animals' files have it.</summary>
    internal static string NameOf(Legs legs) => legs switch
    {
        Legs.Stand => "idle",
        Legs.Walk => "walk",
        Legs.Canter => "canter",
        Legs.Gallop => "gallop",
        _ => Ours[legs].Name,
    };

    /// <summary>The gait that Kiln's own gait driver shows. Standing and turning on the spot are both <see cref="HorseGait.Standing"/>.</summary>
    internal static HorseGait GaitOf(uint state) => LegsOf(state) switch
    {
        Legs.Walk => HorseGait.Walk,
        Legs.Trot => HorseGait.Trot,
        Legs.Canter or Legs.CanterOff => HorseGait.Canter,
        Legs.Gallop or Legs.GallopOff => HorseGait.Gallop,
        _ => HorseGait.Standing,
    };
}
