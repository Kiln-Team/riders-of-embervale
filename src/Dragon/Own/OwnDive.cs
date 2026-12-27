// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What kind of dive finish runs from commit until she stands.</summary>
internal enum OwnDiveKind : byte
{
    /// <summary>Full dive strike with a crater: bomb_land (short crater stay, no bomb_stuck loop) then bomb_out to the rim.</summary>
    Crater,
    /// <summary>Full dive strike with fireball and harm on whole ground (no hole allowed or hourly crater cap reached): no climb-out.</summary>
    Whole,
    /// <summary>Hard landing without fireball or hole: out of breath, on cooldown, or no room to climb out (cave).</summary>
    Drop,
}

/// <summary>Whether a crater may be dug at a dive spot, and how deep.</summary>
/// <param name="Depth">Planned crater depth in metres; 0 means no hole may be dug.</param>
/// <param name="Bowl">Whether the wider 18 m bowl also fits there.</param>
/// <param name="Why">Why no hole may be dug, for the log.</param>
internal readonly record struct DiveHole(float Depth, bool Bowl, string Why = "");

/// <summary>Per-dragon dive cooldown and rolling hourly cap on digging craters, saved with her.</summary>
internal sealed class OwnDiveLimits
{
    internal const double Cooldown = 40;
    internal const int MaxCratersPerHour = 6;
    internal const double CraterWindow = 3600;

    public List<double> Craters { get; set; } = [];
    public double? ReadyAt { get; set; }

    /// <summary>Seconds left before the dragon may dive-strike again; 0 when ready.</summary>
    internal double CooldownLeft(double now) => Math.Max(0, (ReadyAt ?? now) - now);

    /// <summary>How many digging craters this dragon has made in the last hour.</summary>
    internal int CratersInLastHour(double now)
    {
        Prune(now);
        return Craters.Count;
    }

    /// <summary>Whether this dragon may still dig another crater in the current hour.</summary>
    internal bool CanDig(double now) => CratersInLastHour(now) < MaxCratersPerHour;

    /// <summary>Records a full dive strike (starting the 40 s cooldown, and counting a digging crater if one was dug).</summary>
    internal void RecordStrike(double now, bool dug)
    {
        ReadyAt = now + Cooldown;
        if (!dug) return;
        Prune(now);
        Craters.Add(now);
    }

    private void Prune(double now)
    {
        Craters ??= [];
        Craters.RemoveAll(at => now - at >= CraterWindow);
    }
}

/// <summary>Moments raised by <see cref="OwnDive.Step"/> in one server step.</summary>
internal readonly record struct OwnDiveEvents(bool Struck, bool Dropped, bool ClimbsBegan, bool EdgeBroke, bool HandsSlammed);

/// <summary>
/// Controls a ridden dragon's body from commit (0.5 s before strike) until she stands on the rim (crater) or whole ground (whole-ground strike / hard landing).
/// Reuses the wild dragon fight's clip tables (<see cref="HuntWay.DivePose"/>, <see cref="HuntClips"/>) with zero hardcoded clip metres.
/// </summary>
internal sealed class OwnDive
{
    // ---- trigger thresholds (measured against real OwnWay physics; see out/dragon/ride-fight/DIVE.md)
    /// <summary>Minimum height over ground when the steep dive begins.</summary>
    internal const double StartHeight = 40;
    /// <summary>Steepness (degrees below horizontal) required for the rider's look and at commit.</summary>
    internal const double SteepAngle = 55;
    /// <summary>Actual path steepness and speed needed for the 1.5 s warning so a 40 m cruise dive warns while pitching down.</summary>
    internal const double WarnPath = 35, WarnSpeed = 36;
    /// <summary>Speed on reaching the ground, projected from the last free flight step.</summary>
    internal const double StrikeSpeed = 45;
    /// <summary>Warning lead time (seconds before impact) and commit time (straight from bomb_land's blow moment).</summary>
    internal const double WarnBefore = 1.5;
    internal const double CommitBefore = 0.5;
    /// <summary>Share of the dragon's breath spent on a full dive strike (half the bar).</summary>
    internal const double BreathCost = 0.5;
    /// <summary>Water depth over ground that counts as water to pull out of.</summary>
    internal const double WaterDepth = 0.1;
    /// <summary>Ceiling height clearance (at size 1) required above crater and rim to climb out (cave check).</summary>
    internal const float ClimbRoomHigh = 14;
    /// <summary>Maximum rim elevation change relative to strike ground for climb-out.</summary>
    internal const float MaxRimStep = 4;

    // ---- harm & knockback
    /// <summary>Full dive strike: full harm within 9 m, linear falloff to 14 m, about three full charged breaths' worth.</summary>
    internal const float FullHarmRadius = 9, FarHarmRadius = 14, HarmHeight = 6;
    internal const double DiveBreaths = 3 * OwnNumbers.HotMost;
    /// <summary>Hard landing (drop): little harm in a smaller radius.</summary>
    internal const float DropFullRadius = 6, DropFarRadius = 9;
    internal const double DropBreaths = 0.5;
    /// <summary>Climb-out hand slam burst harm.</summary>
    internal const double OutBreaths = 1.0;

    // ---- clip moments from DragonTables (never hardcoded)
    private static readonly DragonClip s_drop = HuntClips.Of(HuntBlow.Drops);
    internal static readonly double DropStrikes = DragonTables.Moment("drop", "breastFalls");
    internal static readonly double DropLeaves = DragonTables.Moment("drop", "canLeave");
    internal static readonly double WholeStrikes = HuntClips.FeetFall;
    internal static readonly double WholeLeaves = DragonTables.Moment("leap_land", "canLeave");

    private readonly DragonHold _holds = new();
    private readonly Vector3 _startAt, _startVel;
    private readonly float _startNose;
    private Vector3 _velocity, _sent;
    private Quaternion _attitude;
    private float _deep, _depth;
    internal bool HasHole => _depth > 0;
    private double? _outAt;
    private bool _struck, _dropped, _edge, _hands;

    internal OwnDiveKind Kind { get; }
    /// <summary>Center of the strike on the ground (local metres).</summary>
    internal Vector3 Spot { get; }
    /// <summary>Root anchor of the crater clip (a step behind <see cref="Spot"/>, as <see cref="HuntWay.LiesBehind"/>).</summary>
    internal Vector3 Falls { get; }
    internal float Yaw { get; }
    internal float Size { get; }
    internal bool BowlMay { get; }
    /// <summary>Height of the rim relative to <see cref="Spot"/>.Y.</summary>
    internal float Rises { get; }
    internal Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(Yaw));
    internal Vector3 Feet { get; private set; }
    internal double In { get; private set; }
    internal DragonClip Clip { get; private set; }
    internal double ClipAt { get; private set; }
    internal bool Began { get; private set; }
    internal bool Done { get; private set; }
    internal bool Struck => _struck || _dropped;
    internal bool Climbing => _outAt is not null;

    /// <summary>Existing rider pose for the current moment of the dive (no new poses).</summary>
    internal RidePose Pose => Kind switch
    {
        OwnDiveKind.Crater when _outAt is { } began => In - began < 1.8 ? RidePose.Pulls : RidePose.Rides,
        OwnDiveKind.Crater => In < HuntClips.BombStrikes ? RidePose.Low : In < HuntClips.BombStrikes + 1.0 ? RidePose.Bumps : RidePose.Low,
        OwnDiveKind.Whole => In < WholeStrikes ? RidePose.Low : RidePose.Bumps,
        _ => In < DropStrikes ? RidePose.Low : RidePose.Bumps,
    };

    /// <summary>Horizontal distance ahead of <see cref="Spot"/> where her feet stand on the rim after bomb_out.</summary>
    internal static float RimAhead(float size) => Math.Max((HuntWay.OutAhead - HuntWay.LiesBehind) * size, HuntGround.DiveWide / 2 + 0.25f);

    /// <summary>Linear distance falloff: 1 within <paramref name="full"/>, falling linearly to 0 at <paramref name="far"/>.</summary>
    internal static double HarmShare(double flatDistance, double full, double far) =>
        flatDistance <= full ? 1 : flatDistance >= far || far <= full ? 0 : (far - flatDistance) / (far - full);

    /// <summary>Share of a foe's max health dealt at that horizontal distance.</summary>
    internal static double HarmOf(OwnFoeKind kind, double breaths, double flatDistance, double full, double far) =>
        OwnNumbers.Burns(kind) * breaths * HarmShare(flatDistance, full, far);

    internal OwnDive(OwnDiveKind kind, Vector3 spot, float yaw, float size, Vector3 startAt, Vector3 startVel, float startNose, float rises, bool bowlMay)
    {
        (Kind, Spot, Yaw, Size, _startAt, _startVel, _startNose, BowlMay, Rises) = (kind, spot, yaw, size, startAt, startVel, startNose, bowlMay, rises);
        Falls = spot - Ahead * (HuntWay.LiesBehind * size);
        // A planned depth is not a hole. The first reading after the blow starts her descent.
        _velocity = _sent = startVel;
        _attitude = HuntWay.Level(yaw) * HuntWay.Tipped(startNose, 0);
        Feet = startAt - Vector3.Transform(DragonNumbers.Turns * size, _attitude);
        Clip = kind switch
        {
            OwnDiveKind.Crater => HuntClips.BombLand,
            OwnDiveKind.Whole => HuntClips.LeapLand,
            _ => s_drop,
        };
        Began = true;
    }

    /// <summary>Updates target crater depth once the real terrain has settled under her.</summary>
    internal void SetDepth(float actualDepth)
    {
        if (Kind == OwnDiveKind.Crater) _depth = Math.Clamp(actualDepth / Size, 0, HuntWay.Lies);
    }

    internal DragonOrder Step(float seconds, double passes, Vector3 at, out OwnDiveEvents events)
    {
        // The clip and the velocity order have to cover the same interval, even on a late server.
        var dt = Math.Clamp(double.IsFinite(passes) ? passes : seconds, 0.001, 0.5);
        seconds = (float)dt;
        var prev = In;
        In += dt;
        ClipAt += dt;
        Began = prev == 0;
        if (Began) _holds.Step(_startAt, _startAt, Vector3.Zero, seconds, 0);
        events = default;

        return Kind switch
        {
            OwnDiveKind.Crater => StepCrater(seconds, at, out events),
            OwnDiveKind.Whole => StepWhole(seconds, at, out events),
            _ => StepDrop(seconds, at, out events),
        };
    }

    private DragonOrder StepCrater(float seconds, Vector3 at, out OwnDiveEvents events)
    {
        bool struck = false, climbs = false, edge = false, hands = false;
        if (!_struck && In >= HuntClips.BombStrikes)
        {
            _struck = true;
            struck = true;
        }
        // Go straight from bomb_land into bomb_out, skipping the bomb_stuck loop.
        if (_outAt is null && In >= HuntClips.BombLand.Seconds)
        {
            _outAt = HuntClips.BombLand.Seconds;
            Clip = HuntClips.BombOut;
            ClipAt = In - _outAt.Value;
            Began = true;
            climbs = true;
        }
        if (_outAt is { } began)
        {
            var outIn = In - began;
            if (!_edge && outIn >= HuntClips.OutBreaks)
            {
                _edge = true;
                edge = true;
            }
            if (!_hands && outIn >= HuntClips.OutStrikes)
            {
                _hands = true;
                hands = true;
            }
            if (outIn >= HuntClips.BombOut.Seconds) Done = true;
        }

        _deep = MathF.Min(_depth, _deep + _depth * MathF.Min(1, 4 * seconds));
        var (place, feet, nose) = PoseAt(In);
        Feet = feet;
        _velocity = _holds.Step(place, at, _sent, seconds, (float)OwnNumbers.Fastest);
        _attitude = HuntWay.Level(Yaw) * HuntWay.Tipped(nose, 0);
        _sent = _velocity;
        events = new(struck, false, climbs, edge, hands);
        return new(_velocity, _attitude, 0, nose);
    }

    private (Vector3 At, Vector3 Feet, float Nose) PoseAt(double t)
    {
        var pose = HuntWay.DivePose(Falls, Yaw, t, _outAt, _deep, Rises, Size);
        if (_outAt is { } climbed)
        {
            // A small body's stride can end inside a full-size crater.
            var extra = RimAhead(Size) - (HuntWay.OutAhead - HuntWay.LiesBehind) * Size;
            var more = Ahead * extra * DragonFlight.Soft((float)((t - climbed) / HuntClips.BombOut.Seconds));
            return (pose.At + more, pose.Feet + more, pose.Nose);
        }
        if (t >= HuntClips.BombStrikes) return pose;
        // Join from the actual flight over the whole approach, even at a boost or on a small body.
        var s = DragonFlight.Soft((float)(t / HuntClips.BombStrikes));
        var free = _startAt + _startVel * (float)t;
        var at = Vector3.Lerp(free, pose.At, s);
        at.Y = Math.Max(at.Y, pose.At.Y - Math.Max(0, pose.Feet.Y - Spot.Y));
        var nose = float.Lerp(_startNose, pose.Nose, s);
        var feet = at - Vector3.Transform(DragonNumbers.Turns * Size, HuntWay.Level(Yaw) * HuntWay.Tipped(nose, 0));
        return (at, feet, nose);
    }

    private DragonOrder StepWhole(float seconds, Vector3 at, out OwnDiveEvents events)
    {
        var struck = false;
        if (!_struck && In >= WholeStrikes)
        {
            _struck = true;
            struck = true;
        }
        if (In >= WholeLeaves) Done = true;
        events = new(struck, false, false, false, false);
        return StepGroundLanding(seconds, at, WholeStrikes);
    }

    private DragonOrder StepDrop(float seconds, Vector3 at, out OwnDiveEvents events)
    {
        var dropped = false;
        if (!_dropped && In >= DropStrikes)
        {
            _dropped = true;
            dropped = true;
        }
        if (In >= DropLeaves) Done = true;
        events = new(false, dropped, false, false, false);
        return StepGroundLanding(seconds, at, CommitBefore);
    }

    /// <summary>Smoothly brings her onto <see cref="Spot"/> by <paramref name="touchAt"/> without dipping underground, then holds her grounded.</summary>
    private DragonOrder StepGroundLanding(float seconds, Vector3 at, double touchAt)
    {
        var level = HuntWay.Level(Yaw);
        var stoodAt = Spot + Vector3.Transform(DragonNumbers.Turns * Size, level);
        Vector3 place;
        float nose;
        if (In < touchAt)
        {
            var u = Math.Clamp((float)(In / touchAt), 0, 1);
            var s = DragonFlight.Soft(u);
            // Smooth quadratic vertical deceleration so she hits Spot at touchAt and never dips underground.
            var horiz = Vector3.Lerp(_startAt with { Y = 0 }, stoodAt with { Y = 0 }, s);
            var y = MathF.Max(stoodAt.Y, float.Lerp(_startAt.Y, stoodAt.Y, 1 - (1 - u) * (1 - u)));
            place = new(horiz.X, y, horiz.Z);
            nose = float.Lerp(_startNose, 0, s);
        }
        else
        {
            place = stoodAt;
            nose = 0;
        }
        _attitude = level * HuntWay.Tipped(nose, 0);
        Feet = place - Vector3.Transform(DragonNumbers.Turns * Size, _attitude);
        _velocity = _holds.Step(place, at, _sent, seconds, 40);
        _sent = _velocity;
        return new(_velocity, _attitude, 0, nose);
    }
}
