// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A player's PC cooks the graphs and the horse's skeleton anew from the recipe. Ours have more in them (art/anim/turn_graph.py), so they ship in assets/graphs. Of two files with one id Kiln serves the one that
/// assets.json names later. A cook that finds a line of its own missing or changed writes all of its lines at the end, and then the plain graphs would win without a word: no saved hit poses, no hind legs in the air.</summary>
public sealed class OwnGraphsTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks"))) return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("Could not locate the WarHorse repository.");
    }

    [Fact]
    public void OurGraphsComeLastInThePackagesList()
    {
        using var list = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", "assets.json")));
        var all = list.RootElement.GetProperty("entries").EnumerateArray().Where(e => e.GetProperty("kind").GetString() == "resource").Select(e => (Key: (e.GetProperty("guid").GetGuid(), e.GetProperty("type").GetString(), e.GetProperty("part").GetInt32()), File: e.GetProperty("file").GetString()!)).ToArray();
        var twice = all.GroupBy(e => e.Key).Where(g => g.Count() > 1).ToArray();
        Assert.Equal(["graph_pegasus-bare.bin", "graph_pegasus-bare.pegasus-body.bin", "graph_pegasus-moves.bin", "graph_pegasus-moves.pegasus-body.bin", "graph_warhorse-bare.bin", "graph_warhorse-bare.warhorse-body.bin", "graph_warhorse-moves.bin", "graph_warhorse-moves.warhorse-body.bin", "warhorse.skeleton.bin"],
            twice.Select(g => Path.GetFileName(g.First().File)).Order(StringComparer.Ordinal));
        Assert.All(twice, g => Assert.Equal([$"cooked/{Path.GetFileName(g.First().File)}", $"graphs/{Path.GetFileName(g.First().File)}"], g.Select(e => e.File)));
        Assert.All(all[^twice.Length..], e => Assert.StartsWith("graphs/", e.File, StringComparison.Ordinal));
        // Whatever the cook doesn't make itself is not in its folder: it would be gone on the player's PC.
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(Root, "assets", "cooked"), "*-bare.*.bin").Where(f => Path.GetFileName(f).StartsWith("clip_", StringComparison.Ordinal)));
        Assert.DoesNotContain(all, e => e.File == "graphs/feet_warhorse.bin");
        Assert.False(File.Exists(Path.Combine(Root, "assets", "graphs", "feet_warhorse.bin")));
        foreach (var graph in new[] { "warhorse-moves", "warhorse-bare" })
            Assert.Single(all, e => e.File == $"cooked/feet_{graph}.bin");
    }
}
