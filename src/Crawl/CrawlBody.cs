// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What bends where in a long body, in metres along it (ahead of its place) and over its feet, as it stands on level ground.</summary>
internal sealed record CrawlShape
{
    /// <summary>The middle of its two rows of feet.</summary>
    internal required float Fore { get; init; }
    internal required float Hind { get; init; }
    /// <summary>Where chest and hips bend against its back, and how high its spine is there.</summary>
    internal required float Chest { get; init; }
    internal required float Loins { get; init; }
    internal required float Spine { get; init; }
    internal required float Belly { get; init; }
    internal required Vector2 Neck { get; init; }
    internal required Vector2 Head { get; init; }
    /// <summary>Its tail from the root to the tip: the ends of the parts that bend.</summary>
    internal required IReadOnlyList<Vector2> Tail { get; init; }
    /// <summary>Degrees each of them bends at most.</summary>
    internal required float MostChest { get; init; }
    internal required float MostLoins { get; init; }
    internal required float MostNeck { get; init; }
    internal required float MostTail { get; init; }
    /// <summary>Degrees its tail swings to one side at most, the seconds it takes for it, and which share of that each part of it bends by.</summary>
    internal required (float Most, float In) Swings { get; init; }
    internal required IReadOnlyList<float> SwingShares { get; init; }
    /// <summary>The share of a bend in the ground that chest and hips take: over an edge, and in a corner.</summary>
    internal required (float Edge, float Corner) Shares { get; init; }

    internal static CrawlShape Of(MountPart part)
    {
        var (feet, bends, most, shares) = (part.Numbers("feet", 2), part.Numbers("bends", 2), part.Numbers("most", 4), part.Numbers("swing_shares"));
        var tail = part.Rows("tail", 2);
        if (shares.Length != tail.Length - 1) throw part.Wrong("swing_shares", "needs one for each part of the tail");
        return new()
        {
            Fore = (float)feet[0], Hind = (float)feet[1], Chest = (float)bends[0], Loins = (float)bends[1], Spine = (float)part.Number("spine"), Belly = (float)part.Number("belly"),
            Neck = Point(part.Numbers("neck", 2)), Head = Point(part.Numbers("head", 2)), Tail = [.. tail.Select(Point)],
            MostNeck = (float)most[0], MostChest = (float)most[1], MostLoins = (float)most[2], MostTail = (float)most[3], Shares = CrawlNumbers.Pair(part, "shares"), Swings = CrawlNumbers.Pair(part, "swings"), SwingShares = [.. shares.Select(share => (float)share)],
        };

        static Vector2 Point(double[] at) => new((float)at[0], (float)at[1]);
    }
}

/// <summary>How a body lies on its way: its place and its back against the plane that was felt, and what each part bends by, in radians, over zero its nose up and its tail down. Its tail also swings to a side, over zero to its right: that is given.</summary>
internal struct CrawlPose(int tail)
{
    internal Vector2 Place;
    internal float Pitch, Chest, Loins, Neck, Swing;
    internal readonly float[] Tail = new float[tail];
}

/// <summary>
/// Lays a body along its way as a gecko lies on a rock: both rows of feet are on the ground, however that turns in between, its back is straight from the one to the other, and chest, hips and tail go
/// after the ground under them. There is no other pose for a lip or for the foot of a wall: they come out of the same few lines.
/// </summary>
internal static class CrawlBody
{
    private const int Tries = 3;

    internal static void Lies(CrawlShape body, RollingBall ball, ref CrawlPose pose)
    {
        var stands = (Fore: new Vector2(body.Fore - body.Chest, -body.Spine), Hind: new Vector2(body.Hind - body.Loins, -body.Spine));
        var pitch = ball.Mean(body.Hind, body.Fore);
        float chest = 0, loins = 0, grow = 1;
        Vector2 fore = default, hind = default, at = default, place = default;
        for (var i = 0; i < Tries; i++)
        {
            fore = new Vector2(body.Chest, body.Spine) + Turned(stands.Fore, chest);
            hind = new Vector2(body.Loins, body.Spine) + Turned(stands.Hind, loins);
            var wide = fore - hind;
            grow = Grows(ball, body, wide.Length(), grow);
            var (front, back) = (Ground(ball, body.Fore * grow), Ground(ball, body.Hind * grow));
            at = front - back;
            pitch += MathF.IEEERemainder(MathF.Atan2(at.Y, at.X) - MathF.Atan2(wide.Y, wide.X) - pitch, 2 * MathF.PI);
            place = back - Turned(hind, pitch);
            // Toward a wall the chest comes up before its feet are there, and over an edge it goes down with them.
            chest = Bends(Leads(ball, body.Fore * grow), pitch, body.MostChest);
            loins = Bends(ball.Mean(body.Hind * grow - 0.45f, body.Hind * grow + 0.45f), pitch, body.MostLoins, -1);
        }
        // What stands up between its feet lifts its belly.
        var lift = 0f;
        for (var i = 0; i < ball.Way.Count; i++)
        {
            var p = ball.Way[i];
            if (p.S < body.Hind * grow || p.S > body.Fore * grow) continue;
            var seen = Turned(Under(ball, p) - place, -pitch);
            if (seen.X > body.Loins - 0.2f && seen.X < body.Chest + 0.2f) lift = Math.Max(lift, seen.Y - body.Belly);
        }
        (pose.Place, pose.Pitch, pose.Chest, pose.Loins) = (place + Turned(new(0, lift), pitch), pitch, chest, loins);

        var spine = pose.Place + Turned(new Vector2(body.Chest, body.Spine), pitch);
        var neck = spine + Turned(body.Neck - new Vector2(body.Chest, body.Spine), pitch + chest);
        pose.Neck = Rests(ball, neck, body.Head - body.Neck, About(pitch + chest), body.Head.Y, body.MostNeck, true);

        var hips = pose.Place + Turned(new Vector2(body.Loins, body.Spine), pitch);
        var root = hips + Turned(body.Tail[0] - new Vector2(body.Loins, body.Spine), pitch + loins);
        var turn = About(pitch + loins);
        for (var i = 1; i < body.Tail.Count; i++)
        {
            var part = body.Tail[i] - body.Tail[i - 1];
            turn *= Quaternion.CreateFromAxisAngle(Vector3.UnitY, -pose.Swing * body.SwingShares[i - 1]);
            pose.Tail[i - 1] = Rests(ball, root, part, turn, body.Tail[i].Y, body.MostTail, false);
            root += Turned(part, turn *= About(pose.Tail[i - 1]));
        }

        // Over an edge the back lies between two parts that go down from it, so both bend away from it; in a corner both bend toward it.
        float Bends(float ground, float back, float most, int side = 1)
        {
            var off = MathF.IEEERemainder(ground - back, 2 * MathF.PI);
            return Limited(off * (off * side < 0 ? body.Shares.Edge : body.Shares.Corner), most);
        }
    }

    /// <summary>Its feet are as far apart as they stand, measured straight across whatever lies between them: farther on the ground in a corner.</summary>
    private static float Grows(RollingBall ball, CrawlShape body, float wide, float from)
    {
        float lo = 0.5f, hi = 2.4f;
        // A way that ends is as long as it is.
        for (var i = 0; i < 12; i++)
        {
            var mid = i == 0 ? Math.Clamp(from, lo, hi) : (lo + hi) / 2;
            if ((Ground(ball, body.Fore * mid) - Ground(ball, body.Hind * mid)).Length() < wide) lo = mid;
            else hi = mid;
        }
        return (lo + hi) / 2;
    }

    /// <summary>Where the ground turns up before its feet it looks farther ahead.</summary>
    private static float Leads(RollingBall ball, float fore)
    {
        var here = ball.Mean(fore - 0.45f, fore + 0.45f);
        var ahead = ball.Mean(fore, fore + 1.1f);
        return MathF.IEEERemainder(ahead - here, 2 * MathF.PI) > 0 ? here + MathF.IEEERemainder(ahead - here, 2 * MathF.PI) * 0.7f : here;
    }

    /// <summary>What a part bends by at its root until its end lies as high over the land as it does on level ground. As near as it can to how it is.</summary>
    private static float Rests(RollingBall ball, Vector2 root, Vector2 part, Quaternion turn, float high, float most, bool ahead)
    {
        const int Steps = 10;
        // Bent up it is higher: for what lies ahead that is to the left, for what lies behind to the right.
        var (up, limit) = (ahead ? 1 : -1, most * MathF.PI / 180);
        var last = Off(0);
        var side = last < 0 ? up : -up;
        for (var i = 1; i <= Steps; i++)
        {
            var off = Off(side * limit * i / Steps);
            if (off < 0 == last < 0)
            {
                last = off;
                continue;
            }
            return side * limit * (i - 1 + last / (last - off)) / Steps;
        }
        return side * limit;

        float Off(float bend) => ball.Off(root + Turned(part, turn * About(bend))) - high;
    }

    /// <summary>How steeply it goes down headfirst, 0 to 1: where its chest is, or still where its tail lies.</summary>
    /// <param name="ahead">How far up the plane's ahead and up point.</param>
    internal static float Falls(CrawlShape body, RollingBall ball, float ahead, float up, float s = 0)
    {
        return Math.Max(Steep(body.Chest, body.Fore + 0.6f), Math.Max(Steep(body.Hind - 1, body.Hind), Steep(body.Hind - 2.4f, body.Hind - 1)));

        float Steep(float from, float to)
        {
            var (sin, cos) = MathF.SinCos(ball.Mean(s + from, s + to));
            return Math.Clamp((-(ahead * cos + up * sin) - 0.45f) / 0.3f, 0, 1);
        }
    }

    /// <summary>Metres of free room over its feet where it lies so far on, felt up to its rider's head.</summary>
    internal static float Room(CrawlShape body, RollingBall ball, IRollingLand land, Vector3 ahead, Vector3 up, float s, float high)
    {
        var (front, back) = (Ground(ball, s + body.Fore), Ground(ball, s + body.Hind));
        var along = front - back;
        if (along.LengthSquared() < 0.04f) return high;
        var at = back + along * (-body.Hind / (body.Fore - body.Hind));
        along = Vector2.Normalize(along);
        var over = new Vector2(-along.Y, along.X);
        if (ball.Off(at) is < 0 and var under) at += over * -under;
        at += over * body.Spine;
        var (from, way) = (WallSense.Add(ball.Middle, ahead * at.X + up * at.Y), ahead * over.X + up * over.Y);
        var (right, room) = (Vector3.Cross(up, ahead) * 0.25f, high);
        for (var side = -1; side <= 1; side += 2)
        {
            var free = land.Roll(WallSense.Add(from, right * side), way * (high - body.Spine), 0);
            if (free is { Known: true, Hit: true }) room = Math.Min(room, body.Spine + (free.Inside ? 0 : free.Metres));
        }
        return room;
    }

    private static Vector2 Over(RollingBall ball, float s, float high)
    {
        var p = ball.At(s);
        var beyond = s - p.S;
        var (sin, cos) = MathF.SinCos(Smooth(ball, p.S));
        return p.At + new Vector2(cos, sin) * beyond + new Vector2(-sin, cos) * (high - ball.Radius);
    }

    private static float Smooth(RollingBall ball, float s) => ball.Mean(s - 0.2f, s + 0.2f);
    private static Vector2 Ground(RollingBall ball, float s) => Over(ball, s, 0);
    private static Vector2 Under(RollingBall ball, in WayPoint p)
    {
        var (sin, cos) = MathF.SinCos(Smooth(ball, p.S));
        return p.At + new Vector2(sin, -cos) * ball.Radius;
    }

    internal static Vector2 Turned(Vector2 v, float by)
    {
        var (sin, cos) = MathF.SinCos(by);
        return new(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }

    /// <summary>A bend about its right side, and what of a part of its body turned so is seen from there.</summary>
    private static Quaternion About(float bend) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -bend);
    private static Vector2 Turned(Vector2 v, Quaternion by) => Vector3.Transform(new Vector3(0, v.Y, v.X), by) is var to ? new(to.Z, to.Y) : default;

    private static float Limited(float angle, float degrees) => Math.Clamp(angle, -degrees * MathF.PI / 180, degrees * MathF.PI / 180);
}
