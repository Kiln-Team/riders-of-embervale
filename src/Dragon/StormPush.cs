// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>How fast somebody is on their own legs, in metres a second: as they run, and as they give all they have.</summary>
internal readonly record struct StormPace(float Runs, float Sprints)
{
    /// <summary>A player of the game, without anything that makes them faster.</summary>
    internal static readonly StormPace Player = new(5, 8);
}

/// <summary>
/// How hard the wind of her storm pushes somebody (out/dragon/fight2/STORM.md). It takes nobody's controls: it is added to their own speed in each step of the game, on the server and on the player's own
/// game alike (<see cref="StormWinds"/>). It is said the other way round, by what is left of their own speed: whoever stands is driven out, whoever runs against it holds their ground
/// between the gusts and loses some in them, and only who gives all they have wins ground in a gust too. Whoever goes with it, or across it, is pushed like one who stands.
/// </summary>
internal static class StormPush
{
    /// <summary>Metres a second somebody is left with against the wind: as they stand, run, and sprint; below 0 it drives them. What a sprint is left with is a player's, and for a mount as much more as it is faster.</summary>
    private static readonly (float Stands, float Runs, float Sprints) s_lull = (-1.2f, 0, 3.5f), s_gust = (-4.5f, -1.5f, 1.25f);

    /// <summary>Its last metres out there, over which it dies away.</summary>
    private const float Fades = 4;

    /// <summary>Metres a second outward.</summary>
    /// <param name="wind">How much there is of the wind between the gusts.</param>
    /// <param name="gust">0: between two gusts, 1: in the middle of one.</param>
    /// <param name="against">Their own speed towards her.</param>
    internal static float Drives(float wind, float gust, float against, StormPace pace)
    {
        var faster = pace.Sprints / StormPace.Player.Sprints;
        return float.Lerp(In(s_lull) * wind, In(s_gust), gust);

        float In((float Stands, float Runs, float Sprints) left)
        {
            // Whoever is faster than a sprint, as in a roll, keeps all that is more.
            var own = Math.Clamp(against, 0, pace.Sprints);
            var stays = own <= pace.Runs ? float.Lerp(left.Stands, left.Runs, own / pace.Runs) : float.Lerp(left.Runs, left.Sprints * faster, (own - pace.Runs) / (pace.Sprints - pace.Runs));
            return own - stays;
        }
    }

    /// <summary>What is added to somebody's speed.</summary>
    /// <param name="t">The seconds of <paramref name="course"/>.</param>
    /// <param name="off">Where they are from its middle.</param>
    /// <param name="goes">Their own speed.</param>
    /// <param name="share">What reaches them of it (<see cref="StormShare"/>).</param>
    internal static Vector3 On(StormCourse course, double t, Vector3 off, Vector3 goes, StormPace pace, float share, out StormFelt felt)
    {
        felt = default;
        var far = MathF.Sqrt(off.X * off.X + off.Z * off.Z);
        if (far < 0.05f || far >= StormCourse.FrontTo) return default;
        // At each place the wind between them dies away with her last front, not before it: else that one would meet somebody who runs freely again.
        var last = StormCourse.Pushes[^1];
        var (wind, gust) = (StormCourse.Wind(t <= last ? t : Math.Max(last, t - far / StormCourse.FrontRuns)), StormCourse.Gust(t, far));
        var much = StormCourse.Share(far) * share * Math.Min(1, (StormCourse.FrontTo - far) / Fades);
        if (!(much > 0) || wind <= 0 && gust <= 0) return default;
        var way = new Vector3(off.X / far, 0, off.Z / far);
        var against = -(goes.X * way.X + goes.Z * way.Z);
        var drives = Drives(wind, gust, against, pace) * much;
        felt = new(Math.Clamp(gust * much, 0, 1), way, against - drives);
        return way * drives;
    }
}

/// <summary>How much of the wind reaches somebody, over time: less behind a guard, down in a hole and behind something solid. It goes over from one to the other in a moment that begins a little later than it is said, so that a player's own game hears of it in time and does the same.</summary>
/// <param name="At">The second of her storm at which it begins to change.</param>
internal readonly record struct StormShare(float Was, float To, double At)
{
    /// <summary>Seconds it is said ahead, and seconds it takes.</summary>
    internal const double Ahead = 0.25, Takes = 0.3;
    internal float Now(double t) => float.Lerp(Was, To, (float)Math.Clamp((t - At) / Takes, 0, 1));
    internal StormShare Turns(float to, double t) => new(Now(t + Ahead), to, t + Ahead);
}
