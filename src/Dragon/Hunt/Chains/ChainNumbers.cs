// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// All numbers of the harpoon throwers and their chains. Metres and seconds of the game as it is. What is made by them outside of the code (art/chains: the throwers, the clips, the poses) has the same ones:
/// out/dragon/chains/CHAINS.md, "Contract".
/// </summary>
internal static class ChainNumbers
{
    // ---------------------------------------------------------------------------------------------- the throwers
    /// <summary>From the middle of a post: away from the other one, and towards the bait.</summary>
    internal const float Outwards = 1.6f, Ahead = 3;
    /// <summary>Over the ground, the place it turns about, both ways: there the chain begins. And how far it turns up and down, in degrees.</summary>
    internal const float PivotHigh = 1.3f, TiltsLeast = -15, TiltsMost = 85;
    /// <summary>The feet of whoever stands at it, from its middle, as it is turned.</summary>
    internal static readonly Vector3 Stands = new(0, 0, -1.35f);
    /// <summary>All of it that turns stays within this circle; and so near somebody has to be to take hold of it.</summary>
    internal const float Room = 1.75f, Takes = 3.2f;
    /// <summary>As the players see it: it follows the look of whoever else stands at it in so many seconds, and turns so fast to her as a chain goes tight, in degrees a second.</summary>
    internal const double FollowsIn = 0.13;
    internal const float TurnsToHer = 160;
    /// <summary>Somebody new at it, or nobody any more: seconds in which it comes round to that.</summary>
    internal const double SwingsIn = 0.15;

    /// <summary>The view of whoever aims, over their right shoulder. The point it goes round is a place on their own body that never changes, however they look: here it is counted from the place the thrower turns about, to the
    /// right, up and ahead, as whoever stands there is turned. So far behind that it is, but behind a wall never nearer than so much; and so many degrees high.</summary>
    /// <remarks>Measured on the model of the thrower with somebody at it, from 15 degrees down to 85 up: the eye is 0.38 m from both or more, and nothing of them is on the middle of the picture. From about 60 degrees on the
    /// thrower itself is under the picture; nearer to it there is no place from which it is seen all the way.</remarks>
    internal static readonly Vector3 SeesAt = new(0.7f, 0.8f, -1);
    internal const float SeesFrom = 1.4f, SeesLeast = 0.5f, SeesOpen = 58;
    internal const double SeesIn = 0.3, SeesOut = 0.3;
    /// <summary>What shakes or knocks that view moves it by so many metres at the most, or it would be in the thrower.</summary>
    internal const double SeesShakes = 0.1;

    /// <summary>Seconds of each thing it does. After a miss there is a loaded bolt in it again so long after the shot.</summary>
    internal const double Wakes = 1.6, Winds = 1.2, Rewinds = 2, Shoots = 0.7, Breaks = 1.5, Folds = 1;
    /// <summary>Whoever has hit her with it lets go of it so long after the shot: there is nothing left to do here.</summary>
    internal const double GoesOn = 0.6;
    /// <summary>They are awake from so long after an air part has begun: the first one, and every other.</summary>
    internal const double FreeFirst = 1.5, FreeAgain = 8;
    /// <summary>Loaded and nobody there, it stays so. Somebody who only stands at it is let go after so long.</summary>
    internal const double StandsMost = 45;

    // ---------------------------------------------------------------------------------------------- the bolt
    /// <remarks>So far from the place the thrower turns about a bolt still holds her, and the place on her it sits in is no farther off either: on a strip she is that near to a post for a few seconds, and it has to lead her by
    /// half a second at most. That is all the finished chain carries: it is <see cref="ChainLong"/> with 1.25 m of the bolt before it, and she goes on for three metres until it has stopped her.</remarks>
    internal const float BoltFast = 90, BoltFalls = 6, BoltFar = 48, ChainLong = 50;
    /// <summary>The bolt itself, and so much of it is in her; and the chain that its tail hangs on: in its rail that is so far ahead of the place all of it turns about, and it runs so high over that (art/harpoon/chain.py).</summary>
    internal const float BoltLong = 1.85f, BoltIn = 0.6f, RestsIn = -0.5f, RunsHigh = 0.1f;
    /// <summary>The most it ever hangs through, as a share of its length.</summary>
    internal const float HangsMost = 0.25f;
    /// <summary>So near to her trunk, her shoulders or the arms of her wings it holds.</summary>
    internal const float HoldsWithin = 4;
    /// <summary>The server goes back in time by what a shooter's picture is late, but never more than this; and so much of it isn't the way there and back but the drawing itself.</summary>
    internal const double LateMost = 0.45, LateDrawn = 0.1;

    /// <summary>How likely it is that a strip after her first one goes for whoever stands at a thrower, once in each time in the air.</summary>
    internal const double GoesForThem = 0.5;
    /// <summary>Seconds after taking hold before a strip can break it, and from a burn until it can be used again.</summary>
    internal const double SafeFromBreak = 3, BurntFor = 8;
    /// <summary>Seconds before a toss or chain pull may target the gunner, and the chance after that.</summary>
    internal const double GobTargetsAfter = 5, GobsForThem = 0.5;

    // ---------------------------------------------------------------------------------------------- one chain
    internal const double Snaps = 0.25, HoldsFor = 12, HoldsForOne = 14;
    /// <summary>Seconds before the end from which nothing pulls at her any more, and from which it gets hot.</summary>
    internal const double PullsUntil = 0.8, GetsHot = 3;
    /// <summary>What she beats against it: so far from the thrower, so high over the ground with the point she turns about, and from one place to the next so many degrees round.</summary>
    internal const float HangsOff = 21, HangsHigh = 14.8f, SwingsBy = 24;
    /// <summary>It draws her round to the clearing before the posts, by so many degrees at most with each pull. There she swings about a point that lies so many degrees to the inside of straight ahead of the thrower.</summary>
    internal const float ComesRound = 70, SwingsInside = 12;
    /// <summary>Never past the thrower's own post, else the chain would run through it: so many degrees she stays away from that.</summary>
    internal const float PassesPost = 25;
    /// <summary>So deep the tips of her wings go under her feet as she beats against it (her clips): lower than that she never comes before she falls, however it pulls.</summary>
    internal const float WingsReach = 9.4f;
    /// <summary>Her gobs come down at whoever stands at a thrower, or right beside it: so long they fall at least.</summary>
    internal const double GobFalls = 2;
    /// <summary>The burst chain: how long its sign is there, how long it takes over the strip, and how long it lies there.</summary>
    internal const double WhipSign = 0.9, WhipGoes = 0.45, WhipLies = 2;
    internal const float WhipLong = 13, WhipWide = 4;
    internal const double WhipTakes = 0.35;

    // ---------------------------------------------------------------------------------------------- two chains
    internal const double HeldBreath = 0.6, FallsFor = 1.1, SlidesFor = 1.9, FreesFor = 3.2;
    /// <summary>After she has come to rest the clip in which she struck the ground goes on for so long; then the loop begins in which she lies there, so long each time. What comes after it begins in its first picture: so she
    /// lies there for whole ones of them, three the first time.</summary>
    internal const double Settles = 0.9, LiesOnce = 3, LiesFor = Settles + 3 * LiesOnce;
    /// <summary>The second time her rage begins where she lies, after one of them. The chains glow as she does (seconds of her charge), and burst with her roar.</summary>
    internal const double LiesBefore = Settles + LiesOnce, GlowsAt = RageCourse.Begins - RageCourse.Glows;
    /// <summary>Metres before the middle between the posts with her feet as she comes to rest; and so far she ploughs through the ground before that.</summary>
    internal const float RestsAt = 9, Slides = 12;
    /// <summary>Lying there she needs so much room to every thrower and every post: her wings reach that far, and somebody stands at the thrower. In a narrow place it has to do with less.</summary>
    internal const float KeepsOff = 9, KeepsOffLeast = 6.5f;
    /// <summary>So far she comes across in her fall, and from there on over the furrow: as far as that from the place she should fall from she is torn down at once. If she is farther off the winches haul her there first, both of them, so
    /// many metres in each loop of her clip, and over the posts if she is behind them; so many loops at most.</summary>
    internal const float FallsAcross = 14, FallsBefore = 7, HaulsEach = 15, OverPosts = 3;
    internal const int HaulsMost = 2;
    /// <summary>How that way goes: fast at first, and slowly to its end.</summary>
    internal static float Slid(double at) => Slides * (1 - MathF.Pow(1 - (float)Math.Clamp(at / SlidesFor, 0, 1), 2.2f));
    /// <summary>And when she has so much of it behind her, 0 to 1: seconds.</summary>
    internal static double SlidAt(float share) => SlidesFor * (1 - Math.Pow(1 - Math.Clamp(share, 0, 1), 1 / 2.2));
    /// <summary>What hits her while she lies there counts so much more.</summary>
    internal const double BoundTakes = 1.5;
    /// <summary>Metres from her feet to her head as she strikes the ground.</summary>
    internal const float HeadAhead = 5;
    /// <summary>In the way of her: so far to each side of her middle whoever stands there is thrown aside, and what that takes.</summary>
    internal const float PloughWide = 3.2f;
    internal const double PloughTakes = 0.12;
    /// <summary>On her feet again she stands there so long before she begins anything.</summary>
    internal const double RestsAfter = 0.6;
    /// <summary>Links that fly as she tears free (<see cref="HuntClips.ChainsTear"/>): how many, how long they fly, how far, and what one of them takes.</summary>
    internal const double PieceTakes = 0.1, PieceFlies = 1.3;
    internal const int Pieces = 6;
    internal const float PieceFrom = 7, PieceTo = 15;

    /// <summary>Degrees a post leans while a chain pulls at it, and after one has burst there.</summary>
    internal const float PostLeans = 3, PostCrooked = 6;
}
