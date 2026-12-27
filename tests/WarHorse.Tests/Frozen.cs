// SPDX-License-Identifier: MIT
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Files that say what the mod did on a day everybody was happy with it (today/). A test writes down the same thing again and compares.
/// With WARHORSE_FREEZE=folder the tests write such files there instead: only for something new, never to make a test pass.</summary>
internal static class Frozen
{
    private static readonly string? s_writes = Environment.GetEnvironmentVariable("WARHORSE_FREEZE");

    internal static string FileOf(string name) => Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "today", name);

    internal static string Of(double number) => number.ToString("0.00000", CultureInfo.InvariantCulture);
    internal static string Of(params ReadOnlySpan<double> numbers)
    {
        var words = new string[numbers.Length];
        for (var i = 0; i < words.Length; i++) words[i] = Of(numbers[i]);
        return string.Join(' ', words);
    }
    internal static string Of(in AttachmentOffset at) =>
        Of(at.Position.X, at.Position.Y, at.Position.Z, at.Orientation.X, at.Orientation.Y, at.Orientation.Z, at.Orientation.W);

    /// <summary>The same lines in the same order. Numbers may differ in what a processor rounds.</summary>
    internal static void Same(string name, IReadOnlyList<string> now, double off = 5e-4)
    {
        if (Written(name, now)) return;
        var then = File.ReadAllLines(FileOf(name));
        for (var i = 0; i < Math.Min(then.Length, now.Count); i++)
            Assert.True(Alike(then[i], now[i], off), $"{name}, line {i + 1}\n  was {then[i]}\n  is  {now[i]}");
        Assert.True(then.Length == now.Count, $"{name} had {then.Length} lines and has {now.Count}");
    }

    /// <summary>Every line is there still; more may have come.</summary>
    internal static void StillThere(string name, IEnumerable<string> now)
    {
        var lines = now.ToArray();
        if (Written(name, lines)) return;
        var known = lines.ToHashSet(StringComparer.Ordinal);
        var gone = File.ReadAllLines(FileOf(name)).Where(line => !known.Contains(line)).ToArray();
        Assert.True(gone.Length == 0, $"{name}: gone or changed\n  {string.Join("\n  ", gone.Take(40))}");
    }

    private static bool Written(string name, IReadOnlyList<string> now)
    {
        if (s_writes is null) return false;
        Directory.CreateDirectory(s_writes);
        File.WriteAllText(Path.Combine(s_writes, name), string.Join('\n', now) + "\n");
        return true;
    }

    private static bool Alike(string a, string b, double off)
    {
        if (a == b) return true;
        string[] then = a.Split(' '), now = b.Split(' ');
        if (then.Length != now.Length) return false;
        for (var i = 0; i < then.Length; i++)
        {
            if (then[i] == now[i]) continue;
            if (!double.TryParse(then[i], CultureInfo.InvariantCulture, out var x) || !double.TryParse(now[i], CultureInfo.InvariantCulture, out var y)) return false;
            if (!(Math.Abs(x - y) <= off)) return false;
        }
        return true;
    }

    /// <summary>All numbers that a class has as constants, tables too: "Reins.Walk 2.4".</summary>
    internal static IEnumerable<string> NumbersOf(Type type) =>
        type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(field => (field.IsLiteral || field.IsInitOnly) && !field.Name.Contains('<', StringComparison.Ordinal))
            .Select(field => (field.Name, Text: Flat(field.GetValue(null))))
            .Where(field => field.Text is { Length: > 0 })
            .Select(field => $"{type.Name}.{field.Name} {field.Text}");

    /// <summary>The same for the numbers one object has, under a name of our choice.</summary>
    internal static IEnumerable<string> NumbersOf(string name, object of)
    {
        const BindingFlags its = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        return of.GetType().GetProperties(its).Where(property => property.GetIndexParameters().Length == 0).Select(property => (property.Name, Text: Flat(property.GetValue(of))))
            .Concat(of.GetType().GetFields(its).Where(field => !field.Name.Contains('<', StringComparison.Ordinal)).Select(field => (field.Name, Text: Flat(field.GetValue(of)))))
            .Where(one => one.Text is { Length: > 0 })
            .Select(one => $"{name}.{one.Name} {one.Text}");
    }

    /// <summary>The numbers in a value, one after the other; null when it has something else in it.</summary>
    internal static string? Flat(object? value) => value switch
    {
        null => null,
        string => null,
        double or float or int or uint or byte or ulong or long => ((IFormattable)value).ToString("R", CultureInfo.InvariantCulture),
        Enum word => word.ToString(),
        Vector2 v => string.Join(' ', Flat(v.X), Flat(v.Y)),
        Vector3 v => string.Join(' ', Flat(v.X), Flat(v.Y), Flat(v.Z)),
        Quaternion q => string.Join(' ', Flat(q.X), Flat(q.Y), Flat(q.Z), Flat(q.W)),
        AttachmentOffset at => $"{Flat(at.Position)} {Flat(at.Orientation)}",
        ITuple parts => All(Enumerable.Range(0, parts.Length).Select(i => parts[i])),
        IDictionary => null,
        IEnumerable many => All(many.Cast<object?>()),
        _ => null,
    };

    private static string? All(IEnumerable<object?> parts)
    {
        var words = parts.Select(Flat).ToArray();
        return words.Length == 0 || words.Contains(null) ? null : string.Join(' ', words);
    }
}
