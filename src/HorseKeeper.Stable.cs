// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The stable: which horses a character has, whose turn it is, and how one comes and goes for good.</summary>
internal sealed partial class HorseKeeper
{
    /// <summary>Its owner set a horse free: it stood there, or there stands its owner when it was at home. It is nobody's by now.</summary>
    internal event Action<TamedHorse, WorldPosition, double?>? SetFree;

    /// <summary>Whether a horse of this coat goes on as a wild one where it is set free. Where it doesn't, it leaves as one that is sent home.</summary>
    internal Func<string, WorldPosition, bool> LivesInTheWild { get; set; } = static (_, _) => false;
    /// <summary>The next body of these comes, or goes, without anybody seeing it (<see cref="HorseMoment.OnTheSpot"/>).</summary>
    private readonly HashSet<PetId> _onTheSpot = [];

    /// <summary>The note of the horse whose turn it is, and the stable in agreement with it. Nothing here reads either without this.</summary>
    private HorseRecord RecordOf(CharacterKey character)
    {
        var record = host.RecordOf(character);
        var stable = host.StableOf(character);
        stable.Agree(record, host.UtcNow);
        if (_lookedAt.Add(character)) SayWhoIsAway(character, stable);
        return record;
    }

    /// <summary>Whose stable was looked at in this world for animals nobody here knows.</summary>
    private readonly HashSet<CharacterKey> _lookedAt = [];

    private void SayWhoIsAway(CharacterKey owner, StableRecord stable)
    {
        foreach (var horse in stable.Horses)
            if (horse is { IsUnread: true, Saved: not null })
                host.Warn($"{horse.Name ?? "An animal"} in the stable of {owner} can't be read. The save keeps it as it is, and nothing is written over it: {horse.Fault}");
            else if (horse is { IsAway: true, IsUnread: false })
                host.Warn($"{horse.Name ?? "An animal"} of {owner} (kind {horse.Animal ?? "not said"}, coat {horse.Coat}) isn't known here: a later version of the mod has it, or mounts/{horse.Animal ?? horse.Coat}.json is missing or has a fault. It stays in the save as it is and is back as soon as the mod knows it.");
    }

    /// <summary>What its owner reads of an animal that this version doesn't know, or that can't be read; null for any other.</summary>
    private static StableReply? Away(TamedHorse? horse) => horse switch
    {
        { Coat: Unread.One } => StableReply.No("stable/unread"),
        { Coat: Unread.All } => StableReply.No("stable/unread-all"),
        { IsAway: true } => StableReply.No("stable/away", NameOf(horse.Name)),
        _ => null,
    };

    private bool HasHorse(CharacterKey key) => host.StableOf(key).Horses.Count > 0 || PetDesk.HorsesOf(key).Count > 0;

    /// <summary>Whether a player has a horse, at home or out. Null while it can't be told: their character isn't known yet.</summary>
    internal bool? HasHorse(EntityId player)
    {
        if (!Ready || host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key) return null;
        _ = RecordOf(key);
        return HasHorse(key);
    }

    /// <summary>What helps when a herd has run from a player. Said once, and never to somebody who has tamed a horse.</summary>
    internal StableReply HintAboutHerds(EntityId player)
    {
        if (!Ready || host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key) return StableReply.Done("");
        var stable = host.StableOf(key);
        if (stable.KnowsHerds) return StableReply.Done("");
        stable.KnowsHerds = true;
        return StableReply.Done("wild/too-quick");
    }

    /// <summary>Where horses come from here.</summary>
    private StableReply NoHorse => StableReply.No(!host.Rules.HorsesMustBeTamed ? "horse/none" : host.Rules.WildHerds > 0 ? "horse/in-the-wild" : "horse/none-here");

    /// <summary>Why there is no horse to ask for something: there is none, or Kiln keeps no record of it just now.</summary>
    private StableReply Missing(CharacterKey key) => Away(host.StableOf(key).TheChosen) ?? (HasHorse(key) ? StableReply.No("horse/try-again") : NoHorse);

    private StableReply? Full(StableRecord stable, string line, int? places = null) =>
        // Nothing may come into one that is only a stand-in.
        stable.IsUnread ? Away(stable.TheChosen) : stable.Horses.Count < (places ?? Math.Max(1, host.Rules.HorsesPerPlayer)) ? null : StableReply.No(line, stable.Horses.Count).On(NotAHorseIn(stable));

    /// <summary>Who else than a horse stands in this stable, or null: a line that counts them all then can't call them horses.</summary>
    private static Mount? NotAHorseIn(StableRecord stable)
    {
        foreach (var one in stable.Horses)
            if (Mounts.Of(one.Coat) is { Words.AsTheHorse: false } other) return other;
        return null;
    }

    /// <summary>It fell, its owner took another horse, and it has a new record with Kiln since: healthy there, but it still rests.</summary>
    private static bool RestsInItsStall(PetSnapshot pet, HorseRecord record) => pet.Life == PetLife.Ready && pet.Body.IsNone && record.FellAt is not null;

    private StableReply? StillRests(DateTime? fellAt, object name) =>
        RestsFor(fellAt) is { TotalSeconds: > 0 } rest ? StableReply.No("horse/rests", name, (int)Math.Ceiling(rest.TotalMinutes)) : null;

    // ------------------------------------------------------------------------------------------------ what a player asks

    /// <summary>All horses of a player, in the order they came.</summary>
    internal IReadOnlyList<HorseState> HorsesOf(EntityId player)
    {
        if (!Ready) return [];
        var key = host.CharacterOf(player);
        if (key.IsNone || key.IsAccountOnly) return [];
        _ = RecordOf(key);
        var stable = host.StableOf(key);
        // Whichever of them is out now is one of those that can't be read.
        if (stable is { IsUnread: true, TheChosen: { } all }) return [InItsStall(all) with { Chosen = true }];
        return [.. stable.Horses.Select(h => h.Id == stable.Chosen ? StateOf(player) : InItsStall(h))];
    }

    private HorseState InItsStall(TamedHorse horse)
    {
        var rests = horse.FellAt is not null;
        var (most, coat) = (horse.HealthMax ?? 0, horse.ShownCoat);
        return new HorseState
        {
            Id = horse.Id,
            Gifts = horse.ShownGifts,
            Armor = horse.Armor,
            ArmorStays = Stays(horse.Armor),
            Where = rests ? HorseWhereabouts.Downed : HorseWhereabouts.Home,
            Name = horse.Name,
            Livery = coat,
            Health = InItsMeasure(rests ? 0 : most * Healed(horse.Share ?? 1, horse.HomeSince), horse.Gifts, coat),
            HealthMax = InItsMeasure(most, horse.Gifts, coat),
            RestsFor = RestsFor(horse.FellAt),
        };
    }

    /// <summary>Kiln.Pets has the same maximum for every horse, and hits on a sturdy one are made smaller (<see cref="HorseGuard"/>). To its
    /// owner that is a horse with more health.</summary>
    private static int InItsMeasure(double health, HorseGifts gifts, string coat) => (int)Math.Round(health * HorseNumbers.Of(gifts, Mounts.Of(coat)).Health);

    /// <summary>This horse comes, and from now on it is the chosen one. The one that was out goes home first.</summary>
    internal Task<StableReply> Call(EntityId player, Guid horse) => IsChosen(player, horse) ? Call(player) : Ask(player, async (key, who, record) =>
    {
        var stable = host.StableOf(key);
        if (stable.Find(horse) is not { } next) return StableReply.No("stable/not-here");
        if (Away(next) is { } away) return away;
        if (CallReadyIn(key) is { TotalSeconds: > 0 } wait) return StableReply.No("horse/call-wait", (int)Math.Ceiling(wait.TotalSeconds));
        // All that can be said no to comes before the other horse goes.
        if (StillRests(next.FellAt, NameOf(next.Name)) is { } rests) return rests;
        if (!host.RoomFor(player, next.Coat) || !host.OnTheirFeet(player)) return StableReply.No("horse/no-room");
        var old = await Repair(key, who, record);
        if (old is not null && (Ridden(player, old, record) ?? await PutInItsStall(who, record, old)) is { } refused) return refused;
        _called[key] = host.UtcNow;
        stable.Choose(next, record);
        NoteChange(player);
        HorseEvents.RaiseCalled(new(EntityId.None, player, EntityId.None), log);
        if (await Settle(key, who, record) is not { } pet) return Missing(key);
        return RestsInItsStall(pet, record) ? await CallFallen(player, who, record, pet) : await Summon(who, record, null);
    }, key => host.StableOf(key).Find(horse)?.Coat);

    private bool IsChosen(EntityId player, Guid horse)
    {
        if (!Ready || host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key) return false;
        _ = RecordOf(key);
        return host.StableOf(key).TheChosen?.Id == horse;
    }

    /// <summary>
    /// Another horse's turn: this one goes home, and its record with Kiln goes too. What it was is in our own notes before that, so that a stop
    /// at any point costs neither the horse nor its wounds. Null when done.
    /// </summary>
    private async Task<StableReply?> PutInItsStall(PlayerRef who, HorseRecord record, PetSnapshot pet)
    {
        if (!pet.Body.IsNone || pet.Presence == PetPresence.RecoveryAnchor || pet.WantsSummoned)
        {
            if (!pet.Body.IsNone) Wanted?.Invoke(pet.Body.Id);
            var home = await PetDesk.Dismiss(who, pet.Id);
            // It is just falling. A moment later it lies there, and can be sent home from there.
            if (!home.Ok) return home.Refusal == PetRefusal.BodyDowned ? StableReply.No("horse/busy").On(Mounts.Of(record.Livery)) : Refused(home, record);
            pet = PetDesk.Get(pet.Id) ?? pet;
        }
        var before = (record.Share, record.HomeSince, record.FellAt, record.Comes);
        var fell = pet.Life == PetLife.Downed && !record.Comes || record.FellAt is not null;
        var share = Math.Clamp(ShareOf(pet, record), 0.01, 1);
        (record.Share, record.HomeSince, record.FellAt, record.Comes) =
            (fell ? null : share, fell ? null : host.UtcNow, fell ? record.FellAt ?? host.UtcNow : null, false);
        var gone = await PetDesk.Release(who, pet.Id);
        if (!gone.Ok && gone.Refusal is not (PetRefusal.AlreadyReleased or PetRefusal.NotFound))
        {
            (record.Share, record.HomeSince, record.FellAt, record.Comes) = before;
            return Refused(gone, record);
        }
        record.Pet = Guid.Empty;
        host.StableOf(pet.Owner).TheChosen?.Read(record);
        return null;
    }

    /// <summary>Names a horse; without <paramref name="horse"/> the one whose turn it is.</summary>
    internal StableReply Rename(EntityId player, string? name, Guid? horse)
    {
        if (!Ready) return StableReply.No("horse/not-ready");
        var key = host.CharacterOf(player);
        if (key.IsNone || key.IsAccountOnly) return StableReply.No("horse/not-ready");
        var record = RecordOf(key);
        var stable = host.StableOf(key);
        if (stable.Horses.Count == 0) return NoHorse;
        if (stable.Find(horse ?? stable.Chosen) is not { } mine) return StableReply.No("stable/not-here").On(Mounts.Of(record.Livery));
        if (mine.IsUnread) return Away(mine)!.Value;
        mine.Name = CleanName(name);
        if (mine.Id == stable.Chosen) record.Name = mine.Name;
        NoteChange(player);
        return (mine.Name is { } given ? StableReply.Done("horse/named", given) : StableReply.Done("horse/unnamed")).On(Mounts.Of(mine.Coat));
    }

    /// <summary>The horse leaves for good, on its own legs.</summary>
    internal Task<StableReply> Free(EntityId player, Guid horse) => Ask(player, async (key, who, record) =>
    {
        var stable = host.StableOf(key);
        if (stable.Find(horse) is not { } mine) return StableReply.No("stable/not-here");
        if (Away(mine) is { } away) return away;
        var at = host.PositionOf(player);
        double? yaw = null;
        if (mine.Id == stable.Chosen && await Repair(key, who, record) is { } pet)
        {
            if (pet.Life == PetLife.Downed) return StableReply.No("horse/fallen-first", NameOf(record));
            if (Ridden(player, pet, record) is { } ridden) return ridden;
            if (StillRests(record.FellAt, NameOf(record)) is { } rests) return rests;
            if (!pet.Body.IsNone)
            {
                if (host.TransformOf(pet.Body.Id) is { } stood) (at, yaw) = (stood.Position, stood.YawDegrees);
                Wanted?.Invoke(pet.Body.Id);
                if (at is { } spot && LivesInTheWild(mine.Coat, spot)) _onTheSpot.Add(pet.Id);
            }
            if (await PutInItsStall(who, record, pet) is { } refused)
            {
                _onTheSpot.Remove(pet.Id);
                return refused;
            }
        }
        else if (StillRests(mine.FellAt, NameOf(mine.Name)) is { } rests) return rests;
        stable.Remove(mine, record);
        // Before anything that could fail: it is nobody's now, and has to be somewhere.
        if (at is { } place) Guard(() => SetFree?.Invoke(mine, place, yaw));
        NoteChange(player);
        await HandOver(player, stable);
        return StableReply.Done("stable/set-free", NameOf(mine.Name));
    }, key => host.StableOf(key).Find(horse)?.Coat);

    // ----------------------------------------------------------------------------------------------------------- taming

    /// <summary>There is a stall for one more. To be asked before a taming begins.</summary>
    internal StableReply MayTame(EntityId player)
    {
        if (!Ready || host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key) return StableReply.No("horse/not-ready");
        _ = RecordOf(key);
        return Full(host.StableOf(key), "stable/full") ?? StableReply.Done("");
    }

    /// <summary>Steps: some five seconds.</summary>
    internal const int WaitsForItsTurn = 300;

    private TamedHorse Tamed(WildHorse wild) => new()
    {
        Coat = Liveries.Known(wild.Coat), Gifts = wild.Gifts.For(wild.Coat), TamedAt = host.UtcNow, Share = Math.Clamp(wild.Share, 0.01, 1), HomeSince = host.UtcNow,
    };

    /// <summary>
    /// It is won while it carries this player through the air: it is in their stable from this step on, as one that is at home. Whatever comes before they are down with it, they can call it.
    /// Its body stays with them until <see cref="Take"/>. Null: there is no stall for it, or nobody can say now whose it is; that can be asked again.
    /// </summary>
    internal Guid? Wins(EntityId player, WildHorse wild)
    {
        if (!Ready || host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key) return null;
        var record = RecordOf(key);
        var stable = host.StableOf(key);
        if (Full(stable, "stable/full") is not null) return null;
        var mine = stable.Add(Tamed(wild));
        stable.Agree(record, host.UtcNow);
        stable.KnowsHerds = true;
        NoteChange(player);
        // They may fly on for an hour.
        _ = Saves();
        return mine.Id;

        async Task Saves()
        {
            try { _ = await host.Armors.Save(); }
            catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"The world was not saved after a horse was won: {e.Message}"); }
        }
    }

    /// <summary>This player still flies one of theirs that was wild a moment ago (<see cref="Wins"/>): until they are down with it nobody else can have anything to do with it.</summary>
    internal Func<EntityId, bool> IsUpWithOne { get; set; } = static _ => false;

    /// <summary>
    /// A wild horse is this player's now, and it is the chosen one. It keeps the body it has (<see cref="InItsOwnBody"/>). Where that can't
    /// be, a new one stands where the wild one stood, which leaves then; and when that can't stand there (Kiln makes a pet's body beside its owner
    /// first), it comes by itself as soon as it can. Refused, nothing has changed, and it can be asked again a moment later.
    /// </summary>
    internal async Task<TameResult> Take(PlayerRef owner, WildHorse wild)
    {
        var tamed = new TameResult();
        // It is won, and that waits for what this player has asked for before, or what a horse of theirs does without being asked (HorseFetch).
        var asks = host.CharacterOf(owner.Entity.Id);
        for (var steps = 0; steps < WaitsForItsTurn && _busy.Contains(asks); steps++) await host.NextStep();
        var reply = await Ask(owner.Entity.Id, async (key, who, record) =>
        {
            var stable = host.StableOf(key);
            var kept = stable.Find(wild.Kept);
            // It has been theirs since it was won up there, and they have parted with it since: it doesn't get into the stable a second time.
            if (kept is null && wild.Kept != Guid.Empty) return StableReply.No("stable/not-here");
            if (kept is null && Full(stable, "stable/full") is { } full) return full;
            if (await Repair(key, who, record) is { } old)
            {
                // Out of a friend's hands too, as when it is sent home.
                if (RiderOf(old) is { IsNone: false } rider)
                {
                    if (rider == who.Entity.Id) return StableReply.No("horse/get-down-first").On(Mounts.Of(record.Livery));
                    host.EndRide(old.Body.Id, StableReply.No("ride/sent-home").On(Mounts.Of(record.Livery)));
                }
                if (await PutInItsStall(who, record, old) is { } refused) return refused;
            }
            // From here on it is the player's. It "comes" until it stands there.
            var mine = kept ?? stable.Add(Tamed(wild));
            (mine.Share, mine.HomeSince, mine.Comes) = (Math.Clamp(wild.Share, 0.01, 1), host.UtcNow, true);
            tamed = new TameResult { Horse = mine, First = stable.Horses.Count == 1 };
            stable.Choose(mine, record);
            stable.KnowsHerds = true;
            PetId body = default;
            // The wild one leaves now, whatever happens: it could be won a second time.
            try
            {
                NoteChange(who.Entity.Id);
                if (!wild.IsAloft && await Settle(key, who, record) is { } pet)
                {
                    _onTheSpot.Add(body = pet.Id);
                    if (await InItsOwnBody(who, body, wild) || await StandsThere()) tamed = tamed with { Body = PetDesk.Get(new PetId(record.Pet))?.Body.Id ?? EntityId.None };
                }
            }
            catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"A tamed horse doesn't stand there yet: {e}"); }
            finally
            {
                // When it comes later, it comes as any other does.
                if (tamed.Body.IsNone) _onTheSpot.Remove(body);
                wild.Leave();
            }
            // Of one that was won in the air they know already that it is theirs.
            return StableReply.Done(tamed.First && host.Rules.HorsesMustBeTamed ? "stable/tamed-first" : kept is null ? "stable/tamed" : "");

            async Task<bool> StandsThere()
            {
                await host.ExpectBody(who.Entity.Id, record.Livery, wild.At, wild.YawDegrees);
                return (await ComeOut(who, record)).Ok;
            }
        }, _ => wild.Coat, takes: true);
        return tamed with { Reply = reply };
    }

    // ----------------------------------------------------------------------------------------------- what an admin asks

    internal Task<StableReply> Give(EntityId player) => Give(player, null, null);

    /// <summary>One more horse, at home, also where the setting HorsesPerPlayer has no place left: that one is about what players do. Without a coat and gifts it is the horse that everybody got before horses had to be tamed.</summary>
    internal Task<StableReply> Give(EntityId player, string? coat, HorseGifts? gifts) => Ask(player, async (key, who, record) =>
    {
        if (Liveries.Find(coat ?? Liveries.Default) is not { } look) return StableReply.No("livery/unknown");
        _ = await Repair(key, who, record);
        var stable = host.StableOf(key);
        if (Full(stable, "admin/stable-full", HorseView.MostHorses) is { } full) return full;
        var horse = stable.Add(new TamedHorse { Coat = look.Key, Gifts = (gifts ?? HorseGifts.Average).For(look.Key), Armor = look.Armor, TamedAt = host.UtcNow });
        stable.Agree(record, host.UtcNow);
        NoteChange(player);
        return StableReply.Done("admin/given", new TextKey(look.CoatKey), new TextKey("rarity/" + horse.Gifts.Rarity.ToString().ToLowerInvariant()));
    }, _ => coat ?? Liveries.Default);

    /// <summary>Theirs of this coat comes to them; without one they get one first.</summary>
    internal async Task<StableReply> ToTry(EntityId player, string coat)
    {
        if (OfCoat() is null && await Give(player, coat, null) is { Ok: false } refused) return refused;
        return OfCoat() is { } horse ? await Call(player, horse.Id) : StableReply.No("horse/not-ready");
        HorseState? OfCoat() => HorsesOf(player).FirstOrDefault(horse => horse.Livery == coat);
    }

    internal Task<StableReply> Remove(EntityId player) => Remove(player, null);

    /// <summary>Takes a horse away for good; without <paramref name="horse"/> the one whose turn it is.</summary>
    internal Task<StableReply> Remove(EntityId player, Guid? horse) => Ask(player, async (key, who, record) =>
    {
        var stable = host.StableOf(key);
        var pet = horse is null || horse == stable.Chosen ? await Repair(key, who, record) : null;
        if (stable.Find(horse ?? stable.Chosen) is not { } mine) return StableReply.No("admin/no-horse");
        if (pet is not null)
        {
            if (!RiderOf(pet).IsNone) host.EndRide(pet.Body.Id, StableReply.No("ride/ended-for-you").On(Mounts.Of(record.Livery)));
            var gone = await PetDesk.Release(who, pet.Id);
            if (!gone.Ok) return Refused(gone, record);
        }
        stable.Remove(mine, record);
        if (mine.Saved is { } saved) host.Warn($"An admin took an animal that can't be read out of the stable of {key}. The save had this of it: {saved.GetRawText()}");
        NoteChange(player);
        await HandOver(player, stable);
        return StableReply.Done("admin/removed", mine.Name is { Length: > 0 } name ? name : new TextKey(Liveries.CoatKeyOf(mine.Coat)));
    }, key => host.StableOf(key).Find(horse ?? host.StableOf(key).Chosen)?.Coat);
}
