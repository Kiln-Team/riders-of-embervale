// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// A new animal is one description, one model and its clips. That holds only as long as nobody asks for one by its name in the code: whoever needs a difference between two
/// animals gives it a name of its own in mounts/ and reads that.
/// </summary>
public sealed partial class NoAnimalByNameTests
{
    /// <summary>The places that may, and why. A new one needs a reason as good.</summary>
    private static readonly (string File, string Name, string Why)[] s_may =
    [
        ("HorseRecord.cs", "horse", "the name of a note in every save"),
        ("StableTypes.cs", "bay", "the coat of the first animal: what a save without a coat has"),
        ("HorseHudPanel.cs", "horse", "where players have put the panel is saved under it"),
        ("StableWindow.cs", "horse", "and the window"),
        ("WildHudPanel.cs", "grey", "the picture in the editor of the panel"),
        ("KitCommands.cs", "horse", "the command, in English for every animal"),
        ("KitCommands.cs", "grey", "a spelling, not a coat: whoever types gray means it, in the name of whatever coat has the word"),
        ("Kit.cs", "horse", "the same: whether it is there"),
        ("KitCommands.cs", "dragon", "the words of the dragons' own commands"),
        ("StablePainter.cs", "dragon", "her card and her page in the stable: the names of their lines and pictures"),
        ("StableWindow.cs", "dragon", "the line about the keys of a flight on her"),
        ("WindowModel.cs", "dragon", "the line under her armor"),
        ("RideTips.cs", "dragon", "the name of a note in a character's save: how often they were shown the keys of a flight"),
    ];

    [GeneratedRegex("\"(?:[^\"\\\\\n]|\\\\.)*\"")]
    private static partial Regex Literal();
    [GeneratedRegex("^\\s*//.*$|(?<=[;{}),\\s])//(?![^\"\n]*\"[^\"\n]*$).*$", RegexOptions.Multiline)]
    private static partial Regex Comment();

    /// <summary>Of every animal there is or is being made: its name and its coats.</summary>
    private static HashSet<string> Names()
    {
        var drafts = Path.Combine(AssetAndProjectTests.RepoRoot, "mounts", "drafts");
        return [.. Mounts.All.Select(m => m.Key), .. Mounts.All.SelectMany(m => m.Coats).Select(c => c.Key), "dragon",
            .. Directory.Exists(drafts) ? Directory.EnumerateFiles(drafts, "*.json").Select(f => Path.GetFileName(f).Split('.')[0]) : []];
    }

    /// <summary>Single words, and names put together out of words. A sentence for the log may say pegasus; "horse" is part of the names of lines and items, so of it only the word alone counts.</summary>
    private static IEnumerable<string> NamedIn(string code, HashSet<string> names)
    {
        foreach (Match literal in Literal().Matches(Comment().Replace(code, "")))
        {
            var text = literal.Value[1..^1];
            if (text.Contains(' ')) continue;
            if (names.Contains(text)) yield return text;
            else foreach (var word in text.Split('/', ':', '_', '.', '-'))
                if (word != Mounts.Default.Key && names.Contains(word)) yield return word;
        }
    }

    private static bool IsScreenOfDragons(string file) => file.StartsWith("DragonRide", StringComparison.Ordinal) || file.StartsWith("OwnDragon", StringComparison.Ordinal) || file.StartsWith("HuntDown", StringComparison.Ordinal) || file.StartsWith("DragonBoss", StringComparison.Ordinal);

    [Fact]
    public void TheCodeAsksForNoAnimalByItsName()
    {
        var names = Names();
        var src = Path.Combine(AssetAndProjectTests.RepoRoot, "src");
        // src/Dragon is the one that flies by itself, and it has screens of its own. What a tool wrote (.Made.cs) is a description too.
        var found = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith(".Made.cs", StringComparison.Ordinal) && !Path.GetRelativePath(src, f).StartsWith("Dragon", StringComparison.Ordinal) && !IsScreenOfDragons(Path.GetFileName(f)))
            .SelectMany(f => NamedIn(File.ReadAllText(f), names).Select(name => (File: Path.GetFileName(f), Name: name))).Distinct().ToArray();
        Assert.Empty(found.Where(one => !s_may.Any(may => (may.File, may.Name) == one)).Select(one => $"{one.File} asks for \"{one.Name}\""));
        Assert.Empty(s_may.Where(may => !found.Contains((may.File, may.Name))).Select(may => $"{may.File} no longer says \"{may.Name}\": take it off the list"));
        Assert.Equal(Mounts.Default.Coats[0].Key, Liveries.Default);
    }

    [Fact]
    public void ThisWouldFindOne()
    {
        var names = Names();
        Assert.Equal(["pegasus"], NamedIn("""if (mount.Key == "pegasus") Fly(); // "bay" """, names));
        Assert.Equal(["cream"], NamedIn("""Show("models/tack_cream");""", names));
        Assert.Empty(NamedIn("""Say("The pegasus fell"); Text("horse/coming");""", names));
        Assert.Equal(["horse"], NamedIn("""if (key is "horse") return;""", names));
    }
}
