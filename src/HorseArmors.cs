// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Something a horse wears.</summary>
/// <param name="Key">The name in saves. It never changes, and it is never shown. The item in a player's bag is called after it
/// (<see cref="HorseArmors.ItemOf"/>).</param>
/// <param name="Tier">1 to 7, and <see cref="HorseArmors.Legends"/>: which number of <see cref="HorseRules.HitsThroughArmor"/> is its.</param>
/// <param name="NameKey">The <see cref="Texts"/> key of the name a player reads.</param>
/// <param name="PowerKey">The key of the line about what it does for its rider (<see cref="ArmorPowers"/>); null for the usual ones.</param>
/// <param name="LeavesWingsFree">It is made for horses with wings too (<see cref="HorseArmors.Fits"/>).</param>
internal sealed record HorseArmor(string Key, int Tier, string NameKey, string? PowerKey = null, bool LeavesWingsFree = false)
{
    internal bool Legendary => Tier == HorseArmors.Legends;
}

/// <summary>What a horse can wear. Its coat is something else: that is its hair, and it was born with it. Nothing on is null.</summary>
internal static class HorseArmors
{
    /// <summary>What the horses wore that had no name for it yet: the armour in the colours of their coat (<see cref="Livery.Armor"/>).</summary>
    internal const string Unnamed = "barding";

    /// <summary>The tier of the legendary armours. They are all as good as each other, and each does something for its rider.</summary>
    internal const int Legends = 8;

    /// <summary>In the order a player sees them. The five colours of tier 4 can't be made: horses from before had them on.</summary>
    internal static readonly IReadOnlyList<HorseArmor> All =
    [
        new("t1", 1, "armor/t1"),
        new("t2", 2, "armor/t2"),
        new("t3", 3, "armor/t3"),
        new("t4", 4, "armor/t4"),
        new("t4-crimson", 4, "armor/t4-crimson"),
        new("t4-violet", 4, "armor/t4-violet"),
        new("t4-azure", 4, "armor/t4-azure"),
        new("t4-forest", 4, "armor/t4-forest"),
        new("t4-gilded", 4, "armor/t4-gilded"),
        new("t5", 5, "armor/t5"),
        new("t6", 6, "armor/t6"),
        new("t7", 7, "armor/t7"),
        new("l1", Legends, "armor/l1", "armor/l1-power", LeavesWingsFree: true),
        new("l2", Legends, "armor/l2", "armor/l2-power", LeavesWingsFree: true),
        new("l3", Legends, "armor/l3", "armor/l3-power", LeavesWingsFree: true),
        new("l4", Legends, "armor/l4", "armor/l4-power", LeavesWingsFree: true),
    ];

    /// <summary>How much of a hit gets through: with nothing on, then for each tier, and last for the legendary ones.</summary>
    internal static readonly IReadOnlyList<double> Hits = [1.25, 1.18, 1.12, 1.06, 1, 0.92, 0.85, 0.78, 0.72];

    /// <summary>Null for nothing, and for armour of another version.</summary>
    internal static HorseArmor? Find(string? key) => All.FirstOrDefault(a => a.Key == key);

    /// <summary>The one rule of which horse can wear what. The legendary ones leave room for wings. The others lie where wings grow, so a horse
    /// that has some wears only those that were made once more for it: then there is a model of them on it. All seven that can be made are; the
    /// colours the first horses came in (<c>t4-crimson</c> and the like) aren't. An animal with another body wears what there is a model of on it, and nothing else.</summary>
    internal static bool Fits(HorseArmor armor, string coat, HorseModels? models = null) =>
        Mounts.Of(coat) is { Armour: not null } mount && (mount.Armour.Needed || (models ?? HorseModels.Made) is var looks && (looks.Shows(coat, armor.Key) || armor.LeavesWingsFree && looks.Joins(coat)));

    /// <summary>The item's name in <c>blocks/</c>.</summary>
    internal static string ItemOf(string key) => "horse-armor-" + key;

    /// <summary>The item here, or none: another version's, or its block is not in this one.</summary>
    internal static ItemId ItemIdOf(string key) => ItemNamed(ItemOf(key));

    /// <summary>The same for any item of ours by its name in <c>blocks/</c>.</summary>
    internal static ItemId ItemNamed(string name) =>
        s_items.TryGetValue(name, out var known) ? known
        : Blocks.Find(name, HorseKinds.ModId) is { } item ? s_items[name] = new ItemId(item.Id) : ItemId.None;

    /// <summary>Whether there is any armour to have in this version of the mod. Without it the stable window has no place for one.</summary>
    internal static bool AnyHere => All.Any(a => !ItemIdOf(a.Key).IsNone);

    // An id is the mod's name and the item's: it is the same for good.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ItemId> s_items = new();

    /// <summary>How much of a hit gets through to a horse of this coat. An armour nobody here knows lets through what the usual one does: it
    /// is a newer version's, not nothing.</summary>
    internal static double HitsThrough(string? armor, string coat, HorseRules rules)
    {
        var tier = armor is null ? 0 : Find(armor)?.Tier;
        if (tier is not { } known) return 1;
        // The table begins with a horse that is weaker for having nothing on. Others never wore any and aren't: with nothing on they are
        // at 1, and an armour that fits them takes the same share off as from any horse.
        return rules.HitsThroughArmor(known) / (Mounts.Of(coat).Armour is { Needed: true } ? 1 : rules.HitsThroughArmor(0));
    }

    /// <summary>How much more a horse takes by what it wears: at 2 each hit costs it half as much.</summary>
    internal static double Toughness(string? armor, string coat, HorseRules rules) => 1 / HitsThrough(armor, coat, rules);
}
