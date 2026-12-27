// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One figure, or two of them on each other's heels: the second begins before the first one has run out, and turns it back.</summary>
/// <param name="After">Seconds from the beginning of the first one to that of the second.</param>
internal readonly record struct SkyPlan(SkyFigure First, SkyFigure Second = SkyFigure.None, double After = double.PositiveInfinity)
{
    internal bool Both => Second != SkyFigure.None;
    /// <summary>Which of the two its body goes by, so many seconds into the first one, when it says each of them so long before.</summary>
    internal bool Turned(double t, double says) => Both && t > After - says;

    public static implicit operator SkyPlan(SkyFigure figure) => new(figure);
}

/// <summary>
/// The figures it throws somebody about with (<see cref="SkyFigure"/>), as wishes over time: what its rider would press for them. So each is a piece of its own flight, with the looks, the sounds and the weight that has.
/// Its body never lies about them: before the sign it comes out of whatever turn it is in and flies straight on, and from the sign on it goes the way of the throw, slowly at first. Whoever watches it instead of the sign
/// leans the right way too.
/// </summary>
internal static class SkyMoves
{
    /// <summary>So much of the turn it has by the moment the throw begins, and so far its nose is up or down by then.</summary>
    private const double Shoulder = 0.5, NoseUp = 20, NoseDown = -18;
    private const double Banks = 1.25, Rears = 62, RearsFrom = 0.2, RearsUntil = 1.1, Falls = -84, FallsFrom = 0.2, FallsUntil = 0.8, Rises = 34, RisesUntil = 1.9, RollsAt = 0.35, RollsOut = 1.6;

    /// <summary>What it wants so many seconds into the figure, below 0 before it. Null: that is over, or there is none, and it goes on its way.</summary>
    /// <param name="before">The same for the step before: what is pressed once is pressed as its moment goes by.</param>
    /// <param name="says">Seconds before the figure in which the sign for it comes, and its body begins to say it.</param>
    internal static AirWish? Of(SkyFigure figure, double before, double t, double says)
    {
        if (double.IsNegativeInfinity(t)) return null;
        var side = figure is SkyFigure.BankLeft or SkyFigure.RollLeft ? -1 : 1;
        var share = t >= 0 ? 1 : t <= -says ? 0 : Math.Pow(1 + t / says, 2);
        bool Now(double at) => before < at && t >= at;
        AirWish Goes(double turn, double up = 0) => new(0, turn, false, false, false, 0, null, Wings.LevelLook + up);
        AirWish Works(double turn, double up, bool beats = false, int rolls = 0) => new(1, turn, true, beats, false, rolls, null, Wings.LevelLook + up);
        switch (figure)
        {
            case SkyFigure.BankLeft or SkyFigure.BankRight:
                return t < 0 ? Goes(side * Shoulder * share) : t < Banks ? Goes(side) : null;
            case SkyFigure.Climbs:
                return t < -says ? Goes(0) : t < RearsFrom ? Works(0, NoseUp * share) : t < RearsUntil ? Works(0, Rears, Now(RearsFrom)) : null;
            case SkyFigure.Drops:
                return t < FallsFrom ? Goes(0, NoseDown * share) : t < FallsUntil ? Goes(0, Falls) : t < RisesUntil ? Works(0, Rises) : null;
            case SkyFigure.RollLeft or SkyFigure.RollRight:
                return t < RollsAt + 0.8 ? Works(side * Shoulder * share, 0, rolls: Now(RollsAt) ? side : 0) : t < RollsOut ? Goes(side) : null;
            default:
                return Now(0) ? Goes(0) with { Beats = true } : null;
        }
    }

    /// <summary>The same for two on each other's heels, by the time of the first.</summary>
    internal static AirWish? Of(in SkyPlan plan, double before, double t, double says) =>
        plan.Turned(t, says) ? Of(plan.Second, before - plan.After, t - plan.After, says) : Of(plan.First, before, t, says);

    /// <summary>What may come on the heels of it: a turn goes over into the other one, and out of a climb it tips to a side. Nothing on those of a drop: the view still
    /// comes after that; and no drop: it can't fall out of a climb so soon.</summary>
    internal static IReadOnlyList<SkyFigure> Heels(SkyFigure figure) => figure switch
    {
        SkyFigure.BankLeft => [SkyFigure.BankRight],
        SkyFigure.BankRight => [SkyFigure.BankLeft],
        SkyFigure.Climbs => [SkyFigure.BankLeft, SkyFigure.BankRight],
        _ => [],
    };

    /// <summary>The same one to the other side; null for one that has none.</summary>
    internal static SkyFigure? Mirrored(SkyFigure figure) => figure switch
    {
        SkyFigure.BankLeft => SkyFigure.BankRight, SkyFigure.BankRight => SkyFigure.BankLeft,
        SkyFigure.RollLeft => SkyFigure.RollRight, SkyFigure.RollRight => SkyFigure.RollLeft,
        _ => null,
    };

    /// <summary>What it does instead of two on each other's heels: two others, and where it has no room for any two, one alone.</summary>
    internal static IReadOnlyList<SkyPlan> Instead(SkyPlan plan)
    {
        if (!plan.Both) return [.. Instead(plan.First).Select(static figure => (SkyPlan)figure)];
        SkyFigure[] firsts = [plan.First, .. ((SkyFigure[])[SkyFigure.BankLeft, SkyFigure.BankRight]).Where(first => first != plan.First)];
        return [plan, .. from first in firsts from second in Heels(first) let other = plan with { First = first, Second = second } where other != plan select other, .. Instead((SkyPlan)plan.First)];
    }

    /// <summary>What it does instead where it has no room for this one, the best first. The last one always goes.</summary>
    internal static IReadOnlyList<SkyFigure> Instead(SkyFigure figure) => figure switch
    {
        SkyFigure.None => [SkyFigure.None],
        SkyFigure.Climbs => [figure, SkyFigure.BankLeft, SkyFigure.BankRight, SkyFigure.None],
        SkyFigure.Drops => [figure, SkyFigure.Climbs, SkyFigure.BankRight, SkyFigure.BankLeft, SkyFigure.None],
        SkyFigure.RollLeft => [figure, SkyFigure.RollRight, SkyFigure.BankLeft, SkyFigure.BankRight, SkyFigure.Climbs, SkyFigure.None],
        SkyFigure.RollRight => [figure, SkyFigure.RollLeft, SkyFigure.BankRight, SkyFigure.BankLeft, SkyFigure.Climbs, SkyFigure.None],
        _ => [figure, Mirrored(figure)!.Value, SkyFigure.Climbs, SkyFigure.None],
    };
}

/// <summary>It thinks a figure through before it begins one: flown as it would be, whether there is room for it.</summary>
internal sealed class SkyRoom(Wings how, HorseNumbers own, SkyGround ground, Func<WorldPosition, WorldPosition, Probe> clear)
{
    private const double Step = 1 / 15.0, Looks = 0.5;

    /// <summary>Where it will be, step by step until it is over, and how fast it goes there.</summary>
    /// <param name="until">Seconds until it begins: so long it flies straight on, and says it.</param>
    /// <param name="says">So many of them its body says it.</param>
    /// <param name="lasts">Seconds of it.</param>
    private IEnumerable<(WorldPosition At, Vector3 Goes)> Flies(SkyPlan figure, SkySight now, double until, double says, double lasts)
    {
        var flying = now.Wings?.Copy() ?? new Flying(how, own);
        if (now.Wings is null) flying.Take(now.Heading, now.Speed, 0, 0);
        var at = now.At;
        for (var t = -until; t < lasts; t += Step)
        {
            flying.Step(new AirStep(Step, SkyMoves.Of(figure, t - Step, t, says) ?? new(0, 0, false, false, false, 0, null, Wings.LevelLook), true));
            at = new(at.X + flying.Velocity.X * Step, at.Y + flying.Velocity.Y * Step, at.Z + flying.Velocity.Z * Step);
            yield return (at, flying.Velocity);
        }
    }

    /// <summary>Where it will be in the next so many seconds, place by place, flying on as it does now, so far into the figure.</summary>
    internal static List<WorldPosition> Goes(SkyPlan figure, WorldPosition at, Flying wings, double t, double says, double seconds)
    {
        var (flying, all, looks) = (wings.Copy(), new List<WorldPosition>(), 0.0);
        for (var until = t + seconds; t < until; t += Step)
        {
            flying.Step(new AirStep(Step, SkyMoves.Of(figure, t, t + Step, says) ?? new(0, 0, false, false, false, 0, null, Wings.LevelLook), true));
            at = new(at.X + flying.Velocity.X * Step, at.Y + flying.Velocity.Y * Step, at.Z + flying.Velocity.Z * Step);
            if ((looks += Step) < Looks && t + Step < until) continue;
            looks = 0;
            all.Add(at);
        }
        return all;
    }

    /// <summary>Where it ends.</summary>
    internal WorldPosition Ends(SkyPlan figure, in SkySight now, double until, double says, double lasts) => Flies(figure, now, until, says, lasts).Last().At;

    /// <param name="least">Metres of air it needs under it all the way.</param>
    /// <param name="low">The lowest place of it: whether it may come down there is for somebody else to say.</param>
    /// <returns>No: no room. Later: nobody can say in this step.</returns>
    internal Probe For(SkyPlan figure, in SkySight now, double until, double says, double lasts, double least, out WorldPosition low)
    {
        var (at, seen, goes) = (now.At, now.At, Vector3.Zero);
        low = at;
        var looks = Looks;
        foreach (var step in Flies(figure, now, until, says, lasts))
        {
            (at, goes) = step;
            if (at.Y < low.Y) low = at;
            if ((looks += Step) < Looks) continue;
            looks = 0;
            var found = ground(Flat.Of(at), Math.Max(at.Y, now.At.Y) + SkyNumbers.LooksFrom, out var y);
            if (found != Probe.Yes) return found;
            if (at.Y - y < least) return Probe.No;
            var free = SkyWay.Free(clear, seen with { Y = seen.Y + 1.5 }, at with { Y = at.Y + 1.5 });
            if (free != Probe.Yes) return free;
            seen = at;
        }
        // It comes out of it fast, and needs its time to turn.
        WorldPosition to = new(at.X + goes.X * SkyNumbers.RoomAfter, at.Y, at.Z + goes.Z * SkyNumbers.RoomAfter);
        var known = ground(Flat.Of(to), Math.Max(at.Y, now.At.Y) + SkyNumbers.LooksFrom, out _);
        return known != Probe.Yes ? known : SkyWay.Free(clear, at with { Y = at.Y + 1.5 }, to with { Y = to.Y + 1.5 });
    }
}
