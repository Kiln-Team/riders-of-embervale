// SPDX-License-Identifier: MIT
// What passes between the server and whoever flies their own dragon. How she flies comes with the game's own input; only the keys for her fire no server sees.
using Kiln;

namespace WarHorse;

internal enum OwnDragonShows : byte
{
    Nothing,
    /// <summary>The server asks whether this game can do its part. It answers with <see cref="OwnWord.Ready"/>.</summary>
    Asks,
    Flies,
    /// <summary>On her feet, with them on her back.</summary>
    Stands,
}

/// <summary>Moves currently possible on a ridden dragon, so unavailable moves show no line and do nothing.</summary>
[Flags]
internal enum OwnMoves : byte
{
    None = 0,
    Bite = 1 << 0,
    Swipe = 1 << 1,
    Slam = 1 << 2,
    Tail = 1 << 3,
    Gust = 1 << 4,
    Ground = Bite | Swipe | Slam | Tail | Gust,
}

/// <summary>Server to the rider: how their dragon is. Sent when something of it changes.</summary>
internal sealed record OwnDragonView : INetMessage<OwnDragonView>
{
    internal static readonly OwnDragonView Nothing = new();

    public OwnDragonShows Phase { get; init; }
    /// <summary>As <see cref="HorseHudMessage.Pack"/> packs shares.</summary>
    public byte Stamina { get; init; }
    /// <summary>Out of breath: her wings only carry her, and she lights no fire.</summary>
    public bool Spent { get; init; }
    public bool Burns { get; init; }
    /// <summary>They hold her fire back, and it gathers.</summary>
    public bool Charges { get; init; }
    /// <summary>What is in the middle of their picture while they aim her fire.</summary>
    public OwnMark Mark { get; init; }
    /// <summary>Which key lands her, or that she is on her way down.</summary>
    public OwnLanding Landing { get; init; }

    /// <summary>One of their first flights: they read the keys for it.</summary>
    public bool Learns { get; init; }
    /// <summary>Which fight moves are possible where she is right now.</summary>
    public OwnMoves Moves { get; init; }
    /// <summary>Low-need warning bitmask while riding (<see cref="HorseHudMessage.NeedFlags"/>).</summary>
    public byte NeedFlags { get; init; }

    internal bool Shows => Phase is OwnDragonShows.Flies or OwnDragonShows.Stands;

    public void Encode(NetWriter w) => w.Byte((byte)Phase).Byte(Stamina).Bool(Spent).Bool(Burns).Bool(Charges).Byte((byte)Mark).Byte((byte)Landing).Bool(Learns).Byte((byte)Moves).Byte(NeedFlags);
    public static OwnDragonView Decode(ref NetReader r) => new() { Phase = (OwnDragonShows)r.Byte(), Stamina = r.Byte(), Spent = r.Bool(), Burns = r.Bool(), Charges = r.Bool(), Mark = (OwnMark)r.Byte(), Landing = (OwnLanding)r.Byte(), Learns = r.Bool(), Moves = (OwnMoves)r.Byte(), NeedFlags = r.Remaining > 0 ? r.Byte() : (byte)0 };
}

internal enum OwnWord : byte
{
    Ready,
    /// <summary>The key that aims her fire and holds it back went down, and up again.</summary>
    Aims, Rests,
    /// <summary>Now both are down; and the other one was let go of again. What each of them does is up to <see cref="OwnCharge"/>.</summary>
    Fires, Stops,
    /// <summary>Their game doesn't read their keys any more: the map is open, the chat, a menu, or another window is in front. Whatever they held is over, and it was no letting go.</summary>
    Breaks,
    /// <summary>Attack went down and the other one isn't: she bites.</summary>
    Bites,
}

/// <summary>The rider's game to the server.</summary>
internal sealed record OwnDragonWord(OwnWord Word) : INetMessage<OwnDragonWord>
{
    public void Encode(NetWriter w) => w.Byte((byte)Word);
    public static OwnDragonWord Decode(ref NetReader r) => new((OwnWord)r.Byte());
}
