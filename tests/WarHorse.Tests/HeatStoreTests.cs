// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class HeatStoreTests : IDisposable
{
    private readonly IDisposable _drafts = TwoMounts.Load();
    public void Dispose() => _drafts.Dispose();
    private static Heat Part => Mounts.Find("salamander")!.Heat!;
    private static readonly EntityId Body = new(2048), Rider = new(16), Enemy = new(3020);

    [Fact]
    public void PowerPosesUseTheLengthsOfTheClipsAndLeaveTheBodyAloneWithoutThem()
    {
        HeatPoses poses = new(MountPart.File("sample", _ =>
            """{"key":"sample", "shield_in":0.25, "shield":1.5, "shield_out":0.55, "updraft":2}"""));
        static uint State(string name) => PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", name));
        Assert.Equal(State("shield_in"), poses.Rest(4, 0, Part));
        Assert.Equal(State("shield"), poses.Rest(3.7, 0, Part));
        Assert.Equal(State("shield_out"), poses.Rest(0.5, 0, Part));
        Assert.Equal(State("updraft"), poses.Rest(0, 8, Part));
        Assert.Equal(0u, poses.Rest(0, 0, Part));
        HeatPoses missing = new(MountPart.File("sample", _ => """{"key":"sample"}"""));
        Assert.Equal(0u, missing.Rest(2, 0, Part));
    }

    [Fact]
    public void WaterWinsOverMotionAndAHotVentAndAStoreSurvivesItsOwnStableSave()
    {
        TamedHorse mine = new() { Coat = "salamander-ember" };
        HeatStore heat = new();
        heat.Keep(mine);
        heat.Step(Part, 1, false, false, false);
        Assert.Equal(0, heat.Share);
        heat.Step(Part, 1, true, false, false);
        Assert.Equal(0.015, heat.Share);
        heat.Step(Part, 1, false, false, true);
        Assert.Equal(0.09, heat.Share, 6);
        Assert.True(heat.NearVent);
        heat.Warm(2, "test");
        Assert.True(heat.Toggle(Part.Trail));
        heat.Step(Part, 0.5, true, true, true);
        Assert.Equal(0.9, heat.Share, 6);
        Assert.False(heat.NearVent || heat.Trail);
        Assert.False(heat.Spend(1));
        Assert.False(heat.Spend(-1));
        Assert.True(heat.Spend(0.4));
        HeatStore after = new();
        after.Keep(JsonSerializer.Deserialize<TamedHorse>(JsonSerializer.Serialize(mine))!);
        Assert.Equal(0.5, after.Share, 6);
        Assert.False(after.Trail || after.NearVent || after.Wet);
        Assert.Null(new TamedHorse().Heat);
        heat.Warm(-1, "cool");
        Assert.Equal(0, heat.Share);
    }

    [Fact]
    public void AWarmingAnimalTellsItsGlowInStepsThatCanBeSeen()
    {
        HeatStore heat = new();
        FakeHeat fire = new(new FakeWorld());
        for (var i = 0; i < 1000; i++)
        {
            heat.Warm(0.001, "moving");
            heat.Glow(Body, fire);
        }
        Assert.InRange(fire.Lights.Count, 50, 66);
        Assert.Equal((byte)255, fire.Lights[^1]);
        heat.Warm(-1, "water");
        heat.Glow(Body, fire);
        Assert.Equal((byte)0, fire.Lights[^1]);
    }

    [Fact]
    public void UpdraftRequiresHeatAndAPlantAtAVentAndChargesOnlyIfAirAccepts()
    {
        HeatStore heat = new();
        RisingAir air = new();
        WorldPosition at = new(100, 100, 100);
        heat.Warm(1, "test");
        Assert.False(heat.Lift(Part.Draft, at, Body, true, air.Add));
        heat.Step(Part, 0.1, false, false, true);
        Assert.False(heat.Lift(Part.Draft, at, Body, false, air.Add));
        Assert.False(heat.Lift(Part.Draft, at, Body, true, _ => 0));
        Assert.Equal(1, heat.Share);
        Assert.True(heat.Lift(Part.Draft, at, Body, true, air.Add));
        Assert.Equal(0.35, heat.Share, 6);
        Assert.Equal(7, air.LiftAt(at));
        Assert.Equal(7, air.LiftAt(at with { Y = 115 }));
        Assert.Equal(0, air.LiftAt(at with { Y = 131 }));
        heat.Warm(1, "test");
        Assert.False(heat.Lift(Part.Draft, at, Body, true, air.Add));
        air.Tick(8);
        Assert.Equal(0, air.LiftAt(at));
    }

    [Fact]
    public void ShieldProtectsBothFromTheFirePartOfAnAttackAndNeverFromOpenLava()
    {
        FakeWorld world = new();
        world.Rules.HorseTakesRidersHits = false;
        world.SetHealth(Body, 500, 500);
        world.Places[Body] = default;
        HorseBody body = new(Body, default, default, "salamander-ember");
        var heat = body.Heat!;
        var engine = new SaddleCombatEngine(world);
        var seat = new RideSessionId(1, Body, 1, 77);
        world.Seats[seat] = new(seat, Rider, SaddlePolicy.ModId, RideStatus.Active, RideReason.None);
        engine.Track(world.Seats[seat], () => true, heat: heat);
        int Hit(EntityId who, int fire, EntityId by)
        {
            SaddleHurtContext hit = new() { Target = who, Attacker = by, Amount = 100, Fire = fire };
            engine.ProcessHurt(ref hit);
            return hit.Amount;
        }
        Assert.False(heat.Protect(Part.Shield, Body, null));
        heat.Warm(1, "test");
        Assert.True(heat.Protect(Part.Shield, Body, null));
        Assert.False(heat.Protect(Part.Shield, Body, null));
        Assert.Equal(0.6, heat.Share);
        Assert.Equal(40, Hit(Body, 100, Enemy));
        Assert.Equal(70, Hit(Rider, 50, Enemy));
        Assert.Equal(100, Hit(Rider, 100, default));
        Assert.Equal(100, Hit(Body, 0, Enemy));
        heat.Tick(world, body, 4);
        Assert.Equal(100, Hit(Rider, 100, Enemy));
        Assert.False(heat.Protect(Part.Shield, Body, null));
        heat.Tick(world, body, 6);
        Assert.True(heat.Protect(Part.Shield, Body, null));
        heat.EndRide(world);
        Assert.Equal(100, Hit(Rider, 100, Enemy));
    }
}
