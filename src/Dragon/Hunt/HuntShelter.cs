// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// For a few seconds nothing hurts some players: they look at her through a camera that isn't theirs (<see cref="DiveShow"/>). Each hit on them is called off as long as that lasts, and only by the clock: if nobody ever ends it, it is over all the same.
/// </summary>
/// <param name="now">Seconds, by the clock of the wall.</param>
/// <param name="keeps">Calls off every hit on them as long as it is told to, until it is disposed of.</param>
/// <param name="safeFor">An additional timed rule against direct health loss, starting on the first step of the shot.</param>
internal sealed class HuntShelter(Func<double> now, Func<IReadOnlyList<EntityId>, Func<bool>, IDisposable> keeps, Action<string> says,
    Func<EntityId, TimeSpan, IDisposable>? safeFor = null)
{
    private double _from, _till = double.MinValue;
    private IReadOnlyList<EntityId>? _waiting;
    private readonly List<IDisposable> _safe = [];
    private IDisposable? _kept;
    private int _turn;

    internal bool Any => _kept is not null || _waiting is not null || _safe.Count > 0;
    internal bool Complete => _kept is not null && (safeFor is null || _safe.Count > 0);

    internal void For(IReadOnlyList<EntityId> who, double seconds, double after = 0)
    {
        Ends();
        if (who.Count == 0 || !(seconds > 0)) return;
        var from = _from = now() + after;
        if (safeFor is not null) _waiting = who;
        var till = _till = from + seconds;
        var turn = _turn;
        try { _kept = keeps(who, () => turn == _turn && _kept is not null && now() is var at && at >= from && at < till); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or NotSupportedException) { says($"Could not protect against hits during the film shot: {e.Message}"); }
    }

    /// <summary>In every step.</summary>
    internal void Step()
    {
        if (_kept is null && _waiting is null && _safe.Count == 0) return;
        var at = now();
        if (at >= _till) { Ends(); return; }
        if (at < _from || _waiting is not { } who || safeFor is null) return;
        _waiting = null;
        foreach (var player in who)
        {
            var left = _till - now();
            if (left <= 0) break;
            try { _safe.Add(safeFor(player, TimeSpan.FromSeconds(left))); }
            catch (Exception e) when (e is not OutOfMemoryException) { says($"Could not protect a player from the Shroud during the film shot: {e.Message}"); }
        }
    }

    internal void Ends()
    {
        // Even if Kiln cannot remove the old handler, it must stop cancelling hits now.
        _turn++;
        (var kept, _kept) = (_kept, null);
        _waiting = null;
        foreach (var one in _safe)
            try { one.Dispose(); }
            catch (Exception e) when (e is not OutOfMemoryException) { says($"Could not end the film shot's timed protection early: {e.Message}"); }
        _safe.Clear();
        try { kept?.Dispose(); }
        catch (Exception e) when (e is not OutOfMemoryException) { says($"Could not remove the handler after the film shot: {e.Message}"); }
    }
}
