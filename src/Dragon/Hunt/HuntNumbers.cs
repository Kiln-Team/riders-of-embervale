// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>Every number of the hunt in one place. First tries, to be changed after it has been played. Metres, seconds, degrees, shares from 0 to 1.</summary>
internal static class HuntNumbers
{
    // ---- the trap: measured from the bait, along the way she looks when she stands there
    /// <summary>Its lengths go by how big she is built. What a player reaches or shoots at doesn't.</summary>
    private const float Made = DragonNumbers.MadeAt;
    /// <summary>Two posts so far behind the bait and so far apart, the net between their tops, and beside one of them the knot that holds it. art/trap/trap.py builds them by the same number (HER).</summary>
    internal const float PostsBehind = 20 * Made, PostsApart = 17 * Made, PostsHigh = 12 * Made;
    /// <summary>Her feet stand so far behind the bait: her mouth comes down on it.</summary>
    internal const float StandsBehind = 6.8f * Made;
    /// <summary>The ground may be so uneven under all of it, and so far around the bait it is looked at.</summary>
    internal const float Uneven = 2.5f, Around = 15 * Made;
    /// <summary>In a clearing so wide there is always room for it, among trees of 25 m (HuntTrapTests measures that): the trap itself needs less, but she has to get up again over what stands ahead of her.</summary>
    internal const int Clearing = 55;
    /// <summary>And so far from it there is no base: dragons leave those alone.</summary>
    internal const double FromBase = 40;
    /// <summary>Whoever lays it stays so near until there is a place for it.</summary>
    internal const double StaysWithin = 5;

    // ---- she comes
    internal const double Height = 140, Radius = 66;
    /// <summary>She circles at least so long: she has smelled it, and the hunters hide.</summary>
    internal const double SmellsFor = 9;
    /// <summary>What her strike may ask of her at first, metres a second in a second, and what more after each second in which no better moment came. And how fast it may be; over the ground never slower than the last, or she would turn on the spot.</summary>
    internal const float StrikePulls = 13, StrikePullsMore = 0.7f, StrikeFastest = 52, StrikeSlowest = 6;
    /// <summary>Over the net she is so high, that much ahead of the posts and so fast: ahead, and down. From there she comes down on the bait in so many seconds. Ahead she is hardly slower than she was in full size: slower than 11 m/s she would have to spin round over the net when she comes from the far side.</summary>
    internal const float GateHigh = 20 * Made, GateAhead = 4 * Made, GateOn = 12, GateDown = 8 * Made;
    internal const float LandsIn = 1.9f, LandsDown = 2.5f;
    /// <summary>Before the slope into her charge she falls, wings half shut, for the last so many seconds. On it she needs room for her wings until she is so near to the height of the place; lower down the ground may stand no higher than
    /// that over her feet.</summary>
    internal const float SlopesFrom = 1.6f, SlopesHigh = 4, SlopesOver = 0.3f;
    /// <summary>Out of a place she hangs at she lets herself down for so long first: so far of the way on, and so far of the way down.</summary>
    internal const float LetsDown = 1.2f, LetsOn = 0.25f, LetsSink = 0.12f;
    internal const float FlareNose = 34;
    /// <summary>So fast she may turn about herself in the air.</summary>
    internal const float TurnsMost = 130;

    // ---- she eats, and listens
    internal const double EatsFor = 22;
    /// <summary>Whoever runs is heard from so far, whoever walks from so far; whoever sneaks or stands isn't heard at all. Metres a second from which it is a run, and a walk.</summary>
    internal const double RunHeard = 45, WalkHeard = 16, Runs = 4.6, Walks = 0.7;
    /// <summary>Seconds of running right beside her until she has heard enough. At the edge it takes three times as long. And seconds of quiet until all is forgotten.</summary>
    internal const double HearsIn = 1.3, Forgets = 7;
    /// <summary>At so much of it she growls and her head comes up: the only warning. At half of it she eats on.</summary>
    internal const double Growls = 0.45;
    /// <summary>Then she turns to them, until they are no more degrees aside than this or so many seconds are over, and burns the ground there.</summary>
    internal const double SnapsFrom = 25, SnapsIn = 2.6;
    /// <summary>The second time she has had enough.</summary>
    internal const int CaughtMost = 2;

    // ---- the net
    /// <summary>So long it holds her at most once she stands under it: she can't turn there, and nobody shall have a safe place behind her for long.</summary>
    internal const double NetHolds = 16;
    /// <summary>With so much of it left a rope gives, on one side and then on the other; and what leans against her shoulder or wing as she heaves is shoved, lightly.</summary>
    internal static readonly double[] RopesGiveAt = [0.6, 0.3];
    internal const double HeaveTakes = 0.04;
    /// <summary>What each of her blows takes off it.</summary>
    internal const double BlowTears = 0.015;
    /// <summary>So hard it is when it only slips off her, beaten or as she is climbed on or flies: 1 is as she tears loose.</summary>
    internal const float SlipsHard = 0.67f;

    // ---- the fight on the ground
    /// <summary>Degrees a second under the net, and how fast she gets to that.</summary>
    internal const float TurnsAt = 20, TurnsUp = 60;
    /// <summary>And without a net: as fast as the steps of her turning clip go, played 1.8 times as fast as it was made (<see cref="HuntClips.Turning"/>). Whoever runs round her quicker gets a wing or her tail for it.</summary>
    internal const float TurnsFree = 36;
    /// <summary>Into a blow she swings quicker, but nothing so heavy turns faster than this.</summary>
    internal const float TurnsInto = 60;
    /// <summary>On her feet she turns only for somebody so far off her nose, and then until they are so near to it.</summary>
    internal const float TurnsFor = 14, TurnsTo = 3;
    /// <summary>Somebody so far round: a heavy turn of a quarter of a circle in four steps.</summary>
    internal const float WheelsFor = 65;
    /// <summary>Seconds from one of her blows to the next, when she is nearly down and when she is whole. For an answer she doesn't rest.</summary>
    internal const double RestLeast = 0.4, RestMost = 0.9, RestAnswer = 0.1;
    internal const float SeesWithin = 60;
    /// <summary>Whoever hurt her in the last so many seconds she sees from so far, and goes after them: else an archer farther away than that shot her dead while she stood and looked.</summary>
    internal const float SeesShooters = 95;
    internal const double RemembersShots = 20;
    /// <summary>Where no leap leads to anybody she looks again after so many seconds: it is a lot to look at.</summary>
    internal const double LooksAgain = 0.5;
    /// <summary>She stops following whoever she means so long before a blow falls: then they can get out of its way.</summary>
    internal const double SetsAt = 0.35;
    /// <summary>All that is seen of her goes by real time, however slowly the server steps. Of a step longer than that the rest is lost: then the whole game stood still.</summary>
    internal const double StepsMost = 0.25;
    /// <summary>She strikes at where somebody will be, so many seconds ahead at most, and reckons with no more metres a second than anybody runs.</summary>
    internal const double LeadsBy = 0.5;
    /// <summary>Degrees she turns into a blow that nobody gets away from by going along with her.</summary>
    internal const float StraightOn = 8, AsideOn = 4;
    internal const double SeesAhead = 0.9, MissedFor = 8;
    internal const int MissedMost = 4;
    internal const float RunsAtMost = 7;
    internal const double WeakAt = 0.25;

    // ---- whom she means
    /// <summary>What somebody has done to her counts half after so many seconds. Beside that it counts to be near, and to be the one she means already: shares of the most anybody has.</summary>
    internal const double ThreatHalves = 25, ThreatNear = 0.35, ThreatKept = 0.2;
    internal const float ThreatWithin = 10;

    // ---- how hard
    /// <summary>Every so many seconds without a net she gets angrier, so often at most: so much more of a blow, and so much shorter rests. Her quick blows and her bite in the rage take no more for it.</summary>
    internal const double AngerEvery = 240, AngerTakes = 0.15, AngerRests = 0.12;
    internal const int AngerMost = 3;
    /// <summary>From above: what the strips of fire take there is written for the wild dragon's one dive; in a fight so many times that. One strip never kills somebody who was whole; whoever stays in the way of the next one as well may be dead.</summary>
    internal const double StripTakes = 1.6;
    /// <summary>She looks for a way through so many of them, whoever has waited longest first; they stand in the middle of it, or if that doesn't go so far along it.</summary>
    internal const int StripsFor = 3;
    internal static readonly float[] StripsThrough = [0.5f, 0.25f, 0.75f];

    // ---- her answers
    /// <summary>Somebody stands so much higher than her feet that not all of hers gets there; after so many seconds she strikes at what they stand on, and not again for so long.</summary>
    internal const float HighFrom = 1.2f;
    internal const double HighFor = 2, HighRests = 10;
    /// <summary>What a part of the fight is known by is never away for much longer; and her jaws and hands aren't either, as long as somebody is there for them.</summary>
    internal const double KnownEvery = 32, FrontEvery = 15;
    /// <summary>Beside or behind her: so many degrees off her nose, so near. Two hits from there within these seconds, or standing there so long, and she sees to it.</summary>
    internal const float BesideFrom = 38, BesideWithin = 11, BehindFrom = 130;
    internal const int BesideHits = 2;
    internal const double BesideIn = 2.5, BesideFor = 1.4;
    /// <summary>Right at a hind leg, or under her: so long.</summary>
    internal const double AtHerLegFor = 0.5, UnderHerFor = 0.35;
    /// <summary>So many this near to her get the tail.</summary>
    internal const int CloseMany = 3;
    internal const float CloseWithin = 9;
    /// <summary>Somebody farther away than this who has stayed within so many metres for so long is spat at; after two of those she leaps.</summary>
    internal const float FarFrom = 18, FarStays = 2;
    internal const double FarFor = 3;
    internal const int FarSpits = 2;
    /// <summary>After so many answers in a row her own plan goes on.</summary>
    internal const int AnswersMost = 2;

    // ---- the quick ones
    /// <summary>What she does with less than so many seconds of warning takes no more than this, throws nobody and stuns nobody; and a second one so soon after the first takes less, so that two in a row never take a whole third.</summary>
    /// <remarks>What is heavier is held back until there is so much: she stands and draws herself up for it.</remarks>
    internal const double LightUnder = 1.2, LightTakes = 0.2, LightAgain = 0.13, LightIn = 6;

    // ---- her plan
    /// <summary>So long she tries to get at whoever the next blow is for; then whoever is there gets another one.</summary>
    internal const double PlanWaits = 1.1, SideWaits = 0.15, FillWaits = 0.35;
    /// <summary>A spot is so wide. After so many seconds on one, counted from her first blow there, or so many blows, she goes on to another: with some heavy strides after somebody or in a leap. After more seconds even while they give her no rest, and at last she leaps whenever she did it before.</summary>
    // Where a lunge has carried her to counts as another spot sooner.
    internal const float SpotWide = 4.2f, SpotLunged = 2;
    internal const int SpotMost = 5;
    internal const double StaysFor = 6, StaysOn = 9, StaysLast = 13.4;

    /// <summary>No flames at somebody whom she has thrown away from her until they have been on their feet again for so long.</summary>
    internal const double FiresAfter = 1;

    /// <summary>So much longer for whom nothing has hit for long; longer than that only for whoever has waited longest; and after the last she goes, whoever waits.</summary>
    internal static readonly (double Least, double Most, double Ends) StaysForThem = (1, 3, 6);
    /// <summary>She turns after somebody so far away or farther before she strides.</summary>
    internal const float StridesTo = 6;
    /// <summary>After so many seconds on her way she strikes at whoever is there.</summary>
    internal const double WalksFirst = 1.2;
    /// <summary>Whoever is so near to where one of her four comes down as she walks: what it takes of them.</summary>
    internal const float TreadWide = 1.5f;
    internal const double TreadTakes = 0.2;
    /// <summary>Between two pieces of the plan so many quick ones at least and at most.</summary>
    internal const int FillsLeast = 1, FillsMost = 2;

    // ---- the gob of pitch
    /// <summary>So long after a gob has come down one knows whether it got them.</summary>
    internal const double GobLands = 0.3;
    internal const float GobFrom = 9, GobAside = 6.5f, GobAsideTo = 12, GobTo = 62, GobFlies = 26, GobWide = 3.2f, GobHard = 1.3f;
    internal const double GobAtLeast = 0.55;
    /// <summary>
    /// In a hole of hers at least SunkFrom deep, with a wall of WalledFrom over her feet somewhere from here to there before her, the heap on its rim with it, she breathes no fire at it (HuntMind.IsWalled). Lower ones it clears: it leaves her
    /// jaws 2.8 m over her feet. At one metre it would be every trench of hers she stands in, and with several hunters more than a third of her fire would be gone.
    /// </summary>
    internal const float SunkFrom = 0.6f, WalledFrom = 1.2f, WallFrom = 3, WallTo = 12;
    /// <summary>So high over her it still gets, and to whoever is higher than all else of hers from so near on.</summary>
    internal const float GobHigh = 40, HighOver = 7, GobUpFrom = 4;
    /// <summary>Nobody flies faster than so many metres a second: more is somebody who was put somewhere else.</summary>
    internal const float FliesAtMost = 30;
    /// <summary>What it leaves burns so long, so wide, and takes so much each half second.</summary>
    internal const double PoolBurns = 8, PoolTakes = 0.07, PoolEvery = 0.5;
    internal const float PoolWide = 2.6f, PoolHigh = 2.5f;

    // ---- the fire rain and the line of fire
    /// <summary>So long a gob she spits up into the air is on its way, and one that is for a further player so much longer. What is over comes down so far beside somebody.</summary>
    internal const double RainFalls = 2.4, RainEvery = 0.25;
    internal static readonly (double From, double To) RainsBeside = (3.5, 6);
    /// <summary>Along the trench of her breath, from so far before her, a piece every so many metres bursts so long after her jet has passed it; whoever is so near to it is hurt.</summary>
    internal const float SeamFrom = 7, SeamEvery = 5, SeamWide = 2.6f;
    internal const int Seams = 8;
    internal const double SeamBursts = 1.5, SeamTakes = 0.35;
    /// <summary>In her rage: where her jet meets one of her older trenches squarely enough (the sine of the angle between them), the fire runs on in that one to both sides, so many metres a second: faster than anybody runs, and not all of it at once. She remembers so many of them.</summary>
    internal const float CrossesFrom = 0.5f, RunsAlong = 10;
    internal const int TrenchesMost = 6;
    /// <summary>From which part of the fight on she gives a blow.</summary>
    internal static int ComesIn(HuntBlow blow) => blow switch { HuntBlow.Line or HuntBlow.Rains => 1, HuntBlow.SwipeBoth or HuntBlow.RageLeft or HuntBlow.RageRight => 2, _ => 0 };
    /// <summary>Whoever stands so near to her and hasn't been meant by a blow for so many seconds comes next.</summary>
    internal const double SparedFor = 5;
    internal const float SparedWithin = 11;
    /// <summary>So does whoever nothing has hit for so many seconds, though blows were meant for them; so long after the last of those.</summary>
    internal const double UnhurtFor = 6, UnhurtRests = 1.5;
    /// <summary>Wherever they keep: whom nothing has hit for so many seconds comes before all else, and in the middle of a piece of her plan or before she has had her rest after so many. After so many she turns to an archer for it whoever else is there. More than so many count no more than that.</summary>
    internal const double StarvesFor = 6, StarvesWithin = 8, StarvesTurns = 9, StarvesMost = 25;
    /// <summary>So long at most she turns to somebody for that: right round, with a step and what is left after it, until they are no more degrees than that off her nose.</summary>
    internal const double StarvesTurnsFor = 4.2;
    internal const float StarvesSide = 25;
    /// <summary>A blow that takes so long or longer isn't begun if by its end somebody whom it doesn't get would have waited for more than <see cref="LongWaits"/>, or <see cref="LongMost"/> if she hasn't given it for <see cref="LongAfter"/> seconds. So long three slams take with her breath after them.</summary>
    internal const double LongFrom = 4, LongWaits = 12, LongMost = 15, LongAfter = 45, SlamsTake = 9.6;
    /// <summary>Whoever goes faster than that is away before fire rains down on them or runs along the ground to them.</summary>
    internal const float SteadyBelow = 2.5f;
    /// <summary>What gets there that likely counts as sure.</summary>
    internal const double SteadyFrom = 0.6;
    /// <summary>And whoever she can get at in any way, however far off or high up, after so many; so long she turns to them for it.</summary>
    internal const double WaitsMost = 9, TurnsForThem = 2.5;

    // ---- the slam
    /// <summary>Both hands come down so far ahead of her feet and so far to each side of her nose; whoever is so near to the line between them gets all of it.</summary>
    internal const float SlamAhead = 3, SlamHands = 3.5f, SlamWide = 3.6f;
    /// <summary>From there a wave runs outwards over the ground: from so far to so far, at that speed (FX draws it with the same numbers: dragon-ring). It passes under whoever is so high over the ground, and whoever rolls through it is through.</summary>
    internal const float RingFrom = 3, RingTo = 22, RingSpeed = 14, RingUnder = 0.35f;
    /// <summary>And it is so thick: whoever is off the ground at any moment while it goes by is through.</summary>
    internal const float RingThick = 1.4f;
    /// <summary>What it takes near her and, from so many metres on, farther out.</summary>
    internal const double RingTakes = 0.3, RingTakesFar = 0.18;
    internal const float RingNear = 11;
    /// <summary>Slams in a row in each part of the fight: in her rage her tail comes after the first. After so many of them she is spent, and lies there with her head down.</summary>
    internal static readonly int[] Slams = [1, 3, 1];
    internal const int SlamsSpend = 3;
    /// <summary>She begins it for whoever is so near.</summary>
    internal const float SlamFor = 15;

    // ---- the fire under her (FireCloud says where it is)
    /// <summary>What it takes of whoever is in it, each so many seconds; and once they are out they burn on so long, that much each half second.</summary>
    internal const double CloudTakes = 0.09, CloudEvery = 0.25, CloudFirst = 0.1, BurnsOn = 2, BurnsTakes = 0.03, BurnsEvery = 0.5;
    /// <summary>In that blow her mouth is so far up and ahead of her feet as her fire goes down between her hands, so many degrees.</summary>
    internal static Vector3 BellyMouth => new Vector3(0, 3.3f, 3.8f) - DragonNumbers.Turns;
    internal const float BellyDown = 75;
    internal static Vector3 BellyWay(Vector3 ahead) => ahead * MathF.Cos(BellyDown * MathF.PI / 180) - Vector3.UnitY * MathF.Sin(BellyDown * MathF.PI / 180);

    // ---- struck in the throat
    /// <summary>So much of her full health within three seconds, from hits so near to her mouth or her throat while she burns or draws breath for it: she chokes on it. And then not again for so long.</summary>
    internal const double ChokesAt = 0.006, ChokesNot = 20;
    internal const float ThroatWide = 1.4f, ThroatLong = 1.6f;
    /// <summary>Where her neck comes out of her shoulders, from her feet.</summary>
    internal static readonly Vector3 Neck = new(0, 2.4f, 1.8f);

    // ---- what is fair
    /// <summary>Within so many seconds nobody loses more than the heaviest blow that got them takes, however many there were.</summary>
    internal const double OneBlow = 1;
    /// <summary>The whole server stood still for so much longer than a step may last: what was on its way comes later than one saw it coming, and for so long nothing of it hurts.</summary>
    internal const double StoodStill = 0.3, StillHarmless = 3;

    // ---- throws
    /// <summary>Nobody is thrown to where the ground lies so much higher, or so low that the game hurts them for the fall besides; and one thrown far who would hit something flies near instead.</summary>
    internal const float ThrownUp = 4;
    /// <summary>What burns on hurts somebody who lies in it or flies through it only so much.</summary>
    internal const double WhileDown = 0.5;

    // ---- loose: the fight goes over the whole clearing
    /// <summary>Seconds after which she has had enough of them, and flies off. But not while somebody holds on: only when nobody has hurt her for so long. One player alone with plain weapons needs longer than four or five do.</summary>
    internal const double LooseFor = 240, LeftAlone = 45;
    /// <summary>A lunge: how much longer or shorter than it was drawn, how far ahead her jaws are of her feet as they shut, and how far those have come by then. Up to when she turns after whoever it is meant for, and how far aside they may be at first, in degrees.</summary>
    internal const float LungeLeast = 0.77f, LungeMost = 1.23f, LungeJaws = 10.2f * Made, LungeGoes = 5.5f * Made, LungeAll = 6.5f * Made, LungeSide = 20;
    /// <summary>So far beside the place where they shut they still hurt.</summary>
    internal const float LungeBeside = 1.8f * Made;
    internal const double LungeSets = 0.42;
    /// <summary>A leap: how far it may be, how far she may turn in it, and so far before somebody her feet come down, for it is her breast that shall hit them. From whoever is nearer than that she leaps away, to where they are so far ahead of her.</summary>
    internal const float LeapLeast = 8 * Made, LeapMost = 28, LeapTurns = 180, LeapBefore = 3 * Made, LeapsAway = 13 * Made;
    /// <summary>Whoever is so near as she springs off is thrown over: all of her weight goes through her legs.</summary>
    internal const float SpringsOff = 4.2f;
    /// <summary>Metres around the place between her hands in which the ground throws people over when she comes down, and in which it does so hardest; and how far ahead of her feet that place is.</summary>
    internal const float ShockWide = 7 * Made, ShockHard = 3 * Made, ShockAhead = 1.5f * Made;
    /// <summary>She walks only if somebody is farther away than this; so many double steps at most.</summary>
    internal const float WalksFrom = 9 * Made, WalksUpTo = 6 * Made;
    /// <summary>And only if the ground bears her so far: for walking in, one double step and walking out. Somebody aside of her and farther away than the last is worth a step to that side.</summary>
    internal const float WalkLeast = 9 * Made, WalkOut = 2.5f * Made, StepsFrom = 5 * Made;
    internal const int WalksMost = 3;
    /// <summary>So much of her full health within three seconds makes her stagger, and then not again for so many seconds.</summary>
    internal const double StaggersAt = 0.014, StaggersIn = 3, SteadyFor = 25;
    /// <summary>And not for so long after she has choked or was spent.</summary>
    internal const double SteadyAfter = 4;

    // ---- how much she stands
    /// <summary>
    /// Her health in as many Vukahs' healths; and how much of that there is for one, two, three, four, five and for each further one. Somebody alone has all of her to themselves and gets to hit her a third of the time.
    /// With these it takes ten to eleven minutes from the net until she is dazed for one in the best gear: it is meant to be very hard. How often each of four gets to hit her nobody has seen yet: this is
    /// the middle, as if it were a quarter more often than somebody alone. If it is half as often again they are through sooner than one, and if it is no more they need two to three minutes longer.
    /// </summary>
    internal const double Vukahs = 220;
    private static readonly double[] s_for = [0.3, 0.62, 1.08, 1.65, 2];
    internal const double ForEachMore = 0.33;
    /// <summary>What is counted in shares of her full health (what makes her stagger or choke, what brings her down out of the air, how far one blow goes under a step) was tried out when she had this much, in Vukahs, for so many: a share
    /// times <see cref="AsMuch"/> is still the same damage.</summary>
    private static readonly double[] s_had = [33, 60.5, 88, 110, 132];
    private const double HadForEachMore = 22;
    internal static double AsMuch(int players) => (players <= s_had.Length ? s_had[Math.Max(players, 1) - 1] : s_had[^1] + HadForEachMore * (players - s_had.Length)) / (Vukahs * For(players));
    /// <summary>How much health she has for so many, and what beating her is worth to each of them, both as multiples of a Vukah's: three times as much as one that comes by itself.</summary>
    internal static (double Vukahs, double Worth) Strength(int players, DragonRules rules) => (Vukahs * rules.Sturdy * For(players), 3 * DragonNumbers.Vukahs * rules.Sturdy);
    internal static double For(int players) => players <= s_for.Length ? s_for[Math.Max(players, 1) - 1] : s_for[^1] + ForEachMore * (players - s_for.Length);

    // ---- up once
    /// <summary>At so much of her health she takes to the air, each time once. So much more, and she is shot down.</summary>
    internal static readonly double[] UpAt = [0.78, 0.55];
    /// <summary>One blow alone brings her no farther than so much under the next of these.</summary>
    internal const double UnderStep = 0.01;
    internal const double ShotDown = 0.03, ShotHanging = 0.06;
    /// <summary>So many strips she burns the first time and the second, so long, at that speed; and so high her feet pass over it: as low as what stands there lets her.</summary>
    internal static readonly int[] Strips = [2, 2];
    /// <summary>The second time what she has torn open bursts, all along the strip, so long after her fire has gone over it.</summary>
    internal const double StripBursts = 2.5;
    /// <summary>She calls so many seconds before what comes next begins, and so long after she has sprung for her dive.</summary>
    internal const double CallsBefore = 3, CallsUp = 1;
    /// <summary>Out on her round she calls so many seconds before the strip. And as long as she flies round out there two gobs come every so many seconds, for whoever has waited longest, from however far; the last ones come down so
    /// long before she is there: people with swords can only dodge meanwhile, and nobody should have nothing to dodge for longer than that.</summary>
    internal const double StripCalls = 6, TossEvery = 5, TossBefore = 1.6, TossLast = 0.25;
    /// <remarks>Between slopes she swings out to 260 m, and from there too. Somebody may stand so much farther from her than the middle of the clearing is.</remarks>
    internal const float TossesFar = 290, TossFarther = 12;
    /// <summary>What she does up there, one after the other: the first time, and the second, which ends with the only dive of the fight.</summary>
    internal static IEnumerable<HuntAct> Acts(int up) => up <= 1 ? [.. Enumerable.Repeat(HuntAct.Strip, Strips[0]), HuntAct.Rains, HuntAct.Down] : [.. Enumerable.Repeat(HuntAct.Strip, Strips[1]), HuntAct.Storm, HuntAct.Dive];
    /// <summary>With each strip she spits so many gobs besides, at most, at whoever is no farther from her: they fall so long at least, and come down so many seconds after the last fire of the strip.</summary>
    internal const int TossesMost = 2;
    internal const float TossesTo = 75;
    internal const double TossFalls = 2, TossAfter = 1.1;
    /// <summary>They come out of the strip so far from its beginning, where her fire just is or what it has torn open just bursts; no nearer to where they come down than that. As she climbs they fall off her jaws, and their time is reckoned from so far under her feet.</summary>
    internal const float TossOn = StripLong - (float)(TossFalls - TossAfter) * StripSpeed, TossLeast = 5, TossUnder = 5;
    /// <summary>Where her jaws are as she flies with her neck stretched out: from her feet, in her size.</summary>
    internal static readonly Vector3 FlyingMouth = new(0, 3.05f, 6.55f);
    /// <summary>And so long after she has begun to climb for her dive; and after her storm has begun, at whoever stands outside it, again and again after so many seconds, and once more at everybody when it is over.</summary>
    internal const double TossSoars = 2, TossStorm = 1.5, TossStormAgain = 2.5, TossStormOver = 0.4;
    /// <summary>One strip crosses another if the cosine between them is no more than this; and a way to one that does may last so many seconds longer.</summary>
    internal const float StripsCross = 0.64f, CrossWorth = 2;
    internal const float StripLong = 36, StripSpeed = 24;
    /// <remarks>The higher ones are for a dense wood, right over its tops: her jet reaches the ground from up there too (out/dragon/fight2/LOOKS.md, "Strips from higher up, and the gobs beside them").</remarks>
    internal static readonly float[] StripHigh = [13, 17, 21, 25, 29, 33];
    /// <summary>So long before her fire comes the ground cracks along the strip, every so many metres.</summary>
    internal const double StripSign = 1.6;
    internal const float CracksEvery = 6;
    /// <summary>Straight on and level she comes into a strip from so far before it, that is for a second; and into the first one after she has risen she flies straight at them for three, so that everybody sees her come. So far she flies
    /// straight on behind it, slower in the end, and climbs so fast then, metres a second; and there has to be room for her to climb on for as far again.</summary>
    internal const float StripIn = StripSpeed, StripSeen = 48, StripOut = 24, StripLeaves = 22, StripClimbs = 6;
    /// <summary>
    /// From one strip to the next she swings out and round in one wide circle: the widest that leads there past all that stands there, metres, unless a narrower one is that much quicker; in it she leans so far at most, turns and rolls so
    /// fast, degrees and degrees a second. Or she first flies so much farther straight out, or comes in from so much farther, or both. Only where none of all these goes one of the next group is
    /// better than no strip; and never so far out that somebody loses sight of her (<see cref="HuntReach"/>).
    /// </summary>
    internal static readonly HuntSwing.Circle[] SwingWide = [.. ((float[])[56, 50, 45]).Select(static wide => new HuntSwing.Circle(wide, 39.5f, 24.5f, 23.5f, Costs: (56 - wide) * 0.3f))],
        SwingLess = [new(40, 39.5f, 24.5f, 23.5f), new(36, 39.5f, 24.5f, 23.5f, Costs: 1.2f)], SwingLeastWide = [new(32, 42, 28, 28)], SwingTight = [new(27, 44, 32, 32), new(23, 46, 36, 36, Costs: 3)];
    internal static readonly (float Out, float In)[] SwingFarther = [(0, 0), (12, 12), (25, 25), (50, 50), (0, 15), (15, 0), (0, 30), (30, 0), (0, 45)];
    /// <summary>And round to the place she hangs at, where she is slow in the end.</summary>
    internal static readonly HuntSwing.Circle[] SwingHangs = [new(40, 39.5f, 25, 25, 4), new(32, 39.5f, 29, 28, 4, 2), new(26, 40, 33, 32, 4, 8)];
    /// <summary>In that round her feet are so high over the ground of the clearing, and that much over the land out there; she climbs no faster and sinks no faster, metres a second; and out of a place she hangs at she gathers way no faster, and
    /// before a turn loses it no faster, metres a second in a second.</summary>
    internal const float SwingHigh = 45, SwingClimbs = 9, SwingSinks = 11, SwingGathers = 5, SwingSlows = 2;
    /// <remarks>Between slopes she rather flies lower over them than in a narrow circle.</remarks>
    internal static readonly float[] SwingOver = [40, 26];
    /// <summary>Beyond where trees and rocks are known she stays so high over the land.</summary>
    internal const float SwingLeast = 25;
    /// <summary>The headings she tries for a strip lie so far apart, degrees; of all the ways there she looks at so many of the quickest ones, for each heading on each circle at so many, and one that lasts longer than that is none.</summary>
    internal const int SwingSides = 24, SwingLooks = 100, SwingEach = 3;
    internal const float SwingMost = 27;
    /// <summary>People load their harpoons at the posts of the trap while she is out there: for each second she is so near to one of them on a strip its way may last so much longer.</summary>
    internal const float NearPosts = 40, NearWorth = 0.4f;
    /// <summary>And the place she hangs at for the rain of fire is no farther from them than that, if there is one.</summary>
    internal const float HangsNearPosts = 35;
    /// <summary>On her way there she flies no higher than she has to. She comes to the last metres so high over the place and sinks so fast there already, metres and metres a second, and on them she loses her way so fast, metres a second in a
    /// second: the steeper only where trees stand round it, or where that is so many seconds quicker.</summary>
    internal const float SwingHangsHigh = 28;
    /// <summary>To the place she rains fire from she may come looking so many degrees past them: in a wood there is more room for that.</summary>
    internal static readonly float[] HangsPast = [0, 45, -45];
    internal static readonly (float Over, float Sinks, float Slows, float Costs)[] HangsFrom = [(4, 0, 5, 0), (10, 3, 5, 1), (16, 5, 5, 2), (22, 7, 4, 4), (28, 8, 4, 5)];
    /// <summary>In that flight her fire goes so many degrees down, from so far ahead of her feet and so high over them.</summary>
    internal const float FireDown = 51, FireAhead = 8 * Made, FireOver = 2.4f * Made;
    /// <summary>That place from the point she turns about.</summary>
    internal static Vector3 FireMouth => new Vector3(0, FireOver, FireAhead) - DragonNumbers.Turns;
    /// <summary>Metres a second in the air over the clearing.</summary>
    internal const float RoundFastest = 36;
    /// <summary>And what a way there asks of her, metres a second in a second: the quickest one that asks no more.</summary>
    internal const float RoundPulls = 20;

    // ---- the round on which she looks again
    /// <summary>Where nothing goes from the place she is at, she turns back over the clearing, so high, and looks again every so many seconds. In that turn she leans so many degrees at most, rolls so many in a second, flies so
    /// fast (and only turns once she is that fast); it lasts so long at least, and at most.</summary>
    internal const float TurnHigh = 45, TurnLeans = 38, TurnRolls = 23, TurnRollsIn = 40, TurnSpeed = 21, TurnFrom = 14, TurnLeast = 6, TurnMost = 20;
    internal const double LooksUp = 0.5;
    /// <summary>For the storm, the rain of fire and the strips before the last one she looks again for so many seconds only: there is enough to come. And what stands beside the first so many seconds of a way doesn't shut it.</summary>
    internal const double LooksShort = 3;
    internal const float AsGoodAsFlown = 0.5f;
    /// <summary>What is nearer to her middle than this in the air she doesn't only brush with her wings.</summary>
    internal const float BodyWide = 4 * Made;
    /// <summary>What goes on out of the middle of it turns her no faster and rolls her no faster than so many degrees a second, leans her no farther, and never slows her down more than that: else she waits for a better way.</summary>
    internal const float EasesTurns = 52, EasesRolls = 60, EasesLeans = 60, EasesSlowest = 9;
    /// <summary>So long her time in the air should last at most; and so long a round, a strip and her dive take, each from the look that finds it until it is over: to the dive belongs that she comes down for it and charges herself up. A strip is only looked for again as long as there is time for all of it.</summary>
    internal const double AirLongest = 118, RoundLasts = 19, StripLasts = 19, DiveLasts = 42;

    // ---- hanging in the air
    /// <summary>Her feet so high over the ground, the lowest that has room; so far from the middle of them all as she spits down at them; that middle no farther from the middle of the clearing; degrees a second she turns there;
    /// and so long she takes at least to get there or away from there.</summary>
    internal static readonly float[] HangsHigh = [8, 11, 15];
    internal const float HangsOff = 18, HangsWithin = 12, HangsTurns = 40, HangsLeast = 5.4f;
    /// <summary>Where something stands in the middle of them, her storm is over a place so far from it, the nearest that is free.</summary>
    internal static readonly float[] HangsAside = [0, 4, 8, 12];
    /// <summary>So often she spits, so many gobs at least each time, and so long one falls at least. How long one flies is reckoned from this place, from her feet; it leaves her where her jaws are.</summary>
    internal const int AirSpits = 3, AirGobs = 3;
    internal const double AirGobFalls = 1.8;
    internal static readonly Vector3 AirMouth = new(0, 3.21f, 5.03f);
    /// <summary>The storm; where its ring is and when it blows says <see cref="StormCourse"/>. Its fire reaches so far beyond the edge of what burns.</summary>
    internal const float StormRing = StormCourse.Ring, StormWide = StormCourse.FrontTo, RingWide = 0.5f;
    /// <summary>So much of its wind is left for whoever is so deep in a hole; or stands behind something, seen from so high over the ground under her, which is looked at every so many seconds; or holds up a shield.</summary>
    internal const float StormLess = 0.5f, StormShelter = 1.3f, StormFrom = 4;
    internal const double LooksBehind = 0.25;
    /// <summary>So many metres before an edge it lets go of them: until that is told and felt they are driven two more, and the ground is known every three (<see cref="HuntFloor.Every"/>).</summary>
    internal const float StormEdge = 4.5f;
    /// <summary>Whoever stays so near to the place under her for so many seconds gets a gob; and whoever stays so long before an edge, or hangs on to something.</summary>
    internal const float StormEye = 3.5f;
    internal const double EyeFor = 2;

    // ---- the meteor
    /// <summary>She falls on the place nearest to somebody that may be dug, no farther from them than that. So long after she is at the top the place is fixed, and moves until then no farther than this; if it has gone meanwhile she takes
    /// another one so near to it. In the last seconds of her fall nothing is nearer to her than that.</summary>
    internal const float DiveFar = 60, DiveAims = 30, DiveElse = 40, DiveNeeds = 5;
    internal const double DiveFixed = RageCourse.Top - RageCourse.Fixed;
    /// <summary>One look tries so many places, each from this many sides; where the hole is refused from one side, the next one tried is so many degrees from it.</summary>
    internal const int DivePlaces = 5, DiveSides = 12, DiveOther = 90;
    /// <summary>
    /// Whoever sees her from above at the top has their own view back so long after it. They have six seconds then to get out of her way, and to turn round and see her strike: from the middle of her shadow to where nothing
    /// reaches them it is 13 m, and somebody who runs makes 8 m in a second.
    /// </summary>
    internal const double DiveSeen = RageCourse.Top - RageCourse.Back;
    /// <summary>Nothing else hurts them either as long as that, so many metres beyond where the last of them has the shot: until it has got to them they have run on.</summary>
    internal const double DiveSheltersBeyond = 10;
    /// <summary>Where she comes down on her feet instead one sees it so long before.</summary>
    internal const double DownSign = 3;
    /// <summary>Whoever is so near to the middle of it is under her; is thrown far; is thrown over. And what each of them takes: of her dive, as much as it says however angry she is, for it comes once and is deadly; and of her
    /// hard landing.</summary>
    internal const float DiveKills = 4.5f, DiveWide = 9, DiveShakes = 13;
    internal static readonly (double Under, double Near, double Far) DiveTakes = (1.2, 0.8, 0.4), DownTakes = (0.95, 0.5, 0.15);
    /// <summary>From that second of her blow on she lies there open to every weapon, for so many rounds of the clip, and what hits her then takes so much more. So long after the blow the hole must be there.</summary>
    internal const double OpenFrom = 0.6, StuckTakes = 1.5, HoleOpens = 0.9;
    internal const int StuckRounds = 1;
    /// <summary>So many burning rocks come down again the first time and the second: from so many seconds after the blow on, one so long after the other, all of them within so long; and each falls for so long, seen from its beginning.</summary>
    internal static readonly int[] Rocks = [8, 14];
    internal const double RocksFrom = 2.8, RockEvery = 0.4, RocksFor = 3.7;
    internal static readonly (double From, double To) RockFalls = (1.4, 1.9);
    /// <summary>Every other one where somebody will be, up to so far beside it; the rest so far from her crater. For so long after the blow none so near to her head, which lies so far ahead of her feet.</summary>
    internal const float RockAside = 4, RocksFar = 10, RocksTo = 35, HeadWide = 5, HeadAhead = 6.5f;
    internal const double HeadFree = 3.4;
    /// <summary>As she bursts out: whoever is so near to her crater, or to where her hands come down so far ahead of her feet; what it takes; and so long she rests then.</summary>
    internal const float OutWide = 9, OutHands = 7.9f, OutHandsWide = 5;
    internal const double OutTakes = 0.35, OutRests = 0.4;
    /// <summary>And so many small rocks, so long on their way, so far from the middle of the crater.</summary>
    internal const int Chips = 8;
    internal static readonly (double From, double To) ChipFlies = (1.3, 2), ChipTo = (12, 18);
    /// <summary>Metres between two pieces of ground that begin to burn.</summary>
    internal const float PieceEvery = 7.5f;
    /// <summary>Shot down she lies there gasping for so long.</summary>
    internal const double Gasps = 3;

    // ---- dazed
    internal const double DazedFor = 45;
    /// <summary>Seconds from when she lies there until she stirs: so long one may climb on or finish her.</summary>
    internal static double MayActFor => DazedFor - Once(HuntClips.DazedIn) - Once(HuntClips.DazedOut);
    internal static double Once(DragonClip clip) => clip.Loops ? 0 : clip.Seconds;
    /// <summary>And when she has thrown off whoever climbed on, and lies there once more: long enough to come down to her from 250 m, also for whoever opens their glider late (35 s), or first flies the wrong way (58 s with the first one).</summary>
    internal const double AgainFor = 60;
    /// <summary>Seconds she circles at least before that, out of the roll in which she threw them; and after so many she looks for no place any more.</summary>
    internal const double AgainAfter = 1.5, AgainMost = 30;
    /// <summary>The way down to there: seconds, and metres a second. As she fell on the bait.</summary>
    internal const float AgainLeast = 5, AgainLasts = 11, AgainFastest = 48;
    /// <summary>Nobody and none of their mounts stands so near to where she wants to come down, no base is so near to it, and no other trap.</summary>
    internal const float AgainRoom = 10, AgainFromBase = 12, AgainFromTrap = 15;
    /// <summary>On her way there only whoever stands so near is in her way: under her, and not beside her to climb on. And that counts only so many seconds before she is over it: until then they may still go away.</summary>
    internal const float AgainUnder = 5;
    internal const double AgainLooks = 3;
    /// <summary>So often she flies on to another place for that. Whoever is under her after that has read three times where she comes down.</summary>
    internal const int AgainElsewhere = 3;
    /// <summary>And from so far those who had a part in it read what goes on and see the marks: whoever fell off her is up to 300 m over it.</summary>
    internal const float AgainReads = 400;
    /// <summary>So near to the place where the rider sits, along the ground, one can climb on.</summary>
    internal const double ClimbWithin = 4.5;
    /// <summary>Seconds that she waits at most for somebody who has begun to climb on in the last moment.</summary>
    internal const double AwaitsFor = 1;
    /// <summary>From how far from her feet, between the wings, the prompt can be taken: whoever may climb on is always within it.</summary>
    internal const byte OffersWithin = 8;
    /// <summary>And from how far from her head she can be finished.</summary>
    internal const byte FinishWithin = 4;

    // ---- the ground
    /// <summary>So many bites her everyday blows take out of it while all of her health goes, evenly, and so many right at the beginning; whatever she does beyond that only strikes it. That is what there was when she had half as much
    /// health: the fight takes longer, but the clearing doesn't look worse for it.</summary>
    internal const double DigsInAll = 120;
    internal const int DigsAtFirst = 12;

    // ---- she leaves
    internal const double Crouches = 0.9, RisesIn = 3.4;
    /// <summary>Seconds into her rise at which dust, wind and shake of it come. Her clip begins a step of the server later than her way, and in it her feet leave the ground at 0.30 and 0.33 (art/dragon/airfeet.py).</summary>
    internal const double PushesOff = 0.25;
    internal const float RisesHigh = 32, RisesOn = 40, RisesAt = 21;
    /// <summary>It ends when nobody who is on their feet has been so near for so long, and after so long anyway, so that a forgotten one ends: a lone archer in plain gear needs up to 40 minutes for her.</summary>
    internal const double AloneWithin = 90, AloneFor = 180, LongestHunt = 5400;
}

/// <summary>What she can do to a hunter on the ground.</summary>
/// <remarks><see cref="Fire"/> sweeps from her left to her right, <see cref="FireBack"/> the other way. A lash of the tail goes round behind her and ends on the side it is called by; its second one, back the way it came, comes only out of its end.</remarks>
internal enum HuntBlow : byte { None, Bite, WingLeft, WingRight, Fire, FireBack, Drops, Snaps, Lunge, Leap, SwipeLeft, SwipeRight, KickLeft, KickRight, LashLeft, LashRight, LashLeftAgain, LashRightAgain, Spit,
    BiteLeft, BiteRight, ClawLeft, ClawRight,
    /// <summary>Both hands at once; a second time out of that; and the last, after which she is spent.</summary>
    Slam, SlamAgain, SlamLast,
    /// <summary>Fire between her own hands, and then all of her comes down.</summary>
    Belly,
    /// <summary>One of her feet as she walks: nothing she begins (HuntMind.Treads).</summary>
    Treads,
    /// <summary>Gobs up into the air, that come down on everybody.</summary>
    Rains,
    /// <summary>A line of fire straight away from her, whose trench bursts after it.</summary>
    Line,
    /// <summary>Both wings at once from beside her head to behind her; and both down before her: wind for whoever stands there, their weight for whoever is under them.</summary>
    SwipeBoth, Gust,
    /// <summary>Up on her hind legs, and her jaws shut high over her: for whoever flies past.</summary>
    SnapUp,
    /// <summary>What comes out of the air (HuntMind.Air), nothing she begins on her feet: the wind of her wings as she hangs there and the ring of fire round it, all of her, the rocks that flew out of the ground, and her hands as she bursts out of it.</summary>
    Storm, Bombs, Rocks, Climbs,
    /// <summary>All of her on her way through the air: for whoever flies there too.</summary>
    Rams,
    /// <summary>In her rage: the bite at the end of a stalk (HuntMind.Prowls), out of the one half of her step or the other.</summary>
    RageLeft, RageRight,
    /// <summary>Under the net, where her tail can't lash: up as far as the ropes let it, and flat down on whoever is straight behind her.</summary>
    TailSlap,
    /// <summary>Out of the red sky of the last act (HuntMind.Finale).</summary>
    Meteors,
    /// <summary>What the players' own chains do to them: one that bursts and whips back, the links that fly as she tears free, and all of her as she is dragged over them (HuntMind.Chains).</summary>
    Chains }

/// <summary>One of her blows.</summary>
/// <param name="Sign">Seconds in which one can see it coming.</param>
/// <param name="Falls">Seconds in which it does its harm after that. A sweep reaches one place after the other.</param>
/// <param name="After">Seconds until she is ready again.</param>
/// <param name="Takes">Of a hunter's full health, what is gone after it in the best armor (<see cref="HuntHarm"/>): a quick one a fifth, a heavy one a third to a half.</param>
internal sealed record HuntStroke(double Sign, double Falls, double After, double Takes)
{
    private static readonly IReadOnlyDictionary<HuntBlow, HuntStroke> s_all = new Dictionary<HuntBlow, HuntStroke>
    {
        // The quick ones, between the others: one hardly sees them coming, so they are light and take nobody off their feet.
        [HuntBlow.Bite] = Timed(HuntBlow.Bite, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 28 },
        // Neck and shoulders alone, past her own hand; and that hand itself, which rakes in towards her.
        [HuntBlow.BiteLeft] = Timed(HuntBlow.BiteLeft, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 10 },
        [HuntBlow.BiteRight] = Timed(HuntBlow.BiteRight, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 10 },
        [HuntBlow.ClawLeft] = Timed(HuntBlow.ClawLeft, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 10, Rests = 3 },
        [HuntBlow.ClawRight] = Timed(HuntBlow.ClawRight, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 10, Rests = 3 },
        // On whoever is under her neck.
        [HuntBlow.Snaps] = Timed(HuntBlow.Snaps, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 12 },
        [HuntBlow.WingLeft] = Timed(HuntBlow.WingLeft, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 12, Rests = 3 },
        [HuntBlow.WingRight] = Timed(HuntBlow.WingRight, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 12, Rests = 3 },
        // Her answers to whoever is where they think she can't get at them.
        [HuntBlow.SwipeLeft] = Timed(HuntBlow.SwipeLeft, 0.45) with { Throws = HuntThrow.Far, Turns = 15, Rests = 7 },
        [HuntBlow.SwipeRight] = Timed(HuntBlow.SwipeRight, 0.45) with { Throws = HuntThrow.Far, Turns = 15, Rests = 7 },
        [HuntBlow.KickLeft] = Timed(HuntBlow.KickLeft, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 8, Rests = 5 },
        [HuntBlow.KickRight] = Timed(HuntBlow.KickRight, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Turns = 8, Rests = 5 },
        // Her tail lashes through all that is behind her.
        [HuntBlow.LashLeft] = Timed(HuntBlow.LashLeft, 0.4) with { Throws = HuntThrow.Far, Rests = 6 },
        [HuntBlow.LashRight] = Timed(HuntBlow.LashRight, 0.4) with { Throws = HuntThrow.Far, Rests = 6 },
        [HuntBlow.LashLeftAgain] = Timed(HuntBlow.LashLeftAgain, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Rests = 6 },
        [HuntBlow.LashRightAgain] = Timed(HuntBlow.LashRightAgain, HuntNumbers.LightTakes) with { Throws = HuntThrow.Nudges, Rests = 6 },
        // On whoever is under her breast, where nothing else of her gets to: no shield holds that up.
        [HuntBlow.Drops] = Timed(HuntBlow.Drops, 0.42) with { Throws = HuntThrow.Down, Rests = 2.5, Blocks = false },
        // Up to her full height and down with all of her: near her hands it throws, and a wave runs out from there (HuntMind.Rings).
        [HuntBlow.Slam] = Timed(HuntBlow.Slam, 0.45) with { Throws = HuntThrow.Near, Rests = 9, Blocks = false },
        [HuntBlow.SlamAgain] = Timed(HuntBlow.SlamAgain, 0.4) with { Throws = HuntThrow.Near, Rests = 9, Blocks = false },
        [HuntBlow.SlamLast] = Timed(HuntBlow.SlamLast, 0.4) with { Throws = HuntThrow.Near, Rests = 9, Blocks = false },
        // Seen from when the breath comes. What burns under her is a cloud of its own (HuntMind.Clouds); this is her weight, as she comes down on it.
        [HuntBlow.Belly] = new(HuntClips.BellyFalls - 0.05, 0.12, DragonTables.Moment("belly_fire", "canLeave") - HuntClips.BellyFalls - 0.07, 0.35) { Comes = HuntClips.BellyBurns.From, Throws = HuntThrow.Down, Rests = 12, Blocks = false },
        // Her body has to stand still in it until 5.5.
        [HuntBlow.Fire] = Sweeps("sweep_fire"), [HuntBlow.FireBack] = Sweeps("sweep_fire_back"),
        [HuntBlow.Spit] = Timed(HuntBlow.Spit, 0.35) with { Under = HuntNumbers.GobAtLeast, Throws = HuntThrow.Near, Turns = 20, Rests = 3 },
        [HuntBlow.Rains] = Timed(HuntBlow.Rains, HuntLump.Rains.Takes.Near) with { Under = HuntNumbers.RainFalls, Throws = HuntThrow.Near, Rests = 14 },
        [HuntBlow.Line] = Timed(HuntBlow.Line, 0.45) with { Turns = 20, Rests = 10 },
        [HuntBlow.SwipeBoth] = Timed(HuntBlow.SwipeBoth, 0.45) with { Throws = HuntThrow.Far, Rests = 10 },
        // The wind takes less than the wings.
        [HuntBlow.Gust] = Timed(HuntBlow.Gust, 0.35) with { Throws = HuntThrow.Down, Rests = 11, Blocks = false },
        [HuntBlow.SnapUp] = Timed(HuntBlow.SnapUp, 0.4) with { Throws = HuntThrow.Down, Turns = 25, Rests = 8 },
        // She goes from 0.75 on; her jaws shut at 1.22, and that is what one sees of it. From 1.62 on she tears no more at what she holds.
        [HuntBlow.Lunge] = new(0.75, 0.6, 0.27, 0.38) { Comes = 1.17, Throws = HuntThrow.Near, Turns = HuntNumbers.LungeSide, Rests = 4 },
        // From when she is off the ground one sees where she goes; it hurts as her hands come down. One who weighs tons isn't always in the air: about three in a minute at most.
        [HuntBlow.Leap] = Leaps(HuntClips.Leap),
        // It hurts from when her tail falls through a player's height; on the ground it is a moment later (HuntClips.TailFalls).
        [HuntBlow.TailSlap] = Timed(HuntBlow.TailSlap, HuntNumbers.LightTakes) with { Throws = HuntThrow.Shoves, Rests = 3 },
        // What she has stalked somebody for: whoever still stands there is all but dead, however angry she is, and no shield holds that up.
        [HuntBlow.RageLeft] = Timed(HuntBlow.RageLeft, 0.9) with { Told = true, Throws = HuntThrow.Near, Blocks = false },
        [HuntBlow.RageRight] = Timed(HuntBlow.RageRight, 0.9) with { Told = true, Throws = HuntThrow.Near, Blocks = false },
    };
    private static readonly IReadOnlyDictionary<HuntBlow, HuntStroke> s_raging = s_all.Where(s => HuntClips.IsLight(s.Key))
        .Select(s => (s.Key, Value: Timed(s.Key, s.Value.Takes, true) with { Throws = s.Value.Throws, Turns = s.Value.Turns, Rests = s.Value.Rests, Blocks = s.Value.Blocks }))
        .Append((Key: HuntBlow.Leap, Value: Leaps(HuntClips.Pounce))).ToDictionary(s => s.Key, s => s.Value);

    private static HuntStroke Leaps(HuntSpring spring) => new(spring.AllOfHer, 0.1, spring.Over - spring.AllOfHer - 0.1, 0.5) { Comes = spring.LeavesGround, Throws = HuntThrow.Near, Rests = 20, Blocks = false };

    private static HuntStroke Timed(HuntBlow blow, double takes, bool raging = false) => HuntClips.Timing(blow, raging) is var t ? new(t.From, t.To - t.From, Math.Max(t.Leaves - t.To, 0.05), takes) : throw new InvalidOperationException();
    private static HuntStroke Sweeps(string clip) => DragonTables.Of(clip)!.Flame is var (from, to) ? new(from, to - from, 5.5 - to, 0.45) { Rests = 8 } : throw new InvalidOperationException($"{clip} has no flame");

    /// <summary>The second at which one sees it come: with a lunge that is later than it begins to hurt whoever is in her way, with a leap long before.</summary>
    internal double Comes { get; private init; } = Sign;
    internal HuntThrow Throws { get; private init; }
    /// <summary>What she throws is under way for so long at least besides.</summary>
    internal double Under { get; private init; }
    /// <summary>It was seen coming long before: she has stalked somebody for it.</summary>
    internal bool Told { get; private init; }
    /// <summary>So long she stands and one sees and hears it coming before her clip begins: a heavy one is never quicker than <see cref="HuntNumbers.LightUnder"/>.</summary>
    internal double Warns => !Told && Throws > HuntThrow.Nudges && HuntNumbers.LightUnder - Math.Max(Sign, Comes) - Under is var less and > 0.1 ? less : 0;
    /// <summary>Whoever is in the way of a lunge, before her jaws shut: they hardly saw it coming.</summary>
    internal static bool OnlyPushes(HuntBlow blow, Vector3 off, float done) => blow == HuntBlow.Lunge && IsTrampled(off) && !IsBitten(off, Of(blow).Sign + done * Of(blow).Falls);
    /// <summary>So many degrees she turns into it while one sees it coming, to get at whoever it is meant for.</summary>
    internal float Turns { get; private init; }
    /// <summary>Seconds until she does it again: on this side.</summary>
    internal double Rests { get; private init; }
    /// <summary>A shield helps against it.</summary>
    internal bool Blocks { get; private init; } = true;
    internal static bool IsFire(HuntBlow blow) => blow is HuntBlow.Fire or HuntBlow.FireBack or HuntBlow.Line;

    /// <param name="raging">As she gives it in her rage: her light ones come a fifth sooner, and before a leap she crouches a fifth shorter. What is deadly or wide keeps all of its sign.</param>
    internal static HuntStroke Of(HuntBlow blow, bool raging = false) => raging && s_raging.TryGetValue(blow, out var quick) ? quick : s_all[blow];
    /// <summary>She gives it herself, on her feet.</summary>
    internal static bool IsGiven(HuntBlow blow) => blow is not (HuntBlow.None or HuntBlow.Treads or HuntBlow.Storm or HuntBlow.Bombs or HuntBlow.Rocks or HuntBlow.Climbs or HuntBlow.Rams or HuntBlow.Meteors or HuntBlow.Chains);
    internal static bool IsLight(HuntBlow blow) => blow == HuntBlow.Treads || s_all.TryGetValue(blow, out var stroke) && stroke.Throws is HuntThrow.Nudges or HuntThrow.Shoves;
    internal double Lasts => Sign + Falls + After;

    /// <summary>What her body reaches is written here as it was measured in her clips, in the size she was made in. How far the fire flies isn't part of her body.</summary>
    private const float Size = DragonNumbers.MadeAt;
    /// <summary>Degrees to each side of her nose in which she burns whoever stands there, and from where to where: nearer to her the flames go over their heads.</summary>
    internal const float FanWide = 40, FanFrom = 8, FanTo = 31;
    /// <summary>Half as wide as the jet is where it leaves her mouth, and what it gets wider by on each metre; how tall a player is; and so high it runs along the ground once it has met it.</summary>
    internal const float JetFirst = 0.35f, JetWidens = 0.1f, Tall = 1.7f, Runs = 0.3f;

    /// <summary>The wing sweeps low over the ground: from so many degrees off her first nose to straight behind her, from so near to her feet (nearer still behind her hip) out to there; its last metres only slap.</summary>
    private const float SwipeFrom = 45, SwipeIn = 1, SwipeInBehind = 0.4f, SwipeBehind = 120, SwipeOut = 16.5f, SwipeSlaps = 14;
    /// <summary>The quick bite and the claw: degrees off her nose, to the side they are given on, and metres from her feet.</summary>
    private const float BiteFrom = 24, BiteTo = 57, BiteIn = 3.6f, BiteOut = 7.2f, ClawFrom = 42, ClawTo = 80, ClawIn = 3, ClawOut = 6.5f;
    /// <summary>Her weight on what she has burnt: so far around the middle of her breast. And the fire reaches whoever is so near to where it strikes.</summary>
    private const float BellyWide = 4, BellyReaches = 8, BreastAhead = 1.4f;
    /// <summary>The line of fire: from where to where it meets the ground.</summary>
    internal const float LineFrom = 6.4f, LineTo = 45;
    /// <summary>Both wings sweep so far round to each side, so far out.</summary>
    private const float BothFrom = 45, BothTo = 150, BothOut = 18;
    /// <summary>The wind goes so far to each side of her nose and so far out; beside that the wings come down, so far out at their front edge and so far at the other.</summary>
    private const float GustWide = 45, GustOut = 16, GustTo = 105, GustWing = 19, GustBeside = 8.5f;
    /// <summary>The leg rakes out: so far from her feet, between these degrees off her nose.</summary>
    private const float KickIn = 0.8f, KickOut = 4.6f, KickFrom = 78, KickTo = 142;
    /// <summary>The tail, low through the half circle behind her: from so near to so far, and at her flank it ends nearer.</summary>
    private const float LashIn = 0.6f, LashOut = 9.5f, LashOutBeside = 7.5f;
    /// <summary>Where the wing is at a second of its clip: degrees off her first nose, to the side she strikes (measured by the animator, out/dragon/fight2/CLIPS.md).</summary>
    private static readonly (float At, float Degrees)[] s_swipes = [(0.92f, 45), (0.935f, 60), (0.97f, 75), (1.02f, 90), (1.07f, 105), (1.10f, 120), (1.17f, 135), (1.25f, 150), (1.30f, 165), (1.35f, 180)];
    private static readonly (float At, float Degrees)[] s_both = [(1.18f, BothFrom), (1.5f, BothTo)];
    /// <summary>And where the tail is: degrees past straight behind her, to the side it ends on. The first lash comes down 30 degrees before that, the one back 60 before it.</summary>
    private static readonly (float At, float Degrees)[] s_lashes = [(1.25f, -30), (1.42f, 0), (1.47f, 15), (1.50f, 30), (1.55f, 45), (1.60f, 60), (1.65f, 75), (1.70f, 90), (1.77f, 105)],
        s_lashesAgain = [(0.87f, -60), (0.93f, -30), (0.97f, -15), (1.02f, 0), (1.07f, 15), (1.10f, 30), (1.13f, 45), (1.17f, 60), (1.22f, 75), (1.27f, 90), (1.33f, 105)];

    /// <summary>The way her body has to look at a place so that a blow gets there best, in degrees from her nose to it.</summary>
    private static float Best(HuntBlow blow) => blow switch
    {
        HuntBlow.WingLeft or HuntBlow.SwipeLeft => -95,
        HuntBlow.WingRight or HuntBlow.SwipeRight => 95,
        HuntBlow.KickLeft => -110,
        HuntBlow.KickRight => 110,
        HuntBlow.BiteLeft => -40,
        HuntBlow.BiteRight => 40,
        HuntBlow.ClawLeft => -60,
        HuntBlow.ClawRight => 60,
        _ => 0,
    };

    /// <summary>So many degrees she turns into a blow, to the right, so that it gets somebody who is there now. 0: it does from where she stands, or never will.</summary>
    internal static float Turn(HuntBlow blow, Vector3 off)
    {
        var most = Of(blow).Turns;
        if (most <= 0) return 0;
        // Jaws and throat go after them; everything else only as far as it has to.
        var by = HuntWay.Off(Best(blow), Side(off));
        if (blow is HuntBlow.Bite or HuntBlow.Snaps or HuntBlow.SnapUp or HuntBlow.Lunge or HuntBlow.Spit or HuntBlow.Line) return Math.Clamp(by, -most, most);
        if (Reaches(blow, off)) return 0;
        for (var turn = 2f; turn <= most; turn += 2)
            if (Reaches(blow, Turned(off, MathF.CopySign(turn, by)))) return MathF.CopySign(Math.Min(turn + 2, most), by);
        return 0;
    }

    /// <summary>Where a place is in her own axes once she has turned so many degrees to the right.</summary>
    internal static Vector3 Turned(Vector3 off, float turn) => Vector3.Transform(off, HuntWay.Level(-turn));
    /// <summary>Whether a blow gets there, with what she turns into it.</summary>
    /// <summary>For whoever is at her shoulder: she doesn't turn for it, for whoever goes along with her would be past it.</summary>
    internal static bool IsAside(HuntBlow blow) => blow is HuntBlow.BiteLeft or HuntBlow.BiteRight or HuntBlow.ClawLeft or HuntBlow.ClawRight;

    internal static bool Gets(HuntBlow blow, Vector3 off) => Reaches(blow, Turned(off, Turn(blow, off)));

    /// <summary>Whether it gets whoever goes along with her as well as whoever stays where they are: in a swipe her feet take her round with the wing, so what is straight behind her goes out of its way.</summary>
    internal static bool GetsAlong(HuntBlow blow, Vector3 off) => !IsSwipe(blow) || Reaches(blow, Turned(off, IsLeft(blow) ? SwipeGoesRound : -SwipeGoesRound));

    /// <summary>So many degrees to each side of straight ahead her gob goes.</summary>
    internal const float SpitsAside = 12;

    /// <summary>So many degrees she has gone round herself by the time the wing is behind her.</summary>
    private const float SwipeGoesRound = 22;

    /// <summary>Whether a blow can reach a place: where one sees it go, and no farther.</summary>
    /// <param name="off">In her own axes from her feet: X right, Z ahead.</param>
    /// <param name="more">So much further: what she counts as near enough to begin it.</param>
    internal static bool Reaches(HuntBlow blow, Vector3 off, float more = 0)
    {
        // Only what she spits, the wind of her wings and her jaws when she rears get any higher.
        if (off.Y < -HuntNumbers.HighOver || off.Y > blow switch { HuntBlow.Spit or HuntBlow.Rains => HuntNumbers.GobHigh, HuntBlow.Gust or HuntBlow.SnapUp => HuntFlyers.WindHigh, _ => HuntNumbers.HighOver }) return false;
        return blow switch
        {
            HuntBlow.Bite => new Vector2(off.X, off.Z - 8.6f * Size).Length() <= 2.6f * Size + more,
            HuntBlow.WingLeft => -off.X is >= 2 * Size and var left && left <= 19 * Size + more && Math.Abs(off.Z + 0.25f * Size) <= 5 * Size + more,
            HuntBlow.WingRight => off.X is >= 2 * Size and var right && right <= 19 * Size + more && Math.Abs(off.Z + 0.25f * Size) <= 5 * Size + more,
            HuntBlow.SwipeLeft or HuntBlow.SwipeRight => Beside(blow, off) is >= SwipeFrom and <= 180 and var way && Flat(off) >= (way > SwipeBehind ? SwipeInBehind : SwipeIn) - more && Flat(off) <= SwipeOut + more,
            HuntBlow.KickLeft or HuntBlow.KickRight => Beside(blow, off) is >= KickFrom and <= KickTo && Flat(off) >= KickIn - more && Flat(off) <= KickOut + more,
            HuntBlow.LashLeft or HuntBlow.LashRight or HuntBlow.LashLeftAgain or HuntBlow.LashRightAgain => Behind(blow, off) is var past && past >= Lashes(blow)[0].Degrees - 5 && past <= Lashes(blow)[^1].Degrees && Flat(off) >= LashIn - more
                && Flat(off) <= float.Lerp(LashOut, LashOutBeside, Math.Clamp((past - 75) / 30, 0, 1)) + more,
            HuntBlow.BiteLeft or HuntBlow.BiteRight => Beside(blow, off) is >= BiteFrom and <= BiteTo && Flat(off) >= BiteIn - more && Flat(off) <= BiteOut + more,
            HuntBlow.ClawLeft or HuntBlow.ClawRight => Beside(blow, off) is >= ClawFrom and <= ClawTo && Flat(off) >= ClawIn - more && Flat(off) <= ClawOut + more,
            HuntBlow.Slam or HuntBlow.SlamAgain or HuntBlow.SlamLast => new Vector2(off.X, off.Z - HuntNumbers.SlamAhead).Length() <= HuntNumbers.RingTo + more,
            HuntBlow.Belly => new Vector2(off.X, off.Z - FireCloud.Middle).Length() <= BellyReaches + more,
            HuntBlow.Spit => new Vector2(off.X, off.Z).Length() is var there && there >= (off.Y > HuntNumbers.HighOver ? HuntNumbers.GobUpFrom : HuntNumbers.GobFrom) && there <= HuntNumbers.GobTo + more && Math.Abs(Side(off)) <= SpitsAside,
            HuntBlow.Rains => Flat(off) is >= 4 and var out_ && out_ <= HuntNumbers.GobTo + more,
            HuntBlow.Line => off.Z >= LineFrom - more && off.Z <= LineTo + more && Math.Abs(off.X) <= JetFirst + JetWidens * off.Z,
            HuntBlow.SwipeBoth => Math.Abs(Side(off)) is >= BothFrom and <= BothTo && Flat(off) >= SwipeIn - more && Flat(off) <= BothOut + more,
            HuntBlow.Gust => IsInTheWind(off) ? Flat(off) >= 2 && Flat(off) <= GustOut + more : Math.Abs(Side(off)) is <= GustTo and var aside && Flat(off) >= SwipeIn - more && Flat(off) <= float.Lerp(GustWing, GustBeside, Math.Clamp((aside - 60) / 30, 0, 1)) + more,
            HuntBlow.SnapUp => new Vector3(off.X, off.Y + HuntFlyers.Middle - HuntFlyers.JawsUp, off.Z - HuntFlyers.JawsAhead).Length() <= HuntFlyers.Jaws + more,
            HuntBlow.Drops => Math.Abs(off.X) <= 2 * Size + more && off.Z >= -1.6f * Size - more && off.Z <= 4.2f * Size + more,
            HuntBlow.Snaps => Math.Abs(off.X) <= 1.9f * Size + more && off.Z >= 3.2f * Size - more && off.Z <= 6 * Size + more,
            HuntBlow.Fire or HuntBlow.FireBack => new Vector2(off.X, off.Z).Length() is >= FanFrom and var far && far <= FanTo + more && Math.Abs(Side(off)) <= FanWide,
            // Right before her she runs them down.
            HuntBlow.Lunge => Math.Abs(off.X) <= 1.4f && off.Z is >= 3.5f and <= 9.6f || off.Z >= HuntNumbers.LungeJaws + HuntNumbers.LungeGoes * HuntNumbers.LungeLeast - HuntNumbers.LungeBeside - more && off.Z <= HuntNumbers.LungeJaws + HuntNumbers.LungeGoes * HuntNumbers.LungeMost + HuntNumbers.LungeBeside + more && Math.Abs(Side(off)) <= HuntNumbers.LungeSide,
            HuntBlow.Leap => new Vector2(off.X, off.Z - HuntNumbers.ShockAhead).Length() <= HuntNumbers.ShockWide + more,
            HuntBlow.TailSlap => Math.Abs(off.X) <= HuntClips.TailLies.Aside + more && -off.Z >= HuntClips.TailLies.From - more && -off.Z <= HuntClips.TailLies.To + more,
            HuntBlow.RageLeft or HuntBlow.RageRight => FromJaws(off, HuntRage.JawsFrom, HuntRage.JawsTo) <= HuntRage.Wide + more || IsRunOver(off, HuntRage.JawsFrom),
            _ => false,
        };
    }

    /// <summary>Metres along the ground to the line her jaws tear along, from so far ahead of her to there.</summary>
    internal static float FromJaws(Vector3 off, float from, float to) => new Vector2(off.X, off.Z - Math.Clamp(off.Z, from, to)).Length();
    private static bool IsRunOver(Vector3 off, float jaws) => Math.Abs(off.X) <= HuntRage.Under && off.Z >= HuntRage.UnderFrom && off.Z <= jaws;
    internal static bool IsRage(HuntBlow blow) => blow is HuntBlow.RageLeft or HuntBlow.RageRight;
    private static bool IsInTheWind(Vector3 off) => Math.Abs(Side(off)) <= GustWide;
    private static float Flat(Vector3 off) => new Vector2(off.X, off.Z).Length();
    /// <summary>Degrees from her nose to a place, counted to the side a blow is given on: -180 to 180.</summary>
    private static float Beside(HuntBlow blow, Vector3 off) => IsLeft(blow) ? -Side(off) : Side(off);
    private static bool IsLeft(HuntBlow blow) => blow is HuntBlow.BiteLeft or HuntBlow.ClawLeft or HuntBlow.SwipeLeft or HuntBlow.KickLeft or HuntBlow.LashLeft or HuntBlow.LashRightAgain;
    /// <summary>Degrees from straight behind her to a place, counted to the side a lash ends on.</summary>
    private static float Behind(HuntBlow blow, Vector3 off) => Beside(blow, off) is var way && way >= 0 ? 180 - way : -180 - way;
    internal static bool IsLash(HuntBlow blow) => blow is HuntBlow.LashLeft or HuntBlow.LashRight or HuntBlow.LashLeftAgain or HuntBlow.LashRightAgain;
    private static (float At, float Degrees)[] Lashes(HuntBlow blow) => blow is HuntBlow.LashLeft or HuntBlow.LashRight ? s_lashes : s_lashesAgain;
    /// <summary>The second lash that comes out of the end of this one.</summary>
    internal static HuntBlow Again(HuntBlow blow) => blow switch { HuntBlow.LashLeft => HuntBlow.LashLeftAgain, HuntBlow.LashRight => HuntBlow.LashRightAgain, _ => HuntBlow.None };
    internal static bool IsSlam(HuntBlow blow) => blow is HuntBlow.Slam or HuntBlow.SlamAgain or HuntBlow.SlamLast;
    /// <summary>What only comes out of another one.</summary>
    internal static bool Follows(HuntBlow blow) => blow is HuntBlow.LashLeftAgain or HuntBlow.LashRightAgain or HuntBlow.SlamAgain or HuntBlow.SlamLast || IsRage(blow) || !IsGiven(blow);
    /// <summary>So near to where both hands come down.</summary>
    private static bool IsSlammed(Vector3 off) => new Vector2(Math.Max(Math.Abs(off.X) - HuntNumbers.SlamHands, 0), off.Z - HuntNumbers.SlamAhead).Length() <= HuntNumbers.SlamWide;
    internal static bool IsSwipe(HuntBlow blow) => blow is HuntBlow.SwipeLeft or HuntBlow.SwipeRight;

    /// <summary>The way somebody flies whom it hits there, in her own axes: along with what hit them, and away from her.</summary>
    internal static Vector3 Thrown(HuntBlow blow, Vector3 off)
    {
        var flat = new Vector3(off.X, 0, off.Z);
        var away = flat.Length() < 0.3f ? -Vector3.UnitZ : Vector3.Normalize(flat);
        var way = blow switch
        {
            // The wing comes from ahead and goes back, the tail from her left to her right.
            HuntBlow.SwipeLeft => new Vector3(-1, 0, -0.45f) + 0.5f * away,
            HuntBlow.SwipeRight => new Vector3(1, 0, -0.45f) + 0.5f * away,
            HuntBlow.SwipeBoth => new Vector3(off.X < 0 ? -1 : 1, 0, -0.45f) + 0.5f * away,
            HuntBlow.KickLeft => new Vector3(-0.5f, 0, -1) + 0.4f * away,
            HuntBlow.KickRight => new Vector3(0.5f, 0, -1) + 0.4f * away,
            // The way the tail goes at that place, and outwards.
            HuntBlow.LashLeft or HuntBlow.LashRight or HuntBlow.LashLeftAgain or HuntBlow.LashRightAgain => (IsLeft(blow) ? -1 : 1) * new Vector3(-away.Z, 0, away.X) * 0.8f + away,
            // From under it, to the side they are on.
            HuntBlow.TailSlap => new Vector3(off.X < 0 ? -1 : 1, 0, -0.3f),
            HuntBlow.Lunge => Vector3.UnitZ + 0.5f * away,
            HuntBlow.Slam or HuntBlow.SlamAgain or HuntBlow.SlamLast => new Vector3(off.X, 0, off.Z - HuntNumbers.SlamAhead) * 0.5f + away,
            HuntBlow.Leap => new Vector3(off.X, 0, off.Z - HuntNumbers.ShockAhead),
            _ => away,
        };
        return way.Length() < 0.1f ? away : Vector3.Normalize(way);
    }

    /// <summary>Where one sees and feels a blow, for the show: the middle of the ground that <see cref="Reaches"/> means, the way it sweeps over it, and how far it goes from there. In her own axes from her feet.</summary>
    internal static (DragonDoes What, Vector3 At, Vector3 Way, float Reach) Seen(HuntBlow blow) => blow switch
    {
        HuntBlow.Bite => (DragonDoes.Bite, new(0, 0, 8.6f * Size), Vector3.UnitZ, 2.5f * Size),
        HuntBlow.Snaps => (DragonDoes.Snap, new(0, 0, 4.6f * Size), Vector3.UnitX, 2 * Size),
        HuntBlow.WingLeft => (DragonDoes.WingLeft, new(-10.5f * Size, 0, -0.25f * Size), -Vector3.UnitX, 8.5f * Size),
        HuntBlow.WingRight => (DragonDoes.WingRight, new(10.5f * Size, 0, -0.25f * Size), Vector3.UnitX, 8.5f * Size),
        HuntBlow.LashLeft or HuntBlow.LashRightAgain => (DragonDoes.Lash, new(0, 0, -5), -Vector3.UnitX, LashOut),
        HuntBlow.LashRight or HuntBlow.LashLeftAgain => (DragonDoes.Lash, new(0, 0, -5), Vector3.UnitX, LashOut),
        HuntBlow.TailSlap => (DragonDoes.Tail, new(0, 0, -(HuntClips.TailLies.From + HuntClips.TailLies.To) / 2), -Vector3.UnitZ, (HuntClips.TailLies.To - HuntClips.TailLies.From) / 2),
        HuntBlow.Drops => (DragonDoes.Drop, new(0, 0, 1.8f * Size), Vector3.Zero, 2.5f * Size),
        HuntBlow.Fire or HuntBlow.FireBack => (DragonDoes.Breath, default, Vector3.UnitZ, FanTo),
        HuntBlow.Lunge => (DragonDoes.Lunge, new(0, 0, HuntNumbers.LungeJaws), Vector3.UnitZ, 2.5f * Size),
        HuntBlow.Leap => (DragonDoes.Leap, default, Vector3.Zero, HuntNumbers.ShockWide),
        // From beside her nose to behind her tail.
        HuntBlow.SwipeLeft => (DragonDoes.Swipe, new(-6.5f, 0, -1), s_backLeft, SwipeSlaps),
        HuntBlow.SwipeRight => (DragonDoes.Swipe, new(6.5f, 0, -1), s_backRight, SwipeSlaps),
        HuntBlow.KickLeft => (DragonDoes.Kick, new(-1.9f, 0, -2.2f), s_backLeft, 3),
        HuntBlow.KickRight => (DragonDoes.Kick, new(1.9f, 0, -2.2f), s_backRight, 3),
        HuntBlow.BiteLeft => (DragonDoes.Bite, new(-3.6f, 0, 4.2f), Vector3.Normalize(new(-0.64f, 0, 0.77f)), 2.5f * Size),
        HuntBlow.BiteRight => (DragonDoes.Bite, new(3.6f, 0, 4.2f), Vector3.Normalize(new(0.64f, 0, 0.77f)), 2.5f * Size),
        // The hand comes down out there and rakes in.
        HuntBlow.ClawLeft => (DragonDoes.Claw, new(-4.1f, 0, 4), Vector3.Normalize(new(0.8f, 0, -0.6f)), 2),
        HuntBlow.ClawRight => (DragonDoes.Claw, new(4.1f, 0, 3.7f), Vector3.Normalize(new(-0.8f, 0, -0.6f)), 2),
        HuntBlow.Slam or HuntBlow.SlamAgain or HuntBlow.SlamLast => (DragonDoes.Slam, new(0, 0, HuntNumbers.SlamAhead), Vector3.Zero, HuntNumbers.SlamHands + HuntNumbers.SlamWide),
        HuntBlow.Belly => (DragonDoes.Belly, new(0, 0, FireCloud.Middle), Vector3.Zero, FireCloud.Full),
        HuntBlow.Spit => (DragonDoes.Spit, default, Vector3.UnitZ, HuntNumbers.GobWide),
        // Up it goes: the gobs say themselves where they come down.
        HuntBlow.Rains => (DragonDoes.Spit, default, Vector3.UnitZ, HuntNumbers.GobWide),
        HuntBlow.Line => (DragonDoes.Breath, default, Vector3.UnitZ, LineTo),
        // Each of them is shown as the wing it is (HuntMind.Shows).
        HuntBlow.SwipeBoth => (DragonDoes.Swipe, new(0, 0, -1), -Vector3.UnitZ, SwipeSlaps),
        HuntBlow.Gust => (DragonDoes.Gust, new(0, 0, 6), Vector3.UnitZ, 12),
        HuntBlow.SnapUp => (DragonDoes.Snap, new(0, 0, HuntFlyers.JawsAhead), Vector3.UnitZ, HuntFlyers.Jaws),
        HuntBlow.Rams => (DragonDoes.Swipe, default, Vector3.UnitZ, HuntFlyers.WingOut),
        // From her feet as her jaws shut.
        HuntBlow.RageLeft or HuntBlow.RageRight => (DragonDoes.RageBite, new(0, 0, HuntRage.Middle - HuntRage.Goes), Vector3.UnitZ, HuntRage.Wide),
        HuntBlow.Treads => (DragonDoes.Steps, default, Vector3.Zero, HuntNumbers.TreadWide),
        HuntBlow.Storm => (DragonDoes.Gust, default, Vector3.Zero, HuntNumbers.StormWide),
        HuntBlow.Bombs => (DragonDoes.Bomb, default, Vector3.Zero, HuntNumbers.DiveWide),
        HuntBlow.Rocks => (DragonDoes.Rock, default, Vector3.Zero, HuntLump.Rock.Wide),
        HuntBlow.Climbs => (DragonDoes.Climbs, default, Vector3.Zero, HuntNumbers.OutWide),
        HuntBlow.Meteors => (DragonDoes.Meteor, default, Vector3.Zero, HuntFinale.Rim),
        HuntBlow.Chains => (DragonDoes.Whips, default, Vector3.UnitZ, ChainNumbers.WhipLong),
        _ => throw new ArgumentOutOfRangeException(nameof(blow), blow, "no blow"),
    };

    private static readonly Vector3 s_backLeft = Vector3.Normalize(new(-0.4f, 0, -0.92f)), s_backRight = Vector3.Normalize(new(0.4f, 0, -0.92f));

    /// <summary>Degrees from her nose to a place, to the right.</summary>
    internal static float Side(Vector3 off) => MathF.Atan2(off.X, off.Z) * 180 / MathF.PI;

    /// <summary>Whether it is there now: a sweep goes from her left to her right.</summary>
    /// <param name="done">How much of <see cref="Falls"/> is over, 0 to 1.</param>
    internal static bool Hits(HuntBlow blow, Vector3 off, float done)
    {
        if (IsFire(blow)) return IsIn(Jet(blow, done), off, blow == HuntBlow.Line ? LineTo : FanTo);
        if (blow == HuntBlow.Lunge) return Math.Abs(off.Y) <= 3 && (IsTrampled(off) || IsBitten(off, Of(blow).Sign + done * Of(blow).Falls));
        // Her feet have carried her on, and all places are as seen from there.
        if (IsRage(blow)) return Math.Abs(off.Y) <= 3 && (FromJaws(off, HuntRage.JawsFrom - HuntRage.Goes, HuntRage.JawsTo - HuntRage.Goes) <= HuntRage.Wide || IsRunOver(off, HuntRage.JawsFrom - HuntRage.Goes));
        // All of her at once; what runs out over the ground from there and what burns there goes its own way.
        if (IsSlam(blow)) return Math.Abs(off.Y) <= 4 && IsSlammed(off);
        if (blow == HuntBlow.Belly) return Math.Abs(off.Y) <= 4 && new Vector2(off.X, off.Z - BreastAhead).Length() <= BellyWide;
        // The gob does its harm where it comes down.
        if (blow is HuntBlow.Spit or HuntBlow.Rains || !Reaches(blow, off)) return false;
        // Her body goes round with it, and it is reckoned from how she looked before.
        if (IsSwipe(blow)) return Math.Abs(HuntWay.Off(Swept(blow, done), Beside(blow, off))) <= 26;
        if (blow == HuntBlow.SwipeBoth) return Math.Abs(Math.Abs(Side(off)) - Swept(blow, done)) <= 26;
        // The wind goes before them; the wings come down at the end of it.
        if (blow == HuntBlow.Gust) return IsInTheWind(off) || done >= 0.95f;
        if (IsLash(blow)) return Math.Abs(Behind(blow, off) - Swept(blow, done)) <= 24;
        if (blow == HuntBlow.Snaps) return Math.Abs(off.X - (2 * done - 1) * 1.7f * Size) <= 0.7f * Size;
        return true;
    }

    /// <summary>It gets there though they stand higher than she does: a jet runs along the ground, and her weight comes down on it.</summary>
    internal static bool IsHigh(HuntBlow blow, Vector3 off)
    {
        if (!IsFire(blow)) return blow == HuntBlow.Lunge ? off.Y <= 3 : !IsSlam(blow) && blow != HuntBlow.Belly || Hits(blow, off, 0);
        var there = Turned(off, Turn(blow, off));
        for (var done = 0f; done <= 1; done += 1 / 24f)
            if (Hits(blow, there, done)) return true;
        return false;
    }

    /// <summary>It gets so high that it meets somebody who flies there: most of them go low over the ground.</summary>
    internal static bool IsUpTo(HuntBlow blow, Vector3 off) => IsFire(blow) ? IsHigh(blow, off) : off.Y <= blow switch
    {
        HuntBlow.SnapUp => HuntFlyers.WindHigh,
        // Beside the wind her wings lie down on the ground.
        HuntBlow.Gust => IsInTheWind(off) ? HuntFlyers.WindHigh : 4,
        // She comes down from up there herself.
        HuntBlow.Leap or HuntBlow.Bite or HuntBlow.Lunge or HuntBlow.SwipeBoth or HuntBlow.Drops or HuntBlow.Belly => 4,
        _ when IsSlam(blow) => 4,
        HuntBlow.Spit or HuntBlow.Rains => HuntNumbers.GobHigh,
        _ => 3,
    };

    /// <summary>In her own axes from the middle of her, as she flies.</summary>
    internal static bool IsRammed(Vector3 off) => Math.Abs(off.X) <= HuntFlyers.WingOut && Math.Abs(off.Z) <= HuntFlyers.WingLong && Math.Abs(off.Y) <= HuntFlyers.WingHigh
        || Math.Abs(off.X) <= HuntFlyers.TrunkWide && off.Z >= -HuntFlyers.TrunkBehind && off.Z <= HuntFlyers.TrunkAhead && Math.Abs(off.Y) <= HuntFlyers.TrunkHigh;

    // In a lunge her feet carry her on, and all places are as seen from where they are now.
    private static bool IsTrampled(Vector3 off) => Math.Abs(off.X) <= 2.2f * Size && off.Z is >= 0 and <= 5.5f * Size;
    private static bool IsBitten(Vector3 off, double at) => at is >= 1.08 and <= 1.32 && new Vector2(off.X, off.Z - HuntNumbers.LungeJaws).Length() <= 2.5f * Size;

    /// <summary>The degrees it has come round to.</summary>
    private static float Swept(HuntBlow blow, float done)
    {
        var (a, b, share) = DragonTables.Between(IsLash(blow) ? Lashes(blow) : blow == HuntBlow.SwipeBoth ? s_both : s_swipes, static w => w.At, Of(blow).Sign + done * Of(blow).Falls);
        return float.Lerp(a.Degrees, b.Degrees, share);
    }

    /// <summary>What it does to the body of somebody there.</summary>
    internal static HuntThrow ThrowAt(HuntBlow blow, Vector3 off) => (IsSwipe(blow) || blow == HuntBlow.SwipeBoth) && Flat(off) > SwipeSlaps || blow == HuntBlow.Gust && IsInTheWind(off) ? HuntThrow.Near : Of(blow).Throws;

    /// <summary>What of a blow's harm there is at that place: at its middle all of it.</summary>
    internal static double Part(HuntBlow blow, Vector3 off) => blow switch
    {
        HuntBlow.Leap => new Vector2(off.X, off.Z - HuntNumbers.ShockAhead).Length() <= HuntNumbers.ShockHard ? 1 : 0.6,
        HuntBlow.Lunge => IsTrampled(off) ? 0.6 : 1,
        HuntBlow.SwipeLeft or HuntBlow.SwipeRight or HuntBlow.SwipeBoth => Flat(off) > SwipeSlaps ? 0.6 : 1,
        HuntBlow.Gust => IsInTheWind(off) ? 0.35 : 1,
        // Between her jaws; or only torn at by them, or run over by what comes after them.
        HuntBlow.RageLeft or HuntBlow.RageRight => FromJaws(off, HuntRage.JawsFrom - HuntRage.Goes, HuntRage.JawsTo - HuntRage.Goes) <= HuntRage.Full ? 1 : HuntRage.Torn,
        _ => 1,
    };

    /// <summary>Where the jet is now: what her clip shows, metres and degrees from her feet.</summary>
    internal static DragonJet Jet(HuntBlow blow, float done) => JetAt(blow, Of(blow).Sign + done * Of(blow).Falls);

    /// <param name="at">Seconds of her clip; before the first and after the last of it as then.</param>
    internal static DragonJet JetAt(HuntBlow blow, double at) => JetAt(HuntClips.Of(blow), at);

    /// <summary>The same for what she spits: where her jaws are in that clip.</summary>
    internal static DragonJet JetAt(DragonClip clip, double at)
    {
        var (a, b, share) = DragonTables.Between(DragonTables.Of(clip.Name)!.Jet, static j => j.At, at);
        return new((float)at, Vector3.Lerp(a.From, b.From, share), float.Lerp(a.Right, b.Right, share), float.Lerp(a.Up, b.Up, share));
    }

    /// <summary>Metres from her feet to where the line of fire meets the ground at a second of its clip.</summary>
    internal static float MeetsAt(double at)
    {
        var (a, b, share) = DragonTables.Between(DragonTables.Of(HuntClips.Of(HuntBlow.Line).Name)!.Meets, static m => m.At, at);
        return float.Lerp(a.Ahead, b.Ahead, share);
    }

    /// <summary>Whether somebody stands in the jet: it comes down from her mouth, and from where it meets the ground on it runs along it.</summary>
    /// <param name="most">It hurts so far from her feet.</param>
    internal static bool IsIn(in DragonJet jet, Vector3 off, float most = FanTo)
    {
        var (sin, cos) = MathF.SinCos(jet.Right * MathF.PI / 180);
        var (x, z) = (off.X - jet.From.X, off.Z - jet.From.Z);
        var along = x * sin + z * cos;
        if (along < 0 || new Vector2(off.X, off.Z).Length() > most) return false;
        var wide = JetFirst + JetWidens * along;
        if (Math.Abs(x * cos - z * sin) > wide) return false;
        var high = MathF.Max(jet.From.Y + along * MathF.Tan(jet.Up * MathF.PI / 180), MathF.Min(off.Y, 0) + Runs);
        return high - wide <= off.Y + Tall && high + wide >= off.Y;
    }
}
