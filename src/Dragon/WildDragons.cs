// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A dragon's body, as the game has it now.</summary>
/// <param name="OverGround">Metres of air below its feet, when known.</param>
/// <param name="Health">Of its full health, 0 to 1.</param>
/// <param name="Awake">It can be steered in this step.</param>
internal readonly record struct DragonBody(WorldPosition Feet, Quaternion Attitude, float? OverGround, double Health, bool Awake)
{
    /// <summary>Something else than <see cref="DragonMind"/> killed it: an admin, another mod.</summary>
    internal bool Dead { get; init; }
    /// <summary>What it touched in the air, as the engine told it last; the same one again until it touches something anew.</summary>
    internal AirMet? Met { get; init; }
    /// <summary>The thing that was, if it is one; none for the ground, a wall and whatever lives.</summary>
    internal EntityId Against { get; init; }
}

/// <summary>The ground a jet burns, in the world.</summary>
/// <param name="Lasts">Seconds the jet runs along it.</param>
internal readonly record struct DragonStrip(WorldPosition From, WorldPosition To, double Lasts);

/// <summary>What the wild dragons ask the running game (<see cref="LiveDragons"/>).</summary>
internal interface IDragonsHost
{
    DragonRules Rules { get; }
    /// <summary>Null as long as there are no dragons here: no world yet, or something they need is missing.</summary>
    DragonBook? Book { get; }
    ulong Seed();

    IReadOnlyList<DragonWatcher> Watchers();
    /// <summary>Where a character's player is.</summary>
    (EntityId Entity, WorldPosition At)? Find(string character);
    /// <summary>Everybody in the game, their places in metres from <paramref name="from"/>.</summary>
    IReadOnlyList<DragonVisitor> Players(WorldPosition from);
    /// <summary>The shroud's creatures about a place, measured from <paramref name="from"/> too.</summary>
    IReadOnlyList<DragonCreature> Creatures(WorldPosition from, WorldPosition middle, double within);
    double? Ground(WorldPosition place);
    /// <summary>Nothing solid between two places. Null: nobody can tell in this step.</summary>
    bool? Clear(WorldPosition from, WorldPosition to);
    /// <summary>What the last look that wasn't free ended at, for the log.</summary>
    string Between { get; }
    string NameOf(EntityId entity);

    /// <returns>None: the game made no body.</returns>
    Task<EntityId> Make(string name, WorldPosition feet, double yawDegrees);
    /// <summary>Null: it is gone.</summary>
    DragonBody? Look(EntityId body);
    /// <summary>Gives it its level and its health, which takes the game a few steps.</summary>
    /// <param name="vukahs">Its full health: so many times that of a Vukah of its level.</param>
    /// <returns>Its full health once it has it.</returns>
    int? Strengthen(EntityId body, int level, double vukahs, double share);
    /// <returns>Whether the game took the order.</returns>
    bool Fly(EntityId body, in DragonOrder order);
    void Show(EntityId body, in DragonStep step);
    void Happens(EntityId body, DragonMoment what, WorldPosition mouth, DragonStrip? strip);
    /// <summary>The ground has burnt out.</summary>
    void BurntOut();
    void Harm(EntityId body, in DragonBurn burn);
    /// <summary>It is dead for everybody from now on, though its body still falls and lies there, alive for the game: nobody can hurt it any more or fights it, and whoever hurt it gets their experience.</summary>
    /// <param name="vukahs">Its full health was so many times that of a Vukah.</param>
    void Beaten(EntityId body, IReadOnlyCollection<EntityId> by, double vukahs);
    void Remove(EntityId body);
    /// <summary>It is somebody else's from now on: nothing of ours holds on to it, and it stays where it is.</summary>
    void LetGo(EntityId body);
    /// <summary>No blow reaches it, or they do again.</summary>
    void Shield(EntityId body, bool on);
    /// <summary>Sets its health, 0 to 1.</summary>
    void Heal(EntityId body, double share);
    /// <summary>It is steered by somebody else's right, or by our own again.</summary>
    void Steers(EntityId body, ControlLeaseId? lease);
    /// <summary>Somebody sits on it, or nobody does any more.</summary>
    void Sits(EntityId body, bool on);
    /// <summary>What one leaves, drawn anew each time.</summary>
    IReadOnlyList<(string Item, int Count)> Loot();
    /// <returns>The thing that lies there; none: it didn't come.</returns>
    Task<EntityId> Drop(string item, int count, WorldPosition at);
    /// <summary>Whether a thing that was dropped is still there, and it is taken away again.</summary>
    bool There(EntityId thing);
    void TakeBack(EntityId thing);
    /// <summary>A line in the log.</summary>
    void Say(string line);
}

/// <summary>
/// The wild dragons of a world: who is visited when (<see cref="DragonDue"/>), the one that is there (<see cref="DragonMind"/>) and its body. Everything on the
/// server's tick thread. What each of them is and has is in the world's record all the time, so nothing gets lost when the server stops in the middle of a visit.
/// </summary>
internal sealed class WildDragons(IDragonsHost host)
{
    /// <summary>Seconds a body may take to be there and to be steered, and to take an order again.</summary>
    private const double ComesMost = 20, RefusesMost = 5;
    /// <summary>One that is told to fly and doesn't get so far in so many seconds hangs in the air: the game has stopped it.</summary>
    private const double HangsFor = 4, HangsWithin = 5;

    private sealed class Visit(IDragonsHost host, DragonCall call, WorldPosition from) : IDragonHost
    {
        internal string Name => call.Name;
        internal string Character => call.Character;
        /// <summary>Every place of the visit is measured from here.</summary>
        internal WorldPosition From => from;
        internal required DragonErrand Errand;
        internal DragonMind Mind = null!;
        internal Task<EntityId> Making = null!;
        internal EntityId Body;
        internal (int Level, double Vukahs) Strength;
        /// <summary>For how many hunters that is; 0: not by their number.</summary>
        internal int MadeFor;
        /// <summary>What beating it is worth, as a multiple of a Vukah: one that is made for a fight of four has many times the health, but isn't worth many times as much.</summary>
        internal double Worth;
        internal bool Strong, Woke, Sent;
        /// <summary>It is dead in the record, and what is left of the visit is its body; and that lies still.</summary>
        internal bool Dead, Rests;
        internal double Clock, Waits, Refused, Health = call.Health;
        /// <summary>The point it turns about.</summary>
        internal Vector3 At;
        internal DragonMood Said = DragonMood.Comes;
        internal DragonGaveUp SaidGaveUp;
        /// <summary>The nearest it came to its prey on this dive.</summary>
        internal double Nearest = double.MaxValue;
        internal Vector3 WasAt;
        internal double WasThere;
        internal bool Burns;

        public IReadOnlyList<DragonCreature> Creatures(Vector3 middle, double within) => host.Creatures(from, Place(middle), within);
        public float? Ground(Vector3 place) => host.Ground(Place(place)) is { } ground ? (float)(ground - from.Y) : null;
        public bool? Clear(Vector3 a, Vector3 b) => host.Clear(Place(a), Place(b));
        internal WorldPosition Place(Vector3 at) => new(from.X + at.X, from.Y + at.Y, from.Z + at.Z);
        internal Vector3 Off(WorldPosition at) => new((float)(at.X - from.X), (float)(at.Y - from.Y), (float)(at.Z - from.Z));
        internal Flat Here => Flat.Of(Place(At));
    }

    private readonly List<Task<EntityId>> _late = [];
    private DragonBook? _book;
    private DragonDue? _due;
    private DragonHoard? _hoard;
    private Visit? _visit;
    private DragonLoan? _loan;
    private double _since;

    /// <summary>Whether one is with somebody, and its body.</summary>
    internal bool Flies => _visit is not null;
    /// <summary>The one that is there may still be lent (<see cref="Lend"/>), now or as soon as it is awake: it isn't beaten.</summary>
    internal bool Lives => _visit is { Dead: false, Mind: { End: null, Mood: not (DragonMood.Falls or DragonMood.Lies) } };
    internal EntityId Body => _visit?.Body ?? EntityId.None;
    internal DragonMind? Mind => _visit?.Mind;

    internal void Tick(double seconds)
    {
        _late.RemoveAll(making =>
        {
            if (making is { IsCompletedSuccessfully: true, Result: { IsNone: false } body }) host.Remove(body);
            return making.IsCompleted;
        });
        if (host.Book is not { } book)
        {
            Lose("the world is gone");
            return;
        }
        if (_due is null || !ReferenceEquals(book, _book)) (_book, _due, _hoard) = (book, new(book, () => host.Rules), new(host, book));
        _since += seconds;
        if (_since >= 1)
        {
            if (_visit is { Body.IsNone: false } one)
            {
                _due.Keep(one.Here, one.Health);
                _hoard!.Move(one.Place(one.At));
            }
            var watchers = host.Watchers();
            _hoard!.Step(_since, watchers);
            var call = _due.Step(_since, watchers);
            _since = 0;
            if (call is not null) Begin(call, default);
        }
        if (_visit is { } visit) Step(visit, seconds);
    }

    /// <summary>The server stops, or the mod goes. How the one in the air is stays in the record, and what dead ones left; their bodies never were in a save.</summary>
    internal void Reset()
    {
        try { Lose("the server stops"); }
        finally
        {
            var hoard = _hoard;
            (_book, _due, _hoard, _since) = (null, null, null, 0);
            hoard?.Reset();
        }
    }

    // -------------------------------------------------------------------------------------------------- an admin calls one

    /// <summary>Why none can be called for this now; null: one can.</summary>
    internal StableReply? CantCall(DragonVisit what) =>
        host.Book is null || _due is null ? StableReply.No("admin/dragon-none")
        : _visit is not { } there ? null
        : _loan is not null ? StableReply.No("admin/dragon-ridden")
        : !there.Dead && (what != DragonVisit.Look || there.Errand.For != DragonVisit.Look) ? StableReply.No("admin/dragon-there") : null;

    /// <summary>A visit that begins now.</summary>
    internal StableReply Call(EntityId player, DragonErrand errand)
    {
        if (CantCall(errand.For) is { } not) return not;
        var due = _due!;
        // One that is only looked at makes room for the next height, and a dead one for the next dragon.
        if (_visit is { } there) Finish(there, there.Dead ? "another one was called" : "another height was asked for");
        // The names of characters are what the book goes by.
        foreach (var watcher in host.Watchers())
        {
            if (host.Find(watcher.Character) is not { } found || found.Entity != player) continue;
            var players = host.Players(found.At);
            if (errand.For == DragonVisit.Player)
                foreach (var one in players)
                    if (one.Entity == player && DragonPrey.Why(one, host.Rules) is not DragonSpares.No and var why) return StableReply.No(WhyKeys[why], host.Rules.FromLevel, host.Rules.FromFirstSpawn, Math.Round(DragonNumbers.HealthyFrom * 100));
            if (errand.For == DragonVisit.Shroud && DragonPrey.Among(host.Creatures(found.At, found.At, DragonNumbers.PreyWithin), players, default, perhaps: true) is null)
                return StableReply.No("admin/dragon-no-prey", DragonNumbers.PreyWithin, DragonNumbers.FromPlayers);
            if (due.Fetch(watcher.Character, watcher.At) is not { } call) return StableReply.No("admin/dragon-there");
            Begin(call, errand with { Who = player });
            return errand.For switch
            {
                DragonVisit.Player => StableReply.Done("admin/dragon-hunts-you"),
                DragonVisit.Look => StableReply.Done("admin/dragon-stands", errand.Height, DragonNumbers.Radius),
                _ => StableReply.Done("admin/dragon-comes"),
            };
        }
        return StableReply.No("horse/not-ready");
    }

    internal static readonly IReadOnlyDictionary<DragonSpares, string> WhyKeys = new Dictionary<DragonSpares, string>
    {
        [DragonSpares.Setting] = "admin/dragon-not-setting", [DragonSpares.LowLevel] = "admin/dragon-not-level", [DragonSpares.FirstSpawn] = "admin/dragon-not-spawn",
        [DragonSpares.AtBase] = "admin/dragon-not-base", [DragonSpares.Roof] = "admin/dragon-not-roof", [DragonSpares.Flies] = "admin/dragon-not-flying",
        [DragonSpares.Hurt] = "admin/dragon-not-hurt",
    };

    /// <summary>Sends the one that is there away; a second time takes it away at once.</summary>
    internal StableReply SendAway()
    {
        if (_visit is not { } visit) return StableReply.No("admin/dragon-not-there");
        if (_loan is not null) return StableReply.No("admin/dragon-ridden");
        if (visit.Mind.Mood is DragonMood.Leaves or DragonMood.Falls or DragonMood.Lies || visit.Body.IsNone || visit.Sent)
        {
            Finish(visit, "taken away by command");
            return StableReply.Done("admin/dragon-gone");
        }
        visit.Sent = true;
        visit.Mind.Send();
        Tell(visit, "is sent away by command");
        return StableReply.Done("admin/dragon-leaves");
    }

    /// <summary>The one that is there gets a blow from this player that takes all it has left: it falls, is dead and leaves its things, as in any fight.</summary>
    internal StableReply Kill(EntityId player)
    {
        if (_visit is not { Strong: true, Dead: false } visit || visit.Mind.Mood is DragonMood.Falls or DragonMood.Lies) return StableReply.No("admin/dragon-not-there");
        if (_loan is not null) return StableReply.No("admin/dragon-ridden");
        Tell(visit, "gets its last blow by command");
        Hit(visit.Body, player, 1);
        return StableReply.Done("admin/dragon-falls");
    }

    /// <summary>Whether a wild one comes to anybody without being called.</summary>
    internal bool ComesByItself => host.Rules.Amount != WildDragonsAmount.Off;

    /// <summary>What the world knows of its dragons and of one player.</summary>
    internal IReadOnlyList<StableReply> Where(EntityId player)
    {
        if (host.Book is not { } book || _due is null) return [StableReply.No("admin/dragon-none")];
        List<StableReply> lines = [];
        var watcher = host.Watchers().FirstOrDefault(w => host.Find(w.Character) is { } found && found.Entity == player);
        foreach (var name in DragonBook.Names)
        {
            var dragon = book.Dragon(name);
            var health = Math.Round(dragon.Health * 100);
            lines.Add(!book.Alive(name) ? StableReply.Done("admin/dragon-dead", name.ToUpperInvariant(), One(dragon.DeadUntil - book.Hours))
                : _visit?.Name == name ? StableReply.Done("admin/dragon-here", name.ToUpperInvariant(), health)
                : StableReply.Done("admin/dragon-away", name.ToUpperInvariant(), health, Math.Round(watcher.At.To(new(dragon.X, dragon.Z)) / 100) / 10));
        }
        if (host.Rules.Amount == WildDragonsAmount.Off) lines.Add(StableReply.Done("admin/dragon-off"));
        else if (watcher.Character is { } character)
            lines.Add(StableReply.Done(watcher.InCountry ? "admin/dragon-wait-here" : "admin/dragon-wait-not-here", One(book.Met(character).Waited), One(book.Met(character).Waited - book.Over(character, host.Rules.Amount))));
        return lines;
        static double One(double hours) => double.IsFinite(hours) ? Math.Round(hours, 1) : 0;
    }

    // ------------------------------------------------------------------------------------------------ in somebody else's hands

    /// <summary>The one that is there goes by somebody else's orders from now on.</summary>
    /// <param name="why">For the log.</param>
    /// <returns>Null: none is there, it isn't steered yet, it is dead or falls, or somebody has it already.</returns>
    internal DragonLoan? Lend(string why)
    {
        if (_loan is not null || _visit is not { Woke: true, Dead: false, Mind: { End: null, Mood: not (DragonMood.Falls or DragonMood.Lies) } } visit || host.Look(visit.Body) is not { Dead: false } body) return null;
        if (visit.Mind.Breathes) host.Happens(visit.Body, DragonMoment.StopsBreathing, visit.Place(visit.At + Vector3.Transform(DragonNumbers.Mouth, body.Attitude)), null);
        if (visit.Burns) host.BurntOut();
        visit.Burns = false;
        host.Shield(visit.Body, true);
        DragonLoan loan = null!;
        Tell(visit, $"goes by somebody else's orders from now on: {why}; it has {visit.Health * 100:0} % of its health");
        loan = _loan = new(host, visit.Name, visit.Body, visit.Strength.Level, visit.Health, how =>
        {
            if (how == DragonLoanEnd.Back) Back(visit, "given back");
            else
            {
                // Whoever keeps its body gets it safe from every blow.
                loan.Takes = null;
                _due!.Tamed();
                Finish(visit, "it is somebody's now", keepBody: how == DragonLoanEnd.GoneWithBody);
            }
        }, (by, how) => Killed(visit, by, how)) { MadeFor = visit.MadeFor };
        _loan.Step(0, body);
        return _loan;
    }

    /// <summary>Dead in somebody else's hands. In the next step the record has it, as with one that is beaten in the air.</summary>
    private bool Killed(Visit visit, IReadOnlyCollection<EntityId> by, DragonDeath? how)
    {
        if (_loan is not { } loan || !host.Rules.CanBeBeaten) return false;
        var (over, attitude) = loan.Now is { } now ? (now.OverGround, now.Attitude) : (null, Quaternion.Identity);
        (loan.Rider, loan.Ridden) = (null, false);
        (_loan, visit.Refused, visit.Waits) = (null, 0, 0);
        loan.Close();
        visit.Mind.Dies(over, loan.Last?.Velocity ?? default, attitude, by, how, visit.At);
        if (visit.Mind.Stays is { } stays) host.Fly(visit.Body, stays);
        Tell(visit, $"is killed in somebody else's hands, by {(by.Count == 0 ? "nobody" : string.Join(", ", by.Select(host.NameOf)))}");
        return true;
    }

    /// <summary>One step of somebody else's dragon: where it is and how it is goes into the record, nothing else is done.</summary>
    private void Lent(Visit visit, DragonLoan loan, double seconds, in DragonBody body)
    {
        (visit.WasAt, visit.WasThere, visit.Refused, visit.Waits, visit.Health) = (visit.At, visit.Clock, 0, 0, loan.Health);
        loan.Step(seconds, body);
        if (loan.Silent > DragonLoan.SilentMost) Back(visit, $"no order came for {DragonLoan.SilentMost:0} s");
    }

    private void Back(Visit visit, string why)
    {
        if (_loan is not { } loan) return;
        // In the air it doesn't die, whoever had it.
        visit.Health = Math.Max(loan.Health, DragonNumbers.HeldAt);
        var (over, attitude) = loan.Now is { } now ? (now.OverGround, now.Attitude) : (null, Quaternion.Identity);
        var last = loan.Last ?? new(Vector3.Transform(Vector3.UnitZ, attitude) * DragonFlight.Cruise, attitude, 0, 0);
        (loan.Rider, loan.Ridden) = (null, false);
        (_loan, visit.Refused, visit.Waits) = (null, 0, 0);
        loan.Close();
        host.Heal(visit.Body, visit.Health);
        host.Shield(visit.Body, false);
        visit.Mind.Free(visit.At, over, last.Velocity, last.Attitude, visit.Health);
        Tell(visit, $"is free again: {why}; it has {visit.Health * 100:0} % of its health");
    }

    // --------------------------------------------------------------------------------------------------------- the visit

    private void Begin(DragonCall call, DragonErrand errand)
    {
        if (host.Find(call.Character) is not { } who)
        {
            // They left the game in this second.
            _due!.Over(null, new(_book!.Dragon(call.Name).X, _book.Dragon(call.Name).Z), call.Health);
            return;
        }
        var visit = _visit = new(host, call, who.At) { Errand = errand };
        var players = host.Players(who.At);
        visit.Mind = new(_book!, () => host.Rules, visit, call.Health, host.Seed(), errand);
        visit.At = visit.Mind.Start(call.FromYaw, players);
        visit.Strength = DragonNumbers.Strength([.. players.Where(p => DragonPrey.Flat(p.At) <= DragonNumbers.Together).Select(p => p.Level)], host.Rules);
        visit.Worth = visit.Strength.Vukahs;
        // One that is lured into a trap is there to be fought, by all who wait for it.
        if (errand.For == DragonVisit.Look)
        {
            visit.MadeFor = Math.Max(players.Count(p => p.Up && DragonPrey.Flat(p.At) <= DragonNumbers.Together), 1);
            (visit.Strength.Vukahs, visit.Worth) = HuntNumbers.Strength(visit.MadeFor, host.Rules);
        }
        var yaw = visit.Mind.Yaw;
        var feet = visit.At - Vector3.Transform(DragonNumbers.Turns, DragonWay.Attitude((float)(yaw * Math.PI / 180), 0, 0));
        visit.Making = host.Make(call.Name, visit.Place(feet), yaw);
        Tell(visit, $"comes to {host.NameOf(who.Entity)} ({Purpose(errand)}), level {visit.Strength.Level}, {call.Health * 100:0} % of its health, {visit.At.Y:0} m up and {DragonPrey.Flat(visit.At):0} m to the side");
    }

    private static string Purpose(DragonErrand errand) => errand.For switch
    {
        DragonVisit.Player => "called to hunt them",
        DragonVisit.Shroud => "called to hunt the shroud's creatures",
        DragonVisit.Look => "called to be looked at",
        _ => "by itself",
    };

    private void Step(Visit visit, double seconds)
    {
        visit.Clock += seconds;
        if (visit.Body.IsNone)
        {
            if (!visit.Making.IsCompleted)
            {
                if (visit.Clock > ComesMost) Finish(visit, "the game made no body in time");
                return;
            }
            visit.Body = visit.Making.IsCompletedSuccessfully ? visit.Making.Result : EntityId.None;
            if (visit.Body.IsNone) Finish(visit, "the game made no body");
            return;
        }
        if (host.Look(visit.Body) is not { } body)
        {
            Finish(visit, "the game took its body away");
            return;
        }
        if (body.Dead)
        {
            // Not by us: an admin, another mod. Its body is the game's business now, and goes.
            if (!visit.Dead) Dies(visit, "something killed it");
            Finish(visit, "its body is dead too");
            return;
        }
        visit.At = visit.Off(body.Feet) + Vector3.Transform(DragonNumbers.Turns, body.Attitude);
        // Killed where it lay: dead before it lies still, for then what it leaves is laid down.
        if (visit.Mind.Mood == DragonMood.Lies && !visit.Dead) Beaten(visit, "killed where it lay");
        if (_loan is { } loan)
        {
            Lent(visit, loan, seconds, body);
            return;
        }
        if (!body.Awake || !visit.Strong && !Strengthen(visit))
        {
            visit.Waits += seconds;
            if (visit.Waits > ComesMost) Finish(visit, "nobody may steer it");
            return;
        }
        visit.Waits = 0;
        if (!visit.Woke)
        {
            (visit.Woke, visit.WasAt, visit.WasThere) = (true, visit.At, visit.Clock);
            Tell(visit, "is steered");
        }

        var players = host.Players(visit.From);
        // Who calls one to try it out has not used up their turn.
        if (visit.Errand.For == DragonVisit.Drawn) _due!.Saw(players, visit.Mind.Middle);
        var step = visit.Mind.Step(seconds, visit.At, body.OverGround, body.Health, players);
        visit.Health = visit.Mind.Health;
        host.Show(visit.Body, step);
        visit.Refused = host.Fly(visit.Body, step.Order) ? 0 : visit.Refused + seconds;
        Report(visit, step);
        if (visit.Mind.Mood == DragonMood.Falls && !visit.Dead) Beaten(visit, "beaten");
        foreach (var burn in step.Burns)
        {
            Tell(visit, burn.Kills ? $"burns {host.NameOf(burn.Entity)}" : $"burns {host.NameOf(burn.Entity)} for {burn.Share * 100:0} % of their health before armor");
            host.Harm(visit.Body, burn);
        }
        if (visit.Burns && visit.Mind.Fire is null)
        {
            visit.Burns = false;
            host.BurntOut();
        }

        if (visit.Mind.End is not null) Finish(visit, visit.Dead ? "it has lain there long enough" : Reasons(visit.Mind.Left));
        else if (visit.Refused > RefusesMost) Finish(visit, "the game takes no orders for it");
        else if (Hangs(visit, step.Order)) Finish(visit, "it hangs in the air: the game has stopped it");
    }

    private bool Strengthen(Visit visit)
    {
        if (host.Strengthen(visit.Body, visit.Strength.Level, visit.Strength.Vukahs, visit.Health) is not { } full) return false;
        visit.Strong = true;
        Tell(visit, $"has {full} health at level {visit.Strength.Level}, {visit.Health * 100:0} % of it left");
        return true;
    }

    private static bool Hangs(Visit visit, in DragonOrder order)
    {
        if (visit.Refused > 0 || Vector3.Distance(visit.At, visit.WasAt) > HangsWithin || order.Velocity.Length() < 8)
        {
            (visit.WasAt, visit.WasThere) = (visit.At, visit.Clock);
            return false;
        }
        return visit.Clock - visit.WasThere > HangsFor;
    }

    /// <summary>Everything that happens on a visit, for the log; and the moments that are seen and heard.</summary>
    private void Report(Visit visit, in DragonStep step)
    {
        var mind = visit.Mind;
        if (mind.Mood != visit.Said)
        {
            visit.Said = mind.Mood;
            Tell(visit, mind.Mood switch
            {
                DragonMood.Circles => $"circles, {visit.At.Y:0} m up",
                DragonMood.Warns => $"has chosen {NameOf(mind.Prey)}, {DragonPrey.Flat(mind.Prey!.Value.At - mind.Middle):0} m from the middle of its circle",
                DragonMood.Dives => $"dives at {NameOf(mind.Prey)}: {DragonPrey.Flat(visit.At - mind.Prey!.Value.At):0} m to the side and {visit.At.Y - mind.Prey.Value.At.Y:0} m over it",
                DragonMood.Climbs => $"climbs; nearest to its prey {visit.Nearest:0} m{(mind.PulledUpAt is { } air ? $". It had to pull up early, with {air.ToString("0.0", CultureInfo.InvariantCulture)} m of air below its feet" : "")}",
                DragonMood.Leaves => $"leaves: {Reasons(mind.Left)}",
                DragonMood.Falls => $"has nothing left, last hit by {host.NameOf(mind.BeatenBy)}, and falls from {visit.At.Y:0} m",
                DragonMood.Lies => $"is down, {DragonPrey.Flat(visit.At - mind.Middle):0} m from the middle of its circle",
                _ => "comes",
            });
            if (mind.Mood == DragonMood.Dives) visit.Nearest = double.MaxValue;
        }
        if (mind.GaveUp != visit.SaidGaveUp)
        {
            visit.SaidGaveUp = mind.GaveUp;
            if (mind.GaveUp != DragonGaveUp.No) Tell(visit, $"gives up: {Reasons(mind.GaveUp)}{Why(mind)}");
        }
        if (mind.Mood is DragonMood.Dives or DragonMood.Climbs && mind.LastPrey is { } prey) visit.Nearest = Math.Min(visit.Nearest, Vector3.Distance(visit.At, prey));

        foreach (var moment in step.Moments)
        {
            DragonStrip? strip = mind.Fire is { } fire ? new(visit.Place(fire.From), visit.Place(fire.To), fire.Lasts) : null;
            var mouth = visit.At + Vector3.Transform(DragonNumbers.Mouth, step.Order.Attitude);
            switch (moment)
            {
                case DragonMoment.Roars:
                    Tell(visit, "roars");
                    break;
                case DragonMoment.Breathes:
                    Tell(visit, $"breathes fire, its mouth {mouth.Y:0} m up");
                    break;
                case DragonMoment.StopsBreathing:
                    Tell(visit, "its flame ends");
                    break;
                case DragonMoment.HitsGround:
                    Tell(visit, $"strikes the ground at {step.Order.Velocity.Length():0} m/s ({step.Clip.Name}); for its clips the ground is turn {step.Turn:0.00}, climb {step.Climb:0.00}");
                    break;
                case DragonMoment.LiesStill:
                    Tell(visit, "lies still");
                    visit.Rests = true;
                    _hoard!.Let(Beside(visit));
                    break;
                case DragonMoment.Burns when mind.Fire is { } burning && mind.LastPrey is { } at:
                    visit.Burns = true;
                    var line = Vector3.Normalize(burning.To - burning.From);
                    var on = Vector3.Dot(at - burning.From, line);
                    Tell(visit, $"flames on the ground from {Text(strip!.Value.From)} to {Text(strip.Value.To)} in {burning.Lasts:0.0} s; its prey is {on:0.0} m along them and {DragonPrey.Flat(at - burning.From - line * on):0.0} m beside them");
                    break;
            }
            host.Happens(visit.Body, moment, visit.Place(mouth), strip);
        }
    }

    private string NameOf(DragonTarget? prey) => prey is { } it ? host.NameOf(it.Entity) : "nobody";

    private static string Text(WorldPosition at) => string.Create(CultureInfo.InvariantCulture, $"({at.X:0.0}, {at.Y:0.0}, {at.Z:0.0})");

    private static string Reasons(DragonLeft why) => why switch
    {
        DragonLeft.HadItsDives => "it has had its dives",
        DragonLeft.FoundNobody => "it found nobody to go for",
        DragonLeft.FoundNoWay => "no way down led to anybody here, so the next one comes sooner",
        DragonLeft.Alone => "nobody is near any more",
        DragonLeft.SwitchedOff => "wild dragons were switched off",
        DragonLeft.Wounded => "it is badly hurt",
        DragonLeft.SentAway => "it was sent away",
        DragonLeft.Free => "it is free again",
        _ => "no reason",
    };

    private string Why(DragonMind mind) => mind.GaveUp switch
    {
        DragonGaveUp.SomethingBetween or DragonGaveUp.WayBlocked => $" ({host.Between})",
        DragonGaveUp.NoGoodMoment when mind.Refused is var (uneven, blocked) && uneven + blocked > 0 => $" ({uneven} ways led over ground that rises or falls too much, {blocked} past something as high as its wings)",
        DragonGaveUp.NoWayDown => mind.Lost is { } dive ? string.Create(CultureInfo.InvariantCulture, $" (at best {Math.Abs(dive.Along):0.0} m along and {dive.Aside:0.0} m beside it)") : " (no way there stays in sight)",
        _ => "",
    };

    private static string Reasons(DragonGaveUp why) => why switch
    {
        DragonGaveUp.NoGoodMoment => "no good moment for a dive came",
        DragonGaveUp.PreyWentOutOfReach => "its prey went where it doesn't go: under a roof, home, into the air, near a player, or out of the world",
        DragonGaveUp.SomethingBetween => "something stands between them",
        DragonGaveUp.WayBlocked => "something stands in its way low over the ground",
        DragonGaveUp.NoWayDown => "its fire wouldn't reach its prey any more",
        DragonGaveUp.PlayerTooNear => "a player is too near to the shroud's creature",
        DragonGaveUp.Wounded => "it is badly hurt",
        _ => "no reason",
    };

    private void Tell(Visit visit, string what) => host.Say(string.Create(CultureInfo.InvariantCulture, $"Dragon {visit.Name.ToUpperInvariant()}, {visit.Clock:0.0} s: {what}"));

    private void Lose(string why)
    {
        if (_visit is { } visit) Finish(visit, why);
    }

    private void Beaten(Visit visit, string why)
    {
        Dies(visit, why);
        host.Beaten(visit.Body, visit.Mind.HurtBy, visit.Worth);
    }

    /// <summary>From here on it is dead, whatever becomes of its body: in the record, with what it leaves, in one step. A server that stops after this gives nobody anything twice, and loses nothing.</summary>
    private void Dies(Visit visit, string why)
    {
        visit.Dead = true;
        _due!.Beaten();
        var leaves = host.Loot();
        _hoard!.Owe(leaves, visit.Place(visit.At));
        Tell(visit, $"is dead: {why}. It leaves {(leaves.Count == 0 ? "nothing" : string.Join(", ", leaves.Select(l => $"{l.Count} {l.Item}")))}. Another one of its color comes after {host.Rules.BackAfter:0.#} hours of play");
    }

    /// <summary>Where what it leaves lies: beside its body, not under it, ahead of its head if it can be. Its things roll, so the most level place, and none behind a step or a wall.</summary>
    private static WorldPosition Beside(Visit visit)
    {
        var up = Vector3.UnitY * 2;
        var (best, least) = (visit.At, double.MaxValue);
        if (visit.Ground(visit.At + up) is not { } here) return visit.Place(best);
        foreach (var side in new[] { 0, 30, -30, 60, -60, 90, -90, 135, -135, 180 })
        {
            var yaw = (visit.Mind.Yaw + side) * Math.PI / 180;
            var place = visit.At + new Vector3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw)) * (float)DragonNumbers.LeavesAhead;
            if (visit.Ground(place + up) is not { } there || Math.Abs(there - here) >= 3 || visit.Clear(visit.At, place) != true) continue;
            var slopes = Slope(2.5f, 0) + Slope(0, 2.5f);
            if (slopes < LevelEnough) return visit.Place(place);
            if (slopes < least) (best, least) = (place, slopes);

            double Slope(float x, float z) => visit.Ground(place + up + new Vector3(x, 0, z)) is { } a && visit.Ground(place + up - new Vector3(x, 0, z)) is { } b ? Math.Abs(a - b) : 99;
        }
        return visit.Place(best);
    }

    /// <summary>Metres the ground may rise over 5 m, in both directions together, for things to lie still.</summary>
    private const double LevelEnough = 0.8;

    /// <summary>The visit is over. One that isn't dead keeps its wounds.</summary>
    private void Finish(Visit visit, string why, bool keepBody = false)
    {
        _visit = null;
        if (_loan is { } loan)
        {
            (_loan, visit.Health) = (null, loan.Health);
            loan.Close();
        }
        if (visit.Burns) host.BurntOut();
        // The last blow fell, and the server stops before its next step.
        if (!visit.Dead && visit.Mind.Mood is DragonMood.Falls or DragonMood.Lies) Beaten(visit, "beaten");
        if (visit.Dead && !visit.Rests) _hoard!.Let(visit.Place(visit.At));
        // First the record, then its body.
        if (visit.Mind.Left == DragonLeft.FoundNoWay) _due!.FoundNoWay();
        _due!.Over(visit.Dead ? DragonEnd.Beaten : visit.Mind.End, visit.Here, visit.Health);
        Tell(visit, visit.Dead ? $"its body is taken away: {why}" : $"is gone, {visit.At.Y:0} m up: {why}; it has {visit.Health * 100:0} % of its health");
        // A body that still comes is nobody's.
        if (visit.Body.IsNone) _late.Add(visit.Making);
        else if (keepBody) host.LetGo(visit.Body);
        else host.Remove(visit.Body);
    }

    // ----------------------------------------------------------------------------------------------------------- being hit

    /// <summary>Somebody hits one.</summary>
    /// <param name="share">Of its full health.</param>
    /// <param name="at">Where, when known.</param>
    /// <param name="left">What of its full health the game says it still has, when known.</param>
    /// <param name="lingers">No new blow: a fire or a poison from an earlier one.</param>
    /// <returns>What of that may reach it; null when that body isn't ours to speak for.</returns>
    internal double? Hit(EntityId body, EntityId by, double share, WorldPosition? at = null, double? left = null, bool lingers = false)
    {
        if (_visit is not { } visit || visit.Body != body) return null;
        if (!visit.Strong) return 0;
        if (_loan is not { } loan) return visit.Mind.Hurt(by, share, left);
        var takes = loan.Hit(by, share, at, lingers);
        visit.Mind.Remembers(by, takes);
        return takes;
    }
}
