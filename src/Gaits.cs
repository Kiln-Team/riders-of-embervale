// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The horse's speed on the ground and the gait that goes with it. Measured from the body's own positions over a fifth of a second, so the
/// rider's pose, the hoof sounds and the trample all follow what the horse does, not what the rider presses. Each gait starts at one speed
/// and ends at a lower one (<see cref="Gaits"/>).
/// </summary>
internal sealed class GaitMeter(Gaits gaits)
{
    internal const double WindowSeconds = 0.20;
    internal const double MinWindowSeconds = 0.12;
    internal const double MaxSampleSeconds = 0.15;
    internal const double MaxSpeed = 30.0;
    internal const double MinTeleportMetres = 1.5;
    internal const double MaxTeleportMetres = 15.0;
    private readonly Queue<(double X, double Z, double Seconds)> _samples = new();
    private WorldPosition? _last;
    private ulong? _lastStep;
    private int _band;

    /// <summary>Metres per second along the ground, or null while there is nothing to measure.</summary>
    internal double? Speed { get; private set; }
    /// <summary>The same with where to: as far as it has got from where it was. Null whenever that is.</summary>
    internal Vector3? Way { get; private set; }
    internal HorseGait Gait { get; private set; }

    /// <summary>Takes the body's position of one step. <paramref name="yawDegrees"/> is where it faces: a horse that moves the other way backs up.</summary>
    internal HorseGait Observe(WorldPosition at, ulong step, double seconds, double yawDegrees)
    {
        (Speed, Way) = (null, null);
        if (!double.IsFinite(at.X) || !double.IsFinite(at.Y) || !double.IsFinite(at.Z))
        {
            Reset();
            return Gait;
        }
        if (_last is not { } from || _lastStep is not { } lastStep)
        {
            (_last, _lastStep) = (at, step);
            return Gait;
        }
        if (step <= lastStep) return Gait;
        var (dx, dz) = (at.X - from.X, at.Z - from.Z);
        var farthest = Math.Min(MaxTeleportMetres, Math.Max(MinTeleportMetres, MaxSpeed * seconds));
        if (step - lastStep != 1 || !double.IsFinite(seconds) || seconds is <= 1e-4 or > MaxSampleSeconds || double.Hypot(dx, dz) > farthest)
        {
            // A gap or a teleport says nothing about speed: start over from here.
            Reset();
            (_last, _lastStep) = (at, step);
            return Gait;
        }
        (_last, _lastStep) = (at, step);
        _samples.Enqueue((dx, dz, seconds));
        double total = 0, x = 0, z = 0, path = 0;
        foreach (var s in _samples) total += s.Seconds;
        while (_samples.TryPeek(out var oldest) && total - oldest.Seconds >= WindowSeconds)
        {
            _samples.Dequeue();
            total -= oldest.Seconds;
        }
        if (total < MinWindowSeconds) return Gait;
        foreach (var s in _samples)
        {
            path += double.Hypot(s.X, s.Z);
            x += s.X;
            z += s.Z;
        }
        (Speed, Way) = (path / total, new((float)(x / total), 0, (float)(z / total)));
        return Gait = Select(Speed.Value, x, z, yawDegrees);
    }

    private HorseGait Select(double speed, double x, double z, double yawDegrees)
    {
        _band = gaits.Band(speed, _band);
        var gait = gaits.GaitOf(_band);
        if (_band == 0) return gait;
        var yaw = yawDegrees * Math.PI / 180;
        // More than 120 degrees off its nose. A strafing horse still walks.
        if (gait <= HorseGait.Trot && x * Math.Sin(yaw) + z * Math.Cos(yaw) < -0.5 * double.Hypot(x, z)) return HorseGait.Backing;
        return gait;
    }

    internal void Reset()
    {
        _samples.Clear();
        (_last, _lastStep, _band, Speed, Gait) = (null, null, 0, null, HorseGait.Standing);
    }
}

/// <summary>
/// Knows whether the horse is off the ground, from the height of its body alone. The game throws a jumping body up at 9.6 m/s in one step,
/// lets it fall at 25 m/s² like everything else, and stops it dead where it lands. No slope and no bump does any of these.
/// </summary>
internal sealed class JumpWatch
{
    /// <summary>The body has to leave the ground this soon after it was told to.</summary>
    internal const double TakeOffSeconds = 0.25;
    /// <summary>Metres per second up. A horse at 12 m/s does that only on a slope of 23 degrees.</summary>
    internal const double LeapSpeed = 5;
    /// <summary>How the speed up and down changes while nothing carries it, in m/s².</summary>
    internal const double FallsFrom = -40, FallsTo = -12;
    /// <summary>Seconds of falling without a jump that are more than a bump in the ground: half a metre down.</summary>
    internal const double FallAfter = 0.2;
    /// <summary>Maximum total seconds of brief crest float (from first loss of support) before a fall counts.</summary>
    internal const double CrestFloatMax = 0.45;
    /// <summary>The ground catches it: this much, in m/s².</summary>
    internal const double Catches = 60;
    /// <summary>Steps that it doesn't fall any more, when nothing caught it hard: at the top of its jump on a wall, or in water.</summary>
    internal const int RestSteps = 3;
    internal const double LongestSeconds = 6;

    private double _asked = double.PositiveInfinity;
    private double _air, _falls;
    private double? _y, _rise;
    private int _still;

    internal bool Airborne { get; private set; }

    internal enum Moment { None, TookOff, Fell, Landed }

    /// <param name="y">The height of the body.</param>
    /// <param name="seconds">Since the last step.</param>
    /// <param name="ordered">In the last step it was told to jump.</param>
    /// <param name="inAir">What the game itself says of its feet. Where it says nothing the heights have to do.</param>
    /// <param name="crestGrace">True while briefly floating over a convex crest with loaded ground within reach below; never suppresses an ordered jump or grants a second grace after exit.</param>
    internal Moment Observe(double y, double seconds, bool ordered, bool? inAir = null, bool crestGrace = false)
    {
        if (ordered) _asked = 0;
        else _asked += seconds;
        if (_y is not { } from || !double.IsFinite(y) || seconds <= 1e-4)
        {
            (_y, _rise) = (double.IsFinite(y) ? y : null, null);
            return Moment.None;
        }
        var rise = (y - from) / seconds;
        var pull = _rise is { } before ? (rise - before) / seconds : 0;
        (_y, _rise) = (y, rise);
        var falls = inAir ?? pull is > FallsFrom and < FallsTo;
        if (!Airborne)
        {
            _falls = falls ? _falls + seconds : 0;
            var leaps = _asked <= TakeOffSeconds && (inAir ?? rise >= LeapSpeed);
            var limit = crestGrace ? CrestFloatMax : FallAfter;
            if (!leaps && _falls < limit) return Moment.None;
            (Airborne, _asked, _air, _still, _falls) = (true, double.PositiveInfinity, 0, 0, 0);
            return leaps ? Moment.TookOff : Moment.Fell;
        }
        _air += seconds;
        _still = falls ? 0 : _still + 1;
        var down = inAir is { } air ? !air : _still >= RestSteps || pull >= Catches && rise < LeapSpeed;
        if (!down && _air < LongestSeconds) return Moment.None;
        Airborne = false;
        return Moment.Landed;
    }

    internal void Reset() => (_asked, _air, _falls, _y, _rise, _still, Airborne) = (double.PositiveInfinity, 0, 0, null, null, 0, false);
}
