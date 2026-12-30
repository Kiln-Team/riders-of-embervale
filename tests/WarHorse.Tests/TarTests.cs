// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The game's tar, which is water to the crocodile (<c>parts.swims.tar</c>) and swallows everybody else (<see cref="TarPull"/>).</summary>
public sealed class TarTests
{
    private const double Dt = 1 / 20.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048);

    private static Mount Croc => Mounts.Find("croc")!;

    // ------------------------------------------------------------------------------------------------------------- how deep

    [Fact]
    public void ItGoesDownToWhereItFloatsAndLowerWithOnlyItsEyesOut()
    {
        var bath = Croc.Reins.Swimmer!.Tar!;
        var tar = new TarDepth(bath, 0.8);
        Assert.False(tar.Step(Dt, false));
        var most = 0.0;
        for (var i = 0; i < 40; i++)
        {
            var was = tar.Depth;
            Assert.True(tar.Step(Dt, true));
            most = Math.Max(most, tar.Depth - was);
        }
        Assert.Equal(0.8, tar.Depth, 6);
        Assert.InRange(most, 0, bath.Sinks * Dt + 1e-9);
        for (var i = 0; i < 20; i++) tar.Step(Dt, true, bath.Low);
        Assert.Equal(0.8 + bath.Low, tar.Depth, 6);
        for (var i = 0; i < 20; i++) tar.Step(Dt, true);
        Assert.Equal(0.8, tar.Depth, 6);
    }

    /// <summary>A stone in the pool: it swims on over it. On land it comes up step by step, and the last word is 0, after which the game goes on by itself.</summary>
    [Fact]
    public void AStoneInThePoolDoesntTakeItOutAndTheLastWordIsZero()
    {
        var tar = new TarDepth(Croc.Reins.Swimmer!.Tar!, 0.8);
        for (var i = 0; i < 40; i++) tar.Step(Dt, true);
        for (var i = 0; i < 3; i++) tar.Step(Dt, false);
        Assert.True(tar.Bathes);
        Assert.Equal(0.8, tar.Depth, 6);
        tar.Step(Dt, true);
        List<double> told = [];
        for (var i = 0; i < 60 && tar.Step(Dt, false); i++) told.Add(tar.Depth);
        Assert.False(tar.Bathes);
        Assert.Equal(0, told[^1]);
        Assert.All(told.Zip(told.Skip(1)), pair => Assert.InRange(pair.First - pair.Second, 0, Croc.Reins.Swimmer!.Tar!.Rises * Dt + 1e-9));
        Assert.False(tar.Step(Dt, false));
    }

    // -------------------------------------------------------------------------------------------------------------- a ride

    private sealed class Outing
    {
        internal readonly FakeWorld World;
        internal readonly SaddleCoordinator Saddle;
        internal readonly List<(double Z, double Speed, double Deep)> Way = [];
        private ulong _step;

        /// <summary>Flat, and tar from 12 m on to 60 m.</summary>
        internal Outing(string animal, Action<FakeWorld>? with = null)
        {
            var mount = Mounts.Find(animal)!;
            World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true, FloatsAt = mount.Reins.FloatsFrom, Tar = at => at.Z is > 12 and < 60 };
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            with?.Invoke(World);
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!);
            Saddle.Offer(new HorseBody(Body, Owner, default, mount.Coats[0].Key));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5);
            Way.Clear();
        }

        internal double Z => World.Places[Body].Z;

        internal void Go(double seconds, float forward = 0, PlayerInputButtons hold = 0, PlayerInputButtons press = 0, int holds = 0, Func<bool>? until = null)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
            {
                if (holds > 0 && i % 12 == 0) Saddle.HoldsMove(Rider, holds);
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint | PlayerInputFields.Look, _step, _step,
                    new Vector2(0, forward), Vector3.UnitZ, hold | press, i == 0 ? press : 0, 0);
                World.Obey(Body, Dt);
                Saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
                World.SeatAll();
                Way.Add((Z, World.Driven.Count > 0 ? World.Driven[^1].Speed : 0, World.Lain.Count > 0 ? World.Lain[^1] : 0));
            }
        }
    }

    [Fact]
    public void ItSwimsThroughAPoolAndComesOutOnTheOtherBank()
    {
        var ride = new Outing("croc");
        Assert.Equal([Rider, Body], ride.World.Clean);
        ride.Go(40, 1, hold: PlayerInputButtons.Sprint, until: () => ride.Z > 80);
        Assert.True(ride.Z > 80, $"it is still at {ride.Z:0.0} m");
        Assert.Single(ride.World.Shows, legs => legs == Legs.Swim);
        Assert.DoesNotContain(Legs.Wade, ride.World.Shows);
        // In the middle of it: as deep as in water, and as fast.
        var middle = ride.Way.Where(one => one.Z is > 45 and < 58).ToArray();
        Assert.All(middle, one => Assert.Equal(Croc.Reins.FloatsFrom, one.Deep, 6));
        Assert.True(middle.Max(one => one.Speed) >= Croc.Reins.Swimmer!.Sprint - 0.5, $"{middle.Max(one => one.Speed):0.0} m/s");
        // It is up again a few steps behind the edge, and nothing is told to it after that.
        Assert.Equal(0, ride.World.Lain[^1]);
        Assert.InRange(ride.Way.First(one => one.Z > 60 && one.Deep == 0).Z, 60, 76);
        var told = ride.World.Lain.Count;
        ride.Go(1, 1);
        Assert.Equal(told, ride.World.Lain.Count);
    }

    /// <summary>The picture this animal was made for: nothing of it stands out but its eyes and a bit of its back.</summary>
    [Fact]
    public void WithItsKeyHeldItLiesLowerInTheTar()
    {
        var ride = new Outing("croc");
        ride.Go(20, 1, until: () => ride.Z > 30);
        ride.Go(3);
        var (floats, low) = (Croc.Reins.FloatsFrom, Croc.Reins.Swimmer!.Tar!.Low);
        Assert.Equal(floats, ride.World.Lain[^1], 6);
        ride.Go(1, holds: Croc.KeyMoves.Single(move => move.Held is not null).Slot);
        Assert.Equal(floats + low, ride.World.Lain[^1], 6);
        Assert.Equal(PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", "low")), ride.World.Showing);
        ride.Saddle.HoldsMove(Rider, 0);
        ride.Go(1);
        Assert.Equal(floats, ride.World.Lain[^1], 6);
    }

    /// <summary>There is no bed under it: Crouch gets the rider off there, tapped or held, and takes nobody under.</summary>
    [Fact]
    public void CrouchInTarDoesntDive()
    {
        var ride = new Outing("croc");
        ride.Go(20, 1, until: () => ride.Z > 30);
        ride.Go(6);
        Assert.Contains(Legs.Tread, ride.World.Shows);
        ride.Go(1, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak);
        ride.Go(3);
        Assert.False(ride.Saddle.Carries(Rider));
        // The tar is theirs again, but not in the step they come off; it stays kept off the animal, which lies there as deep as before.
        Assert.Equal([Body], ride.World.Clean);
        Assert.Equal([(Rider, TarDepth.Spares)], ride.World.Spared);
        ride.World.Lain.Clear();
        ride.Go(5);
        Assert.NotEmpty(ride.World.Lain);
        Assert.All(ride.World.Lain, deep => Assert.Equal(Croc.Reins.FloatsFrom, deep, 6));
        ride.Saddle.Withdraw(Body);
        Assert.Empty(ride.World.Clean);
    }

    /// <summary>Waiting for its rider, or sent out into it with nobody on: it never goes deeper than afloat, and comes up on the bank.</summary>
    [Fact]
    public void WithNobodyOnItItFloatsToo()
    {
        var ride = new Outing("croc");
        ride.Saddle.Dismount(Rider);
        ride.Go(4);
        Assert.False(ride.Saddle.Carries(Rider));
        Assert.Empty(ride.World.Lain);
        ride.World.Places[Body] = new(0, 0, 30);
        ride.Go(3);
        Assert.Equal(Croc.Reins.FloatsFrom, ride.World.Lain[^1], 6);
        ride.World.Places[Body] = new(0, 0, 80);
        ride.Go(3);
        Assert.Equal(0, ride.World.Lain[^1]);
        Assert.Equal([Body], ride.World.Clean);
    }

    /// <summary>On a server the rider choked on the crocodile's back, their head a metre above the tar: to the game they stand in it themselves.</summary>
    [Fact]
    public void WhoeverSitsOnTheCrocodileStaysOnTopOfTheTar()
    {
        var ride = new Outing("croc");
        ride.Go(20, 1, until: () => ride.Z > 11);
        Assert.Empty(ride.World.OnTop);
        ride.Go(2, 1);
        ride.World.OnTop.Clear();
        ride.Go(1);
        Assert.Equal(Enumerable.Repeat((Rider, 0.0), 20), ride.World.OnTop);
        // On their own feet they are the game's again.
        ride.Saddle.Dismount(Rider);
        ride.Go(3);
        Assert.False(ride.Saddle.Carries(Rider));
        ride.World.OnTop.Clear();
        ride.Go(1);
        Assert.Empty(ride.World.OnTop);
    }

    /// <summary>On a tongue of land no wider than itself its rider gets off on top of it, not down into the tar beside it, as from a wild one; out in the pool too, where it lies too low for a way down.</summary>
    [Theory]
    [InlineData(0.9, false)]
    [InlineData(30, true)]
    [InlineData(-1, false)]
    public void WithNothingButTarBesideItTheCrocodilesRiderGetsOffOnTopOfIt(double land, bool down)
    {
        var ride = new Outing("croc", world => (world.CanMoveRiders, world.Tar) = (true, at => Math.Abs(at.X) > land || Math.Abs(at.Z) > land + 1.5));
        ride.Go(5);
        Assert.True(ride.Saddle.Carries(Rider));
        ride.World.Shown.Clear();
        ride.Saddle.Dismount(Rider);
        ride.Go(5);
        Assert.False(ride.Saddle.Carries(Rider));
        Assert.Equal(down ? 1 : 0, ride.World.Shown.Count);
    }

    // -------------------------------------------------------------------------------------------- everybody else sinks in it

    private static TarHold Hold => TarBath.Known!.Holds;

    /// <summary>All mounts but the crocodile sink and drown in the tar. As a player on foot does, and with their rider.</summary>
    [Theory]
    [InlineData("horse")]
    [InlineData("pegasus")]
    [InlineData("leopard")]
    [InlineData("fox")]
    [InlineData("scorpion")]
    [InlineData("turtle")]
    public void AnyOtherSinksSlowlyAndDrownsAndItsRiderAfterIt(string animal)
    {
        var (ride, mount) = (new Outing(animal), Mounts.Find(animal)!);
        var (mouth, crown, seconds) = (mount.Reins.BreathesAt, mount.Times.Seat.Position.Y + 1.49, mount.Reins.SinksFor ?? Hold.Under);
        ride.World.Places[Body] = new(0, 0, 40);
        ride.Go(0.5);
        var (from, under, over) = (ride.World.SunkBy(Body), -1.0, -1.0);
        List<double> deep = [from];
        // They hear of it at once, at the first centimetres.
        Assert.Contains(ride.World.Told, told => told.Line.Key == "ride/sinking");
        for (var i = 1; i <= 20 / Dt && ride.World.Lost.Count < 7; i++)
        {
            ride.Go(Dt);
            deep.Add(ride.World.SunkBy(Body));
            if (under < 0 && deep[^1] >= mouth) under = i * Dt;
            if (over < 0 && ride.World.SunkBy(Rider) >= Hold.Chokes) over = i * Dt;
            if (under < 0) Assert.Empty(ride.World.Lost);
        }
        // Down all the way, never up, and no jerk in it.
        Assert.All(deep.Zip(deep.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, 0, mouth / seconds * Dt + 1e-9));
        Assert.Equal((mouth - from) / mouth * seconds, under, 0.1);
        // Then 15 of 100 health every half second: nothing of it is left after seven of them.
        Assert.Equal(7, ride.World.Lost.Count);
        Assert.All(ride.World.Lost, gone => Assert.Equal((Body, 0.15), (gone.Body, Math.Round(gone.Share, 6))));
        Assert.Equal(under + 7 * Hold.Every, (deep.Count - 1) * Dt, 0.11);
        Assert.Equal(Rider, Assert.Single(ride.World.Told, told => told.Line.Key == "ride/sinking").Player);
        // It goes on down with them: the game has them choke when their own head is under.
        ride.Go(5);
        Assert.Equal(crown + 0.1, ride.World.SunkBy(Body), 6);
        Assert.Equal(Hold.Chokes + 0.1, ride.World.SunkBy(Rider), 6);
        Assert.True(over < 0 || over > under, $"the rider chokes after {over:0.0} s, it after {under:0.0} s");
    }

    /// <summary>Getting out has to be possible for each of them: whoever turns round within a second and a half of hearing that it sinks loses nothing. In at full speed, round with the turn it has at the tar's
    /// pace, and back the straight way: in tar-16 the turtle, which needs seven seconds for half a turn, was dead before it was round.</summary>
    [Theory]
    [InlineData("horse")]
    [InlineData("pegasus")]
    [InlineData("leopard")]
    [InlineData("fox")]
    [InlineData("scorpion")]
    [InlineData("turtle")]
    public void WhoeverTurnsRoundInTimeGetsOut(string animal)
    {
        const double reacts = 1.5, brakes = 12;
        var reins = Mounts.Find(animal)!.Reins;
        var top = new[] { reins.Trot, reins.Canter, reins.Gallop }.Max();
        var (sinks, deep, far, side, turned, pace, heard, t) = (reins.BreathesAt / (reins.SinksFor ?? Hold.Under), 0.0, 0.0, 0.0, 0.0, top, -1.0, 0.0);
        for (; far >= 0; t += Dt)
        {
            Assert.True(t < 60, $"{animal} never comes out");
            // The game's own share: half of its pace from the first step on, a fifth from a quarter of a metre.
            pace = Math.Max(top * (deep < 0.25 ? 0.5 : 0.2), pace - brakes * Dt);
            if (heard < 0 && deep >= TarPull.Told) heard = t;
            if (heard >= 0 && t >= heard + reacts) turned = Math.Min(180, turned + reins.TurnRate(pace) * Dt);
            (far, side) = (far + pace * Math.Cos(turned * Math.PI / 180) * Dt, side + pace * Math.Sin(turned * Math.PI / 180) * Dt);
            var to = far < Hold.Edge ? Hold.Steps : far < Hold.Bank ? reins.BreathesAt * Hold.Wades : double.MaxValue;
            deep = deep < to ? Math.Min(to, deep + sinks * Dt) : Math.Max(to, deep - TarDepth.MostUp);
            Assert.True(deep < reins.BreathesAt, $"{animal} is under after {t:0.0} s, {far:0.0} m out and turned by {turned:0} degrees");
        }
    }

    [Theory]
    [InlineData("horse")]
    [InlineData("scorpion")]
    public void ByTheBankItIsShallowAndNobodyDrowns(string animal)
    {
        var (ride, mount) = (new Outing(animal), Mounts.Find(animal)!);
        ride.World.Places[Body] = new(0, 0, 14.2f);
        ride.Go(30);
        Assert.Equal(mount.Reins.BreathesAt * Hold.Wades, ride.World.SunkBy(Body), 6);
        Assert.Empty(ride.World.Lost);
        Assert.Single(ride.World.Told, told => told.Line.Key == "ride/sinking");
        Assert.All(ride.World.OnTop, told => Assert.Equal(0, told.Depth));
    }

    /// <summary>The land beside it is still loading as it comes to stand at the very edge: it doesn't sink there meanwhile, nor afterwards. Where the land never comes it goes down, as in the middle.</summary>
    [Fact]
    public void WhileTheBankIsStillLoadingItDoesntSinkAtTheEdge()
    {
        var ride = new Outing("horse");
        ride.World.Loads = true;
        ride.World.Places[Body] = new(0, 0, 13.5f);
        ride.Go(0.5);
        ride.World.Loads = false;
        ride.Go(10);
        Assert.Equal(Hold.Steps, ride.World.SunkBy(Body), 6);
        ride.World.Loads = true;
        ride.World.Places[Body] = new(0, 0, 30);
        ride.Go(8);
        Assert.True(ride.World.SunkBy(Body) > 0.5, "it stays on top for good");
    }

    /// <summary>Beside firm ground anybody has their step again: the game leaves a body in the ground only what is left of it over its depth, and never less than ten centimetres (tar-14: no mount, and
    /// not the crocodile either, came up the lowest bank).</summary>
    [Theory]
    [InlineData("horse", true)]
    [InlineData("turtle", true)]
    [InlineData("croc", true)]
    [InlineData("croc", false)]
    public void WhoeverComesToTheBankCanStepOntoIt(string animal, bool ridden)
    {
        var ride = new Outing(animal);
        if (!ridden) ride.Saddle.Dismount(Rider);
        ride.World.Places[Body] = new(0, 0, 30);
        ride.Go(3);
        var deep = ride.World.SunkBy(Body);
        Assert.True(deep > 0.5, $"{deep:0.00} m deep");
        ride.World.Places[Body] = new(0, 0, 13.5f);
        List<double> all = [deep];
        ride.Go(1.5, until: () =>
        {
            all.Add(ride.World.SunkBy(Body));
            return false;
        });
        Assert.Equal(Hold.Steps, all[^1], 6);
        Assert.All(all.Zip(all.Skip(1)), pair => Assert.InRange(pair.First - pair.Second, -0.02, TarDepth.MostUp + 1e-9));
        // Away from it again it is as deep as before.
        ride.World.Places[Body] = new(0, 0, 30);
        ride.Go(3);
        Assert.True(ride.World.SunkBy(Body) > 0.5);
        // A wall in the tar is no bank.
        ride.World.GroundAt = above => (Probe.Yes, above with { Y = above.Z < 12 ? 3 : 0 });
        ride.World.Places[Body] = new(0, 0, 13.5f);
        ride.Go(2);
        Assert.True(ride.World.SunkBy(Body) > 0.5, "it came up at a wall");
    }

    /// <summary>The wild one's home may be two steps from the bank: as long as it only lies there it stays in the tar, and it comes up once it wants to go ashore (bait-3: it lay on top of it).</summary>
    [Fact]
    public void AtHomeByTheBankItStaysInTheTar()
    {
        var world = new FakeWorld { SeatBody = Body, KnowsFeet = true, Tar = at => at.Z is > 12 and < 60 };
        world.Places[Body] = new(0, 0, 13.5f);
        var tar = new TarDepth(Croc.Reins.Swimmer!.Tar!, Croc.Reins.FloatsFrom);
        void Go(double seconds, bool rests)
        {
            for (var i = 0; i < seconds / Dt; i++) Assert.True(tar.Keeps(world, Body, Dt, Croc.Reins.Swimmer!.Tar!.Low, rests));
        }
        Go(3, true);
        Assert.Equal(Croc.Reins.FloatsFrom + Croc.Reins.Swimmer!.Tar!.Low, world.SunkBy(Body), 6);
        Go(1.5, false);
        Assert.Equal(Hold.Steps, world.SunkBy(Body), 6);
        Go(3, true);
        Assert.Equal(Croc.Reins.FloatsFrom + Croc.Reins.Swimmer!.Tar!.Low, world.SunkBy(Body), 6);
    }

    /// <summary>Its rider left the server in the middle of the roll: the ride had it deep in the tar, the wild one's own keeper still remembered the bank, lifted it all at once, and it fell through the world (many-1). Whoever sees
    /// to it goes on from the depth it has, and no step lifts it by more than the game can follow.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoeverSeesToItNextGoesOnFromTheDepthItHas(bool stands)
    {
        var tarred = true;
        var world = new FakeWorld { SeatBody = Body, KnowsFeet = true, Tar = at => tarred && at.Z is > 12 and < 60 };
        world.Places[Body] = new(0, 0, 13.5f);
        var bath = Croc.Reins.Swimmer!.Tar!;
        var (wild, ride) = (new TarDepth(bath, Croc.Reins.FloatsFrom), new TarDepth(bath, Croc.Reins.FloatsFrom));
        // At the bank with the meat, then out into the pool with its rider.
        for (var i = 0; i < 3 / Dt; i++) wild.Keeps(world, Body, Dt);
        Assert.Equal(Hold.Steps, world.SunkBy(Body), 6);
        world.Places[Body] = new(0, 0, 36);
        for (var i = 0; i < 6 / Dt; i++) ride.Keeps(world, Body, Dt);
        Assert.Equal(Croc.Reins.FloatsFrom, world.SunkBy(Body), 6);

        // From one step to the next the ride is over. The look at the ground may just then have nothing to say.
        tarred = stands;
        for (var (i, was) = (0, world.SunkBy(Body)); i < 3 / Dt; i++)
        {
            wild.Keeps(world, Body, Dt);
            var deep = world.SunkBy(Body);
            Assert.True(deep >= was - TarDepth.MostUp - 1e-6, $"lifted by {was - deep:0.00} m in step {i}");
            was = deep;
        }
        Assert.Equal(stands ? Croc.Reins.FloatsFrom : 0, world.SunkBy(Body), 6);
    }

    /// <summary>The other way round: it lay afloat two steps from the bank as they got on, and the ride took them ashore, as every ride in tar does. There it stands on the firm ground, and isn't put into it as deep as it lay
    /// before; out in the tar it stays afloat, without coming up for a moment.</summary>
    [Theory]
    [InlineData(5.0)]
    [InlineData(36.0)]
    public void AfterARideNothingCountsOfHowItLayBefore(double ends)
    {
        var world = new FakeWorld { SeatBody = Body, KnowsFeet = true, Tar = at => at.Z is > 12 and < 60 };
        world.Places[Body] = new(0, 0, 14.5f);
        var bath = Croc.Reins.Swimmer!.Tar!;
        var (wild, ride) = (new TarDepth(bath, Croc.Reins.FloatsFrom), new TarDepth(bath, Croc.Reins.FloatsFrom));
        for (var i = 0; i < 3 / Dt; i++) wild.Keeps(world, Body, Dt);
        Assert.Equal(Croc.Reins.FloatsFrom, world.SunkBy(Body), 6);
        wild.LetsGo();
        for (var i = 0; i < 1 / Dt; i++) ride.Keeps(world, Body, Dt);
        world.Places[Body] = new(0, 0, (float)ends);
        for (var i = 0; i < 3 / Dt; i++) ride.Keeps(world, Body, Dt);
        var deep = world.SunkBy(Body);
        Assert.Equal(ends > 12 ? Croc.Reins.FloatsFrom : 0, deep, 6);

        // The first step of the wild one's own counts as long as one may.
        for (var i = 0; i < 2 / Dt; i++)
        {
            wild.Keeps(world, Body, i == 0 ? 0.2 : Dt);
            Assert.Equal(deep, world.SunkBy(Body), 6);
        }
    }

    /// <summary>Straight across a small one: it holds them back, and they are out of it before it is over. On the bank they are up again at once, and in no step by more than the game can follow.</summary>
    [Theory]
    [InlineData("horse")]
    [InlineData("leopard")]
    [InlineData("fox")]
    public void WhoeverGoesOnGetsOutInTime(string animal)
    {
        var ride = new Outing(animal);
        ride.World.Tar = at => at.Z is > 12 and < 22;
        List<double> deep = [];
        ride.Go(30, 1, hold: PlayerInputButtons.Sprint, until: () =>
        {
            deep.Add(ride.World.SunkBy(Body));
            return ride.Z > 45;
        });
        Assert.True(ride.Z > 45, $"it is still at {ride.Z:0.0} m");
        Assert.True(deep.Max() > 0.5, $"{deep.Max():0.00} m deep");
        Assert.Empty(ride.World.Lost);
        Assert.Equal(0, deep[^1]);
        Assert.All(deep.Zip(deep.Skip(1)), pair => Assert.InRange(pair.First - pair.Second, -1, TarDepth.MostUp + 1e-9));
    }

    /// <summary>The slow pace is the tar's and stays, but whoever hears that it sinks turns round as on land: at the tar's own rate half a turn took five of their seven seconds (tar-13).</summary>
    [Theory]
    [InlineData("horse")]
    [InlineData("turtle")]
    public void WhoeverTurnsRoundInItTurnsAsOnLand(string animal)
    {
        var ride = new Outing(animal);
        ride.Go(1);
        Assert.Empty(ride.World.Turns);
        ride.World.Places[Body] = new(0, 0, 40);
        ride.Go(1);
        Assert.Equal(Body, Assert.Single(ride.World.Turns));
        Assert.DoesNotContain(Body, ride.World.Clean);
        ride.World.Places[Body] = new(0, 0, 0);
        ride.Go(1);
        ride.World.Places[Body] = new(0, 0, 40);
        ride.Go(1);
        Assert.Single(ride.World.Turns);
        ride.Saddle.Withdraw(Body);
        Assert.Empty(ride.World.Turns);
    }

    [Fact]
    public void ItNeitherJumpsNorIsClimbedOutThere()
    {
        var ride = new Outing("horse");
        ride.World.Places[Body] = new(0, 0, 40);
        ride.Go(2);
        Assert.InRange(ride.World.SunkBy(Body), Hold.Jumps, SaddleRoom.HighestStep);
        ride.World.Driven.Clear();
        ride.Go(0.5, 1, hold: PlayerInputButtons.Jump, press: PlayerInputButtons.Jump);
        Assert.NotEmpty(ride.World.Driven);
        Assert.DoesNotContain(ride.World.Driven, order => order.Jump);
        // Deeper than a step up: whoever wants out of the saddle lets go, and is in the tar as deep as their feet are.
        ride.Go(4);
        var deep = ride.World.SunkBy(Body);
        Assert.True(deep > SaddleRoom.HighestStep);
        ride.World.Places[Rider] = new(0, 0.6 - deep, 40);
        ride.World.OnTop.Clear();
        ride.Go(0.2, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak);
        Assert.False(ride.Saddle.Carries(Rider));
        Assert.Equal(1, ride.World.LetGoCalls);
        Assert.Equal(deep - 0.6, ride.World.SunkBy(Rider), 0.1);
        // Nobody gets on it there any more.
        Assert.Equal("ride/not-now", ride.Saddle.Mount(Rider, Body).Key);
        // And nobody rides it: it drowns alone.
        ride.Go(6);
        Assert.NotEmpty(ride.World.Lost);
    }

    /// <summary>Its wings get it out until it is half gone. What is still in the tar as it rises is told on, step by step.</summary>
    [Theory]
    [InlineData(2.5, true)]
    [InlineData(5, false)]
    public void ThePegasusTakesOffUntilItIsHalfSunk(double seconds, bool flies)
    {
        var ride = new Outing("pegasus", world => world.Sky = new FakeSky(world, Body));
        ride.World.Places[Body] = new(0, 0, 40);
        ride.Go(seconds);
        ride.Go(1, 1, hold: PlayerInputButtons.Jump, press: PlayerInputButtons.Jump);
        Assert.Equal(flies ? 1 : 0, ((FakeSky)ride.World.Sky!).TakeOffs);
    }

    [Fact]
    public void AsItRisesOutOfItItIsToldWhatIsStillUnder()
    {
        var world = new FakeWorld { KnowsFeet = true, Tar = _ => true };
        world.Places[Body] = new(0, 0, 0);
        world.SetHealth(Body, 500, 500);
        var pull = new TarPull(world, Body, Mounts.Find("pegasus")!, TarBath.Known!);
        for (var i = 0; i < 3.2 / Dt; i++) pull.Step(Dt, false, true);
        var deep = pull.Depth;
        Assert.InRange(deep, 0.8, 1.1);
        Assert.False(pull.Caught);
        // The game has it at 0 in the air, and its body where it flies.
        world.Deeps.Clear();
        for (var up = 0.0; up < deep + 0.5; up += 0.25)
        {
            world.Places[Body] = new(0, up - deep, 0);
            world.Deeps.Clear();
            pull.Step(Dt, true, true);
            Assert.Equal(Math.Max(0, deep - up), world.SunkBy(Body), 6);
        }
        Assert.Equal(0, pull.Depth);
    }

    /// <summary>It died in it: the game would lift it again.</summary>
    [Fact]
    public void ADeadOneStaysDown()
    {
        var ride = new Outing("horse");
        ride.World.Places[Body] = new(0, 0, 40);
        ride.Go(8);
        ride.World.SetHealth(Body, 0, 500);
        ride.Saddle.HorseFell(Body);
        var deep = ride.World.SunkBy(Body);
        ride.World.Lost.Clear();
        ride.Go(2);
        Assert.False(ride.Saddle.Carries(Rider));
        Assert.True(ride.World.SunkBy(Body) >= deep);
        Assert.Empty(ride.World.Lost);
        // What lies somewhere to be helped up isn't sunk by us.
        var lying = new EntityId(4096);
        ride.World.Places[lying] = new(1, 0, 40.5);
        ride.Saddle.OfferHelp(lying, Owner, _ => Task.FromResult(StableReply.Done("")));
        ride.Go(1);
        Assert.False(ride.World.Deeps.ContainsKey(lying));
    }

    /// <summary>Out in the pool nobody gets to one that falls; by the bank, where it is belly deep, and on the land they do. The crocodile's own body floats, but whoever goes there sinks.</summary>
    [Theory]
    [InlineData("horse", 40, true)]
    [InlineData("leopard", 40, true)]
    [InlineData("horse", 13, false)]
    [InlineData("horse", 0, false)]
    [InlineData("croc", 40, true)]
    [InlineData("croc", 0, false)]
    public void TheTarKeepsWhatFallsOutInThePool(string animal, double z, bool keeps)
    {
        var ride = new Outing(animal);
        ride.World.Places[Body] = new(0, 0, z);
        ride.Go(4);
        Assert.Equal(keeps, ride.Saddle.Swallowed(Body));
        Assert.False(ride.Saddle.Swallowed(new(4099)));
    }

    /// <summary>A wild one, and one of the stable that nobody rides: the same, until nobody sees to it any more. What makes one sturdy doesn't make it breathe tar.</summary>
    [Fact]
    public void WithNobodyOnThemTheyDrownToo()
    {
        var ride = new Outing("horse");
        ride.Saddle.Dismount(Rider);
        ride.Go(4);
        EntityId wild = new(4098);
        ride.World.Places[wild] = new(5, 0, 40);
        ride.World.SetHealth(wild, 300, 300);
        ride.Saddle.Sinks(wild, Mounts.Default);
        ride.World.Lost.Clear();
        ride.Go(7);
        Assert.DoesNotContain(ride.World.Lost, gone => gone.Body == wild);
        ride.Go(2);
        Assert.All(ride.World.Lost, gone => Assert.Equal((wild, 0.15), (gone.Body, Math.Round(gone.Share, 6))));
        Assert.InRange(ride.World.Lost.Count, 2, 4);
        Assert.DoesNotContain(ride.World.Told, told => told.Line.Key == "ride/sinking");
        ride.Saddle.SinksNoMore(wild);
        // The crocodile is at home there.
        ride.Saddle.Sinks(wild, Croc);
        ride.World.Lost.Clear();
        ride.Go(10);
        Assert.DoesNotContain(ride.World.Lost, gone => gone.Body == wild);
    }

    /// <summary>On a server every mount crept in tar at 0.2 m/s: the game leaves a body a fifth of its pace there, and we took that for a wall and pulled it up on top of that. And it comes out of it with
    /// the pace it had in it, not with the one it was asked for all the while.</summary>
    [Theory]
    [InlineData("horse")]
    [InlineData("leopard")]
    [InlineData("scorpion")]
    [InlineData("turtle")]
    public void TheTarHoldsThemBackAndNobodyElseDoes(string animal)
    {
        var ride = new Outing(animal);
        var reins = Mounts.Find(animal)!.Reins;
        ride.Go(20, 1, hold: PlayerInputButtons.Sprint, until: () => ride.Z > 12);
        ride.Go(4, 1, hold: PlayerInputButtons.Sprint);
        ride.Way.Clear();
        ride.Go(2, 1, hold: PlayerInputButtons.Sprint);
        var inIt = (ride.Way[^1].Z - ride.Way[0].Z) / (Dt * (ride.Way.Count - 1));
        Assert.InRange(inIt, reins.Gallop * FakeWorld.TarLeaves * 0.75, reins.Gallop * FakeWorld.TarLeaves * 1.25);
        // The turtle does half a metre a second in it.
        ride.Go(150, 1, hold: PlayerInputButtons.Sprint, until: () => ride.Z > 59);
        ride.Way.Clear();
        ride.Go(6, 1, hold: PlayerInputButtons.Sprint);
        var paces = ride.Way.Zip(ride.Way.Skip(1), (a, b) => (b.Z - a.Z) / Dt).ToArray();
        Assert.True(paces[^1] > inIt * 2, $"on land it goes {paces[^1]:0.0} m/s");
        Assert.All(paces.Zip(paces.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, -1, 1));
    }

    /// <summary>What is in its way stops it in the tar as well.</summary>
    [Fact]
    public void AWallInTheTarIsStillAWall()
    {
        var reins = Mounts.Default.Reins;
        var hand = new Handling(reins);
        hand.Take(0, reins.Gallop, 0);
        var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Sprint, 1, 1, new Vector2(0, 1), Vector3.UnitZ, PlayerInputButtons.Sprint, 0, 0);
        void Go(double seconds, double share, Func<double, double> goes)
        {
            for (var i = 0; i < seconds / Dt; i++) hand.Step(new HandlingStep(Dt, keys, default, goes(hand.Pace), 0, false, false, Leaves: share));
        }
        Go(3, 0.2, pace => pace * 0.2);
        Assert.InRange(hand.Pace, reins.Gallop - 1, reins.Gallop);
        Go(1, 0.2, _ => 0);
        Assert.InRange(hand.Pace, 0, Reins.StuckSpeed + 1);
    }

    /// <summary>The crocodile keeps the tar's effects in spite of Kiln, for the ground gives them again in every step: what they take is put back, and in the end nothing of it is left.</summary>
    [Fact]
    public void WhatTheTarTakesOffTheCrocodileIsPutBack()
    {
        var (lift, has) = (new TarLift(), 1.0);
        void Step(double game, double right, bool bathes = true)
        {
            has += game;
            if (lift.Step(has, bathes) is { } to) has = to;
            Assert.Equal(right, has, 6);
        }
        Step(0, 1);
        Step(-0.5, 1);
        Step(-0.3, 1);
        for (var i = 0; i < 5; i++) Step(0, 1);
        // Another slowing that is on it for a while.
        Step(-0.3, 1);
        // On the bank: one ends after the other, and the last of them is over.
        Step(0, 1, false);
        Step(0.5, 1, false);
        Step(0.3, 1, false);
        Step(0.3, 1, false);
        Assert.Equal(0, lift.Put);
        // On land nothing is put back on it: whoever slows it there does.
        Step(-0.3, 0.7, false);
        Step(0.3, 1, false);
        // One that goes faster than others keeps that.
        Step(0.2, 1.2);
        // Given back in the middle of it.
        Step(-0.2, 1);
        Step(-0.8, 1);
        Assert.Equal(0.2, lift.Ends(has)!.Value, 6);
    }

    // ------------------------------------------------------------------------------------------------ wild tar swimmers

    private sealed class WildTarScene : IDisposable
    {
        internal readonly KilnHarness Kiln = new();
        internal readonly ModHandle Mod;
        internal readonly LiveWorld World;
        internal readonly LiveSaddle Saddle;
        internal readonly LiveWild Wild;
        internal readonly TarBath Bath = Croc.Reins.Swimmer!.Tar!;
        internal readonly List<(EntityId Body, uint Effect)> Active = [];
        internal int Granted;

        internal WildTarScene()
        {
            Mod = Stand.Start(Kiln);
            var log = Mod.Context.Log;
            World = new LiveWorld(null!, log);
            World.Tar.Grants = (who, effect) =>
            {
                Granted++;
                var entry = (who, effect);
                Active.Add(entry);
                return new Release(() => Active.Remove(entry));
            };
            Saddle = new LiveSaddle(null!, World, log);
            World.Herd = new Herd(World, Saddle, Saddle, World, World, World, World, log);
            Wild = new LiveWild(World, Saddle, log);
            Kiln.Capabilities.Override("identity.entities", true);
            Kiln.Capabilities.Override("attachments.player", true);
        }

        internal EntityId SpawnAndSteer()
        {
            var body = Kiln.Entities.Create(new WorldPosition(0, 0, 30));
            Kiln.Step();
            Kiln.As(Mod, () =>
            {
                Wild.Track(body, Croc);
                Wild.Steer(body, default);
            });
            return body;
        }

        public void Dispose() => Kiln.Dispose();

        private sealed class Release(Action does) : IDisposable
        {
            private Action? _does = does;
            public void Dispose() => Interlocked.Exchange(ref _does, null)?.Invoke();
        }
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("forget")]
    [InlineData("world")]
    public void AWildTarSwimmerLeavesLiveTarWhenItsBodyGoes(string how)
    {
        using var scene = new WildTarScene();
        var body = scene.SpawnAndSteer();
        Assert.Equal(1, scene.World.Tar.Swimmers);
        Assert.Equal(scene.Bath.Effects.Count, scene.Active.Count);
        Assert.Null(scene.Kiln.As(scene.Mod, () => scene.World.Tar.SwimsIn(body, scene.Bath)));

        scene.Kiln.As(scene.Mod, () =>
        {
            if (how == "remove") scene.Wild.Remove(body);
            else if (how == "forget") scene.Wild.Forget(body);
            else scene.Wild.Forget();
            scene.World.Tar.Passes();
        });

        Assert.Equal(0, scene.World.Tar.Swimmers);
        Assert.Empty(scene.Active);
        scene.Kiln.As(scene.Mod, () =>
        {
            using var next = scene.World.Tar.SwimsIn(body, scene.Bath);
            Assert.NotNull(next);
        });
    }

    [Fact]
    public void ATamedTarSwimmerTakesOverItsTarRegistrationFromTheWild()
    {
        using var scene = new WildTarScene();
        var body = scene.SpawnAndSteer();
        var wildGrants = scene.Granted;

        var takeBack = scene.Kiln.As(scene.Mod, () => scene.Wild.HandOver(body));
        Assert.NotNull(takeBack);
        scene.Kiln.As(scene.Mod, scene.World.Tar.Passes);
        Assert.Equal(0, scene.World.Tar.Swimmers);
        Assert.Empty(scene.Active);

        Assert.True(scene.Kiln.As(scene.Mod, () => scene.World.Herd.Saddle.Offer(new HorseBody(body, Owner, default, Croc.Coats[0].Key))));
        scene.Kiln.As(scene.Mod, () => scene.World.Herd.Saddle.Tick(new SaddleTick(1, Dt)));
        Assert.Equal(1, scene.World.Tar.Swimmers);
        Assert.Equal(scene.Bath.Effects.Count, scene.Active.Count);
        Assert.True(scene.Granted > wildGrants);

        scene.Kiln.As(scene.Mod, () =>
        {
            scene.World.Herd.Saddle.Withdraw(body);
            scene.World.Tar.Passes();
        });
        Assert.Equal(0, scene.World.Tar.Swimmers);
        Assert.Empty(scene.Active);
    }

    [Fact]
    public void ARolledBackHandoverRestoresWildTarProtection()
    {
        using var scene = new WildTarScene();
        var body = scene.SpawnAndSteer();
        var firstGrants = scene.Granted;

        var takeBack = scene.Kiln.As(scene.Mod, () => scene.Wild.HandOver(body));
        Assert.NotNull(takeBack);
        Assert.Equal(0, scene.World.Tar.Swimmers);

        scene.Kiln.As(scene.Mod, () =>
        {
            takeBack();
            scene.World.Tar.Passes();
        });
        Assert.Equal(1, scene.World.Tar.Swimmers);
        Assert.Equal(scene.Bath.Effects.Count, scene.Active.Count);
        Assert.True(scene.Granted > firstGrants);
        Assert.Null(scene.Kiln.As(scene.Mod, () => scene.World.Tar.SwimsIn(body, scene.Bath)));

        scene.Kiln.As(scene.Mod, () =>
        {
            scene.Wild.Remove(body);
            scene.World.Tar.Passes();
        });
        Assert.Equal(0, scene.World.Tar.Swimmers);
        Assert.Empty(scene.Active);
    }

    [Fact]
    public void ARolledBackHandoverDoesNotRegisterAGoneTarSwimmer()
    {
        using var scene = new WildTarScene();
        var body = scene.SpawnAndSteer();

        var takeBack = scene.Kiln.As(scene.Mod, () => scene.Wild.HandOver(body));
        Assert.NotNull(takeBack);
        Assert.True(scene.Kiln.Entities.Destroy(body));
        scene.Kiln.Step();

        scene.Kiln.As(scene.Mod, () =>
        {
            takeBack();
            scene.World.Tar.Passes();
        });
        Assert.Equal(0, scene.World.Tar.Swimmers);
        Assert.Empty(scene.Active);
    }
}
