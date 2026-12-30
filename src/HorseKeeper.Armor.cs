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
        var waits = host.StableOf(key).Owed?.Where(o => o is { Given: false, Armor.Length: > 0 }).Select(o => o.Armor).ToArray() ?? [];
        var carried = host.Armors.Carried(host.RefOf(player).Entity) ?? [];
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
        if (mine.Care?.HasRunAway == true) return StableReply.No("care/is-ran-away", name).On(Mounts.Of(mine.Coat));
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
        else if (stable.Owed.Find(o => o is { Given: false } && o.Armor == armor) is { } waiting)
        {
            stable.Owed.Remove(waiting);
            stable.Owe(mine.Armor);
            Wear(mine, armor);
        }
        else
        {
            var look = mine.Look;
            if (await PutOn(key, who, stable, mine.Id, mine.Armor, armor, on => Wear(mine, on), before => Wear(mine, before, mine.Look ?? look)) is { } refused) return refused;
        }
        Places?.SyncMount(key, mine.Id, isDragon: false, mine.Name, mine.Coat, mine.Armor);
        NoteChange(key);
        var all = await HandOver(key, who, stable);
        return armor is not null ? StableReply.Done("armor/on", name, new TextKey(HorseArmors.Find(armor)!.NameKey))
            : StableReply.Done(all ? "armor/off" : "armor/off-waits", name);
    }, key => host.StableOf(key).Find(horse)?.Coat);

    /// <summary>The same for a player's tamed dragon: her armour out of their bag onto her, or off her into it (null). What her flight forbids is looked at before (OwnDragons.Dress).</summary>
    internal Task<StableReply> DressDragon(EntityId player, TamedDragon hers, string? armor)
    {
        // Asked twice before the first answer: the line that says a horse is busy would be about the wrong animal.
        if (Ready && host.CharacterOf(player) is { IsNone: false } owner && _busy.Contains(owner)) return Task.FromResult(StableReply.No(DragonArmor.Busy));
        return Ask(player, async (key, who, _) =>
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
            else if (stable.Owed.Find(o => o is { Given: false } && o.Armor == armor) is { } waiting)
            {
                stable.Owed.Remove(waiting);
                stable.Owe(hers.Armor);
                hers.Armor = armor;
            }
            else if (await PutOn(key, who, stable, hers.Id, hers.Armor, armor, on => hers.Armor = on, before => hers.Armor = before) is { } refused) return refused;
            Places?.SyncMount(key, hers.Id, isDragon: true, hers.Name, hers.Color, hers.Armor);
            NoteChange(key);
            var all = await HandOver(key, who, stable);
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

    /// <summary>Null when the bag paid (or its receipt was lost). Otherwise why not, with nothing changed.</summary>
    /// <param name="wearer">The horse, or the dragon.</param>
    private async Task<StableReply?> PutOn(CharacterKey key, PlayerRef who, StableRecord stable, Guid wearer, string? before, string armor, Action<string?> wear, Action<string?> revert)
    {
        if (!IsHere(key, who.Entity)) return StableReply.No("horse/not-ready");
        if (host.Armors.Carried(who.Entity)?.Contains(armor) != true) return StableReply.No("armor/not-carried");
        // It has it on before the bag gives it up, and that is on the disk first: a stop in between doubles it.
        var busy = _busy;
        var payment = stable.Paying = new ArmorPayment { Request = Guid.NewGuid(), Horse = wearer, Armor = armor, Before = before };
        wear(armor);
        NoteChange(key);
        bool saved;
        try { saved = await host.Armors.Save(); }
        catch (Exception)
        {
            RollBack();
            throw;
        }
        if (!saved)
        {
            RollBack();
            return StableReply.No("horse/try-again");
        }
        if (busy != _busy || !IsHere(key, who.Entity))
        {
            RollBack();
            return StableReply.No("horse/not-ready");
        }
        if (await host.Armors.Take(who.Entity, armor, payment.Request) == false)
        {
            RollBack();
            return StableReply.No(busy == _busy && IsHere(key, who.Entity) ? "armor/not-carried" : "horse/not-ready");
        }
        FinishPayment(stable);
        return null;

        void RollBack()
        {
            stable.Paying = null;
            revert(payment.Before);
            if (busy == _busy) NoteChange(key);
        }
    }

    /// <summary>The horse keeps the new armour, and its player gets the old one. Also for a payment that a stop has cut off: whether the bag gave
    /// the armour up can't be told then.</summary>
    private static void FinishPayment(StableRecord stable)
    {
        if (stable.Paying is not { } payment) return;
        stable.Paying = null;
        stable.Owe(payment.Before);
    }

    private void Wear(TamedHorse mine, string? armor, string? look = null)
    {
        (mine.Armor, mine.Look) = (armor, look);
        foreach (var body in _bodies.Values)
        {
            if (body.Id != mine.Id || body.Worn is not { } worn) continue;
            worn.Armor = armor;
            DressAgain(body, mine);
        }
    }

    /// <summary>Puts all armour that is owed to this player into their bag; true when nothing has to wait for room.</summary>
    /// <param name="changed">Something has changed before this. Without that and with a bag that is still full there is nothing to save.</param>
    private async Task<bool> HandOver(CharacterKey key, PlayerRef who, StableRecord stable, bool changed = true)
    {
        var busy = _busy;
        var room = true;
        foreach (var owed in stable.Owed.Where(o => o is { Given: false, Armor.Length: > 0 } && host.Armors.IsItem(o.Armor)).ToArray())
        {
            if (busy != _busy || !IsHere(key, who.Entity) || host.Armors.Carried(who.Entity) is not { } carried)
            {
                room = false;
                break;
            }
            owed.Had = carried.Count(a => a == owed.Armor);
            if (!(room = await Give(who.Entity, owed.Armor))) break;
            owed.Given = changed = true;
            if (busy == _busy) _handed[owed.Id] = who.Entity;
        }
        if (!changed || busy != _busy) return room;
        NoteChange(key);
        _ = Confirm(key, stable);
        return room;
    }

    /// <summary>What can't be given now stays owed.</summary>
    private async Task<bool> Give(EntityRef player, string armor)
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
    private async Task Confirm(CharacterKey key, StableRecord stable)
    {
        try
        {
            var busy = _busy;
            var given = stable.Owed.Where(o => o is { Given: true }).ToArray();
            var saved = await host.Armors.Save();
            if (busy != _busy) return;
            foreach (var owed in given)
                if (saved && _handed.TryGetValue(owed.Id, out var session) && IsHere(key, session) && stable.Owed.Remove(owed)) _handed.Remove(owed.Id);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"The world was not saved after a horse's armor changed: {e.Message}"); }
    }

    private bool IsHere(CharacterKey key, EntityRef session) =>
        !key.IsNone && !session.IsNone && host.CharacterOf(session.Id) == key && host.RefOf(session.Id).Entity == session;

    /// <summary>Looks now and then for armour that still has to reach its player: there was no room, or a stop came in between.</summary>
    internal void Tick(double seconds)
    {
        if ((_sinceHandOver += seconds) < HandOverEvery) return;
        _sinceHandOver = 0;
        if (!Ready) return;
        foreach (var player in host.InGame.ToArray())
        {
            if (host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key || _busy.Contains(key)) continue;
            if (host.StableOf(key) is { } stable && (stable.Paying is not null || stable.Owed?.Exists(o => o is { Armor.Length: > 0 } && host.Armors.IsItem(o.Armor)) == true))
                _ = Ask(player, (owner, who, _) => Arrive(owner, who, stable));
        }
    }

    private async Task<StableReply> Arrive(CharacterKey key, PlayerRef who, StableRecord stable)
    {
        // Their bag isn't there yet: an armour that is in it would be given twice.
        if (!IsHere(key, who.Entity) || host.Armors.Carried(who.Entity) is not { } carried) return StableReply.Done("");
        var changed = stable.Paying is not null;
        FinishPayment(stable);
        // One that is no item here (a later version's) can't be seen in a bag, so nobody can say whether it is there: that version will.
        foreach (var owed in stable.Owed.Where(o => o is { Given: true, Armor.Length: > 0 } && host.Armors.IsItem(o.Armor)).ToArray())
        {
            changed = true;
            if (_handed.TryGetValue(owed.Id, out var session) && IsHere(key, session)) continue;
            // Another start of the game: it is in the bag that came back, or it never got to the disk.
            _handed.Remove(owed.Id);
            if (carried.Count(a => a == owed.Armor) > owed.Had) stable.Owed.Remove(owed);
            else owed.Given = false;
        }
        if (stable.Owed.Count > 0) await HandOver(key, who, stable, changed);
        return StableReply.Done("");
    }
}
