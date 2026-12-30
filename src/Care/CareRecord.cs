// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WarHorse;

/// <summary>
/// Where a mount that ran away waits in the world until its owner finds and feeds it back.
/// Stored inside <see cref="CareRecord"/> so no mount record is ever lost.
/// </summary>
internal sealed class RunawayRecord
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    /// <summary>Which need drove it away ("food", "water", or "rest").</summary>
    public string Why { get; set; } = "";
    /// <summary>When it ran away (UTC).</summary>
    public DateTime At { get; set; }
    /// <summary>Meals its owner has already given it while winning it back.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MealsGiven { get; set; }

    /// <summary>What a later version writes beside this.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    internal void Sanitize()
    {
        if (!double.IsFinite(X)) X = 0;
        if (!double.IsFinite(Y)) Y = 0;
        if (!double.IsFinite(Z)) Z = 0;
        Why ??= "";
        if (MealsGiven < 0) MealsGiven = 0;
    }
}

/// <summary>
/// Saved care state of one mount or tamed dragon (each need 0 to 1). Null on an older save means 100% on all three.
/// Kept under <c>Care</c> on <see cref="TamedHorse"/> and <see cref="TamedDragon"/> (never named plain <c>Rest</c>, which holds <c>[JsonExtensionData]</c>).
/// </summary>
internal sealed class CareRecord
{
    public double Food { get; set; } = 1;
    public double Water { get; set; } = 1;
    public double Rested { get; set; } = 1;

    /// <summary>Seconds spent out with at least one enabled need at 0% (toward running away when enabled).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double ZeroSeconds { get; set; }

    /// <summary>Individual clocks so that relieving one need never transfers its time to another.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public CareTimers Timers { get; set; }

    /// <summary>Non-null while this mount has run away and waits to be won back by its owner.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RunawayRecord? RanAway { get; set; }

    /// <summary>What a later version writes beside this.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    // Shared by hand feeding and both home paths, even across a body appearing or disappearing.
    internal bool TakingMeal { get; set; }

    internal bool HasRunAway => RanAway is not null;

    internal void Sanitize()
    {
        Food = CareNeeds.Sound(Food);
        Water = CareNeeds.Sound(Water);
        Rested = CareNeeds.Sound(Rested);
        ZeroSeconds = double.IsFinite(ZeroSeconds) && ZeroSeconds > 0 ? ZeroSeconds : 0;
        Timers = Timers.Sound();
        RanAway?.Sanitize();
    }

    internal CareNeeds ToNeeds() => new(Food, Water, Rested, ZeroSeconds, Timers);

    internal void Apply(CareNeeds needs)
    {
        Food = needs.Food;
        Water = needs.Water;
        Rested = needs.Rest;
        ZeroSeconds = needs.ZeroSeconds;
        Timers = needs.Timers;
    }

    internal static CareRecord From(CareNeeds needs) => new()
    {
        Food = needs.Food,
        Water = needs.Water,
        Rested = needs.Rest,
        ZeroSeconds = needs.ZeroSeconds,
        Timers = needs.Timers,
    };

    /// <summary>Read-only care snapshot for a saved record (null starts at 100% on all three).</summary>
    internal static CareSnapshot SnapshotOf(CareRecord? record) =>
        record is null ? CareSnapshot.Full : new(CareNeeds.Sound(record.Food), CareNeeds.Sound(record.Water), CareNeeds.Sound(record.Rested));

    /// <summary>Stat multipliers for a saved record under the current rules. Never mutates the record or any gift.</summary>
    internal static CareFactors FactorsOf(CareRecord? record, in CareRules rules) =>
        !rules.Enabled ? CareFactors.Neutral : CareNeeds.Factors(SnapshotOf(record), rules);
}
