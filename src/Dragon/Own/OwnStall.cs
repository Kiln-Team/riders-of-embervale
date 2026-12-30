// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WarHorse;

/// <summary>What a dragon was born with, each from 0 to 1; with 0.5 she is as <see cref="OwnNumbers"/> says. They never change. Saved: members only get added, each with a default.</summary>
/// <param name="Strength">That of her fire.</param>
internal sealed record DragonGifts(double Speed, double Stamina, double Turning, double Health, double Strength)
{
    internal static readonly DragonGifts Average = new(.5, .5, .5, .5, .5);

    /// <summary>The same seed gives the same dragon: dealt like those of a horse, without the jump.</summary>
    internal static DragonGifts Deal(ulong seed)
    {
        var g = HorseGifts.Deal(seed);
        return new(g.Speed, g.Stamina, g.Turning, g.Health, g.Strength);
    }
}

/// <summary>One tamed dragon of a player.</summary>
internal sealed class TamedDragon
{
    public Guid Id { get; set; }
    /// <summary>One of <see cref="DragonBook.Names"/>, for life.</summary>
    public string Color { get; set; } = DragonBook.Names[0];
    public DragonGifts Gifts { get; set; } = DragonGifts.Average;
    /// <summary>The name her owner gave her, or null.</summary>
    public string? Name { get; set; }
    /// <summary>When she was tamed (UTC).</summary>
    public DateTime TamedAt { get; set; }
    /// <summary>The share of her health when she flew home, 0 to 1; null: whole. And since when she has been there (UTC).</summary>
    public double? Share { get; set; }
    public DateTime? HomeSince { get; set; }
    /// <summary>What she wears, <see cref="DragonArmor.Key"/> or null for nothing. One that this version doesn't know stays as it is, and one from before there was an armour keeps it in <see cref="Rest"/>.</summary>
    public string? Armor { get; set; }
    /// <summary>Server times, in UTC seconds from the Unix epoch. Older saves have none.</summary>
    public OwnDiveLimits? Dives { get; set; }
    /// <summary>Food, water and rest (0 to 1 each), plus runaway state. Null on saves from before care existed (starts at 100%).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CareRecord? Care
    {
        get;
        set
        {
            value?.Sanitize();
            field = value;
        }
    }

    /// <summary>Assigned Dragon Roost in this world, or null when she has no roost yet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? HomePlace { get; set => field = value == Guid.Empty ? null : value; }

    /// <summary>Whether she may stroll around her roost by day when home wandering is enabled (false by default).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WandersAtHome { get; set; }

    /// <summary>What a later version writes about her beside all this. This one only keeps it.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>A later version has her, and this one doesn't know her kind. She stays in the save as she is.</summary>
    internal bool IsAway => !DragonBook.Names.Contains(Color);
}

/// <summary>
/// The dragons of a character in this world, beside the horses' notes and apart from them: a version without dragons never opens this one, so nothing of it can be lost there.
/// </summary>
internal sealed class DragonStall
{
    /// <summary>The key in <see cref="Kiln.CharacterData"/>.</summary>
    internal const string Key = "dragons";

    public List<TamedDragon> Dragons { get; set; } = [];
    /// <summary>The dragon was called last, and not the horse: the stable window opens on her.</summary>
    public bool Calls { get; set; }
    /// <summary>They have been up on one in the Stolen Night after dark (<see cref="NightStars.Missing"/>).</summary>
    public bool NightFlown { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>Stands in for one that can't be read: what is written into it is lost, so nobody gets a dragon as long as it does.</summary>
    internal bool IsUnread { get; private init; }
    /// <summary>The number of the one card there is then.</summary>
    internal Guid UnreadId { get; private init; }
    internal static DragonStall Unreadable() => new() { IsUnread = true, UnreadId = Guid.NewGuid() };

    /// <summary>What no version writes, but a hand in the save can.</summary>
    internal bool IsWhole => Dragons is not null && !Dragons.Exists(d => d is null);

    /// <summary>The one they can call; null: there is none this version knows.</summary>
    internal TamedDragon? Chosen => Dragons.Find(d => !d.IsAway);
    internal bool Full => Dragons.Count >= OwnRules.PerPlayer;

    /// <summary>One more, and the stable window opens on her.</summary>
    internal TamedDragon Take(string color, DragonGifts gifts, DateTime now)
    {
        TamedDragon one = new() { Id = Guid.NewGuid(), Color = color, Gifts = gifts, TamedAt = now };
        Dragons.Add(one);
        Calls = true;
        return one;
    }

    internal bool Free(Guid dragon)
    {
        if (Dragons.RemoveAll(d => d.Id == dragon) == 0) return false;
        Calls &= Chosen is not null;
        return true;
    }
}
