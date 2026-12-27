// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// Knows from what the rider presses which of the ride's keys they mean. Each counts once, in the step in which it is complete, and what is held on from before means nothing.
/// Movement, sprint and jump come with the game's own input, so changed keys and controllers work; interact comes from the rider's game as a word of its own, for a server can't see it.
/// </summary>
internal sealed class DragonRideKeys
{
    private ulong _last;
    private PressedKey _was;
    private bool _begun;

    /// <summary>What they mean with what has gone down since a moment ago. Their own game asks the same, so that the key on their screen answers at once.</summary>
    internal static RideKey Means(PressedKey was, PressedKey now)
    {
        bool Goes(PressedKey keys) => (now & keys) == keys && (was & keys) != keys;
        return Goes(PressedKey.Jump) ? RideKey.Beat
            : Goes(PressedKey.Sprint | PressedKey.Back) ? RideKey.Rein
            : Goes(PressedKey.Sprint | PressedKey.Forward) ? RideKey.Spur
            : Goes(PressedKey.Left) ? RideKey.RollLeft
            : Goes(PressedKey.Right) ? RideKey.RollRight
            : Goes(PressedKey.Interact) ? RideKey.Hold : RideKey.None;
    }

    /// <param name="holds">The rider's game says that interact is down.</param>
    internal RideKey Read(in PlayerInputSample keys, bool holds)
    {
        const PressedKey interact = PressedKey.Interact;
        if (keys.Status != PlayerInputStatus.Fresh || (keys.Fields & PlayerInputFields.Move) == 0)
        {
            var before = _was;
            _was = _was & ~interact | (holds ? interact : 0);
            return Means(before & interact, _was & interact);
        }
        var stick = float.IsFinite(keys.Move.X) && float.IsFinite(keys.Move.Y) ? keys.Move : Vector2.Zero;
        var fast = (keys.Fields & PlayerInputFields.Sprint) != 0 && (keys.Held & PlayerInputButtons.Sprint) != 0;
        var beats = keys.SampleStep > _last && (keys.Fields & PlayerInputFields.Jump) != 0 && (keys.Pressed & PlayerInputButtons.Jump) != 0;
        var now = PressedKeys.Of(stick, fast, beats, holds);
        var means = Means(_begun ? _was : now & ~interact | _was & interact, now);
        // Each beat comes as a press of its own.
        (_last, _was, _begun) = (Math.Max(_last, keys.SampleStep), now & ~PressedKey.Jump, true);
        return means;
    }
}
