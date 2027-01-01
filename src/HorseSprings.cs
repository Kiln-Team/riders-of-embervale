// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

/// <summary>A hoof as a player's screen has it: how far ahead of the body's middle it is and how far to its +x side, and how much higher the game's
/// foot solver put it than the clip did, for there the ground is that much higher than the body's own plane. <paramref name="Lifted"/>: how high the clip has it
/// over that plane. All in metres.</summary>
internal readonly record struct Hoof(double Ahead, double Aside, double Higher, double Lifted = 0);

/// <summary>Validated voxel terrain curve beneath, behind, and ahead of a moving grounded body, from client voxel cells.</summary>
internal readonly struct GroundPreview
{
    internal const int Stations = 7;

    [InlineArray(Stations)]
    internal struct StationValues { private double _first; }

    private readonly StationValues _ys;

    /// <summary>Fitted footprint ground height at the sample origin (metres), including gentle crest belly clearance.</summary>
    internal double Height { get; }
    /// <summary>Voxel ground height directly under the body's middle at the sample origin (metres).</summary>
    internal double Mid { get; }
    /// <summary>Trimmed, coherence-weighted longitudinal slope over the moving window (radians, nose up positive).</summary>
    internal double Slope { get; }
    /// <summary>Smoothed lateral cross-slope across the stance (radians, +x side higher positive).</summary>
    internal double RollSlope { get; }
    /// <summary>Convexity under the body: middle ground minus chord between hind and fore feet (positive on a crest).</summary>
    internal double Crown { get; }
    /// <summary>Continuous hill indicator in [0, 1]: 0 on flat ground, bumps and single steps; 1 on sustained hills and dunes.</summary>
    internal double HillWeight { get; }
    /// <summary>Short undulations across the footprint, from zero on a single edge or steady grade to one across repeated rises and falls.</summary>
    internal double Uneven { get; }
    internal double Low { get; }
    internal double StartZ { get; }
    internal double StepZ { get; }

    internal GroundPreview(double height, double slope, double crown)
    {
        (Height, Mid, Slope, RollSlope, Crown, Low) = (height, height, slope, 0, crown, height);
        HillWeight = Math.Abs(slope) > 0.08 ? 1 : 0;
        (StartZ, StepZ) = (-3.0, 1.0);
        var grade = Math.Tan(Math.Clamp(slope, -1.0, 1.0));
        StationValues ys = default;
        for (var i = 0; i < Stations; i++) ys[i] = grade * (StartZ + i * StepZ);
        _ys = ys;
    }

    internal GroundPreview(double height, double mid, double slope, double rollSlope, double crown, double hillWeight, double startZ, double stepZ, in StationValues ys, double uneven = 0, double minY = 0)
    {
        (Uneven, Low) = (uneven, mid + minY);
        (Height, Mid, Slope, RollSlope, Crown, HillWeight, StartZ, StepZ, _ys) =
            (height, mid, slope, rollSlope, crown, hillWeight, startZ, stepZ, ys);
    }

    /// <summary>Piecewise-linear voxel terrain height along the cached curve at longitudinal offset <paramref name="dz"/> from the sample origin.</summary>
    internal double HeightAt(double dz)
    {
        if (StepZ <= 0) return Mid;
        var u = (dz - StartZ) / StepZ;
        if (u <= 0)
        {
            var g = (_ys[1] - _ys[0]) / StepZ;
            return Mid + _ys[0] + g * (dz - StartZ);
        }
        if (u >= Stations - 1)
        {
            var last = StartZ + (Stations - 1) * StepZ;
            var g = (_ys[Stations - 1] - _ys[Stations - 2]) / StepZ;
            return Mid + _ys[Stations - 1] + g * (dz - last);
        }
        var idx = Math.Clamp((int)u, 0, Stations - 2);
        var f = u - idx;
        return Mid + _ys[idx] + (_ys[idx + 1] - _ys[idx]) * f;
    }
}

/// <summary>
/// The body of an animal on its feet, however many it has. The server puts a horse on the ground as a board: its height goes up and down with every edge, and it
/// tilts with the ground under its middle at once. Here the body goes by the ground its hooves have found, softly, and leaves a part of the
/// slope to its legs. On level ground it is where the server has it.
/// A leg can only report what it could reach. At rest use the world points under the feet, independent of the drawn body and of the stopping clip.
/// </summary>
internal sealed class BodySprings(Footing? footing = null)
{
    /// <summary>What its legs can do. It may change: a screen draws an animal before it knows which one it is.</summary>
    internal Footing Footing { get; set; } = footing ?? Mounts.Default.Footing;
    /// <summary>Degrees the ground under the hooves may be off from what the server says, and the steepest it can be.</summary>
    private const double Believes = 25, Steepest = 50;
    /// <summary>How soon the body follows in height and in tilt, in 1/s; sooner at speed, for the ground comes faster.</summary>
    private const double Rises = 9, Tilts = 20, WithPace = 0.6;
    /// <summary>The body goes down for a hoof that hangs in the air: from this many metres on, by <see cref="Footing.Sinks"/> at most, and only until another leg has to fold by
    /// <see cref="Footing.Folds"/>.</summary>
    private const double Hangs = 0.015;
    /// <summary>A leg stands nearly straight: from this many metres down on it is stretched, and the ground is further down than it can tell. So the body goes further than it says,
    /// so many times, but not as if it were lower than <see cref="Deepest"/>; and at a gallop, where nobody sees a hoof hang and a calm back is worth more, not at all.</summary>
    private const double Stretched = 0.01, Further = 8, Deepest = 0.3, Slow = 3, Fast = 9;
    /// <summary>Up to so many metres over its place in the clip a hoof may have found no ground at all; from so many on it stands on something.</summary>
    private const double Unsure = 0.015, Sure = 0.03;
    /// <summary>Metres the body may be off from where the server has it. What is more goes away at once, but not in one frame, in 1/s.</summary>
    private const double Leash = 0.3, Pulls = 25;
    /// <summary>What a landing takes over from the fall, in m/s: one dip of a few centimetres.</summary>
    private const double Lands = 1.5;
    /// <summary>In the air the body goes back to where the server has it, in 1/s.</summary>
    private const double InAir = 6;
    /// <summary>Seconds after which the hooves' word counts no more.</summary>
    private const double Forgets = 0.1;
    /// <summary>Riding packets may be late by a quarter second. Only an idle or stopping clip can hand
    /// over as soon as the moving preview expires. Settled ends the legacy slot-only average.</summary>
    internal const double Settles = 0.3, Settled = 1, PreviewLifetime = 0.16;
    /// <summary>Unless the ground under a hoof is that many metres higher or lower than when all was at rest, for that many seconds: somebody dug or built there. A hoof that
    /// the clip has higher than <see cref="Footing.OffTheGround"/> doesn't count, nor one it has put down further than <see cref="Elsewhere"/>
    /// from there: a horse that looks round takes a step.</summary>
    private const double Changed = 0.04, ForLong = 0.25, Elsewhere = 0.03;

    private double _height, _rise, _tilt, _tilting, _roll, _sunk, _sinking, _pace, _server, _serverRise, _serverSlope;
    private double _landsFor, _propSpan;
    private Cascade3 _supportLift;
    private double _nextLift, _supportBlend, _lastSupportHeight, _hollow;
    internal (double Fore, double Hind) Support { get; set; }
    internal double CurrentLift => _supportLift.X;
    internal Footing.Plane? StandingGround { get; set; }
    private Footing.Plane? _rest, _change;
    private double _sinceMove, _previewBlend, _hillBlend, _hoofBlend, _fbSlope, _fbRoll, _forePropLift;
    private bool _hadMove;
    private SmoothAxis _pitchAxis, _rollAxis;
    private SmoothHeight _heightFilter;
    private Cascade3 _propFilter;
    // The hooves, as many as there are, and how the body stood when they were seen.
    private double[] _ahead = [], _higher = [], _ground = [];
    private double _seenHeight, _seenTilt, _seenServer, _seenSlope, _since, _age = double.PositiveInfinity;
    private bool _runs, _carried;
    // While it stands: for how long, what it goes by, the hooves and the height of the ground under them, now and when all was at rest, and for how long that has been another.
    private double _stood, _restsAt, _restsTilted, _restsRoll, _restsLower, _changed;
    private Hoof[] _found = [], _was = [];
    private bool _knows;

    /// <summary>What the screen shows: metres, radians nose up, and radians leaned across (+x higher positive).</summary>
    internal double Height { get; private set; }
    internal double Tilt { get; private set; }
    internal double Roll { get; private set; }
    /// <summary>Smoothed pace estimated from server displacements (m/s).</summary>
    internal double Pace => _pace;
    /// <summary>Whether it stands for so long that it is drawn in another way than a horse that goes.</summary>
    internal bool Settling => WillSettle(0);
    internal bool Stopping { get; set; }
    internal bool WillSettle(double dt) => _stood + dt > (Stopping ? PreviewLifetime : Settles);

    internal void Restart() => (_runs, _age, _stood, _knows, _sinceMove, _hadMove, _previewBlend, _hillBlend, _hoofBlend, _forePropLift) =
        (false, double.PositiveInfinity, 0, false, 0, false, 0, 0, 0, 0);

    /// <summary>One frame. <paramref name="height"/>, <paramref name="tilt"/>: where the server has the body. <paramref name="moved"/>: metres ahead since the last frame.
    /// <paramref name="carried"/>: it jumps or falls. <paramref name="stands"/>: the server has it where it had it in the last frame.</summary>
    internal void Step(double dt, double height, double tilt, double moved, bool carried, bool stands) =>
        Step(dt, height, tilt, 0, moved, carried, stands, preview: null, smoothMotion: false);

    /// <summary>One frame with optional client ground-cell preview and calm-back smoothing.</summary>
    internal void Step(double dt, double height, double tilt, double moved, bool carried, bool stands, GroundPreview? preview, bool smoothMotion, bool stepping = false) =>
        Step(dt, height, tilt, 0, moved, carried, stands, preview, smoothMotion, stepping);

    /// <summary>One frame with pitch, roll, optional client ground-cell preview and calm-back C² smoothing.</summary>
    internal void Step(double dt, double height, double tilt, double across, double moved, bool carried, bool stands, GroundPreview? preview, bool smoothMotion, bool stepping = false)
    {
        if (!_runs)
        {
            _rest = _change = null;
            (_runs, _carried, _landsFor, _hadMove) = (true, carried, 0, false);
            (Height, Tilt, Roll) = (_height, _tilt, _roll) = (_server, _, _) = (height, tilt, across);
            var initSlope = SlopeOf(tilt);
            var initRollSlope = RollSlopeOf(across);
            (_rise, _tilting, _sunk, _sinking, _pace, _serverRise, _serverSlope, _fbSlope, _fbRoll, _sinceMove, _previewBlend, _hillBlend, _hoofBlend, _forePropLift) =
                (0, 0, 0, 0, 0, 0, initSlope, initSlope, initRollSlope, 0, 0, 0, 0, 0);
            _propSpan = 0;
            _lastSupportHeight = height;
            _supportBlend = _nextLift = _hollow = 0;
            _supportLift.Reset(0);
            _pitchAxis.Reset(tilt);
            _rollAxis.Reset(across);
            _heightFilter.Reset(height);
            _propFilter.Reset(0);
            return;
        }
        if (dt <= 0) return;
        if (smoothMotion)
        {
            _sinceMove += dt;
            if (Math.Abs(moved) > 1e-4)
            {
                var span = Math.Clamp(_sinceMove, dt, 0.25);
                var inst = Math.Clamp(moved / span, -25, 25);
                _pace += (inst - _pace) * (1 - Math.Exp(-span / 0.10));
                _sinceMove = 0;
            }
            else if (_sinceMove > 0.14)
            {
                _pace *= Math.Exp(-dt / 0.08);
                if (Math.Abs(_pace) < 0.01) _pace = 0;
            }
        }
        else _pace += (moved / dt - _pace) * (1 - Math.Exp(-dt / 0.08));
        _serverRise += ((height - _server) / dt - _serverRise) * (1 - Math.Exp(-dt / 0.05));
        _since += smoothMotion ? Math.Clamp(_pace * dt, -0.35, 0.35) : moved;
        _age += dt;
        if (stands && !carried) _stood += dt;
        else (_stood, _knows) = (0, false);
        if (!Settling || stepping) _rest = _change = null;
        if (stepping || carried || preview is null) _propSpan = 0;
        if (stepping || carried)
        {
            _supportBlend = _nextLift = _hollow = 0;
            _supportLift.Reset(0);
            _lastSupportHeight = height;
        }
        if (stepping || !carried && _landsFor > 0)
        {
            // Only an assisted step gets this short suspension travel. The server
            // starts its jump at full speed and stops vertically in a single tick.
            _landsFor = stepping ? 0.24 : _landsFor - dt;
            Follow(ref _height, ref _rise, height, 26, dt);
            Follow(ref _sunk, ref _sinking, 0, Footing.RiseRate, dt);
            _tilt = _pitchAxis.Step(tilt, dt, Footing.TiltRate, Footing.MaxPitchRate * Math.PI / 180, Footing.MaxPitchAccel * Math.PI / 180, 20);
            _roll = _rollAxis.Step(across, dt, Footing.RollRate, Footing.MaxRollRate * Math.PI / 180, Footing.MaxRollAccel * Math.PI / 180, 18);
            _heightFilter.Track(_height, _rise);
            _propFilter.Reset(0);
            _forePropLift = 0;
            _age = double.PositiveInfinity;
        }
        else if (carried)
        {
            _landsFor = 0;
            Fly(dt, height, tilt, across, smoothMotion);
        }
        else if (smoothMotion) StandSmooth(dt, height, tilt, across, preview);
        else
        {
            Stand(dt, height, tilt, moved);
            _roll = across;
        }
        (_server, _serverSlope, _carried) = (height, SlopeOf(tilt), carried);
        (Height, Tilt, Roll) = (_height - _sunk, _tilt, _roll);
    }

    private double SlopeOf(double tilt) => Math.Clamp(tilt / Footing.ServerAlong, -Steepest * Math.PI / 180, Steepest * Math.PI / 180);

    private double RollSlopeOf(double across) => Footing.Across > 0
        ? Math.Clamp(across / Footing.Across, -Steepest * Math.PI / 180, Steepest * Math.PI / 180)
        : Math.Clamp(across, -Steepest * Math.PI / 180, Steepest * Math.PI / 180);

    private void Fly(double dt, double height, double tilt, double across, bool smoothMotion)
    {
        _forePropLift = 0;
        _height = height + (_height - _server) * Math.Exp(-InAir * dt);
        Follow(ref _sunk, ref _sinking, 0, InAir, dt);
        if (smoothMotion)
        {
            _tilt = _pitchAxis.Step(tilt, dt, Math.Max(6, Footing.TiltRate), Footing.MaxPitchRate * Math.PI / 180, Footing.MaxPitchAccel * Math.PI / 180, 20);
            _roll = _rollAxis.Step(across, dt, Math.Max(5, Footing.RollRate), Footing.MaxRollRate * Math.PI / 180, Footing.MaxRollAccel * Math.PI / 180, 18);
            _heightFilter.Track(_height, _serverRise);
            _propFilter.Reset(0);
            _fbSlope = SlopeOf(tilt);
            _fbRoll = RollSlopeOf(across);
        }
        else
        {
            Follow(ref _tilt, ref _tilting, tilt, Tilts, dt);
            _roll = across;
        }
    }

    private void StandSmooth(double dt, double height, double tilt, double across, GroundPreview? preview)
    {
        var hasSolver = Footing.Solver != 0;
        var hasPv = preview.HasValue;
        var rowSpan = Math.Max(0.5, Footing.ForeRow - Footing.HindRow);
        var bodySpan = Math.Max(1.4, rowSpan);
        if (_carried)
        {
            // One gentle landing dip on touchdown; filters pick up cleanly from the landing state.
            var landedY = _height + height - _server;
            var landedVy = Math.Clamp(_serverRise, -Lands, Lands);
            _height = landedY;
            _rise = landedVy;
            _heightFilter.Track(landedY, landedVy);
            _propFilter.Reset(0);
            _forePropLift = 0;
        }

        // Decay fore-foot prop memory over ~1.2 body lengths of travel (plus gentle time decay at rest).
        if (_forePropLift > 0)
        {
            _forePropLift *= Math.Exp(-(Math.Abs(_pace) * dt / (1.2 * bodySpan) + dt / 0.8));
            if (_forePropLift < 1e-4) _forePropLift = 0;
        }

        // Smoothly blend preview and hoof availability so transitions never show a jump.
        if (!_hadMove && Math.Abs(_pace) > 0.05)
        {
            _hadMove = true;
            _previewBlend = hasPv ? 1.0 : 0.0;
        }
        else _previewBlend += ((hasPv ? 1.0 : 0.0) - _previewBlend) * (1 - Math.Exp(-6.0 * dt));

        var serverSlope = SlopeOf(tilt);
        var serverRollSlope = RollSlopeOf(across);
        _fbSlope += (serverSlope - _fbSlope) * (1 - Math.Exp(-4.0 * dt));
        _fbRoll += (serverRollSlope - _fbRoll) * (1 - Math.Exp(-4.0 * dt));

        var seen = hasSolver && _age < Forgets;
        double hoofSlope = _fbSlope, hoofGround = height;
        // With no curve yet, the swing of a nearly straight leg is not a
        // change of grade. A level packet and a level body stay exactly so.
        var level = Footing.Hooves && height == _server && tilt == 0 && across == 0
            && _height == height && _tilt == 0 && _roll == 0 && _forePropLift == 0;
        var useHoofPlane = seen && (Settling || _hadMove && !hasPv && !level);
        _hoofBlend += ((useHoofPlane ? 1.0 : 0.0) - _hoofBlend) * (1 - Math.Exp(-6.0 * dt));
        if (Settling)
        {
            var ground = StandingGround ?? (preview is { } surface
                ? new Footing.Plane(surface.Height, surface.Slope, Math.Atan(Math.Tan(surface.RollSlope) * Math.Cos(surface.Slope)))
                : new Footing.Plane(height, serverSlope, Math.Atan(Math.Tan(serverRollSlope) * Math.Cos(serverSlope))));
            Settle(dt, height, ground);
            return;
        }
        if (seen)
        {
            var (at, rises) = Line(downweightLifted: true);
            hoofSlope = Math.Clamp(Math.Atan(Math.Tan(_seenTilt) + rises), serverSlope - Believes * Math.PI / 180, serverSlope + Believes * Math.PI / 180);
            hoofGround = _seenHeight + at + Math.Clamp(_since, -0.5, 0.5) * Math.Tan(hoofSlope);
        }

        var dtHold = Math.Min(0.12, _sinceMove);
        var travel = _pace * dtHold;
        double pvSlope, pvRollSlope, pvVoxH, instGrade, propTarget;
        var slowBumps = 0.0;
        var hollow = 0.0;
        var uphillPitch = 0.0;
        var fast = 0.0;
        if (preview is { } pv)
        {
            pvSlope = pv.Slope;
            pvRollSlope = pv.RollSlope;
            // A step has no sustained climb velocity. Start the height response
            // ahead of it by the filter's half-rise time, so both rows of feet
            // share the reach at the edge. Hills already carry their own lead.
            var lead = Math.Clamp(_pace * (2.3 / Footing.RiseRate), -3.6, 3.6) * (1 - pv.HillWeight);
            var sample = travel + lead;
            var hNow = pv.HeightAt(sample);
            var hFore = pv.HeightAt(sample + Footing.ForeRow);
            var hHind = pv.HeightAt(sample + Footing.HindRow);
            var t0 = -Footing.HindRow / rowSpan;
            var chordAtRoot = hHind + t0 * (hFore - hHind);
            var crownNow = hNow - chordAtRoot;
            var belly = Math.Clamp(0.35 * crownNow, 0, Footing.CrestFloat);
            pvVoxH = Math.Abs(sample) < 1e-4 ? pv.Height : 0.5 * hNow + 0.5 * chordAtRoot + belly;
            // Differentiate a broader chord than the step contact. A single
            // moving station on the lip must not kick the camera into a climb.
            var radius = Math.Max(0.5 * rowSpan, Math.Abs(_pace) * 0.21);
            var center = travel + _pace * 0.115;
            instGrade = Math.Clamp((pv.HeightAt(center + radius) - pv.HeightAt(center - radius)) / (2 * radius), -1.0, 1.0);
            // While the back is still turning down, give the front feet the
            // same allowance for extension that they have when standing.
            var reach = Math.Min(Footing.Sinks, Math.Max(0,
                Footing.ForeRow * (Math.Tan(_tilt) - instGrade) - Hangs));
            pvVoxH -= reach * pv.HillWeight * Math.Clamp(-instGrade * 5, 0, 1);
            var propGap = Math.Max(0, height - pv.Mid);
            propTarget = Math.Max(propGap, 0.25 * _forePropLift);
            if (hasSolver && Footing.HollowReach > 0 && pv.Uneven > 0)
            {
                // Reach across a hollow at walking pace. The low end of the
                // stride gives the nearer paw room to plant before the root
                // passes the crest. Leave flight between gallop strides alone.
                var speed = Math.Abs(_pace);
                var moving = Math.Clamp((7 - speed) / 2, 0, 1) * Math.Min(1, speed);
                hollow = moving * pv.Uneven * Math.Clamp(1 - 4 * _hillBlend, 0, 1);
                var forePlant = pv.HeightAt(sample + Footing.ForeRow + 0.5 * rowSpan);
                var hindPlant = pv.HeightAt(sample + Footing.HindRow - 0.5 * rowSpan);
                var drop = Math.Max(0, pvVoxH - Math.Min(forePlant, hindPlant));
                pvVoxH -= hollow * Math.Min(Footing.HollowReach, 0.75 * drop);
            }
            if (hasSolver && Footing.Hooves)
            {
                // Hooves need some bend left to reach the low side of a mound.
                // Aim the whole body at the support under both rows, across a
                // stride. Never chase individual legs as they swing.
                var speed = Math.Abs(_pace);
                var slow = Math.Clamp((7.5 - speed) / 3, 0, 1);
                slowBumps = slow * (1 - pv.HillWeight);
                fast = Math.Clamp((speed - 8) / 3, 0, 1);
                var front = pv.HeightAt(sample + 0.75 * rowSpan);
                var back = pv.HeightAt(sample - 0.75 * rowSpan);
                var grade = (front - back) / (1.5 * rowSpan);
                pvSlope += slow * pv.Uneven * (Math.Clamp(grade, -0.18, 0.18) - pvSlope);
                var low = Math.Min(hNow, Math.Min(front, back));
                low = Math.Min(low, Math.Min(pv.HeightAt(sample + rowSpan), pv.HeightAt(sample - rowSpan)));
                // Split the difference between the immediate foothold and the
                // low side of the whole preview. Keep clearance on tall rises.
                var support = Math.Max(hNow - 0.38, 0.5 * (low + pv.Low) + 0.1 * (hNow - low));
                pvVoxH += pv.Uneven * (0.4 + 0.6 * slow + 0.45 * fast) * (support - pvVoxH);

                // On a hill the hind feet cannot extend far enough if the
                // torso takes too little of the grade. Look through the crest
                // at speed so the rate-limited back has time to turn down.
                var crestLead = Math.Clamp((speed - 5) / 5, 0, 1);
                var centerZ = travel + Math.Clamp(_pace * 0.29, -3.7, 3.7);
                var local = (pv.HeightAt(centerZ + rowSpan) - pv.HeightAt(centerZ - rowSpan)) / (2 * rowSpan);
                var end = _pace >= 0 ? pv.StartZ + (GroundPreview.Stations - 1) * pv.StepZ : pv.StartZ;
                var stride = Math.CopySign(pv.StepZ, _pace);
                var ahead = stride != 0 ? (pv.HeightAt(end) - pv.HeightAt(end - stride)) / stride : local;

                // At a gallop, tip up while the hind feet still push. Both
                // intervals ahead must climb more steeply than the ground
                // under the body so a steady incline gets no extra pitch.
                var near = stride != 0 ? (pv.HeightAt(end - stride) - pv.HeightAt(end - 2 * stride)) / stride : local;
                var approach = Math.Clamp(6 * (Math.Min(near, ahead) - Math.Max(0, instGrade)), 0, 0.25);
                pvSlope += fast * (1 - pv.Uneven) * approach;

                // As the grade eases, let the fore landings pitch the back up.
                // Lead the rise and keep some height for the hind pair to clear
                // the crest. A steady grade needs no height correction.
                var crest = Math.Clamp((near - ahead) * 6, 0, 1);
                uphillPitch = 0.35 * fast * crest;
                var rise = 0.9 * crest * Math.Max(0, instGrade);
                var carry = 0.5 * Math.Max(0, instGrade - local);
                var fall = 0.30 * Math.Min(0, instGrade) * Math.Clamp(Math.Abs(ahead - instGrade) * 3, 0, 1);
                pvVoxH += _supportBlend * pv.HillWeight * fast * (rise + carry + fall);

                var target = local * (1.18 - 0.08 * crestLead);
                var direction = Math.Sign(_pace);
                target += direction * crestLead * Math.Clamp(direction * (local - ahead) * 5, 0, 1)
                    * 1.5 * Math.Min(0, direction * (ahead - target));
                pvSlope += pv.HillWeight * (Math.Atan(Math.Clamp(target, -1, 1)) - pvSlope);
                var hill = Math.Clamp(Math.Abs(instGrade) * 3, 0, 1) * pv.HillWeight;
                pvVoxH -= hill * (0.07 * (1 - crestLead) + 0.14 * crestLead * Math.Clamp(-direction * instGrade * 4, 0, 1));

                // A stone under one foot needs little height. If the whole
                // stride stays on top, follow the new floor at full height.
                _propSpan = propGap > 0.03 ? Math.Min(2, _propSpan + Math.Max(speed, 1) * dt) : 0;
                propTarget = Math.Max(propGap * (0.18 + 0.82 * Math.Clamp((_propSpan - 0.92) * 2, 0, 1)), 0.23 * _forePropLift * (1 - 0.4 * pv.Uneven));
            }
        }
        else
        {
            pvSlope = _fbSlope;
            pvRollSlope = _fbRoll;
            instGrade = Math.Clamp(Math.Tan(_fbSlope), -1.0, 1.0);
            pvVoxH = height + travel * instGrade;
            propTarget = 0;
        }

        var hillWeight = preview is { } pvh ? pvh.HillWeight : Math.Clamp((Math.Abs(_fbSlope) - 0.06) / 0.12, 0, 1);
        _hillBlend += (hillWeight - _hillBlend) * (1 - Math.Exp(-5.0 * dt));

        var fbSlope = seen ? _hoofBlend * hoofSlope + (1 - _hoofBlend) * _fbSlope : _fbSlope;
        var fbHeight = seen ? _hoofBlend * hoofGround + (1 - _hoofBlend) * (height + travel * instGrade) : height + travel * instGrade;
        var slope = _previewBlend * pvSlope + (1 - _previewBlend) * fbSlope;
        var rollSlope = _previewBlend * pvRollSlope + (1 - _previewBlend) * _fbRoll;
        var voxH = _previewBlend * pvVoxH + (1 - _previewBlend) * fbHeight;

        double toPitch;
        if (hasSolver)
        {
            var most = Footing.LegsTake * Math.PI / 180;
            toPitch = slope - Math.Clamp(slope * (1 - Footing.Along), -most, most);
        }
        else toPitch = slope;
        var toRoll = Math.Clamp(rollSlope * Footing.Across, -25 * Math.PI / 180, 25 * Math.PI / 180);

        // The last mound may still be under the paws when it leaves
        // the preview. Hand back individual corrections gradually.
        if (Footing.HollowReach > 0)
            _hollow = Math.Max(hollow, _hollow * Math.Exp(-2 * dt));

        // Hanging-foot sink: full at rest or slow walk, smoothly zero at canter/gallop so the back stays calm.
        var down = 0.0;
        if (seen && (!level || hasPv))
        {
            var slowShare = !hasPv ? 1.0 : Math.Clamp((4.0 - Math.Abs(_pace)) / 2.5, 0, 1);
            slowShare *= 1 - _hollow;
            if (slowShare > 0)
            {
                var (lowest, highest) = (double.PositiveInfinity, double.NegativeInfinity);
                for (var i = 0; i < _found.Length; i++)
                {
                    var over = _ground[i] + _seenHeight + _ahead[i] * Math.Tan(_seenTilt) - voxH - _ahead[i] * Math.Tan(toPitch);
                    (lowest, highest) = (Math.Min(lowest, over), Math.Max(highest, over));
                }
                down = slowShare * Math.Min(Math.Clamp(-lowest - Hangs, 0, Footing.Sinks), Math.Max(0, Footing.Folds - highest));
            }
        }

        // Give the higher support more of the load, except as the front pair
        // reaches down a descent. Let a full stride share the height change.
        var speedShare = Math.Clamp((Math.Abs(_pace) - 3) / 9, 0, 1);
        var (fore, hind) = Support;
        var high = Math.Max(fore, hind);
        var lowSide = Math.Min(fore, hind);
        var carrying = fore != 0 || hind != 0;
        _supportBlend += ((carrying ? 1 : 0) - _supportBlend) * (1 - Math.Exp(-5 * dt));
        var broad = _hillBlend * speedShare;
        var lift = Math.Clamp(0.72 * high + 0.28 * lowSide, -0.025, 0.085);
        var rising = Math.Clamp(instGrade * 4, 0, 1);
        var falling = Math.Clamp(-instGrade * 4, 0, 1);
        var hillLift = Math.Clamp((high + 0.25 * lowSide) * rising + lowSide * falling, -0.17, 0.31);
        lift += broad * (hillLift - lift);
        _nextLift += (lift - _nextLift) * (1 - Math.Exp(-7 * dt));
        var planHeight = _supportLift.Step(_nextLift, dt, 3.5 + 2.1 * speedShare);
        toPitch += broad * Math.Clamp((fore - hind) / rowSpan, -0.05, uphillPitch * rising);
        // The grade under the body can already point down while the rear
        // hooves still push on the top. Ease into the descent until level.
        var vClimb = _hillBlend * _pace * instGrade;
        if (instGrade < 0 && _tilt > 0)
            vClimb *= 1 - 0.5 * fast * _supportBlend * Math.Clamp(Math.Tan(_tilt) * 6, 0, 1);

        // Exact level-ground zero drift: keep completely flat level rides bit-identical when already level.
        if (Math.Abs(toPitch) < 1e-12 && Math.Abs(toRoll) < 1e-12 && Math.Abs(voxH - height) < 1e-12
            && planHeight == 0 && propTarget == 0 && down == 0 && Math.Abs(vClimb) < 1e-12
            && _pitchAxis.IsAt(0) && _rollAxis.IsAt(0) && _heightFilter.IsAt(height) && _propFilter.IsAt(0) && Math.Abs(_sunk) < 1e-12 && Math.Abs(_sinking) < 1e-12)
        {
            _lastSupportHeight = height;
            (_height, _rise, _tilt, _roll, _sunk, _sinking) = (height, 0, 0, 0, 0, 0);
            return;
        }

        // Bound target softly to within +-0.65 m of server height before filtering (prevents bridge/dropout drift without kinks).
        voxH = Math.Clamp(voxH, height - 0.65, height + 0.65);

        var pitchRate = Footing.MaxPitchRate + slowBumps * (18 - Footing.MaxPitchRate);
        // Leave room for the acceleration filter when reversing at the crest.
        pitchRate *= 1 - 0.01 * fast;
        var pitchAccel = Footing.MaxPitchAccel + slowBumps * (82 - Footing.MaxPitchAccel);
        _tilt = _pitchAxis.Step(toPitch, dt, Footing.TiltRate, pitchRate * Math.PI / 180, pitchAccel * Math.PI / 180, 20);
        _roll = _rollAxis.Step(toRoll, dt, Footing.RollRate, Footing.MaxRollRate * Math.PI / 180, Footing.MaxRollAccel * Math.PI / 180, 18);

        var rateT = Footing.RiseRate * (1.0 + 1.75 * _hillBlend);
        var rateH = Footing.RiseRate * (1.0 + 1.25 * _hillBlend);
        var voxY = _heightFilter.Step(voxH, vClimb, dt, rateT, rateH);
        // Keep the distance over which a small prop is absorbed at walking
        // pace. Otherwise a slow footfall has time to lift the entire seat.
        var propRate = Math.Clamp(Math.Abs(_pace), 1.2, 7.5);
        var propY = _propFilter.Step(propTarget, dt, propRate);
        _rise = _heightFilter.Vy;
        Follow(ref _sunk, ref _sinking, down, Footing.RiseRate, dt);
        // Terrain packets and landing snapshots arrive on different ticks.
        // Smooth the complete motion, including how the legs take the weight.
        var targetY = voxY + propY + planHeight;
        _lastSupportHeight += (targetY - _sunk - _lastSupportHeight) * (1 - Math.Exp(-44 * dt));
        _height = _supportBlend > 0 ? targetY + _supportBlend * (_lastSupportHeight + _sunk - targetY) : targetY;
    }

    private void Settle(double dt, double server, Footing.Plane ground)
    {
        ground = ground with { Height = Math.Clamp(ground.Height, server - Leash, server + Leash) };
        if (_rest is not { } target)
        {
            // Take over the complete drawn height once. Otherwise the last prop,
            // stride and stretched-leg offsets unwind at three different speeds.
            _heightFilter.Reset(Height);
            _propFilter.Reset(0);
            _supportLift.Reset(0);
            _nextLift = _supportBlend = _sunk = _sinking = _hollow = 0;
            _rest = target = ground;
        }
        else if (!Different(target, ground)) _change = null;
        else
        {
            // A recovered row or changed ground can arrive at any time. Require a
            // consistent replacement so one bad ray or a fidget cannot pump the seat.
            if (_change is not { } pending || Different(pending, ground))
                (_change, _changed) = (ground, 0);
            if ((_changed += dt) >= ForLong)
            {
                _rest = target = ground;
                _change = null;
            }
        }
        _forePropLift = 0;
        _hillBlend += (Math.Clamp((Math.Abs(_fbSlope) - 0.06) / 0.12, 0, 1) - _hillBlend) * (1 - Math.Exp(-5.0 * dt));
        // Compare the ground before giving any of its slope to the legs.
        // Otherwise a real change across the feet can look too small to notice.
        target = Footing.StandOn(target);
        var y = Math.Max(server - Leash, target.Height);
        _height = _lastSupportHeight = _heightFilter.Step(y, 0, dt, Footing.RiseRate, Footing.RiseRate);
        _rise = _heightFilter.Vy;
        _tilt = _pitchAxis.Step(target.Tilt, dt, Footing.TiltRate, Footing.MaxPitchRate * Math.PI / 180, Footing.MaxPitchAccel * Math.PI / 180, 20, resting: true);
        _roll = _rollAxis.Step(target.Roll, dt, Footing.RollRate, Footing.MaxRollRate * Math.PI / 180, Footing.MaxRollAccel * Math.PI / 180, 18, resting: true);
    }

    private bool Different(Footing.Plane a, Footing.Plane b)
    {
        // Approximate mean squared height change at the four corners of the stance.
        // A foot returning from an idle step may move just one corner.
        var height = a.Height - b.Height;
        var along = (a.Tilt - b.Tilt) * Math.Max(Footing.ForeRow, -Footing.HindRow);
        var across = (a.Roll - b.Roll) * Math.Max(.5, Footing.MaxAside);
        return height * height + along * along + across * across > Changed * Changed;
    }

    private void Stand(double dt, double height, double tilt, double moved)
    {
        if (_carried) (_height, _rise) = (_height + height - _server, Math.Clamp(_serverRise, -Lands, Lands));
        var slope = SlopeOf(tilt);
        var (ground, lowest, highest) = (height, 0d, 0d);
        var seen = _age < Forgets;
        if (seen)
        {
            var (at, rises) = Line();
            slope = Math.Clamp(Math.Atan(Math.Tan(_seenTilt) + rises), slope - Believes * Math.PI / 180, slope + Believes * Math.PI / 180);
            ground = _seenHeight + at + _since * Math.Tan(slope);
        }
        var most = Footing.LegsTake * Math.PI / 180;
        var to = slope - Math.Clamp(slope * (1 - Footing.Along), -most, most);
        if (seen)
        {
            (lowest, highest) = (double.PositiveInfinity, double.NegativeInfinity);
            for (var i = 0; i < _found.Length; i++)
            {
                // The ground under it, as a body sees it that stands where this one wants to.
                var over = _ground[i] + _seenHeight + _ahead[i] * Math.Tan(_seenTilt) - ground - _ahead[i] * Math.Tan(to);
                (lowest, highest) = (Math.Min(lowest, over), Math.Max(highest, over));
            }
        }
        var down = Math.Min(Math.Clamp(-lowest - Hangs, 0, Footing.Sinks), Math.Max(0, Footing.Folds - highest));
        if (Settling) (ground, to, down) = Rest(dt, ground, to, down);

        // It climbs with the slope of itself; only what is left is for the spring.
        var pace = Math.Abs(_pace) * WithPace;
        var climbs = _pace * Math.Tan(slope);
        _height += moved * Math.Tan(slope);
        _rise -= climbs;
        Follow(ref _height, ref _rise, ground, Rises + pace, dt);
        _rise += climbs;
        var off = _height - height;
        _height -= (off - Math.Clamp(off, -Leash, Leash)) * (1 - Math.Exp(-Pulls * dt));
        Follow(ref _sunk, ref _sinking, down, Rises, dt);
        Follow(ref _tilt, ref _tilting, to, Tilts + pace, dt);
    }

    /// <summary>What a horse that stands goes by: the middle of what its hooves have said since it began to settle, the later the more, and in the end nothing new.</summary>
    private (double Ground, double Tilt, double Down) Rest(double dt, double ground, double to, double down)
    {
        var (g, t, _, d) = Rest(dt, ground, to, 0, down);
        return (g, t, d);
    }

    private (double Ground, double Tilt, double Roll, double Down) Rest(double dt, double ground, double to, double roll, double down)
    {
        if (_stood < Settled)
        {
            var news = Math.Min(1, 3 * dt / (_stood - Settles));
            _restsAt += (ground - _restsAt) * news;
            _restsTilted += (to - _restsTilted) * news;
            _restsRoll += (roll - _restsRoll) * news;
            _restsLower += (down - _restsLower) * news;
        }
        else if (_stood > 2 * Settled) Watch(dt);
        return (_restsAt, _restsTilted, _restsRoll, _restsLower);
    }

    /// <summary>At rest: whether the ground is still the same.</summary>
    private void Watch(double dt)
    {
        if (_age >= Forgets) return;
        if (!_knows)
        {
            (_knows, _changed) = (true, 0);
            _found.CopyTo(_was, 0);
            return;
        }
        var other = false;
        for (var i = 0; i < _found.Length; i++)
        {
            var (now, was) = (_found[i], _was[i]);
            other |= now.Lifted < Footing.OffTheGround && Math.Abs(now.Ahead - was.Ahead) + Math.Abs(now.Aside - was.Aside) < Elsewhere && Math.Abs(now.Higher - was.Higher) > Changed;
        }
        _changed = other ? _changed + dt : 0;
        if (_changed > ForLong) (_stood, _knows) = (0, false);
    }

    /// <summary>The hooves in this frame, after the solver. <paramref name="aside"/>: radians the body is tilted across.</summary>
    internal void Feel(ReadOnlySpan<Hoof> hooves, double aside)
    {
        if (hooves.Length != _found.Length)
        {
            var feet = hooves.Length;
            (_ahead, _higher, _ground, _found, _was, _knows) = (new double[feet], new double[feet], new double[feet], new Hoof[feet], new Hoof[feet], false);
        }
        // What the slope across does is no news: there the legs take most of it, and the body stays.
        var across = Math.Tan(Math.Clamp(aside / Footing.Across, -1.2, 1.2) - aside);
        for (var i = 0; i < _found.Length; i++)
        {
            (_ahead[i], _higher[i]) = (hooves[i].Ahead, hooves[i].Higher - hooves[i].Aside * across);
            _found[i] = hooves[i] with { Higher = Height + hooves[i].Ahead * Math.Tan(Tilt) + hooves[i].Higher };
            // Grounded fore feet detect solid props a body length before the hind feet reach them.
            if (hooves[i].Ahead > 0 && hooves[i].Lifted <= Footing.OffTheGround && hooves[i].Higher > 0.04)
                _forePropLift = Math.Max(_forePropLift, Math.Min(0.55, hooves[i].Higher));
        }
        (_seenHeight, _seenTilt, _seenServer, _seenSlope, _since, _age) = (Height, Tilt, _server, _serverSlope, 0, 0);
    }

    /// <summary>The straight line through the ground under all hooves, seen from the body: its height below the body's middle, and how it rises.</summary>
    private (double At, double Rises) Line(bool downweightLifted = false)
    {
        var further = Further * Math.Clamp((Fast - Math.Abs(_pace)) / (Fast - Slow), 0, 1);
        var (z, e, wSum, feet) = (0d, 0d, 0d, _found.Length);
        for (var i = 0; i < feet; i++)
        {
            // A leg that is stretched, or found nothing below it, says too little: there the ground is at least as low as the server has it.
            var (found, server) = (_higher[i], _seenServer + _ahead[i] * Math.Tan(_seenSlope) - _seenHeight - _ahead[i] * Math.Tan(_seenTilt));
            // Nothing below it leaves a hoof where the clip has it, at rest give or take a centimetre. There a hoof a little higher is believed the more, the higher it is.
            var doubt = Settling ? Math.Clamp((Sure - found) / (Sure - Unsure), 0, 1) : found < -Stretched || Math.Abs(found) < 0.005 ? 1 : 0;
            if (doubt > 0 && server < found - 0.02) found += doubt * (Math.Max(server, -0.6) - found);
            if (found < -Stretched) found = Math.Max(found - further * (-Stretched - found), Math.Min(found, -Deepest));
            _ground[i] = found;
            var w = downweightLifted && _found[i].Lifted > Footing.OffTheGround ? 0.2 : 1.0;
            (z, e, wSum) = (z + w * _ahead[i], e + w * found, wSum + w);
        }
        if (wSum <= 0) return (0, 0);
        (z, e) = (z / wSum, e / wSum);
        var (up, wide) = (0d, 0d);
        for (var i = 0; i < feet; i++)
        {
            var w = downweightLifted && _found[i].Lifted > Footing.OffTheGround ? 0.2 : 1.0;
            (up, wide) = (up + w * (_ahead[i] - z) * (_ground[i] - e), wide + w * (_ahead[i] - z) * (_ahead[i] - z));
        }
        var rises = wide > 0.01 ? up / wide : 0;
        return (e - rises * z, rises);
    }

    /// <summary>A spring that never swings past where it goes.</summary>
    private static void Follow(ref double at, ref double speed, double to, double soon, double dt)
    {
        var (off, fades) = (at - to, Math.Exp(-soon * dt));
        var gives = (speed + soon * off) * dt;
        (at, speed) = (to + (off + gives) * fades, (speed - soon * gives) * fades);
    }

    /// <summary>Exact linear up to 70% of limit, then smooth C¹ asymptotic saturation toward ±limit.</summary>
    private static double SoftClamp(double value, double limit)
    {
        if (limit <= 0) return 0;
        var av = Math.Abs(value);
        var knee = 0.7 * limit;
        if (av <= knee) return value;
        var span = limit - knee;
        var u = (av - knee) / span;
        return Math.CopySign(knee + span * (u / (1 + u)), value);
    }

    /// <summary>C² angular tracker: bounded velocity, bounded acceleration, continuous acceleration (no jumps or kinks).</summary>
    private struct SmoothAxis
    {
        internal double X, V, A;

        internal void Reset(double x) => (X, V, A) = (x, 0, 0);

        internal readonly bool IsAt(double x) => Math.Abs(X - x) < 1e-12 && Math.Abs(V) < 1e-12 && Math.Abs(A) < 1e-12;

        internal double Step(double target, double dt, double omega, double vMax, double aMax, double aRate, bool resting = false)
        {
            if (dt <= 0) return X;
            var steps = Math.Max(1, (int)Math.Ceiling(dt * 60));
            var h = dt / steps;
            var aBrake = 0.60 * aMax;
            var kv = 2 * omega;
            // With a fixed destination brake earlier. Near it this makes the
            // acceleration omega² * error - 2 * omega * velocity (critical damping).
            if (resting)
            {
                omega *= .5;
                vMax *= .98; // Leave room for the tail of the acceleration filter.
            }
            var w2 = Math.Max(1e-6, omega * omega);
            var d0 = aBrake / w2;
            var aAlpha = 1 - Math.Exp(-aRate * h);
            for (var s = 0; s < steps; s++)
            {
                var err = target - X;
                var ae = Math.Abs(err);
                var vErr = ae <= d0 ? omega * err : Math.CopySign(Math.Sqrt(2 * aBrake * ae - aBrake * aBrake / w2), err);
                var vWant = SoftClamp(vErr, vMax);
                var aWant = SoftClamp(kv * (vWant - V), aMax);
                var aPrev = A;
                A += (aWant - A) * aAlpha;
                var aMid = 0.5 * (aPrev + A);
                X += V * h + 0.5 * aMid * h * h;
                V += aMid * h;
            }
            return X;
        }
    }

    /// <summary>3-stage critically damped exponential cascade: C² continuous with zero overshoot on steps or prop jumps.</summary>
    private struct Cascade3
    {
        private double _x1, _x2;
        internal double X;

        internal void Reset(double x) => (_x1, _x2, X) = (x, x, x);

        internal readonly bool IsAt(double x) => Math.Abs(_x1 - x) < 1e-12 && Math.Abs(_x2 - x) < 1e-12 && Math.Abs(X - x) < 1e-12;

        internal double Step(double target, double dt, double rate)
        {
            if (dt <= 0) return X;
            var steps = Math.Max(1, (int)Math.Ceiling(dt * 60));
            var h = dt / steps;
            var alpha = 1 - Math.Exp(-rate * h);
            for (var s = 0; s < steps; s++)
            {
                _x1 += (target - _x1) * alpha;
                _x2 += (_x1 - _x2) * alpha;
                X += (_x2 - X) * alpha;
            }
            return X;
        }
    }

    /// <summary>C² zero-overshoot vertical suspension: 1st-order target smoother + critically-damped spring with slewed climb feedforward.</summary>
    private struct SmoothHeight
    {
        private double _tf, _vff;
        internal double Y, Vy;

        internal void Reset(double y) => (_tf, Y, Vy, _vff) = (y, y, 0, 0);

        internal void Track(double y, double vy) => (_tf, Y, Vy, _vff) = (y, y, vy, vy);

        internal readonly bool IsAt(double y) => Math.Abs(_tf - y) < 1e-12 && Math.Abs(Y - y) < 1e-12 && Math.Abs(Vy) < 1e-12 && Math.Abs(_vff) < 1e-12;

        internal double Step(double target, double vClimb, double dt, double rateT, double rateH)
        {
            if (dt <= 0) return Y;
            var steps = Math.Max(1, (int)Math.Ceiling(dt * 60));
            var h = dt / steps;
            var alpha = 1 - Math.Exp(-rateT * h);
            var fades = Math.Exp(-rateH * h);
            var ffAlpha = 1 - Math.Exp(-28.0 * h);
            for (var s = 0; s < steps; s++)
            {
                _vff += (vClimb - _vff) * ffAlpha;
                _tf += _vff * h;
                _tf += (target - _tf) * alpha;
                Y += _vff * h;
                var relV = Vy - _vff;
                var off = Y - _tf;
                var gives = (relV + rateH * off) * h;
                Y = _tf + (off + gives) * fades;
                Vy = _vff + (relV - rateH * gives) * fades;
            }
            return Y;
        }
    }
}

/// <summary>
/// The part on a player's own game: every horse near them stands on its feet (<see cref="BodySprings"/>), frame by frame. The game puts a creature where
/// the server has it (its program render_transform), then moves its joints, the solver last, and draws it. So the body goes in right after the first, and
/// everything that goes by the drawn horse comes along: its rider, what they wear and hold, the effects. What the hooves found goes into the next frame.
/// The horse's graph is told how steep that is (its input "slope", art/anim/write_blends.py): uphill and downhill a horse goes in another way.
/// Where this can't be, the horse is drawn as the server has it, and its hooves stand on the ground all the same.
/// </summary>
internal sealed class HorseSprings(Logger log)
{
    internal const string Capability = "systems.wraps.client", Graphs = "client_update_animation_graph_2", Slots = "update_animation_graph_slots_2";
    internal const string Mark = "GenericFeetIKComponent", Drawn = "RenderTransform", Joints = "AnimationGraphSlotComponent";
    private static readonly string[] Places = ["render_transform", "render_transform_with_teleport"];
    /// <summary>The number's name in the graph: kiln-warhorse:input/slope. From -1, steep downhill, to 1.</summary>
    internal static readonly uint Slope = PlayerAnimStates.IdOf(new Guid("db718d0c-1a2c-5f95-adb5-15d662295f01"));
    /// <summary>Degrees the body is tilted along where a horse goes as on the steepest ground: that is about 25 degrees of slope.</summary>
    internal const double Steep = 20;
    private const double TriesAgain = 1;

    /// <summary>Where the game draws a creature: 32.32 fixed point, and its turn.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Stance
    {
        internal const double One = 4294967296;
        internal long X, Y, Z;
        internal Quaternion Turn;
    }

    /// <summary>The slots of a drawn creature: places in the world, seen from <see cref="X"/>, <see cref="Y"/>, <see cref="Z"/>.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Slotted
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        internal struct Slot { internal Vector3 Right, Up, Ahead, At; }

        [InlineArray(AllSlots)]
        internal struct Table { private Slot _first; }

        internal ulong Ready;
        internal long X, Y, Z;
        internal Table All;
    }

    /// <summary>The slots of the first four hooves (FootL, FootR, FootRL, FootRR) and those of their soles (Generic02 to Generic05), as blocks/bodies.json has them. For whoever has more
    /// feet it goes on from Generic06, each foot and its sole in turn.</summary>
    internal const int Feet = 4, Soles = 18, More = 22, AllSlots = 36;
    internal const int MostFeet = 4 + (AllSlots - More) / 2;
    internal static int FootSlot(int foot) => foot < 4 ? Feet + foot : More + 2 * (foot - 4);
    internal static int SoleSlot(int foot) => foot < 4 ? Soles + foot : More + 2 * (foot - 4) + 1;
    /// <summary>All of them that this mount's feet need, a bit for each.</summary>
    private static ulong SlotsOf(Footing footing)
    {
        var all = 0UL;
        for (var i = 0; i < footing.Feet; i++) all |= 1UL << FootSlot(i) | 1UL << footing.SoleSlot(i);
        return all;
    }
    /// <summary>Frames after which the first horse's joints are written down, and after which it is said how the legs did.</summary>
    internal const int Settled = 150, Judged = 6000;
    /// <summary>Metres to a side and degrees that no leg should be off: the solver only lifts and lowers hooves.</summary>
    private const double Far = 0.3, Twisted = 60;
    /// <summary>Seconds a leg is out of place before a player is asked to report it.</summary>
    internal const int StaysWrong = 2;

    internal sealed class Body
    {
        private readonly BodySprings _springs = new();
        private GroundRide _rideMotion;
        private ulong _slots;
        private int _feet;
        private Mount _mount = Mounts.Default;
        /// <summary>This screen knows which animal it is. Until then it stands as the first one does.</summary>
        internal bool Known { get; private set; }
        /// <summary>The animal this body currently represents.</summary>
        internal Mount Mount => _mount;
        /// <summary>True when this animal has a foot IK solver component (<c>skeleton.solver == true</c>).</summary>
        internal bool HasSolver { get; private set; } = true;
        private AirLooks? _air;
        private uint? _flings;
        private GroundPreview? _preview;
        private double _previewAt = double.NegativeInfinity;

        internal Body() => Has(Mounts.Default.Footing);

        internal void Is(Mount mount)
        {
            if (Known && !ReferenceEquals(mount, _mount))
            {
                _springs.Restart();
                (_at, _preview, _flew) = (double.NaN, null, false);
            }
            (Known, _mount, _air, _flings, HasSolver) = (true, mount, mount.Air?.Looks, mount.Wild?.Soars?.Flings?.Id, mount.Footing.Solver != 0);
            Has(mount.Footing);
        }

        /// <summary>Whether that state of its graph is a look of its flight; of any animal's as long as nobody knows which it is.
        /// One that is ridden over rock lies on it as its server says, just as one that flies lies in the air.</summary>
        internal bool FliesIn(uint state) => Clings.Lies(state) || (Known ? _air?.Shown(state) is not null || _flings == state : InFlight(state));

        /// <summary>Whether that state is one of this mount's own great-leap or pounce air states where terrain suspension must stand back.</summary>
        internal bool CarriedIn(uint state) => Known && _mount.CarriedStates.Contains(state);

        private void Has(Footing footing) => (_springs.Footing, _feet, _slots) = (footing, footing.Feet, SlotsOf(footing));
        /// <summary>A horse stands while the server has it within so many metres of one place; a radian it turns or tilts counts as a metre.</summary>
        private const double Stands = 0.01;
        /// <summary>Metres in one frame that count as a teleport rather than a server catch-up lag spike.</summary>
        private const double TeleportMeters = 6.0;
        private Stance _sent, _written, _stands;
        private double _at = double.NaN;
        // What the ground had done to it when it took off: metres, a turn in its own axes, and the slope the graph was told. And how much of that is left, 1 to 0.
        private double _lifted, _sloped, _left;
        private Quaternion _leant = Quaternion.Identity;
        private bool _flew;
        internal double FirstSeen = double.NaN, LastSeen = double.NaN, LastDrawn = double.NaN;
        internal bool Carried, Stepping;
        /// <summary>It flies: there is no ground for its hooves, and it lies in the air as the server says, on its back too.</summary>
        internal bool Flies;
        /// <summary>How soon a flight has it to itself, in 1/s.</summary>
        private const double Leaves = 8;
        /// <summary>Frames it was drawn in, and frames in which its hooves could be read.</summary>
        internal int Drawings, Felt;
        /// <summary>Client ground cell queries issued on the last <see cref="Draw"/> call.</summary>
        internal int LastQueries { get; private set; }
        /// <summary>What the game's solver makes of the legs, for the log, once it was drawn for a while: nobody but the player sees it.</summary>
        internal volatile string? Told;
        /// <summary>The most a hoof was off, seen from above, from where the clip has it, and the most it was turned from that: metres and degrees.</summary>
        internal double Strayed, Turned;
        /// <summary>Seconds without a break in which a hoof was so far off that the leg can't look right: now, and the longest there were. And in how many frames in all.</summary>
        internal double Astray, Longest;
        internal int Wrong;
        private double _astraySince = double.NaN;
        /// <summary>The state of its graph now, and the one it was in when a hoof was farthest off.</summary>
        internal uint Shows, Worst;

        /// <summary>Per-ride diagnostic counters updated in Draw/Fly (zero per-frame allocations) and read on Tick when a ride ends.</summary>
        internal sealed class RideStats
        {
            internal int TotalFrames;
            internal int GroundFrames;
            internal int PreviewFrames;
            internal double PeakPitchRateDegS;
            internal double PeakRollRateDegS;
            internal double MaxFootGapM;
            internal int FootSamples;
            internal double PrevTilt;
            internal double PrevRoll;
            internal bool HavePrevAngles;
        }

        private RideStats _rideStats = new();
        internal RideStats CurrentRideStats => Volatile.Read(ref _rideStats);
        internal RideStats BeginRideStats()
        {
            var fresh = new RideStats();
            Volatile.Write(ref _rideStats, fresh);
            return fresh;
        }

#pragma warning disable KILNX039 // Kiln's client landing snapshot
        private FootLanding[]? _landings;
        private bool _haveLandings;
        private Footing.Plane? _floor;
        private double _floorUntil = double.NegativeInfinity;
        private bool _allDown;

        /// <summary>The share of the feet's landings the body follows. Since Kiln 33.44 the landings are there in every picture. Before, at
        /// more than 60 pictures a second, they were there only part of the time, and the accepted ride followed them that weakly. In full
        /// they would now carry the body up to 13 cm higher uphill at a gallop, on legs too short to reach the ground behind.</summary>
        internal const double SupportShare = 0.2;

        internal (double Fore, double Hind) Support(EntityId entity, ReadLandings? read)
        {
            _haveLandings = false;
            var ridingSupport = _springs.Footing.Hooves && _feet == 4;
            if (!Known || !HasSolver || Flies || Carried || Stepping || Drawings == 0 || (!ridingSupport && !Settling)) return default;
            try
            {
                if (read is null && !Capabilities.Is("creatures.leg_solver")) return default;
                var snapshot = _landings ??= new FootLanding[8];
                var count = read is null ? CreatureFeet.Landings(entity, snapshot) : read(entity, snapshot);
                if (count != _feet) return default;
                _haveLandings = true;
                if (!ridingSupport) return default;
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return default; }
            var up = Vector3.Transform(Vector3.UnitY, _written.Turn);
            if (up.Y < 0.5f) return default;
            var facing = Vector3.Transform(Vector3.UnitZ, _written.Turn);
            // The two forelegs are first in feet.legs. At speed, discount
            // points still more than a quarter second beyond the stance row.
            var moving = Math.Clamp((Math.Abs(_springs.Pace) - 3) / 3, 0, 1);
            Span<double> rows = stackalloc double[2];
            for (int row = 0; row < rows.Length; ++row)
            {
                var reach = row == 0 ? _springs.Footing.ForeRow : _springs.Footing.HindRow;
                double total = 0, weights = 0;
                for (int i = 2 * row; i < 2 * row + 2; ++i)
                {
                    var plan = _landings[i];
                    if (plan.State is not (FootPlanState.Stance or FootPlanState.Swing) || plan.Point is not { } point) continue;
                    if (!(plan.BlendWeight is > 0 and <= 1 && plan.SwingPhase is >= 0 and <= 1)) continue;
                    var dx = point.X - _written.X / Stance.One;
                    var dz = point.Z - _written.Z / Stance.One;
                    var dy = point.Y - _written.Y / Stance.One;
                    // Measure from the uncorrected stance plane, so a steady
                    // grade never asks the body to climb the same hill twice.
                    var over = dy + (dx * up.X + dz * up.Z) / up.Y + _springs.CurrentLift + _rideMotion.Lift;
                    if (!double.IsFinite(over) || dx * dx + dz * dz > 100 || Math.Abs(dy) > 3) continue;
                    var weight = plan.State == FootPlanState.Stance ? 1 : 0.3 + 0.7 * plan.SwingPhase;
                    var ahead = (dx * facing.X + dz * facing.Z) - reach;
                    if (moving > 0)
                        weight *= 1 - moving * Math.Clamp((ahead / _springs.Pace - 0.25) / 0.2, 0, 1);
                    total += weight * plan.BlendWeight * Math.Clamp(over, -0.3, 0.50);
                    weights += weight;
                }
                rows[row] = total / Math.Max(1, weights);
            }
            return (rows[0] * SupportShare, rows[1] * SupportShare);
        }

        private Footing.Plane? GroundUnderFeet(in Stance sent, double heading, double now, Func<WorldPosition, double, GroundHeightReading?>? groundAt)
        {
            var (sin, cos) = Math.SinCos(heading);
            var (x, y, z) = (sent.X / Stance.One, sent.Y / Stance.One, sent.Z / Stance.One);
            var footing = _springs.Footing;
            Span<Footing.Contact> feet = stackalloc Footing.Contact[MostFeet];
            var n = 0;
            if (_haveLandings && _landings is { } plans)
            {
                // Stance publishes the ground hit (including rocks and placed solids).
                // A swing publishes a destination, which can still be on the way there.
                foreach (var plan in plans.AsSpan(0, _feet))
                {
                    if (plan.State != FootPlanState.Stance || plan.Point is not { } p || !(plan.BlendWeight is > 0 and <= 1)) continue;
                    var (dx, dy, dz) = (p.X - x, p.Y - y, p.Z - z);
                    var reach = double.Hypot(dx, dz);
                    if (!(reach < 4 && Math.Abs(dy) <= .3 + .85 * reach)) continue;
                    feet[n++] = new(dx * sin + dz * cos, dx * cos - dz * sin, dy);
                }
                // An idle step on uneven ground can give the three remaining feet
                // a very different roll. Hold a complete fit through the step.
                if (_allDown && n < _feet && now < _floorUntil) return _floor;
                if (footing.Fit(feet[..n], y) is { } plane)
                {
                    // Not every render frame has a completed snapshot. A short
                    // gap must not restart the check for a changed surface.
                    _allDown = n == _feet;
                    _floorUntil = now + (_allDown ? .50 : .10);
                    return _floor = plane;
                }
            }

            // Cell heights need not include a prop or a bridge. Stay with the server
            // if the ground at the centre disagrees. No moving preview at rest.
            if (now < _floorUntil) return _floor;
            if (groundAt is null) return null;
            _floorUntil = now + .5;
            _allDown = false;
            _floor = null;
            double? Read(double ahead, double aside)
            {
                LastQueries++;
                var up = 1 + double.Hypot(ahead, aside);
                var at = new WorldPosition(x + sin * ahead + cos * aside, y + up, z + cos * ahead - sin * aside);
                return groundAt(at, 2 * up) is { Ok: true, Found: true, Inside: false } hit && double.IsFinite(hit.Height)
                    ? hit.Height - y : null;
            }
            if (Read(0, 0) is not { } middle || Math.Abs(middle) > .15) return null;
            var width = Math.Max(.5, footing.MaxAside);
            for (var i = 0; i < 4; ++i)
            {
                var ahead = i < 2 ? footing.ForeRow : footing.HindRow;
                var aside = i % 2 == 0 ? -width : width;
                if (Read(ahead, aside) is not { } h) return null;
                feet[i] = new(ahead, aside, h);
            }
            return _floor = footing.Fit(feet[..4], y);
        }
#pragma warning restore KILNX039

        // What is left of the difference as it went over from its own feet to lying on the rock, or back: metres up, and a turn in its own axes.
        private double _gapUp;
        private Quaternion _gapTurn = Quaternion.Identity;
        private bool _lay;

        /// <summary>The place the server has it, and the one it is drawn at instead. Where it goes over from its feet onto the rock and back, nobody sees that.</summary>
        internal Stance Draw(in Stance place, double now, Func<WorldPosition, double, GroundHeightReading?>? groundAt = null, EntityId? unridden = null, (double Fore, double Hind) support = default)
        {
            var (before, passed) = (_written, now - _at);
            var drawn = Lies(place, now, groundAt, unridden, support);
            var lies = Clings.Lies(Shows);
            if (_lay != lies)
            {
                _lay = lies;
                if (passed is >= 0 and < 0.25 && Off(drawn, before) < TeleportMeters)
                    (_gapUp, _gapTurn) = ((before.Y - drawn.Y) / Stance.One, Quaternion.Normalize(Quaternion.Conjugate(drawn.Turn) * before.Turn));
            }
            else if (_gapUp == 0 && _gapTurn.IsIdentity) return drawn;
            var left = passed is >= 0 and < 0.25 ? (float)Math.Exp(-Leaves * passed) : 0;
            (_gapUp, _gapTurn) = (_gapUp * left, Quaternion.Slerp(Quaternion.Identity, _gapTurn, left));
            // Half a millimetre and a tenth of a degree: from here on it is as it would be anyway.
            if (Math.Abs(_gapUp) < 5e-4 && Math.Abs(_gapTurn.W) > 0.9999996f) (_gapUp, _gapTurn) = (0, Quaternion.Identity);
            drawn.Y += (long)(_gapUp * Stance.One);
            drawn.Turn = Quaternion.Normalize(drawn.Turn * _gapTurn);
            return _written = drawn;
        }

        private Stance Lies(in Stance place, double now, Func<WorldPosition, double, GroundHeightReading?>? groundAt = null, EntityId? unridden = null, (double Fore, double Hind) support = default)
        {
            LastQueries = 0;
            // The game leaves a creature alone that has nowhere to go: then this is still ours.
            var sent = Same(place, _written) ? _sent : place;
            var stand = new Lie(sent.Turn);
            var (x, y, z) = ((sent.X - _sent.X) / Stance.One, (sent.Y - _sent.Y) / Stance.One, (sent.Z - _sent.Z) / Stance.One);
            var passed = now - _at;
            var restarted = !(passed is >= 0 and < 0.25) || Math.Abs(x) + Math.Abs(y) + Math.Abs(z) > TeleportMeters;
            if (restarted)
            {
                _springs.Restart();
                _preview = null;
            }
            if (restarted || Carried || Flies || Stepping || unridden.HasValue) _rideMotion = default;
            if (Flies) return Fly(sent, passed, now);
            _flew = false;
            var first = double.IsNaN(_at);
            if (first) _stands = sent;
            var stands = first || Off(sent, _stands) < Stands;
            if (!stands) _stands = sent;
            var serverY = sent.Y / Stance.One;
            var forward = x * Math.Sin(stand.Heading) + z * Math.Cos(stand.Heading);

            // A repeated transform is common at 30 Hz. Keep its curve and velocity between
            // packets (including brief late packets), then let rest logic take over when stopped.
            if (Carried || groundAt is null) _preview = null;
            else if (!stands && (unridden is not { } id || restarted || Math.Abs(_springs.Pace) > 4 || PreviewDue(id, now)))
            {
                _preview = SamplePreview(sent.X / Stance.One, serverY, sent.Z / Stance.One, stand.Heading, _springs.Pace, _springs.Footing, groundAt, out var q);
                LastQueries = q;
                _previewAt = now;
            }
            var preview = now - _previewAt <= BodySprings.PreviewLifetime ? _preview : null;
            _springs.Stopping = stands && HorseClips.LegsOf(Shows) is Legs.Stand or Legs.Stop or Legs.StopShort;
            if (restarted || !stands || Carried || Stepping) _floorUntil = double.NegativeInfinity;
            _springs.StandingGround = HasSolver && !restarted && stands && !Carried && !Stepping && _springs.WillSettle(passed)
                ? GroundUnderFeet(sent, stand.Heading, now, groundAt) : null;
            _haveLandings = false;
            _springs.Support = restarted ? default : support;
            _springs.Step(passed, serverY, stand.Along, stand.Across, forward, Carried, stands, preview, smoothMotion: true, stepping: Stepping);
            if (Known && HasSolver && !Carried && !Stepping && !unridden.HasValue && !restarted)
                _rideMotion.Step(_mount, Shows, _springs.Pace, stand.Heading, _springs.Height, preview, passed);
            (_sent, _at, LastSeen, LastDrawn) = (sent, now, now, now);
            Drawings++;
            RecordRideFrame(passed, restarted, preview);
            _written = sent;
            var (up, tilt, roll) = (_springs.Height + _rideMotion.Lift - serverY, _springs.Tilt, _springs.Roll);
            if (Math.Abs(up) > 1e-5) _written.Y = sent.Y + (long)(up * Stance.One);
            if (Math.Abs(tilt - stand.Along) > 1e-5 || Math.Abs(roll - stand.Across) > 1e-5)
                _written.Turn = stand.With(tilt, roll);
            if (Math.Abs(_rideMotion.Yaw) > 1e-5)
                _written.Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)_rideMotion.Yaw) * _written.Turn;
            return _written;
        }

        // A quiet walk covers a few tenths of a metre in 100 ms, inside the 160 ms
        // preview lifetime. Stagger neighbours while still solving their feet every frame.
        private bool PreviewDue(EntityId id, double now)
        {
            var last = double.IsFinite(_previewAt) ? _previewAt : FirstSeen;
            var phase = (id.Value & 7) / 8.0;
            return Math.Floor(now * 10 + phase) > Math.Floor(last * 10 + phase);
        }

        private void RecordRideFrame(double passed, bool restarted, GroundPreview? preview)
        {
            var stats = Volatile.Read(ref _rideStats);
            stats.TotalFrames++;
            if (Carried || Stepping)
            {
                stats.HavePrevAngles = false;
                return;
            }
            stats.GroundFrames++;
            if (preview.HasValue) stats.PreviewFrames++;
            var drawnTilt = _springs.Tilt;
            var drawnRoll = _springs.Roll;
            if (!restarted && stats.HavePrevAngles && passed is > 1e-4 and < 0.25)
            {
                var pitchRate = Math.Abs(drawnTilt - stats.PrevTilt) / passed * (180.0 / Math.PI);
                var rollRate = Math.Abs(drawnRoll - stats.PrevRoll) / passed * (180.0 / Math.PI);
                if (pitchRate > stats.PeakPitchRateDegS) stats.PeakPitchRateDegS = pitchRate;
                if (rollRate > stats.PeakRollRateDegS) stats.PeakRollRateDegS = rollRate;
            }
            (stats.PrevTilt, stats.PrevRoll, stats.HavePrevAngles) = (drawnTilt, drawnRoll, true);
        }

        /// <summary>Sample the voxel ground curve over a time-scaled longitudinal window and lateral stance width.
        /// Trims single-step jumps (ledges) and damps low-relief oscillations (bumps) while anticipating hills early.</summary>
        internal static GroundPreview? SamplePreview(
            double wx, double wy, double wz, double headingRad, double pace, Footing footing,
            Func<WorldPosition, double, GroundHeightReading?> groundAt, out int queries)
        {
            var (fx, fz) = Math.SinCos(headingRad);
            var count = 0;
            double? Read(double z, double x)
            {
                count++;
                var up = Math.Max(1.6, 0.6 + double.Hypot(z, x));
                var p = new WorldPosition(wx + fx * z + fz * x, wy + up, wz + fz * z - fx * x);
                return groundAt(p, 2 * up + 1) is { Ok: true, Found: true, Inside: false } r && double.IsFinite(r.Height)
                    ? r.Height : null;
            }

            queries = 1;
            if (Read(0, 0) is not { } middle) return null;
            var propGap = wy - middle;
            if (propGap < -0.65 || propGap > 0.85) return null;

            var rowSpan = Math.Max(0.5, footing.ForeRow - footing.HindRow);
            var bodySpan = Math.Max(1.4, rowSpan);
            var halfLen = Math.Clamp(Math.Max(Math.Max(3.2, bodySpan * 1.1), 0.5 * footing.LookAhead * Math.Abs(pace)), 3.2, 5.0);
            var lead = Math.Clamp(0.25 * footing.LookAhead * pace, -2.2, 2.2);
            const int n = GroundPreview.Stations;
            var startZ = lead - halfLen;
            var stepZ = 2.0 * halfLen / (n - 1);
            GroundPreview.StationValues ys = default;
            double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
            for (var i = 0; i < n; i++)
            {
                var dz = startZ + i * stepZ;
                var h = Math.Abs(dz) < 1e-4 ? middle : Read(dz, 0);
                queries = count;
                if (h is not { } v) return null;
                var rel = v - middle;
                ys[i] = rel;
                if (rel < minY) minY = rel;
                if (rel > maxY) maxY = rel;
            }

            // Adjacent segment grades: drop single highest and single lowest segment so a 0.5 m step stays level.
            Span<double> segs = stackalloc double[n - 1];
            var path = 0.0;
            for (var i = 0; i < n - 1; i++)
            {
                var dy = ys[i + 1] - ys[i];
                path += Math.Abs(dy);
                segs[i] = dy / stepZ;
            }
            for (var i = 1; i < segs.Length; i++)
            {
                var key = segs[i];
                var j = i - 1;
                while (j >= 0 && segs[j] > key) { segs[j + 1] = segs[j]; j--; }
                segs[j + 1] = key;
            }
            var trimmedGrade = (segs[1] + segs[2] + segs[3] + segs[4]) * 0.25;

            // Monotonicity coherence damps oscillating low-relief bumps while keeping real slopes and dunes full strength.
            var net = Math.Abs(ys[n - 1] - ys[0]);
            var relief = maxY - minY;
            var coherence = 1.0;
            if (path > 1e-4)
            {
                var mono = net / path;
                var bumpShare = Math.Clamp((1.35 - relief) / 0.55, 0, 1);
                coherence = 1.0 - bumpShare * (1.0 - mono * mono);
            }
            // On a crest, the far half of the window already falls while the
            // near half is rising. Give the bounded tilt time to turn around.
            var change = ((ys[n - 1] - ys[n / 2]) - (ys[n / 2] - ys[0])) / halfLen;
            var anticipation = Math.Clamp((relief - 0.85) / 0.55, 0, 1) * Math.Clamp(Math.Abs(pace) * 0.10 / halfLen, 0, 0.4);
            if (change < 0) anticipation *= 1.85;
            else if (trimmedGrade < 0) anticipation = 0;
            var slope = Math.Atan(Math.Clamp(trimmedGrade * coherence + change * anticipation, -1.0, 1.0));

            // Lateral cross-slope + wide-stance support check at two longitudinal stations (4 probes).
            var latW = Math.Max(0.75, footing.MaxAside);
            var rollSum = 0.0;
            for (var k = 0; k < 2; k++)
            {
                var dz = k == 0 ? lead - 0.45 * halfLen : lead + 0.45 * halfLen;
                var left = Read(dz, -latW);
                var right = Read(dz, latW);
                queries = count;
                if (left is not { } l || right is not { } r || Math.Abs(r - l) > latW * 2.3 + 0.45) return null;
                rollSum += (r - l) / (2.0 * latW);
            }
            var rollSlope = Math.Atan(Math.Clamp(rollSum * 0.5, -1.0, 1.0));

            // Footprint ground height and belly clearance from the sampled curve (exact on asymmetric footprints).
            var probe = new GroundPreview(middle, middle, slope, rollSlope, 0, 0, startZ, stepZ, ys);
            var yFore = probe.HeightAt(footing.ForeRow);
            var yHind = probe.HeightAt(footing.HindRow);
            var t0 = -footing.HindRow / rowSpan;
            var chordAtRoot = yHind + t0 * (yFore - yHind);
            var crown = middle - chordAtRoot;
            var bellyClear = Math.Clamp(0.35 * crown, 0, footing.CrestFloat);
            var footH = 0.5 * middle + 0.5 * chordAtRoot + bellyClear;
            var hillWeight = Math.Clamp((relief - 0.85) / 0.55, 0, 1);
            // A step climbs once. A bumpy stretch climbs and falls in several segments.
            var uneven = Math.Clamp((path - net) / 0.35, 0, 1) * (1 - hillWeight)
                * Math.Clamp((path - (segs[^1] - segs[0]) * stepZ) / 0.10, 0, 1);
            return new GroundPreview(footH, middle, slope, rollSlope, crown, hillWeight, startZ, stepZ, ys, uneven, minY);
        }

        /// <summary>Where the server has it, height and turn. Only what the ground had added goes away softly, in the first moments.</summary>
        private Stance Fly(in Stance sent, double passed, double now)
        {
            if (!_flew)
            {
                (_flew, _left) = (true, 1);
                (_lifted, _leant, _sloped) = double.IsNaN(_at) ? (0, Quaternion.Identity, 0)
                    : ((_written.Y - _sent.Y) / Stance.One, Quaternion.Normalize(Quaternion.Conjugate(_sent.Turn) * _written.Turn), _springs.Tilt);
            }
            _left *= passed is >= 0 and < 0.25 ? Math.Exp(-Leaves * passed) : 0;
            // Less than half a millimetre: from here on it is the server's to the last bit.
            if (_left < 1e-3) _left = 0;
            // The ground begins anew where it comes down.
            _springs.Restart();
            (_sent, _stands, _at, LastSeen, LastDrawn) = (sent, sent, now, now, now);
            Drawings++;
            var stats = Volatile.Read(ref _rideStats);
            stats.TotalFrames++;
            stats.HavePrevAngles = false;
            _written = sent;
            if (_left == 0) return _written;
            if (Math.Abs(_lifted) > 1e-5) _written.Y = sent.Y + (long)(_lifted * _left * Stance.One);
            if (!_leant.IsIdentity) _written.Turn = Quaternion.Normalize(sent.Turn * Quaternion.Slerp(Quaternion.Identity, _leant, (float)_left));
            return _written;
        }

        internal bool Settling => _springs.Settling;

        /// <summary>What the graph is told: how steep it goes, and that as calmly as the body tilts. Nothing before it was drawn.</summary>
        internal float Slope
        {
            get
            {
                if (double.IsNaN(_at)) return 0;
                const double steepGround = 25;
                var fullDeg = HasSolver ? Steep : steepGround;
                return (float)Math.Clamp((_flew ? _sloped * _left : _springs.Tilt) * 180 / Math.PI / fullDeg, -1, 1);
            }
        }

        /// <summary>The joints of the same frame, after the solver.</summary>
        internal void Feel(in Stance drawn, in Slotted slots)
        {
            if ((slots.Ready & _slots) != _slots) return;
            var stand = new Lie(drawn.Turn);
            var (sin, cos) = Math.SinCos(stand.Heading);
            var (x, z) = ((slots.X - drawn.X) / Stance.One, (slots.Z - drawn.Z) / Stance.One);
            var (from, up) = (new Vector3((float)x, (float)((slots.Y - drawn.Y) / Stance.One), (float)z), Vector3.Transform(Vector3.UnitY, drawn.Turn));
            Span<Hoof> hooves = stackalloc Hoof[_feet];
            for (var i = 0; i < hooves.Length; i++)
            {
                var (hoof, sole) = (slots.All[FootSlot(i)].At, slots.All[_springs.Footing.SoleSlot(i)].At);
                hooves[i] = new((sole.X + x) * sin + (sole.Z + z) * cos, (sole.X + x) * cos - (sole.Z + z) * sin, hoof.Y - sole.Y, Vector3.Dot(sole + from, up));
                if (!(Math.Abs(hooves[i].Ahead) < 4 && Math.Abs(hooves[i].Aside) < 4 && Math.Abs(hooves[i].Higher) < 2)) return;
            }
            _rideMotion.Feet(hooves, _springs.Footing);
            Felt++;
            // Only the final slots tell us how far the solver actually moved a
            // leg. The preview estimates the surface, and cannot see solid props.
            if (!Carried && !Stepping && !Flies && _preview is { } terrain && _at - _previewAt <= BodySprings.PreviewLifetime)
            {
                var stats = Volatile.Read(ref _rideStats);
                var across = Math.Tan(terrain.RollSlope);
                for (var i = 0; i < hooves.Length; i++)
                {
                    if (hooves[i].Lifted > _springs.Footing.OffTheGround) continue;
                    var foot = slots.All[FootSlot(i)].At;
                    var ahead = (foot.X + x) * sin + (foot.Z + z) * cos;
                    var aside = (foot.X + x) * cos - (foot.Z + z) * sin;
                    var bottom = slots.Y / Stance.One + foot.Y - hooves[i].Lifted * up.Y;
                    var gap = bottom - terrain.HeightAt(ahead) - aside * across;
                    if (!double.IsFinite(gap)) continue;
                    stats.FootSamples++;
                    stats.MaxFootGapM = Math.Max(stats.MaxFootGapM, gap);
                }
            }
            _springs.Feel(hooves, stand.Across);
            Look(drawn, slots);
        }

        /// <summary>The solver moves a hoof up and down. If one is far off to a side, or turned, the leg isn't what the clip has. In the air it says nothing: the hind legs hang by
        /// clips of their own there (<see cref="HindLegs"/>), up to 1.8 m from the soles of the look under them, and the planned legs rest.</summary>
        private void Look(in Stance drawn, in Slotted slots)
        {
            var (off, turned) = (0d, 0d);
            for (var i = 0; i < _feet && !Flies; i++)
            {
                ref readonly var hoof = ref slots.All[FootSlot(i)];
                ref readonly var sole = ref slots.All[_springs.Footing.SoleSlot(i)];
                off = Math.Max(off, Math.Sqrt((hoof.At.X - sole.At.X) * (hoof.At.X - sole.At.X) + (hoof.At.Z - sole.At.Z) * (hoof.At.Z - sole.At.Z)));
                turned = Math.Max(turned, Between(hoof.Up, sole.Up));
            }
            if (off > Strayed) Worst = Shows;
            (Strayed, Turned) = (Math.Max(Strayed, off), Math.Max(Turned, turned));
            if (off > Far || turned > Twisted)
            {
                if (double.IsNaN(_astraySince)) _astraySince = LastSeen;
                (Astray, Wrong) = (LastSeen - _astraySince, Wrong + 1);
                Longest = Math.Max(Longest, Astray);
            }
            else (_astraySince, Astray) = (double.NaN, 0);
            if (Felt != Settled) return;
            var told = new System.Text.StringBuilder();
            var back = Quaternion.Conjugate(drawn.Turn);
            var from = new Vector3((float)((slots.X - drawn.X) / Stance.One), (float)((slots.Y - drawn.Y) / Stance.One), (float)((slots.Z - drawn.Z) / Stance.One));
            for (var i = 0; i < AllSlots; i++)
            {
                if ((slots.Ready & 1UL << i) == 0) continue;
                var (at, up) = (Vector3.Transform(slots.All[i].At + from, back), Vector3.Transform(slots.All[i].Up, back));
                told.Append(System.Globalization.CultureInfo.InvariantCulture, $"{(told.Length > 0 ? "; " : "")}{i}: {at.X:0.00} {at.Y:0.00} {at.Z:0.00} up {up.X:0.00} {up.Y:0.00} {up.Z:0.00}");
            }
            Told = told.ToString();
        }

        private static double Between(Vector3 a, Vector3 b) => a.LengthSquared() * b.LengthSquared() is var l and > 0 ? Math.Acos(Math.Clamp(Vector3.Dot(a, b) / Math.Sqrt(l), -1, 1)) * 180 / Math.PI : 0;

        /// <summary>Where the server has it, seen from where it is drawn: what stands beside it goes by that. Null before it was drawn for the first time: it is nowhere yet.</summary>
        internal AttachmentOffset? Undone()
        {
            if (double.IsNaN(_at)) return null;
            var back = Quaternion.Conjugate(_written.Turn);
            return new AttachmentOffset(Vector3.Transform(new(0, (float)((_sent.Y - _written.Y) / Stance.One), 0), back), Quaternion.Normalize(back * _sent.Turn));
        }

        private static double Off(in Stance a, in Stance b) =>
            Math.Abs((a.X - b.X) / Stance.One) + Math.Abs((a.Y - b.Y) / Stance.One) + Math.Abs((a.Z - b.Z) / Stance.One)
            + 2 * Math.Min((a.Turn - b.Turn).Length(), (a.Turn + b.Turn).Length());

        private static bool Same(in Stance a, in Stance b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.Turn == b.Turn;
    }

    /// <summary>A turn taken apart: where it heads, and how it is tilted along and across that, in radians.</summary>
    internal readonly struct Lie
    {
        private readonly Quaternion _heads;
        internal double Heading { get; }
        internal double Along { get; }
        internal double Across { get; }

        internal Lie(Quaternion turn)
        {
            turn = Quaternion.Normalize(turn);
            var up = Vector3.Transform(Vector3.UnitY, turn);
            _heads = Quaternion.Normalize(Quaternion.Conjugate(To(up)) * turn);
            Heading = 2 * Math.Atan2(_heads.Y, _heads.W);
            var own = Vector3.Transform(up, Quaternion.Conjugate(_heads));
            (Along, Across) = (Math.Atan2(-own.Z, own.Y), Math.Asin(Math.Clamp(-own.X, -1, 1)));
        }

        /// <summary>The same turn with another tilt along it.</summary>
        internal Quaternion With(double along) => With(along, Across);

        /// <summary>The same turn with another tilt along and across it.</summary>
        internal Quaternion With(double along, double across)
        {
            var own = new Vector3((float)-Math.Sin(across), (float)(Math.Cos(across) * Math.Cos(along)), (float)(-Math.Cos(across) * Math.Sin(along)));
            return Quaternion.Normalize(To(Vector3.Transform(own, _heads)) * _heads);
        }

        /// <summary>The shortest turn from upright.</summary>
        private static Quaternion To(Vector3 up) => Quaternion.Normalize(new(up.Z, 0, -up.X, 1 + Math.Max(up.Y, -0.99f)));
    }

    /// <summary>Which animal it is, by the model it is drawn with; null as long as nobody knows (<see cref="DrawnLooks.MountOf"/>). Any thread.</summary>
    internal Func<EntityId, Mount?>? MountOf { get; set; }
    /// <summary>Visible mounts currently drawn on this screen (<see cref="DrawnLooks.Mounts"/>); used to flush Kiln's <c>WhenArchetype</c> cache when mounts appear or go unseen. Tick thread.</summary>
    internal Func<IEnumerable<EntityId>>? VisibleMounts { get; set; }
    /// <summary>The mount the local player currently rides and how many rendered frames they have been drawn on it (<see cref="RiderLeans.CurrentRide"/>); null when not riding. Tick thread.</summary>
    internal Func<(EntityId Mount, int Frames)?>? RiddenMount { get; set; }
    /// <summary>Whether a local or remote rider is attached. Null keeps full terrain sampling on every moving body.</summary>
    internal Func<EntityId, bool>? HasRider { get; set; }
    /// <summary>Client terrain cell probe (<see cref="Queries.GroundHeight"/> on <see cref="WorldKind.Client"/>); overridable in tests. Any thread.</summary>
    internal Func<WorldPosition, double, GroundHeightReading?>? GroundAt { get; set; } = DefaultClientGround;
    /// <summary>Stand override for the completed client frame. Production reads CreatureFeet.Landings directly.</summary>
#pragma warning disable KILNX039
    internal delegate int ReadLandings(EntityId entity, Span<FootLanding> destination);
#pragma warning restore KILNX039
    internal ReadLandings? PlannedFeet { get; set; }
    /// <summary>Optional clock override (seconds) for deterministic tests and stands; null uses the wall stopwatch.</summary>
    internal Func<double>? Clock { get; set; }
    /// <summary>World the wraps bind to; tests on the offline server harness override this to <see cref="WorldKind.Server"/>.</summary>
    internal WorldKind WrapWorld { get; set; } = WorldKind.Client;

    private static GroundHeightReading? DefaultClientGround(WorldPosition from, double down)
    {
        try { return Capabilities.Is("queries.cells") && Queries.CellsAvailable ? Queries.GroundHeight(WorldKind.Client, from, down) : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return null; }
    }

    private const int MaxRapidDisables = 5;
    private const double RapidWindowSeconds = 60;
    private static readonly double[] RetryBackoff = [0, 1, 2, 5, 15, 30];

    private sealed class WrapSlot(string program)
    {
        internal string Program { get; } = program;
        internal ProgramWrap? Wrap;
        internal double RetryAt;
        internal double InstalledAt = double.NegativeInfinity;
        internal double RapidWindowStart = double.NegativeInfinity;
        internal int RapidDisables;
        internal bool HadDisable;
        internal string? LastReason;
    }

    private sealed class ActiveRide(EntityId mount, string mountKey, double startedAt, int riderFramesStart, int startReinstalls)
    {
        internal EntityId Mount { get; } = mount;
        internal string MountKey { get; set; } = mountKey;
        internal double StartedAt { get; } = startedAt;
        internal int RiderFramesStart { get; } = riderFramesStart;
        internal int RiderFramesLast { get; set; } = riderFramesStart;
        internal int StartReinstalls { get; } = startReinstalls;
        internal bool WasActive { get; set; }
        internal Body? AttachedBody { get; set; }
        internal Body.RideStats? AttachedStats { get; set; }
        internal int PriorBodyFrames { get; set; }
        internal int PriorGroundFrames { get; set; }
        internal int PriorPreviewFrames { get; set; }
        internal double PriorPeakPitchRate { get; set; }
        internal double PriorPeakRollRate { get; set; }
        internal double PriorMaxFootGap { get; set; }
        internal int PriorFootSamples { get; set; }
    }

    private readonly ConcurrentDictionary<EntityId, Body> _bodies = new();
    private readonly ConcurrentDictionary<EntityId, byte> _skipped = new();
    private readonly ArchetypeWatch _archetypes = new();
    private readonly WrapSlot[] _slots = [.. Places.Select(static p => new WrapSlot(p)), new WrapSlot(Slots), new WrapSlot(Graphs)];
    private Func<EntityId, double, bool>? _seen;
    // These are the round's (ScreenRound).
    private ActiveRide? _ride;
    private bool _said, _judged, _warned;

    private double Now => Clock?.Invoke() ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    private string WrapCapability => WrapWorld == WorldKind.Client ? Capability : "systems.wraps";

    /// <summary>True while the graph stage and at least one render_transform stage are installed and active.</summary>
    internal bool Active => _slots[^1].Wrap is not null && _slots[0].Wrap is not null;
    /// <summary>Total times Kiln disabled one of the suspension stages.</summary>
    internal int DisabledCount { get; private set; }
    /// <summary>Total times a disabled stage was successfully put back in.</summary>
    internal int ReinstallCount { get; private set; }
    /// <summary>Total times <see cref="ProgramWrap.WhenArchetype"/> filters were refreshed to clear stale cached layout answers.</summary>
    internal int ArchetypeRefreshCount => _archetypes.RefreshCount;

    /// <summary>The tick thread, every step: puts the stages in, and has them look again at what they passed over.</summary>
    internal void Tick()
    {
        var now = Now;
        EnsureWraps(now);
        _archetypes.Applies(now);
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>): what the ride was like, what is wrong with a leg, and those that are gone.</summary>
    internal void Round()
    {
        var now = Now;
        if (Active) _archetypes.Check(now, VisibleMounts?.Invoke(), _seen ??= SeenByStages);
        UpdateRide(now);
        foreach (var (id, body) in _bodies)
        {
            if (now - Volatile.Read(ref body.LastSeen) > 5) _bodies.TryRemove(new(id, body));
            if (!body.HasSolver) continue;
            // One that is pushed out of another animal, or stands with a leg over an edge, has a leg out of place for a moment. That mends itself.
            if (!_warned && body.Astray > StaysWrong)
            {
                _warned = true;
                log?.Warn($"A horse's legs are drawn wrong on this screen: {id.Value} has had a hoof up to {body.Strayed:0.00} m away from where it belongs, and turned by up to {body.Turned:0} degrees, for more than {StaysWrong} s (look 0x{body.Worst:x8}). Please report this with this log.");
            }
            if (!_judged && body.Felt >= Judged)
            {
                _judged = true;
                log?.Info($"A horse's hooves on this screen, in {body.Felt} frames: at most {body.Strayed:0.00} m aside and {body.Turned:0} degrees off (look 0x{body.Worst:x8}); a leg was out of place in {body.Wrong} of them, for {body.Longest:0.0} s at a time at most.");
            }
            if (_said || body.Drawings < 200) continue;
            _said = true;
            if (body.Felt > body.Drawings / 2) log?.Info("Horses stand on their own feet on this screen.");
            else log?.Warn($"Horses follow the ground softly, but without their hooves: those could be read in {body.Felt} of {body.Drawings} frames.");
            if (body.Told is { } told) log?.Info($"The first horse's joints here, by slot (right, up, ahead of its middle in meters, and where their own up points; 4 to 7 the hooves, 18 to 21 where the clip has them): {told}");
        }
    }

    private bool SeenByStages(EntityId id, double now)
    {
        if (_skipped.ContainsKey(id)) return true;
        if (!_bodies.TryGetValue(id, out var body)) return false;
        if (now - Volatile.Read(ref body.LastSeen) > 0.5) return false;
        var lastDrawn = Volatile.Read(ref body.LastDrawn);
        return double.IsNaN(lastDrawn) ? now - Volatile.Read(ref body.FirstSeen) <= 0.25 : now - lastDrawn <= 0.5;
    }

    private void UpdateRide(double now)
    {
        if (RiddenMount is null) return;
        if (RiddenMount() is not { } riding)
        {
            FlushRide();
            return;
        }
        var mount = MountOf?.Invoke(riding.Mount);
        var tracked = _bodies.TryGetValue(riding.Mount, out var body);
        if (mount is null && !tracked)
        {
            FlushRide();
            return;
        }
        if (_ride is not null && _ride.Mount != riding.Mount) FlushRide();
        if (_ride is null)
        {
            var key = mount?.Key ?? (body is { Known: true } ? body.Mount.Key : "mount");
            var startRider = tracked ? riding.Frames : 0;
            _ride = new ActiveRide(riding.Mount, key, now, startRider, ReinstallCount);
            if (tracked && body is not null)
            {
                _ride.AttachedBody = body;
                _ride.AttachedStats = body.BeginRideStats();
            }
        }
        else
        {
            if (mount is not null) _ride.MountKey = mount.Key;
            else if (body is { Known: true }) _ride.MountKey = body.Mount.Key;
            if (tracked && body is not null && !ReferenceEquals(body, _ride.AttachedBody))
            {
                MergeAttached(_ride);
                _ride.AttachedBody = body;
                _ride.AttachedStats = Volatile.Read(ref body.FirstSeen) >= _ride.StartedAt ? body.CurrentRideStats : body.BeginRideStats();
            }
        }
        _ride.RiderFramesLast = Math.Max(_ride.RiderFramesLast, riding.Frames);
        if (Active) _ride.WasActive = true;
    }

    private static void MergeAttached(ActiveRide ride)
    {
        if (ride.AttachedStats is not { } stats) return;
        ride.PriorBodyFrames += stats.TotalFrames;
        ride.PriorGroundFrames += stats.GroundFrames;
        ride.PriorPreviewFrames += stats.PreviewFrames;
        ride.PriorPeakPitchRate = Math.Max(ride.PriorPeakPitchRate, stats.PeakPitchRateDegS);
        ride.PriorPeakRollRate = Math.Max(ride.PriorPeakRollRate, stats.PeakRollRateDegS);
        ride.PriorFootSamples += stats.FootSamples;
        ride.PriorMaxFootGap = Math.Max(ride.PriorMaxFootGap, stats.MaxFootGapM);
        ride.AttachedBody = null;
        ride.AttachedStats = null;
    }

    /// <summary>Writes the plain end-of-ride diagnostic line if a mount ride was in progress. In the round of this screen, or for whoever ends it (<see cref="ScreenRound.Leaves"/>).</summary>
    internal void FlushRide()
    {
        if (_ride is not { } ride) return;
        _ride = null;
        MergeAttached(ride);
        var riderFrames = Math.Max(0, ride.RiderFramesLast - ride.RiderFramesStart);
        var bodyFrames = ride.PriorBodyFrames;
        if (Math.Max(riderFrames, bodyFrames) < 10) return;
        var on = ride.WasActive && bodyFrames > 0;
        var reinstalled = Math.Max(0, ReinstallCount - ride.StartReinstalls);
        var status = on ? (reinstalled > 0 ? $"on (reinstalled {reinstalled})" : "on") : "off";
        var lookAheadPct = ride.PriorGroundFrames > 0 ? (int)Math.Round(100.0 * ride.PriorPreviewFrames / ride.PriorGroundFrames) : 0;
        var withoutUs = Math.Max(0, riderFrames - bodyFrames);
        var feet = ride.PriorFootSamples == 0 ? "unknown (no contacts read)" :
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{ride.PriorMaxFootGap:0.00} m above estimated terrain ({ride.PriorFootSamples} contacts, including props)");
        log?.Info(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"Ride summary ({ride.MountKey}): suspension {status}; look-ahead {lookAheadPct}% ({ride.PriorPreviewFrames}/{ride.PriorGroundFrames} frames); drawn without us {withoutUs} frames; fastest tilt {ride.PriorPeakPitchRate:0.0} deg/s forward, {ride.PriorPeakRollRate:0.0} deg/s sideways; max foot off ground {feet}."));
    }

    private void EnsureWraps(double now)
    {
        if (!Capabilities.Is(WrapCapability)) return;
        for (var i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (slot.Wrap is not null || now < slot.RetryAt) continue;
            // The graphs stage comes last on first boot: wait until primary render_transform is installed.
            if (slot.Program == Graphs && _slots[0].Wrap is null) continue;
            Install(slot, now);
        }
    }

    private void Install(WrapSlot slot, double now)
    {
        slot.RetryAt = now + TriesAgain;
        try
        {
            if (Systems.Wrap(slot.Program, new WrapOptions { World = WrapWorld }) is not { Ok: true, Wrap: { } wrap }) return;      // in the main menu there is no world yet
            slot.Wrap = wrap;
            slot.InstalledAt = now;
            wrap.Disabled += e => StageDisabled(slot, wrap, e);
            if (slot.Program == Graphs)
            {
                // Filter only by animation graph input so solverless mounts and the pegasus are seen too; See checks Has(Mark) before reading.
                _archetypes.Register(wrap, RiderLeans.Input);
                wrap.When(_ => ReferenceEquals(slot.Wrap, wrap)).BeforeEach((ref EntityView e) => See(ref e));
            }
            else if (slot.Program == Slots)
            {
                _archetypes.Register(wrap, Mark);
                wrap.When(_ => ReferenceEquals(slot.Wrap, wrap) && !_bodies.IsEmpty).AfterEach((ref EntityView e) => Feel(ref e));
            }
            else
            {
                _archetypes.Register(wrap, Drawn);
                wrap.When(_ => ReferenceEquals(slot.Wrap, wrap) && !_bodies.IsEmpty).AfterEach((ref EntityView e) => Draw(ref e));
            }
            if (slot.HadDisable)
            {
                ReinstallCount++;
                log?.Info($"Horse suspension stage {slot.Program} is back in.");
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            // The wrap can exist before filter or handler registration fails.
            if (slot.Wrap is { } partial) Release(slot, partial);
            RecordDisable(slot, null, e.Message);
        }
    }

    private void StageDisabled(WrapSlot slot, ProgramWrap wrap, WrapDisabledEvent e)
    {
        if (!ReferenceEquals(slot.Wrap, wrap)) return;
        Release(slot, wrap);
        RecordDisable(slot, e.Stage.ToString(), e.Reason);
    }

    private void Release(WrapSlot slot, ProgramWrap wrap)
    {
        slot.Wrap = null;
        _archetypes.Unregister(wrap);
        try { wrap.Dispose(); }
        catch (Exception ex) when (ex is KilnUnavailableException or InvalidOperationException or ObjectDisposedException) { }
    }

    private void RecordDisable(WrapSlot slot, string? stage, string reason)
    {
        var now = Now;
        DisabledCount++;
        slot.HadDisable = true;
        slot.LastReason = reason;
        if (now - slot.RapidWindowStart >= RapidWindowSeconds)
        {
            slot.RapidWindowStart = now;
            slot.RapidDisables = 0;
        }
        slot.RapidDisables++;
        var where = stage is null ? slot.Program : $"{slot.Program}, {stage}";
        if (slot.RapidDisables >= MaxRapidDisables)
        {
            slot.RetryAt = now + RapidWindowSeconds;
            log?.Warn($"Horses go over hills and steps less softly here: {where}: {reason} (retrying in one minute).");
            return;
        }
        var delay = RetryBackoff[Math.Min(slot.RapidDisables - 1, RetryBackoff.Length - 1)];
        slot.RetryAt = now + delay;
        log?.Warn($"Horse suspension stage {where} was taken out: {reason}; putting it back in.");
    }

    private void Faulted(string stage, EntityId entity, Exception ex)
    {
        _bodies.TryRemove(entity, out _);
        if (_skipped.Count < 1024 && _skipped.TryAdd(entity, 1))
            log?.Warn($"Horse suspension skipped {entity} in {stage}: {ex.GetType().Name}: {ex.Message}");
    }

    /// <summary>Whether that is a horse of ours that this screen draws.</summary>
    internal bool Has(EntityId horse) => _bodies.ContainsKey(horse);
    internal bool HasAny => !_bodies.IsEmpty;

    private bool DrawDisabled => _slots[0].HadDisable && _slots[0].Wrap is null;

    /// <summary>Where the server has a horse, seen from where this screen draws it; null when that is the same.</summary>
    internal AttachmentOffset? Undone(EntityId horse) => !DrawDisabled && _bodies.TryGetValue(horse, out var body) ? body.Undone() : null;

    // These run on the game's own threads, one creature at a time, in this order within a frame: Draw, See, Feel.
    private void See(ref EntityView e)
    {
        if (_skipped.ContainsKey(e.Entity)) return;
        try
        {
            if (!e.Has(RiderLeans.Input)) return;
            var solverId = e.Has(Mark) ? e.Read<uint>(Mark) : 0u;
            var state = e.Read<GraphState>(RiderLeans.Input).State;
            if (!ProcessSee(e.Entity, solverId, state, Now, out var slope)) return;
            if (_bodies.TryGetValue(e.Entity, out var body))
            {
                body.Stepping = !body.Flies && (!body.Carried || state == HorseClips.IdOf(Legs.Leap) || state == HorseClips.IdOf(Legs.Hop))
                    && HorseTurns.Hops(e.Read<GraphNumbers>(RiderLeans.Input));
                // In steady flight all 16 graph input slots may carry flight and hind-leg inputs;
                // once any takeoff slope fade has reached 0, leave GraphNumbers untouched.
                if (body.Flies && slope == 0 && e.Read<GraphNumbers>(RiderLeans.Input).Get(Slope) is null or 0f) return;
            }
            // On a wall it is the server that says how the rock leans.
            if (Clings.Shows(state)) return;
            // Unmarked: this screen's own. The server knows no such number, and what it sends is written over this again.
            e.WriteUnmarked<GraphNumbers>(RiderLeans.Input).Set(Slope, slope);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Faulted("See", e.Entity, ex);
        }
    }

    private void Draw(ref EntityView e)
    {
        if (_skipped.ContainsKey(e.Entity) || !_bodies.ContainsKey(e.Entity)) return;
        try
        {
            if (!e.Has(Drawn)) return;
            ref readonly var place = ref e.Read<Stance>(Drawn);
            if (!(Math.Abs(place.Turn.LengthSquared() - 1) < 0.01f)) return;
            if (ProcessDraw(e.Entity, place, Now) is { } drawn && (drawn.Y != place.Y || drawn.Turn != place.Turn))
                // Unmarked: it is this screen's own, neither saved nor sent.
                e.WriteUnmarked<Stance>(Drawn) = drawn;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Faulted("Draw", e.Entity, ex);
        }
    }

    private void Feel(ref EntityView e)
    {
        if (_skipped.ContainsKey(e.Entity) || !_bodies.TryGetValue(e.Entity, out var body) || !body.HasSolver) return;
        try
        {
            if (!e.Has(Drawn) || !e.Has(Joints)) return;
            body.Feel(e.Read<Stance>(Drawn), e.Read<Slotted>(Joints));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Faulted("Feel", e.Entity, ex);
        }
    }

    /// <summary>Testable See stage: admits solver mounts and positively identified solverless mounts (including grounded flyers, which hand off to flight in Draw), excluding unknowns and evicting stale identities.</summary>
    internal bool ProcessSee(EntityId entity, uint solverId, uint state, double now, out float slope)
    {
        slope = 0;
        var owner = Mounts.OfSolver(solverId);
        var identified = MountOf?.Invoke(entity) ?? owner;
        if (identified is null || (solverId == 0 ? identified.Footing.Solver != 0
            : owner is null || !identified.Footing.MatchesSolver(solverId)))
        {
            if (_bodies.ContainsKey(entity)) _bodies.TryRemove(entity, out _);
            return false;
        }
        var body = _bodies.GetOrAdd(entity, static (_, at) => new Body { FirstSeen = at, LastSeen = at }, now);
        Volatile.Write(ref body.LastSeen, now);
        if (!body.Known || !ReferenceEquals(body.Mount, identified)) body.Is(identified);
        (body.Shows, body.Carried, body.Flies) = (state, InTheAir(state) || body.CarriedIn(state), body.FliesIn(state));
        slope = body.Slope;
        return true;
    }

    /// <summary>Testable Draw stage: returns the drawn transform for tracked bodies, null for untracked ones.</summary>
    internal Stance? ProcessDraw(EntityId entity, in Stance place, double now) =>
        _bodies.TryGetValue(entity, out var body) ? body.Draw(place, now, GroundAt, HasRider?.Invoke(entity) == false ? entity : null, body.Support(entity, PlannedFeet)) : null;

    /// <summary>Testable Feel stage: feeds solver hoof slots ONLY for mounts that actually have a foot solver.</summary>
    internal void ProcessFeel(EntityId entity, in Stance drawn, in Slotted slots)
    {
        if (_bodies.TryGetValue(entity, out var body) && body.HasSolver) body.Feel(drawn, slots);
    }

    /// <summary>While a horse jumps, falls or swims the solver is off (feet.off in its animation block).</summary>
    internal static bool InTheAir(uint state) => state == HorseClips.IdOf(Legs.Hop) || state == HorseClips.IdOf(Legs.Leap) || state == HorseClips.IdOf(Legs.Fall) || HorseClips.Afloat(state);

    /// <summary>Whether that is a look of a flight, of any animal that flies, from the take-off to the touch-down.</summary>
    internal static bool InFlight(uint state) => FlightLooks.Contains(state);
    /// <summary>The states of all animals that fly, for a creature of which nobody knows which it is.</summary>
    private static readonly HashSet<uint> FlightLooks = [.. Mounts.All.SelectMany(mount => mount.Air?.Looks.Ids ?? [])];
}

/// <summary>
/// Workaround for Kiln 33.42/33.43 caching <see cref="ProgramWrap.WhenArchetype"/> per layout address for the whole session:
/// a reused address can hold a stale "no" when a mount returns. Re-applies <c>WhenArchetype</c> (lock-free single write, safe on a running wrap)
/// when a visible mount comes or goes, or once a second while a visible mount has not been seen by the stages; never every frame.
/// Whether it is due is found out in the round of the screen (<see cref="Check"/>); the wraps themselves are the tick thread's.
/// </summary>
internal sealed class ArchetypeWatch
{
    internal const double RetrySeconds = 1.0;
    private readonly List<(ProgramWrap Wrap, string[] Has)> _filters = [];
    private volatile bool _any, _due;
    private double _lastRefresh = double.NegativeInfinity;
    // The round's.
    private HashSet<EntityId> _known = [], _now = [];

    internal int RefreshCount { get; private set; }

    internal void Register(ProgramWrap wrap, params string[] has)
    {
        wrap.WhenArchetype(has);
        _filters.Add((wrap, has));
        _any = true;
    }

    internal void Unregister(ProgramWrap wrap)
    {
        for (var i = _filters.Count - 1; i >= 0; i--)
            if (ReferenceEquals(_filters[i].Wrap, wrap)) _filters.RemoveAt(i);
        _any = _filters.Count > 0;
    }

    /// <summary>In the round of the screen.</summary>
    /// <param name="seen">Whether the stages have seen it, at this time.</param>
    internal void Check(double now, IEnumerable<EntityId>? visible, Func<EntityId, double, bool> seen)
    {
        if (!_any || visible is null) return;
        var current = _now;
        current.Clear();
        var unseen = false;
        foreach (var id in visible)
        {
            current.Add(id);
            if (!seen(id, now)) unseen = true;
        }
        var changed = current.Count != _known.Count;
        if (!changed)
            foreach (var id in current)
                if (!_known.Contains(id)) { changed = true; break; }
        (_known, _now) = (current, _known);
        if (changed || unseen && now - Volatile.Read(ref _lastRefresh) >= RetrySeconds) _due = true;
    }

    /// <summary>The tick thread, every step.</summary>
    internal void Applies(double now)
    {
        if (!_due) return;
        _due = false;
        Refresh(now);
    }

    private void Refresh(double now)
    {
        Volatile.Write(ref _lastRefresh, now);
        if (_filters.Count == 0) return;
        RefreshCount++;
        foreach (var (wrap, has) in _filters)
            wrap.WhenArchetype(has);
    }
}
