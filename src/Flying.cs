// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What a rider asks for in the air, whatever keys they have for it (<see cref="AirReins"/>).</summary>
/// <param name="Forward">-1 to 1.</param>
/// <param name="Side">-1 to the left, 1 to the right.</param>
/// <param name="Beats">Jump went down in this step.</param>
/// <param name="Beating">It is held.</param>
/// <param name="Rolls">-1 or 1: a barrel roll to that side.</param>
/// <param name="Yaw">Where the camera looks, in degrees; null while nobody knows.</param>
/// <param name="Pitch">How far up it looks.</param>
internal readonly record struct AirWish(double Forward, double Side, bool Sprint, bool Beats, bool Beating, int Rolls, double? Yaw, double Pitch)
{
    /// <summary>Sprint and forward.</summary>
    internal bool Surges => Sprint && Forward > Reins.BackPull;
    /// <summary>Sprint and back.</summary>
    internal bool Hovers => Sprint && Forward < -Reins.BackPull;
    /// <summary>Back alone.</summary>
    internal bool ReinsIn => !Sprint && Forward < -Reins.BackPull;
}

/// <summary>One step of a flight.</summary>
/// <param name="Breath">It has the breath to work its wings (<see cref="HorseWind"/>).</param>
/// <param name="Lands">Its rider has called for a landing: it comes down on the spot.</param>
/// <param name="Bar">The share of its breath that is left.</param>
internal readonly record struct AirStep(double Seconds, AirWish Wish, bool Breath, bool Lands = false, double Bar = 1);

/// <summary>What a step in the air costs and gives, in the horse's own coin.</summary>
/// <param name="Strains">Seconds of a gallop.</param>
/// <param name="Rests">Seconds of rest.</param>
/// <param name="Works">Its wings work: a tired one is heard.</param>
internal readonly record struct AirEffort(double Strains, double Rests, bool Works)
{
    public static AirEffort operator +(AirEffort a, AirEffort b) => new(a.Strains + b.Strains, a.Rests + b.Rests, a.Works || b.Works);
}

/// <summary>
/// How an animal flies: what its rider asks for goes in, a velocity comes out. Speed is what it lives on. A dive builds it, a climb trades it for height,
/// and in level flight it lasts. Every change is eased here, because the game gives the body each velocity in the same step. It knows nothing of the
/// game, of clips or of a bar on the screen. A long step is taken in small ones, so that a slow server flies the same way.
/// </summary>
/// <param name="how">The numbers of the animal that flies (parts.flies.wings).</param>
/// <param name="own">This horse's own numbers; null for an average one.</param>
internal sealed class Flying(Wings how, HorseNumbers? own = null)
{
    private Wings _how = how.Of(own);
    private HorseNumbers _own = own ?? HorseNumbers.Average;
    internal Wings How => _how;

    /// <summary>Keep the flight in progress. Recompute limits from the original wings, never from last step's factors.</summary>
    internal void Refresh(in HorseNumbers numbers)
    {
        if (_own.Air != numbers.Air) _how = how.Of(numbers, _how);
        _own = numbers;
    }

    private const double Most = 1 / 60.0;
    /// <summary>Seconds after which a beat is long over.</summary>
    private const double Over = 9;

    private double _push, _nose, _turnRate, _beat, _beatWait, _since = Over, _pressed, _gives, _rollWait, _rolled = double.PositiveInfinity, _lent, _powering, _power, _works, _airs, _deep, _fed, _rested, _boost, _idle, _stroke = Over, _strokeWait, _bar = 1;
    private int _side;
    private bool _asked;

    /// <summary>What it costs and gives back.</summary>
    internal AirToll Toll { get; set; } = how.Normal;
    /// <summary>Metres per second along its way.</summary>
    internal double Speed { get; private set; }
    /// <summary>How steeply it goes, in degrees: up is above zero.</summary>
    internal double Path { get; private set; }
    /// <summary>How fast that changes, in degrees a second.</summary>
    internal double PathRate => _nose;
    internal double Heading { get; private set; }
    /// <summary>Degrees it turns each second, to the right.</summary>
    internal double Turn { get; private set; }
    /// <summary>What it will turn in a moment: the body leans for the turn it goes into, never after it.</summary>
    internal double TurnAsked { get; private set; }
    /// <summary>Metres per second up from the beats of its wings, over the way it goes.</summary>
    internal double Lift { get; private set; }
    /// <summary>Metres per second it sinks because it is too slow to be carried.</summary>
    internal double Fall { get; private set; }
    /// <summary>Degrees round its long axis in a barrel roll, to the right: 0 to 360 and 0 again.</summary>
    internal double Roll { get; private set; }
    /// <summary>A roll that began goes on to its end, whatever its rider asks for.</summary>
    internal bool Rolls => _rolled < _how.RollSeconds;
    /// <summary>The side of the last one: 1 is right.</summary>
    internal int RollSide => _side;
    /// <summary>Why none began in this step though its rider asked for one.</summary>
    internal string? NoRoll { get; private set; }
    /// <summary>The wings work for speed.</summary>
    internal bool Powers { get; private set; }
    /// <summary>Sprint and forward carry it: more than the power it climbs out with.</summary>
    internal bool Boosts { get; private set; }
    /// <summary>In this step that began.</summary>
    internal bool BoostBegan { get; private set; }
    /// <summary>Seconds from now on after which the first stroke of a boost would press hardest: the push comes with the stroke that is seen.</summary>
    internal double StrokeIn { get; set; } = how.FirstStrokeIn;
    /// <summary>It stands in the air, or brakes to.</summary>
    internal bool Hovers { get; private set; }
    /// <summary>Its rider reins it in, and it still gets slower for it.</summary>
    internal bool Brakes { get; private set; }
    /// <summary>In this step a beat, or a roll, began.</summary>
    internal bool Beat { get; private set; }
    internal bool RollBegan { get; private set; }
    /// <summary>The way its rider wants, in degrees, as far as it can fly it.</summary>
    internal double Wants { get; private set; }
    /// <summary>Metres per second, in the world: what it goes by in this step.</summary>
    internal Vector3 Velocity { get; private set; }
    internal double Up => Speed * Math.Sin(Radians(Path)) + Lift - Fall;
    /// <summary>Metres per second at which its own legs take over from its wings: its gallop.</summary>
    internal double RunsOffTo => _how.TouchDownTo * _own.Speed;
    internal double Level => Speed * Math.Cos(Radians(Path));

    /// <summary>Leaves the ground, or takes a flight over as it goes.</summary>
    /// <param name="up">Metres per second it goes up already.</param>
    /// <param name="climbsOut">Seconds it climbs on what the take-off paid for.</param>
    /// <param name="leaps">Its wings press once on the way, as out of a leap, and that is worth so many metres.</param>
    /// <param name="later">Seconds that they press later than in a beat (<see cref="AirLooks.Later"/>); null: as out of a leap.</param>
    internal void Take(double heading, double speed, double up, double climbsOut, double leaps = 0, double? later = null)
    {
        (Heading, Speed, Path) = (heading, Math.Clamp(Finite(speed), 0, _how.Fastest), 0);
        (Lift, _beat, Fall) = (Math.Max(0, up), Math.Max(0, up), Math.Max(0, -up));
        (Turn, _turnRate, TurnAsked, _push, _nose) = (0, 0, 0, 0, 0);
        (_since, _pressed, _gives) = leaps > 0 ? (-(later ?? _how.LeapPresses), 0, leaps) : (Over, 1, 0);
        // What the take-off paid for carries it at once.
        (_powering, _power, _works, _deep, _rested) = climbsOut > 0 ? (1, 1, 0, 0, 0) : (0, 0, 0, 0, 0);
        // A Jump that is still held from the take-off begins to beat once that is over.
        (_beatWait, _rollWait, _rolled, _side, _asked) = (climbsOut, 0, double.PositiveInfinity, 0, false);
        (_lent, Roll, Wants) = (climbsOut, 0, 0);
        (Powers, Hovers, Brakes, Beat, RollBegan) = (false, false, false, false, false);
        (Boosts, BoostBegan, _boost, _idle, _stroke, _strokeWait, _fed) = (false, false, 0, Over, Over, 0, 0);
        Velocity = Way();
    }

    /// <summary>With the wings folded the animal sets its own course. Gravity, drag and the waits on the rider's other keys still count.</summary>
    /// <param name="slows">It brakes to this speed; null: its speed is what the dive makes of it.</param>
    internal void Sweep(double heading, double path, double dt, double? slows = null)
    {
        var (beat, roll, stroke, push) = (_beatWait, _rollWait, _strokeWait, _push);
        Take(heading, slows ?? Speed, 0, 0);
        (_beatWait, _rollWait, _strokeWait) = (Math.Max(0, beat - dt), Math.Max(0, roll - dt), Math.Max(0, stroke - dt));
        Path = Wants = path;
        if (slows is null)
        {
            _push = push;
            SetSpeed(default, false, false, dt);
            Fall = 0;
        }
        Velocity = Way();
    }

    /// <summary>Another one that flies on from here just as this one would: whoever wants to know where that leads asks it.</summary>
    internal Flying Copy() => (Flying)MemberwiseClone();

    /// <summary>One step. The answer is what it costs.</summary>
    internal AirEffort Step(in AirStep step)
    {
        (Beat, RollBegan, BoostBegan, NoRoll, _bar) = (false, false, false, null, step.Bar);
        var seconds = double.IsFinite(step.Seconds) ? Math.Clamp(step.Seconds, 0, 0.25) : 0;
        if (seconds <= 0) return default;
        var parts = Math.Max(1, (int)Math.Ceiling(seconds / Most - 1e-6));
        var (dt, moved, effort) = (seconds / parts, Vector3.Zero, default(AirEffort));
        for (var i = 0; i < parts; i++)
        {
            // What was pressed counts once.
            var now = i == 0 ? step : step with { Wish = step.Wish with { Beats = false, Rolls = 0 } };
            effort += Part(now, dt);
            moved += Way() * (float)dt;
        }
        Velocity = moved / (float)seconds;
        return effort;
    }

    private AirEffort Part(in AirStep step, double dt)
    {
        var wish = step.Wish;
        _lent = Math.Max(0, _lent - dt);
        // Down on the spot it is held in the air for nothing: nobody is kept up there by an empty bar.
        Hovers = _how.CanHover && (step.Lands || wish.Hovers && step.Breath);
        // What the take-off has paid for is a gentler power, whatever is held.
        var lent = _lent > 0 && !ReinsIn(wish);
        var surges = !Hovers && (lent || wish.Surges && step.Breath && _how.CanBoost);
        var ease = 1 - Math.Exp(-2 * dt / _how.PowerEase);
        _powering += ((surges ? 1 : 0) - _powering) * ease;
        _power += (_powering - _power) * ease;
        if (surges) _boost += ((lent ? 0 : 1) - _boost) * ease;
        var rolls = Rolling(step, dt);
        Steer(wish, dt);
        Nose(wish, dt);
        var (before, path) = (Speed, Path);
        SetSpeed(wish, surges, step.Breath, dt);
        Strokes(dt);
        var beat = Beating(step, dt);

        var strains = (beat ? Toll.Beat * _how.BeatTakes : 0) + (rolls ? Toll.Roll : 0) +
                      (step.Lands || _lent > 0 ? 0 : Hovers ? Toll.Hover * dt : _works > 0 ? (Toll.Power * (Powers ? 1 : _power) + Toll.Work * (_works - _airs) + Toll.Air * _airs * _how.AirPays) * dt : 0);
        return new AirEffort(strains, Rests(beat, before, path, dt), strains > 0);
    }

    /// <summary>What it gets back while its wings rest: for height it has really given up at speed, and a little for nothing.</summary>
    private double Rests(bool beat, double before, double path, double dt)
    {
        var rests = 0.0;
        // Only what the dive itself added: not the wings, and not the way back up to the pace of a glide.
        if (!Powers && path < 0 && Speed > before && Speed > _how.Settles) rests += (Speed - Math.Max(before, _how.Settles)) * Toll.Faster;
        if (!Powers && !Hovers) rests += dt * Toll.Fast * Wings.Smooth((Speed - _how.FastFrom) / (_how.FastAt - _how.FastFrom));

        var sinks = path < -1 ? Math.Max(0, -Speed * Math.Sin(Radians(path)) - Lift) * dt : 0;
        _deep = path < -1 ? _deep + sinks : 0;
        _rested = beat || Powers || Hovers || _power > 0.1 || _since < _how.PressesFrom + _how.PressesFor ? 0 : _rested + dt;
        _fed *= Math.Exp(-dt / _how.Forgets);
        if (_rested <= _how.Waits) return rests;
        var counts = sinks * Wings.Smooth((Speed - _how.DivesFrom) / (_how.DivesAt - _how.DivesFrom)) * Math.Min(1, _deep / Toll.Deep);
        _fed += counts;
        var low = 1 + Math.Clamp((_how.Low.To - _bar) / (_how.Low.To - _how.Low.From), 0, 1);
        var glides = Math.Clamp((_how.Flat.To - Math.Abs(path)) / (_how.Flat.To - _how.Flat.From), 0, 1);
        return rests + dt * Toll.Glide * low * glides + counts * Toll.Metre * Math.Clamp(1 - (_fed - Toll.Whole) / _how.Longer, _how.Least, 1);
    }

    // ------------------------------------------------------------------------------------------------------------- speed

    /// <summary>Back alone; for one that can't stand in the air, with Sprint held too.</summary>
    private bool ReinsIn(in AirWish wish) => wish.ReinsIn || wish.Hovers && !_how.CanHover;

    private void SetSpeed(in AirWish wish, bool surges, bool breath, double dt)
    {
        // Against its natural glide: that one pays for itself, by sinking.
        var glides = Math.Min(0, Wings.At(_how.Carries, Speed));
        var held = Math.Clamp((_how.HoldsAt - Speed) / (_how.HoldsAt - _how.HoldsFrom), 0, 1);
        var pull = -_how.Pull * (Math.Sin(Radians(Path)) - Math.Sin(Radians(glides)));
        if (pull > 0) pull *= held;
        var air = Speed > _how.Settles ? _how.Drag * (_how.Settles - Speed) : _how.Gathers * (_how.Settles - Speed);
        var push = pull + air - _how.TurnCosts * Math.Min(1, Math.Abs(Turn) / Wings.At(_how.TightTurns, Speed)) * Math.Clamp((Speed - _how.Slowest) / _how.TurnCostsOver, 0, 1);
        (Brakes, Powers, Boosts, _works, _airs) = (false, false, false, 0, 0);
        if (Hovers)
        {
            push = -Math.Min(_how.HoverBrake, Speed * _how.HoverEase);
            Brakes = Speed > _how.SettleFrom;
        }
        // Let go, the push fades as softly as it came.
        else if (surges || _power > 0.02 && breath && !ReinsIn(wish))
        {
            // The wings work when it is them that carry it; faster than they could make it they rest.
            var boost = _boost * Wings.At(_how.BoostDownhill, Path);
            var most = Between(_how.Powered, _how.Boosted) - Between(_how.ClimbCosts, _how.BoostClimbCosts) * Math.Max(0, Math.Sin(Radians(Path))) / Math.Sin(Radians(_how.ClimbsAt));
            var wings = Math.Min(Between(_how.Thrust, _how.BoostThrust), (most - Speed) * Between(_how.ThrustEase, _how.BoostEase)) + Math.Max(0, pull);
            var holds = boost * Math.Clamp((_how.BoostEnds - Speed) / (_how.BoostEnds - _how.BoostFades), 0, 1);
            wings = Math.Max(wings, push + holds * Math.Clamp(-_how.BoostSlows * (Speed - _how.Boosted) - push, 0, _how.BoostHolds));
            if (wings > push)
            {
                (Powers, Boosts) = (surges, surges && boost > 0.3);
                wings = push + (wings - push) * _power + holds * Stroke(dt);
                _works = Speed * (wings - push) / _how.Pull;
                _airs = Math.Clamp(-Speed * air * _power / _how.Pull, 0, _works);
                push = wings;
            }

            double Between(double a, double b) => a + (b - a) * boost;
        }
        else if (ReinsIn(wish))
        {
            var slows = Math.Max(-_how.Brake, (_how.Slowest - Speed) * _how.BrakeEase);
            Brakes = Speed > _how.Slowest + 1;
            push = Math.Min(push, slows);
        }
        _push += (push - _push) * (1 - Math.Exp(-dt / _how.PushEase));
        Speed = Math.Clamp(Speed + _push * dt, 0, _how.Fastest);
        if (Hovers && Speed < _how.Stands) (Speed, _push) = (0, 0);
        var fall = Hovers ? 0 : (1 - _power) * _how.Falls * Math.Pow(Math.Clamp(1 - Speed / _how.Slowest, 0, 1), 2);
        Fall += (fall - Fall) * (1 - Math.Exp(-dt / _how.FallEase));
    }

    /// <summary>A boost begins: when its wings really work for it, so also as it comes out of a dive with the keys still held.</summary>
    private void Strokes(double dt)
    {
        (_stroke, _strokeWait) = (Math.Min(Over, _stroke + dt), Math.Max(0, _strokeWait - dt));
        if (!Boosts)
        {
            _idle = Math.Min(Over, _idle + dt);
            return;
        }
        if (_idle > _how.BoostPauses)
        {
            BoostBegan = true;
            if (_strokeWait <= 0) (_stroke, _strokeWait) = (_how.StrokeHalf - Math.Max(_how.StrokeHalf, StrokeIn), _how.StrokeWait);
        }
        _idle = 0;
    }

    /// <summary>Metres per second each second from the first stroke of a boost.</summary>
    private double Stroke(double dt) =>
        _how.Stroke * (Wings.Smooth((_stroke + dt) / (2 * _how.StrokeHalf)) - Wings.Smooth(_stroke / (2 * _how.StrokeHalf))) / dt;

    // ---------------------------------------------------------------------------------------------------------- the way

    /// <summary>What a look of the camera means (<see cref="Wings.Asked"/>).</summary>
    internal double Asked(double pitch) => _how.Asked(pitch);

    private void Nose(in AirWish wish, double dt)
    {
        var most = Wings.At(_how.Carries, Speed);
        most += Math.Max(0, _how.ClimbsAt - most) * _power;
        var asked = Hovers ? 0 : Math.Min(Asked(wish.Pitch), most);
        if (_lent > 0 && !Hovers) asked = Math.Max(asked, _how.ClimbOutAt);
        Wants = asked;
        var rate = Wings.At(_how.Noses, Speed);
        var wanted = Math.Clamp((asked - Path) * _how.NoseFollows, -rate, rate);
        _nose += (wanted - _nose) * (1 - Math.Exp(-dt / _how.NoseEase));
        Path = Math.Clamp(Path + _nose * dt, -_how.Steepest, _how.Steepest);
    }

    // ----------------------------------------------------------------------------------------------- what stands in its way

    /// <summary>
    /// It has met something: what it had straight into it is gone, and it goes on along it with the rest. So a brush costs next to nothing and head-on
    /// it costs all. Told again of the same thing it changes nothing more.
    /// </summary>
    /// <param name="normal">Straight away from what it met.</param>
    internal void Meets(Vector3 normal)
    {
        var (sin, cos) = Math.SinCos(Radians(Heading));
        var way = new Vector3((float)(sin * Level), (float)Up, (float)(cos * Level));
        var into = Vector3.Dot(way, normal);
        if (into >= 0) return;
        way -= into * normal;
        // A roof takes the rise of a beat, the ground a fall.
        if (normal.Y < -0.3f) (Lift, _beat, _since, _pressed) = (0, 0, Over, 1);
        if (normal.Y > 0.3f) Fall = 0;
        way.Y -= (float)(Lift - Fall);
        var (before, level) = (Speed, Math.Sqrt(way.X * way.X + way.Z * way.Z));
        Speed = Math.Min(way.Length(), before);
        // Nearly head-on nothing of a way is left that could be called one: it stays as it is, and slow.
        if (Speed > 0.25 * before && Speed > 0.5)
        {
            var path = Math.Clamp(Math.Atan2(way.Y, level) * 180 / Math.PI, -_how.Steepest, _how.Steepest);
            if ((path - Path) * _nose < 0) _nose = 0;
            Path = path;
            if (level > 0.3 * Speed) Heading = Math.Atan2(way.X, way.Z) * 180 / Math.PI;
        }
        _push = Math.Min(_push, 0);
        // To lie on the ground and look down is no dive. But whoever only lies there rests.
        _deep = 0;
        Velocity = Way();
    }

    /// <summary>It is held by a bank that it comes up at: its way stays what it is, and no faster than this, or it would shoot off over the edge.</summary>
    internal void Presses(double most)
    {
        if (Speed <= most) return;
        (Speed, _push) = (most, Math.Min(_push, 0));
        Velocity = Way();
    }

    /// <summary>One step on its own legs, still flown: its rider steers, and it runs off what is more than this.</summary>
    internal void Runs(double seconds, in AirWish wish, double most)
    {
        var dt = OnTheGround(seconds);
        Steer(wish, dt);
        if (Speed > most) Speed = Math.Max(most, Speed - _how.TouchDownBrake * dt);
        Velocity = Way();
    }

    /// <summary>It goes into the water, so many m/s straight into it: what it has along it is still most of its speed.</summary>
    internal void Plunges(double hits)
    {
        _ = OnTheGround(0);
        (Speed, Turn, _turnRate, TurnAsked) = (Speed * (1 - _how.WaterTakes * Math.Clamp(hits / _how.WaterTakesAt, 0, 1)), 0, 0, 0);
        Velocity = Way();
    }

    /// <summary>One step of its way through the water.</summary>
    internal void Ploughs(double seconds)
    {
        Speed *= Math.Exp(-OnTheGround(seconds) * _how.WaterSlows);
        Velocity = Way();
    }

    /// <summary>It has crashed into this: what is left of its speed is what it still has along it.</summary>
    internal void Crashes(Vector3 normal)
    {
        Meets(normal);
        (Roll, _rolled) = (0, double.PositiveInfinity);
    }

    /// <summary>One step of the skid after a crash, so many m/s fast.</summary>
    internal void Slides(double seconds, double speed)
    {
        _ = OnTheGround(seconds);
        (Speed, Turn, _turnRate, TurnAsked) = (speed, 0, 0, 0);
        Velocity = Way();
    }

    private double OnTheGround(double seconds)
    {
        (Speed, Path) = (Level, 0);
        (_push, _nose, Lift, _beat, _since, _pressed, Fall, Roll, _rolled, _powering, _power) = (0, 0, 0, 0, Over, 1, 0, 0, double.PositiveInfinity, 0, 0);
        (Beat, RollBegan, NoRoll, Powers, Hovers, Brakes) = (false, false, null, false, false, false);
        (Boosts, BoostBegan, _idle, _stroke) = (false, false, Over, Over);
        return double.IsFinite(seconds) ? Math.Clamp(seconds, 0, 0.25) : 0;
    }

    private void Steer(in AirWish wish, double dt)
    {
        // A roll keeps the heading: the side that is held for it isn't steering.
        var side = Rolls ? 0 : Math.Clamp(wish.Side, -1, 1);
        var after = 0.0;
        if (wish.Yaw is { } yaw)
        {
            var most = Wings.At(_how.Turns, Speed);
            after = Math.Clamp(Handling.Off(yaw, Heading) * _how.TurnFollows, -most, most);
        }
        TurnAsked = side * Wings.At(_how.TightTurns, Speed) + (1 - Math.Abs(side)) * after;
        (Turn, _turnRate) = Handling.Ease(Turn, TurnAsked, _turnRate, _how.TurnEase, dt);
        Heading = Handling.Off(Heading + Turn * dt, 0);
    }

    // ------------------------------------------------------------------------------------------------- beats and the roll

    /// <summary>True as one begins.</summary>
    private bool Beating(in AirStep step, double dt)
    {
        _beatWait = Math.Max(0, _beatWait - dt);
        if (step.Wish.Beats && _how.CanBeat) _asked = true;
        // Not on its side: a beat that is asked for in a roll comes right after it.
        var begins = _beatWait <= 0 && !Rolls && (_asked || step.Wish.Beating && _how.CanBeat) && step.Breath && !step.Lands;
        if (begins) (_beatWait, _since, _pressed, _gives, Beat, _asked) = (_how.BeatWait, 0, 0, _how.BeatMetres, true, false);
        // As much height as one beat is worth, given over the whole stroke, and answered softly: two easings, one after the other. An order counts a step
        // later, so this step's part is the one of the stroke that is seen then.
        var pressed = Math.Max(_pressed, _how.Pressed(_since + 2 * dt));
        _beat += (pressed - _pressed) * _gives / _how.BeatEase;
        (_pressed, _since) = (pressed, Math.Min(Over, _since + dt));
        if (!step.Breath) _asked = false;
        var ease = 1 - Math.Exp(-dt / _how.BeatEase);
        Lift += (_beat - Lift) * ease;
        _beat -= _beat * ease;
        return begins;
    }

    /// <summary>True as one begins.</summary>
    private bool Rolling(in AirStep step, double dt)
    {
        _rollWait = Math.Max(0, _rollWait - dt);
        var begins = false;
        if (Rolls) _rolled += dt;
        else if (step.Wish.Rolls != 0 && _how.CanRoll)
        {
            NoRoll = WhyNot(step);
            if (begins = NoRoll is null) (_side, _rolled, _rollWait, RollBegan) = (Math.Sign(step.Wish.Rolls), dt, _how.RollWait, true);
        }
        Roll = Rolls ? _side * 360 * Wings.Smooth(_rolled / _how.RollSeconds) : 0;
        return begins;
    }

    private string? WhyNot(in AirStep step)
    {
        if (step.Lands) return "it comes down";
        if (Hovers || Brakes) return "it hovers or brakes";
        if (_rollWait > 1e-6) return "right after another";
        if (Speed < _how.RollFrom) return $"too slow, {Speed:0.0} m/s";
        if (!step.Breath) return "no breath";
        return null;
    }

    /// <summary>Metres per second to the side while it rolls: a jink of <see cref="Wings.RollAside"/> metres.</summary>
    private double Aside
    {
        get
        {
            if (!Rolls) return 0;
            var t = _rolled / _how.RollSeconds;
            return _side * _how.RollAside / _how.RollSeconds * 30 * t * t * (1 - t) * (1 - t);
        }
    }

    private Vector3 Way()
    {
        var (sin, cos) = Math.SinCos(Radians(Heading));
        var (level, aside) = (Level, Aside);
        return new Vector3((float)(sin * level + cos * aside), (float)Up, (float)(cos * level - sin * aside));
    }

    /// <summary>The spot has taken it: it has no speed left to lose.</summary>
    internal void Stand() => (Speed, Path, _push, _nose, Lift, _beat, _since, _pressed, Fall, _powering, _power) = (0, 0, 0, 0, 0, 0, Over, 1, 0, 0, 0);

    internal static double Radians(double degrees) => degrees * Math.PI / 180;
    private static double Finite(double value) => double.IsFinite(value) ? value : 0;
}
