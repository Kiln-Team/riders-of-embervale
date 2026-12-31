// SPDX-License-Identifier: MIT
// What the window and the commands (src/Kit) read and get back from the Stable.
using Kiln;

namespace WarHorse;

/// <summary>What a player is told: a key of <see cref="Texts"/> and what fills its <c>{0}</c>, <c>{1}</c>. <see cref="Ok"/> says whether
/// the horse did it; the line is worth showing either way, except with an empty <see cref="Key"/>.</summary>
internal readonly record struct StableReply(bool Ok, string Key, object?[] Args)
{
    internal static StableReply Done(string key, params object?[] args) => new(true, key, args);
    internal static StableReply No(string key, params object?[] args) => new(false, key, args);

    /// <summary>The animal the line is about, where that changes its words; null: the plain ones, the horse's.</summary>
    internal Mount? About { get; init; }

    /// <summary>The same about this animal. One that says the plain lines changes nothing, and an animal once named stays.</summary>
    internal StableReply On(Mount? mount) => About is not null || mount is null || mount.Words.Plain ? this : this with { About = mount };

    /// <summary>The line in <paramref name="player"/>'s language, in the animal's words.</summary>
    internal string For(EntityId player)
    {
        if (Key.Length == 0) return "";
        var about = About;
        return Texts.For(player, about?.Words[Key] ?? Key, [.. (Args ?? []).Select(a => a is TextKey t ? Texts.For(player, about?.Words[t.Key] ?? t.Key) : a)]);
    }
}

/// <summary>A word inside a line that is a key of <see cref="Texts"/> itself ("Your horse"): each reader gets it in their language.</summary>
internal sealed record TextKey(string Key)
{
    /// <summary>Keep a given name verbatim. Otherwise let the reader's game language supply the name.</summary>
    internal static object MountName(string? name, bool isDragon, Mount? mount = null) =>
        name is { Length: > 0 } ? name : new TextKey(isDragon ? DragonArmor.HerName : mount?.Words["horse/yours"] ?? "horse/yours");
}

/// <summary>Where a player's horse is.</summary>
internal enum HorseWhereabouts
{
    /// <summary>The player has no horse yet: the first call gives them one.</summary>
    None,
    /// <summary>At home: no body in the world.</summary>
    Home,
    /// <summary>On its way out or back home (a moment).</summary>
    Changing,
    /// <summary>In the world, its saddle empty.</summary>
    Out,
    /// <summary>In the world with a rider (<see cref="HorseState.Rider"/>).</summary>
    Ridden,
    /// <summary>It fell and lies where <see cref="HorseState.Position"/> says, or rests at home (no position).</summary>
    Downed,
}

/// <summary>What the horse was told to do while nobody rides it.</summary>
internal enum HorseOrder { Follow, Stay, Defend }

/// <summary>A player's horse at this moment, as the server knows it.</summary>
internal sealed record HorseState
{
    /// <summary>No horse yet.</summary>
    internal static readonly HorseState None = new();
    public string? NeedsPack { get; init; }

    /// <summary>Which one of its owner's horses it is (<see cref="TamedHorse.Id"/>).</summary>
    public Guid Id { get; init; }
    /// <summary>The one that was called last.</summary>
    public bool Chosen { get; init; }
    public HorseGifts Gifts { get; init; } = HorseGifts.Average;
    /// <summary>What it wears (<see cref="HorseArmors"/>), or null.</summary>
    public string? Armor { get; init; }

    public HorseWhereabouts Where { get; init; }
    public HorseOrder Order { get; init; }
    /// <summary>The name its owner gave it, or null: show the livery's own name then (<see cref="Liveries"/>).</summary>
    public string? Name { get; init; }
    public string Livery { get; init; } = Liveries.Default;
    /// <summary>In the horse's own measure: a sturdy one has more, and a hit takes the same from each (<see cref="HorseNumbers.Health"/>).</summary>
    public int Health { get; init; }
    public int HealthMax { get; init; }
    public int Level { get; init; }
    /// <summary>Metres between the owner and the horse, or null when it has no body near.</summary>
    public double? Distance { get; init; }
    public WorldPosition? Position { get; init; }
    /// <summary>The horse's body, or <see cref="EntityId.None"/>.</summary>
    public EntityId Horse { get; init; }
    /// <summary>Who sits on it (also a friend), or <see cref="EntityId.None"/>.</summary>
    public EntityId Rider { get; init; }
    /// <summary>How long until the next call; zero when they can call.</summary>
    public TimeSpan CallReadyIn { get; init; }
    /// <summary>A fallen horse: how long until a call brings it home by itself; zero when a call does it now.</summary>
    public TimeSpan RestsFor { get; init; }

    /// <summary>What it wears can't come off here: this version of the mod has no such item to put into a bag.</summary>
    public bool ArmorStays { get; init; }
    /// <summary>It is on its way home; its body is still there.</summary>
    public bool GoesHome { get; init; }
    /// <summary>It would go for its owner's foes, but not yet: it still lives in the body it had in the wild (HorseKeeper.Body.cs).</summary>
    public bool FightsLater { get; init; }
    /// <summary>Current food, water and rest (0 to 1 each); full when care is off or untouched.</summary>
    public CareSnapshot Care { get; init; } = CareSnapshot.Full;
    /// <summary>Assigned place id, or null when it has none.</summary>
    public Guid? HomePlace { get; init; }
    /// <summary>True when this mount has run away and waits in the world to be won back.</summary>
    public bool RanAway { get; init; }

    public bool HasHorse => Where != HorseWhereabouts.None;
    public bool IsOut => Where is HorseWhereabouts.Out or HorseWhereabouts.Ridden;
    public bool IsDowned => Where == HorseWhereabouts.Downed;
}

/// <summary>One coat of an animal (mounts/*.json): a body of its own in <c>blocks/</c>.</summary>
/// <param name="Key">The name in blocks and saves ("bay"). Never shown.</param>
/// <param name="Armor">The armour in the colours of this coat (<see cref="HorseArmors"/>), which a horse from before armour was a thing of its
/// own has on; null for one that never wore any. What fits which horse is <see cref="HorseArmors.Fits"/>.</param>
/// <param name="InHerds">Wild ones have it (<see cref="HerdPlan"/>).</param>
/// <param name="Model">The model as the cook knows it, for an animal that no armour is joined to (art/tools/join_armours.py has the list of the others).</param>
/// <param name="Bare">The model without tack that a wild one of these wears (art/kit/blocks.py gives it to the creature of the wild); null: it has the same as a tamed one.</param>
internal sealed record Livery(string Key, string? Armor = null, bool InHerds = true, string? Model = null, string? Bare = null)
{
    /// <summary>The <see cref="Texts"/> key of the name a player reads.</summary>
    internal string NameKey { get; } = "livery/" + Key;
    /// <summary>The same for the coat alone, whatever the horse wears.</summary>
    internal string CoatKey { get; } = "coat/" + Key;
    /// <summary>Which set of pictures goes with the coat. A draft can borrow a body's pictures along with its model.</summary>
    internal string Portrait { get; init; } = Key;
}

/// <summary>All coats of all animals.</summary>
internal static class Liveries
{
    /// <summary>That of a horse nobody knows anything else about: the first one of the first animal.</summary>
    internal const string Default = "bay";

    /// <remarks>One more needs, besides its body: its livery/ and coat/ texts in i18n/, and icons/portraits/KEY.png with KEY-small.png.</remarks>
    internal static IReadOnlyList<Livery> All => Mounts.Coats;

    /// <summary>One of an animal with wings.</summary>
    internal static bool Flies(string livery) => Mounts.Of(livery).Flies;

    /// <summary>Somebody whose animal is <paramref name="from"/> can have it in a coat of <paramref name="to"/>: those that are one kind of pet (creature.pet), a horse with wings or without, among
    /// themselves; every other animal only in its own.</summary>
    internal static bool Changes(Mount from, Mount to) => from == to || from.Kinds.PetPrefix == to.Kinds.PetPrefix;

    /// <summary>The coats of the horses on the meadows.</summary>
    internal static IReadOnlyList<Livery> OfHerds => [.. All.Where(l => l.InHerds)];

    internal static Livery? Find(string? key)
    {
        foreach (var livery in All)
            if (string.Equals(livery.Key, key, StringComparison.OrdinalIgnoreCase)) return livery;
        return null;
    }

    /// <summary>The key, or the default one where something of a horse has to be shown or made. A horse in a save keeps the coat it has there (<see cref="TamedHorse.IsAway"/>).</summary>
    internal static string Known(string? key) => Find(key)?.Key ?? Default;

    /// <summary>The <see cref="Texts"/> key of a coat's name, also of one that only a later version knows.</summary>
    internal static string CoatKeyOf(string? key) => Find(key)?.CoatKey ?? "coat/unknown";
}
