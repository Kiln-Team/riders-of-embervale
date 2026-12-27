// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a stealing animal is at.</summary>
internal enum Theft
{
    /// <summary>It is at its den and lives like any other.</summary>
    Rests,
    /// <summary>Somebody is there: it looks at them, all ears.</summary>
    Watches,
    /// <summary>It comes up behind them in bits.</summary>
    Comes,
    /// <summary>It stands and looks away, as if it wanted nothing.</summary>
    LooksAway,
    Snatches,
    /// <summary>Round and away.</summary>
    Whirls,
    /// <summary>It runs ahead.</summary>
    Runs,
    /// <summary>It waits for them, with the thing in its mouth.</summary>
    LooksBack,
    /// <summary>It comes back a bit: nobody follows.</summary>
    ComesBack,
    /// <summary>To where its leap into the hiding place begins, and round.</summary>
    Goes,
    Leaps,
    DivesIn,
    Hides,
    /// <summary>It has heard somebody: its tail stands dead still.</summary>
    Hushes,
    Found,
    Brings,
    LaysDown,
    /// <summary>It sits by what it brought, and waits for them to take it, and then to get on.</summary>
    Sits,
    /// <summary>Nobody plays any more: it lets go of the thing and goes home.</summary>
    GivesUp,
    GoesHome,
    /// <summary>Somebody has hurt it: it goes for the rest of the day.</summary>
    Flees,
}

/// <summary>
/// The thief's game of one animal (<see cref="ThiefLife"/>): it steals something of its own out of somebody's pack, runs ahead, hides three times (fewer where the land has less room) and brings it back. While it runs one runs; while it hides one
/// doesn't sprint, and sneaks the last steps. Nothing of theirs is ever touched, and it hurts nobody. Nothing here knows the game: as <see cref="HunterMind"/>.
/// </summary>
internal sealed class ThiefMind(ThiefLife life, WildMind mind, Func<WildWalk> walk, IPlayHost host) : IWildPlay
{
    /// <summary>The middle of its body over the ground, for what it sees and what is in its way.</summary>
    private const double Height = 1.2;
    /// <summary>Seconds it goes by for how fast somebody moves.</summary>
    private const double Pace = 0.5;
    /// <summary>Metres somebody may still move after they have let go of the sneak key without going any louder.</summary>
    private const double StandsUp = 0.3;
    /// <summary>Seconds at the most for one way it goes, and in somebody's sight until its body goes all the same.</summary>
    private const double GoesMost = 25, FleesMost = 30;
    /// <summary>Seconds it stays quiet once nobody is near any more, and metres more than it hears by which they have to be off.</summary>
    private const double Hushed = 2, Farther = 1.5;
    /// <summary>Degrees it may be off the way it is to face.</summary>
    private const double Straight = 12;
    /// <summary>Degrees to either side of straight behind somebody from where it still steals.</summary>
    private const double BehindThem = 50;

    private readonly PlayWalk _goes = new(mind, walk, host, Height);
    private readonly PlayLeap _leap = new(host, life.High);
    private readonly Dictionary<uint, Queue<(double At, Flat Where, bool Sneaks)>> _paths = [];
    private readonly HashSet<int> _used = [];
    private readonly ThiefThicket _made = life.ThicketOf(mind.Deal.Coat);
    private WildDice _dice = new(WildDice.Mix(mind.Deal.Seed, WildDice.Of("steals")));
    private ThiefDen? _den;
    private WorldPosition _home;
    private IDisposable? _held, _lies;
    private double _clock, _t, _still, _comes, _bit, _alone, _near, _quiet;
    private Flat? _goal;
    private Hideout _to;
    private int _rounds, _twitch;
    private bool _itself, _there, _scared, _showed, _took, _greeted, _chuckled, _burst, _reached;
    /// <summary>Take-offs the game has refused one after the other, and after how many there is no such game here: one can be a server that hung, or a push it was given.</summary>
    private int _refusals;
    private const int Tries = 3;
    private WildAct? _whirl;
    private uint? _hurtBy;

    internal Theft Does { get; private set; }
    /// <summary>Who has its interest, and from whom it steals (<see cref="WildVisitor.Id"/>); 0: nobody.</summary>
    internal uint Mark { get; private set; }
    /// <summary>How often it has been found.</summary>
    internal int Finds { get; private set; }
    /// <summary>And how often it has to be: once in each of its places where the land has room for fewer than its whole game needs. They came all that way.</summary>
    internal int Enough => Math.Min(life.Finds, _den is { Done: true } den ? den.Places.Count : life.Finds);
    internal ThiefDen? Den => _den;
    /// <summary>It has the thing in its mouth.</summary>
    internal bool Carries => _held is not null;

    public bool Plays => Does != Theft.Rests || _hurtBy is not null;
    public bool Gone { get; private set; }
    public bool GoneToday { get; private set; }
    public string? Refused { get; private set; }

    public void Hurt(uint by) => _hurtBy = by;

    /// <summary>How far they have come: what it took, each time it was found, and the end.</summary>
    public double? Trust(uint who) => who != Mark || Does is <= Theft.Snatches or >= Theft.GivesUp ? null
        : Does is Theft.Brings or Theft.LaysDown or Theft.Sits ? 1 : (Finds + 0.25) / (Enough + 0.25);

    public bool TamedByOne => true;
    /// <summary>Whose boot it has. Others may help them look for it.</summary>
    public uint Keeps => Does is > Theft.Snatches and < Theft.GivesUp || Does == Theft.Snatches && _reached ? Mark : 0;
    /// <summary>Once it brings the boot back there is nothing left to look for, however long it waits for a free stall.</summary>
    public string TakenLine => Keeps != 0 && Does < Theft.Brings ? "wild/taken" : "wild/trusts-another";

    public void Ends()
    {
        _den?.Clears();
        Drops();
    }

    private void Drops()
    {
        _held?.Dispose();
        _lies?.Dispose();
        (_held, _lies) = (null, null);
    }

    // --------------------------------------------------------------------------------------------------------------- steps

    /// <summary>At its den: it looks for its hiding places, and for somebody.</summary>
    public void Looks(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players)
    {
        if (_den is null)
        {
            _home = at;
            _den = new(life, host, _made, at, mind.Deal.Seed);
        }
        _den.Looks();
        if (!_den.Done) return;
        if (_den.Places.Count == 0)
        {
            // No ground for the game here today.
            (Gone, GoneToday) = (true, true);
            Now(Theft.Flees);
            return;
        }
        if (Nearest(players, at, life.Watches) is not null) Now(Theft.Watches);
    }

    public WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine = true)
    {
        _clock += seconds;
        _t += seconds;
        _at = at;
        _goes.Begins(yaw);
        Notes(players);
        if (_hurtBy is not null && Does is not Theft.Leaps) Angered(at, players);
        var mark = Mark == 0 ? null : Find(players, Mark);
        if (Does is Theft.Runs or Theft.LooksBack or Theft.ComesBack or Theft.Goes or Theft.Hides or Theft.Hushes or Theft.Brings or Theft.Sits && Alone(seconds, at, mark)) Now(Theft.GivesUp);
        return Does switch
        {
            Theft.Watches => Watches(seconds, at, players, fine),
            Theft.Comes => Comes(seconds, at, players, fine),
            Theft.LooksAway => LooksAway(seconds, at, players),
            Theft.Snatches => Snatches(at, players),
            Theft.Whirls => Whirls(seconds),
            Theft.Runs => Runs(seconds, at, mark, fine),
            Theft.LooksBack => LooksBack(at, mark),
            Theft.ComesBack => ComesBack(seconds, at, mark, fine),
            Theft.Goes => Goes(seconds, at, fine),
            Theft.Leaps => Leaps(seconds),
            Theft.DivesIn => DivesIn(seconds, at),
            Theft.Hides => Hides(seconds, at, players),
            Theft.Hushes => Hushes(seconds, at, players),
            Theft.Found => Found(seconds, at),
            Theft.Brings => Brings(seconds, at, mark, fine),
            Theft.LaysDown => LaysDown(at),
            Theft.Sits => _goes.Turned(seconds, at, mark is { } one ? Flat.Of(one.At) : Flat.Of(at).Along(_goes.Yaw, 1), life.Sits),
            Theft.GivesUp => GivesUp(),
            Theft.GoesHome => GoesHome(seconds, at, fine),
            _ => Flees(seconds, at, players, fine),
        };
    }

    private void Now(Theft next) => (Does, _t, _goal, _there, _burst, _twitch, _rounds, _greeted, _reached) = (next, 0, null, false, false, 0, 0, false, false);

    private static WildVisitor? Find(IReadOnlyList<WildVisitor> players, uint id)
    {
        foreach (var who in players)
            if (who.Id == id) return who;
        return null;
    }

    private static bool Counts(in WildVisitor who) => who.Up && !who.Away;

    private static WildVisitor? Nearest(IReadOnlyList<WildVisitor> players, WorldPosition at, double within)
    {
        WildVisitor? nearest = null;
        foreach (var who in players)
            if (Counts(who) && Math.Abs(who.At.Y - at.Y) < 6 && Flat.Of(who.At).To(Flat.Of(at)) is var far && far <= within) (nearest, within) = (who, far);
        return nearest;
    }

    /// <summary>Where everybody has been in the last moment.</summary>
    private void Notes(IReadOnlyList<WildVisitor> players)
    {
        foreach (var gone in _paths.Keys.Where(id => Find(players, id) is null).ToArray()) _paths.Remove(gone);
        foreach (var who in players)
        {
            if (!_paths.TryGetValue(who.Id, out var path)) _paths[who.Id] = path = new();
            path.Enqueue((_clock, Flat.Of(who.At), who.Sneaks));
            while (_clock - path.Peek().At > Pace) path.Dequeue();
        }
    }

    /// <summary>Metres a second somebody moves.</summary>
    private double Speed(in WildVisitor who) =>
        _paths.TryGetValue(who.Id, out var path) && _clock - path.Peek().At is > Pace / 3 and var seconds ? path.Peek().Where.To(Flat.Of(who.At)) / seconds : 0;

    /// <summary>By their speed of the last moment, and so by how they went in it: whoever sneaks up to it, stops and stands up in the same step has not jogged.</summary>
    private Gear GearOf(in WildVisitor who)
    {
        var sneaks = who.Sneaks;
        if (!sneaks && _paths.TryGetValue(who.Id, out var path))
            foreach (var (_, where, sneaked) in path)
                if (sneaked) sneaks = where.To(Flat.Of(who.At)) <= StandsUp;
        return new Passer(who.Id, Flat.Of(who.At), Speed(who), sneaks).Gear;
    }

    /// <summary>Whom it plays with is gone, or has been too far off for too long, or stands there and doesn't come however long it waits for them.</summary>
    private bool Alone(double seconds, WorldPosition at, WildVisitor? mark)
    {
        if (mark is not { Up: true } one) return true;
        _alone = one.Away || Does is Theft.LooksBack or Theft.ComesBack || Flat.Of(one.At).To(Flat.Of(at)) > life.Follows ? _alone + seconds : 0;
        return _alone >= life.GivesUp;
    }

    // ------------------------------------------------------------------------------------------------------------ it steals

    private WildStep Watches(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players, bool fine)
    {
        if (Nearest(players, at, life.Loses) is not { } one)
        {
            Now(Theft.Rests);
            return _goes.Still(life.Alert);
        }
        if (Mark != one.Id) (Mark, _still) = (one.Id, 0);
        // Whoever stands or sneaks is worth a look. A weapon isn't.
        if (!one.Armed && Flat.Of(one.At).To(Flat.Of(at)) <= life.Watches && GearOf(one) <= Gear.Sneaks) _still += seconds;
        if (_still >= life.Interest)
        {
            _comes = 0;
            Starts();
        }
        return Aside(at, one) > WildNumbers.LooksAside ? _goes.Faces(seconds, at, Flat.Of(one.At), fine) : _goes.Still(life.Alert);
    }

    /// <summary>Degrees between the way it faces and somebody.</summary>
    private double Aside(WorldPosition at, in WildVisitor who) => Math.Abs(Handling.Off(Flat.Of(at).Toward(Flat.Of(who.At)), _goes.Yaw));

    /// <summary>The next bit of its way up to them.</summary>
    private void Starts()
    {
        Now(Theft.Comes);
        _bit = _dice.Between(life.Goes.Least, life.Goes.Most);
    }

    /// <summary>Where it reaches into their pack from: behind them.</summary>
    private Flat Behind(in WildVisitor who)
    {
        var them = Flat.Of(who.At);
        return who.Looks.X * who.Looks.X + who.Looks.Z * who.Looks.Z > 1e-4f ? them.Along(Math.Atan2(who.Looks.X, who.Looks.Z) * 180 / Math.PI + 180, life.Stands) : them.Along(0, life.Stands);
    }

    private WildStep Comes(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players, bool fine)
    {
        if (Find(players, Mark) is not { } one || !Counts(one) || Flat.Of(one.At).To(Flat.Of(at)) > life.Loses)
        {
            Now(Theft.Watches);
            return _goes.Still(life.Alert);
        }
        _comes += seconds;
        var (here, them, bold) = (Flat.Of(at), Flat.Of(one.At), _comes >= life.Bold);
        // Who sprints, or draws a weapon, has to win its interest anew. Behind one who jogs on it comes along, and takes nothing until they stand.
        if (one.Armed || GearOf(one) == Gear.Sprints)
        {
            _still = 0;
            Now(Theft.Watches);
            return _goes.Still(life.Alert);
        }
        var far = here.To(them);
        var goal = bold ? them.Along(far > 0.1 ? them.Toward(here) : 0, life.Stands) : Behind(one);
        // Its mouth has to be at their pack: what matters is how far off it stands, not from where behind them. For one spot alone it walked round it for 25 s in a lab.
        var behind = Math.Abs(far - life.Stands) <= WildNumbers.ArrivedWithin && Math.Abs(Handling.Off(them.Toward(goal), them.Toward(here))) <= BehindThem;
        if (Speed(one) < 1 && (behind || here.To(goal) <= WildNumbers.ArrivedWithin && Math.Abs(far - life.Stands) <= 1))
        {
            if (Aside(at, one) <= Straight)
            {
                Now(Theft.Snatches);
                return _goes.Still(life.Snatches);
            }
            return _goes.Faces(seconds, at, them, fine, Straight);
        }
        // As long as they look at it, it wants nothing at all. What the game can't say in this step it says in the next: for one of those it stood there for seconds.
        if (_t >= _bit || !bold && _t > 0.6 && far < life.Watches * 0.6 && HunterLeap.Sees(one, at with { Y = at.Y + Height }, life.Sight, host) == Probe.Yes)
        {
            Now(Theft.LooksAway);
            _bit = _dice.Between(life.Stops.Least, life.Stops.Most);
            return _goes.Still(life.LooksAway);
        }
        // Round them and not through them.
        var clear = life.Stands + 1.2;
        if (!bold && far > 0.1 && Math.Abs(Handling.Off(them.Toward(goal), them.Toward(here))) is var round && round > 50 && far < clear + 3)
            goal = them.Along(them.Toward(here) + Math.Sign(Handling.Off(them.Toward(goal), them.Toward(here))) * 45, clear);
        return _goes.Walks(seconds, at, goal, WildPace.Walk, fine);
    }

    private WildStep LooksAway(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        if (Find(players, Mark) is not { } one || !Counts(one)) Now(Theft.Watches);
        else
        {
            _comes += seconds;
            if (_t >= _bit && (_comes >= life.Bold || HunterLeap.Sees(one, at with { Y = at.Y + Height }, life.Sight, host) == Probe.No)) Starts();
        }
        return _goes.Still(life.LooksAway);
    }

    private WildStep Snatches(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        // Once, also where its look can't hang in its mouth.
        if (_t >= life.Frees && !_reached)
        {
            if (Find(players, Mark) is not { } one || Flat.Of(one.At).To(Flat.Of(at)) > life.Stands + 2)
            {
                // They went off in this very moment: it has nothing, and tries again.
                Starts();
                return _goes.Still(life.Snatches);
            }
            (_reached, _held) = (true, host.Holds(life.Held.Look));
            host.Tells(one.Entity, StableReply.Done("wild/steals"));
            (Finds, _alone) = (0, 0);
            _used.Clear();
        }
        if (_t >= life.Snatches.Seconds) TurnsAway(at, players);
        return _goes.Still(life.Snatches);
    }

    // ---------------------------------------------------------------------------------------------------------- it runs

    /// <summary>To its next hiding place: round first, when that is behind it.</summary>
    private void TurnsAway(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        Picks(at, Find(players, Mark));
        var off = Handling.Off(Flat.Of(at).Toward(Flat.Of(_to.At)), _goes.Yaw);
        _whirl = Math.Abs(off) < 75 ? life.Whirls : off > 0 ? life.WhirlsRight : life.WhirlsLeft;
        Now(Theft.Whirls);
    }

    /// <summary>The next hiding place: one it wasn't in yet, away from them, and not the nearest one there is.</summary>
    private void Picks(WorldPosition at, WildVisitor? mark)
    {
        var (here, places) = (Flat.Of(at), _den!.Places);
        if (_used.Count >= places.Count) _used.Clear();
        var (best, most) = (-1, double.MinValue);
        for (var i = 0; i < places.Count; i++)
        {
            if (_used.Contains(i)) continue;
            var there = Flat.Of(places[i].At);
            var far = here.To(there);
            var aside = mark is { } one && Flat.Of(one.At).To(here) is > 0.1 ? Math.Abs(Handling.Off(here.Toward(there), Flat.Of(one.At).Toward(here))) : 90;
            var worth = Math.Min(far, life.LooksAfter) - aside / 6 + _dice.Between(0, 4);
            if (worth > most) (best, most) = (i, worth);
        }
        _used.Add(best);
        _to = places[best];
    }

    private WildStep Whirls(double seconds)
    {
        var step = _goes.Goes(seconds, _whirl!, _t);
        if (_t < _whirl!.Seconds) return step;
        Now(Theft.Runs);
        _goes.RunsOn();
        return step;
    }

    /// <summary>Where its leap into the hiding place begins: behind it, for that is how its tail comes to be where one can see it.</summary>
    private Flat Before() => Flat.Of(_to.At).Along(_to.Yaw + 180, life.LeapsFrom);

    private WildStep Runs(double seconds, WorldPosition at, WildVisitor? mark, bool fine)
    {
        var here = Flat.Of(at);
        var from = _goal ??= here;
        var (before, far) = (Before(), mark is { } one ? Flat.Of(one.At).To(here) : 0);
        var step = _goes.Walks(seconds, at, before, WildPace.Canter, fine);
        // Startled out of the leaves it doesn't look back: straight into the next ones.
        if (here.To(before) <= 6 || _t >= GoesMost || _goes.Lost) Now(Theft.Goes);
        else if (!_scared && from.To(here) >= life.LooksAfter && far > life.GoesOn) Now(Theft.LooksBack);
        return step;
    }

    private WildStep LooksBack(WorldPosition at, WildVisitor? mark)
    {
        var far = mark is { } one ? Flat.Of(one.At).To(Flat.Of(at)) : double.MaxValue;
        var rounds = (int)(_t / life.LooksBack.Seconds);
        if (rounds != _rounds) (_rounds, _greeted) = (rounds, false);
        // Come on! Every other time it hops.
        if (!_greeted && rounds % 2 == 0 && _t % life.LooksBack.Seconds >= life.Hops)
        {
            _greeted = true;
            host.Says(Call.Greets);
        }
        if (far <= life.GoesOn) Now(Theft.Goes);
        else if (_t >= life.Waits && far > life.ComesBack) Now(Theft.ComesBack);
        return _goes.Still(life.LooksBack);
    }

    private WildStep ComesBack(double seconds, WorldPosition at, WildVisitor? mark, bool fine)
    {
        var (here, them) = (Flat.Of(at), Flat.Of(mark!.Value.At));
        var step = _goes.Walks(seconds, at, them, WildPace.Trot, fine);
        if (here.To(them) <= life.ComesBack || _t >= GoesMost || _goes.Lost) Now(Theft.LooksBack);
        return step;
    }

    // ---------------------------------------------------------------------------------------------------------- it hides

    private WildStep? Goes(double seconds, WorldPosition at, bool fine)
    {
        var (here, before) = (Flat.Of(at), Before());
        if (!_there && here.To(before) > WildNumbers.ArrivedWithin * 2 && _t < GoesMost)
        {
            var step = _goes.Walks(seconds, at, before, here.To(before) > 8 ? WildPace.Canter : WildPace.Trot, fine);
            // No way there: from wherever it is.
            _there = _goes.Lost;
            return step;
        }
        _there = true;
        var into = Flat.Of(_to.At);
        if (Math.Abs(Handling.Off(here.Toward(into), _goes.Yaw)) > Straight && _t < GoesMost + 4) return _goes.Faces(seconds, at, into, fine, Straight);
        _goes.Rests();
        Now(Theft.Leaps);
        _leap.Begins(at, _to.At, life.Air * Math.Max(1, here.To(into) / life.LeapsFrom), _goes.Yaw);
        _leap.Step(seconds, life.Springs.Id);
        return null;
    }

    private WildStep? Leaps(double seconds)
    {
        _leap.Step(seconds, (_leap.Air < life.Springs.Seconds ? life.Springs : life.Flies).Id);
        if (_leap.Refused)
        {
            if (++_refusals < Tries)
            {
                Now(Theft.Goes);
                return _goes.Still(life.LooksBack);
            }
            Refused = "the game doesn't let one take off";
            Now(Theft.Flees);
            return null;
        }
        if (!_leap.Down) return null;
        _refusals = 0;
        Now(Theft.DivesIn);
        Rustles(Sounds?.Dives, 1);
        return _goes.Still(life.DivesIn);
    }

    private ThicketSounds? Sounds => mind.Mount.Voice.Thickets.GetValueOrDefault(_made.Kind);

    /// <summary>What it does to the leaves: heard, and seen.</summary>
    private void Rustles(string? cue, double much)
    {
        if (cue is not null) host.Plays(cue);
        host.Bursts(_made.Effect, _to.At with { Y = _to.At.Y + Height / 2 }, much);
    }

    /// <summary>Where the ground rises towards its leaves it is down a bit before them (0.8 m in lab thief-12, 1.6 m in thief-14): then it dives the rest of the way, and is where its clips have it lie.</summary>
    private WildStep DivesIn(double seconds, WorldPosition at)
    {
        if (_t >= life.DivesIn.Seconds)
        {
            Now(Theft.Hides);
            (_near, _quiet, _showed, _chuckled, _scared) = (0, 0, false, false, false);
            _hidden = 0;
        }
        var (here, into, left) = (Flat.Of(at), Flat.Of(_to.At), life.DivesIn.Seconds / 2 - _t);
        var still = _goes.Still(life.DivesIn);
        return here.To(into) is > 0.1 and var rest && rest < life.LeapsFrom / 2 && left > 0 && seconds > 0 ? still with { Way = here.Toward(into), Speed = rest / Math.Max(left, seconds) } : still;
    }

    /// <summary>Seconds it has been in there and nobody found it.</summary>
    private double _hidden;

    /// <summary>How much of it there is to see: less each time, and all of its tail when it takes them too long.</summary>
    private (WildAct Hides, WildAct Hushes) Seen => life.Hidden[_showed ? 0 : Math.Min(Finds, life.Hidden.Count - 1)];

    private WildStep Hides(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        _hidden += seconds;
        if (Rushed(players, at) is { } loud) return BurstsOut(at, players, loud);
        if (!_chuckled && _hidden >= life.Chuckles)
        {
            _chuckled = true;
            host.Says(Call.Chuckles);
        }
        if (!_showed && _hidden >= life.Shows) _showed = true;
        var act = Seen.Hides;
        // With each twitch of its tail the leaves stir, very softly: that is how one finds it.
        var (round, now) = ((int)(_t / act.Seconds), _t % act.Seconds);
        if (round != _rounds) (_rounds, _twitch) = (round, 0);
        if (_twitch < life.Twitches.Count && now >= life.Twitches[_twitch])
        {
            _twitch++;
            Rustles(Sounds?.Stirs, 0.3);
        }
        if (Nearest(players, at, life.Hears) is not null) Now(Theft.Hushes);
        return _goes.Still(act);
    }

    /// <summary>Somebody who is too loud for so near: a sprint, or a weapon, from farther off than a jog.</summary>
    private WildVisitor? Rushed(IReadOnlyList<WildVisitor> players, WorldPosition at)
    {
        foreach (var who in players)
            if (Counts(who) && (who.Armed ? Gear.Sprints : GearOf(who)) is > Gear.Sneaks and var gear && Flat.Of(who.At).To(Flat.Of(at)) <= (gear == Gear.Sprints ? life.Startles : life.StartlesJogging)) return who;
        return null;
    }

    private WildStep Hushes(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        if (Rushed(players, at) is { } loud) return BurstsOut(at, players, loud);
        var nearest = Nearest(players, at, life.Hears + Farther);
        _quiet = nearest is null ? _quiet + seconds : 0;
        if (_quiet >= Hushed)
        {
            Now(Theft.Hides);
            return _goes.Still(Seen.Hides);
        }
        // The last time nobody has to pull at it: it can't bear it any longer.
        _near = nearest is { } one && Flat.Of(one.At).To(Flat.Of(at)) <= life.Tugs ? _near + seconds : 0;
        if (Finds + 1 >= Enough && _near >= life.Itself) ComesOut(itself: true);
        return _goes.Still(Seen.Hushes);
    }

    private void ComesOut(bool itself)
    {
        Now(Theft.Found);
        _itself = itself;
        Finds++;
        Rustles(Sounds?.Stirs, 0.3);
    }

    /// <summary>They were too loud: out on the other side, with an angry word, and into other leaves. That time doesn't count.</summary>
    private WildStep BurstsOut(WorldPosition at, IReadOnlyList<WildVisitor> players, in WildVisitor loud)
    {
        host.Says(Call.Flees);
        Rustles(Sounds?.ComesOut, 2);
        host.Tells(loud.Entity, StableReply.Done("wild/thief-heard"));
        _scared = true;
        TurnsAway(at, players);
        return _goes.Still(_whirl!);
    }

    private WildStep Found(double seconds, WorldPosition at)
    {
        var (act, skips) = _itself ? (life.FoundItself, life.Found.Seconds - life.FoundItself.Seconds) : (life.Found, 0);
        var step = _goes.Goes(seconds, act, _t, (life.Found.Name, skips));
        if (!_burst && _t >= life.Leaves - skips)
        {
            _burst = true;
            Rustles(Sounds?.ComesOut, 2);
        }
        if (_t < act.Seconds) return step;
        if (Finds >= Enough) Now(Theft.Brings);
        else
        {
            Picks(at, null);
            var off = Handling.Off(Flat.Of(at).Toward(Flat.Of(_to.At)), _goes.Yaw);
            _whirl = Math.Abs(off) < 75 ? life.Whirls : off > 0 ? life.WhirlsRight : life.WhirlsLeft;
            Now(Theft.Whirls);
        }
        return step;
    }

    // --------------------------------------------------------------------------------------------------- it brings it back

    private WildStep Brings(double seconds, WorldPosition at, WildVisitor? mark, bool fine)
    {
        var (here, them) = (Flat.Of(at), Flat.Of(mark!.Value.At));
        var far = here.To(them);
        // No walk sets off for less than this: it would stand there until its time is over.
        if (Math.Abs(far - life.Brings) > WildNumbers.ArrivedWithin && _t < GoesMost)
            return _goes.Walks(seconds, at, them.Along(far > 0.1 ? them.Toward(here) : _goes.Yaw + 180, life.Brings), far > 12 ? WildPace.Trot : WildPace.Walk, fine);
        if (Aside(at, mark.Value) > Straight) return _goes.Faces(seconds, at, them, fine, Straight);
        Now(Theft.LaysDown);
        return _goes.Still(life.LaysDown);
    }

    private WildStep LaysDown(WorldPosition at)
    {
        if (_t >= life.LetsGo && _held is not null)
        {
            _held.Dispose();
            _held = null;
            Lays(at);
        }
        if (_t >= life.LaysDown.Seconds)
        {
            Now(Theft.Sits);
            _took = false;
        }
        return _goes.Still(life.LaysDown);
    }

    /// <summary>The thing lies where its clip has left it.</summary>
    private void Lays(WorldPosition at)
    {
        var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(_goes.Yaw * Math.PI / 180));
        var off = Vector3.Transform(life.LiesAt, turned);
        var (found, ground) = host.Ground(new(at.X + off.X, at.Y + 1, at.Z + off.Z), 2);
        _lies = host.Stands(life.Boot, new(at.X + off.X, (found == Probe.Yes ? ground.Y : at.Y) + off.Y, at.Z + off.Z), Quaternion.Normalize(turned * life.LiesTurned), 0);
    }

    /// <summary>The prompt: at its tail for whoever is nearest, and at the end for the one it stole from.</summary>
    public (string Key, EntityId Reader)? Offer(IReadOnlyList<WildVisitor> players)
    {
        if (_at is not { } at) return null;
        if (Does == Theft.Hushes && Finds + 1 < Enough) return Nearest(players, at, life.Tugs) is { Armed: false } one ? ("prompt/tug-tail", one.Entity) : null;
        if (Does != Theft.Sits || Find(players, Mark) is not { Up: true, Away: false } mark || Flat.Of(mark.At).To(Flat.Of(at)) > life.Takes) return null;
        return (_took ? "prompt/get-on" : "prompt/take-back", mark.Entity);
    }

    private WorldPosition? _at;

    public void Accepts(WildVisitor who)
    {
        if (Does == Theft.Hushes) ComesOut(itself: false);
        else if (Does != Theft.Sits || who.Id != Mark) return;
        else if (!_took)
        {
            _took = true;
            Drops();
            host.Tells(who.Entity, StableReply.Done("wild/thief-friend"));
        }
        // The game is over with that. Somebody else's by now: it goes on sitting there.
        else if (host.Won(who)) Forgets();
    }

    // ------------------------------------------------------------------------------------------------------------- the end

    private WildStep GivesUp()
    {
        if (_held is null) Now(Theft.GoesHome);
        else if (_t >= life.LetsGo)
        {
            // Nobody saw it, and nobody wants it: it is gone as it falls.
            Drops();
        }
        else return _goes.Still(life.LaysDown);
        if (_t >= life.LaysDown.Seconds) Now(Theft.GoesHome);
        return _goes.Still(life.LaysDown);
    }

    private WildStep GoesHome(double seconds, WorldPosition at, bool fine)
    {
        Drops();
        var step = _goes.Walks(seconds, at, Flat.Of(_home), WildPace.Trot, fine);
        if (Flat.Of(at).To(Flat.Of(_home)) > 2 && _t < 2 * GoesMost && !_goes.Lost) return step;
        Forgets();
        return step;
    }

    /// <summary>As if nothing had been.</summary>
    private void Forgets()
    {
        (Mark, Finds, _still, _alone, _scared) = (0, 0, 0, 0, false);
        Now(Theft.Rests);
    }

    private void Angered(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        var from = Find(players, _hurtBy!.Value);
        _hurtBy = null;
        if (Does == Theft.Flees) return;
        Drops();
        host.Says(Call.Flees);
        _goes.Leaves(from is { } one ? Flat.Of(one.At).Toward(Flat.Of(at)) : _goes.Yaw);
        GoneToday = true;
        if (from is { } they) host.Tells(they.Entity, StableReply.No("wild/gone"));
        Now(Theft.Flees);
    }

    private WildStep Flees(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players, bool fine)
    {
        var step = _goes.RunsOff(seconds, at, 40, fine);
        Gone = _t >= FleesMost || _t > 2 && Nobody(at, players);
        return step;
    }

    /// <summary>Whether nobody near has it in their picture.</summary>
    private bool Nobody(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        foreach (var who in players)
            if (who.Up && Flat.Of(who.At).To(Flat.Of(at)) <= 80 && HunterLeap.Sees(who, at with { Y = at.Y + Height }, 60, host) != Probe.No) return false;
        return true;
    }
}
