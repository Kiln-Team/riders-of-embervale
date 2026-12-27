// SPDX-License-Identifier: MIT
// What the server tells a player's game about the horse on their screen: how much of its health and breath is left, and what it does.
// Shares only, no points: the panel shows none.
using Kiln;

namespace WarHorse;

/// <summary>Which of the two panels a player sees.</summary>
internal enum HorseHudMode : byte
{
    None,
    /// <summary>They sit on it.</summary>
    Riding,
    /// <summary>Their own horse is near, or lies somewhere and needs them.</summary>
    Near,
}

/// <summary>What a horse does that nobody rides, or that a friend rides.</summary>
internal enum HorseDoing : byte { Follows, Waits, Grazes, Fights, Comes, Rests, Hurt, Down, GetsUp, WithFriend, GoesHome }

/// <summary>Server to one player: the horse on their HUD. Sent when something of it changes.</summary>
internal sealed record HorseHudMessage : INetMessage<HorseHudMessage>
{
    internal static readonly HorseHudMessage Nothing = new();

    /// <summary>A share as it travels: 0 is empty, this is full.</summary>
    internal const int Full = 250;

    public HorseHudMode Mode { get; init; }
    public HorseDoing Doing { get; init; }
    /// <summary>The name its owner gave it; empty when it has none.</summary>
    public string Name { get; init; } = "";
    public string Livery { get; init; } = Liveries.Default;
    /// <summary>It wears nothing, not even a bridle: a pegasus without an armour. Its head is shown so too.</summary>
    public bool Bare { get; init; }
    public byte Health { get; init; } = Full;
    /// <summary>Horses get tired on this server: without it there is no bar for the breath.</summary>
    public bool Tires { get; init; }
    public byte Wind { get; init; } = Full;
    /// <summary>Out of breath: no gallop until a good part is back.</summary>
    public bool Spent { get; init; }
    /// <summary>That part: in the air it is another one.</summary>
    public byte Back { get; init; } = Pack(HorseWind.BackAt);

    /// <summary>A bar is only empty at nothing and only full when nothing is missing.</summary>
    internal static byte Pack(double share) =>
        share >= 1 ? (byte)Full : share > 0 ? (byte)Math.Clamp((int)Math.Round(share * Full), 1, Full - 1) : (byte)0;

    internal static double Unpack(byte share) => Math.Min(1, share / (double)Full);

    public void Encode(NetWriter w) =>
        w.Byte((byte)Mode).Byte((byte)Doing).String(Name).String(Livery).Byte(Health).Bool(Tires).Byte(Wind).Bool(Spent).Byte(Back).Bool(Bare);

    public static HorseHudMessage Decode(ref NetReader r) => new()
    {
        Mode = (HorseHudMode)r.Byte(),
        Doing = (HorseDoing)r.Byte(),
        Name = r.String(256),
        Livery = r.String(64),
        Health = r.Byte(),
        Tires = r.Bool(),
        Wind = r.Byte(),
        Spent = r.Bool(),
        Back = r.Byte(),
        Bare = r.Bool(),
    };
}
