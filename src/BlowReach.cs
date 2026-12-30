// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What somebody sits on, for their blows: all that has to be known of it, in metres. A horse, or whatever else carries a rider.</summary>
/// <param name="SeatHeight">From the ground it stands on up to the seat.</param>
/// <param name="HalfWidth">From the middle of its body to a flank.</param>
/// <param name="Nose">From the seat ahead to the tip of its nose.</param>
/// <param name="Back">From the seat back to where nothing is hit any more: behind the thigh of the rider.</param>
internal readonly record struct MountBody(double SeatHeight, double HalfWidth, double Nose, double Back)
{
    internal static readonly MountBody Horse = new(SaddlePolicy.SaddleOffset.Position.Y, .4, 1.5, .4);

    // Metres by which the first animal's mounting outline stands out beyond its nose (2.35 - 0.23 - 1.50) and flanks (0.80 - 0.40).
    private const double OutlineAhead = .62, OutlineSide = .4;

    /// <summary>This animal's body for a rider's blows: its seat height, its flank half-width and how far its outline reaches ahead of the seat.</summary>
    internal static MountBody Of(Mount mount, bool bare = false)
    {
        var seat = mount.Times.SeatOn(bare ? 1 : 0).Position;
        var nose = Math.Max(.4, Math.Round((double)mount.Times.Outline.Front - seat.Z - OutlineAhead, 4));
        return new(Math.Max(0, seat.Y), HalfOf(mount), nose, Horse.Back);
    }

    /// <summary>The same body scaled with the animal; the room behind the rider's thigh is theirs.</summary>
    internal MountBody Scaled(double scale) => Math.Abs(scale - 1) < 1e-4 ? this : new(SeatHeight * scale, HalfWidth * scale, Nose * scale, Back);

    private static double HalfOf(Mount mount)
    {
        if (mount.Reins.Wake is { } wake) return wake.Half;
        var wide = 0.0;
        foreach (var corner in mount.Times.Outline.Corners) wide = Math.Max(wide, Math.Abs(corner.X));
        return Math.Max(.2, Math.Round(wide - OutlineSide, 4));
    }
}

/// <summary>The box with which the game counts the hits of one blow: where its middle is from the hand, how it is turned there, and half its size, along the axes of the hand.</summary>
internal readonly record struct BlowBox(Vector3 Offset, Quaternion Turn, Vector3 Half)
{
    internal float Longest => Math.Max(Half.X, Math.Max(Half.Y, Half.Z));
    /// <summary>The next longest half.</summary>
    internal float Broad => Math.Max(Math.Min(Half.X, Half.Y), Math.Min(Math.Max(Half.X, Half.Y), Half.Z));
}

/// <summary>
/// How far a rider reaches. The game counts a hit where the weapon is in the hand, and from up there that is over the heads of most that stand on the ground: beside the horse a blade misses a wolf, ahead of its nose everybody.
/// So the box of a blow, just as big as it is, goes down to where the rider strikes: on the way they look, from the body of what they sit on outward, low enough for a wolf and high enough for a man. It gets there as
/// the drawn blade passes, goes across the way they look like the blade does, and never farther out than <see cref="Reach"/> nor behind them.
/// Pure numbers; <see cref="RiderReach"/> brings them into the game.
/// </summary>
internal static class BlowReach
{
    // --- What may have to be shorter or longer, all of it here ---
    /// <summary>Metres from the body of what they sit on to the far end of a blow.</summary>
    internal const double Reach = 1.5;
    /// <summary>Metres over the ground, the middle of the box.</summary>
    internal const double Height = .75;
    /// <summary>Degrees to each side of the look over which a blow goes.</summary>
    internal const double Sweep = 22;
    /// <summary>Metres between what they sit on and the near end of a short blade as its blow begins: it goes outward from there, so nobody who stands close is passed over.</summary>
    internal const double Near = .3;
    /// <summary>Degrees from the nose to the farthest look to a side that a blow follows. Whoever looks farther back strikes there.</summary>
    internal const double Farthest = 105;
    /// <summary>Metres a box may stand in a wall. Where a long one has no room between the rider and a wall it stays with the hand, as the game has it.</summary>
    internal const double IntoWalls = .03;
    /// <summary>Half of the longest blade there is: a heavy blow with a great sword of the Hollow Halls, whose two-handed weapons have longer boxes than the others. To a side it lies across the horse, and its near end comes out beyond the other flank.</summary>
    internal const float LongestBlade = 1.55f;
    /// <summary>A box that is longer than this on two sides is no blade: somebody spins, or strikes the ground so that it shakes.</summary>
    internal const float BroadestBlade = 1.05f;

    /// <summary>
    /// From when to when the drawn blade passes the side it strikes at, in seconds of each clip. The first number is when somebody there is hit, so it is as near to the moment the blade gets to them as the game lets it be:
    /// the attacks that show this swing count their hits in a time of their own, and two steps of it have to be left (SaddleFightMomentsTests has both).
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, (double From, double To)> Passes = new Dictionary<string, (double, double)>(StringComparer.Ordinal)
    {
        ["right"] = (.22, .37), ["left"] = (.22, .40), ["back_left"] = (.31, .42), ["back_right"] = (.31, .42), ["down"] = (.40, .52), ["down_left"] = (.40, .52), ["down_right"] = (.40, .52),
        ["heavy"] = (1.00, 1.10), ["heavy_left"] = (1.00, 1.10), ["heavy_right"] = (1.00, 1.10),
        ["right_both"] = (.32, .55), ["left_both"] = (.38, .65), ["back_both_left"] = (.31, .58), ["back_both_right"] = (.31, .58), ["down_both"] = (.51, .67), ["down_both_left"] = (.51, .67), ["down_both_right"] = (.51, .67),
        ["heavy_both"] = (.89, 1.17), ["heavy_both_left"] = (.89, 1.17), ["heavy_both_right"] = (.89, 1.17),
        ["knife_right"] = (.12, .42), ["knife_left"] = (.12, .42), ["knives"] = (.61, .86),
    };

    /// <summary>Seconds a blow takes at the least to go all the way across.</summary>
    private const double Quickest = .06;

    /// <summary>
    /// How far a blow has come across, from 0 to 1, so many seconds after a swing began that takes <paramref name="from"/> to <paramref name="to"/> for it; null: the blade isn't there yet.
    /// <paramref name="first"/>: when its hit began to count. For some blows, or on a server that lags, the drawn blade is half past by then: the hit still goes all the way, or it would miss whoever they look at.
    /// </summary>
    internal static double? Across(double seconds, double from, double to, double first = 0)
    {
        if (seconds < from) return null;
        from = Math.Max(from, first);
        return Math.Clamp((seconds - from) / Math.Max(to - from, Quickest), 0, 1);
    }

    /// <summary>The look a blow follows, in degrees to the right of the nose: theirs, as far as the swing goes that way.</summary>
    internal static double Way(double look, BlowSide side) => side switch
    {
        BlowSide.Left => Math.Clamp(look, -Farthest, -45),
        BlowSide.Right => Math.Clamp(look, 45, Farthest),
        _ => Math.Clamp(look, -65, 65),
    };

    /// <summary>
    /// Where the hand would have to be for the box to be there, and how it would be turned: from the seat, x to the right, y up, z to the nose. Null: this one stays with the hand.
    /// </summary>
    /// <param name="way">Degrees to the right of the nose (<see cref="Way"/>).</param>
    /// <param name="across">How far the blade has come across (<see cref="Across"/>).</param>
    /// <param name="ground">How much higher the ground is there than under them.</param>
    /// <param name="free">Metres from the seat to the first wall on that way: nobody behind one is hit.</param>
    internal static (Vector3 Place, Quaternion Turn)? At(in MountBody body, in BlowBox box, double way, double across, double ground = 0, double free = double.PositiveInfinity)
    {
        if (!double.IsFinite(way + across + ground)) return null;
        if (box.Longest is > LongestBlade or <= 0 || box.Broad > BroadestBlade || free < Skin(body, way * Math.PI / 180)) return null;
        // From the nose outward, on both sides alike.
        var to = way + Sweep * (2 * across - 1) * (way < 0 ? -1 : 1);
        var turned = to * Math.PI / 180;
        var out_ = new Vector3((float)Math.Sin(turned), 0, (float)Math.Cos(turned));
        // The long way of the box outward, so that all of the blade counts; the next one along the sweep.
        var (h, long_) = (box.Half, box.Longest);
        var (outward, along) = long_ == h.Y ? (Vector3.UnitY, h.Z >= h.X ? Vector3.UnitZ : Vector3.UnitX) : long_ == h.Z ? (Vector3.UnitZ, h.X >= h.Y ? Vector3.UnitX : Vector3.UnitY) : (Vector3.UnitX, h.Z >= h.Y ? Vector3.UnitZ : Vector3.UnitY);
        var wide = Math.Abs(Vector3.Dot(h, along));
        var far = Math.Min(Edge(body, turned, wide), free) - long_;
        far -= Math.Max(0, far - long_ - Skin(body, turned) - Near) * Math.Max(0, 1 - 2 * across);
        var middle = out_ * (float)far;
        // Not behind them: the whole box is ahead of that line.
        var back = (float)-body.Back + Math.Abs(out_.X) * wide + Math.Abs(out_.Z) * long_;
        var (x, z) = ((double)middle.X, (double)Math.Max(middle.Z, back));
        // A long one that this pushes past the nose would come farther out for it: it goes so much nearer instead, and where that doesn't do, beside a short mount, it stays with the hand.
        var held = z <= middle.Z;
        for (var i = 0; !held && i < 50; i++)
            if (!(held = Holds(body, x + out_.X * long_, z + out_.Z * long_, turned, wide, .01))) x -= Math.Sign(out_.X) * .02;
        if (!held) return null;
        middle = new((float)x, (float)(Height + ground - body.SeatHeight), (float)z);
        if (double.Hypot(middle.X, middle.Z) + long_ > free + IntoWalls) return null;
        var side = Vector3.Cross(Vector3.UnitY, out_);
        var turn = Quaternion.Normalize(Between(outward, along, out_, side) * Quaternion.Inverse(box.Turn));
        return (middle - Vector3.Transform(box.Offset, turn), turn);
    }

    /// <summary>The places the world is asked about before a blow, from the seat: over the middle of where it goes, and its far end on that way.</summary>
    internal static (Vector3 Middle, Vector3 End) Asks(in MountBody body, double way)
    {
        var turned = way * Math.PI / 180;
        var out_ = new Vector3((float)Math.Sin(turned), 0, (float)Math.Cos(turned));
        var (skin, end) = (Skin(body, turned), Edge(body, turned, 0));
        return (out_ * (float)((skin + end) / 2), out_ * (float)end + new Vector3(0, (float)(Height - body.SeatHeight), 0));
    }

    /// <summary>How far from the seat, on that way, the far end of a box so wide is still within <see cref="Reach"/> of the body.</summary>
    private static double Edge(in MountBody body, double turned, double wide)
    {
        var (sin, cos) = Math.SinCos(turned);
        var (near, far) = (0.0, body.Nose + body.HalfWidth + 2 * Reach);
        for (var i = 0; i < 24; i++)
        {
            var middle = (near + far) / 2;
            if (Holds(body, middle * sin, middle * cos, turned, wide)) near = middle;
            else far = middle;
        }
        return near;
    }

    /// <summary>How far it is from the seat to the outside of the body on that way.</summary>
    private static double Skin(in MountBody body, double turned)
    {
        var (sin, cos) = Math.SinCos(turned);
        return Math.Min(Math.Abs(sin) < 1e-6 ? double.MaxValue : body.HalfWidth / Math.Abs(sin), Math.Abs(cos) < 1e-6 ? double.MaxValue : (cos > 0 ? body.Nose : body.Back) / Math.Abs(cos));
    }

    /// <summary>Both corners of an end so wide, with its middle there, are within <see cref="Reach"/> of the body.</summary>
    private static bool Holds(in MountBody body, double x, double z, double turned, double wide, double slack = 0)
    {
        var (sin, cos) = Math.SinCos(turned);
        return From(body, x + wide * cos, z - wide * sin) <= Reach + slack && From(body, x - wide * cos, z + wide * sin) <= Reach + slack;
    }

    /// <summary>How far a place beside the seat is from the body, over the ground.</summary>
    internal static double From(in MountBody body, double x, double z) => double.Hypot(Math.Max(0, Math.Abs(x) - body.HalfWidth), Math.Max(0, Math.Max(z - body.Nose, -body.Back - z)));

    /// <summary>The turn that takes two axes, square to each other, onto two others.</summary>
    private static Quaternion Between(Vector3 a, Vector3 b, Vector3 toA, Vector3 toB)
    {
        var (c, toC) = (Vector3.Cross(a, b), Vector3.Cross(toA, toB));
        static Matrix4x4 Rows(Vector3 x, Vector3 y, Vector3 z) => new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
        return Quaternion.CreateFromRotationMatrix(Matrix4x4.Transpose(Rows(a, b, c)) * Rows(toA, toB, toC));
    }
}
