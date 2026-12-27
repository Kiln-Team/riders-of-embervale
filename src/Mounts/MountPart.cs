// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WarHorse;

/// <summary>Something is wrong in a mount's file. The message says where.</summary>
internal sealed class MountFileException(string message) : Exception(message);

/// <summary>
/// One part of a mount's file (mounts/KEY.json). What it is asked for and doesn't have is an error that names the place, and so is a value of the wrong kind.
/// It also keeps a note of everything it was asked for: what stands in the file and nobody ever asks for is mostly a name with a slip in it (<see cref="Unread"/>).
/// </summary>
internal sealed class MountPart
{
    private readonly JsonObject _node;
    private readonly HashSet<string> _asked;

    internal string Path { get; }

    private MountPart(JsonObject node, string path, HashSet<string> asked) => (_node, Path, _asked) = (node, path, asked);

    /// <summary>A whole file. <paramref name="others"/> gives the text of another mount's, for one that is mostly like it.</summary>
    internal static MountPart File(string key, Func<string, string?> others) => new(Whole(key, others, []), key, []);

    private static JsonObject Whole(string key, Func<string, string?> others, List<string> from)
    {
        if (from.Contains(key)) throw new MountFileException($"mounts/{key}.json is like itself, by way of {string.Join(", ", from)}");
        if (others(key) is not { } text) throw new MountFileException($"there is no mounts/{key}.json");
        JsonObject file;
        try
        {
            file = JsonNode.Parse(text, null, new() { AllowDuplicateProperties = false }) as JsonObject ?? throw new MountFileException($"mounts/{key}.json is no table");
        }
        catch (JsonException e) { throw new MountFileException($"mounts/{key}.json can't be read: {e.Message}"); }
        if (file["key"] is not JsonValue own || !own.TryGetValue(out string? name) || name != key) throw new MountFileException($"mounts/{key}.json calls itself {file["key"]?.ToJsonString() ?? "nothing"}");
        if (file["like"] is not { } like) return file;
        file.Remove("like");
        from.Add(key);
        return (JsonObject)Over(Whole(like.GetValue<string>(), others, from), file)!;
    }

    /// <summary><paramref name="more"/> laid over <paramref name="under"/>: tables join, anything else is replaced. art/kit/animal.py does the same.</summary>
    private static JsonNode? Over(JsonNode? under, JsonNode? more)
    {
        if (under is not JsonObject table || more is not JsonObject over) return more?.DeepClone();
        var joined = new JsonObject();
        foreach (var (name, value) in table) joined[name] = over.TryGetPropertyValue(name, out var other) ? Over(value, other) : value?.DeepClone();
        foreach (var (name, value) in over)
            if (!joined.ContainsKey(name)) joined[name] = value?.DeepClone();
        return joined;
    }

    // ------------------------------------------------------------------------------------------------------------ asking

    private JsonNode? Ask(string name)
    {
        _asked.Add($"{Path}.{name}");
        return _node.TryGetPropertyValue(name, out var value) ? value : null;
    }

    private JsonNode Need(string name) => Ask(name) ?? throw Wrong(name, "is missing");
    internal MountFileException Wrong(string name, string what) => new($"mounts: {Path}.{name} {what}");

    /// <summary>A table in it.</summary>
    internal MountPart this[string name] => Need(name) is JsonObject table ? new MountPart(table, $"{Path}.{name}", _asked) : throw Wrong(name, "has to be a table");

    /// <summary>The same for one that not every mount has: null where it isn't there, or where it says <c>false</c>, which takes away what a mount like another one would have.</summary>
    internal MountPart? Find(string name) => Ask(name) switch
    {
        null => null,
        JsonObject table => new MountPart(table, $"{Path}.{name}", _asked),
        JsonValue value when value.TryGetValue(out bool there) && !there => null,
        _ => throw Wrong(name, "has to be a table, or false"),
    };

    /// <summary>It says something about this, and not <c>false</c>.</summary>
    internal bool Has(string name) => Ask(name) is { } value && !(value is JsonValue one && one.TryGetValue(out bool there) && !there);
    internal IEnumerable<string> Names => _node.Select(entry => entry.Key);

    internal double Number(string name) => ToNumber(Need(name), name);
    internal double Number(string name, double otherwise) => Ask(name) is { } value ? ToNumber(value, name) : otherwise;
    /// <summary>A number, or the word "any" for one without an end: null.</summary>
    internal double? NumberOrAny(string name) => Need(name) is JsonValue value && value.TryGetValue(out string? word)
        ? word == "any" ? null : throw Wrong(name, "has to be a number, or \"any\"") : Number(name);
    internal int Whole(string name)
    {
        var number = Number(name);
        return number == Math.Floor(number) && Math.Abs(number) < int.MaxValue ? (int)number : throw Wrong(name, "has to be a whole number");
    }
    internal bool Flag(string name, bool otherwise) => Ask(name) is not { } value ? otherwise : value is JsonValue one && one.TryGetValue(out bool flag) ? flag : throw Wrong(name, "has to be true or false");
    internal string Text(string name) => Need(name) is JsonValue value && value.TryGetValue(out string? text) ? text : throw Wrong(name, "has to be a word");
    internal string? Text(string name, string? otherwise) => Ask(name) is null ? otherwise : Text(name);

    /// <summary>One of the words of an enumeration, in small letters or not.</summary>
    internal T Word<T>(string name) where T : struct, Enum => Enum.TryParse(Text(name), ignoreCase: true, out T word) && Enum.IsDefined(word) ? word
        : throw Wrong(name, $"has to be one of {string.Join(", ", Enum.GetNames<T>())}");

    internal double[] Numbers(string name) => Need(name) is JsonArray list ? [.. list.Select(one => ToNumber(one, name))] : throw Wrong(name, "has to be a list of numbers");
    internal double[] Numbers(string name, int count)
    {
        var numbers = Numbers(name);
        return numbers.Length == count ? numbers : throw Wrong(name, $"has to have {count} numbers");
    }
    internal string[] Words(string name) => Need(name) is JsonArray list
        ? [.. list.Select(one => one is JsonValue value && value.TryGetValue(out string? text) ? text : throw Wrong(name, "has to be a list of words"))] : throw Wrong(name, "has to be a list of words");
    internal double[][] Rows(string name, int width) => Need(name) is JsonArray list
        ? [.. list.Select(row => row is JsonArray numbers && numbers.Count == width ? numbers.Select(one => ToNumber(one, name)).ToArray() : throw Wrong(name, $"has to be rows of {width} numbers"))]
        : throw Wrong(name, "has to be a list of rows");
    internal Vector3 Place(string name)
    {
        var at = Numbers(name, 3);
        return new((float)at[0], (float)at[1], (float)at[2]);
    }
    internal (double, double) Two(string name)
    {
        var two = Numbers(name, 2);
        return (two[0], two[1]);
    }

    /// <summary>A list of tables.</summary>
    internal MountPart[] Each(string name) => Need(name) is JsonArray list
        ? [.. list.Select((one, i) => one is JsonObject table ? new MountPart(table, $"{Path}.{name}[{i}]", _asked) : throw Wrong(name, "has to be a list of tables"))]
        : throw Wrong(name, "has to be a list of tables");

    private double ToNumber(JsonNode? node, string name) => node is JsonValue value && value.TryGetValue(out double number) && double.IsFinite(number) ? number : throw Wrong(name, "has to be a number");

    // ----------------------------------------------------------------------------------------------------------- slips

    /// <summary>What stands in these parts of the file and nobody has asked for.</summary>
    internal IEnumerable<string> Unread(IEnumerable<string> parts) => parts.SelectMany(part => _node[part] is { } node ? Unread(node, $"{Path}.{part}") : []);

    /// <summary>All that was asked for and isn't a table, with what it said.</summary>
    internal IEnumerable<(string Path, JsonNode? Value)> Read() => Read(_node, Path);

    private IEnumerable<(string, JsonNode?)> Read(JsonNode? node, string path) => node switch
    {
        JsonObject table => table.SelectMany(entry => Read(entry.Value, $"{path}.{entry.Key}")),
        JsonArray list when list.Any(one => one is JsonObject) => list.SelectMany((one, i) => Read(one, $"{path}[{i}]")),
        _ => _asked.Contains(path) ? [(path, node)] : [],
    };

    private IEnumerable<string> Unread(JsonNode? node, string path)
    {
        if (!_asked.Contains(path) && !path.EndsWith(']')) return path.EndsWith("comment", StringComparison.Ordinal) ? [] : [path];
        return node switch
        {
            JsonObject table => table.SelectMany(entry => Unread(entry.Value, $"{path}.{entry.Key}")),
            JsonArray list => list.SelectMany((one, i) => one is JsonObject ? Unread(one, $"{path}[{i}]") : []),
            _ => [],
        };
    }
}
