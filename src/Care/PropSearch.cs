// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// Finds the stable pieces in a large box beside the world's step (<see cref="Beside.World"/>). To find them means to go over all entities of the world, some twenty thousand, and in a base that is done every
/// two seconds. Kiln lets a task do that (<c>WorldConcurrent</c>); the step only reads the few that were found (<see cref="StableProps.Of"/>).
/// One box at a time. What it finds is where things were a moment ago: whoever uses it looks at each again.
/// </summary>
internal sealed class PropSearch
{
    internal enum Answer
    {
        /// <summary>Not in this way here: look in the step.</summary>
        None,
        /// <summary>It is under way: ask for the same box in the next step.</summary>
        Later,
        /// <summary><see cref="Found"/> is the answer, until the next question.</summary>
        Here,
    }

    private readonly Beside _beside;
    private readonly Alone _alone;
    private readonly Errand _errand;
    private readonly Func<bool> _can;
    private readonly Func<WorldPosition, double, Guid[], List<EntityId>, bool> _looks;
    // While a search is under way these are the other thread's.
    private WorldPosition _min, _max;
    private Guid[] _templates = [];
    private readonly List<EntityId> _found = [];
    private bool _knows;

    internal PropSearch(Beside beside, Func<Logger?> log) : this(beside, log, static () => WorldConcurrent.IsAvailable, new OverEntities().Looks) { }

    /// <param name="can">The reads of <paramref name="looks"/> work on this game.</param>
    /// <param name="looks">All entities of these templates in a ball, on the thread beside the game; false when it can't say.</param>
    internal PropSearch(Beside beside, Func<Logger?> log, Func<bool> can, Func<WorldPosition, double, Guid[], List<EntityId>, bool> looks)
    {
        (_beside, _can, _looks) = (beside, can, looks);
        _alone = new("The search for stable pieces", log) { Side = Side.Beside };
        _errand = new(beside, _alone, Goes);
    }

    internal IReadOnlyList<EntityId> Found => _found;

    /// <summary>On the world's step.</summary>
    internal Answer Asks(WorldPosition min, WorldPosition max, Guid[] templates)
    {
        if (_errand.Take() && _min == min && _max == max) return _knows ? Answer.Here : Answer.None;
        // In the step itself it would take longer than the plain way.
        if (!_alone.Goes || !_can() || !_beside.Ready())
        {
            if (!_errand.Free && !_beside.Runs) _beside.Rests();
            return Answer.None;
        }
        if (!_errand.Free) return Answer.Later;
        (_min, _max, _templates) = (min, max, templates);
        return _errand.Go() ? Answer.Later : Answer.None;
    }

    /// <summary>The world ends.</summary>
    internal void Forget() => _errand.Forget();

    private void Goes()
    {
        _found.Clear();
        _knows = false;
        var (middle, reach) = StableProps.Round(_min, _max);
        _knows = _looks(middle, reach, _templates, _found);
    }

    /// <summary>Over the entities of the running game.</summary>
    private sealed class OverEntities
    {
        private readonly Nearby _near = new();

        internal bool Looks(WorldPosition middle, double reach, Guid[] templates, List<EntityId> found)
        {
            if (!_near.Finds(new(WorldKind.Server, "CurrentTransform") { Center = middle, Radius = reach }, out var near)) return false;
            foreach (var entity in near)
            {
                var template = WorldConcurrent.Template(entity);
                if (template.Status == ReadStatus.Unreadable) template = WorldConcurrent.Template(entity);
                // Without a template, or gone since.
                if (template.Status is ReadStatus.Absent or ReadStatus.Stale) continue;
                if (template.Status != ReadStatus.Ok) return false;
                if (Array.IndexOf(templates, template.Value) >= 0) found.Add(entity.Id);
            }
            return true;
        }
    }
}

/// <summary>Asks the running game for entities beside its step. One thread's alone.</summary>
internal sealed class Nearby
{
    /// <summary>So often a search begins anew when something came, went or moved over its edge meanwhile.</summary>
    private const int Tries = 4;

    private ConcurrentEntity[] _near = new ConcurrentEntity[1024];

    /// <summary>False when it can't say. What it found is good until the next question.</summary>
    internal bool Finds(in EntityQuery query, out ReadOnlySpan<ConcurrentEntity> found)
    {
        found = default;
        for (var i = 0; i < Tries; i++)
        {
            var near = WorldConcurrent.Query(query, _near);
            if (near.Status == ReadStatus.TooSmall) _near = new ConcurrentEntity[near.Required + near.Required / 4 + 64];
            if (near.Status is ReadStatus.TooSmall or ReadStatus.Changed or ReadStatus.Unreadable) continue;
            if (near.Status != ReadStatus.Ok) return false;
            found = _near.AsSpan(0, near.Count);
            return true;
        }
        return false;
    }
}
