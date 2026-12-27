// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Shared by a ridden dragon's breath and blows. A hostile faction alone does not tell
/// whether an animal belongs to somebody or can be tamed.</summary>
internal sealed class OwnTargets
{
    internal Func<EntityId, bool>? IsBeingTamed { get; set; }
    private readonly HashSet<Guid> _wild = [];
    private readonly Dictionary<EntityId, TameAttemptId> _taming = [];
    private ulong? _readAt;
    private IReadOnlyList<TamingDefinition> _rules = [];
    internal Func<ulong>? Step { get; set; }

    // A canceled attempt can finish settling after its replacement has begun.
    internal void TamingBegan(EntityId target, TameAttemptId attempt) => _taming[target] = attempt;
    internal void TamingEnded(EntityId target, TameAttemptId attempt)
    {
        if (_taming.TryGetValue(target, out var current) && current == attempt) _taming.Remove(target);
    }
    internal bool BeingTamed(EntityId entity) => _taming.ContainsKey(entity);

    internal static bool Story(string template) => template.Contains("_lore_", StringComparison.OrdinalIgnoreCase)
        || template.Contains("_quest", StringComparison.OrdinalIgnoreCase);

    private IReadOnlyList<TamingDefinition> Rules()
    {
        // Kiln snapshots the entire definition table on each read. One copy for all guards this step.
        var step = Step?.Invoke();
        if (step is null || _readAt != step)
        {
            _rules = Taming.Definitions;
            _readAt = step;
        }
        return _rules;
    }
    private HashSet<Guid>? _spared;
    private readonly Dictionary<string, HashSet<Guid>> _tameable = [];

    private HashSet<Guid> MountBodies()
    {
        HashSet<Guid> all = [.. DragonTargets.All.Select(target => target.Template)];
        foreach (var name in DragonBook.Names) Add(DragonKinds.CreatureOf(name));
        foreach (var coat in Liveries.All)
        {
            Add(HorseKinds.CreatureOf(coat.Key));
            foreach (var wild in HorseKinds.TakesOver(coat.Key))
                if (Blocks.Find(wild, HorseKinds.ModId) is CreatureHandle body) _wild.Add(body.Guid);
        }
        return all;

        void Add(string name)
        {
            if (Blocks.Find(name, HorseKinds.ModId) is CreatureHandle body) all.Add(body.Guid);
        }
    }

    internal static bool MayHit(EntityId entity, CreatureKind kind, Faction side) =>
        !entity.IsNone && !entity.IsPlayer && kind is CreatureKind.Enemy or CreatureKind.Wildlife && LiveOwnDragons.Burns(side);

    internal static bool Matches(string name, string rule) => rule.EndsWith('*')
        ? name.AsSpan().StartsWith(rule.AsSpan(0, rule.Length - 1), StringComparison.OrdinalIgnoreCase)
        : name.Equals(rule, StringComparison.OrdinalIgnoreCase);

    // A mod may name one creature or a whole family. Resolve each rule once, outside the per-foe path.
    private bool MatchesBlock(Guid template, string rule)
    {
        if (_tameable.TryGetValue(rule, out var known)) return known.Contains(template);
        var split = rule.IndexOf(':');
        if (split <= 0) return false;
        var mod = rule[..split];
        var name = rule[(split + 1)..];
        HashSet<Guid> bodies = [];
        if (!name.EndsWith('*')) Add(name);
        else if (Blocks.Report().TryGetValue(mod, out var report))
            foreach (var block in report.Blocks)
                if (Matches(block, name)) Add(block);
        _tameable[rule] = bodies;
        return bodies.Contains(template);

        void Add(string block)
        {
            if (Blocks.Find(block, mod) is CreatureHandle creature) bodies.Add(creature.Guid);
        }
    }

    internal OwnFoeKind? Kind(EntityId one) =>
        Check(one, false, out var rank) == GuardTarget.Hostile ? rank : null;

    internal GuardTarget ForGuard(EntityId one) => Check(one, true, out _);

    private GuardTarget Check(EntityId one, bool guarding, out OwnFoeKind rank)
    {
        rank = OwnFoeKind.Ordinary;
        if (!World.Available || Helpers.Find(one) is not { HasAi: true, Dead: false } creature ||
            creature.Kind is not (CreatureKind.Enemy or CreatureKind.Wildlife) ||
            (guarding ? !PetTargetPolicy.DefaultHostileFactions.Contains(creature.Faction) && creature.Faction != Faction.Wildlife
                      : !MayHit(one, creature.Kind, creature.Faction)) ||
            (_spared ??= MountBodies()).Contains(creature.Template) || World.Has(one, "IsTame") ||
            Helpers.Is(creature) || !Summons.OwnerOf(one).IsNone) return GuardTarget.Spared;
        if (guarding && (BeingTamed(one) || Story(creature.TemplateName))) return GuardTarget.Spared;
        if (_wild.Contains(creature.Template))
            return guarding && IsBeingTamed?.Invoke(one) == false ? GuardTarget.Tamable : GuardTarget.Spared;
        if (Creatures.Template(creature.Template) is not { IsVillager: false } template) return GuardTarget.Spared;
        rank = template.IsBoss ? OwnFoeKind.Boss : template.IsElite ? OwnFoeKind.Strong : OwnFoeKind.Ordinary;
        if (creature.Kind == CreatureKind.Wildlife || World.Has(one, "DynamicWildlife"))
        {
            if (!NativeTaming.Available) return GuardTarget.Spared;
            var taming = NativeTaming.Read(one);
            if (taming is { Progress: > 0 }) return GuardTarget.Spared;
            if (taming is { Tameable: true }) return GuardTarget.Tamable;
        }
        if (Taming.Available && Rules() is { Count: > 0 } rules)
        {
            var gameName = "game:" + template.Name;
            foreach (var definition in rules)
                foreach (var rule in definition.Creatures)
                    if (rule.StartsWith("game:", StringComparison.OrdinalIgnoreCase) ? Matches(gameName, rule) : MatchesBlock(creature.Template, rule))
                        return GuardTarget.Tamable;
        }
        return creature.Faction == Faction.Wildlife ? GuardTarget.Tamable : GuardTarget.Hostile;
    }
}
