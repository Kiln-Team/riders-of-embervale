// SPDX-License-Identifier: MIT
// What whoever aims a harpoon has to know, worked out of what their own screen shows: whether she is near enough, where to aim for the bolt to meet her, and what has become of a shot.
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What would become of a bolt that is shot now.</summary>
internal enum HarpoonReach : byte
{
    /// <summary>However they aim, its chain ends before it gets to her.</summary>
    TooFar,
    /// <summary>It gets there, but not the way they look.</summary>
    Near,
    /// <summary>It holds her.</summary>
    Holds,
}

/// <summary>Where to aim at her.</summary>
/// <param name="Metres">From the thrower to her, in the moment in which a bolt gets there that leaves now: what counts for whether its chain is long enough.</param>
/// <param name="Looks">The way to look for it to meet the middle of her. Null: so far up or down the thrower doesn't turn.</param>
/// <param name="Her">The middle of her now, from the place the thrower turns about.</param>
internal readonly record struct HarpoonLead(HarpoonReach Reach, double Metres, Vector3? Looks, Vector3 Her)
{
    /// <summary>About it a bolt may miss by as much on every side.</summary>
    private static readonly Vector3 Middle = new(0, -0.3f, 0);

    /// <param name="looks">The way they look, one metre long.</param>
    /// <param name="her">The point she turns about, from the place the thrower does; how she is turned, and how fast she goes.</param>
    internal static HarpoonLead Of(Vector3 looks, Vector3 her, Quaternion turn, Vector3 goes)
    {
        var middle = her + Vector3.Transform(Middle, turn);
        var (t, way) = (0f, Vector3.UnitZ);
        // She goes a quarter as fast as the bolt: each time it is four times as near.
        for (var i = 0; i < 9; i++)
        {
            // It falls on its way, and leaves a little over the line it is pointed along.
            var to = middle + goes * t + Vector3.UnitY * (ChainNumbers.BoltFalls / 2 * t * t);
            if (i > 0) to -= ChainBolt.InItsRail(way) - way * ChainBolt.Leaves;
            var far = MathF.Max(to.Length(), 0.1f);
            (way, t) = (to / far, MathF.Max(far - ChainBolt.Leaves, 0) / ChainNumbers.BoltFast);
        }
        var metres = float.PositiveInfinity;
        for (var i = 0; i < ChainHold.All.Count; i++) metres = MathF.Min(metres, ChainHold.Far(i, her + goes * t, turn));
        var up = MathF.Asin(Math.Clamp(way.Y, -1, 1)) * 180 / MathF.PI;
        Vector3? aims = up is >= ChainNumbers.TiltsLeast and <= ChainNumbers.TiltsMost ? ChainBolt.LooksFor(way) : null;
        var holds = ChainPicture.Would(looks, her, turn, goes) >= 0;
        // One that passes her holds a moment before it is at her middle: at the very end of its chain that decides, and nobody is told that she is too far away while she isn't.
        var near = holds || metres <= ChainNumbers.BoltFar || metres < ChainNumbers.BoltFar + 2 && aims is { } best && ChainPicture.Would(best, her, turn, goes) >= 0;
        return new(holds ? HarpoonReach.Holds : near ? HarpoonReach.Near : HarpoonReach.TooFar, near ? MathF.Min(metres, ChainNumbers.BoltFar) : metres, aims, middle);
    }

    /// <summary>To what is behind them they turn round, and don't look up: the mark for it is at the side.</summary>
    private const float Turns = 2.5f;

    /// <summary>Where a way is in a picture 1080 units high, for whoever looks at it from there.</summary>
    /// <param name="turn">How the eye is turned.</param>
    /// <param name="degrees">So many degrees high the picture is.</param>
    /// <param name="wide">Of the picture, in units.</param>
    /// <returns>The place, and whether it is so far inside that a mark there is seen. If not it is on the edge, on the side on which that way is.</returns>
    internal static (Vector2 At, bool Inside) On(Quaternion turn, double degrees, Vector3 way, float wide, float aspect = 0, float radius = 0)
    {
        // At 1080 high the default boss panel ends at 110 and the key hints start at 884.
        // Allow for the dots at the edge of the ring and the 40-wide arrow too.
        const float side = 90;
        var pad = Math.Max(20, radius + 4);
        var (over, under) = (110 + pad, Math.Max(250, 196 + pad));
        var seen = Vector3.Transform(way, Quaternion.Conjugate(turn));
        var unit = 540 / MathF.Tan((float)degrees * MathF.PI / 360);
        Vector2 half = new(wide / 2 - side, 0);
        // The renderer may have a different lens aspect from the UI surface (CameraVisualSnapshot.Project).
        if (float.IsFinite(aspect) && aspect > 0) seen.X *= wide / (1080 * aspect);
        if (seen.Z > 1e-3f)
        {
            Vector2 off = new(seen.X / seen.Z * unit, -seen.Y / seen.Z * unit);
            if (Math.Abs(off.X) <= half.X && off.Y >= over - 540 && off.Y <= 540 - under) return (new(wide / 2 + off.X, 540 + off.Y), true);
        }
        // Behind them there is no place in the picture, but there is a side; and right behind them one is as good as the other.
        Vector2 to = new(seen.X, -seen.Y);
        if (seen.Z < 0 && Math.Abs(to.X) < Turns * Math.Abs(to.Y)) to.X = to.X < 0 ? -Turns * Math.Abs(to.Y) : Turns * Math.Abs(to.Y);
        if (to.LengthSquared() < 1e-8f) to = Vector2.UnitX;
        var high = to.Y < 0 ? 540 - over : 540 - under;
        var share = MathF.Min(Math.Abs(to.X) > 1e-6f ? half.X / Math.Abs(to.X) : float.MaxValue, Math.Abs(to.Y) > 1e-6f ? high / Math.Abs(to.Y) : float.MaxValue);
        return (new(wide / 2 + to.X * share, 540 + to.Y * share), false);
    }
}

/// <summary>What has become of a shot.</summary>
internal enum HarpoonCame : byte
{
    /// <summary>It holds her.</summary>
    Hit,
    TooFar,
    /// <summary>It went past her, or into the ground.</summary>
    Missed,
    /// <summary>Something stands between them and her.</summary>
    Blocked,
    /// <summary>It got to her and didn't hold: she lies there, or falls, or goes down.</summary>
    Glanced,
    /// <summary>They were off the thrower before it left.</summary>
    TooLate,
}

/// <summary>What the shooter reads when the server answers.</summary>
internal static class HarpoonShot
{
    /// <summary>As the players read it.</summary>
    internal static string Words(HarpoonCame came, double metres, Func<string, object?[], string> text) => came switch
    {
        HarpoonCame.Hit => text("harpoon/hit", []),
        HarpoonCame.TooFar => text("harpoon/too-far", [Metres(metres), Metres(ChainNumbers.BoltFar)]),
        HarpoonCame.Blocked => text("harpoon/blocked", []),
        HarpoonCame.Glanced => text("harpoon/glanced", []),
        HarpoonCame.TooLate => text("harpoon/too-late", []),
        _ => metres >= 0.5 && double.IsFinite(metres) ? text("harpoon/missed-by", [Math.Round(metres).ToString("0", CultureInfo.CurrentCulture)]) : text("harpoon/missed", []),
    };

    /// <summary>Whole ones, and never one that says the opposite: beyond the reach of the chain is beyond it.</summary>
    internal static string Metres(double metres) => (metres > ChainNumbers.BoltFar ? Math.Max(Math.Round(metres), ChainNumbers.BoltFar + 1) : Math.Round(metres)).ToString("0", CultureInfo.CurrentCulture);
}

/// <summary>For the log: how the view of this player went along with them while they stood at a thrower. The server says how far their mouse has turned them (<see cref="HuntThrower.Turned"/>): both have to be about the same. Any thread.</summary>
internal sealed class HarpoonUse(int index, double began)
{
    /// <summary>Two pictures may be a millisecond apart, and how fast it turned then nobody can tell.</summary>
    private const double Every = 0.05;

    private readonly Lock _lock = new();
    private (Vector3 Looks, double At)? _was, _last;
    private double _turned, _fastest, _hangs = double.NaN;

    internal int Index => index;

    /// <summary>If both camera reads are busy at the click, use the most recent sight from this gunner's HUD.</summary>
    internal Vector3? Last(int at, double now)
    {
        lock (_lock) return at == index && _last is { } seen && now - seen.At is >= 0 and <= 0.05 ? seen.Looks : null;
    }

    /// <param name="looks">The way of the picture on the screen.</param>
    /// <param name="hangs">It is the view over their shoulder, and not the game's own.</param>
    internal void Sees(Vector3 looks, bool hangs, double now)
    {
        lock (_lock)
        {
            _last = (looks, now);
            if (hangs && double.IsNaN(_hangs)) _hangs = now - began;
            if (_was is not { } was)
            {
                _was = (looks, now);
                return;
            }
            if (now - was.At < Every) return;
            var turns = Math.Acos(Math.Clamp(Vector3.Dot(was.Looks, looks), -1, 1)) * 180 / Math.PI;
            (_turned, _fastest, _was) = (_turned + turns, Math.Max(_fastest, turns / (now - was.At)), (looks, now));
        }
    }

    internal string Line(double now)
    {
        lock (_lock)
            return string.Create(CultureInfo.InvariantCulture, $"thrower {index}: the picture turned {_turned:0} degrees in {now - began:0.0} s, {_fastest:0} a second at the most; {(double.IsNaN(_hangs) ? "it was the game's own view all the time" : $"it hung on their shoulder from {_hangs:0.0} s on")}");
    }
}
