// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>What kind of impassable hazard lies ahead on loaded cells.</summary>
internal enum GroundHazard : byte { None, Wall, Cliff }

/// <summary>What a mount's ground sense found in front of and beneath it.</summary>
/// <param name="Slope">Smoothed longitudinal ground grade (radians, nose up positive). Zero when unknown.</param>
/// <param name="Curvature">Slope ahead minus slope behind (negative on a convex crest).</param>
/// <param name="Clearance">Metres between body feet and loaded ground directly beneath; null when unknown.</param>
/// <param name="CrestGrace">True while briefly over a convex crest with loaded ground within reach below.</param>
/// <param name="AutoHop">True when a verified hoppable ledge (> 0.85 m .. hop_max) with verified landing and headroom lies just ahead.</param>
/// <param name="NudgeSign">-1 to bend left, +1 to bend right around a shoulder obstacle toward verified walkable support; 0 for straight.</param>
/// <param name="NudgeStrength">0 to 1 blend weight for <paramref name="NudgeSign"/>.</param>
/// <param name="Hazard">Impassable wall or cliff ahead on loaded cells.</param>
/// <param name="HazardDistance">Metres to the hazard (only meaningful when <paramref name="Hazard"/> != None).</param>
/// <param name="Queries">Number of ground cell queries performed on this step.</param>
internal readonly record struct GroundReading(
    double Slope,
    double Curvature,
    double? Clearance,
    bool CrestGrace,
    bool AutoHop,
    int NudgeSign,
    double NudgeStrength,
    GroundHazard Hazard,
    double HazardDistance,
    int Queries,
    double? LandingY = null);

/// <summary>Zero-allocation reader of Enshrouded's <c>MovementCollider.results</c> for prop/wall sweep contacts (<c>hasSpheroidCollision</c>, <c>spheroidNormal</c>).</summary>
internal sealed class ColliderSense
{
    private const string Component = "MovementCollider";
    private const int BufferSize = 80;
    private int _isSetAt = -1, _spheroidAt = -1, _normalAt = -1;
    private bool _looked;

    [InlineArray(BufferSize)]
    private struct Raw { private byte _first; }

    /// <summary>Returns whether the upright collider sweep hit a solid/prop in the last step and its push-back normal; null when unavailable.</summary>
    internal (bool Hit, Vector3 Normal)? Read(EntityId body)
    {
        if (!World.Available || !GameTypes.Available) return null;
        if (!_looked) Resolve();
        if (_isSetAt < 0 || _spheroidAt < 0 || _normalAt < 0) return null;
        if (!World.TryRead<Raw>(body, Component, out var raw)) return null;
        if (raw[_isSetAt] == 0) return (false, Vector3.Zero);
        var hit = raw[_spheroidAt] != 0;
        if (!hit) return (false, Vector3.Zero);
        var span = (ReadOnlySpan<byte>)raw;
        var normal = new Vector3(
            BitConverter.ToSingle(span[_normalAt..]),
            BitConverter.ToSingle(span[(_normalAt + 4)..]),
            BitConverter.ToSingle(span[(_normalAt + 8)..]));
        return (true, normal);
    }

    private void Resolve()
    {
        _looked = true;
        if (GameTypes.Find(Component)?.Field("results") is not { } results) return;
        if (results.Type.Field("m_isSet") is not { } isSet || results.Type.Field("m_value") is not { } valField) return;
        if (valField.Type.Field("hasSpheroidCollision") is not { } sph || valField.Type.Field("spheroidNormal") is not { } nrm) return;
        var isSetAt = results.Offset + isSet.Offset;
        var baseVal = results.Offset + valField.Offset;
        var sphAt = baseVal + sph.Offset;
        var nrmAt = baseVal + nrm.Offset;
        if (isSetAt is >= 0 and < BufferSize && sphAt is >= 0 and < BufferSize && nrmAt is >= 0 and <= BufferSize - 12)
            (_isSetAt, _spheroidAt, _normalAt) = (isSetAt, sphAt, nrmAt);
    }
}

/// <summary>
/// Per-mount server terrain sense shared by ridden mounts (<see cref="Ride"/>) and following mounts (<see cref="HorseFollow"/>).
/// Uses <see cref="Queries.GroundHeight"/> (cached 4 m voxel cell blocks, zero ray budget) plus zero-cost collider sweep contact.
/// Keeps slope lookahead and obstacle stopping sight distance distinct, preserves unloaded/unknown cells as unknown,
/// and requires verified landing support and headroom before ordering any auto-hop.
/// </summary>
internal sealed class GroundSense
{
    /// <summary>Enshrouded's native voxel step-up height (<c>MovementColliderConfig.maxStepHeightVoxels</c>); ordinary steps up to this need no hop.</summary>
    internal const double NativeVoxelStep = 0.85;
    /// <summary>Convex crest curvature threshold (rise/m change) and maximum ground clearance for crest-float grace.</summary>
    internal const double CrestCurvature = -0.06, CrestClearance = 1.25, CrestMemory = 0.30;
    /// <summary>Speed below which a stationary mount makes zero ground queries.</summary>
    internal const double StillSpeed = 0.25;
    /// <summary>Slope smoothing rate (1/s) to filter 0.5 m voxel steps into a smooth macro grade.</summary>
    private const double SlopeSmooth = 12.0;

    private GroundReading _last;
    private double _slope;
    private double _crestRecent;
    private double _sinceSample = double.PositiveInfinity;
    private double _nudgeWatchDist, _lastYaw;
    private int _stepSkip, _whiskerPhase;
    private bool _hasSlope;

    internal void Reset()
    {
        _last = default;
        (_slope, _crestRecent, _sinceSample, _nudgeWatchDist, _stepSkip, _whiskerPhase, _hasSlope) = (0, 0, double.PositiveInfinity, 0, 0, 0, false);
    }

    /// <summary>Samples terrain around and ahead of a mount. On skipped cadence steps returns the cached reading with 0 queries.</summary>
    /// <param name="feet">Mount world position at feet.</param>
    /// <param name="yawDegrees">Heading to sense along, in degrees (0 = +Z, 90 = +X).</param>
    /// <param name="speed">Current forward speed in m/s.</param>
    /// <param name="moving">True when the rider or follower asks to move forward (or mount is moving).</param>
    /// <param name="brakeAccel">Available braking deceleration (m/s^2) for distinct obstacle stopping sight distance.</param>
    /// <param name="dt">Elapsed seconds since last tick.</param>
    /// <param name="mount">Mount parameters (pathing limits, headroom).</param>
    /// <param name="pathing">Whether auto-pathing hazard/ledge/shoulder checks are enabled.</param>
    /// <param name="airborne">True while already airborne.</param>
    /// <param name="under">Cell height probe (<see cref="LoadedLand.Under"/>); returns null if unavailable.</param>
    /// <param name="spheroid">Last step collider sweep contact (catches props unseen by voxel cells).</param>
    /// <param name="everySteps">Resample every N steps when ridden (default 2 -> 1.5..2.5 queries/step on open ground).</param>
    /// <param name="minInterval">Optional minimum seconds between samples (e.g. 0.10 s for following mounts).</param>
    /// <param name="jumpFactor">Effective jump height multiplier (gifts and care); below 1 lowers the hop ceiling so ledges that no longer clear brake cleanly instead of hitting the lip.</param>
    internal GroundReading Sense(
        WorldPosition feet,
        double yawDegrees,
        double speed,
        bool moving,
        double brakeAccel,
        double dt,
        Mount mount,
        bool pathing,
        bool airborne,
        Func<WorldPosition, double, GroundHeightReading?> under,
        (bool Hit, Vector3 Normal)? spheroid,
        int everySteps = 2,
        double minInterval = 0,
        double jumpFactor = 1.0)
    {
        if (dt > 0)
        {
            _sinceSample += dt;
            _crestRecent = Math.Max(0, _crestRecent - dt);
        }

        // Standing still with no move ask: zero queries per step.
        if (!moving && Math.Abs(speed) < StillSpeed && !airborne)
        {
            Reset();
            return default;
        }

        // A held throttle against the same obstacle needs an occasional recheck,
        // not the whole bisection sixty times a second. A turn always looks anew.
        if (speed == 0 && _last.Hazard != GroundHazard.None && _sinceSample < 0.1
            && Math.Abs(Handling.Off(yawDegrees, _lastYaw)) < 1)
            return _last with { Queries = 0 };
        var urgent = double.IsPositiveInfinity(_sinceSample) || spheroid is { Hit: true } || airborne
            || _last.Hazard != GroundHazard.None || _last.AutoHop || _last.NudgeSign != 0;
        if (!urgent && minInterval > 0 && _sinceSample < minInterval)
            return _last with { Queries = 0 };
        if (!urgent && minInterval <= 0 && ++_stepSkip < Math.Max(1, everySteps))
            return _last with { Queries = 0 };

        _lastYaw = yawDegrees;
        var sampledFor = _sinceSample;
        _stepSkip = 0;
        _sinceSample = 0;

        var rad = yawDegrees * (Math.PI / 180.0);
        var (fx, fz) = (Math.Sin(rad), Math.Cos(rad));
        var (rx, rz) = (fz, -fx); // right vector (+90 deg yaw)
        var queries = 0;

        // Probe helper preserving unknown (!Ok) as distinct from loaded-void (Ok && !Found) and inside-solid (Ok && Inside).
        (bool Known, bool Found, bool Inside, double Height) ProbeAt(double ahead, double right, double upStart, double maxDown)
        {
            queries++;
            var p = new WorldPosition(feet.X + fx * ahead + rx * right, feet.Y + upStart, feet.Z + fz * ahead + rz * right);
            if (under(p, maxDown) is not { Ok: true } r) return (false, false, false, 0);
            return (true, r.Found, r.Inside, r.Height);
        }

        // Slope-aware probe helper: adjusts search start & depth along the current grade so smooth +30/-38 deg hills never hit Inside or miss ground.
        double ExpectedAt(double ahead, double baseY, double gradeTan) => baseY + ahead * gradeTan;
        (bool Known, bool Found, bool Inside, double Height) ProbeAlong(double ahead, double right, double baseY, double gradeTan, double upMargin, double downMargin)
        {
            var exp = ExpectedAt(ahead, baseY, gradeTan);
            var startY = Math.Max(baseY, exp) + upMargin;
            var lowY = Math.Min(baseY, exp) - downMargin;
            return ProbeAt(ahead, right, startY - feet.Y, Math.Max(2.0, startY - lowY));
        }

        // 1. Slope and crest probes. Look ahead as far as the front feet will
        // travel during takeoff, so one reading also covers the approaching lip.
        var absSpeed = Math.Abs(speed);
        var front = Math.Max(0.75, mount.Footing.ForeRow);
        var dSlope = Math.Clamp(0.27 * absSpeed + front + 0.25, 1.2, 4.6);
        var gradeTan = _hasSlope ? Math.Tan(Math.Clamp(_slope, -0.75, 0.78)) : 0.0;
        var pBack = ProbeAt(-0.7, 0, 1.8, 4.6);
        var pMid = ProbeAt(0, 0, 1.8, 4.6);
        var pAhead = ProbeAlong(dSlope, 0, feet.Y, gradeTan, 2.4, 4.5);

        double? hBack = pBack is { Known: true, Found: true, Inside: false } ? pBack.Height : null;
        double? hMid = pMid is { Known: true, Found: true, Inside: false } ? pMid.Height : null;
        double? hAhead = pAhead is { Known: true, Found: true, Inside: false } ? pAhead.Height : null;

        var rawSlope = 0.0;
        var hasGrade = false;
        if (hBack is { } hb && hAhead is { } ha)
        {
            rawSlope = Math.Atan2(ha - hb, dSlope + 0.7);
            hasGrade = true;
        }
        else if (hMid is { } hm && hAhead is { } ha2)
        {
            rawSlope = Math.Atan2(ha2 - hm, dSlope);
            hasGrade = true;
        }
        rawSlope = Math.Clamp(rawSlope, -Math.PI / 3, Math.PI / 3);
        if (hasGrade)
        {
            if (!_hasSlope || dt <= 0) (_slope, _hasSlope) = (rawSlope, true);
            else _slope += (rawSlope - _slope) * (1 - Math.Exp(-SlopeSmooth * Math.Min(sampledFor, 0.25)));
            gradeTan = Math.Tan(Math.Clamp(_slope, -0.75, 0.78));
        }

        else (_slope, _hasSlope, gradeTan) = (0, false, 0);

        var curvature = 0.0;
        if (hBack is { } cb && hMid is { } cm && hAhead is { } ca)
        {
            curvature = (ca - cm) / dSlope - (cm - cb) / 0.7;
            if (curvature < CrestCurvature) _crestRecent = CrestMemory;
        }

        double? clearance = hMid is { } groundUnder ? feet.Y - groundUnder : null;
        var crestGrace = _crestRecent > 0 && clearance is >= -0.25 and <= CrestClearance;

        // 2. Distinct obstacle / cliff / ledge / shoulder sight probes (only when pathing enabled & moving forward).
        var autoHop = false;
        double? landingY = null;
        var nudgeSign = 0;
        var nudgeStrength = 0.0;
        var hazard = GroundHazard.None;
        var hazardDist = double.PositiveInfinity;

        if (pathing && moving && !airborne && speed >= -0.1)
        {
            var path = mount.Path;
            var jumpScale = double.IsFinite(jumpFactor) ? Math.Clamp(jumpFactor, 0.25, 1.0) : 1.0;
            // Lowered jump shrinks the auto-hop ceiling down to the native voxel step-up: ledges above it brake like an impassable wall, while <= 0.85 m steps still step up natively.
            var hopMax = Math.Max(NativeVoxelStep, path.HopMax * jumpScale);
            var headroom = Math.Max(1.8, mount.Headroom);
            var aBrake = Math.Max(4.0, brakeAccel);
            // Stopping sight distance (including PullBuild ramp + 1-step order latency + margin, distinct from dSlope!).
            var dStop = Math.Clamp(absSpeed * absSpeed / (2 * 0.80 * aBrake) + absSpeed * 0.14 + 2.0, 2.8, 11.5);
            // Jump-clearance sight distance (accounts for climb time + collider radius + sample cadence).
            var dNear = Math.Min(dSlope + absSpeed * Math.Clamp(minInterval, 0, 0.10), 4.6);
            var cliffCheckDown = path.CliffDrop + 2.5;
            var hopMarginUp = path.HopMax + 1.0;
            var refY = hMid ?? feet.Y;

            // Reuse pAhead when close to dNear; add pFar at the distinct stopping sight distance.
            var reuseNear = Math.Abs(dNear - dSlope) <= 0.45;
            var dNearUsed = reuseNear ? dSlope : dNear;
            var pNear = reuseNear ? pAhead : ProbeAlong(dNear, 0, refY, gradeTan, hopMarginUp, cliffCheckDown);
            var farUpMargin = Math.Min(headroom + 0.8, hopMarginUp + 0.25 * dStop);
            var reuseFar = Math.Abs(dStop - dSlope) <= 0.6;
            var pFar = reuseFar ? pAhead : ProbeAlong(dStop, 0, refY, gradeTan, farUpMargin, cliffCheckDown);

            // Order the distinct center samples from closest to farthest ahead of the feet so a closer
            // sample (such as pAhead when minInterval pushes pNear further out) is never skipped.
            Span<(double Dist, (bool Known, bool Found, bool Inside, double Height) Sample)> samples = stackalloc (double, (bool, bool, bool, double))[3];
            var sampleCount = 0;
            samples[sampleCount++] = (dSlope, pAhead);
            if (!reuseNear) samples[sampleCount++] = (dNearUsed, pNear);
            if (!reuseFar) samples[sampleCount++] = (dStop, pFar);
            for (var i = 1; i < sampleCount; i++)
            {
                var cur = samples[i];
                var j = i - 1;
                while (j >= 0 && samples[j].Dist > cur.Dist)
                {
                    samples[j + 1] = samples[j];
                    j--;
                }
                samples[j + 1] = cur;
            }

            // Detect candidate cliff drops (unknown !Known stays unknown!). Smooth downhill slopes follow gradeTan and do not trigger.
            bool IsCliffCandidate((bool Known, bool Found, bool Inside, double Height) s, double dPrev, double prevY, double dCurr)
            {
                if (!s.Known || s.Inside) return false;
                if (!s.Found) return true;
                var span = Math.Max(0.5, dCurr - dPrev);
                var drop = prevY - s.Height;
                var expDrop = Math.Max(0, -gradeTan) * span;
                return drop > path.CliffDrop && (drop - expDrop > path.CliffDrop * 0.55 || drop / span > 1.35);
            }

            // Detect candidate tall walls/boulders. Smooth uphill slopes follow gradeTan and do not trigger.
            bool IsWallCandidate((bool Known, bool Found, bool Inside, double Height) s, double dPrev, double prevY, double dCurr)
            {
                if (!s.Known) return false;
                if (s.Inside) return true;
                if (!s.Found) return false;
                var span = Math.Max(0.5, dCurr - dPrev);
                var rise = s.Height - prevY;
                if (rise <= hopMax) return false;
                var expRise = Math.Max(0, gradeTan) * span;
                return rise - expRise > hopMax * 0.70 || rise / span > 1.05;
            }

            // Bisect a cliff segment (at most 3 conditional probes) to pinpoint the actual cliff edge and confirm steepness (> 53 deg).
            bool ConfirmCliff(double dLo, double yLo, double dHi, (bool Known, bool Found, bool Inside, double Height) sHi, out double edgeDist)
            {
                edgeDist = dHi;
                var loD = dLo;
                var loY = yLo;
                var hiD = dHi;
                var hiS = sHi;
                for (var iter = 0; iter < 3 && hiD - loD > 0.7; iter++)
                {
                    var midD = 0.5 * (loD + hiD);
                    var midS = ProbeAlong(midD, 0, refY, gradeTan, hopMarginUp, cliffCheckDown);
                    if (!midS.Known || midS.Inside) return false;
                    if (!midS.Found || loY - midS.Height > path.CliffDrop * 0.85)
                    {
                        hiD = midD;
                        hiS = midS;
                    }
                    else
                    {
                        loD = midD;
                        loY = midS.Height;
                    }
                }
                edgeDist = 0.5 * (loD + hiD);
                if (!hiS.Found) return true;
                var localSpan = Math.Max(0.4, hiD - loD);
                return loY - hiS.Height > path.CliffDrop && (loY - hiS.Height) / localSpan > 1.35;
            }

            // Bisect a wall segment (at most 3 conditional probes, plus 1 when needed to resolve a low unhoppable ledge at full stopping distance) to pinpoint the wall face and confirm steepness (> 46 deg).
            bool ConfirmWall(double dLo, double yLo, double dHi, (bool Known, bool Found, bool Inside, double Height) sHi, out double edgeDist)
            {
                edgeDist = dHi;
                var loD = dLo;
                var loY = yLo;
                var hiD = dHi;
                var hiS = sHi;
                for (var iter = 0; iter < 3 && hiD - loD > 0.6; iter++)
                {
                    var midD = 0.5 * (loD + hiD);
                    var midUp = Math.Min(headroom + 0.8, hopMarginUp + 0.25 * (midD - loD));
                    var midS = ProbeAlong(midD, 0, loY, Math.Max(0, gradeTan), midUp, cliffCheckDown);
                    if (!midS.Known) return false;
                    if (midS.Inside || midS.Found && midS.Height - loY > hopMax)
                    {
                        hiD = midD;
                        hiS = midS;
                    }
                    else if (midS.Found)
                    {
                        loD = midD;
                        loY = midS.Height;
                    }
                }
                if (hiS.Found && !hiS.Inside && hiS.Height - loY > hopMax && hiD - loD > 0.6 && (hiS.Height - loY) / Math.Max(0.4, hiD - loD) <= 1.05)
                {
                    var midD = 0.5 * (loD + hiD);
                    var midUp = Math.Min(headroom + 0.8, hopMarginUp + 0.25 * (midD - loD));
                    var midS = ProbeAlong(midD, 0, loY, Math.Max(0, gradeTan), midUp, cliffCheckDown);
                    if (!midS.Known) return false;
                    if (midS.Inside || midS.Found && midS.Height - loY > hopMax)
                    {
                        hiD = midD;
                        hiS = midS;
                    }
                    else if (midS.Found)
                    {
                        loD = midD;
                        loY = midS.Height;
                    }
                }
                edgeDist = 0.5 * (loD + hiD);
                var localSpan = Math.Max(0.4, hiD - loD);
                if (hiS.Inside)
                {
                    // Re-verify Inside from 3.2 m above loY so a rising hill beyond a flat-to-hill ramp is never mistaken for a wall.
                    var checkHi = ProbeAt(hiD, 0, loY - feet.Y + 3.2, 4.5);
                    if (!checkHi.Known) return false;
                    if (checkHi.Inside) return true;
                    return checkHi.Found && checkHi.Height - loY > hopMax && (checkHi.Height - loY) / localSpan > 1.05;
                }
                return hiS.Found && hiS.Height - loY > hopMax && (hiS.Height - loY) / localSpan > 1.05;
            }

            // 2a. Cliff check along ordered center samples (0 -> closest -> ... -> farthest).
            var confirmedCliff = false;
            {
                double dPrev = 0, yPrev = refY, dHigh = 0, yHigh = refY;
                for (var i = 0; i < sampleCount; i++)
                {
                    var (dCurr, sCurr) = samples[i];
                    if (IsCliffCandidate(sCurr, dPrev, yPrev, dCurr))
                    {
                        if (ConfirmCliff(dPrev, yPrev, dCurr, sCurr, out hazardDist))
                        {
                            confirmedCliff = true;
                            break;
                        }
                    }
                    else if (yHigh > yPrev && IsCliffCandidate(sCurr, dHigh, yHigh, dCurr)
                        && ConfirmCliff(dHigh, yHigh, dCurr, sCurr, out hazardDist))
                    {
                        confirmedCliff = true;
                        break;
                    }
                    if (sCurr is { Known: true, Found: true, Inside: false })
                    {
                        (dPrev, yPrev) = (dCurr, sCurr.Height);
                        if (sCurr.Height >= yHigh) (dHigh, yHigh) = (dCurr, sCurr.Height);
                    }
                }
            }

            var backTan = hBack is { } bt && hMid is { } mt ? Math.Clamp((mt - bt) / 0.7, -0.75, 0.78) : 0.0;
            bool IsStepCandidate((bool Known, bool Found, bool Inside, double Height) s, double d) =>
                s is { Known: true, Found: true, Inside: false }
                && s.Height - refY > NativeVoxelStep
                && s.Height - refY <= path.HopMax + 0.45
                && s.Height - ExpectedAt(d, refY, Math.Max(0, backTan)) > 0.45;
            var stepAt = IsStepCandidate(pAhead, dSlope) ? (Valid: true, Dist: dSlope, Height: pAhead.Height)
                : !reuseNear && IsStepCandidate(pNear, dNearUsed) ? (Valid: true, Dist: dNearUsed, Height: pNear.Height)
                : default;
            if (confirmedCliff)
            {
                hazard = GroundHazard.Cliff;
            }
            else if (clearance is >= -0.25 and <= 0.4 && stepAt.Valid)
            {
                // Localize the lip to a fraction of one cell. At a walk the difference
                // between landing on the step and short of it is only a few tenths.
                double loD = 0, loY = refY, hiD = stepAt.Dist, hiY = stepAt.Height;
                var valid = true;
                for (var iter = 0; iter < 5 && hiD - loD > 0.15; iter++)
                {
                    var midD = 0.5 * (loD + hiD);
                    var midS = ProbeAlong(midD, 0, refY, gradeTan, hopMarginUp, cliffCheckDown);
                    if (midS is not { Known: true, Found: true, Inside: false }) { valid = false; break; }
                    if (hiY - loY < NativeVoxelStep && hiD - loD > 0.9) { valid = false; break; }
                    if (midS.Height - loY >= hiY - midS.Height) (hiD, hiY) = (midD, midS.Height);
                    else (loD, loY) = (midD, midS.Height);
                }
                // A sample in the bevel can split a vertical edge into two low
                // steps. Compare the flats on either side before deciding.
                if (valid && hiD - loD < 0.9)
                {
                    var before = ProbeAlong(Math.Max(0, loD - 0.12), 0, refY, gradeTan, hopMarginUp, cliffCheckDown);
                    var after = ProbeAlong(hiD + 0.12, 0, refY, gradeTan, hopMarginUp, cliffCheckDown);
                    valid = before is { Known: true, Found: true, Inside: false } && after is { Known: true, Found: true, Inside: false };
                    if (valid) (loY, hiY) = (before.Height, after.Height);
                }
                var sharpStep = valid && hiD - loD < 0.9 && hiY - loY > NativeVoxelStep && hiY - feet.Y > NativeVoxelStep;
                if (sharpStep && hiY - loY <= hopMax && hiY - feet.Y <= hopMax)
                {
                    // Verify the entire column from above the rider to the floor, not
                    // just a slice at head height. The far check matters at a gallop:
                    // a narrow shelf can end well before the body comes down again.
                    var rise = hiY - feet.Y;
                    var flight = Math.Sqrt(2 * (rise + PathAssist.Clearance) / Leaping.Gravity)
                        + Math.Sqrt(2 * PathAssist.Clearance / Leaping.Gravity);
                    var land = absSpeed * flight;
                    var headY = rise + headroom + PathAssist.Clearance + 0.25;
                    bool Above(double d, double floor) =>
                        ProbeAt(d, 0, headY, headY - (floor - feet.Y) + 0.35) is { Known: true, Found: true, Inside: false } hit
                        && Math.Abs(hit.Height - floor) <= 0.25 && hit.Height <= feet.Y + hopMax;

                    if (hiD + 0.10 <= land && Above(loD * 0.5, refY) && Above(hiD + 0.08, hiY)
                        && Above((hiD + land) * 0.5, hiY) && Above(land, hiY) && Above(land + 0.65, hiY)
                        && Above(land + dStop, hiY))
                    {
                        autoHop = true;
                        landingY = hiY;
                    }
                    else if (hiD + 0.10 <= land)
                    {
                        // A known lip with no safe landing is a barrier. Unknown cells
                        // alone, without a measured lip, are never treated as a wall.
                        (hazard, hazardDist) = (GroundHazard.Wall, loD);
                    }
                }
                else if (sharpStep) (hazard, hazardDist) = (GroundHazard.Wall, loD);
            }

            // 2b. Confirmed wall check along ordered center samples, prop sweep hit, or shoulder-edge whisker.
            var wallHit = false;
            var wallEdge = dStop;
            if (hazard == GroundHazard.None && !autoHop)
            {
                double dPrev = 0, yPrev = refY, dLow = 0, yLow = refY;
                for (var i = 0; i < sampleCount; i++)
                {
                    var (dCurr, sCurr) = samples[i];
                    if (IsWallCandidate(sCurr, dPrev, yPrev, dCurr))
                    {
                        if (ConfirmWall(dPrev, yPrev, dCurr, sCurr, out wallEdge))
                        {
                            wallHit = true;
                            break;
                        }
                    }
                    else if (yLow < yPrev && IsWallCandidate(sCurr, dLow, yLow, dCurr)
                        && ConfirmWall(dLow, yLow, dCurr, sCurr, out wallEdge))
                    {
                        wallHit = true;
                        break;
                    }
                    if (sCurr is { Known: true, Found: true, Inside: false })
                    {
                        (dPrev, yPrev) = (dCurr, sCurr.Height);
                        if (sCurr.Height <= yLow) (dLow, yLow) = (dCurr, sCurr.Height);
                    }
                }
            }

            // A floor normal on an uphill grade is not a prop in the way.
            var propHit = spheroid is { Hit: true, Normal.Y: < 0.55f } sph && Vector3.Dot(sph.Normal, new((float)fx, 0, (float)fz)) < -0.25;

            var shoulderBlockedSide = 0; // -1 left shoulder hit, +1 right shoulder hit
            var shoulderDist = dStop;
            if (hazard == GroundHazard.None && !autoHop && !wallHit && !propHit)
            {
                // Single alternating shoulder whisker (+0.5 queries/step on open ground); 5.8-6.8 m lookahead gives a <= 5 deg nudge room to clear at any speed.
                var phase = _whiskerPhase++;
                var checkSide = _last.NudgeSign != 0 ? -_last.NudgeSign : ((phase & 1) == 0 ? 1 : -1);
                const double edge = 0.48;
                var farWhisker = Math.Clamp(0.45 * absSpeed + 2.5, 5.8, 6.8);
                double dWhisker;
                if (_last.NudgeSign != 0 && _nudgeWatchDist > 0)
                {
                    _nudgeWatchDist = Math.Clamp(_nudgeWatchDist - absSpeed * Math.Max(dt, 1 / 60.0), dNear * 0.65, farWhisker);
                    dWhisker = _nudgeWatchDist;
                }
                else dWhisker = (phase & 2) == 0 ? farWhisker : Math.Max(2.2, dNear + 0.5);
                var pEdge = ProbeAlong(dWhisker, checkSide * edge, refY, gradeTan, hopMarginUp, cliffCheckDown);
                var expEdgeY = ExpectedAt(dWhisker, refY, gradeTan);
                var edgeBlocked = pEdge.Known && (pEdge.Inside || pEdge.Found && pEdge.Height - expEdgeY > Math.Max(1.05, hopMax * 0.85));
                if (edgeBlocked)
                {
                    // A trough or a road rising under both shoulders is no reason to turn.
                    var center = ProbeAlong(dWhisker, 0, refY, gradeTan, hopMarginUp, cliffCheckDown);
                    if (center is { Known: true, Found: true, Inside: false }
                        && (pEdge.Inside || pEdge.Height > center.Height + NativeVoxelStep))
                    {
                        shoulderBlockedSide = checkSide;
                        shoulderDist = _nudgeWatchDist = dWhisker;
                    }
                }
                if (shoulderBlockedSide == 0) _nudgeWatchDist = 0;
            }

            if (hazard == GroundHazard.None && !autoHop && (wallHit || propHit || shoulderBlockedSide != 0))
            {
                var dBlock = wallHit ? wallEdge : propHit ? Math.Min(dNearUsed, 1.8) : shoulderDist;
                // Check shoulders AT the obstacle face (dBlock + 0.45 m), not metres in front of a wide wall!
                var dCheck = wallHit ? dBlock + 0.45 : dBlock;
                // Test the line the limited steering can actually reach.
                var shoulder = dCheck * Math.Tan(path.MaxNudgeDeg * Math.PI / 180);
                var leftClear = VerifiedWalkable(dCheck, -shoulder, refY, gradeTan, headroom, path.CliffDrop);
                var rightClear = VerifiedWalkable(dCheck, shoulder, refY, gradeTan, headroom, path.CliffDrop);

                if (shoulderBlockedSide != 0)
                {
                    var wantSide = -shoulderBlockedSide;
                    if (wantSide < 0 ? leftClear : rightClear)
                    {
                        nudgeSign = wantSide;
                        nudgeStrength = 1.0;
                    }
                }
                else if (leftClear || rightClear)
                {
                    if (leftClear && !rightClear) nudgeSign = -1;
                    else if (rightClear && !leftClear) nudgeSign = 1;
                    else if (spheroid is { Hit: true } s)
                    {
                        var lat = s.Normal.X * rx + s.Normal.Z * rz;
                        nudgeSign = lat >= 0 ? 1 : -1;
                    }
                    else nudgeSign = -1;

                    nudgeStrength = propHit ? 1.0 : Math.Clamp(1.0 - (dBlock - 1.5) / Math.Max(2.0, dStop - 1.5), 0.45, 1.0);
                }
                else if (wallHit)
                {
                    hazard = GroundHazard.Wall;
                    hazardDist = wallEdge;
                }
            }
        }

        _last = new GroundReading(_slope, curvature, clearance, crestGrace, autoHop, nudgeSign, nudgeStrength, hazard, hazardDist, queries, landingY);
        return _last;

        bool VerifiedWalkable(double ahead, double side, double baseY, double gradeTan, double headroom, double cliffDrop)
        {
            var exp1 = ExpectedAt(ahead, baseY, gradeTan);
            var p1 = ProbeAlong(ahead, side, baseY, gradeTan, NativeVoxelStep + 0.8, cliffDrop + NativeVoxelStep);
            if (p1 is not { Known: true, Found: true, Inside: false }) return false;
            var dy1 = p1.Height - exp1;
            if (dy1 > NativeVoxelStep || dy1 < -Math.Min(1.6, cliffDrop * 0.5)) return false;
            var p2 = ProbeAlong(ahead + 1.0, side, p1.Height, gradeTan, NativeVoxelStep + 0.8, cliffDrop + NativeVoxelStep);
            if (p2 is not { Known: true, Found: true, Inside: false }) return false;
            var stepDy = p2.Height - (p1.Height + gradeTan);
            if (stepDy > NativeVoxelStep || stepDy < -Math.Min(1.8, cliffDrop * 0.5)) return false;
            // Verify headroom at shoulder
            var pHead = ProbeAt(ahead, side, p1.Height - feet.Y + headroom + 0.2, headroom + 0.1);
            return pHead is { Known: true, Inside: false } && (!pHead.Found || pHead.Height <= p1.Height + 0.25);
        }
    }
}
