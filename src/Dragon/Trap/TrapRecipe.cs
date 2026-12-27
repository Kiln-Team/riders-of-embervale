// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="TrapRecipe"/> needs of the game.</summary>
internal interface ITrapRecipeHost
{
    IEnumerable<EntityId> Players { get; }
    /// <summary>A dragon is in the sky near them.</summary>
    bool SeesDragon(EntityId player);
    /// <summary>The head of a Fell Dragon Youngling is in their bag: the bait.</summary>
    bool HasBait(EntityId player);
    /// <summary>Null while it can't be told.</summary>
    bool? Knows(EntityId player);
    /// <summary>The world has noted that they knew it.</summary>
    bool HasKnown(EntityId player);
    void Note(EntityId player);
    /// <param name="announce">The game tells the player of a new recipe.</param>
    void Teach(EntityId player, bool announce);
}

/// <summary>Who may make a trap: whoever has seen a dragon, or holds what one smells. Before that the recipe isn't on their list, and the game says "new recipe" when it comes.
/// The game forgets it as soon as the character is once in a world without the mod, so this world's own note gives it back, without a word.</summary>
internal sealed class TrapRecipe(ITrapRecipeHost host)
{
    private const double LookEvery = 2;
    private double _since = LookEvery;

    internal void Tick(double seconds)
    {
        if ((_since += seconds) < LookEvery) return;
        _since = 0;
        foreach (var player in host.Players)
        {
            if (host.Knows(player) is not { } knows) continue;
            if (knows) host.Note(player);
            else if (host.HasKnown(player)) host.Teach(player, announce: false);
            else if (host.SeesDragon(player) || host.HasBait(player)) host.Teach(player, announce: true);
        }
    }
}

internal sealed class LiveTrapRecipe(LiveWorld world, WildDragons dragons, Func<TrapsRecord?> book, Logger log) : ITrapRecipeHost
{
    private readonly OwnKnowledge _knowledge = new(TrapItem.Knowledge, "a dragon trap", "An admin can still set one up: /horse dragon trap.", log);
    private ItemId _bait = ItemId.None;

    public IEnumerable<EntityId> Players => OwnKnowledge.Players;
    /// <summary>Metres from which nobody misses one in the sky.</summary>
    private const double Seen = 250;
    public bool SeesDragon(EntityId player) =>
        dragons.Body is { IsNone: false } body && world.PositionOf(body) is { } there && world.PositionOf(player) is { } here && there.DistanceTo(here) < Seen;
    public bool? Knows(EntityId player) => _knowledge.Knows(player);
    public void Teach(EntityId player, bool announce) => _knowledge.Teach(player, announce);
    public bool HasKnown(EntityId player) => world.CharacterOf(player) is { IsNone: false } character && book()?.Makers?.Contains(character.Text) == true;

    public void Note(EntityId player)
    {
        if (world.CharacterOf(player) is { IsNone: false } character && book() is { } record) (record.Makers ??= []).Add(character.Text);
    }

    public bool HasBait(EntityId player)
    {
        if (!Capabilities.Is("kiln.items")) return false;
        if (_bait.IsNone) _bait = Items.Lookup(TrapItem.Bait)?.Id ?? ItemId.None;
        return !_bait.IsNone && Items.Read(player) is { Initialized: true } bag && bag.Count(_bait) > 0;
    }
}
