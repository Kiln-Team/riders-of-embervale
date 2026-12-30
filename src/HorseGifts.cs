// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How rare a horse is as a whole, in the game's own words for its items.</summary>
internal enum HorseRarity { Common, Uncommon, Rare, Epic, Legendary }

/// <summary>The gifts by name, in the order they are shown; wings come last, and only few have them.</summary>
internal enum HorseGift { Speed, Stamina, Jump, Turning, Health, Strength, Flight }

/// <summary>What a horse was born with, each from 0 to 1. With 0.5 it is the horse the mod had before horses differed. They never change, and
/// they are saved with the horse: members only get added, each with a default. What they do: <see cref="HorseNumbers"/>.</summary>
/// <param name="Flight">0: it has no wings.</param>
internal sealed record HorseGifts(double Speed, double Stamina, double Jump, double Turning, double Health, double Strength, double Flight = 0)
{
    internal static readonly HorseGifts Average = new(.5, .5, .5, .5, .5, .5);

    /// <summary>The six that every horse has, in the order they are shown.</summary>
    internal static readonly IReadOnlyList<Func<HorseGifts, double>> Each = [g => g.Speed, g => g.Stamina, g => g.Jump, g => g.Turning, g => g.Health, g => g.Strength];

    /// <summary>All six together, 0 to 1: what makes a horse rare and hard to tame. Wings are something else.</summary>
    internal double Mean => Each.Average(gift => Sound(gift(this)));

    // Of a hundred horses dealt about 57 are common, 27 uncommon, 11 rare, 4 epic and one legendary (HorseGiftsTests).
    internal const double UncommonFrom = 0.52, RareFrom = 0.62, EpicFrom = 0.70, LegendaryFrom = 0.77;

    internal HorseRarity Rarity => Mean switch
    {
        >= LegendaryFrom => HorseRarity.Legendary,
        >= EpicFrom => HorseRarity.Epic,
        >= RareFrom => HorseRarity.Rare,
        >= UncommonFrom => HorseRarity.Uncommon,
        _ => HorseRarity.Common,
    };

    /// <summary>These gifts for a horse of this coat: one that flies has some gift for it, and no other has any.</summary>
    internal HorseGifts For(string coat) =>
        !Liveries.Flies(coat) ? Flight == 0 ? this : this with { Flight = 0 } : Flight > 0 ? this : this with { Flight = 0.5 };

    /// <summary>A number from a save, for sure between 0 and 1.</summary>
    internal static double Sound(double gift) => double.IsNaN(gift) ? 0.5 : Math.Clamp(gift, 0, 1);

    /// <summary>
    /// The gifts of a horse. The same seed gives the same horse, on every machine and in every version. Most gifts lie near the middle. A horse is
    /// also good or poor as a whole: without that all would come to the same sum, and none would be worth looking for.
    /// </summary>
    /// <param name="better">Added to each gift: the lead of a herd is its best.</param>
    /// <param name="flies">It has wings, and is dealt a gift for them as well: the last one, so the six are the same as without.</param>
    internal static HorseGifts Deal(ulong seed, double better = 0, bool flies = false)
    {
        var dice = new Dice(seed);
        var whole = 0.5 + better + (dice.Middling() - 0.5) * Whole;
        return new HorseGifts(One(), One(), One(), One(), One(), One(), flies ? Math.Max(One(), LeastFlight) : 0);

        double One() => Math.Clamp(whole + (dice.Middling() - 0.5) * Single, 0, 1);
    }

    /// <summary>The poorest gift for flying there is: 0 is no wings.</summary>
    internal const double LeastFlight = 0.01;

    /// <summary>How far horses differ as a whole, and how far the gifts of one horse do.</summary>
    private const double Whole = 0.62, Single = 0.82;

    /// <summary>SplitMix64. System.Random promises nobody the same numbers in the next version.</summary>
    private struct Dice(ulong seed)
    {
        private ulong _state = seed;

        private double Next()
        {
            var z = _state += 0x9E3779B97F4A7C15;
            z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9;
            z = (z ^ z >> 27) * 0x94D049BB133111EB;
            return ((z ^ z >> 31) >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>0 to 1, mostly near the middle: three throws together.</summary>
        internal double Middling() => (Next() + Next() + Next()) / 3;
    }
}

/// <summary>What the gifts of a horse make of its numbers: factors on what stands in <see cref="Reins"/>, <see cref="Balance"/> and the server's
/// settings. How much a gift is worth is in the animal's file (<see cref="GiftRanges"/>).</summary>
/// <param name="Speed">Of its canter, its gallop and how fast it swims.</param>
/// <param name="Stamina">How long it gallops.</param>
/// <param name="Recovery">How fast its breath comes back.</param>
/// <param name="Jump">How high it jumps. It is longer in the air then and comes farther.</param>
/// <param name="Turning">How fast it turns in a run and in the water.</param>
/// <param name="Health">How much it takes until it falls.</param>
/// <param name="Strength">What its hooves do.</param>
/// <param name="Air">What it is like in the air; null for an average one, and for one without wings.</param>
internal readonly record struct HorseNumbers(double Speed, double Stamina, double Recovery, double Jump, double Turning, double Health, double Strength, AirShares? Air = null)
{
    internal static readonly HorseNumbers Average = new(1, 1, 1, 1, 1, 1, 1);

    /// <param name="gifts">Null: a horse from before there were gifts.</param>
    /// <param name="mount">The animal; null: the first one.</param>
    internal static HorseNumbers Of(HorseGifts? gifts, Mount? mount = null)
    {
        if (gifts is null) return Average;
        var its = (mount ?? Mounts.Default).Gifts;
        return new(At(gifts.Speed, its.Speed), At(gifts.Stamina, its.Stamina), At(gifts.Stamina, its.Recovery), At(gifts.Jump, its.Jump),
            At(gifts.Turning, its.Turning), At(gifts.Health, its.Health), At(gifts.Strength, its.Strength), its.Air is { } air && InTheAir(gifts, air) is var up && up != AirShares.Average ? up : null);
    }

    private static AirShares InTheAir(HorseGifts gifts, AirRanges its)
    {
        // Without wings there is nothing to be good at.
        var flies = gifts.Flight > 0 ? gifts.Flight : 0.5;
        return new(At(gifts.Speed, its.Speed), At(gifts.Speed, its.Dive), At(gifts.Turning, its.Turning), At(gifts.Jump, its.Jump), At(gifts.Strength, its.Push), At(flies, its.Climbs), At(flies, its.Glides));
    }

    /// <summary>Applies care multipliers where stats are read without changing any saved gift. Neutral care returns this unchanged.</summary>
    internal HorseNumbers WithCare(in CareFactors care, bool flies = false)
    {
        if (care.IsNeutral) return this;
        AirShares? air = null;
        if (flies || Air is not null)
        {
            var a = Air ?? AirShares.Average;
            air = new AirShares(
                a.Speed * care.Flight,
                a.Dive * care.Flight,
                a.Turning * care.Turning,
                a.Jump * care.Jump,
                a.Push * care.Strength,
                a.Climbs * care.Turning,
                a.Glides * care.Turning);
        }
        return new(
            Speed * care.Speed,
            Stamina * care.Stamina,
            Recovery * care.Recovery,
            Jump * care.Jump,
            Turning * care.Turning,
            Health * care.Health,
            Strength * care.Strength,
            air);
    }

    // In the middle exactly 1, whatever the ends are.
    private static double At(double gift, (double Least, double Most) range)
    {
        var off = HorseGifts.Sound(gift) * 2 - 1;
        return off < 0 ? 1 + off * (1 - range.Least) : 1 + off * (range.Most - 1);
    }
}

/// <summary>The jump of the game: it throws a body up at one speed, and lets it fall like everything else.</summary>
internal static class Leap
{
    /// <summary>Metres per second, up.</summary>
    internal const double Speed = 9.6;

    /// <summary>What a horse has to get more (or less) than that in the step it leaves the ground, to jump so many times as high.</summary>
    internal static double Lift(double height) => Speed * (Math.Sqrt(Math.Max(0, height)) - 1);
}
