// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The fight's own things among the creatures about: the net, the posts, the throwers and whatever else the trap puts down, and the places a dragon is hit at. Her storm lays the ground under them
/// as if they weren't there.
/// </summary>
/// <param name="spawned">What was spawned by a mod and is there still, with what and under which tag.</param>
internal sealed class HuntOwn(Func<IEnumerable<(EntityId Entity, Guid Template, string? Tag)>> spawned)
{
    private readonly Dictionary<EntityId, bool> _is = [];

    /// <summary>A dragon of somebody's own has the same tag as the places one is hit at: those are told by what they are.</summary>
    internal static bool Is(Guid template, string? tag) => tag == TrapMoves.Tag || Array.Exists(DragonTargets.All, t => t.Template == template);

    /// <summary>Who of these is none of them. What was spawned is asked for only when somebody is there who hasn't been asked about.</summary>
    internal List<EntityId> Others(IReadOnlyList<EntityId> near)
    {
        if (!near.All(_is.ContainsKey))
        {
            var own = spawned().Where(static s => Is(s.Template, s.Tag)).Select(static s => s.Entity).ToHashSet();
            foreach (var one in near) _is[one] = own.Contains(one);
        }
        return [.. near.Where(one => !_is[one])];
    }

    /// <summary>Everybody is asked about anew: the game gives the number of a thing that is gone to another.</summary>
    internal void Forgets() => _is.Clear();
}
