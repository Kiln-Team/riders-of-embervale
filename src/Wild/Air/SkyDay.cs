// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Somebody whom one that lives up there may see.</summary>
/// <param name="Noise">How loud they are (<see cref="WildNerves.Noise"/>).</param>
internal readonly record struct SkySeen(WorldPosition At, double Noise)
{
    internal Flat Flat => Flat.Of(At);
    /// <summary>They run about, or have a weapon out: it doesn't come down to that.</summary>
    internal bool Loud => Noise > WildNumbers.Jogging;
}

/// <summary>What it goes by in a step of its day.</summary>
/// <param name="People">All who are up, wherever they are.</param>
/// <param name="Keeps">It has something to do on the ground: it eats, or somebody is about to get on it.</param>
/// <param name="Scare">It has just been frightened, and by what stands there.</param>
internal readonly record struct SkySees(IReadOnlyList<SkySeen> People, bool Keeps = false, Flat? Scare = null);

/// <summary>
/// The day of an animal that lives on the heights and has wings (<see cref="SkyLife"/>), as long as nobody sits on it: it circles over its place, comes down to graze, goes up again when it is alone, and flies off when it is
/// frightened, to another good height, from where it flies home once all is quiet. On the ground its herd's mind has it (<see cref="HerdMind"/>); what flies here is the same <see cref="Flight"/> as under a rider. Called
/// in every step, with where its body is. Nothing here knows the game.
/// </summary>
internal sealed class SkyDay
{
    private enum Does
    {
        /// <summary>It is on the ground.</summary>
        Grazes,
        Circles,
        /// <summary>It is on its way down to a place.</summary>
        Comes,
        /// <summary>It flies away from somebody, and looks for a place meanwhile.</summary>
        Flees,
    }

    private readonly SkyLife _sky;
    private readonly HorseBody _horse;
    private readonly Action<string> _says;
    private readonly SkyGround _ground;
    private readonly SkyWay _way;
    private readonly SkyThings _things;
    private readonly SkyDown _down;
    private WildDice _dice;
    private Does _does;
    /// <summary>Seconds of this; seconds until it goes up, or comes down, by itself; and seconds until it tries again what it couldn't.</summary>
    private double _since, _left, _again;
    private WorldPosition _at;
    /// <summary>The middle of its circle, how high it flies there, and which way round.</summary>
    private Flat _middle;
    private double _high, _sinks;
    private int _round = 1;
    /// <summary>What it fled from, how many places it has looked at since, and the best of them.</summary>
    private Flat _from;
    private int _looked, _waits;
    private WorldPosition? _best;
    /// <summary>The place it flees to is known, and nobody has been told yet.</summary>
    private bool _tells;
    private (double Heading, double Speed)? _drifts;
    private double _asks;
    private SkySees _sees = new([]);

    /// <param name="home">Where it lives; <paramref name="at"/>: where it is now.</param>
    internal SkyDay(IFlightHost air, ISaddleHost world, HorseBody horse, SkyLife sky, WorldPosition home, WorldPosition at, WildDice dice, SkyGround ground, Func<WorldPosition, WorldPosition, Probe> clear, Func<WorldPosition, Probe> stands,
        Action<string> says)
    {
        (_sky, _horse, _dice, _says, _ground) = (sky, horse, dice, says, ground);
        Flight = new Flight(air, world, horse, null);
        _way = new SkyWay(ground, clear);
        _things = new SkyThings(world.Around);
        _down = new SkyDown(horse.Mount.Air!.Wings, _way, ground, clear, stands, _things);
        (Home, Spot, _middle, _high) = (home, at, Flat.Of(home), home.Y + sky.High);
        _sinks = _dice.Between(sky.Sinks.Least, sky.Sinks.Most);
        if (_dice.Share() < 0.5) _round = -1;
    }

    /// <summary>Where it lives, and where it is or was last on the ground.</summary>
    internal WorldPosition Home { get; }
    internal WorldPosition Spot { get; private set; }
    internal Flight Flight { get; }
    internal bool Aloft => Flight.Up || _drifts is not null;
    /// <summary>It is on the ground somewhere else than where it lives.</summary>
    internal bool Away => Flat.Of(Spot).To(Flat.Of(Home)) > SkyNumbers.AtHome;
    /// <summary>Where it wants to come down.</summary>
    internal WorldPosition? Place => _does == Does.Comes ? _down.Place : null;
    /// <summary>It goes its rounds up there, in no hurry: that is when it calls.</summary>
    internal bool Circles => Aloft && _does == Does.Circles;
    /// <summary>It has found out where it flees to: said once. Null in it: to no place, it only circles.</summary>
    internal bool Fled(out WorldPosition? to)
    {
        to = _best;
        var tells = _tells;
        _tells = false;
        return tells;
    }

    /// <summary>Somebody else had it up there, and it is left to itself now.</summary>
    internal void Drifts(double heading, double speed) => _drifts = (heading, speed);

    /// <summary>One step. True: it is in the air, or about to be, and nobody walks it.</summary>
    internal bool Step(double seconds, EntityTransform body, in SkySees sees)
    {
        (_at, _sees, _since, _again) = (body.Position, sees, _since + seconds, _again - seconds);
        FlightTick tick = new(seconds, default, false, body);
        return Flight.Up ? Flies(tick) : Stands(tick);
    }

    /// <summary>It is no longer its own master: somebody has got on, or its body is gone.</summary>
    internal void Ends()
    {
        if (Flight.Up) Flight.Ends("somebody else has it");
        (_drifts, _tells) = (null, false);
        Now(Does.Grazes);
    }

    private void Now(Does does) => (_does, _since) = (does, 0);
    private double Nearest(Flat at) => _sees.People.Count == 0 ? double.PositiveInfinity : _sees.People.Min(who => who.Flat.To(at));

    // ------------------------------------------------------------------------------------------------------------ on the ground

    // A guardian comes back to its own nest even if somebody nearby has a weapon out. Keep
    // the landing clear of people. Once down, it asks for empty hands before it eats.
    private bool LandingBusy(Flat at, bool coming = false) => _horse.Mount.Wild?.Nests is { } nest
        ? Nearest(at) < nest.Room : _sees.People.Any(who => who.Loud && (coming ? who.Flat.To(at) < _sky.ComesDownFor : who.Flat.To(at) <= _sky.ComesDownFor));

    private bool Stands(in FlightTick tick)
    {
        if (_drifts is { } way) return Drifted(tick, way);
        var alone = Nearest(Flat.Of(_at)) > _sky.AloneWithin;
        // Away from home only the quiet counts.
        if (alone || !Away) _left -= tick.Seconds;
        var flees = _sees.Scare is not null;
        if (_again > 0 || !flees && (_sees.Keeps || !alone || _left > 0)) return false;
        Flight.Goes(Wants);
        if (Flight.TakesOff(tick, default, 0) is not { } goes)
        {
            // The game can't say yet. Whoever is frightened doesn't wait for that.
            if ((_asks += tick.Seconds) < SkyNumbers.AsksFor) return !flees;
            goes = false;
        }
        _asks = 0;
        if (!goes)
        {
            _again = SkyNumbers.TriesAgain;
            return false;
        }
        _way.Anew();
        if (flees) Flees(_sees.Scare!.Value);
        else Rounds(Away ? "home" : "up");
        return true;
    }

    /// <summary>It is up there already, and nobody steers it: it flies on from where it is.</summary>
    private bool Drifted(in FlightTick tick, (double Heading, double Speed) way)
    {
        Flight.Goes(Wants);
        if (Flight.TakesOver(tick, default, way.Heading, way.Speed) is not true)
        {
            if ((_asks += tick.Seconds) < SkyNumbers.TriesMost) return true;
            // It falls then: what steers it on foot ends its flight.
            (_drifts, _asks) = (null, 0);
            return false;
        }
        (_drifts, _asks) = (null, 0);
        _way.Anew();
        Rounds("on by itself");
        return true;
    }

    // --------------------------------------------------------------------------------------------------------------- in the air

    private bool Flies(in FlightTick tick)
    {
        // Somebody hits it up there, or it was about to land beside them.
        if (_sees.Scare is { } from && (_does != Does.Flees || _since > SkyNumbers.FleesAnew)) Flees(from);
        switch (_does)
        {
            case Does.Circles:
                Circling(tick.Seconds);
                break;
            case Does.Flees:
                Looks();
                break;
            case Does.Comes when Flight.Part == FlightPart.Flies && LandingBusy(Flat.Of(_down.Place ?? Spot), coming: true):
                // Not into somebody who runs about there.
                (_left, _looked) = (SkyNumbers.WaitsToLand, 0);
                Now(Does.Circles);
                break;
            case Does.Comes when _since >= SkyNumbers.ComesDownMost && _down.Place is { } far && Flat.Of(far).To(Flat.Of(_at)) > SkyNumbers.SlowsWithin:
                _down.Near(null);
                _since = 0;
                break;
            case Does.Comes when _since >= SkyNumbers.ComesDownMost && _down is { Place: null, Nowhere: true }:
                // Over a lake, or a village: nothing far and wide takes it.
                Rounds("on, there is no place for it to stand here");
                break;
        }
        if (Flight.Air(tick, default)) return true;
        Lands();
        return false;
    }

    private void Lands()
    {
        var home = Flat.Of(_at).To(Flat.Of(Home)) <= SkyNumbers.AtHome;
        Spot = _at;
        _things.Forgets();
        _left = home ? _dice.Between(_sky.Grazes.Least, _sky.Grazes.Most) : _sky.HomeAfter;
        _round = -_round;
        Now(Does.Grazes);
        _says($"is down {(home ? "at home" : $"{Flat.Of(_at).To(Flat.Of(Home)):0} m from home")}, for {_left:0} s or until it is left alone");
    }

    private void Rounds(string how)
    {
        (_left, _looked) = (_dice.Between(_sky.Flies.Least, _sky.Flies.Most), 0);
        Now(Does.Circles);
        _says($"flies {how}, for {_left:0} s or until somebody comes");
    }

    /// <summary>Round and round, nearer to whoever comes; and down after a while, or for somebody who stands there quietly.</summary>
    private void Circling(double seconds)
    {
        _left -= seconds;
        _things.Step(seconds);
        var home = Flat.Of(Home);
        var (middle, high) = (home, Home.Y);
        SkySeen? near = null;
        foreach (var who in _sees.People)
            if (near is not { } other || who.Flat.To(home) < other.Flat.To(home)) near = who;
        if (near is { } comes && comes.Flat.To(home) is var far && far <= _sky.ComesOver && far > _sky.Beside)
        {
            // It comes over to them, only so far that they see all of its circle, and goes back before them as they climb.
            middle = comes.Flat.Along(comes.Flat.Toward(home), _sky.Beside);
            high += (comes.At.Y - Home.Y) * (1 - _sky.Beside / far) / 2;
        }
        var goes = SkyNumbers.MiddleGoes * seconds;
        _middle = _middle.To(middle) <= goes ? middle : _middle.Along(_middle.Toward(middle), goes);
        _high += Math.Clamp(high + _sky.High - _high, -goes / 3, goes / 3);
        if (_again > 0 || Flight.Part != FlightPart.Flies || _since < SkyNumbers.CirclesFirst) return;
        var waits = _sees.People.Any(who => who.Flat.To(home) <= _sky.ComesDownFor);
        if (_left > 0 && !waits || LandingBusy(home)) return;
        // A shelf is too narrow for a meadow. Its lip and landing were measured together.
        if ((_horse.Mount.Wild?.Nests is null ? Grass() : Home) is not { } place) return;
        _down.To(place);
        Now(Does.Comes);
        _says($"comes down to graze{(waits ? " for somebody" : "")}");
    }

    /// <summary>A place to graze at home, not right before anybody: one more in each step. Null as long as there is none.</summary>
    private WorldPosition? Grass()
    {
        if (_looked >= SkyNumbers.GrassAt.Length) (_looked, _again) = (0, SkyNumbers.TriesAgain);
        _things.Wants(Home, SkyNumbers.ThingsAbout, SkyNumbers.ThingsAbout);
        if (_things.Looks) return null;
        var (way, far) = SkyNumbers.GrassAt[_looked];
        var at = Flat.Of(Home).Along(way, far);
        if (Nearest(at) >= SkyNumbers.OffPeople)
        {
            var fits = _down.Fits(at, Home.Y + SkyNumbers.LooksFrom, out var place);
            if (fits == Probe.Later) return null;
            if (fits == Probe.Yes)
            {
                _looked = 0;
                return place;
            }
        }
        _looked++;
        return null;
    }

    private void Flees(Flat from)
    {
        (_from, _looked, _waits, _best, _tells) = (from, 0, 0, null, false);
        Now(Does.Flees);
        _way.Anew();
        _says("flies off, frightened");
    }

    /// <summary>
    /// Another good height, away from whoever frightened it: the highest of those that they can still see it at, else one farther off. Its home counts as well. One place in each step.
    /// </summary>
    private void Looks()
    {
        var each = SkyNumbers.FleesAside.Length;
        if (_looked >= SkyNumbers.FleesRings.Length * each || _looked >= SkyNumbers.FleesFirst * each && _looked % each == 0 && _best is not null)
        {
            (_tells, _looked) = (true, 0);
            if (_best is { } to)
            {
                _down.To(to, _sky.High);
                Now(Does.Comes);
                _says($"goes to another height, {Flat.Of(to).To(_from):0} m from what frightened it");
                return;
            }
            // No other place: round for a while, and back.
            _left = _sky.CirclesFor;
            Now(Does.Circles);
            _says("finds no other place, and stays up for a while");
            return;
        }
        var ring = SkyNumbers.FleesRings[_looked / each];
        var far = ring <= 1 ? _sky.FleesLeast + (_sky.FleesSeen - _sky.FleesLeast) * ring : _sky.FleesSeen + (_sky.FleesMost - _sky.FleesSeen) * (ring - 1);
        var at = _looked == 0 && Flat.Of(Home).To(_from) is var off && off >= _sky.FleesLeast && off <= _sky.FleesMost ? Flat.Of(Home)
            : _from.Along(_from.Toward(Flat.Of(_at)) + SkyNumbers.FleesAside[_looked % each], far);
        if (Nearest(at) >= _sky.FleesLeast * 0.8)
        {
            var fits = _down.Fits(at, Math.Max(_at.Y, Home.Y) + SkyNumbers.LooksFrom, out var place);
            if (fits == Probe.Later && ++_waits < SkyNumbers.AnswerSteps) return;
            if (fits == Probe.Yes && (_best is not { } best || place.Y > best.Y)) _best = place;
        }
        _waits = 0;
        _looked++;
    }

    /// <summary>What it presses itself in this step.</summary>
    private AirKeys Wants(double seconds)
    {
        var wings = Flight.Wings;
        var now = new SkySight(_at, wings.Heading, wings.Speed, wings);
        if (_does == Does.Comes) return _down.Step(seconds, now, Flight.Part, hurries: false);
        if (Flight.Part != FlightPart.Flies) return Keys(new(0, 0, false, false, false, 0, now.Heading, Wings.LevelLook));
        if (_does == Does.Flees) return Keys(_way.Step(seconds, now, new(_from.Toward(Flat.Of(_at)), Math.Max(Spot.Y, _way.Ground ?? Spot.Y) + _sky.High, SkyNumbers.KeepsOver, Fast: true)));
        var fast = _at.Y < _high - SkyNumbers.FarTooLow || Flat.Of(_at).To(_middle) > SkyNumbers.FarOff + _sky.Wide;
        return Keys(_way.Step(seconds, now, new(SkyWay.Round(Flat.Of(_at), _middle, _sky.Wide, _round), _high, SkyNumbers.KeepsOver, fast && _since > 3, _sinks)));
    }

    private static AirKeys Keys(in AirWish wish) => new(wish, false, false, null);
}
