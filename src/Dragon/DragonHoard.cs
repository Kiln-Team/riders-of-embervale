// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What dead dragons left and nobody has taken yet. The game doesn't save things that lie about, so the world's record does: they are owed until somebody has taken them. They are laid down
/// when somebody comes near, and again when the server has started anew or the game has cleared an empty place; a thing that lies there is never laid down a second time.</summary>
internal sealed class DragonHoard(IDragonsHost host, DragonBook book)
{
    /// <summary>Seconds until a thing is asked for again that didn't come.</summary>
    private const double AsksAgain = 10;

    private sealed class Out(Task<EntityId> making)
    {
        internal Task<EntityId> Making => making;
        /// <summary>Somebody could have taken it when it was last there.</summary>
        internal bool Near;
    }

    private readonly Dictionary<DragonThingRecord, Out> _out = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<DragonThingRecord, double> _later = new(ReferenceEqualityComparer.Instance);
    /// <summary>What belongs to one that still falls or slides: nobody knows yet where it will lie.</summary>
    private DragonLeavesRecord? _held;
    private double _clock;

    /// <summary>A dead one leaves these things. In the record at once, on the ground after <see cref="Let"/>.</summary>
    internal void Owe(IReadOnlyList<(string Item, int Count)> things, WorldPosition at)
    {
        _held = null;
        if (things.Count == 0) return;
        while (book.Record.Leaves.Count >= DragonNumbers.MostLeft) book.Record.Leaves.RemoveAt(0);
        book.Record.Leaves.Add(_held = new() { Things = [.. things.Select(t => new DragonThingRecord { Item = t.Item, Count = t.Count })] });
        Move(at);
    }

    /// <summary>The dead one that still falls is here now.</summary>
    internal void Move(WorldPosition at)
    {
        if (_held is { } pile) (pile.X, pile.Y, pile.Z) = (at.X, at.Y, at.Z);
    }

    /// <summary>It lies still, or its body is gone: this is where its things are.</summary>
    internal void Let(WorldPosition at)
    {
        Move(at);
        _held = null;
    }

    /// <summary>Once a second.</summary>
    internal void Step(double seconds, IReadOnlyList<DragonWatcher> players)
    {
        _clock += seconds;
        foreach (var pile in book.Record.Leaves.ToArray())
        {
            if (ReferenceEquals(pile, _held)) continue;
            Flat here = new(pile.X, pile.Z);
            var nearest = players.Count == 0 ? double.MaxValue : players.Min(p => p.At.To(here));
            for (var i = pile.Things.Count - 1; i >= 0; i--)
                if (Look(pile, i, nearest)) pile.Things.RemoveAt(i);
            if (pile.Things.Count == 0) book.Record.Leaves.Remove(pile);
        }
    }

    /// <returns>Somebody has taken it.</returns>
    private bool Look(DragonLeavesRecord pile, int nth, double nearest)
    {
        var thing = pile.Things[nth];
        if (!_out.TryGetValue(thing, out var it))
        {
            if (nearest > DragonNumbers.DropsWithin || _later.GetValueOrDefault(thing) > _clock || host.Ground(new(pile.X, pile.Y + 2, pile.Z)) is not { } ground) return false;
            // Side by side, not all in one place.
            var yaw = nth * 2.4;
            _out[thing] = new(host.Drop(thing.Item, thing.Count, new(pile.X + Math.Sin(yaw), ground + 1, pile.Z + Math.Cos(yaw))));
            return false;
        }
        if (!it.Making.IsCompleted) return false;
        if (!it.Making.IsCompletedSuccessfully || it.Making.Result.IsNone)
        {
            _out.Remove(thing);
            _later[thing] = _clock + AsksAgain;
            return false;
        }
        var (near, was) = (nearest <= DragonNumbers.TakesWithin, it.Near);
        it.Near = near;
        if (host.There(it.Making.Result)) return false;
        // Gone with nobody beside it: the game has cleared the place, and it is owed again.
        _out.Remove(thing);
        return near || was;
    }

    /// <summary>The server stops, or the mod goes: nothing lies about without it, and all of it stays owed. What somebody took since the last look isn't.</summary>
    internal void Reset()
    {
        foreach (var pile in book.Record.Leaves.ToArray())
        {
            pile.Things.RemoveAll(t => _out.TryGetValue(t, out var it) && it is { Near: true, Making: { IsCompletedSuccessfully: true, Result: { IsNone: false } thing } } && !host.There(thing));
            if (pile.Things.Count == 0) book.Record.Leaves.Remove(pile);
        }
        foreach (var it in _out.Values)
            if (it.Making is { IsCompletedSuccessfully: true, Result: { IsNone: false } thing }) host.TakeBack(thing);
        _out.Clear();
        _later.Clear();
        _held = null;
    }
}
