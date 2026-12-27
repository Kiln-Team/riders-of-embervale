// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;

namespace WarHorse;

/// <summary>
/// The names our clips go by on the player's animation graph. Kiln's handshake lists the first 128 states of all mods by name in one text of at most 4096 bytes:
/// with the clips' own names ours alone made it longer, the server dropped the handshake, and no message of any mod reached that player any more.
/// So each is at most five letters long: "saddle_aims_canter_left_0" is "acl0", "saddle_aim_bow_l90_u35" is "bl9u".
/// </summary>
internal static class RiderStates
{
    internal const int Longest = 5;

    private static readonly FrozenDictionary<string, string> Short = new Dictionary<string, string>
    {
        ["aims"] = "a", ["aim"] = "", ["bow"] = "b", ["staff"] = "s", ["beam"] = "m", ["high"] = "h", ["cast"] = "m", ["lower"] = "low", ["turn"] = "t",
        ["walk"] = "w", ["trot"] = "t", ["canter"] = "c", ["gallop"] = "g", ["off"] = "o", ["left"] = "l", ["right"] = "r",
        ["rear"] = "re", ["kick"] = "ki", ["jump"] = "ju", ["leap"] = "le", ["land"] = "ln", ["run"] = "r", ["stop"] = "st", ["short"] = "s", ["swim"] = "sw", ["tread"] = "td", ["up"] = "u", ["down"] = "d",
        ["l90"] = "l9", ["l60"] = "l6", ["l30"] = "l3", ["r30"] = "r3", ["r60"] = "r6", ["r90"] = "r9", ["u35"] = "u", ["d30"] = "d",
        ["air"] = "y", ["glide"] = "g", ["flap"] = "f", ["hard"] = "h", ["hover"] = "o", ["brake"] = "b", ["takeoff"] = "t", ["landing"] = "l", ["offrun"] = "q", ["downrun"] = "e", ["stoop"] = "z", ["surge"] = "x", ["again"] = "v", ["roll"] = "k", ["struck"] = "j", ["crash"] = "n", ["falls"] = "u", ["flings"] = "p", ["wateroff"] = "wo", ["waterin"] = "wi",
        ["buck"] = "b", ["hop"] = "h", ["on"] = "",
        ["lean"] = "i", ["stab"] = "a", ["sting"] = "z", ["stuck"] = "k", ["free"] = "f", ["alert"] = "q",
        ["hit"] = "x", ["back"] = "b", ["heavy"] = "h", ["knife"] = "k", ["knives"] = "kk", ["guard"] = "g", ["single"] = "1", ["both"] = "2", ["slow"] = "s", ["fast"] = "f",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>The state of a clip, by the clip's name ("saddle_…"; those without a saddle, "bare_…", begin with an n).</summary>
    internal static string NameOf(string clip) =>
        clip == RiderPose.Sit ? "sit" : clip == WildPoses.Offers ? clip : DragonPoses.StateOf(clip) ?? HarpoonPoses.StateOf(clip) ?? string.Concat(clip.Split('_').Skip(1).Select(w => Short.GetValueOrDefault(w, w)).Prepend(WildPoses.Is(clip) ? "n" : ""));

    /// <summary>Every state this mod puts on the player's graph, each once.</summary>
    internal static IEnumerable<string> All => RiderPose.Clips.Concat(RiderPose.Others).Select(c => c.Name).Concat(WildPoses.All).Concat(DragonPoses.All).Concat(HarpoonPoses.All).Select(RiderClips.StateFor).Distinct(StringComparer.Ordinal).Concat(SaddleAim.States.Concat(SaddleFight.States).Select(s => s.State.Name)).Concat(HuntFalls.States.Select(s => s.Name));

    /// <summary>One line at the start: how many poses we asked for and how many have a place on the player's graph; those that have none by name, with Kiln's reason.</summary>
    internal static void Report(Logger log)
    {
        var asked = All.Select(state => (State: state, Info: PlayerAnimStates.Find(SaddlePolicy.ModId, state))).ToArray();
        var (text, without) = Places([.. asked.Select(one => (one.State, one.Info is { Status: PlayerAnimStateStatus.Live }, one.Info?.Reason))]);
        if (without) log.Warn(text);
        else log.Info(text);
    }

    internal static (string Text, bool Without) Places(IReadOnlyList<(string State, bool Live, string? Reason)> asked)
    {
        var without = asked.Where(one => !one.Live).GroupBy(one => one.Reason is { Length: > 0 } reason ? reason : "not defined in this boot").ToArray();
        var text = $"Riders' poses: {asked.Count} asked for, {asked.Count(one => one.Live)} have a place on the player's graph.";
        return without.Length == 0 ? (text, false)
            : ($"{text} Without one: {string.Join("; ", without.Select(why => $"{string.Join(", ", why.Select(one => Within(one.State)))} ({why.Key})"))}", true);
    }

    // What a shared one stands for: "z07 (croc/saddle_swim, fox/saddle_swim)".
    private static string Within(string state) =>
        RiderRoom.States.FirstOrDefault(shared => shared.Name == state) is not { Seats: var seats } ? state
            : seats.Count > 6 ? $"{state} [{seats[0].Full} and {seats.Count - 1} more]" : $"{state} [{string.Join(", ", seats.Select(seat => seat.Full))}]";
}
