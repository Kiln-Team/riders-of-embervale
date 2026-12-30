// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>The Stolen Night, the armour of a player's own tamed dragon (out/dragon/armour/PROPOSAL.md). There is one; its key is not one of the horse's
/// (HorseArmors), so nothing that goes through those puts it on a horse.</summary>
internal static class DragonArmor
{
    /// <summary>What the saved dragon says she wears (TamedDragon.Armor), and what a window or a command names it by.</summary>
    internal const string Key = "night";
    /// <summary>Its item (blocks/dragon-armour.items.json).</summary>
    internal const string Item = "dragon-armor-night";
    /// <summary>quests/dragon-armor.json: who has it may make the armour.</summary>
    internal const string Knowledge = "dragon-armor";
    /// <summary>The <see cref="Texts"/> key of its name.</summary>
    internal const string NameKey = "armor/night";
    /// <summary>Lines about her that the keeper and the stable window say: they ask for no animal by its name.</summary>
    internal const string HerName = "own-dragon/name", SheIsOut = "window/dragon-out", Busy = "own-dragon/busy", NoneToPick = "armor/dragon-none";

    /// <summary>Its power, "Under the night sky": from dusk to dawn her breath comes back so many times as fast. Its status is <c>armor-power-night</c>
    /// (blocks/powers.json), its line in the stable window <see cref="PowerKey"/>.</summary>
    internal const double Quicker = 1.25;
    internal const string PowerKey = "armor/night-power";

    /// <summary>Her two looks in the armour are cooked (assets/cook.json, made by art/dragon/armour/join.py). False: she keeps her plain one, and nobody asks the game for them.</summary>
    internal static bool Cooked => true;

    /// <summary>The model of her whole body with the armour on (out/dragon/armour/HANDOVER.md); null, for nothing on or an armour this version doesn't know, is her own.</summary>
    /// <param name="color">One of <see cref="DragonBook.Names"/>.</param>
    internal static Guid? LookOf(string color, string? armor) => armor == Key ? HorseModels.IdOf($"models/looks/dragon-{color}-night") : null;

    /// <summary>The item here, or none: its block is not in this start's data.</summary>
    internal static Kiln.ItemId ItemId => HorseArmors.ItemNamed(Item);

    /// <summary>Her armor (The Stolen Night) goes no deeper than she does herself, so she may lie down in it (ART-HANDOVER.md).</summary>
    internal static bool CanLieDownIn(string? armor) => string.IsNullOrEmpty(armor) || armor == Key;

    /// <summary>No armor of hers clips deeply while drinking at ground level (ART-HANDOVER.md).</summary>
    internal static bool CanDrinkLowIn(string? armor) => true;
}
