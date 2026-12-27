// SPDX-License-Identifier: MIT
// What passes between the server and the rider of a wild dragon. The server sends how the ride is and which key it asks for; the rider's game says when that is on the screen, and when
// interact goes down and up, which no server sees. Everything else a rider presses comes with the game's own input.
using Kiln;

namespace WarHorse;

/// <summary>Server to the rider: the ride as it is now. Sent when something of it changes.</summary>
internal sealed record DragonRideView : INetMessage<DragonRideView>
{
    internal static readonly DragonRideView Nothing = new();
    private const int MostGripsDrawn = 8;

    public DragonRidePhase Phase { get; init; } = DragonRidePhase.Over;
    /// <summary>As <see cref="HorseHudMessage.Pack"/> packs shares; and what it was when the ride began.</summary>
    public byte Stamina { get; init; }
    public byte Full { get; init; } = HorseHudMessage.Full;
    public byte Grips { get; init; }
    public byte MostGrips { get; init; }
    /// <summary>The key that is asked for; its number is 0 when none is.</summary>
    public int Prompt { get; init; }
    public RideKey Key { get; init; }
    public ushort WindowMs { get; init; }
    /// <summary>Interact has to stay down.</summary>
    public bool Holds { get; init; }
    /// <summary>What became of the last prompt, and which one it was.</summary>
    public RideAnswer Answer { get; init; }
    public int Answered { get; init; }
    /// <summary>Bars at the top and the bottom, and the game's own display away: a cinema shot runs.</summary>
    public bool Cinema { get; init; }

    internal bool Shows => Phase is not (DragonRidePhase.Boards or DragonRidePhase.Over);

    public void Encode(NetWriter w) => w.Byte((byte)Phase).Byte(Stamina).Byte(Full).Byte(Grips).Byte(MostGrips).Int32(Prompt).Byte((byte)Key).Int32(WindowMs).Bool(Holds)
        .Byte((byte)Answer).Int32(Answered).Bool(Cinema);

    public static DragonRideView Decode(ref NetReader r) => new()
    {
        Phase = (DragonRidePhase)r.Byte(),
        Stamina = r.Byte(),
        Full = r.Byte(),
        Grips = Math.Min(r.Byte(), (byte)MostGripsDrawn),
        MostGrips = Math.Min(r.Byte(), (byte)MostGripsDrawn),
        Prompt = r.Int32(),
        Key = (RideKey)r.Byte(),
        WindowMs = (ushort)Math.Clamp(r.Int32(), 0, ushort.MaxValue),
        Holds = r.Bool(),
        Answer = (RideAnswer)r.Byte(),
        Answered = r.Int32(),
        Cinema = r.Bool(),
    };
}

/// <summary>What the rider's game says.</summary>
internal enum RideWord : byte
{
    /// <summary>The prompt with this number is on the screen.</summary>
    Seen,
    /// <summary>Interact went down, and up again.</summary>
    Holds, LetsGo,
    /// <summary>The answer to <see cref="DragonRidePhase.Boards"/>: this game can draw the keys, and the number says how its player wants the ride (<see cref="RideTaste"/>).</summary>
    Ready,
}

/// <summary>The rider's game to the server.</summary>
internal sealed record DragonRideWord(RideWord Word, int Prompt = 0) : INetMessage<DragonRideWord>
{
    public void Encode(NetWriter w) => w.Byte((byte)Word).Int32(Prompt);
    public static DragonRideWord Decode(ref NetReader r) => new((RideWord)r.Byte(), r.Int32());
}
