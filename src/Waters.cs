// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How deep the server's water is. Everything that flies measures it the same way.</summary>
internal static class Waters
{
    /// <summary>So many looks up, one on top of the other: a lake of 96 m.</summary>
    private const int Looks = 6;

    /// <summary>Metres of water over a place; 0: it is dry, or nobody can tell.</summary>
    internal static double Over(WorldPosition place) =>
        !Capabilities.Is("queries.water") || !Queries.WaterAvailable ? 0 : Over(place, static at => Queries.WaterDepth(at, Queries.MaxWaterRise));

    /// <param name="looks">One look up from there. Where it doesn't get as far as the surface it answers with its own length, and that is no depth: the next one goes on from its end.</param>
    internal static double Over(WorldPosition place, Func<WorldPosition, WaterReading> looks)
    {
        var deep = 0.0;
        for (var i = 0; i < Looks; i++)
        {
            if (looks(place with { Y = place.Y + deep }) is not { Ok: true, Wet: true } water) break;
            deep += water.Depth;
            if (water.SurfaceFound) break;
        }
        return deep;
    }
}
