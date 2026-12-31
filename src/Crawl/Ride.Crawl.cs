// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The ride over rock of an animal with sticky feet (<see cref="WarHorse.Crawl"/>). Its rider notices none of this: the same reins, the same gaits, the same breath and the same view go on, and only who lays its body on the ground changes,
/// from the game's feet to the crawl and back. Both changes are made while it is on ground where the two of them do the same.
/// </summary>
internal sealed partial class Ride
{
    private Crawl? _crawl;
    private CrawlWatch? _crawlWatch;
    private CrawlAhead? _crawlWay;
    private IWallHost? _wallHost;
    private WallSense? _wallSense;
    private LiftOff _crawlLift;
    /// <summary>What it rides at it will climb, or go down over: nothing to stop before.</summary>
    private bool _climbs;
    /// <summary>Its last height, and how fast it rises.</summary>
    private double _crawlY, _rises;
    /// <summary>Seconds: since it took hold; that no order was taken; that something no look finds has held it back; until it may take hold again; and in which a jump its rider asked for comes first.</summary>
    private double _crawlAge, _crawlFails, _crawlHeld, _crawlAgain, _jumpsOff;
    /// <summary>Degrees its nose was behind the reins as it took hold: it still turns by them.</summary>
    private double _crawlOwes;
    /// <summary>The seat's flight is still on its way down: seconds for that.</summary>
    private double _handsBack;
    private bool _dropped, _crawlAir, _clung, _crawlOver;
    /// <summary>What its graph shows of its stride, over rock or after it: a state that goes on in the stride of the one before.</summary>
    private uint _strideIn;
    // The game counts the whole descent as a fall, including time under flight orders.
    private double _wallFall, _wallBlocked;
    private const double FallingFor = 8, JumpsWithin = 0.25, HeldFor = 0.3, LiftsFor = 1.2, Takes = 0.3;

    /// <summary>It crawls: its body lies on whatever is under it, and its feet reach for that.</summary>
    internal bool Crawls => _crawl is { On: true };
    /// <summary>It hangs on rock by its toes.</summary>
    internal bool Clings => _crawl is { On: true, Grip: > 0.5 };
    /// <summary>The crawl it is in; null: it goes on its feet.</summary>
    internal Crawl? Crawling => Crawls ? _crawl : null;
    internal bool FromWall => Crawls || _wallFall > 0;

    private bool Falls => _jump.Airborne || host.InAir(Horse.Horse) == true;
    internal static Vector3 AheadOf(double degrees)
    {
        var yaw = (float)(degrees * Math.PI / 180);
        return new(MathF.Sin(yaw), 0, MathF.Cos(yaw));
    }

    /// <summary>One step of it. False: it goes on its feet in this step.</summary>
    private bool CrawlsOn(SaddleTick tick, PlayerInputSample sample, EntityTransform body, out HorseGait gait, out RideMotion? ground)
    {
        (gait, ground) = (_shown, null);
        var dt = tick.DeltaSeconds;
        if (_wallFall > 0 && (_wallFall -= dt) < FallingFor - 0.25 && host.InAir(Horse.Horse) == false) _wallFall = 0;
        if (Horse.Mount.Clings is not { Crawl: { } how } clings || (_wallHost ??= host.Depths as IWallHost) is not { } flight) return false;
        if (_handsBack > 0) GivesBack(flight, dt);
        if (dt > 0) (_rises, _crawlY) = (Math.Clamp((body.Position.Y - _crawlY) / dt, -20, 10), body.Position.Y);
        (_wallSense ??= flight.WallSense()).Begin();
        if (!Crawls && !TakesHold(tick, sample, body, clings, how, flight)) return false;
        var crawl = _crawl!;
        var now = flight.Read(Snapshot);
        Sounds(body.Position, dt);
        _crawlAge += dt;
        var level = crawl is { Airborne: false, Tilt: < 40 };
        var stands = _downAfter && crawl.Settled;
        // Something no look finds stands in its way, a tree or a cart. On level ground its feet get over that, but not where they would walk off an edge next: there it goes on lifting itself off until it is past.
        var edge = level && AtDrop(how, crawl.Speed);
        var held = _crawlHeld > (edge ? LiftsFor : HeldFor);
        if (now.Place == AirPlace.Lost || _crawlFails >= 1 || _crawlAge > 0.6 && now.Place == AirPlace.Ground || crawl.Gone
            || _swims || _depth > 0.9 * Horse.Mount.Reins.FloatsFrom || held && level && !edge
            || _crawlWatch!.Ends(crawl, dt) || stands && Math.Abs(crawl.Speed) < Stands)
        {
            LetsDown(flight, crawl, sample);
            return false;
        }
        // From here it goes on from where it really is.
        if (held)
        {
            crawl.Begins(body.Position, crawl.Attitude, default, false);
            (_crawlHeld, _crawlLift) = (0, new(body.Position));
        }
        if (_crawlAge < Takes) _crawlLift = new(body.Position);
        var behind = _crawlAge >= Takes && !crawl.Airborne && _crawlLift.Behind(body.Position, clings, dt);
        _crawlHeld = behind ? _crawlHeld + dt : 0;

        // The reins: those of the ground, about whatever its body stands on.
        if (!host.JumpAvailable || _blows is { Moves: true } || !host.Rules.WallClimbing) sample = sample with { Pressed = sample.Pressed & ~PlayerInputButtons.Jump };
        var (was, share) = (_handling.Heading, Math.Max(crawl.Share, 0.2));
        var slope = Math.Asin(Math.Clamp(crawl.Ahead.Y, -1, 1)) * (1 - crawl.Grip);
        var order = _handling.Step(new HandlingStep(dt, sample, host.StanceOf(Rider), crawl.Airborne ? null : Math.Abs(crawl.Speed) / share, was, crawl.Airborne,
            _blows is { Busy: true }, stands, Wind is { Spent: true }, _depth, Most: _blows?.Most, Pace: Descends(crawl, stands, dt), Slope: slope));
        var turn = Handling.Off(_handling.Heading, was);
        if (_crawlOwes != 0)
        {
            var pays = Handling.Toward(_crawlOwes, 0, 120 * dt);
            (turn, _crawlOwes) = (turn + _crawlOwes - pays, pays);
        }
        if (_downAfter && !stands && !crawl.Airborne) turn += Math.Clamp(FromDown(crawl), -how.Assists * dt, how.Assists * dt);
        var air = JumpWatch.Moment.None;
        if (order.Jump && !crawl.Airborne)
        {
            var (off, up) = how.Jumps;
            crawl.Springs(off * crawl.Grip, up.Level + (up.Rock - up.Level) * crawl.Grip);
            air = JumpWatch.Moment.TookOff;
            HorseEvents.RaiseJumped(Moment, log);
        }
        if (!behind) crawl.Step(new CrawlStep(dt, _handling.Pace, turn, sample.Status == PlayerInputStatus.Fresh ? sample.Move.X : 0, host.Rules.ClimbBuiltWalls, Slows));
        if (air == JumpWatch.Moment.None && crawl.Airborne != _crawlAir) air = crawl.Airborne ? JumpWatch.Moment.Fell : JumpWatch.Moment.Landed;
        if (air == JumpWatch.Moment.Landed) HorseEvents.RaiseLanded(Moment, log);
        _crawlAir = crawl.Airborne;

        var look = crawl.Ahead with { Y = 0 };
        var place = new FlightVelocity(default, look.LengthSquared() > 0.001f ? Vector3.Normalize(look) : default)
        {
            Attitude = crawl.Attitude, Pivot = Vector3.UnitY * clings.Chest,
            Place = WallSense.Add(_crawlLift.Off(crawl.Place, crawl.Up), crawl.Up * clings.Chest), MaxMetresPerSecond = how.MostMetresPerSecond,
        };
        _crawlFails = !flight.Grip(Snapshot, place) ? _crawlFails + dt : 0;
        // Until the game has it in the air it goes on on its feet, as fast and the same way.
        if (now.Place is AirPlace.TakesOff or AirPlace.Unknown)
        {
            var way = AheadOf(body.YawDegrees);
            _ = host.Drive(Horse, new HandlingOrder(new(way.X, way.Z), new(way.X, way.Z), Math.Abs(crawl.Speed), false));
        }
        if (Wind is { } wind) Breathes(wind, dt);

        var hard = crawl.Airborne || Clings;
        Strikes(tick, sample, body, Math.Abs(crawl.Speed), hard ? HorseGait.Airborne : _shown);
        ground = Draws(clings, crawl, dt, air);
        (_toJump, _steers, _taken) = (false, false, true);
        gait = crawl.Airborne ? HorseGait.Airborne : _legs.Gait;
        return true;
    }

    /// <summary>Told to get off on a wall it goes down first, the shorter way: tail first or headfirst. Null: its rider has the reins.</summary>
    private double? Descends(Crawl crawl, bool stands, double seconds)
    {
        if (!_downAfter || stands || crawl.Airborne)
        {
            _wallBlocked = 0;
            return null;
        }
        _wallBlocked = Math.Abs(crawl.Speed) < 0.1 ? _wallBlocked + seconds : 0;
        // Nothing to stand on that way: it lets go, and nobody is hurt.
        if (_wallBlocked > 1.5) crawl.LetsGo();
        return TailFirst(crawl) ? -Horse.Mount.Reins.Back : Horse.Mount.Reins.Walk;
    }

    private static bool TailFirst(Crawl crawl) => crawl.Ahead.Y > -0.1;

    /// <summary>Degrees to its right it is turned away from going straight down. Across a face it would go on along it, as far as that is, and its rider has no reins then.</summary>
    private static double FromDown(Crawl crawl)
    {
        var up = crawl.PlaneUp;
        var rises = Vector3.UnitY - up * up.Y;
        if (crawl.Grip < 0.3 || rises.LengthSquared() < 0.1f) return 0;
        if (!TailFirst(crawl)) rises = -rises;
        return Math.Atan2(Vector3.Dot(rises, Vector3.Cross(up, crawl.PlaneAhead)), Vector3.Dot(rises, crawl.PlaneAhead)) * 180 / Math.PI;
    }

    /// <summary>Riding is all it takes: it takes hold by itself where its feet alone won't do, on level ground still or out of the air.</summary>
    private bool TakesHold(SaddleTick tick, in PlayerInputSample sample, EntityTransform body, Clings clings, CrawlNumbers how, IWallHost flight)
    {
        var dt = tick.DeltaSeconds;
        var fresh = sample.Status == PlayerInputStatus.Fresh;
        var jumps = fresh && host.JumpAvailable && (sample.Fields & PlayerInputFields.Jump) != 0 && (sample.Pressed & PlayerInputButtons.Jump) != 0;
        _jumpsOff = jumps ? JumpsWithin : _jumpsOff - dt;
        _crawlAgain -= dt;
        _climbs = false;
        if (!host.Rules.WallClimbing || _swims || _downAfter || _handsBack > 0 || _depth > 0.7 * Horse.Mount.Reins.FloatsFrom || _dive is { Busy: true } || _flight is { Up: true } || Pull is { Sticks: true }) return false;
        // What would stop another animal, or make it hop, is a way for this one.
        _climbs = true;
        var pace = _steers ? _handling.Pace : _gait.Speed ?? 0;
        if (_crawlAgain > 0 && !AtDrop(how, pace)) return false;
        var watch = _crawlWatch ??= new(how, flight.Land);
        var falls = Falls;
        var heading = _steers ? _handling.Heading : body.YawDegrees;
        var way = AheadOf(heading) * (float)pace;
        if (falls)
        {
            way += Vector3.UnitY * (float)_rises;
            if (!fresh || (sample.Fields & PlayerInputFields.Move) == 0 || sample.Move.Y <= Reins.DeadZone || !watch.Catches(body.Position, (float)heading, way)) return false;
        }
        // A jump goes off over an edge, and at a face up into the air first.
        else if (_jumpsOff > 0 || !watch.Begins(body.Position, (float)heading, pace, _crawlWay)) return false;
        if (flight.TakesHold(Snapshot, clings, Horse.Mount.Headroom, out var later) is not null)
        {
            // It stops there as any other would, and tries again.
            if (!later) (_crawlAgain, _climbs) = (0.5, false);
            return false;
        }
        var crawl = _crawl ??= new(how, flight.Land, Rock);
        crawl.Begins(body.Position, body.Rotation, way, falls);
        (_crawlAge, _crawlFails, _crawlHeld, _wallBlocked, _dropped, _crawlAir, _crawlLift) = (0, 0, 0, 0, false, falls, new(body.Position));
        _crawlOwes = _steers ? Handling.Off(heading, body.YawDegrees) : 0;
        if (!_taken) _handling.Take(body.YawDegrees, pace, _lastJump);
        _taken = true;
        _leaping?.Drop();
        _wallBehind = null;
        return true;
    }

    /// <summary>A deep drop is so near that it has to have hold by now: its feet would walk off the edge.</summary>
    private bool AtDrop(CrawlNumbers how, double speed) => _crawlWay is { Knows: true } way && way.Drop < CrawlWatch.Reach(how, speed);

    /// <summary>Metres a second it may have here: it comes to a deep drop no faster than it can go down over its edge.</summary>
    private double Slows => _crawlWay?.Slows ?? double.MaxValue;

    /// <summary>The way ahead of it, on its feet too: it slows down by that before a deep drop, and its rider's view goes along with it.</summary>
    private void LooksAhead(double seconds)
    {
        if (Horse.Mount.Clings is not { Crawl: { } how } || _wallHost is not { } flight || host.TransformOf(Horse.Horse) is not { } body) return;
        var way = _crawlWay ??= new(how, flight.Land);
        var crawl = Crawling;
        var pace = _steers ? _handling.Pace : _gait.Speed ?? 0;
        if (_climbs || crawl is not null) way.Step(seconds, crawl, body.Position, body.Rotation, pace);
        else way.Forget();
        View?.Crawls(new CrawlSeen(seconds, crawl, crawl?.Place ?? body.Position, crawl?.Attitude ?? body.Rotation, pace), way);
    }

    private WallHit? Rock(WorldPosition from, WorldPosition to) => _wallSense!.Ray(from, to, out var hit) == Probe.Yes ? hit : null;

    /// <summary>Its feet have it again, in the stride and at the pace it is in.</summary>
    private void LetsDown(IWallHost flight, Crawl crawl, in PlayerInputSample sample)
    {
        // Behind something no look finds the feet have to get along by themselves for a moment, or until they come to a drop.
        _crawlAgain = _crawlHeld > HeldFor || crawl.Gone ? 1.5 : 0;
        crawl.Ends();
        (_handsBack, _dropped, _crawlHeld, _clung) = (1, flight.Drop(Snapshot), 0, false);
        _wallFall = FallingFor;
        _gait.Reset();
        _jump.Reset();
        _ground.Reset();
        _pathAssist.Reset();
        _terrain = default;
        _legs.Tempo = 1;
        _lastCrouch = Math.Max(_lastCrouch, sample.SampleStep);
        _handling.Faces(Math.Atan2(crawl.Ahead.X, crawl.Ahead.Z) * 180 / Math.PI + _crawlOwes);
        (_taken, _steers, _crawlOwes) = (true, true, 0);
    }

    private void GivesBack(IWallHost flight, double seconds)
    {
        if (!_dropped) _dropped = flight.Drop(Snapshot);
        if ((_handsBack -= seconds) > 0 && flight.Read(Snapshot).Place is not (AirPlace.Ground or AirPlace.Lost)) return;
        _handsBack = 0;
        flight.Landed(Snapshot);
    }

    // -------------------------------------------------------------------------------------------------------- what is seen

    /// <summary>What its body shows: the legs of the ground, which turn into those for rock as it gets steeper, and the bends of its back and its tail.</summary>
    private RideMotion? Draws(Clings clings, Crawl crawl, double seconds, JumpWatch.Moment air)
    {
        var gait = Math.Abs(crawl.Speed) < 0.15 && Math.Abs(_handling.Pace) <= Reins.StuckSpeed + 0.01 && !crawl.Airborne ? 0 : _handling.Pace;
        _legs.Tempo = _legs.Number is { } number ? clings.Tempo(Horse.Mount.Clips.StrideAt(number), number, crawl.Grip) : 1;
        var legs = _legs.Step(new LegsStep(seconds, gait, _handling.Turn, air, crawl.Airborne, 0, _handling.Bend, _depth, false, null, host.Mixes));
        var strikes = _blows is { Over: > 0 and var over } && host.Show(Horse.Horse, over) ? over : 0;
        if (strikes == 0 && _ownState != 0) _legs.Again();
        var own = strikes;
        if (Heat is not null && crawl.Grip < 0.25) own = HeatPose(legs, own);
        _ownSince = own == _ownState ? _ownSince + seconds : 0;
        (_ownState, _ownStrides) = (own, false);
        if (own == 0)
        {
            var state = crawl.Airborne ? crawl.AirFor < 0.5 && Clings ? clings.State("climb_off") : _legs.State : legs switch
            {
                _ when _legs.Mixed => _strideIn = Strides(clings, true),
                Legs.TurnLeft => clings.State("crawl_turn_left"),
                Legs.TurnRight => clings.State("crawl_turn_right"),
                Legs.Walk or Legs.Trot or Legs.Wade => clings.State("crawl_back"),
                _ => clings.State("crawl_idle"),
            };
            if (!_legs.Mixed) _strideIn = 0;
            _shows = host.Show(Horse.Horse, state);
        }
        else (_shows, _strideIn) = (true, 0);
        _turnShown = _handling.Bend;
        host.Crawls(Horse.Horse, _turnShown, HeatPoses.OverClimb(0, Heat is { Trail: true }), _legs.Number, crawl.Grip, CrawlBends.Of(crawl));
        // Its rider lies closer to it on steep rock. Not back and forth at every knob.
        _clung = crawl.Grip > (_clung ? 0.4 : 0.6);
        if (_clung) Upright(seconds);
        else Leans(seconds, _handling.Pace, _turnShown);
        return new RideMotion(_handling.Pace, _ownState == 0 && !crawl.Airborne ? _legs.StrideAfter(0)?.Share : null, air == JumpWatch.Moment.Landed);
    }

    /// <summary>The state for its stride. From the ground onto rock and back it goes on in the picture it is in; out of a stand it begins at the first.</summary>
    private uint Strides(Clings clings, bool rock)
    {
        var (crawl, crawls, goes) = (clings.State("crawl"), clings.State("crawl_on"), clings.State("goes_on"));
        var was = _strideIn;
        if (rock) return was == 0 ? crawls : was == crawl || was == crawls ? was : crawl;
        return was == 0 || was == Goes.StateId ? Goes.StateId : goes;
    }

    /// <summary>The state for its legs on the ground.</summary>
    private uint LegsState()
    {
        if (Horse.Mount.Clings is not { Crawl: not null } clings || !_legs.Mixed)
        {
            _strideIn = 0;
            return _legs.State;
        }
        return _strideIn = Strides(clings, false);
    }

    /// <summary>The clip of its rider over rock; null: they sit as on level ground.</summary>
    private uint? CrawlSeat => !_clung || !Crawls || Horse.Mount.Clings is not { } clings ? null : clings.State(Math.Abs(_crawl!.Speed) < 0.3 ? "climb_idle" : "climb");

    // --------------------------------------------------------------------------------------------------------- the ground

    private WallBehind? _wallBehind;

    /// <summary>One that was won on the wall of its den stands with its tail up the rock behind it.</summary>
    private double TailUpTheRock()
    {
        if ((_wallBehind ??= host.Tails.Takes(Horse.Horse)) is not { } wall || host.TransformOf(Horse.Horse) is not { } body) return 0;
        var tail = wall.Tail(Horse.Mount.Clings!, body, _gait.Speed ?? 0);
        if (tail <= 0) _wallBehind = null;
        return tail;
    }

    /// <summary>The ride lets go of it. <see cref="Crawls"/> stays as it was: whoever clears up afterwards asks whether the ride ended on a wall.
    /// Its rider falls from there, and once Kiln has closed the ride nobody can bring the animal down.</summary>
    private void EndCrawl()
    {
        if (_crawlOver || _wallHost is not { } flight || !Crawls && _handsBack <= 0) return;
        _crawlOver = true;
        SaddleCoordinator.Quietly(() =>
        {
            if (!_dropped || Crawls) _ = flight.Drop(Snapshot);
            flight.Landed(Snapshot);
        });
        (_handsBack, _clung) = (0, false);
        _legs.Tempo = 1;
    }
}
