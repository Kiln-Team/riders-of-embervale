// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;

namespace WarHorse.Tests;

/// <summary>
/// The scorpion as it will be once the clips of its fight are in the package: its own file with what the moves "fights alone" and "stabs its rider" of mounts/drafts/scorpion.code.json lay over it, as
/// <see cref="WildCat"/> does it for the leopard. The lengths are those its maker gave (out/mounts/scorpion/NOTES.md).
/// </summary>
internal static class WildSting
{
    internal const string Key = "scorpion", Coat = "scorpion-desert";

    private static readonly Dictionary<string, double> s_seconds = new()
    {
        ["alert"] = 6, ["idle_winded"] = 4, ["lie"] = 10, ["get_up"] = 2.2, ["lie_down"] = 3.2, ["claw_left"] = 1.15, ["claw_right"] = 1.15, ["sting_ready"] = 1.1, ["sting_strike"] = 1.2167, ["sting_strike_miss"] = 1.0167, ["sting_stuck"] = 3.2,
        ["sting_free"] = 1.35, ["sting_hold"] = 2, ["stab_left"] = 1.4, ["stab_right"] = 1.4,
    };

    /// <param name="change">Something else about it, for one test.</param>
    internal static string Text(Action<JsonObject>? change = null)
    {
        var mine = (JsonObject)JsonNode.Parse(Mounts.Files()[Key])!;
        var moves = JsonNode.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "mounts", "drafts", $"{Key}.code.json")))!["moves"]!;
        foreach (var move in new[] { "fights alone", "stabs its rider" }) WildCat.Lay(mine, (JsonObject)moves[move]!["lay"]!);
        var seconds = (JsonObject)mine["made"]!["seconds"]!;
        foreach (var (clip, lasts) in s_seconds)
            if (seconds[clip] is not JsonValue there || !there.TryGetValue(out double _)) seconds[clip] = lasts;
        change?.Invoke((JsonObject)mine["parts"]!["herds"]!);
        return mine.ToJsonString();
    }

    /// <summary>It lives in the wild until the answer is disposed of.</summary>
    internal static IDisposable Lives(Action<JsonObject>? change = null) => Mounts.With(Key, Text(change));

    internal static WildLife Life => Mounts.Find(Key)?.Wild ?? throw new InvalidOperationException($"no wild scorpion: {string.Join("; ", Mounts.Faults)}");
}
