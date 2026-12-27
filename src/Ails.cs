// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What the moves of mounts leave on enemies beside the hit: held fast, poisoned. It outlives the ride, the rider and the animal: what was done
/// ends by its own time. One for all of them, so that two riders can't keep the same enemy held between them.</summary>
internal sealed class Ails(IBlowHost host)
{
    /// <summary>The longest a move can hold or poison, seconds: the two statuses in blocks/moves.json last no longer.</summary>
    internal const double LongestHold = 10;
    internal const int LongestPoison = 30;
    /// <summary>Seconds between two harms of a poison.</summary>
    private const double Every = 1;

    private sealed record Poisoned(int Amount, double Until, double Next, EntityId By);

    private readonly Dictionary<EntityId, double> _freeFrom = [];
    private readonly Dictionary<EntityId, Poisoned> _poisoned = [];
    private double _now;

    /// <summary>The move hit this one.</summary>
    /// <param name="level">The mount's, and <paramref name="factor"/> what its damage is taken by.</param>
    /// <param name="by">Who the harm counts for.</param>
    internal void Leaves(EntityId foe, KeyMove move, int level, double factor, EntityId by)
    {
        if (move.Holds is { } holds && _freeFrom.GetValueOrDefault(foe) <= _now && host.MayHold(foe))
        {
            _freeFrom[foe] = _now + holds.Again;
            host.Hold(foe, holds.Seconds, by);
        }
        if (move.Poisons is not { } poisons || Balance.Poison(poisons, level, factor) is not (> 0 and var amount)) return;
        host.ShowPoisoned(foe, poisons.Seconds, by);
        // Stung again its time starts over; it isn't poisoned twice.
        var next = _poisoned.TryGetValue(foe, out var running) ? running.Next : _now + Every;
        _poisoned[foe] = new(amount, _now + poisons.Seconds, next, by);
    }

    internal void Tick(double seconds)
    {
        _now += seconds;
        foreach (var (foe, poisoned) in _poisoned.ToArray())
        {
            // A step's rounding must not cost the last one.
            if (poisoned.Next > _now + 1e-6) continue;
            if (!host.IsFoe(foe))
            {
                _poisoned.Remove(foe);
                continue;
            }
            host.Poison(foe, poisoned.Amount, poisoned.By);
            var next = poisoned.Next + Every;
            if (next > poisoned.Until + 1e-6) _poisoned.Remove(foe);
            else _poisoned[foe] = poisoned with { Next = next };
        }
        if (_freeFrom.Count > 64)
            foreach (var (foe, from) in _freeFrom.ToArray())
                if (from <= _now) _freeFrom.Remove(foe);
    }
}
