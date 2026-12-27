// SPDX-License-Identifier: MIT
// Made by art/trap/moves.py: change it there.
namespace WarHorse;

internal static partial class TrapMoves
{
    /// <summary>False: the net and the posts that move aren't cooked yet, and nobody asks the game for them.</summary>
    internal static bool Cooked => true;
    /// <summary>Her colours, and the model of each with the net on her, and with half of it.</summary>
    internal static (string Name, string Whole, string Half)[] Worn => [("a", "models/dragon_net", "models/dragon_net_half"), ("b", "models/dragon_b_net", "models/dragon_b_net_half")];
    /// <summary>The net by itself, once it is torn.</summary>
    internal const string Rags = "models/trap/net_rags";
}
