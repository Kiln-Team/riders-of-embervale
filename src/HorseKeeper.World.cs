// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What happens to the horses, whoever asked for it: bodies come and go with calls, logins, falls and the world's end.</summary>
internal sealed partial class HorseKeeper
{
    private readonly Dictionary<PetId, HorseBody> _bodies = [];

    /// <summary>A body is there and may be ridden.</summary>
    internal event Action<HorseBody>? BodyCame;
    internal Func<PetId, bool>? Defending { get; set; }
    /// <summary>A body is gone (home, fallen, its owner left).</summary>
    internal event Action<HorseBody>? BodyWent;
    /// <summary>A fallen horse has a body again, where the old one lay. After <see cref="BodyCame"/>.</summary>
    internal event Action<HorseBody>? GotUp;
    /// <summary>A horse takes its last hit. Its body is still there.</summary>
    internal event Action<HorseBody>? Falling;
    /// <summary>Whether one that falls now is where its owner can't get to it, deep in the tar. Then it rests at home, and nobody is sent there.</summary>
    internal Func<EntityId, bool>? Swallowed { get; set; }
    private readonly HashSet<PetId> _sank = [];
    /// <summary>A fallen horse lies here for its owner to help up.</summary>
    internal event Action<EntityId, CharacterKey>? LiesDown;
    /// <summary>Something <see cref="StateOf"/> shows changed for this player.</summary>
    internal event Action<EntityId>? Changed;

    internal IReadOnlyCollection<HorseBody> Bodies => _bodies.Values;

    /// <summary>Hears what Kiln.Pets does with our pets. The mod's unload ends the subscriptions.</summary>
    internal void Listen()
    {
        Events.On<PetSummonedEvent>(e => Guard(() => Came(e.Change)));
        Events.On<PetRevivedEvent>(e => Guard(() => StoodUp(e.Change)));
        Events.On<PetTransitionChangedEvent>(e => Guard(() => Leaves(e.Change)));
        Events.On<PetBodyRetiredEvent>(e => Guard(() => Went(e.Change)));
        Events.On<PetBodyLostEvent>(e => Guard(() => Went(e.Change)));
        Events.On<PetDowningEvent>(e => Guard(() =>
        {
            var lost = IsLost(e.Cause) && HorseKinds.LiveryOf(e.Pet.Definition) is not null;
            var known = _bodies.TryGetValue(e.Pet.Id, out var body);
            var sank = !lost && known && Swallowed?.Invoke(body.Horse) == true;
            // Nothing lies there for anybody to find.
            if (lost || sank) e.Outcome = PetDownedOutcome.Absent;
            if (sank) _sank.Add(e.Pet.Id);
            if (!known) return;
            if (!lost) Falling?.Invoke(body);
            else if (!host.RiderOf(body.Horse).IsNone) host.EndRide(body.Horse, StableReply.No("ride/ended-for-you").On(body.Mount));
        }));
        Events.On<PetDownedEvent>(e => Guard(() => Fell(e.Change)));
        Events.On<PetReviveStartedEvent>(e => Guard(() => TellOwner(e.Change, "horse/helping-up")));
        Events.On<PetCommandChangedEvent>(e => Guard(() => Tell(e.Change)));
        Events.On<PetRecoveryAnchorChangedEvent>(e => Guard(() =>
        {
            Lies(e.Change);
            Tell(e.Change);
        }));
        Events.On<PetReviveCanceledEvent>(e => Guard(() => Tell(e.Change)));
    }

    /// <summary>The world ends or the mod unloads: nothing here belongs to the next one.</summary>
    internal void Reset()
    {
        foreach (var body in _bodies.Values.ToArray()) BodyWent?.Invoke(body);
        _bodies.Clear();
        _called.Clear();
        _notBefore.Clear();
        _onTheSpot.Clear();
        _wild.Clear();
        _sank.Clear();
        _wentIn.Clear();
        _dressed.Clear();
        _handed.Clear();
        _lookedAt.Clear();
        (_busy, _fetched) = ([], []);
    }

    // ------------------------------------------------------------------------------------------------- Kiln.Pets' events

    private void Came(PetChange change)
    {
        var pet = change.After;
        if (pet.Life != PetLife.Ready || pet.Body.IsNone || HorseKinds.LiveryOf(pet.Definition) is not { } livery) return;
        var record = RecordOf(pet.Owner);
        if (pet.Id.Value == record.Pet)
        {
            var share = ShareOf(pet, record);
            if (share > OwnShareOf(pet) + 0.005 || record.Share is not null) host.SetHealthShare(pet.Body.Id, share);
            (record.Share, record.HomeSince, record.FellAt, record.Comes) = (null, null, null, false);
        }
        Track(pet, livery);
    }

    private void StoodUp(PetChange change)
    {
        var pet = change.After;
        if (HorseKinds.LiveryOf(pet.Definition) is not { } livery) return;
        var record = RecordOf(pet.Owner);
        (record.Share, record.HomeSince, record.FellAt, record.Comes) = (null, null, null, false);
        var body = Track(pet, livery);
        GotUp?.Invoke(body);
        HorseEvents.RaiseRevived(Moment(body), log);
    }

    private HorseBody Track(PetSnapshot pet, string livery)
    {
        var record = RecordOf(pet.Owner);
        var mine = pet.Id.Value == record.Pet ? host.StableOf(pet.Owner).TheChosen : null;
        var body = new HorseBody(pet.Body.Id, pet.Owner, pet.Id, livery, mine?.Gifts, mine?.Id ?? Guid.Empty, mine is null ? null : new Worn(mine.Armor), _wild.Contains(pet.Body.Id));
        _bodies[pet.Id] = body;
        var (coat, armor) = ShownAs(livery, mine);
        DressBody(body.Horse, LookFor(body, coat, armor));
        if (body.Worn is { } worn) worn.Bare = host.Looks.IsBare(coat, armor);
        if (pet.HealthMax > 0) record.HealthMax = pet.HealthMax;
        BodyCame?.Invoke(body);
        HorseEvents.RaiseArrived(Moment(body) with { OnTheSpot = _onTheSpot.Remove(pet.Id) }, log);
        NoteChange(pet.Owner);
        return body;
    }

    private void Leaves(PetChange change)
    {
        if (change.After.Transition == PetTransition.Dismissing && _bodies.TryGetValue(change.After.Id, out var body))
            HorseEvents.RaiseLeaving(Moment(body) with { OnTheSpot = _onTheSpot.Remove(change.After.Id) }, log);
    }

    private void Went(PetChange change)
    {
        if (HorseKinds.LiveryOf(change.After.Definition) is null) return;
        var record = RecordOf(change.After.Owner);
        if (change.After.Id.Value == record.Pet)
        {
            if (change.After.Life == PetLife.Ready) record.HomeSince = host.UtcNow;
            // As healthy as it was: from now on it is at home, and on its way.
            else if (IsLost(change.Cause))
                (record.Share, record.HomeSince, record.FellAt, record.Comes) = (Math.Max(0.01, ShareOf(change.Before, record)), host.UtcNow, null, true);
        }
        _wild.Remove(change.Before.Body.Id);
        if (_bodies.Remove(change.After.Id, out var body))
        {
            WentIn(body);
            BodyWent?.Invoke(body);
        }
        NoteChange(change.After.Owner);
    }

    /// <summary>
    /// Kiln.Pets has a pet down also when nothing hit it: Kiln couldn't hand its body over with no player near, the game threw the body away, or
    /// Kiln can't protect it any more. For a horse that is no fall. <see cref="Settle"/> makes a healthy record of it again.
    /// </summary>
    private static bool IsLost(PetChangeCause cause) => cause is PetChangeCause.Control or PetChangeCause.BodyLost or PetChangeCause.ProtectionLost;

    private void Fell(PetChange change)
    {
        var pet = change.After;
        if (HorseKinds.LiveryOf(pet.Definition) is null) return;
        var record = RecordOf(pet.Owner);
        if (IsLost(change.Cause) && record.Comes)
        {
            host.Info($"Kiln lost the body of the War Horse {change.Before.Body.Id} ({change.Cause}). It didn't fall: it comes back to its owner as it was.");
            NoteChange(pet.Owner);
            return;
        }
        (record.Share, record.HomeSince, record.FellAt, record.Comes) = (null, null, host.UtcNow, false);
        var owner = host.PlayerOf(pet.Owner);
        HorseEvents.RaiseDowned(new(change.Before.Body.Id, owner, EntityId.None), log);
        var line = !_sank.Remove(pet.Id) ? StableReply.No("horse/fell", NameOf(record))
            : RestsFor(record.FellAt) is { TotalSeconds: > 0 } rest ? StableReply.No("horse/sank", NameOf(record), (int)Math.Ceiling(rest.TotalMinutes)) : StableReply.No("horse/sank-rested", NameOf(record));
        if (!owner.IsNone) host.Tell(owner, line.On(Mounts.Of(record.Livery)));
        Lies(change);
        NoteChange(pet.Owner);
    }

    private void Lies(PetChange change)
    {
        var lying = change.After.DownedBody.Id;
        if (lying.IsNone || lying == change.Before.DownedBody.Id || HorseKinds.LiveryOf(change.After.Definition) is not { } livery) return;
        // The game lays another body there.
        if (RecordOf(change.After.Owner).Pet == change.After.Id.Value) DressBody(lying, LookOfNew(livery, host.StableOf(change.After.Owner).TheChosen));
        LiesDown?.Invoke(lying, change.After.Owner);
    }

    private void Tell(PetChange change)
    {
        if (HorseKinds.LiveryOf(change.After.Definition) is not null) NoteChange(change.After.Owner);
    }

    private void TellOwner(PetChange change, string key)
    {
        if (HorseKinds.LiveryOf(change.After.Definition) is null) return;
        if (host.PlayerOf(change.After.Owner) is { IsNone: false } owner)
        {
            var record = RecordOf(change.After.Owner);
            host.Tell(owner, StableReply.Done(key, NameOf(record)).On(Mounts.Of(record.Livery)));
        }
        NoteChange(change.After.Owner);
    }

    /// <summary>This character's horse is away and comes by itself.</summary>
    internal bool Comes(CharacterKey owner) => host.Ready && RecordOf(owner).Comes;

    private void NoteChange(CharacterKey owner)
    {
        if (host.PlayerOf(owner) is { IsNone: false } player) NoteChange(player);
    }

    /// <summary>What a listener makes of it must not stop a horse or an armour half way.</summary>
    internal void NoteChange(EntityId player) => Guard(() => Changed?.Invoke(player));

    /// <summary>One listener's fault stays here: Kiln would name the mod, but the horse's own notes must go on.</summary>
    private void Guard(Action handle)
    {
        try { handle(); }
        catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"A horse's change was not taken in: {e}"); }
    }

    internal HorseMoment Moment(HorseBody body) => new(body.Horse, host.PlayerOf(body.Owner), host.RiderOf(body.Horse));

    // ------------------------------------------------------------------------------------------------------------ state

    internal HorseState StateOf(EntityId player)
    {
        if (!Ready) return HorseState.None;
        var key = host.CharacterOf(player);
        if (key.IsNone || key.IsAccountOnly) return HorseState.None;
        var record = RecordOf(key);
        var mine = host.StableOf(key).TheChosen;
        if (Current(key, record) is not { } pet)
        {
            if (mine is null) return HorseState.None with { Name = record.Name, Livery = record.Livery, CallReadyIn = CallReadyIn(key) };
            var home = InItsStall(mine) with { Chosen = true, CallReadyIn = CallReadyIn(key) };
            return _busy.Contains(key) && !home.IsDowned ? home with { Where = HorseWhereabouts.Changing } : home;
        }
        var rests = RestsInItsStall(pet, record);
        // One that was only lost is at home.
        var down = pet.Life == PetLife.Downed && !record.Comes || rests;
        var gifts = mine?.ShownGifts ?? HorseGifts.Average;
        var horse = pet.Body.Id;
        var rider = horse.IsNone ? EntityId.None : host.RiderOf(horse);
        // A record that never had a body (a new coat, given by an admin) has no numbers of its own yet.
        var most = pet.HealthMax > 0 ? pet.HealthMax : record.HealthMax ?? 0;
        var coat = HorseKinds.LiveryOf(pet.Definition) ?? record.Livery;
        var position = !horse.IsNone ? host.PositionOf(horse) : down && pet.Presence == PetPresence.RecoveryAnchor ? pet.RecoveryAnchor : null;
        return new HorseState
        {
            Id = mine?.Id ?? Guid.Empty,
            Chosen = true,
            Gifts = gifts,
            Armor = mine?.Armor,
            ArmorStays = Stays(mine?.Armor),
            Where = down ? HorseWhereabouts.Downed
                : _busy.Contains(key) && horse.IsNone || pet.Transition is not PetTransition.None and not PetTransition.Reviving ? HorseWhereabouts.Changing
                : horse.IsNone ? HorseWhereabouts.Home
                : rider.IsNone ? HorseWhereabouts.Out : HorseWhereabouts.Ridden,
            Order = Defending?.Invoke(pet.Id) == true ? HorseOrder.Defend : pet.RequestedOrder switch { PetOrder.Stay when !host.WaitsOutside(pet.Id) => HorseOrder.Stay, PetOrder.Attack => HorseOrder.Defend, _ => HorseOrder.Follow },
            Name = record.Name,
            Livery = mine is { IsAway: true } ? mine.ShownCoat : coat,
            Health = InItsMeasure(rests ? 0 : horse.IsNone && !down ? most * ShareOf(pet, record) : pet.Health, gifts, coat),
            HealthMax = InItsMeasure(most, gifts, coat),
            Level = pet.Level,
            Position = position,
            Distance = position is { } at && host.PositionOf(player) is { } here ? here.DistanceTo(at) : null,
            Horse = horse,
            Rider = rider,
            CallReadyIn = CallReadyIn(key),
            RestsFor = down ? RestsFor(record.FellAt) : TimeSpan.Zero,
            GoesHome = pet.Transition == PetTransition.Dismissing,
            FightsLater = FightsLater(horse),
        };
    }

    private TimeSpan CallReadyIn(CharacterKey key)
    {
        if (!_called.TryGetValue(key, out var at)) return TimeSpan.Zero;
        var left = at + TimeSpan.FromSeconds(host.Rules.CallCooldownSeconds) - host.UtcNow;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    private TimeSpan RestsFor(DateTime? fellAt)
    {
        if (fellAt is not { } fell) return TimeSpan.Zero;
        var left = fell + TimeSpan.FromMinutes(host.Rules.RestMinutes) - host.UtcNow;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    private static double OwnShareOf(PetSnapshot pet) => pet.HealthMax > 0 ? Math.Clamp((double)pet.Health / pet.HealthMax, 0, 1) : 1;

    /// <summary>The horse's share of its health now: what it had when it went home, and what it got back there since.</summary>
    private double ShareOf(PetSnapshot pet, HorseRecord record) => Healed(record.Share ?? OwnShareOf(pet), record.HomeSince);

    private double Healed(double share, DateTime? homeSince)
    {
        if (homeSince is { } since) share += Math.Max(0, (host.UtcNow - since).TotalMinutes) * host.Rules.HealPerMinutePercent / 100;
        return Math.Clamp(share, 0, 1);
    }
}
