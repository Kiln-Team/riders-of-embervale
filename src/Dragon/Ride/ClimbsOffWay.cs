// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A way of the player's own place on a dragon that lies there, onto her back or down from it. All of it is on her, in real metres: X right, Y up, Z ahead of her feet.</summary>
internal interface IWayOnHer
{
    /// <summary>The clip of their body at a moment; null: it is over.</summary>
    string? Clip(double t);
    /// <summary>Where they are at a moment.</summary>
    /// <param name="seat">Where the seat is on her then: she breathes.</param>
    AttachmentOffset At(double t, in AttachmentOffset seat);
    /// <summary>They are in the seat, and stay there.</summary>
    bool Sits(double t);
    /// <summary>Neither on the ground nor on her: whoever is let go now is put on their feet at <see cref="Foot"/>.</summary>
    bool Hangs(double t);
    /// <summary>Where they stand on the ground beside her, and which way they look there.</summary>
    (Vector3 At, double Yaw) Foot { get; }
}

/// <summary>
/// The player's own place while they climb down from a dragon that lies there for them: out of the seat, down her side and onto the ground as it is there, higher or lower than she lies, on a slope or
/// beside a hole. It is one movement with its two clips (art/dragon/riding.py, `get_off`), which are laid on the same numbers (art/dragon/climbway.py): after a change here they have to be made anew.
/// Until their hands begin to slide it is the same everywhere; from there on it goes to the real ground, and is there when their feet are.
/// </summary>
internal sealed class ClimbsOffWay : IWayOnHer
{
    /// <summary>Seconds until both feet stand, and until they stand there upright; when their place begins to go down and aside, and how softly that begins and ends.</summary>
    internal const double StandsAt = 1.60, ClipLasts = 2.9, DropFrom = 0.50, AsideFrom = 0.40, Ramp = 0.30;
    /// <summary>From here on their hands only slide, and their place goes to the ground as it is there.</summary>
    internal const double LandsFrom = 0.92, LandRamp = 0.15;
    /// <summary>Where the ground is lower they go by the thick of her neck while they still lean on it: so far off to the side on the way for every metre, or their arms would go through it.</summary>
    private const float Out = 0.15f;
    /// <summary>Metres the ground may be higher than she lies, or lower: farther down they would have to jump.</summary>
    internal const float HighestGround = 0.9f, LowestGround = 2;
    /// <summary>Where they stand then, to the right of the point under the seat and ahead of it, along her neck, and how many degrees to the right of it they look.</summary>
    private static readonly (Vector2 At, double Looks) s_left = (new(-1.09f, 0.20f), 72), s_right = (new(1.09f, 0.20f), -72);

    /// <summary>Metres from their hips to their feet as they sit, from their feet to their breast and over their head, and half of their shoulders.</summary>
    private const float Hips = 0.5f, Chest = 1.1f, Tall = 1.8f, HalfAPerson = 0.35f;
    /// <summary>So near beside there the ground may be so much higher or lower: else it is an edge, and they would slide off it. And no tar within a step: the game takes hold of whoever touches it.</summary>
    private const float Edge = 0.5f, AStep = 0.8f;

    private readonly Vector3 _level, _up, _out;
    private readonly double _looks;
    private readonly float _higher;
    private readonly Slope _slope;

    internal MountSide Side { get; }
    /// <summary>Metres the ground there is higher than she lies.</summary>
    internal float Higher => _higher;

    private ClimbsOffWay(MountSide side, float higher, Slope slope, float size)
    {
        (Side, _higher, _slope, _up, _level) = (side, higher, slope, Up(slope), Level(side, size));
        _looks = Looks(side);
        var aside = ClimbsOnWay.OnHer(new(side == MountSide.Left ? -1 : 1, 0)) - ClimbsOnWay.OnHer(default);
        _out = new Vector3(aside.X, 0, aside.Y) * (Out * MathF.Max(0, -higher));
    }

    public (Vector3 At, double Yaw) Foot => (_level + _up * _higher, _looks);

    /// <summary>It is over when their ride is: until then they stand there in its last picture.</summary>
    public string Clip(double t) => ClipOf(Side);
    internal static string ClipOf(MountSide side) => side == MountSide.Left ? "dragon_get_off" : "dragon_get_off_right";

    public bool Sits(double t) => false;
    /// <summary>From the first moment to the last whoever is let go is put on their feet beside her.</summary>
    public bool Hangs(double t) => true;

    /// <summary>Where they would stand if the ground there were as high as under her.</summary>
    internal static Vector3 Level(MountSide side, float size = 1) => ClimbsOnWay.OnHer((side == MountSide.Left ? s_left : s_right).At) * size is var at ? new(at.X, 0, at.Y) : default;

    /// <summary>Which way they look then, on her.</summary>
    internal static double Looks(MountSide side) => ClimbsOnWay.Neck + (side == MountSide.Left ? s_left : s_right).Looks;

    /// <summary>What is up in the world, on her.</summary>
    private static Vector3 Up(Slope slope) => Vector3.Transform(Vector3.UnitY, slope.Upright(Quaternion.Identity, 0));

    /// <summary>What there is on one side, the best first.</summary>
    private enum Room
    {
        Good,
        /// <summary>The edge of a hole, the foot of a step or the bank of a pool of tar; or something stands there, a rock or a chest.</summary>
        Edge,
        /// <summary>Farther down than they climb: they drop the rest of it.</summary>
        Deep,
        /// <summary>A wall or a roof, the inside of a hill, tar, water one can't stand in, or nothing at all as far down as anybody looks.</summary>
        None,
    }

    /// <summary>The way down: on her left where there is room, else on her right. Where neither is good it is the better one of them, for nobody has to stay on her. Null: they can be put on neither side,
    /// for they would be in a wall there, in tar or over an abyss.</summary>
    /// <param name="seat">Where the seat is on her.</param>
    /// <param name="ground">How many metres the ground is higher than a place on her; null: there is none near, that place is inside of it, or nobody knows. Who doesn't even know it under her knows none here,
    /// and it is taken to be as high as she lies.</param>
    /// <param name="free">Nothing stands between two places on her.</param>
    /// <param name="wet">Nobody can stand at that place on her for the water, or for tar.</param>
    /// <param name="slope">Hers.</param>
    /// <param name="size">Hers, times what she is made as.</param>
    /// <param name="stands">Something stands at that place on her that is no part of the land.</param>
    /// <param name="on">They are on their way down on this side already, and change over only if nobody can be put there any more.</param>
    internal static ClimbsOffWay? Plan(in AttachmentOffset seat, Func<Vector3, float?> ground, Func<Vector3, Vector3, bool> free, Func<Vector3, bool>? wet = null, Slope slope = default, float size = 1,
        Func<Vector3, bool>? stands = null, MountSide? on = null)
    {
        float? nobodyKnows = ground(default) is null ? 0 : null;
        var side = on ?? MountSide.Left;
        var (room, higher) = Beside(side, seat);
        if (room > (on is null ? Room.Good : Room.Deep) && Beside(Sides.Other(side), seat) is var other && other.Room < room) (side, room, higher) = (Sides.Other(side), other.Room, other.Higher);
        return room == Room.None ? null : new(side, higher, slope, size);

        (Room Room, float Higher) Beside(MountSide side, in AttachmentOffset seat)
        {
            var (up, level) = (Up(slope), Level(side, size));
            if (High(level) is not { } there || there > HighestGround * size) return (Room.None, 0);
            var lands = Math.Max(there, -LowestGround);
            // Out of the seat over her side, down to where they stand, and with room for their back.
            var hips = seat.Position + Vector3.Transform(new Vector3(0, Hips * size, 0), seat.Orientation);
            var breast = level + up * (lands + Chest * size);
            var over = level + up * MathF.Max(lands + Tall * MathF.Max(size, 1), Vector3.Dot(hips - level, up) - 0.3f * size);
            var middle = ClimbsOnWay.Under * size;
            var back = breast + Vector3.Normalize(new Vector3(level.X - middle.X, 0, level.Z - middle.Y)) * (HalfAPerson * size);
            if (!free(hips, over) || !free(over, breast) || !free(breast, back) || IsWet(level, there)) return (Room.None, lands);
            if (there < -LowestGround) return (Room.Deep, lands);
            if (stands?.Invoke(level + up * there) == true) return (Room.Edge, lands);
            foreach (var step in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ])
            {
                if (High(level + step * HalfAPerson) is not { } next || MathF.Abs(next - there) > Edge) return (Room.Edge, lands);
                if (IsWet(level + step * HalfAPerson, next) || High(level + step * AStep) is { } far && IsWet(level + step * AStep, far)) return (Room.Edge, lands);
            }
            return (Room.Good, lands);

            bool IsWet(Vector3 at, float high) => wet?.Invoke(at + up * high) == true;
        }

        float? High(Vector3 at) => ground(at) ?? nobodyKnows;
    }

    /// <summary>On her neck where they sat: their feet are where their hips were.</summary>
    internal static (Vector3 At, double Yaw) OnTop(in AttachmentOffset seat, float size) => (seat.Position + Vector3.Transform(new Vector3(0, Hips * size, 0), seat.Orientation), ClimbsOnWay.Neck);

    public AttachmentOffset At(double t, in AttachmentOffset seat)
    {
        var down = (float)MountTimes.Run(t, DropFrom, StandsAt, Ramp, Ramp);
        var aside = (float)MountTimes.Run(t, AsideFrom, StandsAt, Ramp, Ramp);
        var lands = MountTimes.Run(t, LandsFrom, StandsAt, LandRamp, LandRamp);
        var at = Vector3.Lerp(seat.Position, _level, aside) with { Y = seat.Position.Y * (1 - down) };
        // On a slope they lean with her as long as she carries them.
        var stands = _slope.Upright(ClimbWay.Turn(_looks), 1 - lands);
        return new(at + _up * (float)(_higher * lands) + _out * (float)(4 * lands * (1 - lands)), Quaternion.Normalize(Quaternion.Slerp(seat.Orientation, stands, aside)));
    }
}
