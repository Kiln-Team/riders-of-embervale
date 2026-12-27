// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>A blow at a wild animal: who deals it, and who stands behind them.</summary>
/// <param name="By">The player, or the creature that fights for them. None: the game doesn't say.</param>
/// <param name="Owner">The player it is put down to, or none. Kiln names the player also for what their summons do.</param>
/// <param name="Side">The side of the creature that deals it. Null: no creature deals it.</param>
/// <param name="Summoned">It comes from a totem, a skull or the like that somebody has called: there the game may name the player alone.</param>
internal readonly record struct WildBlow(EntityId By, EntityId Owner, Faction? Side = null, bool Summoned = false);

/// <summary>Whoever fights for a player and is none: summons, pets, companions, villagers. Taming is between a player and the animal. They don't go for one by themselves, and no blow of theirs does
/// anything to it or counts for the player.</summary>
internal static class Helpers
{
    private static bool OnTheirSide(Faction side) => side is Faction.Player or Faction.AutomatedPlayer or Faction.PlayerAlly;

    /// <summary>Whether a helper deals this blow. What nobody can say for sure is the player's own.</summary>
    internal static bool Deals(in WildBlow blow) =>
        blow.Summoned && blow.Owner.IsPlayer || blow is { By: { IsNone: false, IsPlayer: false }, Side: { } side } && (blow.Owner.IsPlayer || OnTheirSide(side));

    /// <summary>Whether this creature helps a player, whatever side the game has it on.</summary>
    internal static bool Is(CreatureInfo creature) =>
        creature is { HasAi: true, Dead: false } && !creature.Entity.IsPlayer && (OnTheirSide(creature.Faction) || Summons.OwnerOf(creature.Entity).IsPlayer || Spawn.OwnerPlayerOf(creature.Entity).IsPlayer);

    internal static CreatureInfo? Find(EntityId entity)
    {
        if (entity.IsNone || entity.IsPlayer || !Capabilities.Is("kiln.creatures") || !Creatures.Available) return null;
        try { return Creatures.Of(entity).Inspect(); }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or KeyNotFoundException) { return null; }
    }

    internal static IReadOnlyList<CreatureInfo> Near(WorldPosition at, double radius)
    {
        if (!Capabilities.Is("kiln.creatures") || !Creatures.Available) return [];
        try { return [.. Creatures.Near(at, radius).Select(Find).OfType<CreatureInfo>().Where(Is)]; }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException) { return []; }
    }
}
