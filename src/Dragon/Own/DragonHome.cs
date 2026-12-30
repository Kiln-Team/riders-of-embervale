// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;

namespace WarHorse;

/// <summary>
/// Roost and home-care clip specification for a tamed dragon (ART-HANDOVER.md, models/dragon-care.json).
/// All 16 care clips are cooked and wired into <c>blocks/dragon.animations.json</c>; passing an empty wired set
/// falls back cleanly to <see cref="OwnGround.Lie"/> and <see cref="OwnGround.Stand"/>.
/// </summary>
internal static class DragonHome
{
    /// <summary>Item icon for the Dragon Roost piece (kept under src/Dragon so src/Care stays animal-agnostic).</summary>
    internal const string RoostIcon = "icons/stable/dragon_roost.png";

    /// <summary>
    /// The 11 stone and bone obstacle footprints around the Dragon Roost (local X, local Z, half X, half Z, metres;
    /// ART-HANDOVER.md / blocks/stables.json). The front corridor (x -7..7, +z) and her tail-sweep side (+x, z -8..+4)
    /// have no tall stones; these boxes let ground walks steer out the open front instead of cutting through the ring.
    /// </summary>
    internal readonly record struct RoostObstacle(double CenterX, double CenterZ, double HalfX, double HalfZ);

    internal static readonly RoostObstacle[] RoostObstacleBoxes =
    [
        new(-9.48, -4.2, 0.8, 0.65),
        new(-10.09, -1.6, 0.8, 0.65),
        new(-9.99, 1.2, 0.8, 0.65),
        new(-9.58, 3.9, 0.8, 0.65),
        new(-9.79, 6.4, 0.8, 0.65),
        new(-7.21, -6.8, 0.8, 0.65),
        new(-4.74, -8.2, 0.8, 0.65),
        new(9.58, 5.4, 0.8, 0.65),
        new(9.17, 7.4, 0.8, 0.65),
        new(7.7, 6.6, 0.4, 0.55),
        new(-7.9, 5.7, 0.45, 1.2),
    ];

    /// <summary>Model-space metres from a trough's middle / ground-level water (models/dragon-care.json, scaled by <see cref="DragonNumbers.MadeAt"/> for the game).</summary>
    internal const double TroughStandModel = 6.75;
    internal const double DrinkLowStandModel = 6.55;
    /// <summary>Game-space metres from a trough's middle along its short end at size 1 (unlike quadrupeds, she faces along the trough).</summary>
    internal const double TroughStand = TroughStandModel * DragonNumbers.MadeAt;
    /// <summary>Game-space metres ahead of her origin to ground-level water during <c>drink_low*</c> at size 1.</summary>
    internal const double DrinkLowStand = DrinkLowStandModel * DragonNumbers.MadeAt;
    /// <summary>Blend-in seconds for every dragon home clip.</summary>
    internal const float BlendIn = 0.4f;

    // ---- ground walk & room clearance at home (all metres at size 1, scaled by ScaleOf(rules))
    /// <summary>Calm ground walk speed from <see cref="DragonTables"/> (m/s at size 1).</summary>
    internal static readonly double WalkSpeed = DragonTables.Of(OwnGround.Walk.Name) is { Walks.Speed: > 0.1f } w ? w.Walks.Speed : 1.4;
    /// <summary>Calm turn-on-the-spot rate from <see cref="DragonTables"/> (degrees/s).</summary>
    internal static readonly double TurnRate = DragonTables.Of(OwnGround.Turn[1].Name) is { Walks.Turns: var t } && Math.Abs(t) > 1f ? Math.Abs(t) : 22.0;
    /// <summary>Half-width and half-length of her standing body when checking trough room and walk paths (game-space metres at size 1; length fits before the trough).</summary>
    internal const double BodyHalfWidth = OwnNumbers.TrunkWide;
    internal const double BodyHalfLength = 4.0 * DragonNumbers.MadeAt;
    /// <summary>Half-span of her folded wings while standing/walking, and how far behind origin the wing tips extend (ART-HANDOVER.md, game-space metres at size 1).</summary>
    internal const double WingHalfWidth = OwnNumbers.WingsBrush;
    internal const double WingBackOffset = 3.5 * DragonNumbers.MadeAt;
    /// <summary>Vertical probe heights for body, wings and headroom (ART-HANDOVER.md: ~5 m model-space high, game-space metres at size 1).</summary>
    internal const double BodyCheckHeight = 1.6 * DragonNumbers.MadeAt;
    internal const double WingCheckHeight = 2.6 * DragonNumbers.MadeAt;
    internal const double Headroom = 5.0 * DragonNumbers.MadeAt;
    /// <summary>Maximum ground step height per stride and ground unevenness across a trough stand spot (metres at size 1).</summary>
    internal const double MaxStepUp = OwnNumbers.WalksHigh;
    internal const double MaxSpotSlopeHeight = 1.2;
    /// <summary>Keep-off radius from players and other mounts so she never pushes through them (metres at size 1).</summary>
    internal const double BystanderClearance = OwnBeside.OwnerCorridor;
    /// <summary>Walk steering parameters (metres at size 1, degrees, seconds).</summary>
    internal const double WalkLookAhead = 4.0;
    internal const double ArriveDistance = 0.12;
    internal const double RoostArriveDistance = 0.2;
    internal const double TurnInPlaceFrom = 45.0;
    internal const double BlockedTimeout = 3.0;

    /// <summary>Current dragon size scale factor from server rules (0.6..1.2, default 1.0).</summary>
    internal static double ScaleOf(HorseRules rules) =>
        Math.Clamp(rules.DragonSize, OwnNumbers.SizeLeast, OwnNumbers.SizeMost) / 100.0;

    internal readonly record struct ClipSpec(string Name, double Seconds, bool Loops, string? Next = null);
    internal readonly record struct HeavyMoment(double At, string What);

    /// <summary>All 16 home clips by name with their durations (goOverAt for transitions, cycle length for loops).</summary>
    internal static readonly FrozenDictionary<string, ClipSpec> Clips = new Dictionary<string, ClipSpec>(StringComparer.Ordinal)
    {
        ["bed_down"] = new("bed_down", 7.5, false, "bed_rest"),
        ["bed_rest"] = new("bed_rest", 13.0, true),
        ["bed_drop"] = new("bed_drop", 5.5, false, "bed_sleep"),
        ["bed_sleep"] = new("bed_sleep", 12.0, true),
        ["bed_wake"] = new("bed_wake", 4.4, false, "bed_rest"),
        ["bed_up"] = new("bed_up", 5.4, false, "stand"),
        ["bed_up_quick"] = new("bed_up_quick", 3.4, false, "stand"),
        ["drink_in"] = new("drink_in", 2.6, false, "drink"),
        ["drink"] = new("drink", 9.0, true),
        ["drink_out"] = new("drink_out", 2.8, false, "stand"),
        ["eat_trough_in"] = new("eat_trough_in", 2.6, false, "eat_trough"),
        ["eat_trough"] = new("eat_trough", 10.0, true),
        ["eat_trough_out"] = new("eat_trough_out", 2.8, false, "stand"),
        ["drink_low_in"] = new("drink_low_in", 2.8, false, "drink_low"),
        ["drink_low"] = new("drink_low", 9.0, true),
        ["drink_low_out"] = new("drink_low_out", 3.0, false, "stand"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Heavy dust/sound moments in seconds (ART-HANDOVER.md; left hand strikes at 5.25 s in bed_down).</summary>
    internal static readonly FrozenDictionary<string, HeavyMoment[]> Moments = new Dictionary<string, HeavyMoment[]>(StringComparer.Ordinal)
    {
        ["bed_down"] = [new(2.12, "breast"), new(3.6, "right_hand"), new(5.25, "left_hand")],
        ["bed_up"] = [new(1.2, "right_hand"), new(2.35, "left_hand"), new(2.6, "heave")],
        ["bed_up_quick"] = [new(0.76, "right_hand"), new(1.48, "left_hand"), new(1.64, "heave")],
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// Clip names cooked into <c>blocks/dragon.animations.json</c>. Passing an empty set to <see cref="ResolveClip"/>
    /// preserves the unwired fallback onto <see cref="OwnGround.Lie"/> and <see cref="OwnGround.Stand"/>.
    /// </summary>
    internal static FrozenSet<string> Wired { get; } = Clips.Keys.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Daytime yard clips for a roost dragon (ART-HANDOVER.md "Yard" > "Dragon": go-over-at durations; blendIn 0.4 s).</summary>
    internal static readonly FrozenDictionary<string, ClipSpec> YardClips = new Dictionary<string, ClipSpec>(StringComparer.Ordinal)
    {
        ["sniff_low"] = new("sniff_low", 7.6, false, "stand"),
        ["stretch"] = new("stretch", 13.108, false, "stand"),
        ["scratch"] = new("scratch", 7.4, false, "stand"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Yard states in <c>blocks/dragon.animations.json</c>.</summary>
    internal static FrozenSet<string> YardWired { get; } = YardClips.Keys.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Room needed for <c>stretch</c> at size 1 (ART-HANDOVER.md: 7.4 m to each side above 2.5 m height; 12.8 m high).</summary>
    internal const double StretchSideClearance = 7.4;
    internal const double StretchWingMinHeight = 2.5;
    internal const double StretchHeadroom = 12.8;
    /// <summary>Measured game-space distance from dragon origin to snout during <c>sniff_low</c> by dragon size (60..120 %).</summary>
    private static readonly (double Size, double Metres)[] SnoutTable =
    [
        (0.6, 4.03),
        (0.8, 5.38),
        (1.0, 6.72),
        (1.2, 8.07),
    ];

    /// <summary>Linearly interpolated snout distance ahead of her origin during <c>sniff_low</c> at <paramref name="size"/> (0.6..1.2).</summary>
    internal static double SnoutAhead(double size) => InterpolateBySize(SnoutTable, size);

    internal static double InterpolateBySize(IReadOnlyList<(double Size, double Metres)> table, double size)
    {
        if (table.Count == 0) return 0;
        if (size <= table[0].Size) return table[0].Metres;
        for (var i = 1; i < table.Count; i++)
        {
            var (s0, d0) = table[i - 1];
            var (s1, d1) = table[i];
            if (size <= s1)
                return d0 + (d1 - d0) * ((size - s0) / (s1 - s0));
        }
        return table[^1].Metres;
    }

    private static readonly FrozenDictionary<string, DragonClip> s_built = BuildClips(Clips);
    private static readonly FrozenDictionary<string, DragonClip> s_builtYard = BuildClips(YardClips);

    private static FrozenDictionary<string, DragonClip> BuildClips(FrozenDictionary<string, ClipSpec> source)
    {
        Dictionary<string, DragonClip> loops = new(StringComparer.Ordinal);
        foreach (var spec in source.Values)
            if (spec.Loops)
                loops[spec.Name] = new DragonClip(spec.Name, spec.Seconds, Loops: true) { Fades = BlendIn };
        Dictionary<string, DragonClip> all = new(loops, StringComparer.Ordinal);
        foreach (var spec in source.Values)
        {
            if (spec.Loops) continue;
            var ends = spec.Next is "stand" ? OwnGround.Stand
                : spec.Next is { } next && loops.TryGetValue(next, out var loop) ? loop
                : OwnGround.Stand;
            all[spec.Name] = new DragonClip(spec.Name, spec.Seconds, Loops: false) { Ends = ends, Fades = BlendIn };
        }
        return all.ToFrozenDictionary(StringComparer.Ordinal);
    }

    internal static bool HasClip(string name) => Clips.ContainsKey(name);
    internal static bool HasYardClip(string name) => YardClips.ContainsKey(name);
    internal static bool IsWired(string name) => Wired.Contains(name);
    internal static bool IsYardWired(string name) => YardWired.Contains(name);
    internal static double DurationOf(string name) => Clips.TryGetValue(name, out var spec) ? spec.Seconds : 0;
    internal static double YardDurationOf(string name) => YardClips.TryGetValue(name, out var spec) ? spec.Seconds : 0;

    /// <summary>Resolves a requested home, yard, or walk clip name to a <see cref="DragonClip"/> using <paramref name="wired"/> (defaults to <see cref="Wired"/>). Unwired clips fall back to Lie/Stand.</summary>
    internal static DragonClip ResolveClip(string? clipName, HomePosture posture, IReadOnlySet<string>? wired = null)
    {
        if (clipName == OwnGround.Walk.Name) return OwnGround.Walk;
        if (clipName == OwnGround.Turn[0].Name) return OwnGround.Turn[0];
        if (clipName == OwnGround.Turn[1].Name) return OwnGround.Turn[1];
        if (clipName == OwnGround.Stand.Name) return OwnGround.Stand;
        var active = wired ?? Wired;
        if (clipName is { Length: > 0 } && active.Contains(clipName) && s_built.TryGetValue(clipName, out var clip))
            return clip;
        var activeYard = wired ?? YardWired;
        if (clipName is { Length: > 0 } && activeYard.Contains(clipName) && s_builtYard.TryGetValue(clipName, out var yardClip))
            return yardClip;
        return posture is HomePosture.BedRest or HomePosture.BedSleep or HomePosture.BedFlat
            ? OwnGround.Lie
            : OwnGround.Stand;
    }

    /// <summary>Two breaths per standing cycle (art/dragon/heavy.py). Only the most recent can still be heard after a slow tick.</summary>
    internal static DragonCue? StandingBreath(double prevAt, double nowAt)
    {
        var period = OwnGround.Stand.Seconds / 2;
        if (period <= 0) return null;
        var count = Math.Floor(nowAt / period + 0.5);
        if (count <= Math.Floor(prevAt / period + 0.5) || nowAt - (count - 0.5) * period > 0.5) return null;
        return count % 4 == 3 ? DragonKinds.RoostMurmur : DragonKinds.RoostNose;
    }

    // Two soft sniffs and a longer breath out (models/dragon-yard.json). No catch-up after a stall.
    internal static DragonCue? SniffBreath(double prevAt, double nowAt)
    {
        var at = nowAt >= 4.85 ? 4.85 : nowAt >= 3.6 ? 3.6 : 2.4;
        if (prevAt >= at || nowAt < at || nowAt - at > 0.3) return null;
        return at == 4.85 ? DragonKinds.RoostMurmur : DragonKinds.RoostNose;
    }

    /// <summary>Returns any heavy dust/thud moments crossed in <c>[prevAt, nowAt)</c> for <paramref name="clipName"/>.</summary>
    internal static IEnumerable<HeavyMoment> CrossedMoments(string? clipName, double prevAt, double nowAt)
    {
        if (clipName is null || nowAt <= prevAt || !Moments.TryGetValue(clipName, out var list)) yield break;
        foreach (var m in list)
            if (m.At >= prevAt && m.At < nowAt) yield return m;
    }

    /// <summary>
    /// Computes both short-end standing points for a trough (nearer end first, opposite end second):
    /// unlike quadrupeds (who stand beside the long side), the dragon stands <see cref="TroughStand"/> * <paramref name="size"/>
    /// metres off either end along local X and looks along the trough toward its middle.
    /// </summary>
    internal static (WorldPosition Near, WorldPosition Far) TroughStandCandidates(PlaceEntry trough, WorldPosition from, double size = 1.0)
    {
        var rad = trough.Yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        // Local +X = (cos, -sin)
        var dx = from.X - trough.Position.X;
        var dz = from.Z - trough.Position.Z;
        var xSign = dx * cos - dz * sin >= 0 ? 1.0 : -1.0;
        var dist = TroughStand * Math.Max(size, 0.1);
        var lx = xSign * dist;
        var near = new WorldPosition(trough.Position.X + lx * cos, trough.Position.Y, trough.Position.Z - lx * sin);
        var far = new WorldPosition(trough.Position.X - lx * cos, trough.Position.Y, trough.Position.Z + lx * sin);
        return (near, far);
    }

    /// <summary>Computes the nearer short-end standing point at a trough.</summary>
    internal static WorldPosition StandPointAtTrough(PlaceEntry trough, WorldPosition from, double size = 1.0) =>
        TroughStandCandidates(trough, from, size).Near;

    /// <summary>Converts a world point into roost-local (X, Z) coordinates where +Z is the open front (place.Yaw).</summary>
    internal static (double X, double Z) WorldToRoostLocal(PlaceEntry roost, Flat p)
    {
        var rad = roost.Yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        var dx = p.X - roost.Position.X;
        var dz = p.Z - roost.Position.Z;
        return (dx * cos - dz * sin, dx * sin + dz * cos);
    }

    /// <summary>Converts roost-local (X, Z) coordinates back to world <see cref="Flat"/> coordinates.</summary>
    internal static Flat RoostLocalToWorld(PlaceEntry roost, double lx, double lz)
    {
        var rad = roost.Yaw * Math.PI / 180.0;
        var (sin, cos) = Math.SinCos(rad);
        return new Flat(
            roost.Position.X + lx * cos + lz * sin,
            roost.Position.Z - lx * sin + lz * cos);
    }

    /// <summary>Whether the straight segment <paramref name="from"/> -> <paramref name="to"/> crosses any of the roost's 11 stone/bone obstacle boxes (expanded by scaled body half-width).</summary>
    internal static bool CrossesRoostObstacles(PlaceEntry roost, Flat from, Flat to, double size)
    {
        var pad = BodyHalfWidth * Math.Max(size, 0.1);
        var (ax, az) = WorldToRoostLocal(roost, from);
        var (bx, bz) = WorldToRoostLocal(roost, to);
        return CrossesAnyLocalBox(ax, az, bx, bz, pad);
    }

    /// <summary>
    /// Computes intermediate waypoints to steer cleanly through the roost's open front (x -7..7, +z) and around
    /// its stone ring whenever a straight walk from <paramref name="from"/> to <paramref name="to"/> would cross any of
    /// the 11 stone/bone obstacle boxes. Returns an empty list when the straight line is already clear.
    /// </summary>
    internal static List<Flat> RoostWaypoints(PlaceEntry roost, Flat from, Flat to, double size, bool returning)
    {
        var pad = BodyHalfWidth * Math.Max(size, 0.1);
        var (ax, az) = WorldToRoostLocal(roost, from);
        var (bx, bz) = WorldToRoostLocal(roost, to);
        if (!CrossesAnyLocalBox(ax, az, bx, bz, pad)) return [];

        var (outX, outZ) = returning ? (ax, az) : (bx, bz);
        var frontZ = 8.2 + pad + 0.5;
        var flankX = 11.0 + pad + 0.5;
        var backZ = -(9.0 + pad + 0.5);
        List<(double X, double Z)> local = [(0.0, frontZ)];
        if (CrossesAnyLocalBox(0.0, frontZ, outX, outZ, pad))
        {
            var side = outX >= 0 ? 1.0 : -1.0;
            local.Add((side * flankX, frontZ));
            if (CrossesAnyLocalBox(side * flankX, frontZ, outX, outZ, pad))
                local.Add((side * flankX, backZ));
        }
        if (returning) local.Reverse();

        List<Flat> world = new(local.Count);
        foreach (var (lx, lz) in local)
            world.Add(RoostLocalToWorld(roost, lx, lz));
        return world;
    }

    private static bool CrossesAnyLocalBox(double ax, double az, double bx, double bz, double pad)
    {
        foreach (var box in RoostObstacleBoxes)
            if (SegmentIntersectsAabb(ax, az, bx, bz,
                box.CenterX - box.HalfX - pad, box.CenterX + box.HalfX + pad,
                box.CenterZ - box.HalfZ - pad, box.CenterZ + box.HalfZ + pad))
                return true;
        return false;
    }

    private static bool SegmentIntersectsAabb(double ax, double az, double bx, double bz, double minX, double maxX, double minZ, double maxZ)
    {
        double tMin = 0.0, tMax = 1.0;
        if (!ClipAxis(ax, bx - ax, minX, maxX, ref tMin, ref tMax)) return false;
        if (!ClipAxis(az, bz - az, minZ, maxZ, ref tMin, ref tMax)) return false;
        return tMin <= tMax;
    }

    private static bool ClipAxis(double origin, double delta, double min, double max, ref double tMin, ref double tMax)
    {
        if (Math.Abs(delta) <= 1e-12) return origin >= min && origin <= max;
        var t1 = (min - origin) / delta;
        var t2 = (max - origin) / delta;
        if (t1 > t2) (t1, t2) = (t2, t1);
        tMin = Math.Max(tMin, t1);
        tMax = Math.Min(tMax, t2);
        return tMin <= tMax;
    }

    /// <summary>
    /// A waiting dragon may enter home/care rest poses only while calm on the ground:
    /// never while someone is climbing on, while she fights or returns from a fight, or while carried/flying.
    /// </summary>
    internal static bool MayRest(OwnRide ride) => ride.CanRestAtHome;
}

internal enum DragonLowDrinkPhase : byte { None, Entering, Drinking, Exiting }

/// <summary>
/// Tracks an out waiting dragon's ground-level water drinking sequence (<c>drink_low_in</c> -> <c>drink_low</c> -> <c>drink_low_out</c>).
/// Reads all clip lengths from <see cref="DragonHome.Clips"/> so future clip-length updates stay in one place.
/// </summary>
internal sealed class DragonLowDrink
{
    internal DragonLowDrinkPhase Phase { get; private set; }
    internal double Elapsed { get; private set; }
    internal double? WaterYaw { get; private set; }
    internal bool IsActive => Phase != DragonLowDrinkPhase.None;

    internal string? ClipName => Phase switch
    {
        DragonLowDrinkPhase.Entering => "drink_low_in",
        DragonLowDrinkPhase.Drinking => "drink_low",
        DragonLowDrinkPhase.Exiting => "drink_low_out",
        _ => null,
    };

    internal void Reset()
    {
        Phase = DragonLowDrinkPhase.None;
        Elapsed = 0;
        WaterYaw = null;
    }

    internal (string? Clip, bool Began) Step(double seconds, bool canStandAndDrink, bool wants, bool aligned, double? waterYaw, IReadOnlySet<string>? wired = null)
    {
        if (!canStandAndDrink)
        {
            Reset();
            return (null, false);
        }

        // A different patch of water may become the nearest clear one.
        // Lift the muzzle before turning and lowering it again.
        wants &= aligned;
        if (wants && waterYaw is { } wy) WaterYaw = wy;
        var active = wired ?? DragonHome.Wired;
        var hasIn = active.Contains("drink_low_in");
        var hasOut = active.Contains("drink_low_out");

        switch (Phase)
        {
            case DragonLowDrinkPhase.None:
                if (!wants) return (null, false);
                Phase = hasIn ? DragonLowDrinkPhase.Entering : DragonLowDrinkPhase.Drinking;
                Elapsed = 0;
                return (ClipName, true);

            case DragonLowDrinkPhase.Entering:
                if (!wants)
                {
                    if (hasOut && Elapsed >= 0.4)
                    {
                        Phase = DragonLowDrinkPhase.Exiting;
                        Elapsed = 0;
                        return (ClipName, true);
                    }
                    Reset();
                    return (null, false);
                }
                Elapsed += seconds;
                if (Elapsed >= DragonHome.DurationOf("drink_low_in"))
                {
                    Phase = DragonLowDrinkPhase.Drinking;
                    Elapsed = 0;
                    return (ClipName, true);
                }
                return (ClipName, false);

            case DragonLowDrinkPhase.Drinking:
                if (!wants)
                {
                    if (hasOut)
                    {
                        Phase = DragonLowDrinkPhase.Exiting;
                        Elapsed = 0;
                        return (ClipName, true);
                    }
                    Reset();
                    return (null, false);
                }
                Elapsed += seconds;
                var loopLen = DragonHome.DurationOf("drink_low");
                if (loopLen > 0) Elapsed %= loopLen;
                return (ClipName, false);

            case DragonLowDrinkPhase.Exiting:
                Elapsed += seconds;
                if (Elapsed >= DragonHome.DurationOf("drink_low_out"))
                {
                    Reset();
                    return (null, false);
                }
                return (ClipName, false);
        }
        return (null, false);
    }
}
