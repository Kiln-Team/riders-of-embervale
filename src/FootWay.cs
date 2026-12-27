// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>The way on foot to where somebody gets onto an animal, seen from above: the line with its corners rounded, the clip of a walk that fits it best, and which way the body looks on it.
/// All of it on the animal, metres and degrees to the right.</summary>
internal sealed class FootWay
{
    /// <summary>Shorter ways than this are a step or two: nobody turns into their direction, only to the animal.</summary>
    private const double Shuffle = 1.2;
    private const int Points = 64;

    private readonly Vector2[] _path = new Vector2[Points];
    private readonly double[] _run = new double[Points], _course = new double[Points];
    private readonly double _yaw, _stand;
    private readonly Quaternion _tilt;
    private readonly MountTimes _times;
    private readonly int _out;
    /// <summary>Seconds over which they turn, before and after a moment; and what they looked at until then, added up in small steps.</summary>
    private readonly double _calm;
    private readonly double[] _sum = [];
    private const double Small = 1 / 240.0;

    internal WalkUp Walk { get; }
    /// <summary>The metres a player really walks.</summary>
    internal double Metres => _run[^1];
    /// <summary>Which way they look where it ends: less than half a turn from their way there.</summary>
    internal double Stand => _stand;

    /// <param name="times">Whose clips of a walk they are.</param>
    /// <param name="outwards">-1 to the left of the animal, 1 to the right.</param>
    /// <param name="facing">How the player stands now, as somebody sees it who stands upright.</param>
    /// <param name="stand">Which way they look in the end.</param>
    /// <param name="calm">Where the way turns back on itself they don't fly round, but take so many seconds before and after it. 0: as it is round a horse, whose ways never do.</param>
    /// <param name="sidles">So many metres they step sideways or back, and turn into the way after it.</param>
    internal FootWay(MountTimes times, int outwards, List<Vector2> way, Quaternion facing, double stand, double calm = 0, double sidles = 0)
    {
        (_times, _out) = (times, outwards);
        Smooth(way);
        _yaw = ClimbWay.Yaw(facing);
        Walk = Pick(_path[^1] - _path[0], stand);
        _tilt = Quaternion.Normalize(Quaternion.Inverse(ClimbWay.Turn(_yaw)) * facing);
        if (_tilt.W < 0) _tilt = Quaternion.Negate(_tilt);
        var last = _yaw;
        var first = Array.FindIndex(_run, metres => metres >= Math.Min(sidles, Metres));
        for (var i = first; i < Points; i++)
        {
            var step = _path[Math.Min(i + 1, Points - 1)] - _path[Math.Max(i - 1, 0)];
            if (Metres > Shuffle && step.LengthSquared() > 1e-10f) last = Near(Degrees(Math.Atan2(step.X, step.Y)), last);
            _course[i] = last;
        }
        Array.Fill(_course, _course[first], 0, first);
        _stand = Near(stand, last);
        if ((_calm = calm) <= 0) return;
        _sum = new double[2 + (int)Math.Ceiling(Turned / Small)];
        for (var i = 1; i < _sum.Length; i++) _sum[i] = Yaw((i - 0.5) * Small, Along(Share((i - 0.5) * Small) * Metres).Course);
        Slows(_sum);
        for (var i = 1; i < _sum.Length; i++) _sum[i] = _sum[i - 1] + _sum[i] * Small;
    }

    /// <summary>Degrees a second, the most anybody turns here: a third of a circle takes a good quarter of a second.</summary>
    private const double TurnsMost = 450;

    /// <summary>Whoever stands with their back to the way would be flung round. A turn that is too fast begins earlier, and ends later where there was no time for that; both ends stay as they are.</summary>
    /// <param name="looks">Which way they look, from the second one on, one for each small step.</param>
    private void Slows(double[] looks)
    {
        var most = Math.Max(TurnsMost, 1.02 * Math.Abs(_stand - _yaw) / Turned) * Small;
        var last = _stand;
        for (var i = looks.Length - 1; i > 0; i--) looks[i] = last = Math.Clamp(looks[i], last - most, last + most);
        last = _yaw;
        for (var i = 1; i < looks.Length; i++) looks[i] = last = Math.Clamp(looks[i], last - most, last + most);
    }

    /// <summary>Seconds until they look the way they climb.</summary>
    private double Turned => Walk.Seconds + 0.16;
    private double Share(double t) => MountTimes.Run(t, 0, Walk.Seconds, _times.WalkUpRamp, _times.WalkUpRamp);

    /// <summary>The clip nearest in length that doesn't have to hurry; the longest hurries as much as it must. On a step or two nobody turns
    /// into their way, so there are some for each direction, seen from how the player looks halfway: they turn to the animal while they step.</summary>
    private WalkUp Pick(Vector2 way, double stand)
    {
        var few = Metres <= Shuffle;
        var walk = _times.WalkUps
            .Where(w => w is { Lead: 0, Round: null } && w.Metres < Shuffle == few && InTime(w))
            .MinBy(w => Math.Abs(Math.Log((w.Metres + 0.25) / (Metres + 0.25))));
        if (walk is null && !few && Longer() is { } longer) return longer;
        walk ??= _times.WalkUps.Last(w => w is { Lead: 0, Round: null });
        if (!few || way.LengthSquared() < 1e-6f) return walk;
        var looks = _yaw + (Near(stand, _yaw) - _yaw) / 2;
        var lead = Near(-_out * (Degrees(Math.Atan2(way.X, way.Y)) - looks), 0);
        return _times.WalkUps.Where(w => w.Metres == walk.Metres).MinBy(w => Math.Abs(Near(lead - w.Lead, 0)))!;
    }

    private bool InTime(WalkUp walk) => Metres <= _times.FastestWalkUp * (walk.Seconds - _times.WalkUpRamp);

    /// <summary>On a long way round an animal the feet follow its bends, so there the spot it begins at chooses, not the length. Null: this animal has no such clips, or none that begins near
    /// here. Whoever comes straight from the side is better off with the longest straight one, even if that has to hurry a little.</summary>
    private WalkUp? Longer()
    {
        var from = new Vector2(Math.Max(0, _out * _path[0].X), _path[0].Y);
        var round = _times.WalkUps.Where(w => w.Round is { } spot && Vector2.Distance(spot, from) <= ClimbWay.RoundFrom).ToArray();
        return round.Where(InTime).MinBy(w => Vector2.DistanceSquared(w.Round!.Value, from)) ?? round.MaxBy(w => w.Seconds);
    }

    /// <summary>Where they are on it, how much of it is behind them (0 to 1), and which way they look.</summary>
    /// <param name="t">Seconds after they set out.</param>
    internal (Vector2 At, double Share, Quaternion Looks) On(double t)
    {
        var share = Share(t);
        var (at, course) = Along(share * Metres);
        return (at, share, Looks(t, course));
    }

    /// <summary>Which way they look in the moments after it: their last turn goes on for a little.</summary>
    internal Quaternion After(double t) => Looks(t, _course[^1]);

    private Quaternion Looks(double t, double course)
    {
        var over = Math.Min(_calm, Math.Min(t, Turned - t));
        var yaw = over > Small ? (Until(t + over) - Until(t - over)) / (2 * over) : Yaw(t, course);
        var upright = (float)MountTimes.Run(t, 0, 0.3, 0.1, 0.1);
        return Quaternion.Normalize(ClimbWay.Turn(yaw) * Quaternion.Slerp(_tilt, Quaternion.Identity, upright));

        double Until(double at)
        {
            var i = Math.Min((int)(at / Small), _sum.Length - 2);
            return _sum[i] + (_sum[i + 1] - _sum[i]) * (at / Small - i);
        }
    }

    /// <summary>The first steps turn the player into their way, the last ones to the animal.</summary>
    private double Yaw(double t, double course)
    {
        var walk = Walk.Seconds;
        if (Metres <= Shuffle) return _yaw + (_stand - _yaw) * MountTimes.Run(t, 0, walk + 0.10, 0.14, 0.14);
        var into = MountTimes.Run(t, 0, Math.Min(0.42, 0.65 * walk), 0.15, 0.15);
        // Late, with the last step: a foot that is down can't turn away under them.
        var to = MountTimes.Run(t, walk - 0.28, walk + 0.16, 0.12, 0.12);
        var yaw = _yaw + (course - _yaw) * into;
        return yaw + (_stand - yaw) * to;
    }

    private (Vector2 At, double Course) Along(double metres)
    {
        var i = 1;
        while (i < Points - 1 && _run[i] < metres) i++;
        var length = _run[i] - _run[i - 1];
        var w = length <= 1e-9 ? 1 : Math.Clamp((metres - _run[i - 1]) / length, 0, 1);
        return (Vector2.Lerp(_path[i - 1], _path[i], (float)w), _course[i - 1] + (_course[i] - _course[i - 1]) * w);
    }

    /// <summary>Corners become bends. The ends stay where they are.</summary>
    private void Smooth(List<Vector2> way)
    {
        var length = MountOutline.Length(way);
        var raw = new Vector2[Points];
        for (var i = 0; i < Points; i++) raw[i] = MountOutline.On(way, length * i / (Points - 1));
        var wide = Math.Min(0.22, length / 8) / Math.Max(length / (Points - 1), 1e-6);
        var reach = (int)Math.Ceiling(3 * wide);
        for (var i = 0; i < Points; i++)
        {
            Vector2 sum = default;
            var weights = 0f;
            for (var k = -reach; k <= reach; k++)
            {
                var j = i + k;
                // Past an end the way goes on as it came, turned round: so the end itself doesn't move.
                var p = j < 0 ? 2 * raw[0] - raw[Math.Min(-j, Points - 1)]
                    : j >= Points ? 2 * raw[^1] - raw[Math.Max(2 * Points - 2 - j, 0)] : raw[j];
                var w = (float)Math.Exp(-0.5 * k * k / Math.Max(wide * wide, 1e-6));
                sum += p * w;
                weights += w;
            }
            _path[i] = sum / weights;
        }
        for (var i = 1; i < Points; i++) _run[i] = _run[i - 1] + (_path[i] - _path[i - 1]).Length();
    }

    private static double Degrees(double radians) => radians * 180 / Math.PI;
    /// <summary>The same direction, named so that it is less than half a turn from <paramref name="other"/>.</summary>
    private static double Near(double degrees, double other) => degrees - 360 * Math.Round((degrees - other) / 360);
}
