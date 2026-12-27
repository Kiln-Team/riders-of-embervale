// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>The numbers of the last act: a red sky, and meteors out of it. Metres, seconds, degrees, shares from 0 to 1.</summary>
internal static class HuntFinale
{
    // ---- the sky
    /// <summary>It turns red within so long, from the moment she climbs, so that it is whole as she falls, is said again so often, is clear again after so long, and a game that hears nothing of it any more waits so long before it lets it go.</summary>
    internal const double SkyIn = 10, SkyAgain = 1, SkyOut = 8, SkyForgets = 4;
    /// <summary>One sees it so far from the middle of the clearing. Until she strikes it is told with this, and with 1 from then on: now they fall out of it.</summary>
    internal const float SkyReach = 200, SkyAtFirst = 0.6f;

    /// <summary>Nothing is seen of the first meteor before so much of the time has gone by in which the sky turns red: whoever shoots her down before her dive has less of it.</summary>
    internal const double RedBefore = 0.5;

    // ---- how often
    /// <summary>
    /// Whoever stands before her crater sees nothing but fire for two seconds after her blow, and is rid of the last of it 2.6 s after it. So the first one is seen coming when they see again, and none strikes before the second of these,
    /// nor does she herself begin anything before the third.
    /// </summary>
    internal const double First = 2.8, Clears = 3.2, HersFrom = 3;
    /// <summary>
    /// They come in showers, the first from when it has cleared: each lasts so long, and after each there is none for so long, and she has them to herself. The last act takes minutes, and with no pause in it nobody would come through.
    /// </summary>
    internal const double Shower = 57, Calm = 25;
    /// <summary>Each shower is so much thicker than the one before, up to so much more than the first.</summary>
    internal const double Thicker = 1.15, Thickest = 1.5;
    /// <summary>In a shower one strikes every so many seconds for so long, and after that until its end. With four of them it is by so much more, with two or three by less.</summary>
    internal const double Heavy = 20;
    internal static readonly (double From, double To) Heavily = (1, 1.6), Later = (2, 3.5);
    internal const double ForFour = 0.5;

    // ---- where
    /// <summary>Anywhere so near to her. One of so many is for one of them, ahead of where they run, and so far beside it at most.</summary>
    internal const float Around = 35, Beside = 6;
    internal const int OneOf = 3;
    /// <summary>Whoever hasn't gone farther than that on their own feet for so many seconds is meant before anybody else, and out of turn, each of them once in so long; and the longer they stay the nearer it comes, down to so much of the way beside them after so long.</summary>
    internal const float Stands = 3, Nearest = 0.2f;
    internal const double StandsFor = 3.5, StandsLong = 7, StandsAgain = 3;
    /// <summary>None strikes so near to the line from her tail's root to her head: one wouldn't see where it comes down.</summary>
    internal const float UnderHer = 2.5f, Behind = 3;
    /// <summary>And so far from a base.</summary>
    internal const float FromBase = 8;
    /// <summary>And so far from an altar, a shrine, a portal, a chest, a station and from villagers: its inner circle doesn't touch them.</summary>
    internal const float FromPrecious = 3.5f;
    /// <summary>
    /// None strikes ground that lies so much lower or higher than the clearing, than where she is and than where any of them is: down a cliff or up behind one nobody sees it (a fight on December 25: five of 26, by up to
    /// 40 m). On a slope that one can walk the fight itself goes up or down, and they with it.
    /// </summary>
    internal const float Beyond = 6;
    /// <summary>Whoever has stood on something for so many seconds is meant up there.</summary>
    internal const double UpFor = 0.5;

    // ---- how it falls
    /// <summary>
    /// One sees where it strikes for so long before it does. This is the number to turn if too many die of it: with 2.8 instead of 2 somebody alone who fights with a staff died in 58 of 100 of these acts instead of 75, and nothing else helped.
    /// </summary>
    internal const double Seen = 2;
    /// <summary>Some of them are seen for a little longer; and never for less than the last of these.</summary>
    internal static readonly (double From, double To) Falls = (Seen, Seen + 0.6);
    internal const double SeenAtLeast = 1.6;
    /// <summary>All of a fight come from about one side, no more than so many degrees off it; so steep; from so high at least; and their way is no longer than that, or its sound doesn't carry all of it.</summary>
    internal const float Aside = 30, High = 121, Longest = 190;
    internal static readonly (float From, float To) Steep = (40, 60);

    // ---- what it does
    /// <summary>A direct hit, and its rim: of a hunter's full health, in the best armor (<see cref="HuntHarm"/>), however angry she is. A dodge at the right moment gets out of both; a shield helps only at the rim.</summary>
    internal const float Direct = 2.5f, Rim = 5;
    internal const double DirectTakes = 0.9, RimTakes = 0.45;
    /// <summary>It reaches whoever stands so high over the place it strikes, whoever flies so high over it, and so far down from there: on a slope, and from the top of something.</summary>
    internal const float ReachesUp = 6, ReachesFlyers = 3.5f, ReachesDown = 3.5f, ReachesDownFromUp = 1.5f;
    /// <summary>What it leaves burns so wide, and so long.</summary>
    internal const float Burns = 2;
    internal const double BurnsFor = 4;
    /// <summary>Its hole is so wide, and a third as deep: for so many of them, which is most of the first shower, and as long as a step of the server takes no longer than that. After that it leaves a burnt place, so far round.</summary>
    internal const float Hole = 3, Burnt = 2.1f;
    internal const int Holes = 24;
    internal const double KeepsUp = 0.1;

    // ---- what is fair
    /// <summary>Whoever was thrown is spared until they have stood for so long.</summary>
    internal const double Spares = 1;
    /// <summary>There is always a way out: so far one gets in the time that is left after a moment to look, over ground no steeper than that. What strikes no more than so long before or after counts as at once.</summary>
    internal const float Walks = 5.5f, Climbs = 2;
    internal const double WalksFor = 1.2;
}
