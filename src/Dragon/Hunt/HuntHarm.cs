// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a blow does to the body it hits: nothing, a jerk that stops them in nothing they do, a stagger, thrown over where they stand, or through the air.</summary>
internal enum HuntThrow : byte { None, Nudges, Shoves, Down, Near, Far }

/// <summary>One of her blows on one player.</summary>
/// <param name="Share">Of their full health what shall be gone after it, in the best armor there is: less armor lets more through.</param>
internal readonly record struct HuntHit(EntityId Who, HuntBlow Blow, double Share)
{
    /// <summary>Fire: another armor counts against it.</summary>
    internal bool Burns { get; init; }
    internal HuntThrow Throws { get; init; }
    /// <summary>The way they fly, level and one metre long.</summary>
    internal Vector3 Way { get; init; }
    /// <summary>A shield held against it helps.</summary>
    internal bool Blocks { get; init; }
    /// <summary>What it does to them behind a guard that held: a place they would be thrown to has been looked at as well.</summary>
    internal (HuntThrow Throws, Vector3 Way) Guarded { get; init; }
    /// <summary>Where it came from, metres from the bait.</summary>
    internal Vector3 From { get; init; }
    /// <summary>It goes on for a while, bit by bit: burning ground.</summary>
    internal bool Lingers { get; init; }
}

/// <summary>
/// How hard the game has to hit so that a wanted share of somebody's health is gone. Of a blow the game takes off as many points as their armor has, and leaves a fifth of it at least: so one measured by health alone all but
/// disappears in good armor. A fight in the game on December 24 (340 points) had 73 of a wing's 363 left, 221 of 561 and 155 of 495; labs 91 and 92 measured it with armor whose points are known. It is worked back from what
/// they wear, and what armor is worth against her is said here.
/// </summary>
internal static partial class HuntHarm
{
    /// <summary>The points of the best armor there is, against blows and against fire (level 7: 238, 420 and 629 for mage, archer and warrior; 350 and 420).</summary>
    internal const double BestAgainstBlows = 630, BestAgainstFire = 420;
    /// <summary>How much more of a blow reaches somebody without any armor than somebody in the best: half as much again with 340 points, as the owner had them. Better than the best there is today still helps, down to two thirds.</summary>
    internal const double Bare = 2.1, Beyond = 2 / 3.0;
    /// <summary>One that isn't meant to kill leaves whoever was whole so much at least, whatever they wear; from <see cref="Deadly"/> on it is.</summary>
    internal const double Most = 0.9, Deadly = 0.8;
    /// <summary>What the game leaves of a blow at least, however good the armor.</summary>
    internal const double Leaves = 0.2;
    /// <summary>And behind a shield so much of it gets through.</summary>
    internal const double PastShield = 0.25;

    /// <summary>And they are pushed instead of thrown; what would throw them far still throws them near.</summary>
    internal static HuntThrow Behind(HuntThrow how) => how switch { HuntThrow.Far => HuntThrow.Near, HuntThrow.None or HuntThrow.Nudges => how, _ => HuntThrow.Shoves };

    /// <summary>What of the blow somebody in this armor gets, against somebody in the best.</summary>
    internal static double Wears(double points, bool burns) => Math.Max(Bare - (Bare - 1) * Math.Max(points, 0) / (burns ? BestAgainstFire : BestAgainstBlows), Beyond);

    /// <summary>The share of their full health that shall be gone after a blow. What else helps them (a guard, a talent, a meal) the game takes off after that.</summary>
    /// <param name="share">In the best armor.</param>
    /// <param name="hurts">The server's setting for her damage.</param>
    internal static double Takes(double share, double points, bool burns, double hurts) => share * Wears(points, burns) * hurts is var takes && share >= Deadly ? takes : Math.Min(takes, Most);

    /// <summary>What the game has to be told so that so much is left of it.</summary>
    /// <param name="wants">Health that shall be gone.</param>
    /// <param name="points">What their armor takes off.</param>
    internal static int Raw(double wants, double points) => (int)Math.Clamp(Math.Round(Math.Min(wants + Math.Max(points, 0), wants / Leaves)), 1, 60000);
}

/// <summary>How a player's body is thrown.</summary>
/// <remarks>The game throws nobody by a number: its own sequence for it asks who the attacker is and pushes only for its own giants (a hit with "thrown into the air" and the greatest push moved a player 0.4 m). So we ship copies of
/// a sequence of its own with a push of ours (content/dragon-throws.json, art/dragon/throws.py), eight ways round in two strengths, and play the one that goes the right way from how they stand. How they look on the way: <see cref="HuntFalls"/>.</remarks>
internal static class HuntThrows
{
    internal const int Ways = 8;
    /// <summary>Metres one flies, near and far, on level ground.</summary>
    internal const float Near = 7, Far = 15;
    /// <summary>And metres up; a player who falls farther than <see cref="FallsFree"/> from there is hurt by the game besides (fallDamageStartDistance 8, and dead after 16).
    /// They really fly 1.8 and 2 m high (lab falls-2). These are for the question whether a throw may go down a step there, and they are on the safe side.</summary>
    internal const float NearUp = 3.6f, FarUp = 5.2f, FallsFree = 7.5f;
    /// <summary>Seconds from the blow until they stand again; and so much longer nothing takes them off their feet.</summary>
    internal static double Up(HuntThrow how) => how switch { HuntThrow.Far => 3, HuntThrow.Near => 2.5, HuntThrow.Down => 1.7, _ => 0 };
    internal const double Free = 1.2;

    /// <summary>The game's own thrown sequence: it has a half for whoever is in water, and pushes nobody there.</summary>
    internal static readonly Guid InWater = new("b3f3da5f-eb83-4feb-816c-ac5b7d3187fa");

    /// <summary>Which of the eight ways round from how they stand is nearest to the way they shall fly.</summary>
    internal static int Way(float looks, float flies) => ((int)MathF.Round(HuntWay.Off(looks, flies) / (360f / Ways)) % Ways + Ways) % Ways;

    /// <summary>The way they actually fly in the world when thrown from how they stand, in degrees.</summary>
    internal static float Goes(float looks, float flies) => looks + Way(looks, flies) * (360f / Ways);

    /// <summary>The sequence for somebody who looks that way and shall fly this way, both in degrees; or go down where they stand.</summary>
    internal static Guid Of(HuntThrow how, float looks, float flies)
    {
        var way = Way(looks, flies);
        // From behind they go forward, onto a knee; from everywhere else onto the seat.
        return s_all[how switch { HuntThrow.Far => Ways + way, HuntThrow.Near => way, _ => 2 * Ways + (way is 0 or 1 or Ways - 1 ? 1 : 0) }];
    }

    /// <summary>The sequence that actually plays for a throw, checked from how they stand now. Null: no flight is safe and nothing knocks them over here.</summary>
    internal static (HuntThrow How, Guid Sequence)? Pick(HuntThrow how, Vector3 way, float looks, bool blocked, bool swims, bool grounded, Func<HuntThrow, (HuntThrow How, Vector3 Way)> flies)
    {
        if (swims) return (how, InWater);
        if (how is HuntThrow.Near or HuntThrow.Far)
        {
            (how, way) = flies(how);
            if (how < HuntThrow.Near) return blocked || !grounded || how != HuntThrow.Down ? null : (HuntThrow.Down, Of(HuntThrow.Down, looks, HuntWay.YawOf(way)));
        }
        return (how, Of(how, looks, HuntWay.YawOf(way)));
    }

    /// <summary>Takes the place of a throw that finds no ground, and is over at once: then the game lets them fall or swim.</summary>
    internal static Guid Falls => s_all[2 * Ways + 2];

    private static readonly Guid[] s_all = [.. Enumerable.Range(0, 2 * Ways + 3).Select(i => new Guid(0x6d1f7a20 + i, 0x4b1e, 0x4c5a, 0x9a, 0x3d, 0x5e, 0x21, 0x70, 0xd4, 0xc8, 0x11))];
    private static readonly HashSet<uint> s_flights = [.. s_all.Take(2 * Ways).Select(Abilities.IdOf)];

    /// <summary>Whether that sequence is a throw through the air, whichever.</summary>
    internal static bool IsFlight(uint sequence) => s_flights.Contains(sequence);
}
