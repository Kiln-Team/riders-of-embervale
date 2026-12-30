// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What the tamed dragons ask the running game, besides what each flight does.</summary>
internal interface IOwnDragonsHost : IOwnRideHost
{
    /// <summary>Their horse goes home, if it is out.</summary>
    void SendsHorseHome(EntityId player);
    /// <summary>No sky over them that a dragon could come out of.</summary>
    bool UnderRoof(EntityId player);
    DateTime Now { get; }
    ulong Seed();
    /// <summary>The server's settings keep how big tamed dragons are (<see cref="HorseRules.DragonSize"/>), over a restart too.</summary>
    void KeepsSize(int percent);
    /// <summary>Puts her armour out of their bag onto her, or back (null): as a horse's (<see cref="HorseKeeper.DressDragon"/>).</summary>
    Task<StableReply> Dress(EntityId player, TamedDragon hers, string? armor);
    /// <summary>Armour of hers that is theirs again.</summary>
    /// <returns>Why it can't be given back now; nothing has changed then. Null: it is theirs.</returns>
    StableReply? Returns(EntityId player, string armor);
    /// <summary>Whether combat hurt events can be subscribed to for waiting dragons.</summary>
    bool CombatReady => false;
    /// <summary>Hears hits on and by owners of waiting dragons.</summary>
    IDisposable? SubscribeHurt(IReadOnlyList<EntityId> entities, Action<EntityHurtEvent> handler) => null;
}

/// <summary>
/// The tamed dragons: whose they are, and those that are out. A call brings one down to its owner, one that has just been tamed goes on with whoever tamed it, and an admin's command puts a player on
/// one in the air. How each of them goes is a flight of its own (<see cref="OwnRide"/>).
/// </summary>
internal sealed class OwnDragons(IOwnDragonsHost host)
{
    /// <summary>Seconds in which the rider's game has to answer.</summary>
    internal const double AnswersIn = 4;

    private sealed class One(EntityId who, string looks)
    {
        internal EntityId Who => who;
        internal string Looks => looks;
        internal Guid DragonId;
        internal bool Ready, Borrowed;
        internal double Waits;
        internal OwnRide? Ride;
    }

    private readonly List<One> _out = [];
    private IDisposable? _hurt;
    private HashSet<EntityId> _watched = [], _wanted = [];
    private double _sinceListen;
    private const double ListenEvery = 0.5;
    // Borrowed bodies have no save. A change of body must still not reset their cooldown.
    private readonly Dictionary<EntityId, OwnDiveLimits> _borrowed = [];
    private double _clock;

    private OwnDiveLimits BorrowedBy(EntityId player) =>
        _borrowed.TryGetValue(player, out var limits) ? limits : _borrowed[player] = new();

    private double UtcSeconds() => (host.Now - DateTime.UnixEpoch).TotalSeconds;

    /// <summary>A player set their tamed dragon free (her id is released from any roost).</summary>
    internal event Action<EntityId, Guid>? Freed;
    /// <summary>A player renamed their tamed dragon.</summary>
    internal event Action<EntityId, TamedDragon>? Renamed;
    /// <summary>Invoked right before a tamed dragon is summoned so any ambient roost body despawns first.</summary>
    internal Action<EntityId, Guid>? BeforeCall { get; set; }
    internal Func<EntityId, bool>? HorseCallPending { get; set; }

    // A departing dragon stops serving immediately but keeps her body until she flies out of sight.
    // The owner can disconnect or call her back during that interval.
    internal bool AwayFromRoost(Guid id) => _out.Exists(one => one.DragonId == id && one.Ride is { Over: false });

    /// <summary>Immediately removes an unmounted tamed dragon's out body when she runs away so no duplicate fleeing body exists.</summary>
    internal bool DropForRunaway(EntityId player, Guid dragonId)
    {
        if (Of(player) is not { Borrowed: false, Ride: { } ride } one) return true;
        if (one.DragonId != Guid.Empty && one.DragonId != dragonId) return false;
        if (!ride.CanLeaveAlone) return false;
        Drops(one);
        return true;
    }

    internal int Out => _out.Count;
    internal OwnRide? RideOf(EntityId player) => Of(player)?.Ride;
    /// <summary>The same, but only where it is the dragon they keep. A borrowed one is nothing that a call, her page or her freedom is about.</summary>
    private OwnRide? HersOf(EntityId player) => Of(player) is { Borrowed: false } one ? one.Ride : null;
    /// <summary>This player is on theirs, or about to be put there.</summary>
    internal bool Carries(EntityId player) => Of(player) is { } one && one.Ride is not { Carries: false };

    // -------------------------------------------------------------------------------------------------- an admin's, to try it out

    /// <param name="looks">One of <see cref="DragonBook.Names"/>; nothing for the colour of their own dragon, or the first where they have none.</param>
    /// <param name="borrowed">As the command has it: nothing of the ride is saved, neither their first night in the Stolen Night nor one of their first flights.
    /// False only where a test stands for a ride on their own.</param>
    internal StableReply Begin(EntityId player, string looks, bool borrowed = true)
    {
        if (string.IsNullOrWhiteSpace(looks)) looks = host.StallOf(player)?.Chosen?.Color ?? "";
        if (Color(ref looks) is { } none) return none;
        if (Carries(player)) return StableReply.No("own-dragon/out");
        // One that waits somewhere or flies off is no reason to wait.
        if (Of(player) is { } old) Drops(old);
        if (_out.Count >= OwnRules.MostOut) return StableReply.No("own-dragon/sky-full", OwnRules.MostOut);
        if (host.Refuses(player) is { } why) return why;
        if (host.PlaceOf(player) is null) return StableReply.No("horse/not-ready");
        _out.Add(new(player, looks) { Borrowed = borrowed });
        // Their game has to say when they want fire, so it is asked first.
        host.Tell(player, new OwnDragonView { Phase = OwnDragonShows.Asks });
        return StableReply.Done("own-dragon/comes");
    }

    /// <summary>One more dragon of theirs, out of nowhere.</summary>
    internal StableReply Give(EntityId player, string looks)
    {
        if (Color(ref looks) is { } none) return none;
        if (host.StallOf(player) is not { } stall) return StableReply.No("horse/not-ready");
        if (stall.IsUnread) return CantBeRead;
        if (stall.Full) return StableReply.No("own-dragon/full");
        stall.Take(looks, DragonGifts.Deal(host.Seed()), host.Now);
        return StableReply.Done("own-dragon/given");
    }

    /// <summary>How big the server's settings want them, times what they are made as, and as how big they were told so last.</summary>
    private float Size => Math.Clamp(host.Rules.DragonSize, OwnNumbers.SizeLeast, OwnNumbers.SizeMost) / 100f;
    private float _told = 1;

    /// <param name="percent">Of the size they are made in; nothing: only says it.</param>
    internal StableReply Resize(string percent)
    {
        percent = percent.Trim().TrimEnd('%', ' ');
        if (percent.Length > 0)
        {
            if (!int.TryParse(percent, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var wanted) || wanted is < OwnNumbers.SizeLeast or > OwnNumbers.SizeMost)
                return StableReply.No("own-dragon/sizes", OwnNumbers.SizeLeast, OwnNumbers.SizeMost);
            host.KeepsSize(wanted);
            Resizes();
        }
        return StableReply.Done("own-dragon/size", (int)MathF.Round(Size * 100));
    }

    /// <summary>All that are out change with the setting. One that has just been tamed out of the wild keeps the size she had there until then, or until she comes again.</summary>
    private void Resizes()
    {
        if (Size == _told) return;
        _told = Size;
        foreach (var one in _out)
            if (one.Ride is { } ride) ride.Size = _told;
    }

    /// <summary>Null: there is such a dragon, and this is its name.</summary>
    private static StableReply? Color(ref string looks)
    {
        looks = looks.Trim().ToLowerInvariant();
        if (looks.Length == 0) looks = DragonBook.Names[0];
        return DragonBook.Names.Contains(looks) ? null : StableReply.No("own-dragon/which", string.Join(", ", DragonBook.Names));
    }

    // -------------------------------------------------------------------------------------------------------------- whose she is

    private static StableReply CantBeRead => StableReply.No("own-dragon/unread");

    /// <summary>What somebody reads who asks for something of their dragon and has none: or there is one, and it can't be read.</summary>
    private static StableReply NoneIn(DragonStall? stall) => stall is { IsUnread: true } ? CantBeRead : StableReply.No("own-dragon/none");

    /// <summary>Why this player can't tame one: they have as many as they can, or what is saved of theirs can't be read, and a new one wouldn't be kept. Null: they can.</summary>
    internal StableReply? MayTame(EntityId player) => host.StallOf(player) switch
    {
        { IsUnread: true } => CantBeRead,
        { Full: true } => StableReply.No("own-dragon/full"),
        _ => null,
    };

    /// <summary>One that has just been tamed is theirs from now on, with them on her back.</summary>
    /// <param name="receives">Her body, and their view and pose, come over. False: they can't.</param>
    internal bool Takes(EntityId player, string looks, in DragonHandover her, Func<bool> receives)
    {
        if (Carries(player) || MayTame(player) is not null || host.PlaceOf(player) is not { } place || !receives()) return false;
        // One of theirs that still flies off is no reason to give this one away.
        if (Of(player) is { } old) Drops(old);
        var dragon = host.StallOf(player)?.Take(looks, DragonGifts.Deal(host.Seed()), host.Now);
        if (dragon is null) host.Say($"nobody knows whose dragon that is: {player} flies her, and she isn't kept");
        _out.Add(new(player, looks) { DragonId = dragon?.Id ?? Guid.Empty, Ready = true, Ride = OwnRide.GoesOn(host, player, looks, place.At, her,
            diveLimits: dragon is null ? BorrowedBy(player) : dragon.Dives ??= new(), diveClock: UtcSeconds,
            care: dragon is null ? null : () => CareRecord.FactorsOf(dragon.Care, host.Rules.Care),
            careSnap: dragon is null ? null : () => CareRecord.SnapshotOf(dragon.Care)) });
        host.SendsHorseHome(player);
        return true;
    }

    /// <summary>She is nobody's any more.</summary>
    internal StableReply Free(EntityId player)
    {
        if (host.StallOf(player) is not { Chosen: { } dragon } stall) return NoneIn(host.StallOf(player));
        if (Carries(player)) return StableReply.No("own-dragon/get-off-first");
        // First her armour: she would take it with her.
        if (dragon.Armor is { } armor && host.Returns(player, armor) is { } no) return no;
        stall.Free(dragon.Id);
        Freed?.Invoke(player, dragon.Id);
        if (HersOf(player) is { Serves: true } ride) ride.Stop();
        return StableReply.Done("own-dragon/free");
    }

    // ------------------------------------------------------------------------------------------------------- in the stable window

    /// <summary>Their dragon as the stable window shows her; null: they have none this version knows. One that can't be read has a card that says so.</summary>
    internal DragonCard? CardOf(EntityId player)
    {
        if (host.StallOf(player) is not { Chosen: { } dragon } stall)
            return host.StallOf(player) is { IsUnread: true } lost ? new() { Id = lost.UnreadId, Color = Unread.One, Where = HorseWhereabouts.Home } : null;
        var care = CareRecord.SnapshotOf(dragon.Care);
        return new()
        {
            Id = dragon.Id,
            Color = dragon.Color,
            Name = dragon.Name ?? "",
            Armor = dragon.Armor ?? "",
            Calls = stall.Calls,
            Where = Carries(player) ? HorseWhereabouts.Ridden : HersOf(player) is { Serves: true } ? HorseWhereabouts.Out : HorseWhereabouts.Home,
            Beside = IsBeside(player),
            Distance = host.PlaceOf(player) is { } place && HersOf(player)?.FarFrom(place.At) is { } far ? (float)far : -1,
            Food = HorseHudMessage.Pack(care.Food),
            Water = HorseHudMessage.Pack(care.Water),
            Rest = HorseHudMessage.Pack(care.Rest),
            HomePlace = dragon.HomePlace ?? Guid.Empty,
            RanAway = dragon.Care?.HasRunAway == true,
        };
    }

    private static StableReply RanAway(TamedDragon dragon) =>
        StableReply.No("care/is-ran-away", TextKey.MountName(dragon.Name, isDragon: true));

    /// <summary>Why the first button on her page, "Call" or beside her "Get on", would do nothing now. Null: it does its thing.</summary>
    internal StableReply? WhyNot(EntityId player) =>
        host.StallOf(player) is { IsUnread: true } ? CantBeRead
        : host.StallOf(player)?.Chosen is { Care.HasRunAway: true } ran ? RanAway(ran)
        : Carries(player) ? StableReply.No("own-dragon/get-off-first")
        : host.PlaceOf(player) is not { } place ? StableReply.No("horse/not-ready")
        : !IsBeside(player) ? StaysAway(player)
        : HersOf(player)?.WaitsFrom(place.At) > OwnNumbers.GetsOnFrom ? StableReply.No("own-dragon/closer") : host.Refuses(player) ?? HersOf(player)?.NoWayUp;

    /// <summary>Something that the window asks of her. It says which one it means: where she isn't theirs any more, nothing happens.</summary>
    internal StableReply Asked(EntityId player, Guid dragon, KitAsk what, string text = "") =>
        host.StallOf(player) is not { Chosen: { } hers } || hers.Id != dragon ? NoneIn(host.StallOf(player)) : what switch
        {
            KitAsk.DragonCall => Call(player),
            KitAsk.DragonMount => GetsOn(player),
            KitAsk.DragonHome => Home(player),
            KitAsk.DragonName => Named(player, hers, text),
            KitAsk.DragonFree => Free(player),
            _ => default,
        };

    /// <summary>As with the prompt on her: she lies down for them if she doesn't yet, and they climb on.</summary>
    private StableReply GetsOn(EntityId player)
    {
        if (Carries(player)) return StableReply.No("own-dragon/get-off-first");
        // Since their window was drawn she may have flown home, or up.
        if (HersOf(player) is not { Serves: true } ride) return StableReply.No("own-dragon/not-out");
        if (!IsBeside(player)) return StableReply.No("own-dragon/closer");
        if (WhyNot(player) is { } why) return why;
        ride.Taken(player);
        return StableReply.Done("");
    }

    /// <summary>By the same rules as a horse (<see cref="HorseKeeper.CleanName"/>).</summary>
    private StableReply Named(EntityId player, TamedDragon hers, string name)
    {
        hers.Name = HorseKeeper.CleanName(name);
        Renamed?.Invoke(player, hers);
        return hers.Name is { } given ? StableReply.Done("own-dragon/named", given) : StableReply.Done("own-dragon/unnamed");
    }

    // ------------------------------------------------------------------------------------------------------------- her armour

    /// <summary>Puts her armour on her or takes it off (null), where the horses' is. Not while they are on her.</summary>
    internal Task<StableReply> Dress(EntityId player, Guid dragon, string? armor)
    {
        if (host.StallOf(player) is not { Chosen: { } hers } || hers.Id != dragon) return Task.FromResult(NoneIn(host.StallOf(player)));
        if (hers.Care?.HasRunAway == true) return Task.FromResult(RanAway(hers));
        return Carries(player) ? Task.FromResult(StableReply.No("own-dragon/get-off-first")) : host.Dress(player, hers, armor);
    }

    // ----------------------------------------------------------------------------------------------------------------- called

    /// <summary>The one they keep waits right beside them.</summary>
    internal bool IsBeside(EntityId player) => host.PlaceOf(player) is { } place && HersOf(player)?.WaitsFrom(place.At) <= OwnNumbers.ComesFrom;

    /// <summary>Why she can't come to where they stand. Null: she can.</summary>
    private StableReply? StaysAway(EntityId player) =>
        host.Refuses(player) is { } why ? why
        : host.UnderRoof(player) ? StableReply.No("own-dragon/no-sky")
        : Of(player) is null && _out.Count >= OwnRules.MostOut ? StableReply.No("own-dragon/sky-full", OwnRules.MostOut) : null;

    /// <summary>The stable window or a command: she comes to where they stand.</summary>
    internal StableReply Call(EntityId player)
    {
        if (HorseCallPending?.Invoke(player) == true) return StableReply.No("any:horse/busy");
        if (host.StallOf(player) is not { } stall) return StableReply.No("horse/not-ready");
        if (stall.Chosen is not { } dragon) return NoneIn(stall);
        if (dragon.Care?.HasRunAway == true) return RanAway(dragon);
        if (Carries(player)) return StableReply.No("own-dragon/get-off-first");
        if (IsBeside(player)) return StableReply.Done("own-dragon/here");
        if (host.PlaceOf(player) is not { } place) return StableReply.No("horse/not-ready");
        if (StaysAway(player) is { } why) return why;
        // A borrowed one that still waits somewhere makes room for theirs: it would come in her place, and nothing of the ride would be saved.
        if (Of(player) is not { Borrowed: false, Ride: { } ride } one || !ride.ComesAgain())
        {
            if (Of(player) is { } old) Drops(old);
            BeforeCall?.Invoke(player, dragon.Id);
            ApplyHomeNoPlace(dragon);
            _out.Add(one = new(player, dragon.Color) { DragonId = dragon.Id, Ride = new OwnRide(host, player, dragon.Color, place.At, place.Yaw, called: true, diveLimits: dragon.Dives ??= new(), diveClock: UtcSeconds,
                care: () => CareRecord.FactorsOf(dragon.Care, host.Rules.Care),
                careSnap: () => CareRecord.SnapshotOf(dragon.Care)) { Size = Size } });
        }
        stall.Calls = true;
        host.SendsHorseHome(player);
        // Before they get on their game has to say that it can do its part.
        if (!one.Ready) host.Tell(player, new OwnDragonView { Phase = OwnDragonShows.Asks });
        return StableReply.Done("own-dragon/coming");
    }

    /// <summary>Early validation before waking a roost dragon to be mounted right at her nest; null when mounting is allowed.</summary>
    internal StableReply? CanMountFromRoost(EntityId player, Guid dragonId, EntityId body)
    {
        if (HorseCallPending?.Invoke(player) == true) return StableReply.No("any:horse/busy");
        if (host.StallOf(player) is not { } stall) return StableReply.No("horse/not-ready");
        if (stall.Chosen is not { } dragon || dragon.Id != dragonId) return NoneIn(stall);
        if (dragon.Care?.HasRunAway == true) return RanAway(dragon);
        if (Carries(player)) return StableReply.No("own-dragon/get-off-first");
        if (host.Refuses(player) is { } why) return why;
        if (Of(player) is null && _out.Count >= OwnRules.MostOut) return StableReply.No("own-dragon/sky-full", OwnRules.MostOut);
        if (!body.IsNone && !host.Reaches(body, player)) return StableReply.No("own-dragon/neck");
        return null;
    }

    /// <summary>
    /// Takes over a roost dragon's living body right where she stands without despawning or swapping it, puts her armor on,
    /// sends any out horse home, and seats her owner straight on her back so she can walk or take off from the nest.
    /// </summary>
    internal StableReply MountFromRoost(EntityId player, Guid dragonId, EntityId body, WorldPosition at, double yaw, string? shownArmor, Func<bool> detachHome)
    {
        if (CanMountFromRoost(player, dragonId, body) is { } why) return why;
        var stall = host.StallOf(player)!;
        var dragon = stall.Chosen!;
        if (!detachHome()) return StableReply.No("horse/not-ready");
        if (Of(player) is { } old) Drops(old);
        var ride = OwnRide.FromRoost(host, player, dragon.Color, body, at, yaw, Size, shownArmor,
            diveLimits: dragon.Dives ??= new(), diveClock: UtcSeconds,
            care: () => CareRecord.FactorsOf(dragon.Care, host.Rules.Care),
            careSnap: () => CareRecord.SnapshotOf(dragon.Care));
        var one = new One(player, dragon.Color) { DragonId = dragon.Id, Ride = ride };
        _out.Add(one);
        stall.Calls = true;
        host.SendsHorseHome(player);
        host.Tell(player, new OwnDragonView { Phase = OwnDragonShows.Asks });
        return StableReply.Done("");
    }

    /// <summary>Their horse is called: from now on the stable window opens on that again, and a dragon that waits flies home.</summary>
    internal void HorseCalled(EntityId player)
    {
        if (Carries(player)) return;
        if (host.StallOf(player) is { Calls: true } stall) stall.Calls = false;
        if (RideOf(player) is { Serves: true, Carries: false }) Home(player);
    }

    /// <summary>She flies home.</summary>
    internal StableReply Home(EntityId player)
    {
        if (RideOf(player) is not { Serves: true } ride) return StableReply.No("own-dragon/not-out");
        if (ride.Carries) return StableReply.No("own-dragon/get-off-first");
        ride.Stop();
        if (HersOf(player) is not null && host.StallOf(player)?.Chosen is { } dragon) ApplyHomeNoPlace(dragon);
        return StableReply.Done("own-dragon/home");
    }

    private void ApplyHomeNoPlace(TamedDragon dragon)
    {
        if (dragon is not { HomePlace: null, Care: { HasRunAway: false } care } || !host.Rules.MountsNeedCare) return;
        var needs = care.ToNeeds();
        needs.ApplyHomeNoPlace(host.Rules.Care);
        care.Apply(needs);
    }

    // ------------------------------------------------------------------------------------------------------------------- a step

    /// <summary>A word of a player's game.</summary>
    internal void Hear(EntityId player, OwnDragonWord word)
    {
        if (Of(player) is not { } one) return;
        if (word.Word == OwnWord.Ready) one.Ready = true;
        else one.Ride?.Hear(word.Word);
    }

    /// <summary>One of the four mount-move keys pressed while riding their own dragon.</summary>
    internal void AsksMove(EntityId player, int slot) => RideOf(player)?.AsksMove(slot);

    /// <summary>This player's flies off. Again: it is gone at once.</summary>
    /// <returns>Null: they have none out.</returns>
    internal StableReply? Stop(EntityId player)
    {
        if (Of(player) is not { } one) return null;
        if (one.Ride is { } ride) ride.Stop();
        else Gives(one, default);
        return StableReply.Done("own-dragon/leaves");
    }

    /// <summary>Orders a waiting dragon to stay out of fights or defend again. Null when no waiting dragon is out.</summary>
    internal StableReply? Order(EntityId player, bool stay)
    {
        if (RideOf(player) is not { Serves: true, Carries: false } ride) return null;
        ride.OrderBeside(stay);
        var name = TextKey.MountName(host.StallOf(player)?.Chosen?.Name, isDragon: true);
        if (stay) return StableReply.Done("horse/stays", name);
        return StableReply.Done(host.Rules.HorseDefendsOwner && host.CombatReady ? "own-dragon/guards" : "own-dragon/guard-off", name);
    }

    /// <summary>One hit seen by the server: alerts any waiting dragon whose owner was hurt or struck a foe.</summary>
    internal void Seen(EntityId target, EntityId attacker, int amount, bool healing)
    {
        if (healing || amount <= 0) return;
        foreach (var one in _out)
        {
            if (one.Ride is not { Phase: OwnPhase.Waits } ride) continue;
            if (target == one.Who) ride.HeardHit(attacker, hurtOwner: true);
            else if (attacker == one.Who) ride.HeardHit(target, hurtOwner: false);
        }
    }

    /// <summary>The server stops, or the mod goes.</summary>
    internal void Reset()
    {
        _hurt?.Dispose();
        (_hurt, _watched, _sinceListen) = (null, [], 0);
        foreach (var one in _out.ToArray())
        {
            if (one.Ride is { } ride) ride.Reset();
            else host.Tell(one.Who, OwnDragonView.Nothing);
        }
        _out.Clear();
        _borrowed.Clear();
        _clock = 0;
    }

    internal void Tick(double seconds)
    {
        _clock += seconds;
        Resizes();
        for (var i = _out.Count - 1; i >= 0; i--) Tick(_out[i], seconds);
        _sinceListen += seconds;
        if (_sinceListen >= ListenEvery)
        {
            _sinceListen = 0;
            Listen();
        }
    }

    private void Listen()
    {
        var wanted = _wanted;
        wanted.Clear();
        if (host.CombatReady)
            foreach (var one in _out)
                if (one.Ride is { Phase: OwnPhase.Waits }) wanted.Add(one.Who);
        if (wanted.SetEquals(_watched)) return;
        try
        {
            var next = wanted.Count == 0 ? null : host.SubscribeHurt([.. wanted], OnHurt);
            _hurt?.Dispose();
            (_hurt, _watched, _wanted) = (next, wanted, _watched);
        }
        catch (KilnUnavailableException e) { host.Say($"tamed dragons can't hear hits now: {e.Message}"); }
    }

    private void OnHurt(EntityHurtEvent e)
    {
        if (e.Canceled) return;
        try { Seen(e.Target, Foes.Attacker(e), e.Amount, (e.Flags & HitFlags.Healing) != 0); }
        catch (Exception x) when (x is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            host.Say($"A dragon could not check the hit: {x.Message}");
        }
    }

    private void Tick(One one, double seconds)
    {
        if (one.Ride is { } ride)
        {
            var served = ride.Serves;
            ride.Tick(seconds);
            if (served && !ride.Serves && Says(ride.End) is { } line) host.Answer(one.Who, line);
            if (ride.Over) _out.Remove(one);
            return;
        }
        one.Waits += seconds;
        if (host.PlaceOf(one.Who) is not { } place) _out.Remove(one);
        else if (!one.Ready)
        {
            if (one.Waits > AnswersIn) Gives(one, StableReply.No("dragon-ride/needs-mod"));
        }
        else if (host.Refuses(one.Who) is { } why) Gives(one, why);
        else one.Ride = new OwnRide(host, one.Who, one.Looks, place.At, place.Yaw, diveLimits: BorrowedBy(one.Who), diveClock: () => _clock) { Size = Size, Borrowed = one.Borrowed };
    }

    private void Gives(One one, StableReply why)
    {
        _out.Remove(one);
        host.Tell(one.Who, OwnDragonView.Nothing);
        if (why.Key is { Length: > 0 }) host.Answer(one.Who, why);
    }

    private void Drops(One one)
    {
        one.Ride?.Reset();
        _out.Remove(one);
    }

    private One? Of(EntityId player) => _out.Find(o => o.Who == player);

    private static StableReply? Says(OwnEnd how) => how switch
    {
        OwnEnd.NeverCame => StableReply.No("dragon-ride/none-came"),
        OwnEnd.NeverSat => StableReply.No("dragon-ride/no-seat"),
        OwnEnd.NoRoom => StableReply.No("own-dragon/gave-up"),
        OwnEnd.Alone => StableReply.Done("own-dragon/flies-home"),
        _ => null,
    };
}
