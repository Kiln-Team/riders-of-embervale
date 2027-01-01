// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The parts of a ride.</summary>
internal enum DragonRidePhase : byte
{
    /// <summary>She flies, and the rider isn't on her yet.</summary>
    Boards,
    /// <summary>The cutscene at the beginning: no key counts.</summary>
    Opens,
    Rides, Breaks,
    /// <summary>She is tamed: the cutscene at the end, and then she glides until the rider lets go.</summary>
    Ends, Glides,
    /// <summary>No grip is left, and she rolls: in the middle of it they fall.</summary>
    Throws,
    Over,
    /// <summary>The rider has climbed on where she lay dazed, and up she goes: the cutscene has begun. (Last, so that the others keep their numbers.)</summary>
    LiftsOff,
}

internal enum RideEnd
{
    None,     NeverSat, Tamed, Thrown,
    /// <summary>The rider died or left, or her body went.</summary>
    Broken,
}

/// <summary>How the rider sits.</summary>
internal enum RidePose
{
    Sits, Low, LeansLeft, LeansRight, Braces, Surges, Slips, Thrown, LaysHand, HopsOn, ClimbsOn, Lands, LandsFast, GetsOff, Lies,
    /// <summary>What they do as she answers a key of theirs (<see cref="OwnSeat"/>): her stroke forward, a roll, a hard stop, out of a dive, a stroke upward; and as she strikes something.</summary>
    Goes, GoesOverLeft, GoesOverRight, Brakes, Pulls, Lifts, Bumps,
    /// <summary>For as long as she turns hard.</summary>
    LeansInLeft, LeansInRight,
    /// <summary>With her on the ground: she stands or walks; she lies down, and gets up again; the wild one comes to under them; and from her crouch until she is up in the air.</summary>
    Rides, LiesDown, GetsUp, Wakes, TakesOff,
}

/// <summary>What the rider's camera shows.</summary>
internal enum RideShot { Follows, Opening, Break, End, Falls, Climbs, Steers }

/// <summary>A dragon that is lent to a ride: whoever holds it says how she flies and what she shows. <see cref="WildDragons"/> lends one.</summary>
internal interface IDragonSteed
{
    EntityId Body { get; }
    /// <summary>Null: she is gone.</summary>
    DragonBody? Now { get; }
    /// <summary>The loan has ended.</summary>
    bool Over { get; }
    /// <summary>The right to steer her that came with the seat, as long as somebody sits on her.</summary>
    ControlLeaseId? Rider { get; set; }
    bool Fly(in DragonOrder order);
    void Show(in DragonStep step);
    /// <summary>She is wild again and flies off, with the health she has.</summary>
    void GiveBack();
}

/// <summary>A dragon that has just been tamed, as she goes over to whoever keeps the tamed ones: in the air, with her rider on her back.</summary>
/// <param name="Order">How she flies.</param>
/// <param name="Clip">What she shows, <paramref name="ClipAt"/> seconds after it began.</param>
internal readonly record struct DragonHandover(EntityId Body, RideSnapshot Seat, DragonOrder Order, DragonClip Clip, double ClipAt);

/// <summary>What a ride asks the running game.</summary>
internal interface IDragonRideHost
{
    /// <summary>She is tamed. True: she is her rider's from now on, and the ride has nothing more to say about either of them. False: nobody keeps her, and she goes back into the wild.</summary>
    bool Keeps(EntityId rider, in DragonHandover her) => false;
    /// <summary>How they get onto her where she lies: the way that <see cref="IDragonRidesHost.Reaches"/> has found. Asked just before <see cref="Board"/>, which seats them at its beginning.</summary>
    DragonClimb Climbs(EntityId dragon, EntityId rider) => DragonClimb.Beside;
    /// <summary>Seats the rider on her. Null: they aren't near enough yet, ask again.</summary>
    RideSnapshot? Board(EntityId dragon, EntityId rider);
    RideSnapshot Inspect(RideSessionId ride);
    /// <summary>They let go up here: they fall with their glider at hand, and the fall doesn't hurt them.</summary>
    void LetGo(RideSessionId ride);
    PlayerInputSample Keys(EntityId rider);
    /// <summary>The height of the ground under a place; null where nobody can tell now.</summary>
    double? Ground(WorldPosition place);
    void Tell(EntityId rider, DragonRideView view);
    void Shoot(EntityId rider, RideShot shot);
    void Pose(EntityId rider, RidePose pose);
    /// <summary>The picture answers a key.</summary>
    void Feels(EntityId rider, RideAnswer answer);
    /// <summary>Her voice, from her body.</summary>
    void Sounds(DragonCue cue);
    /// <summary>A line in the log.</summary>
    void Say(string line);
}

/// <summary>
/// One rider on a wild dragon in the air, from the seat to the end: the cutscene, her figures and the keys they ask for, the breaks, and how it ends. Called in every step of the
/// server; everything of the game is behind <see cref="IDragonRideHost"/>.
/// </summary>
/// <param name="clips">Her figures; those that are made today when nothing is said.</param>
/// <param name="stands">How she stands on the ground, where the ride begins there; null: she flies.</param>
/// <param name="breaks">So many of her breaks were reached in a ride before this one: it goes on from the last of them.</param>
/// <param name="answered">Each key is answered for this rider, and what they press counts for nothing.</param>
/// <param name="takes">Somebody takes her over when she has thrown her rider off, and is told how many breaks they had reached. Null, or its answer is no: she is wild again.</param>
internal sealed class DragonRide(IDragonRideHost host, IDragonSteed steed, EntityId rider, DragonRideRow row, DragonRideEase ease, ulong seed, WorldPosition middle, DragonRideClips? clips = null, HuntWay? stands = null, int breaks = 0, Func<int, bool>? takes = null, bool answered = false)
{
    /// <summary>Said again this often though nothing changed: the rider's game takes away what it hears nothing more about.</summary>
    internal const double AgainEvery = 1;
    /// <summary>Seconds without a body that can be steered until the ride is over.</summary>
    private const double AsleepMost = 4;

    /// <summary>What she does where she can't dive.</summary>
    private static readonly RideFigure[] s_instead = [RideFigure.Climb, RideFigure.Surge, RideFigure.Stop];

    private readonly DragonRideClips _clips = clips ?? DragonRideClips.Made;
    private readonly DragonRideGame _game = new(row, ease, breaks);
    private readonly DragonRideScript _script = new(seed);
    private readonly DragonRideKeys _keys = new();
    private readonly OneButton _button = new();
    private readonly DragonLooks _looks = new();
    private readonly List<DragonMoment> _moments = [];
    private DragonRideWay? _way;
    private HuntWay? _stands = stands;
    private readonly bool _fromGround = stands is not null;
    private DragonClimb _climb = DragonClimb.Beside;
    private RideSnapshot _seat;
    private bool _asked, _roars, _holds, _began;
    private double _in, _rest, _quiet, _looked, _asleep, _saidAt = double.NegativeInfinity, _clock, _slips;
    private int _which, _ask, _look, _around;
    /// <summary>Her last figure; and one that waits for the end of a beat.</summary>
    private RideFigure _last, _waits;
    /// <summary>The figure that runs into the one she flies, from her growl on; whether its key has been asked for already; and how many run into each other in this chain, with how many so far.</summary>
    private RideFigure _next;
    private bool _nextAsked;
    private int _chain = 1, _links = 1;
    private IReadOnlyList<RideAsk> _asks = [];
    private (RideAnswer Answer, int Prompt) _answer;
    private DragonOrder _order;
    private DragonRideView _said = DragonRideView.Nothing;
    private RidePose? _pose;
    /// <summary>They have slipped in this figure: what they did in it is broken off.</summary>
    private RideFigure _slippedIn;
    private double _slipShows, _throwsIn;

    internal EntityId Rider { get; } = rider;
    internal DragonRidePhase Phase { get; private set; } = DragonRidePhase.Boards;
    internal RideEnd End { get; private set; }
    /// <summary>She is her rider's now, and they are still on her.</summary>
    internal bool Kept { get; private set; }
    /// <summary>The seat this ride still holds; null before boarding or after it ends.</summary>
    internal RideSessionId? HeldSeat => _asked && !Over ? _seat.Id : null;
    /// <summary>The seat that was let go as this ride ended, for the caller to see that Kiln really ends it (<see cref="DragonSeats.LetGo"/>).</summary>
    internal RideSessionId? LeftSeat { get; private set; }
    /// <summary>Why nobody sat down, or why the seat was lost.</summary>
    internal RideReason Reason { get; private set; }
    internal DragonRideGame Game => _game;
    internal RideFigure Figure => _way?.Figure ?? RideFigure.None;
    internal DragonPart Part => _way?.Part ?? DragonPart.Circle;
    internal bool Over => Phase == DragonRidePhase.Over;
    /// <summary>The key of a figure has been shown that is still to come.</summary>
    internal bool Chaining => _nextAsked;

    /// <summary>A word of the rider's game.</summary>
    internal void Hear(DragonRideWord word)
    {
        if (word.Word == RideWord.Seen) _game.Seen(word.Prompt);
        else _holds = word.Word == RideWord.Holds;
    }

    /// <summary>It is over at once: an admin's command, or the mod stops.</summary>
    internal void Stop()
    {
        if (!Over) Ends(_asked && Phase != DragonRidePhase.Boards ? RideEnd.Broken : RideEnd.NeverSat);
    }

    /// <param name="passes">Seconds since the last step.</param>
    internal void Tick(double passes)
    {
        if (Over) return;
        // On a busy server she comes less far in a step than the time that passes: her way, her clips and all that hangs on them go with her. Only the keys go by the rider's own time.
        var seconds = Math.Min(passes, DragonNumbers.MovesMost);
        (_clock, _in) = (_clock + passes, _in + seconds);
        if (steed.Over)
        {
            Stop();
            return;
        }
        if (_asked)
        {
            _seat = host.Inspect(_seat.Id);
            if (_seat.Status is RideStatus.Ended or RideStatus.Refused)
            {
                Reason = _seat.Reason;
                Stop();
                return;
            }
        }
        if (steed.Now is not { Awake: true } body)
        {
            // The right to steer her changes hands when the rider sits down: that takes a few steps.
            if ((_asleep += passes) > AsleepMost) Stop();
            return;
        }
        _asleep = 0;
        var at = Off(body.Feet) + Vector3.Transform(DragonNumbers.Turns, body.Attitude);
        _moments.Clear();
        if (_stands is { } ground && !IsUp(ground, seconds, at, body)) return;
        _way ??= new DragonRideWay(default, at, body.Attitude, _clips);
        LookDown();

        switch (Phase)
        {
            case DragonRidePhase.Boards:
                Boards();
                break;
            case DragonRidePhase.Opens:
                Opens();
                break;
            case DragonRidePhase.Rides:
                Rides(seconds, passes, at);
                break;
            case DragonRidePhase.Breaks when _in >= DragonRideNumbers.Break && _way.Figure == RideFigure.None:
                _rest = _game.Rest;
                Go(DragonRidePhase.Rides, RideShot.Follows);
                break;
            case DragonRidePhase.Ends when _in >= _clips.Lasts(RideFigure.Rise) + DragonRideNumbers.Ends:
                Go(DragonRidePhase.Glides, RideShot.Follows);
                break;
            case DragonRidePhase.Glides when _in >= DragonRideNumbers.HandsOver && host.Keeps(Rider, new(steed.Body, _seat, _order, _looks.Clip, _looks.At)):
                Kept = true;
                Ends(RideEnd.Tamed);
                return;
            // Whoever presses it before that is only too early: it would cost them the dragon.
            case DragonRidePhase.Glides when _in >= DragonRideNumbers.Glides || _in >= DragonRideNumbers.HandsOver && LetsGo():
                Ends(RideEnd.Tamed);
                return;
            case DragonRidePhase.Throws when _in >= _throwsIn:
                Ends(RideEnd.Thrown);
                return;
        }
        if (Over) return;

        var figure = _way.Figure;
        var order = _order = _way.Step((float)seconds, at, body.OverGround);
        steed.Fly(order);
        var began = _began = _looks.Step(seconds, Wants(figure));
        if (_looks.Pushes) _moments.Add(DragonMoment.Beats);
        steed.Show(new(order, _looks.Clip, began, Math.Clamp(order.Bank / DragonClips.FullTurn, -1, 1), Math.Clamp(order.Pitch / DragonClips.FullClimb, -1, 1), -LooksBack, _moments, []) { Jerks = _slips > 0 ? DragonRideNumbers.Jerk - _slips : 0 });
        Sits(seconds);
        Tell();
    }

    // ---------------------------------------------------------------------------------------------------- the parts of it

    private void Boards()
    {
        if (!_asked)
        {
            if (_fromGround) _climb = host.Climbs(steed.Body, Rider);
            if (host.Board(steed.Body, Rider) is not { } seat)
            {
                if (_in > DragonRideNumbers.BoardsMost) Ends(RideEnd.NeverSat);
                return;
            }
            (_seat, _asked, _in) = (seat, true, 0);
            if (seat.Status is not (RideStatus.Boarding or RideStatus.Active))
            {
                Reason = seat.Reason;
                Ends(RideEnd.NeverSat);
                return;
            }
        }
        if (_seat.Lease is { Value: not 0 } lease) steed.Rider = lease;
        if (_seat.Status == RideStatus.Active) Go(_fromGround ? DragonRidePhase.LiftsOff : DragonRidePhase.Opens, _fromGround ? RideShot.Climbs : RideShot.Opening);
        else if (_in > DragonRideNumbers.BoardsMost) Ends(RideEnd.NeverSat);
    }

    /// <summary>One step on the ground, until she has left it: the rider climbs on, she comes to, gathers herself and goes up with a roar.</summary>
    /// <returns>She is up, and the ride goes on as every other.</returns>
    private bool IsUp(HuntWay ground, double seconds, Vector3 at, in DragonBody body)
    {
        if (Phase == DragonRidePhase.Boards) Boards();
        if (Over) return false;
        // They climb on while she still lies there, for only then their feet and hands find her. As they sit she notices, gets to her feet, and goes.
        var climbed = Phase == DragonRidePhase.LiftsOff && _in >= _climb.Sits;
        var wakes = HuntClips.DazedOut is { Loops: false } gets ? gets.Seconds : 0;
        if (climbed && _in >= _climb.Sits + wakes) ground.TakeOff();
        var order = ground.Step((float)seconds, at, body.OverGround);
        if (ground.Part == HuntPart.Away)
        {
            (_way, _stands) = (DragonRideWay.Rises(default, at, order.Velocity, order.Attitude, _clips), null);
            Go(DragonRidePhase.Opens, null);
            return true;
        }
        if (ground.Part == HuntPart.Rises && !_roars)
        {
            _roars = true;
            _moments.Add(DragonMoment.Roars);
        }
        steed.Fly(order);
        var began = _began = _looks.Step(seconds, ground.Part switch { HuntPart.Stands => climbed && wakes > 0 ? HuntClips.DazedOut : HuntClips.Dazed, HuntPart.Crouches => HuntClips.Crouches, _ => HuntClips.Rises });
        if (_looks.Pushes) _moments.Add(DragonMoment.Beats);
        steed.Show(new(order, _looks.Clip, began, Math.Clamp(order.Bank / DragonClips.FullTurn, -1, 1), Math.Clamp(order.Pitch / DragonClips.FullClimb, -1, 1), 0, _moments, []));
        Sits(seconds);
        Tell();
        return false;
    }

    /// <summary>She notices the rider, roars, and rolls once. One from the ground has roared already and rolls at once, on her way up.</summary>
    private void Opens()
    {
        if (!_roars && _in >= (_clips.Roar?.Acts ?? DragonRideNumbers.OpeningRoar))
        {
            _roars = true;
            _moments.Add(DragonMoment.Roars);
        }
        if (_which == 0 && (_fromGround || _in >= (_clips.Roar?.Clip.Seconds ?? DragonRideNumbers.OpeningRoll)))
        {
            _waits = _script[0] == RideFigure.RollRight ? RideFigure.RollLeft : RideFigure.RollRight;
            if (!Begins()) return;
            _which = -1;
        }
        if (!_fromGround && _in < DragonRideNumbers.Opens || _which == 0 || _way!.Figure != RideFigure.None) return;
        (_which, _rest) = (0, _game.Rest);
        Go(DragonRidePhase.Rides, RideShot.Follows);
    }

    private void Rides(double seconds, double passes, Vector3 at)
    {
        var prompt = _game.Prompt;
        _quiet = prompt is null ? _quiet + seconds : 0;
        var answer = answered ? _game.Step(passes, _game.Answers, true) : _game.Step(passes, _keys.Read(Keys(), _holds), _holds);
        if (answer != RideAnswer.None)
        {
            _answer = (answer, prompt?.Id ?? _answer.Prompt);
            if (answer != RideAnswer.Right) (_slips, _slipShows, _slippedIn) = (DragonRideNumbers.Jerk, DragonRideNumbers.SlipShows, _way!.Figure);
            host.Feels(Rider, answer);
            if (_game.Thrown)
            {
                _game.Drop();
                // In a roll they go when she has turned far enough over; and never before one has seen them lose their hold.
                _throwsIn = Math.Max(DragonRideNumbers.ThrownShows, _way!.Rolls ? _clips.Turned(_way.Figure, DragonRideNumbers.ThrownAt) - _way.Since(RideMoment.Begins) : 0);
                Go(DragonRidePhase.Throws, null);
                return;
            }
        }
        var flies = _way!.Figure != RideFigure.None;
        if (_game.Prompt is null && !_game.Tamed)
        {
            if (flies && _ask < _asks.Count)
            {
                // Its first key comes at the end of the sign.
                if (_ask == 0 ? _way.Since(RideMoment.Begins) >= Sign(_way.Figure) : _way.Since(_asks[_ask].From) is var since && since >= 0 && since >= _asks[_ask].After) _game.Ask(_asks[_ask++].Key);
            }
            // The very last key never comes alone, after a pause: then the chain gets one longer.
            else if (!_nextAsked && (_links < _chain || _links > 1 && _game.Left <= 1)) Chains(at);
        }
        if (flies) return;
        if (_next != RideFigure.None)
        {
            // Whatever became of its key: she growled, so it comes.
            _waits = _next;
            if (Begins()) Goes(_way.Figure, _links + 1);
            return;
        }
        if (_game.Prompt is not null) return;
        if (_game.Tamed)
        {
            // Up once more, still for a moment, and then she glides.
            _waits = RideFigure.Rise;
            if (!Begins()) return;
            _game.Drop();
            Go(DragonRidePhase.Ends, RideShot.End);
            return;
        }
        if (_game.BreakIsDue)
        {
            // Up against the sun; and past them all when she comes from a climb.
            if (_waits == RideFigure.None)
            {
                var next = _last == RideFigure.Climb ? RideFigure.Surge : RideFigure.Rise;
                if (!_way.Stays(next, at, Waits(next))) return;
                _waits = next;
            }
            if (!Begins()) return;
            _game.Rests();
            (_last, _asks) = (_way.Figure, []);
            Go(DragonRidePhase.Breaks, RideShot.Break);
            return;
        }
        Next(seconds, at);
    }

    private void Next(double seconds, Vector3 at)
    {
        if (_waits == RideFigure.None)
        {
            _rest -= seconds;
            var next = _script.Next(_which, _last, _game.MayDive);
            if (_quiet + Sign(next) < DragonRideNumbers.Breath || _rest > (next == RideFigure.Dive ? 0 : Early(next))) return;
            if (next == RideFigure.Dive)
            {
                if (_way!.TryDive(at))
                {
                    _moments.Add(DragonMoment.TipsOver);
                    Goes(next, 1);
                    return;
                }
                // Up again from the last one, or no good moment yet.
                if ((_looked += seconds) < DragonRideNumbers.DiveLooks) return;
                // Over high ground there never is one.
                next = s_instead.First(f => !DragonRideScript.Alike(f, _last) && f != _script[_which + 1]);
            }
            // Far out from her last one she comes back first.
            if (!_way!.Stays(next, at, Waits(next))) return;
            _waits = next;
        }
        if (!Begins()) return;
        // The sign of what comes.
        host.Sounds(DragonKinds.Tips);
        Goes(_way!.Figure, 1);
    }

    /// <param name="link">Its place in a chain, from 1.</param>
    private void Goes(RideFigure now, int link)
    {
        // How long a chain gets is settled as it begins, and nothing is chained to a dive.
        if (link == 1) _chain = now == RideFigure.Dive ? 1 : _game.Chain;
        (_which, _looked, _links, _last) = (_which + 1, 0, link, now);
        _rest = link > 1 ? DragonRideNumbers.ChainRests : _game.Rest;
        (_asks, _ask, _next, _nextAsked) = (DragonRideScript.Asks(now), _nextAsked ? 1 : 0, RideFigure.None, false);
        // They still hang on by one hand from the figure before: what they do in this one is not begun in its middle.
        if (_slipShows > 0) _slippedIn = now;
    }

    /// <summary>
    /// Towards the end the next figure runs into the one she flies. No clip is cut for it, or her body would jerk: it begins where the other one ends, as figures always may. But she growls while she still swings
    /// out, and its key is shown then. Whoever has just slipped is spared: there the chain breaks.
    /// </summary>
    private void Chains(Vector3 at)
    {
        if (_next == RideFigure.None)
        {
            if (_way!.Figure == RideFigure.None || _answer.Answer != RideAnswer.Right || _game.BreakIsDue || _quiet + DragonRideNumbers.ChainGrowls < DragonRideNumbers.Breath) return;
            var next = _script.Next(_which, _last, false);
            var until = Until(next);
            if (next == RideFigure.Dive || until > DragonRideNumbers.ChainAsks + DragonRideNumbers.ChainGrowls || until < DragonRideNumbers.ChainGrowls || !_way.Stays(next, at, until)) return;
            _next = next;
            host.Sounds(DragonKinds.Tips);
        }
        else if (_quiet >= DragonRideNumbers.Breath && Until(_next) <= DragonRideNumbers.ChainAsks)
        {
            _game.Ask(DragonRideScript.Asks(_next)[0].Key);
            _nextAsked = true;
        }
    }

    /// <summary>Seconds from the beginning of a figure to its first key.</summary>
    private double Sign(RideFigure figure) => _clips.Acts(figure) * _game.Sign;

    /// <summary>Seconds until this figure can begin after the one she flies: that has to be over, and then the beat of her wings. Endless where nobody can tell which beat that will be.</summary>
    private double Until(RideFigure next)
    {
        var ends = Math.Max(_clips.Lasts(_way!.Figure) - _way.Since(RideMoment.Begins), 0);
        if (First(next) is null) return ends;
        var clip = _looks.Clip;
        // Her figure's own clip ends together with it; without one she is in the loop after it by then, and so far into that.
        var into = clip.Loops ? _looks.At + ends : _looks.At + ends - clip.Seconds;
        if (into < 0.05) return Math.Max(clip.Seconds - _looks.At, ends);
        var beat = clip.Loops ? clip.Seam : DragonClips.After(clip).Seam;
        if (beat <= 0) return ends;
        var waits = beat - into % beat;
        return waits < 0.12 ? double.PositiveInfinity : ends + waits;
    }

    // ------------------------------------------------------------------------------------- her clips begin where a beat ends

    /// <summary>The clip a figure begins with, together with her way. Null: it has none of its own, or she flies in the right one already.</summary>
    private DragonClip? First(RideFigure figure)
    {
        var hard = DragonClips.After(_looks.Clip) == DragonClips.Launch;
        if (_clips.Of(figure) is { } made) return Shows(made) ? _looks.Clip : hard ? made.Hard : made.Clip;
        return figure is RideFigure.Climb or RideFigure.Rise && !hard ? DragonClips.Harder : null;
    }

    private bool Shows(DragonFigure made) => _looks.Clip == made.Clip || _looks.Clip == made.Hard;

    /// <summary>So much sooner than its time a figure may begin: a beat ends only now and then, and it shall be on time in the middle of many.</summary>
    private double Early(RideFigure figure) => First(figure) is null ? 0 : DragonClips.After(_looks.Clip).Seam / 2;

    /// <summary>Seconds until this figure can begin: until the beat, or the clip she is in, has ended.</summary>
    private double Waits(RideFigure figure) => First(figure) is null ? 0
        : !_looks.Clip.Loops ? Math.Max(_looks.Clip.Seconds - _looks.At, 0)
        : _looks.Clip.Seam > 0 ? _looks.Clip.Seam - _looks.At % _looks.Clip.Seam : 0;

    /// <summary>The figure that waits begins as soon as its clip has begun.</summary>
    private bool Begins()
    {
        if (_clips.Of(_waits) is { } made ? Shows(made) : First(_waits) is null || _looks.Clip == DragonClips.Harder && _began)
        {
            _way!.Begin(_waits);
            _waits = RideFigure.None;
            return true;
        }
        return false;
    }

    private PlayerInputSample Keys() => _button.Of(host.Keys(Rider), stays: false);

    /// <summary>In the air crouch lets go, as on a pegasus.</summary>
    private bool LetsGo() => Keys() is { Status: PlayerInputStatus.Fresh } keys && (keys.Pressed & PlayerInputButtons.Sneak) != 0;

    private void Go(DragonRidePhase phase, RideShot? shot)
    {
        (Phase, _in, _waits, _next, _nextAsked) = (phase, 0, RideFigure.None, RideFigure.None, false);
        if (shot is { } now) host.Shoot(Rider, now);
    }

    private void Ends(RideEnd how)
    {
        if (!Kept && _asked && _seat.Status is RideStatus.Boarding or RideStatus.Active)
        {
            LeftSeat = _seat.Id;
            host.LetGo(_seat.Id);
        }
        End = how;
        Go(DragonRidePhase.Over, Kept ? null : how == RideEnd.Thrown ? RideShot.Falls : _said.Shows ? RideShot.Follows : null);
        if (!Kept)
        {
            steed.Rider = null;
            if (!steed.Over && (how != RideEnd.Thrown || takes?.Invoke(_game.Reached) is not true)) steed.GiveBack();
        }
        Tell();
        host.Say($"a ride on a dragon: {how}{(Reason == RideReason.None ? "" : $" ({Reason})")} after {_clock:0} s, {_game.Rights} right keys, {_game.Slips} slips, {_game.Stamina:0.00} of her stamina left{(Kept ? ", and she is theirs" : "")}");
    }

    // ----------------------------------------------------------------------------------------------- what is seen of it

    /// <summary>How far her head is round to her rider, 0 to 1.</summary>
    private double LooksBack
    {
        get
        {
            if (Phase != DragonRidePhase.Ends) return 0;
            var since = _in - _clips.Lasts(RideFigure.Rise) - DragonRideNumbers.LooksAfter;
            var share = Math.Min(since, 2 * DragonRideNumbers.LooksRound + DragonRideNumbers.LooksFor - since) / DragonRideNumbers.LooksRound;
            return DragonFlight.Soft((float)share);
        }
    }

    /// <param name="figure">Hers before this step: in the last one her clip isn't left yet, for the next figure may follow it at once.</param>
    private DragonClip Wants(RideFigure figure)
    {
        if (Phase is DragonRidePhase.Boards or DragonRidePhase.Glides || Phase == DragonRidePhase.Ends && figure == RideFigure.None) return DragonClips.Glide;
        var loop = DragonClips.After(_looks.Clip);
        // Once she beats hard she goes on with it: the way back takes 5 s, and her next figure begins as well from there.
        var flies = loop == DragonClips.Launch ? loop : DragonClips.Beat;
        if (_waits != RideFigure.None && First(_waits) is { } first) return loop == DragonClips.Beat || loop == DragonClips.Launch || _looks.Clip == first ? first : flies;
        if (Phase == DragonRidePhase.Opens && _which == 0 && !_fromGround && _clips.Roar is { } roar && (_looks.Clip == DragonClips.Glide || _looks.Clip == roar.Clip)) return roar.Clip;
        return _way!.Part switch
        {
            DragonPart.Tip => _way.Shut ? DragonClips.PlungeIn : DragonClips.DiveIn,
            DragonPart.Dive => _way.Shut ? DragonClips.Plunge : DragonClips.Dive,
            DragonPart.PullOut => _way.Shut ? DragonClips.PlungeOut : DragonClips.PullOut,
            DragonPart.Climb => DragonClips.Launch,
            _ => _clips.Of(figure) is { } made && Shows(made) ? _looks.Clip : (figure is RideFigure.Climb or RideFigure.Rise ? DragonClips.Launch : flies),
        };
    }

    private void Sits(double seconds)
    {
        (_slips, _slipShows) = (_slips - seconds, _slipShows - seconds);
        if (Phase == DragonRidePhase.Boards) return;
        var pose = Does();
        if (pose == _pose) return;
        _pose = pose;
        host.Pose(Rider, pose);
    }

    /// <summary>What the rider does on her. A pose that is made for one of her figures begins together with it, and never in the middle.</summary>
    private RidePose Does()
    {
        // They sit up as she comes to and gets to her feet, and lie down on her neck once she gathers herself. She begins before the clip of their climb is over; the next one is said by then, and begins as that ends.
        if (Phase == DragonRidePhase.LiftsOff) return _in < _climb.Sits ? RidePose.ClimbsOn : _stands is { Part: HuntPart.Stands } ? RidePose.Wakes : RidePose.Low;
        var (way, figure) = (_way!, _way!.Figure);
        if (figure != _slippedIn) _slippedIn = RideFigure.None;
        switch (Phase)
        {
            case DragonRidePhase.Opens when !_fromGround && _in < DragonRideNumbers.HopsOn:
                return RidePose.HopsOn;
            case DragonRidePhase.Throws:
                return _in >= _throwsIn - DragonRideNumbers.ThrownShows ? RidePose.Thrown : RidePose.Sits;
            case DragonRidePhase.Ends when figure == RideFigure.None && _in >= _clips.Lasts(RideFigure.Rise) + DragonRideNumbers.LooksAfter:
            case DragonRidePhase.Glides when _in < DragonRideNumbers.HandsOver:
                return RidePose.LaysHand;
        }
        if (_slipShows > 0) return RidePose.Slips;
        if (way.Part is DragonPart.Tip or DragonPart.Dive or DragonPart.PullOut) return RidePose.Low;
        return figure switch
        {
            RideFigure.Climb or RideFigure.Rise => RidePose.Low,
            _ when _slippedIn != RideFigure.None => RidePose.Sits,
            RideFigure.RollLeft => RidePose.LeansLeft,
            RideFigure.RollRight => RidePose.LeansRight,
            RideFigure.Stop => RidePose.Braces,
            RideFigure.Surge => RidePose.Surges,
            _ => way.Part == DragonPart.Climb ? RidePose.Low : RidePose.Sits,
        };
    }

    private void Tell()
    {
        var prompt = Phase == DragonRidePhase.Rides ? _game.Prompt : null;
        var view = new DragonRideView
        {
            Phase = Phase,
            Stamina = HorseHudMessage.Pack(_game.Stamina),
            Full = HorseHudMessage.Pack(row.Stamina),
            Grips = (byte)_game.Grips,
            MostGrips = (byte)_game.MostGrips,
            Prompt = prompt?.Id ?? 0,
            Key = prompt?.Key ?? RideKey.None,
            WindowMs = (ushort)Math.Round((prompt?.Window ?? 0) * 1000),
            Holds = Phase == DragonRidePhase.Rides && _game.MustHold,
            Answer = _answer.Answer,
            Answered = _answer.Prompt,
            Cinema = Phase is DragonRidePhase.LiftsOff or DragonRidePhase.Opens or DragonRidePhase.Breaks or DragonRidePhase.Ends,
        };
        // Boarding shows nothing yet, but their game waits since the command: it has to hear when it waits for nothing.
        if (!Over && (!view.Shows && !_said.Shows || view == _said && _clock - _saidAt < AgainEvery)) return;
        (_said, _saidAt) = (view, _clock);
        host.Tell(Rider, view);
    }

    // ------------------------------------------------------------------------------------------------------------ places

    /// <summary>One look at the ground in each step, round and round: a dive has to stay clear of the highest hill under her.</summary>
    private void LookDown()
    {
        var (away, around) = DragonRideNumbers.Looks[_look];
        var turn = 2 * Math.PI * _around / around;
        WorldPosition place = new(middle.X + away * Math.Sin(turn), middle.Y + DragonNumbers.Height, middle.Z + away * Math.Cos(turn));
        if (host.Ground(place) is { } ground) _way!.Low = MathF.Max(_way.Low, (float)(ground - middle.Y));
        if (++_around >= around) (_look, _around) = ((_look + 1) % DragonRideNumbers.Looks.Count, 0);
    }

    private Vector3 Off(WorldPosition at) => new((float)(at.X - middle.X), (float)(at.Y - middle.Y), (float)(at.Z - middle.Z));
}
