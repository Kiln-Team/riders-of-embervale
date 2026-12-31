// SPDX-License-Identifier: MIT
// Where one can do something with a dragon that lies there, on the screen of every hunter: a word and an arrow over the place, and at the edge of the picture where the place is outside of it.
#pragma warning disable KILNX033
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <param name="Key">What it says.</param>
/// <param name="At">What its arrow points at.</param>
/// <param name="From">Whoever is nearer than so many metres along the ground sees none.</param>
internal readonly record struct DownSign(string Key, Color Ink, WorldPosition At, double From = 0);

/// <summary>A sign as it is drawn, in units of a picture 1080 high.</summary>
/// <param name="Tip">The arrow ends here.</param>
/// <param name="Points">Down to the place; or to the edge behind which it is.</param>
/// <param name="Plate">What the words stand on.</param>
/// <param name="Metres">Along the ground, from the player.</param>
internal readonly record struct SignDrawn(DownSign Sign, Vector2 Tip, LeanSign Points, Box Plate, string Words, double Metres)
{
    internal Box Arrow => ArrowAt(Tip, Points);

    internal static Box ArrowAt(Vector2 tip, LeanSign points) => points switch
    {
        LeanSign.Left => new(tip.X, tip.Y - DownSigns.Arrow / 2, DownSigns.Arrow, DownSigns.Arrow),
        LeanSign.Right => new(tip.X - DownSigns.Arrow, tip.Y - DownSigns.Arrow / 2, DownSigns.Arrow, DownSigns.Arrow),
        LeanSign.Forward => new(tip.X - DownSigns.Arrow / 2, tip.Y, DownSigns.Arrow, DownSigns.Arrow),
        _ => new(tip.X - DownSigns.Arrow / 2, tip.Y - DownSigns.Arrow, DownSigns.Arrow, DownSigns.Arrow),
    };

    internal SignDrawn Moved(float x, float y) => this with { Tip = Tip + new Vector2(x, y), Plate = Plate with { X = Plate.X + x, Y = Plate.Y + y } };
}

/// <summary>
/// The marks a server can put on the map are drawn five pixels wide in the world, on every screen: on a large one nobody finds them. These grow with the picture, and whoever looks the other way sees where to turn.
/// </summary>
internal static class DownSigns
{
    internal const float Arrow = 46, High = 44, Letters = 27;
    private const float Inside = 24;
    /// <summary>The arrow ends so far from the edges of the picture: all of a sign is under the line that says she is down, and over the bar with what the player holds.</summary>
    internal const float Side = 90, Top = HuntDownPanel.FromTop + HuntDownPainter.Height + 8 + High + 2 + Arrow, Bottom = 1080 - 235;
    /// <summary>So high over her head, and over the place where one sits.</summary>
    internal const float OverHead = 1.2f, OverSeat = 1.4f;
    /// <summary>So near the middle of her head, on every side of it, the game's own prompt is there (<see cref="FinishPlaces"/>): the sign would only stand before her face.</summary>
    internal const double AtHerHead = 1.5;
    /// <summary>Nearer than this nobody has to read how far it is.</summary>
    internal const double SaysMetresFrom = 4;
    private static readonly Color Finish = Color.FromRgba(0xffa08c_ff), Climb = Color.FromRgba(0xffe9a8_ff);

    /// <summary>What this player can do with her, and where.</summary>
    internal static IReadOnlyList<DownSign> Of(HuntDownView now)
    {
        List<DownSign> all = [];
        if (now is { Dies: true, Head: { } head }) all.Add(new("prompt/finish-it", Finish, head with { Y = head.Y + OverHead }, AtHerHead));
        if (now is { Full: false, Seat: { } seat }) all.Add(new("prompt/climb-on", Climb, seat with { Y = seat.Y + OverSeat }));
        return all;
    }

    /// <summary>All of them in one picture: none on another.</summary>
    /// <param name="wide">Of the picture, in units.</param>
    /// <param name="widthOf">Of words in the letters of the signs.</param>
    internal static IReadOnlyList<SignDrawn> Draw(IReadOnlyList<DownSign> signs, in RenderCamera eye, float wide, Func<string, string> text, Func<string, float> widthOf)
    {
        if (!eye.Valid) return [];
        List<SignDrawn> all = [];
        foreach (var sign in signs)
        {
            var from = eye.Pivot;
            var metres = double.Hypot(sign.At.X - from.X, sign.At.Z - from.Z);
            if (metres < sign.From) continue;
            var words = metres < SaysMetresFrom ? text(sign.Key) : string.Create(CultureInfo.CurrentCulture, $"{text(sign.Key)}  {metres:0} m");
            var (tip, points) = On(eye, sign.At, wide);
            var plate = widthOf(words) + 2 * Inside;
            all.Add(InPicture(new(sign, tip, points, points switch
            {
                LeanSign.Left => new(tip.X + Arrow + 2, tip.Y - High / 2, plate, High),
                LeanSign.Right => new(tip.X - Arrow - 2 - plate, tip.Y - High / 2, plate, High),
                LeanSign.Forward => new(tip.X - plate / 2, tip.Y + Arrow + 2, plate, High),
                _ => new(tip.X - plate / 2, tip.Y - Arrow - 2 - High, plate, High),
            }, words, metres), wide));
        }
        if (all is [var one, var other]) (all[0], all[1]) = Apart(one, other, wide);
        return all;
    }

    /// <summary>Where the arrow of a sign ends: at the place itself, or at the edge on the way there.</summary>
    internal static (Vector2 Tip, LeanSign Points) On(in RenderCamera eye, WorldPosition at, float wide)
    {
        Vector2 middle = new(wide / 2, (Top + Bottom) / 2), half = new(wide / 2 - Side, (Bottom - Top) / 2);
        Vector2 way = default;
        if (eye.Project(at, wide, 1080, out var there, out _))
        {
            way = there - middle;
            if (Math.Abs(way.X) <= half.X && Math.Abs(way.Y) <= half.Y) return (there, LeanSign.Back);
        }
        else
        {
            // Behind them: at the side on which it is, for nobody turns round over their own feet.
            var (x, y, _) = eye.ToCameraSpace(at);
            way.X = Math.Abs(x) < 0.01 ? 0.01f : (float)x;
            way.Y = Math.Clamp((float)-y, -Math.Abs(way.X) * half.Y / half.X, Math.Abs(way.X) * half.Y / half.X);
        }
        float toSide = Math.Abs(way.X) > 0 ? half.X / Math.Abs(way.X) : float.MaxValue, toEnd = Math.Abs(way.Y) > 0 ? half.Y / Math.Abs(way.Y) : float.MaxValue;
        return (middle + way * Math.Min(toSide, toEnd), toSide <= toEnd ? way.X < 0 ? LeanSign.Left : LeanSign.Right : way.Y < 0 ? LeanSign.Forward : LeanSign.Back);
    }

    /// <summary>Long words stay in the picture; their arrow stays where it points.</summary>
    private static SignDrawn InPicture(SignDrawn one, float wide) =>
        one with { Plate = one.Plate with { X = Math.Clamp(one.Plate.X, 12, Math.Max(12, wide - 12 - one.Plate.Width)) } };

    /// <summary>Seen from far, or along her neck, both places are at one spot of the picture: each goes half the way, to its own side.</summary>
    private static (SignDrawn, SignDrawn) Apart(SignDrawn one, SignDrawn other, float wide)
    {
        Box a = All(one), b = All(other);
        const float between = 10;
        float x = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X) + between, y = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y) + between;
        if (x <= 0 || y <= 0) return (one, other);
        if (one.Points is LeanSign.Left or LeanSign.Right || other.Points is LeanSign.Left or LeanSign.Right)
        {
            // At the same edge one stands over the other.
            var (up, need) = (a.Y + a.Height / 2 <= b.Y + b.Height / 2, (a.Height + b.Height) / 2 + between - Math.Abs(a.Y + a.Height / 2 - b.Y - b.Height / 2));
            return (one.Moved(0, up ? -need / 2 : need / 2), other.Moved(0, up ? need / 2 : -need / 2));
        }
        var left = a.X + a.Width / 2 <= b.X + b.Width / 2;
        var goes = (a.Width + b.Width) / 2 + between - Math.Abs(a.X + a.Width / 2 - b.X - b.Width / 2);
        float first = left ? -goes / 2 : goes / 2, second = -first;
        // At the side of the picture the other one goes the rest of the way.
        float Over(Box at, float by) => Math.Max(0, 12 - at.X - by) - Math.Max(0, at.Right + by - (wide - 12));
        float backOne = Over(a, first), backOther = Over(b, second);
        return (one.Moved(first + backOne + backOther, 0), other.Moved(second + backOne + backOther, 0));
    }

    /// <summary>Everything of a sign.</summary>
    internal static Box All(SignDrawn one)
    {
        Box a = one.Plate, b = one.Arrow;
        float x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y);
        return new(x, y, Math.Max(a.Right, b.Right) - x, Math.Max(a.Bottom, b.Bottom) - y);
    }

    /// <param name="clock">Seconds: the arrow nods towards the place.</param>
    internal static void Paint(IWildPen pen, IReadOnlyList<SignDrawn> all, double alpha, double clock)
    {
        pen.Alpha = alpha;
        foreach (var one in all)
        {
            pen.Torn(one.Plate);
            pen.Say(one.Words, one.Plate.X + Inside, one.Plate.Y + (High - Letters * 1.2f) / 2, Letters, true, one.Sign.Ink);
            var nods = 5 * (float)(1 - Math.Cos(clock * Math.Tau / 1.1)) / 2;
            var (x, y) = one.Points switch { LeanSign.Left => (nods, 0f), LeanSign.Right => (-nods, 0f), LeanSign.Forward => (0f, nods), _ => (0f, -nods) };
            var at = one.Arrow;
            pen.Picture(WildHudPainter.ArrowOf(one.Points), at with { X = at.X + x, Y = at.Y + y }, one.Sign.Ink);
        }
    }
}
