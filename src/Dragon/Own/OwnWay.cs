// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// How a tamed dragon flies: what her rider asks for goes in (<see cref="AirWish"/>, the keys of a pegasus), how she flies in the next step comes out. She goes where they look, and she is
/// heavy: she answers every key at once with her body, and then her weight follows. A dive builds up speed, a climb costs it again, and what she touches takes only what goes into it.
/// Nothing of the game.
/// </summary>
internal sealed class OwnWay
{
    private const double Most = 1 / 60.0, Over = 9;

    private readonly OwnClipSet _clips;
    private double _heading, _path, _turnRate, _nosing, _push, _powering, _power, _boost, _rollWait, _dives, _steep, _frees, _falls, _shuts;
    // The bar.
    private double _deep, _rested, _fed, _works, _airs;
    // A beat, and the first stroke of a boost: seconds since each began, before zero while her wings aren't open for it yet.
    private double _since = Over, _pressed = 1, _beat, _beatWait, _stroke = Over, _strokeWait, _idle = Over;
    private float _bank, _rolls, _nose = DragonFlight.NoseUp, _nosed, _up, _upped, _taken;
    private bool _asked;
    // What she touches.
    private Vector3 _on = Vector3.UnitY, _off;
    private double _touched = Over, _flown;
    /// <summary>Degrees her nose is thrown up by a blow, or down by a roof.</summary>
    private float _reels;
    /// <summary>How she was when this began; and what of that isn't as she would be by herself: only that fades, while she goes on as she flies.</summary>
    private Quaternion? _before, _differs;

    /// <param name="attitude">How she is now: she goes over from that.</param>
    /// <param name="bank">Degrees she leans to the right now, in a turn.</param>
    internal OwnWay(Vector3 velocity, Quaternion attitude, OwnClipSet? clips = null, float bank = 0)
    {
        _clips = clips ?? OwnClipSet.Made;
        var ahead = velocity.Length() > 3 ? velocity : Vector3.Transform(Vector3.UnitZ, attitude);
        (_heading, _path) = (Degrees(Math.Atan2(ahead.X, ahead.Z)), Math.Clamp(Degrees(Math.Atan2(ahead.Y, Math.Sqrt(ahead.X * ahead.X + ahead.Z * ahead.Z))), -DragonFlight.Steepest, DragonFlight.Steepest));
        (Speed, _before, _up) = (Math.Clamp(velocity.Length(), 0, OwnNumbers.Fastest), attitude, (float)_path);
        _bank = Math.Clamp(bank, -DragonFlight.MostBank, DragonFlight.MostBank);
        var most = Wings.At(OwnNumbers.TightTurns, Speed);
        Turn = Math.Clamp(Degrees(DragonFlight.Gravity * Math.Tan(Radians(_bank)) / Math.Max(Speed, OwnNumbers.Stands)), -most, most);
        _asks = Turn;
    }

    /// <summary>Degrees the land goes up before her, where she sees to it herself. Over a hillside she flies along it, not against it.</summary>
    internal double LandRises { get; set; }
    /// <summary>With somebody on her who holds forward low over the land: metres of air below her feet, here or a little ahead, whichever is less; she keeps off it by herself, and rounds out as late as she can. Null: they fly into it if they want to.</summary>
    internal double? Skims { get; set; }

    /// <summary>What flying costs on this server, and the share of her breath that is left.</summary>
    internal AirToll Toll { get; set; } = OwnNumbers.TollOf(FlightStamina.Normal);
    internal double Bar { get; set; } = 1;

    /// <summary>Seconds until her wings are open for a stroke that begins now: she may still have them shut from a dive (<see cref="OwnLooks.Opens"/>).</summary>
    internal double Opens { get; set; }
    /// <summary>And as many more until it presses, because they are at the bottom of a beat (<see cref="OwnLooks.Late"/>).</summary>
    internal double Late { get; set; }

    /// <summary>Metres a second along her way.</summary>
    internal double Speed { get; private set; }
    /// <summary>Care scales travel, including the simulated steps used to check a dive before committing.</summary>
    internal double FlightFactor { get; set; } = 1;
    internal double TravelSpeed => Speed * FlightFactor;
    /// <summary>Degrees her way goes up, and where it goes: 0 is along Z, 90 along X. And how fast it goes up or down, in degrees a second.</summary>
    internal double Path => _path;
    internal double Heading => _heading;
    internal double PathRate => _nosing;
    /// <summary>Degrees a second to the right; and the turn she goes into: she leans for that, never after it.</summary>
    internal double Turn { get; private set; }
    internal double TurnAsked => _asks;
    /// <summary>Degrees she still has to come round, to either side; with a key held to a side there is no end to it.</summary>
    internal double Rounds { get; private set; }
    /// <summary>Degrees she would lean to the right in the turn that is asked for, and degrees a second she rolls towards that.</summary>
    internal double LeanAsked { get; private set; }
    internal double LeanRolls => _rolls;
    /// <summary>Degrees she lies up along her way: that way, but without its corners.</summary>
    internal double LiesUp => _up;
    /// <summary>Degrees she leans to the right.</summary>
    internal double Leans => _bank;
    /// <summary>What her wings hold, in g.</summary>
    internal double Holds { get; private set; } = 1;
    /// <summary>Metres a second up from the beats of her wings.</summary>
    internal double Lift { get; private set; }
    /// <summary>She stands in the air, or brakes to; or she is only reined in.</summary>
    internal bool Hovers { get; private set; }
    internal bool Brakes { get; private set; }
    /// <summary>She is slow enough for it to be seen.</summary>
    internal bool Stands => Hovers && Speed < OwnNumbers.Stands;
    /// <summary>Her wings work, for her pace or for height; and as hard as they can.</summary>
    internal bool Works { get; private set; }
    internal bool Boosts { get; private set; }
    /// <summary>With forward held: her strokes gain her something, speed or height.</summary>
    internal bool Strives { get; private set; }
    /// <summary>Her wings are held out meanwhile (<see cref="OwnLooks.Rests"/>): she loses a little speed, and the next strokes bring it back.</summary>
    internal bool Still { get; set; }
    /// <summary>In this step a boost, a beat or a roll began.</summary>
    internal bool BoostBegan { get; private set; }
    /// <summary>With its first stroke: not each time her wings begin to work again; and so many seconds went by until they were open for that, or for the beat.</summary>
    internal bool StrokeBegan { get; private set; }
    internal double StrokeIn => Opens + Late;
    internal bool Beat { get; private set; }
    internal bool RollBegan { get; private set; }
    /// <summary>Why none began in this step though her rider asked for one.</summary>
    internal string? NoRoll { get; private set; }
    /// <summary>Seconds since the last beat that was asked for began.</summary>
    internal double SinceBeat => Math.Max(0, _since);
    /// <summary>The beat that is asked for goes on, or the next one comes right after it.</summary>
    internal bool Beating => _beatWait > 0;
    /// <summary>She falls so steeply that her wings are drawn in; and so long and steeply that they are shut.</summary>
    internal bool Dives { get; private set; }
    internal bool Plunges { get; private set; }
    /// <summary>The roll she is in: 1 to the right, -1 to the left; 0: none. And its seconds.</summary>
    internal int Rolls { get; private set; }
    internal double Rolled { get; private set; }
    /// <summary>She has struck something in this step, so many m/s straight into it; 0: nothing, or she only brushes along.</summary>
    internal double Struck { get; private set; }
    /// <summary>She has begun to brush along something in this step, so many m/s into it: less than a blow.</summary>
    internal double Brushes { get; private set; }
    /// <summary>She goes along something she touches.</summary>
    internal bool Touches => _touched < OwnNumbers.TouchFor;
    /// <summary>It is ground, or as flat as ground.</summary>
    internal bool OnGround => Touches && _on.Y > 0.7f;

    /// <summary>Follow the same keys to ground without advancing the real flight. Only the immutable clip set is shared.</summary>
    internal double DiveSpeed(in AirWish wish, double seconds, bool breath)
    {
        var flight = (OwnWay)MemberwiseClone();
        for (; seconds > 0.0001; seconds -= DragonNumbers.MovesMost)
            flight.Step(Math.Min(seconds, DragonNumbers.MovesMost), wish, breath, null, out _);
        return flight.TravelSpeed;
    }

    /// <summary>Where the turn into this dive will take her, for loading terrain only. The actual strike uses a fresh ray.</summary>
    internal Vector3 DiveAhead(in AirWish wish, bool breath, Vector3 at, float floor)
    {
        var flight = (OwnWay)MemberwiseClone();
        flight.Skims = null;
        const float dt = (float)DragonNumbers.MovesMost;
        for (var i = 0; i < 60; i++)
        {
            var step = flight.Step(DragonNumbers.MovesMost, wish, breath, null, out _).Velocity * dt;
            if (step.Y < 0 && at.Y + step.Y <= floor) return at + step * Math.Clamp((floor - at.Y) / step.Y, 0, 1);
            at += step;
        }
        return at;
    }

    /// <summary>At the last safe instant her ordinary bend may no longer fit. Keep the part of it that still fits above the ground.</summary>
    internal void BreakDive(double air)
    {
        _path = Math.Max(_path, Lowest(air - OwnNumbers.KeepsOver, Wings.At(OwnNumbers.Noses, Speed)));
        _nosing = Math.Max(0, _nosing);
    }

    /// <summary>One step. What it costs is in <paramref name="effort"/>.</summary>
    /// <param name="breath">She has the breath to work her wings.</param>
    /// <param name="overGround">Metres of air below her feet, here or a little ahead, whichever is less, that she has to see to by herself; null: nobody knows, or her rider does.</param>
    /// <param name="met">What she touched in the last step.</param>
    internal DragonOrder Step(double seconds, in AirWish wish, bool breath, double? overGround, out AirEffort effort, AirMet? met = null)
    {
        seconds = double.IsFinite(seconds) ? Math.Clamp(seconds, 0.001, 0.1) : 0.001;
        (Beat, RollBegan, BoostBegan, StrokeBegan, NoRoll, Struck, Brushes, effort) = (false, false, false, false, null, 0, 0, default);
        if (met is { } solid) Meets(solid);
        var parts = (int)Math.Ceiling(seconds / Most - 1e-6);
        var (dt, moved) = (seconds / parts, Vector3.Zero);
        for (var i = 0; i < parts; i++)
        {
            // What was pressed counts once.
            var now = i == 0 ? wish : wish with { Beats = false, Rolls = 0 };
            effort += Part(now, breath, overGround, dt);
            moved += Way() * (float)dt;
            Lies((float)dt);
        }
        return Now(moved / (float)seconds, (float)seconds);
    }

    /// <summary>With nobody on her: something is in her way. What is left of her speed is what she really has, and for a moment she goes up over it.</summary>
    internal void Bumps(double speed) => (Speed, _push, _frees) = (Math.Clamp(speed, 8, Math.Max(Speed, 8)), 0, OwnNumbers.FreesFor);

    private AirEffort Part(in AirWish wish, bool breath, double? over, double dt)
    {
        (_beatWait, _rollWait, _frees) = (Math.Max(0, _beatWait - dt), Math.Max(0, _rollWait - dt), Math.Max(0, _frees - dt));
        _touched = Math.Min(Over, _touched + dt);
        var fades = (float)Math.Exp(-dt / OwnNumbers.BounceEase);
        (_off, _reels) = (_off * fades, _reels * fades);
        Hovers = wish.Hovers && breath && _frees <= 0;
        var surges = !Hovers && wish.Surges && breath;
        // Forward alone is her own easy pace.
        var drives = !Hovers && !surges && wish.Forward > Reins.BackPull && breath;
        var ease = 1 - Math.Exp(-2 * dt / OwnNumbers.PowerEase);
        _powering += ((surges || drives || _frees > 0 || _over ? 1 : 0) - _powering) * ease;
        _power += (_powering - _power) * ease;
        if (surges || drives) _boost += ((surges ? 1 : 0) - _boost) * ease;

        LetsGo(wish, breath, dt);
        var rolls = Rolling(wish, breath, dt);
        Steers(wish, dt);
        Noses(wish, breath, over, dt);
        var (before, path) = (Speed, _path);
        Goes(wish, surges, drives, dt);
        Strokes(dt);
        var beats = Strikes(wish, breath, dt);
        Tips(dt);

        var up = Math.Max(0, Speed * Math.Sin(Radians(_path)));
        var strains = (beats ? Toll.Beat : 0) + (rolls ? Toll.Roll : 0)
            + (Hovers ? Toll.Hover : !Works ? 0 : Boosts ? Toll.Power + Toll.Air * _airs + Toll.Work * (_works - _airs) : OwnNumbers.Easy + Toll.Work * up) * dt;
        return new(strains, Rests(beats, before, path, dt), strains > 0);
    }

    /// <summary>A dive begins once she has tipped over for a moment, and is over as soon as she is asked out of it: then her wings open, and that bends her way up.</summary>
    private void Tips(double dt)
    {
        var steep = Math.Max(_path, _wants);
        _dives = _wants < -OwnNumbers.DivesAt && !Hovers ? _dives + dt : 0;
        Dives = Dives ? _wants < -OwnNumbers.DivesUntil && !Hovers : _dives >= OwnNumbers.DivesAfter;
        _steep = Dives && steep < -OwnNumbers.PlungesAt ? _steep + dt : 0;
        Plunges = Dives && (Plunges ? steep < -OwnNumbers.DivesAt : _steep >= OwnNumbers.PlungesAfter);
        _shuts += ((Dives ? 1 : 0) - _shuts) * Ease(dt, Dives ? OwnNumbers.ShutsIn : OwnNumbers.ShutsIn / 3);
    }

    /// <summary>What she gets back while her wings rest: for height she really gives up at speed, and a little for nothing, more of it with an empty bar (<see cref="Flying"/>).</summary>
    private double Rests(bool beats, double before, double path, double dt)
    {
        var rests = 0.0;
        if (!Works && path < 0 && Speed > before && Speed > OwnNumbers.Glides) rests += (Speed - Math.Max(before, OwnNumbers.Glides)) * Toll.Faster;
        if (!Works && !Hovers) rests += dt * Toll.Fast * Wings.Smooth((Speed - OwnNumbers.RestsFrom) / (OwnNumbers.Works - OwnNumbers.RestsFrom));
        // On the ground and with a look down nobody dives.
        var sinks = path < -1 && !Touches ? Math.Max(0, -Speed * Math.Sin(Radians(path)) - Lift) * dt : 0;
        _deep = path < -1 && !Touches ? _deep + sinks : 0;
        _rested = beats || Works || Hovers || _power > 0.1 || Lift > 0.5 ? 0 : _rested + dt;
        var air = OwnNumbers.Air;
        _fed *= Math.Exp(-dt / air.Forgets);
        if (_rested <= air.Waits) return rests;
        var counts = sinks * Wings.Smooth((Speed - OwnNumbers.RestsFrom) / (OwnNumbers.RestsAt - OwnNumbers.RestsFrom)) * Math.Min(1, _deep / Toll.Deep);
        _fed += counts;
        var low = 1 + Math.Clamp((air.Low.To - Bar) / (air.Low.To - air.Low.From), 0, 1);
        var glides = Math.Clamp((air.Flat.To - Math.Abs(path)) / (air.Flat.To - air.Flat.From), 0, 1);
        return rests + dt * Toll.Glide * low * glides + counts * Toll.Metre * Math.Clamp(1 - (_fed - Toll.Whole) / OwnNumbers.RestsLonger, air.Least, 1);
    }

    // ------------------------------------------------------------------------------------------------------------ her way

    private void Steers(in AirWish wish, double dt)
    {
        // A roll keeps the heading: the side that is held for it isn't steering.
        var side = Rolls != 0 || Parts ? 0 : Math.Clamp(wish.Side, -1, 1);
        var most = Wings.At(Parts ? OwnNumbers.TightTurns : OwnNumbers.Turns, Speed);
        var after = (Parts ? _partsTo : wish.Yaw) is { } yaw ? Math.Clamp((Handling.Off(yaw, _heading) - OwnNumbers.TurnLeads * Turn) * OwnNumbers.TurnFollows, -most, most) : 0;
        _asks = side * Wings.At(OwnNumbers.TightTurns, Speed) + (1 - Math.Abs(side)) * after;
        Rounds = Math.Max(Math.Abs(side) * 180, wish.Yaw is { } look ? Math.Abs(Handling.Off(look, _heading)) : 0);
        // Along a wall she doesn't lean into it, however long her rider looks there.
        if (Touches && Math.Abs(_on.Y) < 0.7f && _asks != 0)
        {
            var (sin, cos) = Math.SinCos(Radians(_heading));
            if (Math.Sign(_asks) * (cos * _on.X - sin * _on.Z) < -0.1) _asks = Math.Clamp(_asks, -OwnNumbers.WallTurns, OwnNumbers.WallTurns);
        }
        (Turn, _turnRate) = Handling.Ease(Turn, _asks, _turnRate, OwnNumbers.TurnEase, dt);
        _heading = Handling.Off(_heading + Turn * dt, 0);
    }

    private double _asks;

    /// <summary>
    /// She has run out of speed at a rock face too steep to stand on, and her wings do nothing: there she would hang. She strikes herself off it, comes round to where it is open, and glides on that
    /// way until her rider says something new. For a moment she doesn't hear even that, or their look into the rock would turn her back at once.
    /// </summary>
    private void LetsGo(in AirWish wish, bool breath, double dt)
    {
        if (Parts)
        {
            _parts += dt;
            if (_parts < OwnNumbers.PartsPushes) _off = _partsOff;
            // A key that was already held then says nothing new, unless she has the breath for it again.
            var says = wish.Side != _said.Side || wish.Forward != _said.Forward || wish.Sprint != _said.Sprint || wish.Beats || wish.Beating || breath && wish.Forward > Reins.BackPull
                || wish.Yaw is { } looks && Math.Abs(Handling.Off(looks, _said.Yaw ?? looks)) > OwnNumbers.PartsHears;
            if (_parts > OwnNumbers.PartsFor && (says || wish.Yaw is null) || OnGround || Hovers) _parts = 0;
            return;
        }
        // The blow has thrown her off it, and she comes back: that is still the same.
        var hangs = _touched < OwnNumbers.TouchEases && _on.Y > -0.3f && Speed < OwnNumbers.HangsUnder && !Hovers && !Works && _frees <= 0;
        _hangs = hangs ? _hangs + dt : 0;
        if (_on.Y > 0.7f)
        {
            // On a hillside with no place to land: her rider has had time to see that, and she beats herself up again.
            if (_hangs >= OwnNumbers.CrawlsFor) (_hangs, _frees, _asked) = (0, OwnNumbers.FreesFor, true);
            return;
        }
        if (_hangs < OwnNumbers.HangsFor) return;
        // Not straight back, but out to the side she comes round to anyway.
        var (sin, cos) = Math.SinCos(Radians(_heading));
        var off = _on with { Y = 0 };
        off = off.Length() > 0.05f ? Vector3.Normalize(off) : new((float)-sin, 0, (float)-cos);
        var along = new Vector3(off.Z, 0, -off.X);
        if (sin * along.X + cos * along.Z < 0) along = -along;
        var way = off * 0.8f + along * 0.6f;
        (_hangs, _parts, _partsTo, _partsOff, _said) = (0, dt, Degrees(Math.Atan2(way.X, way.Z)), off * (float)OwnNumbers.PartsWith, wish);
        // What she has left takes her off it and no further up along it.
        (_path, _nosing) = (Math.Min(_path, 0), Math.Min(_nosing, 0));
        _asked = true;
    }

    private double _hangs, _parts;
    private double? _partsTo;
    private Vector3 _partsOff;
    private AirWish _said;
    /// <summary>She comes off a rock face by herself.</summary>
    internal bool Parts => _parts > 0;

    /// <summary>Degrees up she tries to go now, with what the land and her wings allow.</summary>
    private double _wants;
    /// <summary>With nobody on her: land is in her way, and she goes up over it. That she always can.</summary>
    private bool _over;

    private void Noses(in AirWish wish, bool breath, double? over, double dt)
    {
        var carries = Wings.At(OwnNumbers.Carries, Speed);
        var works = Boosts || _frees > 0 ? OwnNumbers.BoostsUp : breath ? OwnNumbers.WorksUp : 0;
        var most = carries + Math.Max(0, works - carries) * _power;
        var asked = Hovers ? 0 : Math.Min(OwnNumbers.Air.Asked(wish.Pitch), most);
        if (_frees > 0) asked = Math.Max(asked, OwnNumbers.BoostsUp);
        var rate = Wings.At(OwnNumbers.Noses, Speed);
        // Low over the land with somebody on her: along it, as steeply as they could fly up there themselves, and no wing beats for that which they hadn't asked for.
        if (Skims is { } low && !Hovers) asked = Math.Max(asked, Math.Min(most, Math.Max(0, LandRises) + Lowest(low - OwnNumbers.SkimsOver, rate)));
        var land = over is { } air && !Hovers ? Math.Min(70, Math.Max(0, LandRises) + Lowest(air - OwnNumbers.KeepsOver, rate)) : double.NegativeInfinity;
        _over = land > Math.Max(asked, 2);
        asked = Math.Max(asked, land);
        _presses = 0;
        // Off a rock face she falls into her speed again.
        if (Parts && Speed < OwnNumbers.PartsUntil) asked = Math.Min(asked, -OwnNumbers.PartsDown);
        else if (_on.Y > 0.2f && _touched < OwnNumbers.TouchFor + OwnNumbers.TouchEases)
        {
            // Along what she touches, and hardly into it: then a slope is one line. A blow throws her off it for a moment, and she comes back down softly.
            var slope = Slope - OwnNumbers.TouchPresses;
            if (Touches) _presses = Math.Max(0, slope - asked);
            asked = Math.Max(asked, slope - OwnNumbers.TouchLets * Math.Max(0, _touched - OwnNumbers.TouchFor));
        }
        _wants = asked;
        _bends = Math.Clamp((asked - _path) * OwnNumbers.NoseFollows, -rate, rate);
        _nosing += (_bends - _nosing) * Ease(dt, OwnNumbers.NoseEase);
        _path = Math.Clamp(_path + _nosing * dt, -DragonFlight.Steepest + 1, DragonFlight.Steepest - 1);
    }

    /// <summary>Degrees a second she wants her way to bend up: her nose goes with that at once, and her way after it.</summary>
    private double _bends;

    /// <summary>Metres a second in a second her speed is to change by now; <c>_push</c> comes after it softly.</summary>
    private double _pulls;

    /// <summary>How much of <see cref="OwnNumbers.Swells"/> is gone from her speed by now.</summary>
    private double _swells;

    /// <summary>Degrees her rider presses her into what she lies on.</summary>
    private double _presses;

    /// <summary>Degrees what she touches goes up before her.</summary>
    private double Slope
    {
        get
        {
            var (sin, cos) = Math.SinCos(Radians(_heading));
            return Degrees(Math.Atan2(-(_on.X * sin + _on.Z * cos), Math.Max(0.05, _on.Y)));
        }
    }

    /// <summary>The steepest way down from which she still comes out over the ground, with nobody on her who would see to that.</summary>
    private double Lowest(double room, double rate)
    {
        if (room <= 0) return Math.Min(30, -room * 6);
        // The height a bend takes, and what goes by until it begins.
        var bend = Math.Max(Speed, 1) / Radians(rate * 0.8);
        room = Math.Max(0, room - Math.Max(0, -Speed * Math.Sin(Radians(_path))) * (OwnNumbers.NoseEase + 0.15));
        return -Degrees(Math.Acos(Math.Clamp(1 - room / bend, -1, 1)));
    }

    private void Goes(in AirWish wish, bool surges, bool drives, double dt)
    {
        var sin = Math.Sin(Radians(_path));
        // Against her natural glide: that one pays for itself, by sinking.
        var glides = Math.Min(0, Wings.At(OwnNumbers.Carries, Speed));
        var pull = -OwnNumbers.Falls * (sin - Math.Sin(Radians(glides)));
        if (pull > 0) pull *= Math.Clamp((OwnNumbers.Fastest - Speed) / (OwnNumbers.Fastest - OwnNumbers.HeldFrom), 0, 1) * double.Lerp(OwnNumbers.FallsOpen, 1, _shuts);
        var air = (Speed > OwnNumbers.Glides ? OwnNumbers.Drag : OwnNumbers.Gathers) * (OwnNumbers.Glides - Speed);
        var push = pull + air
            - OwnNumbers.TurnCosts * Math.Min(1, Math.Abs(Turn) / Wings.At(OwnNumbers.TightTurns, Speed)) * Math.Clamp((Speed - OwnNumbers.Slowest) / 6, 0, 1)
            - OwnNumbers.PullCosts * Math.Clamp(_nosing / Wings.At(OwnNumbers.Noses, Speed), 0, 1) * Math.Clamp((Speed - OwnNumbers.Works) / 10, 0, 1);
        (Works, Boosts, Brakes, _works, _airs) = (false, false, false, 0, 0);
        _swells += ((Still && drives ? 1 : 0) - _swells) * Ease(dt, OwnNumbers.SwellsIn);
        var strives = false;
        if (Hovers)
        {
            (Works, Brakes) = (true, Speed > OwnNumbers.Stands);
            push = -Math.Min(OwnNumbers.StandBrake, Speed * OwnNumbers.StandEase);
        }
        else if (wish.ReinsIn)
        {
            Brakes = Speed > OwnNumbers.Slowest + 2;
            push = Math.Min(push, Math.Max(-OwnNumbers.Brake, (OwnNumbers.Slowest - Speed) * OwnNumbers.BrakeEase));
        }
        // Let go, the push fades as softly as it came.
        else if (surges || drives || _over || _power > 0.02)
        {
            var boost = _boost * Wings.At(OwnNumbers.Air.BoostDownhill, _path);
            double Between(double easy, double hard) => easy + (hard - easy) * boost;
            var most = Between(OwnNumbers.Works, OwnNumbers.Boosts) - Between(OwnNumbers.ClimbCosts, OwnNumbers.BoostClimbCosts) * Math.Max(0, sin) / Math.Sin(Radians(45));
            strives = !surges && (Speed < most - (Strives ? OwnNumbers.StrivesUntil : OwnNumbers.StrivesFrom) || _path > (Strives ? OwnNumbers.StrivesUpUntil : OwnNumbers.StrivesUp));
            most -= OwnNumbers.Swells * _swells;
            var wings = Math.Min(Between(OwnNumbers.Push, OwnNumbers.BoostPush), (most - Speed) * OwnNumbers.PushEases) + Math.Max(0, pull);
            var holds = boost * Math.Clamp((OwnNumbers.BoostEnds - Speed) / (OwnNumbers.BoostEnds - OwnNumbers.BoostFades), 0, 1);
            wings = Math.Max(wings, push + holds * Math.Clamp(-OwnNumbers.BoostSlows * (Speed - OwnNumbers.Boosts) - push, 0, OwnNumbers.BoostHolds));
            if (wings > push)
            {
                (Works, Boosts) = (surges || drives || _over, surges && Wings.At(OwnNumbers.Air.BoostDownhill, _path) > 0.3);
                wings = push + (wings - push) * _power;
                _works = Speed * (wings - push) / OwnNumbers.Falls;
                _airs = Math.Clamp(-Speed * air * _power / OwnNumbers.Falls, 0, _works);
                push = wings;
            }
            push += holds * _power * Stroke(dt);
        }
        Strives = strives && Works;
        // Pressed onto the ground she scrapes along it.
        if (_presses > 6) push -= OwnNumbers.Scrapes * Math.Clamp((Speed - OwnNumbers.Slowest) / 6, 0, 1);
        _pulls = push;
        _push += (push - _push) * Ease(dt, OwnNumbers.PushEase);
        Speed = Math.Clamp(Speed + _push * dt, 0, OwnNumbers.Fastest);
        if (Hovers && Speed < 0.3) (Speed, _push) = (0, 0);
        var falls = Hovers ? 0 : (1 - _power) * OwnNumbers.Sinks * Math.Pow(Math.Clamp(1 - Speed / OwnNumbers.Slowest, 0, 1), 2);
        _falls += (falls - _falls) * Ease(dt, 0.45);
    }

    /// <summary>A boost begins: as her wings really work for it, so also as she comes out of a dive with the keys still held.</summary>
    private void Strokes(double dt)
    {
        (_stroke, _strokeWait) = (Math.Min(Over, _stroke + dt), Math.Max(0, _strokeWait - dt));
        if (!Boosts)
        {
            _idle = Math.Min(Over, _idle + dt);
            return;
        }
        if (_idle > OwnNumbers.BoostPauses)
        {
            BoostBegan = true;
            if (_strokeWait <= 0) (_stroke, _strokeWait, StrokeBegan) = (-StrokeIn, OwnNumbers.StrokeWait, true);
        }
        _idle = 0;
    }

    /// <summary>Metres a second in a second from the first stroke of a boost, while her wings press.</summary>
    private double Stroke(double dt)
    {
        var (from, to) = _clips.SurgePresses;
        return OwnNumbers.Stroke * (Wings.Smooth((_stroke + dt - from) / (to - from)) - Wings.Smooth((_stroke - from) / (to - from))) / dt;
    }

    /// <summary>This beat came right after the last one, because the key is held.</summary>
    private bool _goesOn;

    /// <summary>True as a beat begins.</summary>
    private bool Strikes(in AirWish wish, bool breath, double dt)
    {
        if (wish.Beats) _asked = true;
        if (!breath) _asked = false;
        // Not on her side: one that is asked for in a roll comes right after it.
        var begins = (_asked || wish.Beating) && _beatWait <= 0 && Rolls == 0 && breath;
        if (begins) (_goesOn, _beatWait, _since, _pressed, _asked, Beat) = (_since < _clips.BeatWait + 0.1 && !_asked, StrokeIn + _clips.BeatWait, -StrokeIn, 0, false, true);
        // As much height as one is worth, given while her wings press, and answered softly: two easings, one after the other.
        var (from, to) = _clips.BeatPresses;
        var pressed = Math.Max(_pressed, Wings.Smooth((_since + dt - from) / (to - from)));
        var soft = _goesOn ? OwnNumbers.HeldEase : OwnNumbers.BeatEase;
        _beat += (pressed - _pressed) * (_goesOn ? OwnNumbers.HeldMetres : OwnNumbers.BeatMetres) / soft;
        (_pressed, _since) = (pressed, Math.Min(Over, _since + dt));
        var ease = Ease(dt, soft);
        Lift += (_beat - Lift) * ease;
        _beat -= _beat * ease;
        return begins;
    }

    /// <summary>True as a roll begins.</summary>
    private bool Rolling(in AirWish wish, bool breath, double dt)
    {
        if (Rolls != 0)
        {
            Rolled += dt;
            if (Rolled >= _clips.Roll(Rolls).Clip.Seconds) (Rolls, Rolled, _rollWait) = (0, 0, OwnNumbers.RollWait);
            return false;
        }
        if (wish.Rolls == 0) return false;
        NoRoll = !breath ? "no breath" : Hovers || Brakes ? "she hovers or brakes" : _rollWait > 0 ? "right after another" : Speed < OwnNumbers.RollFrom ? $"too slow, {Speed:0.0} m/s" : null;
        if (NoRoll is not null) return false;
        (Rolls, Rolled, RollBegan) = (Math.Sign(wish.Rolls), 0, true);
        return true;
    }

    private Vector3 Way()
    {
        var (sin, cos) = Math.SinCos(Radians(_heading));
        var (speed, aside) = (Speed, 0.0);
        if (Rolls != 0)
        {
            var made = _clips.Roll(Rolls);
            var t = Math.Clamp(Rolled / made.Clip.Seconds, 0, 1);
            (speed, aside) = (Speed * made.Goes(Rolled), Rolls * OwnNumbers.RollAside / made.Clip.Seconds * 30 * t * t * (1 - t) * (1 - t));
        }
        var level = speed * Math.Cos(Radians(_path));
        return new Vector3((float)(sin * level + cos * aside), (float)(speed * Math.Sin(Radians(_path)) + Lift - _falls), (float)(cos * level - sin * aside)) + _off;
    }

    // ------------------------------------------------------------------------------------------------- what she touches

    /// <summary>
    /// What she had straight into it is gone, and she goes on along it with the rest: a brush costs next to nothing, head-on it costs all. From <see cref="OwnNumbers.StrikesFrom"/> on it is a
    /// blow: she is thrown off it a little, and flies on. A creature only stands in her way.
    /// </summary>
    private void Meets(in AirMet met)
    {
        var way = Way();
        var into = -Vector3.Dot(way, met.Normal);
        var anew = !Touches;
        // Of ground she already goes along every reading leans a little differently.
        _on = Touches ? Vector3.Normalize(Vector3.Lerp(_on, met.Normal, 0.35f)) : met.Normal;
        _touched = 0;
        if (into <= 0) return;
        var hits = met.Alive ? 0 : Math.Max(into, met.Hits);
        way += into * met.Normal;
        // A roof takes the rise of a beat, the ground a fall.
        if (met.Normal.Y < -0.3f) (Lift, _beat, _pressed) = (0, 0, 1);
        if (met.Normal.Y > 0.3f) _falls = 0;
        way.Y -= (float)(Lift - _falls);
        var (before, level) = (Speed, Math.Sqrt(way.X * way.X + way.Z * way.Z));
        Speed = Math.Min(way.Length(), before);
        // Nearly head-on nothing of a way is left that could be called one: it stays as it is, and slow.
        if (Speed > 0.25 * before && Speed > 0.5)
        {
            var path = Math.Clamp(Degrees(Math.Atan2(way.Y, level)), -DragonFlight.Steepest + 1, DragonFlight.Steepest - 1);
            if ((path - _path) * _nosing < 0) _nosing = 0;
            _path = path;
            if (level > 0.3 * Speed) _heading = Degrees(Math.Atan2(way.X, way.Z));
        }
        (_push, _deep) = (Math.Min(_push, 0), 0);
        if (hits < OwnNumbers.StrikesFrom)
        {
            if (anew && hits > OwnNumbers.BrushesFrom) Brushes = hits;
            return;
        }
        Struck = hits;
        _reels = (float)Math.Min(OwnNumbers.ReelsMost, OwnNumbers.Reels * hits) * (met.Normal.Y < -0.3f ? -1 : 1);
        var hard = Math.Clamp((hits - OwnNumbers.StrikesFrom) / (OwnNumbers.StrikesFull - OwnNumbers.StrikesFrom), 0, 1);
        Speed *= 1 - OwnNumbers.StrikeTakes * hard;
        _off = met.Normal * (float)Math.Min(OwnNumbers.BouncesMost, OwnNumbers.Bounces * hits);
    }

    // ------------------------------------------------------------------------------------------- how she lies in the air

    /// <summary>Her body, in small steps: springs that begin at once and never jerk. It goes ahead of her way, or nobody would feel that she has heard them.</summary>
    private void Lies(float dt)
    {
        // The wings pull her round, and hold her up: as steeply as the turn asks for that she goes into.
        var side = Degrees(Math.Atan2(Speed * Radians(_asks), DragonFlight.Gravity));
        LeanAsked = side;
        // Just taken over, out of a circle for instance, she comes round calmly: nobody has pressed anything yet.
        _flown = Math.Min(Over, _flown + dt);
        var most = (float)double.Lerp(OwnNumbers.RollsFirst, OwnNumbers.RollsMost, Wings.Smooth(_flown / OwnNumbers.RollsFirstFor));
        (_bank, _rolls) = Spring(_bank, _rolls, (float)Math.Clamp(side, -DragonFlight.MostBank, DragonFlight.MostBank), OwnNumbers.LeansQuick, most, OwnNumbers.RollGathers, dt);
        var (round, bends) = (Speed * Radians(Turn) / DragonFlight.Gravity, Speed * Radians(_nosing) / DragonFlight.Gravity + Math.Cos(Radians(_path)));
        Holds = Math.Sqrt(round * round + bends * bends);

        var stands = Wings.Smooth(Speed / OwnNumbers.Stands);
        double nose;
        // Her clip for it throws her breast up at once, and her legs hang down in it.
        if (Hovers) nose = OwnNumbers.StandsNose;
        else if (Dives) nose = DragonFlight.NoseFalling;
        else
        {
            nose = DragonFlight.NoseUp + OwnNumbers.NoseHolds * Math.Clamp(Holds - 1, 0, 3) + Math.Min(OwnNumbers.NoseLiftsMost, OwnNumbers.NoseLifts * Lift);
            if (Brakes) nose += OwnNumbers.BrakeNose * Math.Clamp(-_pulls / OwnNumbers.Brake, 0, 1);
            // She throws herself ahead before the stroke, and lifts her breast before a beat.
            if (_stroke < 0.5) nose -= OwnNumbers.NoseSurges;
            if (_since is >= 0 and < 0.35) nose += OwnNumbers.NoseBeats;
        }
        nose += OwnNumbers.NoseLeads * _bends * stands + _reels;
        (_nose, _nosed) = Spring(_nose, _nosed, (float)nose, OwnNumbers.NoseQuick, OwnNumbers.NosesMost, OwnNumbers.NoseGathers, dt);
        // One that stands in the air has no way.
        (_up, _upped) = Spring(_up, _upped, (float)(_path * stands), Touches ? OwnNumbers.UpTouches : OwnNumbers.UpQuick, 400, 100000, dt);
    }

    private DragonOrder Now(Vector3 velocity, float seconds)
    {
        // Steeper than this neither her clips nor the game were tried.
        var pitch = Math.Clamp(_up + _nose, -DragonFlight.Steepest, DragonFlight.Steepest);
        var attitude = DragonWay.Attitude((float)Radians(_heading), _up, _bank) * Round(-Vector3.UnitX, pitch - _up);
        if (Rolls != 0)
        {
            var lean = _clips.Roll(Rolls).Lean(Rolled);
            attitude *= Round(-Vector3.UnitZ, Rolls * lean.Inwards) * Round(-Vector3.UnitX, lean.Nose);
        }
        if (_before is { } before)
        {
            // Over from how she was, without a jolt.
            var differs = _differs ??= Quaternion.Inverse(attitude) * before;
            _taken += seconds;
            if (_taken >= OwnNumbers.TakesOver) _before = null;
            else attitude *= Quaternion.Slerp(differs, Quaternion.Identity, DragonFlight.Soft(_taken / OwnNumbers.TakesOver));
        }
        if (FlightFactor != 1) velocity *= (float)FlightFactor;
        return new(velocity, Quaternion.Normalize(attitude), _bank, pitch);
    }

    /// <summary>Like a weight on a spring that never swings past, never faster than so many degrees a second, and never faster to that than her weight lets her.</summary>
    private static (float Value, float Rate) Spring(float value, float rate, float to, float quick, float most, float gathers, float dt)
    {
        var goes = Math.Clamp((rate + dt * quick * quick * (to - value)) / (1 + 2 * dt * quick + dt * dt * quick * quick), -most, most);
        rate += Math.Clamp(goes - rate, -gathers * dt, gathers * dt);
        return (value + rate * dt, rate);
    }

    private static double Ease(double dt, double seconds) => 1 - Math.Exp(-dt / seconds);
    private static Quaternion Round(Vector3 axis, float degrees) => Quaternion.CreateFromAxisAngle(axis, degrees * MathF.PI / 180);
    private static double Radians(double degrees) => degrees * Math.PI / 180;
    private static double Degrees(double radians) => radians * 180 / Math.PI;
}
