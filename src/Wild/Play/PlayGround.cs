// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What more than one animal's game asks about the ground.</summary>
internal static class PlayGround
{
    /// <summary>Seconds after which ground that the game still can't tell about counts as a drop.</summary>
    internal const double Waits = 1;

    /// <summary>Whether within so many metres of a place the ground falls off by more than <paramref name="drop"/>: nobody is thrown about there. Later as long as the game can't say.</summary>
    /// <param name="hillside">So many metres it may fall for every metre from there, where that is more: a steep hillside is no edge.</param>
    internal static Probe Edge(IPlayGround ground, WorldPosition at, double within, double drop, double hillside = 0)
    {
        var answer = Probe.No;
        for (var ring = 1; ring <= 2; ring++)
        {
            var far = within * ring / 2;
            var falls = Math.Max(drop, hillside * far);
            for (var way = 0; way < 360; way += 45)
            {
                var to = Flat.Of(at).Along(way, far);
                var (found, _) = ground.Awaits(new(to.X, at.Y + 2, to.Z), 2 + falls);
                // From inside rock there is no ground either: a wall beside them is no edge.
                if (found == Probe.No) (found, _) = ground.Awaits(new(to.X, at.Y + 8, to.Z), 8 + falls);
                if (found == Probe.No) return Probe.Yes;
                if (found == Probe.Later) answer = Probe.Later;
            }
        }
        return answer;
    }
}
