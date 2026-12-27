// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What the world keeps of its wild dragons. Saved as JSON with the world: members only get added.</summary>
public sealed class WildDragonsRecord
{
    /// <summary>Hours somebody has played in this world since the mod came to it.</summary>
    public double Hours { get; set; }
    /// <summary>The hour from which on somebody may be visited again.</summary>
    public double NextVisit { get; set; }
    /// <summary>By name, "a" and "b": the two colours.</summary>
    public Dictionary<string, DragonRecord> Dragons { get; set; } = [];
    /// <summary>By character.</summary>
    public Dictionary<string, DragonMetRecord> Players { get; set; } = [];
    /// <summary>What dead ones left and nobody has taken yet, the oldest first (<see cref="DragonHoard"/>).</summary>
    public List<DragonLeavesRecord> Leaves { get; set; } = [];
}

/// <summary>What one dead dragon left.</summary>
public sealed class DragonLeavesRecord
{
    /// <summary>Where it lies: on the ground below this place.</summary>
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public List<DragonThingRecord> Things { get; set; } = [];
}

public sealed class DragonThingRecord
{
    /// <summary>The game's name of the item.</summary>
    public string Item { get; set; } = "";
    public int Count { get; set; }
}

public sealed class DragonRecord
{
    /// <summary>Of its health, 0 to 1.</summary>
    public double Health { get; set; } = 1;
    /// <summary>It has a place in the world: the two numbers after this.</summary>
    public bool Placed { get; set; }
    public double X { get; set; }
    public double Z { get; set; }
    /// <summary>Dead until this hour of the world.</summary>
    public double DeadUntil { get; set; }
}

/// <summary>What a character has had to do with dragons.</summary>
public sealed class DragonMetRecord
{
    /// <summary>Hours in dragon country since they last saw one.</summary>
    public double Waited { get; set; }
    /// <summary>Drawn for each sighting, 0 to 1: how long it takes, from the least a server's setting says to the most.</summary>
    public double Luck { get; set; }
    /// <summary>Hours of their play since a dragon last went for them; null: never.</summary>
    public double? Hunted { get; set; }
}

/// <summary>Reads and writes <see cref="WildDragonsRecord"/>.</summary>
internal sealed class DragonBook
{
    internal static readonly IReadOnlyList<string> Names = ["a", "b"];

    private WildDice _dice;

    internal DragonBook(WildDragonsRecord record, ulong seed)
    {
        Record = record;
        _dice = new(seed);
        record.Dragons ??= [];
        record.Players ??= [];
        record.Leaves ??= [];
        foreach (var pile in record.Leaves) pile?.Things?.RemoveAll(t => t is not { Count: > 0, Item.Length: > 0 });
        record.Leaves.RemoveAll(l => l?.Things is not { Count: > 0 } || !double.IsFinite(l.X + l.Y + l.Z));
        foreach (var name in Names)
        {
            if (!record.Dragons.TryGetValue(name, out var dragon) || dragon is null) record.Dragons[name] = dragon = new();
            dragon.Health = double.IsFinite(dragon.Health) ? Math.Clamp(dragon.Health, 0, 1) : 1;
        }
    }

    internal WildDragonsRecord Record { get; }

    internal double Hours => Record.Hours;
    internal DragonRecord Dragon(string name) => Record.Dragons[name];
    internal bool Alive(string name) => Record.Hours >= Dragon(name).DeadUntil;

    /// <summary>What is known of a character. Somebody new has their first sighting drawn here.</summary>
    internal DragonMetRecord Met(string character)
    {
        if (Record.Players.TryGetValue(character, out var met) && met is not null) return met;
        return Record.Players[character] = new() { Luck = _dice.Share() };
    }

    /// <summary>So much time was played: dragons that are away heal, and everybody who was there has waited so much longer.</summary>
    /// <param name="inTheAir">The one that is with somebody; its wounds stay.</param>
    internal void Pass(double hours, IReadOnlyList<DragonWatcher> players, string? inTheAir)
    {
        Record.Hours += hours;
        foreach (var name in Names)
            if (name != inTheAir && Alive(name)) Dragon(name).Health = Math.Min(1, Dragon(name).Health + DragonNumbers.HealsPerHour * hours);
        foreach (var player in players)
        {
            var met = Met(player.Character);
            if (player.InCountry) met.Waited += hours;
            if (met.Hunted is { } since) met.Hunted = since + hours;
        }
    }

    /// <summary>They have seen one.</summary>
    internal void Saw(string character)
    {
        var met = Met(character);
        (met.Waited, met.Luck) = (0, _dice.Share());
    }

    /// <summary>The one they have seen could do nothing there: the next one comes in half the time.</summary>
    internal void Soon(string character, WildDragonsAmount amount)
    {
        if (amount != WildDragonsAmount.Off) Met(character).Waited -= Over(character, amount) / 2;
    }

    /// <summary>One goes for them.</summary>
    internal void Hunts(string character) => Met(character).Hunted = 0;

    internal bool InPeace(string character) => Met(character).Hunted < DragonNumbers.Peace;

    /// <summary>Hours this character has waited longer than they have to; below 0 they aren't due yet.</summary>
    internal double Over(string character, WildDragonsAmount amount)
    {
        var met = Met(character);
        return amount switch
        {
            WildDragonsAmount.Off => double.NegativeInfinity,
            WildDragonsAmount.Often => met.Waited - Between(DragonNumbers.OftenLeast, DragonNumbers.OftenMost),
            _ => met.Waited - Between(DragonNumbers.RareLeast, DragonNumbers.RareMost),
        };
        double Between(double least, double most) => least + (most - least) * met.Luck;
    }

    internal double Share() => _dice.Share();
    internal double Between(double least, double most) => _dice.Between(least, most);

    /// <summary>It is dead, and one of its colour comes back after so many hours of play.</summary>
    internal void Dies(string name, double backAfter)
    {
        var dragon = Dragon(name);
        // Another one of its colour, not the same one: healthy, and from somewhere else.
        (dragon.Health, dragon.Placed, dragon.DeadUntil) = (1, false, Record.Hours + backAfter);
    }
}

/// <summary>What becomes of a dragon that is beaten. The only place that knows: the fight itself ends with a dragon that can't fly any more
/// (<see cref="DragonDue.Beaten"/>). One that is only worn out, for a trap or for taming, is another answer here.</summary>
internal static class DragonEnding
{
    internal static void Beaten(DragonBook book, string name, DragonRules rules) => book.Dies(name, rules.BackAfter);
    /// <summary>One that is tamed is as gone from the wild as a dead one, and its place is taken after as many hours.</summary>
    internal static void Tamed(DragonBook book, string name, DragonRules rules) => book.Dies(name, rules.BackAfter);
}
