// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// How somebody goes, told by all of the last second of their way: how fast, where to, and by how much they turn. What lies between two steps of the server says it only roughly. A player's place comes over the net now sooner and now
/// later, so the same even way is none at all in one step and twice as much in the next, and what is a tenth too fast is two metres too far three and a half seconds later. Here a line is laid through all of it, the longer ago the
/// less it counts: how far they had come by when, and where they were heading by when.
/// </summary>
internal struct HuntTrack
{
    /// <summary>After so many seconds a step counts for a third.</summary>
    internal const double Remembers = 0.6;
    /// <summary>Metres after which one can tell a heading.</summary>
    internal const float Tells = 0.15f;

    // Sums over the steps, seconds and metres from now and here on; the same for the pieces of way, as long as each is, and degrees from the last heading on.
    private double _n, _t, _s, _tt, _ts, _m, _u, _h, _uu, _uh, _for;
    private Vector3 _since;
    private float _yaw;

    /// <summary>Metres a second.</summary>
    internal readonly float Fast => _n * _tt - _t * _t is > 1e-6 and var wide ? (float)Math.Max((_n * _ts - _t * _s) / wide, 0) : 0;
    /// <summary>Degrees a second they go round.</summary>
    internal readonly float Rounds => _m * _uu - _u * _u is var wide && wide > 1e-4 * _m * _m ? (float)((_m * _uh - _u * _h) / wide) : 0;
    /// <summary>Where they are heading now.</summary>
    internal readonly float Yaw => _m > 0 ? _yaw + (float)((_h - Rounds * _u) / _m) : _yaw;

    internal void Goes(Vector3 moved, double seconds)
    {
        if (seconds <= 0) return;
        moved.Y = 0;
        var (far, less) = ((double)moved.Length(), Math.Exp(-seconds / Remembers));
        // All of it is so much longer ago and farther back now.
        _ts += -seconds * _s - far * _t + seconds * far * _n;
        _tt += -2 * seconds * _t + seconds * seconds * _n;
        (_t, _s) = (_t - seconds * _n, _s - far * _n);
        (_n, _t, _s, _tt, _ts) = (_n * less + 1, _t * less, _s * less, _tt * less, _ts * less);
        _uh -= seconds * _h;
        _uu += -2 * seconds * _u + seconds * seconds * _m;
        _u -= seconds * _m;
        (_m, _u, _h, _uu, _uh) = (_m * less, _u * less, _h * less, _uu * less, _uh * less);
        (_since, _for) = (_since + moved, _for + seconds);
        if (_since.Length() < Tells) return;
        var (yaw, long_, ago) = (HuntWay.YawOf(_since), (double)_since.Length(), _for / 2);
        var by = _m > 0 ? HuntWay.Off(_yaw, yaw) : 0;
        _uh -= by * _u;
        _h -= by * _m;
        // A piece of way has its heading in its middle.
        (_m, _u, _uu) = (_m + long_, _u - ago * long_, _uu + ago * ago * long_);
        (_yaw, _since, _for) = (yaw, default, 0);
    }
}
