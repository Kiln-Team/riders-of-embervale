// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What is decided about tamed dragons, each to be changed alone. The first three are the owner's to decide.</summary>
internal static class OwnRules
{
    /// <summary>So many dragons a player can have.</summary>
    internal const int PerPlayer = 1;
    /// <summary>Off: no blow reaches a tamed one.</summary>
    internal const bool CanDie = false;
    /// <summary>Times what <see cref="OwnNumbers.Burns"/> says of her fire.</summary>
    internal const double Fire = 1;
    /// <summary>So many tamed ones are out on a server at the same time.</summary>
    internal const int MostOut = 4;
}

/// <summary>Whom her fire meets.</summary>
internal enum OwnFoeKind { Ordinary, Strong, Boss }

/// <summary>Every number of a tamed dragon in one place. First tries, to be changed after the owner has flown her. Metres, seconds, degrees, shares from 0 to 1.</summary>
internal static class OwnNumbers
{
    /// <summary>What is measured on her body is written in the metres of the size she is modelled in.</summary>
    private const float Made = DragonNumbers.MadeAt;

    // ---- speed along her way
    /// <summary>What a glide settles at; what her wings make of it with forward held; with Sprint and forward; and the most in a dive.</summary>
    internal const double Glides = DragonFlight.Cruise, Works = 35, Boosts = 56, Fastest = 73;
    /// <summary>The share of what she has over <see cref="Glides"/> that the air takes each second, and how soon a slow one gathers speed again.</summary>
    internal const double Drag = 0.1, Gathers = 0.3;
    /// <summary>What a fall straight down adds, and a climb straight up costs, in m/s²; from the second number on the air holds a dive back, and at <see cref="Fastest"/> in full.</summary>
    internal const double Falls = 13, HeldFrom = 58;
    /// <summary>With open wings a fall adds only this share of it; it grows to all of it in about so many seconds after she has tipped over. So a dive builds up. A climb always costs all of it.</summary>
    internal const double FallsOpen = 0.72, ShutsIn = 0.8;
    /// <summary>How hard her wings push, in m/s², and how soon they stop as she gets to the speed they make; the first for forward alone, the second for the boost.</summary>
    internal const double Push = 6, BoostPush = 16, PushEases = 1.2;
    /// <summary>
    /// With forward held she strokes as long as that gains her something: while she is slower than the first number under the speed her wings make, until only the second is missing, or while her way goes up by
    /// more degrees than the third, until by less than the fourth.
    /// </summary>
    internal const double StrivesFrom = 3, StrivesUntil = 0.8, StrivesUp = 5, StrivesUpUntil = 3;
    /// <summary>Once she has it: so many strokes and then her wings held out for so many seconds, in turn; and what her speed swells by between the two, m/s, in about so many seconds.</summary>
    internal const double StrokesInTurn = 2, RestsLeast = 3, RestsMost = 4, Swells = 1, SwellsIn = 0.5;
    /// <summary>Leaning more than this her wings stay still for as long as she keeps her speed, and for so many seconds after it: from one side to the other as well.</summary>
    internal const double BanksFrom = 40, BanksFor = 0.8;
    /// <summary>What a climb of 45 degrees takes off the speed her wings make, for forward alone and for the boost.</summary>
    internal const double ClimbCosts = 5, BoostClimbCosts = 3.5;
    /// <summary>What the tightest turn and the hardest pull-out cost, m/s².</summary>
    internal const double TurnCosts = 1.5, PullCosts = 3;
    /// <summary>Seconds in which her wings take hold and let go, and in which a push comes on.</summary>
    internal const double PowerEase = 0.4, PushEase = 0.15;
    /// <summary>
    /// A boost begins with one stroke, worth so many m/s, as her wings press; the next one not sooner than after the second number. A boost that only stopped for less than the last one goes on.
    /// </summary>
    internal const double Stroke = 7, StrokeWait = 2.2, BoostPauses = 0.5;
    /// <summary>Faster than the boost makes her, out of a dive, it holds the speed for a while (as <see cref="Wings.BoostHolds"/>).</summary>
    internal const double BoostHolds = 5, BoostSlows = 0.08, BoostFades = 61, BoostEnds = 66;
    /// <summary>Back alone: down to this. Sprint and back: to a stand in the air.</summary>
    internal const double Slowest = 15, Brake = 11, BrakeEase = 0.9, StandBrake = 17, StandEase = 1.5;
    /// <summary>So slow she stands in the air, and her clip for it begins.</summary>
    internal const double Stands = 14;
    /// <summary>What she sinks when she is too slow to be carried, metres a second at a stand.</summary>
    internal const double Sinks = 6;

    // ---- up and down
    /// <summary>The steepest way up her speed carries by itself. At the pace of a glide she loses a metre on 28.</summary>
    internal static readonly (double Speed, double Degrees)[] Carries = [(0, -16), (15, -9), (22, -4), (Glides, -2), (30, 9), (Works, 26), (Boosts, 60), (Fastest, DragonFlight.Steepest)];
    /// <summary>And what her wings can fly, with forward alone and with the boost.</summary>
    internal const double WorksUp = 35, BoostsUp = 55;
    /// <summary>Degrees a second her way goes up or down at most, by speed: 5 to 6 g from 46 m/s on. How hard it goes after the look, and how long that takes to build up.</summary>
    internal static readonly (double Speed, double Rate)[] Noses = [(0, 85), (Glides, 78), (Works, 68), (46, 60), (60, 50), (Fastest, 44)];
    internal const double NoseFollows = 4.5, NoseEase = 0.12;
    /// <summary>With nobody on her: her feet keep so far from the ground by themselves, and she looks at it so many seconds ahead. Under a rider she goes where they steer.</summary>
    internal const double KeepsOver = 9, LooksAhead = 2;
    /// <summary>That look begins so many metres over her: a hillside before her may be higher than she is.</summary>
    internal const double LooksFrom = 40;

    // ---- turning: after the view, and with a side key held
    internal static readonly (double Speed, double Rate)[] Turns = [(0, 90), (15, 85), (Glides, 74), (Works, 64), (46, 52), (Boosts, 46), (Fastest, 36)];
    internal static readonly (double Speed, double Rate)[] TightTurns = [(0, 112), (15, 106), (Glides, 92), (Works, 80), (46, 65), (Boosts, 57), (Fastest, 44)];
    internal const double TurnFollows = 4.5, TurnEase = 0.2;
    /// <summary>Seconds ahead she sees where her turn will end: she leans out of it in time, and doesn't swing past.</summary>
    internal const double TurnLeads = 0.17;

    // ---- a beat of her wings: Jump
    /// <summary>What the first one is worth, and each further one while the key is held; and how softly her body answers it: with the key held softer, so that one goes over into the next and she rises all the time. When her wings press, and how long from one to the next, comes with her
    /// clip (<see cref="OwnClipSet"/>).</summary>
    internal const double BeatMetres = 20, HeldMetres = 28, BeatEase = 0.3, HeldEase = 0.55;

    // ---- a roll
    /// <summary>Not slower, and not so soon after the last one; and how far she jinks to that side.</summary>
    internal const double RollFrom = 20, RollWait = 0.8, RollAside = 10;

    // ---- what she touches: she goes where her rider steers, and only what is really there changes anything
    /// <summary>Metres a second straight into it: from the first on she is thrown off it and one feels it; slower she only brushes along, which is felt a little from the last number on. From the second on it is as hard as it gets.</summary>
    internal const double StrikesFrom = 13, StrikesFull = 38, BrushesFrom = 3;
    /// <summary>How fast she bounces off, for each m/s she had into it, at most, and in about how many seconds that is over.</summary>
    internal const double Bounces = 0.22, BouncesMost = 7, BounceEase = 0.35;
    /// <summary>What the hardest blow takes of the speed she has left along it.</summary>
    internal const double StrikeTakes = 0.35;
    /// <summary>So long after a touch she still goes along what she touched, no more than the second number steeper into it: a slope is one line then, and no stairs.</summary>
    internal const double TouchFor = 0.25, TouchPresses = 1;
    /// <summary>And then she is let go of it: by so many degrees more in each second, over so many seconds. Off a blow she comes down again without a second one.</summary>
    internal const double TouchLets = 40, TouchEases = 1;
    /// <summary>Degrees a second she still turns into a wall she goes along.</summary>
    internal const double WallTurns = 6;
    /// <summary>Slower than this at a rock face for so many seconds, with wings that do nothing, she hangs there: she strikes herself off it with so many m/s, for so long.</summary>
    internal const double HangsUnder = 8, HangsFor = 0.35, PartsWith = 6, PartsPushes = 0.7;
    /// <summary>As slow as that on ground she could stand on, for so many seconds, and no landing came of it: she beats herself up again.</summary>
    internal const double CrawlsFor = 3;
    /// <summary>Then she goes down so many degrees until she is this fast; her rider's keys count again after so many seconds, and their look once it goes so many degrees elsewhere.</summary>
    internal const double PartsDown = 30, PartsUntil = 20, PartsFor = 1.2, PartsHears = 12;
    /// <summary>Degrees a blow throws her nose up for each m/s, and at most.</summary>
    internal const double Reels = 0.8, ReelsMost = 24;
    /// <summary>Pressed onto the ground by her rider she scrapes along it, and that costs so many m/s².</summary>
    internal const double Scrapes = 6;

    // ---- how she lies in the air
    /// <summary>Degrees her nose goes up while she brakes.</summary>
    internal const double BrakeNose = 16;
    /// <summary>And while she stands in the air: the clips for it are made for a body that is held like that.</summary>
    internal const float StandsNose = 40;
    /// <summary>Her nose goes ahead of her way by what that changes in so many seconds: she lifts it first, and then all her weight follows.</summary>
    internal const double NoseLeads = 0.2;
    /// <summary>Degrees her nose goes up for each g her wings hold, for each m/s a beat lifts her (at most the third number), down as a boost throws her ahead, and up before a beat, as she lifts her breast for it.</summary>
    internal const double NoseHolds = 2.5, NoseLifts = 0.6, NoseLiftsMost = 7, NoseSurges = 9, NoseBeats = 7.5;
    /// <summary>How quickly she rolls into a turn and lifts her nose (a spring), and degrees a second at most.</summary>
    internal const float LeansQuick = 4.7f, NoseQuick = 9, RollsMost = 100, NosesMost = 150;
    /// <summary>And at most in the first seconds under a new rider.</summary>
    internal const float RollsFirst = 70, RollsFirstFor = 2.5f;
    /// <summary>
    /// And how fast she gathers that, in degrees a second in a second. The first version was too heavy and hard to steer; the one after it (6.5, 220, 700) banked too quickly
    /// for something so big. So her weight comes round slowly, 0.95 s from level into a turn and 1.3 s from one side to the other (it was .9 and 1.4, then .7 and .8), while her head and wings lead
    /// it and her way turns as tightly as before.
    /// </summary>
    internal const float RollGathers = 300, NoseGathers = 1200;
    /// <summary>The same for how she lies along her way: at once in the air, softly on what she touches.</summary>
    internal const float UpQuick = 16, UpTouches = 5;
    /// <summary>Her way is to go down by this for so long: then she draws her wings in and dives, until it is to go down by less than the last. Her wings answer the look, as her nose does; her way follows both.</summary>
    internal const double DivesAt = 32, DivesAfter = 0.05, DivesUntil = 18;
    /// <summary>So steep, for so long, and so much air below: then she shuts her wings altogether.</summary>
    internal const double PlungesAt = 55, PlungesAfter = 1, PlungesOver = 60;
    /// <summary>Her way goes up by this: then she beats hard.</summary>
    internal const double ClimbsAt = 10;

    // ---- what it costs: the pegasus' bar at the server's setting, in the measure of a dragon
    /// <summary>Forward alone, a second of it.</summary>
    internal const double Easy = 0.1;
    /// <summary>
    /// She goes four times as far in everything a pegasus does, so by its prices one climb emptied the bar. A metre up costs her next to nothing on top of the time it takes, and one down gives her
    /// less; a dive counts later and longer. Fifteen seconds straight up with Sprint are a fifth of the bar, a boost on the level lasts a minute and a half; with a key held all the time she
    /// tires in the end, and a glide or a dive now and then keeps her up for ever. What the air takes off her grows with her pace: its price is such that the boost costs at 56 m/s what it did at 46.
    /// A roll and a stand in the air cost what they cost the pegasus.
    /// </summary>
    internal static AirToll TollOf(FlightStamina wanted) => TollOf(AirToll.Of(Air, wanted));
    /// <summary>How the pegasus flies, where she does as it does: her owner looks and rests the same way on both.</summary>
    internal static Wings Air => Mounts.Winged.Air!.Wings;
    private static AirToll TollOf(AirToll horse) => horse with
    {
        Power = 0.45 * horse.Power, Work = 0.03 * horse.Work, Air = 0.165 * horse.Air, Beat = 0.5 * horse.Beat, Metre = 0.22 * horse.Metre, Deep = 1.75 * horse.Deep, Whole = Math.Min(2 * horse.Whole, 100),
    };
    /// <summary>A dive gives nothing at the first speed and all of it from the second on; and what a metre of a long one still gives fades over so many more.</summary>
    internal const double RestsFrom = 28, RestsAt = 44, RestsLonger = 50;

    /// <summary>Water bears her once it is so many metres over her feet, which hang under her belly; it takes this share of a blow. It is looked for where the bed is no deeper than that below her.</summary>
    internal const double BellyOver = 3.2 * Made, WaterSoftens = 0.5, DeepestWater = 45;

    // ---- the clips for a rider's hand (OwnClipSet)
    /// <summary>What the graph's numbers count there: "turn" is 1 at so many degrees of bank, "climb" at so many degrees of her way; and while she stands, at so many metres a second up.</summary>
    internal const double RideClimbAt1 = 40, RideRiseAt1 = 6;
    /// <summary>Seconds in which the numbers go over from the measure of a wild one's clips to that.</summary>
    internal const double ScalesIn = 0.3;
    /// <summary>Seconds until her wings are open again, half shut and shut; and as long as that they are as good as open when she begins to draw them in.</summary>
    internal const double UnfoldOpens = 0.5, BurstOpens = 0.7, TuckedFrom = 0.25;
    /// <summary>Seconds her wings stay shut after a plunge as long as she still dives: a look up goes from one to the other in less. And g that her opened wings hold, down to which they stay bent.</summary>
    internal const double ShutLasts = 0.5, Loaded = 2;
    /// <summary>Seconds from one leap into a hard turn to the next.</summary>
    internal const double WhipWait = 1.4;
    /// <summary>Degrees she has to come round for one: a smaller turn is over before she is in it.</summary>
    internal const double WhipsOver = 40;

    // ---- her fire
    /// <summary>Seconds of fire in a full bar; and with less than this left of it, the least she can fire, she holds none back.</summary>
    internal const double FireLasts = 12, FireNeeds = 1.2 / FireLasts;
    /// <summary>
    /// What a rider holds back (<see cref="OwnCharge"/>), from <see cref="DragonCharge.Ready"/> to <see cref="DragonCharge.Full"/>: metres it reaches from her mouth, and how many times hotter it is
    /// in the end. 80 m was too short. Holding right click charges it, holding left click as well fires it,
    /// and letting go fires nothing.
    /// </summary>
    internal const double ReachLeast = 160, ReachMost = 220, HotMost = 2;
    /// <summary>The jet comes this fast, metres a second: as far as it can get, it is there three quarters of a second after the first flame. The game's own flames take a quarter of a second to the end of
    /// a jet of any length: so that one sees it fly there, every screen lets it grow as fast as this (<see cref="DragonBreaths"/>).</summary>
    internal const double JetSpeed = 300;
    /// <summary>The second of the clip burn_breath_in at which she holds her breath back: jaws open, throat and breast full, her neck drawn up. She comes to it slowly, and out of it the fire goes on
    /// (art/dragon/game.py, HELD).</summary>
    internal const double HeldAt = 17 / 60.0;
    /// <summary>So the first flame comes so many seconds after they press the other key. And so long she burns at least, when her breath is over at once.</summary>
    internal const double DrawsFor = 0.35 - HeldAt, BurnsLeast = 0.5;
    /// <summary>Seconds a fire lasts at the least, from the key on, however soon they let go of it again.</summary>
    internal const double FireLeast = DrawsFor + BurnsLeast;
    /// <summary>The clip out of the pose she held it back in has 5.7 seconds of breath (art/dragon/game.py, held()). Whoever keeps both keys down burns longer: after so many seconds the one that goes round and round
    /// follows at the end of a beat, and the longest beat is 2.6 seconds.</summary>
    internal const double BreathesAnew = 3.1;
    /// <summary>Seconds after the last flame until another key moves her wings again: her jaws shut first.</summary>
    internal const double ShutsJaws = 0.45;
    /// <summary>Degrees her neck turns to each side, down and up from her own way ahead.</summary>
    internal const double NeckSide = 70, NeckDown = 65, NeckUp = 15;
    /// <summary>How quickly it goes there, and degrees a second at most. It used to turn too quickly after the mouse; now there is a smooth curve into that turn.
    /// So it sets off gently, swings, and comes to rest gently (<see cref="OwnNeck"/>): 30 degrees are half done after .4 s and done after 1.1 s. The version they flew had 120 degrees a second within two pictures.</summary>
    internal const float NeckQuick = 7, NeckFastest = 80;
    /// <summary>Whoever they follow runs, and her neck goes along with them: so many degrees a second more in each second, and so many times as quickly less. A throw of the mouse is over before that has begun.</summary>
    internal const float NeckGathers = 120, NeckLetsBy = 4;
    /// <summary>What lies still goes by under her as she flies, and her neck stays on it without being late: degrees a second at most, and how many more in each second.</summary>
    internal const float NeckCarried = 120, NeckCarries = 250;
    /// <summary>The same quickness for her head as it goes along with their look as she stands. On the ground it was right, in the air still too quick.</summary>
    internal const double HeadQuick = 5;
    /// <summary>In the air she turns with all of herself after their look, up to 64 degrees a second, and her head only goes a little ahead of that: so many degrees into the tightest turn, and calmer still.
    /// Before, it was thrown up to 60 degrees aside at 125 a second by every move of the mouse, looked past what they looked at, and swung back.</summary>
    internal const double HeadInto = 22, HeadSwings = 4;
    /// <summary>What the clips of a turn turn her head by themselves, at all of "turn", in degrees of the head's own number. Measured: 40.5 degrees into the turn, in ride_glide and ride_beat with a rider on her (39.8 in ride_drive, 38.3 in ride_race),
    /// and 4 more or less within a loop. Of the 70 degrees the head's number stands for, her head turns 58 and her eyes do the rest: so 40.5 x 70 / 58 of it take the clips' turn off.
    /// It comes as quickly as her wings do. With less, some of that is left in her head.</summary>
    internal const double ClipsBend = 48.9;
    /// <summary>Seconds over which it is seen how fast their look goes on by itself.</summary>
    internal const double AimAlong = 0.1;
    /// <summary>Degrees a second she turns after a look that goes past her neck, and degrees of her way she comes level by in a second while her rider aims.</summary>
    internal const double AimTurns = 45, AimLevels = 14;
    /// <summary>Metres a creature may be beside the middle of the picture and is still what they aim at, and so much more for each metre it is away.</summary>
    internal const double AimWide = 2, AimWider = 0.02;
    /// <summary>And so many once they have it in the mark, or what she flies in so many seconds: at 35 m/s a look that is a seventh of a second old is five metres behind, with the boost it is eight.</summary>
    internal const double AimHolds = 5, AimHoldsFor = 1 / 7.0;
    /// <summary>Seconds back at the most that their look begins where she was then: a slower connection than that is left with the rest.</summary>
    internal const double AimLate = 0.3;
    /// <summary>How that is found out (<see cref="OwnDelay"/>): asked for every so many seconds, the least of so many answers counts (Kiln measures every 10 s: two measurements at least), and while they aim
    /// it changes by so much in a second: at 35 m/s the line then moves no faster than 3.5 m/s.</summary>
    internal const double LateAsks = 1, LateGoes = 0.1;
    internal const int LateTold = 12;
    /// <summary>Metres before her mouth, along their look: ground or a wall that is nearer is aimed at as if it were so far.</summary>
    internal const float AimNearest = 4;
    /// <summary>Seconds the view stays with the fire after the key is let go, and in which her way goes by the look again.</summary>
    internal const double AimLingers = 0.45, AimLetsGo = 0.7;
    /// <summary>On her feet: she steps round when what they look at is so much of the way beyond her neck, some four degrees; and the degrees she asks her feet for, which is one step on the spot.</summary>
    internal const double AimSteps = 0.2;
    internal const float AimStep = 36;
    /// <summary>Degrees a second her head is turned at most to make up for the bend she walks in.</summary>
    internal const double AimBends = 60;
    /// <summary>While they aim she sees to the ground by herself, but not from so high over her where something is over her: in a cave.</summary>
    internal const double AimLooksFrom = 3;
    /// <summary>How far to each side of its middle it burns, at her mouth and from so many metres on; and how thick those are whom it meets.</summary>
    internal const double JetWideFirst = 1.2, JetWide = DragonNumbers.StripWide, JetWidens = 80, FoeWide = 0.6, FoeHigh = 1;
    /// <summary>Of their full health in each second in the jet, before armour. Ordinary ones burn up in a second and a half, strong ones in five, and a boss only feels it.</summary>
    internal static double Burns(OwnFoeKind kind) => OwnRules.Fire * kind switch { OwnFoeKind.Boss => 0.01, OwnFoeKind.Strong => 0.22, _ => 0.75 };
    /// <summary>What burning grass does of that.</summary>
    internal const double GrassTakes = 0.3;
    /// <summary>Seconds from one bite of the fire to the next.</summary>
    internal const double Bites = 0.25;
    /// <summary>One piece of burning ground: how far it burns, how far to the next, and how many burn at the same time at most.</summary>
    internal const double PatchWide = 4.2, PatchEvery = 7.5;
    internal const int MostPatches = 14;
    /// <summary>Whoever is so far from where the jet can come is not even asked for.</summary>
    internal const double FoesWithin = ReachMost + 15;
    /// <summary>Seconds one look at whether something stands in between is good for, and how many there are in a step.</summary>
    internal const double ClearFor = 0.5;
    internal const int LooksPerStep = 4;
    /// <summary>Where the jet meets the ground it splashes this far to all sides, and burns nobody who is further above or below.</summary>
    internal const double SplashHigh = 3;
    /// <summary>And whoever stands so near to where it comes down is in it, above or below too, if nothing is between them and that place: under an edge the fire breaks over, say.</summary>
    internal const double SplashWide = 5;
    /// <summary>Metres the jet and its splash may pass further from whom her rider has in the mark: nearly right below her is steeper than her neck goes, and in a pass their look is a moment old.</summary>
    internal const double MarkedMore = 2.5;
    /// <summary>Metres before that place, and over it, from where it splashes.</summary>
    internal const float SplashBack = 0.7f, SplashUp = 1.5f;

    // ---- the trees she brings down (OwnTrees)
    /// <summary>Slower than this she only leans against one; and her wings fell none below the second, as she turns about on the spot, but for when she comes down with them. Metres a second.</summary>
    internal const double FellsFrom = 3, WingsFellFrom = 8;
    /// <summary>Her body from the point she turns about, tail to nose, and how thick it is; her wings as far as their arms reach, which is half of them, for the skin outside gives way.</summary>
    internal static readonly Vector3 FellsTail = new Vector3(0, 0.8f, -7) * Made, FellsNose = new Vector3(0, 0, 8) * Made;
    internal const float FellsBody = 2.4f * Made, FellsWing = 12.7f * Made, FellsArm = 1.2f * Made;
    /// <summary>Seconds before she is there one is felled: the game takes some steps for it, and one that still stands throws her off. And the metres from one look along that way to the next.</summary>
    internal const double FellsAhead = 0.25;
    internal const float FellsEvery = 1.2f;
    /// <summary>Metres of air under her feet from which on there is nothing for her to fly into.</summary>
    internal const float TreesBelow = 45;
    /// <summary>She strikes none nearer to its foot than so many metres. Its flames have their middle at most so high, and are as large as they are made on one of the last height.</summary>
    internal const float TreeStruck = 1.2f, TreeBurnsAt = 5, TreeBurnsHigh = 10;
    /// <summary>One that has caught fire falls after so many seconds, each after its own; and so many burn at the same time at most.
    /// So often is it looked at what stands in the jet, in seconds: it is as wide as she sweeps it in that time.</summary>
    internal const double TreeFallsFirst = 0.35, TreeFallsLast = 1.3, TreesLooked = 0.05;
    internal const int TreesBurn = 240;
    /// <summary>So many fall at once at most, and in a second: a long fire over a dense wood sets light to more than that, and those that are left over fall one after the other in the seconds after it.
    /// One that has had no turn for so long stands.</summary>
    internal const double TreesAtOnce = 4, TreesASecond = 14, TreeLate = 20;
    /// <summary>In one step of the server no more than so many fall, for each takes it about a millisecond, and nobody asks about more than the second, whosever dragons they are.</summary>
    internal const int TreesAStep = 2, TreesAsked = 10;
    /// <summary>Seconds in which nobody asks about the same one again.</summary>
    internal const double TreeDone = 8;
    /// <summary>
    /// And nobody asks about one before it has been known for so many seconds and steps. The game makes a tree in one step and fills in what it is in the next; Kiln 33.31 reads what isn't there yet, and
    /// the server ends. A look begins <see cref="TreesSoon"/> before she is there and takes up to 3.7 s: so she notices nothing of it.
    /// </summary>
    internal const double TreeKnown = 0.5;
    internal const int TreeKnownSteps = 10;
    /// <summary>What she flew into has its foot in the look no farther than so many metres from where it stands, or it is another one.</summary>
    internal const double TreeMet = 4;
    /// <summary>Metres round its foot in which the land has to be free for it.</summary>
    internal const float TreeStands = 0.5f;
    /// <summary>Which trees stand about is known for so far to each side, and up and down; it is looked at again after so many seconds, or for where she will be in so many, and is good for no longer than the last number.
    /// A look took 3.7 s in a wood with 12,000 things in it, and 1 s the second time.</summary>
    internal const float TreesWide = 300, TreesHigh = 200;
    internal const double TreesRenew = 20, TreesSoon = 5, TreesGood = 45;

    // ---- what her fire breaks and digs (OwnDigs)
    /// <summary>Metres from one blast to the next along the jet's way over the ground, and the least from one the same breath has made.</summary>
    internal const double BlastEvery = 1.8, BlastApart = 1.4;
    /// <summary>A gap the jet leaves from one step to the next is filled up to so far, over ground that lies no further than so much from the line across it; a wider gap is a jump.</summary>
    internal const double BlastFills = 10, BlastDrops = 4;
    /// <summary>
    /// A blast's radius, and the height of its middle over the ground: from the first number to the second, by the place; and how far it sits to the side of the jet's way. The game takes the whole
    /// ball, so the middle is over the ground: a trench 1.5 to 2 m deep and some 4.5 m wide.
    /// </summary>
    internal const float BlastSmall = 2.2f, BlastBig = 2.5f, BlastLow = 0.45f, BlastHigh = 0.75f, BlastAside = 0.3f;
    /// <summary>No place goes deeper under where it was than this; a blast that would take less than the second number off it is left out.</summary>
    internal const double DigsAtMost = 4, DigsAtLeast = 0.4;
    /// <summary>A wall this far under where the ground was is the side of a trench, and dug like ground.</summary>
    internal const double BelowGround = 0.4;
    /// <summary>Into something that stands: so many blasts one behind the other, the first so far in, so far apart, and so many seconds from one to the next.</summary>
    internal const int BlastsInto = 3;
    internal const double IntoFirst = 0.6, IntoApart = 1.2, IntoEvery = 0.1;
    /// <summary>So close beside a hole that has been broken, nothing is broken in again.</summary>
    internal const float HoleWide = 1.8f;
    /// <summary>The most blasts in one step of the server, of all tamed dragons together and of one (Kiln starts 8 for a mod in a step, and others have their use for them).</summary>
    internal const int BlastsPerStep = 4, BlastsPerDragon = 2;
    /// <summary>A blast that can't come within so many seconds is left out.</summary>
    internal const double BlastLate = 0.35;
    /// <summary>
    /// Standing or walking she digs nothing nearer than so many metres to her middle: her front feet are 4.7 m from it, and a bite reaches 2.9 m from where the jet comes down. And as she walks, nor where she
    /// would come to a stand if they let go now.
    /// </summary>
    internal const float KeepsRound = 7.6f, StopsWithin = 7;
    /// <summary>Metres from her middle to her mouth, along the ground.</summary>
    internal const float UnderHerNeck = 5.5f;
    /// <summary>After so long without the jet on anything, its way begins anew; and after so long, it is a new breath.</summary>
    internal const double WayBreaks = 0.3, BreathEnds = 1.5;
    /// <summary>
    /// What stands where her fire comes down is looked at in circles of so many metres, good for so many seconds (<see cref="OwnAbout"/>). A blast asks for what stands so far round it at the most: its
    /// own radius and the length of a trunk.
    /// </summary>
    internal const double AboutRound = 60, AboutKept = 3, AboutAsks = BlastBig + 3;
    /// <summary>The most things in one step (Kiln minds 20,000), and the most of the time of that step: 2 ms at sixty steps a second.</summary>
    internal const int AboutAStep = 4000;
    internal const double AboutBite = 0.12;
    /// <summary>Seconds a look takes as long as none has been through; how many earlier than needed the next one begins; and how many metres before the fire its circle lies at the most.</summary>
    internal const double AboutTakes = 0.4, AboutEarly = 0.25, AboutAhead = 36;
    /// <summary>Metres a second her fire goes over the land at the most, by her flight and her neck together; and the seconds over which its speed is evened out.</summary>
    internal const double AboutFastest = 150, AboutEvens = 0.12;
    /// <summary>The blow on what stands there, of wood, stone and metal damage each: furniture and fences break, a chest or a well does not.</summary>
    internal const float PropsTake = 100;
    /// <summary>So many squares of ground, and so many holes, are remembered.</summary>
    internal const int SquaresKept = 4096, HolesKept = 128;

    // ---- how a ride begins and ends
    /// <summary>She comes so high over the player who asked for her.</summary>
    internal const double ComesAt = 70;
    /// <summary>Seconds a body may take, a seat, and how long she flies before anybody is put on her: only then the seat finds her flight.</summary>
    internal const double ComesMost = 20, BoardsMost = 8, FliesFirst = 0.5;
    /// <summary>Seconds she flies off when her rider has let go, and how steeply.</summary>
    internal const double LeavesFor = 9, LeavesUp = 25;
    /// <summary>Seconds in which she goes over from how she was to how her rider has her.</summary>
    internal const float TakesOver = 1.2f;
    /// <summary>She is told to fly and doesn't come so far in so many seconds: something is in her way, and she goes up over it.</summary>
    internal const double StuckFor = 0.5, StuckShare = 0.35, FreesFor = 1.6;

    // ---- she is called
    /// <summary>From so far away and so high, where they aren't looking; and the circle she flies round them while she looks for a place.</summary>
    internal const double CallsFrom = 80, CallsHigh = 70;
    internal const float CircleHigh = 50, CircleWide = 66;
    /// <summary>How far from them she comes down: never on top of them, and where they still see her.</summary>
    internal static readonly float[] LandsOff = [16, 22, 28, 34, 40];
    /// <summary>Metres between two places she looks at.</summary>
    internal const float PlacesApart = 7;
    /// <summary>Seconds she circles where there is no room, and looks again, or as soon as they have gone so many metres.</summary>
    internal const double CirclesFor = 60, LooksAgain = 4, LooksAfter = 6;
    /// <summary>With a roof or rock nearer than this over somebody's head she doesn't come.</summary>
    internal const float SkyOver = 25;
    /// <summary>Called, she comes nearer only from farther away than this.</summary>
    internal const double ComesFrom = 24;
    /// <summary>As near they can get on from the stable window: as far as the prompt on her reaches.</summary>
    internal const double GetsOnFrom = HuntNumbers.OffersWithin;
    /// <summary>They are so far away for so many seconds, or gone: then she flies home.</summary>
    internal const double AloneFrom = 80, AloneFor = 5;

    // ---- how big she is
    /// <summary>What the server's settings take, in percent of the size she is made in.</summary>
    internal const int SizeLeast = 60, SizeMost = 120;

    // ---- a place to land
    /// <summary>The ground may be so uneven so far around her feet.</summary>
    internal static readonly (float Off, float High)[] Even = [(4 * Made, 0.7f * Made), (9 * Made, 1.5f * Made)];
    /// <summary>In the mountains nothing is as even as that. She looks for the best first, and with every look in vain she takes a rougher place, up to twice as rough: a slope of some 20 degrees.</summary>
    internal static float Rough(int inVain) => 1 + Math.Min(inVain, 2) / 2f;
    /// <summary>With a rider it is asked otherwise: she leans with a slope (<see cref="LeansMost"/>), so only what is left then counts. Under her feet, up under the ends of her, and down there. On the real land of the
    /// game some 15 places of 100 pass this, and 3 pass the other (measured on 24 December).</summary>
    internal const float RiddenFeet = 0.7f * Made, RiddenOver = 1.5f * Made, RiddenUnder = 4.5f * Made;
    /// <summary>So many times as much of it is no matter, and with each look in vain a little more; and what each such time counts against so many m/s² of pull.</summary>
    internal const float RiddenRough = 1.5f, RiddenRougher = 0.25f, RiddenPoor = 2;
    /// <summary>So many places are enough to choose the nearest from, and so close to each other they are looked at.</summary>
    internal const int RiddenPlaces = 10;
    internal const float RiddenApart = 7;
    /// <summary>What would be seen to go through her where she sets down: under her feet and belly what is higher than a step, and under her wings what reaches up to them. So far off, and so high.</summary>
    internal static readonly (float Off, float High)[] Free = [(5 * Made, 1.6f * Made), (7 * Made, 4 * Made)];
    /// <summary>With a rider: round her feet only so far, whichever way she looks; her trunk is looked at for the way she will look.</summary>
    internal const float RiddenFree = 3.4f * Made;
    /// <summary>And no more air than this under her feet on the way there.</summary>
    internal const float RiddenKeeps = 2.5f;
    /// <summary>A trunk no thicker than this is a young tree: she goes through it, but for where her body is solid (<see cref="SolidWide"/>).</summary>
    internal const float Thin = 0.4f;
    /// <summary>What the game stops in the air is one rod in the middle of her (LiveDragons): so far to each side with a little room, and from so far to so far over her feet.</summary>
    internal const float SolidWide = 2.4f * Made, SolidFrom = 3.6f * Made, SolidTo = 8 * Made;
    /// <summary>On her way there: her trunk to each side, her length each way from her middle, and how high over her feet her wings begin and end.</summary>
    internal const float TrunkWide = 3.4f * Made, TrunkLong = 7 * Made, WingsBrush = 5.5f * Made, WingsFrom = 4 * Made, WingsTo = 10 * Made;
    /// <summary>To each side of her way down, and the metres before it that she comes in on, a little steeper than her clip.</summary>
    internal const float WingsWide = 9 * Made, ComesIn = 60, ComesDown = 0.35f;
    /// <summary>With a rider only so much of that is looked at beforehand: the way she really flies is looked at once it is known (<see cref="OwnFeet.TryLand"/>).</summary>
    internal const float RiddenComesIn = 12;
    /// <summary>With a rider: so high over the place where her clip begins she may come in to sink straight down. The lowest that is free wins: she doesn't climb over a wood to land beside it.</summary>
    internal static readonly float[] RiddenSinksFrom = [0, 4, 9, 14, 20];
    /// <summary>So many looks at the land in a step: a server has some for all mods together.</summary>
    internal const int RoomLooks = 24;
    /// <summary>And with a rider, who flies past what she hasn't seen in time: these are read out of the loaded land and take nothing from what the server has for all.</summary>
    internal const int RiddenLooks = 120;
    /// <summary>What her way down may ask of her at first, metres a second in a second, and what more after each second without a better moment; and how fast it may be.</summary>
    internal const float NearPulls = 9, NearPullsMore = 1, NearFastest = 38;
    /// <summary>Straight down into a clearing: from so high over the place where her clip begins at most and at least, so far over all that stands about there, and how fast.</summary>
    internal const float SinksFrom = 20, SinksLeast = 8, SinksOver = 2, SinksAt = 5;
    /// <summary>With a rider: what a second more on the way there counts against so many m/s² of pull; how hard she is caught on her way straight down, m/s²; and how fast she goes on and down where that begins.</summary>
    internal const float RiddenHurries = 12, RiddenSinks = 14, StraightAt = 4, StraightFalls = 6;
    /// <summary>With a rider: so many steps she looks on for a way in at an angle once she could come straight down.</summary>
    internal const int RoomMore = 3;
    /// <summary>And how hard she comes down to a place ahead of her, m/s²: that is how far ahead she looks for one.</summary>
    internal const float RiddenPulls = 14;
    /// <summary>Seconds after her feet touch until she stands with her wings shut: no joint is more than 10 degrees off then.</summary>
    internal const double SettlesIn = 2;
    /// <summary>With somebody on her back who wants to get off: her hands are down, and her breast sinks.</summary>
    internal const double RiddenSettlesIn = 1.6;
    /// <summary>So long she waits to hear what stands about there before that counts as looking.</summary>
    internal const double KnowsWithin = 5;
    /// <summary>Seconds she looks for a place while she glides low over the land, and over how much air she begins to look: from higher up she comes down first.</summary>
    internal const double LandsMost = 15, LandsBelow = 160;
    /// <summary>In so many looks in a row there was even ground only where the Shroud kills: she doesn't go there.</summary>
    internal const int DeadlyLooks = 2;
    /// <summary>And no nearer to such Shroud than that, metres.</summary>
    internal const float KeepsOff = 7;
    /// <summary>A place she had to turn away from for it is none any more, nor any other so near to it.</summary>
    internal const float SpoiltWide = 25;
    /// <summary>So many seconds ahead of her she looks for it on her way to a place.</summary>
    internal const float LooksOn = 2;
    /// <summary>How high over the ground she asks for deadly Shroud: she keeps over it on her way down as over a lake.</summary>
    internal static readonly float[] DeadlyOver = [2, 12, 24, 40, 60, 85];
    /// <summary>Seconds a way that she has found is good for: it goes by.</summary>
    internal const double WayLasts = 1.5;
    /// <summary>And after so many without setting out for it she looks for another one meanwhile.</summary>
    internal const double LooksOnAfter = 0.3;
    /// <summary>How she goes down by herself, with her rider: so steeply, with her wings half shut; so much slower the nearer she is to the height at which she looks about; from where she brakes, and to what.</summary>
    internal const double DownSteep = 48, DownEases = 1.8, LooksLow = 35, BrakesFrom = 140, LooksFast = 27;

    // ---- down without a key for it, as the pegasus: her rider flies her there
    /// <summary>No faster than this and no steeper; so near to the ground, by metres and by seconds; and for so long, before she takes it for a landing.</summary>
    internal const double FlownFast = 44, FlownSteep = 45, FlownBelow = 26, FlownWithin = 3.5, FlownFor = 0.25;
    /// <summary>On a hillside before her the ground is looked for from so much higher than she is: the place is some 85 m ahead at her pace, and she lands on slopes of up to some 17 degrees.</summary>
    internal const float UphillFrom = 22;
    /// <summary>Degrees they ask her down, or nothing at all and she is as low as the second.</summary>
    internal const double FlownDown = 4, FlownLow = 8;
    /// <summary>
    /// Whoever holds forward flies on, however low: that is the best of flying. Only a look that clearly goes at the ground, by so many degrees, is a landing then, and only when she is so near to it.
    /// </summary>
    internal const double DrivenDown = 15, DrivenBelow = 12;
    /// <summary>And until then she keeps off the land by herself: so many metres over it, looked after from the last height on. Below the second she is there, as one that lies on the ground is. She goes up along it no steeper than a look up would take her.</summary>
    internal const double SkimsOver = 4, SkimsThere = 6, SkimsBelow = 40;
    /// <summary>Where the land falls away she has to be flown down so much steeper than that: it is looked at so many seconds ahead.</summary>
    internal const float FlownAlong = 1.5f;
    /// <summary>Seconds after her fire, and after they flew on, in which she doesn't.</summary>
    internal const double FlownAfterFire = 1.5, FlownAgain = 3;
    /// <summary>After she struck a slope and threw herself off it only so long, when her rider still pushes down; and as long as they do she goes on looking for a place, though she skips over the land or away
    /// from it.</summary>
    internal const double FlownStruck = 0.4, FlownKeeps = 2.5;
    /// <summary>They look up again by so many degrees, for so long: it was none.</summary>
    internal const double PullsUp = 8, PullsFor = 0.5;
    /// <summary>On the ground, and after so many seconds no place there: they read that, and not again for a while.</summary>
    internal const double FlownLooks = 4.5, SaysNoAgain = 20;
    /// <summary>So low over the ground she is down there: skipping over stones and roots is no flying on.</summary>
    internal const double FlownThere = 3;
    /// <summary>Down there and pushed down by her rider for so many seconds without a good place she takes the best there is: a slope, and branches in her wings, but never a trunk or a rock in her body.</summary>
    internal const double FlownSqueezes = 1;
    /// <summary>And after so many any at all, the least bad: ground so many times as uneven as she likes it, and only so much of the room under her feet and belly.</summary>
    internal const double FlownTakesAny = 3;
    internal const float AnyRough = 4, AnyFree = 0.6f;
    /// <summary>Lower than this they read which key lands her.</summary>
    internal const double HintBelow = 45;

    // ---- on her feet
    /// <summary>Degrees off until she turns on the spot, by a step or by several.</summary>
    internal const float StepsFrom = 20, TurnsFrom = 75;
    /// <summary>With somebody on her back her clips play so many times faster: a walk (2.1 m/s), with Sprint held (3.2 m/s), and round on the spot (36 degrees a second).</summary>
    internal const float RiddenWalks = 1.6f, RiddenHurry = 2.4f, RiddenTurns = 1.8f;
    /// <summary>And then she turns on the spot first for whatever is farther round than this; walks on out of it as soon as it is nearer than the second; and stops walking for what is farther than the last.</summary>
    internal const float RiddenTurnsFrom = 50, RiddenGoesFrom = 35, RiddenTurnsBack = 110;
    /// <summary>Seconds from one look whether she can walk on out of a turn to the next.</summary>
    internal const double RiddenLooksEvery = 0.15;
    /// <summary>They hold W and she has found no way for so long: they read it, and not again for a while.</summary>
    internal const double NoWayFor = 0.6, NoWayAgain = 10;
    /// <summary>Her feet follow the ground at this rate a second, looking as far ahead as she would lag behind it.</summary>
    internal const float FeetFollow = 8;
    /// <summary>So steep a slope she lands on, leaning with it; and as she walks she leans with it up to the second, and how soon.</summary>
    internal const float LeansMost = 18, LeansFar = 32, LeansIn = 0.8f;
    /// <summary>In a walk she looks so far ahead of her, and rock or a wall is what is in the way so high over the ground.</summary>
    internal const float WalksLook = 16 * Made, WalksOver = 4 * Made;
    /// <summary>In the way of a walk: a step higher than this, and a slope steeper than the second (35 degrees) over so many strides.</summary>
    internal const float WalksHigh = 1.2f * Made, WalksSteep = 0.7f;
    internal const int WalksStrides = 8;
    /// <summary>The land itself is no steeper than this (42 degrees) where she walks, whichever way she goes there; looked at so far to each side of her.</summary>
    internal const float WalksSteepest = 0.9f, WalksWide = 3 * Made;
    /// <summary>So many degrees beside the way her rider looks she goes round something, the least of them that will do; and she turns no farther away from it than the second.</summary>
    internal static readonly float[] WalksRound = [15, 30, 45, 60, 74];
    internal const float WalksBeside = 74;
    /// <summary>Before she has set out: farther round than this it is a turn on the spot first, and that takes her eight seconds.</summary>
    internal const float WalksFrom = 60;
    /// <summary>Seconds from one look at her way to the next; and so many steps on the spot in a row she looks for one.</summary>
    internal const double WalksLooks = 0.4;
    internal const int WalksTries = 5;
    /// <summary>Metres she has walked until she looks again at what stands about there, and how far round that is.</summary>
    internal const float WalksAbout = 20, WalksRoundabout = 48;
    /// <summary>Her head turns to where her rider looks: so many degrees at most, so much of that in a second, and no more once they look farther round than the last.</summary>
    internal const float HeadTurns = 58, HeadFrom = 130;
    /// <summary>Seconds she stands until she looks like waiting.</summary>
    internal const double WaitsAfter = 3;
    /// <summary>Whoever may get on is so near: she lies down for them. And gets up again once they are farther away than the second.</summary>
    internal const double LiesFor = 10, RisesFrom = 16;
    /// <summary>Seconds she lies there until her rider's clip of lying down is over too. Who gets off does so before that, and straight out of it: one more pose in between would hold up the way down
    /// (<see cref="RiderPose.SwitchSeconds"/>).</summary>
    internal const double LiesFrom = 0.5;
    /// <summary>From this second of getting up on her rider goes with it: after the climb onto her that is when its clip is over, and the one that follows is made for it.</summary>
    internal const double GetsUpFrom = ClimbsOnWay.ClipLasts - ClimbsOnWay.SitsAt;
    /// <summary>She turns to look after them when they are so far to the side, and not right beside her.</summary>
    internal const float LooksAfterFrom = 60;
    /// <summary>Straight up out of a clearing: so far on, and so high.</summary>
    internal const float SteepOn = 14, SteepHigh = 34;
    /// <summary>With somebody on her back, who doesn't want to wait: her own clips for it, made for exactly these numbers. Seconds, metres on and up, and metres a second ahead at the end.</summary>
    internal const double RiddenRisesIn = 2.6;
    internal const float RiddenRisesOn = 34, RiddenRisesHigh = 27, RiddenRisesAt = 22, RiddenSteepHigh = 28;
    /// <summary>Her nose follows that curve softly for so many seconds: at once it would go at its fastest from one step to the next, and she trembled.</summary>
    internal const float RiddenRiseEases = 0.3f;
}
