// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>The line that says what a mount eats: a player who has one for hours no longer knows what it was tamed with.</summary>
internal static class Eats
{
    internal const string Line = "care/eats", Meat = "care/eats-meat";

    /// <summary>The key of that line, before it is put in the animal's own words. Whoever takes nothing but raw meat needs no line of its own: a pack made before there was one says it too.</summary>
    internal static string KeyOf(Mount? mount, bool isDragon) =>
        isDragon || CareTicker.FoodListOf(mount, false) is { Count: > 0 } foods && foods.All(f => DragonFoods.WorthOf(f.Item) > 0) ? Meat : Line;
}
