// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The place of whoever finishes her, from the prompt to the end of the scene (<see cref="FinishScene"/>): on foot round her head to where their clip begins, and then along the way their clip is written against
/// (art/dragon/slain.py). That ends on the ground to the left of her head and stands still there: the steps up onto her jaw and down again are in the clip's own joints, so whatever ends the scene early, they are on free
/// ground. All of it is on her, in metres of one as big as she is made: X right, Y up, Z ahead of her feet.
/// </summary>
internal sealed partial class FinishWay
{
    /// <summary>Where the walk ends and the clip begins, and where they stand from <see cref="Stands"/> on; and which way they look at each, in degrees to the right of hers.</summary>
    internal static (Vector2 At, double Looks) From => Goes(0);
    internal static (Vector2 At, double Looks) To => Goes(Stands);
    /// <summary>Seconds of the clip: they are there; their feet are on her, and she carries them, not the ground; and they are back on it.</summary>
    internal const double Stands = 2.1, OnHer = 2.6, OffHer = 7.4, Down = 7.9;
    /// <summary>The ground where they stand may be so much lower than she lies, and so much higher: her jaw is only 0.7 to 0.85 m up, and from higher ground they would step down onto it (art/dragon/finland.py). On the way there it may
    /// be as far as <see cref="Lower"/> from a straight line.</summary>
    internal const float Lower = 1, Higher = 0.6f;
    /// <summary>Around either place, as far from it as a foot is, the ground may be so much higher or lower.</summary>
    internal const float Edge = 0.5f, Foot = 0.35f;
    /// <summary>The longest way there. A longer one would keep everybody waiting.</summary>
    internal const double Longest = 8;
    private const double Calm = 0.12, LooksEvery = 0.6;

    private readonly FootWay _foot;
    private readonly float[] _heights;
    private readonly float _size, _stands;
    private readonly Slope _slope;

    private FinishWay(List<Vector2> way, double sidles, float[] heights, float stands, Quaternion facing, Slope slope, float size)
    {
        (_slope, _size, _heights, _stands) = (slope, size, heights, stands);
        _foot = new(Mounts.Default.Times, Sides.Out(MountSide.Left), way, slope.Tilt * facing, From.Looks, Calm, sidles);
    }

    /// <summary>How high the ground is along the way. Null: there is a hole in it or a step, and nobody is carried over that through the air.</summary>
    private static float[]? Along(List<Vector2> way, float start, float last, Func<Vector2, float?> ground, Action<string>? says)
    {
        var metres = MountOutline.Length(way);
        var all = new float[1 + Math.Max(1, (int)Math.Ceiling(metres / LooksEvery))];
        // They may stand on something, or be in a jump as they take it.
        var first = ground(way[0]) ?? start;
        for (var i = 1; i < all.Length - 1; i++)
        {
            var share = i / (float)(all.Length - 1);
            var (at, line) = (MountOutline.On(way, metres * share), float.Lerp(first, last, share));
            if (ground(at) is not { } there || MathF.Abs(there - line) > Lower)
            {
                says?.Invoke(FormattableString.Invariant($"the ground on the way there, at {at.X:0.0} {at.Y:0.0}, is at {ground(at):0.00} m, and a straight line at {line:0.00}"));
                return null;
            }
            all[i] = there;
        }
        (all[0], all[^1]) = (start, last);
        return all;
    }

    /// <summary>The ground of a place somebody stands in with both feet: not on an edge, not in anything wet, and about as high as she lies.</summary>
    private static float? Firm(IClimbLand land, Vector2 at, Action<string>? says)
    {
        if (land.Ground(at) is not { } high || high is < -Lower or > Higher || land.Wet(new(at.X, high, at.Y)))
        {
            says?.Invoke(FormattableString.Invariant($"the ground beside her head, at {at.X:0.0} {at.Y:0.0}, is {(land.Ground(at) is { } wet && wet is >= -Lower and <= Higher ? "wet" : "not between 1.0 m lower and 0.6 m higher than she lies")}: {land.Ground(at):0.00} m"));
            return null;
        }
        foreach (var foot in (Vector2[])[new(Foot, 0), new(-Foot, 0), new(0, Foot), new(0, -Foot)])
            if (land.Ground(at + foot) is not { } there || MathF.Abs(there - high) > Edge)
            {
                says?.Invoke(FormattableString.Invariant($"an edge beside her head, at {at.X:0.0} {at.Y:0.0}: {high:0.00} m, and {land.Ground(at + foot):0.00} m a foot from there"));
                return null;
            }
        return high;
    }

    internal double Metres => _foot.Metres;
    /// <summary>How much higher the ground is where they stand than she lies, in metres square to how she lies.</summary>
    internal float Uneven => _stands;
    /// <summary>Seconds of the walk; then their clip begins.</summary>
    internal double Walks => _foot.Walk.Seconds;
    /// <summary>The clip of their body until then.</summary>
    internal string Walking => MountTimes.UpClip(MountSide.Left, _foot.Walk);

    /// <summary>The way for somebody who stands there.</summary>
    /// <param name="start">Where they stand, and <paramref name="facing"/> how, on her.</param>
    /// <param name="says">Why there is none, in metres on her: right, up, ahead.</param>
    /// <returns>Yes, with the way; No: there is none; Later: the world hasn't said yet.</returns>
    internal static Probe Plan(Vector3 start, Quaternion facing, IClimbLand land, Slope slope, float size, out FinishWay? way, Action<string>? says = null)
    {
        way = null;
        if (ClimbsOnWay.Round(start, From.At * size, size, out var sidles) is not { } round || MountOutline.Length(round) > Longest)
        {
            says?.Invoke(FormattableString.Invariant($"none on foot round her, or too long a one, from {start.X:0.0} {start.Z:0.0}"));
            return Probe.No;
        }
        if (Firm(land, From.At * size, says) is not { } last || Firm(land, To.At * size, says) is not { } stands || Along(round, start.Y, last, land.Ground, says) is not { } heights) return Probe.No;
        FinishWay plan = new(round, sidles, heights, stands, facing, slope, size);
        var (from, all, gone) = (new Vector3(round[0].X, start.Y, round[0].Y), Math.Max(MountOutline.Length(round), 1e-6), 0.0);
        foreach (var corner in round.Skip(1).Append(To.At * size))
        {
            gone += Vector2.Distance(new(from.X, from.Z), corner);
            Vector3 to = new(corner.X, corner == To.At * size ? plan._stands : plan.Height(gone / all), corner.Y);
            if (land.Clear(from, to) is var free && free != Probe.Yes)
            {
                if (free == Probe.No) says?.Invoke(FormattableString.Invariant($"something stands between {from.X:0.0} {from.Y:0.0} {from.Z:0.0} and {to.X:0.0} {to.Y:0.0} {to.Z:0.0}"));
                return free;
            }
            from = to;
        }
        way = plan;
        return Probe.Yes;
    }

    /// <summary>Where they are on the walk, so many seconds after they set out.</summary>
    internal AttachmentOffset Walk(double t)
    {
        var (at, share, looks) = _foot.On(Math.Min(t, Walks));
        return new(new(at.X, Height(share), at.Y), _slope.Upright(looks, 0));
    }

    /// <summary>And where their place is, so many seconds into the clip.</summary>
    internal AttachmentOffset Acts(double t)
    {
        var (flat, looks) = Goes(t);
        var there = (float)MountTimes.Run(t, 0, Stands, 0.5, 0.5);
        // Until their foot is on her the ground carries them; then she does, however she lies.
        var hers = (float)(MountTimes.Run(t, Stands, OnHer, 0.2, 0.2) - MountTimes.Run(t, OffHer, Down, 0.2, 0.2));
        flat *= _size;
        return new(new(flat.X, float.Lerp(_heights[^1], _stands, there) * (1 - hers), flat.Y), _slope.Upright(ClimbWay.Turn(looks), hers));
    }

    private static (Vector2 At, double Looks) Goes(double t)
    {
        var row = Math.Clamp(t / MadeEvery, 0, s_made.Length - 1);
        var (a, b) = (s_made[(int)row], s_made[Math.Min((int)row + 1, s_made.Length - 1)]);
        var share = (float)(row - (int)row);
        return (new(float.Lerp(a.X, b.X, share), float.Lerp(a.Z, b.Z, share)), float.Lerp(a.Looks, b.Looks, share));
    }

    private float Height(double share)
    {
        var at = Math.Clamp(share, 0, 1) * (_heights.Length - 1);
        var i = Math.Min((int)at, _heights.Length - 2);
        return _heights[i] + (_heights[i + 1] - _heights[i]) * (float)(at - i);
    }
}
