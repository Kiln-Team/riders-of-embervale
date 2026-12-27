// SPDX-License-Identifier: MIT
// She is tamed and goes over to her rider in the air: from the ride on a wild one into the flight on one's own, and nobody gets off.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnHandoverTests
{
    private static readonly EntityId Ann = FakeOwn.Ann, Ben = FakeOwn.Ben;

    /// <summary>A whole ride, and what is handed over at its end.</summary>
    private static (FakeDragonRide Ride, FakeOwn Game, DragonHandover Her) Tamed(ulong seed, double step, bool ground = false)
    {
        FakeOwn game = new() { Step = step };
        DragonHandover got = default;
        var ride = new FakeDragonRide(ground ? DragonRideRow.Ground : DragonRideRow.Air, seed, step, ground: ground);
        ride.Keeper = her =>
        {
            got = her;
            return game.All.Takes(Ann, "b", her, () => game.Receives(her, new(0, 200, 0)));
        };
        ride.Fly();
        Assert.True(ride.Ride is { End: RideEnd.Tamed, Kept: true, Over: true }, $"seed {seed}: {ride.Ride.End}");
        return (ride, game, got);
    }

    [Theory]
    [InlineData(1 / 60.0, false)]
    [InlineData(1 / 30.0, false)]
    [InlineData(1 / 30.0, true)]
    [InlineData(1 / 15.0, false)]
    public void ATamedOneFliesOnUnderHerRider(double step, bool ground) => Parallel.For(1, 21, n =>
    {
        var (ride, game, her) = Tamed((ulong)n, step, ground);
        // Nobody lets go, she isn't given back to the wild, and no other view is asked for.
        Assert.Equal((false, 0, RideShot.Follows), (ride.Fell, ride.GivenBack, ride.Shots[^1]));
        var glides = ride.Phases.First(p => p.Phase == DragonRidePhase.Glides).At;
        Assert.InRange((ride.Clock - glides) / ride.Slower, DragonRideNumbers.HandsOver - 0.01, DragonRideNumbers.HandsOver + 0.15);

        Assert.Equal((OwnPhase.Flies, true, 1), (game.Ride.Phase, game.All.Carries(Ann), game.All.Out));
        Assert.True(game.Dragon.Tame);
        // They look where she goes.
        var heading = Math.Atan2(her.Order.Velocity.X, her.Order.Velocity.Z) * 180 / Math.PI;
        game.Yaw = heading;
        var (was, turned) = (her.Order.Attitude, 0.0);
        for (var t = 0.0; t < 3; t += step)
        {
            game.Run(step);
            turned = Math.Max(turned, 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(was, game.Dragon.Attitude)), 0, 1)) * 180 / Math.PI / step);
            was = game.Dragon.Attitude;
        }
        var told = $"seed {n}: {game.Dragon.Jolts:0} m/s², {turned:0} degrees a second, {her.Order.Bank:0} degrees over, {her.Order.Velocity.Length():0} m/s, clips {string.Join(' ', game.Dragon.Clips)}";
        Assert.True(game.Dragon.Jolts < 30 && turned < 90, told);
        Assert.True(Math.Abs(Handling.Off(game.Ride.Way!.Heading, heading)) < 5, told);
        // She glides already, and goes on in the glide for a rider's hand.
        Assert.True(her.Clip == DragonClips.Glide && game.Dragon.Clips is ["ride_glide"], told);
        Assert.Equal(OwnDragonShows.Flies, game.Views[^1].Phase);
        Assert.Equal(["received"], game.Trace);
        // And now their keys are the pegasus'.
        game.Hold(1, 0, PlayerInputButtons.Sprint).Run(6);
        Assert.InRange(game.Ride.Way!.Speed, 38, OwnNumbers.Fastest);
        game.Fires(true).Run(2);
        Assert.True(game.Dragon.JetBurns);
    });

    /// <summary>The key that lets go is Sneak in a glide of the ride. Pressed before she is theirs it would cost them the dragon.</summary>
    [Fact]
    public void SneakPressedTooSoonDoesntCostThemTheDragon()
    {
        FakeOwn game = new();
        FakeDragonRide ride = new(DragonRideRow.Ground, 3) { Sneaks = true };
        ride.Keeper = her => game.All.Takes(Ann, "a", her, () => game.Receives(her, new(0, 200, 0)));
        ride.Fly();
        Assert.Equal((true, false, OwnPhase.Flies), (ride.Ride.Kept, ride.Fell, game.Ride.Phase));
    }

    /// <summary>The part of the mod that keeps them has stopped: it ends as it did before there was one.</summary>
    [Fact]
    public void WithoutAKeeperSheGoesBackIntoTheWild()
    {
        var asked = 0;
        FakeDragonRide ride = new(DragonRideRow.Ground, 3);
        ride.Keeper = _ => ++asked < 0;
        ride.Fly();
        Assert.True(asked > 1);
        Assert.Equal((RideEnd.Tamed, false, true, 1), (ride.Ride.End, ride.Ride.Kept, ride.Fell, ride.GivenBack));
        Assert.InRange(ride.Clock - ride.Phases.First(p => p.Phase == DragonRidePhase.Glides).At, DragonRideNumbers.Glides - 0.1, DragonRideNumbers.Glides + 0.1);
    }

    /// <summary>One look at a time: what the fight drew her with is the wild one's and is taken off as she becomes theirs (<see cref="DragonGlowTests"/>), and she comes without armour.</summary>
    [Fact]
    public void OneJustTamedComesWithoutArmourAndWearsItOnlyOnceItIsPutOnHer()
    {
        var (_, game, her) = Tamed(5, 1 / 30.0);
        game.Night = true;
        game.Run(3);
        Assert.Empty(game.Drawn);
        Assert.Empty(game.Told);
        game.Stalls[Ann].Chosen!.Armor = DragonArmor.Key;
        game.Run(1);
        Assert.Equal((her.Body, "b", DragonArmor.Key), Assert.Single(game.Drawn));
    }

    [Fact]
    public void ItEndsLikeAnyFlightOnOnesOwn()
    {
        var (_, game, _) = Tamed(5, 1 / 30.0);
        game.Hold(keys: PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(keys: PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.2);
        Assert.Equal((OwnPhase.Goes, OwnEnd.LetGo), (game.Ride.Phase, game.Ride.End));
        Assert.Equal(["received", "let go", "ended"], game.Trace.Take(3));
        game.Hold().Run(60);
        Assert.Equal((0, false), (game.All.Out, game.There));
        // Nobody is put anywhere.
        Assert.DoesNotContain("back", game.Trace);
    }

    /// <summary>One of theirs that still flies off makes room. With four others in the sky she is theirs all the same: she was there already.</summary>
    [Fact]
    public void SheIsTheirsWhateverElseIsInTheSky()
    {
        var game = FakeOwn.Flying();
        for (var other = 20u; other < 20 + OwnRules.MostOut - 1; other++) Assert.True(game.All.Begin(new(other), "").Ok);
        game.All.Stop(Ann);
        game.Run(1);
        Assert.Equal((OwnRules.MostOut, OwnPhase.Goes), (game.All.Out, game.Ride.Phase));
        var old = game.Dragon;
        var her = Handover(game);
        Assert.True(game.All.Takes(Ann, "a", her, () => game.Receives(her, new(0, 200, 0))));
        Assert.Equal((OwnRules.MostOut, OwnPhase.Flies, true), (game.All.Out, game.Ride.Phase, game.All.Carries(Ann)));
    }

    /// <summary>Nothing of hers is touched when she can't come over.</summary>
    [Fact]
    public void SheStaysWhereSheIsWhenTheyCantTakeHer()
    {
        var game = FakeOwn.Flying();
        var her = Handover(game);
        var asked = 0;
        Assert.False(game.All.Takes(Ann, "a", her, () => ++asked > 0));
        game.TooFar = true;
        Assert.False(game.All.Takes(Ben, "a", her, () => ++asked > 0));
        game.TooFar = false;
        Assert.False(game.All.Takes(Ben, "a", her, () => ++asked < 0));
        Assert.Equal((1, 1, false), (asked, game.All.Out, game.All.Carries(Ben)));
    }

    private static DragonHandover Handover(FakeOwn game) => new(new(77), new RideSnapshot(new(1, new(77), 1, 900), Ann, SaddlePolicy.ModId, RideStatus.Active, RideReason.None),
        new(new(0, 0, 26), Quaternion.Identity, 0, 0), DragonClips.Glide, 1.2);

    /// <summary>She flies a circle when she is handed over: she goes on in it, and out of it as heavily as she is.</summary>
    [Fact]
    public void HerLeanAndHerTurnGoOn()
    {
        const float bank = 38;
        OwnWay way = new(new(0, 0, 26), DragonWay.Attitude(0, 0, bank), bank: bank);
        AirWish straight = new(0, 0, false, false, false, 0, null, 0);
        var order = way.Step(1 / 30.0, straight, true, null, out _);
        Assert.InRange(order.Bank, bank - 3, bank + 0.1f);
        // As fast as one that leans so far does turn.
        Assert.InRange(way.Turn, 13, 17.5);
        for (var i = 0; i < 120; i++) order = way.Step(1 / 30.0, straight, true, null, out _);
        Assert.InRange(Math.Abs(order.Bank) + Math.Abs(way.Turn), 0, 1);
    }
}
