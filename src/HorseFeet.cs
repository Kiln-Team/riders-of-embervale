// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>What the game itself knows of a body's feet: whether the ground carries it, or the water. Read where the game keeps how a body moves right now.</summary>
internal sealed class HorseFeet
{
    private const string Moves = "DynamicLocomotion", State = "state";
    /// <summary>The game's numbers for a body in a jump or a fall, and for one that swims (keen::ecs::LocomotionState).</summary>
    private const byte Falling = 2, Swimming = 9;
    private const int Near = 128;
    private int _at = -1;
    private bool _looked;

    /// <summary>The front of what the game keeps there. This is asked several times in every step, and the whole of it would be a new copy each time.</summary>
    [InlineArray(Near)]
    private struct Front { private byte _first; }

    /// <summary>Null when this game doesn't say.</summary>
    internal bool? InAir(EntityId horse) => Of(horse) is { } state ? state == Falling : null;

    /// <summary>It floats: the water is deeper than minSwimWaterDepth in blocks/creatures.json.</summary>
    internal bool Swims(EntityId horse) => Of(horse) == Swimming;

    private byte? Of(EntityId horse)
    {
        if (!World.Available || !GameTypes.Available) return null;
        if (!_looked)
        {
            _looked = true;
            if (GameTypes.Find(Moves)?.Field(State) is { Type.Size: 1 } field) _at = field.Offset;
        }
        if (_at < 0) return null;
        if (_at < Near && World.TryRead<Front>(horse, Moves, out var front)) return front[_at];
        return World.ReadBytes(horse, Moves) is { } bytes && bytes.Length > _at ? bytes[_at] : null;
    }
}
