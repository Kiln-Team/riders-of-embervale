// SPDX-License-Identifier: MIT
using System.Globalization;
using Kiln;

namespace WarHorse;

// The leap: the push on the ground, the flight, the blow or the ground.
internal sealed partial class HunterMind
{
    /// <summary>Seconds it goes by for how fast they move while it aims, and in the air, where the least turn of theirs counts.</summary>
    private const double Aims = 0.2, Minds = 0.1;
    /// <summary>Degrees it turns in the step in which it leaves the ground, at the most: whatever is more it has turned before.</summary>
    private const double LastTurn = 8;
    /// <summary>Out of a run it leaps only at what lies so many degrees off its way at the most.</summary>
    private const double Aside = 30;
    /// <summary>Metres a second it drifts in the air towards whoever it is about to hit, and degrees a second it turns there into the way it goes.</summary>
    private const double Drifts = 1, Banks = 150;
    /// <summary>Who runs is carried on by its blow as far as they run in so many seconds.</summary>
    private const double Carries = 0.1;
    /// <summary>One that goes no faster than this in the air leaps where it stands, at somebody right before it: its paws come as it comes down.</summary>
    private const double OnTheSpot = 1;
    /// <summary>It is level with somebody when they are no farther ahead of it than this, metres.</summary>
    private const double Level = 0.5;
    /// <summary>Its paws press on somebody's back when it is so many metres nearer to them than at the blow; for that it brakes so many seconds later, at the most.</summary>
    private const double Presses = 0.2, PressesFor = 0.05;

    // Its spring: the state it shows, how long that is, seconds until its feet are off the ground, and how long it has pushed; the pace it came with.
    private uint _springs;
    private double _springFor, _lifts, _sprung, _pace;
    // The flight: from where, how much higher it ends, how long it lasts and which way; how long it has been up, and how long it has asked to.
    private Flat _from;
    private double _fromY, _higher, _lasts, _way, _air, _asks;
    // Metres a second it goes along the ground in it, and aside, to the right; and at the blow, from where it brakes until it stands over whom it has struck. Seconds it goes on before that as it flew.
    private double _along, _side, _brakes, _on;
    /// <summary>Degrees its body is turned out of the way it leapt.</summary>
    private double _turned;
    private bool _off, _hit, _home, _harmed, _down;
    /// <summary>They have rolled since it left the ground, or it has been going past them for a moment: this one misses.</summary>
    private bool _slipped;
    private double _slips;
    private uint _struck;
    // For the log: how far off they were as it was told to leap, and whether it ran.
    private double _farAt;
    private bool _ran;

    /// <summary>Where it meets them if its spring begins now: the place where they are then, how long it is in the air, and how fast it goes for that. Its own way ends short of them: whom it throws down has to be so far before it at the blow.</summary>
    /// <param name="lifts">Seconds until it is off the ground.</param>
    /// <param name="pace">Metres a second it goes now.</param>
    private (Flat At, double Air, double Along) Meets(Flat here, in WildVisitor prey, double lifts, double pace)
    {
        var them = Flat.Of(prey.At);
        var ((x, z), at, air, short_) = (Velocity(them, Aims), them, life.Air.Least, life.Knocks?.Away.Blow ?? 0);
        for (var i = 0; i < 6; i++)
        {
            at = new(them.X + x * (lifts + air), them.Z + z * (lifts + air));
            // Never longer than its leaps are: what is too far for that would need more speed than it has.
            air = Math.Min(HunterLeap.Seconds(life, Math.Max(here.To(at) - short_, 0)), life.Air.Most);
        }
        // It gets faster evenly while it pushes.
        return (at, air, Math.Max(Math.Max(here.To(at) - short_, 0) - pace * lifts / 2, 0) / (air + lifts / 2));
    }

    /// <summary>Out of its run at somebody who runs from it: as soon as a leap at about its pace reaches them, and in the moment in which its stride goes over into a spring. Null: not yet.</summary>
    private WildStep? OutOfRun(double seconds, WorldPosition at, in WildVisitor prey)
    {
        var (here, pace) = (Flat.Of(at), _goes.Pace);
        var spring = _goes.Springs(seconds, life.FromRun.Springs);
        // One that lies there still springs as out of its sign.
        if (spring is null && pace > mind.Mount.Reins.Walk) return null;
        var (to, _, along) = Meets(here, prey, spring is { } one ? one.In + one.Spring.Lifts : life.Pushes.Lifts, spring is null ? 0 : pace);
        if (along > (spring is null ? life.Fastest * 0.9 : Math.Min(life.Fastest, pace + life.FromRun.Gains)) || Math.Abs(Handling.Off(here.Toward(to), _goes.Yaw)) > Aside) return null;
        // In the last step before its moment: with half a step it would go past every second one.
        return spring is { In: var waits } && waits >= seconds ? null : Leaps(seconds, at, prey, spring?.Spring);
    }

    /// <summary>It springs: from here on it can't be held back any more.</summary>
    /// <param name="spring">The one out of its stride; null: out of its sign.</param>
    private WildStep Leaps(double seconds, WorldPosition at, in WildVisitor prey, RunningLeap.Spring? spring)
    {
        var here = Flat.Of(at);
        (_springs, _springFor, _lifts, _pace) = spring is { } one ? (one.Look.State, one.Look.Seconds, one.Lifts, _goes.Pace) : (life.Springs.Id, life.Springs.Seconds, life.Pushes.Lifts, 0);
        (_ran, _farAt, _way) = (spring is not null, here.To(Flat.Of(prey.At)), _goes.Yaw);
        (_, _lasts, _along) = Meets(here, prey, _lifts, _pace);
        (_off, _air, _asks, _side, _turned, _slips, _sprung) = (false, 0, 0, 0, 0, 0, 0);
        (_hit, _home, _harmed, _down, _slipped, _seen) = (false, false, false, false, false, 0);
        _goes.Rests();
        Now(Prowl.Leaps);
        return Pushes(seconds, at, prey);
    }

    /// <summary>Its feet push it off, and its place gets faster under it; it turns to where it will meet them meanwhile.</summary>
    private WildStep Pushes(double seconds, WorldPosition at, in WildVisitor? prey)
    {
        var (here, moved) = (Flat.Of(at), SaddleTick.Moved(seconds));
        if (prey is { } one)
        {
            var (to, air, along) = Meets(here, one, _lifts - _sprung, _pace + (_along - _pace) * _sprung / _lifts);
            (_lasts, _along) = (air, Math.Min(along, life.Fastest));
            if (here.To(to) > Level) _way = Handling.Off(_way + Handling.Toward(0, Handling.Off(here.Toward(to), _way), life.Turns * moved), 0);
        }
        // The last of its steps on the ground may be a short one.
        var until = Math.Min(_sprung + moved, _lifts);
        var speed = _pace + (_along - _pace) * (_sprung + until) / 2 / _lifts;
        _sprung = _lifts - until < moved / 2 ? _lifts : until;
        if (_sprung >= _lifts) _from = here.Along(_way, speed * moved);
        return new(_way, _way, speed, _springs, 0);
    }

    /// <summary>It leaves the ground: where to is settled now.</summary>
    private void TakesOff(WorldPosition at, in WildVisitor? prey)
    {
        (_from, _fromY, _higher) = (Flat.Of(at), at.Y, 0);
        if (prey is not { } one) return;
        var (to, air, along) = Meets(_from, one, 0, 0);
        _way = Handling.Off(_way + Math.Clamp(Handling.Off(_from.Toward(to), _way), -LastTurn, LastTurn), 0);
        // It has its speed by now: what they changed since makes its flight longer or shorter, as far as that goes.
        var far = along * air;
        _lasts = Math.Clamp(_along > 0 ? far / _along : air, life.Air.Least, life.Air.Most);
        _along = Math.Min(far / _lasts, life.Fastest);
        // Its feet are to be on the ground at the blow, and on a slope that isn't as high as theirs.
        var down = _from.Along(_way, _along * _lasts);
        // Down a steep hill its landing can be more than one drop below take-off. Look down to their level as well.
        var top = Math.Max(one.At.Y, at.Y) + life.Drop;
        var (found, ground) = host.Ground(new(down.X, top, down.Z), top - one.At.Y + life.Drop);
        _higher = (found == Probe.Yes ? ground.Y : one.At.Y) - at.Y;
    }

    /// <summary>One step in the air: the order for it, and what the game says of its feet.</summary>
    private LeapAnswer Orders(double seconds, uint shows, double along)
    {
        var rise = HunterLeap.Rise(life, _air, _lasts, _higher);
        var (sin, cos) = Math.SinCos(_way * Math.PI / 180);
        var answer = host.Leap(new(new((float)(sin * along + cos * _side), (float)rise, (float)(cos * along - sin * _side)), Handling.Off(_way + _turned, 0), HunterLeap.Nose(life, _air, _lasts, rise, _along), _air >= _lasts / 2, shows));
        // For as long as its body really went, as PlayLeap has it.
        if (_off || answer != LeapAnswer.Refused) (_off, _air, _refusals) = (true, _air + SaddleTick.Moved(seconds), 0);
        else _asks += SaddleTick.Moved(seconds);
        return answer;
    }

    private WildStep? Flight(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players, WildVisitor? prey)
    {
        if (!_off) TakesOff(at, prey);
        else if (prey is { } one) Follows(seconds, at, one);
        var answer = Orders(seconds, _lifts + _air < _springFor ? _springs : life.Flies.Id, _along);
        if (_asks >= AsksFor)
        {
            if (++_refusals >= Tries) Refused = "the game doesn't let one take off";
            Now(Refused is not null ? Prowl.Lost : Prowl.Creeps);
            return _goes.Still(life.Lies);
        }
        if (_off && (Left(at, prey) <= life.Decides + SaddleTick.Moved(seconds) / 2 || _air > 0.2 && answer == LeapAnswer.Grounded)) Decides(seconds, at, players);
        return null;
    }

    /// <summary>Where somebody is from it: metres ahead on its way, and to the right of it.</summary>
    private (double Ahead, double Right) From(Flat here, Flat them)
    {
        var (sin, cos) = Math.SinCos(_way * Math.PI / 180);
        var (x, z) = (them.X - here.X, them.Z - here.Z);
        return (x * sin + z * cos, x * cos - z * sin);
    }

    /// <summary>Seconds until it can strike them: they are as far ahead as its paws reach, or it is down.</summary>
    private double Left(WorldPosition at, in WildVisitor? prey)
    {
        var down = _lasts - _air;
        if (prey is not { } one || _slipped || _slips > 0 || _along < OnTheSpot) return down;
        var them = Flat.Of(one.At);
        var (ahead, _) = From(Flat.Of(at), them);
        var goes = Velocity(them, Minds);
        var nears = _along - From(default, new(goes.X, goes.Z)).Ahead;
        var gap = ahead - (life.Knocks?.Away.Blow ?? 0);
        return gap <= 0 ? 0 : nears > 0 ? Math.Min(down, gap / nears) : down;
    }

    /// <summary>In the air it can do little for its aim: it drifts a hand's breadth to whoever is still where it leapt to, and slips past whoever isn't. That is decided anew in every step, by where they go now.</summary>
    private void Follows(double seconds, WorldPosition at, in WildVisitor prey)
    {
        var (them, moved) = (Flat.Of(prey.At), SaddleTick.Moved(seconds));
        var goes = Velocity(them, Minds);
        var ((ahead, right), (on, aside)) = (From(Flat.Of(at), them), From(default, new(goes.X, goes.Z)));
        var (down, nears, blow) = (Math.Max(_lasts - _air, moved), _along - on, life.Knocks?.Away.Blow ?? 0);
        // When its paws would be there, and how high it is then; and where they are at that moment.
        var meets = _along < OnTheSpot ? double.PositiveInfinity : ahead <= blow ? 0 : nears > 0 ? (ahead - blow) / nears : double.PositiveInfinity;
        var then = Math.Min(meets, down);
        var u = Math.Clamp((_air + then) / _lasts, 0, 1);
        var past = Math.Abs(right + aside * then) > life.Hits + Drifts * then || 4 * life.High * u * (1 - u) > life.HitsBelow || ahead - nears * then > blow + life.Hits;
        _slips = past ? _slips + moved : 0;
        // A roll is a roll, and what looked like a miss for a moment stays one: it doesn't come back at them in the air.
        _slipped |= prey.Dodges || _slips > Minds;
        var wants = 0.0;
        if (_slipped || past)
        {
            // Level with them it is to be that far beside them.
            var level = Math.Max((ahead - Level) / Math.Max(nears, 1), moved);
            var by = right + (aside - _side) * level;
            var side = by == 0 ? Misses % 2 == 0 ? 1 : -1 : Math.Sign(by);
            if (ahead > Level && Math.Abs(by) < life.Passes.Beside) wants = Math.Clamp(_side - side * (life.Passes.Beside - Math.Abs(by)) / level, -life.Passes.Fastest, life.Passes.Fastest);
            else wants = _side;
        }
        else wants = Math.Clamp((right + aside * then) / Math.Max(then, moved), -Drifts, Drifts);
        _side = Handling.Toward(_side, wants, 60 * moved);
        // Its body comes round into the way it really goes.
        _turned = Handling.Toward(_turned, Math.Atan2(_side, _along) * 180 / Math.PI, Banks * moved);
    }

    /// <summary>Whether it hits: decided as late as its clip allows, by where they are now.</summary>
    private void Decides(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        // From here on its way is the one it really goes.
        var ways = Math.Atan2(_side, _along) * 180 / Math.PI;
        (_way, _turned, _along, _side) = (Handling.Off(_way + ways, 0), _turned - ways, Math.Sqrt(_along * _along + _side * _side), 0);
        WildVisitor? under = null;
        foreach (var who in players)
            if (IsUnder(who, at, 0) && !(who.Id == Prey && _slipped) && (under is null || who.Id == Prey))
                under = who;
        if (under is { } one)
        {
            (_hit, _struck) = (true, one.Id);
            // Evenly, from the blow on; this step still takes it on as before. Who runs is carried on a little, and it with them.
            if (life.Knocks is { } knocks)
            {
                var (ahead, moved, on) = (From(Flat.Of(at), Flat.Of(one.At)).Ahead, SaddleTick.Moved(seconds), Runs(one));
                // From behind it flies on until its paws are on their back: braking before that, it came down short of them, and they fell by themselves.
                _on = knocks.For(one.Faces, _way).Ahead && _along > on ? Math.Clamp((ahead - knocks.Away.Blow + Presses) / (_along - on) - moved, 0, PressesFor) : 0;
                _brakes = Math.Clamp(2 * (ahead + on * Carries - _along * (moved + _on) - knocks.Away.Over) / (life.Skids.Struck - _on), 0, life.Fastest);
            }
        }
        else
        {
            Misses++;
            Tells(at, Find(players, Prey), "misses");
        }
        Now(Prowl.Lands);
    }

    /// <summary>Metres a second somebody runs from it, along its way.</summary>
    private double Runs(in WildVisitor who)
    {
        var goes = Velocity(Flat.Of(who.At), Minds);
        return who.Id == Prey ? Math.Max(0, From(default, new(goes.X, goes.Z)).Ahead) : 0;
    }

    /// <summary>Whether its paws meet them where it is now. They stand about as high as the ground it comes down on: by its own height in the air it missed everybody down a steep hillside.</summary>
    /// <param name="more">Metres more than it hits within: they are struck already, and this is the second look.</param>
    private bool IsUnder(in WildVisitor who, WorldPosition at, double more)
    {
        var (ahead, right) = From(Flat.Of(at), Flat.Of(who.At));
        var (blow, over) = life.Knocks?.Away ?? (0, 0);
        return who is { Up: true, Away: false, Dodges: false } && Math.Abs(who.At.Y - _fromY - _higher) <= 2 && Math.Abs(right) <= life.Hits + more && ahead <= blow + life.Hits + _along * life.Decides * 2 + more && ahead >= over - life.Hits - more;
    }

    /// <summary>Metres it still has to go so many seconds after the blow, until it stands over them.</summary>
    private double Rest(double after)
    {
        var (on, brakes) = (Math.Max(_on - after, 0), life.Skids.Struck - _on);
        var left = Math.Clamp(1 - (after - _on) / brakes, 0, 1);
        return _along * on + _brakes * left * left * brakes / 2;
    }

    /// <summary>Metres it has gone so many seconds after it came down beside them, as its clip has it: on as fast as it flew, and then evenly to its stand.</summary>
    private double Slid(double after)
    {
        var (on, left) = (Math.Min(after, life.RunsOn), Math.Clamp(1 - (after - life.RunsOn) / (life.Skids.Missed - life.RunsOn), 0, 1));
        return _along * (on + (life.Skids.Missed - life.RunsOn) * (1 - left * left) / 2);
    }

    private WildStep? Lands(double seconds, WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        // The first step of its clip is this one's first moment: the blow is that long ago.
        var ago = _t - seconds;
        if (_hit && !_harmed && _t >= life.HarmAfter)
        {
            // A second look: who has got away meanwhile takes no harm, and it finds nothing under its paws.
            _harmed = true;
            if (Find(players, _struck) is { } one && IsUnder(one, at, life.Hits / 2))
            {
                (_home, var falls) = (true, Probe.No);
                // Somebody else who stood under it costs the one it hunts nothing.
                if (_struck == Prey) Strikes++;
                if (life.Knocks is { } knocks)
                {
                    var stands = Flat.Of(at).Along(_way, Rest(ago) + knocks.Away.Over);
                    var how = knocks.For(one.Faces, _way);
                    falls = host.Knocks(one, how, new(stands.X, one.At.Y, stands.Z), how.Yaw(one.Faces, _way), ago);
                    // Whoever stays on their feet has its paws before them, and not its head in them.
                    if (falls == Probe.No) (_on, _brakes) = (0, Math.Clamp(2 * (From(Flat.Of(at), Flat.Of(one.At)).Ahead - life.StopsShort) / (life.Skids.Struck * Math.Pow(1 - ago / life.Skids.Struck, 2)), 0, life.Fastest));
                }
                host.Harms(one.Entity, life.Harm, life.Leaves);
                host.Hushes(one.Entity, life.FallsFree);
                Tells(at, one, falls switch { Probe.Yes => "hits, and they go down", Probe.No => "hits, and they stay on their feet, for there is no room to lie", _ => "hits, and the game can't say yet whether they have room to lie" });
            }
            else
            {
                Misses++;
                (_hit, _t, ago) = (false, seconds, 0);
                Tells(at, Find(players, _struck), "misses at the last moment");
            }
        }
        var act = _hit ? life.Struck : life.Missed;
        _turned = Handling.Toward(_turned, 0, Banks * SaddleTick.Moved(seconds));
        var speed = (_hit && life.Knocks is not null ? Rest(ago) - Rest(_t) : Slid(_t) - Slid(ago)) / Math.Max(SaddleTick.Moved(seconds), 1e-3);
        if (!_down)
        {
            _down = Orders(seconds, act.Id, speed) == LeapAnswer.Grounded || _air >= _lasts + 1.5;
            return null;
        }
        // One that stands on somebody goes off them before that is quite over: the next clip has the rest.
        if (_t >= (_home && life.StepsOff is not null ? life.StepsOffAt : act.Seconds)) After(at, players);
        return new(Handling.Off(_way + _turned, 0), _way, speed, act.Id, 0);
    }

    /// <summary>One line for each leap, so that whoever tells of one can be answered.</summary>
    private void Tells(WorldPosition at, WildVisitor? who, string how)
    {
        var (ahead, right) = who is { } one ? From(Flat.Of(at), Flat.Of(one.At)) : (0, 0);
        host.Notes(string.Create(CultureInfo.InvariantCulture, $"A leap {(_ran ? "out of the run" : "out of the sign")} from {_farAt:0.0} m: {how}{(_slipped ? ", they got out of its way" : "")}, {(who is null ? "nobody there" : $"{ahead:0.0} m ahead and {right:0.0} m aside of it")}{(who is { Faces: { } faces } && Math.Abs(Handling.Off(faces, _way)) < 90 ? ", from behind" : who is { Faces: not null } ? ", from the front" : "")}; {_air:0.00} s in the air at {_along:0.0} m/s, {Misses} missed and {Strikes} hit so far."));
    }
}
