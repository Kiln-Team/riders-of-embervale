// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What the gifts of one with wings make of its flight: factors on the numbers of its kind (<see cref="Wings.Of"/>), 1 for an average one. How long its breath lasts and how fast it comes back are
/// <see cref="HorseNumbers.Stamina"/> and <see cref="HorseNumbers.Recovery"/>, in the air as on the ground. How much a gift is worth is in the animal's file (<see cref="AirRanges"/>).</summary>
/// <param name="Speed">Its top speed on its own power, with a boost and without. Its gift for speed.</param>
/// <param name="Dive">Its top speed in a dive. The same gift, and less of it: a dive is fast for all.</param>
/// <param name="Turning">How tight it turns, and how soon it can roll again.</param>
/// <param name="Jump">How high a take-off carries it, and what a beat of its wings is worth.</param>
/// <param name="Push">How hard a boost pushes. Its gift for strength.</param>
/// <param name="Climbs">How little of its speed a climb takes. Its gift for flying.</param>
/// <param name="Glides">How far it glides from the same height. The same gift.</param>
internal readonly record struct AirShares(double Speed, double Dive, double Turning, double Jump, double Push, double Climbs, double Glides)
{
    internal static readonly AirShares Average = new(1, 1, 1, 1, 1, 1, 1);
}

/// <summary>How much the best and the poorest of a kind with wings differ from the average one in the air (gifts.air in its file).</summary>
internal sealed class AirRanges
{
    internal (double Least, double Most) Speed { get; }
    internal (double Least, double Most) Dive { get; }
    internal (double Least, double Most) Turning { get; }
    internal (double Least, double Most) Jump { get; }
    internal (double Least, double Most) Push { get; }
    internal (double Least, double Most) Climbs { get; }
    internal (double Least, double Most) Glides { get; }

    internal AirRanges(MountPart air)
    {
        (Speed, Dive, Turning, Jump) = (GiftRanges.Of(air, "speed"), GiftRanges.Of(air, "dive"), GiftRanges.Of(air, "turning"), GiftRanges.Of(air, "jump"));
        (Push, Climbs, Glides) = (GiftRanges.Of(air, "strength"), GiftRanges.Of(air, "climb"), GiftRanges.Of(air, "glide"));
    }
}
