// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class HeatRideTests : IDisposable
{
    private readonly IDisposable _drafts = TwoMounts.Load();
    private readonly Moments _moments = new();
    private static readonly EntityId Body = new(2048), Rider = new(16);
    private readonly FakeWorld _world = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
    private readonly SaddleCoordinator _saddle;
    private readonly FakeHeat _fire;
    private readonly HeatStore _heat;
    private ulong _step;

    public HeatRideTests()
    {
        CharacterKey owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
        _world.Characters[Rider] = owner;
        _world.Places[Body] = default;
        _world.SetHealth(Body, 500, 500);
        _world.Fire = _fire = new(_world);
        _saddle = new(_world, new SaddleCombatEngine(_world), null!);
        HorseBody horse = new(Body, owner, default, "salamander-ember");
        _heat = horse.Heat!;
        _saddle.Offer(horse);
        Ride();
    }

    private void Ride()
    {
        _world.Press(Rider, Body);
        _world.SeatAll();
        Go(30);
        Assert.Same(_heat, Assert.Single(_saddle.Rides).Heat);
    }

    public void Dispose()
    {
        _saddle.Reset();
        _moments.Dispose();
        _drafts.Dispose();
    }

    private void Go(int steps, float forward = 0)
    {
        for (var i = 0; i < steps; i++)
        {
            _step++;
            _world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move, _step, _step,
                new Vector2(0, forward), Vector3.UnitZ, 0, 0, 0);
            _world.Obey(Body, 1 / 60.0);
            _saddle.Tick(new SaddleTick(_step, 1 / 60.0));
            _world.StepMoves();
        }
    }

    [Fact]
    public void MovingWarmsAndLightsTheBodyAndTheFirstKeyLeavesPrintsUntilTheNextPress()
    {
        Assert.Equal(0, _heat.Share);
        Go(180, 1);
        Assert.InRange(_heat.Share, 0.025, 0.05);
        Assert.True(_fire.Lights.Last() > _fire.Lights.First());
        _heat.Warm(1, "test");
        _saddle.AsksMove(Rider, 1);
        Go(90, 1);
        Assert.True(_heat.Trail);
        Assert.True(_fire.Prints.Count >= 4);
        var laid = _fire.Prints.Count;
        _saddle.AsksMove(Rider, 1);
        Go(60, 1);
        Assert.False(_heat.Trail);
        Assert.Equal(laid, _fire.Prints.Count);
        _saddle.AsksMove(Rider, 1);
        Go(1);
        _world.Afloat.Add(Body);
        Go(10);
        Assert.True(_heat.Wet);
        Assert.False(_heat.Trail);
        _saddle.Withdraw(Body);
        Assert.Null(_fire.Lights.Last());
        Go(500);
        Assert.Equal(_fire.Prints.Count, _fire.Gone.Count);
    }

    [Fact]
    public void AShieldEndsOnDismountAndRemountingDoesNotRestoreHeatOrResetItsWait()
    {
        _heat.Warm(1, "test");
        _saddle.AsksMove(Rider, 2);
        Go(1);
        Assert.Equal(1, _fire.Shields);
        Assert.Equal(0.6, _heat.Share);
        var normal = _saddle.Struck(Body, new(3000), through => 0.1 * through, default, false);
        var hot = _saddle.Struck(Body, new(3000), through => 0.1 * through, default, false, burns: true);
        Assert.True(normal > 0);
        Assert.Equal(0.4 * normal, hot, 6);
        _world.SetSeat(RideStatus.Ended, RideReason.Voluntary);
        Go(1);
        Assert.Equal(0, _heat.ShieldLeft);
        Assert.Single(_fire.Gone);
        _world.Waits.Clear();
        Ride();
        var wait = Assert.Single(_world.Waits);
        Assert.Equal(2, wait.Slot);
        Assert.InRange(wait.Seconds, 9, 10);
        _saddle.AsksMove(Rider, 2);
        Go(1);
        Assert.Equal(1, _fire.Shields);
        Assert.Equal(0.6, _heat.Share);
    }

    [Fact]
    public void TheThirdKeyNeedsAStopByAVentAndAllThreeKeysRespectTheServer()
    {
        _heat.Warm(1, "test");
        _saddle.AsksMove(Rider, 3);
        Go(1);
        Assert.Equal(0, _fire.Columns);
        _world.Rules.Vents.Add(default);
        Go(12);
        Assert.True(_heat.NearVent);
        _world.Rules.EmberTrail = _world.Rules.HeatShield = _world.Rules.RisingAirEnabled = false;
        for (var slot = 1; slot <= 3; slot++)
        {
            _saddle.AsksMove(Rider, slot);
            Go(1);
        }
        Assert.False(_heat.Trail);
        Assert.Equal(0, _fire.Columns + _fire.Shields);
        Assert.Equal(1, _heat.Share);
        _world.Rules.RisingAirEnabled = true;
        Go(30, 1);
        Assert.True(_heat.NearVent && _heat.Moving);
        _saddle.AsksMove(Rider, 3);
        Go(1, 1);
        Assert.Equal(0, _fire.Columns);
        Go(90);
        _world.Rules.Vents.Add(_world.Places[Body]);
        Go(12);
        _saddle.AsksMove(Rider, 3);
        Go(1);
        Assert.Equal(1, _fire.Columns);
        Assert.Equal(0.35, _heat.Share, 5);
        Assert.True(_world.Rules.RisingAir.LiftAt(_world.Places[Body]) > 0);
        _world.Rules.StoredHeat = false;
        _world.Rules.EmberTrail = true;
        _saddle.AsksMove(Rider, 1);
        Go(12);
        Assert.False(_heat.Trail || _heat.NearVent);
        Assert.Equal(0.35, _heat.Share, 5);
    }
}

public sealed partial class HorseKeeperTests
{
    [Fact]
    public void StoredHeatStaysWithTheSameAnimalWhenTheOwnerCallsAnother()
    {
        using var drafts = TwoMounts.Load();
        _kiln.As(_mod, () => Stand.Define(_world.Rules));
        Give("black");
        Give("salamander-ember");
        Assert.True(Call("salamander-ember").Ok);
        var heat = Assert.Single(_keeper.Bodies).Heat!;
        heat.Warm(0.57, "test");
        Assert.Equal(0.57, MyStable.TheChosen!.Heat);
        Assert.True(Call("black").Ok);
        Assert.Null(Assert.Single(_keeper.Bodies).Heat);
        Assert.Null(MyStable.TheChosen!.Heat);
        Assert.True(Call("salamander-ember").Ok);
        var back = Assert.Single(_keeper.Bodies).Heat!;
        Assert.NotSame(heat, back);
        Assert.Equal(0.57, back.Share);
    }
}
