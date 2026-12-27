// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>
/// How often a rider may strike. The game takes one blow of a blade from somebody in the air: it counts them, takes none while that number isn't 0, and puts it back to 0 once they stand on the ground.
/// Whoever sits on a horse never stands there, so their first blow was their last until they got off. For a rider the number goes back to 0 before the game reads it.
/// </summary>
internal static class AirBlows
{
    /// <summary>The program of the game that reads the number and counts. A player's own game runs it too, ahead of the server, so it has to be done on both sides.</summary>
    internal const string Program = "player_control_action_sequence";
    internal const string State = "PlayerState";

    /// <summary>Where the number is, asked of the running game, or -1.</summary>
    internal static int Ask() =>
        GameTypes.Available && GameTypes.Find("keen::ecs::" + State)?.AllFields.Where(f => f.Name == "airborneMeleeAttacksCount" && f.Type.Resolved.Size == 1).Select(f => (int?)f.Offset).FirstOrDefault() is { } at ? at : -1;

    /// <summary>The number has to go back to 0: they ride, and the game has counted. <paramref name="state"/> is only read.</summary>
    internal static bool Counted(AimTold told, ref byte state, int at) => at >= 0 && told.Pose != 0 && Unsafe.Add(ref state, at) != 0;
}

/// <summary>Where the game keeps what somebody is in, one bit each, with the bit for standing on the ground; and which keys they hold, with those of a blow and those of a weapon's own skill.</summary>
internal sealed record BlowFooting(int States, ulong Ground, int Keys, ulong Blow, ulong Skill)
{
    /// <summary>Asked of the running game, or null.</summary>
    internal static BlowFooting? Ask()
    {
        if (!GameTypes.Available) return null;
        static int? At(string type, string name, int size) => GameTypes.Find("keen::ecs::" + type)?.AllFields.Where(f => f.Name == name && f.Type.Resolved.Size >= size).Select(f => (int?)f.Offset).FirstOrDefault();
        static ulong Bits(string type, Func<string, bool> which) => (GameTypes.Find(type)?.EnumValues ?? []).Where(v => which(v.Name) && v.Value is >= 0 and < 64).Aggregate(0UL, (all, v) => all | 1UL << (int)v.Value);
        static bool Named(string value, string key) => value == key || value.StartsWith(key + "_", StringComparison.Ordinal);
        const string keys = "keen::ecs::PlayerInputType";
        var (ground, blow, skill) = (Bits("keen::actor::StateFlag", n => n == "Grounded"), Bits(keys, n => Named(n, "MainhandAction")), Bits(keys, n => Named(n, "SpecialAbility")));
        return ground != 0 && blow != 0 && skill != 0 && At(OnTheGround.Actor, "currentState", 8) is { } states && At(OnTheGround.Input, "fromClient", 8) is { } client && At("ClientPlayerInputData", "digitalInput", 8) is { } held
            ? new(states, ground, client + held, blow, skill) : null;
    }
}

/// <summary>
/// The heavy blow of a rider. For the key held down a weapon has one blow for the ground, the heavy one, and one for the air. A rider is in the air to the game: it took the other one, and as that led over into the heavy
/// blow all the same, only without the mark of the weapon its hit asks for, the heavy blow played and met nobody.
/// So a rider with a blade in hand and the key of a blow down stands on the ground for as long as the one program runs that chooses, and not a moment longer. That program says that it writes what somebody is in, so the
/// game lets no other one read it meanwhile: nobody lands by it, falls or takes a step, in the saddle or in flight, where it is just the same.
/// Whoever holds a bow, a staff or a wand is left out, and so is a weapon's own skill: the game has some for the ground alone, a leap for one.
/// </summary>
internal sealed class OnTheGround
{
    internal const string Actor = "Actor", Input = "PlayerInput";
    private readonly ConcurrentDictionary<EntityId, byte> _stand = new();
    private volatile bool _follows;

    /// <summary>Somebody was put there and not taken off yet: what follows the game's choice has to run, whoever still rides by then.</summary>
    internal bool Holds => !_stand.IsEmpty;

    /// <summary>Before the game chooses. <paramref name="input"/> is only read. Nobody is put there before <see cref="TakesOff"/> has run once, or again when it failed to: it is a stage of its own and can be off alone.</summary>
    internal void Puts(EntityId who, AimTold told, ref byte actor, ref byte input, BlowFooting at)
    {
        if (!_follows || told.Pose == 0 || told.Arms < AimArms.Shield) return;
        var keys = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref input, at.Keys));
        ref var states = ref Unsafe.Add(ref actor, at.States);
        var now = Unsafe.ReadUnaligned<ulong>(ref states);
        if ((keys & at.Blow) == 0 || (keys & at.Skill) != 0 || (now & at.Ground) != 0) return;
        if (!_stand.TryAdd(who, 1))
        {
            _follows = false;
            return;
        }
        Unsafe.WriteUnaligned(ref states, now | at.Ground);
    }

    /// <summary>After it, whatever has become of them: whoever was put there is taken off again. What else the game changed stays.</summary>
    internal void TakesOff(EntityId who, ref byte actor, BlowFooting at)
    {
        if (!_follows) _follows = true;
        if (_stand.IsEmpty || !_stand.TryRemove(who, out _)) return;
        ref var states = ref Unsafe.Add(ref actor, at.States);
        Unsafe.WriteUnaligned(ref states, Unsafe.ReadUnaligned<ulong>(ref states) & ~at.Ground);
    }
}
