// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>A player, as a dragon that is far away knows of them.</summary>
/// <param name="Character">The key of their character as text.</param>
/// <param name="InCountry">Where dragons are seen (<see cref="DragonDue.IsCountry"/>).</param>
internal readonly record struct DragonWatcher(string Character, Flat At, bool InCountry);

/// <summary>A dragon has come to somebody and gets a body now.</summary>
/// <param name="FromYaw">Degrees: the side it comes from, seen from them.</param>
internal sealed record DragonCall(string Name, double Health, string Character, double FromYaw);

/// <summary>The dragons while nobody sees them: only numbers. Says who is visited and when. One at a time is in the air in the whole world.</summary>
internal sealed class DragonDue(DragonBook book, Func<DragonRules> rules)
{
    /// <summary>One that gets so near to whom it is for is there.</summary>
    private const double ThereWithin = 200;

    private readonly Dictionary<string, Flat> _goals = [];
    private readonly HashSet<string> _saw = [];

    private bool _beaten;

    /// <summary>The one that is with somebody. One that was beaten too, until its body is gone.</summary>
    internal string? InTheAir { get; private set; }

    /// <param name="shroud">Metres to the nearest shroud, and to the nearest base.</param>
    internal static bool IsCountry(bool openSky, double shroud, double fromBase) =>
        openSky && shroud <= DragonNumbers.ShroudWithin && fromBase >= DragonNumbers.FromBase;

    /// <summary>Time passes. Once a second is often enough.</summary>
    /// <returns>A dragon that has arrived: it is in the air until <see cref="Over"/>.</returns>
    internal DragonCall? Step(double seconds, IReadOnlyList<DragonWatcher> players)
    {
        // Nobody plays: the world stands still.
        if (players.Count == 0) return null;
        book.Pass(seconds / 3600, players, InTheAir);
        foreach (var name in DragonBook.Names)
            if (!book.Dragon(name).Placed) Settle(name, players);

        var (who, flies) = InTheAir is null && book.Hours >= book.Record.NextVisit ? Next(players) : default;
        foreach (var name in DragonBook.Names)
            if (name != InTheAir && name != flies && book.Alive(name)) Roam(name, seconds, players);
        if (flies is null) return null;

        var dragon = book.Dragon(flies);
        _goals.Remove(flies);
        if (!Fly(dragon, who.At, seconds, ThereWithin)) return null;
        (InTheAir, _beaten) = (flies, false);
        _saw.Clear();
        return new(flies, dragon.Health, who.Character, who.At.Toward(new(dragon.X, dragon.Z)));
    }

    /// <summary>An admin calls one, and it is there at once. The nearest that is well enough; when none is, the first comes healthy, dead or not.</summary>
    /// <returns>Null: one is with somebody already.</returns>
    internal DragonCall? Fetch(string character, Flat at)
    {
        if (InTheAir is not null) return null;
        var name = Nearest(at) ?? DragonBook.Names[0];
        var dragon = book.Dragon(name);
        if (!book.Alive(name) || dragon.Health < DragonNumbers.ComesFrom) (dragon.Health, dragon.DeadUntil) = (1, 0);
        var from = dragon.Placed ? at.Toward(new(dragon.X, dragon.Z)) : book.Between(0, 360);
        (InTheAir, _beaten) = (name, false);
        _goals.Remove(name);
        _saw.Clear();
        return new(name, dragon.Health, character, from);
    }

    /// <summary>How the one in the air is now: what is left of its visit when the server stops in the middle.</summary>
    internal void Keep(Flat at, double health)
    {
        // What is in the record of a dead one is the next one of its colour already.
        if (InTheAir is not { } name || _beaten) return;
        var dragon = book.Dragon(name);
        (dragon.X, dragon.Z, dragon.Placed, dragon.Health) = (at.X, at.Z, true, Math.Clamp(health, 0, 1));
    }

    /// <summary>The one in the air has got the last hit: from now on it is dead in the record, whatever becomes of its body.</summary>
    internal void Beaten() => Ends(DragonEnding.Beaten);

    /// <summary>The one in the air is somebody's from now on.</summary>
    internal void Tamed() => Ends(DragonEnding.Tamed);

    private void Ends(Action<DragonBook, string, DragonRules> how)
    {
        if (InTheAir is not { } name || _beaten) return;
        _beaten = true;
        how(book, name, rules());
    }

    /// <summary>Everybody who is near enough to a visit has seen the dragon, and waits anew. Once for each visit.</summary>
    internal void Saw(IReadOnlyList<DragonVisitor> players, Vector3 middle)
    {
        if (InTheAir is null) return;
        foreach (var player in players)
            if (DragonPrey.Flat(player.At - middle) <= DragonNumbers.SeenWithin && _saw.Add(player.Character)) book.Saw(player.Character);
    }

    /// <summary>The one in the air found no way down to anybody there. Whoever has seen it waits half as long for the next.</summary>
    internal void FoundNoWay()
    {
        foreach (var character in _saw) book.Soon(character, rules().Amount);
    }

    /// <summary>The visit is over, or there was none after all.</summary>
    /// <param name="end">Null: its body got lost, or could not be made.</param>
    internal void Over(DragonEnd? end, Flat at, double health)
    {
        if (InTheAir is null) return;
        Keep(at, health);
        if (end == DragonEnd.Beaten) Beaten();
        InTheAir = null;
        book.Record.NextVisit = book.Hours + DragonNumbers.BetweenVisits;
    }

    /// <summary>Whoever has waited longest over their time, and the nearest dragon that is well enough.</summary>
    private (DragonWatcher Who, string? Name) Next(IReadOnlyList<DragonWatcher> players)
    {
        var amount = rules().Amount;
        DragonWatcher? due = null;
        var most = 0.0;
        foreach (var player in players)
            if (player.InCountry && book.Over(player.Character, amount) is var over && over >= most) (due, most) = (player, over);
        if (due is not { } who) return default;
        return (who, Nearest(who.At));
    }

    private string? Nearest(Flat at) =>
        DragonBook.Names.Where(n => book.Alive(n) && book.Dragon(n).Health >= DragonNumbers.ComesFrom).MinBy(n => at.To(new(book.Dragon(n).X, book.Dragon(n).Z)));

    private void Settle(string name, IReadOnlyList<DragonWatcher> players)
    {
        var at = Somewhere(players);
        var dragon = book.Dragon(name);
        (dragon.X, dragon.Z, dragon.Placed) = (at.X, at.Z, true);
    }

    /// <summary>It flies from place to place, never too far from everybody to come.</summary>
    private void Roam(string name, double seconds, IReadOnlyList<DragonWatcher> players)
    {
        if (!_goals.TryGetValue(name, out var goal)) _goals[name] = goal = Somewhere(players);
        if (Fly(book.Dragon(name), goal, seconds, 1)) _goals.Remove(name);
    }

    private Flat Somewhere(IReadOnlyList<DragonWatcher> players) =>
        players[Math.Min((int)(book.Share() * players.Count), players.Count - 1)].At.Along(book.Between(0, 360), book.Between(DragonNumbers.RoamsLeast, DragonNumbers.RoamsMost));

    /// <returns>Whether it is there.</returns>
    private static bool Fly(DragonRecord dragon, Flat to, double seconds, double within)
    {
        Flat at = new(dragon.X, dragon.Z);
        var left = Math.Max(0, at.To(to) - within);
        var on = at.Along(at.Toward(to), Math.Min(left, DragonNumbers.Travels * seconds));
        (dragon.X, dragon.Z) = (on.X, on.Z);
        return left <= DragonNumbers.Travels * seconds;
    }
}
