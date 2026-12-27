// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The server to everybody near: how one of the two harpoon throwers is, and its chain. Said when anything about it changes, while somebody turns it some ten times a second, and once a second besides, so that whoever comes late
/// or misses one is right again. Where the chain's ends are in a picture each player's own game works out (<see cref="ChainPicture"/>).
/// </summary>
/// <param name="Index">0: at the post with the core that arrows go for.</param>
/// <param name="Top">The thrower and its chain, as creatures; and she whom it is for.</param>
/// <param name="Pivot">The place both turn about.</param>
/// <param name="Ahead">Which way they stand: radians from +z on by way of +x.</param>
internal readonly record struct HarpoonView(byte Index, EntityId Top, EntityId Chain, EntityId Dragon, WorldPosition Pivot, float Ahead) : INetMessage<HarpoonView>
{
    /// <summary>The same chain once more, only its glow. None: this server has none.</summary>
    internal EntityId Glow { get; init; }
    /// <summary>There is none any more.</summary>
    internal bool Over { get; init; }
    internal ThrowerDoes Does { get; init; }
    /// <summary>Seconds it has done so.</summary>
    internal float In { get; init; }
    /// <summary>Somebody stands at it; and it is this player.</summary>
    internal bool Taken { get; init; }
    internal bool Own { get; init; }
    /// <summary>The way whoever stands at it looks, or did last.</summary>
    internal Vector3 Looks { get; init; } = Vector3.UnitZ;

    internal ChainDoes Chained { get; init; }
    internal float ChainIn { get; init; }
    internal float ChainLasts { get; init; }
    /// <summary>Another number for each bolt.</summary>
    internal ushort Shot { get; init; }
    /// <summary>The way the bolt has left, while it flies; its age is <see cref="ChainIn"/>.</summary>
    internal Vector3 Way { get; init; } = Vector3.UnitZ;
    /// <summary>The place in her it sits in (<see cref="ChainHold.All"/>).</summary>
    internal byte Sits { get; init; }
    /// <summary>From the pivot to where a bolt that missed has ended, and to the ground under that, up.</summary>
    internal Vector3 Ended { get; init; }
    internal float Under { get; init; } = -ChainNumbers.PivotHigh;
    /// <summary>The way the burst chain whips over the ground.</summary>
    internal Vector3 Strip { get; init; } = Vector3.UnitZ;
    /// <summary>How hard she pulls at it, and how hot it is: 0 to 1.</summary>
    internal float Pull { get; init; }
    internal float Heat { get; init; }
    /// <summary>The first chain pulls at her left, and on that side she lies then.</summary>
    internal bool Left { get; init; }

    /// <summary>Whether a server can have meant it.</summary>
    internal bool Sound => Index < 2 && Enum.IsDefined(Does) && Enum.IsDefined(Chained) && Sits < ChainHold.All.Count && float.IsFinite(Ahead) && In is >= 0 and < 1e5f && ChainIn is >= 0 and < 1e5f && ChainLasts is >= 0 and < 1e3f
        && Pull is >= 0 and <= 1 && Heat is >= 0 and <= 1 && One(Looks) && One(Way) && One(Strip) && Ended.LengthSquared() < 200 * 200 && Under is > -200 and < 200 && double.IsFinite(Pivot.X + Pivot.Y + Pivot.Z);
    private static bool One(Vector3 way) => Math.Abs(way.LengthSquared() - 1) < 0.02f;

    public void Encode(NetWriter w)
    {
        w.Byte(Index).Byte((byte)((Over ? 1 : 0) | (Taken ? 2 : 0) | (Own ? 4 : 0) | (Left ? 8 : 0))).Byte((byte)Does).Byte((byte)Chained).Entity(Top).Entity(Chain).Entity(Dragon).Position(Pivot).Single(Ahead).Entity(Glow).Single(In).Single(ChainIn).Single(ChainLasts)
            .UInt16(Shot).Byte(Sits).Byte(Share(Pull)).Byte(Share(Heat)).Single(Under);
        foreach (var way in (Vector3[])[Looks, Way, Ended, Strip]) w.Single(way.X).Single(way.Y).Single(way.Z);
    }

    public static HarpoonView Decode(ref NetReader r)
    {
        var (index, says, does, chain) = (r.Byte(), r.Byte(), (ThrowerDoes)r.Byte(), (ChainDoes)r.Byte());
        return new(index, r.Entity(), r.Entity(), r.Entity(), r.Position3(), r.Single())
        {
            Glow = r.Entity(), Over = (says & 1) != 0, Taken = (says & 2) != 0, Own = (says & 4) != 0, Left = (says & 8) != 0, Does = does, Chained = chain, In = r.Single(), ChainIn = r.Single(), ChainLasts = r.Single(),
            Shot = r.UInt16(), Sits = r.Byte(), Pull = r.Byte() / 255f, Heat = r.Byte() / 255f, Under = r.Single(), Looks = Three(ref r), Way = Three(ref r), Ended = Three(ref r), Strip = Three(ref r),
        };
    }

    private static byte Share(float much) => (byte)Math.Round(255 * Math.Clamp(much, 0, 1));
    private static Vector3 Three(ref NetReader r) => new(r.Single(), r.Single(), r.Single());
}

/// <summary>From the game of whoever stands at a thrower: they shoot, the way they look in that picture; or they let go of it.</summary>
/// <param name="Looks">Null: they let go.</param>
internal readonly record struct HarpoonWord(Vector3? Looks) : INetMessage<HarpoonWord>
{
    public void Encode(NetWriter w)
    {
        w.Byte(Looks is null ? (byte)0 : (byte)1);
        if (Looks is { } looks) w.Single(looks.X).Single(looks.Y).Single(looks.Z);
    }

    // What is no way at all is a letting go: nobody is kept at a thrower by it.
    public static HarpoonWord Decode(ref NetReader r) => r.Byte() != 1 || new Vector3(r.Single(), r.Single(), r.Single()) is var way && way.LengthSquared() is not (> 0.5f and < 1.5f) ? default : new(Vector3.Normalize(way));
}

/// <summary>The server's answer, sent once to whoever shot, even if they have since left the thrower.
/// Missed by zero with no measurement means a plain miss, for example into the ground.</summary>
internal readonly record struct HarpoonReply(HarpoonCame Came, float Metres = 0) : INetMessage<HarpoonReply>
{
    public void Encode(NetWriter w) => w.Byte((byte)Came).Single(Metres);
    public static HarpoonReply Decode(ref NetReader r) => new((HarpoonCame)r.Byte(), r.Single());
}
