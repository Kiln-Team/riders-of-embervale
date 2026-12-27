// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How an animal stands on uneven ground: how many feet it has, and what its legs can do about a slope or a step before the body has to (<see cref="BodySprings"/>).</summary>
internal sealed class Footing
{
    internal int Feet { get; }
    /// <summary>The number of the game's foot solver in its graphs; 0 for an animal without one, whose legs hang as its clips have them. By that number a player's game knows whose legs
    /// it is about to draw. Kiln and art/anim/hooves.py both name a solver after the graph (art/kit/blocks.py writes the number on the creatures).</summary>
    internal uint Solver { get; }
    /// <summary>The body's share of a slope along and across it (also blocks/creatures.json, SlopeAlignment), and the degrees along it that are left to the
    /// legs at most: a horse's stand nearly straight and reach no more than a few centimetres further down.</summary>
    internal double Along { get; }
    internal double Across { get; }
    internal double LegsTake { get; }
    /// <summary>Metres the body goes down at most for a foot that hangs in the air, and only until another leg has to fold by so many.</summary>
    internal double Sinks { get; }
    internal double Folds { get; }
    /// <summary>A foot whose joint the clip has higher than this is in the air. While a horse stands on it, it is 0.11 m up.</summary>
    internal double OffTheGround { get; }

    internal Footing(MountPart mount)
    {
        var skeleton = mount["skeleton"];
        Feet = skeleton.Each("legs").Length;
        if (Feet is 0 or > HorseSprings.MostFeet) throw skeleton.Wrong("legs", $"has to have one to {HorseSprings.MostFeet} of them");
        if (skeleton.Flag("solver", false)) Solver = NumberOf($"{SaddlePolicy.ModId}.{mount["names"].Text("graph")}.feet");
        var stands = mount["handling"]["footing"];
        ((Along, Across), LegsTake) = (stands.Two("shares"), stands.Number("legs_take"));
        if (Along is not (> 0 and <= 1) || Across is not (> 0 and <= 1)) throw stands.Wrong("shares", "has to be two numbers over 0, up to 1");
        (Sinks, Folds, OffTheGround) = (stands.Number("sinks"), stands.Number("folds"), stands.Number("off_the_ground"));
    }

    /// <summary>The game's number of a name (FNV-1a).</summary>
    private static uint NumberOf(string name)
    {
        var number = 0x811C9DC5;
        foreach (var letter in System.Text.Encoding.UTF8.GetBytes(name)) number = unchecked((number ^ letter) * 0x01000193);
        return number;
    }
}
