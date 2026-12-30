// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

// A wild horse that is tamed lives on in the body it has: nothing goes and nothing comes in its place.
internal sealed partial class HorseKeeper
{
    /// <summary>Bodies of wild horses that are somebody's own now, or are just becoming it. Kiln.Pets may say later than its answer that one is there.</summary>
    private readonly HashSet<EntityId> _wild = [];

    /// <summary>
    /// The wild body becomes the horse's own where it stands. The herds let go of it and Kiln.Pets takes it in the same step, so nobody else has it
    /// in between. False: it is a wild one again, and this horse needs a body made for it.
    /// </summary>
    private async Task<bool> InItsOwnBody(PlayerRef who, PetId pet, WildHorse wild)
    {
        if (!host.TakesBodies || wild.HandOver?.Invoke() is not { } takesBack) return false;
        _wild.Add(wild.Body);
        try
        {
            var taken = await host.TakeBody(who, pet, wild.Body);
            if (!taken.Ok) host.Info($"A tamed horse gets a new body, Kiln didn't take the one it had: {taken.Reason}");
        }
        catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"A tamed horse gets a new body, Kiln couldn't take the one it had: {e}"); }
        // What counts is whose it is now, not what was said of it.
        var theirs = PetDesk.Get(pet) is { } now && now.Body.Id == wild.Body;
        if (theirs) return true;
        _wild.Remove(wild.Body);
        takesBack();
        return false;
    }

    /// <summary>To the game this body is still wildlife, and Kiln sends no wildlife at a foe. The next one it gets is a war horse's.</summary>
    private bool FightsLater(EntityId body) => _wild.Contains(body) && host.Rules.HorseDefendsOwner;

    /// <summary>The model for a body of ours; null when it has that one already.</summary>
    private Guid? LookFor(HorseBody body, string coat, string? armor) =>
        body.WasWild ? HorseModels.IdOf(host.Looks.NameOf(coat, armor)) : host.Looks.ModelOn(body.Livery, coat, armor);

    /// <summary>Early validation before waking or stepping a stabled mount out to be mounted right at home; null when mounting is allowed.</summary>
    internal StableReply? CanMountFromHome(EntityId player, Guid horseId)
    {
        if (!Ready) return StableReply.No("horse/not-ready");
        var key = host.CharacterOf(player);
        if (key.IsNone || key.IsAccountOnly) return StableReply.No("horse/not-ready");
        if (_busy.Contains(key)) return StableReply.No("horse/busy");
        var record = RecordOf(key);
        var stable = host.StableOf(key);
        if (stable.Find(horseId) is not { } next) return StableReply.No("stable/not-here");
        if (Away(next) is { } away) return away;
        var mount = Mounts.Of(next.Coat);
        if (next.Care?.HasRunAway == true) return StableReply.No("care/is-ran-away", NameOf(next.Name)).On(mount);
        if (StillRests(next.FellAt, NameOf(next.Name)) is { } rests) return rests.On(mount);
        if (!host.OnTheirFeet(player)) return StableReply.No("ride/not-now").On(mount);
        if (Sits(player)) return StableReply.No("horse/get-down-first").On(mount);
        if (next.Id != stable.Chosen && Current(key, record) is { } cur && Ridden(player, cur, record) is { } ridden) return ridden;
        return null;
    }

    /// <summary>
    /// Adopts a stabled mount's living home body directly as its pet body via <see cref="IStableHost.TakeBody"/>
    /// (no body swap, preserving saved health, needs, and name, dismissing any other out mount) and puts its owner straight into the saddle.
    /// </summary>
    internal Task<StableReply> MountFromHome(EntityId player, Guid horseId, Func<(EntityId Body, Action TakeBack)?> handOver, WorldPosition at, double yaw) => Ask(player, async (key, who, record) =>
    {
        var waiting = _waitingHomeVacate;
        var token = (key, horseId);
        waiting.Add(token);
        bool CurrentPlayer() => waiting == _waitingHomeVacate && Ready && host.PlayerOf(key) == player &&
            host.RefOf(player).Entity == who.Entity;
        try
        {
            var stable = host.StableOf(key);
            if (stable.Find(horseId) is not { } next) return StableReply.No("stable/not-here");
            if (Away(next) is { } away) return away;
            if (next.Care?.HasRunAway == true) return StableReply.No("care/is-ran-away", NameOf(next.Name));
            if (StillRests(next.FellAt, NameOf(next.Name)) is { } rests) return rests;
            if (!host.OnTheirFeet(player)) return StableReply.No("ride/not-now");
            if (Sits(player)) return StableReply.No("horse/get-down-first");

            var old = await Repair(key, who, record);
            if (next.Id != stable.Chosen)
            {
                if (old is not null && (Ridden(player, old, record) ?? await PutInItsStall(who, record, old)) is { } refused) return refused;
                stable.Choose(next, record);
                NoteChange(player);
            }
            else if (old is { Body.IsNone: false })
            {
                return StableReply.No("horse/busy");
            }

            if (await Settle(key, who, record) is not { } pet) return Missing(key);
            if (pet.Life == PetLife.Downed || RestsInItsStall(pet, record))
            {
                if (StillRests(record.FellAt, NameOf(record)) is { } stillRests) return stillRests;
                var share = host.Rules.RestHealthPercent / 100;
                if (pet.Life != PetLife.Downed) (record.Share, record.HomeSince, record.FellAt) = (share, host.UtcNow, null);
                else if (await Replace(who, record, pet, HorseKinds.LiveryOf(pet.Definition)!, share) is { } refused) return refused;
                pet = PetDesk.Get(new PetId(record.Pet)) ?? pet;
            }

            bool StillOurs() => CurrentPlayer() && stable.Chosen == horseId && new PetId(record.Pet) == pet.Id;
            if (!StillOurs() || !pet.Body.IsNone) return StableReply.No("horse/not-ready");
            if (!host.OnTheirFeet(player)) return StableReply.No("ride/not-now");
            if (Sits(player)) return StableReply.No("horse/get-down-first");
            // The bed can be reassigned, the player can leave, or the request can expire while we await Kiln.
            // Only the request that detached this exact body may adopt it or ask for a replacement.
            if (handOver() is not { } hand) return StableReply.No("horse/not-ready");
            waiting.Remove(token);
            AnnounceCall(key, player, EntityId.None);

            async Task<StableReply> Seat(EntityId body)
            {
                for (var i = 0; i < 10 && StillOurs() && !_bodies.ContainsKey(pet.Id); i++) await host.NextStep();
                if (!StillOurs() || !_bodies.TryGetValue(pet.Id, out var current) || current.Horse != body)
                    return StableReply.No("horse/not-ready");
                return !host.OnTheirFeet(player) ? StableReply.No("ride/not-now") : Sits(player, body) ? StableReply.No("horse/get-down-first") : host.Mount(player, body);
            }

            if (host.TakesBodies)
            {
                // Force DressBody to replace the bare home override even when the mount wears no armor (plain saddle).
                _dressed.Add(hand.Body);
                try
                {
                    var taken = await host.TakeBody(who, pet.Id, hand.Body, keepHealth: false);
                    if (!taken.Ok) host.Info($"A stabled mount gets a new body, Kiln didn't take the one at home: {taken.Reason}");
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    host.Warn($"A stabled mount gets a new body, Kiln couldn't take the one at home: {e}");
                }
                // An owner may reconnect while Kiln is deciding. Never touch an id from a previous world.
                if (waiting != _waitingHomeVacate || !Ready) return StableReply.No("horse/not-ready");
                if (PetDesk.Get(pet.Id) is { } now && now.Body.Id == hand.Body) return await Seat(hand.Body);
                _dressed.Remove(hand.Body);
            }

            // Keep the detached visual until the replacement is present at the same spot and facing.
            try
            {
                if (!StillOurs()) return StableReply.No("horse/not-ready");
                if (!host.OnTheirFeet(player)) return StableReply.No("ride/not-now");
                if (Sits(player)) return StableReply.No("horse/get-down-first");
                if (!await host.ExpectBody(player, record.Livery, at, yaw)) return StableReply.No("horse/no-room");
                if (!StillOurs())
                {
                    if (waiting == _waitingHomeVacate) host.ForgetExpected(player);
                    return StableReply.No("horse/not-ready");
                }
                var came = await ComeOut(who, record, () => !StillOurs() ? StableReply.No("horse/not-ready") : !host.OnTheirFeet(player) ? StableReply.No("ride/not-now") : Sits(player) ? StableReply.No("horse/get-down-first") : null);
                if (!came.Ok) return came;
                return StillOurs() && PetDesk.Get(pet.Id) is { Body.IsNone: false } spawned
                    ? await Seat(spawned.Body.Id) : StableReply.No("horse/not-ready");
            }
            finally { if (waiting == _waitingHomeVacate && host.Ready) hand.TakeBack(); }
        }
        finally { waiting.Remove(token); }
    }, key => host.StableOf(key).Find(horseId)?.Coat);
}
