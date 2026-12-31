// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The wild horse's body (blocks/wild.json): the same horse as its owner's, one creature for each coat. It is the game's wildlife, so
/// players can hit it, and it has no blow of its own.</summary>
internal static class WildKinds
{
    internal static string CreatureOf(string coat) => Mounts.Of(coat).Kinds.Wild(coat);
    /// <summary>Kiln's note on each of these bodies, so that a server can find them.</summary>
    internal const string Tag = "kiln-warhorse.wild";

    /// <summary>What an animal has in its mouth in its game (<see cref="IPlayLife.Held"/>). In <c>OnLoad</c>; blocks/ knows nothing of the kind.</summary>
    internal static void Define(Logger log, bool packs = false)
    {
        foreach (var mount in Mounts.All)
        {
            if ((mount.Pack is not null) != packs || mount.Wild?.Plays?.Held is not { } held) continue;
            if (packs && Blocks.Find(held.Look, HorseKinds.ModId) is not null) continue;
            try
            {
                // All coats of an animal go by one graph.
                if (Blocks.Find(mount.Kinds.Wild(mount.Coats[0].Key), mount.ModId) is CreatureHandle kind)
                    Blocks.Define(held.Look, new CreatureVisualBlock { Model = held.Model, Point = held.Point, BodyPoints = kind.AttachmentPoints, Offset = held.At, Rotation = held.Turned });
            }
            catch (Exception e) when (e is KilnUnavailableException or BlockError or ArgumentException or InvalidOperationException) { log.Warn($"What a wild {mount.Key} has in its mouth is not to be seen: {e.Message}"); }
        }
    }
}
