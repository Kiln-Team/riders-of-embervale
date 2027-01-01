// SPDX-License-Identifier: MIT
using System.Reflection;

namespace WarHorse;

/// <summary>
/// What .NET compiled in our world steps although we had gone over all that our own code names: Kiln's insides, and collections and queries over a struct, each of which is code of its own. No list made by
/// thinking has all of it. So this one is written down by a server on which everything was done once (src/first-times.txt, made by lab/first_times.py), type by type. A name that isn't there any more is only
/// work not done beforehand.
/// </summary>
internal sealed class FirstTimes
{
    private const string File = "first-times.txt";
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private readonly Assembly[] _libraries;
    private readonly Dictionary<string, Type?> _known = [];

    /// <param name="libraries">Where the types are looked for.</param>
    internal FirstTimes(IEnumerable<Assembly> libraries) => _libraries = [.. libraries];

    /// <summary>Ours, Kiln's and .NET's own: no other mod's, which may go at any time.</summary>
    internal static FirstTimes OfTheGame() => new(AppDomain.CurrentDomain.GetAssemblies().Where(a => a == typeof(FirstTimes).Assembly || a.GetName().Name is { } name &&
        (name.StartsWith("Kiln.", StringComparison.Ordinal) || name.StartsWith("System.", StringComparison.Ordinal))));

    internal static IEnumerable<string> Lines()
    {
        using var stream = typeof(FirstTimes).Assembly.GetManifestResourceStream(File) ?? throw new InvalidOperationException($"{File} is not in the mod's dll");
        using StreamReader text = new(stream);
        while (text.ReadLine() is { } line)
            if (line.Length > 0 && line[0] != '#') yield return line;
    }

    /// <summary>The methods of a line: a type, a tab, and the names of its methods with a space between them.</summary>
    internal IEnumerable<MethodBase> Methods(string line)
    {
        var tab = line.IndexOf('\t');
        if (tab < 0) return [];
        var names = line[(tab + 1)..].Split(' ').ToHashSet();
        List<MethodBase> methods = [];
        foreach (var type in TypesOf(line[..tab]))
            try { methods.AddRange([.. type.GetMethods(All).Where(m => names.Contains(m.Name) && !m.IsAbstract && !m.IsGenericMethodDefinition), .. type.GetConstructors(All).Where(c => names.Contains(c.Name))]); }
            catch (Exception e) when (e is not OutOfMemoryException) { }        // it names something that isn't there
        return methods;
    }

    /// <summary>A type by the name .NET gives it where it says what it compiles: <c>Dictionary`2[System.__Canon,Kiln.EntityId]</c>. All classes share one code, and that is <c>System.__Canon</c>.</summary>
    /// <returns>Kiln has some of its sources in several of its libraries: then one type for each of those.</returns>
    internal IReadOnlyList<Type> TypesOf(string name)
    {
        List<Type> types = [];
        foreach (var library in _libraries)
            try
            {
                var at = 0;
                if (Read(name, ref at, library) is { } type && at == name.Length && !type.ContainsGenericParameters && !types.Contains(type)) types.Add(type);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { }       // not for these types
        return types;
    }

    /// <param name="library">Where the type itself is looked for; those it is made for may be anywhere.</param>
    private Type? Read(string name, ref int at, Assembly? library = null)
    {
        var from = at;
        while (at < name.Length && name[at] is not ('[' or ',' or ']')) at++;
        var type = library is null ? Named(name[from..at]) : library.GetType(name[from..at]);
        while (at < name.Length && name[at] == '[')
        {
            at++;
            if (at < name.Length && name[at] == ']')
            {
                at++;
                type = type?.MakeArrayType();
                continue;
            }
            List<Type?> of = [];
            while (true)
            {
                of.Add(Read(name, ref at));
                if (at >= name.Length) return null;
                if (name[at++] == ']') break;
            }
            type = of.Contains(null) ? null : type?.MakeGenericType([.. of.OfType<Type>()]);
        }
        return type;
    }

    private Type? Named(string name)
    {
        if (name == "System.__Canon") return typeof(object);
        if (!_known.TryGetValue(name, out var type)) _known[name] = type = _libraries.Select(l => l.GetType(name)).FirstOrDefault(t => t is not null);
        return type;
    }
}
