// SPDX-License-Identifier: MIT
// What passes between the game of whoever holds a trap and the server. The client says where it would stand and how it is turned; the server judges that very place and answers.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Where a trap would stand.</summary>
/// <param name="Yaw">Degrees: the way she will look, from the net to the bait and on.</param>
internal readonly record struct TrapPose(WorldPosition Bait, float Yaw)
{
    internal Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(Yaw));

    /// <summary>As good as the same place: nobody has to be asked again.</summary>
    internal bool IsNear(in TrapPose other, double metres, double degrees) =>
        Math.Abs(Bait.X - other.Bait.X) < metres && Math.Abs(Bait.Z - other.Bait.Z) < metres && Math.Abs(MathF.IEEERemainder(Yaw - other.Yaw, 360)) < degrees;
}

/// <summary>Client to server: could it stand there? Or, with <see cref="Sets"/>: put it there.</summary>
internal sealed record TrapAsk(uint Number, TrapPose Pose, bool Sets) : INetMessage<TrapAsk>
{
    public void Encode(NetWriter w) => w.UInt32(Number).Position(Pose.Bait).Single(Pose.Yaw).Bool(Sets);

    public static TrapAsk Decode(ref NetReader r) => new(r.UInt32(), new(r.Position3(), r.Single()), r.Bool());

    /// <summary>A client can send anything.</summary>
    internal bool Sound => double.IsFinite(Pose.Bait.X + Pose.Bait.Y + Pose.Bait.Z) && float.IsFinite(Pose.Yaw);
}

/// <summary>A thing in the way: what it is, and the box around it.</summary>
internal readonly record struct TrapMark(TrapThing Is, WorldPosition Middle, Vector3 Half);

/// <summary>Server to client: what the judge says about the place that was asked about.</summary>
internal sealed record TrapSays : INetMessage<TrapSays>
{
    public uint Number { get; init; }
    public TrapPose Pose { get; init; }
    public TrapNo No { get; init; }
    /// <summary>It stands: the item is spent, and nothing more is shown.</summary>
    public bool Laid { get; init; }
    /// <summary>The knot is beside the first post, on the left of whoever looks at the bait from the front; else beside the other.</summary>
    public bool KnotFirst { get; init; } = true;
    /// <summary>How much higher than the bait the ground is under the two posts, the one to that left first.</summary>
    public float FirstUp { get; init; }
    public float OtherUp { get; init; }
    /// <summary>What the bait really lies on.</summary>
    public double Ground { get; init; }
    /// <summary><see cref="TrapVerdict.Where"/> and <see cref="TrapVerdict.Much"/>.</summary>
    public WorldPosition? Where { get; init; }
    public float Much { get; init; }
    public IReadOnlyList<TrapMark> Marks { get; init; } = [];

    internal static TrapSays Of(TrapAsk ask, TrapVerdict verdict, bool laid = false)
    {
        var says = new TrapSays
        {
            Number = ask.Number, Pose = ask.Pose, No = verdict.No, Laid = laid, Ground = verdict.Trap?.Bait.Y ?? ask.Pose.Bait.Y, Where = verdict.Where, Much = (float)verdict.Much,
            Marks = [.. (verdict.Things ?? []).Select(t => new TrapMark(TrapThings.Of(t.Name), new((t.Min.X + t.Max.X) / 2, (t.Min.Y + t.Max.Y) / 2, (t.Min.Z + t.Max.Z) / 2),
                new((float)(t.Max.X - t.Min.X) / 2, (float)(t.Max.Y - t.Min.Y) / 2, (float)(t.Max.Z - t.Min.Z) / 2)))],
        };
        if (verdict.Trap is not { } trap) return says;
        // The knot is always beside the trap's own first post. On the wire the first is the one on that left.
        var ahead = trap.Ahead;
        var first = (trap.Posts[0].X - trap.Bait.X) * ahead.Z - (trap.Posts[0].Z - trap.Bait.Z) * ahead.X > 0;
        var (up, other) = ((float)(trap.Posts[0].Y - trap.Bait.Y), (float)(trap.Posts[1].Y - trap.Bait.Y));
        return says with { KnotFirst = first, FirstUp = first ? up : other, OtherUp = first ? other : up };
    }

    public void Encode(NetWriter w)
    {
        w.UInt32(Number).Position(Pose.Bait).Single(Pose.Yaw).Byte((byte)No).Bool(Laid).Bool(KnotFirst).Single(FirstUp).Single(OtherUp).Double(Ground).Bool(Where is not null).Position(Where ?? default).Single(Much).Byte((byte)Marks.Count);
        foreach (var mark in Marks) w.Byte((byte)mark.Is).Position(mark.Middle).Single(mark.Half.X).Single(mark.Half.Y).Single(mark.Half.Z);
    }

    public static TrapSays Decode(ref NetReader r)
    {
        TrapSays says = new()
        {
            Number = r.UInt32(), Pose = new(r.Position3(), r.Single()), No = (TrapNo)r.Byte(), Laid = r.Bool(), KnotFirst = r.Bool(), FirstUp = r.Single(), OtherUp = r.Single(), Ground = r.Double(),
        };
        var known = r.Bool();
        var where = r.Position3();
        says = says with { Where = known ? where : null, Much = r.Single() };
        var marks = new TrapMark[Math.Min((int)r.Byte(), TrapNumbers.ShowsMost)];
        for (var i = 0; i < marks.Length; i++) marks[i] = new((TrapThing)r.Byte(), r.Position3(), new(r.Single(), r.Single(), r.Single()));
        return says with { Marks = marks };
    }
}
