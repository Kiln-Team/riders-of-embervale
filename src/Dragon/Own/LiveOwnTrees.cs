// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The trees the dragons bring down, in the running game. Each gets the one blow that Kiln has for that (<see cref="Harvesting.HitWith"/>), in the rider's name: the fall, the wood and that it grows
/// again are the game's own. One that burnt leaves no wood, else a long fire would leave hundreds of pieces lying; and a wild one's blow is its own and pays nobody. A root that gives skill points
/// gets none, whatever its name is.
/// </summary>
internal sealed class LiveOwnTrees : IOwnTreesWorld
{
    private readonly LiveOwnTrench _trench;
    private readonly Func<WorldPosition, WorldPosition, IHuntLook> _around;
    private readonly Func<WorldPosition, double?> _ground;
    private readonly Logger _log;
    /// <summary>Templates don't change while a world runs: whether one is no tree, though it is a node of wood.</summary>
    private readonly Dictionary<Guid, bool> _keeps = [];
    private bool _said;

    /// <param name="around">Begins a look at what stands between two corners.</param>
    /// <param name="ground">The height of the ground below a place.</param>
    internal LiveOwnTrees(LiveOwnTrench trench, Func<WorldPosition, WorldPosition, IHuntLook> around, Func<WorldPosition, double?> ground, Logger log)
    {
        (_trench, _around, _ground, _log) = (trench, around, ground, log);
        Trees = new(this);
    }

    internal OwnTrees Trees { get; }
    internal Func<WorldPosition, bool>? MayBreak { get; init; }

    /// <summary>A wild one's blows break rocks too, and somebody is told of each that falls (<see cref="LiveHuntGround"/>).</summary>
    internal Action<EntityId>? Down { get; init; }

    /// <summary>A look somebody else asked for: what it finds is known here too, so that nobody goes over the whole world twice.</summary>
    internal IHuntLook Hears(WorldPosition min, WorldPosition max, IHuntLook look) => new Heard(this, min, max, look);

    private sealed class Heard(LiveOwnTrees trees, WorldPosition min, WorldPosition max, IHuntLook look) : IHuntLook
    {
        private bool _told;

        public IReadOnlyList<HuntSolid>? Next()
        {
            var all = look.Next();
            if (all is null || _told) return all;
            _told = true;
            trees.Trees.Knows(min, max, all);
            return all;
        }
    }

    public IHuntLook Around(WorldPosition min, WorldPosition max) => _around(min, max);
    public double? Ground(WorldPosition below) => _ground(below);
    public WorldPosition? Stands(EntityId tree)
    {
        try { return World.Available && World.TryGetPosition(tree, out var at) ? at : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Says(e.Message);
            return null;
        }
    }
    public OwnLand Whose(EntityId rider, WorldPosition foot) => MayBreak?.Invoke(foot) == false ? OwnLand.Spared : _trench.WhoseTree(rider, foot);

    public bool Fells(EntityId dragon, EntityId rider, EntityId tree, bool planted, bool burnt)
    {
        try
        {
            var what = Harvesting.TargetOf(tree);
            if (what.Status is HarvestStatus.Unavailable or HarvestStatus.WrongSide) Says(what.Reason);
            if (!what.Ok || what.Planted && !planted || what.TemplateName is not { } name || Keeps(what.Template)) return false;
            if (!(what.Resource == HarvestResource.Wood && OwnTrees.IsTree(name) || what.Resource == HarvestResource.Stone && Down is not null && OwnTrees.IsRock(name))) return false;
            var hit = Harvesting.HitWith(tree, Blow(dragon, rider, burnt));
            // What is picked by hand stands, and nothing is said of it: there are many of those in a wood.
            if (hit.Status is not (HarvestStatus.Ok or HarvestStatus.NotHarvestable)) Says(hit.Reason);
            if (hit.Ok) Down?.Invoke(tree);
            return hit.Ok;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Says(e.Message);
            return false;
        }
    }

    /// <summary>Whose blow it is, and whether it leaves the wood.</summary>
    internal static HarvestHit Blow(EntityId dragon, EntityId rider, bool burnt) => new() { By = rider.IsNone ? dragon : rider, Drops = burnt || rider.IsNone ? HarvestDrops.None : HarvestDrops.Normal };

    /// <summary>The roots of the Shroud and of the Elixir Wells teach whoever strikes them, once: the game's own mark for that is on them.</summary>
    private bool Keeps(Guid? template)
    {
        if (template is not { } id) return true;
        if (_keeps.TryGetValue(id, out var keeps)) return keeps;
        try { keeps = Content.Templates.Get(id) is not { } data || data.GetJson("MiningNodeKnowledge") is not null; }
        // It has no such mark.
        catch (KeyNotFoundException) { keeps = false; }
        return _keeps[id] = keeps;
    }

    public void Shows(WorldPosition at, Vector3 way, float size, double after) => DragonShows.Tell(new DragonFellsWord(at, way, size, (float)after));

    public void Felled(EntityId rider, in OwnFelled came) =>
        _log.Info($"{(rider.IsNone ? "A wild dragon's visit" : "A tamed dragon's ride")}: {came.ByBody} trees fell to her body and {came.ByFire} to her fire; {came.Spared} stand because of whose the land is, {came.NoTree} because they are no trees to fell, {came.Late} came too late.");

    private void Says(string? why)
    {
        if (_said) return;
        _said = true;
        _log.Warn($"A dragon fells no tree here: {why}");
    }
}
