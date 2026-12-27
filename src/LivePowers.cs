// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The running game, for what a legendary armour does for its rider.</summary>
internal sealed class LivePowers(LiveWorld world, Logger log) : IPowersHost
{
    /// <summary>Where a creature's eyes are in its own data: metres, and the share of them at night.</summary>
    private const string Sight = "combatCommitmentSetup.view.range", AtNight = "combatCommitmentSetup.view.nightRangeFactor";

    // It is asked for twice a second, and it doesn't change.
    private readonly Dictionary<EntityId, (double Day, double Night)> _sights = [];
    private readonly HashSet<string> _said = [];

    public HorseRules Rules => world.Rules;
    public bool TryGetHealth(EntityId entity, out Health health) => world.TryGetHealth(entity, out health);
    public void Heal(EntityId entity, int amount) => world.Heal(entity, amount);

    public void Show(EntityId rider, string armor, double seconds)
    {
        if (!Capabilities.Is("abilities.buffs") || !Capabilities.Is("abilities.buff_list")) return;
        if (Blocks.Find(ArmorPowers.StatusOf(armor), HorseKinds.ModId) is { } status) _ = Put(rider, status.Id, seconds);
    }

    private async Task Put(EntityId rider, uint status, double seconds)
    {
        try { await Abilities.RenewBuff(rider, status, TimeSpan.FromSeconds(seconds), rider); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { Say("The status of a legendary armor", e); }
    }

    public IEnumerable<Watcher> Watchers(EntityId rider, double within)
    {
        if (!Capabilities.Is("kiln.creatures") || !Creatures.Available || !Capabilities.Is("kiln.npcai") || !Factions.Available || world.PositionOf(rider) is not { } at) return [];
        var night = Capabilities.Is("kiln.time") && !Time.IsDay;
        var found = new List<Watcher>();
        if (_sights.Count > 500) _sights.Clear();
        try
        {
            foreach (var foe in Creatures.Near(at, within))
                if (Creatures.Of(foe).Inspect() is { } creature && Foes.Is(creature) && world.PositionOf(foe) is { } there && SightOf(foe) is { } sight)
                    found.Add(new(foe, there.DistanceTo(at), night ? sight.Night : sight.Day, creature.Target));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Say("Creatures near a rider", e); }
        return found;
    }

    /// <summary>Null for a creature without such eyes: it is left as it is.</summary>
    private (double Day, double Night)? SightOf(EntityId foe)
    {
        if (_sights.TryGetValue(foe, out var known)) return known;
        try
        {
            var ai = Creatures.Of(foe).Ai;
            var day = ai.GetNumber(Sight);
            return _sights[foe] = (day, day * ai.GetNumber(AtNight));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException or FormatException)
        {
            Say("How far a creature sees", e);
            return null;
        }
    }

    public void Overlook(EntityId foe, EntityId whom, double seconds) => Relate(foe, whom, Relation.Neutral, seconds);
    public void Notice(EntityId foe, EntityId whom) => Relate(foe, whom, Relation.Game, 0);

    private void Relate(EntityId foe, EntityId whom, Relation relation, double seconds)
    {
        if (!Capabilities.Is("kiln.npcai") || !Factions.Available) return;
        // One of the two can be gone since it was looked at.
        try { Factions.RelatePair(foe, whom, relation, seconds); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { Say("A creature that overlooks a rider", e); }
    }

    public IDisposable ListenForBlows(Action<EntityId> by) => Events.On<EntityDamagedEvent>(e =>
    {
        if (e.Amount <= 0 || (e.Flags & HitFlags.Healing) != 0) return;
        by(e.OwnerPlayer);
        if (e.Attacker != e.OwnerPlayer) by(e.Attacker);
    });

    /// <summary>Once for each kind of trouble: these are asked for all the time.</summary>
    private void Say(string what, Exception e)
    {
        if (_said.Add(what + e.GetType().Name)) log.Debug($"{what}: {e.Message}");
    }
}
