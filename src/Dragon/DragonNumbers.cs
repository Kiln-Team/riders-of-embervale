// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>How low a dive comes over its prey, and how much ground it burns.</summary>
/// <param name="Low">The lowest point it turns about, in metres over the ground of its prey.</param>
/// <param name="Strip">Metres of ground that burn: from higher up its jet leaves the ground sooner.</param>
internal readonly record struct DragonPass(float Low, float Strip);

/// <summary>How often a player meets a wild dragon.</summary>
public enum WildDragonsAmount { Off, Rare, Often }

/// <summary>Whether wild dragons go for players.</summary>
public enum DragonsHuntPlayers { Yes, WhenAttacked, No }

/// <summary>What a server decides about its dragons. The first three are for the settings page; the others were decided once, each to be changed alone.</summary>
internal sealed record DragonRules
{
    internal WildDragonsAmount Amount { get; init; } = WildDragonsAmount.Rare;
    internal DragonsHuntPlayers Hunt { get; init; } = DragonsHuntPlayers.Yes;
    internal WildDifficulty Health { get; init; } = WildDifficulty.Normal;
    /// <summary>Times the usual health.</summary>
    internal double Sturdy => Health switch { WildDifficulty.Easy => 2 / 3d, WildDifficulty.Hard => 1.5, _ => 1 };
    internal WildDifficulty Damage { get; init; } = WildDifficulty.Normal;
    /// <summary>Times what her blows usually take.</summary>
    internal double Hurts => Damage switch { WildDifficulty.Easy => 0.65, WildDifficulty.Hard => 1.4, _ => 1 };

    /// <summary>Off: one with nothing left flees instead of falling out of the sky.</summary>
    internal bool CanBeBeaten { get; init; } = true;
    /// <summary>Hours of play until a dead one is back.</summary>
    internal double BackAfter { get; init; } = 20;
    /// <summary>The share of the jet that reaches somebody behind a shield, and somebody who rolls through it.</summary>
    internal double ThroughShield { get; init; } = 0.5;
    internal double ThroughRoll { get; init; }
    /// <summary>A horse burns with its rider.</summary>
    internal bool HorsesBurn { get; init; }
    /// <summary>Players below this level, or so near to where new ones begin, are never hunted and never burnt.</summary>
    internal int FromLevel { get; init; } = 10;
    internal double FromFirstSpawn { get; init; } = 300;
}

/// <summary>Every number of the wild dragons in one place. Metres, seconds, degrees, shares from 0 to 1, and hours of play: time counts only while somebody plays.</summary>
internal static class DragonNumbers
{
    // ---- her size
    /// <summary>How big she is in the game, times what she is modelled and moved in. This is the only place with that number: art/dragon/size.py makes the game's models with it, and every length of her body
    /// here goes through it, so that all the code after that counts in real metres. How fast she flies, how high she circles and how far
    /// her fire reaches don't change with it.</summary>
    internal const float MadeAt = 0.75f;

    // ---- who meets one, and when
    /// <summary>Hours in dragon country from one sighting to the next.</summary>
    internal const double RareLeast = 2, RareMost = 3, OftenLeast = 0.67, OftenMost = 1.17;
    /// <summary>Dragon country: the open sky, with the shroud so near and no base within the second.</summary>
    internal const double ShroudWithin = 120, FromBase = 80;
    /// <summary>Whoever is so near to the middle of a visit has seen the dragon.</summary>
    internal const double SeenWithin = 100;
    /// <summary>Hours from the end of one visit to the next one, whoever it is for.</summary>
    internal const double BetweenVisits = 0.1;
    /// <summary>Hours of their own play in which nobody is hunted again.</summary>
    internal const double Peace = 1;

    // ---- away: only numbers
    /// <summary>What it heals in an hour. It visits nobody before it has so much of its health again.</summary>
    internal const double HealsPerHour = 0.08, ComesFrom = 0.6;
    /// <summary>Metres a second on its way, and how far from somebody the places lie it flies to while nobody is due.</summary>
    internal const double Travels = 20, RoamsLeast = 1000, RoamsMost = 3000;

    // ---- a visit
    /// <summary>The game moves a body for so long in a step at most (Kiln, creature-control.md), however long the step was. A visit goes by that: on a busy server it takes a little longer, and leads to the same place.</summary>
    internal const double MovesMost = 0.05;
    /// <summary>So far from the middle of a visit its feet may be, along the ground. The game draws it for players up to 98 m away: at 150 m nobody saw it, at 70 m they did (seen in the game, 23 December).
    /// How high it is doesn't count. The second is for a dive that follows its prey: the last metres before nobody sees it.</summary>
    internal const double Sight = 96, SightAtLast = 97;
    /// <summary>Its circle over the ground, and the height it comes and goes at. The dive of the film (<see cref="DragonFlight"/>) needs that height to stay near enough: from 250 m it gets
    /// 87 m away from a player it hunts; from 200 m it can't fall so steeply, and at least 99 m (out/dragon/way).</summary>
    internal const double Height = 250, Radius = 74, ComesAt = 300;
    /// <summary>The middle of its circle lies so far beside its prey while it goes for it: no dive leads to somebody in the very middle, and all others go past on one side of it or the other.
    /// Where the land rises more than the second for each metre, only those along the slope are any good.</summary>
    internal const double Beside = 15, SlopeTurns = 0.12;
    /// <summary>The heights an admin can have one circle at, to look at it.</summary>
    internal const int LooksLeast = 60, LooksMost = 400;
    /// <summary>The share of visits that are meant for players, and of the others the share in which it only passes by.</summary>
    internal const double HuntsPlayers = 0.25, OnlyLooks = 0.3;
    internal const int MostDives = 3, MostRounds = 3;
    /// <summary>Seconds of a round, and until it looks for prey again after a dive.</summary>
    internal const double Round = 18, LooksAgain = 9;
    /// <summary>The middle of a visit follows the players near it at so many metres a second. Whoever is within the second belongs to it; whoever is within the third can draw it to them.</summary>
    internal const double Follows = 6, Together = 90, DrawsWithin = 150;
    /// <summary>It leaves when nobody has been near for so long, but for those at their base.</summary>
    internal const double AloneFor = 10;
    /// <summary>It comes into the world and goes out of it where nobody looks: so many degrees off the way each player does.</summary>
    internal const double Looks = 60;
    /// <summary>While it circles: seconds it beats its wings, and seconds it glides after that.</summary>
    internal const double Beats = 7.8, Glides = 12;

    // ---- prey
    /// <summary>So near to the middle of the players its prey stands. No dive on somebody farther out keeps its feet within <see cref="Sight"/>.</summary>
    internal const double PreyWithin = 50;
    /// <summary>No fire for the shroud's creatures so near to a player.</summary>
    internal const double FromPlayers = 12;
    /// <summary>It hunts nobody who has less than this of their health.</summary>
    internal const double HealthyFrom = 0.6;

    // ---- warning and dive
    /// <summary>It gives up after so many seconds without a good moment to tip over.</summary>
    internal const double WarnsMost = 40;
    /// <summary>When no way down led to its prey, it looks so many times for another one. Then it goes.</summary>
    internal const int TriesAnother = 1;
    /// <summary>Seconds from the beginning of its roar until it may tip over: it roars to the end.</summary>
    internal static readonly double WarnsLeast = DragonClips.Roar.Seconds;
    /// <summary>And until the first flame may reach the ground, whatever else changes.</summary>
    internal const double WarnsForFire = 9;
    /// <summary>Seconds between two thoughts while it warns and dives.</summary>
    internal const double ThinksEvery = 0.25;
    /// <summary>Seconds it dives on while nobody can tell whether something stands between it and its prey. The server answers only so many looks in a step.</summary>
    internal const double BlindMost = 2;
    /// <summary>The place that will burn is settled so many seconds before the first flame reaches the ground.</summary>
    internal const double SettlesBefore = 1.5;
    /// <summary>Its prey stands still as long as it is within so many metres of where it was when the dive began.</summary>
    internal const double Stands = 1.5;
    /// <summary>How far the middle of the fire may lie before or behind the prey when it tips over, when it is settled, and how far beside it.</summary>
    internal const double AlongAtFirst = 8, AlongAtLast = 17, Aside = 2.5;
    /// <summary>Ground for a dive: so many looks along the fire, none further over or under an even slope than this; and so many beyond it, so far one from the other.</summary>
    internal const int GroundLooks = 5, GroundBeyond = 2;
    internal const double GroundUneven = 3, BeyondEvery = 10;
    /// <summary>The ground it crashes on is looked at in so many steps at most, from the first of the crash on, as long as nobody could tell.</summary>
    internal const int CrashLooks = 3;
    /// <summary>The slope its fire is reckoned for, metres up for each along it; and how far to each side of the prey that is looked at.</summary>
    internal const float SteepMost = 0.4f, SlopeWithin = 20;
    /// <summary>So much air stays between the ground on its way and the lowest point it turns about: its feet hang <see cref="Hangs"/> below that.</summary>
    internal const float ClearBelow = 7;
    /// <summary>And before its fire begins: from so high over its prey on it is looked at every so many seconds of its way, for its wings every third time, whether that much air is below its feet and below the
    /// tips of its wings.</summary>
    internal const double BeforeFrom = 60, BeforeEvery = 0.1;
    internal const float AirBefore = 4, WingsBefore = 2;
    /// <summary>With less air than this below its feet it pulls up at once, wherever that leads: something is there that nobody saw before.</summary>
    internal const float AirAtLast = 2;
    /// <summary>As low as the land allows. First the dive of the film. Where trees or a hillside leave no way for that, one that stays higher, once it has warned for so many seconds, and after as many again the highest. From 23 m up
    /// its jet doesn't reach the ground any more where it comes out of its fall. (Of 30 places in the wild 12 had no way at all for the first, 5 have none with all three.)</summary>
    internal static readonly DragonPass[] Passes = [new(Low, (float)StripLong), new(15, 35), new(19, 25)];
    internal const double HigherAfter = 10;
    /// <summary>Seconds between two looks at the land, and how often it corrects its aim by the miss of a dive flown in numbers.</summary>
    internal const double LandEvery = 0.05;
    internal const int Corrects = 3;
    /// <summary>The angles it falls at, the steepest first. Which one it takes decides where the fire begins.</summary>
    internal static readonly float[] Falls = [78, 76, 74, 72, 70, 67];
    /// <summary>The same for one that dives already and follows a prey that runs.</summary>
    internal static readonly float[] FallsLate = [79, 76, 73, 70, 67, 63, 59];
    /// <summary>Degrees a second it bends towards its prey while it falls. The slower, the longer its way.</summary>
    internal static readonly float[] Curves = [60, 54, 48, 42, 36, 30];
    internal const int LooksPerStep = 3;
    /// <summary>The lowest point of a dive over the ground of its prey, and so much more when it breaks off. The way it flies was accepted as it is, and its fire is reckoned for these heights, so they don't go by its
    /// size: its feet pass 7.7 m over the ground.</summary>
    internal const float Low = 11, LowerNot = 16;
    /// <summary>It shuts its wings for a dive that falls so far, from where it tips over to its lowest point, and so steeply. Short
    /// dips keep them open.</summary>
    internal const float ShutsFrom = 200, ShutsAt = 55;

    // ---- the body, in real metres
    /// <summary>The point it turns about, from its feet: ahead of them and up (out/dragon/CLIPS.md).</summary>
    internal static readonly Vector3 Turns = new(0, Hangs, 0.6f * MadeAt);
    /// <summary>So far its feet hang below that.</summary>
    internal const float Hangs = 4.4f * MadeAt;
    /// <summary>Its mouth from there while it breathes fire (measured in models/dragon-clips.glb, a test does it again).</summary>
    internal static readonly Vector3 Mouth = new Vector3(0, -0.2f, 8.1f) * MadeAt;
    /// <summary>From one wing tip to the middle.</summary>
    internal const double Wing = 25.4 * MadeAt;

    // ---- the fire
    /// <summary>The jet leaves so many degrees below the way it looks, and reaches so far.</summary>
    internal const float JetBelow = 10, JetReaches = 60;
    /// <summary>Seconds from the first flame at its mouth to the first on the ground.</summary>
    internal const double FireFalls = 0.8;
    /// <summary>The ground that burns: how long, how far to each side, for how many seconds.</summary>
    internal const double StripLong = 45, StripWide = 3.5, StripBurns = 4;
    /// <summary>Nobody burns who is so far above or below that ground.</summary>
    internal const double StripHigh = 6;
    /// <summary>Of a player's full health, before armour: the jet, and each half second in burning grass. One dive never takes more than the last.</summary>
    internal const double JetTakes = 0.35, GroundTakes = 0.03, GroundEvery = 0.5, TakesMost = 0.6;

    // ---- being hurt
    /// <summary>Below the first it goes for whoever hurt it most, below the second it flees.</summary>
    internal const double AngryBelow = 0.7, FleesBelow = 0.3;
    /// <summary>A hit that takes so much of its health shows.</summary>
    internal const double HeavyHit = 0.02;
    /// <summary>What is left to it when the last hit is held back.</summary>
    internal const double HeldAt = 0.001;
    /// <summary>One that leaves is gone after so many seconds, whoever looks; one that falls strikes the ground; and one that lies there is taken away.</summary>
    internal const double LeavesMost = 40, FallsMost = 20, LiesFor = 60;
    /// <summary>One that is killed in somebody else's hands lies when no more air is below its feet, else it falls.</summary>
    internal const float LiesWithin = 4;
    /// <summary>What everybody who hurt it gets when it is beaten, for each Vukah it had the health of: as much as a plain one is worth.</summary>
    internal const int ExperiencePerVukah = 125;
    /// <summary>What it leaves lies so far ahead of it: not under its body. It comes when somebody is so near, and what is gone while somebody was so near was taken:
    /// not a smaller number for the second, because things roll down a slope and other mods pick them up from 50 m away, and what counts as not taken comes again every second.</summary>
    internal const double LeavesAhead = 12 * MadeAt, DropsWithin = 60, TakesWithin = DropsWithin;
    /// <summary>What so many dead ones left the world keeps, until somebody comes for it.</summary>
    internal const int MostLeft = 4;
    internal const float LeavesAt = 26, FleesAt = 34;
    /// <summary>Its level: so far above the best player near it, between the last two.</summary>
    internal const int LevelsAbove = 3, LeastLevel = 20, MostLevel = 45;
    /// <summary>What a hit on her head is worth more while she breathes fire.</summary>
    internal const double OpenMouth = 1.2;
    /// <summary>Its health: so many times that of a Vukah of its level, and so much more for every further player. Measured in lab 52 against a Vukah of level 45, with weapons of level 42 and neither skills nor attributes: a sword takes
    /// about 7,000 a minute, a wand, a bow or arrows at her trunk 2,300 to 2,900; three quarters of her health are 46,000 then.</summary>
    internal const double Vukahs = 12, PerPlayer = 0.6;

    /// <summary>How strong it is for the players who are there when it comes.</summary>
    /// <returns>Its level, and its health as a multiple of a Vukah's.</returns>
    internal static (int Level, double Health) Strength(IReadOnlyCollection<int> levels, DragonRules rules) =>
        (Math.Clamp(levels.DefaultIfEmpty(0).Max() + LevelsAbove, LeastLevel, MostLevel), Vukahs * rules.Sturdy * For(levels.Count));
    /// <summary>How much more health it has for so many players than for one.</summary>
    internal static double For(int players) => 1 + PerPlayer * Math.Max(0, players - 1);
}
