// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How an animal flies (parts.flies in its file). An animal without it has none of this.</summary>
internal sealed class Air
{
    /// <summary>Its clips by what they are for, and their moments (parts.flies.looks).</summary>
    internal AirLooks Looks { get; }
    /// <summary>Speeds, turning, braking, crashes, what it costs (parts.flies.wings).</summary>
    internal Wings Wings { get; }
    internal Soaring? Soaring { get; }
    internal bool SoarsInAir => Soaring is not null;
    /// <summary>Wing tips, effects, sounds, dust, the rider's camera (parts.flies.marks).</summary>
    internal AirMarks Marks { get; }

    /// <remarks>The looks come first: the other two read their moments.</remarks>
    internal Air(MountPart flies)
    {
        Soaring = flies.Find("soars_in_air") is { } air ? new(air) : null;
        Looks = new(flies["looks"]);
        Wings = new(flies["wings"], Looks);
        Marks = new(flies["marks"], Looks, Wings);
    }
}
