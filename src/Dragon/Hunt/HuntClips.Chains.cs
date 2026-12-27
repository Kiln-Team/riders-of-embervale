// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>On the players' chains (out/dragon/chains/CHAINS.md). Each of them there is twice: for a first chain that pulls at her left, and at her right. When something happens in them stands in the table, the same for both.</summary>
internal static partial class HuntClips
{
    private static (DragonClip Left, DragonClip Right) Two(string name, bool now = false) => (Of(name + "_left", DragonClips.Glide, now), Of(name + "_right", DragonClips.Glide, now));
    private static readonly (DragonClip Left, DragonClip Right) s_jerked = Two("chained_jerk", true), s_pulls = Two("chained_pulls"), s_between = Two("chained_between", true),
        s_down = Two("chained_down", true), s_strikes = Two("chained_crash", true), s_bound = Two("chained_lies"), s_frees = Two("chained_free", true);

    internal static DragonClip Jerked(bool left) => left ? s_jerked.Left : s_jerked.Right;
    internal static DragonClip PullsAt(bool left) => left ? s_pulls.Left : s_pulls.Right;
    internal static DragonClip Between(bool left) => left ? s_between.Left : s_between.Right;
    internal static DragonClip TornDown(bool left) => left ? s_down.Left : s_down.Right;
    internal static DragonClip Strikes(bool left) => left ? s_strikes.Left : s_strikes.Right;
    internal static DragonClip Bound(bool left) => left ? s_bound.Left : s_bound.Right;
    internal static DragonClip Frees(bool left) => left ? s_frees.Left : s_frees.Right;

    /// <summary>The seconds at which she heaves against them: in the loop in which she lies there, and as she gets up.</summary>
    internal static readonly IReadOnlyList<double> BoundHeaves = DragonTables.Moments("chained_lies_left", "heaves"), FreeHeaves = DragonTables.Moments("chained_free_left", "heaves");
    /// <summary>And when they tear as she gets up: first the one on her neck, then the one on her wing. In her rage it is the other way round (<see cref="ChainsBurst"/>).</summary>
    internal static readonly IReadOnlyList<double> ChainsTear = DragonTables.Moments("chained_free_left", "tears");
    /// <summary>Seconds after her trunk strikes the ground: her head, and the wing that stood up.</summary>
    internal static readonly double HeadStrikes = DragonTables.Moment("chained_crash_left", "headStrikes"), WingStrikes = DragonTables.Moment("chained_crash_left", "wingStrikes");

    /// <summary>When the chain pulls at her while one holds her so long: as it goes tight, and then each time she has heaved against it with all she has and it wins, by the seconds of her clips.</summary>
    internal static IReadOnlyList<double> ChainPulls(double holds)
    {
        List<double> pulls = [0];
        var (from, loop, wins) = (Jerked(true).Seconds, PullsAt(true).Seconds, DragonTables.Moments("chained_pulls_left", "thrownBack"));
        for (var round = from; round < holds && wins.Count > 0; round += loop) pulls.AddRange(wins.Select(w => round + w));
        // The last one leaves it a moment before it bursts.
        pulls.RemoveAll(p => p > holds - ChainNumbers.PullsUntil);
        return pulls;
    }
}
