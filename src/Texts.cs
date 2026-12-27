// SPDX-License-Identifier: MIT
// Every line War Horse says, in English, French and German (the pattern of More Spells).
//   - English: i18n/en.json, one line per key.
//   - French and German: i18n/fr.json and i18n/de.json, per key the English it translates ("en") and the translation ("text").
// The three files are embedded in WarHorse.dll, so a dedicated server has them too. A chat line goes out in the language of the player
// it is for (For); what a player's own game draws uses that game's language (Local). A translation whose English changed since it was
// made is not used, so a line never says what the English no longer says; tests/KitTextsTests.cs names it until it is redone.
using System.Globalization;
using System.Text.Json;
using Kiln;

namespace WarHorse;

internal static class Texts
{
    internal const string En = "en", Fr = "fr", De = "de";

    /// <summary>The languages with a table of their own.</summary>
    internal static readonly string[] Translated = [Fr, De];

    private static readonly Lazy<IReadOnlyDictionary<string, string>> English = new(() => Read<string>(En));
    private static readonly Lazy<IReadOnlyDictionary<string, Entry>> French = new(() => Read<Entry>(Fr));
    private static readonly Lazy<IReadOnlyDictionary<string, Entry>> German = new(() => Read<Entry>(De));

    /// <summary>A translation: the English it was made from and the text.</summary>
    internal sealed record Entry(string En, string Text);

    /// <summary>"fr" or "de" when a game language key is French or German ("fr-fr", "de-DE", "de_at"); "en" for any other language
    /// and for null.</summary>
    internal static string LanguageFor(string? gameLanguage)
    {
        var key = (gameLanguage ?? "").Trim().Replace('_', '-').ToLowerInvariant();
        var dash = key.IndexOf('-');
        var primary = dash < 0 ? key : key[..dash];
        return primary is Fr or De ? primary : En;
    }

    /// <summary>The line <paramref name="key"/> in the language of <paramref name="player"/>'s game. English when Kiln can't tell
    /// (the console, an older Kiln client, the first seconds after joining).</summary>
    internal static string For(EntityId player, string key, params object?[] args)
    {
        string? game = null;
        try { if (!player.IsNone && Players.Available) game = Players.LanguageOf(player); }
        catch (Exception) { /* English */ }
        return Get(LanguageFor(game), key, args);
    }

    /// <summary>The line <paramref name="key"/> in this game's own language: for what a player's game draws.</summary>
    internal static string Local(string key, params object?[] args)
    {
        string? game = null;
        try { game = Game.Language; }
        catch (Exception) { /* English */ }
        return Get(LanguageFor(game), key, args);
    }

    /// <summary>The line <paramref name="key"/> in every language, for the places Kiln picks the language itself.</summary>
    internal static UiText Ui(string key) => UiText.Of((En, Get(En, key)), (Fr, Get(Fr, key)), (De, Get(De, key)));

    internal static IReadOnlyDictionary<string, string> EnglishLines => English.Value;

    internal static IReadOnlyDictionary<string, Entry> Table(string language) => language switch
    {
        Fr => French.Value,
        De => German.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, "no table for this language"),
    };

    /// <summary>The line <paramref name="key"/> in <paramref name="language"/> (<see cref="LanguageFor"/>), its <c>{0}</c>, <c>{1}</c>
    /// filled with <paramref name="args"/>. English when the language has no current translation of it; the key itself when nothing
    /// has it (a mistake the tests catch).</summary>
    internal static string Get(string language, string key, params object?[] args)
    {
        var text = Translation(language, key) ?? EnglishOf(key) ?? key;
        if (args is null || args.Length == 0) return text;
        try
        {
            return string.Format(CultureInfo.InvariantCulture, text, args);
        }
        catch (FormatException)
        {
            // a stray brace in a translation: the English line instead of an exception on a player's screen
            var english = EnglishOf(key) ?? key;
            try { return string.Format(CultureInfo.InvariantCulture, english, args); }
            catch (FormatException) { return english; }
        }
    }

    /// <summary>The current translation of <paramref name="key"/>, or null: none, an empty one, or one of an English that changed.</summary>
    internal static string? Translation(string language, string key)
    {
        if (language is not (Fr or De) || !Table(language).TryGetValue(key, out var entry) || string.IsNullOrWhiteSpace(entry.Text))
            return null;
        return EnglishLines.TryGetValue(key, out var en) && en != entry.En ? null : entry.Text;
    }

    private static string? EnglishOf(string key) => EnglishLines.TryGetValue(key, out var en) ? en : null;

    private static IReadOnlyDictionary<string, T> Read<T>(string language)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        using var stream = typeof(Texts).Assembly.GetManifestResourceStream($"i18n/{language}.json");
        if (stream == null) return new Dictionary<string, T>();
        return JsonSerializer.Deserialize<Dictionary<string, T>>(stream, options) ?? new Dictionary<string, T>();
    }
}
