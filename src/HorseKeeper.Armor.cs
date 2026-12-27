// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>An armour a player can put on a horse.</summary>
/// <param name="Waits">It is theirs, but their bag has no room for it.</param>
internal readonly record struct ArmorChoice(string Armor, int Count, bool Waits);

/// <summary>
/// The way of an armour between a player's bag and a horse. The bag is in the character's save and the horse is in the world's, and the game
/// writes both at a save of the world: the player's own game keeps the character then. In between either can be lost, so each step is noted
/// before the next one, in the order that a stop anywhere leaves the player one armour too many rather than one too few.
/// </summary>
internal sealed partial class HorseKeeper
{
    /// <summary>Seconds between two looks for armour that has to go into a bag.</summary>
    internal const double HandOverEvery = 5;

    /// <summary>What was put into a bag since this server started, and for whom: the same session of a player still has it, any other one may
    /// have come back with the character of an earlier save.</summary>
    private readonly Dictionary<Guid, EntityRef> _handed = [];
    private double _sinceHandOver;

    /// <summary>The armours a player has for their horses, in the bag and waiting for room there.</summary>
    internal IReadOnlyList<ArmorChoice> ArmorsOf(EntityId player) => Choices(player, HorseArmors.All.Select(a => a.Key));

    /// <summary>The same for the dragon's armour.</summary>
    internal IReadOnlyList<ArmorChoice> DragonArmorsOf(EntityId player) => Choices(player, [DragonArmor.Key]);

    private IReadOnlyList<ArmorChoice> Choices(EntityId player, IEnumerable<string> armors)
    {
        if (!Ready || host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key) return [];
        var waits = host.StableOf(key).Owed?.Where(o => !o.Given).Select(o => o.Armor).ToArray() ?? [];
        var carried = host.Armors.Carried(player) ?? [];
        return [.. armors.SelectMany(a => new[] { new ArmorChoice(a, carried.Count(c => c == a), false), new(a, waits.Count(w => w == a), true) }).Where(c => c.Count > 0)];
    }

    /// <summary>Puts an armour from the player's bag on one of their horses, or takes off what it wears (null). What it wore goes into the bag.</summary>
    internal Task<StableReply> Dress(EntityId player, Guid horse, string? armor) => Ask(player, async (key, who, record) =>
    {
        var stable = host.StableOf(key);
        FinishPayment(stable);
        if (stable.Find(horse) is not { } mine) return StableReply.No("stable/not-here");
        if (Away(mine) is { } away) return away;
        var name = NameOf(mine.Name);
        if (mine.Armor == armor) return StableReply.Done("");
        if (mine.Id == stable.Chosen && Current(key, record) is { } pet)
        {
            if (Ridden(player, pet, record) is { } ridden) return ridden;
            if (pet.Life == PetLife.Downed && pet.Presence == PetPresence.RecoveryAnchor) return StableReply.No("horse/fallen-first", name);
        }
        if (Stays(mine.Armor)) return StableReply.No("armor/stays", name);
        if (armor is null)
        {
            stable.Owe(mine.Armor);
            Wear(mine, null);
        }
        else if (HorseArmors.Find(armor) is not { } wanted || !host.Armors.IsItem(armor)) return StableReply.No("armor/not-carried");
        else if (!HorseArmors.Fits(wanted, mine.Coat)) return StableReply.No("armor/no-fit", name);
        else if (stable.Owed.Find(o => o.Armor == armor && !o.Given) is { } waiting)
        {
            stable.Owed.Remove(waiting);
            stable.Owe(mine.Armor);
            Wear(mine, armor);
        }
        else if (!await PutOn(player, stable, mine.Id, mine.Armor, armor, on => Wear(mine, on))) return StableReply.No("armor/not-carried");
        NoteChange(player);
        var all = await HandOver(player, stable);
        return armor is not null ? StableReply.Done("armor/on", name, new TextKey(HorseArmors.Find(armor)!.NameKey))
            : StableReply.Done(all ? "armor/off" : "armor/off-waits", name);
    }, key => host.StableOf(key).Find(horse)?.Coat);

    /// <summary>The same for a player's tamed dragon: her armour out of their bag onto her, or off her into it (null). What her flight forbids is looked at before (OwnDragons.Dress).</summary>
    internal Task<StableReply> DressDragon(EntityId player, TamedDragon hers, string? armor)
    {
        // Asked twice before the first answer: the line that says a horse is busy would be about the wrong animal.
        if (Ready && host.CharacterOf(player) is { IsNone: false } who && _busy.Contains(who)) return Task.FromResult(StableReply.No(DragonArmor.Busy));
        return Ask(player, async (key, _, _) =>
        {
            var stable = host.StableOf(key);
            FinishPayment(stable);
            if (hers.Armor == armor) return StableReply.Done("");
            var name = hers.Name ?? (object)new TextKey(DragonArmor.HerName);
            if (Stays(hers.Armor)) return StableReply.No("armor/stays", name);
            if (armor is null)
            {
                stable.Owe(hers.Armor);
                hers.Armor = null;
            }
            else if (armor != DragonArmor.Key || !host.Armors.IsItem(armor)) return StableReply.No("armor/not-carried");
            else if (stable.Owed.Find(o => o.Armor == armor && !o.Given) is { } waiting)
            {
                stable.Owed.Remove(waiting);
                stable.Owe(hers.Armor);
                hers.Armor = armor;
            }
            else if (!await PutOn(player, stable, hers.Id, hers.Armor, armor, on => hers.Armor = on)) return StableReply.No("armor/not-carried");
            NoteChange(player);
            var all = await HandOver(player, stable);
            return armor is not null ? StableReply.Done("armor/on", name, new TextKey(DragonArmor.NameKey))
                : StableReply.Done(all ? "armor/off" : "armor/off-waits", name);
        }, _ => Liveries.Default);  // the plain words, whatever their horse is
    }

    /// <summary>An armour that is this player's again because what wore it is theirs no more (a dragon set free): into their bag with the next step, or as soon as there is room.</summary>
    /// <returns>Why not: nobody can take it for them now, it is still on its way between their bag and whoever wears it, or what is owed to them can't be read. Nothing has changed then, and it has to stay
    /// where it is. Null: done.</returns>
    internal StableReply? Returns(EntityId player, string armor)
    {
        if (!Ready || host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key || _busy.Contains(key)) return StableReply.No(DragonArmor.Busy);
        var stable = host.StableOf(key);
        if (stable.IsUnread) return Away(stable.TheChosen);
        stable.Owe(armor);
        // Not here and now: whoever asks still has to note that it is worn no more, and a save before that would have it twice.
        _sinceHandOver = HandOverEvery;
        NoteChange(player);
        return null;
    }

    /// <summary>It is no item here, so no bag can take it.</summary>
    private bool Stays(string? worn) => worn is not null && !host.Armors.IsItem(worn);

    /// <summary>False when the bag didn't have it any more: then nothing has changed.</summary>
    /// <param name="wearer">The horse, or the dragon.</param>
    private async Task<bool> PutOn(EntityId player, StableRecord stable, Guid wearer, string? before, string armor, Action<string?> wear)
    {
        if (host.Armors.Carried(player)?.Contains(armor) != true) return false;
        // It has it on before the bag gives it up, and that is on the disk first: a stop in between doubles it.
        var payment = stable.Paying = new ArmorPayment { Request = Guid.NewGuid(), Horse = wearer, Armor = armor, Before = before };
        wear(armor);
        NoteChange(player);
        _ = await host.Armors.Save();
        if (await host.Armors.Take(player, armor, payment.Request) == false)
        {
            stable.Paying = null;
            wear(payment.Before);
            NoteChange(player);
            return false;
        }
        FinishPayment(stable);
        return true;
    }

    /// <summary>The horse keeps the new armour, and its player gets the old one. Also for a payment that a stop has cut off: whether the bag gave
    /// the armour up can't be told then.</summary>
    private static void FinishPayment(StableRecord stable)
    {
        if (stable.Paying is not { } payment) return;
        stable.Paying = null;
        stable.Owe(payment.Before);
    }

    private void Wear(TamedHorse mine, string? armor)
    {
        (mine.Armor, mine.Look) = (armor, null);
        foreach (var body in _bodies.Values)
        {
            if (body.Id != mine.Id || body.Worn is not { } worn) continue;
            worn.Armor = armor;
            DressAgain(body, mine);
        }
    }

    /// <summary>Puts all armour that is owed to this player into their bag; true when nothing has to wait for room.</summary>
    /// <param name="changed">Something has changed before this. Without that and with a bag that is still full there is nothing to save.</param>
    private async Task<bool> HandOver(EntityId player, StableRecord stable, bool changed = true)
    {
        var room = true;
        foreach (var owed in stable.Owed.Where(o => !o.Given && host.Armors.IsItem(o.Armor)).ToArray())
        {
            owed.Had = host.Armors.Carried(player)?.Count(a => a == owed.Armor) ?? 0;
            if (!(room = await Give(player, owed.Armor))) break;
            owed.Given = changed = true;
            _handed[owed.Id] = host.RefOf(player).Entity;
        }
        if (!changed) return room;
        NoteChange(player);
        _ = Confirm(player, stable);
        return room;
    }

    /// <summary>What can't be given now stays owed.</summary>
    private async Task<bool> Give(EntityId player, string armor)
    {
        try { return await host.Armors.Give(player, armor); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            host.Warn($"A horse's armor didn't get into its player's bag: {e.Message}");
            return false;
        }
    }

    /// <summary>Whatever was done is on the disk soon. What is in a bag there is no longer owed: until then a game that stops could bring the
    /// character back without it.</summary>
    private async Task Confirm(EntityId player, StableRecord stable)
    {
        try
        {
            var given = stable.Owed.Where(o => o.Given).ToArray();
            var saved = await host.Armors.Save();
            foreach (var owed in given)
                if (saved && _handed.TryGetValue(owed.Id, out var session) && IsHere(player, session) && stable.Owed.Remove(owed)) _handed.Remove(owed.Id);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"The world was not saved after a horse's armor changed: {e.Message}"); }
    }

    private bool IsHere(EntityId player, EntityRef session) => !host.CharacterOf(player).IsNone && host.RefOf(player).Entity == session;

    /// <summary>Looks now and then for armour that still has to reach its player: there was no room, or a stop came in between.</summary>
    internal void Tick(double seconds)
    {
        if ((_sinceHandOver += seconds) < HandOverEvery) return;
        _sinceHandOver = 0;
        if (!Ready) return;
        foreach (var player in host.InGame.ToArray())
        {
            if (host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key || _busy.Contains(key)) continue;
            if (host.StableOf(key) is { } stable && (stable.Paying is not null || stable.Owed?.Exists(o => host.Armors.IsItem(o.Armor)) == true))
                _ = Ask(player, (_, _, _) => Arrive(player, stable));
        }
    }

    private async Task<StableReply> Arrive(EntityId player, StableRecord stable)
    {
        // Their bag isn't there yet: an armour that is in it would be given twice.
        if (host.Armors.Carried(player) is not { } carried) return StableReply.Done("");
        var changed = stable.Paying is not null;
        FinishPayment(stable);
        // One that is no item here (a later version's) can't be seen in a bag, so nobody can say whether it is there: that version will.
        foreach (var owed in stable.Owed.Where(o => o.Given && host.Armors.IsItem(o.Armor)).ToArray())
        {
            changed = true;
            if (_handed.TryGetValue(owed.Id, out var session) && IsHere(player, session)) continue;
            // Another start of the game: it is in the bag that came back, or it never got to the disk.
            if (carried.Count(a => a == owed.Armor) > owed.Had) stable.Owed.Remove(owed);
            else owed.Given = false;
        }
        if (stable.Owed.Count > 0) await HandOver(player, stable, changed);
        return StableReply.Done("");
    }
}
