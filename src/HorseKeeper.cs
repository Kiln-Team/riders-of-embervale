// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The horses of each character: what a player's request does to them. One of them can be out, and that one is a pet of Kiln.Pets, which makes
/// and removes the body, saves the health, walks it after its owner and lets nobody but its owner order it. This class adds what a horse is
/// beyond a pet: its name, its coat, a call that does the sensible thing in every state, rest, and the others in their stalls
/// (HorseKeeper.Stable.cs).
/// </summary>
internal sealed partial class HorseKeeper(IStableHost host, Logger log)
{
    /// <summary>From here on a call mounts instead of calling: the reach of the saddle.</summary>
    internal const double MountRange = SaddlePolicy.BoardingRangeMetres;
    /// <summary>A horse that is out farther than this gallops up from near its owner: nobody waits for a horse on the other side of a valley.</summary>
    internal const double FarAway = 35;
    /// <summary>A body farther than this from its owner is given no order (<see cref="IsOutOfReach"/>).</summary>
    internal const double OutOfReach = 100;
    internal const int LongestName = 24;

    private HashSet<CharacterKey> _busy = [];
    private readonly Dictionary<CharacterKey, DateTime> _called = [];
    /// <summary>Whose horse is just being brought without having been asked for.</summary>
    private HashSet<CharacterKey> _fetched = [];
    /// <summary>One that couldn't be brought is let alone for a while: each try is announced with embers.</summary>
    private readonly Dictionary<CharacterKey, DateTime> _notBefore = [];
    private static readonly TimeSpan LetAlone = TimeSpan.FromSeconds(5);

    internal bool Ready => host.Ready && Capabilities.Is(Pets.RecordsCapability) && Capabilities.Is(Pets.SummonCapability);

    // ------------------------------------------------------------------------------------------------ what a player asks

    internal Task<StableReply> Call(EntityId player) =>
        // Just landed they call it, and it is on its way already.
        host.CharacterOf(player) is var caller && _fetched.Contains(caller)
            ? Task.FromResult(StableReply.Done("horse/coming", NameOf(RecordOf(caller))).On(AnimalOf(caller))) : CallNow(player);

    private Task<StableReply> CallNow(EntityId player) => Ask(player, async (key, who, record) =>
    {
        // Without a horse there is nothing that has to rest between two calls either.
        if (host.Rules.HorsesMustBeTamed && !HasHorse(key)) return Missing(key);
        if (CallReadyIn(key) is { TotalSeconds: > 0 } wait)
            return StableReply.No("horse/call-wait", (int)Math.Ceiling(wait.TotalSeconds));
        _called[key] = host.UtcNow;
        var pet = await Settle(key, who, record);
        if (pet is null && HasHorse(key)) return Missing(key);
        var body = pet is null ? EntityId.None : pet.Body.Id;
        HorseEvents.RaiseCalled(new(body, player, body.IsNone ? EntityId.None : host.RiderOf(body)), log);

        var near = !body.IsNone && Distance(player, body) <= MountRange;
        // Fallen, it is not coming anyway: that answer is of more use than the one about the roof.
        if (pet is not null && (pet.Life == PetLife.Downed || RestsInItsStall(pet, record))) return await CallFallen(player, who, record, pet);
        if (!near && !host.RoomFor(player, record.Livery)) return StableReply.No("horse/no-room");
        // Kiln.Pets would put it on the bottom of the lake.
        if (body.IsNone && !host.OnTheirFeet(player)) return StableReply.No("horse/no-room");
        if (pet is null)
        {
            (record.Share, record.HomeSince, record.FellAt, record.Comes) = (null, null, null, false);
            if (await Grant(who, record) is { } refused) return refused;
            var first = await Summon(who, record, null);
            return first.Ok ? StableReply.Done("horse/first") : first;
        }
        if (body.IsNone) return await Summon(who, record, null);

        var rider = host.RiderOf(body);
        if (rider == player) return StableReply.No("horse/riding");
        if (!rider.IsNone) return StableReply.No("horse/friend-rides", NameOf(record));
        if (near) return host.Mount(player, body);
        if (Distance(player, body) is not { } far || far > FarAway) return await Fetch(who, record, pet, called: true);
        return await Come(who, record, pet);
    });

    internal Task<StableReply> SendHome(EntityId player) => Ask(player, async (key, who, record) =>
    {
        if (await Settle(key, who, record) is not { } pet) return Missing(key);
        if (pet.Body.IsNone && !pet.WantsSummoned)
        {
            if (!record.Comes) return StableReply.No("horse/at-home", NameOf(record));
            record.Comes = false;
            NoteChange(player);
            return StableReply.Done("horse/goes-home", NameOf(record));
        }
        // Out of anybody else's hands its owner gets it back at any time.
        if (RiderOf(pet) is { IsNone: false } rider)
        {
            if (rider == player) return StableReply.No("horse/get-down-first");
            host.EndRide(pet.Body.Id, StableReply.No("ride/sent-home").On(Mounts.Of(record.Livery)));
        }
        Wanted?.Invoke(pet.Body.Id);
        var home = await PetDesk.Dismiss(who, pet.Id);
        return home.Ok ? StableReply.Done("horse/goes-home", NameOf(record)) : Refused(home, record);
    });

    internal Task<StableReply> Follow(EntityId player) => Order(player, PetOrder.Follow, "horse/follows");
    internal Task<StableReply> Stay(EntityId player) => Order(player, PetOrder.Stay, "horse/stays");

    internal Task<StableReply> Revive(EntityId player) => Ask(player, async (key, who, record) =>
    {
        if (await Settle(key, who, record) is not { } pet) return Missing(key);
        if (RestsInItsStall(pet, record)) return await CallFallen(player, who, record, pet);
        if (pet.Life != PetLife.Downed) return StableReply.No("horse/on-its-feet", NameOf(record));
        if (pet.Presence != PetPresence.RecoveryAnchor)
        {
            // It rests at home: bring it to where its owner stands, still down, so that it can be helped up there.
            var laid = await PetDesk.Summon(who, pet.Id);
            if (!laid.Ok) return Refused(laid, record);
        }
        var up = await PetDesk.Revive(who, pet.Id);
        return up.Ok ? StableReply.Done("horse/helped-up", NameOf(record)) : Refused(up, record, lies: true);
    });

    internal StableReply Rename(EntityId player, string? name) => Rename(player, name, null);

    internal Task<StableReply> SetLivery(EntityId player, string livery) => Ask(player, async (key, who, record) =>
    {
        if (host.Rules.HorsesMustBeTamed) return StableReply.No("livery/its-own");
        if (Liveries.Find(livery) is not { } look) return StableReply.No("livery/unknown");
        if (await Settle(key, who, record) is not { } pet) return Missing(key);
        if (!Liveries.Changes(Mounts.Of(record.Livery), Mounts.Of(look.Key))) return StableReply.No("livery/unknown");
        if (record.Livery == look.Key) return StableReply.No("livery/worn", NameOf(record), new TextKey(look.NameKey));
        if (pet.Life == PetLife.Downed) return StableReply.No("horse/fallen-first", NameOf(record));
        if (Ridden(player, pet, record) is { } ridden) return ridden;

        // The new body is made here and put where the old one stood: too far off it would be lost there.
        if (!pet.Body.IsNone && IsOutOfReach(player, pet.Body.Id)) return StableReply.No("horse/too-far", NameOf(record));

        var stays = pet.RequestedOrder == PetOrder.Stay && !host.WaitsOutside(pet.Id);
        var at = pet.Body.IsNone ? null : host.PositionOf(pet.Body.Id);
        if (await Replace(who, record, pet, look.Key, ShareOf(pet, record)) is { } refused) return refused;
        if (at is null) return Dressed(StableReply.Done("horse/at-home"), record, look);
        var back = await Summon(who, record, at);
        if (back.Ok && stays) _ = await PetDesk.Order(who, new PetId(record.Pet), PetOrder.Stay);
        return Dressed(back, record, look);
    });

    /// <summary>The coat is changed. <paramref name="back"/>: whether the horse could come back to where it stood.</summary>
    internal static StableReply Dressed(StableReply back, HorseRecord record, Livery look) =>
        back.Ok ? StableReply.Done("livery/changed", NameOf(record), new TextKey(look.NameKey))
        : back.Key == "horse/no-room" ? StableReply.Done("livery/changed-at-home", NameOf(record), new TextKey(look.NameKey))
        : back;

    // ------------------------------------------------------------------------------------------------------- the pieces

    private Task<StableReply> Order(EntityId player, PetOrder order, string done) => Ask(player, async (key, who, record) =>
    {
        if (await Settle(key, who, record) is not { } pet) return Missing(key);
        if (pet.Life == PetLife.Downed) return StableReply.No("horse/fallen-first", NameOf(record));
        if (pet.Body.IsNone && !(record.Comes && order == PetOrder.Follow))
        {
            // It was on its way, and its owner doesn't want it to come.
            record.Comes = false;
            return StableReply.No("horse/at-home", NameOf(record));
        }
        if (Ridden(player, pet, record) is { } ridden) return ridden;
        // What it does already nobody has to tell it, wherever it is.
        var told = pet.RequestedOrder == order;
        if (order == PetOrder.Follow && (pet.Body.IsNone || !told && HasToBeFetched(player, pet.Body.Id)))
        {
            var came = await Fetch(who, record, pet, called: true);
            if (!came.Ok) return came;
        }
        else
        {
            if (!told && IsOutOfReach(player, pet.Body.Id)) return StableReply.No("horse/too-far", NameOf(record));
            Wanted?.Invoke(pet.Body.Id);
            var ordered = await PetDesk.Order(who, pet.Id, order);
            if (!ordered.Ok) return Refused(ordered, record);
        }
        host.OwnerOrdered(pet.Id);
        return StableReply.Done(done, NameOf(record));
    });

    /// <summary>Somebody wants something of this horse: Kiln waits until its body has nothing else to do.</summary>
    internal event Action<EntityId>? Wanted;
    internal event Action<EntityId>? Attacking;

    /// <summary>An order that no player gave: at a foe, to wait outside, back to its owner. Skipped while a request of the owner runs.</summary>
    internal async Task<bool> Send(HorseBody horse, PetOrder order, EntityId target = default)
    {
        if (!Ready || _busy.Contains(horse.Owner) || host.PlayerOf(horse.Owner) is not { IsNone: false } owner) return false;
        if (PetDesk.Get(horse.Pet) is not { Life: PetLife.Ready } pet || pet.Body.Id != horse.Horse) return false;
        if (order != PetOrder.Attack && pet.RequestedOrder == order) return true;
        // Told to wait, it waits, whatever happens to its owner.
        if (order == PetOrder.Attack && pet.RequestedOrder == PetOrder.Stay) return false;
        var fights = pet.RequestedOrder == PetOrder.Attack;
        if (order == PetOrder.Follow && HasToBeFetched(owner, horse.Horse))
        {
            if (MayCome(owner, horse.Livery))
            {
                if (_notBefore.TryGetValue(horse.Owner, out var then) && host.UtcNow < then) return false;
                var came = await FetchUnasked(owner);
                if (came.Ok) _notBefore.Remove(horse.Owner);
                else _notBefore[horse.Owner] = host.UtcNow + LetAlone;
                return came.Ok;
            }
            // From a fight it has to be called off, wherever its owner is.
            if (!fights) return false;
        }
        if (IsOutOfReach(owner, horse.Horse)) return false;
        // Its owner is just back, and the game hasn't woken it up yet. The shelter says it again.
        if (order != PetOrder.Attack && !fights && host.IsAwake(horse.Horse) == false) return false;
        if (order == PetOrder.Attack) Attacking?.Invoke(horse.Horse);
        else Wanted?.Invoke(horse.Horse);
        return (await PetDesk.Order(host.RefOf(owner), pet.Id, order, target)).Ok;
    }

    /// <summary>Its fight is over: back to its owner. One that was told to wait, before or meanwhile, goes on waiting.</summary>
    internal Task<bool> CallOff(HorseBody horse) =>
        PetDesk.Get(horse.Pet)?.RequestedOrder == PetOrder.Attack ? Send(horse, PetOrder.Follow) : Task.FromResult(true);

    /// <summary>After a ride the horse goes with its owner, also one that had been told to wait before it was mounted.</summary>
    internal Task<bool> AfterRide(HorseBody horse) => Send(horse, PetOrder.Follow);

    /// <summary>
    /// Its rider got off up in the air, or was lost there. Kiln leaves the body where it is and nobody flies it now, so it goes out of the world at once
    /// and comes to its owner by itself as soon as they stand somewhere (<see cref="HorseFetch"/>). An owner who left takes it with them (Kiln.Pets).
    /// </summary>
    internal async Task FromTheAir(HorseBody horse)
    {
        for (var tries = 0; tries < 240; tries++)
        {
            await host.NextStep();
            if (!Ready || host.PlayerOf(horse.Owner) is not { IsNone: false } owner) return;
            if (PetDesk.Get(horse.Pet) is not { Life: PetLife.Ready } pet || pet.Body.Id != horse.Horse || !RiderOf(pet).IsNone) return;
            // A request of its owner may still run: that one comes first.
            if (_busy.Contains(horse.Owner) || pet.Transition != PetTransition.None) continue;
            var away = await Ask(owner, async (key, who, record) =>
                Current(key, record) is { } now && now.Body.Id == horse.Horse && await PutAway(who, record, now) is { } no ? no : StableReply.Done(""));
            if (!away.Ok) continue;
            host.Info($"The pegasus {horse.Horse} was left in the air: it is out of the world and comes to its owner once they stand.");
            return;
        }
        host.Warn($"The pegasus {horse.Horse} was left in the air and couldn't be taken away: its owner can call it.");
    }

    /// <summary>A record with Kiln for the horse the note tells of; null when granted. Its health stays as the note has it.</summary>
    private async Task<StableReply?> Grant(PlayerRef who, HorseRecord record)
    {
        record.Livery = Liveries.Known(record.Livery);
        var granted = await PetDesk.Grant(who, HorseKinds.DefinitionOf(record.Livery));
        if (!granted.Ok) return Refused(granted, record);
        record.Pet = granted.Pet!.Id.Value;
        return null;
    }

    /// <summary>A fallen horse that has rested comes home healed in part: a new record in the place of the fallen one, which Kiln.Pets
    /// only lets stand up where it lies. One that rested in its stall has a new one already.</summary>
    private async Task<StableReply> CallFallen(EntityId player, PlayerRef who, HorseRecord record, PetSnapshot pet)
    {
        if (StillRests(record.FellAt, NameOf(record)) is { } rests) return rests;
        if (!host.RoomFor(player, record.Livery) || !host.OnTheirFeet(player)) return StableReply.No("horse/no-room");
        var share = host.Rules.RestHealthPercent / 100;
        if (pet.Life != PetLife.Downed) (record.Share, record.HomeSince, record.FellAt) = (share, host.UtcNow, null);
        else if (await Replace(who, record, pet, HorseKinds.LiveryOf(pet.Definition)!, share) is { } refused) return refused;
        var back = await Summon(who, record, null);
        return back.Ok ? StableReply.Done("horse/rested", NameOf(record)) : back;
    }

    private async Task<StableReply> Summon(PlayerRef who, HorseRecord record, WorldPosition? at)
    {
        await host.ExpectBody(who.Entity.Id, record.Livery, at);
        return await ComeOut(who, record);
    }

    /// <summary>So often Kiln is asked for a place beside the owner before the player reads that there is no room, each time in another step.
    /// Its answer is "no ground" too when it could not look: all mods together have 64 looks at the ground in a step, and our own search for a
    /// place to gallop from may just have used them.</summary>
    internal const int GroundTries = 6;

    private async Task<StableReply> ComeOut(PlayerRef who, HorseRecord record)
    {
        PetResult came;
        try
        {
            came = await PetDesk.Summon(who, new PetId(record.Pet));
            for (var tries = 1; tries < GroundTries && came.Refusal == PetRefusal.NoSafeGround; tries++)
            {
                await host.NextStep();
                came = await PetDesk.Summon(who, new PetId(record.Pet));
            }
        }
        finally { host.ForgetExpected(who.Entity.Id); }
        return came.Ok ? StableReply.Done("horse/coming", NameOf(record)) : Refused(came, record);
    }

    /// <summary>It comes to its owner on its own feet. Asked also of one that follows already: it may be grazing.</summary>
    private async Task<StableReply> Come(PlayerRef who, HorseRecord record, PetSnapshot pet)
    {
        Wanted?.Invoke(pet.Body.Id);
        if (pet.RequestedOrder != PetOrder.Follow)
        {
            var follows = await PetDesk.Order(who, pet.Id, PetOrder.Follow);
            if (!follows.Ok) return Refused(follows, record);
        }
        return StableReply.Done("horse/coming", NameOf(record));
    }

    /// <summary>
    /// A horse that is out but far off goes home and comes out again at its owner, at a gallop like any other that is called. An order alone
    /// would lose it (<see cref="OutOfReach"/>), and a body that is only put here goes on along the way it was on, back to where it was.
    /// </summary>
    /// <param name="called">Its owner asked for it now.</param>
    private async Task<StableReply> Fetch(PlayerRef who, HorseRecord record, PetSnapshot pet, bool called)
    {
        var player = who.Entity.Id;
        // Asked before it goes: it is better off where it stands than at home.
        if (!MayCome(player, record.Livery, called)) return StableReply.No("horse/no-room");
        var gallops = await host.ExpectBody(player, record.Livery, null);
        // That took a moment: it can have fallen, and somebody can have sat up.
        var now = PetDesk.Get(pet.Id);
        var answer = now is null ? StableReply.No("horse/try-again")
            : now.Life == PetLife.Downed ? DownOrLost(record)
            : Ridden(player, now, record);
        // Its owner can have taken off, gone in or dived.
        if (answer is null && !MayCome(player, record.Livery, called)) answer = StableReply.No("horse/no-room");
        // No open ground around its owner, or it is near by now and nobody called it: if it can, it walks.
        if (answer is null && !(gallops && called) && !now!.Body.IsNone && !HasToBeFetched(player, now.Body.Id)) answer = await Come(who, record, now);
        answer ??= await PutAway(who, record, now!);
        if (answer is null) return await ComeOut(who, record);
        host.ForgetExpected(player);
        return answer.Value;
    }

    /// <summary>Takes it out of the world, on its way to its owner; null when done. Its health is in Kiln.Pets' record, its name and its look are
    /// in ours, and <see cref="HorseWinds"/> keeps its breath.</summary>
    private async Task<StableReply?> PutAway(PlayerRef who, HorseRecord record, PetSnapshot pet)
    {
        if (pet.Body.IsNone) return null;
        Wanted?.Invoke(pet.Body.Id);
        record.Comes = true;
        var gone = await PetDesk.Dismiss(who, pet.Id);
        if (gone.Ok) return null;
        if (gone.Refusal == PetRefusal.BodyDowned) return DownOrLost(record);
        // It still stands there.
        record.Comes = false;
        return Refused(gone, record);
    }

    /// <summary>It has gone down in the middle of a request. A lost one comes by itself.</summary>
    private static StableReply DownOrLost(HorseRecord record) =>
        record.Comes ? StableReply.Done("horse/coming", NameOf(record)) : StableReply.No("horse/fallen-first", NameOf(record));

    /// <summary>The one they call can stand where this player is.</summary>
    internal bool MayCome(EntityId player) => MayCome(player, RecordOf(host.CharacterOf(player)).Livery);

    /// <summary>A horse can stand where this player is.</summary>
    /// <param name="player">Its owner.</param>
    /// <param name="coat">Of which animal it is one.</param>
    /// <param name="called">They want it now: then a jump is no reason to say no.</param>
    internal bool MayCome(EntityId player, string coat, bool called = false) =>
        host.RoomFor(player, coat) && host.OnTheirFeet(player) && (called ? host.AirOf(player) != OwnerAir.Flies : host.AirOf(player) == OwnerAir.No);

    /// <summary>
    /// No word reaches it there. Kiln hands a body over only while the game works it, and the game puts one to sleep that no player is near: after
    /// five seconds Kiln takes the body away and has the pet down (<see cref="Fell"/>). An order it already has does no harm.
    /// </summary>
    private bool IsOutOfReach(EntityId player, EntityId horse) =>
        Distance(player, horse) is { } far ? far > OutOfReach || far > FarAway && host.IsAwake(horse) == false : host.IsAwake(horse) == false;

    /// <summary>Told to follow, it would be put down beside its owner by Kiln.Pets, or lost.</summary>
    private bool HasToBeFetched(EntityId player, EntityId horse) => Distance(player, horse) > HorseKinds.CatchUp || IsOutOfReach(player, horse);

    /// <summary>Whether this player's horse should be with them and can't come by itself (<see cref="HorseFetch"/>).</summary>
    internal LeftBehind LeftBehindBy(EntityId player)
    {
        if (!Ready) return LeftBehind.No;
        var key = host.CharacterOf(player);
        if (key.IsNone || key.IsAccountOnly || RecordOf(key) is not { } record || !record.HasHorse && !record.Comes) return LeftBehind.No;
        if (host.StableOf(key).TheChosen is { IsAway: true }) return LeftBehind.No;
        if (Current(key, record) is not { } pet) return record.Comes ? LeftBehind.Away : LeftBehind.No;
        if (pet.Transition != PetTransition.None) return LeftBehind.No;
        if (pet.Body.IsNone) return record.Comes ? LeftBehind.Away : LeftBehind.No;
        // Told to stay it stays, and one that waits outside is called by the shelter.
        return pet.RequestedOrder != PetOrder.Stay && RiderOf(pet).IsNone && IsOutOfReach(player, pet.Body.Id) ? LeftBehind.Out : LeftBehind.No;
    }

    /// <summary>It was left behind and comes after its owner, who didn't ask.</summary>
    internal Task<StableReply> ComeAfter(EntityId player) =>
        LeftBehindBy(player) == LeftBehind.No ? Task.FromResult(StableReply.Done("")) : FetchUnasked(player);

    /// <summary>It was left behind, and where its owner is it can't stand: it waits outside the world.</summary>
    internal Task<StableReply> TakeAway(EntityId player) => Ask(player, async (key, who, record) =>
        LeftBehindBy(player) == LeftBehind.Out && await PutAway(who, record, Current(key, record)!) is { } no ? no : StableReply.Done(""));

    private async Task<StableReply> FetchUnasked(EntityId player)
    {
        var was = EntityId.None;
        var came = await Ask(player, async (key, who, record) =>
        {
            var fetched = _fetched;
            fetched.Add(key);
            try
            {
                if (await Settle(key, who, record) is not { } pet) return Missing(key);
                was = pet.Body.Id;
                return await Fetch(who, record, pet, called: false);
            }
            finally { fetched.Remove(key); }
        });
        // Nobody asked for it now. But that it isn't where it stood its owner has to know, once.
        if (!came.Ok && !was.IsNone && LeftBehindBy(player) == LeftBehind.Away) host.Tell(player, came);
        return came;
    }

    /// <summary>
    /// Puts a new record of <paramref name="livery"/> in the place of <paramref name="old"/>; null when done, else why not (and nothing
    /// changed). The order keeps a horse in every save in between: first there are two and <see cref="HorseRecord.Pet"/> names the old
    /// one, then only the new one is left, and <see cref="Settle"/> makes one horse of either.
    /// </summary>
    private async Task<StableReply?> Replace(PlayerRef who, HorseRecord record, PetSnapshot old, string livery, double share)
    {
        var granted = await PetDesk.Grant(who, HorseKinds.DefinitionOf(livery));
        if (!granted.Ok) return Refused(granted, record);
        var fresh = granted.Pet!.Id;
        var before = (record.Share, record.HomeSince);
        // Before the old one goes: a new record starts healthy, and a crash right here must not heal the horse. What it got back at home
        // until now is in its share; from now on it heals there again.
        (record.Share, record.HomeSince) = (Math.Clamp(share, 0.01, 1), host.UtcNow);
        var gone = await PetDesk.Release(who, old.Id);
        if (!gone.Ok && gone.Refusal is not (PetRefusal.AlreadyReleased or PetRefusal.NotFound))
        {
            (record.Share, record.HomeSince) = before;
            _ = await PetDesk.Release(who, fresh);
            return Refused(gone, record);
        }
        (record.Pet, record.Livery, record.FellAt) = (fresh.Value, livery, null);
        NoteChange(who.Entity.Id);
        return null;
    }

    /// <summary>The character's horse whose turn it is, or null without any (or when Kiln keeps no record of it now: <see cref="Missing"/>). One
    /// from its stall, or one whose record with Kiln was lost, gets a record.</summary>
    private async Task<PetSnapshot?> Settle(CharacterKey key, PlayerRef who, HorseRecord record)
    {
        if (host.StableOf(key).TheChosen is { IsAway: true }) return null;
        if (await Repair(key, who, record) is { } kept) return kept;
        if (host.StableOf(key).TheChosen is null || await Grant(who, record) is not null) return null;
        return PetDesk.Get(new PetId(record.Pet));
    }

    /// <summary>The one record with Kiln, or null. Repairs what a stop in the middle of <see cref="Replace"/> can leave behind: a second
    /// record goes, and a record the note doesn't name is taken over. A horse at home whose record is of a kind that Kiln doesn't have gets one of
    /// the default kind.</summary>
    private async Task<PetSnapshot?> Repair(CharacterKey key, PlayerRef who, HorseRecord record)
    {
        // One that this version doesn't know keeps the record with Kiln that it has. Where its note can't be read either, whatever Kiln has is its:
        // left there, it would be taken for whoever is called next.
        var away = host.StableOf(key).TheChosen is { IsAway: true };
        var kept = away && PetDesk.Get(new PetId(record.Pet)) is { Life: not PetLife.Released } its ? its : Current(key, record);
        foreach (var other in PetDesk.HorsesOf(key))
            if (kept is not null && other.Id != kept.Id)
                _ = await PetDesk.Release(who, other.Id);
        if (kept is null || away) return kept;
        if (record.Pet != kept.Id.Value)
        {
            (record.Pet, record.Livery) = (kept.Id.Value, HorseKinds.LiveryOf(kept.Definition)!);
            if (kept.Life != PetLife.Downed) record.FellAt = null;
            host.StableOf(key).Agree(record, host.UtcNow);
        }
        var livery = HorseKinds.LiveryOf(kept.Definition)!;
        // Kiln has it down, but it was only lost: it didn't fall, and nobody has to help it up.
        var anew = kept.Life == PetLife.Downed ? record.Comes
            : kept.Life == PetLife.Ready && kept.Body.IsNone && HorseKinds.DefinitionOf(livery) != kept.Definition;
        if (anew && await Replace(who, record, kept, livery, ShareOf(kept, record)) is null)
            return PetDesk.Get(new PetId(record.Pet));
        return PetDesk.Get(kept.Id) ?? kept;
    }

    private static PetSnapshot? Current(CharacterKey key, HorseRecord record)
    {
        PetSnapshot? any = null;
        foreach (var pet in PetDesk.HorsesOf(key))
        {
            if (pet.Id.Value == record.Pet) return pet;
            any ??= pet;
        }
        return any;
    }

    /// <summary>The animal whose turn it is for a character, for the words of a line; the first one for a character without any.</summary>
    internal Mount AnimalOf(CharacterKey owner) => Mounts.Of(host.StableOf(owner).TheChosen?.Coat ?? Liveries.Default);

    /// <summary>Runs one request of a player at a time, and turns everything that can go wrong into a line, in the words of the animal it is about.</summary>
    /// <param name="subject">That animal's coat, where it isn't the one whose turn it is. Asked before the request runs: it may be gone after.</param>
    /// <param name="takes">It is about the one they have just won.</param>
    private async Task<StableReply> Ask(EntityId player, Func<CharacterKey, PlayerRef, HorseRecord, Task<StableReply>> request, Func<CharacterKey, string?>? subject = null, bool takes = false)
    {
        if (!Ready) return StableReply.No("horse/not-ready");
        var key = host.CharacterOf(player);
        if (key.IsNone || key.IsAccountOnly) return StableReply.No("horse/not-ready");
        if (!takes && IsUpWithOne(player)) return StableReply.No("horse/get-down-first").On(AnimalOf(key));
        // This world's: a request that began in the last one still ends, and must not open the door for a second one here.
        var busy = _busy;
        if (!busy.Add(key)) return StableReply.No("horse/busy").On(AnimalOf(key));
        Mount? about = null;
        try
        {
            var record = RecordOf(key);
            if (host.StableOf(key) is { IsUnread: true, TheChosen: { } all }) return Away(all)!.Value;
            about = Mounts.Of(subject?.Invoke(key) ?? record.Livery);
            return (await request(key, host.RefOf(player), record)).On(about);
        }
        catch (KilnUnavailableException)
        {
            return StableReply.No("horse/not-ready").On(about);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            host.Warn($"A request for a horse failed: {e}");
            return StableReply.No("horse/try-again").On(about);
        }
        finally
        {
            busy.Remove(key);
        }
    }

    private StableReply Refused(PetResult result, HorseRecord record, bool lies = false)
    {
        var answer = InWords(result.Refusal, record, lies);
        // The player reads that it didn't work. Why is for whoever runs the server.
        if (answer.Key is "horse/not-ready" or "horse/try-again") host.Warn($"Kiln.Pets refused a request for a horse: {result.Reason}");
        else if (answer.Key is "horse/no-room" or "horse/no-room-to-rise" or "horse/world-full") host.Info($"No horse came: {result.Reason}");
        return answer.On(Mounts.Of(record.Livery));
    }

    /// <param name="lies">It lies in the world: it gets up there or nowhere, so open ground alone is no help.</param>
    internal static StableReply InWords(PetRefusal refusal, HorseRecord record, bool lies = false) => refusal switch
    {
        PetRefusal.Busy or PetRefusal.StaleRevision or PetRefusal.RequestConflict => StableReply.No("horse/busy"),
        PetRefusal.Capacity => StableReply.No("horse/world-full"),
        PetRefusal.NoSafeGround when lies => StableReply.No("horse/no-room-to-rise", NameOf(record)),
        PetRefusal.NoSafeGround => StableReply.No("horse/no-room"),
        PetRefusal.OutOfRange or PetRefusal.RecoveryNotSummoned => StableReply.No("horse/too-far", NameOf(record)),
        PetRefusal.CanceledNoCost or PetRefusal.CanceledCostCommitted => StableReply.No("horse/help-stopped", NameOf(record)),
        PetRefusal.BodyDowned => StableReply.No("horse/fallen-first", NameOf(record)),
        PetRefusal.OwnerLeft or PetRefusal.OwnerOffline or PetRefusal.WorldEnded or PetRefusal.WorldNotRunning
            or PetRefusal.RecordsUnavailable or PetRefusal.RecordsUnreadable or PetRefusal.NoCharacter => StableReply.No("horse/not-ready"),
        _ => StableReply.No("horse/try-again"),
    };

    private EntityId RiderOf(PetSnapshot pet) => pet.Body.IsNone ? EntityId.None : host.RiderOf(pet.Body.Id);

    /// <summary>What its owner reads while somebody sits on it; null with an empty saddle.</summary>
    private StableReply? Ridden(EntityId player, PetSnapshot pet, HorseRecord record)
    {
        var rider = RiderOf(pet);
        if (rider.IsNone) return null;
        return (rider == player ? StableReply.No("horse/get-down-first") : StableReply.No("horse/friend-rides", NameOf(record))).On(Mounts.Of(record.Livery));
    }

    private double? Distance(EntityId player, EntityId horse) =>
        host.PositionOf(player) is { } a && host.PositionOf(horse) is { } b ? a.DistanceTo(b) : null;

    /// <summary>The horse's name for a sentence: its own, or "Your horse" in the reader's language.</summary>
    internal static object NameOf(HorseRecord record) => NameOf(record.Name);
    private static object NameOf(string? name) => name ?? (object)new TextKey("horse/yours");

    /// <summary>One line without control characters or the game's text tags, at most <see cref="LongestName"/> letters; null when nothing is left.</summary>
    internal static string? CleanName(string? name)
    {
        if (name is null) return null;
        var kept = string.Concat(name.Where(c => !char.IsControl(c) && c is not ('<' or '>' or '{' or '}') &&
            char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format));
        kept = string.Join(' ', kept.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var letters = new System.Globalization.StringInfo(kept);
        if (letters.LengthInTextElements > LongestName) kept = letters.SubstringByTextElements(0, LongestName).TrimEnd();
        return kept.Length == 0 ? null : kept;
    }
}
