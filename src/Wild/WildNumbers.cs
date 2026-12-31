// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Every number of the animals in the wild that is right for all of them, in one place: how herds are looked for, how loud somebody is, how a herd passes its day. What is an animal's own
/// is in its file (<see cref="WildLife"/>). Metres, seconds, and shares from 0 to 1. Nothing else in src/Wild has a number of its own that a play test could want to change.</summary>
internal static class WildNumbers
{
    // ---- herds on the map
    /// <summary>One herd at most in a square of the map of this size.</summary>
    internal const double Square = 384;
    /// <summary>Added to every gift of the first horse of a herd, which is mostly its best one then.</summary>
    internal const double LeadBetter = 0.08;
    /// <summary>Game days until a young horse takes the place of one that was tamed or died.</summary>
    internal const int DaysUntilNext = 3;

    // ---- the spot of a herd
    /// <summary>One more whenever a spot may suit now that didn't before. 0: up to 12-23, when the ground was looked for from a player's height only, and most of the map was struck off.
    /// 1: only in labs, when no ground was known as earth and the high mountains were left out. 2: up to 12-24, when the tar pools were no home for a crocodile. 3: up to 12-25, when hardly any of the snow of the Albaneve Summits was level and soft enough for the animals that live only there.
    /// 4: up to 12-30, when a nest was looked for only to the west of a high point, and no mountain had one.</summary>
    internal const int SearchRules = 5;
    /// <summary>Spots a square is looked through for, besides those that are known to be good.</summary>
    internal const int Spots = 12;
    /// <summary>The looks at the ground of a spot: so many each way, so far apart.</summary>
    internal const int LooksAcross = 5;
    internal const double LookApart = 8;
    /// <summary>Metres up or down for each metre along: what is steeper is a slope and no meadow, what is steeper than the second is a wall.</summary>
    internal const double Slope = 0.35, Wall = 0.8;
    /// <summary>The share of a spot that may be sloped, and the share that must be earth.</summary>
    internal const double MaySlope = 0.10, MustBeEarth = 0.80;
    /// <summary>Metres to a player's base, and from the edge of a village, a camp or the like.</summary>
    internal const double FromBases = 60, FromPlaces = 25;
    /// <summary>Metres round the mark of such a place on the map in which something of it stands, however far it reaches.</summary>
    internal const double Middle = 15;
    /// <summary>A square is looked through once a player is so near to it.</summary>
    internal const double SearchWithin = 300;
    /// <summary>From here down a spot's ground is looked for, side by side in so many pieces. Nearly all of the map lies lower. Where this is inside a mountain it is looked for once more
    /// from the second down: the snow of the Albaneve Summits lies up to 2420 m high, and the world ends at 2560.</summary>
    internal const double SkyTop = 1250, SkyHighest = 2500, SkyPiece = 125;
    internal const int SkyPieces = 10;
    /// <summary>The ground beside a place whose height is known is looked for from so far above it, so far down.</summary>
    internal const double SkyOver = 40, SkyDown = 80;
    /// <summary>Questions to the ground in one step, for all herds together: 6 microseconds each, of the 500 that Kiln has for all mods' (lab 24).</summary>
    internal const int LooksPerStep = 12;
    /// <summary>And while somebody waits for where the nearest one lives (/horse find): a step is then 0.2 ms of those, unless it is longer than <see cref="LongestStep"/> as it is.</summary>
    internal const int LooksWhileAsked = 36;
    /// <summary>How often a spot's ground may give no answer at all before another spot has its turn, and the seconds until then.</summary>
    internal const int AsksInVain = 100;
    internal const double RestsInVain = 5;
    /// <summary>Seconds that somebody who asked for a herd waits at most for ground that isn't loaded yet.</summary>
    internal const double VisitWaits = 6;

    // ---- the nest on a ledge (NestSearch)
    /// <summary>It looks at the ground around each so many metres. So many metres further away are as bad as one metre less level.</summary>
    internal const double NestStep = 4, NestFar = 20;
    /// <summary>How far around somebody who asks for one (/horse herd): so far first, then further.</summary>
    internal static readonly double[] NestVisits = [28, 56, 90];
    /// <summary>At an edge it looks so far round for the way it falls, and goes along it to either side.</summary>
    internal const double NestAbout = 2;
    internal static readonly double[] NestAlong = [0, 2, -2];
    /// <summary>It tries to take hold there so many times at the most.</summary>
    internal const int NestTries = 3;
    /// <summary>The way home has to be free from so far under its feet to so far over them.</summary>
    internal const double NestUnder = 1, NestHigh = 2;
    /// <summary>As often it may fail to get back there without its rider's doing. Then it brings them down.</summary>
    internal const int NestFails = 2;

    // ---- the home of one that lives at the water (ShoreWalk)
    /// <summary>The ground is looked for from so far above what is known of it, so far down.</summary>
    internal const double ShoreOver = 12, ShoreDown = 40;
    /// <summary>What isn't lower by so much leads nowhere; then it looks about once more so far off.</summary>
    internal const double ShoreFalls = 0.1, ShoreFar = 24;
    /// <summary>So many steps of <see cref="LookApart"/> it goes, and it knows the edge well enough once it has it between two looks this near.</summary>
    internal const int ShoreSteps = 30;
    internal const double ShoreExact = 0.5;
    /// <summary>Metres between the homes of two of the same animal: they live alone.</summary>
    internal const double ShoreApart = 100;
    /// <summary>Seconds until it looks again whether one can live at its water after all.</summary>
    internal const double ShoreAgain = 30;
    /// <summary>Seconds until a herd tries again to come into the world after something went wrong with that.</summary>
    internal const double BornAgain = 30;

    // ---- where the nearest wild one lives (/horse find)
    /// <summary>Metres from one end of the map to the other, both ways.</summary>
    internal const double MapAcross = 10240;
    /// <summary>So many squares are looked through for one question at once: the ground of one comes while the next is asked. The looks of a step are no more for it.</summary>
    internal const int FindsAtOnce = 3;
    /// <summary>After so many rests over ground that doesn't come a square is left out of the answer, and the answer says so.</summary>
    internal const int FindTries = 3;
    /// <summary>A mark on somebody's map is taken away so near to it, or after so many seconds.</summary>
    internal const double MarkNear = 100, MarkLasts = 1800;
    /// <summary>So many seconds somebody is not to be seen, and their question and their mark are forgotten.</summary>
    internal const double AwayAtMost = 30;

    // ---- bodies
    /// <summary>The game shows creatures to a player from about 100 m on: they come before that and go long after it.</summary>
    internal const double ComeWithin = 140, GoBeyond = 190;
    internal const int BodiesAtOnce = 24;
    /// <summary>A body that got lost on the way is made again only where nobody is this near.</summary>
    internal const double OutOfSight = 110;
    /// <summary>Seconds between two looks for players and herds, and between two thoughts of a herd.</summary>
    internal const double LooksOutEvery = 1, ThinksEvery = 0.25;
    /// <summary>Whoever is in the shroud so near to a herd's spot shows that horses have no business there.</summary>
    internal const double ShroudWithin = 25;
    /// <summary>Seconds a meadow that was found waits at most for word whether it lies in the shroud.</summary>
    internal const double ShroudWaits = 5;

    // ---- nerves
    /// <summary>How loud somebody is, by how they move (<see cref="Gear"/>). Standing still is no noise at all. A jog straight up to one makes it uneasy from afar and sends it off only close by; the last 10 to
    /// 17 m are for sneaking, 3 to 7 s of it. A sprint sends all of them running.</summary>
    internal const double Sneaking = 0.10, Jogging = 0.55, Sprinting = 1.6, Armed = 1.0;
    /// <summary>Metres per second: slower than the first stands, from the second on sprints. The game's players sneak at 2, jog at 5 and sprint at 8.</summary>
    internal const double StandsBelow = 0.25, SprintsFrom = 6.5;
    internal const double WatchFrom = 0.25, LeaveFrom = 0.55, BoltFrom = 1.0, EasyBelow = 0.15;
    /// <summary>Metres above a horse or below it from which on somebody is in nobody's way: they fly, or stand on a cliff.</summary>
    internal const double OverIt = 3;
    /// <summary>What full trust takes off the fear of the one it trusts.</summary>
    internal const double TrustCalms = 0.6;
    /// <summary>The rest of the herd starts so many seconds after the first.</summary>
    internal const double PanicSpreads = 0.7;

    // ---- how a herd passes its day
    /// <summary>What it does next, by the throw of a die: below the first it grazes, below the second it goes on with its nose in the grass, below the third it walks elsewhere, below the last it looks
    /// about; else it shakes itself.</summary>
    internal const double Grazes = 0.60, GoesOn = 0.80, Wanders = 0.88, Looks = 0.96;
    /// <summary>Seconds it stands between two of these; and the first moments of one that was let go.</summary>
    internal const double PauseLeast = 0.3, PauseMost = 2.2, LookLeast = 5;
    /// <summary>Seconds between the beginnings of two horses of a herd, and between two that begin with the same clip.</summary>
    internal const double NotAtOnce = 0.6, NotAlike = 4;
    /// <summary>And each begins with what it does so much later than it could, at the most.</summary>
    internal const double NotInStep = 0.4;
    internal const double WanderLeast = 3, WanderMost = 9;
    /// <summary>With its nose in the grass: how it gets into its walk and out of it, how far it goes, and how many degrees off the way it faces.</summary>
    internal const double BrowsesPush = 1.6, BrowsesBrakes = 2, BrowsesLeast = 2.2, BrowsesMost = 6, BrowsesAhead = 45;
    /// <summary>When the herd moves on its lead goes first, the others so many seconds after.</summary>
    internal const double FollowsLeast = 3, FollowsMost = 12;
    /// <summary>The herd stays within the first of its middle; the middle goes about within the second of its spot, and moves on after so long.</summary>
    internal const double HerdWide = 11, HerdRoams = 16, MovesOnLeast = 60, MovesOnMost = 120;
    /// <summary>It bends its way past others once they are so near: at a walk, and when it runs. And so far it keeps off the one it runs from.</summary>
    internal const double Sees = 7, SeesRunning = 16, ClearOfScare = 6;
    /// <summary>It goes round on the other side only when that is so many degrees shorter.</summary>
    internal const double KeepsSide = 60, KeepsSideRunning = 20;
    /// <summary>It bends its way by so many degrees at the most. Where no way is clear of everybody it looks for the one with the most room, every so many degrees, and changes for so much more of it.</summary>
    internal const double BendsMost = 120, BendsEach = 10, MoreRoom = 0.15;
    /// <summary>It lets another one pass first for so many seconds; then it goes round that one after all.</summary>
    internal const double WaitsMost = 3;
    /// <summary>A herd runs to where its nearest horses are when they are on one side of the scare: 0 is all about it, 1 all in one direction. Below this it goes with the first.</summary>
    internal const double OnOneSide = 0.2;
    internal const double StepsAwayLeast = 6, StepsAwayMost = 10;
    /// <summary>A frightened herd runs for so many seconds at the most, all of it about as far (<see cref="WildLife.FleeLeast"/>): each to within the second pair, in metres and degrees. So they come
    /// to a stand as they stood, and none is in another's way.</summary>
    internal const double FleeLongest = 14, FleeOwn = 5, FleeAside = 1.5;
    /// <summary>One that has come to a stand looks back within so many seconds, not all of them at once.</summary>
    internal const double TurnsBackWithin = 1.6;
    /// <summary>After a run it looks back so many seconds, gets its breath for so many, and such a share of them shake it off. It goes back to its herd's meadow only after so many.</summary>
    internal const double LooksBackLeast = 5, LooksBackMost = 9, BreathesLeast = 6, BreathesMost = 15, ShakesOff = 0.6, StaysLeast = 40, StaysMost = 80;
    /// <summary>One of a herd that runs calls, and none again for so many seconds.</summary>
    internal const double CallsAgain = 20;
    /// <summary>It keeps its eyes on somebody for so many seconds after they have stopped.</summary>
    internal const double CalmsLeast = 3, CalmsMost = 8;
    /// <summary>It steps aside for somebody who is so near, has come so much nearer since it last did, and comes from more than so many degrees off the way it faces; not again for so many seconds.</summary>
    internal const double AsideWithin = 14, AsideFor = 1.5, AsideFrom = 8, AsideEvery = 6;

    // ---- the way ahead
    /// <summary>The way is looked at so far ahead, and may rise or fall so much on it.</summary>
    internal const double Stride = 3.0, StepUp = 1.5;
    /// <summary>And one that runs looks ahead so many seconds more. It looks again once its way is so many degrees off the one it looked along.</summary>
    internal const double LooksOn = 0.45, LooksAgain = 5;
    /// <summary>It goes through water so deep, and grazes in none.</summary>
    internal const double Wades = 0.5;
    internal const double ArrivedWithin = 0.7;
    /// <summary>One that runs brakes from so far before the end of its way, wherever that takes it: it can't turn as short as to meet a point.</summary>
    internal const double RunsOut = 3;
    /// <summary>It gives up a way that takes it so much longer than it is, and so many seconds more.</summary>
    internal const double WayTakes = 1.5, WayTakesMore = 8;
    /// <summary>What it gets faster by in a second when nothing frightens it, and what it brakes with before the end of its way: out of a run, and at a walk: that is short, for its hooves go on as they do at a full walk until it stands. And when there is no way on.</summary>
    internal const double Push = 3.5, Brakes = 2.4, BrakesWalking = 4, BrakesAtOnce = 14;
    /// <summary>Seconds it has to turn the other way before it changes its lead. On its flight it goes round others all the time, and would change with every one of them.</summary>
    internal const double WrongLeadFor = 0.9;
    /// <summary>One that comes on by less than this share of its pace for so long stands at something: trees and rocks are in nobody's rays.</summary>
    internal const double StuckBelow = 0.25, StuckAfter = 0.8;
    /// <summary>The share of what is missing that it wants to turn in a second.</summary>
    internal const double TurnsIn = 3;
    /// <summary>The angle from which on it turns on the spot before it goes.</summary>
    internal const double TurnsFirst = 60;
    /// <summary>One that stands turns to what it looks at only when that is so far aside.</summary>
    internal const double LooksAside = 25;

    // ---- trust
    /// <summary>How much farther off than <see cref="WildLife.ComesTo"/> it comes up again.</summary>
    internal const double ComesAgain = 0.3;
    /// <summary>Metres before that from which on it takes care where it puts its feet, and how fast it goes there; how exactly it stands then, and within how many degrees it faces them.</summary>
    internal const double NearsWithin = 1.5, Nears = 2.4, HandSlack = 0.10, FacesHand = 6;
    /// <summary>All meals together, and standing calmly beside it, up to the second and so much each second.</summary>
    internal const double FromMeals = 0.8, FromNearness = 0.2, NearnessPerSecond = 0.012, NearnessWithin = 8;
    /// <summary>Seconds after which it eats wherever it stands; and one that is still on its way to the hand by then.</summary>
    internal const double EatsAnyway = 4, EatsAtLast = 7;
    /// <summary>Degrees somebody may stand with their side to it as they hold out their hand: from there on they turn to it.</summary>
    internal const double HandTurns = 4;
    /// <summary>The food in their hand isn't before their middle but to their right, where a camera behind them sees it (art/anim/feeding.py): so many degrees past them the animal looks, to its own left, and its lips are at it. So
    /// exactly, for at the end of its neck a degree is 4 cm.</summary>
    internal const double PastThem = 9.7, FacesFood = 1.5;
    /// <summary>So many times as fast as to anything else it turns to that: whoever feeds it waits with their hand down until it is there.</summary>
    internal const double TurnsToFood = 2.5;
    /// <summary>A hand takes nearly a second to come out, and the animal's mouth longer to come down to it. So it comes out already for so many metres at the end of its way, once it is no more than so many degrees off;
    /// and as little as that it turns while it steps, not before.</summary>
    internal const double HandSoon = 0.3, HandSoonWithin = 12;
    /// <summary>Seconds it has at the most to come to whoever has won it and to show that it likes them (<see cref="WildLife.Thanks"/>): then it goes with them anyway.</summary>
    internal const double ThanksMost = 12;
    /// <summary>Seconds after which one that takes them back somewhere (<see cref="IUnderRider.Brings"/>) lets them go, whatever it says itself.</summary>
    internal const double BringsMost = 16;
    /// <summary>So long whoever has won it sits on it at the most while it rests, also where something keeps it from coming to rest; and so long at the most somebody who is to get off waits for it to be slow and still enough.
    /// Then the seat lets them go where they are, and no fall hurts them.</summary>
    internal const double RestsMost = 40, DownMost = 10;
    /// <summary>What is left of the trust, or what it costs.</summary>
    internal const double AfterFall = 0.5, AfterHit = 0.1, FrightCosts = 0.15;
    /// <summary>The horse is anybody's again when its tamer is so far off for so long, or does nothing for so long; and forgets them after the last.</summary>
    internal const double TamerWithin = 40, TamerAway = 30, TamerIdle = 120, Forgets = 300;

    // ---- somebody on their back (KnockDown)
    /// <summary>Metres the ground behind them may be higher or lower than under their feet, and how high over it nothing solid may be.</summary>
    internal const double LiesEven = 0.25, LiesHigh = 0.5;
    /// <summary>Seconds after the blow in which they still fall, if the game couldn't say before whether there is room for it.</summary>
    internal const double FallsWithin = 0.2;

    // ---- the panel
    /// <summary>The bars of a horse so near show; those that show stay until another horse is nearer by the second.</summary>
    internal const double BarsWithin = 14, BarsStay = 2;

    // ---- the bucking
    /// <summary>In a throw's own time: from when to when the lean counts. The throw of the clips is in the middle of it.</summary>
    internal const double CountsFrom = 0.45, CountsUntil = 0.95;
    /// <summary>A lean the wrong way costs so much more than none.</summary>
    internal const double WrongWay = 0.3;
    /// <summary>And a mistake in one that comes on the heels of another (<see cref="BuckMove.Joined"/>) so much of any other.</summary>
    internal const double JoinedCosts = 0.5;
    /// <summary>So much of the right lean is all of it: two keys at once are no mistake.</summary>
    internal const double LeanEnough = 0.65;
    /// <summary>Where a throw is looked at once (<see cref="IThrowRow.Once"/>): from this share of a full lean on they have stood it.</summary>
    internal const double StoodFrom = 0.5;
    internal const int TiredHops = 2;
    /// <summary>Seconds between two looks at how long a player's line takes, before the first sign (<see cref="LineWatch"/>).</summary>
    internal const double AsksLineEvery = 1;
    /// <summary>A step of the server that takes longer than this many seconds is no longer one for the horse: no rider can answer a sign in it.</summary>
    internal const double LongestStep = 0.1;
    /// <summary>How quickly the rider's body follows the keys: after 4 divided by this many seconds most of the lean is there. It begins and ends softly.</summary>
    internal const double LeanFollows = 16;
    /// <summary>Seconds before a throw in which everybody near hears of it: horse and rider then begin it in the same picture on every screen.</summary>
    internal const double Ahead = 0.15;
    /// <summary>Whoever gets off in the middle of something sits quietly for so long first: the clip for it begins in that picture.</summary>
    internal const double SitsFirst = 0.25;

    /// <summary>What differs by how good a horse is.</summary>
    /// <param name="Meals">Plain ones.</param>
    /// <param name="Nerves">Factor on the fear.</param>
    /// <param name="Answer">Seconds from the sign to where the lean counts.</param>
    /// <param name="Costs">The grip a missed throw takes.</param>
    /// <param name="Gives">The grip a right answer gives back.</param>
    /// <param name="CalmAfterFall">Seconds until somebody can get on again.</param>
    /// <param name="Rank">How good it is: the place of its <see cref="HorseRarity"/>.</param>
    internal sealed record Kind(int Meals, double Nerves, int Throws, double Answer, double PauseLeast, double PauseMost, double Costs, double Gives, double CalmAfterFall, int Rank = 0);
}
