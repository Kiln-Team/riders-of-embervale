// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What stands about a place, in the metres of her flight, laid out in squares: some thousand things are asked for hundreds of times in one step, each time for a few metres of land only.</summary>
internal sealed class OwnBoxes
{
    /// <summary>A square's side; and what is wider than this to each side of its middle is looked at every time.</summary>
    private const float Cell = 16, Wide = 8;

    private readonly (Vector3 Min, Vector3 Max)[] _all;
    private readonly List<int> _wide = [];
    /// <summary>The things square by square, and where each square begins.</summary>
    private readonly int[] _sorted = [], _from = [];
    private readonly int _left, _low, _across, _deep;

    internal OwnBoxes(IReadOnlyList<HuntSolid> solids, Func<Kiln.WorldPosition, Vector3> off)
    {
        _all = new (Vector3, Vector3)[solids.Count];
        var (left, right, low, high) = (int.MaxValue, int.MinValue, int.MaxValue, int.MinValue);
        var cells = new (int X, int Z)[_all.Length];
        for (var i = 0; i < _all.Length; i++)
        {
            var (min, max) = _all[i] = (off(solids[i].Min), off(solids[i].Max));
            if (!(max.X - min.X <= 2 * Wide && max.Z - min.Z <= 2 * Wide))
            {
                _wide.Add(i);
                cells[i] = (int.MinValue, 0);
                continue;
            }
            var (x, z) = cells[i] = (Of((min.X + max.X) / 2), Of((min.Z + max.Z) / 2));
            (left, right, low, high) = (Math.Min(left, x), Math.Max(right, x), Math.Min(low, z), Math.Max(high, z));
        }
        if (left > right) return;
        (_left, _low, _across, _deep) = (left, low, right - left + 1, high - low + 1);
        _from = new int[_across * _deep + 1];
        foreach (var (x, z) in cells)
            if (x != int.MinValue) _from[(z - low) * _across + x - left + 1]++;
        for (var i = 1; i < _from.Length; i++) _from[i] += _from[i - 1];
        _sorted = new int[_from[^1]];
        var next = (int[])_from.Clone();
        for (var i = 0; i < cells.Length; i++)
            if (cells[i].X != int.MinValue) _sorted[next[(cells[i].Z - low) * _across + cells[i].X - left]++] = i;
    }

    internal ReadOnlySpan<(Vector3 Min, Vector3 Max)> All => _all;

    private static int Of(float at) => (int)MathF.Floor(at / Cell);

    /// <summary>All that reaches into that piece of land, however high.</summary>
    internal void Near(float left, float right, float low, float high, List<(Vector3 Min, Vector3 Max)> into)
    {
        into.Clear();
        foreach (var i in _wide) Adds(i);
        if (_sorted.Length == 0) return;
        var (x0, x1) = (Math.Max(Of(left - Wide) - _left, 0), Math.Min(Of(right + Wide) - _left, _across - 1));
        var (z0, z1) = (Math.Max(Of(low - Wide) - _low, 0), Math.Min(Of(high + Wide) - _low, _deep - 1));
        if (x0 > x1) return;
        for (var z = z0; z <= z1; z++)
            for (var i = _from[z * _across + x0]; i < _from[z * _across + x1 + 1]; i++) Adds(_sorted[i]);

        void Adds(int i)
        {
            ref readonly var one = ref _all[i];
            if (one.Min.X <= right && one.Max.X >= left && one.Min.Z <= high && one.Max.Z >= low) into.Add(one);
        }
    }
}
