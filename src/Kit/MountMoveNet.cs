// SPDX-License-Identifier: MIT
// The keys of a mount's moves on the wire: the rider says which one, the server alone says what comes of it.
using Kiln;

namespace WarHorse;

/// <summary>Rider to server: one of the mount keys was pressed.</summary>
/// <param name="Slot">Which of them, from 1.</param>
/// <param name="Step">A count in the rider's game that only goes up: a word that isn't newer than the last one is no press.</param>
internal sealed record MountMoveWord(byte Slot, ulong Step) : INetMessage<MountMoveWord>
{
    // A late press must never be spent on another kind of mount. Ordinary keys keep their wire values.
    internal bool Dragon { get; init; }
    private const byte DragonKey = 0x80;
    public void Encode(NetWriter w) => w.Byte(Dragon ? (byte)(Slot | DragonKey) : Slot).UInt64(Step);
    public static MountMoveWord Decode(ref NetReader r)
    {
        var key = r.Byte();
        return new((byte)(key & ~DragonKey), r.UInt64()) { Dragon = (key & DragonKey) != 0 };
    }
}

/// <summary>Rider to server: this mount key is still held down. It is said again and again, so that a key whose end nobody heard of doesn't stay down.</summary>
/// <param name="Slot">Which of them, from 1; 0: it was let go.</param>
internal sealed record MountHoldWord(byte Slot, ulong Step) : INetMessage<MountHoldWord>
{
    /// <summary>Milliseconds between two of them, and seconds after the last one until the key counts as let go.</summary>
    internal const long Every = 200;
    internal const double Lasts = 0.7;

    public void Encode(NetWriter w) => w.Byte(Slot).UInt64(Step);
    public static MountHoldWord Decode(ref NetReader r) => new(r.Byte(), r.UInt64());
}

/// <summary>Server to rider: the move of this key is there again in so many seconds.</summary>
internal sealed record MountMoveWait(byte Slot, float Seconds) : INetMessage<MountMoveWait>
{
    public void Encode(NetWriter w) => w.Byte(Slot).Single(Seconds);
    public static MountMoveWait Decode(ref NetReader r) => new(r.Byte(), r.Single());
}

/// <summary>Which of a player's presses count: a real key is neither pressed ten times a second nor the same press twice.</summary>
internal sealed class MovePace
{
    /// <summary>Milliseconds between two presses of one player.</summary>
    internal const long Between = 100;

    private readonly Dictionary<EntityId, (ulong Step, long At)> _players = [];
    private readonly Dictionary<EntityId, ulong> _holds = [];

    internal bool Allows(EntityId player, MountMoveWord word, long now)
    {
        if (word.Slot is < 1 or > KeyMove.Slots) return false;
        if (_players.TryGetValue(player, out var last) && (word.Step <= last.Step || now - last.At < Between)) return false;
        _players[player] = (word.Step, now);
        return true;
    }

    /// <summary>The words of one player about a held key come in their order.</summary>
    internal bool Allows(EntityId player, MountHoldWord word)
    {
        if (word.Slot > KeyMove.Slots || _holds.TryGetValue(player, out var last) && word.Step <= last) return false;
        _holds[player] = word.Step;
        return true;
    }

    internal void Forget(EntityId player)
    {
        _players.Remove(player);
        _holds.Remove(player);
    }

    internal void Clear()
    {
        _players.Clear();
        _holds.Clear();
    }
}
