// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>No throws. The seat is won at the foot of the wall.</summary>
internal sealed class CoolRow(ICoolHost field, CoolLife life, HeatStore heat) : IThrowRow
{
    public double SecondsIn => 0;
    public (double From, double Until) Counts => default;
    public double Kick => 0;
    public bool Once => false;
    public double SecondsOf(BuckThrow kind) => 0;
    public BuckMove[] Row(WildDice dice, WildNumbers.Kind kind) => [];
    public IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking) => new CoolRider(host, horse, rider, bucking, field, life, heat);
}

/// <summary>Move in the plane of the measured face. The rider steers with the same keys and turns
/// as on a tame one. Only the climb to the lip, a retry and the last step onto the bank are its own.</summary>
internal sealed class CoolRider(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking, ICoolHost field, CoolLife life, HeatStore heat) : IUnderRider
{
    private enum Part { ToWall, Up, Over, Rest, Turn, Down, Seam, Pool, Return, Level, Bank, Won }
    private readonly WallRide _wall = new(horse.Mount.Clings!);
    private readonly IWallHost? _air = host.Depths as IWallHost;
    private readonly Clings _how = horse.Mount.Clings!;
    private Quaternion _attitude;
    private string _clip = life.Cling;
    private double _clock;
    private bool _off, _retry;
    private WorldPosition _from;
    private WallBehind? _behind;
    private readonly Den _den = field.Den;
    private Part _part;
    private RideSnapshot _seat;
    private ISaddleView? _view;
    private CrawlAhead? _way;
    private Vector2 _keys;
    private Vector2? _aim;
    private double? _stands;
    private double _up, _across, _still, _start, _late, _waiting, _stuck, _pace, _lifted, _crossing;
    private WorldPosition? _last;
    private LiftOff _lift;
    private DenSite Site => _den.Site;
    private double Top => _den.Height + _how.Over.At(0).X;
    private double Middle => _den.Height / 2;
    // The ray gives one point. The body can settle a little short of it on uneven rock.
    // Only accept that after it stops, with the point still within its footprint.
    private double Reach => _stuck >= _how.Ease ? _how.Length : life.Approach;
    private bool InSeam => Math.Abs(_up - Middle) <= life.Near && _den.Width - _across <= life.Near;

    internal WildGuide Guide => new(Line, _den.Seam, _den.Puddle);
    private string Line => _part switch
    {
        _ when Lost || _late > 0 => "cool/safe",
        _ when _off => "cool/land",
        _ when _retry => "cool/return",
        Part.Seam when InSeam => "cool/stop",
        Part.Seam when _up > Middle + life.Near => "cool/down",
        Part.Seam when _up < Middle - life.Near => "cool/higher",
        Part.Seam => Site.Side > 0 ? "cool/right" : "cool/left",
        Part.Pool when _den.Width - _across > life.Near => Site.Side > 0 ? "cool/pool-right" : "cool/pool-left",
        Part.Pool => "cool/pool",
        Part.Level or Part.Bank or Part.Won => "cool/land",
        _ => "cool/climb",
    };

    public bool Rides { get; private set; }
    public double Speed { get; private set; }
    public HorseGait Gait => Up ? HorseGait.Airborne : HorseGait.Standing;
    /// <summary>On its bare back they have a pose for each of its clips on the wall, but for turning on the spot: there they climb on. On the ground they sit. The ways over an edge begin with its own
    /// (<see cref="CrossEdge"/>), the others go round.</summary>
    public BarePose? Pose => !Rides ? null
        : new(WildPoses.Of(!Up ? life.Seat : horse.Mount.Rider.Bare.Contains(WildPoses.Of(_clip)) ? _clip : life.Climbing), -_clock, default);
    public bool Up { get; private set; }
    public bool Lost { get; private set; }
    public bool LetsGoNow => Up && Lost;
    public bool LetGo => true;
    public bool Rested => _part == Part.Won;
    public bool? Arrived => Rested;
    public double? Done => _part switch
    {
        Part.Seam => 0.5 * _still / life.Hold,
        Part.Pool => 0.5 + 0.5 * Math.Clamp(1 - _up / Middle, 0, 1),
        Part.Level or Part.Bank or Part.Won => 1,
        _ => 0,
    };

    public void Hears(in PlayerInputSample keys, bool dodge) => _keys =
        keys.Status == PlayerInputStatus.Fresh && (keys.Fields & PlayerInputFields.Move) != 0 && float.IsFinite(keys.Move.LengthSquared()) ? keys.Move : default;
    public void Seated(RideSnapshot seat) => _seat = seat;
    public void Shows(ISaddleView? view) => _view = view;

    public void Starts()
    {
        Rides = true;
        host.FreeReins(horse.Horse);
        host.Tails.Takes(horse.Horse);
    }

    public void Step(double seconds, RunPart part)
    {
        if (!Rides || Lost || seconds <= 0) return;
        Sees(seconds);
        _off |= part == RunPart.Stops && !Rested;
        if (Rested || _off && !Up) { Halts(); return; }
        if (_air is null || host.TransformOf(horse.Horse) is not { } body) { Lost = true; return; }
        if (!Up)
        {
            if (_air.TakeWall(_seat, _how, horse.Mount.Headroom, out var later) is { } why)
            {
                if (later && (_waiting += seconds) < life.Stuck) return;
                field.Notes(why);
                Lost = true;
                return;
            }
            Up = true;
            _from = body.Position;
            _waiting = 0;
        }
        else if (_air.Read(_seat).Place is AirPlace.Lost or AirPlace.Falls) { Lost = true; return; }
        var at = body.Position;
        if (_last is { } last && Speed > life.Still && at.DistanceTo(last) < seconds * life.Still)
        {
            if ((_stuck += seconds) >= life.Stuck) { Lost = true; return; }
        }
        else _stuck = 0;
        _last = at;
        var gone = double.Hypot(at.Y - _den.Stone.Y - _up, Site.Across(at) - _across);
        _up = at.Y - _den.Stone.Y;
        _across = Site.Across(at);
        if (_part == Part.Bank)
        {
            var bank = _off ? _den.Stone : _den.Pool;
            // Level has already settled on the bank. Don't drive back into it before landing.
            if (at.DistanceTo(bank) <= _how.Length)
            {
                if (!Land()) { Lost = (_waiting += seconds) >= life.Stuck; return; }
                if (!_off) _part = Part.Won;
                return;
            }
            var step = WallSense.Delta(bank, at);
            _clip = life.Climbing;
            _attitude = WallRide.Rotation(Vector3.UnitY, Site.Normal);
            Order(at, WallSense.Add(at, step * (float)Math.Min(1, seconds * life.Climb / step.Length())), seconds);
            return;
        }
        if (_part is Part.ToWall or Part.Over or Part.Turn or Part.Down or Part.Level or Part.Rest)
        {
            CrossEdge(seconds, at);
            return;
        }
        var target = Next(seconds, at);
        _attitude = WallRide.Rotation(_wall.Normal, _wall.Facing);

        // An unloaded wall may come back. A mined or built-over one can't be followed.
        var y = Math.Clamp(target.Y, _den.Stone.Y + _den.Height / (life.Rows + 1), _den.Shelf.Y - _den.Height / (life.Rows + 1)) - Site.Foot.Y;
        var x = Site.Across(target);
        // Only travel along the rock counts. Holding on at the seam can leave a gap
        // between the ray and the feet for longer than the stuck timer.
        var pace = Math.Min(_wall.Pace, double.Hypot(x - _across, target.Y - at.Y) / seconds);
        _clip = _wall.Steps(pace > life.Still ? pace : 0);
        var (found, rock, item) = field.GroundOfDen.Rock(Site.At(life.Out, y, x), Site.At(-life.Out, y, x));
        if (found == Probe.Later)
        {
            if ((_late += seconds) >= life.Stuck) Lost = true;
            else Order(at, at, seconds);
            return;
        }
        _late = 0;
        if (found != Probe.Yes || !life.Rocks.Contains(item) || Math.Abs(Site.Out(rock)) > life.Rough) { Lost = true; return; }
        // Whatever holds its body, it lifts itself off the rock until it gets past, and settles again on the way.
        _lifted = Math.Clamp(_lifted + (_pace > life.Still && gone < _pace * seconds / 2 ? life.Climb : -life.Still) * seconds, 0, _how.Length);
        _pace = pace;
        // It leans round a knob instead of jumping there. Carried forward like the aim: from the reading alone
        // every second order would follow a path of its own, and the body would tremble.
        var (here, reach) = (Site.Out(at), life.Climb * seconds);
        var from = Math.Clamp(_stands ?? here, here - reach, here + reach);
        var goal = Stands(Site.Out(rock), target.Y - Site.Foot.Y, x) + _how.Clearance + _lifted;
        _stands = Handling.Toward(from, from + (goal - from) * (1 - Math.Exp(-seconds / _how.Ease)), reach);
        Order(at, Site.At(_stands.Value, target.Y - Site.Foot.Y, x), seconds, pace);
    }

    /// <summary>Its rider sees it as from a tame one.</summary>
    private void Sees(double seconds)
    {
        if (_view is not { } view || _how.Crawl is not { } crawl || _air is null || host.TransformOf(horse.Horse) is not { } body) return;
        var way = _way ??= new(crawl, _air.Land);
        way.Step(seconds, null, body.Position, body.Rotation, Speed);
        view.Crawls(new CrawlSeen(seconds, null, body.Position, body.Rotation, Speed), way);
    }

    /// <summary>How far the rock stands out under the whole thickness of its body. A single ray can slip into the crack between two
    /// cells or into the hollow behind a knob, and following it would press the body against the edge, where it stays.</summary>
    private double Stands(double middle, double up, double across)
    {
        var wide = LiveFlight.Radius(_how);
        foreach (var (y, x) in stackalloc[] { (wide, 0.0), (-wide, 0), (0, wide), (0, -wide) })
        {
            var (found, rock, _) = field.GroundOfDen.Rock(Site.At(life.Out, up + y, across + x), Site.At(-life.Out, up + y, across + x));
            // What stands out further than a wall may is the ground at its foot.
            if (found == Probe.Yes && Site.Out(rock) is var stands && stands > middle && stands <= life.Rough) middle = stands;
        }
        return middle;
    }

    private void Order(WorldPosition at, WorldPosition to, double seconds, double? pace = null)
    {
        Speed = pace ?? at.DistanceTo(to) / seconds;
        var look = Vector3.Transform(Vector3.UnitZ, _attitude) with { Y = 0 };
        var pivot = Vector3.UnitY * _how.Chest;
        var order = new FlightVelocity(default, look.LengthSquared() > 0.01f ? Vector3.Normalize(look) : -Site.Normal)
        {
            Attitude = _attitude, Pivot = pivot, Place = WallSense.Add(to, Vector3.Transform(pivot, _attitude)),
            MaxMetresPerSecond = Math.Max(_how.Sprint, 2 * _how.Push),
        };
        if (_air!.Grip(_seat, order)) _waiting = 0;
        else if ((_waiting += seconds) >= life.Stuck) Lost = true;
        host.Show(horse.Horse, _how.State(_clip));
        host.Bend(horse.Horse, _wall.Bend, HeatPoses.OverClimb(_wall.Along(_up), false), _wall.Quick, _wall.Slope);
    }

    private void Begin(Part next, WorldPosition at) => (_part, _clock, _from, _stuck, _aim, _stands, _pace, _lifted, _crossing, _lift) = (next, 0, at, 0, null, null, 0, 0, 0, new(at));

    // Join and leave on the gait's measured path. On the shelf it turns on its feet,
    // then takes the path over the lip in reverse with its head pointing downhill. The place under the lip can lie
    // right below the edge of the shelf, which holds its feet up: there it gets past as a tame one does.
    private void CrossEdge(double seconds, WorldPosition at)
    {
        var going = _part;
        if (going != Part.Down || !_lift.Behind(at, _how, seconds)) _clock += SaddleTick.Moved(seconds);
        var n = Site.Normal;
        var outward = WallRide.Rotation(Vector3.UnitY, n);
        var inward = WallRide.Rotation(Vector3.UnitY, -n);
        WorldPosition goal;
        Part next;
        double end;
        if (going is Part.Turn or Part.Rest)
        {
            end = life.Retry;
            next = going == Part.Rest ? Part.Turn : Part.Down;
            if (going == Part.Rest) Heat(Math.Max(life.Amber, 1 - (1 - life.Amber) * _clock / end));
            _attitude = going == Part.Rest ? inward : Quaternion.Slerp(inward, outward, (float)Math.Min(1, _clock / end));
            _clip = life.Cling;
            goal = _from;
        }
        else
        {
            var edge = going is Part.Over or Part.Down;
            var up = going is Part.ToWall or Part.Over;
            var curve = edge ? _how.Over : _how.Join;
            end = curve.End;
            var key = curve.At((float)(up ? _clock : end - _clock));
            var onRock = WallRide.Rotation(n, up ? Vector3.UnitY : -Vector3.UnitY);
            _attitude = Quaternion.Slerp(up ? inward : outward, onRock, key.Z / 90);
            _clip = edge ? "climb_over" : "climb_in";
            var dest = going switch
            {
                Part.Over => _den.Shelf,
                Part.Down => _den.Wall(0, Top, _how.Clearance),
                Part.ToWall => _den.Wall(0, life.Clear, _how.Clearance),
                _ => _off ? _den.Stone : _den.Pool,
            };
            var along = edge ? key.Y / curve.At(curve.End).Y : 1 - key.X / curve.At(0).X;
            var rise = edge ? 1 - key.X / curve.At(0).X : key.Y / curve.At(curve.End).Y;
            if (!up) (along, rise) = (1 - along, 1 - rise);
            var delta = WallSense.Delta(dest, _from);
            goal = _lift.Off(WallSense.Add(_from, new(delta.X * along, delta.Y * rise, delta.Z * along)), Vector3.Transform(Vector3.UnitY, _attitude));
            next = going switch
            {
                Part.ToWall => Part.Up,
                Part.Over => _retry ? Part.Rest : Part.Turn,
                Part.Down => Part.Seam,
                _ => Part.Bank,
            };
        }
        // On the shelf its chest is over the lip. With the feet further down than that it still hangs on the wall.
        // Rock behind the shelf can hold its thick body off, and it trembles there without ever standing still: at the end of its way it comes no nearer.
        var rests = _stuck >= _how.Ease || _clock >= end + _how.Ease;
        var arrived = _clock >= end && at.DistanceTo(goal) <= (rests ? _how.Length : life.Approach) && (going != Part.Over || goal.Y - at.Y < _how.Chest);
        // Rest, turn and start back down from where the feet came to rest.
        if (arrived && rests) goal = at;
        Order(at, goal, seconds);
        if (!arrived)
        {
            Lost |= (_crossing += seconds) >= end + life.Stuck;
            return;
        }
        if (next is Part.Rest or Part.Turn or Part.Bank) _wall.Leave();
        if (next == Part.Bank) _behind = new(Site.Foot, n);
        if (next == Part.Up) _wall.Enter(n, Vector3.UnitY);
        if (next == Part.Seam)
        {
            _retry = false;
            _still = 0;
            Heat(life.Amber);
            _wall.Enter(n, -Vector3.UnitY);
        }
        Begin(next, goal);
    }

    private WorldPosition Next(double seconds, WorldPosition at)
    {
        if (_off)
        {
            if (_up > life.Clear + Reach || _across > Reach)
                return Steer(Towards(0, life.Clear), life.Climb, seconds);
            Begin(Part.Level, at);
            return at;
        }
        if (_part is Part.Up or Part.Return)
        {
            if (Top - _up > Reach || _across > Reach)
                return Steer(Towards(0, Top), life.Climb, seconds);
            Begin(Part.Over, at);
            return at;
        }

        var move = _keys;
        if (bucking.Answered)
            move = _part == Part.Pool ? Towards(_den.Width, 0) : InSeam ? default : Towards(_den.Width, Middle);
        if (_part == Part.Seam && InSeam && move.Length() <= Reins.DeadZone)
        {
            if (_still == 0) _start = heat.Share;
            _still += seconds;
            Heat(Math.Max(life.Dim, _start - (_start - life.Dim) * _still / life.Hold));
            if (_still >= life.Hold) _part = Part.Pool;
            return Steer(default, life.Speed, seconds);
        }
        _still = 0;
        Heat(heat.Share + life.Warm * seconds * field.Rules.WildHard);
        if (heat.Share >= 1) { _retry = true; _part = Part.Return; return at; }
        if (_part == Part.Pool && _up <= life.Clear + Reach && _den.Width - _across <= life.Near)
        {
            Begin(Part.Level, at);
            return at;
        }
        return Steer(move, life.Speed, seconds);
    }

    private Vector2 Towards(double x, double y)
    {
        var aim = new Vector2((float)((x - _across) * Site.Side), (float)(y - _up));
        return aim.LengthSquared() > 0 ? Vector2.Normalize(aim) : default;
    }

    private WorldPosition Steer(Vector2 move, double speed, double seconds)
    {
        var step = _wall.Steer(move, seconds, speed) * (float)seconds;
        // Position orders take effect a step after the reading. Carry that one step
        // forward without letting the target run ahead through an obstruction.
        var here = new Vector2((float)_across, (float)_up);
        var reach = new Vector2((float)(speed * seconds));
        var from = _aim is { } aim ? Vector2.Clamp(aim, here - reach, here + reach) : here;
        var up = Math.Clamp(from.Y + step.Y, life.Clear, Top);
        var across = Math.Clamp(from.X + Site.Side * Vector3.Dot(step, Site.Right), 0, _den.Width);
        _aim = new((float)across, (float)up);
        return _den.Wall(across, up, _how.Clearance);
    }

    private void Heat(double share)
    {
        heat.Warm(share - heat.Share, "descent");
        heat.Glow(horse.Horse, field.Fire);
    }

    private bool Land()
    {
        if (!_air!.Drop(_seat)) return false;
        _air.Landed(_seat);
        (Up, Speed) = (false, 0);
        _wall.Leave();
        Halts();
        return true;
    }

    /// <summary>At the foot of the wall it stands as any other, with its tail still up the rock behind it.</summary>
    private void Halts()
    {
        host.HoldStill(horse.Horse);
        if (_behind is not { } wall || host.TransformOf(horse.Horse) is not { } body) return;
        host.Show(horse.Horse, Legs.Stand);
        host.Bend(horse.Horse, 0, HeatPoses.OverClimb(wall.Tail(_how, body, 0), false), 0);
    }

    public void Ends()
    {
        if (!Rides) return;
        var behind = _behind;
        (Rides, _behind) = (false, null);
        _wall.Leave();
        host.Bend(horse.Horse, 0, 0, 0);
        host.Tails.Stays(horse, behind);
        if (!Up) return;
        field.Hushes(rider, life.Stuck);
        if (!Land()) _air!.Landed(_seat);
    }
}
