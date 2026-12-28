// SPDX-License-Identifier: MIT
// Who may make a War Horn. Its recipe (content/horn.json) asks for a knowledge of our own (quests/horn.json), and the game's crafting
// menu lists it for those who have that. The first mount brings it, a dragon as well as a horse, and the game then says "new recipe" as for
// any other. Whoever had one before this rule gets it without a word, and so does everybody where the first call gives a horse. Nobody loses it again.
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="HornRecipe"/> needs of the game. Tests put their own in its place.</summary>
internal interface IHornRecipeHost
{
    IEnumerable<EntityId> Players { get; }
    bool HorsesMustBeTamed { get; }
    /// <summary>A mount of any kind, a dragon too. Null while it can't be told.</summary>
    bool? HasMount(EntityId player);
    /// <summary>Null while it can't be told.</summary>
    bool? Knows(EntityId player);
    /// <param name="announce">The game tells the player of a new recipe.</param>
    void Teach(EntityId player, bool announce);
}

internal sealed class HornRecipe(IHornRecipeHost host)
{
    /// <summary>The knowledge's name in quests/horn.json.</summary>
    internal const string Knowledge = "war-horn";
    private const double LookEvery = 1;

    /// <summary>Seen here without a mount: one they have later is their first.</summary>
    private readonly HashSet<EntityId> _without = [];
    private double _since = LookEvery;

    internal void Tick(double seconds)
    {
        if ((_since += seconds) < LookEvery) return;
        _since = 0;
        var here = host.Players.ToHashSet();
        _without.IntersectWith(here);
        foreach (var player in here) Look(player);
    }

    private void Look(EntityId player)
    {
        if (host.Knows(player) is not false) return;
        if (host.HorsesMustBeTamed && host.HasMount(player) is not true)
        {
            if (host.HasMount(player) is false) _without.Add(player);
            return;
        }
        host.Teach(player, announce: _without.Contains(player));
    }
}

internal sealed class LiveHornRecipe(Logger log) : IHornRecipeHost
{
    /// <summary>Whether they have a dragon, null while it can't be told. Not set: nobody can have one here.</summary>
    internal Func<EntityId, bool?>? HasDragon { get; set; }

    private readonly OwnKnowledge _knowledge = new(HornRecipe.Knowledge, "a War Horn", "Horses come and go without one too: F10 or /horse.", log);

    public IEnumerable<EntityId> Players => OwnKnowledge.Players;
    public bool HorsesMustBeTamed => Settings.Rules.HorsesMustBeTamed;
    public bool? HasMount(EntityId player) => Either(Stable.HasHorse(player), HasDragon is { } dragon ? dragon(player) : false);
    public bool? Knows(EntityId player) => _knowledge.Knows(player);
    public void Teach(EntityId player, bool announce) => _knowledge.Teach(player, announce);

    /// <summary>One is enough. No only where both are known to be a no.</summary>
    internal static bool? Either(bool? horse, bool? dragon) => horse | dragon;
}

/// <summary>A knowledge of the mod's own (quests/*.json) that a recipe asks for.</summary>
/// <param name="makes">What one makes with it, and <paramref name="else_"/> what to do where nobody can learn it.</param>
internal sealed class OwnKnowledge(string name, string makes, string else_, Logger log)
{
    private readonly uint _id = NativeIds.Knowledge(HorseKinds.ModId, name);
    private bool _said;

    internal static IEnumerable<EntityId> Players => Capabilities.Is("kiln.players") ? Kiln.Players.All.Where(p => p.InGame).Select(p => p.Entity) : [];

    /// <summary>Null while it can't be told.</summary>
    internal bool? Knows(EntityId player)
    {
        if (!Capabilities.Is("kiln.knowledge")) return Unknown("Kiln can't read what players know on this build of the game");
        try
        {
            return Knowledge.For(player).Get(_id) is { } known ? known.IsSet : Unknown("the mod's quests folder is not in this start's data");
        }
        catch (Exception e) when (e is NotSupportedException or KilnUnavailableException) { return null; }  // just leaving, or no world yet
    }

    internal void Teach(EntityId player, bool announce) => _ = Give(player, announce);

    private async Task Give(EntityId player, bool announce)
    {
        try
        {
            // The game's own way announces it. Written straight into the player's knowledge it doesn't.
            var given = announce ? await Knowledge.For(player).Grant(_id) : await Knowledge.For(player).Set(_id, 1);
            if (!given.Ok) log.Debug($"A player doesn't have the recipe for {makes} yet ({given.Status}).");
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Unknown(e.Message); }
    }

    private bool? Unknown(string why)
    {
        if (!_said) log.Warn($"Nobody new can learn to make {makes} here: {why}. {else_}");
        _said = true;
        return null;
    }
}
