// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The game writes American English ("Shroud Armor", "Gray Hair", "defense"), and so does what a player reads of this mod. Keys, ids and command words are as they are.</summary>
public sealed partial class SpellingTests
{
    [GeneratedRegex(@"armour|colour|\bgrey|metres?\b|\bcentre|favourit|\b(?:de|of)fence|travell(?:e[dr]|ing)|jewelle[dr]|honour|harbour|behaviour|neighbour|flavour|vapour|rumour|smoulder|\bmould|\bplough|\blicence|cancell(?:ed|ing)|\btheatre|\bfibre|\b(?:real|recogn|organ|custom|apolog)is(?:e|ed|es|ing)\b", RegexOptions.IgnoreCase)]
    private static partial Regex British();

    [GeneratedRegex(@"```.*?```|`[^`]*`|\]\([^)]*\)|<[^>\n]*>|https?://\S+", RegexOptions.Singleline)]
    private static partial Regex NoWords();

    [GeneratedRegex("\"[^\"\n]*\"")]
    private static partial Regex Quoted();

    [GeneratedRegex("(?:\\[Comment\\(|Description = )\"((?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex InTheCode();

    private static readonly JsonDocumentOptions s_lax = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static IEnumerable<(string Where, string Text)> Read()
    {
        var root = AssetAndProjectTests.RepoRoot;
        string File(string name) => System.IO.File.ReadAllText(Path.Combine(root, name));
        foreach (var name in (string[])["README.md", "CHANGELOG.md", "CREDITS.md"])
        {
            var text = NoWords().Replace(File(name), " ");
            if (name == "CREDITS.md") text = Quoted().Replace(text, " ");       // titles of other people's works
            var line = 0;
            foreach (var one in text.Split('\n')) yield return ($"{name}, about line {++line}", one);
        }
        foreach (var language in (string[])["en", "de", "fr"])
        {
            using var texts = JsonDocument.Parse(File($"i18n/{language}.json"), s_lax);
            foreach (var one in texts.RootElement.EnumerateObject())
                if (one.Value.ValueKind == JsonValueKind.String ? language == "en" : one.Value.TryGetProperty("en", out _))
                    yield return ($"i18n/{language}.json {one.Name}", (one.Value.ValueKind == JsonValueKind.String ? one.Value : one.Value.GetProperty("en")).GetString()!);
        }
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "blocks"), "*.json").Concat(Directory.EnumerateFiles(Path.Combine(root, "quests"), "*.json")))
        {
            using var json = JsonDocument.Parse(System.IO.File.ReadAllText(file), s_lax);
            foreach (var text in Named(json.RootElement)) yield return (Path.GetFileName(file), text);
        }
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
            foreach (Match said in InTheCode().Matches(System.IO.File.ReadAllText(file))) yield return (Path.GetFileName(file), said.Groups[1].Value);
        yield return ("WarHorse.csproj", XDocument.Load(Path.Combine(root, "WarHorse.csproj")).Descendants("Description").Single().Value);
    }

    /// <summary>What an item, a quest or a creature is called and said to be, in English.</summary>
    private static IEnumerable<string> Named(JsonElement of)
    {
        if (of.ValueKind == JsonValueKind.Array) foreach (var one in of.EnumerateArray().SelectMany(Named)) yield return one;
        if (of.ValueKind != JsonValueKind.Object) yield break;
        foreach (var one in of.EnumerateObject())
            if (one.Name is "name" or "description" && one.Value.ValueKind == JsonValueKind.String) yield return one.Value.GetString()!;
            else if (one.Name is not "texts") foreach (var inner in Named(one.Value)) yield return inner;
    }

    [Fact]
    public void WhatAPlayerReadsIsSpelledAsTheGameSpellsIt()
    {
        var all = Read().ToArray();
        Assert.True(all.Length > 1000, $"only {all.Length} texts were found");
        Assert.Empty(all.Where(t => British().IsMatch(t.Text)).Select(t => $"{t.Where}: {British().Match(t.Text).Value} in \"{t.Text.Trim()}\""));
    }
}
