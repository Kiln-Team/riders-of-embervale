// SPDX-License-Identifier: MIT
using System.Text.Json.Serialization;

namespace WarHorse;

/// <summary>What the mod itself keeps of a character's horse in this world, beside Kiln.Pets' record of it (which has the owner, the
/// health and the order). Saved as JSON with the world: members only get added.</summary>
internal sealed class HorseRecord
{
    /// <summary>The key in <see cref="Kiln.CharacterData"/>.</summary>
    internal const string Key = "horse";

    /// <summary>The horse's pet record; empty when the character has no horse.</summary>
    public Guid Pet { get; set; }
    public string Livery { get; set; } = Liveries.Default;
    /// <summary>From the test builds before the stable: the coat an admin tried out on it, or null. <see cref="TamedHorse.Look"/> has it now.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Look { get; set; }
    /// <summary>The name its owner gave it, or null.</summary>
    public string? Name { get; set; }
    /// <summary>The share of its health the horse had when its body went, 0 to 1; null when Kiln.Pets' own number holds.</summary>
    public double? Share { get; set; }
    /// <summary>Its full health when it was last out: what a horse at home is shown with. Null before its first time out.</summary>
    public int? HealthMax { get; set; }

    /// <summary>When its body went home (UTC): it recovers there from then on.</summary>
    public DateTime? HomeSince { get; set; }
    /// <summary>When it fell (UTC): it rests from then on.</summary>
    public DateTime? FellAt { get; set; }

    /// <summary>It is away, but not at home for good: it was left out of reach, or Kiln lost its body. It comes to its owner by itself as soon
    /// as it can stand there (<see cref="HorseFetch"/>).</summary>
    public bool Comes { get; set; }

    internal bool HasHorse => Pet != Guid.Empty;

    /// <summary>It only stands in for one that can't be read, and is never saved.</summary>
    internal bool IsUnread { get; private init; }
    internal static HorseRecord Unreadable() => new() { IsUnread = true };

    internal void Forget()
    {
        Pet = Guid.Empty;
        Livery = Liveries.Default;
        (Look, Name, Share, HealthMax, HomeSince, FellAt, Comes) = (null, null, null, null, null, null, false);
    }
}
