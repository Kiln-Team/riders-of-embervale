// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// <c>parts.herds.makes_do</c>: what one is content with in a hard land, in a square that has no meadow at all: another ground, steeper, and less of it. Every square is looked through for a meadow
/// first (<see cref="SpotSearch"/>), so whoever has one stays where it is.
/// </summary>
internal sealed class MakesDo
{
    private readonly Biome[] _lands;

    /// <summary>What one digs out of the ground it stands on there, besides <see cref="WildLife.Ground"/>.</summary>
    internal IReadOnlySet<uint> Ground { get; }
    /// <summary>As <see cref="WildNumbers.LooksAcross"/>, <see cref="WildNumbers.Slope"/> and <see cref="WildNumbers.MaySlope"/>.</summary>
    internal int Across { get; }
    internal double Slope { get; }
    internal double MaySlope { get; }

    internal MakesDo(MountPart part)
    {
        _lands = [.. part.Words("lands").Select(name => Enum.TryParse(name, out Biome land) && Enum.IsDefined(land) ? land : throw part.Wrong("lands", $"names {name}, which is no part of the world"))];
        if (_lands.Length == 0) throw part.Wrong("lands", "is empty");
        Ground = part.Numbers("ground").Select(item => (uint)item).ToHashSet();
        (Across, Slope, MaySlope) = (part.Whole("across"), part.Number("slope"), part.Number("may_slope"));
        if (Across is not (3 or 5)) throw part.Wrong("across", "has to be 3 or 5");
        if (Slope is < WildNumbers.Slope or > WildNumbers.Wall) throw part.Wrong("slope", $"has to be {WildNumbers.Slope} to {WildNumbers.Wall}: less is a meadow, more is a wall");
        if (MaySlope is < 0 or > 1) throw part.Wrong("may_slope", "has to be 0 to 1");
    }

    internal bool In(Biome? land) => land is { } known && _lands.Contains(known);
}
