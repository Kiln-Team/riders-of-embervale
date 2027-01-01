// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// Who is near a place, for somebody who looks there again and again: a gallop, a trail of fire, a dragon. To find them means to go over all creatures of the world, about a millisecond of a step each time. So
/// they are looked for beside it (<see cref="CrowdSearch"/>), and the answer comes a step or two later. Where that can't be they are looked for in the step, and the answer is there at once.
/// What is found beside the step is everybody who isn't a player: whoever asks looks at each again.
/// </summary>
/// <param name="search">This one's alone; null: always in the step.</param>
/// <param name="plain">The same in the step.</param>
internal sealed class Around(CrowdSearch? search, Func<WorldPosition, double, IReadOnlyList<EntityId>> plain)
{
    private IReadOnlyList<EntityId>? _found;
    private (WorldPosition At, double Reach)? _asked;

    /// <summary>Nothing happens while the last question has no answer yet.</summary>
    internal void Looks(WorldPosition at, double reach)
    {
        if (_asked is not null) return;
        if (search?.Asks([], [at], reach) == true) _asked = (at, reach);
        else _found = plain(at, reach);
    }

    /// <summary>Once for each answer; else null.</summary>
    internal IReadOnlyList<EntityId>? Takes()
    {
        if (_asked is { } asked && !search!.Out)
        {
            _asked = null;
            _found = search.Takes() is { } near ? [.. near.Select(n => n.Who)] : plain(asked.At, asked.Reach);
        }
        var found = _found;
        _found = null;
        return found;
    }

    /// <summary>The world ends.</summary>
    internal void Forget()
    {
        search?.Forget();
        (_asked, _found) = (null, null);
    }
}
