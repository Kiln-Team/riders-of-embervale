// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>The six stable pieces players build in a base (blocks/stables.json).</summary>
internal enum StablePieceKind
{
    StrawBed,
    WideStrawBed,
    Stall,
    Roost,
    FeedTrough,
    WaterTrough,
}

/// <summary>
/// Names, templates and rules of the six buildable stable pieces. What fits a bed is decided from the animal's measured
/// width (<see cref="Mount.CameraBounds"/>), never by naming an animal.
/// </summary>
internal static class StableBlocks
{
    internal const string StrawBed = "straw-bed";
    internal const string WideStrawBed = "wide-straw-bed";
    internal const string Stall = "stable-stall";
    internal const string Roost = "roost";
    internal const string FeedTrough = "feed-trough";
    internal const string FeedTroughFill = "feed-trough-fill";
    internal const string WaterTrough = "water-trough";

    /// <summary>Placed template of the non-craftable hay-and-grain filling prop placed inside a Feed Trough while it holds mount food.</summary>
    internal const string FeedTroughFillTemplate = $"{HorseKinds.ModId}.{FeedTroughFill}.prop";

    /// <summary>Metres from a mount's place within which a feed or water trough serves it.</summary>
    internal const double TroughReach = 16;

    /// <summary>A mount whose standing width is at or below this fits on a plain straw bed (2.6 m wide) or inside a stall (3.6 x 4.8 m free inside); wider mounts need a wide straw bed.</summary>
    internal const double NarrowBedWidth = 2.6;

    /// <summary>Free interior dimensions of the Stall piece in metres (ART-HANDOVER.md: 3.6 m wide, 4.8 m long, 3.4 m under cross beams, open front +z).</summary>
    internal const double StallInnerWidth = 3.6;
    internal const double StallInnerLength = 4.8;
    internal const double StallInnerHeight = 3.4;

    /// <summary>Slots in a feed trough chest.</summary>
    internal const int FeedTroughSlots = 16;

    internal sealed record Spec(
        StablePieceKind Kind,
        string Block,
        string Template,
        string Icon,
        bool IsPlace,
        bool IsRoost,
        bool HasOwnRoof,
        bool TakesWide);

    internal static readonly IReadOnlyList<Spec> All =
    [
        Make(StablePieceKind.StrawBed, StrawBed, "icons/stable/straw-bed.png", isPlace: true, isRoost: false, hasOwnRoof: false, takesWide: false),
        Make(StablePieceKind.WideStrawBed, WideStrawBed, "icons/stable/straw-bed-wide.png", isPlace: true, isRoost: false, hasOwnRoof: false, takesWide: true),
        Make(StablePieceKind.Stall, Stall, "icons/stable/stall.png", isPlace: true, isRoost: false, hasOwnRoof: true, takesWide: false),
        Make(StablePieceKind.Roost, Roost, DragonHome.RoostIcon, isPlace: true, isRoost: true, hasOwnRoof: true, takesWide: false),
        Make(StablePieceKind.FeedTrough, FeedTrough, "icons/stable/feed_trough.png", isPlace: false, isRoost: false, hasOwnRoof: false, takesWide: false),
        Make(StablePieceKind.WaterTrough, WaterTrough, "icons/stable/water-trough.png", isPlace: false, isRoost: false, hasOwnRoof: false, takesWide: false),
    ];

    /// <summary>The placed templates of all pieces, and with them the filling: what a look round a base is for.</summary>
    internal static readonly IReadOnlyList<string> Templates = [.. All.Select(s => s.Template), FeedTroughFillTemplate];

    private static readonly Dictionary<string, Spec> s_byBlock = All.ToDictionary(s => s.Block, StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Spec> s_byTemplate = All.ToDictionary(s => s.Template, StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<StablePieceKind, Spec> s_byKind = All.ToDictionary(s => s.Kind);

    private static Spec Make(StablePieceKind kind, string block, string icon, bool isPlace, bool isRoost, bool hasOwnRoof, bool takesWide) =>
        new(kind, block, $"{HorseKinds.ModId}.{block}.prop", icon, isPlace, isRoost, hasOwnRoof, takesWide);

    internal static Spec Of(StablePieceKind kind) => s_byKind[kind];
    internal static Spec? ByBlock(string? block) => block is not null && s_byBlock.TryGetValue(block, out var spec) ? spec : null;
    internal static Spec? ByTemplate(string? template) => template is not null && s_byTemplate.TryGetValue(template, out var spec) ? spec : null;
    internal static bool IsFeedTroughFillTemplate(string? template) =>
        string.Equals(template, FeedTroughFillTemplate, StringComparison.OrdinalIgnoreCase);

    /// <summary>The measured standing width of a mount, metres.</summary>
    internal static double WidthOf(Mount mount) => mount.CameraBounds.Max.X - mount.CameraBounds.Min.X;

    /// <summary>Whether a mount needs a wide straw bed instead of a plain straw bed or stall.</summary>
    internal static bool IsWide(Mount mount) => mount.Home?.WideBed == true || WidthOf(mount) > NarrowBedWidth;

    /// <summary>Whether this piece can hold the given mount (not a dragon).</summary>
    internal static bool Fits(StablePieceKind kind, Mount mount)
    {
        var spec = Of(kind);
        if (!spec.IsPlace || spec.IsRoost) return false;
        if (kind == StablePieceKind.Stall && mount.Headroom > StallInnerHeight + 1e-6) return false;
        return spec.TakesWide || !IsWide(mount);
    }

    /// <summary>Whether this piece is the roost for a tamed dragon.</summary>
    internal static bool FitsRoost(StablePieceKind kind) => Of(kind).IsRoost;
}
