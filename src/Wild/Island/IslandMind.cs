// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What one that lies in the water like an island is at.</summary>
internal enum Isle
{
    /// <summary>Asleep: nothing says it is an animal.</summary>
    Dozes,
    /// <summary>Somebody gets something out for it: it turns, so that they are before its head.</summary>
    Turns,
    /// <summary>It eats in its sleep, opens an eye at it, or wakes.</summary>
    Eats,
    /// <summary>Struck: in its shell until it dares out.</summary>
    Shut,
    /// <summary>It goes down into the deep, and is gone.</summary>
    Sinks,
    /// <summary>It is in its shell while the enemies that have seen it are kept off it.</summary>
    Hides,
    /// <summary>It comes out of its shell.</summary>
    Opens,
    /// <summary>It trusts: it nudges who fed it and tips its shell to them.</summary>
    Trusts,
    /// <summary>It waits for them to get on.</summary>
    Waits,
    Ridden,
    Won,
}

/// <summary>
/// The game of one that lies asleep in the water like a small island (<see cref="IslandLife"/>). Who feeds it often enough wakes it (<see cref="IFeeding"/>); then it draws into its shell, and the enemies that
/// come for it (<see cref="IRaid"/>) have to be kept off it. Nothing here knows the game: called in every step with where it is and where the players are, it says how it stands or goes.
/// </summary>
internal sealed class IslandMind : IWildPlay
{
    /// <summary>Metres over or under it at the most for somebody to be near it.</summary>
    private const double Level = 2.5;
    /// <summary>Seconds it goes by what it has seen in somebody's bag.</summary>
    private const double Looked = 1;
    /// <summary>It faces who feeds it so well, and is so near to its place for that; and it turns and glides so many seconds at the most.</summary>
    private const double FacesIt = 3, AtItsPlace = 0.1, TurnsAtMost = 4;
    /// <summary>Seconds into a flinch from which the next strike shows again.</summary>
    private const double Again = 0.25;
    /// <summary>Places asked for in one step, at the most, where one more enemy may come from.</summary>
    private const int Places = 8;
    /// <summary>Metres over and under its feet that are asked for ground there, how high somebody's eyes are, and how far and how wide they are taken to see.</summary>
    internal const double Eyes = 1.6;
    private const double Up = 8, Down = 16, Sees = 70, Wide = 0.5;
    /// <summary>Metres over or under it from which they are taken to find their way to it.</summary>
    private const double Climbs = 6;
    /// <summary>So long it looks for a good place that nobody sees, then any on dry ground will do; and so long for any: then the land has none, and no more come.</summary>
    private const double AnyWillDo = 10, NoneThere = 25;

    private readonly IslandLife _life;
    private readonly WildMind _mind;
    private readonly IPlayHost _host;
    private readonly PlayWalk _goes;
    private readonly Dictionary<EntityId, (double Until, bool Food)> _bags = [];
    private readonly Dictionary<string, int> _wrong = new(StringComparer.Ordinal);
    private double _clock, _t, _peace, _alone, _fed;
    private bool _struck, _counted;
    /// <summary>Who struck it last, how often it has been struck, and who fed it last.</summary>
    private uint _striker, _feeder;
    /// <summary>How many meals each of them has given it, and who began before whom.</summary>
    private readonly Dictionary<uint, (int Meals, int Nth)> _given = [];
    private int _givers;
    /// <summary>Whose it is once it trusts them (<see cref="Whose"/>).</summary>
    private uint _keeper;
    private int _strikes;
    private EntityId _feederBody;
    private IFeeding? _meal;
    /// <summary>Whoever its prompt is for, as they were when it was looked at.</summary>
    private WildVisitor? _offered;
    private WildAct _eating;
    private Flat? _home;
    private WorldPosition _stood;
    private WildDice _dice;
    // ---- while it hides
    private IRaid? _raid;
    private int _sent, _crowd, _tried;
    /// <summary>When there were last as many of them at it as <see cref="_crowd"/>.</summary>
    private double _crowdAt;
    private double _bar, _next, _due, _quiet, _struckFor, _gone, _searched, _flinch = -1;
    private bool _restarts;

    internal IslandMind(IslandLife life, WildMind mind, Func<WildWalk> walk, IPlayHost host)
    {
        (_life, _mind, _host) = (life, mind, host);
        _goes = new(mind, walk, host, life.Height);
        _eating = life.Munches;
        _dice = new(WildDice.Mix(mind.Deal.Seed, WildDice.Of("island")));
    }

    internal Isle Does { get; private set; }
    public bool Plays => Does != Isle.Won;
    public bool Gone { get; private set; }
    public bool GoneToday { get; private set; }
    /// <summary>What it has eaten, and what it takes to wake it.</summary>
    internal double Eaten => _fed;
    internal int Needs => _mind.Life.Of(_mind.Deal.Rarity).Meals;
    /// <summary>The bar of its shell while it hides.</summary>
    internal double Bar => _bar;
    /// <summary>What was wrong with the places that were looked at for its enemies, in one line.</summary>
    internal string Seen => $"{_sent} of {_tried}; {string.Join(", ", _wrong.OrderByDescending(one => one.Value).Select(one => $"{one.Key} {one.Value}"))}";

    /// <summary>Only noted: asked in the middle of the game's work on the hit.</summary>
    public void Hurt(uint by) => (_struck, _striker) = (true, by);

    /// <summary>Its shell lets little through.</summary>
    public double Takes(uint by) => _life.Takes;

    /// <summary>"Offer water plants" for who has some and stands before its head; "Get on" for who fed it most, once it trusts them.</summary>
    public (string Key, EntityId Reader)? Offer(IReadOnlyList<WildVisitor> players)
    {
        if (Does is Isle.Trusts or Isle.Waits) _keeper = Whose(players);
        var (key, may) = Does switch
        {
            Isle.Dozes when _peace <= 0 => ("prompt/feed", (Func<WildVisitor, bool>)MayFeed),
            Isle.Trusts when _t >= _life.Prompt => ("prompt/get-on", MayGetOn),
            Isle.Waits => ("prompt/get-on", MayGetOn),
            _ => ("", null),
        };
        if (may is null) return null;
        (WildVisitor Who, double Far)? nearest = null;
        foreach (var who in players)
            if (who is { Up: true, Away: false } && may(who) && Flat.Of(_stood).To(Flat.Of(who.At)) is var far && (nearest is not { } other || far < other.Far)) nearest = (who, far);
        _offered = nearest?.Who;
        return nearest is { } one ? (key, one.Who.Entity) : null;
    }

    public void Accepts(WildVisitor who)
    {
        // Where they were as their prompt was looked at: what comes with the key press is as old as the herd's last look.
        if (_offered is { } there && there.Entity == who.Entity) who = there;
        if (who is not { Up: true, Away: false }) return;
        if (Does == Isle.Dozes && _peace <= 0 && MayFeed(who) && _host.Feeds(who, _life.Meal) is { } meal)
        {
            (_meal, _feeder, _feederBody, _counted) = (meal, who.Id, who.Entity, false);
            Now(Isle.Turns);
        }
        else if (Does is Isle.Trusts or Isle.Waits && MayGetOn(who) && _host.GetsOn(who)) Now(Isle.Ridden);
    }

    public (WildNumbers.Kind Kind, IThrowRow Row)? Rides(HorseRarity rarity) => (new WildNumbers.Kind(0, 0, 0, 0, 0, 0, 0, 0, 0), new IslandRow(_life));

    public void Rode(WildRideEnd end, uint who) => Now(end == WildRideEnd.Won ? Isle.Won : Isle.Waits);

    public double? Trust(uint who) => Does switch
    {
        Isle.Hides => _bar,
        Isle.Opens or Isle.Trusts or Isle.Waits or Isle.Ridden => 1,
        Isle.Won or Isle.Sinks => null,
        _ => _fed > 0 ? Math.Min(1, _fed / Needs) : null,
    };

    public void Looks(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players)
    {
        // Won, and nobody took it along: it is an island again.
        if (Does != Isle.Won) return;
        Forgets();
        (_strikes, _peace) = (0, 0);
        Now(Isle.Dozes);
    }

    public void Settles() => Ends();

    public void Ends()
    {
        _meal?.Ends();
        _meal = null;
        _raid?.Dispose();
        _raid = null;
    }

    public WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine = true)
    {
        _clock += seconds;
        _t += seconds;
        _peace -= seconds;
        _goes.Begins(yaw);
        _home ??= Flat.Of(at);
        _stood = at;
        // Nobody is on it: whatever was, it is over.
        if (Does == Isle.Ridden) Rode(WildRideEnd.Never, 0);
        if (_struck && Does is Isle.Dozes or Isle.Turns or Isle.Eats or Isle.Trusts or Isle.Waits) IsStruck(players);
        _struck = false;
        return Does switch
        {
            Isle.Turns => TurnsToThem(seconds, at, players),
            Isle.Eats => Eats(players),
            Isle.Shut => IsShut(),
            Isle.Sinks => GoesDown(seconds, at),
            Isle.Hides => Defends(seconds, players),
            Isle.Opens => Opens(),
            Isle.Trusts => Trusting(),
            Isle.Waits => Waiting(seconds, players),
            _ => Dozing(seconds, players),
        };
    }

    private void Now(Isle next) => (Does, _t, _alone) = (next, 0, 0);

    private WildStep Stands(WildAct act) => _goes.Still(act);

    /// <summary>Whether anybody alive is so near to it.</summary>
    private bool Somebody(IReadOnlyList<WildVisitor> players, double within)
    {
        foreach (var who in players)
            if (who.Up && Flat.Of(_stood).To(Flat.Of(who.At)) <= within) return true;
        return false;
    }

    private void Tells(IReadOnlyList<WildVisitor> players, string line)
    {
        foreach (var who in players)
            if (who.Up && Flat.Of(_stood).To(Flat.Of(who.At)) <= _life.Left.Beyond) _host.Tells(who.Entity, StableReply.No(line));
    }

    // ------------------------------------------------------------------------------------------------------------ the meals

    private WildStep Dozing(double seconds, IReadOnlyList<WildVisitor> players)
    {
        _alone = Somebody(players, _life.Forgets.Beyond) ? 0 : _alone + seconds;
        if (_alone >= _life.Forgets.After) Forgets();
        return Stands(_life.Lies);
    }

    private void Forgets()
    {
        _fed = 0;
        _given.Clear();
    }

    /// <summary>Of those who are there: who gave it the most meals, and of two with as many who gave the first of them. 0: nobody.</summary>
    private uint Whose(IReadOnlyList<WildVisitor> players)
    {
        var (whose, best) = (0u, (Meals: 0, Nth: 0));
        foreach (var who in players)
            if (who.Up && Flat.Of(_stood).To(Flat.Of(who.At)) <= _life.Left.Beyond && _given.TryGetValue(who.Id, out var gave) && (gave.Meals > best.Meals || gave.Meals == best.Meals && gave.Nth < best.Nth))
                (whose, best) = (who.Id, gave);
        return whose;
    }

    /// <summary>Somebody on foot with water plants before its head.</summary>
    private bool MayFeed(WildVisitor who)
    {
        var here = Flat.Of(_stood);
        var them = Flat.Of(who.At);
        return here.To(them) <= _life.Before.Within && Math.Abs(who.At.Y - _stood.Y) <= Level
            && Math.Abs(Handling.Off(here.Toward(them), _goes.Yaw)) <= _life.Before.Cone && Carries(who.Entity);
    }

    /// <summary>Whether they have something in their bag that it eats. The answer is kept for a moment.</summary>
    private bool Carries(EntityId player)
    {
        if (_bags.TryGetValue(player, out var seen) && seen.Until > _clock) return seen.Food;
        var food = _host.Carries(player);
        _bags[player] = (_clock + Looked, food);
        return food;
    }

    private WildStep TurnsToThem(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        var feeder = players.Where(who => who.Id == _feeder).Cast<WildVisitor?>().FirstOrDefault();
        // They had nothing, or they are gone.
        if (_meal is not { } meal || meal.Is == Fed.Over || feeder is not { } one)
        {
            _meal = null;
            Now(Isle.Dozes);
            return Stands(_life.Lies);
        }
        var (here, them) = (Flat.Of(at), Flat.Of(one.At));
        // They stand a little to its side, with the food before its mouth: so it turns as far past them. Facing them it would go round them and never be there.
        var (right, ahead) = _life.Meal.Stands;
        var wants = here.Toward(them) - Math.Atan2(right, ahead) * 180 / Math.PI;
        var yaw = _goes.Turn(seconds, wants);
        // Where it has to be for their place to be where the meal's clip is made for, a metre from where it lies at the most.
        var to = them.Along(wants, -ahead).Along(wants + 90, -right);
        var home = _home!.Value;
        if (home.To(to) is var off && off > _life.Glides.Most) to = home.Along(home.Toward(to), _life.Glides.Most);
        var gap = here.To(to);
        var there = gap <= AtItsPlace && Math.Abs(Handling.Off(wants, yaw)) <= FacesIt;
        if (meal.Is == Fed.Ready && (there || _t >= TurnsAtMost))
        {
            meal.Starts(at, yaw);
            var fed = _fed + meal.Worth;
            _eating = fed >= Needs ? _life.Wakes : fed >= Needs - 1 ? _life.Peeks : _life.Munches;
            Now(Isle.Eats);
            return Stands(_eating);
        }
        _goes.Rests();
        var speed = gap > AtItsPlace / 2 ? Math.Min(_life.Glides.Speed, gap / Math.Max(seconds, 1e-3)) : 0;
        return new(yaw, speed > 0 ? here.Toward(to) : yaw, speed, _life.Lies.Id, 0);
    }

    private WildStep Eats(IReadOnlyList<WildVisitor> players)
    {
        if (_meal is { } meal)
        {
            if (!_counted && meal.Gave)
            {
                _fed += meal.Worth;
                _counted = true;
                _given[_feeder] = _given.TryGetValue(_feeder, out var gave) ? (gave.Meals + 1, gave.Nth) : (1, ++_givers);
            }
            // They broke off with the food still in their hand.
            if (!meal.Gave && meal.Is == Fed.Over)
            {
                _meal = null;
                Now(Isle.Dozes);
                return Stands(_life.Lies);
            }
        }
        if (_t < _eating.Seconds) return Stands(_eating);
        (_meal, _peace) = (null, _life.Peace);
        if (_fed >= Needs) return Wakened(players);
        if (_eating == _life.Peeks)
            foreach (var who in players)
                if (who.Id == _feeder) _host.Tells(who.Entity, StableReply.Done("island/eye"));
        Now(Isle.Dozes);
        return Stands(_life.Lies);
    }

    // ------------------------------------------------------------------------------------------------------------ a blow

    private void IsStruck(IReadOnlyList<WildVisitor> players)
    {
        _meal?.Ends();
        _meal = null;
        if (++_strikes >= _life.Strikes)
        {
            foreach (var who in players)
                if (who.Id == _striker) _host.Tells(who.Entity, StableReply.No("wild/gone"));
            Sinking();
            return;
        }
        // One meal is forgotten.
        _fed = Math.Max(0, Math.Min(_fed, Needs) - 1);
        if (_fed <= 0) Forgets();
        Now(Isle.Shut);
    }

    private WildStep IsShut()
    {
        if (_t < _life.DrawsIn.Seconds) return Stands(_life.DrawsIn);
        if (_t < _life.Shut) return Stands(_life.Hidden);
        if (_t < _life.Shut + _life.ComesOut.Seconds) return Stands(_life.ComesOut);
        _peace = 0;
        Now(Isle.Dozes);
        return Stands(_life.Lies);
    }

    private void Sinking()
    {
        GoneToday = true;
        Now(Isle.Sinks);
    }

    /// <summary>In its shell it drifts out to the deep water, or straight back without one, and the water closes over it as the bed goes down.</summary>
    private WildStep GoesDown(double seconds, WorldPosition at)
    {
        Gone = _t >= _life.Sinks.Seconds;
        var here = Flat.Of(at);
        var deep = _host.Shore?.Deep is { } there ? Flat.Of(there) : here.Along(_goes.Yaw + 180, 5);
        var speed = here.To(deep) > 0.5 && seconds > 0 ? _life.Sinks.Speed : 0;
        _goes.Rests();
        var act = _t < _life.DrawsIn.Seconds ? _life.DrawsIn : _life.Hidden;
        return new(_goes.Yaw, speed > 0 ? here.Toward(deep) : _goes.Yaw, speed, act.Id, 0);
    }

    // ------------------------------------------------------------------------------------------------------------ what comes for it

    /// <summary>It has woken and seen them, and something else has seen it.</summary>
    private WildStep Wakened(IReadOnlyList<WildVisitor> players)
    {
        _raid?.Dispose();
        _raid = _host.Raids(_feederBody);
        // A game in which none can be made: it trusts them as it is.
        if (_raid is null)
        {
            Now(Isle.Trusts);
            return Stands(_life.Trusts);
        }
        (_sent, _crowd, _crowdAt, _tried, _bar, _next, _due, _quiet, _struckFor, _gone, _searched, _flinch, _restarts) = (0, 0, 0, 0, 1, _life.Gap.First, 0, 0, 0, 0, 0, -1, false);
        _wrong.Clear();
        _host.Plays(_life.Warns);
        Tells(players, "island/coming");
        Now(Isle.Hides);
        return Stands(_life.DrawsIn);
    }

    private WildStep Defends(double seconds, IReadOnlyList<WildVisitor> players)
    {
        var raid = _raid!;
        _gone = Somebody(players, _life.Left.Beyond) ? 0 : _gone + seconds;
        // Nobody is left to see it: they go, and it dozes on, with one meal to wake it again.
        if (_gone >= _life.Left.After)
        {
            Lets();
            _fed = Needs - 1;
            _peace = 0;
            Now(Isle.Dozes);
            return Stands(_life.Lies);
        }
        var comers = _life.Comers[Math.Clamp((int)_mind.Deal.Rarity, 0, _life.Comers.Count - 1)];
        if (_sent < comers && _t >= _next)
        {
            if (Place(seconds, players) is { } place)
            {
                raid.Comes(_life.Raiders[_sent % _life.Raiders.Count], place, _life.Reach.Within);
                (_sent, _next, _quiet, _searched) = (_sent + 1, _t + _life.Gap.Then, 0, 0);
            }
            // Water all around it: it isn't left in its shell for something that can't come.
            else if (_searched >= NoneThere) comers = _sent;
        }
        if (_flinch >= 0 && (_flinch += seconds) >= _life.Struck.Seconds) _flinch = -1;
        var (alive, near) = raid.Count();
        if (near > 0)
        {
            _quiet = 0;
            // Each one strikes as it gets there, and then again and again.
            _due += near * seconds / _life.Reach.Every;
        }
        else if (_sent >= comers) _quiet += seconds;
        if (near >= _crowd)
        {
            _due += near - _crowd;
            (_crowd, _crowdAt) = (near, _t);
        }
        // Who steps back from it and is there again has not come anew: not before they could have struck again.
        else if (_t - _crowdAt >= _life.Reach.Every) (_crowd, _crowdAt) = (near, _t);
        while (_due >= 1 && _bar > 0)
        {
            _due -= 1;
            IsHit(_life.Blow(near, comers));
        }
        if (_bar <= 1e-9)
        {
            _bar = 0;
            Tells(players, "island/lost");
            Lets();
            Sinking();
            return Stands(_life.Hidden);
        }
        if (_bar < 1) _struckFor += seconds;
        if (_sent >= comers && (alive == 0 || _quiet >= _life.GivesUp.Quiet || _struckFor >= _life.GivesUp.AtMost))
        {
            Lets();
            Now(Isle.Opens);
            return Stands(_life.ComesOut);
        }
        if (_t < _life.DrawsIn.Seconds) return Stands(_life.DrawsIn);
        // The same flinch once more starts anew only out of another state.
        if (_restarts)
        {
            (_restarts, _flinch) = (false, 0);
            return Stands(_life.Hidden);
        }
        return Stands(_flinch >= 0 ? _life.Struck : _life.Hidden);
    }

    private void IsHit(double blow)
    {
        _bar = Math.Max(0, _bar - blow);
        if (_flinch < 0) _flinch = 0;
        else if (_flinch >= Again) _restarts = true;
    }

    private void Lets()
    {
        _raid?.BreaksOff();
        _raid = null;
    }

    /// <summary>Dry ground off to the land side that nobody looks at, on a way that leads to it. Null: not in this step.</summary>
    private WorldPosition? Place(double seconds, IReadOnlyList<WildVisitor> players)
    {
        _searched += seconds;
        var (land, ways) = (_host.Shore?.Faces ?? _goes.Yaw, _host.Shore?.WaysIn ?? []);
        for (var i = 0; i < Places; i++)
        {
            var from = ways.Count > 0 ? ways[Math.Min((int)_dice.Between(0, ways.Count), ways.Count - 1)] + _dice.Between(-Shore.Apart / 2, Shore.Apart / 2) : land + _dice.Between(-_life.Spread, _life.Spread);
            var at = Flat.Of(_stood).Along(from, _dice.Between(_life.From.Least, _life.From.Most));
            var (found, ground) = _host.Awaits(new(at.X, _stood.Y + Up, at.Z), Up + Down);
            // The game loads it: again in the next step.
            if (found == Probe.Later) return null;
            _tried++;
            var wrong = found == Probe.No ? "no ground" : _host.Water(ground) ? "water" : _searched >= AnyWillDo ? null
                : Math.Abs(ground.Y - _stood.Y) > Climbs ? "too high or too low" : Watched(players, ground) ? "in sight" : null;
            if (wrong is null) return ground;
            _wrong[wrong] = _wrong.GetValueOrDefault(wrong) + 1;
        }
        return null;
    }

    /// <summary>Whether somebody looks that way.</summary>
    private static bool Watched(IReadOnlyList<WildVisitor> players, WorldPosition place)
    {
        foreach (var who in players)
            if (who.Up && who.Looks != default && Faces(who, place, Wide)) return true;
        return false;
    }

    /// <summary>Whether they look at what is there, if nothing stands between.</summary>
    /// <param name="wide">The cosine of the angle to where they look at the most.</param>
    internal static bool Faces(in WildVisitor who, WorldPosition place, double wide)
    {
        var to = new Vector3((float)(place.X - who.At.X), (float)(place.Y + 1 - who.At.Y - Eyes), (float)(place.Z - who.At.Z));
        var far = to.Length();
        return far <= 0.1f || far <= Sees && Vector3.Dot(to / far, who.Looks) > wide;
    }

    // ------------------------------------------------------------------------------------------------------------ theirs

    private WildStep Opens()
    {
        if (_t < _life.ComesOut.Seconds) return Stands(_life.ComesOut);
        Now(Isle.Trusts);
        return Stands(_life.Trusts);
    }

    private WildStep Trusting()
    {
        if (_t < _life.Trusts.Seconds) return Stands(_life.Trusts);
        Now(Isle.Waits);
        return Afloat();
    }

    private WildStep Waiting(double seconds, IReadOnlyList<WildVisitor> players)
    {
        _alone = Somebody(players, _life.Left.Beyond) ? 0 : _alone + seconds;
        if (_alone < _life.Left.After && _t < _life.Waits) return Afloat();
        // Nobody got on: it dozes, and one meal wakes it again. Whoever it waited for has had their turn.
        _fed = Needs - 1;
        _given.Remove(_keeper);
        Now(Isle.Dozes);
        return Stands(_life.Lies);
    }

    private WildStep Afloat()
    {
        _goes.Rests();
        return new(_goes.Yaw, _goes.Yaw, 0, HorseClips.IdOf(Legs.Tread), 0);
    }

    private bool MayGetOn(WildVisitor who) =>
        who.Id == _keeper && Flat.Of(_stood).To(Flat.Of(who.At)) <= _life.Beside && Math.Abs(who.At.Y - _stood.Y) <= Level;
}
