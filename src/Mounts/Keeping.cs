// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What an animal is called where the game and the saves speak of it. None of these names may ever change: worlds have them.</summary>
internal sealed class Kinds
{
    private readonly string _first, _tame, _wild;

    /// <summary>Every kind of pet of it begins with this ("horse-bay").</summary>
    internal string PetPrefix { get; }
    /// <summary>What Kiln.Pets calls it. No player reads this.</summary>
    internal string Title { get; }
    /// <summary>One that follows stands this far from its owner, and runs from so far on: metres, from the middle of its body.</summary>
    internal double Follows { get; }
    internal double Runs { get; }

    internal Kinds(MountPart mount, string firstCoat)
    {
        var creature = mount["creature"];
        (_first, _tame, _wild) = (firstCoat, creature.Text("tame"), creature.Text("wild"));
        (PetPrefix, Title) = (creature.Text("pet"), creature.Text("title"));
        (Follows, Runs) = (creature.Number("follows"), creature.Number("runs"));
    }

    /// <summary>The creature block (blocks/creatures.json) of a coat: that of its first coat has the animal's own name.</summary>
    internal string Tame(string coat) => coat == _first ? _tame : $"{_tame}-{coat}";
    /// <summary>The same for the wild one (blocks/wild.json).</summary>
    internal string Wild(string coat) => coat == _first ? _wild : $"{_wild}-{coat}";
}

/// <summary>What an animal does with armour. Which there is of what: <see cref="HorseArmors"/>.</summary>
/// <param name="Needed">With nothing on it is weaker than others are. Never one that has a list of its own.</param>
/// <param name="Made">What there is a model of on every one of its coats ("models/looks/COAT-ARMOR"): only that fits it. Empty for horse and pegasus, whose list art/tools/join_armours.py makes
/// (<see cref="HorseModels"/>).</param>
internal sealed record Armour(bool Needed, IReadOnlyList<string> Made)
{
    internal static Armour Of(MountPart part)
    {
        var made = part.Has("made") ? part.Words("made") : [];
        if (made.FirstOrDefault(key => HorseArmors.Find(key) is null) is { } unknown) throw part.Wrong("made", $"names no armor: {unknown}");
        if (made.Distinct().Count() != made.Length) throw part.Wrong("made", "names one twice");
        // Most of an animal's file is the horse's, and a horse without armour is weaker. One that says what is made for it wears that and is as strong as ever without.
        return new(part.Flag("needed", false) && !part.Has("made"), made);
    }
}

/// <summary>How much the best and the poorest of a kind differ from the average one, which is 1. The clips set the first and the fifth: a gait can't be faster than its clip allows, and in a
/// sharper turn than theirs the feet slide.</summary>
internal sealed class GiftRanges
{
    /// <summary>Of its canter, its gallop and how fast it swims.</summary>
    internal (double Least, double Most) Speed { get; }
    /// <summary>How long it runs, and how fast its breath comes back.</summary>
    internal (double Least, double Most) Stamina { get; }
    internal (double Least, double Most) Recovery { get; }
    internal (double Least, double Most) Jump { get; }
    internal (double Least, double Most) Turning { get; }
    internal (double Least, double Most) Health { get; }
    internal (double Least, double Most) Strength { get; }
    /// <summary>The same for one with wings in the air. Null: its gifts change nothing up there.</summary>
    internal AirRanges? Air { get; }

    internal GiftRanges(MountPart mount)
    {
        var gifts = mount["gifts"];
        (Speed, Stamina, Recovery, Jump) = (Range("speed"), Range("stamina"), Range("recovery"), Range("jump"));
        (Turning, Health, Strength) = (Range("turning"), Range("health"), Range("strength"));
        Air = gifts.Find("air") is { } air ? new(air) : null;

        (double, double) Range(string name) => Of(gifts, name);
    }

    internal static (double Least, double Most) Of(MountPart gifts, string name)
    {
        var (least, most) = gifts.Two(name);
        return least is > 0 and <= 1 && most >= 1 ? (least, most) : throw gifts.Wrong(name, "has to go from something up to 1 to something from 1 on");
    }
}
