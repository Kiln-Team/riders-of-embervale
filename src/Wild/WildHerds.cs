// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One wild horse that has, or is about to have, a body.</summary>
internal sealed class HerdHorse(WildHorseDeal deal, WildMind mind)
{
    internal WildHorseDeal Deal { get; } = deal;
    internal WildMind Mind { get; } = mind;
    internal Mount Mount => Mind.Mount;
    internal WildLife Life => Mind.Life;
    internal WildWalk Walk { get; private set; } = new(mind.Mount);
    internal WildBond Bond { get; } = new(deal.Rarity, mind.Life);
    internal EntityId Body { get; set; }
    internal WorldPosition At { get; set; }
    internal double Yaw { get; set; }
    internal bool HadBody;

    internal double Lost;
    /// <summary>The prompt on it, and whose language it is in.</summary>
    internal (string Key, EntityId Reader)? Offered;
    /// <summary>A player's food is on its way to it.</summary>
    internal bool Pays;
    /// <summary>It eats what somebody gave it, or comes up to them for it.</summary>
    internal bool Eats => Meal is not null;
    internal HandMeal? Meal;
    internal WildRide? Ride;
    /// <summary>It looks for a way over cliffs near by, to run it with whoever gets on (<see cref="CliffLife"/>).</summary>
    internal CliffSearch? Cliffs;
    internal ulong Tries;
    /// <summary>Whose it could be: they have won it, but their stable had no place.</summary>
    internal uint WonBy;
    /// <summary>It is being taken into a stable.</summary>
    internal bool Taken;
    /// <summary>Its day in the air (<see cref="SkyLife"/>), as long as nobody sits on it; and seconds until it calls from up there.</summary>
    internal SkyDay? Sky;
    internal DenSurvey? Survey;
    internal Den? Den;
    internal double CallsIn;
    /// <summary>It flies, with nobody on it.</summary>
    internal bool Aloft => Sky is { Aloft: true };
    /// <summary>It was won in the air: its number in the stable of whoever sits on it.</summary>
    internal Guid? Kept;
    /// <summary>Who has won it, and seconds it has been at thanking them (<see cref="WildLife.Thanks"/>): it goes with them after that.</summary>
    internal (EntityId Player, uint Winner, CharacterKey Character, double For)? Thanks;
    /// <summary>The next time it runs costs no trust: what sent it off has cost some already.</summary>
    internal bool Forgiven;
    /// <summary>Its friend knows that it wants no more food, only their company.</summary>
    internal bool SaidSated;
    /// <summary>Its game with whoever comes for it; null: it has none, or hasn't a body yet.</summary>
    internal IWildPlay? Play;
    /// <summary>It is at that, and the herd leaves it alone (<see cref="IWildPlay"/>).</summary>
    internal bool Plays;
    /// <summary>Who else is told that somebody tames it.</summary>
    internal Bystanders Others { get; } = new();
    /// <summary>Seconds until it purrs; 0: it doesn't.</summary>
    internal double Purrs;
    /// <summary>What it asks and answers in every step, made once.</summary>
    internal Func<double, Probe>? Ahead;
    internal Action<EntityId>? Accepts;

    /// <summary>It can't be left alone now: somebody is on it, or something of theirs is on its way.</summary>
    internal bool Busy => Ride is not null || Pays || Taken || Thanks is not null;

    /// <summary>What it did before says nothing of what its body does now: it has a new one, or somebody else moved it.</summary>
    internal void Begins() => Walk = new(Mount);
}

/// <summary>Something to eat on its way from a hand into a horse.</summary>
/// <param name="from">Who gives it, and where they stood then.</param>
internal sealed class HandMeal(WildVisitor from, uint item)
{
    internal uint From { get; } = from.Id;
    /// <summary>Where they stand: there it comes, as long as it doesn't eat yet.</summary>
    internal Flat Stood = Flat.Of(from.At);
    internal uint Item { get; } = item;
    /// <summary>Seconds it has been coming for it.</summary>
    internal double Comes;
    /// <summary>Whether they held their hand out is decided, and stands in the log.</summary>
    internal bool Told;
    private IOpenHand? _hand;
    private IDisposable? _walk, _dodge;
    /// <summary>The food has left their hand, and their feet are their own.</summary>
    internal bool Gave { get; private set; }
    internal bool Shows => _hand is not null;

    /// <param name="walk">What keeps them where they stand until it has the food; null where this server can't.</param>
    internal void Holds(IOpenHand hand, IDisposable? walk, IDisposable? dodge) => (_hand, _walk, _dodge) = (hand, walk, dodge);

    internal void Gives()
    {
        if (Gave) return;
        Gave = true;
        _hand?.Empty();
        Frees();
    }

    /// <summary>They take their hand back. Twice is fine.</summary>
    internal void Ends()
    {
        Frees();
        if (_hand is { } hand) SaddleCoordinator.Quietly(hand.Dispose);
        _hand = null;
    }

    private void Frees()
    {
        var (walk, dodge) = (_walk, _dodge);
        (_walk, _dodge) = (null, null);
        if (walk is not null) SaddleCoordinator.Quietly(walk.Dispose);
        if (dodge is not null) SaddleCoordinator.Quietly(dodge.Dispose);
    }
}

/// <summary>A herd that is there.</summary>
/// <param name="freed">Not a herd: one horse that somebody set free. The book knows nothing of it, and it is gone once nobody sees it.</param>
/// <param name="visits">One of these too, but with several horses, which come one after another (<see cref="WildHerds.Visit"/>).</param>
internal sealed class LiveHerd(HerdPlan plan, WorldPosition home, bool freed = false, bool visits = false)
{
    internal bool Freed { get; } = freed;
    internal bool Visits { get; } = visits;
    internal HerdPlan Plan { get; } = plan;
    internal WorldPosition Home { get; } = home;
    internal WildLife Life => Plan.Life;
    internal HerdMind Mind { get; } = new(Flat.Of(home), plan.Seed, plan.Life);
    /// <summary>Its animals play their own game (<see cref="WildLife.Plays"/>). One that was set free doesn't: it knows people.</summary>
    internal bool Plays { get; } = (!freed || visits) && plan.Life.Plays is not null;
    /// <summary>Of a herd of one that hunts: its tracks.</summary>
    /// <summary>What is around the place of one that lives at the water, from when its body came (<see cref="WildWaters"/>).</summary>
    internal Shore? Shore;
    internal NestSearch? Nest;
    internal DenSite? VisitSite;
    /// <summary>When it was last its turn to get a body into the world.</summary>
    internal long Turn;
    internal Prowler? Hunt { get; } = (!freed || visits) && plan.Life.Hunts is not null ? new() : null;
    internal List<HerdHorse> Horses { get; } = [];
    /// <summary>Places for horses that have no body yet.</summary>
    internal Queue<Flat> Places { get; } = new();
    /// <summary>Deals whose horse broke in a step: they don't come back while this herd stays loaded.</summary>
    internal HashSet<(int Place, int Turn)>? Broken;
    internal double WaitsFor, Quiet;
}

/// <summary>What a player reads of one wild horse on their screen.</summary>
/// <param name="Trust">Its trust in this player, 0 to 1.</param>
/// <param name="Theirs">Somebody else tames it now.</param>
/// <param name="Rides">This player is on it, and it bucks.</param>
/// <param name="Sign">Where they have to lean now (<see cref="Bucking.Sign"/>).</param>
/// <param name="Number">Their game says it back once this is on their screen (<see cref="WildRide.Number"/>).</param>
/// <param name="Decided">So many throws are decided, counted round and round (<see cref="Bucking.Decided"/>), and <paramref name="Well"/>: they stood the last of them.</param>
internal readonly record struct WildSight(EntityId Body, string Coat, HorseGifts Gifts, double Trust, bool Theirs, bool Rides, Vector2? Sign, double Grip, double Done, byte Number = 0,
    byte Decided = 0, bool Well = false, WildGuide? Guide = null);

internal readonly record struct WildGuide(string Line, WorldPosition? First = null, WorldPosition? Second = null);

/// <summary>
/// Every herd that is near somebody: where the world has them, their bodies, what they do, and what happens between a horse and the player who
/// tames it. Everything runs on the server's tick thread; the game itself is behind <see cref="IWildHost"/> and <see cref="ISaddleHost"/>.
/// </summary>
internal sealed partial class WildHerds(IWildHost host, ISaddleHost saddle, Logger log)
{
    private sealed class Looking(SpotSearch search)
    {
        internal SpotSearch Search { get; } = search;
        internal double Waits, Shroud;
        /// <summary>It was said that something went wrong with it.</summary>
        internal bool Said;
        /// <summary>How often its ground didn't come, and whether something went wrong with the last look at it.</summary>
        internal int InVain;
        internal bool Threw;
    }

    private readonly Dictionary<HerdSquare, LiveHerd> _herds = [];
    /// <summary>These and the horses that were set free.</summary>
    private readonly List<LiveHerd> _all = [];
    private readonly Dictionary<HerdSquare, Looking> _searches = [];
    /// <summary>Seconds that a herd in the book has waited for word about the shroud on its meadow.</summary>
    private readonly Dictionary<HerdSquare, double> _unsure = [];
    private readonly Dictionary<uint, (Flat At, double Speed)> _steps = [];
    private readonly List<(ISaddleView View, EntityId Rider)> _draining = [];
    private IReadOnlyList<WildVisitor> _visitors = [];
    /// <summary>Those who are up. How high they are is their height in the world here; for a herd it is that above its own ground (<see cref="Around"/>).</summary>
    private List<Passer> _passers = [];
    private double _looks, _thinks;
    private bool _making;
    private long _turns;
    private int _world;

    internal IReadOnlyCollection<LiveHerd> Herds => _herds.Values;
    internal IReadOnlyList<LiveHerd> Freed => _all.FindAll(h => h.Freed);
    internal IReadOnlyList<LiveHerd> All => _all;
    /// <summary>Whether the accepted ride still has this player's camera.</summary>
    internal Func<EntityId, bool> SaddleHoldsCamera { get; set; } = static _ => false;

    internal bool HoldsCamera(EntityId rider) => StillDrains(rider) || RiddenBy(rider)?.Ride is { View.CameraActiveOrPending: true };

    private bool StillDrains(EntityId rider)
    {
        foreach (var (view, who) in _draining)
            if (who == rider && view.CameraActiveOrPending) return true;
        return false;
    }

    // These are asked in every step, some for every horse: they leave nothing behind for the collector.
    private HerdHorse? Find(EntityId body) => body.IsNone ? null : Find(body, out _);

    private HerdHorse? Find(EntityId body, out LiveHerd? herd)
    {
        foreach (var one in _all)
            foreach (var horse in one.Horses)
                if (horse.Body == body)
                {
                    herd = one;
                    return horse;
                }
        herd = null;
        return null;
    }

    private HerdHorse? RiddenBy(EntityId player)
    {
        foreach (var herd in _all)
            foreach (var horse in herd.Horses)
                if (horse.Ride is { } ride && ride.Player == player) return horse;
        return null;
    }

    private int Count()
    {
        var all = 0;
        foreach (var herd in _all) all += herd.Horses.Count;
        return all;
    }

    // --------------------------------------------------------------------------------------------------------- each step

    partial void NestGuide(HerdHorse seen, uint who, ref WildGuide? guide);
    partial void CoolGuide(HerdHorse seen, uint who, ref WildGuide? guide);

    internal void Tick(SaddleTick tick)
    {
        var seconds = tick.DeltaSeconds;
        (_step, _now) = (tick.Step, null);
        _blows.Clear();
        Spared(seconds);
        Rise(AtItsGame(seconds));
        Serve(AtItsGame(seconds));
        for (var i = _draining.Count - 1; i >= 0; i--)
        {
            try
            {
                _draining[i].View.Tick(tick, HorseGait.Standing, RiderAct.None, cameraBlocked: false);
                if (_draining[i].View.Drained) _draining.RemoveAt(i);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // As the saddle has it: the view comes back by itself.
                host.Warn($"The view of {_draining[i].Rider} after a wild ride: {e}");
                _draining.RemoveAt(i);
            }
        }
        if (host.Book is not { } book)
        {
            if (_all.Count > 0 || _asked.Count > 0 || _finds.Count > 0 || _marks.Count > 0) Reset();
            return;
        }
        host.Passes();
        if ((_looks -= seconds) <= 0)
        {
            _looks = WildNumbers.LooksOutEvery;
            LookOut(book);
        }
        Search(book, seconds);
        Finds(book, seconds);
        foreach (var asked in _asked.ToArray())
        {
            try { Meadow(asked, seconds); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                host.Warn($"No place could be looked for near {asked.From}: {e}");
                if (_asked.Contains(asked)) Ends(asked, null);
            }
        }
        foreach (var herd in _all)
            for (var i = 0; i < herd.Horses.Count; i++)
            {
                var horse = herd.Horses[i];
                try { See(horse, seconds); }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    Breaks(herd, horse, e);
                    i--;
                }
            }
        if ((_thinks += seconds) >= WildNumbers.ThinksEvery)
        {
            Think(book, _thinks);
            _thinks = 0;
        }
        foreach (var herd in _all)
        {
            // From the end: one that goes into a stable leaves the list here.
            for (var i = herd.Horses.Count - 1; i >= 0; i--)
            {
                var horse = herd.Horses[i];
                try { Go(herd, horse, tick); }
                catch (Exception e) when (e is not OutOfMemoryException) { Breaks(herd, horse, e); }
            }
            if (herd.Hunt is { Lost: false } hunt) Tracks(herd, hunt, book.Record.Day, seconds);
        }
        // One body in a step at the most, and each herd in its turn: nothing here costs the server more than to make one,
        // and each looks at the ground ten times before. One whose ground isn't there yet holds up no other.
        LiveHerd? next = null;
        foreach (var herd in _all)
            if ((!herd.Freed || herd.Visits) && Misses(herd, seconds) && (next is null || herd.Turn < next.Turn)) next = herd;
        if (next is null || _making) return;
        next.Turn = ++_turns;
        try { Born(next); }
        catch (Exception e) when (e is not OutOfMemoryException) { Waits(next, e); }
    }

    // ---------------------------------------------------------------------------------------------------- herds come and go

    private double Nearest(Flat at)
    {
        var least = double.MaxValue;
        foreach (var visitor in _visitors) least = Math.Min(least, Flat.Of(visitor.At).To(at));
        return least;
    }

    /// <summary>One that nobody's map knows is gone when nobody is within so many metres of it. Frightened, one with wings goes farther than anybody sees, and whoever goes after it finds it there.</summary>
    private static double Beyond(WildLife life) => life.Soars is { } sky ? Math.Max(WildNumbers.OutOfSight, sky.FleesMost + SkyNumbers.StaysFor) : WildNumbers.OutOfSight;

    private void LookOut(HerdBook book)
    {
        _visitors = host.Visitors();
        if (_marks.Count > 0) Marks(WildNumbers.LooksOutEvery);
        List<(LiveHerd? Herd, HerdPlan Plan, WorldPosition Home, double Far)> come = [];
        foreach (var (square, herd) in _herds.ToArray())
        {
            // The owner of the server wants fewer: they go as soon as nobody sees it.
            var unwanted = book.Home(herd.Plan, ChanceOf(herd.Life)) is null;
            // One that played its game and is gone for the day leaves nothing here.
            if (!herd.Plays || herd.Horses.Count > 0)
            {
                var far = Nearest(Flat.Of(herd.Home));
                var limit = unwanted ? WildNumbers.OutOfSight : WildNumbers.GoBeyond;
                if (herd.Horses.Exists(h => h.Busy) || far <= limit || herd.Horses.Exists(h => !h.Body.IsNone && Nearest(Flat.Of(h.At)) <= limit))
                {
                    if (!unwanted && herd.Horses.Count < herd.Plan.Size && far is > WildNumbers.OutOfSight and <= WildNumbers.GoBeyond)
                        come.Add((herd, herd.Plan, herd.Home, far));
                    continue;
                }
            }
            herd.Hunt?.Wipes();
            foreach (var horse in herd.Horses.ToArray()) Goes(herd, horse);
            _herds.Remove(square);
            _all.Remove(herd);
        }
        foreach (var free in Freed)
        {
            if (free.Horses.Exists(h => h.Busy || (h.Body.IsNone ? (!h.HadBody || free.Hunt is not null) && (!free.Visits || Nearest(Flat.Of(free.Home)) <= WildNumbers.OutOfSight) : Nearest(Flat.Of(h.At)) <= Beyond(h.Life)))) continue;
            free.Hunt?.Wipes();
            foreach (var horse in free.Horses.ToArray()) Goes(free, horse);
            _all.Remove(free);
        }
        foreach (var (square, looking) in _searches)
            if (looking.Search.Next(host) is { } spot && Nearest(spot) > WildNumbers.SearchWithin + WildNumbers.Square && !Wanted(square)) _searches.Remove(square);
        foreach (var square in _visitors.SelectMany(v => Mounts.All.Where(m => m.Wild is not null).SelectMany(m => HerdSquare.Near(Flat.Of(v.At), WildNumbers.SearchWithin, m.Wild!.Map))).Distinct())
        {
            if (_herds.ContainsKey(square)) continue;
            var plan = HerdPlan.Of(book.World, square);
            var chance = ChanceOf(plan.Life);
            if (plan.Life.Cools is { } cool && (!host.Rules.WildDens || !cool.In(square).Any())) continue;
            if (book.LooksFrom(plan, chance) is { } from) _searches.TryAdd(square, new(new SpotSearch(plan, chance, from)));
            else if (book.Home(plan, chance) is { } home && Nearest(Flat.Of(home)) is <= WildNumbers.ComeWithin and var far) come.Add((null, plan, home, far));
        }
        foreach (var square in _unsure.Keys.Except(come.Where(c => c.Herd is null).Select(c => c.Plan.Square)).ToArray()) _unsure.Remove(square);
        // Not all of them may have room: those next to a player come first.
        foreach (var (herd, plan, home, _) in come.OrderBy(c => c.Far))
            if (herd is null) Come(book, plan, home);
            else Refill(book, herd);
        Guard();
    }

    /// <summary>The share of squares with a herd of these, where they like it best. An animal with few places may say more than 1: then it has nearly all of them at the default setting already.</summary>
    private double ChanceOf(WildLife life) => life.Nests is not null && !host.Rules.WildNests ? 0 : Math.Min(1, host.Rules.WildHerds * life.Chance);

    private void Guard(EntityId arrived = default) =>
        host.Guard([.. _all.SelectMany(h => h.Horses).Where(h => !h.Body.IsNone).Select(h => h.Body)],
            arrived.IsNone ? [.. _all.Where(h => h.Horses.Count > 0).Select(h => h.Home)] : [], arrived);

    private void Come(HerdBook book, HerdPlan plan, WorldPosition home)
    {
        var at = Flat.Of(home);
        if (plan.Life.Cools is { } cool && _all.Any(h => h.Visits && h.Life == plan.Life && Flat.Of(h.Home).To(at) < cool.Back)) return;
        var shroud = host.Shroud(home);
        // A base was built here, or the shroud came: they go and look for another meadow.
        if (host.Taken(at, plan.Life) || _visitors.Any(v => v.InShroud && Flat.Of(v.At).To(at) <= WildNumbers.ShroudWithin) || shroud == Probe.Yes)
        {
            book.GiveUp(plan.Square);
            return;
        }
        // Somebody is here all at once, and the game has nothing of the place yet.
        if (shroud == Probe.Later && (_unsure[plan.Square] = _unsure.GetValueOrDefault(plan.Square) + WildNumbers.LooksOutEvery) < WildNumbers.ShroudWaits) return;
        if (!MayPlay(book, plan)) return;
        var deals = book.Horses(plan, CoatsOf(plan, at));
        if (plan.Life.Plays is not null && deals.Count == 0 || Count() + deals.Count > WildNumbers.BodiesAtOnce) return;
        var herd = _herds[plan.Square] = new LiveHerd(plan, home);
        _all.Add(herd);
        foreach (var deal in deals) herd.Horses.Add(new HerdHorse(deal, herd.Mind.Join(deal)));
        // A few more than horses: not all ground is level.
        foreach (var place in HerdMind.Places(at, WildDice.Mix(plan.Seed, (ulong)book.Record.Day), deals.Count + 4, plan.Life)) herd.Places.Enqueue(place);
    }

    /// <summary>Replacements that have come of age join a herd that stayed loaded, once nobody sees its meadow.</summary>
    private void Refill(HerdBook book, LiveHerd herd)
    {
        if (!MayPlay(book, herd.Plan) || Count() >= WildNumbers.BodiesAtOnce || !HasNew(book, herd)) return;
        var at = Flat.Of(herd.Home);
        if (host.Taken(at, herd.Life) || host.Shroud(herd.Home) == Probe.Yes)
        {
            book.GiveUp(herd.Plan.Square);
            return;
        }
        var wasEmpty = herd.Horses.Count == 0;
        var added = 0;
        foreach (var deal in book.Horses(herd.Plan, CoatsOf(herd.Plan, at)))
        {
            if (!Needs(herd, deal)) continue;
            if (Count() >= WildNumbers.BodiesAtOnce) break;
            if (wasEmpty && added == 0) herd.Mind.Settles(at);
            herd.Horses.Add(new HerdHorse(deal, herd.Mind.Join(deal)));
            added++;
        }
        if (added == 0) return;
        if (wasEmpty) herd.Places.Clear();
        if (herd.Places.Count < added + 4)
            foreach (var place in HerdMind.Places(at, WildDice.Mix(herd.Plan.Seed, (ulong)book.Record.Day), added + 4, herd.Life)) herd.Places.Enqueue(place);
    }

    private static bool Needs(LiveHerd herd, WildHorseDeal deal) =>
        !herd.Horses.Exists(h => h.Deal.Place == deal.Place) && !(herd.Broken?.Contains((deal.Place, deal.Turn)) ?? false);

    private static bool HasNew(HerdBook book, LiveHerd herd)
    {
        foreach (var deal in book.Horses(herd.Plan, []))
            if (Needs(herd, deal)) return true;
        return false;
    }

    private IReadOnlyList<string> CoatsOf(HerdPlan plan, Flat at)
    {
        foreach (var mount in Mounts.All)
            if (mount.Wild == plan.Life) return plan.Life.CoatsIn(host.BiomeAt(at), mount.WildCoats);
        return [];
    }

    /// <summary>Another animal's herd stands there already. Of the same animal none can where they live in meadows: each square has one herd at most, and that keeps off its edges.
    /// One that goes down to the water for its home can end up beside one of the next square.</summary>
    private static bool IsAmongOthers(HerdBook book, HerdSquare square, Flat at)
    {
        for (var i = 0; i < 9; i++)
            if (i != 4 && book.Find(square with { X = square.X + i % 3 - 1, Z = square.Z + i / 3 - 1 }) is { } next && HerdBook.Stands(next)
                && at.To(new(next.X, next.Z)) < WildNumbers.ShoreApart && Mounts.All.Any(m => m.Wild is { Waters: not null } life && life.Map == square.Map)) return true;
        foreach (var mount in Mounts.All)
            if (mount.Wild is { } life && life.Cools is null && life.Map != square.Map && book.Find(square with { Map = life.Map }) is { } other && HerdBook.Stands(other)
                && at.To(new(other.X, other.Z)) < 2 * (WildNumbers.HerdRoams + WildNumbers.HerdWide)) return true;
        return false;
    }

    private void Search(HerdBook book, double seconds)
    {
        if (_searches.Count == 0) return;
        // More while somebody waits for one (/horse find), but not on top of a step that was long as it is.
        var all = _finds.Count > 0 && seconds <= WildNumbers.LongestStep ? WildNumbers.LooksWhileAsked : WildNumbers.LooksPerStep;
        var left = all;
        // First where somebody is: they may be there before the next one is looked through.
        foreach (var (square, looking) in _searches.OrderBy(s => s.Value.Search.Next(host) is { } spot ? Nearest(spot) : 0))
        {
            var search = looking.Search;
            if (looking.Waits > 0)
            {
                looking.Waits -= seconds;
                continue;
            }
            if (left <= 0) return;
            // One that lives on the heights asks for a whole square at once. It would take every look of every step for that, and the others would be found only after somebody has gone past them.
            var looks = Math.Min(left, search.Measures && _searches.Count > 1 ? all / 2 : all);
            var shroud = Probe.No;
            try
            {
                left -= search.Step(host, looks);
                if (search is { Over: true, Found: { } meadow }) shroud = host.Shroud(meadow);
                looking.Threw = false;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // It holds up nobody but itself.
                looking.Waits = WildNumbers.BornAgain;
                if (!looking.Said) host.Warn($"The ground of the wild herd {square} couldn't be looked at, it is tried again every {WildNumbers.BornAgain:0} s: {e}");
                (looking.Said, looking.Threw) = (true, true);
                continue;
            }
            if (search.Over)
            {
                if (shroud == Probe.Later && (looking.Shroud += seconds) < WildNumbers.ShroudWaits) continue;
                _searches.Remove(square);
                if (search.Found is { } at) book.Found(square, at, search.Likes, search.At + 1);
                else book.Nothing(square, ChanceOf(search.Life));
                // The next of its spots has its turn.
                if (shroud == Probe.Yes || search.Found is { } spot && IsAmongOthers(book, square, Flat.Of(spot))) book.GiveUp(square);
            }
            else if (search.InVain)
            {
                looking.Waits = WildNumbers.RestsInVain;
                looking.InVain++;
            }
        }
    }

    // ----------------------------------------------------------------------------------------------------------- bodies

    private static HerdHorse? Bodiless(LiveHerd herd) => herd.Horses.Find(static h => h.Body.IsNone && !h.Taken);

    /// <summary>Whether one of them could get its body now. One that hunts gets it when somebody comes for it (Lurks).</summary>
    private static bool Misses(LiveHerd herd, double seconds) => herd.Hunt is null && (herd.WaitsFor -= seconds) <= 0 && Bodiless(herd) is not null;

    /// <summary>One body at a time, over all herds.</summary>
    private void Born(LiveHerd herd)
    {
        if (Bodiless(herd) is not { } horse) return;
        // One that got lost comes back only where nobody sees it.
        if (horse.HadBody && Nearest(Flat.Of(herd.Home)) < WildNumbers.OutOfSight)
        {
            herd.WaitsFor = WildNumbers.LooksOutEvery;
            return;
        }
        if (herd.Life.Nests is not null)
        {
            OnLedge(herd, horse);
            return;
        }
        if (herd.Life.Cools is { } cool) { AtDen(herd, horse, cool); return; }
        if (herd.Life.Waters is not null)
        {
            Surfaces(herd, horse);
            return;
        }
        if (!herd.Places.TryDequeue(out var place))
        {
            foreach (var other in HerdMind.Places(Flat.Of(herd.Home), herd.Mind.Horses[0].Dice.Next(), herd.Life.Herd.Most, herd.Life)) herd.Places.Enqueue(other);
            herd.WaitsFor = WildNumbers.LooksOutEvery;
            return;
        }
        // Somebody travelled right into the meadow, and stands there.
        if (Nearest(place) < 2 * herd.Life.Needs) return;
        var (found, at, _) = host.Top(place, herd.Home.Y + WildNumbers.SkyOver, WildNumbers.SkyDown, herd.Life);
        if (found == Probe.Yes && !host.Water(at) && Math.Abs(at.Y - herd.Home.Y) <= WildNumbers.HerdWide / 2) found = Room(at, herd.Life);
        else if (found == Probe.Yes) found = Probe.No;
        if (found == Probe.Later) herd.Places.Enqueue(place);
        if (found != Probe.Yes) return;
        _ = Make(herd, horse, at, horse.Mind.Dice.Between(0, 360));
    }

    /// <summary>Something went wrong as one of them was to come into the world. The other herds go on, and this one tries again later.</summary>
    private void Waits(LiveHerd herd, Exception why)
    {
        herd.WaitsFor = WildNumbers.BornAgain;
        host.Warn($"An animal of the wild herd {herd.Plan.Square} couldn't come into the world, it tries again in {WildNumbers.BornAgain:0} s: {why}");
    }

    /// <summary>One that lives at the water comes into the world where it lies, facing the land.</summary>
    private void Surfaces(LiveHerd herd, HerdHorse horse)
    {
        if (Nearest(Flat.Of(herd.Home)) < 2 * herd.Life.Needs) return;
        var (shore, left) = (herd.Shore ??= new(herd.Home, herd.Life), WildNumbers.LooksPerStep);
        var fits = shore.Look(host, ref left);
        if (fits == Probe.Yes) _ = Make(herd, horse, herd.Home, shore.Faces);
        // Somebody has dug its water away.
        else if (fits == Probe.No) (herd.Shore, herd.WaitsFor) = (null, WildNumbers.ShoreAgain);
    }

    /// <summary>Water that this one doesn't go into.</summary>
    private bool Wet(WorldPosition at, WildLife life) => life.Waters is null && host.Water(at);

    /// <summary>Whether a horse can stand here whichever way it faces: not on a wall, nor beside one with its head in it.</summary>
    private Probe Room(WorldPosition at, WildLife life)
    {
        for (var way = 0; way < 360; way += 90)
        {
            var to = Flat.Of(at).Along(way, life.Reaches);
            var (found, ground) = host.Ground(new(to.X, at.Y + WildNumbers.StepUp, to.Z), 2 * WildNumbers.StepUp);
            if (found == Probe.Yes) found = host.Water(ground) ? Probe.No : host.Clear(at with { Y = at.Y + Chest }, ground with { Y = ground.Y + Chest });
            if (found != Probe.Yes) return found;
        }
        return Probe.Yes;
    }

    private async Task Make(LiveHerd herd, HerdHorse horse, WorldPosition at, double yaw)
    {
        _making = true;
        var world = _world;
        EntityId body;
        try { body = await host.Make(horse.Deal.Coat, at, yaw); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // Nobody waits for this task: what goes wrong in it would be seen nowhere, and tried again in every step.
            Waits(herd, e);
            if (herd is { Freed: true, Visits: false }) _all.Remove(herd);
            return;
        }
        finally { _making = false; }
        if (body.IsNone)
        {
            herd.WaitsFor = 3 * WildNumbers.LooksOutEvery;
            if (herd is { Freed: true, Visits: false }) _all.Remove(herd);
        }
        // The herd has gone meanwhile, or the world.
        else if (world != _world || !_all.Contains(herd) || !herd.Horses.Contains(horse)) host.Remove(body);
        else
        {
            (horse.Body, horse.At, horse.Yaw, horse.Lost, horse.HadBody) = (body, at, yaw, 0, true);
            horse.Begins();
            // A helper may strike before the next LookOut, even when the body took a while to come.
            try { Guard(body); }
            catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"Guarding a new wild animal {body}: {e}"); }
        }
    }

    /// <summary>A horse of this coat that is set free here now lives on here. Not in the water: no wild horse goes in so deep, and it would stay there.</summary>
    internal bool HasRoomFor(string coat, WorldPosition at) =>
        host.Book is not null && Liveries.Find(coat) is { InHerds: true } && Count() < WildNumbers.BodiesAtOnce && !Wet(at, Mounts.Of(coat).Wild!);

    /// <summary>Somebody set their horse free: it stands there as a wild one and trots off. Until nobody sees it any more it can be won again,
    /// by them or by a friend.</summary>
    /// <param name="at">Where it stood, or where its owner stands when it was in its stall.</param>
    /// <param name="yaw">The way it faced, in degrees; null when it was in its stall: then it turns its back on them.</param>
    internal void Release(TamedHorse horse, WorldPosition at, double? yaw)
    {
        if (!HasRoomFor(horse.Coat, at)) return;
        _visitors = host.Visitors();
        var life = Mounts.Of(horse.Coat).Wild!;
        if (_visitors.Count == 0 || Beside(at, life) is not { } place) return;
        // One from its stall doesn't come to stand in somebody's house: it is gone without a goodbye.
        if (yaw is null && host.Clear(place with { Y = place.Y + Chest }, place with { Y = place.Y + OpenOver }) != Probe.Yes) return;
        var deal = new WildHorseDeal(0, 0, (ulong)Random.Shared.NextInt64(), horse.Gifts, Liveries.Known(horse.Coat));
        var from = Flat.Of(_visitors.MinBy(v => Flat.Of(v.At).To(Flat.Of(place)))!.At);
        var way = Flat.Of(place).Along(from.Toward(Flat.Of(place)), life.FleeLeast);
        var free = new LiveHerd(new HerdPlan(HerdSquare.Of(way, life.Map), HerdKind.Field, deal.Seed, 0, 1), new(way.X, place.Y, way.Z), freed: true);
        var one = new HerdHorse(deal, free.Mind.Join(deal));
        one.Mind.Scare = from;
        // One that hunts in the wild knows people now: it sits down when it has run, and is won back with food.
        one.Mind.Tires = life.Hunts is not null;
        one.Mind.Do(WildMood.Running, 2 * WildNumbers.FleeLongest, way, WildPace.Canter);
        free.Horses.Add(one);
        _all.Add(free);
        _ = Make(free, one, place, yaw ?? from.Toward(Flat.Of(place)));
    }

    /// <summary>Metres over the ground: the height a way is looked along at, and up to where nothing may be over a horse that comes from its stall.</summary>
    private const double Chest = 1.1, OpenOver = 12;

    /// <summary>Room for a horse here, or a few steps aside when a player stands on it.</summary>
    private WorldPosition? Beside(WorldPosition at, WildLife life)
    {
        var here = Flat.Of(at);
        if (Nearest(here) >= life.Needs) return at;
        for (var way = 0; way < 360; way += 45)
        {
            var to = here.Along(way, 2 * life.Needs);
            if (Nearest(to) < life.Needs) continue;
            var (found, ground) = host.Ground(new(to.X, at.Y + WildNumbers.StepUp, to.Z), 2 * WildNumbers.StepUp);
            if (found == Probe.Yes && !Wet(ground, life) && host.Clear(at with { Y = at.Y + Chest }, ground with { Y = ground.Y + Chest }) == Probe.Yes) return ground;
        }
        return null;
    }

    /// <summary>Where it is now.</summary>
    private void See(HerdHorse horse, double seconds)
    {
        if (horse.Body.IsNone) return;
        if (host.TransformOf(horse.Body) is { } body) (horse.At, horse.Yaw, horse.Lost) = (body.Position, body.YawDegrees, 0);
        else if ((horse.Lost += seconds) > WildNumbers.LooksOutEvery && !horse.Taken)
        {
            // The game took the body away, or can't say where it is. The horse itself is still one of the herd, and gets another one: this one
            // must not be there then.
            LetGo(horse);
            host.Remove(horse.Body);
            horse.Body = EntityId.None;
        }
    }

    /// <summary>Ends all that goes on with a body, not the horse.</summary>
    private void LetGo(HerdHorse horse)
    {
        if (horse.Ride is { } ride)
        {
            ride.Stop();
            Drains(ride);
        }
        if (horse.Offered is not null) host.Offer(horse.Body, null, EntityId.None, 0, false, static _ => { });
        if (horse.Meal is { } meal) Shown(horse, meal, "it is gone");
        horse.Meal?.Ends();
        horse.Sky?.Ends();
        (horse.Ride, horse.Offered, horse.Meal, horse.Thanks, horse.Cliffs, horse.Sky) = (null, null, null, null, null, null);
        horse.Mind.Hold(false);
    }

    private void Drains(WildRide ride)
    {
        if (ride.View is { Drained: false } view) _draining.Add((view, ride.Player));
    }

    /// <summary>The horse goes out of the world, with its body or, when that lies dead, without it.</summary>
    private void Drop(LiveHerd herd, HerdHorse horse, bool body = true)
    {
        // One that has had enough for today stays away, even if nobody is left to see it go.
        if (!herd.Freed && horse.Play is { GoneToday: true }) host.Book?.Flees(herd.Plan.Square);
        // Whatever goes wrong with one part of it: its body goes too, and with that what its game has put into the world.
        try { LetGo(horse); }
        finally
        {
            herd.Horses.Remove(horse);
            herd.Mind.Drop(horse.Mind);
            try
            {
                if (horse.Body.IsNone) { }
                else if (body) host.Remove(horse.Body);
                else host.Forget(horse.Body);
            }
            finally { Ends(horse); }
        }
    }

    /// <summary>The same where nobody has to hear of what goes wrong: the others go as well, and so does the step.</summary>
    private void Goes(LiveHerd herd, HerdHorse horse, bool body = true)
    {
        try { Drop(herd, horse, body); }
        catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"One of the wild animals ({horse.Mount.Key}, {horse.Body}) went, and not all of it: {e}"); }
    }

    /// <summary>Something wrong with the tracks takes the tracks away, once, and nothing else.</summary>
    private void Tracks(LiveHerd herd, Prowler hunt, int day, double seconds)
    {
        try { Trail(herd, hunt, day, seconds); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            hunt.Lost = true;
            hunt.Wipes();
            // It hunts all the same whoever comes to where they would have ended.
            if (hunt.Line.Count == 0) hunt.Takes(day, HunterTracks.Line(herd.Life.Hunts!, Flat.Of(herd.Home), herd.Plan.Seed, day), herd.Home.Y);
            host.Warn($"The tracks of a wild animal ({herd.Life.Map}, {herd.Plan.Square}) are taken away, something went wrong with them: {e}");
        }
    }

    /// <summary>Something went wrong with one of them. It would go wrong in every step from here on, nothing that comes after it in a step would be done, and after five errors in a minute Kiln switches the
    /// whole mod off: this one goes, whoever sits on it is let down, and the others go on. The world's record doesn't count it as lost.
    /// One that plays its own game lives alone and would be back in a moment: it stays away for the day.</summary>
    private void Breaks(LiveHerd herd, HerdHorse horse, Exception why)
    {
        host.Warn($"One of the wild animals ({horse.Mount.Key}, {horse.Body}) is taken away, something went wrong with it: {why}");
        void Surely(Action end)
        {
            try { end(); }
            catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"And as it was taken away: {e.Message}"); }
        }
        var ride = horse.Ride;
        Surely(() => LetGo(horse));
        if (ride?.View is { } view && !_draining.Exists(d => d.View == view)) Surely(() => { view.Stop(); if (!view.Drained) _draining.Add((view, ride.Player)); });
        (horse.Ride, horse.Offered, horse.Meal) = (null, null, null);
        Surely(() => Drop(herd, horse));
        herd.Horses.Remove(horse);
        (herd.Broken ??= []).Add((horse.Deal.Place, horse.Deal.Turn));
        if (herd.Plays && !herd.Freed) Surely(() => host.Book?.Flees(herd.Plan.Square));
    }

    // ------------------------------------------------------------------------------------------------------------ nerves

    private WildVisitor? Visitor(uint id)
    {
        foreach (var visitor in _visitors)
            if (visitor.Id == id) return visitor;
        return null;
    }

    private WildVisitor? Visitor(EntityId player) => Visitor(_visitors, player);

    private static WildVisitor? Visitor(IReadOnlyList<WildVisitor> visitors, EntityId player)
    {
        foreach (var visitor in visitors)
            if (visitor.Entity == player) return visitor;
        return null;
    }

    private void Think(HerdBook book, double seconds)
    {
        if (_all.Count == 0 && _lingers.Count == 0)
        {
            _seen = null;
            return;
        }
        _visitors = host.Visitors();
        Lingers();
        _passers = [];
        foreach (var visitor in _visitors)
        {
            var at = Flat.Of(visitor.At);
            var went = _steps.TryGetValue(visitor.Id, out var last) ? last.At.To(at) / seconds : 0;
            // Somebody who travelled here didn't run here.
            if (went > 4 * WildNumbers.SprintsFrom) went = 0;
            _steps[visitor.Id] = (at, went);
            if (visitor.Up) _passers.Add(new Passer(visitor.Id, at, went, visitor.Sneaks, visitor.Armed, Keeps: last.Speed >= WildNumbers.SprintsFrom, Above: visitor.At.Y));
        }
        foreach (var gone in _steps.Keys.Where(id => Visitor(id) is null).ToArray()) _steps.Remove(gone);
        _seen = _passers.ConvertAll(passer => new SkySeen(new(passer.At.X, passer.Above, passer.At.Z), WildNerves.Noise(passer)));
        foreach (var herd in _all)
        {
            foreach (var horse in herd.Horses.ToArray())
                if (!horse.Body.IsNone && !horse.Taken && host.IsDead(horse.Body))
                {
                    if (!herd.Freed) book.Lose(herd.Plan, horse.Deal);
                    Goes(herd, horse, body: false);
                }
            foreach (var horse in herd.Horses) Bonds(horse, seconds);
            var ran = herd.Horses.Where(h => h.Mind.Mood == WildMood.Running).ToHashSet();
            herd.Mind.Think(seconds, Around(herd), mind => herd.Horses.Find(h => h.Mind == mind) is { Body.IsNone: false } h ? Flat.Of(h.At) : null);
            Ran(herd, ran, seconds);
            // Whoever sneaks, or only had a weapon out, was not too quick. Of one that flies off they read where to (SaysWhere).
            if (herd.Mind.RanFrom is { Gear: > Gear.Sneaks } who && Visitor(who.Id) is { } quick && !herd.Horses.Exists(static h => h.Sky is not null))
                host.TooQuick(quick.Entity);
        }
    }

    /// <summary>Everybody as this herd has them: who flies over it is as far off as they are high.</summary>
    private List<Passer> Around(LiveHerd herd)
    {
        var (ground, count) = (0.0, 0);
        foreach (var horse in herd.Horses)
            if (!horse.Body.IsNone) (ground, count) = (ground + horse.At.Y, count + 1);
        ground = count > 0 ? ground / count : herd.Home.Y;
        return _passers.ConvertAll(passer => passer with { Above = passer.Above - ground });
    }

    /// <summary>Whose one is that one alone tames (<see cref="IWildPlay.TamedByOne"/>): of one that is at its game that says so, afterwards it is whoever has won it, however long their stable has no room, or goes on
    /// taming it. 0: anybody's, or they are dead or gone.</summary>
    private uint KeeperOf(HerdHorse horse) =>
        horse.Play is { TamedByOne: true } play && (horse.Plays ? play.Keeps : horse.WonBy != 0 ? horse.WonBy : horse.Bond.Tamer) is not 0 and var keeper && Visitor(keeper) is { Up: true } ? keeper : 0;

    private void Bonds(HerdHorse horse, double seconds)
    {
        if (horse.Play is { TamedByOne: true } alone) horse.Others.Look(seconds, KeeperOf(horse), horse.At, Now(), other => host.Tell(other, StableReply.No(alone.TakenLine).On(horse.Mount)));
        if (horse.Plays) return;
        var friend = horse.Bond.Friend != 0 ? Visitor(horse.Bond.Friend) : null;
        var loud = _passers.Exists(p => p.Id == horse.Bond.Friend && WildNerves.Noise(p) > WildNumbers.Sneaking);
        var full = horse.Bond.Full;
        horse.Bond.Tick(seconds, friend is { Up: true } there ? horse.Aloft ? there.At.DistanceTo(horse.At) : Flat.Of(there.At).To(Flat.Of(horse.At)) : null, horse.Mind.Fear < WildNumbers.WatchFrom && !loud);
        if (horse.Bond.Full && !full) Says(horse, Call.Trusts);
        horse.Mind.Trusts = horse.Bond.Friend == 0 ? null : (horse.Bond.Friend, horse.Bond.Trust);
        if (horse.WonBy != 0 && horse.Bond.Friend != horse.WonBy) horse.WonBy = 0;
        if (horse.Aloft) return;
        SaysSated(horse, friend);
        Purrs(horse, seconds);
        if (horse.Meal is not { } meal) return;
        // Somebody hit it meanwhile, and it runs.
        if (horse.Mind.Mood != WildMood.Held)
        {
            Shown(horse, meal, "it ran before it ate");
            meal.Ends();
            horse.Meal = null;
            return;
        }
        Follows(horse, meal);
        // It comes up to the hand first. Where it can't, it eats where it stands, and turns to them for it.
        if (horse.Mind.Acted <= 0 && (meal.Comes += seconds) >= (horse.Walk.Busy ? WildNumbers.EatsAtLast : WildNumbers.EatsAnyway))
            horse.Mind.Do(WildMood.Held, 0, faces: meal.Stood, act: horse.Mind.Sits ? horse.Life.Hunts!.SitsDown : horse.Life.Acts.EatHand);
        Sups(horse, meal);
        // Fear is stronger than hunger.
        var ate = horse.Mind is { Acted: > 0, Done: true } && horse.Mind.Act == horse.Life.Acts.EatHand;
        if (!ate && horse.Mind.Fear < WildNumbers.BoltFrom) return;
        Shown(horse, meal, "it was frightened before it ate");
        meal.Ends();
        horse.Meal = null;
        // One that sits has eaten sitting, and sits on.
        if (ate && horse.Mind.Sits)
        {
            horse.Mind.Do(WildMood.Looking, 0, act: horse.Life.Hunts!.Sitting);
            horse.Purrs = horse.Life.Hunts.Purrs.First;
        }
        else if (horse.Ride is null) horse.Mind.Hold(false);
    }

    /// <summary>They have gone a step on while it was coming: it comes to where they stand now.</summary>
    private void Follows(HerdHorse horse, HandMeal meal)
    {
        if (meal.Told || Visitor(meal.From) is not { Up: true } who || Flat.Of(who.At).To(meal.Stood) <= WildNumbers.HandSlack * 2 || !IsBeside(horse, who) || saddle.Walks(who.Entity)) return;
        meal.Stood = Flat.Of(who.At);
        if (horse.Mind.Meets is not null && horse.Mind.Acted <= 0) horse.Mind.Eat(meal.Stood, horse.Mind.Act);
    }

    /// <summary>Near enough to feed it, and a step more: the prompt they pressed was some moments old.</summary>
    private static bool IsBeside(HerdHorse horse, in WildVisitor who) => SkinOf(horse, who) <= Hand.ArmTo(horse.Mount) + 1 && Math.Abs(who.At.Y - horse.At.Y) <= Hand.Slope;

    /// <summary>
    /// Whoever feeds it holds their hand out from its last step to it on, until its lips have left it: before its mouth, where it has come as it should, and else towards it. So whoever pressed
    /// the key always sees themselves do it, unless they have walked off, and then that stands in the log.
    /// </summary>
    private void HoldsOut(HerdHorse horse)
    {
        if (horse.Meal is not { } meal) return;
        if (horse.Mind.Act != horse.Life.Acts.EatHand) meal.Ends();
        else if (horse.Mind.Acted > 0 || horse.Mind.Nears || meal.Told) HoldsOut(horse, meal);
    }

    private void HoldsOut(HerdHorse horse, HandMeal meal)
    {
        var who = Visitor(meal.From);
        if (!meal.Told)
        {
            if (who is not { Up: true } here) Shown(horse, meal, "they are gone, or down");
            else if (Sits(here.Entity)) Shown(horse, meal, "they sit on something");
            else if (!IsBeside(horse, here)) Shown(horse, meal, $"they have walked off, {Flat.Of(here.At).To(Flat.Of(horse.At)):0.0} m from it");
            else HoldsOut(horse, meal, here);
        }
        if (!meal.Shows) return;
        // With the clip on them their feet would slide.
        if (who is not { Up: true } still || Flat.Of(still.At).To(meal.Stood) > WildNumbers.HandSlack * 4 || meal.Gave && saddle.Walks(still.Entity)) meal.Ends();
        else if (horse.Mind.Acted >= horse.Life.Acts.TakesIt) meal.Gives();
    }

    private void HoldsOut(HerdHorse horse, HandMeal meal, in WildVisitor who)
    {
        var (hand, why) = host.HoldsOut(who.Entity, meal.Item, WildPoses.OffersTo(horse.Mount));
        if (hand is null)
        {
            Shown(horse, meal, why ?? "nobody says why");
            return;
        }
        meal.Holds(hand, saddle.HoldWalk(who.Entity), saddle.HoldDodge(who.Entity));
        // As they stand in this very step, and not as they were last looked at: turned there, they would jump back.
        var body = saddle.TransformOf(who.Entity);
        var at = body?.Position ?? who.At;
        var (they, it) = (Flat.Of(at), Flat.Of(horse.At));
        meal.Stood = they;
        // The clip holds it out before them. Whoever stood with their side to it turns to it.
        var off = body is { } stands ? Handling.Off(they.Toward(it), stands.YawDegrees) : 0;
        if (Math.Abs(off) > WildNumbers.HandTurns) host.Puts(who.Entity, at, they.Toward(it));
        Shown(horse, meal, null, FormattableString.Invariant($"{they.To(it) - horse.Life.ComesTo:+0.00;-0.00} m from its place, {meal.Comes:0.0} s after the key, {(meal.Item == 0 ? "with nothing to be seen in it" : "with the food in it")}{(Math.Abs(off) > WildNumbers.HandTurns ? $", turned by {off:0}\u00b0" : "")}"));
    }

    /// <summary>One line for each time somebody feeds one: whether they were seen to do it, and why not. The first one counts.</summary>
    private void Shown(HerdHorse horse, HandMeal meal, string? whyNot, string how = "")
    {
        if (meal.Told) return;
        meal.Told = true;
        host.Info(whyNot is null ? $"Player {meal.From} feeds the wild {horse.Mount.Key} {horse.Body}: their hand is held out, {how}." : $"Player {meal.From} feeds the wild {horse.Mount.Key} {horse.Body}: no hand is held out, for {whyNot}.");
    }

    private void Says(HerdHorse horse, Call call)
    {
        if (horse.Mount.Voice.CueOf(call) is { } cue) host.Sound(horse.Body, cue);
    }

    /// <summary>A horse that has eaten enough has no prompt to feed it any more. Its friend reads what it waits for, each time they come to it.</summary>
    private void SaysSated(HerdHorse horse, WildVisitor? friend)
    {
        var far = friend is { Up: true } who ? Flat.Of(who.At).To(Flat.Of(horse.At)) : double.MaxValue;
        if (!horse.Bond.Sated || horse.Bond.Full || far > WildNumbers.NearnessWithin) horse.SaidSated = false;
        else if (!horse.SaidSated && SkinOf(horse, friend!.Value) <= Hand.ArmTo(horse.Mount) && Hand.OnOneGround(horse.At, friend!.Value.At, host.FromAbove) == Probe.Yes)
        {
            horse.SaidSated = true;
            host.Tell(friend!.Value.Entity, StableReply.Done("wild/sated").On(horse.Mount));
        }
    }

    /// <summary>Who began to run now: that costs its trust, and one of the herd calls.</summary>
    private void Ran(LiveHerd herd, HashSet<HerdHorse> before, double seconds)
    {
        herd.Quiet = Math.Max(0, herd.Quiet - seconds);
        foreach (var horse in herd.Horses)
        {
            if (horse.Mind.Mood != WildMood.Running || before.Contains(horse)) continue;
            if (!horse.Forgiven) horse.Bond.Frightened();
            horse.Forgiven = false;
            if (herd.Quiet > 0) continue;
            herd.Quiet = WildNumbers.CallsAgain;
            Says(horse, Call.Flees);
        }
    }

    /// <summary>Whether a hit on one of these horses counts. Asked in the middle of the game's own work on the hit: no body, prompt or clip
    /// is touched here, only what the horse wants from now on.</summary>
    /// <param name="player">Who hits it, or none when it isn't a player.</param>
    internal bool MayBeHit(EntityId body, EntityId player)
    {
        if (Find(body, out var herd) is not { } horse) return !player.IsNone;
        // Animals and enemies have nothing to do with them, and nobody shoots a horse from under its rider, or one that thanks whoever has won it.
        if (player.IsNone || horse.Ride is not null || horse.Taken || horse.Thanks is not null) return false;
        // One with a game of its own only takes note: what it does about it comes in its next step.
        if (horse.Play is { } play)
        {
            // Nobody loses what they have done for it to somebody else's blow. That one is told so with the herd's next look.
            if (!(horse.Plays && play.Brawls) && KeeperOf(horse) is not 0 and var keeper && Visitor(player) is { } other && other.Id != keeper)
            {
                horse.Others.Struck(other.Id);
                return false;
            }
            var counts = host.Rules.WildCanBeHurt;
            if (counts) horse.Bond.Hurt();
            if (Visitor(player) is { } hitter) play.Hurt(hitter.Id);
            return counts;
        }
        var at = Flat.Of(horse.At);
        var from = Visitor(player) is { } who ? Flat.Of(who.At) : at.Along(horse.Yaw + 180, 1);
        var hurts = host.Rules.WildCanBeHurt;
        if (hurts) horse.Bond.Hurt();
        // Whoever holds their hand out takes it back in the next step.
        horse.Forgiven = hurts;
        horse.Mind.Hold(false);
        var ran = herd!.Horses.Where(h => h.Mind.Mood == WildMood.Running).ToHashSet();
        herd.Mind.Bolt(horse.Mind, from, at, herd: true);
        Ran(herd, ran, 0);
        return hurts;
    }

    /// <summary>The share of a hit that counts, 0 to 1: as <see cref="MayBeHit"/>, and one at its game may take only part of it.</summary>
    internal double Counts(EntityId body, EntityId player)
    {
        if (!MayBeHit(body, player)) return 0;
        return Find(body) is { Plays: true, Play: { } play } && Visitor(player) is { } who ? Math.Clamp(play.Takes(who.Id), 0, 1) : 1;
    }

    private readonly LeastHealth _least = new();
    private ulong _step;

    /// <summary>So much of a blow it takes at the most, for what is to be left of it now (<see cref="IWildPlay.Spares"/>).</summary>
    /// <param name="before">Its health before the blow, and all it can have; below 0 when nobody knows.</param>
    internal int MostOf(EntityId body, int amount, int before, int max) =>
        Find(body) is { Plays: true, Play: { Spares: > 0 and var spares } } ? _least.Takes(body, _step, amount, before, max, Math.Min(spares, 1)) : amount;

    // ------------------------------------------------------------------------------------------------------------- steps

    private void Go(LiveHerd herd, HerdHorse horse, SaddleTick tick)
    {
        // It is in somebody's stable, and its body was lost before they came down with it: it gets no other one here.
        if (horse is { Kept: not null, Taken: false, Body.IsNone: true })
        {
            Goes(herd, horse);
            return;
        }
        if (Plays(herd, horse, tick.DeltaSeconds) || horse.Body.IsNone) return;
        if (horse.Ride is { } ride)
        {
            ride.Tick(tick, SaddleHoldsCamera(ride.Player) || StillDrains(ride.Player));
            Wins(herd, horse, ride);
            if (!ride.Over && ride is { TakesBack: true, TakesBackSaid: false } && saddle.PlayerCharacterOf(ride.Player) == ride.Character)
            {
                ride.TakesBackSaid = true;
                host.Tell(ride.Player, StableReply.No(horse.Life.Soars is null ? "wild/to-bank" : "wild/carries-down").On(horse.Mount));
            }
            // One of these sets them down where it is, and that can take a while.
            if (ride is { End: WildRideEnd.Stopped, StoppedSaid: false, Run.LetGo: true } && saddle.PlayerCharacterOf(ride.Player) == ride.Character)
            {
                ride.StoppedSaid = true;
                host.Tell(ride.Player, StableReply.No("wild/no-way").On(horse.Mount));
            }
            if (ride.Over) After(herd, horse, ride);
            // It may be in a stable by now.
            if (!herd.Horses.Contains(horse)) return;
        }
        // One that is being taken into a stable comes to a stand meanwhile, as one does that is held.
        else if (horse.Lost <= 0 && !Soars(herd, horse, tick.DeltaSeconds)) Walks(horse, tick.DeltaSeconds);
        LooksForCliffs(horse, tick.DeltaSeconds);
        Thanked(herd, horse, tick.DeltaSeconds);
        // It may have gone into a stable in this very step: no prompt goes onto a body that isn't there.
        if (!herd.Horses.Contains(horse)) return;
        HoldsOut(horse);
        Offers(horse);
    }

    private void Walks(HerdHorse horse, double seconds)
    {
        var step = horse.Walk.Next(seconds, Flat.Of(horse.At), horse.Yaw, horse.Mind, horse.Ahead ??= AheadOf(horse), host.IsExact(horse.Body));
        if (!host.Steer(horse.Body, step)) horse.Walk.Waits();
    }

    private Func<double, Probe> AheadOf(HerdHorse horse) => yaw => Ahead(horse, yaw);

    /// <summary>Whether it can go on in this direction for the next few metres: the faster it is the more of them.</summary>
    private Probe Ahead(HerdHorse horse, double yaw)
    {
        var far = WildNumbers.Stride + Math.Max(0, horse.Walk.Pace - horse.Mount.Reins.Walk) * WildNumbers.LooksOn;
        var up = WildNumbers.StepUp * far / WildNumbers.Stride;
        var to = Flat.Of(horse.At).Along(yaw, far);
        var (found, ground) = host.Ground(new(to.X, horse.At.Y + up, to.Z), 2 * up);
        if (found != Probe.Yes) return found;
        return Wet(ground, horse.Life) ? Probe.No : host.Clear(horse.At with { Y = horse.At.Y + Chest }, ground with { Y = ground.Y + Chest });
    }

    // ------------------------------------------------------------------------------------------------ between two who trust

    /// <summary>The prompt on it, for the nearest player on foot. A horse that is afraid, eats or is busy has none.</summary>
    private void Offers(HerdHorse horse)
    {
        var offer = Offer(horse);
        if (offer == horse.Offered) return;
        horse.Offered = offer;
        host.Offer(horse.Body, offer?.Key, offer?.Reader ?? EntityId.None, Math.Max(horse.Life.PromptsWithin, Hand.Farthest(horse.Mount)), horse.Plays, horse.Accepts ??= AcceptsOf(horse));
    }

    private Action<EntityId> AcceptsOf(HerdHorse horse) => player => _ = Accepts(horse, player);

    private (string Key, EntityId Reader)? Offer(HerdHorse horse, IReadOnlyList<WildVisitor>? players = null)
    {
        if (horse.Plays) return horse.Busy ? null : horse.Play!.Offer(players ?? Now());
        if (horse.Busy || horse.Eats || horse.Aloft || horse.Bond.CalmsIn > 0 || horse.Mind.Mood is WildMood.Running or WildMood.Leaving) return null;
        (string Key, EntityId Reader)? nearest = null;
        var least = double.MaxValue;
        // One with a game has a prompt for the one who played it, or has won it, and for nobody else, whoever stands nearer: they are told that somebody tames it.
        var keeper = KeeperOf(horse);
        foreach (var visitor in players ?? _visitors)
        {
            var far = SkinOf(horse, visitor);
            if (!visitor.Up || far >= least || far > Hand.ArmTo(horse.Mount) || keeper != 0 && visitor.Id != keeper || Sits(visitor.Entity)) continue;
            // Whoever stands behind it, or over or under a ledge, doesn't keep the one within reach from feeding it.
            var key = OfferTo(horse, visitor.Id);
            if (key is not null && !Hand.Reaches(horse.Mount, key, horse.At, horse.Yaw, visitor.At)) continue;
            if (Hand.OnOneGround(horse.At, visitor.At, host.FromAbove) != Probe.Yes) continue;
            (nearest, least) = (key is null ? null : (key, visitor.Entity), far);
        }
        return nearest;
    }

    private static double SkinOf(HerdHorse horse, in WildVisitor who) => Hand.Skin(horse.Mount, Hand.On(horse.At, horse.Yaw, who.At));

    /// <summary>What it has for one of those who stand beside it.</summary>
    private static string? OfferTo(HerdHorse horse, uint who)
    {
        if (horse.WonBy == who) return "prompt/take-along";
        if (horse.Play is not null && horse.Life.Plays is { Eats: false }) return null;
        // It gets up for the one it trusts.
        if (horse.Bond.Full && horse.Mind.Sits) return null;
        if (horse.Bond.Friend != who || !horse.Bond.Sated) return "prompt/feed";
        // It takes no more food from its friend, only their company: SaysSated tells them.
        return horse.Bond.Full ? horse.Life.Bucks ? "prompt/get-on" : "prompt/take-along" : null;
    }

    /// <summary>On a mount outside both the stable's saddles and these herds.</summary>
    internal Func<EntityId, bool> OthersCarry { get; set; } = static _ => false;

    private bool Sits(EntityId player) => host.Rides(player) || OthersCarry(player) || Carries(player);

    /// <summary>They are on one of these, or are getting on or off.</summary>
    internal bool Carries(EntityId player) => RiddenBy(player) is not null;

    /// <summary>This body is a wild animal of ours that somebody is taming right now (its game, food, trust, ride, or being taken into a stable).</summary>
    internal bool IsBeingTamed(EntityId body) => Find(body) is { } horse &&
        (horse.Plays || horse.Ride is not null || horse.Meal is not null || horse.Pays || horse.Taken || horse.Thanks is not null || horse.WonBy != 0 || horse.Bond.Friend != 0 || horse.Bond.Tamer != 0);

    /// <summary>Everybody who sits on one now, and on which.</summary>
    internal IEnumerable<(EntityId Rider, EntityId Body)> OnBacks()
    {
        foreach (var herd in _all)
            foreach (var horse in herd.Horses)
                if (horse.Ride is { Seated: true } ride) yield return (ride.Player, ride.Horse.Horse);
    }

    /// <summary>The command to get down, given on one of these. False: they are on none.</summary>
    internal bool LetsGo(EntityId player)
    {
        if (RiddenBy(player)?.Ride is not { } ride) return false;
        return ride.LetsGo = true;
    }

    private bool RefreshVisitors(EntityId player)
    {
        try
        {
            _visitors = host.Visitors();
            _now = null;
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            host.Warn($"Looking for {player} at a wild animal: {e}");
            return false;
        }
    }

    /// <summary>For a press or a payment: who is still there and where they are now.</summary>
    private WildVisitor? Here(EntityId player) => RefreshVisitors(player) ? Visitor(player) : null;

    /// <summary>The winning character as they stand in the game now; null when they left, even if somebody else has taken their slot.</summary>
    private WildVisitor? Winner(EntityId player, uint winner, CharacterKey character)
    {
        if (!RefreshVisitors(player)) return null;
        var who = Visitor(player);
        if ((who is not { } there || winner != 0 && there.Id != winner) && winner != 0) who = Visitor(winner);
        if (who is not { } found) return null;
        if (winner != 0 && found.Id != winner) return null;
        if (!character.IsNone && saddle.PlayerCharacterOf(found.Entity) != character) return null;
        return found;
    }

    /// <summary>A player pressed the key at a horse. Who it is and how near they are is asked anew: the prompt is some steps old.</summary>
    internal async Task Accepts(HerdHorse horse, EntityId player)
    {
        if (Find(horse.Body) != horse) return;
        // Between two looks someone can step behind it, and the player at its mouth may be somebody else.
        if (!RefreshVisitors(player)) return;
        var players = horse.Plays ? Active(_visitors) : _visitors;
        if (Visitor(players, player) is not { Up: true } who || Offer(horse, players) is not { } offer) return;
        // One at its game says itself for whom its prompt is.
        if (horse.Plays ? offer.Reader != player : !IsBeside(horse, who)) return;
        if (Sits(player)) host.Tell(player, StableReply.No("horse/get-down-first").On(horse.Mount));
        else if (host.MayTame(player) is { Ok: false } full) host.Tell(player, full.On(horse.Mount));
        else if (!horse.Bond.MayTame(who.Id) || !horse.Plays && KeeperOf(horse) is not 0 and var keeper && keeper != who.Id) host.Tell(player, StableReply.No(horse.Play?.TakenLine ?? "wild/taken").On(horse.Mount));
        else if (horse.Plays) horse.Play!.Accepts(who);
        else if (horse.Bond.Friend == who.Id && horse.Bond.Sated && !horse.Bond.Full && horse.WonBy != who.Id) host.Tell(player, StableReply.Done("wild/sated").On(horse.Mount));
        else if (offer.Reader == player)
        {
            // Their food would be gone for one that nobody can get on.
            if (offer.Key == "prompt/feed" && horse.Life.Bucks && SeatParts.Refuses(saddle, player, horse.Body) is { } missing) host.Tell(player, missing.On(horse.Mount));
            else if (offer.Key == "prompt/feed") await Feeds(horse, who);
            else if (offer.Key == "prompt/get-on") GetsOn(horse, who);
            else if (offer.Key == "prompt/take-along") await Takes(horse, who.Entity, who.Id, saddle.PlayerCharacterOf(who.Entity) ?? CharacterKey.None);
        }
    }

    private async Task Feeds(HerdHorse horse, WildVisitor who)
    {
        horse.Pays = true;
        WildMeal? meal;
        try { meal = await host.TakeMeal(who.Entity, horse.Life); }
        finally { horse.Pays = false; }
        if (meal is null)
        {
            host.Tell(who.Entity, StableReply.No("wild/no-food").On(horse.Mount));
            return;
        }
        // It ran or flew up while the food came out of the bag, the feeder left or somebody else was faster.
        if (Find(horse.Body) != horse || horse.Busy || horse.Plays || horse.Aloft || horse.Mind.Mood is WildMood.Running or WildMood.Leaving ||
            Here(who.Entity) is not { Up: true } here || here.Id != who.Id || !horse.Bond.Begin(who.Id))
        {
            meal.GiveBack();
            return;
        }
        horse.Bond.Fed(meal.Worth);
        horse.Purrs = 0;
        horse.Meal = new(here, meal.Item);
        if (horse.Mind.Tires) EatsSitting(horse, Flat.Of(here.At));
        else horse.Mind.Eat(Flat.Of(here.At));
    }

    /// <summary>False: it came to nothing, and they were told why.</summary>
    private bool GetsOn(HerdHorse horse, WildVisitor who)
    {
        var player = who.Entity;
        // First what helps: Kiln may call riding off for the same reason.
        if (SeatParts.Refuses(saddle, player, horse.Body) is { } missing)
        {
            host.Tell(player, missing.On(horse.Mount));
            return false;
        }
        if (horse.Play is NestMind && saddle.Air is null || !saddle.RidingAvailable(out _))
        {
            host.Tell(player, StableReply.No("ride/off").On(horse.Mount));
            return false;
        }
        if (saddle.PlayerCharacterOf(player) is not { } character || saddle.CaptureEndpoint(horse.Body) is not { } parent || saddle.CaptureEndpoint(player) is not { } rider)
        {
            host.Info(SaddlePolicy.NoSeat(player, horse.Body, saddle.PlayerCharacterOf(player) is null ? "Kiln doesn't know their character"
                : saddle.CaptureEndpoint(horse.Body) is null ? "Kiln can't name the animal's body" : "Kiln can't name the player's body"));
            host.Tell(player, StableReply.No("ride/unconfirmed").On(horse.Mount));
            return false;
        }
        if (!horse.Bond.Begin(who.Id)) return false;
        var body = horse.Body;
        bool IsCurrent() => saddle.PlayerCharacterOf(player) == character &&
            saddle.CaptureEndpoint(player) is { } p && p.Equals(rider) && saddle.CaptureEndpoint(body) is { } h && h.Equals(parent);
        horse.Mind.Hold(true);
        horse.Sky?.Ends();
        horse.Sky = null;
        host.Rest(horse.Body);
        var seed = WildDice.Mix(horse.Deal.Seed, 6, horse.Tries++, (ulong)Random.Shared.Next());
        // One with a game of its own may throw them in a way of its own.
        var bucking = horse.Play?.Rides(horse.Deal.Rarity) is { } own ? new Bucking(seed, own.Kind, host.Rules.WildHard, own.Row)
            // Where nothing can fly, one with wings bucks on its place.
            : horse.Life.Soars is not null && saddle.Air is null ? new Bucking(seed, horse.Life.Of(horse.Deal.Rarity), host.Rules.WildHard, null)
            : new Bucking(seed, horse.Deal.Rarity, host.Rules.WildHard, horse.Life);
        horse.Ride = new WildRide(saddle, BodyOf(horse), player, character, parent, bucking, IsCurrent, log);
        if (horse.Ride.Run is SkyRide up)
        {
            (up.May, up.Deadly) = (at => MayStand(horse.Life, at), host.Deadly);
            if (horse.Play is NestMind nest) up.Nest = new(horse.Life.Nests!, nest.Ledge, saddle, host.Deadly);
        }
        // In this very step: what it showed in its game went with the reins.
        horse.Ride.Run?.Climbs();
        RunsOverCliffs(horse);
        return true;
    }

    /// <summary>The player is off its back again.</summary>
    private void After(LiveHerd herd, HerdHorse horse, WildRide ride)
    {
        horse.Ride = null;
        horse.Begins();
        Drains(ride);
        horse.Mind.Hold(false);
        var plays = PlaysOn(horse, ride.End);
        var isUp = IsLeftUpThere(herd, horse, ride);
        var same = saddle.PlayerCharacterOf(ride.Player) == ride.Character;
        if (ride.End == WildRideEnd.Won)
        {
            horse.WonBy = horse.Bond.Friend;
            if (!isUp) Thanks(herd, horse, ride.Player, horse.WonBy, ride.Character);
            else if (horse.Kept is not null) _ = ComesLater(herd, horse, ride.Player, horse.WonBy, ride.Character);
        }
        else if (plays && ride.End == WildRideEnd.Threw)
        {
            if (same) host.Tell(ride.Player, StableReply.No(ride.Run is { LetGo: true } || ride is { TakesBackSaid: true, Run.Brought: false } ? "wild/let-go"
                : ride.TakesBackSaid ? "wild/shaken-off" : "wild/threw").On(horse.Mount));
        }
        else if (ride.End == WildRideEnd.Threw)
        {
            horse.Bond.Threw();
            horse.Forgiven = true;
            var at = Flat.Of(horse.At);
            var ran = herd.Horses.Where(h => h.Mind.Mood == WildMood.Running).ToHashSet();
            herd.Mind.Bolt(horse.Mind, Visitor(horse.Bond.Friend) is { } who && Flat.Of(who.At).To(at) > 0.3 ? Flat.Of(who.At) : at.Along(horse.Yaw + 180, 1), at, herd: false);
            Ran(herd, ran, 0);
            if (same) host.Tell(ride.Player, StableReply.No("wild/threw").On(horse.Mount));
        }
        else if (ride.Refused is { } why)
        {
            if (same) host.Tell(ride.Player, why.On(horse.Mount));
        }
        // It found no way to run with them. That is nobody's fault: they can try again at once.
        else if (ride is { End: WildRideEnd.Stopped, StoppedSaid: false } && same) host.Tell(ride.Player, StableReply.No("ride/not-now").On(horse.Mount));
    }

    /// <summary>It comes to whoever has won it, and shows them that it likes them, before it goes with them. One that has nothing of the kind goes at once.</summary>
    private void Thanks(LiveHerd herd, HerdHorse horse, EntityId player, uint winner, CharacterKey character)
    {
        if (Winner(player, winner, character) is not { } who)
        {
            if (horse.Kept is not null) Goes(herd, horse);
            return;
        }
        if (horse.Life.Thanks is not { } act || !who.Up)
        {
            _ = Takes(horse, who.Entity, winner, character);
            return;
        }
        horse.Thanks = (who.Entity, winner, character, 0);
        horse.Mind.Meet(WildMood.Held, Flat.Of(who.At), act);
    }

    private void Thanked(LiveHerd herd, HerdHorse horse, double seconds)
    {
        if (horse.Thanks is not { } thanks) return;
        horse.Thanks = thanks with { For = thanks.For + seconds };
        // It may not get to them, or something else has come over it.
        if (horse.Mind is { Mood: WildMood.Held, Done: false } && thanks.For < WildNumbers.ThanksMost && !horse.Body.IsNone) return;
        horse.Thanks = null;
        if ((thanks.Winner == 0 || horse.WonBy == thanks.Winner) && Winner(thanks.Player, thanks.Winner, thanks.Character) is { } who)
            _ = Takes(horse, who.Entity, thanks.Winner, thanks.Character);
        else if (horse.Kept is not null) Goes(herd, horse);
        else horse.Mind.Hold(false);
    }

    /// <summary>It is theirs. When their stable has no room it stays here, and waits for them a while.</summary>
    private async Task Takes(HerdHorse horse, EntityId player, uint winner = 0, CharacterKey character = default)
    {
        if (winner != 0 || !character.IsNone)
        {
            if (Winner(player, winner, character) is not { } who)
            {
                if (horse.Kept is not null && _all.Find(h => h.Horses.Contains(horse)) is { } lost) Goes(lost, horse);
                return;
            }
            player = who.Entity;
        }
        if (character.IsNone) character = saddle.PlayerCharacterOf(player) ?? CharacterKey.None;
        horse.Taken = true;
        horse.Mind.Hold(true);
        var body = horse.Body;
        var world = _world;
        var result = default(TameResult);
        try
        {
            result = await host.Take(player, new WildHorse(body, horse.Deal.Coat, horse.Deal.Gifts, horse.At, horse.Yaw, host.ShareOf(body), Leaves, HandsOver, horse.Kept ?? Guid.Empty));
        }
        finally
        {
            horse.Taken = false;
            if (world == _world && Find(body) == horse) horse.Mind.Hold(false);
        }
        var same = character.IsNone || saddle.PlayerCharacterOf(player) == character;
        if (horse.Kept is not null && !result.Reply.Ok)
        {
            // It is in their stable already. It can't go there on its own feet now, so its owner calls it from there.
            var gone = result.Reply.Key == "stable/not-here";
            host.Warn($"The {horse.Mount.Key} {body} of {player} can't stay with them where they came down ({result.Reply.Key}){(gone ? "" : ": it waits in their stable")}.");
            if (world == _world && _all.Find(h => h.Horses.Contains(horse)) is { } herd) Goes(herd, horse);
            if (same) host.Tell(player, gone ? result.Reply : StableReply.No("horse/at-home", new TextKey("horse/yours")).On(horse.Mount));
        }
        else if (same && result.Reply.Key is { Length: > 0 }) host.Tell(player, result.Reply);

        void Leaves()
        {
            // The world it lived in may have ended while the stable was busy: the book of the next one says nothing of it.
            if (world != _world || _all.Find(h => h.Horses.Contains(horse)) is not { } herd) return;
            if (!herd.Freed) host.Book?.Lose(herd.Plan, horse.Deal);
            Drop(herd, horse);
        }

        // As long as it is being taken it stays one of the herd, without a body.
        Action? HandsOver()
        {
            if (world != _world || Find(body) != horse) return null;
            LetGo(horse);
            horse.Mind.Hold(true);
            if (host.HandOver(body) is not { } takesBack) return null;
            horse.Body = EntityId.None;
            Guard();
            return () =>
            {
                takesBack();
                if (world == _world)
                {
                    horse.Body = body;
                    horse.Begins();
                    Guard();
                }
                // Its herd has gone with the world.
                else host.Remove(body);
            };
        }
    }

    // ------------------------------------------------------------------------------------------------------- on the screen

    /// <summary>The wild horse a player sees the bars of: the one they sit on, or the nearest beside them.</summary>
    /// <param name="shown">The one on their screen now: it stays until another one is clearly nearer.</param>
    internal WildSight? SeenBy(EntityId player, EntityId shown = default)
    {
        HerdHorse? seen = null;
        var least = double.MaxValue;
        var who = Visitor(player);
        // Once they have the reins of it, it has the bars of one that is theirs (FlownBy).
        if (FlownBy(player) is not null) return null;
        if (RiddenBy(player) is { Taken: false, Body.IsNone: false } theirs) seen = theirs;
        else if (who is { Up: true } there)
            foreach (var herd in _all)
                foreach (var horse in herd.Horses)
                {
                    if (horse.Body.IsNone || horse.Taken || horse.Kept is not null || horse.Plays && horse.Play!.Trust(there.Id) is null) continue;
                    if (horse.Aloft && horse.Play is not NestMind) continue;
                    var at = horse.Aloft && horse.Play is NestMind nest ? nest.Ledge.Home : horse.At;
                    var far = Flat.Of(there.At).To(Flat.Of(at));
                    if (far > (horse.Body == shown ? WildNumbers.BarsWithin + WildNumbers.BarsStay : WildNumbers.BarsWithin)) continue;
                    // The one they tame comes before all others.
                    if (horse.Bond.Friend == there.Id) far -= WildNumbers.BarsWithin;
                    if (horse.Body == shown) far -= WildNumbers.BarsStay;
                    if (far < least) (seen, least) = (horse, far);
                }
        if (seen is null) return null;
        var id = who?.Id ?? 0;
        // On one with nothing to stay on, the bars of a ride have nothing to say.
        var rides = seen.Ride is { } ride && (ride.Bucking.Row.Count > 0 || ride.Run?.Arrived is not null || ride.Run is SkyRide { Nest: not null }) && (ride.Bucks || ride.TakesBack) && ride.Player == player ? ride.Bucking : null;
        var guide = seen.Play?.Guide(id);
        if (seen.Life.Nests is not null) NestGuide(seen, id, ref guide);
        if (seen.Life.Cools is not null) CoolGuide(seen, id, ref guide);
        return new(seen.Body, seen.Deal.Coat, seen.Deal.Gifts, seen.Plays ? seen.Play!.Trust(id) ?? 0 : id != 0 && seen.Bond.Friend == id ? seen.Bond.Trust : 0, id == 0 || !seen.Bond.MayTame(id),
            rides is not null, rides?.Sign, rides?.Grip ?? 1, rides is null ? 0 : seen.Ride!.Run?.Done ?? rides.Done, rides is null ? (byte)0 : seen.Ride!.Number,
            unchecked((byte)(rides?.Decided ?? 0)), rides?.Well ?? false, guide);
    }

    /// <summary>What had this number is on the screen of whoever sits on one of them.</summary>
    internal void Saw(EntityId player, byte number)
    {
        if (RiddenBy(player)?.Ride is { } ride && ride.Player == player) ride.Saw(number);
    }

    /// <summary>Whoever sits on one of them wants its throws answered for them, or answers them.</summary>
    internal void Answers(EntityId player, bool forThem)
    {
        if (RiddenBy(player)?.Ride is { } ride && ride.Player == player) ride.Bucking.Answered = forThem;
    }

    /// <summary>The world ends or the mod unloads. Players first: each gets their body, camera and keys back. No horse stays without the mod.</summary>
    internal void Reset()
    {
        _world++;
        foreach (var asked in _asked.ToArray()) asked.Answer.TrySetResult(StableReply.No("horse/not-ready"));
        _asked.Clear();
        ForgetsFinds();
        foreach (var herd in _all)
        {
            herd.Hunt?.Wipes();
            foreach (var horse in herd.Horses.ToArray()) Goes(herd, horse);
        }
        SaddleCoordinator.Quietly(() => Lingers(all: true));
        NobodyFeeds();
        AllRise();
        _falls?.Dispose();
        (_falls, _now) = (null, null);
        _barred.Clear();
        _refused.Clear();
        _spared.Clear();
        _blows.Clear();
        host.Guard([], []);
        _herds.Clear();
        _all.Clear();
        _searches.Clear();
        _unsure.Clear();
        _steps.Clear();
        _draining.Clear();
        (_visitors, _passers, _seen, _looks, _thinks, _making) = ([], [], null, 0, 0, false);
    }
}
