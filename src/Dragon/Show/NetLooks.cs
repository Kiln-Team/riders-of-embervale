// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What the net of the Dragon Trap throws up as it moves (blocks/dragon-net.vfx.json, shaders/net.hlsl): one effect for each of its clips, begun with the clip at her root on the ground, turned as she is.
/// Each plays once and ends by itself; if the clip is broken off, it is stopped at once.</summary>
internal static class NetLooks
{
    /// <summary>An arrow breaks a core: at that core.</summary>
    internal const string Core = "net-core";
    /// <summary>The net flies and falls. number0: 0 on her, 1 without her.</summary>
    internal const string Falls = "net-falls";
    /// <summary>Her left side of it gives (rope_gives_left).</summary>
    internal const string Gives = "net-gives";
    /// <summary>All of it bursts. number0: 0 as she tears loose (tear_loose), 1 as she is beaten and her left side of it was gone, 2 as she is beaten under the whole net (dazed_in, both with <see cref="Beaten"/>).</summary>
    internal const string Tears = "net-tears";
    internal static readonly IReadOnlyList<string> Effects = [Core, Falls, Gives, Tears];
    /// <summary>number1 says how many seconds of the clip are over already. Second 0 of dazed_in is this second of tear_loose: the net bursts at once.</summary>
    internal const float Beaten = 2.91f;

    /// <summary>
    /// Where the ground is looked at, once, as <see cref="Falls"/>, <see cref="Gives"/> or <see cref="Tears"/> begins: 6 m ahead of her, at the post on her left, at the post on her right. How much higher it lies there than at her root
    /// (<see cref="Rises"/>) is number2, number3 and number4; dust, clods and haze lie on the slope through these. The effect itself is only turned as she is, never tilted. Metres to her right and ahead of her.
    /// </summary>
    internal static readonly IReadOnlyList<(float Right, float Ahead)> Ground = [(0, 6), (-6.375f, -9.9f), (6.375f, -9.9f)];

    /// <summary>One of those three numbers. Where no ground was found it is level, and a cliff or a hole is only followed so far.</summary>
    internal static float Rises(float there, float here) => float.IsFinite(there - here) ? Math.Clamp(there - here, -4, 4) : 0;
}
