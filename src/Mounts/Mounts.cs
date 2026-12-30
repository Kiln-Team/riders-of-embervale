// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>All animals that can be ridden. Their files are built into the mod (mounts/*.json).</summary>
internal static class Mounts
{
    private const string Folder = "mounts/";

    private sealed record Book(Mount[] All, Livery[] Coats, Dictionary<string, Mount> ByCoat, string[] Faults);

    private static volatile Book s_book = Open(Files());

    /// <summary>In their order.</summary>
    internal static IReadOnlyList<Mount> All => s_book.All;
    /// <summary>The coats of all of them.</summary>
    internal static IReadOnlyList<Livery> Coats => s_book.Coats;
    /// <summary>The first one: whatever nobody knows the animal of is one of these.</summary>
    internal static Mount Default => s_book.All[0];

    /// <summary>The first one that flies. What the dragons have in common with it they take from there (<see cref="OwnNumbers"/>): what a look asks for, and what the air costs.</summary>
    internal static Mount Winged
    {
        get
        {
            foreach (var mount in s_book.All)
                if (mount.Flies) return mount;
            throw new InvalidOperationException("no animal here has wings");
        }
    }

    /// <summary>Which animal has this foot solver, even before its model arrives. The game's own creatures have others.</summary>
    internal static Mount? OfSolver(uint number)
    {
        if (number == 0) return null;
        foreach (var mount in s_book.All)
            if (mount.Footing.MatchesSolver(number)) return mount;
        return null;
    }
    internal static bool HasSolver(uint number) => OfSolver(number) is not null;
    /// <summary>Why an animal isn't there. In a finished mod there is nothing here, and a test sees to that. A game that finds something goes on without that animal.</summary>
    internal static IReadOnlyList<string> Faults => s_book.Faults;

    /// <summary>The animal that has this coat; the first one for a coat nobody has any more.</summary>
    internal static Mount Of(string coat) => s_book.ByCoat.TryGetValue(coat, out var mount) ? mount : Default;

    internal static Mount? Find(string key)
    {
        foreach (var mount in s_book.All)
            if (mount.Key == key) return mount;
        return null;
    }

    internal static void Tell(Logger log)
    {
        foreach (var fault in Faults) log.Error($"An animal is missing from this game: {fault}");
    }

    /// <summary>The text of each file, by its key.</summary>
    internal static Dictionary<string, string> Files()
    {
        var from = typeof(Mounts).Assembly;
        Dictionary<string, string> files = new(StringComparer.Ordinal);
        foreach (var name in from.GetManifestResourceNames())
        {
            if (!name.StartsWith(Folder, StringComparison.Ordinal) || !name.EndsWith(".json", StringComparison.Ordinal)) continue;
            using var text = new StreamReader(from.GetManifestResourceStream(name)!);
            files[name[Folder.Length..^".json".Length]] = text.ReadToEnd();
        }
        return files;
    }

    /// <summary>Reads them all. One with a fault in its file is left out, whatever the fault is: the others are somebody's already.</summary>
    private static Book Open(Dictionary<string, string> files)
    {
        List<Mount> all = [];
        List<string> faults = [];
        // horse.made.json is no animal: the tools write down there what they made for the horse.
        foreach (var key in files.Keys.Where(key => !key.Contains('.')).Order(StringComparer.Ordinal))
        {
            try { all.Add(Mount.Read(key, files.GetValueOrDefault)); }
            catch (Exception e) { faults.Add(e is MountFileException ? e.Message : $"mounts/{key}.json: {e}"); }
        }
        Dictionary<string, Mount> coats = new(StringComparer.Ordinal);
        List<Mount> good = [];
        Dictionary<string, double> lengths = new(StringComparer.Ordinal);
        foreach (var mount in all.OrderBy(m => m.Order).ThenBy(m => m.Key, StringComparer.Ordinal))
        {
            if (mount.Coats.Select(coat => coat.Key).FirstOrDefault(coats.ContainsKey) is { } twice)
            {
                faults.Add($"mounts/{mount.Key}.json has the coat {twice}, and {coats[twice].Key} has it already");
                continue;
            }
            if (mount.Coats.FirstOrDefault(coat => coat.Model is null && !HorseModels.Made.Joins(coat.Key)) is { } bare)
            {
                faults.Add($"mounts/{mount.Key}.json: the coat {bare.Key} has no model");
                continue;
            }
            if (good.Find(other => other.Order == mount.Order || other.Rider.Clashes(mount.Rider)) is { } like)
            {
                faults.Add($"mounts/{mount.Key}.json: order, or rider.clips or rider.short alone, is the same as that of {like.Key}");
                continue;
            }
            if (mount.Wild is { } wild && good.Find(other => other.Wild?.Map == wild.Map) is { } same)
            {
                faults.Add($"mounts/{mount.Key}.json: parts.herds.map is the same as that of {same.Key}, and its herds would be that one's");
                continue;
            }
            good.Add(mount);
            foreach (var move in mount.Moves)
                if (!lengths.TryAdd(move.Clip, move.Seconds) && lengths[move.Clip] != move.Seconds) move.Sequence = $"{mount.Key}.{move.Clip}";
            foreach (var coat in mount.Coats) coats[coat.Key] = mount;
        }
        if (good.Count == 0) throw new MountFileException($"no animal could be read: {string.Join("; ", faults)}");
        return new([.. good], [.. good.SelectMany(mount => mount.Coats)], coats, [.. faults]);
    }

    /// <summary>For tests: one animal more, or another one of that name, until the answer is disposed of. With a fault in its file it is left out, as in a game.</summary>
    /// <param name="text">Null: the file isn't there.</param>
    internal static IDisposable With(string key, string? text) => With((key, text));

    /// <summary>The same for several at once: each call starts from the mod's own.</summary>
    internal static IDisposable With(params (string Key, string? Text)[] more)
    {
        var (before, files) = (s_book, Files());
        foreach (var (key, text) in more)
            if (text is null) files.Remove(key);
            else files[key] = text;
        s_book = Open(files);
        return new Until(() => s_book = before);
    }

    private sealed class Until(Action over) : IDisposable
    {
        public void Dispose() => over();
    }
}
