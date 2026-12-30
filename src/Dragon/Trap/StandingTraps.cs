// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The pieces of one trap in the game.</summary>
internal interface ITrapBody
{
    /// <summary>One step of putting it up. True: all of it is there. Null: it can't be put up.</summary>
    bool? Builds();
    /// <summary>The net comes down, and nobody is in it.</summary>
    void Falls();
    /// <summary>The prompt at the bait, with which it is taken down again. False: it isn't there now, and has to be asked for again.</summary>
    bool Offers(bool on);
    void Remove();
}

/// <summary>How a hunt at a trap ended.</summary>
internal enum TrapEnd : byte
{
    /// <summary>A dragon was at it: it is used up.</summary>
    Used,
    /// <summary>None came.</summary>
    NoneCame,
    /// <summary>Somebody hit the knot before one was there.</summary>
    FellEarly,
    /// <summary>An admin ended it, or the hunts have stopped.</summary>
    Stopped,
}

/// <summary>Somebody in the game.</summary>
internal readonly record struct TrapHunter(EntityId Entity, string Character, WorldPosition At);

/// <summary>What the standing traps ask the running server (<see cref="LiveTraps"/>).</summary>
internal interface ITrapsHost
{
    /// <summary>Null as long as the world's record can't be read.</summary>
    TrapsRecord? Book { get; }
    IReadOnlyList<TrapHunter> Hunters();
    bool NearBase(WorldPosition place);
    /// <param name="cut">Somebody hit the knot.</param>
    /// <param name="takes">Somebody took the prompt at the bait.</param>
    /// <param name="fallen">The net has fallen already: put it on the ground, without its cores.</param>
    ITrapBody Raise(HuntTrap trap, EntityId near, Action<EntityId> cut, Action<EntityId> takes, bool fallen);
    /// <summary>One trap is being hunted at, or somebody rides a dragon: there is only one at a time. That isn't worth a word.</summary>
    bool Busy { get; }
    /// <summary>A dragon has smelled it: the hunt begins. Not null: why none comes.</summary>
    StableReply? Hunts(HuntTrap trap, ITrapBody body, EntityId by, Action<TrapEnd> ended);
    /// <summary>The knot of the trap that is hunted at.</summary>
    void KnotHit(EntityId by);
    /// <summary>A trap into their bag, or at their feet.</summary>
    void Gives(EntityId player, Action<bool> given);
    void Answer(EntityId player, StableReply line);
    double Draw();
}

/// <summary>
/// The traps that players have set up. Each stands until a dragon has been at it or somebody takes it down. What the world keeps is where it stands; its pieces are in the game only while somebody is near, because the
/// game keeps none of them outside a base. So a restart, or an evening on which nobody comes by, does nothing to it.
/// </summary>
internal sealed class StandingTraps(ITrapsHost host)
{
    private sealed class Standing(TrapRecord record)
    {
        internal TrapRecord Record => record;
        internal HuntTrap Trap { get; } = record.Trap();
        internal ITrapBody? Body;
        internal bool Stands, Offered, Hunted;
        internal double Alone, Builds, Again;
        internal int Failed;
        /// <summary>For whom a dragon was called.</summary>
        internal EntityId By;
        /// <summary>Its owner has been told that none comes.</summary>
        internal bool Said;
    }

    private readonly List<Standing> _all = [];
    private TrapsRecord? _book;
    private double _owes;
    private readonly HashSet<string> _giving = [];

    internal int Count => _all.Count;

    /// <summary>Why this player can't have a trap at that place: theirs stands already, or another is too near.</summary>
    internal TrapVerdict? Refuses(string character, WorldPosition bait)
    {
        if (!Opens()) return new(TrapNo.NotReady);
        if (_all.Find(t => t.Record.Owner == character) is { } theirs) return new(TrapNo.YoursStands, Where: theirs.Record.Bait, Much: Along(theirs.Record.Bait, bait));
        foreach (var other in _all)
            if (Along(other.Record.Bait, bait) is var far && far < TrapNumbers.Apart) return new(TrapNo.NearTrap, Where: other.Record.Bait, Much: far);
        return null;
    }

    /// <summary>A new one; it has been paid for.</summary>
    internal void Lay(string character, HuntTrap trap)
    {
        if (!Opens()) throw new InvalidOperationException("the world's record of the traps isn't there");
        var record = TrapRecord.Of(character, trap, Smells());
        _book!.Traps.Add(record);
        _all.Add(new(record));
    }

    /// <summary>One more trap goes back into their bag as soon as there is a way.</summary>
    internal void Owe(string character)
    {
        if (Opens()) _book!.Owed[character] = _book.Owed.GetValueOrDefault(character) + 1;
    }

    private double Smells() => TrapNumbers.SmellsLeast + (TrapNumbers.SmellsMost - TrapNumbers.SmellsLeast) * Math.Clamp(host.Draw(), 0, 1);

    private bool Opens()
    {
        if (_book is not null) return true;
        if (host.Book is not { } book) return false;
        (book.Traps ??= []).RemoveAll(t => t is not { Sound: true });
        book.Owed ??= [];
        foreach (var record in book.Traps) _all.Add(new(record));
        _book = book;
        return true;
    }

    /// <summary>The world ends, or the mod goes: the pieces go, the record stays.</summary>
    internal void Reset()
    {
        foreach (var one in _all) Lowers(one);
        _all.Clear();
        _giving.Clear();
        _book = null;
    }

    internal void Tick(double seconds)
    {
        if (!Opens()) return;
        if (_all.Count == 0 && _book!.Owed.Count == 0) return;
        var hunters = host.Hunters();
        PaysBack(hunters, seconds);
        foreach (var one in _all.ToArray()) Tick(one, hunters, seconds);
    }

    private void Tick(Standing one, IReadOnlyList<TrapHunter> hunters, double seconds)
    {
        if (one.Hunted) return;
        TrapHunter? nearest = null;
        var near = double.MaxValue;
        foreach (var hunter in hunters)
            if (hunter.At.DistanceTo(one.Record.Bait) is var far && far < near) (nearest, near) = (hunter, far);

        one.Again -= seconds;
        if (one.Body is null)
        {
            if (near > TrapNumbers.RaisedWithin || one.Again > 0 || nearest is not { } first) return;
            one.Body = host.Raise(one.Trap, first.Entity, by => Cut(one, by), by => TakesDown(one, by), one.Record.Fallen);
            (one.Builds, one.Alone) = (0, 0);
        }
        if (!one.Stands)
        {
            var stands = one.Body.Builds();
            if (stands is null || stands is false && (one.Builds += seconds) > TrapNumbers.RaisesIn) Fails(one, hunters);
            else one.Stands = stands.Value;
            if (!one.Stands) return;
        }
        one.Alone = near > TrapNumbers.GoneBeyond ? one.Alone + seconds : 0;
        if (one.Alone > TrapNumbers.GoneAfter)
        {
            Lowers(one);
            return;
        }
        if (!one.Offered) one.Offered = one.Body.Offers(true);
        if (one.Record.Fallen || near > HuntNumbers.AloneWithin || nearest is not { } by) return;

        one.Record.Smells -= seconds;
        if (one.Record.Smells > 0 || host.Busy) return;
        // It is for its owner that she comes, if they are here.
        foreach (var hunter in hunters)
            if (hunter.Character == one.Record.Owner && hunter.At.DistanceTo(one.Record.Bait) <= HuntNumbers.AloneWithin) by = hunter;
        // A base that was built beside it since.
        var why = host.NearBase(one.Record.Bait) ? StableReply.No("trap/base-now", HuntNumbers.FromBase) : host.Hunts(one.Trap, one.Body, by.Entity, how => Ends(one, how));
        if (why is { } no)
        {
            one.Record.Smells = TrapNumbers.SmellsAgain;
            Says(one, by.Entity, no.Key == "trap/base-now" ? no : StableReply.No("trap/none-comes"));
            return;
        }
        (one.Hunted, one.By, one.Offered) = (true, by.Entity, false);
        // What the world has saved of it from now on is a new one: a restart in the middle of the hunt leaves it standing, and no dragon smells it the moment somebody comes by.
        one.Record.Smells = Smells();
        one.Body.Offers(false);
    }

    /// <summary>Once for each trap: else it would be said every minute.</summary>
    private void Says(Standing one, EntityId to, StableReply line)
    {
        if (one.Said) return;
        one.Said = true;
        host.Answer(to, line);
    }

    private void Cut(Standing one, EntityId by)
    {
        if (one.Record.Fallen) return;
        if (one.Hunted) host.KnotHit(by);
        else if (one is { Stands: true, Body: { } body })
        {
            one.Record.Fallen = true;
            body.Falls();
        }
        if (one.Record.Fallen) host.Answer(by, StableReply.No("trap/fell"));
    }

    private void Ends(Standing one, TrapEnd how)
    {
        if (!one.Hunted) return;
        one.Hunted = false;
        switch (how)
        {
            case TrapEnd.Used:
                // What is left of it is the hunt's, and goes with it.
                (one.Body, one.Stands) = (null, false);
                Strikes(one);
                break;
            case TrapEnd.FellEarly:
                one.Record.Fallen = true;
                break;
            case TrapEnd.NoneCame:
                one.Record.Smells = TrapNumbers.SmellsAgain;
                Says(one, one.By, StableReply.No("trap/none-comes"));
                break;
            default:
                // Whatever was done to it: it is put up again as new.
                Lowers(one);
                one.Record.Smells = Smells();
                break;
        }
    }

    /// <summary>Its owner may always. Others may once the owner isn't in the game: else a trap whose owner never comes back would stand in everybody's way for good.</summary>
    private void TakesDown(Standing one, EntityId by)
    {
        if (one.Hunted || !_all.Contains(one)) return;
        var hunters = host.Hunters();
        if (!Named(hunters, by, out var who)) return;
        if (who != one.Record.Owner && hunters.Any(h => h.Character == one.Record.Owner))
        {
            host.Answer(by, StableReply.No("trap/not-yours"));
            return;
        }
        Lowers(one);
        Strikes(one);
        Gives(by, who);
        host.Answer(by, StableReply.Done("trap/taken-down"));
    }

    private static bool Named(IReadOnlyList<TrapHunter> hunters, EntityId player, out string character)
    {
        character = "";
        foreach (var hunter in hunters)
            if (hunter.Entity == player) character = hunter.Character;
        return character.Length > 0;
    }

    /// <summary>It is no longer there first of all; if it doesn't get into their bag it is owed.</summary>
    private void Gives(EntityId player, string character)
    {
        if (!_giving.Add(character))
        {
            Owe(character);
            return;
        }
        var book = _book;
        host.Gives(player, given =>
        {
            _giving.Remove(character);
            // Another world by now: nothing of it is written into that one.
            if (!given && _book == book) Owe(character);
        });
    }

    private void PaysBack(IReadOnlyList<TrapHunter> hunters, double seconds)
    {
        if (_book!.Owed.Count == 0 || (_owes += seconds) < 5) return;
        _owes = 0;
        foreach (var hunter in hunters)
        {
            if (!_book.Owed.TryGetValue(hunter.Character, out var owed) || _giving.Contains(hunter.Character)) continue;
            if (owed <= 1) _book.Owed.Remove(hunter.Character);
            else _book.Owed[hunter.Character] = owed - 1;
            if (owed > 0) Gives(hunter.Entity, hunter.Character);
        }
    }

    private void Fails(Standing one, IReadOnlyList<TrapHunter> hunters)
    {
        Lowers(one);
        one.Again = TrapNumbers.RaisesAgain;
        if (++one.Failed < TrapNumbers.RaisesMost) return;
        Strikes(one);
        Owe(one.Record.Owner);
        foreach (var hunter in hunters)
            if (hunter.Character == one.Record.Owner) host.Answer(hunter.Entity, StableReply.No("trap/cant-stand"));
    }

    private static void Lowers(Standing one)
    {
        var body = one.Body;
        (one.Body, one.Stands, one.Offered, one.Hunted) = (null, false, false, false);
        if (body is null) return;
        body.Offers(false);
        body.Remove();
    }

    private void Strikes(Standing one)
    {
        _all.Remove(one);
        _book!.Traps.Remove(one.Record);
    }

    private static double Along(WorldPosition a, WorldPosition b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
}
