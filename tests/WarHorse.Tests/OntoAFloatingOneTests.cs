// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Whoever is made for the water can be mounted there: from its back, from the shallows or a bank, and swimming. Nobody else can (<see cref="WaterTests"/>). The server goes at 20 steps a second.</summary>
public sealed class OntoAFloatingOneTests
{
    private const double Dt = 1 / 20.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048);

    public static TheoryData<string> Swimmers => [.. Mounts.All.Where(mount => mount.Reins.Swimmer is not null).Select(mount => mount.Key)];
    public static TheoryData<string> Bathers => [.. Mounts.All.Where(mount => mount.Reins.Swimmer?.Tar is not null).Select(mount => mount.Key)];

    /// <summary>One that floats, with its feet at height 0 and nothing under them.</summary>
    private sealed class Deep
    {
        internal readonly Mount Mount;
        internal readonly FakeWorld World;
        internal readonly SaddleCoordinator Saddle;
        private ulong _step;

        internal Deep(string key, bool tar = false)
        {
            Mount = Mounts.Find(key)!;
            World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true, CanMoveRiders = true, FloatsAt = Mount.Reins.FloatsFrom };
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            if (tar) World.Tar = _ => true;
            else
            {
                World.Afloat.Add(Body);
                World.GroundAt = _ => (Probe.No, default);
            }
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!);
            Saddle.Offer(new HorseBody(Body, Owner, default, Mount.Coats[0].Key));
            Go(1);
        }

        internal Vector3 Seat => Mount.Times.Seat.Position;

        /// <summary>They press the key from that place on it, and are carried all the way. Where they were in each step.</summary>
        internal Vector3[] Up(Vector3 from)
        {
            var under = World.TransformOf(Body)!.Value.Position;      // in tar it has sunk to where it floats
            World.Places[Rider] = new(under.X + from.X, under.Y + from.Y, under.Z + from.Z);
            World.Way.Clear();
            World.Press(Rider, Body);
            Go(4);
            Assert.Equal((1, Rider), (Saddle.RideCount, Saddle.RiderOf(Body)));
            return [.. World.Way.Select(place => place.Position)];
        }

        internal void Go(double seconds, PlayerInputButtons press = 0, double dt = Dt)
        {
            for (var i = 0; i < (int)Math.Round(seconds / dt); i++)
            {
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, default, Vector3.UnitZ, 0, i == 0 ? press : 0, 0);
                Saddle.Tick(new SaddleTick(_step, dt));
                World.StepMoves();
                World.SeatAll();
            }
        }
    }

    /// <summary>Without a jump: no step is longer than a climb's, the first is where they were and the last in the saddle.</summary>
    private static void IsOneWay(Deep one, Vector3 from, Vector3[] way)
    {
        Assert.InRange(Vector3.Distance(from, way[0]), 0, 0.35);
        Assert.Equal(one.Seat, way[^1]);
        Assert.All(way.Zip(way.Skip(1)), pair => Assert.InRange(Vector3.Distance(pair.First, pair.Second), 0, 0.45));
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void WhoSwimsBesideItClimbsUpFromTheHeightTheyAreAt(string key)
    {
        foreach (var (side, low) in new[] { (-1, -0.5f), (1, -0.5f), (-1, -0.85f), (1, 0.1f) })
        {
            var one = new Deep(key);
            Assert.True(one.World.Prompts.ContainsKey(Body), "it has its prompt as it floats");
            var from = new Vector3(side * 2.1f, low, 0.4f);
            var way = one.Up(from);
            IsOneWay(one, from, way);
            Assert.Equal((WayKind.Up, side < 0 ? MountSide.Left : MountSide.Right), (one.World.Shown[0].Note.Kind, one.World.Shown[0].Note.Side));
            // Neither under water nor up into the air: they only ever rise, to the seat.
            Assert.All(way, place => Assert.InRange(place.Y, low - 0.01, one.Seat.Y + 0.01));
            Assert.All(way.Zip(way.Skip(1)), pair => Assert.True(pair.Second.Y >= pair.First.Y - 0.01));
            Assert.False(one.World.Prompts.ContainsKey(Body));
        }
    }

    /// <summary>It lies at the edge of the deep: on their side one can stand.</summary>
    [Theory, MemberData(nameof(Swimmers))]
    public void WhoStandsInTheShallowsClimbsUpFromTheGround(string key)
    {
        var one = new Deep(key);
        one.World.GroundAt = above => above.X < 0 ? (Probe.Yes, above with { Y = -0.3 }) : (Probe.No, default);
        var way = one.Up(new(-2.4f, -0.1f, 0.4f));
        IsOneWay(one, new(-2.4f, -0.1f, 0.4f), way);
        Assert.Equal(-0.3f, one.World.Shown[0].Note.LastY, 0.001f);
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void WhoStandsOnItsBackGoesOverItIntoTheSaddle(string key)
    {
        foreach (var from in new Vector3[] { new(0.3f, 1.6f, -1.4f), new(-0.6f, 1.2f, 0.5f), new(0, 1.5f, 1) })
        {
            var one = new Deep(key);
            var way = one.Up(from);
            IsOneWay(one, from, way);
            Assert.Equal(WayKind.Hurry, Assert.Single(one.World.Shown).Note.Kind);
            // Over it, not round it and not through it.
            Assert.All(way, place => Assert.True(one.Mount.Times.Outline.Depth(new(place.X, place.Z)) > 0));
            Assert.All(way, place => Assert.InRange(place.Y, Math.Min(from.Y, one.Seat.Y) - 0.01, Math.Max(from.Y, one.Seat.Y) + 0.01));
        }
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void OffInTheMiddleOfALakeAndOnAgain(string key)
    {
        var one = new Deep(key);
        one.Up(new(-2.1f, -0.5f, 0.4f));
        one.Go(3, PlayerInputButtons.Sneak);
        Assert.Equal((0, true), (one.Saddle.RideCount, one.World.Prompts.ContainsKey(Body)));
        // Somebody else may be quicker than a rider who is on it already.
        one.Up(new(2.1f, -0.5f, 0.4f));
        Assert.True(one.Saddle.Mount(Rider, Body).Ok);
    }

    /// <summary>In tar the ground beside it is what it lies in: from the bank they get up from the height of the bank.</summary>
    [Theory, MemberData(nameof(Bathers))]
    public void FromTheBankOntoOneThatLiesInTar(string key)
    {
        var one = new Deep(key, tar: true);
        Assert.InRange(one.World.SunkBy(Body), one.Mount.Reins.FloatsFrom - 0.1, one.Mount.Reins.FloatsFrom + 0.1);
        var from = new Vector3(-2.6f, (float)one.Mount.Reins.FloatsFrom, 0.4f);
        var way = one.Up(from);
        IsOneWay(one, from, way);
        Assert.All(way, place => Assert.InRange(place.Y, from.Y - 0.01, one.Seat.Y + 0.01));
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void WhileItDriftsOnlyOneGetsOnAndTheyStartWhereTheyAreNow(string key)
    {
        var one = new Deep(key);
        var other = new EntityId(17);
        one.World.Rules.FriendsMayRide = true;
        one.World.Characters[other] = new(7, Guid.NewGuid());
        one.World.Places[other] = new(2, 0, 0);
        one.World.Places[Rider] = new(-1.7, -0.5, 0.4);
        one.World.Walking.Add(Rider);
        one.World.Press(Rider, Body);
        Assert.Equal("ride/taken", one.Saddle.Mount(other, Body).Key);
        one.World.Places[Body] = new(0.4, -0.3, 0);
        one.Go(0.5, dt: 0.5);
        var start = Assert.Single(one.World.Boarded).Offset.Position;
        Assert.InRange(Vector3.Distance(start, new(-2.1f, -0.2f, 0.4f)), 0, 0.001);
        one.World.Places[Body] = new(0.9, -1, 0);
        one.Go(5, dt: 0.1);
        Assert.Equal(Rider, one.Saddle.RiderOf(Body));
        Assert.Equal(one.Seat, one.World.Riding[Rider].Position);
        Assert.True(Assert.Single(one.World.WalkHolds).Disposed);
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void OnALongStepTheyDontStartRidingHalfwayUp(string key)
    {
        var one = new Deep(key);
        one.World.Places[Rider] = new(0.3, 1.6, -1.4);
        one.World.MoveTakes = 5;
        one.World.Press(Rider, Body);
        one.Go(2 * Dt);
        Assert.True(one.World.MoveOnItsWay);
        one.Go(1.5, dt: 0.5);
        Assert.False(Assert.Single(one.Saddle.Rides).Sat);
        one.Go(1, dt: 0.5);
        Assert.False(Assert.Single(one.Saddle.Rides).Sat);
        one.Go(4);
        Assert.True(Assert.Single(one.Saddle.Rides).Sat);
        Assert.Equal(one.Seat, one.World.Riding[Rider].Position);
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void AFailedClimbDoesntPutTheNextCharacterInTheSaddle(string key)
    {
        var one = new Deep(key);
        one.World.Rules.FriendsMayRide = true;
        one.World.Places[Rider] = new(-2.1, -0.5, 0.4);
        one.World.Press(Rider, Body);
        one.Go(2 * Dt);
        one.World.MoveRefusal = MoveAnswer.Never;
        one.Go(Dt);
        Assert.Equal(0, one.Saddle.RideCount);
        one.World.Characters[Rider] = new(7, Guid.NewGuid());
        one.Go(1);
        Assert.Single(one.World.Boarded);
        Assert.Equal(0, one.World.Held);
        Assert.True(one.World.Prompts.ContainsKey(Body));
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void SentHomeWhileTheyWaitForTheSeat(string key)
    {
        var one = new Deep(key);
        one.World.Places[Rider] = new(-2.1, -0.5, 0.4);
        one.World.Walking.Add(Rider);
        one.World.Press(Rider, Body);
        Assert.Single(one.World.WalkHolds);
        one.Saddle.EndRide(Body, StableReply.No("ride/sent-home"));
        one.Go(1);
        Assert.Empty(one.World.Boarded);
        Assert.Equal(0, one.World.Held);
        Assert.Equal(EntityId.None, one.Saddle.RiderOf(Body));
        Assert.Equal(["ride/sent-home"], one.World.KeysTold(Rider));
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void GoneWhileTheSeatStillMovesThem(string key)
    {
        var one = new Deep(key);
        one.World.Places[Rider] = new(0, 1.5, -1.4);
        one.World.MoveTakes = 3;
        one.World.Press(Rider, Body);
        one.Go(2 * Dt);
        Assert.True(one.World.MoveOnItsWay);
        one.Saddle.Withdraw(Body);
        one.Go(1);
        Assert.Equal(0, one.Saddle.RideCount);
        Assert.Equal(0, one.World.Held);
        Assert.Empty(one.World.Prompts);
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void TheSaddleUnderALowRoofIsntAPlaceForARider(string key)
    {
        var one = new Deep(key);
        var roof = one.Seat.Y + 0.8;
        one.World.Sight = (from, to) => Math.Min(from.Y, to.Y) <= roof && Math.Max(from.Y, to.Y) >= roof ? Probe.No : Probe.Yes;
        one.World.Places[Rider] = new(-2.1, -0.5, 0.4);
        one.World.Press(Rider, Body);
        one.Go(1);
        Assert.Empty(one.World.Boarded);
        Assert.Equal(0, one.World.Held);
        Assert.True(one.World.Prompts.ContainsKey(Body));
    }

    [Theory, MemberData(nameof(Swimmers))]
    public void NoWayThroughAWallOntoItsBack(string key)
    {
        var one = new Deep(key);
        one.World.Sight = (from, to) => from.X < -0.8 && to.X >= -0.8 ? Probe.No : Probe.Yes;
        one.World.Places[Rider] = new(-2.1, -0.5, 0.4);
        one.World.Press(Rider, Body);
        one.Go(1);
        Assert.Empty(one.World.Boarded);
        Assert.Equal(0, one.World.Held);
    }

    /// <summary>What the others' games are told makes the same way there.</summary>
    [Fact]
    public void ALongerWayIsAsLongOnEveryScreen()
    {
        foreach (var mount in Mounts.All)
        {
            var (far, near) = (HurryWay.Over(mount, new(new(0, 1.5f, -2), ClimbWay.Turn(80))), HurryWay.Over(mount, new(mount.Times.Seat.Position + new Vector3(0, 0.2f, 0), Quaternion.Identity)));
            Assert.Equal(MountTimes.HurrySeconds, near.Seconds, 1e-6);
            Assert.InRange(far.Seconds, 0.5, 1);
            foreach (var way in new[] { far, near })
            {
                var other = way.Note.Way()!;
                Assert.Equal(way.Seconds, other.Seconds);
                for (var t = 0.0; t <= way.Seconds; t += 0.05) Assert.Equal(way.At(t), other.At(t));
            }
        }
    }
}
