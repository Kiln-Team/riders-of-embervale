// SPDX-License-Identifier: MIT
// Made by art/dragon/rage/wire.py: change it there.
namespace WarHorse;

internal sealed partial class DragonGlow
{
    /// <summary>False: her second look isn't cooked yet, and nobody asks the game for it.</summary>
    internal static bool Cooked => true;
    /// <summary>Her colours, and the model of each with the fire in it, as the cook knows it.</summary>
    internal static (string Name, string Model)[] Raging => [("a", "models/dragon_rage"), ("b", "models/dragon_b_rage")];
}
