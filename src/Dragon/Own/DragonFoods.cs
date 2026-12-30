// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a tamed dragon eats (raw meats, matching the carnivorous mounts' lists; fatty meat fills more).</summary>
internal static class DragonFoods
{
    /// <summary>Raw game, lean, wolf, bird, dune armadillo (worth 1); raw fatty meat (worth 1.5).</summary>
    internal static readonly IReadOnlyList<(uint Item, double Worth)> All =
    [
        (2512460235, 1.0),
        (1492892444, 1.0),
        (2968802610, 1.0),
        (385885887, 1.0),
        (1460600097, 1.0),
        (2306767560, 1.5),
    ];

    internal static double WorthOf(uint item)
    {
        foreach (var (id, worth) in All)
            if (id == item) return worth;
        return 0;
    }
}
