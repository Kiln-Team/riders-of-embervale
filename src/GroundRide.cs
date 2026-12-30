// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Motion of the ridden, drawn root only. Sample the gait as the clip
/// actually plays on this screen, including blends, changes of lead and gifts.</summary>
internal struct GroundRide
{
    private bool _started, _sample;
    private double _gather, _open, _center, _travel, _heading, _braking, _stride, _beat, _yield;
    private double _floor, _rise, _free, _velocity, _recovery, _impact, _reach, _previous;
    internal bool Airborne => _free > 0;
    internal double Lift { get; private set; }
    internal double Yaw { get; private set; }

    internal void Feet(ReadOnlySpan<Hoof> feet, Footing stance)
    {
        // A running pair sweeps forward together. At a walk and trot they
        // pass each other, so use extension on either side of mid-stance.
        double gather = 0, open = 0;
        var rear = feet.Length / 2;
        for (var i = rear; i < feet.Length; i++)
        {
            var x = feet[i].Ahead - stance.HindRow;
            gather += x;
            open += Math.Abs(x);
        }
        _gather = gather / (feet.Length - rear);
        _open = open / (feet.Length - rear);
        _sample = true;
    }

    internal void Step(Mount mount, uint state, double speed, double heading, double floor, GroundPreview? terrain, double dt)
    {
        var legs = HorseClips.LegsOf(state);
        if (!(dt is > 0 and < 0.25) || state != Goes.StateId && legs is not
            (Legs.Walk or Legs.Trot or Legs.Canter or Legs.CanterOff or Legs.Gallop or Legs.GallopOff or Legs.Stand or Legs.Stop or Legs.StopShort))
        {
            this = default;
            return;
        }
        var gait = state == Goes.StateId ? mount.Gaits.GaitOf(mount.Gaits.Band(speed, 0)) : legs switch
        {
            Legs.Walk => HorseGait.Walk, Legs.Trot => HorseGait.Trot,
            Legs.Canter or Legs.CanterOff => HorseGait.Canter,
            Legs.Gallop or Legs.GallopOff => HorseGait.Gallop,
            _ => HorseGait.Standing,
        };
        var running = gait is HorseGait.Canter or HorseGait.Gallop;
        var feet = running ? _gather : _open;
        if (!_started)
        {
            if (!_sample || gait == HorseGait.Standing) return;
            _started = true;
            _center = feet;
            _travel = speed;
            _heading = heading;
            _floor = _previous = floor;
        }

        // Use the mount's actual gait limits. Short, broad stances settle
        // more slowly than a long-legged runner at the same ground speed.
        var heavy = mount.Reins.Gallop < 9;
        var light = !heavy && !mount.Footing.Hooves;
        var response = heavy ? 17 : light ? 31 : 25;
        var moving = Math.Clamp(speed / Math.Max(0.5, mount.Reins.Walk), 0, 1);
        var pace = Math.Clamp(speed / mount.Reins.Gallop, 0, 1);
        var follow = 1 - Math.Exp(-response * dt);
        var stride = 0.0;
        if (gait != HorseGait.Standing && _sample)
        {
            var period = mount.Gaits.StrideOf(gait);
            _center += (feet - _center) * (1 - Math.Exp(-dt / period));
            var swing = Math.Max(0.10, speed * period * (running ? 0.15 : 0.085));
            var depth = running ? light ? 0.060 : heavy ? 0.033 : 0.050 : heavy ? 0.032 : 0.023;
            stride = depth * moving * Math.Tanh((feet - _center) / swing);
        }
        _sample = false;
        _beat += (stride - _beat) * follow;
        _stride += (_beat - _stride) * follow;

        // A push loads the hind feet, braking settles the haunches. Isolate
        // the change in speed so a constant pace has no permanent squat.
        _travel += (speed - _travel) * (1 - Math.Exp(-(heavy ? 4 : 7) * dt));
        var change = Math.Clamp((speed - _travel) / Math.Max(0.7, 0.22 * mount.Reins.Gallop), -1, 1);
        var load = Math.Clamp(Math.Max(speed, _travel) / mount.Reins.Gallop, 0, 1);
        var sit = (change < 0 ? 0.060 : 0.035) * (heavy ? 1.35 : 1) * load * Math.Abs(change);
        _braking += (sit - _braking) * follow;
        _yield += (_stride - _braking - _yield) * follow;
        var turning = Math.IEEERemainder(heading - _heading, 2 * Math.PI) / dt;
        var lead = Math.Clamp(turning * (heavy ? 0.065 : 0.042), -0.075, 0.075) * moving;
        Yaw += (lead - Yaw) * (1 - Math.Exp(-(heavy ? 6 : 10) * dt));
        _heading = heading;

        var target = floor + _yield;
        var closing = (target - _previous) / dt;
        _previous = target;
        var rise = (floor - _floor) / dt;
        var off = _free > 0;
        if (!off && _recovery <= 0 && running && speed > 3 && terrain is { } pv
            && _rise > 1 && rise <= 1 && rise >= -1
            && pv.HeightAt(-2) < pv.Mid && pv.HeightAt(2) < pv.Mid)
        {
            // At a fast gallop the ground itself drops away at nearly
            // gravity. Adding the full stride velocity then doubles the
            // height of the arc when the rear feet happen to push off.
            var fast = Math.Clamp((speed - 8) / 4, 0, 1);
            var launch = closing + (rise - closing) * fast;
            // A light runner low in its stride has a longer push left.
            // Return a share of that compression at the lip. A squat
            // from braking must never count as a spring.
            if (light && fast > 0)
            {
                var compressed = Math.Max(0, -_yield - _braking);
                launch += fast * 0.38 * Math.Sqrt(2 * Leaping.Gravity * compressed);
            }
            _velocity = launch - 0.5 * Leaping.Gravity * dt
                + (light ? 0.37 : heavy ? 0.36 : 0.23) + (1 - pace) * 0.98;
            _free = dt;
            _impact = 0;
        }
        if (off)
        {
            // While clear of the crest, only gravity turns the rise into
            // a fall. The moving suspension catches it on the way down.
            var next = _floor + Lift + dt * (_velocity - 0.5 * Leaping.Gravity * dt);
            _velocity -= Leaping.Gravity * dt;
            _free += dt;
            // The legs can meet the ground before the body reaches it.
            // Carry the offset and relative velocity into one damped dip.
            // Compare averages over the same frame. The end velocity
            // alone can signal contact while the gap is still opening.
            var incoming = closing - (_velocity + 0.5 * Leaping.Gravity * dt);
            if (next < target - 0.01 || _free >= 0.08 && incoming > 0 && next - target <= incoming * 0.065)
            {
                _free = 0;
                _recovery = 0.85;
                _impact = Math.Clamp(incoming + 0.5 * Leaping.Gravity * dt, 0, 3);
                // A missed frame must not drive the feet through the ground.
                _reach = Math.Max(-0.01, next - target);
            }
            else target = next;
        }
        if (_recovery > 0)
        {
            var since = 0.85 - _recovery;
            var rate = heavy ? 11 : 12;
            target += (_reach + (rate * _reach - _impact) * since) * Math.Exp(-rate * since);
            _recovery -= dt;
        }
        Lift = target - floor;
        _rise = rise;
        _floor = floor;
    }
}
