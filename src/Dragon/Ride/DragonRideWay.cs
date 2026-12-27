// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// How she flies with a rider on her back: the accepted way of the wild dragon (<see cref="DragonWay"/>: circle, dive, pull-out and climb), and on top of it what she does to
/// throw them off: rolls, sudden stops, surges and climbs. So she stays round the place where the ride began, and everybody there sees her all the time. Places as there: metres
/// from the middle's own beginning, of the point she turns about. Nothing of the game.
/// </summary>
internal sealed class DragonRideWay
{
    private DragonWay _way;
    private readonly DragonRideClips _clips;
    private double _in, _again = double.NaN, _pulls = double.NaN;
    private float _taken;
    private Quaternion? _before;
    private int _tries;

    /// <param name="attitude">How she is now: she goes over from that.</param>
    internal DragonRideWay(Vector3 middle, Vector3 at, Quaternion attitude, DragonRideClips clips)
    {
        _clips = clips;
        _way = new DragonWay(DragonNumbers.Height, DragonRideNumbers.Radius) { Middle = middle };
        var out_ = (at - middle) with { Y = 0 };
        _way.Start(MathF.Atan2(out_.X, out_.Z), out_.Length(), at.Y - middle.Y);
        _before = attitude;
    }

    /// <summary>From the ground: she has torn herself up and flies already, but her circle is far above her.</summary>
    internal static DragonRideWay Rises(Vector3 middle, Vector3 at, Vector3 velocity, Quaternion attitude, DragonRideClips clips)
    {
        var way = new DragonRideWay(middle, at, attitude, clips);
        way._way.Rises(velocity, attitude);
        way._before = null;
        return way;
    }

    internal RideFigure Figure { get; private set; }
    internal bool Rolls => Figure is RideFigure.RollLeft or RideFigure.RollRight;
    /// <summary>The height of the highest ground about, as far as it is known.</summary>
    internal float Low { get; set; }
    internal DragonPart Part => _way.Part;
    /// <summary>This dive falls so far and so steeply that she shuts her wings for it.</summary>
    internal bool Shut { get; private set; }
    internal Vector3 Middle => _way.Middle;
    /// <summary>Degrees she has turned over in a roll, to the side it goes to.</summary>
    internal float Rolled { get; private set; }
    /// <summary>Seconds since that moment of the figure; less than 0 as long as it hasn't come.</summary>
    internal double Since(RideMoment moment) => moment switch
    {
        RideMoment.Acts => _in - _clips.Acts(Figure),
        RideMoment.PullsOut => double.IsNaN(_pulls) ? -1 : _pulls,
        RideMoment.ClimbsAgain => double.IsNaN(_again) ? -1 : _again,
        _ => _in,
    };

    internal void Begin(RideFigure figure) => (Figure, _in, _pulls, _again, Rolled) = (figure, 0, double.NaN, double.NaN, 0);

    /// <summary>She tips over as soon as a dive from here keeps her where she is seen. A few looks ahead in each step.</summary>
    internal bool TryDive(Vector3 at)
    {
        if (!CanDive) return false;
        for (var i = 0; i < DragonNumbers.LooksPerStep; i++)
        {
            _tries++;
            var (falls, curve) = (DragonNumbers.Falls[_tries % DragonNumbers.Falls.Length], DragonNumbers.Curves[_tries / DragonNumbers.Falls.Length % DragonNumbers.Curves.Length]);
            // A place a little beside the middle, another one each time: which way round it lies decides how the dive ends.
            var turn = _tries * 2.4f;
            var target = (_way.Middle + new Vector3(MathF.Sin(turn), 0, MathF.Cos(turn)) * 25) with { Y = Target };
            // Whether she still turns to that place hangs on moments: a dive that goes well only in steps of one length is none.
            if (s_steps.Any(step => Farthest(at, target, falls, curve, step) > DragonRideNumbers.DiveWithin)) continue;
            Begin(RideFigure.Dive);
            _way.Dive(target, falls, curve);
            Shut = DragonClips.Shuts(falls, at.Y - Low - DragonRideNumbers.DiveClear);
            return true;
        }
        return false;
    }

    /// <summary>She is on her circle, and that is high enough over the ground.</summary>
    internal bool CanDive => Part == DragonPart.Circle && _way.Middle.Y + _way.Height - (Low + DragonRideNumbers.DiveClear) >= DragonRideNumbers.DiveNeeds;

    private float Target => Low + DragonRideNumbers.DiveClear - DragonNumbers.Low;

    /// <summary>The lengths of a step that a dive is tried with: from a slow server to a quick one.</summary>
    private static readonly float[] s_steps = [1 / 20f, 1 / 30f, 1 / 60f];

    private double Farthest(Vector3 at, Vector3 target, float falls, float curve, float step)
    {
        var ahead = _way.Copy();
        ahead.Dive(target, falls, curve);
        return Farthest(at, step, (seconds, there) => ahead.Step(seconds, there, null), () => ahead.Part != DragonPart.Circle);
    }

    /// <summary>Whether she stays where she is seen with this figure from here: a surge carries her out of her circle, most of all just after a dive.</summary>
    /// <param name="waits">Seconds until it begins, for its clip begins where a beat ends.</param>
    internal bool Stays(RideFigure figure, Vector3 at, double waits)
    {
        var ahead = (DragonRideWay)MemberwiseClone();
        ahead._way = _way.Copy();
        var begun = false;
        return Farthest(at, 1 / 20f, Goes, () => !begun || ahead.Figure != RideFigure.None) <= DragonRideNumbers.DiveWithin;

        DragonOrder Goes(float step, Vector3 there)
        {
            if (!begun && waits < step / 2)
            {
                begun = true;
                ahead.Begin(figure);
            }
            waits -= step;
            return ahead.Step(step, there, null);
        }
    }

    /// <summary>How far from the middle she comes, along the ground: as long as she is at it, and until she no longer flies outwards after it.</summary>
    private double Farthest(Vector3 at, float step, Func<float, Vector3, DragonOrder> goes, Func<bool> busy)
    {
        double far = 0, last = 0;
        var outwards = true;
        for (var t = 0f; t < 30 && (t < 1 || busy() || outwards) && far <= DragonRideNumbers.DiveWithin; t += step)
        {
            at += goes(step, at).Velocity * step;
            var off = DragonPrey.Flat(at - _way.Middle);
            (outwards, last, far) = (off > last, off, Math.Max(far, off));
        }
        return far;
    }

    /// <summary>One step of <paramref name="seconds"/>.</summary>
    internal DragonOrder Step(float seconds, Vector3 at, float? overGround)
    {
        var order = _way.Step(seconds, at, overGround);
        if (Figure == RideFigure.Dive)
        {
            _in += seconds;
            if (Part == DragonPart.PullOut || !double.IsNaN(_pulls)) _pulls = double.IsNaN(_pulls) ? 0 : _pulls + seconds;
            if (Part is DragonPart.Climb or DragonPart.Circle) _again = double.IsNaN(_again) ? 0 : _again + seconds;
            if (_again >= DragonRideNumbers.DiveEnds) Figure = RideFigure.None;
        }
        else if (Figure != RideFigure.None)
        {
            _in += seconds;
            order = _clips.Of(Figure) is { } made ? Adds(order, at, made, seconds) : Adds(order, at);
            // Together with her clip: both have counted the same steps.
            if (_in >= _clips.Lasts(Figure)) Figure = RideFigure.None;
        }
        else _in += seconds;
        if (_before is not { } before) return order;
        // Over from how she was, without a jolt.
        _taken += seconds;
        if (_taken >= DragonRideNumbers.TakesOver)
        {
            _before = null;
            return order;
        }
        return order with { Attitude = Quaternion.Normalize(Quaternion.Slerp(before, order.Attitude, DragonFlight.Soft(_taken / DragonRideNumbers.TakesOver))) };
    }

    /// <summary>What a figure adds whose clip is made: she leans and flies as the animator's file says.</summary>
    private DragonOrder Adds(in DragonOrder order, Vector3 at, DragonFigure made, float seconds)
    {
        var (lean, speed) = (made.Lean(_in), made.Goes(_in));
        // It heaves her up and down a little.
        var heaves = Vector3.UnitY * ((made.Lean(_in + seconds).Up - lean.Up) / seconds);
        if (Rolls)
        {
            Rolled = lean.Inwards;
            var side = Figure == RideFigure.RollRight ? 1 : -1;
            return order with { Velocity = order.Velocity * speed + heaves, Attitude = Quaternion.Normalize(order.Attitude * Round(-Vector3.UnitZ, side * lean.Inwards) * Round(-Vector3.UnitX, lean.Nose)) };
        }
        // Not on and on outwards where she is far out already.
        if (speed > 1) speed = float.Lerp(1, speed, Near(at));
        // The more she stands on her tail, the less she leans into her circle.
        var stands = Math.Clamp(lean.Nose / 30, 0, 1);
        var velocity = order.Velocity * speed;
        if (Figure == RideFigure.Rise)
        {
            var up = lean.Nose * DragonRideNumbers.RiseFollows * Room(at) * MathF.PI / 180;
            velocity = velocity * MathF.Cos(up) + Vector3.UnitY * velocity.Length() * MathF.Sin(up);
        }
        return Turned(order with { Velocity = velocity + heaves }, lean.Nose, lean.Inwards - order.Bank * 0.7f * stands);
    }

    /// <summary>What a figure without a clip of its own adds to her circle in this moment. It is nothing at both ends, so she goes on as if it had never been.</summary>
    private DragonOrder Adds(in DragonOrder order, Vector3 at)
    {
        var sign = Math.Clamp(_in / DragonRideNumbers.Sign, 0, 1);
        var lasts = _clips.Lasts(Figure) - DragonRideNumbers.Sign;
        var t = (float)Math.Clamp((_in - DragonRideNumbers.Sign) / lasts, 0, 1);
        // There and back again: the sign, before the figure itself.
        var before = MathF.Sin((float)sign * MathF.PI) is var s ? s * s : 0;
        switch (Figure)
        {
            case RideFigure.RollLeft or RideFigure.RollRight:
            {
                var side = Figure == RideFigure.RollRight ? 1 : -1;
                Rolled = 360 * DragonFlight.Soft(t) - DragonRideNumbers.SignLeans * before;
                return order with { Attitude = Quaternion.Normalize(order.Attitude * Round(-Vector3.UnitZ, side * Rolled)) };
            }
            case RideFigure.Stop:
            {
                var share = Hill(t, 0.36f, 0.58f);
                var speed = float.Lerp(1, DragonRideNumbers.StopsTo, share);
                var nose = DragonRideNumbers.StopNose * share - DragonRideNumbers.SignLeans * before;
                // She hangs in the air on her wings, and no longer leans into her circle.
                return Turned(order with { Velocity = order.Velocity * speed }, nose, -order.Bank * 0.7f * share);
            }
            case RideFigure.Surge:
            {
                var share = Hill(t, 0.22f, 0.6f) * Near(at);
                return Turned(order with { Velocity = order.Velocity * float.Lerp(1, DragonRideNumbers.SurgesTo, share) }, DragonRideNumbers.SurgeNose * share + DragonRideNumbers.SignLeans * before, 0);
            }
            case RideFigure.Rise:
            {
                // Up first, and slower and slower: at the top her speed is gone, and then her nose comes down again.
                var (up, still) = (Hill(t, 0.3f, 0.45f) * Room(at), Hill(t, 0.5f, 0.68f));
                return Turned(order with { Velocity = order.Velocity * float.Lerp(1, DragonRideNumbers.RisesTo, still) + Vector3.UnitY * DragonRideNumbers.RisesAt * up },
                    DragonRideNumbers.RiseNose * Hill(t, 0.4f, 0.6f), -order.Bank * 0.8f * MathF.Max(up, still));
            }
            case RideFigure.Climb:
            {
                var share = Hill(t, 0.3f, 0.65f) * Room(at);
                var up = DragonRideNumbers.ClimbsAt * share;
                var on = (order.Velocity with { Y = 0 }).Length();
                return Turned(order with { Velocity = order.Velocity + Vector3.UnitY * up }, MathF.Atan2(up, MathF.Max(on, 1)) * 180 / MathF.PI - DragonRideNumbers.SignLeans * before, -order.Bank * 0.4f * share);
            }
            default:
                return order;
        }
    }

    /// <summary>How much of a surge there is room for: not on and on outwards where she is far out already.</summary>
    private float Near(Vector3 at) => Math.Clamp((DragonRideNumbers.SurgeWithin - (float)DragonPrey.Flat(at - _way.Middle)) / 14, 0.15f, 1);

    /// <summary>How much of a climb there is room for, 0 to 1.</summary>
    private float Room(Vector3 at) => Math.Clamp((_way.Middle.Y + (float)_way.Height + DragonRideNumbers.ClimbsOver - at.Y) / 20, 0, 1);

    /// <summary>Up to 1 until <paramref name="up"/>, down again from <paramref name="down"/> on.</summary>
    private static float Hill(float t, float up, float down) => DragonFlight.Soft(t / up) * (1 - DragonFlight.Soft((t - down) / (1 - down)));

    private static DragonOrder Turned(in DragonOrder order, float nose, float bank) => order with
    {
        Attitude = Quaternion.Normalize(order.Attitude * Round(-Vector3.UnitZ, bank) * Round(-Vector3.UnitX, nose)),
        Bank = order.Bank + bank,
        Pitch = Math.Clamp(order.Pitch + nose, -DragonFlight.Steepest, DragonFlight.Steepest),
    };

    private static Quaternion Round(Vector3 axis, float degrees) => Quaternion.CreateFromAxisAngle(axis, degrees * MathF.PI / 180);
}
