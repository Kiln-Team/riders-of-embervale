// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// A horse, and any other animal, as Kiln.Pets knows it: one kind of pet for each livery. A pet's look belongs to its kind and a record can't change its
/// kind, so a new coat is a new record (<see cref="HorseKeeper"/> hands everything over). Everything else is the same for all of them.
/// </summary>
internal static class HorseKinds
{
    internal const string ModId = "kiln-warhorse";
    private const string DefinitionsCapability = "pets.definitions";

    /// <summary>The creature block (blocks/creatures.json) of a livery.</summary>
    internal static string CreatureOf(string livery) => Mounts.Of(livery).Kinds.Tame(livery);

    /// <summary>The creatures (blocks/wild.json) whose living body a horse of this livery takes over when it is tamed: the wild horse of its own coat, and
    /// none for one that no herd has.</summary>
    internal static IReadOnlyList<string> TakesOver(string livery) => Liveries.Find(livery) is { InHerds: true } ? [WildKinds.CreatureOf(livery)] : [];

    internal static string DefinitionOf(string livery) => $"{ModId}:{PetOf(livery)}";
    private static string PetOf(string livery) => Mounts.Of(livery).Kinds.PetPrefix + livery;

    /// <summary>The livery of one of our kinds of pet, or null for another mod's. A livery that this version doesn't have any more
    /// is the first one of its animal: that horse is still its owner's (<see cref="HorseKeeper"/> gives it a kind there is).</summary>
    internal static string? LiveryOf(string definition)
    {
        if (definition.Length <= ModId.Length || definition[ModId.Length] != ':' || !definition.StartsWith(ModId, StringComparison.Ordinal)) return null;
        var pet = definition.AsSpan(ModId.Length + 1);
        string? first = null;
        foreach (var mount in Mounts.All)
        {
            if (!pet.StartsWith(mount.Kinds.PetPrefix, StringComparison.Ordinal)) continue;
            foreach (var coat in mount.Coats)
                if (pet[mount.Kinds.PetPrefix.Length..].Equals(coat.Key, StringComparison.OrdinalIgnoreCase)) return coat.Key;
            first ??= mount.Coats[0].Key;
        }
        return first;
    }

    /// <summary>The livery of a body that was just made, or null for anything else. Kiln makes a creature block's body by its template's
    /// name, and then says no GUID. <paramref name="body"/> gives the template of a creature block of ours.</summary>
    internal static string? LiveryOfBody(string? name, Guid? template, Func<string, (string Name, Guid Id)?> body)
    {
        foreach (var livery in Liveries.All)
            if (body(CreatureOf(livery.Key)) is { } ours && (template is { } made ? made == ours.Id : name == ours.Name)) return livery.Key;
        return null;
    }

    /// <summary>The kind of pet of a livery under the server's rules.</summary>
    internal static PetDefinition Definition(string livery, HorseRules rules) => Definition(livery, Mounts.Of(livery).Kinds, rules);

    private static PetDefinition Definition(string livery, Kinds kinds, HorseRules rules) => new()
    {
        Id = DefinitionOf(livery),
        Creature = $"{Mounts.Of(livery).ModId}:{CreatureOf(livery)}",
        AlsoTakes = [.. TakesOver(livery).Select(wild => $"{Mounts.Of(livery).ModId}:{wild}")],
        Name = kinds.Title,
        // The horse grows with its owner: it takes the owner's level each time it comes out.
        Level = new PetLevelPolicy { Mode = PetLevelMode.OwnerAtSummon },
        Movement = new PetMovementPolicy
        {
            FollowDistance = kinds.Follows,
            RunDistance = kinds.Runs,
            CatchUpDistance = CatchUp,
            StuckAfter = TimeSpan.FromSeconds(6),
            // Kiln.Pets starts a new way at its first point, which a running horse has already passed: each one costs it a jerk backwards.
            // It still gets one whenever its owner has moved two metres.
            RepathInterval = TimeSpan.FromSeconds(2),
            GroundSearchMeters = 6,
        },
        Revive = new PetRevivePolicy
        {
            ChannelDuration = TimeSpan.FromSeconds(Math.Clamp(rules.ReviveSeconds, 0.1, 60)),
            RangeMeters = ReviveRange,
            HealthFraction = Math.Clamp(rules.ReviveHealthPercent / 100, 0.01, 1),
            MaxOwnerDisplacement = 1,
        },
        Targets = new PetTargetPolicy { Pvp = PetPvpMode.Off },
        Downed = new PetDownedPolicy { Outcome = PetDownedOutcome.Body },
        // The horse has a panel of its own (src/Kit/HorseHud.cs).
        Hud = new PetHudPolicy { Bar = false },
        Limits = new PetLimits
        {
            // Two: a rested horse comes home as a new record of the same kind, and the old one goes only after the new one is there. The other
            // horses of a stable need none: they stand in our own notes (StableRecord).
            RetainedPerCharacter = 2,
            // This limit counts other mods' pets too. HorseKeeper itself has one horse out for each character.
            LivePerCharacter = 8,
            LivePerWorld = 64,
        },
    };

    /// <summary>A horse that follows and is farther than this from its owner is put beside them by Kiln.Pets.</summary>
    internal const double CatchUp = 50;

    /// <summary>Metres between the owner and a fallen horse while helping it up.</summary>
    internal const double ReviveRange = 4;

    /// <summary>Makes a kind for each look. In <c>OnLoad</c>: naming the creature block here registers its body with Kiln.Pets.</summary>
    internal static void Define(HorseRules rules)
    {
        foreach (var livery in Liveries.All.Where(l => Mounts.Of(l.Key).Pack is null)) Blocks.Define(PetOf(livery.Key), Block(livery.Key, rules));
    }

    /// <summary><see cref="Definition"/> as a block. It names its creatures as they are called in blocks/, not by their ids: that way Kiln defines them
    /// first.</summary>
    internal static PetBlock Block(string livery, HorseRules rules)
    {
        var d = Definition(livery, rules);
        var pack = Mounts.Of(livery).Pack is not null;
        return new PetBlock
        {
            Creature = pack ? d.Creature : CreatureOf(livery),
            AlsoTakes = [.. (pack ? d.AlsoTakes : TakesOver(livery)).Select(wild => (PartRef<CreatureBlock>)wild)],
            Name = d.Name,
            Level = d.Level,
            Movement = d.Movement,
            Targets = d.Targets,
            Downed = d.Downed,
            Limits = d.Limits,
            Hud = d.Hud,
            Revive = new ReviveBlock
            {
                ChannelDuration = d.Revive.ChannelDuration,
                RangeMeters = d.Revive.RangeMeters,
                HealthFraction = d.Revive.HealthFraction,
                MaxOwnerDisplacement = d.Revive.MaxOwnerDisplacement,
            },
        };
    }

    /// <summary>Takes changed rules over. A kind with a horse out keeps the old ones until that horse is home; true when all took them.</summary>
    internal static bool Refresh(HorseRules rules)
    {
        if (!Capabilities.Is(DefinitionsCapability)) return false;
        var all = true;
        foreach (var livery in Liveries.All)
        {
            if (Pets.Definition(DefinitionOf(livery.Key)) is not { } now) return false;
            var next = now with { Revive = Definition(livery.Key, rules).Revive };
            if (!next.Equals(now)) all &= Pets.Define(next).Ok;
        }
        return all;
    }

    // A dependent's blocks exist only after the data pass. Keep pet ids and ownership here
    // so that live changes to revive settings apply to all coats together.
    internal static void PacksReady(HorseRules rules, Logger log)
    {
        foreach (var coat in Mounts.All.Where(m => m.Pack is not null).SelectMany(m => m.Coats))
        {
            if (Pets.Definition(DefinitionOf(coat.Key)) is not null) continue;
            try { Blocks.Define(PetOf(coat.Key), Block(coat.Key, rules)); }
            catch (Exception e) { log.Warn($"Cannot register {coat.Key} from {Mounts.Of(coat.Key).ModId}: {e.Message}"); }
        }
        WildKinds.Define(log, packs: true);
    }

    /// <summary>Hands settings that changed while the server runs to the kinds, as soon as each of them can take them.</summary>
    internal sealed class Watch(HorseRules known, Func<HorseRules> rules, Func<HorseRules, bool> teach)
    {
        private const double LookEvery = 5;
        private (double, double) _known = Key(known);
        private double _since;

        internal void Tick(double seconds)
        {
            _since += seconds;
            if (_since < LookEvery) return;
            _since = 0;
            var now = rules();
            if (Key(now) != _known && teach(now)) _known = Key(now);
        }

        private static (double, double) Key(HorseRules rules) => (rules.ReviveSeconds, rules.ReviveHealthPercent);
    }
}
