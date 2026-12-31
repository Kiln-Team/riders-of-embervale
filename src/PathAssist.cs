// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// Ridden (and follower) auto-pathing assist on top of <see cref="GroundSense"/>:
/// auto-hops verified ledges (> 0.85 m .. hop_max), applies a strictly bounded non-accumulating shoulder nudge (<= max_nudge_deg)
/// with immediate rider override, and supplies a smooth stopping-distance speed cap before impassable walls and cliffs.
/// On open ground nothing changes.
/// </summary>
internal sealed class PathAssist
{
    /// <summary>Height above the lip at the top of a short assisted hop, in metres.</summary>
    internal const double Clearance = 0.25;
    private const double HopCooldownSeconds = 0.70;
    private const double NudgeInRate = 18.0, NudgeOutRate = 10.0;
    /// <summary>Rider rein stick input above which the rider's opposite turn immediately overrides any nudge.</summary>
    internal const double RiderOverrideRein = 0.25;

    private double _nudgeDeg;
    private double _hopCooldown, _hopAge;
    private double? _landing;
    private bool _tookOff;
    internal bool Stepping => _landing.HasValue;
    internal double? Rise { get; private set; }

    /// <summary>Current absolute steering nudge in degrees (for diagnostics and tests).</summary>
    internal double NudgeDeg => _nudgeDeg;

    internal void Reset() => (_nudgeDeg, _hopCooldown, _landing, Rise) = (0, 0, null, null);

    /// <summary>On the first confirmed airborne step the native jump has already moved.
    /// Spend only the remaining rise, then leave gravity and collisions to the game.
    /// Resume the gait directly only on a prompt landing at the verified height.</summary>
    internal JumpWatch.Moment Observe(JumpWatch.Moment moment, double y, double dt)
    {
        Rise = null;
        if (_landing is not { } floor) return moment;
        _hopAge += dt;
        if (moment == JumpWatch.Moment.Landed && _tookOff && _hopAge <= 0.85 && Math.Abs(y - floor) <= 0.25)
        {
            _landing = null;
            return JumpWatch.Moment.None;
        }
        if (moment is JumpWatch.Moment.Fell or JumpWatch.Moment.Landed
            || _hopAge > (_tookOff ? 0.85 : JumpWatch.TakeOffSeconds + dt) || !double.IsFinite(y))
            _landing = null;
        else if (moment == JumpWatch.Moment.TookOff && !_tookOff)
        {
            if (y < floor - 2.5 || y > floor + Clearance)
            {
                _landing = null;
                return moment;
            }
            _tookOff = true;
            var left = Math.Max(0, floor + Clearance - y);
            Rise = Math.Sqrt(2 * Leaping.Gravity * left) + Leaping.Gravity * SaddleTick.Moved(dt) / 2;
        }
        return moment;
    }

    /// <summary>What it surely slows by, of all it can.</summary>
    internal static double Brakes(double brakeAccel) => 0.80 * Math.Max(4.0, brakeAccel);

    /// <summary>Stopping-distance speed cap before a loaded wall or cliff; null when no braking is needed.</summary>
    internal static double? BrakingCap(in GroundReading terrain, double pace, double brakeAccel, bool riderJumped, bool enabled)
    {
        if (!enabled || riderJumped || terrain.Hazard == GroundHazard.None) return null;
        var a = Brakes(brakeAccel);
        // Reserve stopping margin + PullBuild ramp & 1-step order latency so the body comes to rest smoothly before the edge.
        var dist = Math.Max(0, terrain.HazardDistance - 1.6 - Math.Abs(pace) * 0.14);
        return Math.Sqrt(Math.Max(0, 2 * a * dist));
    }

    /// <summary>Applies bounded shoulder nudge and verified auto-hop to an unassisted <see cref="HandlingOrder"/>.</summary>
    internal HandlingOrder Apply(
        in HandlingOrder unassisted,
        in GroundReading terrain,
        double pace,
        double reinInput,
        bool riderJumped,
        bool airborne,
        double dt,
        Mount mount,
        bool enabled)
    {
        if (dt > 0) _hopCooldown = Math.Max(0, _hopCooldown - dt);

        if (airborne && Rise is { } up) return unassisted with { Rise = up, Lift = 0 };
        if (!enabled || airborne || unassisted.Move == Vector2.Zero || pace < -0.1 || riderJumped || unassisted.Jump
            || terrain.Hazard != GroundHazard.None || Math.Abs(reinInput) > RiderOverrideRein
            || Vector2.Dot(unassisted.Move, unassisted.Look) < 0.99f)
        {
            _nudgeDeg = 0;
            if (!_tookOff && (riderJumped || unassisted.Jump)) _landing = null;
            return unassisted;
        }

        var maxDeg = mount.Path.MaxNudgeDeg;
        var wantDeg = terrain.NudgeSign * maxDeg * Math.Clamp(terrain.NudgeStrength, 0, 1);
        if (terrain.AutoHop || Math.Sign(wantDeg) == -Math.Sign(_nudgeDeg) && wantDeg != 0) _nudgeDeg = 0;
        if (wantDeg == 0) DecayNudge(dt);
        else if (dt > 0) _nudgeDeg += (wantDeg - _nudgeDeg) * (1 - Math.Exp(-NudgeInRate * dt));

        var order = unassisted;
        if (Math.Abs(_nudgeDeg) >= 0.05)
        {
            // Rotate ONLY this step's output vector relative to the unassisted order: never accumulates into Handling.Heading!
            var rad = _nudgeDeg * (Math.PI / 180.0);
            order = order with { Move = RotateYaw(order.Move, rad), Look = RotateYaw(order.Look, rad) };
        }

        // Verified auto-hop over ledges > 0.85 m .. hop_max (never on ordinary <= 0.85 m voxel steps; landing + headroom verified in GroundSense).
        if (terrain.AutoHop && terrain.LandingY is { } landing && _hopCooldown <= 0 && pace >= mount.Reins.Walk * 0.75)
        {
            order = order with { Jump = true };
            _hopCooldown = HopCooldownSeconds;
            (_landing, _hopAge, _tookOff) = (landing, 0, false);
        }

        return order;
    }

    private void DecayNudge(double dt)
    {
        if (dt <= 0 || _nudgeDeg == 0) return;
        _nudgeDeg *= Math.Exp(-NudgeOutRate * dt);
        if (Math.Abs(_nudgeDeg) < 0.05) _nudgeDeg = 0;
    }

    /// <summary>Rotates a world XZ unit vector (X, Z) clockwise by <paramref name="yawRad"/> (+right, matching Handling's yaw convention).</summary>
    private static Vector2 RotateYaw(Vector2 v, double yawRad)
    {
        if (v == Vector2.Zero) return v;
        var (sin, cos) = Math.SinCos(yawRad);
        return new((float)(v.X * cos + v.Y * sin), (float)(-v.X * sin + v.Y * cos));
    }
}
