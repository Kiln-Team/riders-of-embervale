// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What a dragon's flight is made of.</summary>
internal enum DragonPart { Circle, Tip, Dive, PullOut, Climb, Away, Fall, Crash, Lie }

/// <summary>What the flight of the next step looks like.</summary>
/// <param name="Bank">Degrees, the right wing down.</param>
/// <param name="Pitch">Degrees, the nose up.</param>
internal readonly record struct DragonOrder(Vector3 Velocity, Quaternion Attitude, float Bank, float Pitch)
{
    /// <summary>It lies on the ground, and its flight is over.</summary>
    internal bool Lies { get; init; }
    /// <summary>It lies there, dazed or killed where it lay, and is held as it lies: nobody takes off with it any more, but its flight isn't over, for the game would set it upright and turn it.</summary>
    internal bool Rests { get; init; }

    /// <summary>Where the game shall have it face. That is seen only while nobody steers it: in the few steps in which somebody sits down on it or gets off, and once its flight is over. Then the game turns it there by itself, and
    /// one that stands or lies still would turn to where its last small step led.</summary>
    internal Vector3 Faces => Velocity with { Y = 0 } is var way && way.Length() > Slow ? way : Vector3.Transform(Vector3.UnitZ, Attitude) with { Y = 0 };
    private const float Slow = 3;
}

/// <summary>The way of one dragon through the air. All places are metres from where its visit began, X right, Y up, Z ahead, and mean the point it turns about
/// (<see cref="DragonNumbers.Turns"/>). Plain numbers, nothing of the game: a copy of it can be flown ahead to see where it leads (<see cref="DragonAim"/>).</summary>
internal sealed class DragonWay(double height, double radius)
{
    /// <summary>So far above its lowest point one that flies off goes straight on, or a wing would touch the ground.</summary>
    private const float Straight = 16;

    private Vector3 _velocity, _ahead = Vector3.UnitZ, _target, _before;
    /// <summary>Degrees: how it leans, and how that changes; its way up; and its nose above that way.</summary>
    private float _bank, _rolls, _up, _nose = DragonFlight.NoseUp;
    private float _falls, _curve, _low = DragonNumbers.Low, _leaves = DragonFlight.Cruise;
    private double _in, _pulls;
    /// <summary>It flies towards the place it dives at; and it goes straight on, for that place is too near to turn to.</summary>
    private bool _aimed, _settled;
    /// <summary>No more fire comes out of its mouth: it may lean as it likes.</summary>
    private bool _free;
    /// <summary>It climbs from the ground it stood on, in the middle of its circle.</summary>
    private bool _fromGround;
    /// <summary>What it did when it was beaten, or struck the ground, more than its clip does there: degrees of nose and bank.</summary>
    private float _noseMore, _bankMore;
    /// <summary>When it struck the ground: metres a second along it, and how high the point it turns about was then, and when its crash began.</summary>
    private float _struckAt, _struckFrom, _struck;
    /// <summary>The ground there: metres up for each in X and in Z, and how much of each of its clips that makes.</summary>
    private Vector2 _rises;
    private (DragonGround Clip, float Share)[] _slides = [];
    private Quaternion _attitude = Quaternion.Identity;

    internal DragonPart Part { get; private set; } = DragonPart.Circle;
    /// <summary>The air below its feet when it had to pull up out of its dive before that was over; null when it flew it to the end.</summary>
    internal float? PulledUpAt { get; private set; }
    /// <summary>What it circles round, on the ground.</summary>
    internal Vector3 Middle { get; set; }
    internal double Height { get; set; } = height;
    internal double Radius { get; } = radius;
    /// <summary>How it strikes the ground: settled when its crash begins, and the same until its body is gone.</summary>
    internal DragonCrash Crashes { get; private set; } = DragonFlight.Steep;
    /// <summary>The way it looked when its crash began: everything about the ground it lies on is meant from there.</summary>
    internal Vector3 Struck { get; private set; } = Vector3.UnitZ;
    /// <summary>What the graph's numbers "turn" and "climb" are for that ground, from -1 to 1.</summary>
    internal Vector2 Ground { get; private set; }
    /// <summary>The height of the lowest point of its dive.</summary>
    internal float Lowest => _target.Y + _low;

    /// <summary>The way it flies, in degrees: 0 is along Z, 90 along X.</summary>
    internal double Yaw => Math.Atan2(_ahead.X, _ahead.Z) * 180 / Math.PI;

    internal DragonWay Copy() => (DragonWay)MemberwiseClone();

    /// <summary>Where it comes into the world: so far from the middle, in the direction asked for, flying round it.</summary>
    internal Vector3 Start(float yaw, double away, double high)
    {
        var side = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
        // Round it, and inwards already when it comes from further out.
        _ahead = Vector3.Normalize(Along(side) - side * Math.Clamp(DragonFlight.HomesFromOutside * (float)((away - Radius) / Radius), 0, 1.5f));
        _velocity = _ahead * DragonFlight.Cruise;
        return Middle + side * (float)away + Vector3.UnitY * (float)high;
    }

    /// <summary>It tips over and falls towards a place on the ground.</summary>
    /// <param name="falls">Degrees its way goes down, and <paramref name="curve"/> how many degrees a second it bends towards the place.</param>
    /// <param name="low">Its lowest point, over that place.</param>
    /// <param name="before">From that place to the one it falls towards: the higher it stays, the further ahead its fire comes down.</param>
    internal void Dive(Vector3 target, float falls, float curve, float low = DragonNumbers.Low, Vector3 before = default)
    {
        (_low, _before, _aimed, _settled, _free, PulledUpAt) = (low, before, false, false, false, null);
        Aim(target, falls, curve);
        Go(DragonPart.Tip);
    }

    /// <summary>The place has moved, or another angle leads there better.</summary>
    internal void Aim(Vector3 target, float falls, float curve) => (_target, _falls, _curve) = (target + _before, MathF.Min(falls, DragonFlight.Steepest - 1), curve);

    /// <summary>The last flame is down.</summary>
    internal void Free() => _free = true;

    /// <summary>It gives the dive up and comes out of it at once, not as low as with fire.</summary>
    internal void BreakOff(Vector3 at)
    {
        (_settled, _free) = (true, true);
        _low = MathF.Max(DragonNumbers.Low + DragonNumbers.LowerNot, at.Y - DragonFlight.Depth(_velocity.Length(), -_up * MathF.PI / 180, _bank) - 3 - _target.Y);
        if (Part != DragonPart.PullOut) Go(DragonPart.PullOut);
    }

    /// <summary>It flies away: up, round and round. Along the ground it would be out of everybody's sight in a second or two.</summary>
    internal void Leave(float speed)
    {
        _leaves = speed;
        if (Part != DragonPart.Away) Go(DragonPart.Away);
    }

    /// <summary>Somebody else flew it until now: it goes on just as it flies and hangs in the air.</summary>
    internal void Takes(Vector3 velocity, Quaternion attitude)
    {
        var (nose, flat) = (Vector3.Transform(Vector3.UnitZ, attitude), velocity with { Y = 0 });
        if (flat.Length() < 1) flat = nose with { Y = 0 };
        if (flat.Length() > 0.01f) _ahead = Vector3.Normalize(flat);
        _velocity = velocity.Length() > 1 ? velocity : _ahead;
        _up = MathF.Atan2(_velocity.Y, (_velocity with { Y = 0 }).Length()) * 180 / MathF.PI;
        // Its way as its body has it: how far its nose is over that, and then how it leans.
        var way = Vector3.Transform(Vector3.Normalize(_velocity), Quaternion.Conjugate(attitude));
        _nose = Math.Clamp(MathF.Atan2(-way.Y, way.Z) * 180 / MathF.PI, -40, 40);
        var level = Quaternion.Conjugate(Attitude(MathF.Atan2(_ahead.X, _ahead.Z), _up, 0)) * attitude * Quaternion.CreateFromAxisAngle(Vector3.UnitX, _nose * MathF.PI / 180);
        var right = Vector3.Transform(Vector3.UnitX, level);
        (_bank, _rolls, _attitude) = (MathF.Atan2(-right.Y, right.X) * 180 / MathF.PI, 0, attitude);
        (_free, Part) = (true, DragonPart.Circle);
    }

    /// <summary>The same from far below its circle: its wings carry it up there, steeply, as after a dive.</summary>
    internal void Rises(Vector3 velocity, Quaternion attitude)
    {
        Takes(velocity, attitude);
        Go(DragonPart.Climb);
        (_pulls, _fromGround) = (DragonFlight.BrakesFrom, true);
    }

    /// <summary>How far its feet are from somebody, along the ground: the game draws it or not by where they are, and they swing four metres outwards when it climbs.</summary>
    internal static double FeetOff(Vector3 at, Quaternion attitude, Vector3 from) => DragonPrey.Flat(at - Vector3.Transform(DragonNumbers.Turns, attitude) - from);

    /// <summary>It can't fly any more.</summary>
    internal void Drop()
    {
        if (Part is not (DragonPart.Fall or DragonPart.Lie)) Go(DragonPart.Fall);
    }

    /// <summary>It lies on the ground already, as after its fall.</summary>
    internal void Lie()
    {
        Crashes = DragonFlight.Steep;
        Go(DragonPart.Crash);
        (_in, _nose) = (Crashes.Clip.Seconds, 0);
        // As if it had come to lie like this by its crash, which turns it.
        Struck = Vector3.Transform(_ahead, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -Crashes.Turns * MathF.PI / 180));
        Meets(default);
    }

    /// <summary>Somebody has looked at the ground it crashes on. Until then that is level.</summary>
    /// <param name="rises">Metres up for each in X and in Z.</param>
    internal void Meets(Vector2 rises)
    {
        _rises = rises.Length() > DragonFlight.GroundMost ? Vector2.Normalize(rises) * DragonFlight.GroundMost : rises;
        Ground = new(-Slope(new(Struck.Z, 0, -Struck.X)), Slope(Struck));
        _slides = DragonTables.Mix(Crashes.Clip.Name, Ground.X, Ground.Y);

        float Slope(Vector3 way) => Math.Clamp((rises.X * way.X + rises.Y * way.Z) / DragonFlight.GroundAt1, -1, 1);
    }

    /// <summary>Seconds from the beginning of its crash until that part of it strikes the ground.</summary>
    internal double Strikes(string part) => _slides.Sum(s => s.Share * s.Clip.Strikes[part]);

    /// <summary>Something stopped its fall.</summary>
    internal void Land()
    {
        if (Part == DragonPart.Fall) Crash(null);
    }

    /// <summary>One step of <paramref name="seconds"/>.</summary>
    /// <param name="overGround">Metres of air below its feet, when known.</param>
    internal DragonOrder Step(float seconds, Vector3 at, float? overGround)
    {
        seconds = Math.Clamp(seconds, 0.001f, 0.1f);
        _in += seconds;
        if (Part is DragonPart.Tip or DragonPart.Dive or DragonPart.PullOut && overGround < DragonNumbers.AirAtLast)
        {
            PulledUpAt = overGround;
            Go(DragonPart.Climb);
        }
        if (Part == DragonPart.PullOut && _up >= 0) Go(DragonPart.Climb);
        if (Part == DragonPart.Tip && _in >= DragonFlight.TipsFor) Go(DragonPart.Dive);
        if (Part == DragonPart.Dive && at.Y - Lowest <= DragonFlight.Depth(_velocity.Length(), -_up * MathF.PI / 180, _bank)) Go(DragonPart.PullOut);
        if (Part == DragonPart.Climb && at.Y > Middle.Y + Height - 4) Go(DragonPart.Circle);
        if (Part == DragonPart.Fall && overGround is { } air && Reaches(air, seconds)) Crash(air);
        if (Part == DragonPart.Crash && _in >= Crashes.Clip.Seconds) Go(DragonPart.Lie);

        var flat = (at - Middle) with { Y = 0 };
        var away = flat.Length();
        var outward = away > 1 ? flat / away : Vector3.UnitZ;
        var speed = _velocity.Length();
        // Back onto the circle: along it, and the further off, the more towards it.
        var round = Vector3.Normalize(Along(outward) + outward * Math.Clamp((away > Radius ? DragonFlight.HomesFromOutside : DragonFlight.HomesFromInside) * ((float)Radius - away) / (float)Radius, -1.5f, 1.5f));
        switch (Part)
        {
            case DragonPart.Tip or DragonPart.Dive:
                Falls(seconds, at, speed);
                break;
            case DragonPart.PullOut or DragonPart.Climb:
                Pulls(seconds, at, speed, round, flat);
                break;
            case DragonPart.Away:
            {
                speed += Math.Clamp(_leaves - speed, -DragonFlight.CruiseGains * seconds, DragonFlight.FleesGains * seconds);
                var steep = (_leaves > DragonFlight.Cruise ? DragonFlight.FleesUp : DragonFlight.LeavesUp) * MathF.PI / 180;
                Flies(seconds, at.Y < Lowest + Straight ? Vector3.Normalize(_ahead + Vector3.UnitY) : round * MathF.Cos(steep) + Vector3.UnitY * MathF.Sin(steep), speed, DragonFlight.AwayTurns);
                break;
            }
            case DragonPart.Fall:
                Drops(seconds, away, outward);
                break;
            case DragonPart.Crash:
                Slides(seconds, overGround);
                break;
            case DragonPart.Lie:
                (_velocity, _up, _bank) = (default, 0, 0);
                break;
            default:
                speed += Math.Clamp(DragonFlight.Cruise - speed, -DragonFlight.CruiseGains * seconds, DragonFlight.CruiseGains * seconds);
                var up = overGround < DragonFlight.OverHills ? DragonFlight.CircleRises + 1 : Math.Clamp(((float)Height + Middle.Y - at.Y) * 0.3f, -DragonFlight.CircleSinks, DragonFlight.CircleRises);
                Flies(seconds, Vector3.Normalize(round * speed + Vector3.UnitY * up), speed, DragonFlight.CircleTurns);
                break;
        }
        return Now() with { Lies = Part == DragonPart.Lie };
    }

    /// <summary>It tips over, falls, and bends towards its prey.</summary>
    private void Falls(float seconds, Vector3 at, float speed)
    {
        var to = (_target - at) with { Y = 0 };
        var towards = to.Length() > 1 ? Vector3.Normalize(to) : _ahead;
        // What is right below it or behind it can't be turned to any more.
        _aimed |= Vector3.Dot(towards, _ahead) > 0.95f;
        _settled |= to.Length() < 15 || _aimed && Vector3.Dot(towards, _ahead) < 0.5f;
        var (down, bends) = (1f, _curve);
        if (Part == DragonPart.Tip)
        {
            var tip = DragonFlight.Tip(_in);
            speed += tip.Speed - DragonFlight.Tip(_in - seconds).Speed;
            down = tip.Down;
            bends = tip.Turn * float.Lerp(1, DragonFlight.TipTurns, DragonFlight.Soft((float)_in / DragonFlight.TipTurnsFrom))
                + bends * DragonFlight.Soft((float)(_in - DragonFlight.TipsFor + DragonFlight.BendsBefore) / DragonFlight.BendsIn);
        }
        else speed += DragonFlight.FallGains * seconds;
        // Not to a stop at once when it looks where it wants to.
        bends = MathF.Min(bends, 4 * Angle(_ahead, towards));
        var way = _settled ? _ahead : Towards(_ahead, towards, bends * seconds * MathF.PI / 180);
        var sink = _falls * down * MathF.PI / 180;
        Flies(seconds, way * MathF.Cos(sink) - Vector3.UnitY * MathF.Sin(sink), MathF.Min(speed, DragonFlight.Fastest), 100);
    }

    /// <summary>Its wings hold: out of the fall, and up again into its circle. How it leans carries it round.</summary>
    private void Pulls(float seconds, Vector3 at, float speed, Vector3 round, Vector3 flat)
    {
        _pulls += seconds;
        var (up, sinks) = (_up * MathF.PI / 180, Part == DragonPart.PullOut);
        // The height comes out of the speed first, then out of the wings.
        speed = speed < DragonFlight.Climbs && !sinks ? MathF.Min(speed + DragonFlight.CruiseGains * seconds, DragonFlight.Climbs)
            : _pulls < DragonFlight.BrakesFrom ? MathF.Min(speed + seconds, DragonFlight.Fastest)
            : MathF.Max(speed - (DragonFlight.Brakes + DragonFlight.Gravity * MathF.Max(MathF.Sin(up), 0)) * seconds, MathF.Min(speed, DragonFlight.Climbs));

        // As fast as its way has to bend up to sink no more just at its lowest point, and what its wings hold for that.
        var g = DragonFlight.G(_pulls);
        var needs = sinks ? speed * (1 - MathF.Cos(up)) / MathF.Max(at.Y - Lowest, 0.1f) : 0;
        var spare = MathF.Acos(Math.Clamp((speed * needs / DragonFlight.Gravity + MathF.Cos(up)) / g, 0, 1));
        var clear = MathF.Asin(Math.Clamp((at.Y - _target.Y - DragonFlight.WingClear) / (float)DragonNumbers.Wing, 0, 1));
        var most = sinks && !_free ? 0 : MathF.Min(MathF.Min(spare, clear) * 180 / MathF.PI, DragonFlight.LeansUp);
        // Back to the middle the shorter way round, and once that is ahead, onto its circle, which it leans into anyway.
        var soon = flat + (_velocity with { Y = 0 }) * DragonFlight.LooksAhead;
        var outside = soon.Length() > Radius && Vector3.Dot(flat, _ahead) > 0;
        var wanted = outside ? -Vector3.Normalize(soon) : round;
        var off = Angle(_ahead, wanted) * (Vector3.Cross(_ahead, wanted).Y < 0 ? -1 : 1);
        // From the ground it flies straight away from the middle, and either way round is as short: then the way it circles. When a millimetre decided that, it climbed all the way up against its circle every other
        // time, had to turn about up there, and was a hundred metres out before it had.
        if (_fromGround && off < -DragonFlight.EitherWay) off += 360;
        var carried = outside ? 0 : Math.Clamp(1 - MathF.Abs(off) / 60, 0, 1) * MathF.Atan(speed * speed * MathF.Cos(up) * MathF.Cos(up) / ((float)Radius * DragonFlight.Gravity)) * 180 / MathF.PI;
        Lean(seconds, Math.Clamp(carried + 1.5f * off, -most, most));

        var lean = _bank * MathF.PI / 180;
        var bends = (g * MathF.Max(MathF.Cos(lean), 0) - MathF.Cos(up)) * DragonFlight.Gravity / MathF.Max(speed, 10);
        if (sinks) bends = MathF.Max(MathF.Min(bends, needs), bends * 0.8f);
        else
        {
            // And it doesn't shoot over its circle.
            var steep = Math.Clamp(8 + DragonFlight.RoundsOff * ((float)Height + Middle.Y - 4 - at.Y), 8, DragonFlight.Rises);
            bends = Math.Clamp(3 * (steep - _up) * MathF.PI / 180, -DragonFlight.OverTop, MathF.Max(bends, 0));
        }
        var holds = Math.Clamp((speed * bends / DragonFlight.Gravity + MathF.Cos(up)) / MathF.Max(MathF.Cos(lean), 0.2f), 0, g);
        var turns = sinks && !_free ? 0 : holds * MathF.Sin(lean) * DragonFlight.Gravity / (speed * MathF.Max(MathF.Cos(up), 0.3f));
        up += bends * seconds;
        _ahead = Vector3.Normalize(Vector3.Transform(_ahead, Quaternion.CreateFromAxisAngle(Vector3.UnitY, turns * seconds)));
        _velocity = (_ahead * MathF.Cos(up) + Vector3.UnitY * MathF.Sin(up)) * speed;
        _up = up * 180 / MathF.PI;
        Nose(DragonFlight.Nose(_pulls), seconds);
    }

    /// <summary>Its way bends towards the one wanted, and it leans as that asks for: the wings pull it round, and hold it up.</summary>
    private void Flies(float seconds, Vector3 wanted, float speed, float turns)
    {
        var before = _velocity;
        _velocity = Towards(_velocity.LengthSquared() > 0.01f ? Vector3.Normalize(_velocity) : wanted, wanted, turns * seconds * MathF.PI / 180) * speed;
        var now = _velocity with { Y = 0 };
        if (now.LengthSquared() > 0.01f) _ahead = Vector3.Normalize(now);
        _up = MathF.Atan2(_velocity.Y, now.Length()) * 180 / MathF.PI;

        var pull = (_velocity - before) / seconds + Vector3.UnitY * DragonFlight.Gravity;
        var right = new Vector3(_ahead.Z, 0, -_ahead.X);
        var (side, over) = (Vector3.Dot(pull, right), Vector3.Dot(pull, Vector3.Cross(Vector3.Normalize(_velocity), right)));
        var most = Part is DragonPart.Tip or DragonPart.Dive ? DragonFlight.MostRoll : DragonFlight.MostBank;
        // Next to no weight on its wings: then nothing says how it leans, and it stays as it is.
        Lean(seconds, side * side + over * over < 1 ? _bank : Math.Clamp(MathF.Atan2(side, over) * 180 / MathF.PI, -most, most));
        Nose(Part is DragonPart.Tip or DragonPart.Dive ? DragonFlight.NoseFalling : DragonFlight.NoseUp, seconds);
    }

    /// <summary>It is limp, and falls round and round.</summary>
    private void Drops(float seconds, float away, Vector3 outward)
    {
        var limp = DragonFlight.Limp;
        var now = DragonTables.At(limp, _in);
        Hangs(now, (float)(_in / DragonFlight.LimpIn), seconds);
        // Round as in its clip, or towards the middle where it would come down where nobody sees it.
        var home = Math.Clamp(2 * Angle(_ahead, -outward) * (Vector3.Cross(_ahead, -outward).Y < 0 ? -1 : 1), -DragonFlight.FallTurns, DragonFlight.FallTurns);
        Turns(float.Lerp(now.Turn, home, DragonFlight.Soft((away - DragonFlight.FallTurnsFrom) / (DragonFlight.FallTurnsWholly - DragonFlight.FallTurnsFrom))), seconds);
        var (on, down) = ((_velocity with { Y = 0 }).Length(), -_velocity.Y);
        var sinks = _in < limp[^1].At ? -now.Speed * MathF.Sin(now.Up * MathF.PI / 180) : DragonFlight.FallsAt;
        down = down > DragonFlight.FallsAt ? MathF.Max(down - DragonFlight.FallBrakes * seconds, DragonFlight.FallsAt) : down < sinks ? MathF.Min(down + DragonFlight.Gravity * seconds, sinks) : down;
        on = MathF.Max(on - DragonFlight.FallBrakes * seconds, MathF.Min(on, Along(now)));
        _velocity = _ahead * on - Vector3.UnitY * down;
    }

    /// <summary>It has struck the ground: down onto it, level, and on over it to a stand. Its feet stay a little above it.</summary>
    private void Slides(float seconds, float? overGround)
    {
        var (way, at) = (Crashes.Way, (float)_in);
        var now = DragonTables.At(way, at);
        // Where it is comes from its attitude in the step before.
        var stood = Vector3.Transform(DragonNumbers.Turns, _attitude).Y;
        var high = overGround + stood;
        Hangs(now, at / DragonFlight.FlatIn, seconds);
        // It gets level faster than it comes down, from some attitudes: then its feet stay on the ground, and don't go through it.
        var (from, to) = (MathF.Max(High(at), stood), MathF.Max(High(at + seconds), Vector3.Transform(DragonNumbers.Turns, Attitude(0, _up, _bank)).Y));
        Turns(now.Turn, seconds);
        // How it slides depends on the ground: down a slope further, and to that side.
        var (on, aside) = (0f, 0f);
        foreach (var (clip, share) in _slides)
        {
            var one = DragonTables.At(clip.Way, at + seconds / 2);
            (on, aside) = (on + share * Along(one), aside + share * one.Right);
        }
        var most = Along(way[0]);
        var part = MathF.Min(_struckAt, most) / most;
        _velocity = _ahead * (on * part + MathF.Max(_struckAt - most - DragonFlight.GroundBrakes * at, 0)) + new Vector3(_ahead.Z, 0, -_ahead.X) * (aside * part);
        // Along the slope and as its clip needs it; and what is missing to that, bit by bit: the ground goes up and down under it.
        var sinks = _velocity.X * _rises.X + _velocity.Z * _rises.Y + (to - from) / seconds + 0.3f * (from - high ?? 0) / seconds;
        _velocity.Y = Math.Clamp(sinks, -DragonFlight.Fastest, 20);

        float High(float when)
        {
            const float lies = DragonNumbers.Hangs + DragonFlight.SlidesOver;
            // The low clip has its own fall in it, at 12 m/s: only what it is faster than that is left to do here, and nothing dips.
            var strikes = MathF.Min(_struckFrom, Crashes == DragonFlight.Low ? HangsLow : float.Lerp(lies, HangsAt, _struck));
            var falls = Crashes.Begins.Seconds;
            return when < falls ? float.Lerp(_struckFrom, strikes, when / falls) : float.Lerp(strikes, lies, DragonFlight.Soft((when - falls) / (DragonFlight.FlatIn - falls)));
        }
    }

    /// <summary>How the clip has it, and less and less how it was when that began. Nose and way are one here: it doesn't fly any more.</summary>
    private void Hangs(DragonPose now, float share, float seconds)
    {
        var left = 1 - DragonFlight.Soft(share);
        (_up, _bank, _rolls) = (now.Nose + _noseMore * left, now.Bank + _bankMore * left, 0);
        Nose(0, seconds);
    }

    private void Turns(float degrees, float seconds) =>
        _ahead = Vector3.Normalize(Vector3.Transform(_ahead, Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * seconds * MathF.PI / 180)));

    /// <summary>The point it turns about over the ground when it strikes as its clip has it, its neck and head below it.</summary>
    private static readonly float HangsAt = Over(DragonFlight.Steep.Begins.Metres, DragonFlight.Limp[^1]), HangsLow = Over(DragonFlight.LowOver, DragonFlight.Low.Way[0]);
    private static float Over(float feet, DragonPose now) => feet + Vector3.Transform(DragonNumbers.Turns, Attitude(0, now.Nose, now.Bank)).Y;
    /// <summary>How far it is from level to how its clip strikes, 0 to 1: one that is beaten low over the ground doesn't get there.</summary>
    private float Limpness => Math.Clamp(Pitch / DragonFlight.Limp[^1].Nose, 0, 1);

    private static float Along(DragonPose now) => now.Speed * MathF.Cos(now.Up * MathF.PI / 180);

    /// <summary>With its nose far down it comes out of the height; otherwise it was killed low and fast.</summary>
    private DragonCrash Which => Pitch > -DragonFlight.LowUnder ? DragonFlight.Low : DragonFlight.Steep;
    /// <summary>Degrees its nose is up: its way, and how far its nose is over that.</summary>
    private float Pitch => _up + _nose * MathF.Cos(_bank * MathF.PI / 180);

    /// <summary>Whether its crash begins: where it will be with this step counts, not where it is.</summary>
    private bool Reaches(float air, float seconds)
    {
        var (low, begins) = (Which == DragonFlight.Low, Which.Begins);
        return air + _velocity.Y * (seconds + begins.Seconds) <= begins.Metres * (low ? 1 : Limpness) || low && air + _velocity.Y * seconds <= DragonFlight.SlidesOver;
    }

    private void Crash(float? overGround)
    {
        Crashes = Which;
        var turns = Vector3.Transform(DragonNumbers.Turns, _attitude).Y;
        (_struckAt, _struck) = ((_velocity with { Y = 0 }).Length(), Limpness);
        _struckFrom = overGround + turns ?? HangsAt;
        Struck = _ahead;
        Meets(default);
        Go(DragonPart.Crash);
    }

    /// <summary>It rolls like a weight on a spring: no jerk, and never faster than its wings can.</summary>
    private void Lean(float seconds, float bank)
    {
        const float quick = 7;
        _rolls = Math.Clamp((_rolls + seconds * quick * quick * (bank - _bank)) / (1 + 2 * seconds * quick + seconds * seconds * quick * quick), -DragonFlight.Rolls, DragonFlight.Rolls);
        _bank += _rolls * seconds;
    }

    private void Nose(float wanted, float seconds) => _nose += Math.Clamp(wanted - _nose, -20 * seconds, 20 * seconds);

    private DragonOrder Now()
    {
        var up = Math.Clamp(_up, -DragonFlight.Steepest + 1, DragonFlight.Steepest - 1);
        _attitude = Attitude(MathF.Atan2(_ahead.X, _ahead.Z), up, _bank) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -_nose * MathF.PI / 180);
        return new(_velocity, _attitude, _bank, up + _nose * MathF.Cos(_bank * MathF.PI / 180));
    }

    private void Go(DragonPart part)
    {
        // Its wings are open already when it goes from the pull-out into the climb.
        if (part == DragonPart.PullOut || part == DragonPart.Climb && Part != DragonPart.PullOut) _pulls = 0;
        if (part is DragonPart.Fall or DragonPart.Crash && (part == DragonPart.Fall ? DragonFlight.Limp : Crashes.Way)[0] is var begins) (_noseMore, _bankMore) = (_up - begins.Nose, _bank - begins.Bank);
        (Part, _in, _fromGround) = (part, 0, false);
    }

    /// <summary>A body that looks along <paramref name="yaw"/> (radians from Z towards X), nose up by <paramref name="pitch"/> and the right wing down by
    /// <paramref name="bank"/> degrees.</summary>
    internal static Quaternion Attitude(float yaw, float pitch, float bank) =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -pitch * MathF.PI / 180)
        * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -bank * MathF.PI / 180);

    /// <summary>Degrees between two directions.</summary>
    private static float Angle(Vector3 from, Vector3 to) => MathF.Acos(Math.Clamp(Vector3.Dot(from, to), -1, 1)) * 180 / MathF.PI;

    private static Vector3 Along(Vector3 outward) => new(outward.Z, 0, -outward.X);

    private static Vector3 Towards(Vector3 from, Vector3 to, float most)
    {
        var angle = MathF.Acos(Math.Clamp(Vector3.Dot(from, to), -1, 1));
        if (angle <= most) return to;
        var axis = Vector3.Cross(from, to);
        if (axis.LengthSquared() < 1e-8f) axis = Vector3.UnitY;
        return Vector3.Normalize(Vector3.Transform(from, Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), most)));
    }
}
