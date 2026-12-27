// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Whether an animal gets from one place straight on to another, and how high the ground is there.</summary>
internal delegate Probe RunGround(Flat from, double y, Flat to, out double there);

/// <summary>What the body of a wild animal that runs its round is told for one step.</summary>
/// <param name="Yaw">The way it faces and goes, in degrees.</param>
/// <param name="Speed">Metres a second.</param>
/// <param name="Turn">Degrees a second it turns; below 0 to its left.</param>
/// <param name="Bend">The graph's number "turn", from -1 to 1.</param>
internal readonly record struct RunStep(double Yaw, double Speed, double Turn, double Bend);

/// <summary>
/// The way of a wild animal that somebody sits on who hasn't won it (<see cref="RunLife"/>): round after round about its own spot, always to its left, from where it stands and the way it faces. It speeds up and brakes
/// softly. It looks ahead along its round, and where that is blocked it bends more sharply, or slows and turns: never into water or a wall, never over an edge. Nothing here knows the game: called in every step, with
/// where the animal is.
/// </summary>
internal sealed class RunWay(RunLife run, Reins reins, double yaw, RunGround ground)
{
    private double _yaw = yaw, _speed, _turn, _bend, _bendRate;
    /// <summary>How sharp the way it has chosen bends, degrees a metre, and how fast it may go on it; where it looked along it, so many metres it found free from there, and the seconds since.</summary>
    private double _curve = 360 / run.Round, _cap = run.Speed, _free, _since;
    private Flat? _looked, _was;
    /// <summary>It turns where it stands, for no way is free; so many degrees it has turned so.</summary>
    private bool _spins;
    private double _spun, _stuck;
    private int _held;

    /// <summary>The round over cliffs it goes, as long as nothing is in its way there; how far along it is, and whether it still turns round to it.</summary>
    private CliffRound? _round;
    private double _on;
    private bool _faces;

    /// <summary>The way it faces, degrees.</summary>
    internal double Yaw => _yaw;
    /// <summary>Metres a second.</summary>
    internal double Speed => _speed;
    /// <summary>There is no way for it at all.</summary>
    internal bool Lost { get; private set; }

    /// <summary>How sharp the round itself bends, degrees a metre.</summary>
    private double Natural => 360 / (_round?.Length ?? run.Round);

    /// <summary>It goes this round over cliffs from now on. It has to stand on it.</summary>
    internal void Takes(CliffRound round) => (_round, _on, _faces, _looked) = (round, 0, true, null);
    /// <summary>It goes its ordinary round from where it is.</summary>
    internal void Leaves(string why)
    {
        if (_round is not null) Left = $"{why}, {_on:0} m along it";
        (_round, _faces, _looked) = (null, false, null);
    }
    /// <summary>For the log: why it has given up its round over cliffs, and where. Null: it hasn't.</summary>
    internal string? Left { get; private set; }

    /// <summary>The cliff that comes: metres and about how many seconds until it has to be off the ground for it. Null while it goes over none.</summary>
    internal (double Metres, double Seconds, CliffLeap Leap)? Cliff => !_faces && _round?.Next(_on) is var (metres, leap) ? (metres, Needs(metres), leap) : null;

    /// <summary>Seconds it needs for so many metres straight on.</summary>
    private double Needs(double metres)
    {
        var builds = Math.Max(0, run.Speed - _speed) / run.Push;
        var on = (_speed + run.Speed) / 2 * builds;
        return metres >= on ? builds + (metres - on) / run.Speed : (Math.Sqrt(_speed * _speed + 2 * run.Push * metres) - _speed) / run.Push;
    }

    /// <summary>One step along its way.</summary>
    /// <param name="seconds">The step.</param>
    /// <param name="at">Where it is.</param>
    /// <param name="y">How high.</param>
    /// <param name="brakes">What it brakes with to come to a stand; null: it goes on.</param>
    /// <param name="leaps">It is about to be off the ground for a cliff: nothing that comes on the ground matters any more.</param>
    internal RunStep Step(double seconds, Flat at, double y, double? brakes = null, bool leaps = false)
    {
        if (seconds <= 0 || Lost) return Now();
        if (leaps && _round is not null)
        {
            Turns(seconds, -Bends(at) * _speed);
            return Now();
        }
        Holds(seconds, at);
        _since += seconds;
        if (_round is { } round)
        {
            _on = round.Of(at);
            if (Math.Abs(round.Outside(at)) > CliffNumbers.Beside) Leaves($"{Math.Abs(round.Outside(at)):0.0} m beside it");
            else if (Faces(seconds, round, brakes)) return Now();
        }
        if (_looked is not { } from || from.To(at) >= RunNumbers.LookEvery || _since >= RunNumbers.LooksAfter || _spins) Look(at, y);
        var ahead = _free - (_looked?.To(at) ?? 0);
        var most = brakes is null && !_spins ? Math.Min(_cap, Math.Sqrt(2 * run.Brakes * Math.Max(0, ahead - RunNumbers.Margin))) : 0;
        if (Cliff is { } cliff)
        {
            // It comes to a cliff as fast as its leap goes. One that stops does so before it, as hard as it has to.
            if (brakes is null) most = Math.Min(most, Math.Sqrt(cliff.Leap.Speed * cliff.Leap.Speed + 2 * run.Brakes * Math.Max(0, cliff.Metres - _speed * RunNumbers.LeapsOff)));
            else if (cliff.Metres - RunNumbers.Margin < _speed * _speed / (2 * brakes)) brakes = WildNumbers.BrakesAtOnce;
        }
        if (_speed <= most) _speed = Math.Min(most, _speed + run.Push * seconds);
        else
        {
            // What is in its way came into sight late: it has to brake harder than it likes.
            var late = brakes is null && ahead - RunNumbers.Margin < _speed * _speed / (2 * run.Brakes) - 0.5;
            _speed = Math.Max(most, _speed - (late ? WildNumbers.BrakesAtOnce : brakes ?? run.Brakes) * seconds);
        }
        Turns(seconds, _spins && brakes is null ? -reins.TurnRate(0) : -(_round is null ? _curve : Bends(at)) * _speed);
        return Now();
    }

    /// <summary>A step off the ground: it goes on as fast as its leap carries it, along the round.</summary>
    internal RunStep Flies(double seconds, double speed, Flat at)
    {
        if (seconds <= 0) return Now();
        _speed = speed;
        (_looked, _was, _curve, _cap) = (null, null, Natural, run.Speed);
        if (_round is { } round) _on = round.Of(at);
        Turns(seconds, -Bends(at) * speed);
        return Now();
    }

    /// <summary>How sharp it bends to stay on its round: on one over cliffs it heads for the place a little way on, for it may have come off it.</summary>
    private double Bends(Flat at)
    {
        if (_round is not { } round) return Natural;
        var aim = round.At(round.Of(at) + CliffNumbers.Aims);
        var left = Math.Clamp(Handling.Off(_yaw, at.Toward(aim)), -90, 90) * Math.PI / 180;
        var most = reins.TurnRate(Math.Max(_speed, reins.Walk)) / Math.Max(_speed, reins.Walk);
        return Math.Clamp(2 * Math.Sin(left) / Math.Max(1, at.To(aim)) * 180 / Math.PI, -most, most);
    }

    /// <summary>Before it runs it turns where it stands until it faces the way its round goes.</summary>
    /// <returns>It turns.</returns>
    private bool Faces(double seconds, CliffRound round, double? brakes)
    {
        var off = Handling.Off(round.Yaw(_on), _yaw);
        if (!_faces || brakes is not null || Math.Abs(off) <= (_spun > 0 ? CliffNumbers.TurnsTo : CliffNumbers.TurnsFrom))
        {
            (_faces, _spun) = (false, 0);
            return false;
        }
        (_speed, _was) = (0, null);
        _spun += seconds;
        Turns(seconds, Math.Sign(off) * reins.TurnRate(0));
        return true;
    }

    /// <summary>Whether it may leap from <paramref name="runUp"/> metres ahead and come down <paramref name="far"/> metres beyond that: on its round, with all of it free, and as high there as where it takes off.</summary>
    internal bool Leaps(Flat at, double y, double runUp, double far)
    {
        if (_spins || _faces || (_round is null ? _curve : Bends(at)) > Natural * RunNumbers.LeapsStraight) return false;
        var (place, height, heading) = (at, y, _yaw);
        return Along(ref place, ref height, ref heading, Natural, runUp, out _) == runUp
            && height is var takeOff
            && Along(ref place, ref height, ref heading, Natural, far, out _) == far
            && Math.Abs(height - takeOff) <= RunNumbers.LeapLevel
            && Along(ref place, ref height, ref heading, Natural, RunNumbers.LandsWithRoom, out _) == RunNumbers.LandsWithRoom;
    }

    private RunStep Now() => new(_yaw, _speed, _turn, _bend);

    private void Turns(double seconds, double want)
    {
        var most = reins.TurnRate(_speed);
        _turn = Handling.Toward(_turn, Math.Clamp(want, -most, most), RunNumbers.TurnBuilds * seconds);
        var turned = _turn * seconds;
        _yaw = Handling.Off(_yaw + turned, 0);
        if (_spins) _spun += Math.Abs(turned);
        var (hundredths, rate) = Handling.Ease(_bend * 100, Math.Clamp(_turn / most, -1, 1) * 100, _bendRate, reins.BendEase, seconds);
        (_bend, _bendRate) = (hundredths / 100, rate);
    }

    /// <summary>It was told to go, and something holds it that nobody's rays see: it stands, turns away, and looks anew.</summary>
    private void Holds(double seconds, Flat at)
    {
        var came = _was is { } was ? was.To(at) : double.MaxValue;
        _was = at;
        _stuck = _speed > 1 && came < _speed * WildNumbers.StuckBelow * SaddleTick.Moved(seconds) ? _stuck + seconds : 0;
        if (_stuck < WildNumbers.StuckAfter) return;
        (_speed, _stuck, _was, _looked) = (0, 0, null, null);
        Spins();
        if (++_held > RunNumbers.Holds) Lost = true;
    }

    private void Spins()
    {
        if (_spins) return;
        Leaves("held by something");
        (_spins, _spun, _free) = (true, 0, 0);
    }

    /// <summary>It chooses its way: its round where that is free, else sharper, at the last as sharp as at a walk; and where nothing is, it turns where it stands until something is.</summary>
    private void Look(Flat at, double y)
    {
        // As far as it needs to stop, and on beyond what it goes before it looks again.
        var reach = Math.Max(RunNumbers.LooksLeast, _speed * _speed / (2 * run.Brakes) + RunNumbers.LooksOn * _speed + RunNumbers.Margin + 2 * RunNumbers.LookEvery);
        if (_round is { } round)
        {
            var goes = Ahead(round, at, y, reach, out var waits);
            if (waits && _looked is not null) return;
            // Something is in its way that wasn't there when the round was found.
            if (!waits && goes < reach) Leaves($"something in the way in {goes:0} m");
            else
            {
                (_curve, _cap, _free, _looked, _since) = (Natural, run.Speed, goes, at, 0);
                return;
            }
        }
        var now = Sharpest(Math.Max(_speed, reins.Walk));
        var (best, curve, cap, unknown, tried) = (-1.0, Natural, run.Speed, false, 0.0);
        foreach (var (bends, fast) in (ReadOnlySpan<(double, double)>)[(Natural, run.Speed), ((Natural + now) / 2, run.Speed), (now, run.Speed), (Sharpest(reins.Walk), reins.Walk)])
        {
            // At a walk or slower the last two are one and the same.
            if (bends <= tried + 0.1) continue;
            tried = bends;
            var (place, height, heading, once) = (at, y, _yaw, Math.Min(reach, 360 / bends));
            var free = Along(ref place, ref height, ref heading, bends, once, out var later);
            // The game has no time for the question just now: it goes on as far as it has seen, and asks again in the next step.
            if (later && _looked is not null && !_spins) return;
            unknown |= later;
            // Once round a small circle is round it for good.
            if (free >= once) free = reach;
            // The softer way stays unless a sharper one is clearly better.
            if (free > best + 0.5) (best, curve, cap) = (free, bends, fast);
            if (free >= reach) break;
        }
        if (_spins)
        {
            // It turns on until there is a good way on; after a whole turn there is none. Where nobody knows the ground it only waits.
            if (best >= Math.Min(reach, WildNumbers.Stride + RunNumbers.Margin)) _spins = false;
            else if (_spun >= 360 && !unknown) Lost = true;
        }
        else if (best < RunNumbers.Margin + 0.5 && _speed < 0.5 && !unknown) Spins();
        (_curve, _cap, _free, _looked, _since) = (curve, cap, best, at, 0);
    }

    /// <summary>So many metres of its round over cliffs are free from where it is; its leaps there count as free.</summary>
    /// <param name="later">The ground beyond isn't known yet.</param>
    private double Ahead(CliffRound round, Flat at, double y, double reach, out bool later)
    {
        later = false;
        var (place, height, on, gone) = (at, y, round.Of(at), 0.0);
        while (gone < reach - 1e-9)
        {
            var next = round.Next(on);
            if (next is var (metres, leap) && metres < 0.1)
            {
                (place, height, gone, on) = (round.At(leap.To), leap.ToY, gone + metres + leap.Far, leap.To);
                continue;
            }
            var piece = Math.Min(Math.Min(RunNumbers.Sample, next?.Metres ?? RunNumbers.Sample), reach - gone);
            var to = round.At(on + piece);
            var found = ground(place, height, to, out var there);
            if (found == Probe.Yes) found = ground(to, there, to.Along(round.Yaw(on + piece) + 90, RunNumbers.Side), out _);
            if (found != Probe.Yes)
            {
                later = found == Probe.Later;
                return gone;
            }
            (place, height, gone, on) = (to, there, gone + piece, on + piece);
        }
        return gone;
    }

    /// <summary>The sharpest it turns at a pace, degrees a metre; never softer than its round.</summary>
    private double Sharpest(double pace) => Math.Max(Natural, reins.TurnRate(pace) / pace);

    /// <summary>So many metres of a way that bends by <paramref name="bends"/> degrees a metre are free, from a place on; the place, height and way are those at the end of them.</summary>
    /// <param name="later">The ground beyond isn't known yet.</param>
    private double Along(ref Flat place, ref double height, ref double heading, double bends, double reach, out bool later)
    {
        later = false;
        for (var gone = 0.0; gone < reach - 1e-9;)
        {
            var piece = Math.Min(Math.Min(RunNumbers.Sample, RunNumbers.SampleTurns / bends), reach - gone);
            var next = place.Along(heading - bends * piece / 2, piece);
            var turned = heading - bends * piece;
            var found = ground(place, height, next, out var there);
            // And beside it, on the outside: to its right, for it turns to its left.
            if (found == Probe.Yes) found = ground(next, there, next.Along(turned + 90, RunNumbers.Side), out _);
            if (found != Probe.Yes)
            {
                later = found == Probe.Later;
                return gone;
            }
            (place, height, heading, gone) = (next, there, turned, gone + piece);
        }
        return reach;
    }
}
