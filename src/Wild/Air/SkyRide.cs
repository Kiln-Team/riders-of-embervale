// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// What an animal with wings does with somebody on its bare back (<see cref="SkyLife"/>): it goes up with them, throws them about with figures of its own flight as the row of the <see cref="Bucking"/> says, and circles
/// between two of them round the place where they got on. Lost, it carries them down and shakes them off there. Won, it goes level by itself for a moment, and then they have the reins until they land. All of it is
/// <see cref="Flight"/>, as under any rider. <see cref="WildRide"/> has the rest: up, the grip, and down again.
/// </summary>
internal sealed class SkyRide : IUnderRider
{
    private enum Does
    {
        /// <summary>It stands under them, and wants to go up.</summary>
        Stands,
        /// <summary>It is up, and tries to get rid of them.</summary>
        Throws,
        /// <summary>It has given up, and goes level by itself for a moment.</summary>
        Calms,
        /// <summary>They have the reins.</summary>
        Theirs,
        /// <summary>It carries them down.</summary>
        Comes,
        /// <summary>It is down again.</summary>
        Down,
    }

    private readonly ISaddleHost _host;
    private readonly HorseBody _horse;
    private readonly EntityId _rider;
    private readonly SkyLife _sky;
    private readonly Bucking _bucking;
    private readonly IFlightHost? _air;
    private readonly Flight? _flight;
    private readonly SkyWay _way;
    private readonly SkyRoom? _room;
    private readonly SkyDown _down;
    private readonly HorseLegs _legs;
    private readonly JumpWatch _jump = new();

    /// <summary>Whatever keeps a fall of it or its rider from hurting, while they are on it.</summary>
    private IDisposable? _falls;
    private IClip? _shakes;
    private RideSnapshot _seat;
    private PlayerInputSample _keys;
    private bool _dodge;
    private ISaddleView? _view;
    private Does _does;
    private bool _low;
    /// <summary>Seconds of this.</summary>
    private double _since;
    /// <summary>Where they got on, how high it wants to be, and which way round it goes: 1 is to its right.</summary>
    private WorldPosition _from, _at;
    private double _high;
    private int _round = 1;
    private double _level, _pace, _tried, _stood, _shook = -1;
    /// <summary>The throw that is settled, which of its ways it is at, and those ways, the best first.</summary>
    private int _settled = -1, _option, _madeUp;
    private IReadOnlyList<SkyPlan>? _ways;
    /// <summary>The throw whose figure it has left, and seconds since it looked where it goes in one.</summary>
    private int _leaves = -1;
    private double _watched = double.PositiveInfinity;
    private double _climbed, _asked;
    /// <summary>Seconds until it asks again whether they may fall here.</summary>
    private double _asksIn;
    /// <summary>The figure's own clock, and the way it goes once it has given up.</summary>
    private double _figure = double.NegativeInfinity, _heading;
    /// <summary>Seconds since the last figure, and before which throw it flung itself about last.</summary>
    private double _rests;
    private int _flung = -1;
    /// <summary>It falls away from under them as its drop has it.</summary>
    private bool _drops;
    /// <summary>The throw whose fall the view has had.</summary>
    private int _fell = -1;

    internal SkyRide(ISaddleHost host, HorseBody horse, EntityId rider, SkyLife sky, Bucking bucking)
    {
        (_host, _horse, _rider, _sky, _bucking, _air) = (host, horse, rider, sky, bucking, host.Air);
        Wind = new HorseWind(horse.Mount.Gaits);
        _legs = new HorseLegs(horse.Mount);
        _way = new SkyWay(Ground, host.ClearAbove);
        _down = new SkyDown(horse.Mount.Air!.Wings, _way, Ground, host.ClearAbove, Dry, new SkyThings(host.Around));
        if (_air is null || horse.Mount.Air is not { } flies) return;
        _flight = new Flight(_air, host, horse, Wind);
        _room = new SkyRoom(flies.Wings, horse.Numbers, Ground, host.ClearAbove);
    }

    /// <summary>Whether it may come down on this ground, or low over it, by what a ride alone doesn't know: the shroud, and what players have built. Set by whoever does.</summary>
    internal Func<WorldPosition, Probe>? May { get; set; }
    /// <summary>Whether the air at a place is shroud nobody lives in. Set by whoever knows.</summary>
    internal Func<WorldPosition, Probe>? Deadly { get; set; }
    /// <summary>What it costs them to fly it once it is theirs.</summary>
    internal HorseWind Wind { get; }
    internal Flight? Flight => _flight;
    internal NestRide? Nest { get; set; }
    public double? Done => Nest?.Done;
    public bool LetGo => Nest is not null;
    /// <summary>It is in their stable, and what it goes into costs it something. As long as it isn't, nothing can take it from them.</summary>
    internal bool IsKept { get; set; }
    /// <summary>The ride ended while it was up there: the way it flew then, and how fast.</summary>
    internal (double Heading, double Speed)? Left { get; private set; }
    /// <summary>It is theirs, and they have the reins.</summary>
    internal bool Theirs => _does == Does.Theirs;
    /// <summary>They have had the reins of it. It stays so on the ground, until they are off its back.</summary>
    internal bool WasTheirs { get; private set; }
    /// <summary>The figure it is in now, or that its body says.</summary>
    internal SkyFigure Figure => _figure >= -Says && _bucking.Now is { } now ? SkyLife.Of(now) : SkyFigure.None;
    /// <summary>Seconds since its throw began, below 0 while its body says it, and before; minus infinity in between.</summary>
    internal double Clock => _figure;
    /// <summary>Where it wants to come down.</summary>
    internal WorldPosition? Place => _does == Does.Comes ? _down.Place : null;

    // ------------------------------------------------------------------------------------------------- what the ride asks

    public bool Rides { get; private set; }
    public double Speed => Up ? _flight!.Wings.Level : _pace;
    public HorseGait Gait => Up ? HorseGait.Airborne : _pace > 0 ? _legs.Gait : HorseGait.Standing;
    public BarePose? Pose { get; private set; }
    public bool Lost => _does == Does.Stands && _tried >= SkyNumbers.TriesMost || _does == Does.Throws && Nest is { Lost: true };
    public bool Rested => _does == Does.Down && _stood >= SkyNumbers.StandsFirst;
    public double Quiet => _stood;
    public bool Up => _flight is { Up: true } || LetsGoNow;
    public bool LetsGoNow { get; private set; }
    /// <summary>Until the kick that throws them off, down on the ground.</summary>
    public bool Brings => Rides && !(_shook >= Kick);
    public bool Shakes => _does == Does.Down;
    public bool Drops => LetsGoNow;

    private BuckThrow Fallen => _bucking.Fallen is { } kind and not BuckThrow.Hop and not BuckThrow.Leap ? kind : BuckThrow.Left;
    private double Kick => WildNumbers.Ahead + Bucking.KicksAt(Fallen);

    /// <summary>The nest: it holds its shoulder down until they are there, and comes up with them.</summary>
    public void Climbs()
    {
        if (Nest is null) return;
        _low = true;
        _host.Show(_horse.Horse, Nest.Low.Id);
    }

    public void Lifts()
    {
        if (_low) _host.Show(_horse.Horse, Legs.Stand);
    }

    public void Starts()
    {
        Lifts();
        Rides = true;
        _falls = _host.HushFalls((who, _) => who == _horse.Horse || who == _rider);
        if (_host.TransformOf(_horse.Horse) is { } body) _from = body.Position;
        Sits(WildPoses.Of(HorseClips.Waits));
    }

    public void Seated(RideSnapshot seat) => _seat = seat;
    public void Hears(in PlayerInputSample keys, bool dodge) => (_keys, _dodge) = (keys, dodge);
    public void Shows(ISaddleView? view) => _view = view;

    /// <summary>It is nobody's to steer any more.</summary>
    public void Ends()
    {
        if (_low && !Rides) _host.FreeReins(_horse.Horse);
        _low = false;
        if (!Rides) return;
        Rides = false;
        if (_flight is { Up: true } flies) Left = (flies.Wings.Heading, flies.Wings.Speed);
        _flight?.Ends(LetsGoNow ? "they are let go up there" : "it is over");
        foreach (var held in (IDisposable?[])[_shakes, _falls])
            if (held is not null) SaddleCoordinator.Quietly(held.Dispose);
        (_shakes, _falls) = (null, null);
        _host.Bend(_horse.Horse, 0);
        _host.FreeReins(_horse.Horse);
    }

    public void Step(double seconds, RunPart part)
    {
        if (seconds <= 0 || _host.TransformOf(_horse.Horse) is not { } body) return;
        (_at, _since) = (body.Position, _since + seconds);
        Wind.EndStep(seconds, WindRules.Of(_host.Rules, _horse.Numbers));
        if (Up) Flies(seconds, part, body);
        else if (part == RunPart.Runs) GoesUp(seconds, body);
        else Stands(seconds, part, body);
    }

    private void Now(Does does) => (_does, _since) = (does, 0);

    // ------------------------------------------------------------------------------------------------------------ on the ground

    /// <summary>It takes off with them from where it stands. Where the game doesn't let it, it lets them off.</summary>
    private void GoesUp(double seconds, EntityTransform body)
    {
        _host.HoldStill(_horse.Horse);
        // Nothing counts before it is up.
        _bucking.Waits(seconds);
        if (_does != Does.Stands) Now(Does.Stands);
        if (_flight is null) _tried = SkyNumbers.TriesMost;
        else
        {
            _flight.Goes(Wants);
            if (_flight.TakesOff(new FlightTick(seconds, _keys, _dodge, body), _seat, 0) != true) _tried += seconds;
            else
            {
                (_from, _high, _tried) = (body.Position, body.Position.Y + _sky.RisesTo, 0);
                Now(Does.Throws);
                if (Nest is not null) _host.Info($"The wild {_horse.Mount.Key} {_horse.Horse} takes {_rider} out over the valley.");
                else _host.Info($"The wild {_horse.Mount.Key} {_horse.Horse} goes up with {_rider}: {string.Join(", ", _bucking.Row.Skip(Math.Max(0, _bucking.At)).Select(static move => (move.Joined ? "at once " : "") + SkyLife.OfMove(move)))}.");
                Pictures();
                return;
            }
        }
        if (Lost) _host.Warn($"The wild {_horse.Mount.Key} {_horse.Horse} can't take off here, so it lets {_rider} off.");
        Sits(WildPoses.Of(HorseClips.Waits), _bucking.Lean);
    }

    /// <summary>It is down: it comes to a stand, and shakes off whoever has lost it.</summary>
    private void Stands(double seconds, RunPart part, EntityTransform body)
    {
        if (_pace > 0)
        {
            var radians = body.YawDegrees * Math.PI / 180;
            Vector2 ahead = new((float)Math.Sin(radians), (float)Math.Cos(radians));
            _pace = Math.Max(0, _pace - WildNumbers.BrakesAtOnce * seconds);
            var legs = _legs.Step(new LegsStep(seconds, _pace, 0, _jump.Observe(body.Position.Y, seconds, false, _host.InAir(_horse.Horse)), false, 0));
            _host.Show(_horse.Horse, legs);
            Pose = new BarePose(RunPoses.Of(_horse.Mount.Rider, RunPoses.Of(legs), 0), 0, default);
            if (_pace > 0 && _host.Drive(_horse, new HandlingOrder(ahead, ahead, _pace, false))) return;
            _pace = 0;
        }
        _host.HoldStill(_horse.Horse);
        _stood += seconds;
        if (_shook < 0 && (part != RunPart.Brings || _stood < SkyNumbers.StandsFirst))
        {
            _host.Show(_horse.Horse, Legs.Stand);
            Sits(WildPoses.Of(HorseClips.Waits));
            return;
        }
        var clip = WildClips.Of(Fallen);
        if (_shook < 0)
        {
            _shook = 0;
            _shakes = _host.Blows.KeepsTime ? _host.Blows.PlayFrom(_horse.Horse, clip, WildNumbers.Ahead) : WildClips.StandIn(_horse.Mount, Fallen) is { } other ? _host.Blows.Play(_horse.Horse, other) : null;
            _host.Info($"The wild {_horse.Mount.Key} {_horse.Horse} shakes {_rider} off, {Flat.Of(_at).To(Flat.Of(_from)):0} m from where they got on.");
        }
        else _shook += seconds;
        Pose = new BarePose(WildPoses.Of(clip), WildNumbers.Ahead - _shook, default);
    }

    private void Sits(string pose, Vector2 lean = default) => Pose = new BarePose(pose, 0, lean);

    // --------------------------------------------------------------------------------------------------------------- in the air

    private void Flies(double seconds, RunPart part, EntityTransform body)
    {
        if (LetsGoNow) return;
        var flight = _flight!;
        if (part == RunPart.GivesUp && _does is not (Does.Calms or Does.Theirs))
        {
            (_heading, _level) = (flight.Wings.Heading, Math.Max(_at.Y, (_way.Ground ?? double.NegativeInfinity) + _sky.Air / 2));
            _figure = double.NegativeInfinity;
            Now(Does.Calms);
        }
        else if (part is RunPart.Stops or RunPart.Brings && _does != Does.Comes)
        {
            if (_does == Does.Theirs) flight.Goes(Wants);
            _figure = double.NegativeInfinity;
            _down.Near(_from);
            _way.Anew();
            Now(Does.Comes);
        }
        else if (_does == Does.Calms && _since >= _sky.Calms && !flight.Wings.Rolls)
        {
            // What they hold at that moment they have held against its last throw: it is no press, and where they look is where it goes.
            flight.Goes(null, _keys, _dodge);
            flight.Calm = false;
            Now(Does.Theirs);
            WasTheirs = true;
            _host.Info($"{_rider} has the reins of the wild {_horse.Mount.Key} {_horse.Horse}, {_at.Y - (_way.Ground ?? _at.Y):0} m up.");
        }
        // What comes on the heels of another is settled with that one.
        if (_bucking.Now is { Joined: true }) _settled = _bucking.At;
        if (_does == Does.Throws && Nest is null) Settles(seconds);
        var before = _figure;
        _figure = _bucking.Phase switch
        {
            BuckPhase.Gathered when _settled == _bucking.At => -_bucking.Left,
            BuckPhase.Throwing when _settled == _bucking.At => _bucking.Into,
            _ => double.NegativeInfinity,
        };
        _rests = double.IsNegativeInfinity(_figure) ? _rests + seconds : 0;
        // That one is over: from here on it goes round the shorter way.
        if (double.IsNegativeInfinity(_figure) && !double.IsNegativeInfinity(before)) _round = Handling.Off(flight.Wings.Heading, Flat.Of(_from).Toward(Flat.Of(_at))) >= 0 ? 1 : -1;

        flight.DownMost = _does is Does.Throws or Does.Calms ? SkyNumbers.NoseDownMost : double.PositiveInfinity;
        flight.Lesson = _does == Does.Throws ? Nest : null;
        var flies = flight.Air(new FlightTick(seconds, _keys, _dodge, body), _seat);
        if (flight.Lesson?.Won(flight.Perched, flight.CaughtLip) == true) _bucking.Wins();
        else if (Lost) _host.Info($"The wild {_horse.Mount.Key} {_horse.Horse} can't get back to its ledge with {_rider}, so it brings them down.");
        if (flight.Touched) _host.Heard(Call.Lands, _horse.Horse);
        if (flight.Crash > 0) Crashes(flight.Crash);
        if (flight.Splash > _horse.Mount.Air!.Wings.CrashFrom) _view?.Jolt(flight.Splash / _horse.Mount.Air!.Wings.Fastest / 2, 0);
        if (flight.LetsGo && _does == Does.Theirs)
        {
            LetsGo("they want off up there");
            return;
        }
        if (flies && _does == Does.Comes && NeverStands(seconds) is { } why)
        {
            LetsGo(why);
            return;
        }
        if (flies)
        {
            Pictures();
            return;
        }
        // Nobody has it in hand any more, and it isn't down.
        if (_air!.Read(_seat).Place is AirPlace.Lost or AirPlace.Falls or AirPlace.Air)
        {
            LetsGo("nobody can steer it up there");
            return;
        }
        (_pace, _stood) = (_host.Swims(_horse.Horse) ? 0 : flight.LandedAt, 0);
        _legs.Reset();
        _jump.Reset();
        _view?.Fly(null);
        // What throws somebody off up there and touches the ground meanwhile goes up again with them.
        Now(_does == Does.Throws ? Does.Stands : Does.Down);
    }

    /// <summary>Why it won't get them down any more, if that is so.</summary>
    private string? NeverStands(double seconds)
    {
        if (_since >= SkyNumbers.LostMost) return "it finds no place to come down";
        var why = _down.Hangs >= SkyNumbers.StandsIn ? "it doesn't get to stand on its place" : _down.GaveUp >= SkyNumbers.PlacesTried ? $"it had to fly on from {_down.GaveUp} places" : null;
        if (why is null || (_asksIn -= seconds) > 0) return null;
        // Over tar or deadly shroud it holds them, and goes on as before.
        _asksIn = SkyNumbers.WatchesEvery;
        return MayFall() ? why : null;
    }

    private void LetsGo(string why)
    {
        LetsGoNow = true;
        _host.Info($"The seat of the wild {_horse.Mount.Key} {_horse.Horse} lets {_rider} go in the air: {why}.");
    }

    /// <summary>What it shows, and how they sit through it.</summary>
    private void Pictures()
    {
        var seat = _flight!.Picture.Seat;
        if (string.IsNullOrEmpty(seat)) return;
        var (push, after) = _flight.Pushes;
        if (push != AirPush.None) _view?.Push(push, after);
        if (_drops && _fell != _bucking.At)
        {
            _fell = _bucking.At;
            _view?.Push(AirPush.Falls, 0);
        }
        _view?.Fly(seat);
        // Two things it does to them have a seat of their own.
        var own = _drops ? WildPoses.Falls : _flight.Flung ? WildPoses.Flings : null;
        Pose = new BarePose(own is not null && _host.CanShow(_horse.Mount.Rider.Full(own)) ? own : _horse.Mount.Rider.Bareback(seat), 0, _does == Does.Throws ? _bucking.Lean : default);
    }

    private void Crashes(double hits)
    {
        var shows = _flight!.CrashShows;
        var (how, hitsAt) = (_horse.Mount.Air!.Wings, _horse.Mount.Air!.Looks.CrashHits);
        SaddleCoordinator.Quietly(() => HorseEvents.RaiseCrashed(new HorseMoment(_horse.Horse, EntityId.None, _rider), (float)hits, shows, null!));
        _view?.Jolt(Math.Clamp(hits / how.Fastest, 0, 1), shows ? hitsAt : 0);
        if (shows) _view?.Push(AirPush.Hits, hitsAt);
        // Where it went by itself nobody has to pay for it. A dive faster than an average one's fastest costs no more than that one (Ride).
        if (_host.Rules.CrashHarm && Theirs && IsKept) _host.Loses(_horse.Horse, how.CrashShare(Math.Min(hits, how.Fastest)));
    }

    // --------------------------------------------------------------------------------------------------------------- its own will

    /// <summary>What it presses itself in this step.</summary>
    private AirKeys Wants(double seconds)
    {
        var wings = _flight!.Wings;
        var now = new SkySight(_at, wings.Heading, wings.Speed, wings);
        // Whatever it does next: once they have lost it in a drop, they sit on its back again on the way down.
        (_drops, _flight.Calm) = (false, false);
        if (_flight.Perched && _does != Does.Calms)
            return Presses(new(0, 0, false, true, false, 0, now.Heading, Wings.LevelLook));
        if (_does == Does.Comes) return _down.Step(seconds, now, _flight.Part, hurries: true);
        if (_flight.Part != FlightPart.Flies) return Presses(new(0, 0, false, false, false, 0, now.Heading, Wings.LevelLook));
        if (_does == Does.Calms && Nest is not null) return Presses(new(-1, 0, true, false, false, 0, now.Heading, Wings.LevelLook));
        if (_does == Does.Calms) return Presses(Glides(seconds, now, _heading, _level));
        if (Nest is not null) return Presses(Nest.Steer(seconds, now, _keys, _bucking.Answered, _way, _flight.Catching));
        if (Plan is { } plan && SkyMoves.Of(plan, _figure - seconds, _figure, Says) is { } figure)
        {
            var drops = plan.First == SkyFigure.Drops;
            if (!Leaves(seconds, now, drops, drops && _figure > 0 && figure.Pitch < Wings.LevelLook))
            {
                _drops = drops && _figure >= 0;
                return Presses(_figure < -Says ? Flings(figure) : figure);
            }
        }
        // The last one is over: it has nothing left to throw them with, and that is how it is won.
        if (_bucking.Phase == BuckPhase.Throwing && _bucking.At == _bucking.Row.Count - 1 && _figure > 0) return Presses(Glides(seconds, now, now.Heading, now.At.Y));
        var up = _bucking.Phase == BuckPhase.In;
        var way = _way.Step(seconds, now, new(Round(Flat.Of(now.At)), _high, Math.Min(_sky.Air + SkyNumbers.MoreAir, _sky.RisesTo - SkyNumbers.NearlyThere), Fast: up && now.At.Y < _high - SkyNumbers.NearlyThere, _sky.Sinks.Least));
        // Out of a glide it can fling itself about at once, out of a beat only as that ends: so it rests its wings before.
        if (FlingsSoon && _way.Bend == 0 && now.At.Y >= _high - SkyNumbers.NearlyThere) way = way with { Forward = 0, Sprint = false, Beats = false, Beating = false, Pitch = Wings.LevelLook };
        return Presses(Flings(way));
    }

    /// <summary>The next pause is one that it takes for that, and it is there, or all but there.</summary>
    private bool FlingsSoon => _sky.Flings is { } how && _does == Does.Throws && _flung != Next && Next < _bucking.Row.Count && _bucking.Row[Next].Pause >= Says + how.GoOverAt + SkyNumbers.FlingsLeave
        && (_bucking.Phase != BuckPhase.In || _bucking.Left < SkyNumbers.FlingsGlides);
    /// <summary>The number of the throw that comes next.</summary>
    private int Next => _bucking.Phase == BuckPhase.Gathered ? _bucking.At : _bucking.At + 1;

    /// <summary>It glides on, wings wide, and beats them only where the ground or something in its way asks for it.</summary>
    private AirWish Glides(double seconds, in SkySight now, double yaw, double level)
    {
        var way = _way.Step(seconds, now, new(yaw, level, _sky.Air / 2));
        if (_way.Bend != 0 || now.At.Y < _way.Over) return way;
        _flight!.Calm = true;
        return new(0, 0, false, false, false, 0, way.Yaw, Wings.LevelLook);
    }

    /// <summary>Before the first throw, and now and then before another (<see cref="SkyLife.Row"/>), it tosses its head and kicks out with one hard beat, where there is time enough for that before the next sign.</summary>
    private AirWish Flings(in AirWish way)
    {
        var flight = _flight!;
        if (flight.Flung) _flung = _bucking.At;
        else
        {
            flight.Flings = null;
            if (_sky.Flings is not { } how || _does != Does.Throws || _bucking.Phase != BuckPhase.Gathered || !double.IsNegativeInfinity(_figure)) return way;
            if (_flung == _bucking.At || _rests < SkyNumbers.FlingsRests || _bucking.Left < Says + how.GoOverAt + SkyNumbers.FlingsLeave) return way;
            flight.Flings = how;
        }
        return new(1, 0, true, false, false, 0, way.Yaw, Math.Clamp(way.Pitch, Wings.LevelLook - SkyNumbers.FlingsNose, Wings.LevelLook + SkyNumbers.FlingsNose));
    }

    /// <summary>What it does now or next, and with it what comes on the heels of that.</summary>
    private SkyPlan? Plan => _bucking.Now is not { } move ? null
        : _bucking.At + 1 < _bucking.Row.Count && _bucking.Row[_bucking.At + 1] is { Joined: true } next ? new SkyPlan(SkyLife.Of(move), SkyLife.Of(next), move.Seconds + next.Pause) : new SkyPlan(SkyLife.Of(move));

    /// <summary>So many seconds before a throw its sign comes, and its body begins to say it: with the sign, never before it and never against it.</summary>
    private double Says => _bucking.Answer + _bucking.Line - _sky.Counts.From;

    /// <summary>
    /// It has thought the figure through before it began (<see cref="Settles"/>), and never flies quite as it thought. So it looks on in it: where the ground came nearer than it was to, or something stands in its way after
    /// all, it leaves the figure and flies on, round that. What they have to do is what the sign says, as ever.
    /// </summary>
    /// <param name="drops">This one is a drop.</param>
    /// <param name="falls">It is in the part of its drop that goes down.</param>
    private bool Leaves(double seconds, in SkySight now, bool drops, bool falls)
    {
        if (_leaves == _bucking.At) return true;
        if ((_watched += seconds) >= SkyNumbers.WatchesEvery)
        {
            _watched = 0;
            _way.Under(now);
            var from = now.At with { Y = now.At.Y + 1.5 };
            var goes = _flight!.Wings.Velocity * (float)(drops ? SkyNumbers.WatchesDrop : SkyNumbers.WatchesFor);
            List<WorldPosition> way = [new(from.X + goes.X, from.Y + goes.Y, from.Z + goes.Z)];
            // A turn leads round what lies straight ahead: one that had room was left for a wall it turned away from, and flown on into another one (lab wood-15).
            if (Plan is { } plan && (plan.Both || plan.First is SkyFigure.BankLeft or SkyFigure.BankRight or SkyFigure.RollLeft or SkyFigure.RollRight))
                way = SkyRoom.Goes(plan, from, _flight.Wings, _figure, Says, drops ? SkyNumbers.WatchesDrop : SkyNumbers.WatchesFor);
            var ends = Ground(Flat.Of(way[^1]), from.Y + SkyNumbers.LooksFrom, out _) == Probe.No;
            if (ends || way.Zip(way.Prepend(from)).Any(leg => SkyWay.Free(_host.ClearAbove, leg.Second, leg.First) == Probe.No))
            {
                (_leaves, _watched) = (_bucking.At, double.PositiveInfinity);
                _way.Anew();
                _host.Info($"The wild {_horse.Mount.Key} {_horse.Horse} leaves its {(_bucking.Now is { } one ? SkyLife.Of(one) : SkyFigure.None)}: {(ends ? "nobody knows what comes there" : "something stands in its way")}.");
                return true;
            }
        }
        return falls && _way.Ground is { } under && now.At.Y - under < _sky.Air + SkyNumbers.MoreAir;
    }

    private static AirKeys Presses(in AirWish wish) => new(wish, false, false, null);

    /// <summary>The way round the place where they got on.</summary>
    private double Round(Flat at) => SkyWay.Round(at, Flat.Of(_from), _sky.Round, _round);

    /// <summary>Before the sign of a throw it settles what that one will be: what it was to be, or the nearest to it that it has the air and the room for. Until it knows, nothing comes.</summary>
    private void Settles(double seconds)
    {
        if (_bucking is not { Phase: BuckPhase.Gathered, Now: { } next } || _settled == _bucking.At || Plan is not { } wanted) return;
        if (_bucking.Left > Says + SkyNumbers.SettlesBefore) return;
        var wings = _flight!.Wings;
        var under = _at.Y - (_way.Ground ?? _at.Y);
        var ready = _flight.Part == FlightPart.Flies && under >= _sky.Air + SkyNumbers.MoreAir;
        if (_climbed < SkyNumbers.ClimbsMost && (!ready || (_ways ??= Ways(wanted)).Count == 1))
        {
            _ways = null;
            _climbed += seconds;
            _bucking.Waits(seconds);
            return;
        }
        _ways ??= SkyMoves.Instead(wanted);
        var plan = _asked >= SkyNumbers.AnswersMost ? SkyFigure.None : _ways[Math.Min(_option, _ways.Count - 1)];
        var (figure, drops) = (plan.First, plan.First == SkyFigure.Drops);
        if (figure != SkyFigure.None)
        {
            var lasts = Lasts(plan);
            var now = new SkySight(_at, wings.Heading, wings.Speed, wings);
            var has = _room!.For(plan, now, _bucking.Left, Says, lasts, _sky.Air, out var low);
            // Over a lake the ground is its bed: what counts there is the air over the water.
            if (has == Probe.Yes && drops && Ground(Flat.Of(low), low.Y + 1, out var bed) == Probe.Yes && low.Y - bed - (_host.Depth(low with { Y = bed }) ?? 0) < _sky.Air) has = Probe.No;
            // It doesn't come down in anybody's yard.
            if (has == Probe.Yes && drops) has = May?.Invoke(low) ?? Probe.Yes;
            if (has != Probe.Yes)
            {
                if (has == Probe.No) _option++;
                _asked += seconds;
                _bucking.Waits(seconds);
                return;
            }
        }
        if (plan != wanted && Becomes(wanted, plan, next))
        {
            var again = figure == SkyFigure.None && _madeUp < SkyNumbers.MakesUpMost;
            if (again)
            {
                _madeUp++;
                _bucking.MakesUp(_sky.Move(wanted.First, next.Pause));
            }
            var why = _option > 0 || figure == SkyFigure.None ? "has no room for" : "would get too far off, too high or too low by";
            _host.Info($"The wild {_horse.Mount.Key} {_horse.Horse} {why} {Names(wanted)}, {under:0} m up: {(again ? "it comes after the others" : $"{Names(plan)} instead")}.");
        }
        (_settled, _option, _ways, _climbed, _asked) = (_bucking.At, 0, null, 0, 0);
    }

    private double Lasts(in SkyPlan plan) => plan.Both ? plan.After + _sky.SecondsOf(plan.Second) : _sky.SecondsOf(plan.First);

    /// <summary>
    /// What it was to do, and what it does instead: only what keeps it about where they got on, no higher and no lower than it wants to be, for then it needn't wait until it has come round again or is up again; and not the
    /// one it has just done, if there is another. The last one is always none.
    /// </summary>
    private IReadOnlyList<SkyPlan> Ways(in SkyPlan wanted)
    {
        var before = _bucking.At > 0 ? SkyLife.Of(_bucking.Row[_bucking.At - 1]) : SkyFigure.None;
        return [.. SkyMoves.Instead(wanted).Where(Stays).OrderBy(plan => plan.First == SkyFigure.None ? 2 : plan.First == before ? 1 : 0)];
    }

    private bool Stays(SkyPlan plan)
    {
        if (plan.First == SkyFigure.None) return true;
        if (plan.First == SkyFigure.Climbs && _at.Y > _high + SkyNumbers.TooHigh || plan.First == SkyFigure.Drops && _at.Y < _high - SkyNumbers.NearlyThere + (_flung == _bucking.At ? SkyNumbers.FlingsDeeper : 0)) return false;
        var (wings, home) = (_flight!.Wings, Flat.Of(_from));
        var ends = Flat.Of(_room!.Ends(plan, new(_at, wings.Heading, wings.Speed, wings), _bucking.Left, Says, Lasts(plan)));
        return ends.To(home) <= Math.Max(SkyNumbers.FarOut * _sky.Round + (plan.Both ? SkyNumbers.PairsFarther : 0), Flat.Of(_at).To(home));
    }

    /// <summary>One alone in place of two: the second one then comes by itself, after a pause of its own.</summary>
    private bool Becomes(in SkyPlan wanted, in SkyPlan plan, in BuckMove next)
    {
        if (!wanted.Both) return _bucking.Becomes(_sky.Move(plan.First, next.Pause));
        var second = _bucking.Row[_bucking.At + 1];
        return plan.Both ? _bucking.Becomes(_sky.Move(plan.First, next.Pause) with { Seconds = next.Seconds }, _sky.Move(plan.Second, second.Pause) with { Joined = true })
            : _bucking.Becomes(_sky.Move(plan.First, next.Pause), _sky.Move(wanted.Second == plan.First ? wanted.First : wanted.Second, next.Pause));
    }

    private static string Names(in SkyPlan plan) => plan.Both ? $"{plan.First} into {plan.Second}" : $"{plan.First}";

    // ------------------------------------------------------------------------------------------------------------------ the world

    private Probe Ground(Flat at, double from, out double y)
    {
        var (found, ground) = _host.FromAbove(new(at.X, from, at.Z), SkyNumbers.LooksDown);
        y = ground.Y;
        return found;
    }

    private Probe Dry(WorldPosition ground)
    {
        if (_host.Depth(ground) is { } deep ? deep > WildNumbers.Wades : _host.DeepWater(ground)) return Probe.No;
        var may = May?.Invoke(ground) ?? Probe.Yes;
        if (may == Probe.Yes) may = Firm(_host, ground);
        return may == Probe.Yes ? Carries(ground) : may;
    }

    /// <summary>No tar, nor right beside it: that swallows whoever stands on it, and it never gets to stand there itself.</summary>
    internal static Probe Firm(ISaddleHost host, WorldPosition ground)
    {
        for (var i = -1; i < 4; i++)
        {
            var at = i < 0 ? Flat.Of(ground) : Flat.Of(ground).Along(90 * i, SkyNumbers.StandsWide);
            if (host.AwaitsTar(new(at.X, ground.Y, at.Z)) is not Probe.No and var tar) return tar == Probe.Yes ? Probe.No : Probe.Later;
        }
        return Probe.Yes;
    }

    /// <summary>No deadly shroud on its way down there: they sit on it and can't steer it.</summary>
    private Probe Carries(WorldPosition ground)
    {
        var far = Flat.Of(_at).To(Flat.Of(ground));
        foreach (var share in SkyNumbers.DeadlyAt)
        {
            WorldPosition at = new(_at.X + (ground.X - _at.X) * share, Math.Min(_at.Y, ground.Y + SkyNumbers.ComesInOver + far * (1 - share) * SkyNumbers.ComesInAt), _at.Z + (ground.Z - _at.Z) * share);
            if ((Deadly?.Invoke(at) ?? Probe.No) is not Probe.No and var deadly) return deadly == Probe.Yes ? Probe.No : Probe.Later;
        }
        return Probe.Yes;
    }

    /// <summary>Whoever is let go here comes down on firm ground, and not in deadly shroud. What nobody knows yet is no yes.</summary>
    private bool MayFall()
    {
        if (Ground(Flat.Of(_at), _at.Y + 1, out var y) != Probe.Yes) return false;
        WorldPosition under = new(_at.X, y, _at.Z);
        return Firm(_host, under) == Probe.Yes && (Deadly?.Invoke(under with { Y = y + 1 }) ?? Probe.No) == Probe.No;
    }
}
