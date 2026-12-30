// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What the rider's keys say in one step under water.</summary>
/// <param name="Yaw">Where they look, degrees as the game has them; null if nobody knows.</param>
/// <param name="Pitch">Degrees they look up from level.</param>
internal readonly record struct DiveKeys(Vector2 Move, double? Yaw, double Pitch, bool Up, bool Down, bool Sprint);

/// <param name="Under">Metres it is below the height it floats at.</param>
/// <param name="Room">Metres from its feet down to the ground; null where nobody knows.</param>
/// <param name="Stroke">The share of its speed that its stroke makes it faster in this step, below 0 slower (<see cref="Strokes"/>).</param>
/// <param name="Winded">It is out of breath (<see cref="HorseWind"/>): a paid sprint waits until its breath comes back.</param>
internal readonly record struct DiveStep(double Seconds, DiveKeys Keys, double Under, double? Room, double Stroke = 0, bool Winded = false);

/// <summary>
/// Where an animal goes under water, by numbers alone. With the stick pushed it swims where its rider looks, Jump takes it straight up and Crouch straight down.
/// It never comes above the height it floats at, nor to the ground, nor deeper than its own depth, and when its rider has no air left it comes up by itself.
/// </summary>
/// <param name="push">How it gathers speed, m/s².</param>
/// <param name="brakes">How the water takes it again.</param>
/// <param name="own">What this one's speed gift makes of its speeds.</param>
internal sealed class Diving(Dive how, Swimmer home, double push, WaterBrakes brakes, double own = 1)
{
    internal double SpeedFactor { get; set; } = own;

    /// <summary>Metres it keeps over the ground.</summary>
    internal const double Keeps = 0.3;
    /// <summary>From this far under on the rider's head is under water.</summary>
    internal const double HeadUnder = 0.5;
    /// <summary>Degrees up or down that it swims at most, and how fast its nose gets there.</summary>
    private const double Steepest = 70, Tilts = 100;
    /// <summary>This near its floating height, and not on the way down, it is up again.</summary>
    private const double Surfaced = 0.1, Begins = 0.5;

    private double _time, _pitch, _slows, _strokes;
    private bool _comesUp;

    /// <summary>Seconds of air its rider has left.</summary>
    internal double Air { get; private set; } = how.Air;
    internal double Speed { get; private set; }
    /// <summary>Its heading, degrees.</summary>
    internal double Heading { get; private set; }
    /// <summary>Degrees the body's nose is up.</summary>
    internal double Nose { get; private set; }
    internal bool Up { get; private set; }
    /// <summary>A rider who has hardly any air doesn't go down.</summary>
    internal bool Ready => Air >= how.Air / 4;

    internal void Begin(double speed, double heading)
    {
        (_time, _pitch, _comesUp, Up, Nose, _slows, _strokes) = (0, 0, false, false, 0, 0, 0);
        (Speed, Heading) = (Math.Clamp(speed, 0, how.Sprint * SpeedFactor), heading);
    }

    /// <summary>Told to get off, or whatever else ends it: it comes up.</summary>
    internal void ComesUp() => _comesUp = true;

    /// <summary>Afloat the air comes back.</summary>
    internal void Breathe(double seconds) => Air = Math.Min(how.Air, Air + how.Air * seconds / how.AirBack);

    /// <summary>Metres per second it goes in this step.</summary>
    internal Vector3 Step(in DiveStep step)
    {
        var (dt, keys) = (step.Seconds, step.Keys);
        _time += dt;
        if (step.Under > HeadUnder) Air = Math.Max(0, Air - dt);
        _comesUp |= Air <= 0;
        double forward = keys.Move.Y > Reins.DeadZone ? Math.Min(1, keys.Move.Y) : 0;
        var sprints = keys.Sprint && !(step.Winded && home.SprintCosts > 0);
        var to = forward * (sprints ? how.Sprint : how.Speed) * SpeedFactor;
        var takes = Speed > to ? brakes.At(Speed) : 0;
        _slows = Math.Min(takes, _slows + takes / WaterBrakes.ComesIn * dt);
        Speed = Speed < to ? Math.Min(to, Speed + push * dt) : Math.Max(to, Speed - _slows * dt);
        _strokes = Math.Clamp(_strokes + (forward > 0 ? dt : -dt) / Strokes.ComeIn, 0, 1);
        if (keys.Yaw is { } yaw)
        {
            var turns = Reins.Between(home.Turns, Speed).Rate * dt;
            Heading += Math.Clamp(Math.IEEERemainder(yaw - Heading, 360), -turns, turns);
        }
        var look = forward > 0 ? Math.Clamp(keys.Pitch, -Steepest, Steepest) : 0;
        _pitch += Math.Clamp(look - _pitch, -Tilts * dt, Tilts * dt);

        var (tilt, heading) = (_pitch * Math.PI / 180, Heading * Math.PI / 180);
        var goes = Speed * (1 + step.Stroke * _strokes);
        var level = goes * Math.Cos(tilt);
        var rise = goes * Math.Sin(tilt) + (keys.Up ? how.Climb : 0) - (keys.Down ? how.Climb : 0);
        if (_comesUp) rise = how.Climb;
        // Not above the water, not to the ground, not below its depth. Over ground nobody can tell it goes no deeper.
        var mostUp = Math.Max(0, step.Under) / dt;
        var mostDown = step.Room is { } room ? Math.Max(0, Math.Min(room - Keeps, how.Deep - step.Under)) / dt : 0;
        rise = Math.Clamp(rise, -mostDown, mostUp);

        Nose = Math.Atan2(rise, Math.Max(level, how.Climb)) * 180 / Math.PI;
        Up = _time >= Begins && step.Under <= Surfaced && rise >= 0;
        return new((float)(Math.Sin(heading) * level), (float)rise, (float)(Math.Cos(heading) * level));
    }
}
