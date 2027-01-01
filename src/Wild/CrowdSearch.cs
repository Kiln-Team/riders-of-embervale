// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>A creature near wild animals: near where a herd lives, or near where one of them is now.</summary>
internal readonly record struct Bystander(EntityId Who, bool Home, bool Beside);

/// <summary>
/// Finds the creatures near some places beside the world's step (<see cref="Beside.World"/>). To find them means to go over all creatures of the world, and that took up to three milliseconds of a step.
/// What it finds is where they were a moment ago.
/// </summary>
internal sealed class CrowdSearch
{
    private readonly Beside _beside;
    private readonly Alone _alone;
    private readonly Errand _errand;
    private readonly Func<bool> _can;
    private readonly Func<WorldPosition, double, List<EntityId>, bool> _looks;
    // While a search is under way these are the other thread's.
    private IReadOnlyList<WorldPosition> _homes = [], _places = [];
    private double _reach;
    private readonly List<EntityId> _one = [];
    private readonly Dictionary<EntityId, Bystander> _found = [];
    private bool _knows;

    /// <summary>Used on the thread of <see cref="Beside.World"/> and nowhere else.</summary>
    private static readonly OverCreatures s_game = new();

    /// <param name="what">What the log and the times call it.</param>
    internal CrowdSearch(string what, Func<Logger?> log) : this(Beside.World, log, static () => WorldConcurrent.IsAvailable, s_game.Looks, what) { }

    /// <param name="can">The reads of <paramref name="looks"/> work on this game.</param>
    /// <param name="looks">All creatures in a ball, on the thread beside the game; false when it can't say.</param>
    internal CrowdSearch(Beside beside, Func<Logger?> log, Func<bool> can, Func<WorldPosition, double, List<EntityId>, bool> looks, string what = "The search for creatures")
    {
        (_beside, _can, _looks) = (beside, can, looks);
        _alone = new(what, log) { Side = Side.Beside };
        _errand = new(beside, _alone, Goes);
    }

    /// <summary>On the world's step. False: not in this way here, look in the step.</summary>
    internal bool Asks(IReadOnlyList<WorldPosition> homes, IReadOnlyList<WorldPosition> places, double reach)
    {
        if (!_errand.Free || !_can() || !_beside.Ready()) return false;
        (_homes, _places, _reach) = (homes, places, reach);
        return _errand.Go();
    }

    /// <summary>It is under way: ask again in the next step.</summary>
    internal bool Out
    {
        get
        {
            if (_errand.Out && !_beside.Runs) _beside.Rests();
            return _errand.Out;
        }
    }

    /// <summary>What it found, once it isn't under way any more. Null when it couldn't say: look in the step.</summary>
    internal List<Bystander>? Takes() => _errand.Take() && _knows ? [.. _found.Values] : null;

    /// <summary>The world ends.</summary>
    internal void Forget() => _errand.Forget();

    private void Goes()
    {
        _found.Clear();
        _knows = false;
        _knows = All(_homes, home: true) && All(_places, home: false);
    }

    private bool All(IReadOnlyList<WorldPosition> middles, bool home)
    {
        foreach (var middle in middles)
        {
            _one.Clear();
            if (!_looks(middle, _reach, _one)) return false;
            foreach (var who in _one)
            {
                if (who.IsPlayer) continue;
                var known = _found.GetValueOrDefault(who, new(who, false, false));
                _found[who] = home ? known with { Home = true } : known with { Beside = true };
            }
        }
        return true;
    }

    /// <summary>Over the creatures of the running game: whatever belongs to somebody's side.</summary>
    private sealed class OverCreatures
    {
        private readonly Nearby _near = new();

        internal bool Looks(WorldPosition middle, double reach, List<EntityId> found)
        {
            if (!_near.Finds(new(WorldKind.Server, LiveWild.OfASide) { Center = middle, Radius = reach }, out var near)) return false;
            foreach (var entity in near) found.Add(entity.Id);
            return true;
        }
    }
}
