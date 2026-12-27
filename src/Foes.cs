// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What a creature is to a mount or dragon beside its owner.</summary>
internal enum GuardTarget
{
    /// <summary>Never attacked: players, player allies, mounts, pets, villagers, farm animals, wild dragons, animals being tamed, dead or non-AI.</summary>
    Spared,
    /// <summary>An animal that can be tamed and is not currently being tamed: attacked only if it attacks the owner first.</summary>
    Tamable,
    /// <summary>A hostile enemy: attacked when it hurts the owner or is hit by the owner.</summary>
    Hostile,
}

/// <summary>Whom a horse may hurt and who may hurt it: living creatures of the sides that fight players. Never players, pets, villagers,
/// tamed or farm animals, whoever rides. It is the rule Kiln.Pets has for the horse's own attacks, asked here for the blows the mod deals.</summary>
internal static class Foes
{
    // A pet, a summoned creature or a totem may have a player credited for its hit.
    // Only a player's own blow (including a projectile) starts another fight.
    internal static EntityId Attacker(EntityHurtEvent e)
    {
        if (e.OwnerPlayer.IsNone) return e.Attacker;
        if (!e.Attacker.IsPlayer && Helpers.Find(e.Attacker) is { HasAi: true }) return EntityId.None;
        try
        {
            var cause = Abilities.CauseOf(e);
            if (cause?.Kind == HitCauseKind.Summon ||
                cause is { OriginEntity: { IsNone: false, IsPlayer: false } from } && Helpers.Find(from) is { HasAi: true })
                return EntityId.None;
        }
        catch (Exception x) when (x is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException) { }
        return e.OwnerPlayer;
    }

    internal static bool Is(CreatureInfo creature) =>
        creature is { HasAi: true, Dead: false } && PetTargetPolicy.DefaultHostileFactions.Contains(creature.Faction);

    internal static bool Is(EntityId entity)
    {
        if (entity.IsNone || !Capabilities.Is("kiln.creatures") || !Creatures.Available) return false;
        try { return Creatures.Of(entity).Inspect() is { } creature && Is(creature); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    internal static IReadOnlyList<EntityId> Near(WorldPosition at, double radius)
    {
        if (!Capabilities.Is("kiln.creatures") || !Creatures.Available) return [];
        try { return Creatures.Near(at, radius).Where(Is).ToArray(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return []; }
    }
}
