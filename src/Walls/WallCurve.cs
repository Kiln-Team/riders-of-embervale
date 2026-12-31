// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>The root path of a clip. Each row gives seconds, two distances in metres, then degrees.
/// Cubic interpolation with a shared tangent at each key and zero slope at a reversal keeps the root
/// from jolting at a key or overshooting the ground.</summary>
internal sealed class WallCurve
{
    private readonly double[][] _keys;
    internal float End => (float)_keys[^1][0];

    internal WallCurve(MountPart part, string name)
    {
        _keys = part.Rows(name, 4);
        if (_keys.Length < 2 || _keys[0][0] != 0) throw part.Wrong(name, "needs a start at 0 and an end");
        for (int i = 0; i < _keys.Length; i++)
            if (_keys[i].Any(x => !float.IsFinite((float)x)) || _keys[i][3] is < 0 or > 90 || i > 0 && _keys[i][0] <= _keys[i - 1][0])
                throw part.Wrong(name, "needs increasing times, metres and angles between 0 and 90");
    }

    internal Vector3 At(float seconds)
    {
        int i = 0;
        while (i + 2 < _keys.Length && _keys[i + 1][0] < seconds) i++;
        var dt = _keys[i + 1][0] - _keys[i][0];
        var t = Math.Clamp((seconds - _keys[i][0]) / dt, 0, 1);
        return new(Sample(1), Sample(2), Sample(3));

        float Sample(int k)
        {
            double Slope(int j) => (_keys[j + 1][k] - _keys[j][k]) / (_keys[j + 1][0] - _keys[j][0]);
            double Tangent(int j)
            {
                if (j == 0 || j == _keys.Length - 1) return 0;
                var a = Slope(j - 1);
                var b = Slope(j);
                return a * b <= 0 ? 0 : 2 * a * b / (a + b);
            }
            double u = 1 - t;
            return (float)(_keys[i][k] * u * u * (1 + 2 * t) + _keys[i + 1][k] * t * t * (1 + 2 * u)
                + dt * t * u * (Tangent(i) * u - Tangent(i + 1) * t));
        }
    }
}
