// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The land round a trap as it was before she tears it up, known a metre apart. What her floor knows is three metres apart: on humps that is half a metre off, and a crater came out that much too flat, or
/// with a wall that much too high. It is asked a little in each step while the trap still stands, from the middle outward, and what a blow needs sooner is asked first. All places are metres from the bait.
/// </summary>
/// <param name="ground">The height of the ground now, looked for from a little over the place asked for.</param>
/// <param name="about">About how high it is there, as far as anybody knows.</param>
internal sealed class HuntLand(Func<Vector3, float?> ground, Func<Vector3, float?> about, Vector3 middle)
{
    /// <summary>So far to each side of the middle it can be known, and so far it is asked ahead of time: a strip runs out beyond that.</summary>
    internal const int Half = 90, Early = 48;
    private const int Side = 2 * Half + 1;
    /// <summary>Asked in one step: what is only looked at ahead of time, and what a blow waits for. After so many times in vain, each from higher up than the last, a place stays unknown.</summary>
    private const int Ahead = 24, Now = 96, Vain = 12;
    private const float Higher = 6;
    /// <summary>What goes up by so much from one metre to the next is no slope any more.</summary>
    private const float Ledge = 1.2f;

    private readonly (int X, int Z) _corner = ((int)MathF.Floor(middle.X) - Half, (int)MathF.Floor(middle.Z) - Half);
    private readonly float[] _high = Unknown();
    private readonly byte[] _vain = new byte[Side * Side];
    private readonly bool[] _waits = new bool[Side * Side];
    private readonly Queue<int> _soon = [];
    /// <summary>How far out everything has been asked, and how far round that square.</summary>
    private int _ring, _on;

    private static float[] Unknown()
    {
        var all = new float[Side * Side];
        Array.Fill(all, float.NaN);
        return all;
    }

    /// <summary>All that is asked ahead of time has been.</summary>
    internal bool Done => _ring > Early;

    /// <param name="most">So many milliseconds of this step.</param>
    internal void Step(double most)
    {
        var began = Stopwatch.GetTimestamp();
        // Four in any case, or a blow that waits for them never comes.
        bool May(int asked, int of) => asked < of && (asked < 4 || asked % 4 != 0 || Stopwatch.GetElapsedTime(began).TotalMilliseconds < most);
        var n = 0;
        for (; _soon.Count > 0 && May(n, Now); n++)
        {
            var one = _soon.Dequeue();
            _waits[one] = false;
            Asks(one);
        }
        for (; !Done && May(n, Ahead); n++) Asks(Next());
    }

    /// <summary>The next one on the square round the middle, and then on the one round that.</summary>
    private int Next()
    {
        var (side, along) = _ring == 0 ? (0, 0) : (_on / (2 * _ring), _on % (2 * _ring) - _ring);
        var (i, k) = side switch { 0 => (along, -_ring), 1 => (_ring, along), 2 => (-along, _ring), _ => (-_ring, -along) };
        if (++_on >= Math.Max(8 * _ring, 1)) (_ring, _on) = (_ring + 1, 0);
        return (k + Half) * Side + i + Half;
    }

    private void Asks(int one)
    {
        if (!float.IsNaN(_high[one]) || _vain[one] >= Vain) return;
        var (i, k) = (one % Side, one / Side);
        // From over what lies next to it towards the middle: a hillside may be far over the bait.
        var (a, b) = (i - Math.Sign(i - Half), k - Math.Sign(k - Half));
        var near = _high[b * Side + a];
        var at = new Vector3(_corner.X + i, middle.Y, _corner.Z + k);
        at.Y = (float.IsNaN(near) ? about(at) ?? middle.Y : near) + Higher * _vain[one];
        if (ground(at) is { } high) _high[one] = high;
        else _vain[one]++;
    }

    /// <summary>Her storm has laid the ground anew so far round that place: that is the land now.</summary>
    internal void Laid(Func<Vector3, float?> made, Vector3 middle, float radius)
    {
        var (x, z) = (middle.X - _corner.X, middle.Z - _corner.Z);
        for (var k = Math.Max((int)MathF.Floor(z - radius), 0); k <= Math.Min((int)MathF.Ceiling(z + radius), Side - 1); k++)
            for (var i = Math.Max((int)MathF.Floor(x - radius), 0); i <= Math.Min((int)MathF.Ceiling(x + radius), Side - 1); i++)
                if ((i - x) * (i - x) + (k - z) * (k - z) <= radius * radius && made(new(_corner.X + i, middle.Y, _corner.Z + k)) is { } high) _high[k * Side + i] = high;
    }

    /// <summary>Everything so far round that place is known, or can't be. What isn't yet is asked next.</summary>
    internal bool Knows(Vector3 at, float round)
    {
        var (x, z) = (at.X - _corner.X, at.Z - _corner.Z);
        var known = true;
        for (var k = Math.Max((int)MathF.Floor(z - round), 0); k <= Math.Min((int)MathF.Ceiling(z + round), Side - 1); k++)
            for (var i = Math.Max((int)MathF.Floor(x - round), 0); i <= Math.Min((int)MathF.Ceiling(x + round), Side - 1); i++)
            {
                var one = k * Side + i;
                if (!float.IsNaN(_high[one]) || _vain[one] >= Vain) continue;
                known = false;
                if (_waits[one]) continue;
                _waits[one] = true;
                _soon.Enqueue(one);
            }
        return known;
    }

    /// <summary>How high it was there. Null: nobody knows.</summary>
    /// <param name="asks">What isn't known yet is asked now.</param>
    internal float? High(Vector3 at, bool asks = false)
    {
        var (x, z) = (at.X - _corner.X, at.Z - _corner.Z);
        var (i, k) = ((int)MathF.Floor(x), (int)MathF.Floor(z));
        if (i < 0 || k < 0 || i >= Side - 1 || k >= Side - 1) return null;
        var one = k * Side + i;
        if (asks) foreach (var corner in (ReadOnlySpan<int>)[one, one + 1, one + Side, one + Side + 1]) Asks(corner);
        var (u, v) = (x - i, z - k);
        var high = float.Lerp(float.Lerp(_high[one], _high[one + 1], u), float.Lerp(_high[one + Side], _high[one + Side + 1], u), v);
        return float.IsNaN(high) ? null : high;
    }

    /// <summary>The same, but between the top of a ledge and its foot the height of the foot: a metre apart nobody can tell where in between it goes down.</summary>
    internal float? Foot(Vector3 at)
    {
        if (High(at) is not { } high) return null;
        var one = ((int)MathF.Floor(at.Z - _corner.Z)) * Side + (int)MathF.Floor(at.X - _corner.X);
        var (a, b, c, d) = (_high[one], _high[one + 1], _high[one + Side], _high[one + Side + 1]);
        var low = Math.Min(Math.Min(a, b), Math.Min(c, d));
        return Math.Max(Math.Max(a, b), Math.Max(c, d)) - low > Ledge ? low : high;
    }
}
