// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Every block of blocks/*.json goes through the reader Kiln loads it with in the game. It refuses a word it doesn't know, and with it the whole mod: on 12-23 the pegasus's hind legs brought
/// two such words, every test was green and War Horse did not load.</summary>
public sealed class BlockFilesTests
{
    private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly Type Reader = typeof(LayerBlock).Assembly.GetType("Kiln.BlockJson", throwOnError: true)!;
    private static readonly JsonSerializerOptions Strict = (JsonSerializerOptions)Reader.GetProperty("SharedOptions", Hidden)!.GetValue(null)!;
    private static readonly Dictionary<string, Type> Kinds = ((IEnumerable<Type>)Reader.GetMethod("KindTypes", Hidden)!.Invoke(null, null)!).Distinct()
        .ToDictionary(t => (string)Reader.GetMethod("SectionOf", Hidden)!.Invoke(null, [t])!, t => t);

    private static string Folder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return Path.Combine(dir.FullName, "blocks");
        return Path.Combine(Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("Could not locate the WarHorse repository."), "blocks");
    }

    public static TheoryData<string> Files() => [.. Directory.EnumerateFiles(Folder(), "*.json").Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Files))]
    public void KilnReadsEveryBlock(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder(), file)), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var (read, wrong) = (0, new List<string>());
        foreach (var section in doc.RootElement.EnumerateObject().Where(s => s.Value.ValueKind == JsonValueKind.Object))
        {
            if (section.Name == "resourcePatches") { read++; continue; }  // Kiln's content service reads these (BlockDataTests has ours)
            if (!Kinds.TryGetValue(section.Name, out var kind)) { wrong.Add($"{section.Name}: not a kind of block Kiln knows"); continue; }
            foreach (var block in section.Value.EnumerateObject())
                try { Assert.NotNull(block.Value.Deserialize(kind, Strict)); read++; }
                catch (JsonException e) { wrong.Add($"{section.Name}.{block.Name}: {e.Message}"); }
        }
        Assert.Empty(wrong);
        Assert.True(read > 0, $"{file} has no block");
    }

    /// <summary>Two words Kiln doesn't know, so that the test above can't go green by reading loosely. (The two of 12-23, <c>mode</c> and <c>loop</c>, it knows since 33.28.)</summary>
    [Theory]
    [InlineData("manner", "override")]
    [InlineData("again", true)]
    public void AWordKilnDoesntKnowIsRefused(string word, object value)
    {
        var moves = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder(), "pegasus.animations.json")))!["animations"]!["pegasus-moves"]!;
        moves["layers"]![0]![word] = JsonValue.Create(value);
        Assert.Contains($"'{word}'", Assert.Throws<JsonException>(() => moves.Deserialize(Kinds["animations"], Strict)).Message);
    }
}
