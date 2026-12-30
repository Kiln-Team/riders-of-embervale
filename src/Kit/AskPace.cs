// SPDX-License-Identifier: MIT
// How often one player's window may ask. The window itself looks once a second and asks once a click, so nobody meets these limits; a
// game that sends more is not our window, and what it sends too much is dropped before it reaches a horse.
using Kiln;

namespace WarHorse;

internal sealed class AskPace
{
    /// <summary>Milliseconds between two looks, and between two things asked of the horse, of one player.</summary>
    internal const long Between = 200;

    /// <summary>A window that asked this recently is open.</summary>
    internal const long Watches = 2500;

    private sealed class Last
    {
        public long Look = long.MinValue / 2, Ask = long.MinValue / 2;
        public bool Calling, AnsweredBusy;
    }

    private readonly Dictionary<EntityId, Last> _players = [];

    /// <summary>Whether this one is let through; it then counts for the next.</summary>
    internal bool Allows(EntityId player, bool look, long now)
    {
        if (!_players.TryGetValue(player, out var last)) _players[player] = last = new Last();
        if (now - (look ? last.Look : last.Ask) < Between) return false;
        if (look) last.Look = now;
        else last.Ask = now;
        return true;
    }

    // One immediate busy answer even if two clicks arrived together. Further
    // repeats are paced as usual and never reach the mount while it is coming.
    internal object? BeginCall(EntityId player, long now, out bool busy)
    {
        var allowed = Allows(player, false, now);
        var last = _players[player];
        busy = last.Calling && (allowed || !last.AnsweredBusy);
        if (busy) last.AnsweredBusy = true;
        if (!allowed || last.Calling) return null;
        last.Calling = true;
        last.AnsweredBusy = false;
        return last;
    }

    // A player slot can have a new occupant by the time the turn ends.
    internal bool FinishCall(EntityId player, object call)
    {
        if (!_players.TryGetValue(player, out var last) || last != call) return false;
        last.Calling = false;
        return true;
    }

    internal bool IsWatching(EntityId player, long now) =>
        _players.TryGetValue(player, out var last) && now - Math.Max(last.Look, last.Ask) < Watches;

    internal void Forget(EntityId player) => _players.Remove(player);

    internal void Clear() => _players.Clear();
}
