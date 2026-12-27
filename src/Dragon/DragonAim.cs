// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>Where a dive leads that begins now or goes on as it is.</summary>
/// <param name="From">Where the first flame meets the ground, and <paramref name="To"/> the last.</param>
/// <param name="FlameAt">Seconds from now until then.</param>
/// <param name="FlameUntil">Seconds from now until the last flame meets the ground.</param>
/// <param name="Along">How far the middle of the fire lies behind the prey, seen from the dragon; below 0 before it.</param>
/// <param name="Aside">How far the fire passes beside it.</param>
/// <param name="Furthest">The most its feet get away from those who should see it, along the ground.</param>
/// <param name="PullsOutAt">Seconds from now until it begins to come out of its fall.</param>
internal readonly record struct DragonDive(float Falls, float Curve, Vector3 From, Vector3 To, double FlameAt, double FlameUntil, double Along, double Aside, double Furthest, double PullsOutAt)
{
    /// <summary>How low it comes, and how much burns.</summary>
    internal DragonPass Pass { get; init; }
    /// <summary>How the ground rises that burns, for each metre in X and in Z.</summary>
    internal Vector2 Rises { get; init; }
    /// <summary>From the prey to the place it falls towards, so that the fire comes down on the prey.</summary>
    internal Vector3 Before { get; init; }
    /// <summary>Whether it may tip over for this one.</summary>
    internal bool Good(double sight) => Hits(DragonNumbers.AlongAtFirst) && Furthest <= sight && Shows;
    /// <summary>Whether the prey still stands where it will burn.</summary>
    internal bool Holds => Hits(DragonNumbers.AlongAtLast);
    /// <summary>Its mouth is open when the flame leaves it, before it comes out of its fall, and until the last flame has left.</summary>
    internal bool Shows => Math.Min(FlameAt - DragonNumbers.FireFalls, PullsOutAt) >= DragonClips.DiveIn.Seconds + DragonClips.DiveFireIn.Seconds
        && FlameUntil - DragonNumbers.FireFalls <= PullsOutAt + DragonClips.PullOutBurns;
    /// <summary>It burns ground, but not its prey: from another place it falls towards it might.</summary>
    internal bool Misses => !Hits(DragonNumbers.AlongAtFirst);
    /// <summary>The middle of the fire.</summary>
    internal Vector3 Middle => (From + To) / 2;
    private bool Hits(double along) => Math.Abs(Along) <= along && Aside <= DragonNumbers.Aside;
}

/// <summary>Flies a dive ahead in numbers to see where the fire comes down. The dragon's own way is flown, so what is seen here is what happens.</summary>
internal static class DragonAim
{
    private const float Step = 1 / 30f, Longest = 20;
    private static readonly Vector3 s_jet = new(0, -MathF.Sin(DragonNumbers.JetBelow * MathF.PI / 180), MathF.Cos(DragonNumbers.JetBelow * MathF.PI / 180));

    /// <summary>Where the jet of a body meets the ground, if it reaches so far.</summary>
    /// <param name="ground">A place on it.</param>
    /// <param name="rises">How it rises from there, for each metre in X and in Z.</param>
    internal static Vector3? Lands(Vector3 at, Quaternion attitude, Vector3 ground, Vector2 rises = default)
    {
        var mouth = at + Vector3.Transform(DragonNumbers.Mouth, attitude);
        var jet = Vector3.Transform(s_jet, attitude);
        var falls = rises.X * jet.X + rises.Y * jet.Z - jet.Y;
        var far = falls > 0.01f ? (mouth.Y - ground.Y - rises.X * (mouth.X - ground.X) - rises.Y * (mouth.Z - ground.Z)) / falls : float.MaxValue;
        return far is > 0 and <= DragonNumbers.JetReaches ? mouth + jet * far : null;
    }

    /// <summary>The dive on a prey, for one that circles or dives already. Null: no fire would come down.</summary>
    /// <param name="eyes">Where those are who should see all of it; the middle it circles round when nobody says.</param>
    /// <param name="over">How low it comes and how much burns; the first of <see cref="DragonNumbers.Passes"/> when nobody says.</param>
    /// <param name="before">From the prey to the place it falls towards.</param>
    /// <param name="rises">How the ground rises about the prey.</param>
    internal static DragonDive? Look(DragonWay way, Vector3 at, Vector3 prey, float falls, float curve, Vector3? eyes = null, DragonPass? over = null, Vector3 before = default, Vector2 rises = default)
    {
        var seen = eyes ?? way.Middle;
        var pass = over ?? DragonNumbers.Passes[0];
        var strip = pass.Strip;
        way = way.Copy();
        if (way.Part == DragonPart.Circle) way.Dive(prey, falls, curve, pass.Low, before);
        else way.Aim(prey, falls, curve);

        Vector3? from = null, to = null;
        Vector3 along = default;
        double begins = 0, ends = 0, furthest = 0, last = 0, pulls = 0;
        for (var t = 0f; t < Longest; t += Step)
        {
            var order = way.Step(Step, at, null);
            at += order.Velocity * Step;
            if (pulls == 0 && way.Part == DragonPart.PullOut) pulls = t + Step;
            var away = DragonWay.FeetOff(at, order.Attitude, seen);
            furthest = Math.Max(furthest, away);
            // On its way back up, and coming nearer again.
            if (way.Part is not (DragonPart.Tip or DragonPart.Dive or DragonPart.PullOut) && away < last) break;
            last = away;
            if (to is not null || Lands(at, order.Attitude, prey, rises) is not { } lands) continue;
            if (from is not { } first)
            {
                along = Vector3.Normalize((order.Velocity with { Y = 0 }) + new Vector3(0, 0, 1e-6f));
                // The middle of the fire is meant for the prey.
                if (Vector3.Dot(lands - prey, along) < -strip / 2) continue;
                (from, begins) = (lands, t + Step);
            }
            else if (Vector3.Distance(lands, first) is var run && run >= strip)
            {
                (to, ends) = (first + (lands - first) * strip / run, t + Step);
                way.Free();
            }
        }
        if (from is not { } a || to is not { } b) return null;
        var line = Vector3.Normalize(b - a);
        var off = prey - a;
        var on = Vector3.Dot(off, line);
        return new(falls, curve, a, b, begins, ends, strip / 2 - on, (off - line * on).Length(), furthest, pulls) { Pass = pass, Before = before, Rises = rises };
    }

    /// <summary>The places it comes through low over the ground before it is over the one that burns, and where its right wing is there.</summary>
    internal static List<(Vector3 At, Vector3 Right)> Before(DragonWay way, Vector3 at, Vector3 prey, in DragonDive dive)
    {
        List<(Vector3, Vector3)> places = [];
        way = way.Copy();
        way.Dive(prey, dive.Falls, dive.Curve, dive.Pass.Low, dive.Before);
        var next = 0.0;
        for (var t = 0f; t < dive.FlameUntil + 2; t += Step)
        {
            var order = way.Step(Step, at, null);
            at += order.Velocity * Step;
            var ahead = Vector3.Normalize((order.Velocity with { Y = 0 }) + new Vector3(0, 0, 1e-6f));
            if (at.Y > prey.Y + DragonNumbers.BeforeFrom) continue;
            if (Vector3.Dot(dive.From - at, ahead) <= 0) break;
            if ((next -= Step) > 0) continue;
            next = DragonNumbers.BeforeEvery;
            places.Add((at, new Vector3(ahead.Z, 0, -ahead.X) * (float)DragonNumbers.Wing));
        }
        return places;
    }

    /// <summary>The best way down for one that dives already, of those that don't lead it out of sight: as it falls now, or steeper, flatter, or bending more or less.</summary>
    /// <param name="flown">The dive it flies. It may fall at an angle that is none of the others: left out, it would lose a prey that stands still.</param>
    /// <param name="stands">Its prey is where it was when it tipped over: then it goes on with the dive whose land was looked at, as long as that one leads there.</param>
    internal static DragonDive? Best(DragonWay way, Vector3 at, Vector3 prey, in DragonDive flown, Vector3? eyes = null, bool stands = false)
    {
        DragonDive? best = null;
        var (over, before, rises) = (flown.Pass, flown.Before, flown.Rises);
        Try(ref best, flown.Falls, flown.Curve);
        if (stands && best is { Misses: false } same) return same;
        var mine = Math.Max(0, Array.IndexOf(DragonNumbers.Curves, flown.Curve));
        for (var i = Math.Max(0, mine - 1); i <= Math.Min(mine + 1, DragonNumbers.Curves.Length - 1); i++)
            foreach (var falls in DragonNumbers.FallsLate) Try(ref best, falls, DragonNumbers.Curves[i]);
        return best;

        void Try(ref DragonDive? best, float falls, float curve)
        {
            if (Look(way, at, prey, falls, curve, eyes, over, before, rises) is { } dive && dive.Furthest <= DragonNumbers.SightAtLast && (best is not { } now || Off(dive) < Off(now))) best = dive;
        }

        static double Off(DragonDive dive) => Math.Abs(dive.Along) + 2 * dive.Aside;
    }

    /// <summary>How far one that flies on as it does now gets away from somebody, along the ground, until it is on its way back up and comes nearer again.</summary>
    internal static double Away(DragonWay way, Vector3 at, Vector3 seen)
    {
        way = way.Copy();
        double furthest = 0, before = 0;
        for (var t = 0f; t < Longest; t += Step)
        {
            var order = way.Step(Step, at, null);
            at += order.Velocity * Step;
            var away = DragonWay.FeetOff(at, order.Attitude, seen);
            furthest = Math.Max(furthest, away);
            if (way.Part is not (DragonPart.Tip or DragonPart.Dive or DragonPart.PullOut) && away < before) break;
            before = away;
        }
        return furthest;
    }
}
