// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Every number of a flight without a rider's hand that is right for all animals that fly (<see cref="SkyLife"/> has what is an animal's own). Metres, seconds, degrees.</summary>
internal static class SkyNumbers
{
    // ---- the way ahead
    /// <summary>It looks ahead so often, at the places it will be at after so many seconds.</summary>
    internal const double LooksEvery = 0.4;
    internal static readonly double[] LooksAt = [0.8, 1.7, 2.8, 4];
    /// <summary>Where the way it wants isn't free it tries so many degrees to one side and the other.</summary>
    internal static readonly double[] Bends = [0, 35, 70, 110, 160];
    /// <summary>It turns by so many degrees a second on a way it only thinks of, and rises by so many metres.</summary>
    internal const double Turns = 60, Rises = 6;
    /// <summary>The ground is looked for from so far above the way, so far down: beside a peak the land lies hundreds of metres deeper, and that is no end of the world.</summary>
    internal const double LooksFrom = 30, LooksDown = 700;
    /// <summary>So far to both sides of its middle nothing solid may be.</summary>
    internal const double Wide = 2;
    /// <summary>Faster than that it flies the way ahead in its thoughts, in steps of so many seconds, looks at more places of it, and more often.</summary>
    internal const double FliesFrom = 18, FliesStep = 0.1, LooksFastEvery = 0.2;
    internal static readonly double[] LooksFastAt = [0.4, 0.8, 1.2, 1.7, 2.2, 2.8, 4];
    /// <summary>It keeps to the side it goes round something on, unless the other one is shorter by so many degrees.</summary>
    internal const double KeepsSide = 40;

    // ---- up and down
    /// <summary>It beats until it is there once it is so much too low; and points its nose down once it is so much too high, by so many degrees for each metre, at the most so many.</summary>
    internal const double FarBelow = 11, FarAbove = 9, DownEach = 1.6, DownMost = 38;
    /// <summary>In a hurry it goes by its nose alone: so many degrees for each metre, and at the most so many up.</summary>
    internal const double UpEach = 2.5, UpMost = 40;

    // ---- to a place on the ground
    /// <summary>It comes in so high for each metre that is left, never lower than this; and in no hurry any more so near to it.</summary>
    internal const double ComesInAt = 0.42, ComesInOver = 7, SlowsWithin = 70;
    /// <summary>It comes down on no ground that lies more than so many metres below it: on a peak it goes back to that, not into the valley.</summary>
    internal const double ComesDownFrom = 130;
    /// <summary>It calls for its landing so many metres before the place for each m/s and for each (m/s)², less that much, and never later than this: then it comes to a stand right over it.</summary>
    internal const double StopsEach = 0.25, StopsEachMore = 0.0385, StopsLess = 1.4, StopsLeast = 1.5;
    /// <summary>The nearest good place lies so many metres ahead, and so many more for each metre it is up there: nearer, and it would still be high over it, and hang there on its way down.</summary>
    internal const double NearLeast = 14, NearEach = 1.1;
    /// <summary>It wants to be so fast there, as in a glide, and farther off as much faster as it can still get rid of on the way, slowing down by so many m/s each second.</summary>
    internal const double ReinsFrom = 14, ReinsBy = 4;
    /// <summary>Faster than that it reins itself in, and goes on with it until it is so much slower than that, or so slow: else it lets go and reins in again with every other step. Slower than that it would hang in the air long
    /// before it is there: what brakes it for good is its landing, once.</summary>
    internal const double ReinsOn = 5, ReinsTo = 12;
    /// <summary>However far off, it reins itself in when it is faster than this.</summary>
    internal const double TooFast = 26;
    /// <summary>It points its nose so much steeper than the straight line down, for its way follows only after it; and never steeper than this, in degrees.</summary>
    internal const double SteeperBy = 1.25, ComesInMost = 52;
    /// <summary>Its way follows its nose so many seconds later: so much of its sinking is still to come when it levels out.</summary>
    internal const double FollowsAfter = 0.25;
    /// <summary>So many metres before it calls it wants to be down there, and glides on low; and from so far off on its way gets flatter, to this at the end. Else its nose would nod for every metre that is left.</summary>
    internal const double LowFor = 6, FlatterFrom = 30, FlatAtLast = 18;
    /// <summary>Past the place it turns round to it only when it is so far off.</summary>
    internal const double Misses = 14;
    /// <summary>Whoever has been so near to the place for so many seconds and still isn't down looks for another one.</summary>
    internal const double About = 60, AboutMost = 14;
    /// <summary>Metres round a place that have to be as good as it is, and so much higher or lower the ground there may be.</summary>
    internal const double StandsWide = 2.6, StandsEven = 0.8;
    /// <summary>Right under it, so many metres off its middle on all sides: so much higher or lower at the most.</summary>
    internal static readonly (double Off, double Even)[] StandsOn = [(0.9, 0.5), (1.8, 0.7)];
    /// <summary>It may stop so many metres before its place: there the ground lies no deeper than this. Whoever is so far below its place on the way down goes down beside it: it breaks that off, and flies away from there for so
    /// many seconds before it looks for another one.</summary>
    internal const double StopsShort = 6, UnderIt = 3, GetsAwayFor = 2.5;
    /// <summary>One that is told late that something stands there surges away from it for that long, so many metres over it, and comes round to another place.</summary>
    internal const double RoundOver = 14;
    /// <summary>It goes the way on which it has to rise no steeper than this over what stands on the first so many metres, as straight on as it can; where all are steeper, the least steep one.</summary>
    internal const double AwaySteep = 0.2, AwayFar = 36;
    /// <summary>What stands there and no ray sees: it goes over that once for so long, so many metres about its place, and for the nearest good place as far as those can lie, up to so many.</summary>
    internal const double ThingsFor = 60, ThingsAbout = 45, ThingsMost = 150;
    /// <summary>It does so once it is so near to a place it is on its way to: what is farther off isn't there yet for the game.</summary>
    internal const double ThingsWithin = 90;
    /// <summary>So many metres of its way to the place count, and it flies so far over what stands there. Slowing down it sinks by so much, over so many metres.</summary>
    internal const double ThingsAhead = 60, OverThings = 1, SlowsBy = 2.5, SlowsOver = 17;
    /// <summary>What it has to come in over counts from where it is, and from where it would be after so many seconds straight on; so far to both sides of that line, for it doesn't fly it to the metre; and from so near on
    /// nothing changes that any more.</summary>
    internal static readonly double[] TurnsInFor = [0, 0.7, 1.4];
    internal const double LaneWide = 3, SettledWithin = 22;
    /// <summary>What is lower than that it steps over.</summary>
    internal const double StepsOver = 0.35;
    /// <summary>Where it has to come in higher than this over the place, it looks through so many places in all for one where it needn't.</summary>
    internal const double OverEasy = ComesInOver + 1.5;
    internal const int PlacesMost = 14;
    /// <summary>Where something stands on the place it was on its way to, it looks for another one right beside: in so many directions, so many metres off.</summary>
    internal static readonly double[] BesideAt = [5, 9, 14, 20, 27];
    internal const int BesideWays = 8;

    // ---- its day
    /// <summary>It stays in the world until everybody is so many metres farther away than it flies when it is frightened.</summary>
    internal const double StaysFor = 50;
    /// <summary>So near to its home it is at home.</summary>
    internal const double AtHome = 35;
    /// <summary>It keeps so many metres of air under it, whatever comes; hurries when it is so much too low, or so far off its circle.</summary>
    internal const double KeepsOver = 14, FarTooLow = 20, FarOff = 60;
    /// <summary>Metres a second the middle of its circle goes with somebody.</summary>
    internal const double MiddleGoes = 7;
    /// <summary>Seconds it circles at least before it comes down, and that it waits when somebody runs about where it wanted to land.</summary>
    internal const double CirclesFirst = 6, WaitsToLand = 12;
    /// <summary>Seconds until it tries again what it couldn't, how long it waits for a word about its take-off, and steps for one about a place.</summary>
    internal const double TriesAgain = 8, AsksFor = 0.6;
    internal const int AnswerSteps = 40;
    /// <summary>Frightened again so soon it only flies on.</summary>
    internal const double FleesAnew = 5;
    /// <summary>It comes down no nearer to anybody than this.</summary>
    internal const double OffPeople = 22;
    /// <summary>Where it looks for a place to graze round its home: which way, and how far.</summary>
    internal static readonly (double Way, double Far)[] GrassAt = [(0, 0), .. from far in (double[])[12, 24, 33] from way in Enumerable.Range(0, 8) select (way * 45.0 + far, far)];
    /// <summary>Where it looks for another place when it was frightened, off the way away from there; and in which rings: 0 is as near as it may be, 1 the farthest that can be seen from there, 2 the farthest of all. It looks
    /// through the first of them in any case.</summary>
    internal static readonly double[] FleesAside = [0, 20, -20, 42, -42, 65, -65, 90, -90, 112, -112], FleesRings = [0.2, 0.9, 1.4, 1.8];
    internal const int FleesFirst = 2;

    /// <summary>It calls every so many seconds while it circles and somebody is so near; and whoever stood so near to what frightened it reads where it has gone.</summary>
    internal static readonly (double Least, double Most) CallsEvery = (14, 30);
    internal const double CallsWithin = 100, TellsWithin = 60;

    // ---- with somebody on its back
    /// <summary>Seconds before the sign of a figure in which it has settled which one it has room for: from then on it flies straight on, so that nothing is left of a turn or a climb when the sign comes.</summary>
    internal const double SettlesBefore = 0.9;
    /// <summary>A figure that would end farther from where they got on than so many times its round waits until it has come about; and one that climbs until it is no more than so many metres higher than it wants to be.</summary>
    internal const double FarOut = 1.8, TooHigh = 20;
    /// <summary>Two on each other's heels may end so many metres farther out than one: they take it twice as far, and there are few enough of them.</summary>
    internal const double PairsFarther = 40;
    /// <summary>It waits for its height so many seconds before each figure, and so many for an answer about the room; then it only beats its wings.</summary>
    internal const double ClimbsMost = 6, AnswersMost = 3;
    /// <summary>So long as it throws them its nose is shown no more than so many degrees down, however it falls: a player looks at it from behind and has to see how they sit.</summary>
    internal const double NoseDownMost = 12;
    /// <summary>A throw it had no room for comes after the others, or it would be won by who has done nothing. So many of them in one ride, for each ride has to end.</summary>
    internal const int MakesUpMost = 2;
    /// <summary>Seconds of its way after a figure that have to be free too.</summary>
    internal const double RoomAfter = 1.5;
    /// <summary>It flings itself about where so many seconds are left after it before the sign, and so long after the last figure. Its nose stays that near to level, in degrees: what it does then is no sign.</summary>
    internal const double FlingsLeave = 0.2, FlingsRests = 0.15, FlingsNose = 6;
    /// <summary>It takes the time for that before the first figure, and again after so many: that pause is so much longer than what it shows of it and the sign.</summary>
    internal const int FlingsEach = 4;
    internal const double FlingsTakes = 0.5, FlingsGlides = 0.5;
    /// <summary>Seconds after a turn until it is all but level again.</summary>
    internal const double LevelsIn = 0.7;
    /// <summary>It is fast after that, and falls so many metres deeper in a drop.</summary>
    internal const double FlingsDeeper = 11;
    /// <summary>Of two figures on each other's heels the first one counts for so many seconds at least.</summary>
    internal const double CountsLeast = 0.15;
    /// <summary>In a figure it looks so often at where it will be after so many seconds, in a drop after fewer, for that one ends in level flight: where something stands there, or nobody knows what does, it leaves the figure.</summary>
    internal const double WatchesEvery = 0.2, WatchesFor = 2.4, WatchesDrop = 1.2;
    /// <summary>It may be so much lower than it wants to be, and has so much more air under it than a figure needs, before it begins one.</summary>
    internal const double NearlyThere = 9, MoreAir = 4;
    /// <summary>Seconds it tries to take off, or to be steered up there, until it lets them off.</summary>
    internal const double TriesMost = 5;
    /// <summary>Seconds it looks for a place to come down by itself, until it looks for another.</summary>
    internal const double ComesDownMost = 40;
    /// <summary>The end of a lost ride that always works, whatever stands there: the seat lets them go, and no fall hurts them. That is after so many seconds in all; or once it is closer than <see cref="StandsUnder"/>
    /// metres over its place and doesn't stand after <see cref="StandsIn"/> seconds, where a good landing takes 3.4 (24 of 24 in the labs); or at the second place it has to fly on from.</summary>
    internal const double LostMost = 25, StandsUnder = 4, StandsIn = 4.2;
    internal const int PlacesTried = 2;
    /// <summary>At so many shares of its way to a place it asks whether the air there is deadly.</summary>
    internal static readonly double[] DeadlyAt = [0.25, 0.5, 0.75, 1];
    /// <summary>Seconds it stands before it shakes them off, or before they get down.</summary>
    internal const double StandsFirst = 0.5;
}
