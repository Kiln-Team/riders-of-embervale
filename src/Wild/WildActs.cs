// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Something a wild animal does by itself: a state of its graph (blocks/animations.json, art/anim/herd.py and feeding.py).</summary>
/// <param name="Seconds">How long its clip is; of a loop one round.</param>
/// <param name="Low">Its head is in the grass: before it goes anywhere the head comes up (<see cref="WildActs.Rest"/>).</param>
/// <param name="Until">It goes by the hoof, or through the whole body: before so many seconds only a fright cuts it off, and after them it is left only to go away from somebody. 0: it can be left at any
/// time.</param>
internal sealed record WildAct(string Name, Guid State, double Seconds, bool Loops = false, bool Low = false, double Until = 0)
{
    /// <param name="clip">Its state on the graph has the same name.</param>
    /// <param name="seconds">The animal's own list of its clips' lengths.</param>
    internal static WildAct Read(string clip, MountPart seconds, bool loops = false) => new(clip, BlockIds.Derive(SaddlePolicy.ModId, "state", clip), seconds.Number(clip), loops);

    internal uint Id { get; } = PlayerAnimStates.IdOf(State);
}

/// <summary>
/// The day of a wild animal, and which clip of its shows what. All of it is shown as the way the body stands and moves, never as an action played on it: under an action the game holds a body still, and
/// one that shies goes while it does. A state that doesn't loop holds its last picture, and each ends as it began, standing: what comes next may come a moment late.
/// What an animal has no clip for (null) it doesn't do: it stands, or goes on.
/// </summary>
internal sealed class WildActs
{
    /// <summary>The clips it grazes with, standing.</summary>
    internal IReadOnlyList<WildAct> Grazing { get; }
    /// <summary>It goes on with its nose in the grass, <see cref="WildLife.Browses"/> metres a second.</summary>
    internal WildAct? WalkLow { get; }
    /// <summary>From the grass back to standing. It is the standing itself, only that it comes slower.</summary>
    internal WildAct? Rest { get; }
    internal WildAct? Look { get; }
    internal WildAct? Winded { get; }
    /// <summary>Somebody is there: its head is up, its ears on them, its weight behind.</summary>
    internal WildAct? Uneasy { get; }
    /// <summary>And a step aside, <see cref="WildWays.StepsAside"/> metres.</summary>
    internal WildAct? UneasyLeft { get; }
    internal WildAct? UneasyRight { get; }
    /// <summary>It shies: drops, is thrown round and leaves in a canter. The number "turn" says how far round (<see cref="WildWays"/>). Out of the grass the same comes a little slower.</summary>
    internal WildAct? Startle { get; }
    internal WildAct? StartleLow { get; }
    internal WildAct? Shake { get; }
    /// <summary>Out of a hand <see cref="WildLife.ComesTo"/> metres before it.</summary>
    internal WildAct EatHand { get; }
    /// <summary>Seconds into that until its lips have it: from then on the hand is empty (art/anim/feeding.py, TAKES).</summary>
    internal double TakesIt { get; }

    internal WildWays Ways { get; }
    internal IReadOnlyList<WildAct> All { get; }

    internal WildActs(MountPart acts, MountPart seconds)
    {
        Ways = new(acts.Find("aside"), acts.Find("startle"), seconds);
        Grazing = acts.Has("graze") ? [.. acts.Words("graze").Select(clip => Read(clip, low: true))] : [];
        WalkLow = One(acts, "browse", loops: true, low: true);
        Rest = One(acts, "rest", loops: true);
        (Look, Winded, Uneasy) = (One(acts, "look"), One(acts, "winded", loops: true), One(acts, "uneasy", loops: true));
        if (acts.Find("aside") is { } aside) (UneasyLeft, UneasyRight) = (Read(aside.Text("left"), until: Ways.AsideStands), Read(aside.Text("right"), until: Ways.AsideStands));
        if (acts.Find("startle") is { } startle)
        {
            Startle = Read(startle.Text("clip"), until: Ways.Shies);
            StartleLow = startle.Has("low") ? Read(startle.Text("low"), until: Ways.Shies) : Startle;
        }
        if (acts.Has("shake")) Shake = Read(acts.Text("shake"), until: seconds.Number(acts.Text("shake")));
        var eat = acts["eat"];
        EatHand = Read(eat.Text("clip"), until: seconds.Number(eat.Text("clip")));
        TakesIt = eat.Number("takes");
        All = [.. ((WildAct?[])[.. Grazing, WalkLow, Rest, Look, Winded, Uneasy, UneasyLeft, UneasyRight, Startle, StartleLow, Shake, EatHand]).OfType<WildAct>().Distinct()];
        if (Rest is null && All.Any(act => act.Low)) throw acts.Wrong("rest", "is missing: something else is done with the nose in the grass");

        WildAct? One(MountPart part, string name, bool loops = false, bool low = false) => part.Has(name) ? Read(part.Text(name), loops, low) : null;
        WildAct Read(string clip, bool loops = false, bool low = false, double until = 0) => new(clip, BlockIds.Derive(SaddlePolicy.ModId, "state", clip), seconds.Number(clip), loops, low, until);
    }

    internal bool IsAside(WildAct? act) => act is not null && (act == UneasyLeft || act == UneasyRight);
}

/// <summary>Where the body goes in the clips that go somewhere, as art/anim/herd.py made them (bolt, aside): the hooves stand still only when the body goes just so.
/// tests/WarHorse.Tests/hooves.json has the same ways out of the clips' own file.</summary>
internal sealed class WildWays
{
    /// <summary>Degrees it is thrown round at the most.</summary>
    internal double Turns { get; }
    /// <summary>The point it turns about lies between the hind hooves, so many metres ahead of its middle.</summary>
    internal double Hips { get; }
    /// <summary>From when to when it turns, from when it goes ahead, how much faster it gets in a second, and how long all of it takes.</summary>
    internal double TurnsFrom { get; }
    internal double TurnsUntil { get; }
    internal double GoesFrom { get; }
    internal double Push { get; }
    internal double Shies { get; }
    internal double StepsAside { get; }
    internal double AsideFrom { get; }
    internal double AsideUntil { get; }
    /// <summary>All four hooves are down again then.</summary>
    internal double AsideStands { get; }
    /// <summary>Metres per second with which it leaves: the canter after it begins with this.</summary>
    internal double Leaves => Push * (Shies - GoesFrom);

    internal WildWays(MountPart? aside, MountPart? startle, MountPart seconds)
    {
        if (startle is not null)
        {
            (Turns, Hips) = (startle.Number("degrees"), startle.Number("about"));
            (TurnsFrom, TurnsUntil) = startle.Two("turns");
            (GoesFrom, Push, Shies) = (startle.Number("goes_from"), startle.Number("push"), seconds.Number(startle.Text("clip")));
        }
        if (aside is not null) (StepsAside, AsideFrom, AsideUntil, AsideStands) = (aside.Number("metres"), aside.Number("from"), aside.Number("until"), aside.Number("stands"));
    }

    /// <summary>Where it is after so many seconds of shying, from where it stood and faced: metres to its right and ahead, and degrees to the right.</summary>
    /// <param name="share">Of <see cref="Turns"/>: -1 to the left, 1 to the right.</param>
    internal (double Aside, double Ahead, double Yaw) Shy(double share, double at)
    {
        at = Math.Clamp(at, 0, Shies);
        const int parts = 48;
        double x = 0, z = 0;
        // Only the last part of it goes ahead: up to then it stands on its hind hooves.
        var step = Math.Max(0, at - GoesFrom) / parts;
        for (var i = 0; i < parts && step > 0; i++)
        {
            var (s, c) = Math.SinCos(Round(share, GoesFrom + (i + 0.5) * step) * Math.PI / 180);
            var goes = Push * (i + 0.5) * step * step;
            (x, z) = (x + s * goes, z + c * goes);
        }
        var yaw = Round(share, at);
        var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
        return (x - Hips * sin, z + Hips - Hips * cos, yaw);
    }

    private double Round(double share, double at) => share * Turns * Smooth((at - TurnsFrom) / (TurnsUntil - TurnsFrom));

    /// <summary>Metres to the side after so many seconds of a step aside.</summary>
    internal double Aside(double at) => StepsAside * Smooth((at - AsideFrom) / (AsideUntil - AsideFrom));

    /// <summary>0 to 1 with flat ends, as in art/anim/rig.py.</summary>
    private static double Smooth(double share)
    {
        var s = Math.Clamp(share, 0, 1);
        return s * s * s * (s * (6 * s - 15) + 10);
    }
}
