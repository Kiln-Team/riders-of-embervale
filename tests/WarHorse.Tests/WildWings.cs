// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;

namespace WarHorse.Tests;

/// <summary>The pegasus and its life in the wild as its file has it, and with what a test changes laid over it.</summary>
internal static class WildWings
{
    internal const string Key = "pegasus", Coat = "pegasus";

    internal static string Text(Action<JsonObject>? change = null)
    {
        var mine = (JsonObject)JsonNode.Parse(Mounts.Files()[Key])!;
        change?.Invoke((JsonObject)mine["parts"]!["herds"]!);
        return mine.ToJsonString();
    }

    /// <summary>It lives in the wild until the answer is disposed of.</summary>
    internal static IDisposable Lives(Action<JsonObject>? change = null) => Mounts.With(Key, Text(change));

    internal static WildLife Life => Mounts.Find(Key)?.Wild ?? throw new InvalidOperationException($"no wild pegasus: {string.Join("; ", Mounts.Faults)}");
}
