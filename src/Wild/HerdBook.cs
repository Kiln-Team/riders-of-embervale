// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text.Json.Serialization;
using Kiln;

namespace WarHorse;

/// <summary>What the world keeps of its wild horses. Saved as JSON with the world: members only get added.</summary>
public sealed class WildRecord
{
    /// <summary>The number all herds of this world come from. 0: not drawn yet.</summary>
    public ulong World { get; set; }
    /// <summary>Mornings since the mod came to this world.</summary>
    public int Day { get; set; }
    /// <summary>By square, "x,z" for horses and "map:x,z" for any other animal (<see cref="WildLife.Map"/>). A square nobody has been near isn't here.</summary>
    public Dictionary<string, HerdRecord> Herds { get; set; } = [];
    /// <summary>Wild feed taken from a player that could not be given back yet. Not written when empty.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<OwedMealRecord>? Owed { get; set; }
}

/// <summary>One meal taken for a wild animal that still has to go back to its owner.</summary>
public sealed class OwedMealRecord
{
    /// <summary>The give's request id (<see cref="ItemCosts.Give"/>): made once, kept until it arrives.</summary>
    public Guid Id { get; set; }
    /// <summary>The character who paid (<see cref="CharacterKey.Text"/>).</summary>
    public string Owner { get; set; } = "";
    /// <summary>The item id.</summary>
    public uint Item { get; set; }
    /// <summary>How many items are still owed.</summary>
    public int Count { get; set; } = 1;

    internal bool Sound => Id != Guid.Empty && Item != 0 && Count > 0 && CharacterKey.TryParse(Owner, out var key) && !key.IsNone;
}

public sealed class HerdRecord
{
    /// <summary>By which rules the square was looked through (<see cref="WildNumbers.SearchRules"/>). What older ones struck off is looked through again; a herd they found stays.</summary>
    public int Rules { get; set; }
    /// <summary>There is no good spot in this square, where the server's share of herds isn't above <see cref="Chance"/>.</summary>
    public bool None { get; set; }
    public double Chance { get; set; }
    /// <summary>How many of the square's spots were tried and given up.</summary>
    public int Tried { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    /// <summary>How much they like it here (<see cref="WildLife.Likes"/>), 0 to 1.</summary>
    public double Likes { get; set; }
    /// <summary>The places that lost a horse.</summary>
    public List<LossRecord>? Lost { get; set; }
    /// <summary>The day somebody drove the one that hunts here away: it is back the next one. Not written where that never happened.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Fled { get; set; }
}

public sealed class LossRecord
{
    public int Place { get; set; }
    /// <summary>How many horses this place has lost.</summary>
    public int Times { get; set; }
    /// <summary>The day the last one went.</summary>
    public int Day { get; set; }
}

/// <summary>Reads and writes <see cref="WildRecord"/>: which horses a herd has today.</summary>
internal sealed class HerdBook(WildRecord record)
{
    internal WildRecord Record { get; } = record;

    /// <summary>Something changed since this was last set to false.</summary>
    internal bool Changed { get; set; }

    internal ulong World
    {
        get
        {
            if (Record.World == 0)
            {
                Record.World = (ulong)Random.Shared.NextInt64(1, long.MaxValue);
                Changed = true;
            }
            return Record.World;
        }
    }

    /// <summary>The horses' squares have no name before them: older versions of the mod know no others.</summary>
    internal static string Key(HerdSquare square) => string.Create(CultureInfo.InvariantCulture, $"{(square.Map.Length == 0 ? "" : square.Map + ":")}{square.X},{square.Z}");

    internal HerdRecord? Find(HerdSquare square) => Record.Herds.GetValueOrDefault(Key(square));

    internal void Morning()
    {
        Record.Day++;
        Changed = true;
    }

    internal void Found(HerdSquare square, WorldPosition at, double likes, int tried)
    {
        var herd = Entry(square);
        (herd.Rules, herd.None, herd.X, herd.Y, herd.Z, herd.Likes, herd.Tried) = (WildNumbers.SearchRules, false, at.X, at.Y, at.Z, likes, tried);
    }

    internal void Nothing(HerdSquare square, double chance)
    {
        var herd = Entry(square);
        (herd.Rules, herd.None, herd.Chance, herd.Tried) = (WildNumbers.SearchRules, true, chance, HerdPlan.SpotsOf(square));
    }

    /// <summary>From which of its spots on a square still has to be looked through; null when there is nothing to look for.</summary>
    internal int? LooksFrom(HerdPlan plan, double chance)
    {
        if (plan.Luck >= chance) return null;
        return Find(plan.Square) switch
        {
            null => 0,
            { Rules: not WildNumbers.SearchRules } old when !Stands(old) => 0,
            // More herds than when it was looked through: where horses like it less there may be room now.
            { None: true } none => chance > none.Chance ? 0 : null,
            { Likes: <= 0 } given => given.Tried,
            _ => null,
        };
    }

    /// <summary>Where the herd of a square stands on a server with this share of herds.</summary>
    internal WorldPosition? Home(HerdPlan plan, double chance) =>
        Find(plan.Square) is { } herd && Stands(herd) && plan.Luck < chance * herd.Likes ? new(herd.X, herd.Y, herd.Z) : null;

    /// <summary>The herd's spot turned out to be no place for horses: the next one is looked for.</summary>
    internal void GiveUp(HerdSquare square)
    {
        if (Find(square) is not { None: false } herd) return;
        Changed = true;
        herd.Likes = 0;
        if (herd.Tried >= HerdPlan.SpotsOf(square)) (herd.None, herd.Chance) = (true, 1);
    }

    /// <summary>The herd stands there: its spot is known and still good.</summary>
    internal static bool Stands(HerdRecord? herd) => herd is { None: false, Likes: > 0 };

    /// <summary>The horses of a herd on this day.</summary>
    internal IReadOnlyList<WildHorseDeal> Horses(HerdPlan plan, IReadOnlyList<string> coats)
    {
        var lost = Find(plan.Square)?.Lost;
        List<WildHorseDeal> horses = [];
        for (var place = 0; place < plan.Size; place++)
        {
            var loss = lost?.Find(l => l.Place == place);
            if (loss is not null && Record.Day - loss.Day < plan.Life.DaysUntilNext) continue;
            horses.Add(plan.Horse(place, loss?.Times ?? 0, coats));
        }
        return horses;
    }

    /// <summary>The animal of this square is gone for the rest of the day.</summary>
    internal void Flees(HerdSquare square) => Entry(square).Fled = Record.Day;

    internal bool IsAway(HerdSquare square) => Find(square)?.Fled == Record.Day;

    /// <summary>A horse was tamed or died. Twice the same one counts once.</summary>
    internal void Lose(HerdPlan plan, WildHorseDeal horse)
    {
        var losses = Entry(plan.Square).Lost ??= [];
        var loss = losses.Find(l => l.Place == horse.Place);
        if (loss is null) losses.Add(loss = new LossRecord { Place = horse.Place });
        if (loss.Times != horse.Turn) return;
        (loss.Times, loss.Day) = (horse.Turn + 1, Record.Day);
    }

    private HerdRecord Entry(HerdSquare square)
    {
        Changed = true;
        if (Find(square) is { } known) return known;
        return Record.Herds[Key(square)] = new HerdRecord();
    }
}
