// SPDX-License-Identifier: MIT
#pragma warning disable KILNX038  // as for the ride on a wild one (LiveDragonRides)
using Kiln;

namespace WarHorse;

/// <summary>
/// What the fire of the tamed dragons breaks and digs, in the running game: where a blast may go, and the blast itself. A wild one's blows ask it the same (<see cref="LiveHuntGround"/>). The game (a rider's rights in a base) and Kiln's zones have their own say on
/// every one. Where nobody can tell what is there, nothing happens.
/// </summary>
internal sealed class LiveOwnTrench : IOwnDigWorld, IOwnAboutWorld
{
    /// <summary>Metres beside a blast in which a thing that must stay whole keeps it away; a villager from further, for their house.</summary>
    private const double Beside = 1.5, BesideVillager = 8;
    /// <summary>Metres beside a blast in which a thing with a yield keeps its blow on props away: a trunk or a rock reaches further than its middle.</summary>
    private const double BesideYield = 3;
    /// <summary>Seconds a list of villagers is good for. That of the bases costs next to nothing and is read in every step in which a blast asks: one may have been built just now.</summary>
    private const double ListsKept = 5;

    /// <summary>The game's own places with a story or a use. A ruin is none of them.</summary>
    private static readonly HashSet<string> StoryPlaces = ["flame-shrine", "ancient-spire", "fast-travel", "ancient-obelisk", "night-sanctum", "gem-forge", "hollow-halls", "dungeon", "ancient-vault", "tomb", "elixir-well"];

    private readonly LiveWorld _world;
    private readonly LiveDragons _nest;
    private readonly Logger _log;
    private readonly OwnDigs _digs;
    /// <summary>Riders whose flight has its line about a refusal already.</summary>
    private readonly HashSet<EntityId> _told = [];
    /// <summary>Why its fire left something whole in this breath, and how often.</summary>
    private readonly Dictionary<string, int> _why = [];
    private bool _broken;
    private double _now, _listedAt = double.NegativeInfinity, _basesAt = double.NegativeInfinity;
    private List<WorldPosition> _villagers = [];
    private IReadOnlyList<PlayerBase> _bases = [];
    /// <summary>All of them, where <see cref="Vaults"/> is asked: they don't change while the game runs.</summary>
    private HuntStory[]? _stories;
    /// <summary>What stands where a fire comes down.</summary>
    private readonly OwnAbout _about;

    /// <param name="about">Who looks at what stands there, if not as for a tamed dragon's fire.</param>
    internal LiveOwnTrench(LiveWorld world, LiveDragons nest, Logger log, Func<IOwnAboutWorld, OwnAbout>? about = null)
    {
        (_world, _nest, _log) = (world, nest, log);
        (_digs, _about) = (new(this), about?.Invoke(this) ?? new(this));
    }

    /// <summary>What was broken and dug in this step: for whoever shows it.</summary>
    internal IReadOnlyList<OwnBlast> Struck { get; private set; } = [];

    internal void Strikes(EntityId dragon, EntityId rider, in OwnStrike strike) => _digs.Strikes(dragon, rider, strike);
    internal void Forget(EntityId dragon) => _digs.Forget(dragon);
    internal void Expects(EntityId rider, WorldPosition at) => _about.Expects(rider, at);
    /// <summary>What stands there is known just now, so <see cref="Whose"/> can say something.</summary>
    internal bool Knows(WorldPosition at) => _about.Knows(at);
    /// <summary>Whose dragon the lines in the log speak of.</summary>
    internal string Who { get; init; } = "A tamed dragon";
    /// <summary>At a vault, a dungeon, a tomb or a hollow hall this says of each place whether it may be dug (<see cref="HuntVaults"/>). Null: all of their land is left whole.</summary>
    internal Func<WorldPosition, float, HuntDig?, VaultSays>? Vaults { get; init; }

    internal void Ended(EntityId rider)
    {
        _told.Remove(rider);
        _about.Ended(rider);
    }

    /// <summary>The world ends.</summary>
    internal void Reset()
    {
        _digs.Reset();
        _told.Clear();
        _why.Clear();
        _about.Reset();
        (_villagers, _bases, _stories, _listedAt, _basesAt, _broken, Struck) = ([], [], null, double.NegativeInfinity, double.NegativeInfinity, false, []);
    }

    internal void Tick(double seconds, FireDestroys destroys)
    {
        _now += seconds;
        try { _about.Step(seconds, destroys != FireDestroys.Nothing); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Broken(e); }
        List<OwnBlast> struck = [];
        foreach (var (rider, blast) in _digs.Step(seconds, destroys))
        {
            struck.Add(blast);
            try
            {
                _ = Digs(rider, blast);
                BreaksProps(rider, blast);
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Broken(e); }
        }
        Struck = struck;
    }

    public double? Ground(WorldPosition place) => _nest.Ground(place);

    /// <summary>One line for each breath that met anything: without it nobody can say why a fire dug nothing.</summary>
    public void Breathed(EntityId rider, in OwnBreathDug came)
    {
        var why = _why.Count == 0 ? "" : $" ({string.Join(", ", _why.Select(w => $"{w.Key} {w.Value}"))})";
        _why.Clear();
        _log.Info($"A tamed dragon's breath: it met the ground {came.OnGround} times and something standing {came.OnWalls} times; {came.Blasts} blasts, {came.LeftWhole} places left whole{why}, {came.Shallow} with nothing left to take, {came.Late} too late, {came.Unknown} where it wasn't known in time what stands there, {came.UnderHer} times under her own feet, {came.Jumps} jumps; the first blast {came.First:0.00} s after the first touch; {_about.Last.Things} things looked at in {_about.Last.Steps} steps, the longest {_about.Last.Longest:0.0} ms");
    }

    /// <summary>Why the last place was left whole.</summary>
    internal string LastSpared { get; private set; } = "";

    private OwnLand Spares(string why)
    {
        LastSpared = why;
        _why[why] = _why.GetValueOrDefault(why) + 1;
        return OwnLand.Spared;
    }

    public OwnLand Whose(EntityId rider, WorldPosition at, float radius) => Whose(rider, at, radius, null);

    internal OwnLand Whose(EntityId rider, WorldPosition at, float radius, HuntDig? cut)
    {
        try
        {
            if (!Capabilities.Is(EntitySet.Capability) || !Capabilities.Is("gameplay.kinds") || !Gameplay.Available || !Places.Ready) return Spares("the world can't be asked yet");
            // First of all: whatever is asked for a place of which this isn't known would be asked again in the next step.
            if (_about.Near(at, radius + Beside) is not { } beside) return OwnLand.NotYet;
            // A protected zone refuses nobody's blast in any case, whatever it would allow this rider.
            if (Gameplay.IsDeniedInSphere(Gameplay.Unowned, at, radius, GameplayActions.Terraform, out _) || Gameplay.IsDeniedInSphere(Gameplay.Unowned, at, radius, GameplayActions.Break, out _)) return Spares("a protected zone");
            if (_world.Depth(at) > 0.5) return Spares("water");
            var vault = "";
            if (Vaults is null)
            {
                foreach (var place in Places.AllAt(at))
                    if (StoryPlaces.Contains(place.Category)) return Spares($"a place of the story, {place.Category}");
            }
            else if (HuntStories.Keeps(_stories ??= [.. Places.All.Where(static p => StoryPlaces.Contains(p.Category)).Select(static p => new HuntStory(p.Category, p.Position, p.Radius, p.Contains))], at, radius, out vault) is { } kept)
                return Spares($"a place of the story, {kept}");
            Lists();
            foreach (var villager in _villagers)
                if (Far(villager, at) < radius + BesideVillager) return Spares("a villager");
            foreach (var one in beside)
                if (World.Exists(one) && StaysWhole(one)) return Spares("a thing that stays whole");
            if (WhoseBase(rider, at, radius, wild: rider.IsNone) is var whose && whose == OwnLand.Spared) return Spares("somebody else's base");
            // Last of all, for it takes longest.
            return vault.Length == 0 ? whose : Vaults!(at, radius, cut) switch
            {
                VaultSays.NotYet => OwnLand.NotYet,
                VaultSays.Hollow => Spares($"a hollow close under it, {vault}"),
                VaultSays.Walls => Spares($"the walls of a place, {vault}"),
                _ => whose,
            };
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Broken(e);
            return Spares("an error");
        }
    }

    /// <summary>The same for a tree there. An axe fells one beside a villager's house, in the water and at a shrine too, and it grows again: only a protected zone and somebody else's base keep it.</summary>
    internal OwnLand WhoseTree(EntityId rider, WorldPosition foot)
    {
        try
        {
            if (!Capabilities.Is("gameplay.kinds") || !Gameplay.Available) return OwnLand.Spared;
            if (Gameplay.IsDeniedInSphere(Gameplay.Unowned, foot, OwnNumbers.TreeStands, GameplayActions.Break, out _)) return OwnLand.Spared;
            Lists();
            return WhoseBase(rider, foot, OwnNumbers.TreeStands, wild: rider.IsNone);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Broken(e, " fells no tree");
            return OwnLand.Spared;
        }
    }

    IReadOnlyList<EntityId> IOwnAboutWorld.All() => World.Query("CurrentTransform").Entities;
    bool IOwnAboutWorld.Stands(EntityId one, out WorldPosition at) => World.TryGetPosition(one, out at);

    /// <summary>Something that stays whole, or a villager, is nearer to that place than so, as far as anybody has looked. Where the world can't be asked: no.</summary>
    /// <param name="within">No more than <see cref="OwnNumbers.AboutAsks"/>.</param>
    internal bool Precious(WorldPosition at, double within)
    {
        try
        {
            if (!Capabilities.Is(EntitySet.Capability) || !Capabilities.Is("gameplay.kinds") || !Gameplay.Available) return false;
            Lists();
            return _villagers.Exists(villager => Far(villager, at) < within) || _about.Near(at, within)?.Any(static one => World.Exists(one) && StaysWhole(one)) == true;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Broken(e);
            return false;
        }
    }

    /// <summary>An altar, a portal, a place to work or sleep, whatever holds things, and a well.</summary>
    private static bool StaysWhole(EntityId one) =>
        !World.Has(one, "Actor") && (Gameplay.KindOf(one) is InteractionKinds.Altar or InteractionKinds.Portal or InteractionKinds.Station or InteractionKinds.Bed or InteractionKinds.Container
            || World.Has(one, "InventorySetup") || World.Has(one, "FuelSetup"));

    private void Lists()
    {
        if (_basesAt != _now)
        {
            _bases = Capabilities.Is("kiln.build") && Build.Available ? Build.Bases : throw new InvalidOperationException("the bases can't be read");
            _basesAt = _now;
        }
        if (_now - _listedAt < ListsKept) return;
        // A failed look must not leave a partial list marked fresh for the next cut.
        List<WorldPosition> villagers = [];
        foreach (var villager in World.Find("NpcCommon"))
            if (!IsNobodys(villager) && World.Position(villager) is { } at) villagers.Add(at);
        (_villagers, _listedAt) = (villagers, _now);
    }

    /// <summary>The game's wild animals have that part of a villager too: a deer beside the clearing kept all of the ground there as it was (12-25, on the lab's server).</summary>
    private static bool IsNobodys(EntityId one)
    {
        try
        {
            return World.Has(one, "DynamicWildlife")
                && IsNobodys(wildlife: true, World.Has(one, "IsTame"), World.Has(one, "ActiveNpcState"), Capabilities.Is("kiln.creatures") && Creatures.Available ? Creatures.Of(one).Faction : null);
        }
        // Nobody can tell whose it is: then it is somebody's.
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or NotSupportedException or KeyNotFoundException) { return false; }
    }

    /// <summary>A wild animal that belongs to nobody. Not one that is tame, by the game's own mark or by whose side it is on: the game puts its tame ones on a side of their own, and a mod gives a player's companion theirs.</summary>
    /// <param name="side">Null: nobody knows.</param>
    internal static bool IsNobodys(bool wildlife, bool tame, bool villager, Faction? side) => wildlife && !tame && !villager && side is (Faction.Wildlife or Faction.WildBeast);

    /// <summary>Wild where the blast touches no base; the rider's where they may build in every base it touches; else spared.</summary>
    /// <param name="wild">A wild dragon asks: any base counts as one where the rider may build.</param>
    private OwnLand WhoseBase(EntityId rider, WorldPosition at, float radius, bool wild = false)
    {
        var theirs = false;
        foreach (var one in _bases)
        {
            var (x, z) = (Math.Max(0, Math.Abs(at.X - one.Center.X) - one.Half.X), Math.Max(0, Math.Abs(at.Z - one.Center.Z) - one.Half.Z));
            if (x * x + z * z > radius * radius) continue;
            // A wild dragon has no rights anywhere: in a base it brings down what the server lets fire bring down there (OwnTrees).
            if (wild)
            {
                theirs = true;
                continue;
            }
            if (!May(Bases.At(new WorldPosition(one.Center.X, one.Center.Y, one.Center.Z)))) return OwnLand.Spared;
            theirs = true;
        }
        // Kiln's list ends at 64 of them: whatever the game itself finds at the place counts as well.
        if (!theirs && Capabilities.Is(Stations.ReadCapability) && Bases.At(at) is { } more)
        {
            if (!wild && !May(more)) return OwnLand.Spared;
            theirs = true;
        }
        return theirs ? OwnLand.Theirs : OwnLand.Wild;

        bool May(BaseInfo? info) => info is not null && Bases.MayBuildAvailable && Players.Find(rider) is { } player && Bases.MayBuild(player, info).Allowed;
    }

    /// <summary>The ground and what is built of it. Never kept: the land is as it was after a restart. The rider's, so the game holds it to their rights.</summary>
    private async Task Digs(EntityId rider, OwnBlast blast)
    {
        try
        {
            var got = await Terrain.Damage(blast.At, blast.Radius, TerrainStrength.Tnt, new TerrainDamageOptions { Owner = rider });
            if (!got.Ran) Refused(rider, $"{got.Refusal}, {got.Reason}");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Broken(e); }
    }

    /// <summary>
    /// What stands on the ground and is no part of it: furniture, fences, carts. Only a blow of wood, stone and metal damage, from which no creature takes anything. Not where the game would pay the
    /// rider for it (a tree, a rock, an ore: whoever hits one gets its yield) or where a thing drops what it has.
    /// </summary>
    internal void BreaksProps(EntityId rider, in OwnBlast blast)
    {
        if (_about.Near(blast.At, blast.Radius + BesideYield) is not { } near) return;
        var something = false;
        foreach (var one in near)
        {
            if (!World.Exists(one) || World.Has(one, "Actor")) continue;
            if (World.Has(one, "MiningNode") || World.Has(one, "RandomLoot") || World.Has(one, "RandomLootOnDestroy") || World.Has(one, "DestroyOnLoot")) return;
            something |= World.Has(one, "Destructible");
        }
        if (something) _ = Blows(rider, blast);
    }

    private async Task Blows(EntityId rider, OwnBlast blast)
    {
        try
        {
            // The carrier of a fireball: the only kind of blast that reaches things without a faction, and it digs no crater of its own.
            var got = await Explosions.Explode(blast.At, new ExplosionSpec
            {
                Radius = blast.Radius, Owner = rider, Look = ExplosionLook.Fireball, PushBack = PushBack.None, Reaction = HitReaction.None, NoiseRange = 0,
                Damage = new DamageSetup { Wood = OwnNumbers.PropsTake, Stone = OwnNumbers.PropsTake, Metal = OwnNumbers.PropsTake },
            });
            if (!got.Exploded) Refused(rider, $"{got.Refusal}, {got.Reason}");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Broken(e); }
    }

    /// <summary>A refusal of the game or of Kiln is no error: one line in a flight.</summary>
    private void Refused(EntityId rider, string why)
    {
        if (_told.Add(rider)) _log.Info($"{Who}: something was left whole ({why})");
    }

    private void Broken(Exception e, string what = "'s fire digs nothing")
    {
        if (_broken) return;
        _broken = true;
        _log.Warn($"{Who}{what} here: {e.Message}");
    }

    private static double Far(WorldPosition one, WorldPosition other) => Math.Sqrt(Math.Pow(one.X - other.X, 2) + Math.Pow(one.Y - other.Y, 2) + Math.Pow(one.Z - other.Z, 2));
}
