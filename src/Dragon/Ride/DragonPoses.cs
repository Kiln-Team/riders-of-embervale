// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How a rider sits on the dragon: astride her neck, their hands on the two spikes that stand up before them. The clips are models/dragon-rider-clips.glb, made for the frame of the joint
/// that carries them (<see cref="DragonMeasures.RiderTurn"/>), so none of those for a saddle fits here.</summary>
internal static class DragonPoses
{
    internal const string Prefix = "dragon_", Sits = Prefix + "sit", Lying = Prefix + "lie", Rising = Prefix + "gets_up", Waking = Prefix + "wakes", Leaping = Prefix + "takes_off";
    /// <summary>Seconds that go into the seat of one who lies down, and out of it again: her neck comes up behind them as slowly.</summary>
    private const double LiesDownIn = 0.5;
    /// <summary>Seconds that go into one that answers a key: it is as short as her own answer. The same where her neck comes up or goes down under them at once: those begin in the picture they sit in. And into leaning with her.</summary>
    private const double AnswersIn = 0.15, LeansIn = 0.4;
    /// <summary>And into the climb onto her, out of the last step of the walk to her: that foot is down already.</summary>
    private const double ClimbsIn = 0.15;
    /// <summary>A second state with the same clip, for one that comes right after itself: the state that is shown can't begin again.</summary>
    internal const string Again = "_again";

    /// <summary>The clips there are, by the GUIDs art/dragon/riders.py gives them, and a short name for each. On the player's graph they lie in the states of <see cref="RiderRoom"/>.</summary>
    internal static readonly IReadOnlyList<(string Name, string State, string Clip)> Clips =
    [
        (Sits, "vsit", "8c1485c4-dbd2-5530-83bd-253d22f3c180"),
        ("dragon_low", "vlow", "b149e0ca-5995-5bfa-a635-6afc62f21042"),
        ("dragon_roll_left", "vrl", "dc3d2841-4e30-5ee0-9954-164a203bbff9"),
        ("dragon_roll_right", "vrr", "a3010793-9e68-5282-93db-c9e0e9f0a315"),
        ("dragon_stop", "vst", "c0a247b8-46c4-5af8-8bf4-5bccd2550d72"),
        ("dragon_surge", "vsu", "319aaf43-6949-5e9f-ac13-11743956a158"),
        ("dragon_slip", "vsl", "b4889784-9d36-589d-b8a5-afc15d5c06ae"),
        ("dragon_thrown", "vth", "0d2744b5-3586-595c-9a9e-cdc8d4cc077b"),
        ("dragon_hand", "vha", "4aaa01fa-a56a-5b8b-bed5-1d6b08a521d4"),
        ("dragon_hop_on", "vho", "512ca38e-d713-5f2e-9f13-b131916f79e9"),
        ("dragon_climb", "vcl", "6daab60a-eb5b-58b1-ba0a-3ebd33f14aed"),
        ("dragon_climb_right", "vcr", "00681e54-ee49-5eb9-b935-b8a98fe8410e"),
        ("dragon_land", "vla", "2285484f-d2e8-5e50-95f6-c552ba09b266"),
        ("dragon_land_beat", "vlb", "aeb05e41-36b1-5a7d-ba94-905ef3c84c7a"),
        ("dragon_get_off", "vgo", "cb20d7e3-2af2-547f-9218-6c5ce0e6b0cf"),
        ("dragon_get_off_right", "vgr", "1eaa52a7-6af5-5be8-837e-ed461f65a5e9"),
        ("dragon_finish", "vfi", "4d78693a-ef21-5e9b-a707-5741c8d5ad6c"),
        (Lying, "vli", "d3b24907-b5af-5587-8c0d-3eebe0f43958"),
        ("dragon_go", "vgo1", "94841b05-733c-5457-8eb1-5d7b204e21d4"),
        ("dragon_over_left", "vol1", "f3d06498-bc30-5c55-a608-238b740fafcf"),
        ("dragon_over_right", "vor1", "05afadd4-f871-5c1e-b929-c3b7f5cf0e8f"),
        ("dragon_brake", "vbr1", "bf0fdd8c-51a1-5839-8698-5398d42771a7"),
        ("dragon_pull", "vpu1", "ac558086-e6ba-5bd8-b36e-969250939f90"),
        ("dragon_lift", "vup1", "69207789-ad31-5b26-9b66-10112cf4a26b"),
        ("dragon_bump", "vbu1", "c3355fcb-4b48-54ba-a718-39ed79e4c207"),
        ("dragon_lean_left", "vel", "886ea253-4d9f-55fc-b049-2175a3424f3a"),
        ("dragon_lean_right", "ver", "8338d000-04f9-5ef5-9b78-e97fe1afd3b4"),
        ("dragon_ride", "vri", "c7254649-c9f3-55ed-91a8-0217948d3f1d"),
        ("dragon_lies_down", "vld", "e756dab0-45bd-5e17-b966-b1a47f916b16"),
        (Rising, "vgu", "03addd57-1a88-52b2-9f5f-c1b137f86711"),
        (Waking, "vwk", "5920102d-88e9-5c45-b7e9-af16e66e4a12"),
        (Leaping, "vto", "9cc99d82-e6fa-5c5f-ae2c-7950497559d6"),
    ];

    /// <summary>Every state there is: those, and the second one of each answer to a key.</summary>
    internal static readonly IReadOnlyList<(string Name, string State, string Clip)> States = [.. Clips, .. Clips.Where(c => c.State[^1] == '1').Select(c => (c.Name + Again, c.State[..^1] + '2', c.Clip))];

    internal static IEnumerable<string> All => States.Select(c => c.Name);

    /// <summary>The state of a clip; null: none of these.</summary>
    internal static string? StateOf(string clip) => States.FirstOrDefault(c => c.Name == clip).State;

    /// <summary>It answers a key, and begins in the same step as she does.</summary>
    internal static bool Answers(string clip) => StateOf(clip) is [.., '1' or '2'];

    /// <summary>With her, to the side.</summary>
    internal static bool Leans(string clip) => clip.StartsWith(Prefix + "lean_", StringComparison.Ordinal);

    /// <summary>Seconds the body takes to go over into it.</summary>
    internal static double BlendsIn(string clip) => clip == Lying ? LiesDownIn : Answers(clip) || clip is Rising or Waking or Leaping ? AnswersIn : Leans(clip) ? LeansIn : clip.StartsWith(Prefix + "climb", StringComparison.Ordinal) ? ClimbsIn : Mounts.Winged.Air!.Looks.RiderBlendIn;

    /// <summary>What is shown for one that this game doesn't have: flat on her neck where she tears at them, else sitting still.</summary>
    internal static string Instead(string clip) => clip.StartsWith("dragon_go", StringComparison.Ordinal) || clip.StartsWith("dragon_over", StringComparison.Ordinal) || clip.StartsWith("dragon_pull", StringComparison.Ordinal) || clip == Leaping ? "dragon_low" : Sits;

    /// <summary>One that isn't made yet is that of sitting still.</summary>
    /// <param name="pose">What they do.</param>
    /// <param name="again">The same one as before, from its beginning.</param>
    internal static string Of(RidePose pose, bool again = false)
    {
        var name = Prefix + pose switch
        {
            RidePose.Low => "low",
            RidePose.LeansLeft => "roll_left",
            RidePose.LeansRight => "roll_right",
            RidePose.Braces => "stop",
            RidePose.Surges => "surge",
            RidePose.Slips => "slip",
            RidePose.Thrown => "thrown",
            RidePose.LaysHand => "hand",
            RidePose.HopsOn => "hop_on",
            RidePose.ClimbsOn => "climb",
            RidePose.Lands => "land",
            RidePose.LandsFast => "land_beat",
            RidePose.GetsOff => "get_off",
            RidePose.Lies => "lie",
            RidePose.Goes => "go",
            RidePose.GoesOverLeft => "over_left",
            RidePose.GoesOverRight => "over_right",
            RidePose.Brakes => "brake",
            RidePose.Pulls => "pull",
            RidePose.Lifts => "lift",
            RidePose.Bumps => "bump",
            RidePose.LeansInLeft => "lean_left",
            RidePose.LeansInRight => "lean_right",
            RidePose.Rides => "ride",
            RidePose.LiesDown => "lies_down",
            RidePose.GetsUp => "gets_up",
            RidePose.Wakes => "wakes",
            RidePose.TakesOff => "takes_off",
            _ => "sit",
        };
        return StateOf(name) is null ? Sits : again && StateOf(name + Again) is not null ? name + Again : name;
    }

    internal static void Report(Logger log)
    {
        var missing = States.Select(c => (c.Name, Info: PlayerAnimStates.Find(SaddlePolicy.ModId, RiderClips.StateFor(c.Name)))).Where(p => p.Info is not { Kind: PlayerAnimStateKind.Pose, Status: PlayerAnimStateStatus.Live }).ToArray();
        if (missing.Length == 0) log.Info($"All {States.Count} poses of a dragon's rider are live.");
        else log.Warn($"Poses of a dragon's rider that aren't live here, they sit as on a pegasus: {string.Join("; ", missing.Select(m => $"{m.Name} ({m.Info?.Reason ?? "not defined in this boot"})"))}");
    }
}
