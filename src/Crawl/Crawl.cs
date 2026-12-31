// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What its rider and its legs ask for in one step.</summary>
/// <param name="Pace">Metres a second its reins give it on level ground; below zero it steps back.</param>
/// <param name="Turn">Degrees it turns in this step, to its right.</param>
/// <param name="Rein">Which way its rider pulls: -1 to 1.</param>
/// <param name="Built">It may climb what players have built.</param>
/// <param name="Most">Metres a second it may have here (<see cref="CrawlAhead.Most"/>).</param>
internal readonly record struct CrawlStep(double Seconds, double Pace, double Turn, double Rein, bool Built, double Most = double.MaxValue);

/// <summary>What the ground is made of on a short line; null: nobody knows yet.</summary>
internal delegate WallHit? RockAt(WorldPosition from, WorldPosition to);

/// <summary>
/// How an animal with sticky feet gets over everything there is: level ground, a ledge, a wall, its lip and the roof over it. It knows one thing only, the way of a <see cref="RollingBall"/> under it, and lies along that as
/// <see cref="CrawlBody"/> lays it. Its rider steers it as on level ground: ahead is where its nose is, and it turns about its own up. Pure: the land comes in, places and bends go out.
/// </summary>
internal sealed class Crawl(CrawlNumbers how, IRollingLand land, RockAt rock)
{
    private readonly RollingBall _ball = new(land, how.Ball);
    private readonly RollingBall _feeler = new(land, how.Ball);
    private CrawlPose _to = new(how.Body.Tail.Count - 1);
    // The plane it goes in: ahead and up as its body lies on the ground, before the springs.
    private Vector3 _ahead, _up;
    private float _angle, _turned, _side;
    private int _steps;
    // What is drawn follows softly.
    private Quaternion _drawn;
    private Vector3 _spin, _off, _offs;
    private (double At, double Speed) _swing;
    private int _swings = 1;
    private readonly (double At, double Speed)[] _bends = new (double, double)[how.Body.Tail.Count + 2];
    private Vector3 _falls;
    // The most room it has had over it since it took hold.
    private float _room;
    // Metres it has gone since it felt its way, and in so many steps it does so even if it stays: somebody may build there.
    private float _went;
    private const int Again = 16;
    private float _never = float.MaxValue, _low = float.MaxValue, _asked, _stuck, _assist;
    private int _way;
    private bool _built, _swung;
    // Degrees a second it is turned.
    private double _leans;

    internal bool On { get; private set; }
    /// <summary>In the air: it has let go, or comes to what it will take hold of.</summary>
    internal bool Airborne { get; private set; }
    internal double AirFor { get; private set; }
    /// <summary>It has come down on what it may not touch, or hangs on nothing the game has loaded: from here on the game has it.</summary>
    internal bool Gone { get; private set; }
    /// <summary>Degrees its body leans from upright.</summary>
    internal double Tilt => Math.Acos(Math.Clamp(_up.Y, -1, 1)) * 180 / Math.PI;
    /// <summary>Where its feet's middle is, and how its body lies.</summary>
    internal WorldPosition Place { get; private set; }
    internal Quaternion Attitude => _drawn;
    internal Vector3 Up => Vector3.Transform(Vector3.UnitY, _drawn);
    internal Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, _drawn);
    /// <summary>0 on ground anything can walk on, 1 where its toes have to hold it.</summary>
    internal double Grip { get; private set; }
    /// <summary>Metres a second along the ground, as it really goes.</summary>
    internal double Speed { get; private set; }
    /// <summary>The share of the pace of its reins that is left to it here.</summary>
    internal double Share => 1 + (how.Slower(_wants) - 1) * Grip;
    private double _wants;
    /// <summary>Degrees each part bends by, over zero its nose up and its tail down: neck, chest, hips and its tail from the root to the tip.</summary>
    internal double Neck => _bends[0].At;
    internal double Chest => _bends[1].At;
    internal double Loins => _bends[2].At;
    internal double Tail(int part) => _bends[3 + part].At;
    /// <summary>Degrees its tail swings to its right.</summary>
    internal double Swing => _swing.At;
    internal int TailParts => how.Body.Tail.Count - 1;
    /// <summary>Nothing it is on or comes to needs it to crawl.</summary>
    internal bool Ordinary { get; private set; }
    /// <summary>All of it lies on ground its feet can stand on, whatever is before it.</summary>
    internal bool Settled => !Airborne && Tilt < how.Starts.Angle && !Rough(how.Body.Hind, how.Body.Fore, how.Starts);
    internal RollingBall Ball => _ball;
    internal Vector3 PlaneAhead => _ahead;
    internal Vector3 PlaneUp => _up;
    /// <summary>Radians a second its body comes round.</summary>
    internal double Spin => _spin.Length();
    internal Vector3 Velocity => Airborne ? _falls : (_ahead * MathF.Cos(_angle) + _up * MathF.Sin(_angle)) * (float)Speed;

    /// <summary>Begins where it stands or runs, or in the air.</summary>
    /// <param name="feet">Where its feet's middle is.</param>
    internal void Begins(WorldPosition feet, Quaternion attitude, Vector3 velocity, bool airborne)
    {
        var up = Vector3.Transform(Vector3.UnitY, attitude);
        (_ahead, _up, _drawn) = (Vector3.Transform(Vector3.UnitZ, attitude), up, attitude);
        (_spin, _off, _offs, _angle, _turned, _went, _steps, _side) = (default, default, default, 0, 0, 0, 0, 0);
        (_never, _low, _asked, _stuck, _assist, _way, Grip, AirFor, Ordinary) = (float.MaxValue, float.MaxValue, 0, 0, 0, 0, 0, 0, false);
        Array.Clear(_bends);
        (_swing, _to.Swing) = (default, 0);
        (Place, _falls, Airborne, On, Gone, _built) = (feet, velocity, airborne, true, false, false);
        Speed = Vector3.Dot(velocity, _ahead);
        var middle = Over(feet);
        if (airborne)
        {
            _ball.Starts(middle);
            return;
        }
        if (Stands(land, how.Ball, middle, up, _ahead) is not { } at)
        {
            (Airborne, _falls) = (true, velocity);
            _ball.Starts(middle);
            return;
        }
        Holds(at);
        // As it stood: the game has its feet a little over what a ball finds.
        _off = WallSense.Delta(Place, Target());
    }

    internal void Ends() => On = false;

    /// <summary>It springs off: up from what it is on, and on the way it goes. On level ground that is a jump.</summary>
    internal void Springs(double push, double up)
    {
        if (Airborne) return;
        var outward = _up with { Y = 0 };
        var speed = (float)(Speed * (1 - 0.4 * Grip));
        _falls = outward * (float)push + _ahead * speed + Vector3.UnitY * (float)up;
        (Airborne, AirFor) = (true, 0);
        _ball.Starts(_ball.Middle);
    }

    internal void LetsGo() => Springs(1.2, 0);

    private WorldPosition Over(WorldPosition feet) => WallSense.Add(feet, _up * (how.Ball + 0.1f));

    /// <summary>Where a ball lies that is put down where its feet are. One that has come right up to a wall has its feet nearer to that than a ball fits: then a little behind them.</summary>
    internal static WorldPosition? Stands(IRollingLand land, float ball, WorldPosition middle, Vector3 up, Vector3 ahead)
    {
        foreach (var back in stackalloc[] { 0f, 0.4f, 0.8f })
            foreach (var by in stackalloc[] { 0.15f, 0.45f, 0.9f })
            {
                var from = WallSense.Add(middle, up * by - ahead * back);
                var down = land.Roll(from, up * -(by + 0.6f), ball);
                if (down is not { Known: true, Inside: false }) continue;
                return down.Hit ? WallSense.Add(from, up * (0.004f - down.Metres)) : null;
            }
        return null;
    }

    /// <summary>It has hold here: feels its way to both sides and lies down on it, with what is drawn where it was.</summary>
    private void Holds(WorldPosition middle)
    {
        _ball.Starts(middle);
        _ball.Feel(_ahead, _up, 0, how.LooksAhead, false);
        _ball.Feel(_ahead, _up, 0, how.LooksBehind, true);
        _ball.Seen(_ahead, _up, 0);
        _angle = _ball.At(0.05f).Angle;
        _room = 0;
        (Airborne, AirFor, _never, _low) = (false, 0, float.MaxValue, float.MaxValue);
        Lies();
    }

    private WorldPosition Target() => WallSense.Add(_ball.Middle, _ahead * _to.Place.X + _up * _to.Place.Y);

    /// <summary>Lays its body along the way, and turns the plane with it.</summary>
    private void Lies()
    {
        CrawlBody.Lies(how.Body, _ball, ref _to);
        var (sin, cos) = MathF.SinCos(_to.Pitch);
        var place = _to.Place;
        (_ahead, _up) = (Vector3.Normalize(_ahead * cos + _up * sin), Vector3.Normalize(_up * cos - _ahead * sin));
        _to.Place = CrawlBody.Turned(place, -_to.Pitch);
        _angle -= _to.Pitch;
        _ball.Seen(_ahead, _up, _angle);
    }

    internal void Step(in CrawlStep step)
    {
        var dt = (float)Math.Clamp(step.Seconds, 0, 0.1);
        if (!On || dt <= 0) return;
        _steps++;
        _built = step.Built;
        if (Airborne) Flies(dt);
        else Goes(step, dt);
        if (!Airborne) Follows(dt);
    }

    private void Goes(in CrawlStep step, float dt)
    {
        _wants = Math.Abs(step.Pace);
        var turn = (float)step.Turn + _assist * dt;
        _leans += (turn / dt - _leans) * (1 - Math.Exp(-dt / 0.3));
        if (turn != 0) Turns(turn);
        // The way ahead is felt anew every other step, and at once when it has turned by more than a little. While it stays where it is that is the same way every time.
        var other = _went > 0.01f || _turned != 0 || _steps % Again == 0;
        if (Math.Abs(_turned) > 3 || other && (_steps % 2 == 0 || _ball.Way[^1].S < how.LooksAhead - 1))
        {
            _ball.Feel(_ahead, _up, _angle, how.LooksAhead, false);
            if (Math.Abs(_side) > 12 || _ball.Way[0].S > -how.LooksBehind + 1)
            {
                _ball.Feel(_ahead, _up, _angle, how.LooksBehind, true);
                _side = 0;
            }
            _ball.Seen(_ahead, _up, _angle);
            (_turned, _went) = (0, 0);
            _room = Math.Max(_room, CrawlBody.Room(how.Body, _ball, land, _ahead, _up, 0, how.Fits));
            _low = Low(_ball, _ahead, _up, how.LooksAhead - how.Body.Fore);
        }
        Stuff(step.Built);
        var pace = Math.Min(step.Pace * Share, step.Most);
        var free = pace > 0 ? Free() : float.MaxValue;
        // It brakes before what it can't get over, as any animal does.
        if (pace > 0) pace = Math.Min(pace, Math.Sqrt(2 * how.Brakes * Math.Max(0, free)));
        Along(step, pace, dt);
        var was = _ball.Middle;
        var target = Target();
        var gone = _ball.Moves((float)pace * dt);
        (_never, _low) = (_never - gone * Math.Sign(pace), _low - gone * Math.Sign(pace));
        Speed = gone / dt * Math.Sign(pace);
        _went += gone;
        _ball.Seen(_ahead, _up, _angle);
        _angle = _ball.At(pace < 0 ? -0.02f : 0.02f).Angle;
        if (!Settles())
        {
            (Airborne, AirFor) = (true, 0);
            _falls = Vector3.Normalize(WallSense.Delta(_ball.Middle, was) + _ahead * 1e-4f) * (float)Speed;
            _ball.Starts(_ball.Middle);
            return;
        }
        _ball.Trims(how.LooksBehind + 0.4f);
        Lies();
        Rolls(dt);
        // What is drawn goes on with its way: only what the way itself does all at once is left to the springs.
        var goes = WallSense.Delta(_ball.Middle, was);
        _off -= WallSense.Delta(Target(), target) - goes;
        var tilt = (float)Tilt;
        var grip = Smooth((tilt - how.Grips.From) / (how.Grips.Full - how.Grips.From));
        Grip += (grip - Grip) * (1 - Math.Exp(-dt / 0.1));
        Ordinary = !Rough(-how.LooksBehind, how.LooksAhead, how.Ends) && tilt < how.Ends.Angle;
    }

    private void Turns(float degrees)
    {
        var q = Quaternion.CreateFromAxisAngle(_up, degrees * MathF.PI / 180);
        _ahead = Vector3.Normalize(Vector3.Transform(_ahead, q));
        _drawn = Quaternion.Normalize(q * _drawn);
        _turned += degrees;
        _side += degrees;
        // Where it may not go lies somewhere else now.
        if (Math.Abs(degrees) > 3) _never = float.MaxValue;
        _ball.Seen(_ahead, _up, _angle);
    }

    /// <summary>One look a step at what the ground is made of, a little ahead of its feet.</summary>
    private void Stuff(bool built)
    {
        var p = _ball.At(how.Body.Fore + 0.35f + 0.5f * (_steps % 3));
        var (sin, cos) = MathF.SinCos(p.Angle);
        var normal = _up * cos - _ahead * sin;
        var at = WallSense.Add(_ball.Middle, _ahead * p.At.X + _up * p.At.Y);
        if (rock(at, WallSense.Add(at, normal * -(how.Ball + 0.35f))) is not { } hit) return;
        if (how.Holds(hit, built || normal.Y > how.WalksOn)) return;
        _never = Math.Min(_never, p.S - 0.2f);
    }

    /// <summary>Metres it can still go ahead before something stops it: no way at all, what it may not touch, or a gap too low for it and its rider. A roof with room enough under it is a way like any other: where it stopped at one, it stood before every hollow.</summary>
    private float Free() => Math.Min(Math.Min(_ball.AheadEnds == WayEnd.None ? float.MaxValue : _ball.Way[^1].S, _never) - how.Body.Fore, _low);

    /// <summary>Metres it can go until there isn't room enough over it. Where there isn't already, however it got there, it may go wherever that doesn't become less.</summary>
    private float Low(RollingBall ball, Vector3 ahead, Vector3 up, float reach)
    {
        // It stops a hand before that: right at it the next step would already be under it.
        const float Every = 0.4f, About = 0.1f, Before = 0.1f;
        var least = Math.Min(_room - About, Room(0));
        for (var s = Every; s <= reach; s += Every)
        {
            if (Room(s) >= least) continue;
            var (free, low) = (s - Every, s);
            for (var i = 0; i < 3; i++)
            {
                var mid = (free + low) / 2;
                if (Room(mid) >= least) free = mid;
                else low = mid;
            }
            return Math.Max(0, free - Before);
        }
        return float.MaxValue;

        float Room(float s) => CrawlBody.Room(how.Body, ball, land, ahead, up, s, how.Fits);
    }

    /// <summary>Where the way ahead is shut and its rider rides on, it goes along to the side it leans to. Straight at it it stands.</summary>
    private void Along(in CrawlStep step, double pace, float dt)
    {
        if (step.Pace < 0.5 || pace > 0.3 * step.Pace * Share)
        {
            _stuck = Math.Max(0, _stuck - 2 * dt);
            if (_stuck == 0) (_assist, _way) = (0, 0);
            return;
        }
        if ((_stuck = Math.Min(_stuck + dt, 0.4f)) < 0.12f || _steps % 3 != 0) return;
        if (Math.Abs(step.Rein) > Reins.AsidePush)
        {
            _assist = 0;
            return;
        }
        foreach (var angle in stackalloc[] { 35f, 70f })
        {
            var (right, left) = (Reaches(angle), Reaches(-angle));
            const float Enough = 1.2f;
            if (Math.Max(right, left) < Enough) continue;
            // Both are free: round something narrow it goes the nearer way, along something wide it doesn't choose for its rider.
            if (_way == 0) _way = right >= Enough && left >= Enough ? angle > 40 ? 0 : right >= left ? 1 : -1 : right >= Enough ? 1 : -1;
            _assist = _way * how.Assists;
            return;
        }
        _assist = 0;

        float Reaches(float degrees)
        {
            var ahead = Vector3.Transform(_ahead, Quaternion.CreateFromAxisAngle(_up, degrees * MathF.PI / 180));
            _feeler.Starts(_ball.Middle);
            _feeler.Feel(ahead, _up, 0, 1.6f, false);
            _feeler.Seen(ahead, _up, 0);
            return Math.Min(_feeler.Way[^1].S, Low(_feeler, ahead, _up, 0.8f));
        }
    }

    /// <summary>The ball touches the ground under it. False: there is none any more.</summary>
    private bool Settles()
    {
        var (sin, cos) = MathF.SinCos(_angle);
        var up = _up * cos - _ahead * sin;
        foreach (var by in stackalloc[] { 0.06f, 0.25f, 0.6f })
        {
            var from = WallSense.Add(_ball.Middle, up * by);
            var down = land.Roll(from, up * -(by + 0.3f), how.Ball);
            if (!down.Known) return true;
            if (down.Inside) continue;
            if (!down.Hit) return false;
            _ball.Settles(WallSense.Add(from, up * (0.004f - down.Metres)));
            return true;
        }
        return true;
    }

    /// <summary>Two looks a step down at the ground beside it: its body lies as level across its way as that is.</summary>
    private void Rolls(float dt)
    {
        var right = Vector3.Cross(_up, _ahead);
        var along = _steps % 2 == 0 ? 0.55f : -0.65f;
        var under = _ball.At(along).At;
        var from = WallSense.Add(_ball.Middle, _ahead * under.X + _up * (under.Y - how.Ball + 0.6f));
        var (a, b) = (Side(1), Side(-1));
        var roll = MathF.Atan2(a - b, 2 * how.Aside);
        roll *= 1 - MathF.Exp(-dt / 0.12f);
        var q = Quaternion.CreateFromAxisAngle(_ahead, roll);
        _up = Vector3.Normalize(Vector3.Transform(_up, q));

        float Side(int side)
        {
            var down = land.Roll(WallSense.Add(from, right * (side * how.Aside)), _up * -1.2f, 0);
            return !down.Known ? 0 : down.Inside ? 0.45f : down.Hit ? 0.6f - down.Metres : -0.12f;
        }
    }

    /// <summary>Is there a piece of the way that nothing could walk on: steep, and higher or lower than a step?</summary>
    internal bool Rough(float from, float to, in (float Angle, float Height) most) => Rough(_ball, _ahead, _up, from, to, most);

    internal static bool Rough(RollingBall ball, Vector3 ahead, Vector3 up, float from, float to, in (float Angle, float Height) most)
    {
        var steep = MathF.Sin(most.Angle * MathF.PI / 180);
        var rises = 0f;
        for (var i = 1; i < ball.Way.Count; i++)
        {
            var (a, b) = (ball.Way[i - 1], ball.Way[i]);
            if (b.S < from || a.S > to) continue;
            var (sin, cos) = MathF.SinCos(b.Angle);
            var climb = ahead.Y * cos + up.Y * sin;
            if (Math.Abs(climb) < steep) rises = 0;
            else if (Math.Abs(rises = rises * climb < 0 ? climb * (b.S - a.S) : rises + climb * (b.S - a.S)) > most.Height) return true;
        }
        return false;
    }

    // -------------------------------------------------------------------------------------------------------- the springs

    /// <summary>A body has weight: it comes into a new lie quickly and settles in it, and its parts follow one after the other.</summary>
    private void Follows(float dt)
    {
        const int Parts = 3;
        var to = WallRide.Rotation(_up, _ahead);
        var h = dt / Parts;
        var most = (float)(Math.Max(how.SwingsMost.Degrees, how.SwingsMost.Faster * Math.Abs(Speed)) * Math.PI / 180);
        for (var i = 0; i < Parts; i++)
        {
            var d = to * Quaternion.Inverse(_drawn);
            if (d.W < 0) d = Quaternion.Negate(d);
            var axis = new Vector3(d.X, d.Y, d.Z);
            var length = axis.Length();
            var gap = length < 1e-6f ? default : axis / length * (2 * MathF.Atan2(length, d.W));
            _spin += (gap * (how.Spring * how.Spring) - _spin * (2 * how.Damped * how.Spring)) * h;
            // Over a sharp edge both rows of feet change sides almost at once: its rider would be thrown round with it.
            if (_spin.LengthSquared() > most * most) _spin *= most / _spin.Length();
            var by = _spin * h;
            if (by.LengthSquared() > 1e-14f) _drawn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(by), by.Length()) * _drawn);
            _offs += (_off * -(how.Spring * how.Spring) - _offs * (2 * how.Damped * how.Spring)) * h;
            _off += _offs * h;
        }
        Place = WallSense.Add(Target(), _off);
        Bends(dt, 0, _to.Neck);
        Bends(dt, 1, _to.Chest);
        Bends(dt, 2, _to.Loins);
        for (var i = 0; i < TailParts; i++) Bends(dt, 3 + i, _to.Tail[i]);
        // Headfirst down its tail would be right before its rider's eyes, over the lip and at the foot: it swings round to a side along the rock, to the one it turns to or to the other one than last time.
        var stands = CrawlBody.Falls(how.Body, _ball, _ahead.Y, _up.Y);
        if (stands > 0 && Math.Abs(_swing.At) < 4) _swings = Math.Abs(_leans) > 15 ? Math.Sign(_leans) : _swung ? -_swings : _swings;
        _swung = stands <= 0 && Math.Abs(_swing.At) < 4;
        Swings(dt, _swings * stands * how.Body.Swings.Most);
    }

    private void Swings(float dt, double to)
    {
        (_swing.At, _swing.Speed) = Handling.Ease(_swing.At, to, _swing.Speed, how.Body.Swings.In * Math.Clamp(how.Hastens / Math.Max(0.1, Math.Abs(Speed)), 0.5, 1), dt);
        _to.Swing = (float)(_swing.At * Math.PI / 180);
    }

    private void Bends(float dt, int part, float to)
    {
        ref var bend = ref _bends[part];
        (bend.At, bend.Speed) = Handling.Ease(bend.At, to * 180 / Math.PI, bend.Speed, how.Eases[Math.Min(part, how.Eases.Count - 1)] * Math.Clamp(how.Hastens / Math.Max(0.1, Math.Abs(Speed)), 0.35, 1), dt);
    }

    // ----------------------------------------------------------------------------------------------------------- the air

    private void Flies(float dt)
    {
        AirFor += dt;
        _falls.Y = Math.Max(_falls.Y - how.Falls * dt, -30);
        var way = _falls * dt;
        var length = way.Length();
        var from = _ball.Middle;
        Grip *= Math.Exp(-dt / 0.15);
        Speed = Vector3.Dot(_falls, _ahead);
        var free = length < 1e-5f ? new Rolled(true, false, false, 0) : land.Roll(from, way, how.Ball);
        if (!free.Known) return;
        // In the first moment it is still at what it leaves.
        if (free.Hit && (AirFor > 0.12 || Vector3.Dot(way, _up) < 0))
        {
            var at = free.Inside ? from : WallSense.Add(from, way * (free.Metres / length));
            if (Leans(at) is { } normal && normal.Y > how.LeansOut)
            {
                if (rock(at, WallSense.Add(at, normal * -(how.Ball + 0.35f))) is { } hit && !how.Holds(hit, _built || normal.Y > how.WalksOn)) Gone = true;
                else Catches(at, normal);
                return;
            }
        }
        _ball.Starts(WallSense.Add(from, way));
        // It comes upright, and looks where it goes.
        var ahead = WallRide.Tangent(_ahead.Y > 0.7f ? -_up : _ahead.Y < -0.7f ? _up : _ahead, Vector3.UnitY);
        var to = WallRide.Rotation(Vector3.UnitY, ahead);
        _drawn = Quaternion.Slerp(_drawn, to, 1 - MathF.Exp(-dt / 0.16f));
        (_up, _ahead) = (Vector3.Transform(Vector3.UnitY, _drawn), Vector3.Transform(Vector3.UnitZ, _drawn));
        Place = WallSense.Add(Place, way);
        _off *= MathF.Exp(-dt / 0.2f);
        for (var i = 0; i < _bends.Length; i++) Bends(dt, i, i == 0 ? 0.1f : i > 2 ? -0.12f : 0);
        Swings(dt, 0);
    }

    private void Catches(WorldPosition at, Vector3 normal)
    {
        var (place, drawn) = (Place, _drawn);
        var ahead = _ahead - normal * Vector3.Dot(_ahead, normal);
        // Head on into a wall it goes on up.
        ahead += (Vector3.UnitY - normal * normal.Y) * (1 - ahead.Length());
        _up = normal;
        _ahead = WallRide.Tangent(ahead, normal);
        Speed = Math.Max(0, Vector3.Dot(_falls, _ahead));
        Holds(at);
        (_drawn, _spin) = (drawn, default);
        _off = WallSense.Delta(place, Target());
        _offs = _falls - (_ahead * MathF.Cos(_angle) + _up * MathF.Sin(_angle)) * (float)Speed;
        if (_offs.Length() is > 5 and var hard) _offs *= 5 / hard;
    }

    /// <summary>Which way is out of the land at a place where a ball touches it.</summary>
    private Vector3? Leans(WorldPosition at)
    {
        const float Reach = 0.25f;
        var sum = Vector3.Zero;
        at = WallSense.Add(at, Vector3.Normalize(_falls) * -0.02f);
        for (var i = 0; i < 26; i++)
        {
            var k = i < 13 ? i : i + 1;
            var way = Vector3.Normalize(new Vector3(k % 3 - 1, k / 3 % 3 - 1, k / 9 - 1));
            var free = land.Roll(at, way * Reach, how.Ball);
            if (free.Known) sum += way * (free.Hit ? free.Metres / Reach : 1);
        }
        return sum.LengthSquared() > 1e-4f ? Vector3.Normalize(sum) : null;
    }

    private static double Smooth(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }
}
