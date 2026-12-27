// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>What a rider without a saddle does on a horse that bucks.</summary>
/// <param name="Name">One of <see cref="WildPoses"/>.</param>
/// <param name="StartsIn">Seconds until it begins, together with the horse's clip under it; less than 0: so long ago.</param>
/// <param name="Lean">X to the right, Y ahead, each -1 to 1.</param>
internal readonly record struct BarePose(string Name, double StartsIn, Vector2 Lean);

/// <summary>Into which clips a pose on a bare back is mixed, besides its own: how the rider leans to either side, and ahead or back.</summary>
[Flags]
internal enum LeanWays { None, ToTheSide = 1, AheadOrBack = 2, All = ToTheSide | AheadOrBack }

/// <summary>
/// The poses on the bare back of a wild horse (art/anim/bareback.py). Each has the same length as the horse's clip it is made on, and both begin at one moment of the server's clock.
/// Another animal that bucks does it with clips of these names and lengths, and has these poses among its own rider's clips; the names here are without the animal's (<see cref="RiderClips.Full"/>).
/// While it throws, the pose is mixed of five clips by two numbers, how far the rider leans to the side and how far ahead; the legs are the same in all five.
/// Kiln has all this from 33.28 on. What asks for it stands in methods of its own that a Kiln before that never runs into: there these poses are not live.
/// </summary>
internal static class WildPoses
{
    internal const string Prefix = "bare_", ToTheSide = "side", AheadOrBack = "ahead";
    /// <summary>The seats of one that is won in the air. They are no parts of its bucking: each goes round for as long as it is asked for, as that seat under a saddle does (<see cref="AirLooks"/>).</summary>
    internal const string InTheAir = Prefix + "air_";
    /// <summary>Two of them have no twin under a saddle (<see cref="SkyRide"/>): off its back by the mane as it drops from under them, and as it flings itself about between two figures.</summary>
    internal const string Falls = InTheAir + "falls", Flings = InTheAir + "flings";
    /// <summary>The game's own smoothing of the two numbers. The server moves them softly already; the other screens get them in steps.</summary>
    private const double Smooths = 0.1;
    /// <summary>Under the rider the horse goes over into its next clip in this time too (blocks/animations.json).</summary>
    internal const float WithTheHorse = 0.15f;
    /// <summary>Whoever leans out of the way of a sting has 0.15 s for it (<see cref="StabRide"/>).</summary>
    private const float OutOfTheWay = 0.08f;

    /// <summary>For each clip of the bucking horse the one of its rider: "buck_left", "bare_left".</summary>
    internal static string Of(string horse) => Prefix + (horse.StartsWith("buck_", StringComparison.Ordinal) ? horse["buck_".Length..] : horse);
    internal static bool Is(string pose) => pose.StartsWith(Prefix, StringComparison.Ordinal);
    /// <summary>One that begins on the server's clock, together with the animal's clip under it, or before it (<see cref="Offers"/>).</summary>
    internal static bool IsTimed(string pose) => pose == Offers || Is(pose) && !pose.StartsWith(InTheAir, StringComparison.Ordinal);
    /// <summary>The same of one by its whole name, wherever it lies. To any other Kiln gives no start: it refuses the whole pose.</summary>
    internal static bool HasStart(string full) => RiderRoom.Of(full)?.State.Timed ?? (HarpoonPoses.IsTimed(full) || IsTimed(RiderClips.BareOf(full)));

    /// <summary>Those that follow the lean.</summary>
    internal static readonly IReadOnlyList<string> Swaying = [Of(HorseClips.Waits), .. Enum.GetValues<BuckThrow>().Where(kind => kind != BuckThrow.Leap).Select(kind => Of(WildClips.Of(kind)))];

    /// <summary>Up onto its back, without a stirrup, instead of a clip of <see cref="MountTimes.UpClip"/>.</summary>
    internal static string Up(string clip) => clip.Replace("saddle_up_", Prefix + "on_", StringComparison.Ordinal);

    /// <summary>One of those: all of them share one state (<see cref="RiderRoom"/>).</summary>
    internal static bool IsUp(string pose) => pose.StartsWith(Prefix + "on_", StringComparison.Ordinal);
    /// <summary>Thrown off its back, or down from it.</summary>
    internal static bool IsOff(string pose) => pose.StartsWith(Prefix + "off_", StringComparison.Ordinal) || pose.StartsWith(Prefix + "down_", StringComparison.Ordinal);
    /// <summary>Down from its back without a saddle under them, instead of a clip of <see cref="MountTimes.DownClip"/>, for an animal whose rider has one: a saddle is higher than the back.</summary>
    internal static string Down(string clip) => clip.Replace("saddle_down_", Prefix + "down_", StringComparison.Ordinal);

    /// <summary>All that somebody needs on one animal: those of <see cref="Swaying"/>, and others of one clip, which are played once and hold their last picture until the next one comes.</summary>
    /// <remarks>Onto a wild one people get on from close by: the long ways round have no clips without a saddle.</remarks>
    internal static string[] On(bool bucks, MountTimes times)
    {
        MountSide[] sides = [MountSide.Left, MountSide.Right];
        return
        [
            .. bucks ? [.. Swaying, Of(HorseClips.Gathers), Of(HorseClips.GivesUp)] : Array.Empty<string>(),
            .. bucks && times.HasFall ? sides.Select(MountTimes.FallClip) : [],     // the numbers of a fall alone don't throw anybody
            .. bucks ? sides.SelectMany(side => times.WalkUps.Where(walk => walk.Round is null).Select(walk => Up(MountTimes.UpClip(side, walk)))) : [],
        ];
    }

    /// <summary>Not on a horse at all: they stand before it, <see cref="WildLife.ComesTo"/> away, and hold out an open hand (art/anim/feeding.py). The same before every animal
    /// that has no clip of its own for it (<see cref="RiderClips.OnFoot"/>).</summary>
    internal const string Offers = "feed";
    internal static string OffersTo(Mount mount) => mount.Rider.OnFoot.Contains(Offers) ? mount.Rider.Full(Offers) : Offers;

    private static IEnumerable<(RiderClips On, string Name)> Each => Mounts.All.SelectMany(mount => mount.Rider.Bare.Concat(mount.Rider.OnFoot).Select(name => (On: mount.Rider, Name: name))).DistinctBy(one => one.On.Full(one.Name));

    /// <summary>Those on all animals, each under its whole name.</summary>
    internal static IEnumerable<string> All => [.. Each.Select(one => one.On.Full(one.Name)), Offers];

    /// <summary>How this one, by its whole name, is mixed by the lean. An animal that throws them about as it runs (<see cref="RunPoses"/>) has clips by the same names, one each, in the states its rider's poses share.</summary>
    /// <param name="on">Whose rider.</param>
    internal static LeanWays LeansOf(string pose, RiderClips on) =>
        on.InTheAir.TryGetValue(pose, out var ways) ? ways : Swaying.Contains(RiderClips.BareOf(pose)) && RiderRoom.Of(pose) is null ? LeanWays.All : LeanWays.None;

    /// <summary>Every clip that a pose is made of, as art/make_rider_pose.py names them, by whole names.</summary>
    internal static IEnumerable<string> ClipsOf(string pose)
    {
        var ways = LeansOf(pose, Each.FirstOrDefault(one => one.On.Full(one.Name) == pose).On ?? Mounts.Default.Rider);
        return [pose, .. ways.HasFlag(LeanWays.ToTheSide) ? [pose + "_to_left", pose + "_to_right"] : Array.Empty<string>(), .. ways.HasFlag(LeanWays.AheadOrBack) ? [pose + "_to_ahead", pose + "_to_back"] : Array.Empty<string>()];
    }

    /// <param name="on">Whose rider; null: the first animal's.</param>
    internal static PlayerAnimPose Pose(string name, RiderClips? on = null)
    {
        on ??= Mounts.Default.Rider;
        var pose = new PlayerAnimPose(on.StateOf(name));
        pose = !IsTimed(name) ? pose with { Loop = true, BlendIn = (float)on.AirFadeOf(name) } : pose with
        {
            Loop = name == Of(HorseClips.Waits), Timed = true,
            BlendIn = name.StartsWith(Prefix + "lean_", StringComparison.Ordinal) ? OutOfTheWay : HorseClips.Timed.Concat(HorseClips.TimedOfOthers).Any(c => Of(c.Name) == name) ? WithTheHorse : 0.2f,
        };
        var ways = LeansOf(on.Full(name), on);
        if (ways == LeanWays.None) return pose with { Clip = on.ClipOf(name) };
        var ahead = Mixed(AheadOrBack, "back", "ahead");
        var side = Mixed(ToTheSide, "left", "right");
        if (ways != LeanWays.All) return pose with { Blend = Sits(ways == LeanWays.ToTheSide ? side : ahead) };
        side.Nested["0"] = Sits(ahead);
        return pose with { Blend = side };

        PlayerAnimBlend Mixed(string by, string least, string most) =>
            new() { Input = by, Smoothing = Smooths, Clips = new Dictionary<string, string> { ["-1"] = on.ClipOf($"{name}_to_{least}"), ["1"] = on.ClipOf($"{name}_to_{most}") } };
        PlayerAnimBlend Sits(PlayerAnimBlend blend)
        {
            blend.Clips["0"] = on.ClipOf(name);
            return blend;
        }
    }

    internal static void Define(BootContext boot, Logger log)
    {
        try { Stage(boot, log); }
        catch (Exception e) when (e is MissingMethodException or TypeLoadException) { log.Info("This Kiln can't start a horse and its rider together, so a wild horse bucks with the clips of a ridden one."); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Stage(BootContext boot, Logger log)
    {
        foreach (var (on, name) in Each.Where(one => RiderRoom.Of(one.On.Full(one.Name)) is null).Append((Mounts.Default.Rider, Offers)))
        {
            var result = PlayerAnimStates.DefinePlayerPose(boot, Pose(name, on));
            if (result.Status != PlayerAnimStateStatus.Pending && !result.Ok) log.Warn($"The rider's pose '{on.Full(name)}' could not be staged: {result.Reason}");
        }
    }

    /// <summary>Every pose of ours is asked for here, for only here is it known which of them have a start.</summary>
    /// <param name="full">By its whole name.</param>
    /// <param name="startsIn">Seconds until it begins; less than 0: it has begun that long ago. Of no matter to one without a start.</param>
    internal static AnimationRequest Request(EntityId rider, string full, double startsIn) =>
        HasStart(full) ? RequestFrom(rider, full, startsIn) : PlayerAnimStates.RequestPose(rider, RiderClips.StateFor(full));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static AnimationRequest RequestFrom(EntityId rider, string full, double startsIn) =>
        PlayerAnimStates.RequestPoseFrom(rider, RiderClips.StateFor(full), AnimationStart.In(TimeSpan.FromSeconds(startsIn)));

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Set(AnimationLease pose, string input, float value) => PlayerAnimStates.SetPoseInput(pose, input, value);

    internal static void Report(Logger log)
    {
        var missing = All.Select(name => (Name: name, Info: PlayerAnimStates.Find(SaddlePolicy.ModId, RiderClips.StateFor(name))))
            .Where(p => p.Info is not { Kind: PlayerAnimStateKind.Pose, Status: PlayerAnimStateStatus.Live }).ToArray();
        if (missing.Length == 0) log.Info($"All {All.Count()} poses on a wild horse are live.");
        else log.Warn($"Poses not live here, riders of wild horses sit without them: {string.Join("; ", missing.Select(m => $"{m.Name} ({m.Info?.Reason ?? "not defined in this boot"})"))}");
    }
}
