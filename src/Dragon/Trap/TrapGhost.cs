// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The trap as whoever holds one sees it before it stands: its posts, net, ropes, cores and bait, and the room she needs, drawn as thin coloured faces. Green where it can stand, red where it can't, grey as long as
/// nobody has looked. What is in the way has a red box round it.</summary>
internal static class TrapGhost
{
    internal static readonly Color Good = new(96, 224, 120, 105), Bad = new(236, 72, 56, 115), Waits = new(214, 210, 196, 70), Mark = new(255, 64, 40, 90);

    /// <summary>All of it, from the bait.</summary>
    /// <param name="says">What the server said last; null: nothing yet, then the ground is thought to be level.</param>
    internal static IReadOnlyList<WorldFace> Draw(in TrapPose pose, WorldPosition origin, TrapSays? says, Color color)
    {
        List<WorldFace> all = [];
        Vector3 From(WorldPosition at) => new((float)(at.X - origin.X), (float)(at.Y - origin.Y), (float)(at.Z - origin.Z));
        var (bait, ahead) = (From(pose.Bait), pose.Ahead);
        Vector3 side = new(ahead.Z, 0, -ahead.X), up = Vector3.UnitY;
        var strong = color.WithAlpha((byte)Math.Min(color.A * 3 / 2, 255));
        var weak = color.WithAlpha((byte)(color.A / 2));

        // The posts lean towards each other, and each has two ropes that hold it, to pegs outside.
        var (firstFoot, otherFoot) = TrapRecord.Posts(pose.Bait, ahead, says?.FirstUp ?? 0, says?.OtherUp ?? 0);
        var (first, other) = (From(firstFoot), From(otherFoot));
        var (firstTop, otherTop) = (first + up * HuntNumbers.PostsHigh - side * Leans, other + up * HuntNumbers.PostsHigh + side * Leans);
        foreach (var (foot, top, out_) in new[] { (first, firstTop, side), (other, otherTop, -side) })
        {
            Beam(all, foot, top, 0.28f, color);
            foreach (var way in new[] { ahead, -ahead }) Beam(all, top - up * 0.8f, foot + out_ * 4.2f + way * 3.4f, 0.05f, color);
        }

        // The net hangs between their tops and sags a little.
        const int across = 10, down = 4;
        Vector3 Knot(int i, int k)
        {
            var part = i / (float)across;
            return Vector3.Lerp(firstTop, otherTop, part) - up * (0.5f + 1.3f * 4 * part * (1 - part) + k * (NetHigh / down));
        }
        for (var i = 0; i <= across; i++)
            for (var k = 0; k <= down; k++)
            {
                if (i < across) Strip(all, Knot(i, k), Knot(i + 1, k), up, 0.09f, color);
                if (k < down) Strip(all, Knot(i, k), Knot(i, k + 1), side, 0.09f, color);
            }

        // From each top a rope runs down to a core, outside its post.
        foreach (var (foot, top, out_) in new[] { (first, firstTop, side), (other, otherTop, -side) })
        {
            var core = foot + out_ * TrapParts.KnotBeyond + up * TrapParts.KnotHigh;
            Beam(all, top - up * 0.3f, core + up * TrapParts.KnotWide, 0.05f, strong);
            Box(all, core, new(TrapParts.KnotWide), ahead, strong);
        }

        // The bait on its stake, and round it the room she needs when she comes down.
        Beam(all, bait, bait + up * TrapParts.BaitHigh, 0.12f, strong);
        Beam(all, bait + up * (TrapParts.BaitHigh - 0.4f) - side * 1.2f, bait + up * (TrapParts.BaitHigh - 0.4f) + side * 1.2f, 0.08f, strong);
        Box(all, bait + up * (TrapParts.BaitHigh - 0.9f) + side * 0.66f, new(0.35f, 0.5f, 0.4f), ahead, strong);
        var (back, front) = (bait - ahead * (HuntNumbers.PostsBehind - 5 * DragonNumbers.MadeAt) + up * 0.25f, bait + ahead * 3 * DragonNumbers.MadeAt + up * 0.25f);
        foreach (var (a, b) in new[] { (back + side * Wings, front + side * Wings), (back - side * Wings, front - side * Wings), (back + side * Wings, back - side * Wings), (front + side * Wings, front - side * Wings) })
            Strip(all, a, b, Vector3.Normalize(Vector3.Cross(b - a, up)), 0.16f, weak);

        foreach (var mark in says?.Marks ?? []) Box(all, From(mark.Middle), mark.Half + new Vector3(0.12f), Vector3.UnitZ, Mark);
        if (says is { Where: { } where, No: TrapNo.Uneven or TrapNo.Land or TrapNo.Shroud }) Beam(all, From(where), From(where) + up * 7, 0.22f, Mark);
        return all;
    }

    /// <summary>Metres: how far the posts lean in, how high the net is, and the half of the room for her wings.</summary>
    internal const float Leans = 1 * DragonNumbers.MadeAt, NetHigh = 7 * DragonNumbers.MadeAt, Wings = HuntTrap.Wings;

    /// <summary>A long square piece from one place to the other.</summary>
    private static void Beam(List<WorldFace> all, Vector3 a, Vector3 b, float half, Color color)
    {
        var way = b - a;
        if (way.LengthSquared() < 1e-6f) return;
        var one = Vector3.Cross(way, MathF.Abs(Vector3.Normalize(way).Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY);
        one = Vector3.Normalize(one) * half;
        var two = Vector3.Normalize(Vector3.Cross(way, one)) * half;
        all.Add(new(a - one - two, way, one * 2, color));
        all.Add(new(a - one + two, way, one * 2, color));
        all.Add(new(a - one - two, way, two * 2, color));
        all.Add(new(a + one - two, way, two * 2, color));
    }

    /// <summary>A flat rope.</summary>
    private static void Strip(List<WorldFace> all, Vector3 a, Vector3 b, Vector3 wide, float width, Color color) => all.Add(new(a - wide * (width / 2), b - a, wide * width, color));

    private static void Box(List<WorldFace> all, Vector3 middle, Vector3 half, Vector3 ahead, Color color)
    {
        Vector3 x = new Vector3(ahead.Z, 0, -ahead.X) * half.X, y = Vector3.UnitY * half.Y, z = ahead * half.Z;
        foreach (var (n, u, v) in new[] { (x, y, z), (y, z, x), (z, x, y) })
        {
            all.Add(new(middle + n - u - v, u * 2, v * 2, color));
            all.Add(new(middle - n - u - v, u * 2, v * 2, color));
        }
    }
}
