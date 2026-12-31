// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// How far each part of a crawling body is bent, in degrees, over zero its nose up and its tail down; its tail also to a side, over zero to its right. Its graph has a layer for each of them. A graph has room for sixteen numbers and the engine fills twelve of them for every creature; seven
/// of those say where one looks and leans that aims, which no graph of ours asks for. These go there, and the eighth in the place of one more that none asks for (<see cref="Spare"/>), all a thousand up: the engine's own never come near that, so one that nobody rides stays straight.
/// </summary>
internal readonly record struct CrawlBends(float Neck, float Chest, float Loins, float Tail1, float Tail2, float Tail3, float Tail4, float Swing)
{
    internal const float Up = 1000;
    /// <summary>What the engine calls leanYaw, leanPitch, lookYaw, lookPitch, targetLookYaw, targetLookPitch, headYaw and headPitch.</summary>
    internal static readonly uint[] Names = [0x399D81A5, 0xA6A829B0, 0x6728F981, 0x3C857884, 0x8A0FF150, 0xE8AAD2A8, 0x198E319E, 0x85218118];

    internal static CrawlBends Of(Crawl crawl)
    {
        float Tail(int part) => part < crawl.TailParts ? (float)crawl.Tail(part) : 0;
        return new((float)crawl.Neck, (float)crawl.Chest, (float)crawl.Loins, Tail(0), Tail(1), Tail(2), Tail(3), (float)crawl.Swing);
    }

    /// <summary>How long a player has been gliding. The engine fills that in for a creature too, and no graph of a creature asks for it.</summary>
    internal const uint Spare = 0xAC322F74;

    internal void Write(ref GraphNumbers numbers)
    {
        // Seven of the names are among the twelve the engine fills. lookYaw is not, and with our own turn, lands, gait and slope the sixteen are full.
        numbers.Lend(Spare, Names[2]);
        ReadOnlySpan<float> bends = [Neck, Chest, Loins, Tail1, Tail2, Tail3, Tail4, Swing];
        for (var i = 0; i < bends.Length; i++) numbers.Set(Names[i], Up + bends[i]);
    }
}
