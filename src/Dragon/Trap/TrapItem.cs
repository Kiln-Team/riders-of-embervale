// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The trap as a thing in the bag (blocks/dragon-trap.json).</summary>
internal static class TrapItem
{
    /// <summary>Its name there; the item is this and ".item", as with every item of an ability.</summary>
    internal const string Block = "dragon-trap";
    internal const string Ability = HorseKinds.ModId + ":" + Block;
    /// <summary>What brings the dragon, the head of a young one: whoever has one learns to make a trap.</summary>
    internal const string Bait = "Material_TX_Trophy_Fell_Dragon_head";
    /// <summary>The knowledge the recipe asks for (quests/dragon-trap.json).</summary>
    internal const string Knowledge = "dragon-trap";

    private static ItemId s_id = ItemId.None;

    /// <summary>None until the game's items are there.</summary>
    internal static ItemId Id => !s_id.IsNone ? s_id : Blocks.Find(Block + ".item", HorseKinds.ModId) is { } item ? s_id = new ItemId(item.Id) : ItemId.None;
}
