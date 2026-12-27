// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;

namespace WarHorse.Tests;

/// <summary>
/// The crocodile as it will be once the clips of its taming are in the package: its own file with what the move "taming" of mounts/drafts/croc.code.json lays over it (art/kit/game.py does the same then). The lengths are
/// those its maker gave (out/mounts/water/NOTES.md). When the file has it all itself this changes nothing in it.
/// </summary>
internal static class WildCroc
{
    internal const string Key = "croc", Coat = "croc-swamp";

    private static readonly Dictionary<string, double> s_seconds = new()
    {
        ["meat_in"] = 1.6, ["meat"] = 4.2, ["meat_out"] = 3, ["buck_in"] = 2, ["buck_set"] = 2.4, ["buck_left"] = 2.4, ["buck_right"] = 2.4, ["buck_left_held"] = 2.4, ["buck_right_held"] = 2.4, ["buck_won"] = 4.2,
    };

    /// <param name="change">Something else about its herds, for one test.</param>
    internal static string Text(Action<JsonObject>? change = null)
    {
        var mine = (JsonObject)JsonNode.Parse(Mounts.Files()[Key])!;
        var draft = JsonNode.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "mounts", "drafts", $"{Key}.code.json")))!;
        Lay(mine, (JsonObject)draft["moves"]!["taming"]!["lay"]!);
        mine["sounds"]!["warns"] = draft["sounds"]!["warns"]!.DeepClone();
        var seconds = (JsonObject)mine["made"]!["seconds"]!;
        foreach (var (clip, lasts) in s_seconds)
            if (seconds[clip] is not JsonValue there || !there.TryGetValue(out double _)) seconds[clip] = lasts;
        change?.Invoke((JsonObject)mine["parts"]!["herds"]!);
        return mine.ToJsonString();
    }

    /// <summary>It lives in the wild until the answer is disposed of.</summary>
    internal static IDisposable Lives(Action<JsonObject>? change = null) => Mounts.With(Key, Text(change));

    internal static WildLife Life => Mounts.Find(Key)?.Wild ?? throw new InvalidOperationException($"no wild crocodile: {string.Join("; ", Mounts.Faults)}");

    private static void Lay(JsonObject under, JsonObject over)
    {
        foreach (var (name, value) in over)
            if (value is JsonObject table && under[name] is JsonObject there) Lay(there, table);
            else under[name] = value?.DeepClone();
    }
}
