// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a wild horse's body is told for one step.</summary>
/// <param name="Yaw">The way it faces, in degrees.</param>
/// <param name="Way">The way it goes: nearly always the same.</param>
/// <param name="Speed">Metres per second it goes by; 0 to stand.</param>
/// <param name="Shows">The state of its graph (<see cref="HorseClips.IdOf(Legs)"/>, <see cref="WildAct.Id"/>).</param>
/// <param name="Bend">The graph's number "turn", from -1 to 1: how sharp it turns, and how far round it is thrown when it shies.</param>
/// <param name="Gait">Its number for its gait (<see cref="Goes"/>); null: its graph has none.</param>
/// <param name="Sinks">Metres it lies deeper in tar than where it floats.</param>
/// <param name="Rests">It is at home there and goes nowhere: a bank close by doesn't have it come up out of the tar to step onto it.</param>
internal readonly record struct WildStep(double Yaw, double Way, double Speed, uint Shows, double Bend, int? Gait = null, double Sinks = 0, bool Rests = false);

/// <summary>
/// Brings one horse to where it wants to go, and shows what it does there. It has the weight of a ridden one: it comes up through its gaits and down again, its turns begin and end softly. It looks at
/// the ground ahead every few metres and goes round what is in its way. Nothing here knows the game: called in every step, with where the horse is.
/// </summary>
internal sealed class WildWalk(Mount mount)
{
    // First straight on, then a little to one side, the other, and more.
    private static readonly double[] Detours = [0, 35, -35, 70, -70, 110, -110];

    private readonly HorseLegs _legs = new(mount, WildNumbers.WrongLeadFor);
    private double _yaw, _seenYaw, _stuck;
    private bool _knows, _turns, _round;
    private int _detour;
    private Flat? _seenFrom, _detouredAt, _was;
    /// <summary>What it found before its nose when it looked there last, and from where.</summary>
    private (Flat At, double Yaw, bool Blocked)? _nose;
    /// <summary>Metres per second it goes by, below zero back; what pushes it; degrees a second it turns and what builds that up; and the graph's number with its own.</summary>
    private double _pace, _push, _turn, _turnRate, _bend, _bendRate;
    /// <summary>It was thrown round so far, from there; seconds since that began.</summary>
    private (double Share, double From, double At, bool Low)? _shies;
    /// <summary>Its head is in the grass, and seconds until it is up.</summary>
    private bool _low;
    private double _rises;
    private bool _nears;
    /// <summary>What it showed last while it stood; none after it has moved.</summary>
    private uint? _still;
    /// <summary>It is in the middle of what is not cut off (<see cref="WildAct.Until"/>), and since when; and in the step before this one.</summary>
    private (WildAct Act, double At)? _amid, _wasAmid;

    private readonly WildLife _life = mount.Wild ?? Mounts.Default.Wild!;
    private Reins Reins => mount.Reins;
    private WildActs Does => _life.Acts;
    private WildWays Ways => _life.Acts.Ways;
    /// <summary>What it shows while its head comes up; and with its head in the grass on its way.</summary>
    private uint Rises => Does.Rest?.Id ?? HorseClips.IdOf(WarHorse.Legs.Stand);
    private uint Low => Does.WalkLow?.Id ?? Rises;
    /// <summary>Whether it moves or turns: one that does neither stands for good.</summary>
    internal bool Busy { get; private set; }
    /// <summary>Metres per second.</summary>
    internal double Pace => _pace;
    /// <summary>It is thrown round just now, and nothing stops that.</summary>
    internal bool Shying => _shies is not null;

    /// <param name="seconds">The step.</param>
    /// <param name="at">Where it is.</param>
    /// <param name="yaw">The way its body faces.</param>
    /// <param name="horse">What it wants. Its goal is taken away when there is no way there.</param>
    /// <param name="free">Whether it can go on in a direction for the next few metres.</param>
    /// <param name="fine">Whether its body goes at any speed it is told. Else it knows three (<see cref="HorseReins"/>), and does nothing that goes by the hoof: it doesn't shy or step aside, and doesn't walk while it grazes.</param>
    internal WildStep Next(double seconds, Flat at, double yaw, WildMind horse, Func<double, Probe> free, bool fine = true)
    {
        if (!_knows || _shies is null && Math.Abs(Handling.Off(_yaw, yaw)) > Reins.Lag) (_yaw, _knows, _turn, _turnRate) = (yaw, true, 0, 0);
        (horse.Yaw, horse.Nears) = (_yaw, false);
        _rises = Math.Max(0, _rises - seconds);
        if (Busy) _still = null;
        (_wasAmid, _amid) = (_amid, null);
        if (_shies is null && horse.Shies) Frightened(seconds, at, horse, free, fine);
        var step = _shies is { } shies ? Shies(seconds, shies)
            : horse.Shies ? Stares(seconds)
            : _wasAmid is { } amid && horse.Act != amid.Act && horse.Mood != WildMood.Running && seconds > 0 ? Ends(seconds, amid)
            : horse.Meets is { } who && horse.Goal is not null ? Meets(seconds, at, horse, who, free, fine)
            : horse.Goal is { } goal && at.To(goal) > WildNumbers.ArrivedWithin ? Goes(seconds, at, horse, goal, at.To(goal), free, fine)
            : Stands(seconds, at, horse, free, fine);
        return fine ? step : step with { Speed = Coarse(step.Speed) };
    }

    // ------------------------------------------------------------------------------------------------------------ to a place

    private WildStep Goes(double seconds, Flat at, WildMind horse, Flat goal, double left, Func<double, Probe> free, bool fine)
    {
        var runs = horse.Pace is WildPace.Canter or WildPace.Gallop;
        var browses = fine && horse.Pace == WildPace.Browse;
        // Its head comes out of the grass before it goes anywhere. What frightens it doesn't wait for that.
        if (runs) (_low, _rises) = (false, 0);
        // A head that is on its way up comes up first, also when it goes down again.
        else if (browses ? _rises > 0 : Raises()) return Still(seconds, Rises);
        Busy = true;
        _turns = false;
        if (_detouredAt is { } since && since.To(at) > 2 * WildNumbers.Stride)
        {
            // One that only wants away goes on along what it came round. It would turn back to that for the sake of a goal behind it, again and again.
            if (horse.Away) horse.Goal = goal = at.Along(at.Toward(goal) + Detours[_detour], left);
            (_detour, _detouredAt) = (0, null);
        }
        var wants = at.Toward(goal) + horse.Bends + Detours[_detour];
        if (Stuck(seconds, at)) return Another(seconds, at, horse);
        // The ground it has looked at reaches some metres on, in about that direction.
        if (_seenFrom is not { } from || from.To(at) > WildNumbers.Stride * (runs ? 0.3 : 0.6) || Math.Abs(Handling.Off(_seenYaw, wants)) > WildNumbers.LooksAgain)
            switch (free(wants))
            {
                case Probe.Yes:
                    (_seenFrom, _seenYaw) = (at, wants);
                    break;
                case Probe.No:
                    return Another(seconds, at, horse);
                default:
                    // Nobody knows yet. As far as it has seen it may go on; one that walks comes to a stand within that.
                    if (_seenFrom is { } last && last.To(at) + (runs ? 0 : _pace * _pace / WildNumbers.BrakesAtOnce) <= WildNumbers.Stride) break;
                    return Halts(seconds);
            }
        var off = Handling.Off(wants, _yaw);
        // It stands, and has to turn round first. A run it bends round, a walk it stops for that.
        var stands = _pace < Reins.Stand;
        // Something was in its way: it turns away from that before it goes on.
        if (Math.Abs(off) > (browses ? WildNumbers.BrowsesAhead : _detouredAt is not null ? WildNumbers.TurnsFirst / 2 : WildNumbers.TurnsFirst) && (stands || !runs)) _round = true;
        else if (Math.Abs(off) < WildNumbers.TurnsFirst / 3 || !stands && runs) _round = false;
        // It turns with its head up.
        if (_round && stands && Raises()) return Still(seconds, Rises);
        var most = browses ? _life.Browses : horse.Pace switch { WildPace.Gallop => Reins.Gallop, WildPace.Canter => Reins.Canter, WildPace.Trot => Reins.Trot, _ => Reins.Walk };
        // Flat out only straight on: its clips of a bend are made for the gallop, and faster than that its feet would slide in them.
        if (horse is { Rushes: { } rushes, Pace: WildPace.Gallop }) most += Math.Max(0, rushes - most) * (1 - Math.Min(1, Math.Abs(_bend)));
        if (runs && Math.Abs(off) > WildNumbers.TurnsFirst) most = Reins.Canter;
        var brake = runs ? WildNumbers.Brakes : browses ? WildNumbers.BrowsesBrakes : WildNumbers.BrakesWalking;
        // Out of a run it comes round only in a wide bend: into the water or a wall it would go meanwhile.
        var blocked = runs && Math.Abs(off) > WildNumbers.LooksAgain && Blocked(at, free);
        var to = _round || horse.Yields || blocked ? 0 : Math.Min(most, Math.Sqrt(2 * brake * left));
        Paces(seconds, to, runs ? horse.Rushes is null ? Reins.Push : Reins.SprintPush : browses ? WildNumbers.BrowsesPush : WildNumbers.Push, blocked ? WildNumbers.BrakesAtOnce : runs ? WildNumbers.Brakes * 1.6 : WildNumbers.BrakesWalking * 1.6, browses ? 0 : Reins.SetOff);
        Turns(seconds, horse.Yields || _round && !stands ? 0 : off, runs);
        var legs = Legs(seconds);
        if (!browses || _round && !_low) return Moves(legs);
        _low = true;
        return Moves(Low);
    }

    /// <summary>Its pace comes up to another softly, and goes down softly: no push begins with a jerk.</summary>
    /// <param name="first">So fast it is with its first step.</param>
    private void Paces(double seconds, double to, double push, double pull, double first)
    {
        if (seconds <= 0) return;
        if (_pace == 0 && to != 0 && first > 0)
        {
            _pace = Math.CopySign(Math.Min(first, Math.Abs(to)), to);
            return;
        }
        var missing = to - _pace;
        var slower = Math.Abs(to) < Math.Abs(_pace);
        var want = Math.Clamp(missing * (slower ? 2 : 1) * Reins.EaseIn, slower && _pace > 0 ? -pull : -push, slower && _pace < 0 ? pull : push);
        _push = Handling.Toward(_push, want, Reins.Build * seconds);
        var next = _pace + _push * seconds;
        if (Math.Abs(missing) < 0.02 || (to - next) * missing < 0) (next, _push) = (to, 0);
        if (to == 0 && Math.Abs(next) < (first > 0 ? Reins.Stand : 0.1)) (next, _push) = (0, 0);
        _pace = next;
    }

    /// <summary>It turns by so many degrees more, no faster than its legs can, and eases into the new way.</summary>
    private void Turns(double seconds, double off, bool runs)
    {
        if (seconds <= 0) return;
        var pace = Math.Abs(_pace);
        var most = runs ? Reins.TurnRate(pace) : Math.Min(Reins.TurnRate(pace), _life.Turns);
        var ease = Reins.TurnEase(pace);
        (_turn, _turnRate) = Handling.Ease(_turn, Math.Clamp(off * WildNumbers.TurnsIn, -most, most), _turnRate, ease, seconds);
        _yaw = Handling.Off(_yaw + _turn * seconds, 0);
        Bends(seconds, _pace < 0 ? 0 : Math.Clamp((_turn + Reins.BendAhead * _turnRate) / Reins.TurnRate(pace), -1, 1));
    }

    private void Bends(double seconds, double to)
    {
        var (hundredths, rate) = Handling.Ease(_bend * 100, to * 100, _bendRate, Reins.BendEase, seconds);
        (_bend, _bendRate) = (hundredths / 100, rate);
    }

    private uint Legs(double seconds)
    {
        _legs.Step(new LegsStep(seconds, _pace, _turn, JumpWatch.Moment.None, false, 0, _bend));
        return _legs.State;
    }

    private WildStep Moves(uint shows) => new(_yaw, _pace < 0 ? Handling.Off(_yaw + 180, 0) : _yaw, Math.Abs(_pace), shows, _bend, _legs.Number);

    /// <summary>It goes nowhere in this step, and does nothing else either.</summary>
    private WildStep Still(double seconds, uint shows)
    {
        (_pace, _push, _turn, _turnRate) = (0, 0, 0, 0);
        _legs.Reset();
        Bends(seconds, 0);
        (Busy, _still) = (false, shows);
        return Moves(shows);
    }

    /// <summary>What it ran for is over: it comes out of its run before it does anything else. Null: it is no faster than at a walk.</summary>
    internal WildStep? Stops(double seconds) => _pace > Reins.Walk + 0.1 ? Halts(seconds) : null;

    /// <summary>The one of these springs that it can leave the ground with out of the stride it is in, and in how many seconds that begins; null: none before long.</summary>
    internal (RunningLeap.Spring Spring, double In)? Springs(double seconds, IReadOnlyList<RunningLeap.Spring> from) =>
        _legs.StrideAfter(seconds) is { } stride ? RunningLeap.Next(from, _legs.Gait, stride.Share, stride.Seconds) : null;

    /// <summary>It stops where it goes, as short as it can.</summary>
    private WildStep Halts(double seconds)
    {
        Paces(seconds, 0, Reins.Pull, WildNumbers.BrakesAtOnce, Reins.SetOff);
        Turns(seconds, 0, runs: true);
        _was = null;
        Busy = true;
        return Moves(_low ? Low : Legs(seconds));
    }

    /// <summary>Whether there is something before its nose: the way it goes now is not always the one it wants to go.</summary>
    private bool Blocked(Flat at, Func<double, Probe> free)
    {
        if (_nose is not { } nose || nose.At.To(at) > WildNumbers.Stride * 0.3 || Math.Abs(Handling.Off(nose.Yaw, _yaw)) > WildNumbers.LooksAgain)
            if (free(_yaw) is not Probe.Later and var found) _nose = (at, _yaw, found == Probe.No);
        return _nose is { Blocked: true };
    }

    /// <summary>It was told to go, and something holds it.</summary>
    private bool Stuck(double seconds, Flat at)
    {
        var (came, pace) = (_was is { } was ? was.To(at) : double.MaxValue, Math.Abs(_pace));
        _was = at;
        _stuck = pace > _life.Browses / 2 && came < pace * WildNumbers.StuckBelow * SaddleTick.Moved(seconds) ? _stuck + seconds : 0;
        return _stuck >= WildNumbers.StuckAfter;
    }

    /// <summary>No way there: the next one, or none.</summary>
    private WildStep Another(double seconds, Flat at, WildMind horse)
    {
        var held = _stuck > 0;
        (_seenFrom, _stuck, _was) = (null, 0, null);
        if (++_detour < Detours.Length) _detouredAt = at;
        else
        {
            horse.Goal = null;
            Forget();
        }
        // What holds it has taken its run already.
        if (held) (_pace, _push) = (0, 0);
        return Halts(seconds);
    }

    /// <summary>Its body isn't told anything at the moment: that it doesn't come on says nothing of the way.</summary>
    internal void Waits()
    {
        (_pace, _push, _turn, _turnRate, _bend, _bendRate, _stuck, _was, _nose, _shies, _amid, _knows) = (0, 0, 0, 0, 0, 0, 0, null, null, null, null, false);
        _legs.Reset();
    }

    /// <summary>A clip that took it somewhere has ended in a run: it goes on at that from here.</summary>
    internal void Leaves(double pace)
    {
        (_pace, _push, _still, _low, _rises) = (pace, Reins.Push, null, false, 0);
        _legs.Leave(pace);
    }

    private void Forget()
    {
        (_was, _stuck) = (null, 0);
        Straight();
    }

    /// <summary>It goes round nothing any more.</summary>
    private void Straight() => (_seenFrom, _detouredAt, _detour, _round) = (null, null, 0, false);

    // --------------------------------------------------------------------------------------------------------------- standing

    private WildStep Stands(double seconds, Flat at, WildMind horse, Func<double, Probe> free, bool fine)
    {
        Forget();
        _nears = false;
        if (_pace != 0)
        {
            var fast = _pace > Reins.Trot;
            // Where there is no way on at all it has to stand before that.
            Paces(seconds, 0, Reins.BackPush, _pace > Reins.Walk + 0.1 && Blocked(at, free) ? WildNumbers.BrakesAtOnce : fast ? WildNumbers.Brakes * 1.6 : WildNumbers.BrakesWalking * 1.6, _low ? 0 : Reins.SetOff);
            Turns(seconds, 0, runs: true);
            Busy = true;
            if (_pace != 0) return Moves(_low ? Low : Legs(seconds));
        }
        if (horse.TurnsIn > 0 && Math.Abs(_turn) < HorseLegs.TurnUntil)
        {
            horse.TurnsIn -= seconds;
            return Still(seconds, HorseClips.IdOf(WarHorse.Legs.Stand));
        }
        var act = horse.Act;
        // In the middle of something it doesn't turn about.
        if (horse.Faces is { } there && there.To(at) > 0.5 && (act is not { Loops: false } || horse.Acted == 0) && Faces(seconds, Handling.Off(at.Toward(there), _yaw), horse.FacesFrom) is { } turns) return turns;
        _turns = false;
        if (Math.Abs(_turn) >= HorseLegs.TurnUntil)
        {
            // What it turned to is of no matter any more: its turn runs out.
            Turns(seconds, 0, runs: false);
            Busy = true;
            return Moves(Legs(seconds));
        }
        return Acts(seconds, horse, free, fine);
    }

    /// <summary>It turns on the spot once something is so far aside, until it has it before it; null while there is nothing to turn for.</summary>
    private WildStep? Faces(double seconds, double off, double from, double until = 3, double quick = 1)
    {
        if (Math.Abs(off) > from) _turns = true;
        if (Math.Abs(off) < until) _turns = false;
        if (!_turns && Math.Abs(_turn) < HorseLegs.TurnUntil) return null;
        if (Raises()) return Still(seconds, Rises);
        Turns(seconds, _turns ? off * quick : 0, runs: false);
        Busy = true;
        // In the first moment it hasn't lifted a hoof yet.
        var legs = Legs(seconds);
        return Moves(legs == HorseClips.IdOf(WarHorse.Legs.Stand) && _still is { } still ? still : legs);
    }

    /// <summary>What it does while it stands.</summary>
    private WildStep Acts(double seconds, WildMind horse, Func<double, Probe> free, bool fine)
    {
        if (horse.Act is { } aside && Does.IsAside(aside) && horse.Acted == 0 && !(fine && free(_yaw + SideOf(aside)) == Probe.Yes)) horse.Acts(Does.Uneasy);
        if (horse.StartsIn > 0)
        {
            horse.StartsIn -= seconds;
            // One that has just gone with its nose in the grass has only its head to lift.
            if (_rises <= 0 && !(_low && _still is null)) return Still(seconds, _still ?? HorseClips.IdOf(WarHorse.Legs.Stand));
        }
        var act = horse.Act;
        // Whatever it begins, it begins with its head up.
        if ((act is null or { Low: false } || horse.Acted == 0) && Raises()) return Still(seconds, Rises);
        if (act is null) return Still(seconds, HorseClips.IdOf(WarHorse.Legs.Stand));
        var was = horse.Acted;
        horse.Acted += seconds;
        // One that has come to its end stands again, with its head up.
        (_low, _rises) = (act.Low && !horse.Done, 0);
        return seconds <= 0 ? Still(seconds, act.Id) : Ends(seconds, (act, was));
    }

    /// <summary>It goes on with what it is in the middle of. That is not cut off either when somebody holds an apple out to it: a hoof is in the air.</summary>
    private WildStep Ends(double seconds, (WildAct Act, double At) amid)
    {
        var (act, was) = amid;
        var step = Still(seconds, act.Id);
        _amid = was + seconds < act.Until ? (act, was + seconds) : null;
        if (SideOf(act) == 0) return step;
        var goes = (Ways.Aside(was + seconds) - Ways.Aside(was)) / seconds;
        Busy = goes > 0;
        return step with { Way = Handling.Off(_yaw + SideOf(act), 0), Speed = goes };
    }

    private double SideOf(WildAct act) => act == Does.UneasyLeft ? -90 : act == Does.UneasyRight ? 90 : 0;

    /// <summary>True until its head is out of the grass.</summary>
    private bool Raises()
    {
        if (_low) (_low, _rises) = (false, Does.Rest?.Seconds ?? 0);
        return _rises > 0;
    }

    // --------------------------------------------------------------------------------------------------------- up to somebody

    /// <summary>It comes up to somebody and stands before them, its nose at their hand: the last steps as they come, ahead or back. What it does there begins once it stands right.</summary>
    private WildStep Meets(double seconds, Flat at, WildMind horse, Flat who, Func<double, Probe> free, bool fine)
    {
        var (left, off) = (at.To(who) - _life.ComesTo, Handling.Off(at.Toward(who) - (horse.Feeds ? WildNumbers.PastThem : 0), _yaw));
        if (left > WildNumbers.NearsWithin)
        {
            _nears = false;
            return Goes(seconds, at, horse, who, left, free, fine);
        }
        if (horse.Act is { } act && horse.Acted > 0 && !horse.Done) return Acts(seconds, horse, free, fine);
        Straight();
        // It turns to them where it stands, and only then takes the last steps. A little it turns with these, to food: somebody waits for it there.
        var turnsAsItGoes = horse.Feeds && Math.Abs(left) > WildNumbers.HandSlack && Math.Abs(off) <= WildNumbers.HandSoonWithin;
        horse.Nears = horse.Feeds && !_low && _rises <= 0 && Math.Abs(left) <= WildNumbers.HandSoon && Math.Abs(off) <= WildNumbers.HandSoonWithin;
        if (turnsAsItGoes) _turns = false;
        else if (_pace == 0 && at.To(who) > 0.5 && (horse.Feeds ? Faces(seconds, off, WildNumbers.FacesFood * 2, WildNumbers.FacesFood, WildNumbers.TurnsToFood) : Faces(seconds, off, WildNumbers.FacesHand)) is { } turns) return turns;
        if (Raises()) return Still(seconds, Rises);
        if (Math.Abs(left) > WildNumbers.HandSlack) _nears = true;
        var there = Math.Abs(left) < WildNumbers.HandSlack / 3 || !fine && left < 0;
        if (there) _nears = false;
        var to = !_nears || Math.Abs(off) > WildNumbers.TurnsFirst ? 0 : Math.CopySign(Math.Min(left > 0 ? WildNumbers.Nears : Reins.Back, Math.Sqrt(2 * WildNumbers.BrakesWalking * Math.Abs(left))), left);
        // A wall behind it, or something before it that nobody's rays see: it stays where it is, and that is near enough.
        if (to < 0 && _pace >= 0 && free(_yaw + 180) == Probe.No || Stuck(seconds, at))
        {
            (horse.Goal, _pace, _push) = (null, 0, 0);
            return Halts(seconds);
        }
        if (_pace == 0 && to == 0)
        {
            _was = null;
            return Acts(seconds, horse, free, fine);
        }
        Paces(seconds, to, WildNumbers.Push, WildNumbers.BrakesWalking * 2, WildNumbers.Nears / 3);
        Turns(seconds, horse.Feeds ? off * WildNumbers.TurnsToFood : _pace > 0 && at.To(who) > 1 ? off : 0, runs: false);
        Busy = true;
        return Moves(Legs(seconds));
    }

    // --------------------------------------------------------------------------------------------------------------- frightened

    /// <summary>It has just taken fright. Whoever stands is thrown round to where it runs; one that is on its way there already just runs on.</summary>
    private void Frightened(double seconds, Flat at, WildMind horse, Func<double, Probe> free, bool fine)
    {
        if (horse.Goal is not { } goal || !fine || Does.Startle is null)
        {
            horse.Shies = false;
            return;
        }
        var wants = at.Toward(goal) + horse.Bends;
        var off = Handling.Off(wants, _yaw);
        if (_pace > Reins.Walk + 0.1 || _pace > Reins.SetOff && Math.Abs(off) < WildNumbers.TurnsFirst)
        {
            horse.Shies = false;
            return;
        }
        // One that walks or turns stops dead first.
        if ((horse.ShiesIn -= seconds) > 0 || _pace > 0 || Math.Abs(_turn) > _life.Turns / 2) return;
        var found = free(wants);
        // Not into a wall. As long as nobody knows it stands and stares.
        if (found == Probe.Later) return;
        horse.Shies = false;
        if (found == Probe.No) return;
        _shies = (Math.Clamp(off / Ways.Turns, -1, 1), _yaw, 0, _low || _rises > 0);
        (_seenFrom, _seenYaw, _pace, _push, _turn, _turnRate, _low, _rises) = (at, wants, 0, 0, 0, 0, false, 0);
    }

    /// <summary>It has seen it, and stands for one moment more as it stood.</summary>
    private WildStep Stares(double seconds)
    {
        if (_pace > 0) return Halts(seconds);
        if (_wasAmid is { } aside && SideOf(aside.Act) != 0 && seconds > 0) return Ends(seconds, aside);
        if (Math.Abs(_turn) < HorseLegs.TurnUntil) return Still(seconds, _still ?? (_low ? Low : HorseClips.IdOf(WarHorse.Legs.Stand)));
        Turns(seconds, 0, runs: false);
        Busy = true;
        return Moves(Legs(seconds));
    }

    private WildStep Shies(double seconds, (double Share, double From, double At, bool Low) shies)
    {
        var until = Math.Min(shies.At + seconds, Ways.Shies);
        var ((x0, z0, _), (x, z, yaw)) = (Ways.Shy(shies.Share, shies.At), Ways.Shy(shies.Share, until));
        (x, z) = (x - x0, z - z0);
        (_yaw, Busy, _was) = (Handling.Off(shies.From + yaw, 0), true, null);
        _bend = shies.Share;
        var over = shies.At + seconds >= Ways.Shies - 1e-9;
        _shies = over ? null : shies with { At = until };
        if (over)
        {
            // What is left of this step it goes on already.
            var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
            var on = Math.Max(0, shies.At + seconds - Ways.Shies) * Ways.Leaves;
            (x, z) = (x + on * sin, z + on * cos);
        }
        var goes = seconds > 0 ? Math.Sqrt(x * x + z * z) / seconds : 0;
        if (over)
        {
            // It leaves as the clip does: in the first stride of a canter.
            (_pace, _push, _bendRate) = (goes, Reins.Push, 0);
            _legs.Leave();
        }
        var way = Math.Abs(x) + Math.Abs(z) < 1e-9 ? 0 : Math.Atan2(x, z) * 180 / Math.PI;
        return new(_yaw, Handling.Off(shies.From + way, 0), goes, (shies.Low ? Does.StartleLow : Does.Startle)!.Id, _bend);
    }

    /// <summary>The nearest of the body's own three speeds, or none.</summary>
    private double Coarse(double speed) => speed < Reins.Stand ? 0 : HorseReins.Nearest(Reins, speed) switch
    {
        Kiln.GroundGait.Walk => Reins.Walk,
        Kiln.GroundGait.Run => Reins.Canter,
        _ => Reins.Gallop,
    };
}
