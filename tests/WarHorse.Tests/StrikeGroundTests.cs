// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class StrikeGroundTests : IDisposable
{
    private static readonly CharacterKey Owner = new(5, Guid.NewGuid());
    private static readonly EntityId Rider = new(16), Body = new(2048), Foe = new(3000);
    private readonly IDisposable _both = TwoMounts.Load();
    private readonly FakeWorld _world = new() { CanDrive = true, KnowsFeet = true };

    public void Dispose() => _both.Dispose();

    private Mount Put(string key, double ahead)
    {
        Assert.Empty(Mounts.Faults);
        _world.Characters[Rider] = Owner;
        _world.Places[Rider] = _world.Places[Body] = default;
        _world.Places[Foe] = new(0, 0, ahead);
        _world.SetHealth(Body, 500, 500);
        _world.SetHealth(Foe, 600, 600);
        _world.Enemies.Add(Foe);
        _world.Targets[Foe] = GuardTarget.Hostile;
        return Mounts.Find(key)!;
    }

    [Theory]
    [InlineData("gryphon", 1, 2, "talons")]
    [InlineData("gryphon", 2, 2, "beak")]
    [InlineData("salamander", 4, 2, "bite")]
    [InlineData("salamander", 4, -2, "bite")]
    public void APressSpendsBreathHitsOnceThenWaits(string key, int slot, double ahead, string name)
    {
        var mount = Put(key, ahead);
        var blows = new HorseBlows(_world, mount, new(Body, Rider, Rider), null!);
        RideStep step = new(0.02, default, 0, 0, HorseGait.Standing, false, ahead < 0, Asks: slot);
        Assert.Null(blows.Tick(step with { Breath = 0 }));
        var move = Assert.IsType<KeyMove>(blows.Tick(step));
        Assert.Equal(name, move.Name);
        Assert.Equal(ahead < 0, blows.StrikesBehind);
        Assert.Empty(_world.Strikes);
        for (var i = 0; i < 130; ++i) blows.Tick(step with { Asks = 0 });
        Assert.Equal(Rider, Assert.Single(_world.Strikes).Attacker);
        Assert.Null(blows.Tick(step with { Back = !step.Back }));
    }

    [Theory]
    [InlineData("gryphon", 2)]
    [InlineData("salamander", 2)]
    [InlineData("salamander", -2)]
    public void AloneItFightsOnTheGroundWithItsOwnMovesAndYieldsToTheRider(string key, double ahead)
    {
        var mount = Put(key, ahead);
        HorseGuard guard = new(_world, _world, null!);
        var body = new HorseBody(Body, Owner, new PetId(Guid.NewGuid()), mount.Coats[0].Key);
        guard.Add(body);
        guard.Tick(0.6);
        guard.Seen(Foe, Rider, 1, false);
        for (var i = 0; i < 35; ++i)
        {
            guard.Tick(1.0 / 30);
            _world.Obey(Body, 1.0 / 30);
        }
        Assert.Equal(Body, Assert.Single(_world.Strikes).Attacker);
        var move = mount.KeyMoves[0];
        Assert.Equal((ahead < 0 ? move.Behind! : move.Blow).Sequence, _world.Clips[0].Name);
        Assert.Empty(_world.Sent);
        guard.Yield(Body);
        Assert.False(guard.Fights(body.Pet));
        Assert.All(_world.GuardSteers, steer => Assert.True(steer.Disposed));
    }

    [Theory]
    [InlineData("gryphon")]
    [InlineData("salamander")]
    public void TrampleBuildsWithSpeedAndNeverTicksEveryStep(string key)
    {
        var mount = Put(key, 1.5);
        var blows = new HorseBlows(_world, mount, new(Body, Rider, Rider), null!);
        for (var i = 0; i < 30; ++i)
            blows.Tick(new(1.0 / 30, default, 0, 12, HorseGait.Gallop, false, false));
        var one = Assert.Single(_world.Strikes);
        Assert.True(one.Amount > Balance.TrampleDamage(mount, 0, _world.Level, 1));
        Assert.True(one.Amount < Balance.TrampleDamage(Mounts.Default, 12, _world.Level, 1));
    }
}
