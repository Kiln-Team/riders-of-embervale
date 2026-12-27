// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What one that waits for bait is at.</summary>
internal enum Bait
{
    /// <summary>It lies where it lives, eyes and breath only.</summary>
    Lies,
    /// <summary>It gets to its feet.</summary>
    Rises,
    /// <summary>It stands and looks at whoever is near, turning after them.</summary>
    Watches,
    LiesDown,
    Snaps,
    /// <summary>Back into the water, and off.</summary>
    Slides,
    Swims,
    /// <summary>Somebody gets the meat out.</summary>
    Awaits,
    /// <summary>It comes to where the meat lies.</summary>
    Comes,
    /// <summary>It takes it.</summary>
    Takes,
    /// <summary>It eats, and lets somebody get on.</summary>
    Eats,
    /// <summary>Too late: it tosses the last of it down.</summary>
    Spits,
    /// <summary>Somebody is on its back.</summary>
    Ridden,
    /// <summary>It is theirs.</summary>
    Won,
    /// <summary>Back to where it lives.</summary>
    Returns,
}

/// <summary>
/// The game of one that waits at the water (<see cref="BaitLife"/>): it lies until somebody comes, gets up, warns them once, snaps at who comes too near without meat, and slides back into the water when it is struck.
/// Who lays meat down for it (<see cref="IFeeding"/>) sees it come and eat, and may get on while it does. Nothing here knows the game: called in every step with where it is and where the players are, it says how it
/// stands or goes.
/// </summary>
internal sealed class BaitMind : IWildPlay
{
    /// <summary>Metres over or under it at the most for somebody to be near it.</summary>
    private const double Level = 4;
    /// <summary>Seconds it goes by what it has seen in somebody's bag.</summary>
    private const double Looked = 1;
    /// <summary>It is at the deep water when it is so near.</summary>
    private const double There = 1.5;
    /// <summary>Metres under its body that are asked for ground.</summary>
    private const double Under = 6;
    /// <summary>It is at the meat when the meat is so near to its place in its own space, and it faces it so well.</summary>
    private const double AtTheMeat = 0.12, FacesIt = 2;
    /// <summary>Seconds it turns to who has the meat ready at the most before it begins anyway, and goes towards it at the most.</summary>
    private const double TurnsAtMost = 3, GoesAtMost = 12;
    /// <summary>Metres beyond which it turns into its way; nearer, towards the one who laid the meat.</summary>
    private const double Straight = 0.6;
    /// <summary>Something holds it when it hasn't come this much nearer in so many seconds, a ledge in the bank; it takes the meat from there if it is no farther short of its place.</summary>
    private const double Nearer = 0.05, HeldFor = 1, ShortBy = 1;

    private readonly BaitLife _life;
    private readonly WildMind _mind;
    private readonly IPlayHost _host;
    private readonly PlayWalk _goes;
    private readonly Dictionary<EntityId, (double Until, bool Meat)> _bags = [];
    private double _clock, _t, _alone, _pause;
    private bool _struck, _warned, _snapped, _onGround = true;
    /// <summary>Who struck it last.</summary>
    private uint _striker;
    /// <summary>So often somebody's air has run out on it.</summary>
    private int _drownings;
    private uint _at;
    private WorldPosition? _home;
    private WorldPosition _stood;
    private IFeeding? _meal;
    private EntityId _feeder;
    private bool _landed;
    /// <summary>The meat, on the ground and in its mouth.</summary>
    private IDisposable? _lies, _held;
    private WorldPosition _meat;
    /// <summary>Where it has its middle to be at the meat, and the way it faces then.</summary>
    private Flat _to;
    private double _faces;
    /// <summary>The nearest it has been to there, and when.</summary>
    private (double Far, double At) _nearest;

    internal BaitMind(BaitLife life, WildMind mind, Func<WildWalk> walk, IPlayHost host)
    {
        (_life, _mind, _host) = (life, mind, host);
        _goes = new(mind, walk, host, life.Height);
    }

    internal Bait Does { get; private set; }
    public bool Plays => Does != Bait.Won;
    public bool Gone { get; private set; }
    public bool GoneToday { get; private set; }

    public bool TamedByOne => true;
    /// <summary>Whose meat it has, or who sits on it.</summary>
    public uint Keeps => Does == Bait.Ridden || _waits && Does is Bait.Awaits or Bait.Comes or Bait.Takes or Bait.Eats ? _at : 0;
    /// <summary>Whoever laid the meat is still beside it: then nobody else gets on.</summary>
    private bool _waits;
    /// <summary>So many metres from its middle they still count as beside it.</summary>
    private const double Beside = 15;

    /// <summary>Who its prompt was last for, and how they stood then.</summary>
    private WildVisitor? _offered;

    /// <summary>Only noted: asked in the middle of the game's work on the hit.</summary>
    public void Hurt(uint by) => (_struck, _striker) = (true, by);

    /// <summary>"Lay down the meat" for who has it and stands before it on the land side; "Get on" for who stands at its side while it eats.</summary>
    public (string Key, EntityId Reader)? Offer(IReadOnlyList<WildVisitor> players)
    {
        var (key, may) = Does switch
        {
            Bait.Watches => ("prompt/lay-meat", (Func<WildVisitor, bool>)MayLay),
            Bait.Eats => ("prompt/get-on", MayRide),
            _ => ("", null),
        };
        if (may is null) return null;
        (WildVisitor Who, double Far)? nearest = null;
        foreach (var who in players)
            if (who is { Up: true, Away: false } && may(who) && Flat.Of(_stood).To(Flat.Of(who.At)) is var far && (nearest is not { } other || far < other.Far)) nearest = (who, far);
        if (nearest is not { } one) return null;
        _offered = one.Who;
        return (key, one.Who.Entity);
    }

    public void Accepts(WildVisitor who)
    {
        // Where they were as their prompt was looked at: what comes with the key press is as old as the herd's last look.
        if (_offered is { } there && there.Entity == who.Entity) who = there;
        if (who is not { Up: true, Away: false }) return;
        if (Does == Bait.Watches && MayLay(who) && _host.Feeds(who, _life.Meal) is { } meal)
        {
            (_meal, _at, _feeder, _landed, _waits) = (meal, who.Id, who.Entity, false, true);
            Now(Bait.Awaits);
        }
        else if (Does == Bait.Eats && MayRide(who) && _host.GetsOn(who))
        {
            _at = who.Id;
            Now(Bait.Ridden);
        }
    }

    public (WildNumbers.Kind Kind, IThrowRow Row)? Rides(HorseRarity rarity) => (_life.Ride.Kind(rarity), new BaitRow(_life, rarity, _host.Shore?.Deep, Bath, Land, () => _drownings++, Drops));

    public void Rode(WildRideEnd end, uint who)
    {
        // It has had them under often enough: it goes under and is gone.
        if (end == WildRideEnd.Threw && _drownings >= _life.Ride.Drowns)
        {
            GoneToday = true;
            Now(Bait.Swims);
        }
        else Now(end switch { WildRideEnd.Won => Bait.Won, WildRideEnd.Never => Bait.Watches, _ => Bait.Returns });
    }

    public void Looks(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players)
    {
        // Won, and nobody took it along: it goes home and lies there again.
        if (Does == Bait.Won) Now(Bait.Returns);
    }

    public void Settles() => _meal = null;

    public WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine = true)
    {
        _clock += seconds;
        _t += seconds;
        _pause -= seconds;
        _goes.Begins(yaw);
        _home ??= _host.Shore?.Home ?? at;
        _stood = at;
        _waits = false;
        foreach (var who in players)
            if (who.Id == _at && who is { Up: true, Away: false } && Flat.Of(who.At).To(Flat.Of(at)) <= Beside) _waits = true;
        // Nobody is on it: whatever was, it is over.
        if (Does == Bait.Ridden) Rode(WildRideEnd.Never, 0);
        if (_struck && Does is not (Bait.Slides or Bait.Swims))
        {
            GoneToday = true;
            foreach (var who in players)
                if (who.Id == _striker) _host.Tells(who.Entity, StableReply.No("wild/gone"));
            _meal?.Ends();
            _meal = null;
            Now(Bait.Slides);
        }
        var step = Acts(seconds, at, Nearest(at, players), players, fine);
        if (Bath is null) return step;
        // Its home may be two steps from the bank: there it lay on top of the tar, ready to step out, instead of in it (bait-3).
        if (Does is Bait.Lies or Bait.Rises or Bait.LiesDown or Bait.Watches or Bait.Snaps) step = step with { Rests = true };
        return step.Gait is null ? step : Afloat(step, at);
    }

    private WildStep Acts(double seconds, WorldPosition at, (WildVisitor Who, double Far)? near, IReadOnlyList<WildVisitor> players, bool fine)
    {
        switch (Does)
        {
            case Bait.Lies:
                if (near is { } one && one.Far <= _life.Notices) Now(Bait.Rises);
                return Lies(_life.Lies);
            case Bait.Rises:
                if (_t >= _life.Rises.Seconds) Now(Bait.Watches);
                return Lies(_life.Rises);
            case Bait.Watches:
                return Watches(seconds, at, near, players, fine);
            case Bait.LiesDown:
                if (near is { } back && back.Far <= _life.Notices) Now(Bait.Rises);
                else if (_t >= _life.LiesDown.Seconds) Now(Bait.Lies);
                return Lies(_life.LiesDown);
            case Bait.Snaps:
                return Snaps(at, players);
            case Bait.Slides:
                return Slides(seconds, at);
            case Bait.Swims:
                return Swims(seconds, at, fine);
            case Bait.Awaits:
                return Awaits(seconds, at, players, fine);
            case Bait.Comes:
                return ComesForIt(seconds, at, fine);
            case Bait.Takes:
                if (!_snapped && _t >= _life.Shuts)
                {
                    _snapped = true;
                    Drops();
                    _held = _host.Holds(_life.Held.Look);
                }
                if (_t >= _life.Takes.Seconds) Now(Bait.Eats);
                return _goes.Still(_life.Takes);
            case Bait.Eats:
                if (_t >= _life.Rounds[Math.Clamp((int)_mind.Deal.Rarity, 0, _life.Rounds.Count - 1)] * _life.Chews.Seconds) Now(Bait.Spits);
                return _goes.Still(_life.Chews);
            case Bait.Spits:
                if (_t >= _life.Swallows) Drops();
                if (_t >= _life.Spits.Seconds)
                {
                    // Time to step back.
                    _pause = _life.Pause;
                    Now(Bait.Watches);
                }
                return _goes.Still(_life.Spits);
            default:
                return Returns(seconds, at, fine);
        }
    }

    private void Now(Bait next)
    {
        (Does, _t, _alone, _snapped, _nearest) = (next, 0, 0, false, (double.MaxValue, 0));
        if (next is not (Bait.Comes or Bait.Takes or Bait.Eats or Bait.Spits or Bait.Ridden)) Drops();
    }

    /// <summary>Nothing of the meat is there any more.</summary>
    private void Drops()
    {
        _lies?.Dispose();
        _held?.Dispose();
        (_lies, _held) = (null, null);
    }

    public void Ends() => Drops();

    /// <summary>Whoever on their feet is nearest to the middle of it.</summary>
    private static (WildVisitor Who, double Far)? Nearest(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        (WildVisitor, double)? nearest = null;
        var far = double.MaxValue;
        foreach (var who in players)
            if (who is { Up: true, Away: false } && Math.Abs(who.At.Y - at.Y) <= Level && Flat.Of(at).To(Flat.Of(who.At)) is var away && away < far)
                (nearest, far) = ((who, away), away);
        return nearest;
    }

    private WildStep Watches(double seconds, WorldPosition at, (WildVisitor Who, double Far)? near, IReadOnlyList<WildVisitor> players, bool fine)
    {
        _alone = near is { } close && close.Far <= _life.Forgets.Beyond ? 0 : _alone + seconds;
        if (_alone >= _life.Forgets.After)
        {
            _warned = false;
            Now(Bait.LiesDown);
            return Lies(_life.LiesDown);
        }
        if (_pause <= 0)
            foreach (var who in players)
                if (InReach(at, who) && !Carries(who.Entity))
                {
                    _at = who.Id;
                    _host.Tells(who.Entity, StableReply.No("wild/no-food"));
                    Now(Bait.Snaps);
                    return _goes.Still(_life.Snaps);
                }
        var them = near is { } someone ? Flat.Of(someone.Who.At) : Flat.Of(at).Along(_goes.Yaw, 1);
        var turns = _goes.Faces(seconds, at, them, fine);
        // Once, when it has turned to them.
        if (!_warned && near is { } warned && warned.Far <= _life.Notices && !_goes.Busy && Math.Abs(Handling.Off(Flat.Of(at).Toward(them), turns.Yaw)) <= WildNumbers.LooksAside + 5)
        {
            _warned = true;
            _host.Says(Call.Warns);
        }
        return turns;
    }

    /// <summary>Whether its jaws get them: they are near the end of its snout.</summary>
    private bool InReach(WorldPosition at, in WildVisitor who)
    {
        if (who is not { Up: true, Away: false } || Math.Abs(who.At.Y - at.Y) > Level / 2) return false;
        return Flat.Of(at).Along(_goes.Yaw, _life.Snout).To(Flat.Of(who.At)) <= _life.Reach;
    }

    /// <summary>Whether they have something in their bag that it eats. The answer is kept for a moment.</summary>
    private bool Carries(EntityId player)
    {
        if (_bags.TryGetValue(player, out var seen) && seen.Until > _clock) return seen.Meat;
        var meat = _host.Carries(player);
        _bags[player] = (_clock + Looked, meat);
        return meat;
    }

    private WildStep Snaps(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        if (!_snapped && _t >= _life.Jaws)
        {
            _snapped = true;
            foreach (var who in players)
                if (who.Id == _at && InReach(at, who))
                    _host.Harms(who.Entity, _life.Harm, _life.Leaves);
        }
        if (_t >= _life.Snaps.Seconds)
        {
            _pause = _life.Pause;
            Now(Bait.Watches);
        }
        return _goes.Still(_life.Snaps);
    }

    /// <summary>The tar it has its home in; null for one that lives at the edge of water.</summary>
    private TarBath? Bath => _host.Shore is { InTar: true } ? _mind.Mount.Reins.Swimmer?.Tar : null;

    /// <summary>It lies there, or lies down, or rises. In tar there is nothing to lie on: it hangs in it with only its eyes out.</summary>
    private WildStep Lies(WildAct act) => Bath is { } bath && _life.Lurks is { } lurks ? _goes.Still(lurks) with { Sinks = bath.Low } : _goes.Still(act);

    /// <summary>Firm ground before its home, where somebody can stand (<see cref="Shore.Look"/>).</summary>
    private Flat? Land => _host.Shore is { } shore ? Flat.Of(shore.Home).Along(shore.Faces, shore.Near) : null;

    private Flat? Deep => _host.Shore?.Deep is { } deep ? Flat.Of(deep) : null;

    /// <summary>Where the meat of somebody who stands there will lie, and where that takes it: facing them, the meat at its place in its own space.</summary>
    private (Flat To, double Faces, Flat Meat) For(Flat them)
    {
        var toward = them.Toward(Flat.Of(_stood));
        var meat = them.Along(toward, _life.Laid.Ahead).Along(toward + 90, _life.Laid.Right);
        var faces = Handling.Off(toward + 180, 0);
        return (meat.Along(toward, _life.MeatAt.Ahead).Along(faces + 90, -_life.MeatAt.Right), faces, meat);
    }

    private bool MayLay(WildVisitor who)
    {
        var home = Flat.Of(_home ?? _stood);
        var them = Flat.Of(who.At);
        var far = Flat.Of(_stood).To(them);
        return far >= _life.From.Least && far <= _life.From.Most && Math.Abs(who.At.Y - _stood.Y) <= Level / 2
            && (_host.Shore is not { } shore || Math.Abs(Handling.Off(home.Toward(them), shore.Faces)) <= _life.Landward)
            && For(them).To.To(home) <= _life.Home && !_host.Water(who.At) && Carries(who.Entity);
    }

    private bool MayRide(WildVisitor who) => (who.Id == _at || !_waits) && MayGetOn(who);

    private bool MayGetOn(WildVisitor who)
    {
        var here = Flat.Of(_stood);
        var them = Flat.Of(who.At);
        return here.To(them) <= _life.Side.Within && Math.Abs(who.At.Y - _stood.Y) <= Level / 2
            && Math.Abs(Handling.Off(here.Toward(them), _goes.Yaw)) is var off && off >= _life.Side.From && off <= _life.Side.To;
    }

    private WildStep Awaits(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players, bool fine)
    {
        var feeder = players.Where(who => who.Id == _at).Cast<WildVisitor?>().FirstOrDefault();
        // They had nothing, or they are gone.
        if (_meal is not { } meal || meal.Is == Fed.Over || feeder is not { } one)
        {
            _meal = null;
            Now(Bait.Watches);
            return _goes.Turned(seconds, at, Flat.Of(at).Along(_goes.Yaw, 1), _life.Rises);
        }
        var them = Flat.Of(one.At);
        var turns = _goes.Faces(seconds, at, them, fine);
        var turned = !_goes.Busy && Math.Abs(Handling.Off(Flat.Of(at).Toward(them), turns.Yaw)) <= WildNumbers.LooksAside + 5;
        if (meal.Is == Fed.Ready && (turned || _t >= TurnsAtMost))
        {
            (_to, _faces, var meat) = For(them);
            _meat = new(meat.X, one.At.Y, meat.Z);
            meal.Starts(at, turns.Yaw);
            Now(Bait.Comes);
        }
        return turns;
    }

    private WildStep ComesForIt(double seconds, WorldPosition at, bool fine)
    {
        var here = Flat.Of(at);
        // They broke off before it lay there.
        if (_meal is { Is: Fed.Over, Gave: false } || _t >= GoesAtMost)
        {
            _meal = null;
            Now(Bait.Watches);
        }
        if (!_landed && _meal is { Gave: true })
        {
            _landed = true;
            _host.Plays(_life.Lands, _feeder);
            var (found, ground) = _host.Ground(_meat with { Y = _meat.Y + 0.5 }, 1);
            _lies = _host.Stands(_life.Thing, found == Probe.Yes ? ground : _meat, Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(_faces * Math.PI / 180)), 0);
        }
        // It waits facing them, however it has to step to get its mouth to the meat.
        if (Does != Bait.Comes || _meal is { Gave: false } || _meal is { } meal && meal.Since < _life.Waits) return _goes.Faces(seconds, at, here.Along(_faces, 5), fine);
        var far = here.To(_to);
        if (far < _nearest.Far - Nearer) _nearest = (far, _t);
        var there = far <= AtTheMeat || far <= ShortBy && _t - _nearest.At >= HeldFor;
        if (there && Math.Abs(Handling.Off(_faces, _goes.Yaw)) <= FacesIt)
        {
            _meal = null;
            Now(Bait.Takes);
            return _goes.Still(_life.Takes);
        }
        var way = far > AtTheMeat / 2 ? here.Toward(_to) : _faces;
        var yaw = _goes.Turn(seconds, !there && far > Straight && Math.Abs(Handling.Off(way, _faces)) < 90 ? way : _faces);
        _goes.Rests();
        var (shows, number) = _mind.Mount.Clips.GoInStep ? (Goes.StateId, (int?)Goes.At(Legs.Walk)) : (HorseClips.IdOf(Legs.Walk), null);
        return new(yaw, way, Math.Min(_life.Comes, far / Math.Max(seconds, 1e-3)), shows, 0, number);
    }

    private WildStep Returns(double seconds, WorldPosition at, bool fine)
    {
        var (here, home) = (Flat.Of(at), Flat.Of(_home ?? at));
        if (here.To(home) <= WildNumbers.ArrivedWithin || _goes.Lost && _t > 1 || _t >= GoesAtMost * 3)
        {
            var to = _host.Shore?.Faces ?? _goes.Yaw;
            if (Math.Abs(Handling.Off(to, _goes.Yaw)) <= WildNumbers.LooksAside)
            {
                _warned = false;
                Now(Bait.LiesDown);
                return Lies(_life.LiesDown);
            }
            return _goes.Faces(seconds, at, here.Along(to, 5), fine);
        }
        return Walking(_goes.Walks(seconds, at, home, WildPace.Walk, fine), at);
    }

    /// <summary>On the way, and low in the water where there is no ground to walk on.</summary>
    private WildStep Walking(WildStep step, WorldPosition at) => OnGround(at) ? step : step with { Shows = _life.Away.Id, Gait = null };

    /// <summary>In tar no foot of it finds a ground, on its way or not.</summary>
    private WildStep Afloat(WildStep step, WorldPosition at) =>
        OnGround(at) ? step : step with { Shows = Math.Abs(step.Speed) > 0.1 ? _life.Away.Id : HorseClips.IdOf(Legs.Tread), Gait = null };

    /// <summary>In a step in which the game can't say it is as in the one before: else it swam for one step in the middle of the bank.</summary>
    private bool OnGround(WorldPosition at)
    {
        if (_host.Awaits(at with { Y = at.Y + 1 }, Under) is (not Probe.Later and var found, var ground)) _onGround = found == Probe.Yes && !_host.Water(ground);
        return _onGround;
    }

    private WildStep Slides(double seconds, WorldPosition at)
    {
        var here = Flat.Of(at);
        // Towards the deep water, its back to it; without one, straight back.
        var way = Deep is { } deep && here.To(deep) > There ? here.Toward(deep) : Handling.Off(_goes.Yaw + 180, 0);
        var yaw = _goes.Turn(seconds, Handling.Off(way + 180, 0));
        var speed = seconds > 0 ? (_life.Slid(_t) - _life.Slid(_t - seconds)) / seconds : 0;
        if (_t >= _life.Slips.Seconds) Now(Bait.Swims);
        _goes.Rests();
        return new(yaw, way, speed, _life.Slips.Id, 0);
    }

    private WildStep Swims(double seconds, WorldPosition at, bool fine)
    {
        var here = Flat.Of(at);
        var deep = Deep;
        // In tar nobody sees it go: it is all the way under by then.
        Gone = _t >= _life.Swims || (deep is not { } there || here.To(there) <= There) && (Bath is not { } tar || _t >= tar.Under / tar.Sinks);
        var step = Walking(_goes.Walks(seconds, at, deep ?? here.Along(_goes.Yaw + 180, 1), WildPace.Walk, fine), at);
        return Bath is { } bath ? step with { Sinks = bath.Under } : step;
    }
}
