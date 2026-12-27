// SPDX-License-Identifier: MIT
// Who may make the dragon's armour. Its recipe (content/dragon-armor.json) asks for a knowledge of our own (quests/dragon-armor.json). The first
// tamed dragon brings it, and the game then says "new recipe" as for the horn (HornRecipe). Whoever had a dragon before there was an armour
// gets it without a word at their next login. Nobody loses it again.
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="DragonArmorRecipe"/> needs of the game. Tests put their own in its place.</summary>
internal interface IDragonArmorRecipeHost
{
    IEnumerable<EntityId> Players { get; }
    /// <summary>Null while it can't be told.</summary>
    bool? HasDragon(EntityId player);
    /// <summary>Null while it can't be told.</summary>
    bool? Knows(EntityId player);
    /// <param name="announce">The game tells the player of a new recipe.</param>
    void Teach(EntityId player, bool announce);
}

internal sealed class DragonArmorRecipe(IDragonArmorRecipeHost host)
{
    private const double LookEvery = 1;

    /// <summary>Seen here without a dragon: one they have later is their first.</summary>
    private readonly HashSet<EntityId> _without = [];
    private double _since = LookEvery;

    internal void Tick(double seconds)
    {
        if ((_since += seconds) < LookEvery) return;
        _since = 0;
        var here = host.Players.ToHashSet();
        _without.IntersectWith(here);
        foreach (var player in here)
        {
            if (host.Knows(player) is not false) continue;
            var has = host.HasDragon(player);
            if (has is false) _without.Add(player);
            else if (has is true) host.Teach(player, announce: _without.Contains(player));
        }
    }
}

internal sealed class LiveDragonArmorRecipe(Func<EntityId, DragonStall?> stallOf, Logger log) : IDragonArmorRecipeHost
{
    private readonly OwnKnowledge _knowledge = new(DragonArmor.Knowledge, "the dragon's armor", "Dragons fly without one.", log);

    public IEnumerable<EntityId> Players => OwnKnowledge.Players;
    public bool? HasDragon(EntityId player) => stallOf(player) is { IsUnread: false } stall ? stall.Dragons.Count > 0 : null;
    public bool? Knows(EntityId player) => _knowledge.Knows(player);
    public void Teach(EntityId player, bool announce) => _knowledge.Teach(player, announce);
}
