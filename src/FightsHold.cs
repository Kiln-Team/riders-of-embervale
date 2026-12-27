// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>
/// What a fight of its own can leave on an animal's body. The game's mind of an enemy says at every step whether its body may go and whether it may turn (CanMove and CanRotate in the body's Actor), and keeps one
/// that stands before its foe from turning. Kiln takes the mind away (the SteeringAgent) as soon as the fight is over, and what it said last stays: called off in such a moment, an animal ran dead straight under its rider, whatever
/// they steered, until it was sent home (seen in a played world on 12-25). A move of the game's own takes the two away as well, for as long as it needs: while one runs nothing is given back.
/// </summary>
internal sealed class FightsHold
{
    private const string Actor = "Actor", Mind = "SteeringAgent", May = "currentAbilityMask", Move = "sequenceRuntimeId", Is = "currentState";
    private const int Near = 3200;
    private int _may = -1, _move = -1, _is = -1;
    private uint _go, _turn;
    private bool _looked;

    /// <summary>The front of what the game keeps of who acts there. It is asked at every step of a ride: no new copy each time.</summary>
    [InlineArray(Near)]
    private struct Front { private byte _first; }

    /// <summary>What a body's abilities have to be: with these two among them. Null when they are, or while a move of the game's runs.</summary>
    internal static uint? Loose(uint may, uint both, bool moves) => moves || (may & both) == both ? null : may | both;

    /// <summary>A body that the game's mind doesn't steer any more may go and turn. True when it couldn't until now.</summary>
    internal bool Loosens(EntityId body) =>
        Looks() && !World.Has(body, Mind) && World.TryRead<Front>(body, Actor, out var front) && Loose(At(front, _may), _go | _turn, At(front, _move) != 0) is { } may && World.WriteRaw(body, Actor, _may, may);

    /// <summary>What the game says of the body right now, for the log.</summary>
    internal string Says(EntityId body)
    {
        if (!Looks() || !World.TryRead<Front>(body, Actor, out var front)) return "the game doesn't say why";
        var (may, move) = (At(front, _may), At(front, _move));
        var state = _is < 0 ? 0 : BitConverter.ToUInt64(((ReadOnlySpan<byte>)front)[_is..]);
        return $"may go: {((may & _go) != 0 ? "yes" : "no")}, may turn: {((may & _turn) != 0 ? "yes" : "no")} ({may:x8}), the game's move: {(move == 0 ? "none" : $"{move:x8}")}, states {state:x}";
    }

    private static uint At(in Front front, int at) => BitConverter.ToUInt32(((ReadOnlySpan<byte>)front)[at..]);

    private bool Looks()
    {
        if (_looked) return _may >= 0;
        if (!World.Available || !GameTypes.Available) return false;
        _looked = true;
        var actor = GameTypes.Find("keen::ecs::" + Actor);
        int? Of(string name) => actor?.AllFields.Where(f => f.Name == name).Select(f => (int?)f.Offset).FirstOrDefault();
        uint Bit(string name) => (GameTypes.Find("keen::actor::AbilityFlag")?.EnumValues ?? []).Where(v => v.Name == name && v.Value is >= 0 and < 32).Aggregate(0u, (all, v) => all | 1u << (int)v.Value);
        (_go, _turn) = (Bit("CanMove"), Bit("CanRotate"));
        if (Of(May) is not (>= 0 and <= Near - 4 and var may) || Of(Move) is not (>= 0 and <= Near - 4 and var move) || _go == 0 || _turn == 0) return false;
        (_may, _move, _is) = (may, move, Of(Is) is >= 0 and <= Near - 8 and var state ? state : -1);
        return true;
    }
}
