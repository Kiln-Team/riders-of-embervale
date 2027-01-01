// SPDX-License-Identifier: MIT
using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Unit tests for Fault 2 & 3 client side: solverless discovery, stale identity eviction, leap/pounce bypass, 16-slot budget, client GroundHeight preview, and 30 Hz / 100 ms smoothing.</summary>
public sealed class HillsClientTests
{
    private const double Frame = 1 / 60.0;
    private static GroundHeightReading G(double h, bool inside = false) => new(true, null, true, h) { Inside = inside };

    private static Mount SolverlessMount() => Mount.Read("rigidtest", name => name == "rigidtest"
        ? """{"key": "rigidtest", "like": "horse", "order": 99, "coats": [{"key": "rigidtest"}], "skeleton": {"solver": false}}"""
        : Mounts.Files().GetValueOrDefault(name));

#pragma warning disable KILNX039
    // The preview TestKit has no writer for the client's completed landing snapshot.
    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern FootLanding Foot(FootPlanState state, WorldPosition? point, Vector3? normal,
        float blendWeight, float swingPhase, LegPlanBlock? settings);
    private static FootLanding Landing(double x, double y, double z, bool planted, float weight = 1, float phase = 0) =>
        Foot(planted ? FootPlanState.Stance : FootPlanState.Swing, new WorldPosition(x, y, z), Vector3.UnitY, weight, phase, null);

    [Fact]
    public void LandingSnapshotIsReadOnceForBothPairsAndOnlyWhenGrounded()
    {
        var id = new EntityId(975);
        var body = new HorseSprings.Body();
        body.Is(Mounts.Default);
        var place = new HorseSprings.Stance { Turn = Quaternion.Identity };
        body.Draw(place, 0);
        var calls = 0;
        int Count(EntityId who, Span<FootLanding> plans)
        {
            Assert.Equal(id, who);
            Assert.Equal(8, plans.Length);
            ++calls;
            plans[..2].Fill(Landing(0, 0.12, 1, true, 0.5f));
            plans[2..4].Fill(Landing(0, 0.04, -1, true));
            return 4;
        }
        var (front, back) = body.Support(id, Count);
        Assert.Equal(0.06 * HorseSprings.Body.SupportShare, front, 6);
        Assert.Equal(0.04 * HorseSprings.Body.SupportShare, back, 6);
        Assert.Equal(1, calls);
        body.Flies = true;
        Assert.Equal((0d, 0d), body.Support(id, Count));
        body.Flies = false;
        body.Carried = true;
        Assert.Equal((0d, 0d), body.Support(id, Count));
        body.Carried = false;
        body.Stepping = true;
        Assert.Equal((0d, 0d), body.Support(id, Count));
        body.Stepping = false;
        body.Is(SolverlessMount());
        Assert.Equal((0d, 0d), body.Support(id, Count));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void TurningOnAUniformGradeDoesNotAddTheSlopeAgain()
    {
        var body = new HorseSprings.Body();
        body.Is(Mounts.Default);
        var place = new HorseSprings.Stance {
            X = (long)(1700 * HorseSprings.Stance.One),
            Y = (long)(-20 * HorseSprings.Stance.One),
            Z = (long)(914 * HorseSprings.Stance.One),
            Turn = Quaternion.CreateFromYawPitchRoll(1.3f, -0.25f, 0.15f)
        };
        var drawn = body.Draw(place, 0);
        var (front, back) = body.Support(new EntityId(978), (_, plans) => {
            for (int i = 0; i < 4; ++i)
            {
                var at = Vector3.Transform(new Vector3(i % 2 == 0 ? -0.22f : 0.22f, 0, i < 2 ? 1 : -1), drawn.Turn);
                plans[i] = Landing(1700d + at.X, -20d + at.Y, 914d + at.Z, i % 2 == 0, 1, 0.75f);
            }
            return 4;
        });
        Assert.InRange(Math.Abs(front), 0, 0.000001);
        Assert.InRange(Math.Abs(back), 0, 0.000001);
    }

    [Fact]
    public void BadOrPartialLandingSnapshotsLeaveOrdinarySuspensionAlone()
    {
        var id = new EntityId(976);
        var body = new HorseSprings.Body();
        body.Is(Mounts.Default);
        body.Draw(new HorseSprings.Stance { Turn = Quaternion.Identity }, 0);
        Assert.Equal((0d, 0d), body.Support(id, null));
        Assert.Equal((0d, 0d), body.Support(id, (_, plans) => {
            plans.Fill(Landing(0, 0.4, 1, true));
            return 3;
        }));
        Assert.Equal((0d, 0d), body.Support(id, (_, plans) => {
            plans[0] = Landing(0, 0.4, 1, true, 0);
            plans[1] = Landing(double.NaN, 0.4, 1, true);
            plans[2] = Landing(0, 0.4, -1, false, 1, float.NaN);
            plans[3] = Landing(0, 0.4, 50, true);
            return 4;
        }));
    }

    [Fact]
    public void MissingOneLandingKeepsItsNeighboursAndDropsTheOldPoint()
    {
        var body = new HorseSprings.Body();
        body.Is(Mounts.Default);
        body.Draw(new HorseSprings.Stance { Turn = Quaternion.Identity }, 0);
        var id = new EntityId(980);
        body.Support(id, (_, plans) => {
            plans.Fill(Landing(0, 0.32, 1, true));
            return 4;
        });
        var (fore, hind) = body.Support(id, (_, plans) => {
            plans[0] = Foot(FootPlanState.Fallback, null, null, 0.9f, 0, null);
            plans[1] = Landing(0, 0.07, 1, true);
            plans[2] = Landing(0, -0.04, -1, true);
            plans[3] = Landing(0, -0.02, -1, true);
            return 4;
        });
        Assert.Equal(0.07 * HorseSprings.Body.SupportShare, fore, 7);
        Assert.Equal(-0.03 * HorseSprings.Body.SupportShare, hind, 7);
    }

    [Fact]
    public void NoCapabilityNoFrameAndFallbackAllKeepTheOriginalRide()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var id = new EntityId(979);
        var horse = Mounts.Default;
        kiln.Capabilities.Override("creatures.leg_solver", false);
        kiln.As(mod, () => {
            var control = new HorseSprings.Body();
            var absent = new HorseSprings.Body();
            var empty = new HorseSprings.Body();
            var fallback = new HorseSprings.Body();
            foreach (var body in new[] { control, absent, empty, fallback }) body.Is(horse);
            static GroundHeightReading? Sample(WorldPosition p, double down) => G(0.4 * Math.Sin(p.Z));
            int reads = 0;
            for (var i = 0; i < 150; ++i)
            {
                var z = Math.Min(110, i / 2 * 2) * 7.5 * Frame;
                var sent = new HorseSprings.Stance {
                    Y = (long)(0.4 * Math.Sin(z) * HorseSprings.Stance.One),
                    Z = (long)(z * HorseSprings.Stance.One), Turn = Quaternion.Identity,
                };
                var expected = control.Draw(sent, i * Frame, Sample);
                Assert.Equal(expected, absent.Draw(sent, i * Frame, Sample, support: absent.Support(id, null)));
                Assert.Equal(expected, empty.Draw(sent, i * Frame, Sample, support: empty.Support(id, (_, _) => 0)));
                var support = fallback.Support(id, (_, plans) => {
                    ++reads;
                    plans.Fill(Foot(FootPlanState.Fallback, null, null, 0.65f, 0, null));
                    return 4;
                });
                Assert.Equal(expected, fallback.Draw(sent, i * Frame, Sample, support: support));
            }
            Assert.Equal(149, reads);
        });
    }

    [Fact]
    public void APlannedRiseBuildsGraduallyAndIsForgottenOnLossOrWarp()
    {
        var horse = Mounts.Default;
        var id = new EntityId(977);
        var walk = HorseClips.IdOf(Legs.Walk);
        var place = new HorseSprings.Stance { Turn = Quaternion.Identity };
        var springs = new HorseSprings(null!) { MountOf = _ => horse, GroundAt = (_, _) => G(0) };
        var z = 0d;
        bool planned = true;
        springs.PlannedFeet = (_, plans) => {
            if (!planned) return 0;
            plans.Fill(Landing(0, 0.15, z, true));
            return 4;
        };
        double Draw(int i)
        {
            Assert.True(springs.ProcessSee(id, horse.Footing.Solver, walk, i * Frame, out _));
            z += 2.4 * Frame;
            place.Z = (long)(z * HorseSprings.Stance.One);
            return springs.ProcessDraw(id, place, i * Frame)!.Value.Y / HorseSprings.Stance.One;
        }
        Assert.Equal(0d, Draw(0));
        var y = 0d;
        for (int i = 1; i < 500; ++i)
        {
            planned = i < 120 || i >= 360;
            var next = Draw(i);
            Assert.InRange(Math.Abs(next - y), 0, 0.005);
            if (i is 119 or 499) Assert.InRange(next, 0.15 * HorseSprings.Body.SupportShare * 0.85, 0.15 * HorseSprings.Body.SupportShare * 1.05);
            if (i == 359) Assert.InRange(Math.Abs(next), 0, 0.002);
            y = next;
        }
        z += 100;
        Assert.Equal(0d, Draw(500));
    }

#pragma warning restore KILNX039

    [Fact]
    public void WalkingOverAShortCrestLowersTheShouldersTowardsTheNextPawPlant()
    {
        var mount = Mounts.Find("fox")!;
        var body = new HorseSprings.Body();
        body.Is(mount);
        static double Ground(double z) => RoughSurface("bumps", 0, z, true);
        var fore = mount.Footing.ForeRow;
        var worst = double.NegativeInfinity;
        for (var i = 0; i < 360; ++i)
        {
            var z = (i * Frame - 1) * mount.Reins.Walk;
            var sent = new HorseSprings.Stance {
                Turn = Quaternion.Identity, Y = (long)(Ground(z) * HorseSprings.Stance.One), Z = (long)(z * HorseSprings.Stance.One),
            };
            var drawn = body.Draw(sent, i * Frame, (p, _) => G(Ground(p.Z)));
            // On the downhill step the paw plants half a row ahead of the shoulder.
            if (z is >= 7.5 and <= 8.2)
            {
                var pitch = new HorseSprings.Lie(drawn.Turn).Along;
                var shoulder = drawn.Y / HorseSprings.Stance.One + fore * Math.Tan(pitch);
                worst = Math.Max(worst, shoulder - Ground(z + 1.5 * fore));
            }
        }
        Assert.InRange(worst, 0, 0.28);
        foreach (var pace in new[] { mount.Reins.Walk, mount.Reins.Trot })
        {
            var ride = RunRoughRide(mount, "bumps", pace);
            Assert.InRange(ride.MaxPitchRate, 0, 9);
            Assert.InRange(ride.MaxSeatAccel, 0, 6);
        }
    }

    [Fact]
    public void GallopingOnASteadyGentleGradeDoesNotAnticipateAnotherRise()
    {
        var body = new HorseSprings.Body();
        body.Is(Mounts.Default);
        const double grade = 0.09;
        var incline = Math.Atan(grade);
        double pitch = 0;
        for (var i = 0; i < 120; ++i)
        {
            var z = i * Frame * 12;
            var sent = new HorseSprings.Stance {
                Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)-incline),
                Y = (long)(z * grade * HorseSprings.Stance.One), Z = (long)(z * HorseSprings.Stance.One),
            };
            var drawn = body.Draw(sent, i * Frame, (p, _) => G(p.Z * grade));
            pitch = new HorseSprings.Lie(drawn.Turn).Along;
        }
        Assert.InRange(pitch, 0, incline + 0.01);
    }

    [Fact]
    public void AtGallopTheFrontRowRisesBeforeTakingTheUphillStride()
    {
        var mount = Mounts.Default;
        var body = new HorseSprings.Body();
        body.Is(mount);
        static double Ground(double z) => RoughSurface("dune", 0, z, true);
        var fore = mount.Footing.ForeRow;
        var hind = mount.Footing.HindRow;
        var previous = 0d;
        (double Fore, double Hind) support = default;
        for (var i = 0; i < 160; ++i)
        {
            var z = (i * Frame - 1) * 12;
            var y = Ground(z);
            var sent = new HorseSprings.Stance {
                Turn = Quaternion.Identity, Y = (long)(y * HorseSprings.Stance.One), Z = (long)(z * HorseSprings.Stance.One),
            };
            var drawn = body.Draw(sent, i * Frame, (p, _) => G(Ground(p.Z)), support: support);
            var pitch = new HorseSprings.Lie(drawn.Turn).Along;
            var height = drawn.Y / HorseSprings.Stance.One;
            double AboveRow(double row) => Ground(z + row) - height - row * Math.Tan(pitch);
            // The body sees the previous frame's two planned landing rows.
            support = (AboveRow(fore), AboveRow(hind));
            Assert.InRange(Math.Abs(pitch - previous) / Frame * 180 / Math.PI, 0, 41.9);
            if (i is >= 76 and <= 81)
                Assert.InRange(support.Fore, -0.15, 0.20);
            previous = pitch;
        }
    }

    [Fact]
    public void DiscoveryAdmitsKnownGroundMountsAndEvictsStaleIdentities()
    {
        var horse = Mounts.Find("horse")!;
        var solverless = SolverlessMount();
        var pegasus = Mounts.Find("pegasus")!;
        var map = new Dictionary<EntityId, Mount?>();
        var springs = new HorseSprings(null!)
        {
            MountOf = id => map.GetValueOrDefault(id),
            GroundAt = (_, _) => G(0),
        };

        var eSolver = new EntityId(101);
        var eSolverless = new EntityId(102);
        var eUnknown = new EntityId(103);
        var eFlyer = new EntityId(104);
        map[eSolver] = horse;
        map[eSolverless] = solverless;
        map[eFlyer] = pegasus;

        var gaitState = HorseClips.IdOf(Legs.Gallop);
        var stance = new HorseSprings.Stance { Y = 0, Z = 0, Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-20 * Math.PI / 180)) };
        var slots = new HorseSprings.Slotted { Ready = ulong.MaxValue };

        // See -> Draw -> See -> Feel for all four entities: grounded pegasus and known solverless mount are admitted while unknown stays out!
        Assert.True(springs.ProcessSee(eSolver, horse.Footing.Solver, gaitState, 0, out _));
        Assert.True(springs.ProcessSee(eSolverless, 0, gaitState, 0, out _));
        Assert.False(springs.ProcessSee(eUnknown, 0, gaitState, 0, out _));
        Assert.True(springs.ProcessSee(eFlyer, pegasus.Footing.Solver, gaitState, 0, out _));

        Assert.True(springs.Has(eSolver));
        Assert.True(springs.Has(eSolverless));
        Assert.False(springs.Has(eUnknown));
        Assert.True(springs.Has(eFlyer));

        Assert.NotNull(springs.ProcessDraw(eSolver, stance, Frame));
        Assert.NotNull(springs.ProcessDraw(eSolverless, stance, Frame));
        Assert.Null(springs.ProcessDraw(eUnknown, stance, Frame));
        Assert.NotNull(springs.ProcessDraw(eFlyer, stance, Frame));

        // Second See writes non-zero slope for solverless mount; Feel must ignore solverless mounts!
        Assert.True(springs.ProcessSee(eSolverless, 0, gaitState, 2 * Frame, out var rigidSlope));
        Assert.InRange(rigidSlope, 0.5, 1.0);
        springs.ProcessFeel(eSolverless, stance, slots); // no-op for solverless

        // Stale identity check: eSolverless becomes unknown -> evicted immediately, no slope written!
        map.Remove(eSolverless);
        Assert.False(springs.ProcessSee(eSolverless, 0, gaitState, 3 * Frame, out _));
        Assert.False(springs.Has(eSolverless));
    }

    [Fact]
    public void GroundedPegasusGetsSuspensionIgnoresWingTipsAndLeavesFlightUntouched()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var pegasus = Mounts.Find("pegasus")!;
        Mount? model = null;
        var now = 20.0;
        var probes = 0;
        var rise = Math.Tan(15 * Math.PI / 180);

        var springs = kiln.As(mod, () => new HorseSprings(mod.Context.Log)
        {
            Clock = () => now,
            MountOf = _ => model,
            GroundAt = (p, _) => { probes++; return G(p.Z * rise); },
        });

        kiln.Programs.Add("render_transform", new() { WriteOptional = [HorseSprings.Drawn] });
        kiln.Programs.Add(HorseSprings.Graphs, new() { ReadOptional = [HorseSprings.Mark], WriteOptional = [RiderLeans.Input] });
        kiln.Programs.Add(HorseSprings.Slots, new() { ReadOptional = [HorseSprings.Mark, HorseSprings.Drawn, HorseSprings.Joints] });

        kiln.As(mod, () =>
        {
            Systems.Wrap("render_transform").Wrap!.AfterEach(StageOf(springs, "Draw"));
            Systems.Wrap(HorseSprings.Graphs).Wrap!.BeforeEach(StageOf(springs, "See"));
            Systems.Wrap(HorseSprings.Slots).Wrap!.AfterEach(StageOf(springs, "Feel"));
        });

        var id = kiln.Entities.Create(new(0, 0, 0));
        Assert.NotEqual(0u, pegasus.Footing.Solver);
        var solverBytes = new byte[8];
        MemoryMarshal.Write(solverBytes, pegasus.Footing.Solver);
        kiln.Entities.SetBytes(id, HorseSprings.Mark, solverBytes);
        // The wings keep Generic02..05 while the soles occupy Generic06..09.
        var wingSlots = new HorseSprings.Slotted { Ready = ulong.MaxValue };
        (float Ahead, float Aside)[] pegFeet = [(0.75f, -0.2f), (0.75f, 0.2f), (-0.7f, -0.2f), (-0.7f, 0.2f)];
        for (var i = 0; i < 4; i++)
        {
            wingSlots.All[HorseSprings.Soles + i].At = new(i % 2 == 0 ? -3f : 3f, 2f, 0f);
            wingSlots.All[HorseSprings.Soles + i].Up = Vector3.UnitX;
            Assert.Equal(HorseSprings.Soles + 4 + i, pegasus.Footing.SoleSlot(i));
            var sole = new Vector3(pegFeet[i].Aside, 0.05f, pegFeet[i].Ahead);
            wingSlots.All[pegasus.Footing.SoleSlot(i)].At = sole;
            wingSlots.All[pegasus.Footing.SoleSlot(i)].Up = Vector3.UnitY;
            wingSlots.All[HorseSprings.FootSlot(i)].At = sole;
            wingSlots.All[HorseSprings.FootSlot(i)].Up = Vector3.UnitY;
        }
        var inputBytes = new byte[Unsafe.SizeOf<GraphState>()];

        void SetFrame(uint state, double z, double y, Quaternion turn, bool fillFlightSlots = false)
        {
            Array.Clear(inputBytes);
            MemoryMarshal.AsRef<GraphState>(inputBytes.AsSpan()).State = state;
            if (fillFlightSlots)
            {
                ref var nums = ref MemoryMarshal.AsRef<GraphNumbers>(inputBytes.AsSpan());
                for (uint k = 1; k <= 12; k++) nums.Set(2000 + k, k);
                nums.Set(HorseTurns.Turn, 0.4f);
                nums.Set(AirLooks.Climb, 0.2f);
                nums.Set(HindLegs.TurnName, 0.1f);
                nums.Set(HindLegs.ClimbName, -0.1f);
            }
            var st = new HorseSprings.Stance { Y = (long)(y * HorseSprings.Stance.One), Z = (long)(z * HorseSprings.Stance.One), Turn = turn };
            wingSlots.X = st.X;
            wingSlots.Y = st.Y;
            wingSlots.Z = st.Z;
            kiln.Entities.SetBytes(id, RiderLeans.Input, inputBytes)
                .SetBytes(id, HorseSprings.Drawn, MemoryMarshal.AsBytes([st]))
                .SetBytes(id, HorseSprings.Joints, MemoryMarshal.AsBytes([wingSlots]));
        }

        // 1. Grounded gallop uphill: admitted, preview queried, wing-tip slots never misread as soles!
        var groundPitch = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-15 * Math.PI / 180));
        for (var i = 0; i < 30; i++)
        {
            now += Frame;
            if (i == 15) model = pegasus; // the solver is there before DrawnLooks has seen the model
            var z = i * Frame * 10.0;
            SetFrame(HorseClips.IdOf(Legs.Gallop), z, z * rise, groundPitch);
            kiln.Step(1);
        }
        Assert.True(springs.Has(id));
        Assert.True(probes > 0, "grounded pegasus must query client ground preview");
        var bodies = (IDictionary)typeof(HorseSprings).GetField("_bodies", Any)!.GetValue(springs)!;
        var body = (HorseSprings.Body)bodies[id]!;
        Assert.Equal(30, body.Felt);
        Assert.Equal(0, body.Wrong);

        // 2. Takeoff -> Glide -> Wild Flings -> Landing: zero ground queries, bit-identical Stance in flight, flight slots untouched!
        var flightStates = new[]
        {
            pegasus.Air!.Looks.Of(AirLook.TakeOff).Id,
            pegasus.Air.Looks.Of(AirLook.Glide).Id,
            pegasus.Wild!.Soars!.Flings!.Id,
            pegasus.Air.Looks.Of(AirLook.Landing).Id,
        };
        var bankTurn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.7f) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.5f) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.6f));
        var probesAfterTakeOffSee = 0;
        for (var f = 0; f < 90; f++)
        {
            now += Frame;
            var st = flightStates[Math.Min(flightStates.Length - 1, f / 22)];
            var want = new HorseSprings.Stance { Y = (long)((40 + f * 0.1) * HorseSprings.Stance.One), Z = (long)((10 + f * 0.3) * HorseSprings.Stance.One), Turn = bankTurn };
            SetFrame(st, 10 + f * 0.3, 40 + f * 0.1, bankTurn, fillFlightSlots: true);
            kiln.Step(1);
            if (f == 0) probesAfterTakeOffSee = probes;
            if (f >= 60)
            {
                var drawn = MemoryMarshal.Read<HorseSprings.Stance>(kiln.Entities.GetBytes(id, HorseSprings.Drawn)!);
                Assert.Equal(want.Y, drawn.Y);
                Assert.Equal(want.Turn, drawn.Turn);
                var nums = MemoryMarshal.Read<GraphNumbers>(kiln.Entities.GetBytes(id, RiderLeans.Input)!);
                Assert.Null(nums.Get(HorseSprings.Slope));
                Assert.Equal(-0.1f, nums.Get(HindLegs.ClimbName));
            }
        }
        Assert.Equal(probesAfterTakeOffSee, probes);

        // 3. Touchdown back to trot on ground: ground suspension resumes!
        var probesBeforeLand = probes;
        for (var i = 0; i < 15; i++)
        {
            now += Frame;
            var z = 40 + i * Frame * 4.6;
            SetFrame(HorseClips.IdOf(Legs.Trot), z, z * rise, groundPitch);
            kiln.Step(1);
        }
        Assert.True(probes > probesBeforeLand, "pegasus must resume ground suspension on touchdown");
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
    }

    [Fact]
    public void CustomSoleSlotsReadAlternateGenericSlotsAndIgnoreWingTipSlots()
    {
        var custom = Mount.Read("winged", name => name == "winged"
            ? """{"key": "winged", "like": "pegasus", "order": 9, "coats": [{"key": "winged"}], "skeleton": {"solver": true, "sole_slots": ["Generic06", "Generic07", "Generic08", "Generic09"]}}"""
            : Mounts.Files().GetValueOrDefault(name));
        Assert.NotEqual(0u, custom.Footing.Solver);
        Assert.Equal([22, 23, 24, 25], Enumerable.Range(0, 4).Select(custom.Footing.SoleSlot));

        var body = new HorseSprings.Body();
        body.Is(custom);
        var stance = new HorseSprings.Stance { Y = 10L << 32, Turn = Quaternion.Identity };
        var drawn = body.Draw(stance, 0);
        var slots = new HorseSprings.Slotted { Ready = ulong.MaxValue, X = drawn.X, Y = drawn.Y, Z = drawn.Z };
        (float Ahead, float Aside)[] feet = [(0.75f, -0.2f), (0.75f, 0.2f), (-0.7f, -0.2f), (-0.7f, 0.2f)];
        for (var i = 0; i < 4; i++)
        {
            // Wing tips occupy Generic02..Generic05 (far away, would trigger Wrong if misread as soles!)
            slots.All[HorseSprings.Soles + i].At = new(i % 2 == 0 ? -3f : 3f, 2f, 0f);
            slots.All[HorseSprings.Soles + i].Up = Vector3.UnitX;
            // Real soles live in Generic06..Generic09
            var sole = new Vector3(feet[i].Aside, 0.05f, feet[i].Ahead);
            slots.All[custom.Footing.SoleSlot(i)].At = sole;
            slots.All[custom.Footing.SoleSlot(i)].Up = Vector3.UnitY;
            slots.All[HorseSprings.FootSlot(i)].At = sole + new Vector3(0, 0.06f, 0);
            slots.All[HorseSprings.FootSlot(i)].Up = Vector3.UnitY;
        }
        body.Feel(drawn, slots);
        Assert.Equal(1, body.Felt);
        Assert.Equal(0, body.Wrong);
        Assert.True(body.Strayed < 0.01);
    }

    [Fact]
    public void SolverlessSteadySlopeUsesTrueServerAlongAndStaysFlush()
    {
        var rigid = SolverlessMount();
        Assert.Equal(0u, rigid.Footing.Solver);
        Assert.Equal(1.0, rigid.Footing.ServerAlong);

        var body = new HorseSprings.Body();
        body.Is(rigid);
        var slopeRad = 20 * Math.PI / 180;
        var rise = Math.Tan(slopeRad);
        const double speed = 8.0;

        HorseSprings.Stance drawn = default;
        for (var i = 0; i < 180; i++)
        {
            var t = i * Frame;
            var z = speed * t;
            var y = z * rise;
            var place = new HorseSprings.Stance
            {
                Y = (long)(y * HorseSprings.Stance.One),
                Z = (long)(z * HorseSprings.Stance.One),
                Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)-slopeRad), // server applies 1.0 * 20 deg
            };
            drawn = body.Draw(place, t, (at, _) => G(at.Z * rise));
        }

        var pitchDeg = new HorseSprings.Lie(drawn.Turn).Along * 180 / Math.PI;
        // Must NOT inflate 20 deg to 25 deg (previous Footing.Along=0.8 bug), and rigid body stays flush on steady slope!
        Assert.InRange(pitchDeg, 19.3, 20.7);
        Assert.InRange(body.Slope, 0.76, 0.84);
    }

    [Fact]
    public void EightStrollingMountsShareTheTerrainWorkAndARiderGetsEveryMovingFrame()
    {
        var horse = Mounts.Default;
        var ids = Enumerable.Range(40, 8).Select(i => new EntityId((uint)i)).ToArray();
        var probes = 0;
        EntityId? ridden = null;
        var springs = new HorseSprings(null!)
        {
            MountOf = _ => horse,
            HasRider = id => id == ridden,
            GroundAt = (p, _) => { probes++; return G(p.Z * 0.2); },
        };
        var walk = HorseClips.IdOf(Legs.Walk);
        var place = new HorseSprings.Stance { Turn = Quaternion.Identity };
        var peak = 0;
        for (var i = 0; i <= 60; ++i)
        {
            var before = probes;
            place.Z = (long)(2 * i * Frame * HorseSprings.Stance.One);
            place.Y = place.Z / 5;
            foreach (var id in ids)
            {
                Assert.True(springs.ProcessSee(id, horse.Footing.Solver, walk, i * Frame, out _));
                var drawn = springs.ProcessDraw(id, place, i * Frame)!.Value;
                if (i == 60) Assert.InRange(new HorseSprings.Lie(drawn.Turn).Along, 0.12, 0.26);
            }
            peak = Math.Max(peak, probes - before);
        }
        Assert.InRange(probes, 8 * 9 * 11, 8 * 11 * 12);
        Assert.InRange(peak, 1, 24);

        ridden = ids[0];
        for (var i = 61; i <= 72; ++i)
        {
            var before = probes;
            place.Z = (long)(2 * i * Frame * HorseSprings.Stance.One);
            place.Y = place.Z / 5;
            springs.ProcessDraw(ids[0], place, i * Frame);
            Assert.InRange(probes - before, 11, 12);
        }
        foreach (var id in ids) springs.ProcessDraw(id, place, 74 * Frame);
        var atRest = probes;
        foreach (var id in ids) springs.ProcessDraw(id, place, 84 * Frame);
        Assert.Equal(atRest, probes);
    }

    [Fact]
    public void LeopardLongLeapAndPounceStatesBypassTerrainCorrection()
    {
        var leopard = Mounts.Find("leopard")!;
        Assert.NotEmpty(leopard.CarriedStates);
        var springs = new HorseSprings(null!)
        {
            MountOf = _ => leopard,
            GroundAt = (_, _) => G(0),
        };
        var id = new EntityId(202);
        var leapState = leopard.Leaps!.Flies!.State;
        Assert.True(springs.ProcessSee(id, leopard.Footing.Solver, leapState, 0, out _));

        // Airborne at y = 2.5 m over flat ground y = 0: must follow server Y cleanly and NOT pull down to ground!
        var place = new HorseSprings.Stance { Y = (long)(2.5 * HorseSprings.Stance.One), Turn = Quaternion.Identity };
        var drawn = springs.ProcessDraw(id, place, Frame)!.Value;
        Assert.Equal(2.5, drawn.Y / HorseSprings.Stance.One, 3);
    }

    [Fact]
    public void GraphNumbersFitsAllTwelveEngineSlotsPlusTurnLandsGaitAndSlope()
    {
        var numbers = new GraphNumbers();
        for (uint i = 1; i <= 12; i++) Assert.True(numbers.Set(1000 + i, i));
        Assert.True(numbers.Set(HorseTurns.Turn, 0.25f));
        Assert.True(numbers.Set(HorseTurns.Lands, 1000f));
        Assert.True(numbers.Set(Goes.GaitId, 2.5f));
        Assert.True(numbers.Set(HorseSprings.Slope, 0.6f));
        Assert.Equal(0.6f, numbers.Get(HorseSprings.Slope));
    }

    [Fact]
    public void SmoothMotionEliminates30HzSawtoothAnd100msCatchUpSpike()
    {
        var body = new HorseSprings.Body();
        body.Is(Mounts.Find("horse")!);
        static double Bumps(double z) => z is > 10 and < 14 ? 0.5 * 0.6 * (1 - Math.Cos(2 * Math.PI * (z - 10) / 4)) : 0;

        double prevY = 0, prevVy = 0, peakAy = 0;
        var hasPrev = false;
        var heldPlace = new HorseSprings.Stance { Turn = Quaternion.Identity };
        for (var i = 0; i < 180; i++)
        {
            var t = i * Frame;
            var z = 12.0 * t;
            var y = Bumps(z);
            var slope = Math.Atan((Bumps(z + 0.05) - Bumps(z - 0.05)) / 0.1);
            // 30 Hz repeated updates + a 100 ms stall around z = 12 m (frames 60..65)
            var stalled = i is >= 60 and <= 65;
            if (!stalled && i % 2 == 0)
            {
                heldPlace = new HorseSprings.Stance
                {
                    Y = (long)(y * HorseSprings.Stance.One),
                    Z = (long)(z * HorseSprings.Stance.One),
                    Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-slope * Mounts.Default.Footing.Along)),
                };
            }
            var drawn = body.Draw(heldPlace, t, (at, _) => G(Bumps(at.Z)));
            var dy = drawn.Y / HorseSprings.Stance.One;
            if (hasPrev)
            {
                var vy = (dy - prevY) / Frame;
                var ay = Math.Abs((vy - prevVy) / Frame);
                if (i > 5) peakAy = Math.Max(peakAy, ay);
                prevVy = vy;
            }
            (prevY, hasPrev) = (dy, true);
        }
        // Baseline hit 550 m/s^2 on 30 Hz and 1780 m/s^2 on a 100 ms catch-up!
        Assert.True(peakAy < 150, $"peakAy={peakAy:0.0} m/s^2 should stay calm across 30 Hz and 100 ms stall");
    }

    [Fact]
    public void ClientPreviewRejectsInvalidOrMissingCellsAndZeroQueriesAtRest()
    {
        var body = new HorseSprings.Body();
        body.Is(Mounts.Find("leopard")!);
        var calls = 0;
        GroundHeightReading? Probe(WorldPosition p, double d) { calls++; return G(0); }

        var place = new HorseSprings.Stance { Y = 10L << 32, Turn = Quaternion.Identity };
        // Standing still: 0 client ground queries!
        for (var i = 0; i < 10; i++) body.Draw(place, i * Frame, Probe);
        Assert.Equal(0, calls);

        // Bridge/prop mismatch (terrain 3 m below server Y): SamplePreview rejects and returns null!
        var pv = HorseSprings.Body.SamplePreview(0, 10, 0, 0, 12, Mounts.Default.Footing, (_, _) => G(7.0), out _);
        Assert.Null(pv);

        // Unloaded cell: rejected and returns null!
        var pvMissing = HorseSprings.Body.SamplePreview(0, 10, 0, 0, 12, Mounts.Default.Footing, (_, _) => new GroundHeightReading(false, "NotLoaded", false, 0), out _);
        Assert.Null(pvMissing);
    }

    [Fact]
    public void WideStanceReadsBothSidesOfEachRowAndRejectsMissingSupport()
    {
        var footing = Mounts.Find("scorpion")!.Footing;
        List<WorldPosition> points = [];
        var plane = HorseSprings.Body.SamplePreview(0, 0, 0, Math.PI / 2, 0, footing, (p, _) =>
        {
            points.Add(p);
            return G(0.25 * p.X + 0.12 * p.Z);
        }, out var count);
        Assert.Equal(11, count);
        Assert.Equal(0, plane!.Value.Height, 6);
        Assert.Equal(Math.Atan(0.25), plane.Value.Slope, 6);
        Assert.Equal(Math.Atan(-0.12), plane.Value.RollSlope, 6);
        Assert.Contains(points, p => p.Z > 1.8 && p.X < -1);
        Assert.Contains(points, p => p.Z < -1.5 && p.X > 1.9);
        Assert.Null(HorseSprings.Body.SamplePreview(0, 0, 0, 0, 0, footing, (p, _) => p.X > 1.8 ? null : G(0), out _));
    }

    [Fact]
    public void HeldTransformsKeepTheTerrainPlaneWithoutReadingItTwice()
    {
        var crest = HillsBench.AllProfiles().Single(p => p.Name == "sharp-crest");
        foreach (var a in HillsBench.Animals().Where(a => a.Key is "horse" or "leopard"))
        {
            var result = HillsBench.Run(crest, a, HillsBench.BenchGait.Gallop, new() { ServerEveryFrames = 2 }).Summary;
            Assert.True(result.PeakTiltRate <= 45, result.ToString());
            Assert.True(result.PeakTiltAccel < 250, result.ToString());
            Assert.True(result.PeakSeatAy < 65, result.ToString());
            Assert.InRange(result.ClientQueriesPerStep, 5.0, 6.2);
        }
    }

    [Fact]
    public void LieRoundTripsBothAlongAndAcrossTiltsAndPreservesHeading()
    {
        for (var i = 0; i < 60; i++)
        {
            var yaw = i * 0.41 - 12;
            var q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)yaw);
            var lie = new HorseSprings.Lie(q);
            var along = Math.Sin(i * 0.7) * 0.45;
            var across = Math.Cos(i * 1.1) * 0.30;
            var back = new HorseSprings.Lie(lie.With(along, across));
            Assert.Equal(along, back.Along, 4);
            Assert.Equal(across, back.Across, 4);
            Assert.Equal(0, Math.IEEERemainder(lie.Heading - back.Heading, 2 * Math.PI), 4);
        }
    }

    [Fact]
    public void BareGraphSolverIdMatchesMainMountSolver()
    {
        var custom = Mount.Read("winged", name => name == "winged"
            ? """{"key": "winged", "like": "pegasus", "order": 9, "coats": [{"key": "winged"}], "skeleton": {"solver": true, "sole_slots": ["Generic06", "Generic07", "Generic08", "Generic09"]}}"""
            : Mounts.Files().GetValueOrDefault(name));
        var mainHash = Fnv1a("kiln-warhorse.pegasus-moves.feet");
        var bareHash = Fnv1a("kiln-warhorse.pegasus-bare.feet");
        Assert.Equal(mainHash, custom.Footing.Solver);
        Assert.True(custom.Footing.MatchesSolver(mainHash));
        Assert.True(custom.Footing.MatchesSolver(bareHash));
        Assert.Same(Mounts.Find("pegasus"), Mounts.OfSolver(bareHash));
        Assert.False(custom.Footing.MatchesSolver(0));
        Assert.False(custom.Footing.MatchesSolver(123456u));

        static uint Fnv1a(string text)
        {
            var h = 0x811C9DC5u;
            foreach (var b in System.Text.Encoding.UTF8.GetBytes(text)) h = unchecked((h ^ b) * 0x01000193u);
            return h;
        }
    }

    private static double RoughSurface(string kind, double x, double z, bool voxel)
    {
        var h = 0.0;
        if (kind == "stones" && !voxel)
        {
            (double U, double V, double R, double B)[] stones = [(0, 2, .31, .10), (.22, 4, .43, .20), (-.08, 6, .43, .30), (.18, 8.5, .47, .40), (-.14, 11, .52, .50)];
            foreach (var (u, v, r, b) in stones)
            {
                var d = 1 - Math.Pow((x - u) / r, 2) - Math.Pow((z - v) / r, 2);
                if (d > 0) h = Math.Max(h, b * Math.Sqrt(d));
            }
        }
        else if (kind == "logs" && !voxel)
        {
            (double V, double R)[] logs = [(2, .05), (5, .12), (9, .21), (12, .09)];
            foreach (var (v, r) in logs)
            {
                var d = r * r - Math.Pow(z - v - .23 * x, 2);
                if (d > 0) h = Math.Max(h, 2 * Math.Sqrt(d));
            }
        }
        else if (kind == "prop_ledge" && !voxel) h = 0.50 * Math.Clamp((z - 6) / 0.06, 0, 1);
        else if (kind == "bumps")
        {
            (double V, double R, double B)[] bumps = [(1.7, 1.4, .3), (4.2, 1.1, .48), (7.3, 1.8, .8), (11.3, 1.9, .47)];
            foreach (var (v, r, b) in bumps) h += b * 0.5 * (1 + Math.Cos(Math.PI * Math.Clamp((z - v) / r, -1, 1)));
        }
        else if (kind == "ledge") h = 0.50 * Math.Clamp((z - 6) / 0.06, 0, 1);
        else if (kind == "dune") { var s = Math.Sin(Math.PI * Math.Clamp(z / 14, 0, 1)); h = 2.2 * s * s; }
        else if (kind == "across") { var s = Math.Sin(Math.PI * Math.Clamp(z / 14, 0, 1)); h = Math.Clamp(x, -3, 3) * Math.Tan(17 * Math.PI / 180) * s * s; }
        else if (kind == "slope") h = Math.Tan(20 * Math.PI / 180) * Math.Max(0, z - 3);
        return h;
    }

    private sealed record CalmMetrics(double MaxPitchDeg, double MaxPitchRate, double MaxPitchAccel, double MaxRollDeg, double MaxRollRate, double MaxRollAccel, double SeatRange, double MaxSeatAccel, double MaxCamAccel, double Stone30SeatRange, double Ledge10To90);

    private static CalmMetrics RunRoughRide(Mount mount, string ground, double speed, bool dropout = false, bool noPreview = false)
    {
        var body = new HorseSprings.Body();
        body.Is(mount);
        var frames = (int)Math.Round(60 * (1 + 17 / speed + 0.55));
        var half = (frames + 1) / 2;
        var rootY = new double[half];
        var rootZ = new double[half];
        var rootP = new double[half];
        var rootR = new double[half];
        var alongScale = mount.Footing.ServerAlong;
        for (var j = 0; j < half; j++)
        {
            var z = (2 * j / 60.0 - 1.0) * speed;
            rootZ[j] = z;
            rootY[j] = RoughSurface(ground, 0, z, false);
            var p = Math.Atan2(RoughSurface(ground, 0, z + 0.42, false) - RoughSurface(ground, 0, z - 0.42, false), 0.84) * alongScale;
            var r = Math.Atan2(RoughSurface(ground, 0.38, z, false) - RoughSurface(ground, -0.38, z, false), 0.76) * mount.Footing.Across;
            if (j == 0) (rootP[0], rootR[0]) = (p, r);
            else
            {
                var k = Math.Exp(-16.0 / 30.0);
                rootP[j] = p + (rootP[j - 1] - p) * k;
                rootR[j] = r + (rootR[j - 1] - r) * k;
            }
        }
        var late = 2 * (int)((1 + 6.15 / speed) * 30);
        var seat = mount.Times.Seat.Position;
        var cam = SaddlePolicy.Steady(BodyFraming.Orbit(default, mount.CameraBounds, 1f, viewAngleDegrees: 55));

        List<double> pitches = [], rolls = [], seatYs = [], camYs = [], zs = [];
        for (var i = 0; i < frames; i++)
        {
            var src = i >= late && i < late + 4 ? (late - 1) / 2 : i / 2;
            var (y, z, p, r) = (rootY[src], rootZ[src], rootP[src], rootR[src]);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)-p) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)r);
            var stance = new HorseSprings.Stance { Y = (long)(y * HorseSprings.Stance.One), Z = (long)(z * HorseSprings.Stance.One), Turn = turn };
            var hide = noPreview || dropout && z is >= 5 and <= 9;
            Func<WorldPosition, double, GroundHeightReading?>? probe = hide ? null : (at, _) => G(RoughSurface(ground, at.X, at.Z, true));
            var drawn = body.Draw(stance, i * Frame, probe);
            var lie = new HorseSprings.Lie(drawn.Turn);
            var dy = drawn.Y / HorseSprings.Stance.One;
            var (sp, cp) = Math.SinCos(lie.Along);
            var cr = Math.Cos(lie.Across);
            var sy = dy + seat.Y * cp * cr + seat.Z * sp;
            var cy = dy + cam.OffsetWorldY + cam.OffsetLocal.Y * cp * cr + cam.OffsetLocal.Z * sp;
            if (z is >= -1 and <= 16)
            {
                pitches.Add(lie.Along * 180 / Math.PI);
                rolls.Add(lie.Across * 180 / Math.PI);
                seatYs.Add(sy);
                camYs.Add(cy);
                zs.Add(z);
            }
        }

        static (double Max, double Rate, double Accel) Stats(List<double> xs, bool range)
        {
            double max = range ? xs.Max() - xs.Min() : xs.Max(Math.Abs), maxV = 0, maxA = 0, prevV = 0;
            for (var i = 1; i < xs.Count; i++)
            {
                var v = (xs[i] - xs[i - 1]) * 60;
                maxV = Math.Max(maxV, Math.Abs(v));
                if (i > 1) maxA = Math.Max(maxA, Math.Abs((v - prevV) * 60));
                prevV = v;
            }
            return (max, maxV, maxA);
        }

        var (pm, pr, pa) = Stats(pitches, false);
        var (rm, rr, ra) = Stats(rolls, false);
        var (sm, _, sa) = Stats(seatYs, true);
        var (_, _, ca) = Stats(camYs, true);

        var stone30 = 0.0;
        if (ground == "stones")
        {
            var win = seatYs.Where((_, i) => zs[i] is >= 5 and <= 7.5).ToList();
            if (win.Count > 1) stone30 = win.Max() - win.Min();
        }
        var ledge1090 = 0.0;
        if (ground is "ledge" or "prop_ledge")
        {
            var i10 = seatYs.FindIndex(v => v >= seatYs[0] + 0.05);
            var i90 = seatYs.FindIndex(v => v >= seatYs[0] + 0.45);
            if (i10 >= 0 && i90 > i10) ledge1090 = (i90 - i10) / 60.0;
        }
        return new(pm, pr, pa, rm, rr, ra, sm, sa, ca, stone30, ledge1090);
    }

    [Fact]
    public void CalmBackMeetsTargetsAcrossAllSevenMountsAndRoughGrounds()
    {
        foreach (var mount in Mounts.All)
        {
            var topSpeed = mount.Reins.Gallop;

            var level = RunRoughRide(mount, "level", topSpeed);
            Assert.Equal(0, level.MaxPitchDeg, 6);
            Assert.Equal(0, level.MaxRollDeg, 6);
            Assert.Equal(0, level.SeatRange, 6);

            foreach (var rough in (string[])["stones", "logs", "ledge", "prop_ledge", "bumps"])
            {
                var r = RunRoughRide(mount, rough, topSpeed);
                Assert.True(r.MaxPitchDeg <= 3.0, $"{mount.Key} {rough}: pitch {r.MaxPitchDeg:0.00} deg > 3");
                Assert.True(r.MaxPitchRate <= 12.0, $"{mount.Key} {rough}: pitchRate {r.MaxPitchRate:0.0} deg/s > 12");
                Assert.True(r.MaxPitchAccel < 250.0, $"{mount.Key} {rough}: pitchAccel {r.MaxPitchAccel:0.0} deg/s2 >= 250");
                Assert.True(r.MaxRollRate <= 12.0, $"{mount.Key} {rough}: rollRate {r.MaxRollRate:0.0} deg/s > 12");
                Assert.True(r.MaxRollAccel < 120.0, $"{mount.Key} {rough}: rollAccel {r.MaxRollAccel:0.0} deg/s2 >= 120");
                if (rough == "stones" && topSpeed >= 7.5)
                    Assert.True(r.Stone30SeatRange <= 0.06, $"{mount.Key} 0.3m stone moved seat {r.Stone30SeatRange * 100:0.0} cm");
                if (rough is "ledge" or "prop_ledge" && topSpeed >= 7.5)
                    Assert.InRange(r.Ledge10To90, 0.35, 0.75);
            }

            var slope = RunRoughRide(mount, "slope", topSpeed);
            Assert.True(slope.MaxPitchRate <= 45.0, $"{mount.Key} slope: pitchRate {slope.MaxPitchRate:0.0} > 45");
            Assert.True(slope.MaxPitchAccel < 250.0, $"{mount.Key} slope: pitchAccel {slope.MaxPitchAccel:0.0} >= 250");

            var dune = RunRoughRide(mount, "dune", topSpeed);
            Assert.True(dune.MaxPitchRate <= 45.0, $"{mount.Key} dune: pitchRate {dune.MaxPitchRate:0.0} > 45");
            Assert.True(dune.MaxPitchAccel < 250.0, $"{mount.Key} dune: pitchAccel {dune.MaxPitchAccel:0.0} >= 250");

            var across = RunRoughRide(mount, "across", topSpeed);
            Assert.True(across.MaxRollDeg > 2.5, $"{mount.Key} across: roll {across.MaxRollDeg:0.00} should follow cross-slope");
            Assert.True(across.MaxRollRate <= 18.0, $"{mount.Key} across: rollRate {across.MaxRollRate:0.0} > 18");
            Assert.True(across.MaxRollAccel < 100.0, $"{mount.Key} across: rollAccel {across.MaxRollAccel:0.0} >= 100");
            Assert.True(across.MaxPitchDeg < 0.1, $"{mount.Key} across: pitch {across.MaxPitchDeg:0.00} should stay level");
        }
    }

    [Fact]
    public void LevelGallopStaysExactWhileWaitingForTheFirstGroundReading()
    {
        var springs = new BodySprings(Mounts.Default.Footing);
        for (var i = 0; i < 45; i++)
        {
            var moved = i % 2 == 0 ? 0.4 : 0;
            springs.Step(Frame, 12, 0, 0, moved, false, moved == 0,
                i < 10 ? null : new GroundPreview(12, 0, 0), smoothMotion: true);
            springs.Feel([new(0.78, 0.2, 0.01, 0.18), new(-0.60, -0.2, 0, 0.11)], 0);
            Assert.Equal(12, springs.Height);
            Assert.Equal(0, springs.Tilt);
            Assert.Equal(0, springs.Roll);
        }
    }

    [Theory]
    [InlineData("horse")]
    [InlineData("pegasus")]
    public void SlowHoovesCanReachOverMoundsWithoutRidingUpOnLooseStones(string key)
    {
        var mount = Mounts.Find(key)!;
        foreach (var speed in new[] { mount.Reins.Walk, mount.Reins.Trot })
        {
            var bumps = RunRoughRide(mount, "bumps", speed);
            Assert.True(bumps.MaxPitchRate <= 20 && bumps.MaxPitchAccel < 100, $"{key} at {speed} on mounds: {bumps}");
            Assert.True(bumps.SeatRange < 0.45, $"{key} at {speed} needs bend left in the legs: {bumps}");
            var stones = RunRoughRide(mount, "stones", speed);
            Assert.True(stones.SeatRange < 0.07 && stones.MaxPitchDeg < 0.01, $"{key} at {speed} on stones: {stones}");
            var level = RunRoughRide(mount, "level", speed);
            Assert.Equal(0, level.SeatRange);
            Assert.Equal(0, level.MaxPitchDeg);
        }
    }

    /// <summary>Legs that go out to the side reach only so far down. With a quarter of a slope across, as a horse leans, the downhill feet of these three hung 10 to 14 cm over ground
    /// that falls by 25 degrees, and 25 to 50 cm at 35 (measured with Kiln's own leg solver); the uphill ones were pressed into it. So their bodies take half of it, as calmly as before.</summary>
    [Theory]
    [InlineData("croc", 0.5)]
    [InlineData("turtle", 0.5)]
    [InlineData("scorpion", 0.5)]
    [InlineData("horse", 0.25)]
    [InlineData("pegasus", 0.25)]
    [InlineData("fox", 0.25)]
    [InlineData("leopard", 0.25)]
    public void WideAnimalsLeanWithASlopeAcrossAndTheOthersKeepTheirBackLevel(string key, double share)
    {
        const double steep = 25 * Math.PI / 180;
        foreach (var side in (double[])[1, -1])
        {
            var mount = Mounts.Find(key)!;
            var body = new HorseSprings.Body();
            body.Is(mount);
            var (now, last, fastest) = (0.0, double.NaN, 0.0);
            HorseSprings.Stance drawn = default;
            // From level ground onto the slope, and along it.
            double Ground(double x, double z) => side * x * Math.Tan(steep) * Math.Clamp((z - 6) / 4, 0, 1);
            for (var i = 0; i < 360; i++, now += 1.0 / 60)
            {
                var z = 6 * now;
                var slope = Math.Atan(side * Math.Tan(steep) * Math.Clamp((z - 6) / 4, 0, 1));
                var place = new HorseSprings.Stance { Y = 0, Z = (long)(z * HorseSprings.Stance.One), Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(slope * mount.Footing.Across)) };
                drawn = body.Draw(place, 10 + now, (p, _) => G(Ground(p.X, p.Z)));
                var roll = Math.Asin(Vector3.Transform(Vector3.UnitX, drawn.Turn).Y) * 180 / Math.PI;
                if (!double.IsNaN(last)) fastest = Math.Max(fastest, Math.Abs(roll - last) * 60);
                last = roll;
            }
            Assert.InRange(last * side, 25 * share - 0.3, 25 * share + 0.3);
            Assert.True(fastest <= mount.Footing.MaxRollRate + 0.5, $"{key}: leans by {fastest:0.0} degrees a second");
            Assert.InRange((double)drawn.Y / HorseSprings.Stance.One, -0.12, 0.05);
        }
    }

    [Fact]
    public void PreviewDropoutAndNoPreviewFallbackBlendSmoothlyWithoutAngleSpikes()
    {
        var horse = Mounts.Find("horse")!;
        var slopeDrop = RunRoughRide(horse, "slope", horse.Reins.Gallop, dropout: true);
        Assert.True(slopeDrop.MaxPitchRate <= 45.0 && slopeDrop.MaxPitchAccel < 250.0, $"slope dropout: {slopeDrop}");

        var stonesNoPv = RunRoughRide(horse, "stones", horse.Reins.Gallop, noPreview: true);
        Assert.True(stonesNoPv.MaxPitchDeg <= 3.0 && stonesNoPv.MaxPitchRate <= 12.0 && stonesNoPv.MaxPitchAccel < 250.0, $"stones no-pv: {stonesNoPv}");
        Assert.True(stonesNoPv.MaxRollRate <= 12.0 && stonesNoPv.MaxRollAccel < 100.0, $"stones no-pv roll: {stonesNoPv}");
        Assert.True(stonesNoPv.Stone30SeatRange <= 0.06, $"stones no-pv 0.3m stone: {stonesNoPv.Stone30SeatRange * 100:0.1} cm");

        var acrossNoPv = RunRoughRide(horse, "across", horse.Reins.Gallop, noPreview: true);
        Assert.True(acrossNoPv.MaxRollDeg > 2.0 && acrossNoPv.MaxRollRate <= 12.0 && acrossNoPv.MaxRollAccel < 100.0, $"across no-pv: {acrossNoPv}");
    }

    [Fact]
    public void ForeFootPropMemoryLiftsGentlyWithoutTiltingOrJerking()
    {
        var springs = new BodySprings(Mounts.Default.Footing);
        var pvFlat = new GroundPreview(0, 0, 0);
        var peakH = 0.0;
        var peakTiltDeg = 0.0;
        for (var i = 0; i < 90; i++)
        {
            var moved = i % 2 == 0 ? 0.30 : 0;
            springs.Step(Frame, 0, 0, 0, moved, false, false, pvFlat, smoothMotion: true);
            // Fore feet step onto a 0.36 m solid rock for 5 frames while voxel ground stays flat
            var rock = i is >= 20 and < 25 ? 0.36 : 0.0;
            springs.Feel([new(0.75, -0.2, rock, 0.05), new(0.75, 0.2, rock, 0.05), new(-0.7, -0.2, 0, 0.05), new(-0.7, 0.2, 0, 0.05)], 0);
            peakH = Math.Max(peakH, springs.Height);
            peakTiltDeg = Math.Max(peakTiltDeg, Math.Abs(springs.Tilt) * 180 / Math.PI);
        }
        // Gently lifts body a few cm for belly clearance and fades back, with zero pitch kick!
        Assert.InRange(peakH, 0.015, 0.08);
        Assert.True(peakTiltDeg < 0.05, $"fore-foot prop memory must not tilt back; got {peakTiltDeg:0.00} deg");
        Assert.True(springs.Height < 0.01, "fore-foot prop lift must decay cleanly after passing rock");
    }

    /// <summary>On a slope the lower pair can find no ground. Its hooves then stay near their place in the clip, not exactly at it: the body must lie down on the slope all the same.</summary>
    [Theory]
    [InlineData(-0.0075), InlineData(0), InlineData(0.004), InlineData(0.008), InlineData(0.012), InlineData(0.02)]
    public void HoovesThatFoundNothingDoNotHoldTheBodyLevelOnASlope(double says)
    {
        foreach (var key in (string[])["horse", "pegasus", "fox", "leopard", "croc", "turtle", "scorpion"])
            foreach (var slope in (double[])[25, -25])
            {
                var footing = Mounts.Find(key)!.Footing;
                var springs = new BodySprings(footing);
                var rise = Math.Tan(slope * Math.PI / 180);
                for (var i = 0; i < 600; i++)
                {
                    springs.Step(Frame, 0, slope * Math.PI / 180 * footing.Along, 0, false, i > 0, null, smoothMotion: true);
                    springs.Feel([.. new[] { footing.ForeRow, footing.ForeRow, footing.HindRow, footing.HindRow }.Select((z, n) =>
                    {
                        var ground = z * rise - springs.Height - z * Math.Tan(springs.Tilt);
                        return new Hoof(z, n % 2 == 0 ? -0.2 : 0.2, ground < -0.004 ? says : ground);
                    })], 0);
                }
                var tilt = springs.Tilt * 180 / Math.PI / slope;
                Assert.True(tilt is > 0.68 and < 1.02, $"{key} on {slope} degrees, the low hooves say {says}: it lies {tilt:0.00} of the slope");
            }
    }

    [Fact]
    public void LevelMotionWithSwingingFeetStaysFlatAndKeepsRiderJumpHandoff()
    {
        var now = new BodySprings();
        var minLandingDip = 0.0;
        for (var i = 0; i < 300; i++)
        {
            var air = i is >= 120 and < 168;
            var y = air ? Math.Max(0, 2 - 12.5 * Math.Pow((i - 144) * Frame, 2)) : 0;
            var move = i % 2 == 0 ? 0.28 : 0;
            now.Step(Frame, y, 0, 0, move, air, move == 0, air ? null : new GroundPreview(0, 0, 0), smoothMotion: true);
            if (i < 120)
            {
                // Drawn pose minus server pose = 0 on level ground with swinging hooves (clip gait untouched).
                Assert.Equal(0, now.Height);
                Assert.Equal(0, now.Tilt);
                Assert.Equal(0, now.Roll);
            }
            else if (air)
            {
                // Rider jump handoff follows the server arc directly with zero stale ground drift.
                Assert.Equal(y, now.Height, 6);
                Assert.Equal(0, now.Tilt, 6);
                Assert.Equal(0, now.Roll, 6);
            }
            else
            {
                minLandingDip = Math.Min(minLandingDip, now.Height);
                if (i >= 250)
                {
                    Assert.InRange(now.Height, -1e-3, 1e-3);
                    Assert.Equal(0, now.Tilt, 6);
                    Assert.Equal(0, now.Roll, 6);
                }
            }
            Hoof[] hooves = [new(0.75, 0.2, 0.02, 0.3), new(0.75, -0.2, 0.01), new(-0.7, 0.2, -0.01), new(-0.7, -0.2, 0)];
            now.Feel(hooves, 0);
        }
        Assert.InRange(minLandingDip, -0.15, -0.01);

        // Same check through Body.Draw + Feel: drawn Stance equals server Stance to the bit while swinging hooves are felt (clip slots never written).
        var body = new HorseSprings.Body();
        body.Is(Mounts.Default);
        for (var i = 0; i < 60; i++)
        {
            var z = ((i + 1) / 2) * 0.40;
            var place = new HorseSprings.Stance { Y = 12L << 32, Z = (long)(z * HorseSprings.Stance.One), Turn = Quaternion.Identity };
            var drawn = body.Draw(place, i * Frame, (_, _) => G(12.0));
            Assert.Equal(place.X, drawn.X);
            Assert.Equal(place.Y, drawn.Y);
            Assert.Equal(place.Z, drawn.Z);
            Assert.Equal(place.Turn, drawn.Turn);
            var slots = new HorseSprings.Slotted { Ready = ulong.MaxValue, X = drawn.X, Y = drawn.Y, Z = drawn.Z };
            (float Ahead, float Aside, float Higher, float Lift)[] swing = [(0.75f, -0.2f, 0.02f, 0.3f), (0.75f, 0.2f, 0.01f, 0.05f), (-0.7f, -0.2f, -0.01f, 0.05f), (-0.7f, 0.2f, 0f, 0.05f)];
            for (var f = 0; f < 4; f++)
            {
                var sole = new Vector3(swing[f].Aside, swing[f].Lift, swing[f].Ahead);
                slots.All[HorseSprings.SoleSlot(f)].At = sole;
                slots.All[HorseSprings.SoleSlot(f)].Up = Vector3.UnitY;
                slots.All[HorseSprings.FootSlot(f)].At = sole + new Vector3(0, swing[f].Higher, 0);
                slots.All[HorseSprings.FootSlot(f)].Up = Vector3.UnitY;
            }
            var beforeSlots = slots;
            body.Feel(drawn, slots);
            Assert.Equal(beforeSlots.Ready, slots.Ready);
            for (var f = 0; f < 4; f++)
            {
                Assert.Equal(beforeSlots.All[HorseSprings.SoleSlot(f)].At, slots.All[HorseSprings.SoleSlot(f)].At);
                Assert.Equal(beforeSlots.All[HorseSprings.FootSlot(f)].At, slots.All[HorseSprings.FootSlot(f)].At);
            }
        }
    }

    [Fact]
    public void LegacySmoothMotionFalseKeepsOriginalSolverTraceOnLevelAndJump()
    {
        var a = new BodySprings();
        var b = new BodySprings();
        for (var i = 0; i < 300; i++)
        {
            var air = i is >= 120 and < 168;
            var y = air ? Math.Max(0, 2 - 12.5 * Math.Pow((i - 144) * Frame, 2)) : 0;
            var move = i % 2 == 0 ? 0.28 : 0;
            a.Step(Frame, y, 0, move, air, move == 0);
            b.Step(Frame, y, 0, 0, move, air, move == 0, preview: null, smoothMotion: false);
            Assert.Equal(a.Height, b.Height);
            Assert.Equal(a.Tilt, b.Tilt);
            Hoof[] hooves = [new(0.75, 0.2, 0.02, 0.3), new(0.75, -0.2, 0.01), new(-0.7, 0.2, -0.01), new(-0.7, -0.2, 0)];
            a.Feel(hooves, 0);
            b.Feel(hooves, 0);
        }
    }

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static EntityViewHandler StageOf(object target, string name) =>
        target.GetType().GetMethod(name, Any)!.CreateDelegate<EntityViewHandler>(target);

    [Fact]
    public void RealStagesGuardMissingComponentsAndIsolateCreatureFaults()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var now = 10.0;
        var horse = Mounts.Find("horse")!;
        var solverless = SolverlessMount();
        var mounts = new Dictionary<EntityId, Mount?>();
        var badId = EntityId.None;

        var springs = kiln.As(mod, () => new HorseSprings(mod.Context.Log)
        {
            Clock = () => now,
            GroundAt = (_, _) => G(0),
            MountOf = id => id == badId ? throw new InvalidOperationException("boom on one creature") : mounts.GetValueOrDefault(id),
        });
        var prompts = kiln.As(mod, () => new PromptPlaces(mod.Context.Log, id => mounts.GetValueOrDefault(id), _ => false, _ => PromptPart.Saddle)
        {
            Clock = () => now,
        });

        var graph = new byte[Unsafe.SizeOf<GraphState>()];
        MemoryMarshal.AsRef<GraphState>(graph.AsSpan()).State = HorseClips.IdOf(Legs.Gallop);
        var solverBytes = new byte[8];
        MemoryMarshal.Write(solverBytes, horse.Footing.Solver);
        var sloped = new HorseSprings.Stance { X = 0, Y = 0, Z = 0, Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -10 * MathF.PI / 180) };
        var slots = new HorseSprings.Slotted { Ready = ulong.MaxValue };
        var pic = new PromptPlaces.Picture { Stance = sloped, Scale = Vector3.One };
        var offsets = new PromptPlaces.Offsets { OnIt = new(0, 0.8f, 0), Turn = Quaternion.Identity };

        // Register programs with optional components matching Enshrouded so missing components enter the stages directly.
        kiln.Programs.Add(HorseSprings.Graphs, new() { ReadOptional = [HorseSprings.Mark], WriteOptional = [RiderLeans.Input] });
        kiln.Programs.Add("render_transform", new() { WriteOptional = [HorseSprings.Drawn] });
        kiln.Programs.Add(HorseSprings.Slots, new() { ReadOptional = [HorseSprings.Mark, HorseSprings.Drawn, HorseSprings.Joints] });
        kiln.Programs.Add(PromptPlaces.Program, new() { ReadOptional = [PromptPlaces.Drawn], WriteOptional = [PromptPlaces.Component, RiderLeans.Input] });

        // Wire the REAL stage delegates without WhenArchetype so creatures missing EVERY component actually invoke See/Draw/Feel/Place.
        kiln.As(mod, () =>
        {
            Systems.Wrap("render_transform").Wrap!.AfterEach(StageOf(springs, "Draw"));
            Systems.Wrap(HorseSprings.Graphs).Wrap!.BeforeEach(StageOf(springs, "See"));
            Systems.Wrap(HorseSprings.Slots).Wrap!.AfterEach(StageOf(springs, "Feel"));
            Systems.Wrap(PromptPlaces.Program).Wrap!.BeforeEach(StageOf(prompts, "Place"));
        });

        // 1. Healthy horse with all components
        var goodHorse = kiln.Entities.Create(new(0, 0, 0));
        mounts[goodHorse] = horse;
        kiln.Entities.SetBytes(goodHorse, HorseSprings.Mark, solverBytes)
            .SetBytes(goodHorse, RiderLeans.Input, graph)
            .SetBytes(goodHorse, HorseSprings.Drawn, MemoryMarshal.AsBytes([pic]))
            .SetBytes(goodHorse, HorseSprings.Joints, MemoryMarshal.AsBytes([slots]))
            .SetBytes(goodHorse, PromptPlaces.Component, MemoryMarshal.AsBytes([offsets]));

        // 2. Creature lacking Mark (exact failure mode of entity 6895 in a player's log)
        var noMark = kiln.Entities.Create(new(2, 0, 0));
        mounts[noMark] = solverless;
        kiln.Entities.SetBytes(noMark, RiderLeans.Input, graph)
            .SetBytes(noMark, HorseSprings.Drawn, MemoryMarshal.AsBytes([pic]));

        // 3. Creature lacking RiderLeans.Input (would throw in See without Has)
        var noInput = kiln.Entities.Create(new(4, 0, 0));
        kiln.Entities.SetBytes(noInput, HorseSprings.Mark, solverBytes);

        // 4. Tracked solver horse lacking Drawn (would throw in Draw & Feel without Has)
        var noDrawn = kiln.Entities.Create(new(6, 0, 0));
        mounts[noDrawn] = horse;
        kiln.Entities.SetBytes(noDrawn, HorseSprings.Mark, solverBytes)
            .SetBytes(noDrawn, RiderLeans.Input, graph)
            .SetBytes(noDrawn, HorseSprings.Joints, MemoryMarshal.AsBytes([slots]))
            .SetBytes(noDrawn, PromptPlaces.Component, MemoryMarshal.AsBytes([offsets]));

        // 5. Tracked solver horse lacking Joints (would throw in Feel without Has)
        var noJoints = kiln.Entities.Create(new(8, 0, 0));
        mounts[noJoints] = horse;
        kiln.Entities.SetBytes(noJoints, HorseSprings.Mark, solverBytes)
            .SetBytes(noJoints, RiderLeans.Input, graph)
            .SetBytes(noJoints, HorseSprings.Drawn, MemoryMarshal.AsBytes([pic]));

        // 6. Mount lacking UiOffsets (would throw in PromptPlaces.Place without Has)
        var noOffsets = kiln.Entities.Create(new(10, 0, 0));
        mounts[noOffsets] = horse;
        kiln.Entities.SetBytes(noOffsets, PromptPlaces.Drawn, MemoryMarshal.AsBytes([pic]))
            .SetBytes(noOffsets, RiderLeans.Input, graph);

        // 7. Creature whose handler throws: must cost ONLY that creature, logged once, never disabling the stage!
        badId = kiln.Entities.Create(new(12, 0, 0));
        kiln.Entities.SetBytes(badId, HorseSprings.Mark, solverBytes)
            .SetBytes(badId, RiderLeans.Input, graph)
            .SetBytes(badId, HorseSprings.Drawn, MemoryMarshal.AsBytes([pic]));

        for (var i = 0; i < 6; i++)
        {
            now += Frame;
            kiln.Step(1);
        }

        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.True(springs.Has(goodHorse));
        Assert.True(springs.Has(noMark));
        Assert.False(springs.Has(badId));
        var slopeWritten = MemoryMarshal.Read<GraphNumbers>(kiln.Entities.GetBytes(goodHorse, RiderLeans.Input)!).Get(HorseSprings.Slope);
        Assert.NotNull(slopeWritten);
        Assert.True(slopeWritten > 0.3f, $"healthy horse must still get slope input; got {slopeWritten}");
        var logs = kiln.DumpLogs();
        var warnLines = logs.Split('\n').Count(l => l.Contains($"Horse suspension skipped {badId} in See", StringComparison.Ordinal));
        Assert.Equal(1, warnLines);
    }

    /// <summary>The round of the screen, and the step of the tick thread after it.</summary>
    private static void RoundAndStep(HorseSprings springs)
    {
        springs.Round();
        springs.Tick();
    }

    [Fact]
    public void DisabledStageIsReinstalledAndStaleArchetypeCacheRecoversReturningMount()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var now = 100.0;
        var horse = Mounts.Find("horse")!;
        var mounts = new Dictionary<EntityId, Mount?>();
        var visible = new List<EntityId>();

        kiln.Programs.Add("render_transform", new() { WriteOptional = [HorseSprings.Drawn] });
        kiln.Programs.Add("render_transform_with_teleport", new() { WriteOptional = [HorseSprings.Drawn] });
        kiln.Programs.Add(HorseSprings.Slots, new() { ReadOptional = [HorseSprings.Mark, HorseSprings.Drawn, HorseSprings.Joints] });
        kiln.Programs.Add(HorseSprings.Graphs, new() { ReadOptional = [HorseSprings.Mark], WriteOptional = [RiderLeans.Input] });

        var springs = kiln.As(mod, () => new HorseSprings(mod.Context.Log)
        {
            Clock = () => now,
            WrapWorld = WorldKind.Server,
            MountOf = id => mounts.GetValueOrDefault(id),
            VisibleMounts = () => visible,
            GroundAt = (_, _) => G(0),
        });

        var graph = new byte[Unsafe.SizeOf<GraphState>()];
        MemoryMarshal.AsRef<GraphState>(graph.AsSpan()).State = HorseClips.IdOf(Legs.Gallop);
        var solverBytes = new byte[8];
        MemoryMarshal.Write(solverBytes, horse.Footing.Solver);
        var sloped = new HorseSprings.Stance { X = 0, Y = 0, Z = 0, Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -12 * MathF.PI / 180) };

        EntityId SpawnMount()
        {
            var e = kiln.Entities.Create(new(0, 0, 0));
            mounts[e] = horse;
            kiln.Entities.SetBytes(e, HorseSprings.Mark, solverBytes)
                .SetBytes(e, RiderLeans.Input, graph)
                .SetBytes(e, HorseSprings.Drawn, MemoryMarshal.AsBytes([sloped]));
            return e;
        }

        // Install real wraps through Tick()
        kiln.As(mod, () => RoundAndStep(springs));
        Assert.True(springs.Active);

        var first = SpawnMount();
        visible.Add(first);
        for (var i = 0; i < 4; i++)
        {
            now += Frame;
            kiln.As(mod, () => RoundAndStep(springs));
            kiln.Step(1);
        }
        Assert.True(springs.Has(first));
        Assert.NotNull(springs.Undone(first));

        // 1. Simulate Kiln disabling the Graphs stage -> Tick() puts it back in!
        var slotsField = (Array)typeof(HorseSprings).GetField("_slots", Any)!.GetValue(springs)!;
        var graphSlot = slotsField.GetValue(slotsField.Length - 1)!;
        var graphWrap = (ProgramWrap)graphSlot.GetType().GetField("Wrap", Any)!.GetValue(graphSlot)!;
        var onDisabled = typeof(ProgramWrap).GetMethod("OnDisabled", Any)!;
        kiln.As(mod, () => onDisabled.Invoke(graphWrap, [new WrapDisabledEvent(HorseSprings.Graphs, SaddlePolicy.ModId, WrapStage.Before, "budget")]));
        Assert.Equal(1, springs.DisabledCount);
        Assert.False(springs.Active);

        now += Frame;
        kiln.As(mod, () => RoundAndStep(springs));
        Assert.True(springs.Active);
        Assert.Equal(1, springs.ReinstallCount);

        // 2. Mount goes away, returns at an archetype layout address with a stale cached "no" in WhenArchetype:
        visible.Clear();
        mounts.Remove(first);
        kiln.Entities.Destroy(first);
        now += 6.0;
        kiln.As(mod, () => RoundAndStep(springs));
        Assert.False(springs.Has(first));

        var returning = SpawnMount();
        var activeGraphWrap = (ProgramWrap)graphSlot.GetType().GetField("Wrap", Any)!.GetValue(graphSlot)!;
        now += Frame;
        kiln.Step(1);
        Assert.True(springs.Has(returning));

        // Reproduce a stale rejection through the public filter. The mount has the
        // marker, so it stays invisible until Tick restores the registered filter.
        ((IDictionary)typeof(HorseSprings).GetField("_bodies", Any)!.GetValue(springs)!).Clear();
        kiln.As(mod, () => activeGraphWrap.WhenArchetype([], [HorseSprings.Mark]));
        now += Frame;
        kiln.Step(1);
        Assert.False(springs.Has(returning), "the rejecting WhenArchetype filter must initially skip the entity");

        // Now the mount appears in VisibleMounts -> Tick() flushes WhenArchetype cache -> returning mount gets suspension again!
        var refreshesBefore = springs.ArchetypeRefreshCount;
        visible.Add(returning);
        now += Frame;
        kiln.As(mod, () => RoundAndStep(springs));
        Assert.True(springs.ArchetypeRefreshCount > refreshesBefore);
        kiln.Step(1);
        kiln.Step(1);
        Assert.True(springs.Has(returning), "returning mount must recover suspension after WhenArchetype refresh");
        Assert.NotNull(springs.Undone(returning));

        // A bad minute should not switch suspension off for the rest of a session.
        for (var i = 0; i < 4; ++i)
        {
            var active = (ProgramWrap)graphSlot.GetType().GetField("Wrap", Any)!.GetValue(graphSlot)!;
            kiln.As(mod, () => onDisabled.Invoke(active, [new WrapDisabledEvent(HorseSprings.Graphs, SaddlePolicy.ModId, WrapStage.Before, "budget")]));
            now += 6;
            kiln.As(mod, () => RoundAndStep(springs));
            kiln.Step(1);
        }
        Assert.False(springs.Active);
        now += 61;
        kiln.As(mod, () => RoundAndStep(springs));
        kiln.Step(1);
        Assert.True(springs.Active);
        Assert.True(springs.Has(returning));
        Assert.Equal(5, springs.ReinstallCount);
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
    }

    [Fact]
    public void FootGapUsesTheFinalContactAndSkipsSwingAndFlight()
    {
        var body = new HorseSprings.Body();
        body.Is(Mounts.Default);
        var stance = new HorseSprings.Stance { Turn = Quaternion.Identity };
        body.Draw(stance, 0);
        stance.Z = 1L << 32;
        var drawn = body.Draw(stance, Frame, (_, _) => G(0));
        var slots = new HorseSprings.Slotted { Ready = ulong.MaxValue, Z = drawn.Z };
        slots.All[HorseSprings.FootSlot(0)].At.Y = 0.18f;
        slots.All[HorseSprings.Soles + 1].At.Y = 0.5f;
        slots.All[HorseSprings.FootSlot(1)].At.Y = 0.95f;
        body.Feel(drawn, slots);
        Assert.Equal(3, body.CurrentRideStats.FootSamples);
        Assert.Equal(0.18, body.CurrentRideStats.MaxFootGapM, 5);
        body.Flies = true;
        body.Feel(drawn, slots);
        Assert.Equal(3, body.CurrentRideStats.FootSamples);
    }

    [Fact]
    public void EndOfRideLogsPlainSummaryForActiveAndDisabledSuspension()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var now = 100.0;
        var horse = Mounts.Find("horse")!;
        var pegasus = Mounts.Find("pegasus")!;
        var mounts = new Dictionary<EntityId, Mount?>();
        (EntityId Mount, int Frames)? riding = null;

        kiln.Programs.Add("render_transform", new() { WriteOptional = [HorseSprings.Drawn] });
        kiln.Programs.Add("render_transform_with_teleport", new() { WriteOptional = [HorseSprings.Drawn] });
        kiln.Programs.Add(HorseSprings.Slots, new() { ReadOptional = [HorseSprings.Mark, HorseSprings.Drawn, HorseSprings.Joints] });
        kiln.Programs.Add(HorseSprings.Graphs, new() { ReadOptional = [HorseSprings.Mark], WriteOptional = [RiderLeans.Input] });

        static double Ramp(double x, double z) => (z <= 5 ? 0 : Math.Min(z - 5, 10) * Math.Tan(15 * Math.PI / 180)) + 0.08 * x;

        var springs = kiln.As(mod, () => new HorseSprings(mod.Context.Log)
        {
            Clock = () => now,
            WrapWorld = WorldKind.Server,
            MountOf = id => mounts.GetValueOrDefault(id),
            RiddenMount = () => riding,
            GroundAt = (from, _) => G(Ramp(from.X, from.Z)),
        });

        kiln.As(mod, () => RoundAndStep(springs));
        Assert.True(springs.Active);

        var e = kiln.Entities.Create(new(0, 0, 0));
        mounts[e] = horse;
        var graph = new byte[Unsafe.SizeOf<GraphState>()];
        MemoryMarshal.AsRef<GraphState>(graph.AsSpan()).State = HorseClips.IdOf(Legs.Gallop);
        var solverBytes = new byte[8];
        MemoryMarshal.Write(solverBytes, horse.Footing.Solver);
        kiln.Entities.SetBytes(e, HorseSprings.Mark, solverBytes)
            .SetBytes(e, RiderLeans.Input, graph);

        // 1. Active suspension ride over a 15-degree ramp with slight cross-slope:
        var z = 0.0;
        for (var i = 0; i < 90; i++)
        {
            now += Frame;
            if (i % 2 == 0) z += 0.30;
            var y = Ramp(0, z);
            var pitch = z > 5 && z < 15 ? -15f * MathF.PI / 180f : 0f;
            var roll = MathF.Atan(0.08f);
            var stance = new HorseSprings.Stance
            {
                X = 0,
                Y = (long)(y * HorseSprings.Stance.One),
                Z = (long)(z * HorseSprings.Stance.One),
                Turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch)),
            };
            kiln.Entities.SetBytes(e, HorseSprings.Drawn, MemoryMarshal.AsBytes([stance]));
            riding = (e, i + 1);
            kiln.Step(1);
            kiln.As(mod, () => RoundAndStep(springs));
        }
        // Dismount -> Tick flushes one plain ride summary line
        riding = null;
        now += Frame;
        kiln.As(mod, () => RoundAndStep(springs));

        var logs = kiln.DumpLogs();
        var horseLines = logs.Split('\n').Where(l => l.Contains("Ride summary (horse):", StringComparison.Ordinal)).ToArray();
        var horseLine = Assert.Single(horseLines);
        Assert.Contains("suspension on;", horseLine, StringComparison.Ordinal);
        Assert.Contains("drawn without us 0 frames;", horseLine, StringComparison.Ordinal);
        Assert.Contains("look-ahead ", horseLine, StringComparison.Ordinal);
        Assert.DoesNotContain("look-ahead 0%", horseLine, StringComparison.Ordinal);
        Assert.Contains("deg/s forward,", horseLine, StringComparison.Ordinal);
        Assert.Contains("deg/s sideways;", horseLine, StringComparison.Ordinal);
        Assert.Contains("max foot off ground unknown (no contacts read)", horseLine, StringComparison.Ordinal);

        // 2. Ride while suspension is off (no wraps active): logs suspension off and exact frames drawn without us!
        var offMount = kiln.Entities.Create(new(0, 0, 0));
        mounts[offMount] = pegasus;
        (EntityId Mount, int Frames)? offRiding = null;
        var offSprings = kiln.As(mod, () => new HorseSprings(mod.Context.Log)
        {
            Clock = () => now,
            WrapWorld = WorldKind.Client, // no client wraps in server harness -> suspension stays off
            MountOf = id => mounts.GetValueOrDefault(id),
            RiddenMount = () => offRiding,
        });
        for (var i = 1; i <= 45; i++)
        {
            now += Frame;
            offRiding = (offMount, i);
            kiln.As(mod, () => RoundAndStep(offSprings));
        }
        offRiding = null;
        now += Frame;
        kiln.As(mod, () => RoundAndStep(offSprings));

        logs = kiln.DumpLogs();
        var pegLines = logs.Split('\n').Where(l => l.Contains("Ride summary (pegasus):", StringComparison.Ordinal)).ToArray();
        var pegLine = Assert.Single(pegLines);
        Assert.Contains("suspension off;", pegLine, StringComparison.Ordinal);
        Assert.Contains("look-ahead 0% (0/0 frames);", pegLine, StringComparison.Ordinal);
        Assert.Contains("drawn without us 45 frames;", pegLine, StringComparison.Ordinal);

        // 3. Unknown / dragon attachment must NOT emit a mount ride summary line.
        var dragon = kiln.Entities.Create(new(0, 0, 0));
        for (var i = 1; i <= 30; i++)
        {
            now += Frame;
            riding = (dragon, i);
            kiln.As(mod, () => RoundAndStep(springs));
        }
        riding = null;
        now += Frame;
        kiln.As(mod, () => RoundAndStep(springs));
        Assert.Equal(2, kiln.DumpLogs().Split('\n').Count(l => l.Contains("Ride summary (", StringComparison.Ordinal)));

        // 4. RiderLeans.CurrentRide counts local player frames on a mount and clears after Forgets.
        var leans = new RiderLeans(mod.Context.Log) { Clock = () => now };
        var rider = kiln.Entities.Create(new(0, 0, 0));
        typeof(RiderLeans).GetField("_own", Any)!.SetValue(leans, rider.Value);
        var turnGraph = new byte[Math.Max(Unsafe.SizeOf<GraphState>(), Unsafe.SizeOf<GraphNumbers>())];
        MemoryMarshal.AsRef<GraphNumbers>(turnGraph.AsSpan()).Set(HorseTurns.Turn, 0f);
        kiln.Entities.SetBytes(e, RiderLeans.Input, turnGraph);
        var place = new RiderLeans.Place { Horse = e.Value, Turn = Quaternion.Identity, At = Mounts.Default.Times.Seat.Position };
        kiln.Entities.SetBytes(rider, RiderLeans.Component, MemoryMarshal.AsBytes([place]));
        var leanSee = StageOf(leans, "See");
        var leanBefore = StageOf(leans, "Before");
        kiln.Programs.Add("lean_see_test", new() { Write = [RiderLeans.Input] });
        kiln.Programs.Add("lean_before_test", new() { Write = [RiderLeans.Component] });
        kiln.As(mod, () =>
        {
            Systems.Wrap("lean_see_test", new() { World = WorldKind.Server }).Wrap!.BeforeEach(leanSee);
            Systems.Wrap("lean_before_test", new() { World = WorldKind.Server }).Wrap!.BeforeEach(leanBefore);
        });
        for (var i = 0; i < 3; i++)
        {
            now += Frame;
            kiln.Step(1);
        }
        Assert.Equal((e, 3), leans.CurrentRide());
        Assert.True(leans.HasRider(e));
        now += 1.0;
        Assert.Null(leans.CurrentRide());
        Assert.False(leans.HasRider(e));
        typeof(RiderLeans).GetField("_own", Any)!.SetValue(leans, 0u);
        kiln.Step(1);
        Assert.Null(leans.CurrentRide());
        Assert.True(leans.HasRider(e)); // another player's saddle keeps its look ahead, too
    }
}
