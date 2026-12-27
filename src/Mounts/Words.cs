// SPDX-License-Identifier: MIT
// Which line the mod says about an animal. The plain lines of i18n/en.json speak of a horse, its coat and its saddle: they are the horse's.
// Every other animal says the neutral ones ("any:KEY"), and each may have a line of its own for any of them ("ITS-KEY:KEY").
using System.Collections.Frozen;

namespace WarHorse;

/// <summary>An animal's words, made once from what its file says (<c>"words"</c>) and the lines en.json has for it.</summary>
internal sealed class Words
{
    /// <summary>What a neutral line's key begins with.</summary>
    internal const string Any = "any:";

    private enum Speaks { Horse, Any }

    /// <summary>The key of a plain line, and that of the one this animal says instead.</summary>
    private readonly FrozenDictionary<string, string> _lines;

    /// <summary>It speaks as the horse does. Only an animal whose file says so: whatever says nothing speaks neutrally.</summary>
    internal bool AsTheHorse { get; }

    /// <summary>It says the plain lines and no other.</summary>
    internal bool Plain => _lines.Count == 0;

    /// <param name="lines">The keys there are; a test gives its own.</param>
    internal Words(MountPart file, string animal, IEnumerable<string>? lines = null)
    {
        AsTheHorse = file.Has("words") && file.Word<Speaks>("words") == Speaks.Horse;
        var own = animal + ":";
        lines ??= Texts.EnglishLines.Keys;
        Dictionary<string, string> said = new(StringComparer.Ordinal);
        foreach (var key in lines)
            if (key.StartsWith(own, StringComparison.Ordinal)) said[key[own.Length..]] = key;
        if (!AsTheHorse)
            foreach (var key in lines)
                if (key.StartsWith(Any, StringComparison.Ordinal)) said.TryAdd(key[Any.Length..], key);
        _lines = said.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>The key to say instead of <paramref name="line"/>: this animal's own, else the neutral one, else the line itself.</summary>
    internal string this[string line] => _lines.TryGetValue(line, out var own) ? own : line;
}
