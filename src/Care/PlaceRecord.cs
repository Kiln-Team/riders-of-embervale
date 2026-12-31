// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Serialization;
using Kiln;

namespace WarHorse;

/// <summary>One placed stable piece recorded in world data (bed, wide bed, stall, roost, feed trough or water trough).</summary>
internal sealed class PlaceRecord
{
    public Guid Id { get; set; }
    /// <summary>Block name from <see cref="StableBlocks"/>.</summary>
    public string Block { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public float Yaw { get; set; }
    public Guid BaseId { get; set; }
    public string BaseName { get; set; } = "";
    /// <summary>True for Stall and Roost (own roof / needs no roof), or when a roof was found above this bed.</summary>
    public bool Sheltered { get; set; }

    // ---- assignment (only for place pieces: StrawBed, WideStrawBed, Stall, Roost)
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ulong OwnerAccount { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? OwnerCharacter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? MountId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsDragon { get; set; }
    /// <summary>Cached display name for the bed prompt and nearby players while the owner is away.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MountName { get; set; }
    /// <summary>Cached coat or dragon color so home bodies know how to look even while the owner is away.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MountCoat { get; set; }
    /// <summary>Cached worn armor key, or null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MountArmor { get; set; }
    /// <summary>Cached per-mount wander choice so home bodies know whether to stroll even while the owner is offline (false by default).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WandersAtHome { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    internal WorldPosition Position => new(X, Y, Z);
    internal CharacterKey Owner => OwnerCharacter is { } id && (id != Guid.Empty || OwnerAccount != 0) ? new(OwnerAccount, id) : CharacterKey.None;
    internal bool IsAssigned => MountId is { } id && id != Guid.Empty && !Owner.IsNone;

    internal void Assign(CharacterKey owner, Guid mountId, bool isDragon, string? name, string? coat, string? armor, bool wanders = false)
    {
        OwnerAccount = owner.Account;
        OwnerCharacter = owner.Id;
        MountId = mountId;
        IsDragon = isDragon;
        MountName = name;
        MountCoat = coat;
        MountArmor = armor;
        WandersAtHome = wanders;
    }

    internal void ClearAssignment()
    {
        OwnerAccount = 0;
        OwnerCharacter = null;
        MountId = null;
        IsDragon = false;
        MountName = null;
        MountCoat = null;
        MountArmor = null;
        WandersAtHome = false;
    }

    internal void Sanitize()
    {
        if (Id == Guid.Empty) Id = Guid.NewGuid();
        Block ??= "";
        BaseName ??= "";
        if (!double.IsFinite(X)) X = 0;
        if (!double.IsFinite(Y)) Y = 0;
        if (!double.IsFinite(Z)) Z = 0;
        if (!float.IsFinite(Yaw)) Yaw = 0;
        if (MountId == Guid.Empty || OwnerCharacter == Guid.Empty) ClearAssignment();
    }
}

/// <summary>All saved stable places and troughs of this world (<see cref="WorldData"/>).</summary>
internal sealed class StablePlacesRecord
{
    internal const string Key = "places";
    public List<PlaceRecord> Places { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>A live placed stable prop seen in the world.</summary>
internal readonly record struct ObservedProp(EntityId Entity, StablePieceKind Kind, WorldPosition Position, float Yaw);

/// <summary>Runtime view of one <see cref="PlaceRecord"/> with its currently loaded prop entity (if any).</summary>
internal sealed class PlaceEntry(PlaceRecord record, StableBlocks.Spec spec)
{
    internal PlaceRecord Record { get; } = record;
    internal StableBlocks.Spec Spec { get; } = spec;
    internal EntityId LiveEntity { get; set; }
    internal double RoofCheckedAt { get; set; } = double.NegativeInfinity;

    internal Guid Id => Record.Id;
    internal StablePieceKind Kind => Spec.Kind;
    internal WorldPosition Position => Record.Position;
    internal float Yaw => Record.Yaw;
    internal Guid BaseId => Record.BaseId;
    internal string BaseName => Record.BaseName;
    internal bool Sheltered => Spec.HasOwnRoof || Record.Sheltered;
    internal bool IsAssigned => Record.IsAssigned;
    internal CharacterKey Owner => Record.Owner;
    internal Guid MountId => Record.MountId ?? Guid.Empty;
    internal bool IsDragon => Record.IsDragon;
    /// <summary>What its owner reads of whoever lives here. Of one whose kind isn't known here just now that is a mount, and no horse.</summary>
    internal object MountDisplayName => Record is { MountName: not { Length: > 0 }, IsDragon: false, MountCoat: { Length: > 0 } coat } && Liveries.Find(coat) is null
        ? new TextKey(Words.Any + "horse/yours") : TextKey.MountName(Record.MountName, IsDragon, IsDragon ? null : Mounts.Of(Liveries.Known(Record.MountCoat)));
    internal bool WandersAtHome => Record.WandersAtHome;
}
