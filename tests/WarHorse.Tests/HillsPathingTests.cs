// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Unit tests for Fault 4: ridden auto-pathing (<see cref="PathAssist"/>) and following mounts (<see cref="HorseFollow"/>).</summary>
public sealed class HillsPathingTests
{
    private const double Dt = 1 / 60.0;
    private static GroundHeightReading G(double h, bool inside = false) => new(true, null, true, h) { Inside = inside };

    [Fact]
    public void ShoulderNudgeIsStrictlyBoundedNonAccumulatingAndYieldsImmediatelyToRider()
    {
        var horse = Mounts.Default;
        var assist = new PathAssist();
        var baseOrder = new HandlingOrder(Vector2.UnitY, Vector2.UnitY, 12.0, Jump: false);
        var terrain = new GroundReading(0, 0, 0, false, false, NudgeSign: -1, NudgeStrength: 1.0, GroundHazard.None, double.PositiveInfinity, 3);

        // Hold nudge for 2 full seconds: MUST NEVER accumulate beyond ±5 deg!
        HandlingOrder last = default;
        for (var i = 0; i < 120; i++)
        {
            last = assist.Apply(baseOrder, terrain, 12.0, reinInput: 0, riderJumped: false, airborne: false, Dt, horse, enabled: true);
            var deg = Math.Abs(Math.Atan2(last.Move.X, last.Move.Y) * 180 / Math.PI);
            Assert.InRange(deg, 0, horse.Path.MaxNudgeDeg + 0.05);
        }
        Assert.InRange(Math.Abs(assist.NudgeDeg), 4.8, 5.05);
        Assert.True(last.Move.X < 0, "left nudge (-1) bends toward -X");

        // Rider actively turns right (+0.5): immediate override!
        var overriding = assist.Apply(baseOrder, terrain, 12.0, reinInput: 0.5, riderJumped: false, airborne: false, Dt, horse, enabled: true);
        Assert.Equal(baseOrder, overriding);
        Assert.Equal(0, assist.NudgeDeg);
    }

    [Fact]
    public void AutoPathingBrakesBeforeWallAndCliffAndCanBeSwitchedOff()
    {
        var horse = Mounts.Default;
        var wall = new GroundReading(0, 0, 0, false, false, 0, 0, GroundHazard.Wall, HazardDistance: 5.0, 4);
        var capOn = PathAssist.BrakingCap(wall, 12.0, 12.75, riderJumped: false, enabled: true);
        Assert.NotNull(capOn);
        Assert.True(capOn!.Value < 10.0);

        // Rider jumping or setting switched off disables braking cap
        Assert.Null(PathAssist.BrakingCap(wall, 12.0, 12.75, riderJumped: true, enabled: true));
        Assert.Null(PathAssist.BrakingCap(wall, 12.0, 12.75, riderJumped: false, enabled: false));

        // Close to wall (1.4 m): cap goes to 0 and Handling brakes smoothly
        var h = new Handling(horse.Reins, null, horse.Hills);
        h.Take(0, 12.0, 0);
        var z = 0.0;
        var impact = 0.0;
        for (ulong i = 1; i <= 180; i++)
        {
            var dist = 32.0 - z;
            var reading = dist < 8.5
                ? new GroundReading(0, 0, 0, false, false, 0, 0, GroundHazard.Cliff, HazardDistance: Math.Max(0, dist), 3)
                : default;
            var cap = PathAssist.BrakingCap(reading, h.Pace, 0.75 * horse.Reins.PullAtGallop, false, true);
            var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
                PlayerInputFields.Move | PlayerInputFields.Sprint, i, i, new(0, 1f), Vector3.UnitZ, PlayerInputButtons.Sprint, 0, 0);
            var order = h.Step(new HandlingStep(Dt, keys, RiderStance.None, h.Pace, 0, false, false, PathCap: cap));
            z += order.Speed * Dt;
            if (z >= 31.8) { impact = order.Speed; break; }
        }
        Assert.True(z < 31.9 && impact == 0, $"should stop safely before cliff at z=32 (stopped at z={z:0.00}, v={h.Pace:0.00})");
    }

    private sealed class FakeFollowSteer : IGuardSteer
    {
        public bool? Obeys { get; set; } = false; // starts pending!
        public List<HandlingOrder> Driven { get; } = [];
        public bool Disposed { get; private set; }
        public bool Drive(in HandlingOrder order) { Driven.Add(order); return true; }
        public bool Show(uint state) => true;
        public void Dispose() => Disposed = true;
    }

    private sealed class FakeFollowHost : IFollowHost
    {
        public HorseSettings Settings { get; } = new();
        public HorseRules Rules => new(Settings);
        public EntityId Owner { get; set; } = new(10);
        public EntityId Rider { get; set; } = EntityId.None;
        public Dictionary<EntityId, EntityTransform> Transforms { get; } = [];
        public PetOrder Order { get; set; } = PetOrder.Follow;
        public bool CanSenseGround { get; set; } = true;
        public Func<WorldPosition, double, GroundHeightReading?> GroundFunc { get; set; } = (_, _) => G(0);
        public (bool Hit, Vector3 Normal)? Spheroid { get; set; }
        public bool? Airborne { get; set; } = false;
        public bool Swimming { get; set; }
        public List<FakeFollowSteer> CreatedSteers { get; } = [];
        public bool NextSteerReady { get; set; } = true;

        public EntityId PlayerOf(CharacterKey character) => Owner;
        public EntityId RiderOf(EntityId horse) => Rider;
        public EntityTransform? TransformOf(EntityId entity) => Transforms.TryGetValue(entity, out var t) ? t : null;
        public PetOrder? OrderOf(HorseBody horse) => Order;
        public GroundHeightReading? GroundUnder(WorldPosition from, double down) => GroundFunc(from, down);
        public (bool Hit, Vector3 Normal)? SpheroidHit(EntityId horse) => Spheroid;
        public bool? InAir(EntityId horse) => Airborne;
        public bool Swims(EntityId horse) => Swimming;
        public IGuardSteer? Steer(HorseBody horse)
        {
            var s = new FakeFollowSteer { Obeys = NextSteerReady };
            CreatedSteers.Add(s);
            return s;
        }
    }

    private static EntityTransform At(double x, double y, double z, float yawDeg = 0) =>
        new(new(x, y, z), Quaternion.CreateFromAxisAngle(Vector3.UnitY, yawDeg * MathF.PI / 180f), Vector3.One);

    [Fact]
    public void FollowerHopsVerifiedLedgeRespectsRouteDetourAndReleasesPendingLeaseOnYield()
    {
        var host = new FakeFollowHost();
        var body = new HorseBody(new EntityId(500), new CharacterKey(1, Guid.NewGuid()), new PetId(Guid.NewGuid()), "bay");
        var follow = new HorseFollow(host, _ => false, _ => false);
        follow.Add(body);

        // Owner 20 m ahead along +Z; 1.0 m ledge at z = 1.5 m with clear headroom!
        host.Transforms[host.Owner] = At(0, 1, 20);
        host.Transforms[body.Horse] = At(0, 0, 0);
        host.GroundFunc = (p, d) =>
        {
            var h = p.Z >= 1.4 ? 1.0 : 0.0;
            return p.Y < h ? G(h, inside: true)
                : p.Y - d <= h ? G(h)
                : new GroundHeightReading(true, null, false, 0);
        };

        // 1. Pending lease (Obeys == false) MUST be disposed immediately on Yield (e.g. boarding or guard takeover)!
        host.NextSteerReady = false;
        follow.Tick(0.15);
        Assert.Single(host.CreatedSteers);
        Assert.True(follow.HasLease(body.Horse));
        Assert.False(host.CreatedSteers[0].Disposed);
        follow.Yield(body.Horse);
        Assert.True(host.CreatedSteers[0].Disposed, "pending lease must be released immediately on Yield!");
        Assert.False(follow.HasLease(body.Horse));

        // 2. When Kiln.Pets is already steering along a > 55 deg detour (yaw = 80 deg while owner is at 0 deg), do NOT grab a lease!
        host.NextSteerReady = true;
        host.Transforms[body.Horse] = At(0, 0, 0, yawDeg: 80);
        follow.Tick(0.5);
        Assert.Single(host.CreatedSteers); // no new lease!

        // 3. Aligned with owner (yaw = 0) before verified 1.0 m ledge: acquires lease and issues hop order!
        host.Transforms[body.Horse] = At(0, 0, 0);
        follow.Tick(0.5);
        Assert.Equal(2, host.CreatedSteers.Count);
        Assert.Contains(host.CreatedSteers[1].Driven, o => o.Jump);

        // 4. Wide impassable wall ahead: releases lease so Kiln.Pets navmesh routes around it!
        host.GroundFunc = (p, _) => p.Z >= 1.2 ? G(4.0, inside: p.Y < 4.0) : G(0);
        follow.Tick(0.15);
        Assert.True(host.CreatedSteers[1].Disposed, "must release lease before wide wall so Kiln.Pets routes around");
        Assert.False(follow.HasLease(body.Horse));

        // 5. Tired following horse (Jump = 0.70 -> hopMax = 0.945 m) before 1.0 m ledge: treats ledge as wall and does NOT grab a hop lease!
        follow.Remove(body);
        var tiredBody = new HorseBody(new EntityId(501), new CharacterKey(1, Guid.NewGuid()), new PetId(Guid.NewGuid()), "bay",
            Care: () => new CareNeeds(food: 0.6, water: 0.6, rest: 0).Factors(CareRules.Default));
        follow.Add(tiredBody);
        host.Transforms[tiredBody.Horse] = At(0, 0, 0);
        host.GroundFunc = (p, d) =>
        {
            var h = p.Z >= 1.4 ? 1.0 : 0.0;
            return p.Y < h ? G(h, inside: true)
                : p.Y - d <= h ? G(h)
                : new GroundHeightReading(true, null, false, 0);
        };
        follow.Tick(0.5);
        Assert.Equal(2, host.CreatedSteers.Count);
        Assert.False(follow.HasLease(tiredBody.Horse));
    }

    [Fact]
    public void PathScenariosClearShoulderWallCliffAndFollowerLedge()
    {
        var animals = HillsBench.Animals();
        var scenarios = HillsBench.PathScenarios().ToDictionary(s => s.Name);

        foreach (var a in animals)
        {
            var lump = HillsBench.RunPath(scenarios["lump-shoulder"], a);
            Assert.True(lump.Cleared, $"{a.Key} failed lump-shoulder: avg={lump.AvgSpeed:0.00} stuck={lump.StuckSeconds:0.0}");
            Assert.True(lump.MaxNudgeDeg <= a.Mount.Path.MaxNudgeDeg + 0.05);

            var wall = HillsBench.RunPath(scenarios["wall-block"], a);
            Assert.True(wall.Cleared, $"{a.Key} failed wall-block: impact={wall.ImpactSpeed:0.0}");
            Assert.Equal(0, wall.MaxNudgeDeg, 1);

            var cliff = HillsBench.RunPath(scenarios["cliff-edge"], a);
            Assert.False(cliff.FellOffCliff, $"{a.Key} fell off cliff-edge!");
            Assert.True(cliff.Cleared, $"{a.Key} failed cliff-edge");
            Assert.Equal(0, cliff.MaxNudgeDeg, 1);

            if (a.Mount.Path.HopMax >= 1.0)
            {
                var follow = HillsBench.RunPath(scenarios["follow-uneven"], a);
                Assert.True(follow.Cleared, $"{a.Key} failed follow-uneven: avg={follow.AvgSpeed:0.00} stuck={follow.StuckSeconds:0.0}");
            }
        }
    }

    [Fact]
    public void AJumpNeedsTheWholeAirColumnAndARealLandingBeyondTheLip()
    {
        GroundReading Read(double end, double roof, bool loaded = true) =>
            new GroundSense().Sense(new(0, 0, 0), 0, 12, true, 12, Dt, Mounts.Default, true, false,
                (p, d) =>
                {
                    if (p.Z > 4.6 && !loaded) return null;
                    var floor = p.Z < 2 ? 0 : p.Z <= end ? 1 : -10;
                    if (p.Z >= 2 && p.Y >= roof && p.Y - d <= roof) return G(roof);
                    return p.Y < floor ? G(floor, true) : p.Y - d <= floor ? G(floor) : new(true, null, false, 0);
                }, null);
        Assert.True(Read(40, 50).AutoHop);
        Assert.False(Read(4.7, 50).AutoHop);
        Assert.False(Read(40, 2.45).AutoHop);
        Assert.False(Read(40, 50, false).AutoHop);
    }

    [Fact]
    public void ShortLandingOnlyAppliesToAnAssistedJumpOntoTheVerifiedLedge()
    {
        var at = new GroundReading(0, 0, 0, false, true, 0, 0, GroundHazard.None, 0, 5, LandingY: 21);
        var go = new HandlingOrder(Vector2.UnitY, Vector2.UnitY, 8, false);
        var assist = new PathAssist();
        Assert.True(assist.Apply(go, at, 8, 0, false, false, Dt, Mounts.Default, true).Jump);
        Assert.Equal(JumpWatch.Moment.TookOff, assist.Observe(JumpWatch.Moment.TookOff, 20.2, Dt));
        Assert.InRange(assist.Rise!.Value, 7, 8);
        Assert.Equal(JumpWatch.Moment.Landed, assist.Observe(JumpWatch.Moment.Landed, 14, 0.5));
        assist.Reset();
        Assert.True(assist.Apply(go with { Jump = true }, at, 8, 0, true, false, Dt, Mounts.Default, true).Jump);
        assist.Observe(JumpWatch.Moment.TookOff, 20.2, Dt);
        Assert.Null(assist.Rise);
        Assert.Equal(JumpWatch.Moment.Landed, assist.Observe(JumpWatch.Moment.Landed, 21, 0.45));
    }

    [Fact]
    public void CloserSampleBetweenFeetAndIntervalProbeCountsForFollowerCliffWallAndBarrier()
    {
        var horse = Mounts.Default;
        var brake = 0.75 * horse.Reins.PullAtGallop;
        const double speed = 7.5; // bay canter: dSlope = 3.055 m, dNear = 3.805 m at 0.10 s interval

        // 1. Exact follower scenario: gap from 1.0 to 3.5 m ahead with flat ground beyond.
        // pAhead (3.055 m) finds no support while pNear (3.805 m) and pFar (~5.8 m) land on the far bank.
        var host = new FakeFollowHost();
        var body = new HorseBody(new EntityId(502), new CharacterKey(1, Guid.NewGuid()), new PetId(Guid.NewGuid()), "bay");
        var follow = new HorseFollow(host, _ => false, _ => false);
        follow.Add(body);
        host.Transforms[host.Owner] = At(0, 0, 20);
        host.Transforms[body.Horse] = At(0, 0, 0);
        host.GroundFunc = (p, _) => p.Z is >= 1.0 and <= 3.5
            ? new GroundHeightReading(true, null, false, 0)
            : G(0);

        follow.Tick(0.15);
        Assert.True(follow.HasLease(body.Horse), "follower must take a lease to brake before the sampled cliff gap");
        Assert.Single(host.CreatedSteers);
        Assert.Contains(host.CreatedSteers[0].Driven, o => o.Speed < 0.1 && o.Move == Vector2.Zero);

        // 2. Direct GroundSense checks at the follower cadence (minInterval = 0.10 s, dSlope < dNear).
        // 2a. Deep cliff floor (1.0..3.5 m) with solid ground beyond.
        var gapReading = new GroundSense().Sense(new(0, 0, 0), 0, speed, moving: true, brake, HorseFollow.SenseInterval, horse,
            pathing: true, airborne: false,
            (p, d) =>
            {
                var h = p.Z is >= 1.0 and <= 3.5 ? -10.0 : 0.0;
                return p.Y < h ? G(h, inside: true) : p.Y - d <= h ? G(h) : new(true, null, false, 0);
            }, null, everySteps: 1, minInterval: HorseFollow.SenseInterval);
        Assert.Equal(GroundHazard.Cliff, gapReading.Hazard);
        Assert.InRange(gapReading.HazardDistance, 0.7, 1.3);

        // 2b. Wide wall between feet and pNear (1.5..3.5 m, height 4 m) with flat ground beyond.
        var wallReading = new GroundSense().Sense(new(0, 0, 0), 0, speed, moving: true, brake, HorseFollow.SenseInterval, horse,
            pathing: true, airborne: false,
            (p, d) =>
            {
                var h = p.Z is >= 1.5 and <= 3.5 ? 4.0 : 0.0;
                return p.Y < h ? G(h, inside: true) : p.Y - d <= h ? G(h) : new(true, null, false, 0);
            }, null, everySteps: 1, minInterval: HorseFollow.SenseInterval);
        Assert.Equal(GroundHazard.Wall, wallReading.Hazard);
        Assert.InRange(wallReading.HazardDistance, 1.2, 1.8);

        // 2c. Narrow post between feet and pNear (|x| <= 0.12, 2.5..3.5 m, height 4 m) nudges around.
        var pillarReading = new GroundSense().Sense(new(0, 0, 0), 0, speed, moving: true, brake, HorseFollow.SenseInterval, horse,
            pathing: true, airborne: false,
            (p, d) =>
            {
                var h = Math.Abs(p.X) <= 0.12 && p.Z is >= 2.5 and <= 3.5 ? 4.0 : 0.0;
                return p.Y < h ? G(h, inside: true) : p.Y - d <= h ? G(h) : new(true, null, false, 0);
            }, null, everySteps: 1, minInterval: HorseFollow.SenseInterval);
        Assert.NotEqual(0, pillarReading.NudgeSign);

        // 2d. Narrow 1.0 m barrier between feet and pNear (1.5..3.5 m) with no safe landing beyond.
        var lowBarrierReading = new GroundSense().Sense(new(0, 0, 0), 0, speed, moving: true, brake, HorseFollow.SenseInterval, horse,
            pathing: true, airborne: false,
            (p, d) =>
            {
                var h = p.Z is >= 1.5 and <= 3.5 ? 1.0 : 0.0;
                return p.Y < h ? G(h, inside: true) : p.Y - d <= h ? G(h) : new(true, null, false, 0);
            }, null, everySteps: 1, minInterval: HorseFollow.SenseInterval);
        Assert.False(lowBarrierReading.AutoHop);
        Assert.Equal(GroundHazard.Wall, lowBarrierReading.Hazard);
        Assert.InRange(lowBarrierReading.HazardDistance, 1.2, 1.8);

        // 2e. Beveled cliff and wall where pAhead lands mid-bevel so neither single sub-segment alone crosses the threshold.
        var bevelCliff = new GroundSense().Sense(new(0, 0, 0), 0, speed, moving: true, brake, HorseFollow.SenseInterval, horse,
            pathing: true, airborne: false,
            (p, d) =>
            {
                var h = p.Z <= 2.8 ? 0.0 : p.Z >= 3.3 ? -4.5 : -4.5 * (p.Z - 2.8) / 0.5;
                return p.Y < h ? G(h, inside: true) : p.Y - d <= h ? G(h) : new(true, null, false, 0);
            }, null, everySteps: 1, minInterval: HorseFollow.SenseInterval);
        Assert.Equal(GroundHazard.Cliff, bevelCliff.Hazard);

        var bevelWall = new GroundSense().Sense(new(0, 0, 0), 0, speed, moving: true, brake, HorseFollow.SenseInterval, horse,
            pathing: true, airborne: false,
            (p, d) =>
            {
                var h = p.Z <= 2.85 ? 0.0 : p.Z >= 3.35 ? 2.0 : 2.0 * (p.Z - 2.85) / 0.5;
                return p.Y < h ? G(h, inside: true) : p.Y - d <= h ? G(h) : new(true, null, false, 0);
            }, null, everySteps: 1, minInterval: HorseFollow.SenseInterval);
        Assert.Equal(GroundHazard.Wall, bevelWall.Hazard);
    }
}
