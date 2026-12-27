// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The player's own place on the horse while they get on or off: where it is at each moment. In metres and turns on the horse,
/// as <see cref="AttachmentOffset"/> has them.</summary>
internal interface IPlaceWay
{
    double Seconds { get; }
    AttachmentOffset At(double t);
    /// <summary>1 as long as they stand on the ground, 0 once they are up on the horse. On a hill a screen draws the horse a little off from where the server has it
    /// (<see cref="HorseSprings"/>): who is on it comes along, who stands beside it doesn't.</summary>
    double OnFoot(double t);
    /// <summary>What another game needs to make the same way.</summary>
    WayNote Note { get; }
}

/// <summary>From where a player stands to the stirrup, round the horse if it is in the way, and up into the saddle.</summary>
internal sealed class ClimbWay : IPlaceWay
{
    /// <summary>With the horse's clips a walk longer than this would be a race (<see cref="MountTimes.LongestWalk"/>).</summary>
    internal const double LongestWalk = 4.8;
    /// <summary>So near to its spot somebody has to stand for a clip that goes round: from farther off its feet would go another way than the body.</summary>
    internal const double RoundFrom = 2.3;

    private readonly FootWay _foot;
    private readonly float _startY, _standY;
    private readonly Slope _slope;
    private readonly Mount _mount;
    private MountTimes MountTimes => _mount.Times;

    internal MountSide Side { get; }
    internal WalkUp Walk => _foot.Walk;
    /// <summary>Where the way turns, and its end.</summary>
    internal IReadOnlyList<Vector2> Corners { get; }
    /// <summary>The metres a player really walks.</summary>
    internal double Metres => _foot.Metres;
    internal string Clip => MountTimes.UpClip(Side, Walk);
    internal double StirrupAt => Walk.Seconds + MountTimes.StirrupAt;
    public double Seconds => Walk.Seconds + MountTimes.SeatedAt;

    public WayNote Note { get; }

    private ClimbWay(Mount mount, MountSide side, List<Vector2> way, Vector3 start, Quaternion facing, float standY, Slope slope)
    {
        _mount = mount;
        var startY = start.Y;
        Note = new(mount, WayKind.Up, side, start, facing, startY, standY, default, slope);
        _slope = slope;
        (Side, _startY, _standY) = (side, startY, standY);
        Corners = way[1..];
        // From here on as somebody sees it who stands upright.
        var outwards = Sides.Out(side);
        _foot = new(MountTimes, outwards, way, slope.Tilt * facing, -outwards * MountTimes.StandYaw);
    }

    /// <summary>Null when the way is too long. <paramref name="start"/> and <paramref name="facing"/>: the player on the horse, right now.</summary>
    internal static ClimbWay? Plan(Mount mount, MountSide side, Vector3 start, Quaternion facing, float standY, Slope slope = default)
    {
        var way = mount.Times.WayTo(side, new(start.X, start.Z));
        return MountOutline.Length(way) > mount.Times.LongestWalk ? null : new ClimbWay(mount, side, way, start, facing, standY, slope);
    }

    public AttachmentOffset At(double t)
    {
        if (t >= Seconds) return MountTimes.Seat;
        var walk = Walk.Seconds;
        if (t < walk)
        {
            var (at, share, looks) = _foot.On(t);
            return new(new Vector3(at.X, (float)(_startY + (_standY - _startY) * share), at.Y), _slope.Upright(looks, 0));
        }
        // From here on the same for everybody: the clip and this were made for each other (art/anim/rider.py, `climb_place`).
        var c = t - walk;
        var ramp = MountTimes.ClimbRamp;
        var rise = MountTimes.Run(c, MountTimes.RiseFrom, MountTimes.RiseTo, ramp, ramp);
        var cross = MountTimes.Run(c, MountTimes.CrossFrom, MountTimes.CrossTo, ramp, ramp);
        var turn = MountTimes.Run(c, MountTimes.TurnFrom, MountTimes.TurnTo, ramp, ramp);
        var seat = MountTimes.Seat.Position;
        var stand = MountTimes.Stand(Side);
        var place = new Vector3((float)(stand.X * (1 - cross)), (float)(seat.Y * rise + _standY * (1 - rise)), (float)(stand.Y + (seat.Z - stand.Y) * cross));
        return new(place, _slope.Upright(turn <= 0 ? _foot.After(t) : Turn((_foot.Stand - Whole(_foot.Stand)) * (1 - turn)), rise));
    }

    public double OnFoot(double t) => 1 - MountTimes.Run(t - Walk.Seconds, MountTimes.RiseFrom - 0.08, MountTimes.StirrupAt, 0.1, 0.1);

    internal static Quaternion Turn(double degrees) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(degrees * Math.PI / 180));

    /// <summary>Which way a body looks, in degrees to the right.</summary>
    internal static double Yaw(Quaternion facing)
    {
        var ahead = Vector3.Transform(Vector3.UnitZ, facing);
        return Degrees(Math.Atan2(ahead.X, ahead.Z));
    }

    private static double Degrees(double radians) => radians * 180 / Math.PI;
    private static double Whole(double degrees) => 360 * Math.Round(degrees / 360);
}

/// <summary>From the saddle to the ground.</summary>
internal interface IWayDown : IPlaceWay
{
    string Clip { get; }
    /// <summary>The side they get off on. Behind the horse it is called the near one, the left.</summary>
    MountSide Side { get; }
    double FeetDownAt { get; }
}

/// <summary>To the ground beside the horse, and two steps back from it to <paramref name="stands"/>.</summary>
/// <param name="sits">Where on it they sit until then; nothing: in the saddle (<see cref="MountTimes.SeatOn"/>).</param>
internal sealed class DownWay(Mount mount, MountSide side, float landY, float standY, Vector2 stands, Slope slope = default, Vector3 sits = default) : IWayDown
{
    private MountTimes MountTimes => mount.Times;
    public MountSide Side { get; } = side;
    public string Clip => MountTimes.DownClip(Side);
    public WayNote Note => new(mount, WayKind.Down, Side, sits, Quaternion.Identity, landY, standY, stands, slope);
    public double FeetDownAt => MountTimes.FeetDownAt;
    public double Seconds => MountTimes.StandsAt;

    public AttachmentOffset At(double t)
    {
        var ramp = MountTimes.DownRamp;
        var drop = MountTimes.Run(t, MountTimes.DropFrom, MountTimes.DropTo, ramp, ramp);
        var aside = MountTimes.Run(t, MountTimes.AsideFrom, MountTimes.AsideTo, ramp, ramp);
        var turn = MountTimes.Run(t, MountTimes.DownTurnFrom, MountTimes.DownTurnTo, ramp, ramp);
        var back = (float)MountTimes.Run(t, MountTimes.BackFrom, MountTimes.BackTo, MountTimes.BackRamp, MountTimes.BackRamp);
        var seat = sits == default ? MountTimes.Seat.Position : sits;
        var land = MountTimes.Land(Side);
        var at = new Vector2((float)(land.X * aside), (float)(seat.Z + (land.Y - seat.Z) * aside)) + (stands - land) * back;
        var y = (float)(seat.Y * (1 - drop) + landY * drop) + (standY - landY) * back;
        return new(new Vector3(at.X, y, at.Y), slope.Upright(ClimbWay.Turn(-Sides.Out(Side) * MountTimes.LandYaw * turn), 1 - drop));
    }

    public double OnFoot(double t) => MountTimes.Run(t, FeetDownAt - 0.35, FeetDownAt, 0.1, 0.1);
}

/// <summary>Back over the croup to the ground behind the horse, for a horse between two walls.</summary>
/// <param name="sits">As for <see cref="DownWay"/>.</param>
internal sealed class BehindWay(Mount mount, float standY, float z, Slope slope = default, Vector3 sits = default) : IWayDown
{
    private MountTimes MountTimes => mount.Times;
    public MountSide Side => MountSide.Left;
    public string Clip => MountTimes.BehindClip;
    public WayNote Note => new(mount, WayKind.Behind, Side, sits, Quaternion.Identity, standY, standY, new(0, z), slope);
    public double FeetDownAt => MountTimes.BehindFeetDownAt;
    public double Seconds => MountTimes.BehindStandsAt;

    public AttachmentOffset At(double t)
    {
        var w = (float)MountTimes.Run(t, MountTimes.BehindFrom, MountTimes.BehindTo, MountTimes.BehindRamp, MountTimes.BehindRamp);
        return new(Vector3.Lerp(sits == default ? MountTimes.Seat.Position : sits, new(0, standY, z), w), slope.Upright(Quaternion.Identity, 1 - w));
    }

    public double OnFoot(double t) => MountTimes.Run(t, FeetDownAt - 0.35, FeetDownAt, 0.1, 0.1);
}

/// <summary>Straight into the saddle from wherever the rider is, for a horse that is already going, and over the back of one that they stand on.</summary>
/// <param name="mount">What it is.</param>
/// <param name="from">Where they are on it.</param>
/// <param name="longer">So many seconds more than <see cref="MountTimes.HurrySeconds"/>.</param>
internal sealed class HurryWay(Mount mount, AttachmentOffset from, float longer = 0) : IPlaceWay
{
    /// <summary>Metres per second over its back.</summary>
    private const float Pace = 4;

    private MountTimes MountTimes => mount.Times;
    public double Seconds => MountTimes.HurrySeconds + longer;
    public WayNote Note => new(mount, WayKind.Hurry, MountSide.Left, from.Position, from.Orientation, longer, 0, default, default);

    /// <summary>For somebody who stands on its back or swims beside it: the farther, the longer.</summary>
    internal static HurryWay Over(Mount mount, AttachmentOffset from) =>
        new(mount, from, Math.Max(0, Vector3.Distance(from.Position, mount.Times.Seat.Position) / Pace - (float)MountTimes.HurrySeconds));

    public AttachmentOffset At(double t)
    {
        if (t >= Seconds) return MountTimes.Seat;
        var w = (float)MountTimes.Run(t, 0, Seconds, Seconds / 2, Seconds / 2);
        return new(Vector3.Lerp(from.Position, MountTimes.Seat.Position, w),
            Quaternion.Normalize(Quaternion.Slerp(from.Orientation, MountTimes.Seat.Orientation, w)));
    }

    public double OnFoot(double t) => 1 - MountTimes.Run(t, 0, Seconds, Seconds / 2, Seconds / 2);
}

/// <summary>How a horse on a hill is tilted: its turn without the direction it looks in. A person on foot stands upright all the same, and leans
/// with the horse only as far as they sit on it. Nothing (the default) on level ground.</summary>
internal readonly record struct Slope
{
    private readonly bool _is;
    private readonly Quaternion _tilt;

    internal Quaternion Tilt => _is ? _tilt : Quaternion.Identity;

    internal Slope(Quaternion tilt)
    {
        // Less than a fifth of a degree is no hill.
        _is = Math.Abs(tilt.W) < 0.9999985f;
        _tilt = _is ? tilt.W < 0 ? Quaternion.Negate(tilt) : tilt : default;
    }

    internal static Slope Of(Quaternion horse) => new(Quaternion.Normalize(Quaternion.Inverse(ClimbWay.Turn(ClimbWay.Yaw(horse))) * horse));

    /// <summary>The turn on the horse of a body that would have <paramref name="turn"/> on a level one.</summary>
    /// <param name="turn">On a level horse.</param>
    /// <param name="sits">0 on foot, 1 in the saddle.</param>
    internal Quaternion Upright(Quaternion turn, double sits) =>
        _is ? Quaternion.Normalize(Quaternion.Slerp(Quaternion.Inverse(_tilt), Quaternion.Identity, (float)sits) * turn) : turn;
}

/// <summary>The two sides of an animal. The places there, seen from above (x right, y ahead), are in <see cref="MountTimes"/>.</summary>
internal static class Sides
{
    /// <summary>-1 to the left, 1 to the right.</summary>
    internal static int Out(MountSide side) => side == MountSide.Left ? -1 : 1;
    internal static MountSide Other(MountSide side) => side == MountSide.Left ? MountSide.Right : MountSide.Left;

    /// <summary>The side a player is on. In front of or behind the horse it is the near one, the left.</summary>
    internal static MountSide Of(Vector3 start) => start.X > 0.15f ? MountSide.Right : MountSide.Left;
}

/// <summary>The room a standing animal takes from somebody who walks round it: its own outline and half a person's shoulders.</summary>
/// <param name="corners">Clockwise, seen from above, without a dent.</param>
internal sealed class MountOutline(double[][] corners)
{
    internal Vector2[] Corners { get; } = [.. corners.Select(corner => new Vector2((float)corner[0], (float)corner[1]))];

    internal bool Sound => Corners.Length > 2 && Depth(default) > 0 && Corners.All(corner => Depth(corner) > -1e-4f);

    internal static double Length(List<Vector2> way)
    {
        var sum = 0.0;
        for (var i = 1; i < way.Count; i++) sum += (way[i] - way[i - 1]).Length();
        return sum;
    }

    internal static Vector2 On(List<Vector2> way, double metres)
    {
        for (var i = 1; i < way.Count; i++)
        {
            var length = (way[i] - way[i - 1]).Length();
            if (metres <= length || i == way.Count - 1)
                return length <= 1e-6f ? way[i] : Vector2.Lerp(way[i - 1], way[i], (float)Math.Clamp(metres / length, 0, 1));
            metres -= length;
        }
        return way[^1];
    }

    /// <summary>How deep a place is inside the outline, metres; negative outside.</summary>
    internal float Depth(Vector2 at)
    {
        var depth = float.MaxValue;
        for (var i = 0; i < Corners.Length; i++) depth = Math.Min(depth, Inside(i, at));
        return depth;
    }

    /// <summary>To just before its nose.</summary>
    internal float Front => Corners.Max(corner => corner.Y);

    /// <summary>The nearest place on the outline itself.</summary>
    internal Vector2 Skin(Vector2 from)
    {
        var (nearest, least) = (Corners[0], float.MaxValue);
        for (var i = 0; i < Corners.Length; i++)
        {
            var (a, along) = (Corners[i], Corners[(i + 1) % Corners.Length] - Corners[i]);
            var at = a + along * Math.Clamp(Vector2.Dot(from - a, along) / along.LengthSquared(), 0, 1);
            if ((from - at).LengthSquared() is var far && far >= least) continue;
            (nearest, least) = (at, far);
        }
        return nearest;
    }

    /// <summary>Metres from there to the outline; 0 inside it.</summary>
    internal float Far(Vector2 from) => Depth(from) >= 0 ? 0 : (from - Skin(from)).Length();

    /// <summary>The nearest place outside, straight out; the same one for whoever is outside already.</summary>
    internal Vector2 Out(Vector2 from)
    {
        if (Depth(from) <= 0) return from;
        var nearest = Enumerable.Range(0, Corners.Length).MinBy(i => Inside(i, from));
        return from + Outward(nearest) * (Inside(nearest, from) + 0.01f);
    }

    /// <summary>Its corners, a finger's breadth farther out: a way may turn there.</summary>
    internal IEnumerable<Vector2> Turns => Corners.Select((c, i) => c + Vector2.Normalize(Outward(i) + Outward((i + Corners.Length - 1) % Corners.Length)) * 0.01f);

    /// <summary>The same one, so much bigger on every side; or smaller, below 0.</summary>
    internal MountOutline Wider(double by) => new([.. Corners.Select((c, i) =>
    {
        var (a, b) = (Outward((i + Corners.Length - 1) % Corners.Length), Outward(i));
        var at = c + (a + b) * (float)(by / (1 + Vector2.Dot(a, b)));
        return new double[] { at.X, at.Y };
    })]);

    /// <summary>The shortest way that doesn't lead through the horse.</summary>
    internal List<Vector2> Around(Vector2 from, Vector2 to)
    {
        List<Vector2> way = [from];
        // Pressed against the horse, or under its neck: first straight out.
        if (Depth(from) > 0) way.Add(from = Out(from));
        way.AddRange(Shortest([from, .. Turns, to], Crosses) ?? [to]);
        return way;
    }

    /// <summary>The shortest way from the first of these places to the last one, over any of the others: those after the first. Null: there is none.</summary>
    /// <param name="shut">Nobody gets straight from the one to the other.</param>
    internal static List<Vector2>? Shortest(Vector2[] nodes, Func<Vector2, Vector2, bool> shut)
    {
        var far = Enumerable.Repeat(double.MaxValue, nodes.Length).ToArray();
        var before = new int[nodes.Length];
        var done = new bool[nodes.Length];
        far[0] = 0;
        for (var n = 0; n < nodes.Length; n++)
        {
            var at = -1;
            for (var i = 0; i < nodes.Length; i++)
                if (!done[i] && far[i] < double.MaxValue && (at < 0 || far[i] < far[at])) at = i;
            if (at < 0) break;
            done[at] = true;
            for (var i = 0; i < nodes.Length; i++)
            {
                var length = far[at] + (nodes[i] - nodes[at]).Length();
                if (done[i] || length >= far[i] || shut(nodes[at], nodes[i])) continue;
                (far[i], before[i]) = (length, at);
            }
        }
        if (far[^1] == double.MaxValue) return null;
        List<Vector2> back = [];
        for (var i = nodes.Length - 1; i > 0; i = before[i]) back.Add(nodes[i]);
        back.Reverse();
        return back;
    }

    /// <summary>Whether the straight line between two places leads through the horse.</summary>
    internal bool Crosses(Vector2 from, Vector2 to)
    {
        float enter = 0, leave = 1;
        for (var i = 0; i < Corners.Length; i++)
        {
            float a = Inside(i, from), b = Inside(i, to);
            if (a <= 0 && b <= 0) return false;
            if (a <= 0) enter = Math.Max(enter, a / (a - b));
            else if (b <= 0) leave = Math.Min(leave, a / (a - b));
        }
        return leave - enter > 1e-4f;
    }

    private float Inside(int edge, Vector2 at) => Vector2.Dot(Corners[edge] - at, Outward(edge));

    private Vector2 Outward(int edge)
    {
        var along = Corners[(edge + 1) % Corners.Length] - Corners[edge];
        // The corners run clockwise seen from above, so outside is on the left of the way along them.
        return Vector2.Normalize(new Vector2(-along.Y, along.X));
    }
}
