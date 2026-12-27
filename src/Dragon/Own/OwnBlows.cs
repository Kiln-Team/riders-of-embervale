// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The blows a tamed dragon gives, both under a rider and fighting beside her owner. Clips, moments and reach come from the tables of the wild fight (<see cref="HuntClips"/>, <see cref="HuntStroke"/>).</summary>
internal enum OwnBlow : byte
{
    None,
    Bite,
    BiteLeft,
    BiteRight,
    SnapUp,
    SwipeLeft,
    SwipeRight,
    Slam,
    LashLeft,
    LashRight,
    Gust,
    /// <summary>While hovering in the air: her wings beat down and throw smaller foes back.</summary>
    HoverGust,
}

/// <summary>Which family of moves a blow belongs to: directions of the same blow share their wait.</summary>
internal enum OwnBlowKind : byte { Bite, Swipe, Slam, Tail, Gust }

/// <summary>Everything about one blow of a tamed dragon, with no keys or screens in it.</summary>
/// <param name="Clip">The clip she plays first, taken by name from <see cref="DragonTables"/>.</param>
/// <param name="Out">A clip that brings her smoothly back to where she began, if <paramref name="Clip"/> ends elsewhere (<see cref="OwnBlow.HoverGust"/>).</param>
/// <param name="From">Seconds into the clip when harm begins.</param>
/// <param name="To">Seconds into the clip when harm ends.</param>
/// <param name="Leaves">Seconds from the start after which another clip may follow without jumping.</param>
/// <param name="Wait">Seconds until a blow of the same <see cref="Kind"/> may come again.</param>
/// <param name="Reach">Metres along the ground at size 1 from which it can strike somebody.</param>
/// <param name="Single">True: hits only the one foe squarest in the blow. False: hits everyone in reach.</param>
/// <param name="Strength">Share of <see cref="Balance.Strike"/> against an ordinary foe at factor 1.</param>
/// <param name="Shake">How hard her rider's view shakes at the moment of the blow, 0 to 1.</param>
/// <param name="HasRing">True: sends an outward shockwave ring over the ground from between her hands (<see cref="OwnSlamRing"/>).</param>
internal sealed record OwnBlowSpec(
    OwnBlow Blow,
    OwnBlowKind Kind,
    HuntBlow As,
    DragonClip Clip,
    double From,
    double To,
    double Leaves,
    double Wait,
    float Reach,
    bool Ground,
    bool Single,
    double Strength,
    DamageType DamageKind,
    HitReaction Reaction,
    byte PushBack,
    DragonCue? Sound,
    float Shake,
    bool HasRing = false,
    DragonClip? Out = null)
{
    /// <summary>Seconds over which the blow sweeps or lands.</summary>
    internal double Falls => Math.Max(To - From, 0.05);
}

/// <summary>One hit of a tamed dragon's blow on one enemy, ready for the host to deal.</summary>
internal readonly record struct OwnBlowHit(EntityId Target, OwnBlow Blow, int Amount, DamageType Kind, HitReaction Reaction, byte PushBack, bool Ring = false);

/// <summary>
/// The list of a tamed dragon's blows, their reach, timings, harm and waits. Shared between riding her and her fighting beside her owner on the ground: no keys or screens belong here.
/// </summary>
internal static class OwnBlows
{
    // ---- waits (seconds)
    internal const double BiteWait = 1.5, SwipeWait = 3, TailWait = 4, SlamWait = 8, GustWait = 10;

    // ---- direction thresholds (degrees)
    /// <summary>Degrees off her nose from which a look counts as to her left or her right.</summary>
    internal const float SideFrom = 22;

    // ---- harm multipliers on Balance.Strike(ownerLevel)
    internal const double BiteStrength = 6.0, SlamStrength = 5.5, TailStrength = 3.8, SwipeStrength = 3.6, GustStrength = 0.5;
    internal const double RingNearStrength = 3.2, RingFarStrength = 2.0;

    // ---- hovering gust reach at size 1 (metres)
    internal const float HoverGustWide = 16, HoverGustDown = 24, HoverGustUp = 6;

    /// <summary>Foe-kind scaling aligned with her breath (<see cref="OwnNumbers.Burns"/>): ordinary foes take full force, strong elites take less, and bosses only feel it.</summary>
    internal static double Against(OwnFoeKind kind) => kind switch
    {
        OwnFoeKind.Boss => 0.35,
        OwnFoeKind.Strong => 0.75,
        _ => 1,
    };

    private static readonly IReadOnlyDictionary<OwnBlow, OwnBlowSpec> s_all = Build();

    private static Dictionary<OwnBlow, OwnBlowSpec> Build()
    {
        var made = DragonNumbers.MadeAt;
        var hoverFrom = DragonTables.Moment(HuntClips.StormIn.Name, "pushes");
        var hoverLeaves = HuntClips.StormIn.Seconds + DragonTables.Moment(HuntClips.StormOut.Name, "canLeave");
        return new()
        {
            [OwnBlow.Bite] = FromHunt(OwnBlow.Bite, OwnBlowKind.Bite, HuntBlow.Bite, BiteWait, 11.2f * made, single: true, BiteStrength, DamageType.Pierce, HitReaction.Medium, 35, DragonKinds.Snarls, 0.25f),
            [OwnBlow.BiteLeft] = FromHunt(OwnBlow.BiteLeft, OwnBlowKind.Bite, HuntBlow.BiteLeft, BiteWait, 7.2f, single: true, BiteStrength, DamageType.Pierce, HitReaction.Medium, 35, DragonKinds.Snarls, 0.25f),
            [OwnBlow.BiteRight] = FromHunt(OwnBlow.BiteRight, OwnBlowKind.Bite, HuntBlow.BiteRight, BiteWait, 7.2f, single: true, BiteStrength, DamageType.Pierce, HitReaction.Medium, 35, DragonKinds.Snarls, 0.25f),
            [OwnBlow.SnapUp] = FromHunt(OwnBlow.SnapUp, OwnBlowKind.Bite, HuntBlow.SnapUp, BiteWait, HuntFlyers.JawsAhead + HuntFlyers.Jaws, single: true, BiteStrength, DamageType.Pierce, HitReaction.Heavy, 60, DragonKinds.Snarls, 0.30f),
            [OwnBlow.SwipeLeft] = FromHunt(OwnBlow.SwipeLeft, OwnBlowKind.Swipe, HuntBlow.SwipeLeft, SwipeWait, 16.5f, single: false, SwipeStrength, DamageType.Blunt, HitReaction.Heavy, 90, null, 0.55f),
            [OwnBlow.SwipeRight] = FromHunt(OwnBlow.SwipeRight, OwnBlowKind.Swipe, HuntBlow.SwipeRight, SwipeWait, 16.5f, single: false, SwipeStrength, DamageType.Blunt, HitReaction.Heavy, 90, null, 0.55f),
            [OwnBlow.Slam] = FromHunt(OwnBlow.Slam, OwnBlowKind.Slam, HuntBlow.Slam, SlamWait, HuntNumbers.RingTo, single: false, SlamStrength, DamageType.Blunt, HitReaction.ThrowIntoAir, 110, DragonKinds.DrawsUp, 0.85f, hasRing: true),
            [OwnBlow.LashLeft] = FromHunt(OwnBlow.LashLeft, OwnBlowKind.Tail, HuntBlow.LashLeft, TailWait, 9.5f, single: false, TailStrength, DamageType.Blunt, HitReaction.Heavy, 95, DragonKinds.DrawsUp, 0.60f),
            [OwnBlow.LashRight] = FromHunt(OwnBlow.LashRight, OwnBlowKind.Tail, HuntBlow.LashRight, TailWait, 9.5f, single: false, TailStrength, DamageType.Blunt, HitReaction.Heavy, 95, DragonKinds.DrawsUp, 0.60f),
            [OwnBlow.Gust] = FromHunt(OwnBlow.Gust, OwnBlowKind.Gust, HuntBlow.Gust, GustWait, 19f, single: false, GustStrength, DamageType.Blunt, HitReaction.ThrowIntoAir, 160, DragonKinds.DrawsUp, 0.45f),
            [OwnBlow.HoverGust] = new(OwnBlow.HoverGust, OwnBlowKind.Gust, HuntBlow.Storm, HuntClips.StormIn, hoverFrom, hoverFrom + 0.15, hoverLeaves, GustWait, HoverGustWide,
                Ground: false, Single: false, GustStrength, DamageType.Blunt, HitReaction.ThrowIntoAir, 160, DragonKinds.DrawsUp, 0.40f, HasRing: false, Out: HuntClips.StormOut),
        };
    }

    private static OwnBlowSpec FromHunt(OwnBlow blow, OwnBlowKind kind, HuntBlow as_, double wait, float reach, bool single, double strength, DamageType damageKind, HitReaction reaction, byte pushBack, DragonCue? sound, float shake, bool hasRing = false)
    {
        var timing = HuntClips.Timing(as_);
        return new(blow, kind, as_, timing.Clip, timing.From, timing.To, timing.Leaves, wait, reach, Ground: true, single, strength, damageKind, reaction, pushBack, sound, shake, hasRing);
    }

    /// <summary>Creatures.Near measures in three dimensions. Enclose the entire hit volume.</summary>
    internal static float SearchRadius(OwnBlow blow) => blow switch
    {
        OwnBlow.SnapUp => new Vector2(HuntFlyers.JawsAhead, HuntFlyers.JawsUp - HuntFlyers.Middle).Length() + HuntFlyers.Jaws,
        OwnBlow.HoverGust => new Vector2(HoverGustWide, HoverGustDown).Length(),
        OwnBlow.Gust => new Vector2(Of(blow).Reach, HuntFlyers.WindHigh).Length(),
        _ => new Vector2(Of(blow).Reach, HuntNumbers.HighOver).Length(),
    };

    /// <summary>Every defined blow.</summary>
    internal static IReadOnlyList<OwnBlowSpec> All { get; } = [.. s_all.Values];
    /// <summary>Every blow she can give on her feet.</summary>
    internal static IReadOnlyList<OwnBlowSpec> Ground { get; } = [.. s_all.Values.Where(static s => s.Ground)];

    internal static OwnBlowSpec Of(OwnBlow blow) => s_all[blow];

    internal static double WaitOf(OwnBlowKind kind) => kind switch
    {
        OwnBlowKind.Bite => BiteWait,
        OwnBlowKind.Swipe => SwipeWait,
        OwnBlowKind.Tail => TailWait,
        OwnBlowKind.Slam => SlamWait,
        OwnBlowKind.Gust => GustWait,
        _ => BiteWait,
    };

    /// <summary>Harm of a blow against a foe of <paramref name="kind"/>, scaled by the owner's level and the server's damage factor. Zero when <paramref name="factor"/> is zero or less.</summary>
    internal static int Damage(OwnBlow blow, OwnFoeKind kind, int ownerLevel, double factor, double part = 1) =>
        Whole(Balance.Strike(ownerLevel) * Of(blow).Strength * Against(kind) * Math.Max(0, part) * Math.Max(0, factor));

    /// <summary>Harm of a slam's shockwave ring at <paramref name="distance"/> metres from between her hands.</summary>
    internal static int RingDamage(OwnFoeKind kind, float distance, int ownerLevel, double factor, float size = 1)
    {
        var strength = distance <= HuntNumbers.RingNear * SafeSize(size) ? RingNearStrength : RingFarStrength;
        return Whole(Balance.Strike(ownerLevel) * strength * Against(kind) * Math.Max(0, factor));
    }

    /// <summary>Hit reaction by foe rank: only ordinary (smaller) enemies are thrown into the air.</summary>
    internal static HitReaction ReactionFor(OwnBlow blow, OwnFoeKind kind, bool ring = false)
    {
        var spec = Of(blow);
        if (ring) return kind switch { OwnFoeKind.Boss => HitReaction.Light, OwnFoeKind.Strong => HitReaction.Medium, _ => HitReaction.Heavy };
        if (spec.Kind == OwnBlowKind.Gust) return kind switch { OwnFoeKind.Boss => HitReaction.Light, OwnFoeKind.Strong => HitReaction.Heavy, _ => HitReaction.ThrowIntoAir };
        return kind switch
        {
            OwnFoeKind.Boss => HitReaction.Light,
            OwnFoeKind.Strong => spec.Reaction == HitReaction.ThrowIntoAir ? HitReaction.Heavy : spec.Reaction,
            _ => spec.Reaction,
        };
    }

    /// <summary>Pushback by foe rank: smaller enemies fly far from a gust or slam, bosses stand firm.</summary>
    internal static byte PushFor(OwnBlow blow, OwnFoeKind kind, bool ring = false, bool far = false)
    {
        if (kind == OwnFoeKind.Boss) return 0;
        if (ring)
        {
            var baseRing = far ? 50 : 80;
            return (byte)(kind == OwnFoeKind.Strong ? baseRing / 2 : baseRing);
        }
        var push = Of(blow).PushBack;
        return (byte)(kind == OwnFoeKind.Strong ? push / 2 : push);
    }

    private static int Whole(double damage) => damage <= 0 ? 0 : Math.Max(1, (int)Math.Round(damage));

    // ---------------------------------------------------------------------------------------------------- geometry and hits

    /// <summary>A world-relative offset into the dragon's unscaled local frame (X right, Y up, Z ahead at size 1).</summary>
    internal static Vector3 Local(Vector3 at, Vector3 feet, float yawDegrees, float size = 1) =>
        Vector3.Transform(at - feet, HuntWay.Level(-yawDegrees)) / SafeSize(size);

    /// <summary>Whether <paramref name="blow"/> can reach a place in the dragon's unscaled local frame.</summary>
    internal static bool Reaches(OwnBlow blow, Vector3 local, float more = 0)
    {
        if (blow == OwnBlow.None) return false;
        if (blow == OwnBlow.HoverGust)
            return DragonPrey.Flat(local) <= HoverGustWide + more && local.Y >= -HoverGustDown - more && local.Y <= HoverGustUp + more;
        // Straight bite also catches foes pressed close under her chin (where the wild fight uses Snap).
        if (blow == OwnBlow.Bite)
            return HuntStroke.Reaches(HuntBlow.Bite, local, more) || HuntStroke.Reaches(HuntBlow.Snaps, local, more);
        return HuntStroke.Reaches(Of(blow).As, local, more);
    }

    /// <summary>Whether <paramref name="blow"/> sweeps through <paramref name="local"/> between <paramref name="fromDone"/> and <paramref name="toDone"/> (0 to 1 of its harm window).</summary>
    internal static bool Hits(OwnBlow blow, Vector3 local, float fromDone, float toDone)
    {
        if (blow == OwnBlow.None) return false;
        if (blow == OwnBlow.HoverGust) return Reaches(blow, local);
        if (blow == OwnBlow.Bite) return Reaches(blow, local);
        var as_ = Of(blow).As;
        var from = Math.Clamp(fromDone, 0, 1);
        var to = Math.Clamp(Math.Max(toDone, from), 0, 1);
        var looks = Math.Max(1, (int)MathF.Ceiling((to - from) / 0.12f));
        for (var i = 1; i <= looks; i++)
            if (HuntStroke.Hits(as_, local, float.Lerp(from, to, (float)i / looks))) return true;
        return false;
    }

    /// <summary>Damage falloff at <paramref name="local"/> (1 at the sweet spot, less at the wingtip or in the gust's wind).</summary>
    internal static double Part(OwnBlow blow, Vector3 local) => blow is OwnBlow.None or OwnBlow.HoverGust ? 1 : HuntStroke.Part(Of(blow).As, local);

    /// <summary>Where the show draws dust, wind and shakes for this blow, scaled to <paramref name="size"/>.</summary>
    internal static (DragonDoes What, Vector3 At, Vector3 Way, float Reach) Seen(OwnBlow blow, float size = 1)
    {
        var s = SafeSize(size);
        if (blow == OwnBlow.HoverGust) return (DragonDoes.Gust, default, Vector3.UnitZ, MathF.Max(HoverGustWide * s, DragonFeel.FromAbove));
        var (what, at, way, reach) = HuntStroke.Seen(Of(blow).As);
        return (what, at * s, way, reach * s);
    }

    /// <summary>How her feet carry her round in a blow that turns her (the wing swipes). Empty: she stands in it.</summary>
    internal static IReadOnlyList<DragonStride> Walked(OwnBlow blow) => blow is OwnBlow.None or OwnBlow.HoverGust ? [] : HuntClips.WayOf(Of(blow).As);

    // ---------------------------------------------------------------------------------------------------- choosing a blow

    /// <summary>Which bite fits the rider's look: up at an overhead foe, left, right, or straight ahead.</summary>
    internal static OwnBlow BiteFor(float lookSideDegrees, bool snapUp) =>
        snapUp ? OwnBlow.SnapUp
        : lookSideDegrees <= -SideFrom ? OwnBlow.BiteLeft
        : lookSideDegrees >= SideFrom ? OwnBlow.BiteRight
        : OwnBlow.Bite;

    /// <summary>Which wing swipe fits the rider's look; straight ahead alternates left and right.</summary>
    internal static OwnBlow SwipeFor(float lookSideDegrees, bool lastLeft) =>
        lookSideDegrees <= -SideFrom ? OwnBlow.SwipeLeft
        : lookSideDegrees >= SideFrom ? OwnBlow.SwipeRight
        : lastLeft ? OwnBlow.SwipeRight : OwnBlow.SwipeLeft;

    /// <summary>Which tail lash fits the rider's look; straight ahead alternates left and right.</summary>
    internal static OwnBlow TailFor(float lookSideDegrees, bool lastLeft) =>
        lookSideDegrees <= -SideFrom ? OwnBlow.LashLeft
        : lookSideDegrees >= SideFrom ? OwnBlow.LashRight
        : lastLeft ? OwnBlow.LashRight : OwnBlow.LashLeft;

    /// <summary>True when any foe stands or flies above her head where <see cref="OwnBlow.SnapUp"/> reaches.</summary>
    internal static bool HasSnapUpTarget(Vector3 feet, float yawDegrees, float size, IReadOnlyList<OwnFoe> foes, float more = 0)
    {
        foreach (var foe in foes)
            if (Reaches(OwnBlow.SnapUp, Local(foe.At, feet, yawDegrees, size), more)) return true;
        return false;
    }

    /// <summary>Picks the foe closest to the blow's focus point, for single-target blows like a bite.</summary>
    internal static OwnFoe? ClosestTarget(OwnBlow blow, Vector3 feet, float yawDegrees, float size, IEnumerable<OwnFoe> candidates)
    {
        var focus = Seen(blow, 1).At;
        OwnFoe? best = null;
        var least = float.PositiveInfinity;
        foreach (var foe in candidates)
        {
            var d = (Local(foe.At, feet, yawDegrees, size) - focus).LengthSquared();
            if (d < least) (best, least) = (foe, d);
        }
        return best;
    }

    /// <summary>Picks a ready ground blow that reaches a foe at <paramref name="foeLocal"/> (unscaled local metres), for a dragon fighting on her own.</summary>
    internal static OwnBlow PickGround(Vector3 foeLocal, Func<OwnBlowKind, bool>? ready = null)
    {
        bool Can(OwnBlow blow) => (ready is null || ready(Of(blow).Kind)) && Reaches(blow, foeLocal);
        var left = foeLocal.X <= 0;
        var behind = MathF.Abs(HuntStroke.Side(foeLocal)) >= 115;
        // Priority: overhead snap, jaws in front/side, tail behind (or wing swipe beside), slam, then gust.
        ReadOnlySpan<OwnBlow> order = (left, behind) switch
        {
            (true, true) => [OwnBlow.SnapUp, OwnBlow.Bite, OwnBlow.BiteLeft, OwnBlow.BiteRight, OwnBlow.LashLeft, OwnBlow.LashRight, OwnBlow.SwipeLeft, OwnBlow.SwipeRight, OwnBlow.Slam, OwnBlow.Gust],
            (false, true) => [OwnBlow.SnapUp, OwnBlow.Bite, OwnBlow.BiteRight, OwnBlow.BiteLeft, OwnBlow.LashRight, OwnBlow.LashLeft, OwnBlow.SwipeRight, OwnBlow.SwipeLeft, OwnBlow.Slam, OwnBlow.Gust],
            (true, false) => [OwnBlow.SnapUp, OwnBlow.Bite, OwnBlow.BiteLeft, OwnBlow.BiteRight, OwnBlow.SwipeLeft, OwnBlow.SwipeRight, OwnBlow.LashLeft, OwnBlow.LashRight, OwnBlow.Slam, OwnBlow.Gust],
            (false, false) => [OwnBlow.SnapUp, OwnBlow.Bite, OwnBlow.BiteRight, OwnBlow.BiteLeft, OwnBlow.SwipeRight, OwnBlow.SwipeLeft, OwnBlow.LashRight, OwnBlow.LashLeft, OwnBlow.Slam, OwnBlow.Gust],
        };
        foreach (var blow in order)
            if (Can(blow)) return blow;
        return OwnBlow.None;
    }

    private static float SafeSize(float size) => float.IsFinite(size) && size > 0.1f ? size : 1;
}

/// <summary>Tracks cooldowns of a tamed dragon's blow families on a deterministic clock.</summary>
internal sealed class OwnBlowWaits
{
    private readonly double[] _ready = new double[5];

    internal bool Ready(OwnBlowKind kind, double now) => now >= _ready[(int)kind];

    internal double Left(OwnBlowKind kind, double now) => Math.Max(0, _ready[(int)kind] - now);

    internal void Start(OwnBlowKind kind, double now) => _ready[(int)kind] = now + OwnBlows.WaitOf(kind);

    internal void Reset() => Array.Clear(_ready);
}

/// <summary>The outward shockwave ring of a slam over the ground: hits grounded enemies once as the wave passes them.</summary>
internal sealed class OwnSlamRing
{
    private readonly Vector3 _at;
    private readonly float _size;
    private readonly HashSet<EntityId> _past = [];
    private readonly HashSet<EntityId> _struck;
    private float _far;

    internal OwnSlamRing(Vector3 at, float size = 1, HashSet<EntityId>? alreadyHit = null)
    {
        _size = float.IsFinite(size) && size > 0.1f ? size : 1;
        _at = at;
        _far = HuntNumbers.RingFrom * _size;
        // The hands can still strike while the ring starts moving. They share this blow's hits in both directions.
        _struck = alreadyHit ?? [];
    }

    internal Vector3 At => _at;
    internal float Far => _far;
    internal bool Over => _far > (HuntNumbers.RingTo + HuntNumbers.RingThick) * _size;

    /// <summary>Advances the ring by <paramref name="seconds"/> and returns every grounded foe newly struck.</summary>
    internal IReadOnlyList<OwnBlowHit> Step(double seconds, IReadOnlyList<OwnFoe> foes, int ownerLevel, double factor, Func<Vector3, bool>? atBase = null, Func<Vector3, double?>? ground = null)
    {
        var before = _far;
        _far += HuntNumbers.RingSpeed * _size * (float)seconds;
        var limit = HuntNumbers.RingTo * _size;
        var thick = HuntNumbers.RingThick * _size;
        List<OwnBlowHit> hits = [];
        foreach (var foe in foes)
        {
            if (_past.Contains(foe.Entity) || _struck.Contains(foe.Entity)) continue;
            var off = foe.At - _at;
            var far = (float)DragonPrey.Flat(off);
            if (far > _far) continue;
            // The wave has a moving edge. It never fills the disk behind it.
            var floor = ground?.Invoke(foe.At + Vector3.UnitY) ?? _at.Y;
            if (far < before - thick || foe.At.Y - floor > HuntNumbers.RingUnder || off.Y is < -4f or > 2.5f)
            {
                _past.Add(foe.Entity);
                continue;
            }
            if (far > _far - thick) continue;
            _past.Add(foe.Entity);
            if (far > limit || atBase?.Invoke(foe.At) == true) continue;
            var amount = OwnBlows.RingDamage(foe.Kind, far, ownerLevel, factor, _size);
            if (amount <= 0) continue;
            _struck.Add(foe.Entity);
            var isFar = far > HuntNumbers.RingNear * _size;
            hits.Add(new(foe.Entity, OwnBlow.Slam, amount, DamageType.Blunt, OwnBlows.ReactionFor(OwnBlow.Slam, foe.Kind, ring: true), OwnBlows.PushFor(OwnBlow.Slam, foe.Kind, ring: true, far: isFar), Ring: true));
        }
        return hits;
    }
}
