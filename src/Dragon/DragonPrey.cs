// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A player near a dragon. Places are metres from where its visit began.</summary>
/// <param name="Character">The key of their character as text.</param>
/// <param name="At">Their feet.</param>
internal readonly record struct DragonVisitor(EntityId Entity, string Character, Vector3 At)
{
    /// <summary>The way they look, up and down as well.</summary>
    internal Vector3 Looks { get; init; } = Vector3.UnitZ;
    /// <summary>The way their body stands, in degrees. Null when unknown.</summary>
    internal float? Yaw { get; init; }
    internal int Level { get; init; } = 25;
    /// <summary>Of their health, 0 to 1.</summary>
    internal double Health { get; init; } = 1;
    /// <summary>Alive, and not down.</summary>
    internal bool Up { get; init; } = true;
    /// <summary>The share of the sky over them that is free; 0: under a roof.</summary>
    internal double Open { get; init; } = 1;
    internal bool AtBase { get; init; }
    /// <summary>Metres to where new characters begin.</summary>
    internal double FromFirstSpawn { get; init; } = double.MaxValue;
    /// <summary>In the air: a glider, a pegasus; for a dragon that hunts (<see cref="LiveHunts"/>) on one of their own too.</summary>
    internal bool Flies { get; init; }
    /// <summary>On the back of a dragon of their own, on the ground or in the air: their feet are high over it, but they stand on nothing.</summary>
    internal bool OnDragon => !Dragon.IsNone;
    /// <summary>The body of that dragon.</summary>
    internal EntityId Dragon { get; init; }
    /// <summary>She flies as they want, and isn't on her way to a place to land: wind may carry her aside.</summary>
    internal bool Drifts { get; init; }
    /// <summary>Holds on to something: a wall, a ladder, the rope of a hook.</summary>
    internal bool Holds { get; init; }
    /// <summary>The one who is down and whom they are helping up now.</summary>
    internal EntityId Helps { get; init; }
    internal bool Shield { get; init; }
    internal bool Rolls { get; init; }
    /// <summary>The horse they sit on.</summary>
    internal EntityId Horse { get; init; }
}

/// <summary>One of the shroud's creatures near a dragon. No others are told to it: no pets, no horses, no animals of a farm, no villagers.</summary>
internal readonly record struct DragonCreature(EntityId Entity, Vector3 At)
{
    internal bool Up { get; init; } = true;
    internal bool Boss { get; init; }
    /// <summary>Null: nobody could look yet.</summary>
    internal bool? OpenSky { get; init; } = true;
    /// <summary>A player can see it.</summary>
    internal bool Seen { get; init; } = true;
}

/// <summary>What a dragon goes for.</summary>
/// <param name="Character">Null for one of the shroud's creatures.</param>
internal readonly record struct DragonTarget(EntityId Entity, Vector3 At, string? Character);

/// <summary>Why a dragon doesn't go for a player.</summary>
internal enum DragonSpares { No, Setting, LowLevel, FirstSpawn, AtBase, Roof, Flies, Hurt }

/// <summary>Whom a dragon chooses, and whom it leaves alone.</summary>
internal static class DragonPrey
{
    /// <summary>Why it leaves a player alone; the first three: whom nothing a dragon does ever hurts.</summary>
    internal static DragonSpares Why(in DragonVisitor player, DragonRules rules) =>
        rules.Hunt == DragonsHuntPlayers.No ? DragonSpares.Setting
        : player.Level < rules.FromLevel ? DragonSpares.LowLevel
        : player.FromFirstSpawn < rules.FromFirstSpawn ? DragonSpares.FirstSpawn
        : player.AtBase ? DragonSpares.AtBase
        : player.Open <= 0 ? DragonSpares.Roof
        : player.Flies ? DragonSpares.Flies
        : !player.Up || player.Health < DragonNumbers.HealthyFrom ? DragonSpares.Hurt
        : DragonSpares.No;

    internal static bool Spared(in DragonVisitor player, DragonRules rules) => Why(player, rules) is DragonSpares.Setting or DragonSpares.LowLevel or DragonSpares.FirstSpawn;

    /// <summary>Whether it may go for a player.</summary>
    /// <param name="peace">It went for them not long ago; what they did to it since doesn't count here.</param>
    internal static bool May(in DragonVisitor player, DragonRules rules, bool peace) => !peace && Why(player, rules) == DragonSpares.No;

    /// <param name="perhaps">Also one nobody has looked over yet.</param>
    internal static bool May(in DragonCreature creature, IReadOnlyList<DragonVisitor> players, bool perhaps = false)
    {
        if (creature is not { Up: true, Boss: false } || !(creature.OpenSky ?? perhaps)) return false;
        foreach (var player in players)
            if (Flat(player.At - creature.At) < DragonNumbers.FromPlayers) return false;
        return true;
    }

    /// <summary>The creature to burn: one that a player sees, and of those the nearest to the middle.</summary>
    internal static DragonTarget? Among(IReadOnlyList<DragonCreature> creatures, IReadOnlyList<DragonVisitor> players, Vector3 middle, bool perhaps = false)
    {
        DragonCreature? best = null;
        foreach (var one in creatures)
        {
            if (Flat(one.At - middle) > DragonNumbers.PreyWithin || !May(one, players, perhaps)) continue;
            if (best is not { } now || (one.Seen, -Flat(one.At - middle)).CompareTo((now.Seen, -Flat(now.At - middle))) > 0) best = one;
        }
        return best is { } found ? new(found.Entity, found.At, null) : null;
    }

    /// <summary>The player to hunt: the one who hurt it most, or else the one who stands most in the open.</summary>
    /// <param name="hurt">What each has taken of its health.</param>
    /// <param name="angry">It hunts only those who hurt it, and gives them no peace.</param>
    /// <param name="left">Not these: it has gone for them on this visit.</param>
    internal static DragonTarget? Among(IReadOnlyList<DragonVisitor> players, Vector3 middle, DragonRules rules, IReadOnlyDictionary<EntityId, double> hurt, bool angry,
        IReadOnlySet<EntityId> left, Func<string, bool> inPeace)
    {
        DragonVisitor? best = null;
        foreach (var one in players)
        {
            var did = hurt.GetValueOrDefault(one.Entity);
            if (left.Contains(one.Entity) || angry && did <= 0 || Flat(one.At - middle) > DragonNumbers.PreyWithin || !May(one, rules, did <= 0 && inPeace(one.Character))) continue;
            if (best is not { } now || (did, one.Open).CompareTo((hurt.GetValueOrDefault(now.Entity), now.Open)) > 0) best = one;
        }
        return best is { } found ? new(found.Entity, found.At, found.Character) : null;
    }

    internal static double Flat(Vector3 way) => new Vector2(way.X, way.Z).Length();
}
