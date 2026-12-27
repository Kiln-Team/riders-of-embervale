// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How far from anybody she flies in her swings. The server sends a creature only to players who are so near to it, along the ground: 100 m, or 200 m where the template it is made from says so (blocks/dragon-far.json). Whoever is farther
/// away sees her vanish in the middle of the sky. So every swing is planned with this one distance, which stands from the beginning of the hunt; what else is in here only says how she gets round within it.
/// </summary>
/// <param name="Metres">No farther than that from any of them, along the ground. That is what a way is planned with.</param>
/// <param name="Circles">The circles she tries, the widest first: the next group only where nothing of the one before goes.</param>
/// <param name="Farther">So much farther straight out she may fly before a turn, and come in from.</param>
/// <param name="Hangs">And the circles on her way to a place she hangs at.</param>
/// <param name="Seen">She comes in straight on from so far before the first strip after she has risen, and flies so far straight on behind every strip, metres.</param>
/// <param name="Turns">How fast she flies in the round on which she looks for them again.</param>
internal sealed record HuntReach(float Metres, HuntSwing.Circle[][] Circles, (float Out, float In)[] Farther, HuntSwing.Circle[] Hangs, float Seen, float Out, float Turns)
{
    /// <summary>As far as the server sends her when it sends her twice as far as other creatures, less what somebody runs meanwhile and the two or three metres she flies beside the way she planned.</summary>
    internal static readonly HuntReach Far = new(187, [HuntNumbers.SwingWide, HuntNumbers.SwingLess, HuntNumbers.SwingLeastWide, HuntNumbers.SwingTight], HuntNumbers.SwingFarther, HuntNumbers.SwingHangs, HuntNumbers.StripSeen, HuntNumbers.StripOut, HuntNumbers.TurnSpeed);

    /// <summary>And when it sends her no farther than any other: smaller circles, never narrower than 30 m, before which she loses way faster, and shorter ways straight on.</summary>
    /// <remarks>With strips that is not to be kept: half a strip, the roll into the turn and a circle of 30 m are 95 m from the middle already. So she flies the way on which she is the least too far from whoever is farthest: for them she
    /// is gone in the outermost part of it (out/dragon/rage/PASSES.md). It is there only for a server on which something else has undone blocks/dragon-far.json.</remarks>
    internal static readonly HuntReach Near = new(94, [[Close(32, 39.5f, 34, 0), Close(30, 39.5f, 34, 0.8f)]], [(0, 0), (0, 10), (10, 0), (0, 20), (10, 10)],
        [Close(40, 39.5f, 25, 0), Close(32, 39.5f, 29, 2), Close(30, 39.5f, 32, 3)], 24, 6, 16);

    /// <param name="sent">Whether the server sends her to players up to 200 m away. Else it is 100 m, as for every creature.</param>
    internal static HuntReach For(bool sent) => sent ? Far : Near;

    private static HuntSwing.Circle Close(float wide, float leans, float rolls, float costs) => new(wide, leans, 32, rolls, 5, costs);
}
