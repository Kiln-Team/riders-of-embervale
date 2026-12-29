// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a rider does on a wild dragon: each with the key that does the same once she is tamed. Only for a roll one press of the side is enough here.</summary>
internal enum RideKey : byte
{
    None, RollLeft, RollRight,
    /// <summary>A sudden stop: sprint and back.</summary>
    Rein,
    /// <summary>A boost: sprint and forward.</summary>
    Spur,
    /// <summary>Jump.</summary>
    Beat,
    /// <summary>Interact, and it stays down.</summary>
    Hold,
}

/// <summary>How hard it is made for one rider.</summary>
/// <param name="Windows">Times the seconds there are to press a key.</param>
/// <param name="Keys">Times the right keys it takes.</param>
/// <param name="SlipGives">What she gets back when the rider slips, in keys.</param>
/// <param name="Chain">So many figures at most run into each other towards the end; 1: none does.</param>
internal readonly record struct DragonRideEase(double Windows, double Keys, int Grips, double SlipGives, int Chain)
{
    /// <param name="longer">The rider's own setting: more time for each key. It is allowed everywhere, and it is meant for hands that can't be quick: so it takes away what only quick ones can do.</param>
    internal static DragonRideEase Of(WildDifficulty hard, bool longer)
    {
        DragonRideEase ease = hard switch { WildDifficulty.Easy => new(1.45, 0.65, 4, 0.5, 1), WildDifficulty.Hard => new(0.85, 1.15, 3, 1, 3), _ => new(1, 1, 3, 1, 3) };
        return longer ? ease with { Windows = ease.Windows * DragonRideNumbers.Longer, Grips = 4, SlipGives = 0.5, Chain = 1 } : ease;
    }
}

/// <summary>One way onto her back: hopped on in the air, or climbed on when she lay dazed on the ground. The ride is the same, only the numbers differ.</summary>
/// <param name="Stamina">What she has of it when the ride begins, 0 to 1.</param>
/// <param name="Keys">So many right keys take all of that.</param>
/// <param name="WindowFirst">Seconds to press a key at the beginning, and <paramref name="WindowLast"/> at the end.</param>
/// <param name="RestFirst">Seconds from one figure to the next, and <paramref name="RestLast"/> at the end.</param>
/// <param name="Breaks">At so much stamina there is a short break, the first one first. The marks on her bar stand there.</param>
/// <param name="Holds">A break gives the rider a grip back.</param>
internal sealed record DragonRideRow(double Stamina, double Keys, double WindowFirst, double WindowLast, double RestFirst, double RestLast, IReadOnlyList<double> Breaks, bool Holds)
{
    /// <summary>After a fight there are not much more than half the keys of a ride begun in the air. So the hands get no rest in it; and its last part is the longest, for a chain of two and one of three.</summary>
    internal static readonly DragonRideRow
        Air = new(1, 22, 1.25, 0.8, 1.6, 0.6, [2 / 3.0, 1 / 3.0], true),
        Ground = new(0.36, 12.5, 1.15, 0.85, 1.4, 0.6, [0.25, 0.142], false);
}

/// <summary>Every other number of the ride in one place. Seconds, metres, degrees.</summary>
internal static class DragonRideNumbers
{
    // ---- keys
    internal const double Longer = 1.6;
    /// <summary>Nobody finds one of six keys any faster, so no window is shorter, however hard it is made.</summary>
    internal const double WindowLeast = 0.55;
    /// <summary>A key pressed at once takes so much more than the middle, and one at the very end so much less: shares of a key.</summary>
    internal const double EarlyTakes = 0.15;
    /// <summary>The window opens when the rider's game says that the prompt is on their screen, and after so long anyway.</summary>
    internal const double OpensAnyway = 1;
    /// <summary>Where the keys are answered for the rider: the share of its time a key is on the screen until it is.</summary>
    internal const double AnsweredAt = 0.45;
    /// <summary>A step of a slow server and a jolt of the line cost nobody a grip.</summary>
    internal const double Grace = 0.15;
    /// <summary>Whoever has to hold on may let go for so long.</summary>
    internal const double LetsGoFor = 0.35;
    /// <summary>The more tired she is, the sooner after her growl the key is shown: at the end after this share of the time.</summary>
    internal const double SignLast = 0.5;
    /// <summary>After the last break her figures run into each other: the key of the next one is shown so long before it begins, while she still swings out of the one before, and she growls so long before that.</summary>
    internal const double ChainAsks = 1.3, ChainGrowls = 0.35;
    /// <summary>Two of them; and three when no more keys than this are left.</summary>
    internal const double ChainOfThree = 3.5;
    /// <summary>A dive has three keys of its own. So many have to be left until the next break, or it would take them from the chains after that; and so many until the end.</summary>
    internal const double DiveBeforeBreak = 2, DiveBeforeEnd = 5.5;
    /// <summary>After a chain she gathers herself for so long, which is one beat of her wings.</summary>
    internal const double ChainRests = 1.4;
    /// <summary>How far a side, or forward and back, has to be pushed.</summary>
    internal const float Pushed = 0.5f;

    // ---- the parts of a ride
    internal const double Opens = 6, OpeningRoar = 0.9, OpeningRoll = 2.2;
    internal const double Break = 4;
    /// <summary>The end: she rises, and when she glides she looks back at the rider, so long after that: her head goes round, stays there, and comes back.</summary>
    internal const double LooksAfter = 0.2, LooksRound = 1.6, LooksFor = 2.2;
    internal const double Ends = LooksAfter + 2 * LooksRound + LooksFor, Glides = 10;
    /// <summary>Seconds her neck jerks after a wrong key.</summary>
    internal const double Jerk = 0.9;
    /// <summary>How long the rider's own movements last that don't belong to a figure of hers (art/dragon/riding.py): a hand slips off and takes hold again, they are thrown off, lay a hand on her neck, hop on in the air. How they climb on where she lies is <see cref="ClimbsOnWay"/>.</summary>
    internal const double SlipShows = 1.2, ThrownShows = 1.2, LaysHand = 7, HopsOn = 1.5;
    /// <summary>She is her rider's so long after she begins to glide: the hand is off her neck again, and the view is behind her.</summary>
    internal const double HandsOver = LaysHand - (Ends - LooksAfter);
    /// <summary>Whoever is thrown off in a roll leaves her when she has turned so far.</summary>
    internal const float ThrownAt = 75;
    /// <summary>A seat that isn't taken in so many seconds isn't taken at all.</summary>
    internal const double BoardsMost = 6;

    // ---- her figures
    /// <summary>Her circle with a rider: a little narrower than the wild one's, for a surge takes her outwards and she has to stay in sight.</summary>
    internal const double Radius = 67;
    /// <summary>From the end of one prompt to the next at least so long, whatever else says it could come sooner. That is why nothing is chained to a dive: its last key comes too late in it.</summary>
    internal const double Breath = 1.5;
    /// <summary>Before each figure she growls and leans the other way: that is the sign. The prompt comes at the end of it. This number and those of the next lines down to her surge are only for
    /// figures whose clip isn't made yet: a clip brings its own.</summary>
    internal const double Sign = 0.7;
    internal const double RollLasts = 3.4, StopLasts = 3.6, SurgeLasts = 3.4, ClimbLasts = 4.2, RiseLasts = 5;
    internal const float SignLeans = 9;
    /// <summary>What is left of her speed when she stops, and how far her nose goes up; what a surge makes of it, and how far her nose goes down.</summary>
    internal const float StopsTo = 0.32f, StopNose = 34, SurgesTo = 1.45f, SurgeNose = -7, SurgeWithin = 88;
    /// <summary>Metres a second she goes up in a climb, and how far over her circle at most.</summary>
    internal const float ClimbsAt = 19, ClimbsOver = 50;
    /// <summary>In the last second of a figure her speed is on its way back to what it was. And her way follows her nose so far when she goes up in a break.</summary>
    internal const double FigureEases = 1;
    internal const float RiseFollows = 0.72f;
    /// <summary>In a break she goes up steeply and hangs there for a moment: metres a second up, what is left of her speed, and how far her nose goes up.</summary>
    internal const float RisesAt = 15, RisesTo = 0.45f, RiseNose = 52;
    /// <summary>A dive's prompts: hold on, so long after she began to tip over; pull out, when her wings open; and a beat of the wings, so long after she climbs again.</summary>
    internal const double HoldAfter = 1.0, PullAfter = 0.1, BeatAfter = 0.9;
    /// <summary>The next figure may begin so long after that.</summary>
    internal const double DiveEnds = 3.2;
    /// <summary>The lowest point of a dive over the highest ground about; and how high she must circle over that point, or she climbs instead.</summary>
    internal const float DiveClear = 45, DiveNeeds = 160;
    /// <summary>So far from the middle she may get on a dive, along the ground; and how long she looks for a good moment.</summary>
    internal const double DiveWithin = DragonNumbers.Sight - 4, DiveLooks = 2.5;
    /// <summary>Seconds in which she goes over from how she flew before the ride to how the ride has her.</summary>
    internal const float TakesOver = 1.2f;

    /// <summary>Places under her circle whose ground is looked at, one in each step: how far out, and how many there.</summary>
    internal static readonly IReadOnlyList<(double Out, int Around)> Looks = [(0, 1), (30, 6), (60, 10), (90, 14)];
}
