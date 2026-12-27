// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;

namespace WarHorse.Tests;

/// <summary>
/// The snow leopard as she will be once the clips of her hunt are in the package: her own file with what the moves "hunted" and "thrown about" of mounts/drafts/leopard.code.json lay over it (art/kit/game.py does the
/// same then). The lengths are those her maker gave (out/mounts/leopard/TAMING.md). When the file has the hunt itself this changes nothing in it.
/// </summary>
internal static class WildCat
{
    internal const string Key = "leopard", Coat = "leopard-snow";

    private static readonly Dictionary<string, double> s_seconds = new()
    {
        ["stalk"] = 3.2, ["crouch"] = 4, ["crouch_wiggle"] = 1.7, ["whirl_left"] = 1.1, ["whirl_right"] = 1.1, ["hiss"] = 1.8, ["sit_down"] = 1.9, ["sit_watch"] = 6, ["sit_up"] = 1.6, ["eat_hand"] = 4.8,
        ["throw_left"] = 0.8, ["throw_right"] = 0.8, ["throw_left_round"] = 0.8, ["throw_right_round"] = 0.8,
    };

    private const string Knocks = """{"clips": ["player_knocked", "player_gets_up"], "gets_up": [0.95, 1.05], "walks_after": 0.8, "away": [2.5, 1.45], "room": 1.2}""";

    /// <param name="change">Something else about her herds, for one test.</param>
    internal static string Text(Action<JsonObject>? change = null)
    {
        var mine = (JsonObject)JsonNode.Parse(Mounts.Files()[Key])!;
        var moves = JsonNode.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "mounts", "drafts", $"{Key}.code.json")))!["moves"]!;
        foreach (var move in new[] { "hunted", "thrown about" }) Lay(mine, (JsonObject)moves[move]!["lay"]!);
        var seconds = (JsonObject)mine["made"]!["seconds"]!;
        foreach (var (clip, lasts) in s_seconds)
            if (seconds[clip] is not JsonValue there || !there.TryGetValue(out double _)) seconds[clip] = lasts;
        // And whom she hits goes down on their back, once those two clips are there too (out/mounts/code/LEOPARD-TAMING.md).
        var leap = (JsonObject)mine["parts"]!["herds"]!["hunts"]!["leap"]!;
        if (!leap.ContainsKey("knocks")) leap["knocks"] = JsonNode.Parse(Knocks);
        change?.Invoke((JsonObject)mine["parts"]!["herds"]!);
        return mine.ToJsonString();
    }

    /// <summary>She lives in the wild until the answer is disposed of.</summary>
    internal static IDisposable Lives(Action<JsonObject>? change = null) => Mounts.With(Key, Text(change));

    internal static WildLife Life => Mounts.Find(Key)?.Wild ?? throw new InvalidOperationException($"no wild leopard: {string.Join("; ", Mounts.Faults)}");

    internal static void Lay(JsonObject under, JsonObject over)
    {
        foreach (var (name, value) in over)
            if (value is JsonObject table && under[name] is JsonObject there) Lay(there, table);
            else under[name] = value?.DeepClone();
    }
}
