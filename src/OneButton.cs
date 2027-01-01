// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The game has Sprint and Sneak on one button of a controller, the click of the left stick, and goes by the stick: pushed, a click turns sprint on or off; at rest, it is Sneak. Kiln gives
/// the keys as they are held, so there both go down in one sample. This leaves the one that was meant. With a key for each nothing changes.
/// </summary>
internal sealed class OneButton
{
    /// <summary>
    /// The stick is pushed from here on. On foot the game asks for 0.75, and has who walks slower sneak. In the saddle that would be getting off a walking horse, so here it takes a stick at rest,
    /// or nearly: the click itself pushes it a little.
    /// </summary>
    internal const float Pushed = 0.4f;
    /// <summary>Let go. A worn stick doesn't come back to nothing.</summary>
    private const float Rests = 0.2f;
    private const PlayerInputButtons Both = PlayerInputButtons.Sprint | PlayerInputButtons.Sneak;
    private const PlayerInputFields Needs = PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Sneak;

    private ulong _step;
    private bool _one, _runs, _sneaks;
    private PlayerInputButtons _pressed, _released;

    /// <summary>The sample with what was meant. The same one may be asked for more than once.</summary>
    /// <param name="stays">Sprint stays on after a click, until the next one or until the stick is let go, as on foot. False: as long as the button is down, for what asks to press it.</param>
    internal PlayerInputSample Of(in PlayerInputSample keys, bool stays = true)
    {
        if (keys.Status != PlayerInputStatus.Fresh || (keys.Fields & Needs) != Needs) return keys;
        var stick = keys.Move.Length();
        if (keys.SampleStep > _step)
        {
            _step = keys.SampleStep;
            (_pressed, _released) = (0, 0);
            var pressed = keys.Pressed & Both;
            if (pressed == Both)
            {
                var pushed = stick >= Pushed;
                (_one, _sneaks, _runs) = (true, !pushed, pushed && !(stays && _runs));
                _pressed = _sneaks ? PlayerInputButtons.Sneak : _runs ? PlayerInputButtons.Sprint : 0;
            }
            // One of the two alone: they have a key for each.
            else if (pressed != 0) (_one, _runs, _sneaks) = (false, false, false);
            if (_one)
            {
                var down = (keys.Held & Both) != 0;
                if (_sneaks && !down) (_sneaks, _released) = (false, PlayerInputButtons.Sneak);
                if (_runs && (stays ? !(stick > Rests) : !down)) (_runs, _released) = (false, PlayerInputButtons.Sprint);
            }
        }
        if (!_one) return keys;
        return keys with
        {
            Held = keys.Held & ~Both | (_runs ? PlayerInputButtons.Sprint : 0) | (_sneaks ? PlayerInputButtons.Sneak : 0),
            Pressed = keys.Pressed & ~Both | _pressed,
            Released = keys.Released & ~Both | _released,
        };
    }
}
