// SPDX-License-Identifier: MIT
// Every line in English, French and German: same keys, same {0}s, no translation of an English that changed, every key the code
// names and no others, and the horn's own texts in the block file.
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace WarHorse.Tests;

public sealed partial class KitTextsTests
{
    [GeneratedRegex(@"\{(\d+)[^{}]*\}")]
    private static partial Regex Placeholder();

    /// <summary>A text key written out in the code.</summary>
    [GeneratedRegex("\"((?:admin|horse|cmd|window|ride|prompt|key|livery|hud|wild|stable|armor|gift|rarity|coat|air|dragon-ride|dragon-hunt|own-dragon|place|care|cool|move)/[a-z0-9/-]*[a-z0-9])\"")]
    private static partial Regex KeyInCode();

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj"))) return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("no repository root");
    }

    private static string[] Slots(string text) => Placeholder().Matches(text).Select(m => m.Groups[1].Value).Distinct().Order().ToArray();

    [Theory]
    [InlineData("fr")]
    [InlineData("de")]
    public void EveryLineIsTranslatedFromTheCurrentEnglishWithTheSamePlaceholders(string language)
    {
        using var heights = TwoMounts.Load();
        var english = Texts.EnglishLines;
        var table = Texts.Table(language);
        Assert.NotEmpty(english);
        Assert.Equal(english.Keys.Order(), table.Keys.Order());
        foreach (var (key, line) in english)
        {
            var entry = table[key];
            Assert.True(entry.En == line, $"{language} {key}: the English changed since the translation was made");
            Assert.False(string.IsNullOrWhiteSpace(entry.Text), $"{language} {key}: empty");
            Assert.True(Slots(line).SequenceEqual(Slots(entry.Text)), $"{language} {key}: the {{0}}s differ");
        }
    }

    [Fact]
    public void EveryLineFormats()
    {
        using var heights = TwoMounts.Load();
        foreach (var language in new[] { "en", "fr", "de" })
            foreach (var key in Texts.EnglishLines.Keys)
            {
                var line = Texts.Get(language, key, "1", "2", "3", "4", "5", "6");
                Assert.DoesNotMatch(@"\{\d", line);
            }
    }

    [Fact]
    public void EveryKeyTheModNamesExists()
    {
        using var heights = TwoMounts.Load();
        var used = Directory.EnumerateFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => KeyInCode().Matches(File.ReadAllText(file)).Select(m => (Key: m.Groups[1].Value, File: Path.GetFileName(file))))
            .ToList();
        Assert.Contains(used, u => u.Key == "window/title");
        var missing = used.Where(u => !Texts.EnglishLines.ContainsKey(u.Key)).Select(u => $"{u.Key} ({u.File})").Distinct().ToList();
        Assert.True(missing.Count == 0, "no English line for: " + string.Join(", ", missing));
        foreach (var livery in Liveries.All) Assert.All([livery.NameKey, livery.CoatKey], key => Assert.Contains(key, Texts.EnglishLines.Keys));
    }

    private static JsonElement HornAbility(JsonDocument blocks) =>
        blocks.RootElement.GetProperty("abilities").GetProperty(Horn.Block);

    private static JsonDocument ItemBlocks() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "blocks", "items.json")));

    /// <summary>A use that takes nothing: the horn stays in its slot, so there is nothing to give back, to lose or to double.</summary>
    [Fact]
    public void TheHornIsNeverUsedUp()
    {
        using var doc = ItemBlocks();
        Assert.Equal(0, HornAbility(doc).GetProperty("cast").GetProperty("charges").GetInt32());
    }

    [Fact]
    public void TheHornSaysItsNameAndUseInEveryLanguage()
    {
        using var doc = ItemBlocks();
        var horn = HornAbility(doc).GetProperty("item");
        foreach (var texts in Texts.Translated.Select(language => horn.GetProperty("texts").GetProperty(language)).Prepend(horn))
        {
            Assert.False(string.IsNullOrWhiteSpace(texts.GetProperty("name").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(texts.GetProperty("description").GetString()));
        }
    }

    /// <summary>Kiln makes every item from one of the game's, and what an item doesn't say itself is that one's: this one was a potion, and the
    /// hint beside its button said "Drink". The game writes these words as German and French infinitives (Trinken, Boire).</summary>
    [Theory]
    [InlineData("en", "Blow")]
    [InlineData("de", "Blasen")]
    [InlineData("fr", "Souffler")]
    public void TheHintBesideTheButtonSaysThatTheHornIsBlown(string language, string word)
    {
        using var doc = ItemBlocks();
        Assert.Equal(word, HornAbility(doc).GetProperty("item").GetProperty("texts").GetProperty(language).GetProperty("primaryAction").GetString());
        // No other item of the mod borrows a word either.
        foreach (var made in doc.RootElement.GetProperty("abilities").EnumerateObject().Select(a => a.Value).Where(a => a.TryGetProperty("item", out _)))
            Assert.False(string.IsNullOrWhiteSpace(made.GetProperty("item").GetProperty("texts").GetProperty(language).GetProperty("primaryAction").GetString()));
    }

    [Fact]
    public void TheHornHasAPicture()
    {
        using var doc = ItemBlocks();
        var horn = HornAbility(doc).GetProperty("item");
        Assert.True(File.Exists(Path.Combine(Root(), horn.GetProperty("visual").GetProperty("icon").GetString()!)));
        foreach (var livery in Liveries.All)
            // "-bare": tamed, and without an armour yet (StablePainter.PortraitOf). The pegasus is never without its own.
            foreach (var picture in (string[])["", "-small", .. livery is { InHerds: true, Armor: not null } ? ["-bare", "-bare-small"] : Array.Empty<string>()])
                Assert.True(File.Exists(Path.Combine(Root(), "icons", "portraits", livery.Key + picture + ".png")), livery.Key + picture);
    }

    [Fact]
    public void NoLineIsLeftThatNothingSays()
    {
        var code = string.Join("\n", Directory.EnumerateFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
        // The names of the coats go by the files in mounts/. "any:KEY" and "ANIMAL:KEY" stand in for KEY, which the code names (Words).
        using var heights = TwoMounts.Load();
        var coats = Liveries.All.SelectMany(l => new[] { "livery/" + l.Key, "coat/" + l.Key }).ToHashSet();
        Assert.DoesNotContain(Texts.EnglishLines.Keys, key => !coats.Contains(key) && !code.Contains($"\"{key[(key.IndexOf(':') + 1)..]}\"", StringComparison.Ordinal));
    }

    /// <summary>The game's own typography in each language: its plain apostrophe, a space before the French : ; ! ? and inside « »,
    /// German „ “, one character for an ellipsis.</summary>
    [Fact]
    public void EveryLineIsWrittenAsTheGameWritesItsOwn()
    {
        using var heights = TwoMounts.Load();
        using var blocks = ItemBlocks();
        var horn = HornAbility(blocks).GetProperty("item");
        foreach (var language in new[] { "en", "fr", "de" })
        {
            var lines = Texts.EnglishLines.Keys.Select(key => (Key: key, Text: Texts.Get(language, key)))
                .Append(("the horn", (language == "en" ? horn : horn.GetProperty("texts").GetProperty(language)).GetProperty("description").GetString()!));
            foreach (var (key, text) in lines)
            {
                var where = $"{language} {key}: {text}";
                Assert.False(text.Contains('’') || text.Contains("...", StringComparison.Ordinal) || text.Contains('"'), where);
                Assert.True(text == text.Trim(), where);
                if (language == "fr") Assert.False(Regex.IsMatch(text, @"[^\s][:;!?»](?!\w)|«\S"), where);
                else Assert.False(Regex.IsMatch(text, @"\s[:;!?]"), where);
                if (language == "de") Assert.False(text.Contains('«') || text.Contains('”'), where);
            }
        }
    }

    /// <summary>The window puts these on a badge or a button, which cut what does not fit instead of wrapping it.</summary>
    [Fact]
    public void WhatStandsOnABadgeOrAButtonIsShort()
    {
        string[] short_ = ["window/no-horse", "window/home", "window/changing", "window/follow", "window/stay", "window/defend", "window/riding",
            "window/friend-riding", "window/downed", "window/resting", "window/rested", "window/call", "window/mount-button", "window/follow-button",
            "window/stay-button", "window/home-button", "window/help-up", "window/save-name", "window/keep-name", "window/name-button",
            "window/tab-mounts", "window/tab-places", "window/ran-away", "window/mark-area",
            "place/empty", "place/sheltered", "place/open-sky", "place/clear", "place/stays-in", "place/out-and-about",
            "stable/free", "stable/free-sure", "stable/empty", "stable/pick"];
        foreach (var language in new[] { "en", "fr", "de" })
            foreach (var key in short_)
                Assert.True(Texts.Get(language, key).Length <= 32, $"{language} {key}: {Texts.Get(language, key)}");
    }

    [Theory]
    [InlineData("fr-fr", "fr")]
    [InlineData("de_DE", "de")]
    [InlineData("de", "de")]
    [InlineData("en-us", "en")]
    [InlineData("pl-pl", "en")]
    [InlineData(null, "en")]
    public void AGameLanguagePicksATable(string? game, string table) => Assert.Equal(table, Texts.LanguageFor(game));

    [Fact]
    public void ALineFillsItsPlaceholders()
    {
        Assert.Contains("4:05", Texts.Get("fr", "window/resting-note", "4:05"));
        Assert.Equal("no/such-line", Texts.Get("de", "no/such-line"));
    }
}
