// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// What a horse is drawn with: its coat, and what it wears. The one place in the code where the two become one thing. A horse's body is made
/// by the creature of its coat, with saddle and bridle and no armour, and a pegasus with nothing at all. What it wears is another model on that living body, for as long as it
/// lives (<see cref="IStableHost.SetLook"/>). art/tools/join_armours.py makes those of horse and pegasus and the list of them (HorseModels.Made.cs). Any other
/// animal's file names the model of each coat, and what armour there is one with (mounts/*.json, <see cref="Armour.Made"/>).
/// </summary>
internal sealed partial class HorseModels(IReadOnlyList<HorseModels.Animal> joined)
{
    /// <summary>The horse, or the pegasus, or another one. All its models have the same joints, or the game couldn't change between them.</summary>
    /// <param name="Coats">The name of each coat's model without an armour, as the cook knows it: with saddle and bridle alone, or, for a pegasus, the wild one's.</param>
    /// <param name="Armors">What there is a model of on every one of these coats.</param>
    /// <param name="Firsts">Each coat's model in the armour that its first horses came in (<see cref="Livery.Armor"/>), as long as that isn't one of
    /// <paramref name="Armors"/>: no other coat has a model with it on.</param>
    internal sealed record Animal(Dictionary<string, string> Coats, string[] Armors, Dictionary<string, string>? Firsts = null)
    {
        internal string? First(string coat, string armor) => Liveries.Find(coat)?.Armor == armor ? Firsts?.GetValueOrDefault(coat) : null;
        internal bool Shows(string coat, string armor) => Armors.Contains(armor) || First(coat, armor) is not null;
    }

    /// <summary>All that follows from one book of animals. The world's step, the round of the screen and the picture ask for it, each on its own thread: so it is changed as a whole, and a table that was made
    /// out of one book is never looked up in with another. Each is made by whoever needs it first.</summary>
    private sealed class Tables(IReadOnlyList<Mount> book, IReadOnlyList<Animal> animals)
    {
        internal readonly IReadOnlyList<Mount> Book = book;
        internal readonly IReadOnlyList<Animal> Animals = animals;
        internal Dictionary<Guid, (string Coat, string Armor)>? Looks;
        /// <summary>With saddle and bridle alone; and with nothing at all.</summary>
        internal HashSet<Guid>? Tacks, Nothing;
        internal Dictionary<Guid, string>? Coats;
    }

    private volatile Tables? _tables;

    private Tables Now
    {
        get
        {
            var book = Mounts.All;
            if (_tables is { } known && ReferenceEquals(known.Book, book)) return known;
            return _tables = new(book, [.. joined, .. book.Where(mount => !mount.Coats.Any(coat => Joins(coat.Key)))
                .Select(mount => new Animal(mount.Coats.Where(coat => coat.Model is not null).ToDictionary(coat => coat.Key, coat => coat.Model!), [.. mount.Armour?.Made ?? []]))]);
        }
    }

    /// <summary>Those with armour and those without. The book of animals only changes in tests.</summary>
    private IReadOnlyList<Animal> Animals => Now.Animals;

    /// <summary>Whether the list from art/tools has this coat.</summary>
    internal bool Joins(string coat)
    {
        foreach (var animal in joined)
            if (animal.Coats.ContainsKey(coat)) return true;
        return false;
    }

    /// <summary>Whether a coat looks different with this on. An armour that has no model here yet is worn all the same.</summary>
    internal bool Shows(string coat, string armor) => Of(ref coat).Shows(coat, armor);

    /// <summary>The name of the model, as the cook knows it.</summary>
    internal string NameOf(string coat, string? armor)
    {
        var animal = Of(ref coat);
        if (armor is null) return animal.Coats[coat];
        return animal.Armors.Contains(armor) ? NameOfLook(coat, armor) : animal.First(coat, armor) ?? animal.Coats[coat];
    }

    private static string NameOfLook(string coat, string armor) => $"models/looks/{coat}-{armor}";

    /// <summary>The model for a body of <paramref name="body"/>'s creature; null when that is the one its creature has.</summary>
    internal Guid? ModelOn(string body, string coat, string? armor)
    {
        var name = NameOf(coat, armor);
        return name == NameOf(body, null) ? null : ModelId(coat, name);
    }

    /// <summary>The same for a body that has another look of its own, as that of a wild one.</summary>
    internal Guid IdOf(string coat, string? armor) => ModelId(coat, NameOf(coat, armor));

    /// <summary>The bare model of <paramref name="coat"/> (no saddle, bridle or armour), used at home when armour-at-home is off.</summary>
    internal string BareNameOf(string coat)
    {
        var saddled = NameOf(coat, null);
        return BareNameFor(coat, saddled) ?? saddled;
    }

    /// <summary>The bare model override for a body of <paramref name="coat"/>'s tame creature; null when that creature is already bare.</summary>
    internal Guid? BareModelOn(string coat)
    {
        var saddled = NameOf(coat, null);
        var bare = BareNameFor(coat, saddled);
        return bare is null || bare == saddled ? null : ModelId(coat, bare);
    }

    private static string? BareNameFor(string coat, string saddled)
    {
        if (saddled.StartsWith(Wild, StringComparison.Ordinal)) return saddled;
        if (saddled.StartsWith("models/tack_", StringComparison.Ordinal)) return Wild + saddled["models/tack_".Length..];
        return Liveries.Find(coat)?.Bare is { Length: > 0 } bare ? bare : null;
    }

    /// <summary>Kiln's rule for a model that the mod's cook made.</summary>
    private static Guid ModelId(string coat, string name) => BlockIds.Derive(Mounts.Of(coat).ModId, "model", name);
    internal static Guid IdOf(string name) => BlockIds.Derive(HorseKinds.ModId, "model", name);

    /// <summary>What a horse of this coat can be drawn with: "black" with nothing on, "t1" on its own coat, or both, "black-t1".</summary>
    internal (string Coat, string? Armor)? Find(string words, string coat)
    {
        var animal = Of(ref coat);
        var name = string.Join('-', words.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (animal.Shows(coat, name)) return (coat, name);
        foreach (var key in animal.Coats.Keys)
        {
            if (name == key) return (key, null);
            if (name.StartsWith(key + "-", StringComparison.Ordinal) && animal.Shows(key, name[(key.Length + 1)..])) return (key, name[(key.Length + 1)..]);
        }
        return AnimalNames.Exact(words) is { } named && animal.Coats.ContainsKey(named.Key) ? (named.Key, null) : null;
    }

    /// <summary>What an admin tried out before horses had to be tamed: a coat, and every horse wore the armour of its coat then.</summary>
    internal static string? AsBefore(string? look) => look is not null && Liveries.Find(look.Trim()) is { Armor: { } armor } coat ? $"{coat.Key}-{armor}" : look;

    private Dictionary<Guid, (string Coat, string Armor)> Looks()
    {
        var now = Now;
        return now.Looks ??= now.Animals.SelectMany(a => a.Coats.Keys.SelectMany(coat => ArmorsOn(coat).Select(armor => (coat, armor)))).ToDictionary(one => ModelId(one.coat, NameOf(one.coat, one.armor)));
    }

    /// <summary>The armour of one of these models; null when it is a horse without one, or no horse of ours.</summary>
    internal string? ArmorOf(Guid model) => LookOf(model)?.Armor;

    /// <summary>The coat and the armour of one of these models.</summary>
    internal (string Coat, string Armor)? LookOf(Guid model) => Looks().TryGetValue(model, out var look) ? look : null;

    /// <summary>Whether this is one of our horses in saddle and bridle alone. A coat that has no such model comes in armour.</summary>
    internal bool IsTack(Guid model)
    {
        var now = Now;
        return (now.Tacks ??= [.. now.Animals.SelectMany(a => a.Coats.Values).Where(name => name.StartsWith("models/tack_", StringComparison.Ordinal)).Select(IdOf)]).Contains(model);
    }

    private const string Wild = "models/wild_";

    /// <summary>Whether one of ours is drawn with nothing on, not even a saddle: like a wild one.</summary>
    internal bool IsBare(string coat, string? armor) => NameOf(coat, armor).StartsWith(Wild, StringComparison.Ordinal);

    /// <summary>The same of a model. A wild one or bare home body is drawn with it too.</summary>
    internal bool IsBare(Guid model)
    {
        var now = Now;
        if (now.Nothing is not { } all)
        {
            HashSet<Guid> bare = [];
            foreach (var animal in now.Animals)
                foreach (var (coat, name) in animal.Coats)
                    if (BareNameFor(coat, name) is { } bareName) bare.Add(ModelId(coat, bareName));
            now.Nothing = all = bare;
        }
        return all.Contains(model);
    }

    /// <summary>Whether this is one of our horses, whatever it wears.</summary>
    internal bool Knows(Guid model) => CoatOf(model) is not null;

    /// <summary>The coat of one of our horses, whatever it wears; null for anything else.</summary>
    internal string? CoatOf(Guid model)
    {
        if (LookOf(model) is { } look) return look.Coat;
        var now = Now;
        if (now.Coats is not { } all)
        {
            Dictionary<Guid, string> coats = [];
            foreach (var animal in now.Animals)
                foreach (var (coat, name) in animal.Coats)
                {
                    coats.TryAdd(ModelId(coat, name), coat);
                    if (BareNameFor(coat, name) is { } bareName) coats.TryAdd(ModelId(coat, bareName), coat);
                }
            now.Coats = all = coats;
        }
        return all.GetValueOrDefault(model);
    }

    internal IEnumerable<string> CoatsBeside(string coat) => Of(ref coat).Coats.Keys;
    internal IEnumerable<string> ArmorsOn(string coat)
    {
        var animal = Of(ref coat);
        return Liveries.Find(coat)?.Armor is { } armor && !animal.Armors.Contains(armor) && animal.First(coat, armor) is not null ? [.. animal.Armors, armor] : animal.Armors;
    }

    /// <summary>A coat that an update took away is the default one, as everywhere.</summary>
    private Animal Of(ref string coat)
    {
        var known = coat = Liveries.Known(coat);
        return Animals.First(a => a.Coats.ContainsKey(known));
    }
}
