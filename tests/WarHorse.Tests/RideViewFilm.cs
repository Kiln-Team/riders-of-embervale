// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse.Tests;

/// <summary>One unobstructed orbit for the film, after the mount-up blend. The look and base vertical field of view
/// are the player's. Model Kiln's target speed and easing (camera/motion.h, ease.h), with local, on-time delivery.</summary>
internal sealed class RideViewFilm
{
    private readonly CameraProfile _profile;
    private readonly GroundCamera _steps;
    private readonly AirCamera? _camera;
    private readonly RideFeel _feel;
    private readonly List<(double At, AirKick Kick)> _pushes = [];
    private Vector3? _previous;
    private Vector3 _velocity;
    private double _now, _back, _pull, _degrees, _opening;

    internal RideViewFilm(Mount mount, RideFeel feel = RideFeel.Full, float scale = 1)
    {
        _profile = SaddlePolicy.Steady(BodyFraming.Orbit(new EntityId(2048), mount.CameraBounds, scale, viewAngleDegrees: 55));
        _steps = new(mount);
        _camera = _steps.Camera(feel);
        _feel = feel;
    }

    internal (Vector3 Eye, Vector3 Forward, double Degrees) Step(Vector3 feet, Quaternion body, Vector3 forward,
        double pace, HorseGait gait, double phase, bool landed, double dt = 1.0 / 60, double fov = 55)
    {
        var pivot = feet + Vector3.Transform(_profile.OffsetLocal, body) + Vector3.UnitY * _profile.OffsetWorldY;
        if (_camera is null) return (pivot - forward * _profile.Distance, forward, fov);
        _now += dt;
        if (_previous is { } before && dt > 0)
            _velocity = Vector3.Lerp(_velocity, (pivot - before) / (float)dt, (float)(1 - Math.Exp(-dt / 0.1)));
        _previous = pivot;
        var row = _camera.At(_velocity.Length());
        Ease(ref _back, ref _pull, row.Back, dt, _camera.Eases);
        Ease(ref _degrees, ref _opening, row.Opens, dt, _camera.Eases);
        var eye = pivot - forward * (float)(_profile.Distance + _back);
        if (_feel == RideFeel.Full)
        {
            var hit = _steps.Step(dt, gait, new RideMotion(pace, phase < 0 ? null : phase, landed));
            if (hit != default) _pushes.Add((_now, hit));
            var up = Math.Abs(forward.Y) < 1 ? Vector3.Normalize(Vector3.UnitY - forward * forward.Y) : Vector3.UnitZ;
            for (var i = _pushes.Count - 1; i >= 0; i--)
            {
                var (at, kick) = _pushes[i];
                if (_now - at >= kick.Rises + kick.Falls) _pushes.RemoveAt(i);
                else eye += (up * (float)kick.Up - forward * (float)kick.Back) * (float)kick.At(_now - at);
            }
        }
        return (eye, forward, fov + _degrees);
    }

    private static void Ease(ref double value, ref double rate, double to, double dt, double seconds)
    {
        var w = 4.744 / seconds;
        var b = rate + w * (value - to);
        var e = Math.Exp(-w * dt);
        value = to + (value - to + b * dt) * e;
        rate = b * e - w * (value - to);
    }
}
