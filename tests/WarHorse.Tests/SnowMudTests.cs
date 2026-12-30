// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Deep snow and mud on a ridden mount: per-animal speed table, smooth sink-in/come-out,
/// taking back the game's Movement_Mod share in the same step, one-step lags, uphill cap, server setting and untouched cases.</summary>
public sealed class SnowMudTests
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048);

    /// <summary>Enemy Frost Slow (slot Debuff, Movement_Mod -0.5) and other non-snow/mud terrain debuffs from buffs.json.</summary>
    private const uint EnemyFrostSlow = 1465463350u;
    private const uint SnapjawBile = 896544307u;
    private const uint WadingDebuff = 960793781u;
    private const uint TarredDebuff = 959210608u;
    private const uint UnknownTerrainDebuff = 0x12345678u;

    private sealed class Outing
    {
        internal readonly FakeWorld World;
        internal readonly SaddleCoordinator Saddle;
        internal readonly HorseWind Wind;
        internal readonly Mount Mount;
        internal readonly List<double> ActualSpeeds = [];
        internal readonly List<double> DrivenSpeeds = [];
        internal readonly List<double> Zs = [];
        private ulong _step;

        internal Outing(string animal, Action<FakeWorld>? setup = null)
        {
            Mount = Mounts.Find(animal)!;
            World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true, FloatsAt = Mount.Reins.FloatsFrom };
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            setup?.Invoke(World);
            Wind = new HorseWind(Mount.Gaits);
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = _ => Wind };
            Saddle.Offer(new HorseBody(Body, Owner, default, Mount.Coats[0].Key));
            World.Press(Rider, Body);
            World.SeatAll();
            Step(30, 0, 0);
            ActualSpeeds.Clear();
            DrivenSpeeds.Clear();
            Zs.Clear();
        }

        internal void Step(int steps, float forward = 1, PlayerInputButtons hold = PlayerInputButtons.Sprint,
            PlayerInputButtons press = 0, float rein = 0, Action<int>? beforeTick = null, bool tickBeforeObey = false)
        {
            for (var i = 0; i < steps; i++)
            {
                beforeTick?.Invoke(i);
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump, _step, _step,
                    new Vector2(rein, forward), Vector3.UnitZ, hold | press, i == 0 ? press : 0, 0);
                double actual;
                if (tickBeforeObey)
                {
                    Saddle.Tick(new SaddleTick(_step, Dt));
                    var z0 = World.Places[Body].Z;
                    World.Obey(Body, Dt);
                    actual = (World.Places[Body].Z - z0) / Dt;
                }
                else
                {
                    var z0 = World.Places[Body].Z;
                    World.Obey(Body, Dt);
                    actual = (World.Places[Body].Z - z0) / Dt;
                    Saddle.Tick(new SaddleTick(_step, Dt));
                }
                World.StepMoves();
                World.SeatAll();
                ActualSpeeds.Add(actual);
                DrivenSpeeds.Add(World.Driven.Count > 0 ? World.Driven[^1].Speed : 0);
                Zs.Add(World.Places[Body].Z);
            }
        }
    }

    private static void SetEffect(FakeWorld world, uint? buffId, string slot, double gameShare)
    {
        world.Buffs.Clear();
        if (buffId is { } id) world.Buffs.Add(new EntityBuff(id, slot));
        world.ReadShare = _ => gameShare;
        world.GroundPhysicsShare = _ => gameShare;
    }

    // -------------------------------------------------------------------------------------------------- table speeds per mount

    [Theory]
    [InlineData("horse", GroundGoing.FrostSlowA, 0.5, 0.75)]
    [InlineData("horse", GroundGoing.FrostSlowB, 0.5, 0.75)]
    [InlineData("horse", GroundGoing.DeepMud, 0.5, 0.75)]
    [InlineData("horse", GroundGoing.Slimy, 0.7, 0.75)]
    [InlineData("horse", GroundGoing.ShroudMudId, 0.4, 0.65)]
    [InlineData("pegasus", GroundGoing.FrostSlowA, 0.5, 0.80)]
    [InlineData("pegasus", GroundGoing.DeepMud, 0.5, 0.75)]
    [InlineData("pegasus", GroundGoing.ShroudMudId, 0.4, 0.65)]
    [InlineData("fox", GroundGoing.FrostSlowA, 0.5, 0.90)]
    [InlineData("fox", GroundGoing.DeepMud, 0.5, 0.80)]
    [InlineData("fox", GroundGoing.ShroudMudId, 0.4, 0.70)]
    [InlineData("leopard", GroundGoing.FrostSlowA, 0.5, 1.00)]
    [InlineData("leopard", GroundGoing.DeepMud, 0.5, 0.75)]
    [InlineData("leopard", GroundGoing.ShroudMudId, 0.4, 0.65)]
    [InlineData("scorpion", GroundGoing.FrostSlowA, 0.5, 0.75)]
    [InlineData("scorpion", GroundGoing.DeepMud, 0.5, 0.85)]
    [InlineData("scorpion", GroundGoing.ShroudMudId, 0.4, 0.80)]
    [InlineData("croc", GroundGoing.FrostSlowA, 0.5, 0.70)]
    [InlineData("croc", GroundGoing.DeepMud, 0.5, 1.00)]
    [InlineData("croc", GroundGoing.Slimy, 0.7, 1.00)]
    [InlineData("croc", GroundGoing.ShroudMudId, 0.4, 0.90)]
    [InlineData("turtle", GroundGoing.FrostSlowA, 0.5, 0.80)]
    [InlineData("turtle", GroundGoing.DeepMud, 0.5, 1.00)]
    [InlineData("turtle", GroundGoing.ShroudMudId, 0.4, 0.90)]
    public void EachMountReachesItsTableSpeedInEachGroundAndComesBackToFullSpeed(string animal, uint buffId, double gameShare, double expectedShare)
    {
        var ride = new Outing(animal);
        ride.World.Rules.HorsesTire = false;
        var top = ride.Mount.Reins.Gallop;

        // Reach full flat top speed first.
        ride.Step(240);
        Assert.InRange(ride.ActualSpeeds[^1], top * 0.99, top * 1.01);

        // Enter heavy ground: settle within 3% of the animal's table speed.
        SetEffect(ride.World, buffId, "TerrainDebuff", gameShare);
        ride.Step(180);
        var inGround = ride.ActualSpeeds[^1];
        var want = top * expectedShare;
        Assert.InRange(inGround, want * 0.97, want * 1.03);

        // Leave heavy ground: return to full top speed.
        SetEffect(ride.World, null, "TerrainDebuff", 1.0);
        ride.Step(240);
        Assert.InRange(ride.ActualSpeeds[^1], top * 0.99, top * 1.01);
    }

    // -------------------------------------------------------------------------------------------------- smooth easing & push

    [Fact]
    public void EntryAndExitAreEasedAtBothEndsWithNoAccelerationStepAndLessPush()
    {
        var horse = Mounts.Default;
        var h = new Handling(horse.Reins, null, horse.Hills);
        h.Take(0, horse.Reins.Gallop, 0);
        var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
            PlayerInputFields.Move | PlayerInputFields.Sprint, 1, 1, Vector2.UnitY, Vector3.UnitZ, PlayerInputButtons.Sprint, 0, 0);

        List<double> paces = [];
        for (var i = 0; i < 240; i++)
        {
            var ground = i is >= 10 and < 130 ? horse.Reins.Ground.Share(SoftGround.Snow) : 1.0;
            h.Step(new HandlingStep(Dt, keys, RiderStance.None, h.Pace, 0, false, false, Ground: ground));
            paces.Add(h.Pace);
        }

        // First step into snow and first step out of snow ease gently (no abrupt acceleration step).
        var entryAccel0 = Math.Abs((paces[10] - paces[9]) / Dt);
        var exitAccel0 = Math.Abs((paces[130] - paces[129]) / Dt);
        Assert.True(entryAccel0 < 0.25, $"entry initial accel {entryAccel0:0.000} m/s²");
        Assert.True(exitAccel0 < 0.25, $"exit initial accel {exitAccel0:0.000} m/s²");
        Assert.InRange(paces[129], 8.95, 9.05);
        Assert.Equal(12.0, paces[^1], 2);

        // Setting off in deep snow builds speed more slowly (less push = same share).
        double StartDistance(double groundShare)
        {
            var test = new Handling(horse.Reins, null, horse.Hills);
            test.Take(0, 0, 0);
            // Let the mount sink into the ground while standing before setting off.
            var stand = keys with { Move = Vector2.Zero, Held = 0 };
            for (var i = 0; i < 40; i++) test.Step(new HandlingStep(Dt, stand, RiderStance.None, 0, 0, false, false, Ground: groundShare));
            for (var i = 0; i < 45; i++) test.Step(new HandlingStep(Dt, keys, RiderStance.None, test.Pace, 0, false, false, Ground: groundShare));
            return test.Pace;
        }
        Assert.True(StartDistance(0.75) < StartDistance(1.0) * 0.85, "setting off in deep snow must push less");
    }

    // -------------------------------------------------------------------------------------------------- one-step delays both ways

    [Theory]
    [InlineData("horse", true)]
    [InlineData("horse", false)]
    [InlineData("leopard", true)]
    [InlineData("leopard", false)]
    public void OneStepDelayBetweenEffectAndShareNeverJumpsOrExceedsTopSpeedForMoreThanOneStep(string animal, bool effectLeads)
    {
        List<double> Run(int buffEnter, int shareEnter, int buffExit, int shareExit, bool tickBeforeObey, out int exitStart, out double top)
        {
            var ride = new Outing(animal);
            ride.World.Rules.HorsesTire = false;
            top = ride.Mount.Reins.Gallop;
            ride.Step(240, tickBeforeObey: tickBeforeObey);
            ride.ActualSpeeds.Clear();

            ride.Step(120, tickBeforeObey: tickBeforeObey, beforeTick: i =>
            {
                ride.World.Buffs.Clear();
                if (i >= buffEnter) ride.World.Buffs.Add(new EntityBuff(GroundGoing.FrostSlowA, "TerrainDebuff"));
                var share = i >= shareEnter ? 0.5 : 1.0;
                ride.World.ReadShare = _ => share;
                ride.World.GroundPhysicsShare = _ => share;
            });

            var inExpected = top * ride.Mount.Reins.Ground.Snow;
            Assert.InRange(ride.ActualSpeeds[^1], inExpected * 0.97, inExpected * 1.03);

            exitStart = ride.ActualSpeeds.Count;
            ride.Step(120, tickBeforeObey: tickBeforeObey, beforeTick: i =>
            {
                ride.World.Buffs.Clear();
                if (i < buffExit) ride.World.Buffs.Add(new EntityBuff(GroundGoing.FrostSlowA, "TerrainDebuff"));
                var share = i < shareExit ? 0.5 : 1.0;
                ride.World.ReadShare = _ => share;
                ride.World.GroundPhysicsShare = _ => share;
            });

            Assert.InRange(ride.ActualSpeeds[^1], top * 0.99, top * 1.01);
            return ride.ActualSpeeds;
        }

        // Case 1: 1-step skew between Buffs and Movement_Mod share within the tick (both directions).
        var synced = Run(5, 5, 10, 10, tickBeforeObey: true, out _, out var top);
        var delayed = Run(effectLeads ? 5 : 6, effectLeads ? 6 : 5, effectLeads ? 10 : 11, effectLeads ? 11 : 10,
            tickBeforeObey: true, out var exitStart, out _);

        int longestRun = 0, run = 0;
        for (var i = 0; i < delayed.Count; i++)
        {
            run = Math.Abs(delayed[i] - synced[i]) > 0.5 ? run + 1 : 0;
            longestRun = Math.Max(longestRun, run);
        }
        Assert.True(longestRun <= 1, $"{animal} (effectLeads={effectLeads}): jump lasted {longestRun} consecutive steps");
        Assert.True(delayed.Skip(exitStart).Count(v => v > top + 0.05) <= 1, $"{animal}: exceeded top speed for more than one step on exit");

        // Case 2: previous step's compensated drive hits cleared Movement_Mod on the exit step (Obey before Tick).
        var laggedExit = Run(5, 5, 10, 10, tickBeforeObey: false, out var laggedExitStart, out _);
        Assert.True(laggedExit.Skip(laggedExitStart).Count(v => v > top + 0.05) <= 1,
            $"{animal}: lagged exit exceeded top speed for more than one step");
    }

    // -------------------------------------------------------------------------------------------------- floor 0.2 & unreadable share

    [Fact]
    public void NeverDividesByLessThanZeroPointTwoAndLeavesAllToGameWhenShareCannotBeRead()
    {
        var ride = new Outing("horse");
        ride.World.Rules.HorsesTire = false;
        ride.Step(240);

        // Even if game's Movement_Mod drops to 0.05 or 0.0 while snow is active, driven speed never exceeds order / 0.2.
        SetEffect(ride.World, GroundGoing.FrostSlowA, "TerrainDebuff", 0.05);
        ride.Step(60);
        Assert.All(ride.DrivenSpeeds.Skip(240), s => Assert.True(double.IsFinite(s) && s <= ride.Mount.Reins.Gallop / 0.2 + 0.1, $"driven {s:0.0}"));

        // When the game's share cannot be read (null), leave it all to the game as today (no Handling slow, no division).
        var fallback = new Outing("horse");
        fallback.World.Rules.HorsesTire = false;
        fallback.Step(240);
        fallback.World.Buffs.Add(new EntityBuff(GroundGoing.FrostSlowA, "TerrainDebuff"));
        fallback.World.ReadShare = _ => null;
        fallback.World.GroundPhysicsShare = _ => 0.5;
        fallback.Step(120);
        // Handling still commands full 12 m/s, and the game's 0.5 slows the body to 6 m/s (exactly as today).
        Assert.InRange(fallback.DrivenSpeeds[^1], 11.9, 12.1);
        Assert.InRange(fallback.ActualSpeeds[^1], 5.9, 6.1);
    }

    // -------------------------------------------------------------------------------------------------- uphill + snow cap

    [Theory]
    [InlineData("horse", 30, GroundGoing.FrostSlowA)]
    [InlineData("horse", 30, GroundGoing.ShroudMudId)]
    [InlineData("croc", 30, GroundGoing.FrostSlowA)]
    [InlineData("croc", 40, GroundGoing.FrostSlowA)]
    [InlineData("scorpion", 40, GroundGoing.FrostSlowA)]
    public void SlopePlusSnowNeverTakesMoreThanSixtyPercentOfFlatSpeed(string animal, double degrees, uint buffId)
    {
        var mount = Mounts.Find(animal)!;
        var h = new Handling(mount.Reins, null, mount.Hills);
        h.Take(0, mount.Reins.Gallop, 0);
        var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
            PlayerInputFields.Move | PlayerInputFields.Sprint, 1, 1, Vector2.UnitY, Vector3.UnitZ, PlayerInputButtons.Sprint, 0, 0);
        var ground = GroundGoing.Of(buffId);
        var share = mount.Reins.Ground.Share(ground);
        var rad = degrees * Math.PI / 180;
        for (var i = 0; i < 300; i++)
            h.Step(new HandlingStep(Dt, keys, RiderStance.None, h.Pace, 0, false, false, Slope: rad, Ground: share));

        // Combined uphill + heavy ground must keep at least 40% of flat speed (<= 60% loss).
        Assert.True(h.Pace >= mount.Reins.Gallop * 0.4 - 0.05, $"{animal} at {degrees}° in {ground}: {h.Pace:0.00} < {mount.Reins.Gallop * 0.4:0.00}");
        // And it must still be slower than flat heavy ground alone.
        Assert.True(h.Pace < mount.Reins.Gallop * share, $"{animal} uphill should be slower than flat {ground}");
    }

    // -------------------------------------------------------------------------------------------------- server setting 0 / 100 / 200

    [Theory]
    [InlineData(0, 1.00, 1.00)]
    [InlineData(100, 0.75, 0.65)]
    [InlineData(200, 0.50, 0.30)]
    public void ServerSettingScalesSlowdownAndRespectsZeroAndPointThreeFloor(int percent, double expectedSnow, double expectedShroud)
    {
        // Unit check of the 0.3 floor even for a heavy table value.
        var horse = Mounts.Default;
        Assert.Equal(expectedSnow, horse.Reins.Ground.Share(SoftGround.Snow, percent), 6);
        Assert.Equal(expectedShroud, horse.Reins.Ground.Share(SoftGround.ShroudMud, percent), 6);
        // Snow leopard in snow stays 1.0 even at 200%.
        Assert.Equal(1.0, Mounts.Find("leopard")!.Reins.Ground.Share(SoftGround.Snow, percent), 6);
        // Crocodile and turtle in mud stay 1.0 even at 200%.
        Assert.Equal(1.0, Mounts.Find("croc")!.Reins.Ground.Share(SoftGround.Mud, percent), 6);
        Assert.Equal(1.0, Mounts.Find("turtle")!.Reins.Ground.Share(SoftGround.Mud, percent), 6);

        // Full ride check in snow and shroud mud.
        foreach (var (buff, gameShare, wantShare) in new[] { (GroundGoing.FrostSlowA, 0.5, expectedSnow), (GroundGoing.ShroudMudId, 0.4, expectedShroud) })
        {
            var ride = new Outing("horse", w => { w.Rules.HorsesTire = false; w.Rules.SlowedBySnowAndMud = percent; });
            ride.Step(240);
            SetEffect(ride.World, buff, "TerrainDebuff", gameShare);
            ride.Step(180);
            var want = horse.Reins.Gallop * wantShare;
            Assert.InRange(ride.ActualSpeeds[^1], want * 0.97, want * 1.03);
        }
    }

    // -------------------------------------------------------------------------------------------------- untouched effects, tar, jumps, unmounted

    [Theory]
    [InlineData(EnemyFrostSlow, "Debuff", 0.5)]
    [InlineData(SnapjawBile, "TerrainDebuff", 0.5)]
    [InlineData(WadingDebuff, "TerrainDebuff", 0.5)]
    [InlineData(TarredDebuff, "TerrainDebuff", 0.5)]
    [InlineData(UnknownTerrainDebuff, "TerrainDebuff", 0.5)]
    public void UnknownEffectsOtherTerrainDebuffsAndEnemyFrostSlowChangeNothing(uint buffId, string slot, double gameShare)
    {
        Assert.Equal(SoftGround.None, GroundGoing.FromBuffs([new EntityBuff(buffId, slot)]));

        var ride = new Outing("horse");
        ride.World.Rules.HorsesTire = false;
        ride.Step(240);
        SetEffect(ride.World, buffId, slot, gameShare);
        ride.Step(120);
        // Handling stays at full 12 m/s (no compensation, no double slowdown) and the game slows the body to 6 m/s untouched.
        Assert.InRange(ride.DrivenSpeeds[^1], 11.9, 12.1);
        Assert.InRange(ride.ActualSpeeds[^1], 5.9, 6.1);
    }

    [Fact]
    public void TarRemainsUntouchedEvenIfSnowBuffLingers()
    {
        var ride = new Outing("horse", w => w.Tar = at => at.Z > 10);
        ride.World.Rules.HorsesTire = false;
        ride.Step(180);
        Assert.True(ride.World.Places[Body].Z > 10);
        // Even if a snow buff is still present for a moment while tar holds the horse back, tar stays untouched.
        ride.World.Buffs.Add(new EntityBuff(GroundGoing.FrostSlowA, "TerrainDebuff"));
        ride.Step(120);
        Assert.InRange(ride.ActualSpeeds[^1], ride.Mount.Reins.Gallop * FakeWorld.TarLeaves * 0.85, ride.Mount.Reins.Gallop * FakeWorld.TarLeaves * 1.15);
    }

    [Fact]
    public void JumpingInSnowDoesNotMultiplyAirborneVelocityAndDismountFreesReins()
    {
        var ride = new Outing("horse");
        ride.World.Rules.HorsesTire = false;
        ride.Step(240);
        SetEffect(ride.World, GroundGoing.FrostSlowA, "TerrainDebuff", 0.5);
        ride.Step(120);
        var snowPace = ride.ActualSpeeds[^1];
        Assert.InRange(snowPace, 8.7, 9.3);

        // Jump while in snow: airborne orders must carry real snow pace (~9 m/s), never 2x (~18 m/s).
        ride.Step(1, press: PlayerInputButtons.Jump);
        ride.Step(15);
        var airborneOrders = ride.World.Driven.Where(o => o.Flies).ToArray();
        Assert.NotEmpty(airborneOrders);
        Assert.All(airborneOrders, o => Assert.InRange(o.Speed, snowPace * 0.9, snowPace * 1.05));

        // Dismounting frees the reins so an unmounted mount stays as the game has it.
        ride.Saddle.Dismount(Rider);
        ride.Step(240, forward: 0, hold: 0);
        Assert.Contains(Body, ride.World.Freed);
    }

    [Fact]
    public void SwimmingStaysUntouchedBySnowAndMud()
    {
        var ride = new Outing("horse");
        ride.World.Rules.HorsesTire = false;
        ride.World.Lake = _ => 3.0;
        ride.World.Afloat.Add(Body);
        SetEffect(ride.World, GroundGoing.FrostSlowA, "TerrainDebuff", 0.5);
        ride.Step(180);
        // Swimming neither applies snow share nor divides by the terrain debuff share.
        Assert.InRange(ride.DrivenSpeeds[^1], ride.Mount.Reins.Swim * 0.95, ride.Mount.Reins.Swim * 1.05);
    }

    [Fact]
    public void GaitBreathTurningAndStuckFollowRealSpeedInHeavyGround()
    {
        // Starting in shroud mud (0.65 * 12 = 7.8 m/s < 8.8 m/s gallop entry): stays in canter and spends no gallop breath.
        var fromRest = new Outing("horse");
        SetEffect(fromRest.World, GroundGoing.ShroudMudId, "TerrainDebuff", 0.4);
        fromRest.Step(180);
        Assert.InRange(fromRest.ActualSpeeds[^1], 7.55, 8.05);
        Assert.Equal(HorseClips.IdOf(Legs.Canter), fromRest.World.Showing);
        Assert.Equal(1.0, fromRest.Wind.Share, 6);

        // Turning uses real snow speed (tighter turn rate at 9 m/s than at 12 m/s gallop).
        double TurnRateIn(uint? buff, double gameShare)
        {
            var r = new Outing("horse");
            r.World.Rules.HorsesTire = false;
            SetEffect(r.World, buff, "TerrainDebuff", gameShare);
            r.Step(180);
            var yaw0 = r.World.Yaws[Body];
            r.Step(30, rein: 1);
            return Math.Abs(Handling.Off(r.World.Yaws[Body], yaw0));
        }
        Assert.True(TurnRateIn(GroundGoing.FrostSlowA, 0.5) > TurnRateIn(null, 1.0) * 1.1, "turning in snow should match the slower real speed");

        // Hitting a wall in heavy ground still triggers Stuck so pace drops.
        var stopZ = fromRest.World.Places[Body].Z;
        fromRest.World.Keeps = to => to with { Z = Math.Min(to.Z, stopZ) };
        fromRest.Step(60);
        Assert.True(fromRest.DrivenSpeeds[^1] < 6.0, $"blocked mount in shroud mud should slow via Stuck, got driven {fromRest.DrivenSpeeds[^1]:0.0}");
    }
}
