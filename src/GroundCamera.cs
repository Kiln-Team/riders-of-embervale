// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>From the legs on this step of a ride on land. Pace is signed m/s. Stride is the phase of the clip or null while
/// something else has the legs. Only the first step back on the ground after a jump or fall says Landed.</summary>
internal readonly record struct RideMotion(double Pace, double? Stride, bool Landed);

/// <summary>The view from one saddle. Kiln follows the speed it sees on the player's screen. The server only adds short
/// movements at the moments it knows from the legs, on the same lease as the flight and the blows.</summary>
internal sealed class GroundCamera(Mount mount)
{
    // The long, slow bodies carry the most weight. Hooves are in between them and the quick, light feet.
    private readonly double _weight = mount.Footing.Hooves ? 0.5 :
        Math.Clamp((12 - mount.Reins.Gallop) * 0.1 + (mount.Footing.ForeRow - mount.Footing.HindRow - 1.35) * 0.25, 0, 1);

    /// <summary>From rest to its own fastest gait, even for one whose fastest gait is a trot. Above that speed the view
    /// stays put. No tilt, tremble or change of the point about which the player looks around.</summary>
    internal AirCamera? Camera(RideFeel feel)
    {
        if (feel == RideFeel.Off) return null;
        var top = mount.Reins.Gallop;
        var share = feel == RideFeel.Full ? 1 : 0.33;
        var back = (0.2 + 0.042 * top) * share;
        var opens = (1.3 + 0.32 * top) * share;
        var ease = 0.55 + 0.35 * _weight + (feel == RideFeel.Soft ? 0.35 : 0);
        return new([new(0, 0, 0), new(top * 0.25, back * 0.1, opens * 0.06),
            new(top * 0.65, back * 0.55, opens * 0.48), new(top, back, opens)],
            ease, default, default, default, default, default, default, default);
    }

    private bool _known, _moving, _ran;
    private double _quiet, _lastBeat;
    private HorseGait _gait;

    /// <summary>No steps are saved up during an aim, in the water or on a camera that wasn't granted.</summary>
    internal void Rest() => (_known, _moving, _ran, _quiet, _gait) = (false, false, false, 0, HorseGait.Standing);

    internal AirKick Step(double seconds, HorseGait gait, in RideMotion ride)
    {
        var (walk, top) = (mount.Reins.Walk, mount.Reins.Gallop);
        var speed = Math.Max(0, ride.Pace);
        var started = !_moving && speed >= 0.4 * walk;
        var slowed = _ran && speed <= Math.Max(walk, 0.35 * top);
        _moving = started || _moving && speed > 0.15 * walk;
        _ran = speed >= 0.7 * top || _ran && !slowed;
        var follows = _known && seconds is > 0 and <= 0.2;
        _known = true;
        _quiet -= seconds;

        // Phase zero is the first hind foot. The heavy walk and trot bear weight twice per stride. Test for a
        // crossing, not a frame at zero: the stride can run at a different rate while the gaits blend.
        var running = gait is HorseGait.Canter or HorseGait.Gallop;
        var heavy = _weight > 0.5 && gait is HorseGait.Walk or HorseGait.Trot;
        var steps = (running || heavy) && ride.Stride.HasValue && _moving;
        var beat = steps ? ((ride.Stride.GetValueOrDefault() + mount.Gaits.StartsAt(gait)) * (heavy ? 2 : 1)) % 1 : 0;
        var contact = steps && _gait == gait && beat < _lastBeat;
        (_lastBeat, _gait) = (beat, steps ? gait : HorseGait.Standing);

        if (ride.Landed)
        {
            _quiet = 0.36 + 0.1 * _weight;
            return new(-0.085 - 0.05 * _weight, -0.025, 0.10 + 0.035 * _weight, 0.26 + 0.1 * _weight);
        }
        if (!follows || _quiet > 0 || gait == HorseGait.Airborne) return default;
        // Let the animal move away at first and the view travel a little farther as it brakes. Walking never arms a stop.
        if (started || slowed)
        {
            _quiet = 0.22;
            return new(0, (started ? 0.075 : -0.095) * (0.7 + 0.6 * _weight), 0.14, 0.27 + 0.12 * _weight);
        }
        if (!contact) return default;
        var stride = mount.Gaits.StrideOf(gait);
        var amount = Math.Clamp(speed / mount.Gaits.SpeedOf(gait), 0, 1);
        _quiet = 0.22;
        if (heavy)
        {
            var down = (gait == HorseGait.Walk ? 0.022 : 0.032) * _weight;
            return new AirKick(-down, 0, 0.08, 0.16).Of(amount);
        }
        // A single soft rock into the forefeet, away again before the next hind foot lands.
        var depth = (gait == HorseGait.Canter ? 0.035 : 0.045) * (0.8 + 0.4 * _weight);
        return new AirKick(-depth, -depth * 0.4, 0.37 * stride, 0.52 * stride).Of(amount);
    }
}
