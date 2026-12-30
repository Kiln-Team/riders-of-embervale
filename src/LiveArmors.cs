// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Armour for horses and the dragon in the bags of the running game. Plain items without a level: one is as good as another.</summary>
internal sealed class LiveArmors(Mod mod, Logger log) : IArmorHost
{
    /// <summary>A world is written within a second. When it takes longer the player doesn't wait for it.</summary>
    private const int LongestSaveSteps = 600;

    /// <summary>The bags hold the armour of horses and that of the dragon; one key each, and one way in and out.</summary>
    private static ItemId IdOf(string armor) => armor == DragonArmor.Key ? DragonArmor.ItemId : HorseArmors.ItemIdOf(armor);

    private static bool IsAlive(EntityRef player) => !player.IsNone && (!Capabilities.Is("identity.entities") || player.IsAlive);

    public bool IsItem(string armor) => Capabilities.Is("kiln.items") && IdOf(armor) is { IsNone: false } item && Items.Get(item) is not null;

    public IReadOnlyList<string>? Carried(EntityRef player)
    {
        if (!Capabilities.Is("kiln.items") || !IsAlive(player) || Items.Read(player.Id) is not { Initialized: true } bag) return null;
        List<string> all = [];
        foreach (var armor in HorseArmors.All.Select(a => a.Key).Append(DragonArmor.Key))
            if (IdOf(armor) is { IsNone: false } item) all.AddRange(Enumerable.Repeat(armor, bag.Count(item)));
        return all;
    }

    public async Task<bool?> Take(EntityRef player, string armor, Guid request)
    {
        if (!ItemCosts.StacksAvailable || !IsAlive(player) || IdOf(armor) is not { IsNone: false } item || ItemCosts.Choose(player, item) is not { } slot) return false;
        var paid = await ItemCosts.Take(slot, 1, request);
        if (!paid.Committed) log.Info($"A horse's armor didn't leave its player's bag: {paid.State}, {paid.Reason}");
        return paid.State switch { CostState.Committed => true, CostState.Refused => false, _ => null };
    }

    public async Task<bool> Give(EntityRef player, string armor)
    {
        if (!Capabilities.Is("kiln.items") || !IsAlive(player) || IdOf(armor) is not { IsNone: false } item) return false;
        var given = await Items.Give(player.Id, item, options: GiveOptions.AllOrNothing | GiveOptions.Notify);
        if (given.Status is not (ItemsStatus.Done or ItemsStatus.NoRoom)) log.Info($"A horse's armor didn't get into its player's bag: {given.Reason}");
        return given.Status == ItemsStatus.Done;
    }

    public async Task<bool> Save()
    {
        if (!Capabilities.Is("kiln.saves")) return false;
        var saving = Saves.Request();
        for (var i = 0; i < LongestSaveSteps && !saving.IsCompleted; i++) await mod.Context.Scheduler.NextTick();
        if (saving is { IsCompletedSuccessfully: true, Result: { } done } && done.Ok) return true;
        log.Info($"The world was not saved after a horse's armor changed: {(saving.IsCompletedSuccessfully ? saving.Result.Error : "it takes too long")}");
        return false;
    }
}
