// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>The numbers of a trap a player makes, carries and sets up. How large it is: <see cref="HuntNumbers"/>. Metres, seconds, degrees.</summary>
internal static class TrapNumbers
{
    // ---- aiming
    /// <summary>The bait is laid where the player looks, but not nearer or farther than this; and where they look at nothing, so far ahead.</summary>
    internal const double Nearest = 9, Farthest = 28, Usual = 13;
    /// <summary>Whoever has gone so far from the place they aimed at doesn't lay it there.</summary>
    internal const double Reaches = 40;
    /// <summary>One press of the block key turns it so far.</summary>
    internal const float TurnsBy = 45;

    // ---- the judge
    /// <summary>What stands around is looked up once for so many metres to each side of a trap's bait, and that look counts for every bait up to so far from its middle, for so long. While something is in the way it is
    /// looked up again sooner: they may be cutting it down.</summary>
    internal const float Seeks = 44, MovesOn = 12;
    internal const double LooksAgain = 15, LooksAgainBlocked = 3;
    /// <summary>So many things in the way are shown at once, the nearest ones.</summary>
    internal const int ShowsMost = 6;
    /// <summary>The sky over the bait has to be open for so far.</summary>
    internal const double Sky = 70;

    // ---- a trap that stands
    /// <summary>Traps are so far from each other: a dragon comes to one of them.</summary>
    internal const double Apart = 60;
    /// <summary>Its pieces are there as soon as somebody is so near, and gone when for so long nobody has been nearer than that.</summary>
    internal const double RaisedWithin = 110, GoneBeyond = 160, GoneAfter = 30;
    /// <summary>A dragon smells it after so many seconds, somewhere between the two, in which a hunter was within <see cref="HuntNumbers.AloneWithin"/>. When none could come it goes on for so long.</summary>
    internal const double SmellsLeast = 60, SmellsMost = 180, SmellsAgain = 45;
    /// <summary>All of its pieces are there within so many seconds, or it is tried again after so many, and so often at most: then its owner gets it back.</summary>
    internal const double RaisesIn = 10, RaisesAgain = 60;
    internal const int RaisesMost = 3;
    /// <summary>From so far, less two metres, the prompt at the bait shows (Kiln lights it that much later).</summary>
    internal const byte TakenWithin = 6;
}
