// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Thrown off a wild horse: out over its side, down on the ground, over onto the back, and up again, facing it. The clip is made on this place (art/anim/bareback.py).</summary>
/// <param name="stands">Where on the horse they stand in the end: a little further out than <see cref="MountTimes.Fall"/> has it on a slope.</param>
internal sealed class FallWay(Mount mount, MountSide side, float standY, Vector2 stands, Slope slope = default) : IWayDown
{
    private MountTimes MountTimes => mount.Times;
    private Course Aside => MountTimes.FallCourses[0];
    private Course Up => MountTimes.FallCourses[1];
    private Course Ahead => MountTimes.FallCourses[2];
    private Course Turned => MountTimes.FallCourses[3];

    public MountSide Side { get; } = side;
    public string Clip => MountTimes.FallClip(Side);
    public WayNote Note => new(mount, WayKind.Fall, Side, default, Quaternion.Identity, standY, standY, stands, slope);
    public double FeetDownAt => MountTimes.FallLandsAt;
    public double Seconds => MountTimes.FallStandsAt;

    public AttachmentOffset At(double t)
    {
        var usual = MountTimes.FallsTo(Side);
        var (aside, up) = (Aside.At(t), Up.At(t));
        // The rest of the way out grows with the way itself.
        var out_ = (float)Math.Min(1, aside / Math.Abs(usual.X));
        var sits = up / MountTimes.Seat.Position.Y;
        var at = new Vector3((float)(Sides.Out(Side) * aside) + (stands.X - usual.X) * out_, (float)(up + standY * (1 - sits)), (float)Ahead.At(t) + (stands.Y - usual.Y) * out_);
        return new(at, slope.Upright(ClimbWay.Turn(-Sides.Out(Side) * Turned.At(t)), sits));
    }

    public double OnFoot(double t) => MountTimes.Run(t, FeetDownAt - 0.35, FeetDownAt, 0.1, 0.1);
}

/// <summary>One number of <see cref="MountTimes.Fall"/> over the time: through all of them without swinging past one, and at rest at both ends. Curve in art/anim/act.py is the same.</summary>
internal sealed class Course
{
    private readonly double[] _x, _y, _slope;

    /// <param name="way">Rows of numbers, the time first.</param>
    /// <param name="number">Which one of them.</param>
    internal Course(double[][] way, int number)
    {
        (_x, _y) = ([.. way.Select(k => k[0])], [.. way.Select(k => k[number])]);
        _slope = new double[_x.Length];
        for (var i = 1; i < _x.Length - 1; i++)
        {
            double before = _x[i] - _x[i - 1], after = _x[i + 1] - _x[i], rose = (_y[i] - _y[i - 1]) / before, rises = (_y[i + 1] - _y[i]) / after;
            if (rose * rises <= 0) continue;
            double a = 2 * after + before, b = after + 2 * before;
            _slope[i] = (a + b) / (a / rose + b / rises);
        }
    }

    internal double At(double t)
    {
        if (t <= _x[0]) return _y[0];
        if (t >= _x[^1]) return _y[^1];
        var i = 0;
        while (_x[i + 1] <= t) i++;
        var h = _x[i + 1] - _x[i];
        var s = (t - _x[i]) / h;
        var way = 3 * s * s - 2 * s * s * s;
        if (_slope[i] == 0 && _slope[i + 1] == 0) way = 0.6 * s * s * s * (s * (6 * s - 15) + 10) + 0.4 * way;
        return _y[i] + (_y[i + 1] - _y[i]) * way + h * ((s * s * s - 2 * s * s + s) * _slope[i] + (s * s * s - s * s) * _slope[i + 1]);
    }
}
