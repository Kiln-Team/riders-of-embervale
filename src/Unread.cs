// SPDX-License-Identifier: MIT
// What the world has saved of a character's animals may not be readable: a later version wrote it another way, or a hand in the save slipped. Kiln keeps such a note as it is and refuses it
// each time it is asked for. Here something stands in for it, so that a bad note costs its owner only what it is about, and nobody else anything.
using System.Text.Json;
using System.Text.Json.Serialization;
using Kiln;

namespace WarHorse;

/// <summary>What the owner's game is told in the place of a coat or a colour when there is only this to say of an animal: it can't be read. No coat has such a name.</summary>
internal static class Unread
{
    /// <summary>This one can't be read, or none of them.</summary>
    internal const string One = "?", All = "*";

    internal static bool Is(string? look) => look is One or All;
}

/// <summary>One kind of note about characters, out of the world's save. One that can't be read stays there letter for letter: whoever asks gets a stand-in, always the same one, that is never saved.
/// The save is asked once in a step (<see cref="OneStep"/>): what it gives is the note itself, and whoever changes that changes it for all.</summary>
/// <param name="read">Throws <see cref="InvalidDataException"/> for one that can't be read.</param>
internal sealed class Notes<T>(string what, Func<CharacterKey, T> read, Func<T> standIn, Action<string> warn) where T : class
{
    private readonly Dictionary<CharacterKey, T> _unread = [], _had = [];
    private ulong _at;

    internal T Of(CharacterKey character)
    {
        if (_unread.TryGetValue(character, out var stands)) return stands;
        var now = OneStep.Now;
        if (now != 0 && _at == now && _had.TryGetValue(character, out var has)) return has;
        try
        {
            var note = read(character);
            if (now == 0) return note;
            if (_at != now) _had.Clear();
            _at = now;
            return _had[character] = note;
        }
        catch (InvalidDataException e)
        {
            // Once, however often it is asked for from now on.
            warn($"{what} of {character} can't be read. The save keeps it as it is, and nothing is written over it: {e.Message}");
            return _unread[character] = standIn();
        }
    }

    /// <summary>The world ends: the next one may have it whole.</summary>
    internal void Forget()
    {
        _unread.Clear();
        _had.Clear();
    }
}

/// <summary>Reads the animals of a stable one by one: one that can't be read is only that one, and goes back into the save letter for letter (<see cref="TamedHorse.Saved"/>).</summary>
internal sealed class OneByOne : JsonConverter<List<TamedHorse>>
{
    public override List<TamedHorse> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("the animals aren't a list");
        using var all = JsonDocument.ParseValue(ref reader);
        return [.. all.RootElement.EnumerateArray().Select(one => One(one, options))];
    }

    private static TamedHorse One(JsonElement one, JsonSerializerOptions options)
    {
        try { return one.Deserialize<TamedHorse>(options)!; }
        catch (JsonException e) { return TamedHorse.Unreadable(one.Clone(), e.Message); }
    }

    public override void Write(Utf8JsonWriter writer, List<TamedHorse> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var one in value)
            // Its own letters: WriteTo writes some signs another way, and throws at half a sign, which would cost all that is new in this stable.
            if (one?.Saved is { } saved) writer.WriteRawValue(saved.GetRawText(), skipInputValidation: true);
            else JsonSerializer.Serialize(writer, one, options);
        writer.WriteEndArray();
    }
}
