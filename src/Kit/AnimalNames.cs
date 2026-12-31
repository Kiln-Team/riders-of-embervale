// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// Which animal an admin means who types its name in chat. The key in the files is one of many ways to write it: there is the name a player reads, in each language, what else it is called
/// (<see cref="Also"/>), and a letter or two that went wrong on the way.
/// </summary>
internal static class AnimalNames
{
    /// <summary>The line with an animal's other names, with commas between them. Nobody reads it on a screen.</summary>
    internal const string Also = "admin/also-called";

    /// <summary>A name as it is compared: only its letters, small ones.</summary>
    private readonly record struct Name(string Letters, Mount Mount, Livery Look);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyList<Mount>, Name[]> s_books = new();
    private static Name[] All => s_books.GetValue(Mounts.All, static book => [.. book.SelectMany(NamesOf).Distinct()]);

    /// <summary>Giving a mount or changing its appearance needs the exact name. A typo must never pick another animal.</summary>
    internal static Livery? Exact(string typed)
    {
        if (Liveries.Find(typed) is { } coat) return coat;
        if (typed.Any(c => !char.IsLetter(c) && !char.IsWhiteSpace(c) && c != '-')) return null;
        var word = Letters(typed);
        if (word.Length == 0) return null;
        var matches = All.Where(name => name.Letters == word).Select(name => name.Look).Distinct().ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static IEnumerable<Name> NamesOf(Mount mount)
    {
        yield return new(Letters(mount.Key), mount, mount.Coats[0]);
        foreach (var coat in mount.Coats) yield return new(Letters(coat.Key), mount, coat);
        foreach (var language in (string[])[Texts.En, .. Texts.Translated])
        {
            // A horse's coats are colours, and in German one of them is a fox as well.
            if (mount != Mounts.Default)
                foreach (var coat in mount.Coats) yield return new(Letters(Texts.Get(language, coat.CoatKey)), mount, coat);
            // Whoever has no such line of its own would have the horse's.
            var also = mount.Words[Also];
            if (also == Also && mount != Mounts.Default) continue;
            foreach (var name in Texts.Get(language, also).Split(',')) yield return new(Letters(name), mount, mount.Coats[0]);
        }
    }

    /// <summary>The look that is meant, the first one of an animal when only that is named; null: nothing fits, or two animals do as well as each other.</summary>
    /// <param name="among">Only one of these; null: any.</param>
    internal static Livery? Find(string typed, Func<Mount, bool>? among = null)
    {
        var word = Letters(typed);
        if (word.Length == 0) return null;
        // More than one of them: "foxes".
        var one = word.Length > 3 && word[^1] == 's' ? word[..^1] : word;
        var fits = All.Where(name => among is null || among(name.Mount))
            .Select(name => (Name: name, Off: Math.Min(Off(word, name.Letters), Off(one, name.Letters))))
            .Where(fit => fit.Off <= Most(Math.Min(one.Length, fit.Name.Letters.Length))).ToArray();
        if (fits.Length == 0) return null;
        var best = fits.Min(fit => fit.Off);
        var meant = fits.Where(fit => fit.Off == best).Select(fit => fit.Name).ToArray();
        return meant.All(name => name.Mount == meant[0].Mount) ? meant[0].Look : null;
    }

    /// <summary>So many letters may be wrong in a word of so many: with two of them another, "fox" would be anything.</summary>
    private static int Most(int letters) => letters < 3 ? 0 : letters < 6 ? 1 : 2;

    private static string Letters(string text) => string.Concat(text.Where(char.IsLetter)).ToLowerInvariant();

    /// <summary>How many letters have to be put in, left out, written differently or swapped with the next one to make one word of the other.</summary>
    internal static int Off(string a, string b)
    {
        var off = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++)
            for (var j = 0; j <= b.Length; j++)
            {
                if (i == 0 || j == 0) { off[i, j] = i + j; continue; }
                off[i, j] = Math.Min(Math.Min(off[i - 1, j], off[i, j - 1]) + 1, off[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) off[i, j] = Math.Min(off[i, j], off[i - 2, j - 2] + 1);
            }
        return off[a.Length, b.Length];
    }
}
