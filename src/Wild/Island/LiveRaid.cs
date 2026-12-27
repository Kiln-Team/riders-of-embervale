// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The game's creatures that have come for one of ours: put into the world, never saved, told to go for it, and gone with this. They leave nothing and nobody learns from them: what is won is the animal, and lost
/// raids are no harvest.</summary>
/// <param name="level">The level they are given; null: the game's own for them.</param>
/// <param name="raiders">Those of every raid: nobody makes peace between them and what they came for.</param>
/// <param name="spoils">Whose bodies hold nothing.</param>
/// <param name="seen">Whether somebody has that place before their eyes.</param>
internal sealed class LiveRaid(LiveWorld world, EntityId body, int? level, HashSet<EntityId> raiders, RaiderSpoils spoils, Func<WorldPosition, bool> seen, Logger log) : IRaid
{
    private const string Tag = "kiln-warhorse.raider";
    /// <summary>Seconds one of them is held to what it came for (it is told anew before they are over: <see cref="RaiderAim.AgainMs"/>), and for which it takes that to be an enemy.</summary>
    private const double Holds = 3, Enemies = 30;
    /// <summary>So long one that has just come may not be in the game's lists yet.</summary>
    private const long ComesWithinMs = 5000;
    /// <summary>Metres from what they came for to which they go after a player.</summary>
    private const double Follows = 40;
    /// <summary>
    /// What makes them go for it from where they come into the world. The game holds them to a target, and still they stroll until they have SEEN it: their own eyes reach about 20 metres, less at night and out of the water,
    /// and never through a bank, and it lies in a hollow behind one (isle-2 and isle-3: the first of them saw it after 4 seconds, others after 37 or never; once they had, they ran there in 5 to 15). So they need neither a free
    /// line nor a way that is known, go for it from as far as they see (more than 64 metres there is not), and forget nothing.
    /// The game lets one enemy have its turn, the others wait at a distance of their own, here 8 to 9 metres off, and it can be a long wait (isle-4): they all go as near as the one.
    /// </summary>
    private static readonly (string Path, string Value)[] Awake =
    [
        ("combatCommitmentSetup.view.range", "60"), ("combatCommitmentSetup.view.nightRangeFactor", "1"), ("combatCommitmentSetup.view.waterRangeFactor", "1"), ("combatCommitmentSetup.view.coneHalfAngle", "180"),
        ("combatCommitmentSetup.checks.lineOfSight", "false"), ("combatCommitmentSetup.checks.pathToTarget", "false"),
        ("combatCommitmentSetup.gain.inRange.range", "60"), ("combatCommitmentSetup.gain.inRange.rangeWhileMoving", "60"), ("combatCommitmentSetup.gain.inRange.commitment", "5"),
        ("combatCommitmentSetup.loss.outOfSight", "0"), ("combatCommitmentSetup.loss.unreachable", "0"),
        ("combatSetup.maxNonPlayerTargetDistance", "100"),
        ("combatSetup.preferedDistance", "1.5"), ("combatSetup.preferedDistanceVariation", "0.5"), ("combatSetup.preferedDistanceEngaged", "1.5"), ("combatSetup.preferedDistanceEngagedVariation", "0.5"),
        ("combatSetup.preferedDistanceInWater", "1.5"), ("combatSetup.preferedDistanceInWaterVariation", "0.5"),
    ];
    /// <summary>What makes them leave: they see nobody, forget at once whom they were after, and go right back to where they are at home.</summary>
    private static readonly (string Path, string Value)[] Done =
    [
        ("combatCommitmentSetup.view.range", "0.5"), ("combatCommitmentSetup.gain.inRange.range", "0.1"), ("combatCommitmentSetup.gain.inRange.rangeWhileMoving", "0.1"),
        ("combatCommitmentSetup.loss.outOfSight", "100000"), ("homeZoneSetup.radius", "3"),
    ];
    /// <summary>One that leaves is looked for so often, and goes in the end where somebody sees it too: it may have no way back.</summary>
    internal const long LeavesMs = 45_000;
    private const long LooksMs = 500;
    /// <summary>What would keep them from it: to threaten it first, to go round it in a circle and wait for their turn, and to go back to where they came from. And to stroll or to look about before they have seen it: they come
    /// into the world with their eyes on it, and one whose stroll led the other way had it behind its back, never saw it and was 38 metres off after ten seconds (many-1).</summary>
    private const EnemyFeatures Idles = EnemyFeatures.UseTaunt | EnemyFeatures.Prowl | EnemyFeatures.Circling | EnemyFeatures.RunAround | EnemyFeatures.ReturnHome | EnemyFeatures.FleeHome
        | EnemyFeatures.Roaming | EnemyFeatures.IdleTurn | EnemyFeatures.Patrol | EnemyFeatures.Investigate;

    private sealed class One(EntityId id, WorldPosition from, double reach)
    {
        private EntityRef _ref;
        internal EntityId Id => id;
        /// <summary>Where it came into the world.</summary>
        internal WorldPosition From => from;
        internal double Reach => reach;
        internal EntityRef Ref => _ref.HasSerial ? _ref : _ref = EntityRef.Of(id);
        internal readonly RaiderAim Aim = new();
        internal readonly RaiderWay Way = new();
        /// <summary>The game has known it.</summary>
        internal bool Seen;
        internal readonly long Since = Environment.TickCount64;
    }

    private readonly List<One> _there = [];
    private IDisposable? _hits;
    private int _heard;
    private int _coming;
    private bool _over, _said, _dim;
    /// <summary>How many were at it in the step before.</summary>
    private int _near;

    public void Comes(string kind, WorldPosition at, double reach)
    {
        _coming++;
        _ = Spawns();

        async Task Spawns()
        {
            try
            {
                var toward = world.PositionOf(body) is { } there ? (float)(Math.Atan2(there.X - at.X, there.Z - at.Z) * 180 / Math.PI) : 0;
                var id = await Creatures.Spawn(kind, at, toward, new CreatureSpawnOptions { Tag = Tag, Flags = SpawnFlags.Transient, DespawnOnUnload = true });
                if (id.IsNone) return;
                spoils.None(id, Known(id), Environment.TickCount64);
                var one = new One(id, at, reach);
                if (_over) Goes(one);
                else
                {
                    _there.Add(one);
                    raiders.Add(id);
                    var creature = Creatures.Of(id);
                    if (level is { } high) creature.Level = high;
                    Wakes(creature);
                    (creature.XpFactor, creature.Loot.Disabled) = (0, true);
                }
            }
            catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"An enemy didn't come for a wild animal: {e.Message}"); }
            finally { _coming--; }
        }
    }

    public (int Alive, int Near) Count()
    {
        var (alive, near) = (_coming, 0);
        var there = world.PositionOf(body);
        Listens();
        foreach (var one in _there)
        {
            if (one.Way.GivenUp) continue;
            var now = Environment.TickCount64;
            var (exists, creature) = Look(one);
            one.Seen |= exists == true;
            if (!Lives(exists, creature?.Dead, one.Seen, now - one.Since)) continue;
            alive++;
            if (creature is null) continue;
            try
            {
                if (one.Aim.Asks(Stays, now - one.Since, creature.State == EnemyState.Combat)) Sends(one, there);
                if (there is not { } it || world.PositionOf(one.Id) is not { } at) continue;
                var far = at.DistanceTo(it);
                // One that is after a player leaves the shell alone.
                var (busy, strikes) = (!one.Aim.Foe.IsNone, one.Aim.Foe.IsNone && far <= one.Reach);
                if (strikes) near++;
                if (!one.Way.Goes(far, busy || strikes || _near > 0, now - one.Since)) continue;
                alive--;
                log.Debug($"An enemy of a wild animal finds no way to it and leaves: {far:0.0} m from it, at {at}.");
                Leaves(one);
            }
            // They would stroll about, or go for the nearest player, and nobody knew why.
            catch (Exception e) when (!_said && e is (KilnUnavailableException or NotSupportedException))
            {
                _said = true;
                log.Warn($"The enemies that have come for a wild animal can't be told whom to go for: {e.Message}");
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException or NotSupportedException) { log.Debug($"An enemy of a wild animal: {e.Message}"); }
        }
        _near = near;
        return (alive, near);
    }

    /// <summary>It knows what it has come for, from the step it is there.</summary>
    private void Wakes(CreatureRef creature)
    {
        if (Minds(creature, Awake, () => creature.Features.Disable(Idles)) is not { } why || _dim) return;
        _dim = true;
        log.Warn($"The enemies that have come for a wild animal see no farther than the game lets them, and may stroll about: {why}");
    }

    /// <summary>Each of its own settings by itself: what this game doesn't know keeps none of the others from it. Null: all of them are set.</summary>
    private static string? Minds(CreatureRef creature, (string Path, string Value)[] settings, Action features)
    {
        string? why = null;
        foreach (var (path, value) in settings) Tries(() => creature.Ai.Set(path, value));
        Tries(features);
        return why;

        void Tries(Action sets)
        {
            try { sets(); }
            catch (Exception e) when (e is KilnUnavailableException or NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException) { why ??= e.Message; }
        }
    }

    /// <summary>Whether it is in the world, and what the game says of it. Null: it can't say in this step.</summary>
    private (bool? Exists, CreatureInfo? Creature) Look(One one)
    {
        try
        {
            if (!one.Ref.IsAlive) return (false, null);
            return (true, Creatures.Of(one.Id).Inspect());
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            log.Debug($"An enemy of a wild animal: {e.Message}");
            return (null, null);
        }
    }

    /// <summary>Who has that number now. Nobody: there is none any more, or the game can't say in this step; asked for one that has just come, that must not keep it from the list of those that are taken away again.</summary>
    internal static EntityRef Known(EntityId id)
    {
        try { return EntityRef.Of(id); }
        catch (KilnUnavailableException) { return EntityRef.None; }
    }

    /// <summary>Whether one of them still has to be reckoned with. Only what the game says is dead or gone is: taking silence for that as well, the animal was won in the step after the last of them had come. One of
    /// whom the game never says anything holds it in its shell no longer than <see cref="IslandLife.GivesUp"/>.</summary>
    /// <param name="exists">Null: the game can't say in this step. So with <paramref name="dead"/>.</param>
    /// <param name="seen">The game has known it before.</param>
    /// <param name="ago">Milliseconds since it came.</param>
    internal static bool Lives(bool? exists, bool? dead, bool seen, long ago) => dead != true && (exists != false || !seen && ago < ComesWithinMs);

    private void Sends(One one, WorldPosition? there)
    {
        var creature = Creatures.Of(one.Id);
        if (!one.Aim.Foe.IsNone)
        {
            creature.PreferTarget(one.Aim.Foe, Holds);
            return;
        }
        if (Capabilities.Is("kiln.npcai") && Factions.Available) Factions.RelatePair(one.Id, body, Relation.Hostile, Enemies);
        // Home is where it was told to go: it doesn't walk back to where it came into the world.
        if (there is { } it) creature.Command.MoveTo(it);
        creature.PreferTarget(body, Holds);
    }

    /// <summary>Whether a player whom one of them is after is alive and not far from here.</summary>
    private bool Stays(EntityId player) =>
        world.PositionOf(player) is { } at && (world.PositionOf(body) is not { } it || at.DistanceTo(it) <= Follows) && !(world.TryGetHealth(player, out var health) && health.Current <= 0);

    /// <summary>Hears who strikes them, from each of them on.</summary>
    private void Listens()
    {
        if (_heard == _there.Count || !world.CombatReady) return;
        _hits?.Dispose();
        _hits = Events.On<EntityHurtEvent>(e =>
        {
            if (e.Amount > 0) _there.Find(one => one.Id == e.Target)?.Aim.Struck(e.OwnerPlayer);
        }, EventFilter.ForEntities(_there.Select(one => one.Id)));
        _heard = _there.Count;
    }

    /// <summary>It has no more business here: it runs back to where it came from, and is gone as soon as nobody sees it.</summary>
    private void Leaves(One one)
    {
        // From here on nobody holds it to anything, and there is peace between it and the animals as with every other creature.
        raiders.Remove(one.Id);
        _ = Runs();

        async Task Runs()
        {
            try
            {
                var creature = Creatures.Of(one.Id);
                var why = Minds(creature, Done, () =>
                {
                    creature.Features.Reset();
                    creature.Features.Disable(EnemyFeatures.Prowl | EnemyFeatures.Circling | EnemyFeatures.RunAround | EnemyFeatures.Investigate | EnemyFeatures.Awareness | EnemyFeatures.CallForHelp);
                    creature.Features.Enable(EnemyFeatures.ReturnHome | EnemyFeatures.FleeHome | EnemyFeatures.Run);
                    creature.Command.MoveTo(one.From);
                    creature.ReleaseTarget();
                    creature.ForgetTarget(body);
                    if (!one.Aim.Foe.IsNone) creature.ForgetTarget(one.Aim.Foe);
                    if (Capabilities.Is("kiln.npcai") && Factions.Available) Factions.RelatePair(one.Id, body, Relation.Neutral, Enemies);
                });
                if (why is not null) log.Debug($"An enemy of a wild animal isn't told to leave: {why}");
                for (long since = Environment.TickCount64, next = since; ;)
                {
                    var now = Environment.TickCount64;
                    if (now >= next)
                    {
                        next = now + LooksMs;
                        var (exists, about) = Look(one);
                        if (exists == false || about is { Dead: true }) return;
                        if (now - since >= LeavesMs || world.PositionOf(one.Id) is not { } at || !seen(at)) break;
                    }
                    await world.NextStep();
                }
                Goes(one);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { log.Debug($"An enemy of a wild animal stays: {e.Message}"); }
        }
    }

    /// <summary>Whoever of them lives goes; whoever was killed lies there.</summary>
    private void Goes(One one)
    {
        if (Look(one).Creature is { Dead: true }) return;
        try
        {
            if (Capabilities.Is("spawn.destroy")) Spawn.DestroyIfAlive(one.Ref);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { log.Debug($"An enemy of a wild animal stays: {e.Message}"); }
    }

    public void BreaksOff() => Ends(Leaves);

    public void Dispose() => Ends(one =>
    {
        raiders.Remove(one.Id);
        Goes(one);
    });

    private void Ends(Action<One> each)
    {
        if (_over) return;
        _over = true;
        _hits?.Dispose();
        foreach (var one in _there)
        {
            var (exists, creature) = Look(one);
            // A body that held something is gone by now (RaiderSpoils), and its number may be somebody else's: they would be told to leave in its place.
            if (!one.Way.GivenUp && Lives(exists, creature?.Dead, one.Seen, Environment.TickCount64 - one.Since)) each(one);
            else raiders.Remove(one.Id);
        }
        _there.Clear();
    }
}

/// <summary>
/// Whose bodies hold nothing. Kiln's switch takes only what a creature leaves by chance: what is on its kind's own list lay in the body all the same (last-1). It says so when a body has turned into a bag, or a bag has
/// come to lie beside it, up to half a minute after the death, when the raid may long be over: so this is kept by itself, and a while longer than any raid lasts.
/// </summary>
internal sealed class RaiderSpoils
{
    internal const long KeptMs = 15 * 60_000;
    private readonly Dictionary<EntityId, (EntityRef Who, long Since)> _of = [];

    /// <param name="who">The same one with its serial; none: the game couldn't tell it.</param>
    internal void None(EntityId raider, EntityRef who, long now)
    {
        foreach (var (id, one) in _of)
            if (now - one.Since > KeptMs) _of.Remove(id);
        _of[raider] = (who, now);
    }

    /// <summary>Whether what has come of this death is to go. There can be more than one bag of one death.</summary>
    /// <param name="dead">Whose death it was.</param>
    /// <param name="has">Who has that number now: numbers are given anew. Nobody, once the body has gone and left a bag beside it.</param>
    internal bool Takes(EntityId dead, EntityRef has, long now) =>
        _of.TryGetValue(dead, out var one) && (has.HasSerial && one.Who.HasSerial ? has == one.Who : now - one.Since <= KeptMs);

    internal void Clear() => _of.Clear();
}

/// <summary>
/// Whether one of them still gets anywhere. One had strolled onto a cliff 20 metres off, stood there, and held the animal in its shell for two and a half minutes (isle-3): who comes no nearer for a while has given up.
/// </summary>
internal sealed class RaiderWay
{
    /// <summary>So long it may come no nearer, and what counts as nearer, in metres.</summary>
    internal const long StuckMs = 10_000;
    internal const double Nearer = 1;
    private double _best = double.PositiveInfinity;
    private long _at;

    internal bool GivenUp { get; private set; }

    /// <summary>True: it gives up in this step.</summary>
    /// <param name="far">Metres to what it came for.</param>
    /// <param name="busy">It is at it, or after a player, or another one is at it and this one may be waiting for its turn (isle-4).</param>
    /// <param name="ago">Milliseconds since it came.</param>
    internal bool Goes(double far, bool busy, long ago)
    {
        if (busy || far < _best - Nearer) (_best, _at) = (far, ago);
        return !GivenUp && (GivenUp = ago - _at >= StuckMs);
    }
}

/// <summary>
/// Whom one of them goes for. What it came for, and it is held to that: only told that it is an enemy, it strolled about for 20 seconds and took the nearest player then (isle-1). Whoever strikes it has it on them, this one
/// alone, for as long as they are there.
/// </summary>
internal sealed class RaiderAim
{
    /// <summary>Whoever fights is told again after so long; whoever stands there yet, much sooner: the game may take the first word for nothing, and drops whom one of them doesn't see.</summary>
    internal const long AgainMs = 2000, SoonMs = 500;
    private long _asksAt;

    /// <summary>The player it goes for; none: what it came for.</summary>
    internal EntityId Foe { get; private set; }

    internal void Struck(EntityId by)
    {
        if (by.IsNone || by == Foe) return;
        (Foe, _asksAt) = (by, 0);
    }

    /// <summary>Whether it has to be told now whom it goes for.</summary>
    /// <param name="there">Whether a player is still there to be gone for.</param>
    /// <param name="ago">Milliseconds since it came.</param>
    /// <param name="fights">The game has it fighting.</param>
    internal bool Asks(Func<EntityId, bool> there, long ago, bool fights)
    {
        if (!Foe.IsNone && !there(Foe)) (Foe, _asksAt) = (EntityId.None, 0);
        if (ago < _asksAt) return false;
        _asksAt = ago + (fights ? AgainMs : SoonMs);
        return true;
    }
}
