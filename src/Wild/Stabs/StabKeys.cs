// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The rider's keys where each throw has one look (<see cref="IThrowRow.Presses"/>): one press is a lean, and it lasts until that throw is over, also when they let go again. The last one in time
/// counts, so a slip of the finger can still be put right. While there is no sign their keys are just their keys.
/// </summary>
internal sealed class StabKeys
{
    /// <summary>So far the stick has to be pushed for it.</summary>
    internal const double Pressed = 0.5;

    private int _at = -1;

    /// <summary>The side they lean to against this one: -1 left, 1 right, 0 not yet.</summary>
    internal int Side { get; private set; }

    /// <summary>One step.</summary>
    /// <param name="keys">Their walk keys or stick: X to the right.</param>
    /// <param name="at">The number of the throw in the row.</param>
    /// <param name="signed">Its sign is on their screen.</param>
    /// <param name="late">Nobody gets out of its way any more.</param>
    /// <returns>How they lean.</returns>
    internal Vector2 Step(Vector2 keys, int at, bool signed, bool late)
    {
        if (at != _at) (_at, Side) = (at, 0);
        if (signed && !late && Math.Abs(keys.X) >= Pressed) Side = Math.Sign(keys.X);
        return Side != 0 ? new(Side, 0) : signed || late ? default : keys;
    }
}
