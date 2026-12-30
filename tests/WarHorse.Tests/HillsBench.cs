// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Kiln;

namespace WarHorse.Tests;

/// <summary>
/// Offline riding bench for "Riding over hills, bumps and crests": runs the real <see cref="Handling"/>, <see cref="HorseWind"/>,
/// <see cref="GaitMeter"/>, <see cref="JumpWatch"/>, <see cref="HorseLegs"/>, an explicit model of how Enshrouded's server moves a
/// grounded body, and the real client <see cref="BodySprings"/> / seat / camera projection over synthetic and real Kindlewastes profiles.
/// The dune height cuts are measured. The mover is a model, not the game executable.
/// </summary>
internal static class HillsBench
{
    internal const double Frame = 1 / 60.0;

    /// <summary>One gait input the rider holds on the bench.</summary>
    internal enum BenchGait { Walk, Trot, Canter, Gallop }

    /// <summary>Foot (Ahead, Aside) positions in metres at mid-stance, derived from mounts/*.json and models/*footfalls.json.</summary>
    internal sealed record BenchAnimal(string Key, Mount Mount, (double Ahead, double Aside)[] Feet, double ServerLongitudinal)
    {
        internal AttachmentOffset Seat => Mount.Times.Seat;
        internal CameraProfile Camera => SaddlePolicy.Steady(BodyFraming.Orbit(default, Mount.CameraBounds, 1f, viewAngleDegrees: 55));
        /// <summary>True when this mount has a foot solver component.</summary>
        internal bool HasSolver => Mount.Footing.Solver != 0;
    }

    /// <summary>Four representative animals named in BRIEF.md.</summary>
    internal static IReadOnlyList<BenchAnimal> Animals() =>
    [
        Make("horse", [(0.75, -0.21), (0.75, 0.21), (-0.70, -0.25), (-0.70, 0.25)]),
        Make("leopard", [(0.88, -0.10), (0.88, 0.10), (-1.06, -0.10), (-1.06, 0.10)]),
        Make("scorpion", [(1.91, -1.53), (1.91, 1.53), (0.20, -1.71), (0.20, 1.71), (-1.05, -1.85), (-1.05, 1.85), (-2.50, -1.59), (-2.50, 1.59)]),
        Make("turtle", [(1.15, -0.74), (1.15, 0.74), (-0.96, -0.82), (-0.96, 0.82)]),
    ];

    private static BenchAnimal Make(string key, (double Ahead, double Aside)[] feet)
    {
        var mount = Mounts.Find(key) ?? throw new InvalidOperationException($"mount '{key}' not found");
        return new(key, mount, feet, mount.Footing.ServerAlong);
    }

    /// <summary>A 1D longitudinal ground profile y(z) in metres, with measurement window [MeasureFrom, MeasureTo].</summary>
    internal sealed class BenchProfile
    {
        internal string Name { get; }
        internal string Description { get; }
        internal double Length { get; }
        internal double MeasureFrom { get; }
        internal double MeasureTo { get; }
        internal double LeadInSeconds { get; }
        internal Func<double, double> HeightAt { get; }

        internal BenchProfile(string name, string description, double length, double measureFrom, double measureTo, Func<double, double> heightAt, double leadInSeconds = 0)
        {
            (Name, Description, Length, MeasureFrom, MeasureTo, HeightAt, LeadInSeconds) =
                (name, description, length, measureFrom, measureTo, heightAt, leadInSeconds);
        }

        internal double SlopeAt(double z) => Math.Atan((HeightAt(z + 0.05) - HeightAt(z - 0.05)) / 0.1);
    }

    /// <summary>
    /// Server-side Enshrouded body mover parameters.
    /// Provenance:
    /// - MaxStepHeightVoxels (0.85 m), MaxStepHeightProps (0.55 m), ColliderRadius (0.4975 m): blocks/*creatures.json + Kiln docs/re/flight-body.md.
    /// - Gravity (25 m/s^2), TerminalFall (20 m/s), JumpVy (9.6..10 m/s, jump horizontal cap 5.18 m/s before HorseReins override): Kiln docs/re/flight-body.md + FakeWorld.Obey.
    /// - GroundSnapDown (0.85 m): Kiln docs/re/players.md:338 (grounded body snaps onto ground ray within maxStepHeightVoxels).
    /// - SlopeAlignRate (17/s): SpringsTests.cs:29, model assumption.
    /// - SlopeSpeedRule / CrestLaunchDrop: model assumptions (Kiln docs/re/flight-body.md notes 0xe8a70 mixes in above 0 deg and dominates from 35 deg).
    /// </summary>
    internal sealed record ServerMoverConfig
    {
        internal double MaxStepHeightVoxels { get; init; } = 0.85;
        internal double ColliderRadius { get; init; } = 0.4975;
        internal double Gravity { get; init; } = 25.0;
        internal double TerminalFall { get; init; } = 20.0;
        internal double JumpSpeedUp { get; init; } = 10.0;
        internal double SlopeAlignRate { get; init; } = 17.0;
        /// <summary>Ground ray reach below feet while grounded (m). Beyond this drop in one step the body enters Falling.</summary>
        internal double GroundSnapDown { get; init; } = 0.85;
        /// <summary>Vertical velocity threshold (m/s) on a convex crest drop where the body detaches into Falling instead of snapping down; model assumption.</summary>
        internal double CrestDetachVy { get; init; } = 2.2;
        /// <summary>Client render cadence per server update (1 = 60 Hz server, 2 = 30 Hz server replication).</summary>
        internal int ServerEveryFrames { get; init; } = 1;
        /// <summary>When true and <see cref="ServerEveryFrames"/> > 1, client receives linearly interpolated RenderTransform between snapshots rather than repeated snapshots.</summary>
        internal bool InterpolateReplication { get; init; }
        /// <summary>Optional Z coordinate (m) where a single server replication stall/catch-up gap occurs.</summary>
        internal double? GapAtZ { get; init; }
        /// <summary>Duration (s) of the catch-up stall at <see cref="GapAtZ"/> (default 0.10 s = 100 ms).</summary>
        internal double GapDurationSeconds { get; init; } = 0.10;
        /// <summary>When false, simulates client world cells unavailable (fallback path).</summary>
        internal bool ClientCellsAvailable { get; init; } = true;
        /// <summary>When true, server projects ordered speed along the slope surface (3D path speed = order.Speed, horizontal = order.Speed * cos(slope)).</summary>
        internal bool ProjectVelocityOnSlope { get; init; } = true;
    }

    internal readonly record struct BenchSample(
        double Time,
        double Z,
        double Speed2D,
        double Speed3D,
        double Pace,
        double WindShare,
        double ServerY,
        double DrawnY,
        double BodyVy,
        double BodyAy,
        double SeatY,
        double SeatVy,
        double SeatAy,
        double TiltDeg,
        double TiltRateDegS,
        double TiltAccelDegS2,
        double CamY,
        double CamSwingM,
        double CamAy,
        double MaxHoofOffM,
        double MaxHoofClipM,
        bool Airborne,
        bool FellEvent,
        bool LandedEvent,
        bool SpheroidBlocked,
        int ServerQueries,
        int ClientQueries);

    internal sealed record BenchSummary(
        string Profile,
        string Animal,
        BenchGait Gait,
        string ActualGait,
        double AvgSpeed,
        double MinSpeed,
        double MaxSpeed,
        double WindUsed,
        double PeakBodyAy,
        double PeakSeatAy,
        double P95SeatAy,
        double RmsSeatAy,
        double PeakTiltDeg,
        double PeakTiltRate,
        double PeakTiltAccel,
        double PeakCamSwingM,
        double PeakCamAy,
        double P95CamAy,
        double MaxHoofOffM,
        double HoofOffPct,
        double MaxHoofClipM,
        double HoofClipPct,
        int FellEvents,
        int LandedEvents,
        bool StoppedDead,
        double DistanceCovered,
        double ServerQueriesPerStep,
        double ClientQueriesPerStep);

    /// <summary>Shows requested gait and actual aliased gait when a mount lacks a gait (e.g. scorpion Trot->Walk, turtle Gallop->Trot).</summary>
    internal static string GaitLabel(Mount mount, BenchGait requested)
    {
        var hg = requested switch
        {
            BenchGait.Walk => HorseGait.Walk,
            BenchGait.Trot => HorseGait.Trot,
            BenchGait.Canter => HorseGait.Canter,
            _ => HorseGait.Gallop,
        };
        var actual = mount.Gaits.InsteadOf(hg);
        return actual == hg ? requested.ToString() : $"{requested}->{actual}";
    }

    private static double Percentile(List<double> sortedAbs, double p)
    {
        if (sortedAbs.Count == 0) return 0;
        var idx = Math.Clamp((int)Math.Ceiling(p * sortedAbs.Count) - 1, 0, sortedAbs.Count - 1);
        return sortedAbs[idx];
    }

    // -------------------------------------------------------------------------------------------------------- profiles

    internal static IReadOnlyList<BenchProfile> AllProfiles()
    {
        List<BenchProfile> list =
        [
            new("level", "flat ground (frozen baseline)", 85, 20, 80, _ => 0),
            SlopeProfile("up-10", 10),
            SlopeProfile("up-20", 20),
            SlopeProfile("up-30", 30),
            new("up-20-stand", "set off from stand on +20 deg slope", 45, 0, 38, z => Math.Max(0, z) * Math.Tan(20 * Math.PI / 180)),
            SlopeProfile("down-10", -10),
            SlopeProfile("down-20", -20),
            SlopeProfile("down-30", -30),
            SlopeProfile("down-38", -38),
            DownThenUpProfile(),
            HumpProfile("hump-1m", 1.0, 8.0),
            HumpProfile("hump-2m", 2.0, 14.0),
            HumpProfile("hump-4m", 4.0, 20.0),
            SharpCrestProfile(),
            ShortBumpsProfile(),
            StepProfile("step-0.5m", 0.5),
            StepProfile("step-1.0m", 1.0),
        ];
        list.AddRange(LoadKindlewastesCuts());
        return list;
    }

    private static BenchProfile SlopeProfile(string name, double degrees)
    {
        var m = Math.Tan(degrees * Math.PI / 180);
        // 20 m flat lead-in, 4 m C1 ramp into constant slope, 45 m constant slope, 4 m C1 exit, 25 m flat run-out.
        const double z0 = 20, ramp = 4, run = 45;
        var yRampEnd = 0.5 * m * ramp;
        var ySlopeEnd = yRampEnd + m * run;
        var yFlatEnd = ySlopeEnd + 0.5 * m * ramp;
        return new(name, $"{degrees:+0;-0} deg steady slope with 20 m lead-in and 25 m run-out", z0 + ramp + run + ramp + 25, z0 + ramp + 4, z0 + ramp + run - 2, z =>
        {
            if (z <= z0) return 0;
            if (z < z0 + ramp) { var u = z - z0; return 0.5 * m * u * u / ramp; }
            if (z <= z0 + ramp + run) return yRampEnd + m * (z - (z0 + ramp));
            if (z < z0 + ramp + run + ramp) { var u = z - (z0 + ramp + run); return ySlopeEnd + m * u - 0.5 * m * u * u / ramp; }
            return yFlatEnd;
        });
    }

    private static BenchProfile DownThenUpProfile()
    {
        var mDown = Math.Tan(-20 * Math.PI / 180);
        var mUp = Math.Tan(15 * Math.PI / 180);
        // 20 m flat -> 4 m ramp -> 32 m -20 deg down -> 4 m trough -> 8 m flat -> 4 m ramp -> 28 m +15 deg up
        const double z0 = 20, r = 4, dRun = 32, flat = 8, uRun = 28;
        var y1 = 0.5 * mDown * r;
        var y2 = y1 + mDown * dRun;
        var y3 = y2 + 0.5 * mDown * r;
        var zUp0 = z0 + r + dRun + r + flat;
        var y4 = y3 + 0.5 * mUp * r;
        var y5 = y4 + mUp * uRun;
        return new("down-20-dune", "-20 deg dune down into +15 deg next dune (momentum carry)", zUp0 + r + uRun + 10, z0 + r, zUp0 + r + uRun, z =>
        {
            if (z <= z0) return 0;
            if (z < z0 + r) { var u = z - z0; return 0.5 * mDown * u * u / r; }
            if (z <= z0 + r + dRun) return y1 + mDown * (z - (z0 + r));
            if (z < z0 + r + dRun + r) { var u = z - (z0 + r + dRun); return y2 + mDown * u - 0.5 * mDown * u * u / r; }
            if (z <= zUp0) return y3;
            if (z < zUp0 + r) { var u = z - zUp0; return y3 + 0.5 * mUp * u * u / r; }
            if (z <= zUp0 + r + uRun) return y4 + mUp * (z - (zUp0 + r));
            return y5;
        });
    }

    private static BenchProfile HumpProfile(string name, double height, double length)
    {
        const double z0 = 20;
        return new(name, $"{height:0.0} m raised-cosine hump over {length:0} m", z0 + length + 22, z0 - 2, z0 + length + 8, z =>
            z > z0 && z < z0 + length ? 0.5 * height * (1 - Math.Cos(2 * Math.PI * (z - z0) / length)) : 0);
    }

    private static BenchProfile SharpCrestProfile()
    {
        // 20 m flat -> 2 m transition -> 10 m +22 deg -> 2.0 m tight parabolic peak (slope flips +22 -> -22 in 2 m!) -> 10 m -22 deg -> 2 m exit -> 24 m flat.
        var m = Math.Tan(22 * Math.PI / 180);
        const double z0 = 20, tr = 2, leg = 10, crown = 2.0;
        var y1 = 0.5 * m * tr;
        var y2 = y1 + m * leg;
        var zCrown0 = z0 + tr + leg;
        var zCrown1 = zCrown0 + crown;
        var zDownEnd = zCrown1 + leg;
        return new("sharp-crest", "+22 deg into -22 deg over 2 m crown", zDownEnd + tr + 24, z0, zDownEnd + tr + 6, z =>
        {
            if (z <= z0) return 0;
            if (z < z0 + tr) { var u = z - z0; return 0.5 * m * u * u / tr; }
            if (z <= zCrown0) return y1 + m * (z - (z0 + tr));
            if (z < zCrown1) { var u = z - zCrown0; return y2 + m * u - m * u * u / crown; }
            if (z <= zDownEnd) return y2 - m * (z - zCrown1);
            if (z < zDownEnd + tr) { var u = z - zDownEnd; return y1 - m * u + 0.5 * m * u * u / tr; }
            return 0;
        });
    }

    private static BenchProfile ShortBumpsProfile()
    {
        // Row of short bumps 0.30 to 0.80 m high every 2.2 to 5.0 m.
        (double Start, double Len, double High)[] bumps =
        [
            (22.0, 2.4, 0.32),
            (26.2, 3.2, 0.50),
            (31.5, 4.6, 0.78),
            (38.2, 2.2, 0.36),
            (42.5, 3.8, 0.62),
            (48.5, 2.6, 0.42),
            (53.0, 5.0, 0.75),
            (60.5, 3.0, 0.48),
        ];
        return new("bumps-short", "row of 0.32-0.78 m bumps every 2.2-5.0 m", 82, 20, 68, z =>
        {
            double h = 0;
            foreach (var (s, len, high) in bumps)
                if (z > s && z < s + len) h += 0.5 * high * (1 - Math.Cos(2 * Math.PI * (z - s) / len));
            return h;
        });
    }

    private static BenchProfile StepProfile(string name, double height)
    {
        const double zStep = 24.0, bevel = 0.06;
        return new(name, $"{height:0.0} m step up at z=24 m", 52, 20, 44, z =>
            z <= zStep ? 0 : z >= zStep + bevel ? height : height * (z - zStep) / bevel);
    }

    /// <summary>Real Kindlewastes dune cuts recorded from Enshrouded server (Lab 1), stored in tests/WarHorse.Tests/hills/kindlewastes.json.</summary>
    internal static IReadOnlyList<BenchProfile> LoadKindlewastesCuts()
    {
        var path = Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "hills", "kindlewastes.json");
        if (!File.Exists(path)) return [];
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        List<BenchProfile> cuts = [];
        foreach (var el in doc.RootElement.GetProperty("cuts").EnumerateArray())
        {
            var name = el.GetProperty("name").GetString()!;
            var desc = el.GetProperty("description").GetString() ?? name;
            var step = el.GetProperty("step").GetDouble();
            var raw = el.GetProperty("heights").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            if (raw.Length < 10) continue;
            var y0 = raw[0];
            var hs = raw.Select(h => h - y0).ToArray();
            var span = (hs.Length - 1) * step;
            const double lead = 20.0;
            cuts.Add(new(name, desc, lead + span + 10, lead, lead + span - 2, z =>
            {
                var u = z - lead;
                if (u <= 0) return 0;
                if (u >= span) return hs[^1];
                var f = u / step;
                var i = Math.Min((int)f, hs.Length - 2);
                return hs[i] + (hs[i + 1] - hs[i]) * (f - i);
            }));
        }
        return cuts;
    }

    // -------------------------------------------------------------------------------------------------------- runner

    internal static (BenchSummary Summary, List<BenchSample> Trace) Run(
        BenchProfile profile,
        BenchAnimal animal,
        BenchGait gait,
        ServerMoverConfig? moverConfig = null,
        double maxSeconds = 25.0)
    {
        var cfg = moverConfig ?? new ServerMoverConfig();
        var mount = animal.Mount;
        var handling = new Handling(mount.Reins, null, mount.Hills);
        var groundSense = new GroundSense();
        var pathAssist = new PathAssist();
        var wind = new HorseWind(mount.Gaits);
        var windRules = new WindRules(true, 25, 12);
        var gaitMeter = new GaitMeter(mount.Gaits);
        var jumpWatch = new JumpWatch();
        var legs = new HorseLegs(mount);
        var body = new HorseSprings.Body();
        body.Is(mount);

        GroundHeightReading? CellAt(WorldPosition p, double down)
        {
            var h = profile.HeightAt(p.Z);
            if (p.Y < h) return new GroundHeightReading(true, null, true, h) { Inside = true };
            if (p.Y - down <= h) return new GroundHeightReading(true, null, true, h);
            return new GroundHeightReading(true, null, false, 0);
        }
        Func<WorldPosition, double, GroundHeightReading?>? clientProbe = cfg.ClientCellsAvailable ? CellAt : null;

        var (stickY, sprint) = gait switch
        {
            BenchGait.Walk => (0.30f, false),
            BenchGait.Trot => (0.60f, false),
            BenchGait.Canter => (1.00f, false),
            _ => (1.00f, true),
        };

        // Server body state
        var z = 0.0;
        var y = profile.HeightAt(0);
        var vy = 0.0;
        var vx = 0.0;
        var airborne = false;
        var toJump = false;
        var serverPitch = profile.SlopeAt(0) * animal.ServerLongitudinal;
        var prevServerZ = z;
        var prevServerY = y;
        var prevServerPitch = serverPitch;
        var snapPrevZ = z;
        var snapPrevY = y;
        var snapPrevPitch = serverPitch;
        var snapCurZ = z;
        var snapCurY = y;
        var snapCurPitch = serverPitch;
        var replicatedZ = z;
        var replicatedY = y;
        var replicatedPitch = serverPitch;
        var replicatedAir = airborne;
        var replicatedMoved = 0.0;
        var gapFramesLeft = 0;
        var gapTriggered = false;

        // Client & derivative tracking
        var seatLocal = animal.Seat.Position;
        var cam = animal.Camera;
        var camRestY = cam.OffsetWorldY; // on level ground (tilt=0), camY = drawnY + camRestY
        double prevDrawnY = y, prevBodyVy = 0;
        double prevSeatY = y + seatLocal.Y, prevSeatVy = 0;
        double prevCamY = y + camRestY, prevCamVy = 0;
        double prevTilt = serverPitch, prevTiltRate = 0;
        var hasPrev = false;

        handling.Take(0, 0, 0);
        List<BenchSample> trace = [];
        var maxSteps = (int)Math.Ceiling(maxSeconds / Frame);
        ulong step = 0;
        var lastBlocked = false;

        for (var i = 0; i < maxSteps && z < profile.Length; i++)
        {
            step++;
            var t = step * Frame;

            // --- Server step ---
            var pos = new WorldPosition(0, y, z);
            var seenGait = gaitMeter.Observe(pos, step, Frame, 0);
            var brakeAccel = 0.75 * mount.Reins.PullAtGallop;
            var terrain = groundSense.Sense(
                pos, yawDegrees: 0, handling.Pace, moving: true, brakeAccel, Frame, mount,
                pathing: true, airborne: airborne, CellAt,
                lastBlocked ? (true, new Vector3(0, 0, -1)) : (false, Vector3.Zero));
            var crestGrace = terrain.CrestGrace && handling.Pace >= mount.Reins.LeapFrom;
            var airMoment = pathAssist.Observe(jumpWatch.Observe(y, Frame, toJump, airborne, crestGrace), y, Frame);
            var keys = new PlayerInputSample(
                PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
                PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump,
                step, step, new Vector2(0, stickY), Vector3.UnitZ,
                sprint ? PlayerInputButtons.Sprint : 0, 0, 0);

            var pathCap = PathAssist.BrakingCap(terrain, handling.Pace, brakeAccel, riderJumped: false, enabled: true);
            var order = handling.Step(new HandlingStep(
                Frame, keys, RiderStance.None, gaitMeter.Speed, 0, jumpWatch.Airborne,
                Busy: false, Halt: false, Winded: wind.Spent, Slope: terrain.Slope, PathCap: pathCap));
            order = pathAssist.Apply(order, terrain, handling.Pace, reinInput: 0, riderJumped: false, jumpWatch.Airborne, Frame, mount, enabled: true);
            wind.Carry(Frame, handling.Pace, windRules, handling.UphillStrain);
            legs.Step(new LegsStep(Frame, handling.Pace, handling.Turn, airMoment, jumpWatch.Airborne, handling.HardStop));
            toJump = order.Jump;

            var serverQueries = terrain.Queries;

            // --- Enshrouded server body integration (MovementCollider + DynamicLocomotion + SlopeAlignment) ---
            var blocked = false;
            var prevZ = z;
            var prevY = y;
            var localSlope = profile.SlopeAt(z);
            var desiredSpeed = order.Move.Y * order.Speed;

            if (order.Jump && !airborne)
            {
                airborne = true;
                vy = cfg.JumpSpeedUp;
                vx = desiredSpeed;
            }
            else if (airborne)
            {
                if (order.Flies) vx = desiredSpeed;
                vy = Math.Max((order.Rise ?? vy) - cfg.Gravity * Frame, -cfg.TerminalFall);
            }
            else
            {
                // Grounded velocity along slope surface (3D path speed = desiredSpeed -> horizontal = desiredSpeed * cos(slope)).
                // A vertical voxel step (> 54 deg) is lifted by the collider step-up with vy = 0, not launched like a ski-jump ramp.
                var driveSlope = Math.Abs(localSlope) > 0.95 ? 0.0 : localSlope;
                var cos = cfg.ProjectVelocityOnSlope ? Math.Cos(driveSlope) : 1.0;
                vx = desiredSpeed * cos;
                vy = desiredSpeed * Math.Sin(driveSlope);
            }

            var targetZ = z + vx * Frame;
            // Collide-and-slide upright sweep: checks if terrain rises > maxStepHeightVoxels ahead within collider radius
            var sweepMinZ = Math.Min(z, targetZ) - cfg.ColliderRadius;
            var sweepMaxZ = Math.Max(z, targetZ) + cfg.ColliderRadius;
            var sweepBottom = y + cfg.MaxStepHeightVoxels - 0.005;
            if (!airborne && targetZ > z)
            {
                for (var sz = z + 0.05; sz <= sweepMaxZ; sz += 0.05)
                {
                    if (profile.HeightAt(sz) > sweepBottom)
                    {
                        blocked = true;
                        targetZ = Math.Max(z, sz - cfg.ColliderRadius - 0.01);
                        vx = (targetZ - z) / Frame;
                        break;
                    }
                }
            }
            lastBlocked = blocked;
            z = targetZ;

            var slopeNow = profile.SlopeAt(z);
            var gNow = profile.HeightAt(z);
            var nextY = y + vy * Frame;
            if (airborne)
            {
                if (nextY <= gNow)
                {
                    y = gNow;
                    vy = 0;
                    airborne = false;
                }
                else y = nextY;
            }
            else
            {
                // Ground ray at center z: snaps within GroundSnapDown unless upward crest velocity launches it off.
                // A collider step-up (<= maxStepHeightVoxels) lifts position without imparting vertical launch velocity.
                var drop = nextY - gNow;
                if (drop > cfg.GroundSnapDown || (vy > cfg.CrestDetachVy && drop > 0.08))
                {
                    airborne = true;
                    y = nextY;
                }
                else
                {
                    var steppedUp = gNow - y > 0.18;
                    y = gNow;
                    var smoothSlope = Math.Atan((profile.HeightAt(z + 0.5) - profile.HeightAt(z - 0.5)) / 1.0);
                    vy = steppedUp ? 0 : vx * Math.Tan(Math.Clamp(smoothSlope, -0.9, 0.9));
                }
            }
            var targetPitch = (airborne ? 0 : slopeNow) * animal.ServerLongitudinal;
            serverPitch = targetPitch + (serverPitch - targetPitch) * Math.Exp(-cfg.SlopeAlignRate * Frame);

            // Replicate to client every ServerEveryFrames frames (with optional interpolation and optional 100 ms catch-up stall)
            if (cfg.GapAtZ is { } gapZ && !gapTriggered && z >= gapZ)
            {
                gapTriggered = true;
                gapFramesLeft = Math.Max(1, (int)Math.Round(cfg.GapDurationSeconds / Frame));
            }
            if (gapFramesLeft > 0)
            {
                gapFramesLeft--;
                replicatedMoved = 0;
            }
            else if (i % cfg.ServerEveryFrames == 0)
            {
                (snapPrevZ, snapPrevY, snapPrevPitch) = (snapCurZ, snapCurY, snapCurPitch);
                (snapCurZ, snapCurY, snapCurPitch) = (z, y, serverPitch);
                var prevRepZ = replicatedZ;
                if (cfg.InterpolateReplication && cfg.ServerEveryFrames > 1)
                {
                    replicatedZ = snapPrevZ;
                    replicatedY = snapPrevY;
                    replicatedPitch = snapPrevPitch;
                }
                else
                {
                    replicatedZ = z;
                    replicatedY = y;
                    replicatedPitch = serverPitch;
                }
                replicatedMoved = replicatedZ - prevRepZ;
                replicatedAir = airborne;
                (prevServerZ, prevServerY, prevServerPitch) = (z, y, serverPitch);
            }
            else if (cfg.InterpolateReplication && cfg.ServerEveryFrames > 1)
            {
                var frac = (double)(i % cfg.ServerEveryFrames) / cfg.ServerEveryFrames;
                var prevRepZ = replicatedZ;
                replicatedZ = snapPrevZ + (snapCurZ - snapPrevZ) * frac;
                replicatedY = snapPrevY + (snapCurY - snapPrevY) * frac;
                replicatedPitch = snapPrevPitch + (snapCurPitch - snapPrevPitch) * frac;
                replicatedMoved = replicatedZ - prevRepZ;
            }
            else replicatedMoved = 0;

            // --- Client render step (real HorseSprings.Body for all ground mounts + seat + camera) ---
            var carried = replicatedAir || HorseSprings.InTheAir(HorseClips.IdOf(legs.Shows));
            body.Carried = carried;
            body.Stepping = pathAssist.Stepping;
            var stance = new HorseSprings.Stance
            {
                X = 0,
                Y = (long)(replicatedY * HorseSprings.Stance.One),
                Z = (long)(replicatedZ * HorseSprings.Stance.One),
                Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)-replicatedPitch),
            };
            var drawn = body.Draw(stance, t, clientProbe);
            var clientQueries = body.LastQueries;
            var drawnY = drawn.Y / HorseSprings.Stance.One;
            var drawnTilt = new HorseSprings.Lie(drawn.Turn).Along;
            if (animal.HasSolver)
            {
                var slots = new HorseSprings.Slotted { Ready = ulong.MaxValue, X = drawn.X, Y = drawn.Y, Z = drawn.Z };
                for (var f = 0; f < animal.Feet.Length; f++)
                {
                    var (ahead, aside) = animal.Feet[f];
                    var sole = Vector3.Transform(new Vector3((float)aside, 0.05f, (float)ahead), drawn.Turn);
                    var rawErr = carried ? 0 : profile.HeightAt(replicatedZ + ahead) - drawnY - ahead * Math.Tan(drawnTilt);
                    var solved = Math.Clamp(rawErr, -mount.Footing.Sinks, mount.Footing.Folds + 0.12);
                    slots.All[HorseSprings.SoleSlot(f)].At = sole;
                    slots.All[HorseSprings.SoleSlot(f)].Up = Vector3.UnitY;
                    slots.All[HorseSprings.FootSlot(f)].At = sole + new Vector3(0, (float)solved, 0);
                    slots.All[HorseSprings.FootSlot(f)].Up = Vector3.UnitY;
                }
                body.Feel(drawn, slots);
            }

            // Seat & camera world Y (exact pitch transform around body origin: localY*cos + localZ*sin)
            var (sinT, cosT) = Math.SinCos(drawnTilt);
            var seatY = drawnY + seatLocal.Y * cosT + seatLocal.Z * sinT;
            var camY = drawnY + cam.OffsetWorldY + cam.OffsetLocal.Y * cosT + cam.OffsetLocal.Z * sinT;
            var camSwing = camY - (profile.HeightAt(replicatedZ) + camRestY);

            // Hooves off ground (positive = hovering in air beyond leg reach; clip = buried into ground)
            double maxHoofOff = 0, maxHoofClip = 0;
            var solverDownReach = animal.HasSolver ? mount.Footing.Sinks : 0.0;
            var solverUpFold = animal.HasSolver ? mount.Footing.Folds : 0.0;
            for (var f = 0; f < animal.Feet.Length; f++)
            {
                var ahead = animal.Feet[f].Ahead;
                var footWorldY = drawnY + ahead * sinT;
                var footWorldZ = replicatedZ + ahead * cosT;
                var gap = footWorldY - profile.HeightAt(footWorldZ);
                if (gap > solverDownReach) maxHoofOff = Math.Max(maxHoofOff, gap - solverDownReach);
                if (-gap > solverUpFold) maxHoofClip = Math.Max(maxHoofClip, -gap - solverUpFold);
            }

            // Rates of change (first and second derivatives)
            double bodyVy = 0, bodyAy = 0, seatVy = 0, seatAy = 0, camVy = 0, camAy = 0, tiltRate = 0, tiltAccel = 0;
            if (hasPrev)
            {
                bodyVy = (drawnY - prevDrawnY) / Frame;
                bodyAy = (bodyVy - prevBodyVy) / Frame;
                seatVy = (seatY - prevSeatY) / Frame;
                seatAy = (seatVy - prevSeatVy) / Frame;
                camVy = (camY - prevCamY) / Frame;
                camAy = (camVy - prevCamVy) / Frame;
                tiltRate = (drawnTilt - prevTilt) * (180 / Math.PI) / Frame;
                tiltAccel = (tiltRate - prevTiltRate) / Frame;
            }
            (prevDrawnY, prevBodyVy, prevSeatY, prevSeatVy, prevCamY, prevCamVy, prevTilt, prevTiltRate, hasPrev) =
                (drawnY, bodyVy, seatY, seatVy, camY, camVy, drawnTilt, tiltRate, true);

            var speed2D = Math.Abs(z - prevZ) / Frame;
            var speed3D = double.Hypot(z - prevZ, y - prevY) / Frame;

            trace.Add(new BenchSample(
                t, z, speed2D, speed3D, handling.Pace, wind.Share,
                y, drawnY, bodyVy, bodyAy,
                seatY, seatVy, seatAy,
                drawnTilt * 180 / Math.PI, tiltRate, tiltAccel,
                camY, camSwing, camAy,
                maxHoofOff, maxHoofClip,
                airborne, airMoment == JumpWatch.Moment.Fell, airMoment == JumpWatch.Moment.Landed,
                blocked, serverQueries, clientQueries));
        }

        // Aggregate over measurement window [MeasureFrom, MeasureTo] (skipping initial 2 derivative warm-up frames)
        var win = trace.Skip(3).Where(s => s.Z >= profile.MeasureFrom && s.Z <= profile.MeasureTo).ToList();
        if (win.Count == 0) win = trace.Skip(3).ToList();
        var windStart = trace.FirstOrDefault(s => s.Z >= profile.MeasureFrom).WindShare;
        if (windStart == 0) windStart = 1;
        var windEnd = win.Count > 0 ? win[^1].WindShare : windStart;

        var seatAys = win.Select(s => Math.Abs(s.SeatAy)).Order().ToList();
        var camAys = win.Select(s => Math.Abs(s.CamAy)).Order().ToList();

        var summary = new BenchSummary(
            Profile: profile.Name,
            Animal: animal.Key,
            Gait: gait,
            ActualGait: GaitLabel(mount, gait),
            AvgSpeed: win.Average(s => s.Speed3D),
            MinSpeed: win.Min(s => s.Speed3D),
            MaxSpeed: win.Max(s => s.Speed3D),
            WindUsed: Math.Max(0, windStart - windEnd),
            PeakBodyAy: win.Max(s => Math.Abs(s.BodyAy)),
            PeakSeatAy: seatAys[^1],
            P95SeatAy: Percentile(seatAys, 0.95),
            RmsSeatAy: Math.Sqrt(win.Average(s => s.SeatAy * s.SeatAy)),
            PeakTiltDeg: win.Max(s => Math.Abs(s.TiltDeg)),
            PeakTiltRate: win.Max(s => Math.Abs(s.TiltRateDegS)),
            PeakTiltAccel: win.Max(s => Math.Abs(s.TiltAccelDegS2)),
            PeakCamSwingM: win.Max(s => Math.Abs(s.CamSwingM)),
            PeakCamAy: camAys[^1],
            P95CamAy: Percentile(camAys, 0.95),
            MaxHoofOffM: win.Max(s => s.MaxHoofOffM),
            HoofOffPct: 100.0 * win.Count(s => s.MaxHoofOffM > 0.05) / Math.Max(1, win.Count),
            MaxHoofClipM: win.Max(s => s.MaxHoofClipM),
            HoofClipPct: 100.0 * win.Count(s => s.MaxHoofClipM > 0.05) / Math.Max(1, win.Count),
            FellEvents: win.Count(s => s.FellEvent),
            LandedEvents: win.Count(s => s.LandedEvent),
            StoppedDead: trace.Count > 20 && trace[^1].Z < profile.MeasureTo - 2.0 && win.Count(s => s.SpheroidBlocked) > 5,
            DistanceCovered: trace.Count > 0 ? trace[^1].Z : 0,
            ServerQueriesPerStep: win.Average(s => s.ServerQueries),
            ClientQueriesPerStep: win.Average(s => s.ClientQueries));

        return (summary, trace);
    }

    // -------------------------------------------------------------------------------------------------------- 2D auto-pathing & follower bench

    internal sealed record PathScenario(
        string Name,
        string Description,
        double TargetZ,
        bool IsFollower,
        Func<double, double, double> HeightAt);

    internal sealed record PathSummary(
        string Scenario,
        string Animal,
        double AvgSpeed,
        double ImpactSpeed,
        double MaxLateralM,
        double MaxNudgeDeg,
        bool Cleared,
        bool FellOffCliff,
        double StuckSeconds,
        double QueriesPerStep);

    internal static IReadOnlyList<PathScenario> PathScenarios() =>
    [
        new("lump-shoulder", "1.4m boulder clipping right shoulder (x=0.05..1.25, z=24..25.6)", 48, false, (x, z) =>
            x is >= 0.05 and <= 1.25 && z is >= 24.0 and <= 25.6 ? 1.4 : 0),
        new("wall-block", "4m wide impassable wall at z=32", 40, false, (_, z) =>
            z >= 32.0 ? 4.0 : 0),
        new("cliff-edge", "10m vertical cliff drop at z=32", 40, false, (_, z) =>
            z > 32.0 ? -10.0 : 0),
        new("follow-uneven", "straight-line follower surrogate: 1.0m ledge (z=16) + shoulder boulder (z=28) + 20 deg hill", 46, true, (x, z) =>
        {
            var h = z >= 16.0 ? 1.0 : 0.0;
            if (x is >= 0.05 and <= 1.25 && z is >= 28.0 and <= 29.6) h += 1.4;
            if (z > 34.0) h += (z - 34.0) * Math.Tan(20 * Math.PI / 180);
            return h;
        }),
    ];

    internal static PathSummary RunPath(PathScenario sc, BenchAnimal animal, ServerMoverConfig? moverConfig = null, double maxSeconds = 20.0)
    {
        var cfg = moverConfig ?? new ServerMoverConfig();
        var mount = animal.Mount;
        var handling = new Handling(mount.Reins, null, mount.Hills);
        var groundSense = new GroundSense();
        var pathAssist = new PathAssist();
        var gaitMeter = new GaitMeter(mount.Gaits);
        var jumpWatch = new JumpWatch();
        handling.Take(0, 0, 0);

        GroundHeightReading? CellAt(WorldPosition p, double down)
        {
            var h = sc.HeightAt(p.X, p.Z);
            if (p.Y < h) return new GroundHeightReading(true, null, true, h) { Inside = true };
            if (p.Y - down <= h) return new GroundHeightReading(true, null, true, h);
            return new GroundHeightReading(true, null, false, 0);
        }

        double x = 0, z = 0, y = sc.HeightAt(0, 0), vy = 0, vx = 0, vz = 0;
        var airborne = false;
        var toJump = false;
        var maxLat = 0.0;
        var maxNudge = 0.0;
        var impactSpeed = 0.0;
        var stuckSec = 0.0;
        var fellCliff = false;
        var queriesTotal = 0;
        var steps = 0;
        var speedSum = 0.0;
        var maxSteps = (int)Math.Ceiling(maxSeconds / Frame);
        (bool Hit, Vector3 Normal) lastSpheroid = (false, Vector3.Zero);
        var brakeAccel = 0.75 * mount.Reins.PullAtGallop;

        for (var i = 0; i < maxSteps && z < sc.TargetZ; i++)
        {
            steps++;
            var pos = new WorldPosition(x, y, z);
            gaitMeter.Observe(pos, (ulong)steps, Frame, 0);
            pathAssist.Observe(jumpWatch.Observe(y, Frame, toJump, airborne), y, Frame);

            Vector2 moveDir;
            double desiredSpeed;
            bool wantJump;
            if (sc.IsFollower)
            {
                // Straight-line follower surrogate augmented with shared GroundSense + PathAssist (same as HorseFollow).
                var dx = 0 - x;
                var dz = sc.TargetZ - z;
                var dist = double.Hypot(dx, dz);
                if (dist <= mount.Kinds.Follows) break;
                var baseDir = new Vector2((float)(dx / dist), (float)(dz / dist));
                var yawDeg = Math.Atan2(baseDir.X, baseDir.Y) * (180 / Math.PI);
                var followSpeed = dist > mount.Kinds.Runs ? mount.Reins.Canter : mount.Reins.Walk;
                var terrain = groundSense.Sense(pos, yawDeg, followSpeed, moving: true, brakeAccel, Frame, mount,
                    pathing: true, airborne: airborne, CellAt, lastSpheroid, everySteps: 1, minInterval: HorseFollow.SenseInterval);
                queriesTotal += terrain.Queries;
                var cap = PathAssist.BrakingCap(terrain, followSpeed, brakeAccel, false, true);
                var sp = cap is { } c ? Math.Min(followSpeed, c) : followSpeed;
                var baseOrder = new HandlingOrder(sp > 0.1 ? baseDir : Vector2.Zero, baseDir, sp, false, airborne);
                var order = pathAssist.Apply(baseOrder, terrain, sp, 0, false, airborne, Frame, mount, true);
                moveDir = order.Move;
                desiredSpeed = order.Speed;
                wantJump = order.Jump;
                var deg = Math.Abs(pathAssist.NudgeDeg);
                if (deg > maxNudge) maxNudge = deg;
            }
            else
            {
                var terrain = groundSense.Sense(pos, yawDegrees: 0, handling.Pace, moving: true, brakeAccel, Frame, mount,
                    pathing: true, airborne: airborne, CellAt, lastSpheroid);
                queriesTotal += terrain.Queries;
                var pathCap = PathAssist.BrakingCap(terrain, handling.Pace, brakeAccel, riderJumped: false, enabled: true);
                var keys = new PlayerInputSample(
                    PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
                    PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump,
                    (ulong)steps, (ulong)steps, new Vector2(0, 1f), Vector3.UnitZ,
                    PlayerInputButtons.Sprint, 0, 0);
                var order = handling.Step(new HandlingStep(
                    Frame, keys, RiderStance.None, gaitMeter.Speed, 0, jumpWatch.Airborne, Busy: false,
                    Slope: terrain.Slope, PathCap: pathCap));
                order = pathAssist.Apply(order, terrain, handling.Pace, reinInput: 0, riderJumped: false, jumpWatch.Airborne, Frame, mount, enabled: true);
                moveDir = order.Move;
                desiredSpeed = order.Speed;
                wantJump = order.Jump;
                if (moveDir.LengthSquared() > 1e-4f)
                {
                    var deg = Math.Abs(Math.Atan2(moveDir.X, moveDir.Y) * 180 / Math.PI);
                    if (deg > maxNudge) maxNudge = deg;
                }
            }
            toJump = wantJump;

            // 2D upright collider sweep (radius 0.4975 m, maxStepHeightVoxels 0.85 m)
            var prevX = x;
            var prevZ = z;
            if (wantJump && !airborne)
            {
                airborne = true;
                vy = cfg.JumpSpeedUp;
                vx = moveDir.X * desiredSpeed;
                vz = moveDir.Y * desiredSpeed;
            }
            else if (airborne)
            {
                vy = Math.Max((pathAssist.Rise ?? vy) - cfg.Gravity * Frame, -cfg.TerminalFall);
            }
            else
            {
                vx = moveDir.X * desiredSpeed;
                vz = moveDir.Y * desiredSpeed;
            }

            var nx = x + vx * Frame;
            var nz = z + vz * Frame;
            var blocked = false;
            var maxReach = y + (airborne ? 0.05 : cfg.MaxStepHeightVoxels - 0.005);
            // Sample perimeter of collider disk at destination
            for (var a = 0; a < 12; a++)
            {
                var ang = a * (2 * Math.PI / 12);
                var px = nx + Math.Cos(ang) * cfg.ColliderRadius;
                var pz = nz + Math.Sin(ang) * cfg.ColliderRadius;
                if (sc.HeightAt(px, pz) > maxReach)
                {
                    blocked = true;
                    break;
                }
            }
            if (blocked)
            {
                lastSpheroid = (true, new Vector3(x < 0.65 ? -0.5f : 0.5f, 0, -0.86f));
                if (impactSpeed == 0 && double.Hypot(vx, vz) > 0.5) impactSpeed = double.Hypot(vx, vz);
                // Slide along free axis if possible, else stop
                var xFree = true;
                var zFree = true;
                for (var a = 0; a < 12; a++)
                {
                    var ang = a * (2 * Math.PI / 12);
                    var cx = Math.Cos(ang) * cfg.ColliderRadius;
                    var cz = Math.Sin(ang) * cfg.ColliderRadius;
                    if (sc.HeightAt(nx + cx, z + cz) > maxReach) xFree = false;
                    if (sc.HeightAt(x + cx, nz + cz) > maxReach) zFree = false;
                }
                if (xFree) { x = nx; vz = 0; }
                else if (zFree) { z = nz; vx = 0; }
                else { vx = 0; vz = 0; }
            }
            else
            {
                lastSpheroid = (false, Vector3.Zero);
                (x, z) = (nx, nz);
            }

            var gNow = sc.HeightAt(x, z);
            if (airborne)
            {
                var nextY = y + vy * Frame;
                if (nextY <= gNow) { y = gNow; vy = 0; airborne = false; }
                else y = nextY;
            }
            else
            {
                if (y - gNow > cfg.GroundSnapDown) { airborne = true; y += vy * Frame; }
                else { y = gNow; vy = 0; }
            }

            if (y < -2.0) fellCliff = true;
            var actualSpd = double.Hypot(x - prevX, z - prevZ) / Frame;
            speedSum += actualSpd;
            maxLat = Math.Max(maxLat, Math.Abs(x));
            if (actualSpd < 0.5 && z < sc.TargetZ - 2.0) stuckSec += Frame;
        }

        var cleared = sc.Name switch
        {
            "wall-block" => impactSpeed < 3.5 && z < 32.0,
            "cliff-edge" => !fellCliff && z <= 32.0,
            _ => z >= sc.TargetZ - (sc.IsFollower ? mount.Kinds.Follows + 0.5 : 1.0),
        };
        return new PathSummary(
            sc.Name, animal.Key,
            AvgSpeed: steps > 0 ? speedSum / steps : 0,
            ImpactSpeed: impactSpeed,
            MaxLateralM: maxLat,
            MaxNudgeDeg: maxNudge,
            Cleared: cleared,
            FellOffCliff: fellCliff,
            StuckSeconds: stuckSec,
            QueriesPerStep: steps > 0 ? (double)queriesTotal / steps : 0);
    }

    internal static string FormatPathTable(IEnumerable<PathSummary> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("| Scenario | Animal | Avg v | Impact v | MaxLat m | Nudge deg | Cleared | Cliff | Stuck s | Q/step |");
        sb.AppendLine("|---|---|---:|---:|---:|---:|---|---|---:|---:|");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {r.Scenario} | {r.Animal} | {r.AvgSpeed:0.00} | {r.ImpactSpeed:0.0} | {r.MaxLateralM:0.00} | {r.MaxNudgeDeg:0.0} | {(r.Cleared ? "YES" : "no")} | {(r.FellOffCliff ? "FELL" : "safe")} | {r.StuckSeconds:0.0} | {r.QueriesPerStep:0.0} |"));
        }
        return sb.ToString();
    }

    internal static string FormatTable(IEnumerable<BenchSummary> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("| Profile | Animal | Gait | Avg v | Min..Max v | Wind | SeatAy pk/p95 | Tilt deg/rate | Cam swg/pk/p95 | Hover m(%) | Clip m(%) | Fell/Land | Stop | Q/step (s+c) |");
        sb.AppendLine("|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|---:|");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {r.Profile} | {r.Animal} | {r.ActualGait} | {r.AvgSpeed:0.00} | {r.MinSpeed:0.0}..{r.MaxSpeed:0.0} | {r.WindUsed:0.00} | {r.PeakSeatAy:0.0}/{r.P95SeatAy:0.0} | {r.PeakTiltDeg:0.0}/{r.PeakTiltRate:0} | {r.PeakCamSwingM:0.00}/{r.PeakCamAy:0.0}/{r.P95CamAy:0.0} | {r.MaxHoofOffM:0.00}({r.HoofOffPct:0}%) | {r.MaxHoofClipM:0.00}({r.HoofClipPct:0}%) | {r.FellEvents}/{r.LandedEvents} | {(r.StoppedDead ? "YES" : "no")} | {r.ServerQueriesPerStep:0.0}+{r.ClientQueriesPerStep:0.0} |"));
        }
        return sb.ToString();
    }
}
