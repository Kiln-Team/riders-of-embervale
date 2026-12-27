// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a ride has to know of the way onto her back while she lies there.</summary>
/// <param name="Sits">Seconds from the first step until they sit on her: from then on she may move.</param>
/// <param name="Ends">And until their body has settled there.</param>
internal readonly record struct DragonClimb(MountSide Side, double Sits, double Ends)
{
    /// <summary>Metres that the ground beside her neck, where they climb, is over the ground at her feet: on a hill her head may lie much higher or lower. 0 on level ground.</summary>
    internal float Up { get; init; }
    /// <summary>They sit there from the first moment on.</summary>
    internal static DragonClimb AtOnce { get; } = new(MountSide.Left, 0, 0);
    /// <summary>For somebody who stands beside her neck already.</summary>
    internal static DragonClimb Beside { get; } = new(MountSide.Left, Mounts.Default.Times.WalkUps[0].Seconds + ClimbsOnWay.SitsAt, Mounts.Default.Times.WalkUps[0].Seconds + ClimbsOnWay.ClipLasts);
}

/// <summary>What the way onto her asks of the land beside her. All places are on her.</summary>
internal interface IClimbLand
{
    /// <summary>How high the ground is there; null: nobody knows.</summary>
    float? Ground(Vector2 at);
    /// <summary>Tar, or water one can't stand in.</summary>
    bool Wet(Vector3 ground);
    /// <summary>Whether somebody gets straight from one place to the other: no rock and no wall is in between.</summary>
    Probe Clear(Vector3 from, Vector3 to);
}

/// <summary>
/// The player's own place while they get onto a dragon that lies there: from where they stand round her to her neck, on foot, and up over it into the seat. The climb is one movement with its two
/// clips (art/dragon/riding.py, `climb`), which are laid on the same numbers (art/dragon/climbway.py): after a change here they have to be made anew. All of it is on her, in real metres of one as big
/// as she is made: X right, Y up, Z ahead of her feet. She lies the same way in both clips there are for that, dazed (<see cref="HuntClips.Dazed"/>) and for her own rider
/// (<see cref="OwnGround.Lie"/>), only her wings and her head don't.
/// </summary>
internal sealed class ClimbsOnWay : IWayOnHer
{
    /// <summary>Seconds after the last step: they sit, and the clip is over. Their place goes up, over to the seat, and turns; and how softly each of that begins and ends.</summary>
    internal const double SitsAt = 1.76, ClipLasts = 2.3, RiseFrom = 0.06, RiseTo = 1.66, CrossFrom = 0.04, CrossTo = 1.68, TurnFrom = 0.40, TurnTo = CrossTo, Ramp = 0.30;
    /// <summary>The first hold of a foot on her: until then they stand on the ground.</summary>
    internal const double FootOn = 0.28;
    /// <summary>From the beginning of the way to her neck to its end. A longer one would be a race: nobody has clips for it.</summary>
    internal const double LongestWalk = 5.4;
    /// <summary>So deep in the room she takes somebody may stand: on the edge of a wing, or anywhere under her neck, for she may have fallen on them. They step out of it first. From deeper in they would go
    /// through all of her.</summary>
    internal const double DeepMost = 1.4;
    /// <summary>So much higher than her neck somebody may be as they set out, or lower than the ground she lies on: whoever stands on her or jumps there is with her, whoever flies over her or stands under
    /// a cliff would be drawn to her through the air. Her neck is taken as high as she lies, never from her picture: it goes up and down as she breathes, and the prompt would come and go with it.</summary>
    internal const float OverHer = 1, UnderHer = 2, NeckHigh = 1.6f;
    /// <summary>On a way as short as this they stand beside her neck already: nothing is looked for there.</summary>
    private const double Beside = 1.2;
    /// <summary>They turn over so many seconds, before and after.</summary>
    private const double Calm = 0.12;
    /// <summary>Half a person's shoulders. On the last metre before her neck they reach out for it, and come nearer than that.</summary>
    private const double Shoulders = 0.28, ReachesOut = 0.9, Touches = -0.1;

    /// <summary>The point on the ground under the seat, and which way her neck goes there: to her left. A climb is written along that.</summary>
    internal static readonly Vector2 Under = new(-0.482f, 3.343f);
    internal const double Neck = -31.6;
    /// <summary>Where the last step ends, to the right of that point and ahead of it, and which way they look then.</summary>
    private static readonly (Vector2 At, double Looks) s_left = (new(-1.03f, 0.30f), 86), s_right = (new(1.06f, 0.18f), -86);

    /// <summary>The room she takes from somebody on foot, in parts without a dent, clockwise as seen from above: her neck with the head, and her body with the wings. Dazed she has the right one
    /// spread out. Measured on her model up to a person's height.</summary>
    private static readonly double[][][] s_dazed =
    [
        [[-1.84, 6.98], [-0.77, 7.36], [0.94, 2.55], [-1.06, 2.55], [-1.56, 4.36]],
        [[-1.4, 2.3], [0.8, 2.6], [9.48, 2.55], [13.2, 2.36], [11.3, -3.5], [-2.98, -3.5], [-4.85, 1.6]],
    ];
    /// <summary>For her own rider she has folded both, and the claws on them stand up ahead of her shoulders.</summary>
    private static readonly double[][][] s_lies =
    [
        [[-1.12, 7.16], [-0.8, 7.24], [0.91, 2.55], [-1.02, 2.55], [-1.88, 4.27]],
        [[-3.9, 2.75], [-1.2, 2.55], [3.9, 2.55], [4.3, -1.5], [0.17, -3.7], [-4.3, -1.1]],
        [[-3.95, 3.95], [-3.5, 3.95], [-2.7, 3.1], [-2.2, 2.5], [-4.2, 2.5]],
        [[2.5, 2.6], [3.3, 3.45], [3.7, 3.45], [4.1, 2.6]],
    ];

    /// <summary>Those one goes round, and as far as one never comes into her.</summary>
    private readonly record struct Room(MountOutline[] Wide, MountOutline[] Bare)
    {
        // The stable window asks for them again and again, and there are only as many sizes as a server has had.
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<(bool Lies, float Size), Room> s_all = new();
        internal static Room Of(bool lies, float size) => s_all.GetOrAdd((lies, size), static one => Of(one.Lies ? s_lies : s_dazed, one.Size));

        private static Room Of(double[][][] parts, float size)
        {
            MountOutline[] all = [.. parts.Select(part => new MountOutline([.. part.Select(c => new[] { c[0] * size, c[1] * size })]))];
            return new([.. all.Select(one => one.Wider(Shoulders))], [.. all.Select(one => one.Wider(Touches))]);
        }
    }

    private readonly FootWay _foot;
    private readonly float[] _heights;
    private readonly Vector2 _stand;
    private readonly Slope _slope;

    internal MountSide Side { get; }
    internal WalkUp Walk => _foot.Walk;
    internal double Metres => _foot.Metres;
    /// <summary>Where the way turns, from its beginning to its end.</summary>
    internal IReadOnlyList<Vector2> Corners { get; }
    internal double Sits => Walk.Seconds + SitsAt;
    internal double Ends => Walk.Seconds + ClipLasts;
    internal DragonClimb Climb => new(Side, Sits, Ends) { Up = Vector3.Transform(Foot.At, _slope.Tilt).Y };
    /// <summary>From here on they are in the seat, and stay there.</summary>
    internal double Arrives => Walk.Seconds + CrossTo;
    bool IWayOnHer.Sits(double t) => t >= Arrives;
    /// <summary>They are on their way up: neither on the ground nor on her.</summary>
    public bool Hangs(double t) => t > Walk.Seconds + FootOn && t < Sits;

    /// <summary>Where they stand on the ground beside her neck, on her, and which way they look there.</summary>
    public (Vector3 At, double Yaw) Foot => (new(_stand.X, _heights[^1], _stand.Y), _foot.Stand);

    /// <summary>The clip of their body at a moment; null: it is over.</summary>
    public string? Clip(double t) => t < Walk.Seconds ? MountTimes.UpClip(Side, Walk) : t < Ends ? ClipOf(Side) : null;
    internal static string ClipOf(MountSide side) => side == MountSide.Left ? "dragon_climb" : "dragon_climb_right";

    /// <param name="sidles">So much of the way is out of the room she takes.</param>
    private ClimbsOnWay(MountSide side, List<Vector2> way, double sidles, Vector3 start, Quaternion facing, Slope slope, Func<Vector2, float?> ground)
    {
        (Side, Corners, _stand, _slope) = (side, [.. way], way[^1], slope);
        _foot = new(Mounts.Default.Times, Sides.Out(side), way, slope.Tilt * facing, Neck + (side == MountSide.Left ? s_left : s_right).Looks, Calm, sidles);
        // The ground under the way: from where they stand now, and never in a jump up a ledge she lies beside.
        var last = Math.Clamp(ground(_stand) ?? 0, -LedgeMost, LedgeMost);
        _heights = new float[1 + Math.Max(1, (int)Math.Ceiling(Metres / LooksEvery))];
        for (var i = 0; i < _heights.Length; i++)
        {
            var share = i / (float)(_heights.Length - 1);
            var line = start.Y + (last - start.Y) * share;
            _heights[i] = i == 0 ? start.Y : i == _heights.Length - 1 ? last : ground(MountOutline.On(way, MountOutline.Length(way) * share)) is { } there && MathF.Abs(there - line) < LedgeMost ? there : line;
        }
    }
    /// <summary>Metres from one look at the ground under the way to the next; and how much higher or lower it may be than the line from here to there.</summary>
    private const double LooksEvery = 0.6;
    private const float LedgeMost = 0.7f;

    /// <summary>The way for somebody who stands there; null: it is too long, or they stand too deep in the room she takes.</summary>
    /// <param name="lies">For her own rider, with both wings folded; or dazed.</param>
    /// <param name="start">Where they stand, and <paramref name="facing"/> how, on her.</param>
    /// <param name="ground">How high the ground is at a place on her; null: nobody knows.</param>
    /// <param name="slope">Hers.</param>
    /// <param name="size">Hers, times what she is made as.</param>
    internal static ClimbsOnWay? Plan(bool lies, Vector3 start, Quaternion facing, Func<Vector2, float?> ground, Slope slope = default, float size = 1) =>
        WaysTo(lies, start, size) is [var one, ..] ? new(one.Side, one.Way, one.Sidles, start, facing, slope, ground) : null;

    /// <summary>The same in the world as it is: on the other side where something stands in the way on this one, or where one can't stand beside her.</summary>
    /// <returns>Yes, with the way; No: there is none; Later: the world hasn't said yet.</returns>
    internal static Probe Plan(bool lies, Vector3 start, Quaternion facing, IClimbLand land, Slope slope, float size, out ClimbsOnWay? way)
    {
        way = null;
        foreach (var one in WaysTo(lies, start, size).OrderBy(one => one.Metres > Beside && IsBad(one.Way[^1])))
        {
            ClimbsOnWay plan = new(one.Side, one.Way, one.Sidles, start, facing, slope, land.Ground);
            var free = plan.IsFree(land);
            if (free == Probe.No) continue;
            if (free == Probe.Yes) way = plan;
            return free;
        }
        return Probe.No;

        // Over the edge of a cliff, or in tar.
        bool IsBad(Vector2 stand) => land.Ground(stand) is not { } y || MathF.Abs(y) > LedgeMost || land.Wet(new(stand.X, y, stand.Y));
    }

    private Probe IsFree(IClimbLand land)
    {
        var all = MountOutline.Length([.. Corners]);
        if (all <= Beside) return Probe.Yes;
        var (from, gone) = (new Vector3(Corners[0].X, _heights[0], Corners[0].Y), 0.0);
        for (var i = 1; i < Corners.Count; i++)
        {
            gone += (Corners[i] - Corners[i - 1]).Length();
            Vector3 to = new(Corners[i].X, Height(gone / all), Corners[i].Y);
            if (land.Clear(from, to) is var free && free != Probe.Yes) return free;
            from = to;
        }
        return Probe.Yes;
    }

    /// <summary>Whether there is a way up from here, as far as she herself goes.</summary>
    internal static bool Reaches(bool lies, Vector3 from, float size = 1) => WaysTo(lies, from, size).Count > 0;

    /// <summary>To both sides of her neck, the shorter one first: whoever stands beside it gets on there.</summary>
    private static List<(MountSide Side, List<Vector2> Way, double Sidles, double Metres)> WaysTo(bool lies, Vector3 start, float size)
    {
        List<(MountSide Side, List<Vector2> Way, double Sidles, double Metres)> all = [];
        if (!(start.Y >= -UnderHer && start.Y <= NeckHigh * size + OverHer)) return all;
        var (room, from) = (Room.Of(lies, size), new Vector2(start.X, start.Z));
        var inside = room.Wide.Any(one => one.Depth(from) > 0);
        foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
            if (WayTo(room, from, Stand(side, size), [.. s_before.Select(out_ => Stand(side, size, out_))]) is { } way && MountOutline.Length(way) is var length && length <= LongestWalk)
                all.Add((side, way, inside && way.Count > 2 ? (way[1] - from).Length() : 0, length));
        // As long as each other: the right one, as it has always been.
        if (all is [var left, var right] && right.Metres <= left.Metres) all.Reverse();
        return all;
    }

    /// <summary>The way on foot round one that lies there dazed to another place beside her, seen from above. Null: they stand too deep in the room she takes, or not where she lies.</summary>
    /// <param name="sidles">So much of it is out of that room.</param>
    internal static List<Vector2>? Round(Vector3 start, Vector2 stand, float size, out double sidles)
    {
        sidles = 0;
        if (!(start.Y >= -UnderHer && start.Y <= NeckHigh * size + OverHer)) return null;
        var (room, from) = (Room.Of(lies: false, size), new Vector2(start.X, start.Z));
        if (WayTo(room, from, stand, []) is not { } way) return null;
        if (way.Count > 2 && room.Wide.Any(one => one.Depth(from) > 0)) sidles = (way[1] - from).Length();
        return way;
    }

    /// <summary>Beside her neck, where the last step ends; or so many metres straight out from there.</summary>
    internal static Vector2 Stand(MountSide side, float size = 1, float out_ = 0) => OnHer((side == MountSide.Left ? s_left : s_right).At + new Vector2(Sides.Out(side) * out_, 0)) * size;
    /// <summary>Whoever comes along her neck, from before her head, turns to it here. Without such a place there was no way for them: her neck is straight there, and has no corner to go round.</summary>
    private static readonly float[] s_before = [0.45f, 0.7f];

    /// <summary>A place to the right of the point under the seat and ahead of it, along her neck, as one on her.</summary>
    internal static Vector2 OnHer(Vector2 along)
    {
        var (sin, cos) = Math.SinCos(Neck * Math.PI / 180);
        return Under + new Vector2((float)(along.X * cos + along.Y * sin), (float)(along.Y * cos - along.X * sin));
    }

    /// <summary>In so many directions they look for the way out of her.</summary>
    private const int Around = 24;

    private static List<Vector2>? WayTo(Room room, Vector2 from, Vector2 stand, Vector2[] before)
    {
        if (!Shut(from, stand)) return [from, stand];
        // Under her neck, pressed against her, or on the edge of a wing: first straight out, to whichever side the rest of the way is short.
        var inside = !IsOut(from);
        Vector2[] outs = inside ? [.. Outs()] : [];
        if (inside && outs.Length == 0) return null;
        Vector2[] places = [from, .. outs, .. room.Wide.SelectMany(one => one.Turns).Concat(before).Where(IsOut), stand];
        return MountOutline.Shortest(places, (a, b) => inside && a == from ? !outs.Contains(b) : Shut(a, b)) is { } way ? [from, .. way] : null;

        bool IsOut(Vector2 at) => room.Wide.All(one => one.Depth(at) <= 0);

        // The nearest places in every direction that are outside all of her: her neck and her wings meet in a fold, and straight out of the one may be into the other.
        IEnumerable<Vector2> Outs()
        {
            for (var i = 0; i < Around; i++)
            {
                var (sin, cos) = Math.SinCos(i * 2 * Math.PI / Around);
                for (var far = 0.1; far < DeepMost + 0.01; far += 0.1)
                {
                    var at = from + new Vector2((float)(far * sin), (float)(far * cos));
                    if (!IsOut(at)) continue;
                    yield return at;
                    break;
                }
            }
        }

        bool Shut(Vector2 a, Vector2 b)
        {
            if (b != stand) return room.Wide.Any(one => one.Crosses(a, b));
            var length = (b - a).Length();
            var near = length <= ReachesOut ? a : Vector2.Lerp(b, a, (float)(ReachesOut / length));
            return near != a && room.Wide.Any(one => one.Crosses(a, near)) || room.Bare.Any(one => one.Crosses(near, b));
        }
    }

    /// <summary>Where they are at a moment, on her.</summary>
    /// <param name="seat">Where the seat is on her then: she breathes.</param>
    public AttachmentOffset At(double t, in AttachmentOffset seat)
    {
        if (t >= Arrives) return seat;
        var c = t - Walk.Seconds;
        if (c < 0)
        {
            var (at, share, looks) = _foot.On(t);
            return new(new(at.X, Height(share), at.Y), _slope.Upright(looks, 0));
        }
        var rise = (float)MountTimes.Run(c, RiseFrom, RiseTo, Ramp, Ramp);
        var cross = (float)MountTimes.Run(c, CrossFrom, CrossTo, Ramp, Ramp);
        var turn = (float)MountTimes.Run(c, TurnFrom, TurnTo, Ramp, Ramp);
        var stand = new Vector3(_stand.X, _heights[^1], _stand.Y);
        var place = Vector3.Lerp(stand, seat.Position, cross) with { Y = stand.Y + (seat.Position.Y - stand.Y) * rise };
        return new(place, Quaternion.Normalize(Quaternion.Slerp(_slope.Upright(_foot.After(t), 0), seat.Orientation, turn)));
    }

    private float Height(double share)
    {
        var at = Math.Clamp(share, 0, 1) * (_heights.Length - 1);
        var i = Math.Min((int)at, _heights.Length - 2);
        return _heights[i] + (_heights[i + 1] - _heights[i]) * (float)(at - i);
    }

    // ------------------------------------------------------------------------------------- places on her and on what carries them

    /// <summary>Where the seat is on her now: at <paramref name="place"/> on one at rest, and carried along from there by a slot that was at <paramref name="rest"/> and is at <paramref name="slot"/>.</summary>
    internal static AttachmentOffset Carried(in AttachmentOffset place, in AttachmentOffset rest, in AttachmentOffset slot) => On(slot, Back(rest, place));

    /// <summary>The place on one at rest that such a slot carries to <paramref name="at"/>, on her as she lies.</summary>
    internal static AttachmentOffset AtRest(in AttachmentOffset at, in AttachmentOffset rest, in AttachmentOffset slot) => On(rest, Back(slot, at));

    private static AttachmentOffset On(in AttachmentOffset a, in AttachmentOffset b) =>
        new(a.Position + Vector3.Transform(b.Position, a.Orientation), Quaternion.Normalize(a.Orientation * b.Orientation));

    /// <summary><paramref name="b"/> as seen from <paramref name="a"/>.</summary>
    private static AttachmentOffset Back(in AttachmentOffset a, in AttachmentOffset b)
    {
        var turn = Quaternion.Conjugate(a.Orientation);
        return new(Vector3.Transform(b.Position - a.Position, turn), Quaternion.Normalize(turn * b.Orientation));
    }
}
