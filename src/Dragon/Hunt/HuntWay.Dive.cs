// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// Her dive from two hundred and forty metres (out/dragon/rage/RAGE.md). At the top of her way up (HuntWay.Rage.cs) she tips over slowly, and then nothing holds her any more: every second of the fall she is faster than in the one
/// before, until she is as fast as the clip of her blow is where it begins. All of it goes by one clock, whose zero is the moment she is at the top.
/// </summary>
internal sealed partial class HuntWay
{
    /// <summary>Seconds from the top: she tips over; she falls faster than she could still hang there; her nose is down; and she is as high as the clip of her blow begins.</summary>
    internal const double TipsOver = RageCourse.Top - RageCourse.Tips, FallsAt = 1.2, NoseDown = TipsOver + 2;
    internal static readonly double TipsIn = RageCourse.Top - HuntClips.BombStrikes;
    /// <summary>And the blow.</summary>
    internal static double StrikesIn => TipsIn + HuntClips.BombStrikes;
    /// <summary>Where another place is taken at the top she turns there no farther than this, in degrees, and is round in so many seconds.</summary>
    internal const float TurnsTo = 60, TurnsToIn = 4.4f;

    private static readonly IReadOnlyList<DragonCarry> s_lands = DragonTables.Of("bomb_land")!.Carried, s_out = DragonTables.Of("bomb_out")!.Carried;
    /// <summary>So far under the old ground her feet lie in her crater, and so far behind its middle.</summary>
    internal static readonly float Lies = -s_lands[^1].Up;
    internal const float LiesBehind = 0.9f;
    /// <summary>So far ahead of there she stands once she is out.</summary>
    internal static readonly float OutAhead = s_out[^1].Ahead;
    /// <summary>So fast she is as that clip begins: ahead and up.</summary>
    private static readonly Vector3 s_falls = new(0, (s_lands[1].Up - s_lands[0].Up) / s_lands[1].At, (s_lands[1].Ahead - s_lands[0].Ahead) / s_lands[1].At);
    /// <summary>At the top the point she turns about is so far over that same point where the clip of her blow begins, and so far short of it: from there she falls straight into that clip.</summary>
    internal static readonly float TopHigh = RageCourse.High - Strikes(Vector3.Zero, 0).Y;
    internal const float TopShort = 24;
    // After all it is reckoned from: what is written first is made first.
    private static readonly HuntCurve s_plunges = new(Vector3.Zero, Vector3.Zero, new(0, -TopHigh, TopShort), s_falls, (float)TipsIn);

    /// <summary>How she looks as she strikes; and what she still has to turn for it from how she looked at the top.</summary>
    private float _ends, _turnsBy;
    /// <summary>How she looked, leaned and held her nose where the way she is on began.</summary>
    private (float Yaw, float Bank, float Nose) _began;

    /// <summary>The way down as if it went along Z, from the point at the top.</summary>
    private static Vector3 Down(double t) => s_plunges.At((float)Math.Clamp(t, 0, TipsIn));

    /// <summary>Where the point she turns about has to be at the top to come down on that place.</summary>
    /// <param name="ends">How she looks as she strikes, and climbs out. At the top she looks that way already.</param>
    internal static Vector3 TopFor(Vector3 middle, float ends) => OnTheWayDown(middle, ends, TipsIn);

    /// <summary>A place on that way, so many seconds before she is where the clip of her blow begins.</summary>
    internal static Vector3 OnTheWayDown(Vector3 middle, float ends, double before) => Strikes(middle, ends) + Vector3.Transform(Down(TipsIn - before) - Down(TipsIn), Level(ends));

    /// <summary>The point she turns about as the clip of her blow begins.</summary>
    private static Vector3 Strikes(Vector3 middle, float yaw) => Carried(middle - Vector3.Transform(Vector3.UnitZ, Level(yaw)) * LiesBehind, yaw, s_lands[0]);

    /// <summary>She is at the top: she tips over, and falls onto that place.</summary>
    /// <param name="middle">Of the crater, on the ground as it was.</param>
    internal void Tips(Vector3 middle, float ends, Vector3 at)
    {
        if (Part is not (HuntPart.Hovers or HuntPart.Flies or HuntPart.Away)) return;
        (_tip, _ends, _turnsBy) = ((at, Yaw), ends, Off(Yaw, ends));
        (_led, _leads, _since, _depth, _deep, _bursts, _hung) = (Vector3.Zero, Vector3.Zero, 0, Lies, Lies, null, false);
        var over = Part == HuntPart.Hovers && _falling ? _in : 0;
        Go(HuntPart.Tips);
        Aims(middle);
        _in = over;
    }

    /// <summary>Where she was as she tipped over.</summary>
    internal Vector3 FallsFrom => _tip.From;
    /// <summary>What is still left then, so many seconds before the clip of her blow, of what she was led aside for: 1 at the top.</summary>
    internal static float StillAside(double before) => 1 - DragonFlight.Soft((float)((TipsIn - before) / TipsIn));
    /// <summary>The way she looks as she strikes.</summary>
    internal float Ends => _ends;
    /// <summary>The middle of the place she falls on.</summary>
    internal Vector3 FallsOn => _falls + Vector3.Transform(Vector3.UnitZ, Level(Ends)) * LiesBehind;

    /// <summary>Another place than the one below: as long as she falls she can still be led there.</summary>
    internal void Aims(Vector3 middle)
    {
        if (Part != HuntPart.Tips) return;
        (_led, _since) = (Led((float)_in), (float)_in);
        _falls = middle - Vector3.Transform(Vector3.UnitZ, Level(Ends)) * LiesBehind;
        _leads = Strikes(middle, Ends) - (_tip.From + Vector3.Transform(Down(TipsIn), Level(Ends)));
    }

    private Vector3 Led(float t) => Vector3.Lerp(_led, _leads, DragonFlight.Soft((t - _since) / Math.Max((float)TipsIn - _since, 0.1f)));
    private Vector3 Falling(double t) => t >= TipsIn ? InTheHole(t - TipsIn).At : _tip.From + Vector3.Transform(Down(t), Level(Ends)) + Led((float)t);

    private DragonOrder Tips(float seconds, Vector3 at)
    {
        Yaw = _tip.Yaw + _turnsBy * DragonFlight.Soft((float)_in / TurnsToIn);
        _velocity = Keeps(Falling, _in, seconds, at, DragonFlight.Soft((float)(_in / FallsAt)));
        return Hangs(seconds, 0, TipsNose(_in));
    }

    private static float TipsNose(double since) => float.Lerp(HangsNose, s_lands[0].Nose, DragonFlight.Soft((float)((since - TipsOver) / (NoseDown - TipsOver))));
}
