// SPDX-License-Identifier: MIT
// Made by art/tools/join_armours.py from art/armour/*.json: change it there and run it again.
namespace WarHorse;

internal sealed partial class HorseModels
{
    /// <summary>The horse and the pegasus: the model of each coat without armour, what there is a model of on every one of them, and each coat in the
    /// armour of the first horses.</summary>
    internal static readonly HorseModels Made = new(
    [
        new(new() {
                ["bay"] = "models/tack_bay",
                ["black"] = "models/tack_black",
                ["grey"] = "models/tack_grey",
                ["chestnut"] = "models/tack_chestnut",
                ["cream"] = "models/tack_cream",
            },
            ["t1", "t2", "t3", "t4", "t4-crimson", "t4-violet", "t4-azure", "t4-forest", "t4-gilded", "t5", "t6", "t7", "l1", "l2", "l3", "l4"]),
        new(new() {
                ["pegasus"] = "models/wild_pegasus",
            },
            ["t1", "t2", "t3", "t4", "t5", "t6", "t7", "l1", "l2", "l3", "l4"]),
    ]);
}
