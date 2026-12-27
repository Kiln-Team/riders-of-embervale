// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A fight of its own can leave an animal's body unable to turn. On 12-25 a pegasus ran dead straight under its rider, whatever they steered, until it was sent home.</summary>
public sealed class AfterItsFightTests
{
    private const double Dt = 1 / 60.0;
    private const uint Both = 0x0c000000, All = 0x1fffffff, NoTurn = 0x17ffffff;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048), Foe = new(3000);

    public static TheoryData<string> Animals => [.. Mounts.All.Select(mount => mount.Key)];

    private sealed class Outing
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
        private readonly SaddleCoordinator _saddle;
        private ulong _step;

        internal Outing(string animal)
        {
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            _saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!);
            _saddle.Offer(new HorseBody(Body, Owner, default, Mounts.Find(animal)!.Coats[0].Key));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5, default);
            Assert.Equal(Rider, _saddle.RiderOf(Body));
        }

        /// <summary>How far its body has come round, in degrees, with these keys held.</summary>
        internal double Go(double seconds, Vector2 keys)
        {
            var (round, was) = (0.0, World.Yaws.GetValueOrDefault(Body));
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                World.Input.Current = FakeWorld.Keys(++_step) with { Move = keys };
                World.Obey(Body, Dt);
                _saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
                var now = World.Yaws.GetValueOrDefault(Body);
                (round, was) = (round + Handling.Off(now, was), now);
            }
            return round;
        }

        internal int Told(string what) => World.Notes.Count(note => note.Contains(what, StringComparison.Ordinal));
    }

    [Theory, MemberData(nameof(Animals))]
    public void ItTurnsUnderItsRider(string animal)
    {
        var free = new Outing(animal);
        var turns = free.Go(3, new(-1, 1));
        Assert.True(Math.Abs(turns) > 45, $"{animal} came round only {turns:0} degrees with nothing on it");

        var held = new Outing(animal);
        held.World.Bound.Add(Body);
        Assert.Equal(turns, held.Go(3, new(-1, 1)), 3.0);
        Assert.Equal((1, 0), (held.Told("a fight of its own had left it held"), held.Told("doesn't turn")));
        Assert.Equal((0, 0), (free.Told("a fight of its own had left it held"), free.Told("doesn't turn")));
    }

    [Fact]
    public void TheLogSaysOnceInARideWhenItDoesNotTurn()
    {
        var ride = new Outing("pegasus");
        ride.World.CanLoosen = false;
        ride.World.Bound.Add(Body);
        // Straight on nobody misses it.
        ride.Go(3, new(0, 1));
        Assert.Equal(0, ride.Told("doesn't turn"));
        Assert.Equal(0, ride.Go(4, new(-1, 1)), 0.01);
        Assert.Contains("may turn: no", Assert.Single(ride.World.Notes, note => note.Contains("doesn't turn", StringComparison.Ordinal)));
        ride.Go(4, new(1, 1));
        Assert.Equal(1, ride.Told("doesn't turn"));
    }

    [Fact]
    public void WithNobodyOnItItIsFreedAfterItsFightAndNotInIt()
    {
        var world = new FakeWorld();
        world.Places[Rider] = world.Places[Body] = new(0, 0, 0);
        world.Places[Foe] = new(5, 0, 0);
        world.Characters[Rider] = Owner;
        world.SetHealth(Body, 100);
        world.SetHealth(Foe, 100);
        world.Enemies.Add(Foe);
        var guard = new HorseGuard(world, world, null!);
        guard.Add(new HorseBody(Body, Owner, new PetId(Guid.NewGuid()), "bay"));
        guard.Tick(1);

        guard.Seen(Rider, Foe, 10, false);
        Assert.Equal((Body, Foe), world.Sent[^1]);
        world.Bound.Add(Body);
        guard.Tick(1);
        Assert.Contains(Body, world.Bound);

        world.Places[Foe] = new(Balance.GuardRange + 1, 0, 0);
        guard.Tick(1);
        Assert.Equal((Body, EntityId.None), world.Sent[^1]);
        Assert.DoesNotContain(Body, world.Bound);
    }

    [Theory]
    [InlineData(NoTurn, false, All)]
    [InlineData(0x17fffdffu, false, 0x1ffffdffu)]
    [InlineData(0x13ffffffu, false, All)]
    [InlineData(All, false, null)]
    // The game's own move takes them away for as long as it needs.
    [InlineData(NoTurn, true, null)]
    public void OnlyGoingAndTurningAreGivenBack(uint may, bool moves, uint? then) => Assert.Equal(then, FightsHold.Loose(may, Both, moves));
}
