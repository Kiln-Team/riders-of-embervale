// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What of the game's world the horses like, for whoever asks about them alone (the labs). Each animal has it in its own file (<see cref="WildLife"/>).</summary>
internal static class HorseCountry
{
    internal static IReadOnlySet<string> Avoids => Mounts.Default.Wild!.Avoids;
    internal static IReadOnlySet<uint> Earth => Mounts.Default.Wild!.Ground;

    /// <summary>Whether what a ray hit is ground that they live on.</summary>
    /// <param name="digs">What one digs out of a material; null while that isn't known: then it is what no player builds with.</param>
    /// <param name="makesDo">What else it is content with there; null: nothing.</param>
    internal static bool IsEarth(VoxelRayHit hit, WildLife life, Func<int, uint?>? digs, MakesDo? makesDo = null)
    {
        var cell = hit.Voxel & 0xFF;
        return digs is null ? cell is > 0 and < 128 : digs(cell) is { } item && (life.Ground.Contains(item) || makesDo?.Ground.Contains(item) == true);
    }
}
