// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the floor is asked when she comes down there once more, minutes later: in the meantime anybody may have dug, felled or built, and the trap is gone.</summary>
internal sealed partial class HuntFloor
{
    /// <summary>Ground that is so much higher or lower than she left it is somebody else's work.</summary>
    private const float DugBy = 0.8f;
    private bool _more;

    /// <summary>The posts that still stand.</summary>
    private IReadOnlyList<WorldPosition> Standing => _more ? [] : trap.Posts;

    /// <summary>All of it is looked at again, as the first time a little in each step. The trap has been taken away.</summary>
    internal void LooksOnceMore()
    {
        (Known, _more, _look, _solids, _next) = (false, true, null, null, 0);
        _cold.Clear();
        Array.Clear(_stands);
    }

    /// <summary>So high is the ground there. Her own craters she gets over, so they don't count, now as in the fight; what somebody else has dug or put there does.</summary>
    private void Finds(int i, int k, float high)
    {
        if (!_more)
        {
            _heights[i, k] = high;
            return;
        }
        if (Height(Cell(i, k)) is { } left && Math.Abs(high - left) <= DugBy) return;
        _heights[i, k] = high;
        // Metre by metre too, as where she digs herself.
        Changed(Cell(i, k), Every);
    }

    /// <summary>Everywhere she can come down with open wings, the nearest to where the trap stood first.</summary>
    internal IReadOnlyList<Vector3> Places()
    {
        List<Vector3> all = [];
        if (!Known) return all;
        for (var i = 0; i <= 2 * Cells; i++)
            for (var k = 0; k <= 2 * Cells; k++)
                if (_lands[i, k]) all.Add(Cell(i, k) with { Y = Height(Cell(i, k)) ?? _heights[i, k]!.Value });
        return [.. all.OrderBy(at => DragonPrey.Flat(at - _middle))];
    }

    /// <summary>Something of the players' own is there.</summary>
    internal bool IsTaken(Vector3 feet) => place.Taken(HuntTrap.At(trap.Bait, feet));
}
