// SPDX-License-Identifier: MIT
// The War Horn in play. It is an ability with an item that a use takes nothing of (blocks/items.json): the game raises it to the mouth
// as it does a potion, the horn stays in its slot, and the server casts the ability once. So there is nothing to give back, whatever
// happens to the player or the bag meanwhile. A blow opens the stable window, wherever the player's mount is. It calls nothing: that is the window's.
using Kiln;

namespace WarHorse;

internal sealed class Horn(KitServer server, Logger log)
{
    /// <summary>The horn's name in blocks/items.json; its item is this and ".item".</summary>
    internal const string Block = "war-horn";

    /// <summary>The ability a blow of the horn casts.</summary>
    internal const string Ability = "kiln-warhorse:" + Block;

    internal void Attach() => Events.On<AbilityCastedEvent>(e =>
    {
        if (e.Cast.Ability.Id == Ability) Blown(e.Cast.Caster);
    });

    private void Blown(EntityId player)
    {
        // Heard whether or not a window comes of it.
        HorseSounds.Blown(player);
        try
        {
            if (!server.Open(player)) server.Tell(player, StableReply.No("cmd/no-window"));
        }
        catch (KilnUnavailableException x)
        {
            log.Warn($"War Horn: {x.Message}");
        }
        catch (Exception x)
        {
            log.Error($"War Horn failed: {x}");
        }
    }
}
