// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Which bases somebody has been in since the server started: each is named once, when all that is saved of it has had time to be there again.</summary>
internal sealed class BasesSeen
{
    /// <summary>So long somebody has to have been in it without a break: whoever comes back by the flame altar is there before all of it is.</summary>
    internal const long AfterMs = 20_000;

    /// <summary>By the flame altar of each: since when; null: named already.</summary>
    private readonly Dictionary<EntityId, long?> _since = [];

    /// <summary>The base whose turn it is: somebody is in it now. One at a time; null: none.</summary>
    internal PlayerBase? Due(IReadOnlyList<PlayerBase> bases, IReadOnlyList<WildVisitor> visitors, long now)
    {
        foreach (var home in bases)
        {
            if (!visitors.Any(who => home.Contains(who.At)))
            {
                if (_since.TryGetValue(home.Altar, out var left) && left is not null) _since.Remove(home.Altar);
                continue;
            }
            if (!_since.TryGetValue(home.Altar, out var since)) _since[home.Altar] = now;
            else if (since is { } first && now - first >= AfterMs)
            {
                _since[home.Altar] = null;
                return home;
            }
        }
        return null;
    }
}
