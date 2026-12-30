// SPDX-License-Identifier: MIT
using System.Globalization;
using Kiln;

namespace WarHorse;

/// <summary>What a hunting animal is at.</summary>
internal enum Prowl
{
    /// <summary>It comes up behind them: creeping, lying still, or after them upright.</summary>
    Creeps,
    /// <summary>It gathers for a leap.</summary>
    Gathers,
    Leaps,
    /// <summary>The end of a leap.</summary>
    Lands,
    /// <summary>There is no way to them from where it is: it goes round them, to come from another side.</summary>
    Rounds,
    /// <summary>It has missed, and turns round to them.</summary>
    Whirls,
    /// <summary>It has hit, and steps off them.</summary>
    StepsOff,
    /// <summary>It goes a way off, to come again.</summary>
    GoesOff,
    /// <summary>They have hurt it.</summary>
    Hisses,
    Startles,
    /// <summary>It goes for the rest of the day.</summary>
    Flees,
    /// <summary>It has had enough: it comes to sit by them.</summary>
    Comes,
    SitsDown,
    /// <summary>The hunt is over: it sits, and waits for meat.</summary>
    Sits,
    /// <summary>It has lost them, and goes unseen.</summary>
    Lost,
}

/// <summary>
/// The hunt of one animal (<see cref="HunterLife"/>): how it comes up behind somebody, leaps at them, and what it does when it has missed, hit or been hurt. Nothing here knows the game: called in every step with
/// where it is and where the players are, it says how it stands or goes; while it is in the air it says that through <see cref="IPlayHost.Leap"/> instead.
/// </summary>
internal sealed partial class HunterMind(HunterLife life, WildMind mind, Func<WildWalk> walk, IPlayHost host) : IWildPlay
{
    /// <summary>It gives the word so many seconds before it gathers at the earliest: the sound is over by then.</summary>
    private const double WarnsAhead = 2;
    /// <summary>A take-off the game doesn't allow for so long it gives up. The game may have its hands full for a moment: only so many of those in a row and there is no leaping here.</summary>
    private const double AsksFor = 1;
    private const int Tries = 3;
    /// <summary>Seconds it goes on in somebody's sight at the most before its body goes all the same.</summary>
    private const double GoesMost = 30;
    /// <summary>How near it creeps at the most, metres, and how far it gallops at a time when it goes.</summary>
    private const double Near = 2, RunsAway = 40;
    /// <summary>Seconds it goes by for how fast somebody moves, and between two looks whether it can leap.</summary>
    private const double Watches = 0.5;
    /// <summary>Metres beyond the place where it meets somebody who runs that it runs for: from there on it doesn't brake yet.</summary>
    private const double RunsThrough = 50;
    /// <summary>Degrees at the most between the way it faces and whoever drove it off: only then it is before them that it starts back, and else it just runs.</summary>
    private const double FacesThem = 70;

    /// <summary>Seconds without way after which it tries round the other side of what is before it, and after which it breaks off; so many metres are way. And as long as it goes round something at the most without coming nearer.</summary>
    private const double TriesOther = 4, BreaksOff = 8, IsWay = 1, RoundFor = 25;
    /// <summary>So often it breaks off without having got away from the spot. Then there is no way off that, a ledge for one: it is lost, and comes into the world anew (all-41: she stood on one for minutes).</summary>
    private const int BreaksOnSpot = 3;
    /// <summary>Degrees it goes round them then, how far ahead of it on its bow the place lies that it trots to, and from where on it has come round them by itself.</summary>
    private const double Bows = 100, BowsAhead = 35, CameRound = 5;
    /// <summary>Metres it goes higher or lower than they are on its bow, as where it comes into the world. On a mountain it trotted down below a wall, and never came up to them again.</summary>
    private const double OnLevel = 10;

    /// <summary>Metres the ground may fall for every metre round them and is a hillside still, no edge: 35 degrees. On one of 27 and more it never leapt, and the hunt had no end there. Nobody falls on such ground from its blow, for there is no room to lie.</summary>
    private static readonly double Hillside = Math.Tan(35 * Math.PI / 180);

    private readonly PlayWalk _goes = new(mind, walk, host, life.Height);
    private readonly Queue<(double At, Flat Where)> _path = new();
    private double _clock, _t, _seen, _sinceWarn, _awayFor, _openIn, _unsure;
    private bool _warned, _follows, _open, _there, _later, _sees;
    private uint? _hurtBy;
    private int _hurt;
    private Flat? _goal;
    private int _refusals;
    // The whirl, and the start back: round to its left.
    private bool _left;
    // On its way to them: from where on it hasn't made any, and for how long; how near it has been, how long it has gone round something since, and the way from them to it at the beginning.
    private Flat? _stood;
    private double _held, _nearest = double.MaxValue, _round, _beganAt;
    // Its bow round them: to which side, from where, and whether it had to turn back on it.
    private int _bow;
    private double _bowFrom, _bowOff;
    private bool _back;
    // Where it broke off, as long as it hasn't got away from there, and how often.
    private Flat? _broke;
    private int _breaks;

    internal Prowl Does { get; private set; }
    /// <summary>Whom it hunts (<see cref="WildVisitor.Id"/>).</summary>
    internal uint Prey { get; private set; }
    /// <summary>Leaps that missed, leaps that hit, and blows it has taken.</summary>
    internal int Misses { get; private set; }
    internal int Strikes { get; private set; }
    internal int Blows { get; private set; }
    public bool Gone { get; private set; }
    public bool GoneToday { get; private set; }
    /// <summary>The game doesn't let it leap: then there is no hunting at all.</summary>
    public string? Refused { get; private set; }
    /// <summary>Whether it is still at its hunt, and not sitting and waiting.</summary>
    public bool Plays => Does != Prowl.Sits || _hurtBy is not null;
    public bool TamedByOne => true;
    /// <summary>From the first of its leaps they got away from. Before that it goes for whoever strikes it.</summary>
    public uint Keeps => Misses > 0 && Does is not (Prowl.Startles or Prowl.Flees or Prowl.Lost) ? Prey : 0;

    /// <summary>It begins to hunt somebody, with nothing counted yet.</summary>
    internal void Begins(uint prey)
    {
        (Prey, Misses, Strikes, Blows, Gone, GoneToday) = (prey, 0, 0, 0, false, false);
        (_seen, _sees, _sinceWarn, _warned, _follows, _awayFor, _openIn, _hurtBy, _hurt) = (0, false, 0, false, false, 0, 0, null, 0);
        (_broke, _breaks) = (null, 0);
        _path.Clear();
        Now(Prowl.Creeps);
    }

    /// <summary>Somebody has hurt it. Only noted: asked in the middle of the game's work on the hit.</summary>
    public void Hurt(uint by) => (_hurtBy, _hurt) = (by, _hurt + 1);

    /// <summary>It has had enough and sits: it waits for meat.</summary>
    public void Settles()
    {
        (mind.Tires, mind.Sits) = (true, true);
        mind.Do(WildMood.Looking, 0, act: life.Sitting);
    }

    /// <summary>One step of it. Null while it is in the air: its body is told through <see cref="IPlayHost.Leap"/> then.</summary>
    public WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine = true)
    {
        _clock += seconds;
        _t += seconds;
        _goes.Begins(yaw);
        if (_broke is { } spot && spot.To(Flat.Of(at)) >= IsWay) (_broke, _breaks) = (null, 0);
        var prey = Find(players, Prey);
        Notes(prey);
        if (_hurtBy is not null && Does is not (Prowl.Leaps or Prowl.Lands))
        {
            Angered(at, players);
            // Whoever hit it is the one it is after now.
            prey = Find(players, Prey);
        }
        if (Does is Prowl.Creeps or Prowl.Gathers or Prowl.Rounds or Prowl.Whirls or Prowl.StepsOff or Prowl.GoesOff or Prowl.Hisses or Prowl.Comes or Prowl.SitsDown && Loses(seconds, at, prey)) Now(Prowl.Lost);
        switch (Does)
        {
            case Prowl.Creeps:
                return Creeps(seconds, at, prey!.Value, fine);
            case Prowl.Gathers:
                return Gathers(seconds, at, prey!.Value);
            case Prowl.Leaps:
                // It finishes the leap but no longer aims at somebody who left the ground or the hunt.
                if (prey is not { Up: true, Away: false }) prey = null;
                return _sprung < _lifts ? Pushes(seconds, at, prey) : Flight(seconds, at, players, prey);
            case Prowl.Lands:
                return Lands(seconds, at, players);
            case Prowl.Rounds:
                return Rounds(seconds, at, prey!.Value, fine);
            case Prowl.Whirls:
                return Whirls(seconds);
            case Prowl.StepsOff:
                return StepsOff(seconds, at, prey!.Value);
            case Prowl.GoesOff:
                return GoesOff(seconds, at, prey!.Value, fine);
            case Prowl.Hisses:
                if (_t >= life.Hisses.Seconds) Now(Prowl.Creeps);
                return _goes.Turned(seconds, at, Flat.Of(prey!.Value.At), life.Hisses);
            case Prowl.Startles:
                return Startles(seconds);
            case Prowl.Flees:
                return Runs(seconds, at, players, fine);
            case Prowl.Comes:
                return Comes(seconds, at, prey!.Value, fine);
            case Prowl.SitsDown:
                if (_t >= life.SitsDown.Seconds) Now(Prowl.Sits);
                return _goes.Still(life.SitsDown);
            case Prowl.Sits:
                return _goes.Still(life.Sitting);
            default:
                Gone = _t >= GoesMost || HunterLeap.Unseen(life, at, players, host);
                return _goes.Still(life.Lies);
        }
    }

    private void Now(Prowl next)
    {
        (Does, _t, _goal, _there) = (next, 0, null, false);
        (_stood, _held, _nearest, _round) = (null, 0, double.MaxValue, 0);
    }

    private static WildVisitor? Find(IReadOnlyList<WildVisitor> players, uint id)
    {
        foreach (var who in players)
            if (who.Id == id)
                return who;
        return null;
    }

    /// <summary>Where the one it hunts has been in the last moment.</summary>
    private void Notes(WildVisitor? prey)
    {
        if (prey is not { } one)
        {
            _path.Clear();
            return;
        }
        var where = Flat.Of(one.At);
        _path.Enqueue((_clock, where));
        while (_clock - _path.Peek().At > Watches) _path.Dequeue();
    }

    /// <summary>Metres a second they move along X and Z.</summary>
    /// <param name="over">Seconds it goes by: the fewer, the sooner it sees that they turn, and the more a hiccup of their connection counts.</param>
    private (double X, double Z) Velocity(Flat now, double over = Watches)
    {
        if (_path.Count == 0) return (0, 0);
        var was = _path.Peek();
        foreach (var one in _path)
        {
            if (_clock - one.At < over) break;
            was = one;
        }
        return _clock - was.At is > Watches / 3 and var seconds || over < Watches && (seconds = _clock - was.At) > over / 2 ? ((now.X - was.Where.X) / seconds, (now.Z - was.Where.Z) / seconds) : (0, 0);
    }

    /// <summary>Whether they run from it: at a sprint. Somebody who jogs on doesn't know yet that it is there.</summary>
    private bool Flees(in WildVisitor prey, Flat here)
    {
        var them = Flat.Of(prey.At);
        var (x, z) = Velocity(them);
        var speed = Math.Sqrt(x * x + z * z);
        return speed >= life.Flees && x * (them.X - here.X) + z * (them.Z - here.Z) > 0.5 * speed * here.To(them);
    }

    /// <summary>They are gone, can't be hunted, or have been too far off for too long.</summary>
    private bool Loses(double seconds, WorldPosition at, WildVisitor? prey)
    {
        if (prey is not { Up: true, Away: false } one) return true;
        _awayFor = Flat.Of(at).To(Flat.Of(one.At)) > life.LosesBeyond ? _awayFor + seconds : 0;
        return _awayFor >= life.LosesAfter;
    }

    // ----------------------------------------------------------------------------------------------------------- coming up

    private WildStep? Creeps(double seconds, WorldPosition at, in WildVisitor prey, bool fine)
    {
        var (here, them) = (Flat.Of(at), Flat.Of(prey.At));
        var far = here.To(them);
        // In a step in which the game can't say it is as in the one before: else it lay down for one step in the middle of its way.
        if (HunterLeap.Sees(prey, at with { Y = at.Y + life.Height }, life.Sight, host) is not Probe.Later and var sees) _sees = sees == Probe.Yes;
        var seen = _sees;
        if (seen) _seen += seconds;
        var flees = Flees(prey, here);
        // Who runs from it hears it as it sets off: that is all the warning they get.
        if (!_warned && (flees || far <= life.WarnsWithin))
        {
            host.Says(Call.Warns);
            (_warned, _sinceWarn) = (true, 0);
        }
        _sinceWarn += seconds;
        if (flees) return far <= life.LeapsWithin && Open(seconds, at, prey) && OutOfRun(seconds, at, prey) is { } leaps ? leaps : Rushes(seconds, at, them, fine);
        var (x, z) = Velocity(them);
        var speed = Math.Sqrt(x * x + z * z);
        if (!seen) _follows = speed > life.Creeps && far > (_follows ? life.LowWithin : life.LowWithin + 2);
        // They have stopped, or have seen it: it comes out of its run first.
        if ((seen || !_follows) && _goes.Stops(seconds) is { } stops) return stops;
        if ((far <= life.LeapsWithin || _seen >= life.SeenFor && far <= life.Farthest) && _warned && _sinceWarn >= WarnsAhead && Open(seconds, at, prey))
        {
            Now(Prowl.Gathers);
            return _goes.Still(life.Gathers);
        }
        // While they look at it, it lies. From near it would leap by now: then something keeps it from that.
        if (seen && (far > life.Farthest || _seen < life.SeenFor)) return _goes.Still(life.Lies);
        if (Holds(seconds, here, them))
        {
            _broke ??= here;
            if (++_breaks >= BreaksOnSpot)
            {
                host.Notes($"It doesn't get away from where it is, {far.ToString("0.0", CultureInfo.InvariantCulture)} m off them, and comes anew from elsewhere.");
                Now(Prowl.Lost);
                return _goes.Still(life.Lies);
            }
            Breaks(here, at.Y, prey);
            return Rounds(seconds, at, prey, fine);
        }
        if (seen) return _goes.Still(life.Lies);
        // In the slowest gait that gains on them: somebody jogs faster than it trots.
        var reins = mind.Mount.Reins;
        if (_follows) return _goes.Walks(seconds, at, them, speed < reins.Walk - 0.5 ? WildPace.Walk : speed < reins.Trot - 0.5 ? WildPace.Trot : WildPace.Canter, fine);
        return far < Near ? _goes.Still(life.Lies) : _goes.Creeps(seconds, at, them, life.Creep, life.Creeps) ?? _goes.Still(life.Lies);
    }

    /// <summary>Whether there is no way to them from here: something holds it, it goes round and round something, or it lies right before them and may not leap.</summary>
    private bool Holds(double seconds, Flat here, Flat them)
    {
        var far = here.To(them);
        if (_stood is null) _beganAt = Bearing(here, them);
        if (_stood is not { } stood || stood.To(here) >= IsWay) (_stood, _held) = (here, 0);
        else _held += seconds;
        if (far < _nearest - IsWay) (_nearest, _round) = (far, 0);
        else if (_goes.Rounds) _round += seconds;
        if (_held >= TriesOther && _held - seconds < TriesOther) _goes.Others();
        return _held >= BreaksOff || _round >= RoundFor;
    }

    /// <summary>It breaks off: it will come anew from another side, and gives its word again.</summary>
    private void Breaks(Flat here, double high, in WildVisitor prey)
    {
        var them = Flat.Of(prey.At);
        host.Notes(string.Create(CultureInfo.InvariantCulture, $"It finds no way to them from {here.To(them):0.0} m off, {(_held < BreaksOff ? "for it only goes round something" : _sees || here.To(them) < Near ? "for it may not leap there" : "for something holds it")}, and comes from another side."));
        var came = Handling.Off(Bearing(here, them), _beganAt);
        Now(Prowl.Rounds);
        (_warned, _sinceWarn, _seen, _back) = (false, 0, 0, false);
        _bowFrom = Bearing(here, them);
        // On to the side to which it has come some way already; else never twice the same way round.
        _bow = Math.Abs(came) > CameRound ? Math.Sign(came) : _bow > 0 ? -1 : 1;
        _bowOff = Math.Abs(prey.At.Y - high);
        var y = prey.At.Y + OnLevel;
        if (On(-_bow) > On(_bow)) _bow = -_bow;

        // How much of the bow to that side lies on their level.
        int On(int side) => new[] { Bows / 2, Bows }.Count(way => them.Along(_bowFrom + side * way, life.GoesOff) is var on && host.Ground(new(on.X, y, on.Z), 2 * OnLevel).Found == Probe.Yes);
    }

    /// <summary>The way from them to it, in degrees.</summary>
    private double Bearing(Flat here, Flat them) => them.To(here) > 0.1 ? them.Toward(here) : _goes.Yaw;

    /// <summary>In a bow round them, upright and at a trot.</summary>
    private WildStep Rounds(double seconds, WorldPosition at, in WildVisitor prey, bool fine)
    {
        var (here, them) = (Flat.Of(at), Flat.Of(prey.At));
        var now = Bearing(here, them);
        var step = _goes.Walks(seconds, at, them.Along(now + _bow * BowsAhead, Math.Clamp(here.To(them), life.GoesOff, life.Behind.Most)), WildPace.Trot, fine);
        var over = Handling.Off(now, _bowFrom) * _bow >= Bows || _t >= GoesMost / 2 || Flees(prey, here);
        // No way on, or too far up or down the mountain: back, and round the other side.
        var off = Math.Abs(at.Y - prey.At.Y);
        var ends = _goes.Lost || off > Math.Max(OnLevel, _bowOff + 1);
        // At the limit even the steps it takes to turn round can lead it down the mountain.
        if (step.Speed > 0 && off + WildNumbers.StepUp >= OnLevel)
        {
            var to = here.Along(step.Way, step.Speed * SaddleTick.Moved(seconds));
            var (found, ground) = host.Ground(new(to.X, at.Y + WildNumbers.StepUp, to.Z), 2 * WildNumbers.StepUp);
            if (found != Probe.Yes || Math.Abs(ground.Y - prey.At.Y) > Math.Max(OnLevel, off))
            {
                _goes.Rests();
                step = step with { Speed = 0 };
                ends = true;
            }
        }
        if (ends && !_back) (_bow, _back, _bowOff) = (-_bow, true, off);
        else over |= ends;
        if (over) Now(Prowl.Creeps);
        return step;
    }

    /// <summary>After somebody who runs, flat out and across the corner: to where they will be when it is there, and through that place. Up to where they are it would brake as before any goal, and never come nearer than
    /// 13 m to somebody at a sprint.</summary>
    private WildStep Rushes(double seconds, WorldPosition at, Flat them, bool fine)
    {
        var (here, (x, z)) = (Flat.Of(at), Velocity(them));
        // It may not leap there, over an edge for one: then it stays behind them, and doesn't run them over.
        if (here.To(them) <= life.LeapsWithin && !_open && !_later) return _goes.Walks(seconds, at, them, WildPace.Gallop, fine);
        var meets = them;
        for (var i = 0; i < 6; i++)
        {
            var until = here.To(meets) / life.Rushes;
            meets = new(them.X + x * until, them.Z + z * until);
        }
        return _goes.Walks(seconds, at, here.Along(here.Toward(meets), here.To(meets) + RunsThrough), WildPace.Gallop, fine, rushes: life.Rushes);
    }

    /// <summary>Whether it can leap at them: nothing solid between, and no drop near them.</summary>
    private bool Open(double seconds, WorldPosition at, in WildVisitor prey)
    {
        if ((_openIn -= seconds) > 0) return _open;
        var clear = host.AwaitsClear(at with { Y = at.Y + life.Height }, prey.At with { Y = prey.At.Y + HunterLeap.Middle });
        var edge = clear == Probe.Yes ? PlayGround.Edge(host, prey.At, life.Edge, life.Drop, Hillside) : Probe.Later;
        // Ground that the game still can't tell about counts as a drop, and is looked at no more often than one.
        _unsure = clear == Probe.Yes && edge == Probe.Later ? _unsure + seconds : 0;
        _later = clear == Probe.Later || _unsure > 0 && _unsure < PlayGround.Waits;
        _openIn = _later ? 0 : Watches;
        return _open = clear == Probe.Yes && edge == Probe.No;
    }

    private WildStep? Gathers(double seconds, WorldPosition at, in WildVisitor prey)
    {
        var (here, them) = (Flat.Of(at), Flat.Of(prey.At));
        // Who runs from it now is leapt at at once if it still reaches them, and else it is after them.
        if (Flees(prey, here))
        {
            if (here.To(them) <= life.Farthest && Open(seconds, at, prey) && Meets(here, prey, life.Pushes.Lifts, 0) is { Along: var fast } && fast <= life.Fastest * 0.9) return Leaps(seconds, at, prey, null);
            Now(Prowl.Creeps);
            return _goes.Still(life.Gathers);
        }
        // Its spring begins with the picture of its still moment, and has the last of the sign in it.
        if (_t >= life.Pushes.From)
        {
            _openIn = 0;
            if (here.To(them) <= life.Farthest)
            {
                if (Open(seconds, at, prey)) return Leaps(seconds, at, prey, null);
                // The game couldn't say in this step: it asks again and stays ready to spring. Else the whole sign began once more (prowl-33).
                if (_later && _t < life.Pushes.From + PlayGround.Waits) return _goes.Still(life.Gathers);
            }
            Now(Prowl.Creeps);
            return _goes.Still(life.Lies);
        }
        // Up to the still moment of the sign it follows them with its eyes, and whoever walks on, the place where it will meet them; then no more.
        return _t <= life.Still ? _goes.Turned(seconds, at, Meets(here, prey, life.Pushes.From - _t + life.Pushes.Lifts, 0).At, life.Gathers) : _goes.Still(life.Gathers);
    }

    private void After(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        var prey = Find(players, Prey);
        var enough = Strikes >= life.Strikes;
        GoneToday |= enough;
        // First off them, whatever comes then.
        if (_home && life.StepsOff is not null) Now(Prowl.StepsOff);
        else if (enough) Flee(at, prey);
        else if (_home) Now(Prowl.GoesOff);
        else if (prey is { } one && Handling.Off(Flat.Of(at).Toward(Flat.Of(one.At)), _goes.Yaw) is var off && Math.Abs(off) > 60)
        {
            // The nearer way round.
            _left = off < 0;
            Now(Prowl.Whirls);
        }
        else Again();
    }

    /// <summary>After a miss: it comes again, or it has had enough.</summary>
    private void Again() => Now(Misses >= life.Misses ? Prowl.Comes : Prowl.Creeps);

    private WildStep Whirls(double seconds)
    {
        var clip = _left ? life.WhirlLeft : life.WhirlRight;
        var step = _goes.Goes(seconds, clip, _t);
        if (_t >= clip.Seconds) Again();
        return step;
    }

    // --------------------------------------------------------------------------------------------------------------- after

    /// <summary>Backwards off whom it has struck.</summary>
    private WildStep StepsOff(double seconds, WorldPosition at, in WildVisitor prey)
    {
        var step = _goes.Goes(seconds, life.StepsOff!, _t);
        if (_t < life.StepsOff!.Seconds) return step;
        if (Strikes >= life.Strikes) Flee(at, prey);
        else Now(Prowl.GoesOff);
        return step;
    }

    /// <summary>Round in the air and away: at its end it is in a run already.</summary>
    private WildStep Startles(double seconds)
    {
        var step = _goes.Goes(seconds, life.Startles!, _t);
        if (_t < life.Startles!.Seconds) return step;
        Now(Prowl.Flees);
        _goes.Leaves(step.Yaw);
        _goes.RunsOn();
        return step;
    }

    private WildStep GoesOff(double seconds, WorldPosition at, in WildVisitor prey, bool fine)
    {
        var (here, them) = (Flat.Of(at), Flat.Of(prey.At));
        var goal = _goal ??= here.Along(them.To(here) > 0.1 ? them.Toward(here) : _goes.Yaw, life.GoesOff);
        var step = _goes.Walks(seconds, at, goal, WildPace.Trot, fine);
        if (_goes.Lost || here.To(goal) <= WildNumbers.ArrivedWithin * 2 || _t >= GoesMost / 3) Now(Prowl.Creeps);
        return step;
    }

    private void Angered(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        if (_hurtBy is not { } by) return;
        var blows = _hurt;
        (_hurtBy, _hurt) = (null, 0);
        if (Does is Prowl.Startles or Prowl.Flees) return;
        if (Prey != by) _path.Clear();
        (Prey, Misses, Gone) = (by, 0, false);
        Blows += blows;
        if (Blows < life.Blows) Now(Prowl.Hisses);
        else
        {
            var from = Find(players, by);
            Flee(at, from);
            // It starts back from what is before it; else there is nothing to turn from.
            if (life.Startles is not null && (from is not { } one || Math.Abs(Handling.Off(Flat.Of(at).Toward(Flat.Of(one.At)), _goes.Yaw)) <= FacesThem)) Now(Prowl.Startles);
        }
    }

    private void Flee(WorldPosition at, WildVisitor? from)
    {
        _goes.Leaves(from is { } one ? Flat.Of(one.At).Toward(Flat.Of(at)) : _goes.Yaw);
        GoneToday = true;
        if (from is { } they) host.Tells(they.Entity, StableReply.No("wild/gone"));
        Now(Prowl.Flees);
    }

    private WildStep Runs(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players, bool fine)
    {
        var step = _goes.RunsOff(seconds, at, RunsAway, fine);
        Gone = _t >= GoesMost || _t > 2 && HunterLeap.Unseen(life, at, players, host);
        return step;
    }

    private WildStep Comes(double seconds, WorldPosition at, in WildVisitor prey, bool fine)
    {
        var (here, them) = (Flat.Of(at), Flat.Of(prey.At));
        if (!_there)
        {
            var goal = _goal ??= them.Along(them.To(here) > 0.1 ? them.Toward(here) : _goes.Yaw, life.Sits);
            var step = _goes.Walks(seconds, at, goal, WildPace.Trot, fine);
            _there = _goes.Lost || here.To(goal) <= WildNumbers.ArrivedWithin || _t > GoesMost / 2;
            return step;
        }
        var turns = _goes.Faces(seconds, at, them, fine);
        // WildWalk doesn't turn towards somebody right under its feet.
        if (!_goes.Busy && (here.To(them) <= 0.5 || Math.Abs(Handling.Off(here.Toward(them), turns.Yaw)) <= WildNumbers.LooksAside + 5)) Now(Prowl.SitsDown);
        return turns;
    }
}
