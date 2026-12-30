// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Traps in the running game: whoever holds one asks where it can stand, sets it up and pays for it, and it stands there until its time has come.</summary>
internal sealed class LiveTraps : ITrapDeskHost, ITrapsHost
{
    private readonly LiveWorld _world;
    private readonly LiveHunts _land;
    private readonly Hunts _hunts;
    private readonly Action<EntityId, TrapSays> _says;
    private readonly Logger _log;
    private readonly TrapDesk _desk;
    private readonly StandingTraps _standing;
    private readonly Queue<Action> _soon = [];
    private readonly HashSet<EntityId> _paying = [];
    private readonly HashSet<string> _said = [];
    private TrapsRecord? _book;
    private int _era;

    /// <summary>One stands somewhere.</summary>
    internal bool Any => _standing.Count > 0;

    /// <param name="says">An answer to the game of a player.</param>
    internal LiveTraps(LiveWorld world, LiveHunts land, Hunts hunts, Action<EntityId, TrapSays> says, Logger log)
    {
        (_world, _land, _hunts, _says, _log) = (world, land, hunts, says, log);
        (_desk, _standing) = (new(this), new(this));
    }

    internal void Hear(EntityId player, TrapAsk ask) => _desk.Hear(player, ask);

    /// <summary>A game that doesn't take the key for itself (an old Kiln, a controller nobody can read) casts the item as it would a potion: then the trap is laid ahead of them, as its ghost would stand.</summary>
    internal void Cast(EntityId player)
    {
        if (_land.Stance(player) is not { } stance) return;
        TrapPose pose = new TrapHand(static _ => { }).Aim(stance.At, stance.Looks, null);
        _desk.Hear(player, new(0, pose, true));
    }

    internal void Tick(double seconds)
    {
        while (_soon.TryDequeue(out var then)) then();
        _desk.Tick(seconds);
        _standing.Tick(seconds);
    }

    internal void Reset()
    {
        _era++;
        _soon.Clear();
        _paying.Clear();
        _desk.Forget();
        _standing.Reset();
        _book = null;
    }

    // ---------------------------------------------------------------------------------------------------------- the place

    public double? Ground(WorldPosition place) => _land.Ground(place);
    public bool? Clear(WorldPosition from, WorldPosition to) => _land.Clear(from, to);
    public WorldPosition? Struck(WorldPosition from, WorldPosition to) => _land.Struck(from, to);
    public bool? Deadly(WorldPosition feet) => _land.Deadly(feet);
    public bool NearBase(WorldPosition place) => _land.NearBase(place);
    public IHuntLook Around(WorldPosition min, WorldPosition max) => _land.Around(min, max);
    public void Blocks(in HuntSolid by) => _land.Blocks(by);

    public WorldPosition? FeetOf(EntityId player) => _world.PositionOf(player);
    public bool Holds(EntityId player) => TrapItem.Id is { IsNone: false } trap && PlayerStates.EquipmentOf(player) is { } now && now.Held.Id == trap.Value;

    public TrapVerdict? Refuses(EntityId player, WorldPosition bait) =>
        _land.Sits(player) ? new(TrapNo.Sits)
        : !_land.Builds || !Capabilities.Is("kiln.items") ? new(TrapNo.CantBuild)
        : _paying.Contains(player) || _world.CharacterOf(player) is not { IsNone: false } character ? new(TrapNo.NotReady)
        : _standing.Refuses(character.Text, bait);

    public void Answers(EntityId player, TrapAsk ask, TrapVerdict verdict)
    {
        var says = TrapSays.Of(ask, verdict);
        _says(player, says);
        // It is on their screen below the ghost. Said in chat too when they pressed the key, as nobody else would tell a game that shows no ghost.
        if (ask is not { Sets: true }) return;
        if (_land.Stance(player) is { } stance) _world.Tell(player, new StableReply(false, "trap/said", [TrapWords.Of(says, stance.At, Vector3.Normalize(stance.Looks with { Y = 0 } + Vector3.UnitZ * 1e-4f), (key, args) => Texts.For(player, key, args))]));
        _log.Info($"The trap: not here, {verdict.No}{(verdict.Things is [var thing, ..] ? $", {thing.Name} is in the way" : "")}");
    }

    public void Lays(EntityId player, TrapAsk ask, HuntTrap trap)
    {
        if (_paying.Add(player)) _ = Pay(player, ask, trap, _era);
    }

    /// <summary>First it leaves the bag, then it stands: a trap that couldn't be paid for would be one for nothing.</summary>
    private async Task Pay(EntityId player, TrapAsk ask, HuntTrap trap, int era)
    {
        try
        {
            if (_world.CharacterOf(player) is not { IsNone: false } character) return;
            var paid = await Items.Take(player, TrapItem.Id);
            if (era != _era)
            {
                if (paid.Ok) _log.Warn($"The trap of {character.Text} was paid for while the world ended. It is gone.");
                return;
            }
            if (!paid.Ok)
            {
                _log.Info($"The trap: not laid, it didn't leave the bag: {paid.Reason}");
                return;
            }
            // Somebody else's may have come to stand there in the same moment.
            if (_standing.Refuses(character.Text, trap.Bait) is { } no)
            {
                _standing.Owe(character.Text);
                Answers(player, ask, no);
                return;
            }
            _standing.Lay(character.Text, trap);
            _says(player, TrapSays.Of(ask, new(TrapNo.None, trap), laid: true));
            _world.Tell(player, StableReply.Done("trap/stands"));
            _hunts.Laid(player);
            _log.Info(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"The trap: {character.Text} has set one up at {trap.Bait.X:0} {trap.Bait.Y:0} {trap.Bait.Z:0}"));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("pay", $"A trap can't be set up here: {e.Message}"); }
        finally { _paying.Remove(player); }
    }

    // ------------------------------------------------------------------------------------------------- the traps that stand

    public TrapsRecord? Book
    {
        get
        {
            if (_book is not null) return _book;
            if (!_world.Ready) return null;
            try { return _book = WorldData.Get<TrapsRecord>("traps"); }
            catch (Exception e) when (e is InvalidDataException or InvalidOperationException or KilnUnavailableException)
            {
                Once("record", $"Nobody can set up a trap here, what the world has saved of them can't be read: {e.Message}");
                return null;
            }
        }
    }

    public IReadOnlyList<TrapHunter> Hunters()
    {
        List<TrapHunter> all = [];
        foreach (var player in _world.InGame)
            if (_world.CharacterOf(player) is { IsNone: false } character && _world.PositionOf(player) is { } at) all.Add(new(player, character.Text, at));
        return all;
    }

    public bool Busy => _hunts.Busy || _hunts.Looks || _land.Ridden();
    public void KnotHit(EntityId by) => _hunts.KnotHit(by);
    public void Answer(EntityId player, StableReply line) => _world.Tell(player, line);
    public double Draw() => Random.Shared.NextDouble();

    public ITrapBody Raise(HuntTrap trap, EntityId near, Action<EntityId> cut, Action<EntityId> takes, bool fallen) =>
        // Out of the step of the game in which it was hit, or taken.
        new Body(this, trap, near, _land.NewTrap(trap, near, who => _soon.Enqueue(() => cut(who)), fallen), who => _soon.Enqueue(() => takes(who)), fallen);

    public StableReply? Hunts(HuntTrap trap, ITrapBody body, EntityId by, Action<TrapEnd> ended) => _hunts.At(trap, _land.SceneAt(((Body)body).Pieces, trap, by), by, ended);

    public void Gives(EntityId player, Action<bool> given) => _ = Give(player, given, _era);

    private async Task Give(EntityId player, Action<bool> given, int era)
    {
        var got = false;
        try
        {
            var gift = await Items.GiveOrDrop(player, TrapItem.Id, options: GiveOptions.Notify);
            got = gift.Ok;
            if (!got) _log.Info($"The trap didn't get back into its bag: {gift.Reason}");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("give", $"A trap can't be given back here: {e.Message}"); }
        if (era == _era) given(got);
    }

    private void Once(string about, string line)
    {
        if (_said.Add(about)) _log.Warn(line);
    }

    private sealed class Body(LiveTraps all, HuntTrap trap, EntityId near, TrapInTheWorld pieces, Action<EntityId> takes, bool fell = false) : ITrapBody
    {
        private static readonly OfferOptions s_offer = new() { RangeMeters = TrapNumbers.TakenWithin };
        private bool _fell = fell;
        internal TrapInTheWorld Pieces => pieces;

        public bool? Builds() => pieces.Builds();
        public void Remove() => pieces.Remove();

        public void Falls()
        {
            if (_fell) return;
            _fell = true;
            pieces.Net(HuntNet.OnTheGround);
        }

        public bool Offers(bool on)
        {
            _ = trap;
            var bait = pieces.Bait;
            if (bait.IsNone) return true;
            try
            {
                if (!Kiln.Offers.Available) return true;
                if (!on)
                {
                    _ = Kiln.Offers.Remove(bait);
                    return true;
                }
                // The one before it is still being taken off: Kiln takes no new one in that step.
                if (Kiln.Offers.Status(bait) == OfferStatus.Removing) return false;
                var text = Texts.For(near, "trap/take-down");
                if (System.Text.Encoding.UTF8.GetByteCount(text) is 0 or > 63) text = null;
                if (Kiln.Offers.TryAdd(bait, text, OfferVerbs.Take, a => takes(a.Player), out var why, s_offer) || text is not null && Kiln.Offers.TryAdd(bait, null, OfferVerbs.Take, a => takes(a.Player), out why, s_offer)) return true;
                all.Once("prompt", $"A trap can't be taken down here: {why}");
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { all.Once("prompt", $"A trap can't be taken down here: {e.Message}"); }
            return true;
        }
    }
}
