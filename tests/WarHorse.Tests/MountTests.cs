// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Getting on and off as the rider sees it: the walk to the stirrup, the climb, and the way down, whatever comes between.</summary>
public sealed class MountTests : IDisposable
{
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly CharacterKey Friend = new(6, Owner.Id);
    private static readonly EntityId Rider = new(16), Other = new(17), Horse = new(2048);
    private const double Step = 1 / 60.0;

    private readonly FakeWorld _world = new() { SeatBody = Horse, CanMoveRiders = true };
    private readonly SaddleCoordinator _saddle;
    private readonly Moments _moments = new();
    private ulong _step;

    public MountTests()
    {
        _world.Characters[Rider] = Owner;
        _world.Characters[Other] = Friend;
        _world.Places[Horse] = new(100, 20, -40);
        _world.Yaws[Horse] = 35;
        _world.GroundAt = above => (Probe.Yes, above with { Y = 20 });
        Stand(-1.6, -1.2);
        _world.SetHealth(Horse, 500, 500);
        _world.AsksOnce = true;
        _saddle = new SaddleCoordinator(_world, new SaddleCombatEngine(_world), null!);
        _saddle.Offer(new HorseBody(Horse, Owner, default, Liveries.Default));
    }

    public void Dispose() => _moments.Dispose();

    /// <summary>The player stands here on the horse, looking at it.</summary>
    private void Stand(double x, double z, EntityId? who = null)
    {
        _world.Places[who ?? Rider] = SaddleRoom.InWorld(_world.TransformOf(Horse)!.Value, new((float)x, 0, (float)z));
        _world.Yaws[who ?? Rider] = 35 + Math.Atan2(-x, -z) * 180 / Math.PI;
    }

    private void Tick(int steps = 1)
    {
        for (var i = 0; i < steps; i++)
        {
            _world.Asked = false;
            _saddle.Tick(new SaddleTick(++_step, Step));
            _world.StepMoves();
            _world.SeatAll();
        }
    }

    private void Tick(double seconds) => Tick((int)Math.Round(seconds / Step));

    private void Crouch() => _world.Input.Current = FakeWorld.Keys(_step + 1, PlayerInputButtons.Sneak);

    private void Mounts()
    {
        _world.Press(Rider, Horse);
        Tick(3.0);
        Assert.Contains("Mounted", _moments.Names);
    }

    [Fact]
    public void ARideBeginsWhereThePlayerStandsAndEndsUpInTheSaddle()
    {
        _world.Press(Rider, Horse);
        var seat = Assert.Single(_world.Boarded);
        Assert.Equal(-1.6f, seat.Offset.Position.X, 3);
        Assert.Equal(-1.2f, seat.Offset.Position.Z, 3);
        Assert.Equal(0f, seat.Offset.Position.Y, 3);
        Tick(2);
        Assert.False(_world.Prompts.ContainsKey(Horse));
        Tick(3.0);

        Assert.Equal(SaddlePolicy.SaddleOffset, _world.Riding[Rider]);
        Assert.Equal(["Climbing", "Stepped", "Stepped", "InStirrup", "Mounted"], _moments.Names);
        Assert.All(_moments.Sides, s => Assert.Equal(MountSide.Left, s.Side));
        Assert.Equal(["saddle_up_l3", null], _world.Views[0].Moves);
        for (var i = 1; i < _world.Way.Count; i++)
            Assert.True((_world.Way[i].Position - _world.Way[i - 1].Position).Length() < 0.15, $"move {i} of {_world.Way.Count}");
        Assert.True(_world.HeldStill > 60);
    }

    [Theory]
    [InlineData(17), InlineData(18), InlineData(40), InlineData(41), InlineData(64), InlineData(65), InlineData(80), InlineData(81), InlineData(100), InlineData(101)]
    public void ASlowServerStepDoesntThrowTheRider(int at)
    {
        Stand(-3.2, 0.9);
        _world.Press(Rider, Horse);
        Tick(at);
        for (var i = 0; i < 2; i++)                          // two steps in a row took twice as long
        {
            _saddle.Tick(new SaddleTick(++_step, 2 * Step));
            _world.StepMoves();
            _world.SeatAll();
        }
        Tick(3.0);
        for (var i = 1; i < _world.Way.Count; i++)
            Assert.InRange((_world.Way[i].Position - _world.Way[i - 1].Position).Length(), 0, 0.151);
        Assert.Equal(SaddlePolicy.SaddleOffset, _world.Riding[Rider]);
        Assert.Contains("Mounted", _moments.Names);
    }

    [Fact]
    public void AfterAServerFrozeTheRiderIsBackOnTheWaySoon()
    {
        Stand(-3.2, 0.9);
        _world.Press(Rider, Horse);
        Tick(20);
        _saddle.Tick(new SaddleTick(++_step, 0.5));
        Tick(1.4);                                           // 2.2 s in all; without the half second lost they'd need 2.1
        Assert.Contains("Mounted", _moments.Names);
        Assert.Equal(SaddlePolicy.SaddleOffset, _world.Riding[Rider]);
    }

    /// <summary>On a pegasus that wears nothing they end up lower than in a saddle, softly, and get down from there; and if it is given an armour under them, they rise into its saddle.</summary>
    [Fact]
    public void OnABareBackTheySitLowerAndGoThereSoftly()
    {
        var (worn, times) = (new Worn(null) { Bare = true }, WarHorse.Mounts.Of("pegasus").Times);
        _saddle.Offer(new HorseBody(Horse, Owner, default, "pegasus", Worn: worn));
        _world.Press(Rider, Horse);
        Tick(3.5);
        Assert.Equal(["saddle_up_l3", null], _world.Views[0].Moves);
        Assert.True(_world.Views[0].Bare);
        Assert.Equal(times.Bare, _world.Riding[Rider].Position);
        Assert.InRange(times.Seat.Position.Y - _world.Riding[Rider].Position.Y, 0.05, 0.09);
        worn.Bare = false;
        Tick(1.0);
        Assert.Equal(times.Seat, _world.Riding[Rider]);
        worn.Bare = true;
        Tick(1.0);
        Assert.Equal(times.Bare, _world.Riding[Rider].Position);
        var sits = _world.Way.Count;
        Crouch();
        Tick(3.0);
        Assert.InRange((_world.Way[sits].Position - times.Bare!.Value).Length(), 0, 0.02);
        for (var i = 1; i < _world.Way.Count; i++)
            Assert.True((_world.Way[i].Position - _world.Way[i - 1].Position).Length() < 0.15, $"move {i} of {_world.Way.Count}");
        Assert.Equal("Dismounted", _moments.Names[^1]);
    }

    [Fact]
    public void TheStirrupComesWhenTheEventSaidItWould()
    {
        _world.Press(Rider, Horse);
        while (!_moments.Names.Contains("Climbing")) Tick();
        var from = _step;
        while (!_moments.Names.Contains("InStirrup")) Tick();
        Assert.Equal(_moments.SecondsToStirrup, (_step - from) * Step, 1.5 * Step);
    }

    [Fact]
    public void FromTheRightTheyGetOnOnTheRight()
    {
        Stand(1.5, 1);
        Mounts();
        Assert.All(_moments.Sides, s => Assert.Equal(MountSide.Right, s.Side));
        Assert.StartsWith("saddle_up_r", _world.Views[0].Moves[0]);
    }

    [Fact]
    public void AWallBesideTheStirrupSendsThemToTheOtherSide()
    {
        Stand(0.3, -3);
        var horse = _world.TransformOf(Horse)!.Value;
        _world.Sight = (_, to) => SaddleRoom.OnHorse(horse, to).X > 0.7 ? Probe.No : Probe.Yes;
        Mounts();
        Assert.All(_moments.Sides, s => Assert.Equal(MountSide.Left, s.Side));
    }

    [Fact]
    public void WithNoRoomOnEitherSideTheyGetStraightIntoTheSaddle()
    {
        _world.Sight = (_, _) => Probe.No;
        _world.Press(Rider, Horse);
        Assert.Equal(SaddlePolicy.SaddleOffset, Assert.Single(_world.Boarded).Offset);
        Tick(3);
        Assert.Equal(["Mounted"], _moments.Names);
        Assert.All(_world.Views[0].Moves, Assert.Null);
    }

    [Fact]
    public void AClipThatThisGameDoesNotHaveIsNoClimb()
    {
        foreach (var (name, _) in RiderPose.Clips) _world.NoClip.Add(name);
        _world.Press(Rider, Horse);
        Assert.Equal(SaddlePolicy.SaddleOffset, Assert.Single(_world.Boarded).Offset);
    }

    [Fact]
    public void APlayerWhoRunsUpIsStoppedFirstAndStartsFromWhereTheyAre()
    {
        _world.Walking.Add(Rider);
        _world.Press(Rider, Horse);
        Assert.Empty(_world.Boarded);
        Assert.Equal(Rider, _saddle.RiderOf(Horse));
        foreach (var x in (double[])[-1.58, -1.54, -1.5])
        {
            Stand(x, -1.0);
            Tick();
            Assert.Empty(_world.Boarded);
        }
        Assert.Single(_world.WalkHolds);
        Tick();
        Assert.Equal(-1.5f, Assert.Single(_world.Boarded).Offset.Position.X, 3);
        Tick();
        Assert.True(_world.WalkHolds[0].Disposed);
        Assert.False(_world.Prompts.ContainsKey(Horse));
    }

    [Fact]
    public void AnAnswerThatDoesNotComeHoldsNobodyUp()
    {
        _world.GroundAt = _ => (Probe.Later, default);
        _world.Press(Rider, Horse);
        Assert.Empty(_world.Boarded);
        Tick(SaddleRequest.LongestWait + 0.1);
        Assert.Equal(SaddlePolicy.SaddleOffset, Assert.Single(_world.Boarded).Offset);
    }

    [Fact]
    public void IfItFloatsWhileTheyStopTheyStayOff()
    {
        _world.Walking.Add(Rider);
        _world.Press(Rider, Horse);
        Assert.Single(_world.WalkHolds);
        _world.Afloat.Add(Horse);
        Tick(30);
        Assert.Empty(_world.Boarded);
        Assert.True(_world.WalkHolds[0].Disposed);
        Assert.Equal(EntityId.None, _saddle.RiderOf(Horse));
        Assert.False(_world.Prompts.ContainsKey(Horse));
    }

    [Fact]
    public void ASeatThatRefusesAWaitingPlayerSaysSoAndThePromptIsBack()
    {
        _world.Walking.Add(Rider);
        _world.RefuseBoarding = RideReason.OutOfRange;
        _world.Press(Rider, Horse);
        Tick(5);
        Assert.Equal(["ride/closer"], _world.KeysTold(Rider));
        Assert.Contains(_world.Notes, n => n.Contains("the seat said OutOfRange"));
        Assert.True(_world.Prompts.ContainsKey(Horse));
        Assert.Equal(EntityId.None, _saddle.RiderOf(Horse));
        Assert.Equal(0, _world.Held);
    }

    [Fact]
    public void ASecondPressAndASecondPlayerChangeNothing()
    {
        _world.Rules.FriendsMayRide = true;
        Stand(1.5, 0, Other);
        _world.Press(Rider, Horse);
        Tick(10);
        Assert.True(_saddle.Mount(Rider, Horse).Ok);
        Assert.Equal("ride/taken", _saddle.Mount(Other, Horse).Key);
        Tick(3.0);
        Assert.Single(_world.Boarded);
        Assert.Equal(1, _saddle.RideCount);
        Assert.Equal(Rider, _saddle.RiderOf(Horse));
    }

    [Fact]
    public void LateMovesStillEndInTheSaddle()
    {
        _world.MoveTakes = 5;
        Mounts();
        Assert.Equal(SaddlePolicy.SaddleOffset, _world.Riding[Rider]);
    }

    [Fact]
    public void WhereARiderCannotBeMovedTheRideStartsAgainInTheSaddle()
    {
        _world.Press(Rider, Horse);
        Tick(3);
        _world.MoveRefusal = MoveAnswer.Never;
        Tick();
        _world.CanMoveRiders = false;
        Tick(5);
        Assert.Equal(2, _world.Boarded.Count);
        Assert.Equal(SaddlePolicy.SaddleOffset, _world.Boarded[1].Offset);
        Assert.Equal(1, _saddle.RideCount);
        Assert.Equal(1, _moments.Names.Count(n => n == "Mounted"));
        Assert.DoesNotContain("Dismounted", _moments.Names);
        Assert.Empty(_world.Told);
    }

    [Fact]
    public void ARiderWhoIsStuckGetsStraightIntoTheSaddleAndIsNotSentToClimbAgain()
    {
        _world.MoveRefusal = MoveAnswer.Busy;
        _world.Press(Rider, Horse);
        Tick(6.0);
        Assert.Equal(2, _world.Boarded.Count);
        Assert.Equal(SaddlePolicy.SaddleOffset, _world.Boarded[1].Offset);
        Assert.Equal(1, _saddle.RideCount);
        Assert.Equal(["Climbing", "Mounted"], _moments.Names.Where(n => n is "Climbing" or "Mounted"));
        Assert.Empty(_world.Told);
    }

    [Fact]
    public void SomebodyWhoIsStuckAndWantsDownIsNotPutBackOnTheHorse()
    {
        Stand(-1, 0.2);
        _world.Press(Rider, Horse);
        Tick(45);
        _world.MoveRefusal = MoveAnswer.Busy;
        Crouch();
        Tick(3.0);
        Assert.Single(_world.Boarded);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _world.Held);
    }

    [Fact]
    public void AStuckRiderWhoseHorseIsSentHomeIsNotPutBackOnIt()
    {
        _world.MoveTakes = 70;
        _world.Press(Rider, Horse);
        Tick(Ride.StuckAfter + 10);
        Assert.Equal(1, _saddle.RideCount);                   // the seat doesn't let go: the move is still on its way
        _saddle.EndRide(Horse, StableReply.No("ride/sent-home"));
        Tick(60);
        Assert.Equal(["ride/sent-home"], _world.KeysTold(Rider));
        Assert.Single(_world.Boarded);
        Assert.Equal(0, _saddle.RideCount);
    }

    [Fact]
    public void ASeatThatHeldAStuckRiderDoesNotTakeThemBackWhenTheyGetOffLater()
    {
        _world.MoveTakes = 130;
        _world.Press(Rider, Horse);
        Tick(125);
        _world.MoveTakes = 1;
        Tick(3.0);
        Assert.Contains("Mounted", _moments.Names);
        Crouch();
        Tick(3.0);
        Assert.Single(_world.Boarded);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal("Dismounted", _moments.Names[^1]);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void ASeatThatFailsHoldsNobodyWhereTheyStand(bool walks)
    {
        _world.BoardThrows = true;
        if (walks) _world.Walking.Add(Rider);
        _world.Press(Rider, Horse);
        Tick(5);
        Assert.Equal(["ride/not-now"], _world.KeysTold(Rider));
        Assert.Equal(0, _world.Held);
        Assert.Equal(EntityId.None, _saddle.RiderOf(Horse));
        Assert.True(_world.Prompts.ContainsKey(Horse));
        _world.BoardThrows = false;
        Mounts();
    }

    [Fact]
    public void AHorseThatNothingHoldsTakesAHurriedRider()
    {
        _world.CanHoldStill = false;
        _world.Press(Rider, Horse);
        Tick(20);
        for (var i = 0; i < 40; i++)
        {
            _world.Places[Horse] = _world.Places[Horse] with { X = _world.Places[Horse].X + 0.05 };
            Tick();
        }
        Assert.Equal(["Climbing", "Mounted"], _moments.Names.Where(n => n is "Climbing" or "InStirrup" or "Mounted"));
        Assert.Equal(SaddlePolicy.SaddleOffset, _world.Riding[Rider]);
        Assert.Null(_world.Views[0].Moves[^1]);
    }

    [Fact]
    public void CrouchOnTheWayToTheStirrupLeavesThemWhereTheyStand()
    {
        Stand(0, -3.8);
        _world.Press(Rider, Horse);
        Tick(40);
        Crouch();
        Tick(4);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _world.Held);
        Assert.DoesNotContain("Mounted", _moments.Names);
        Assert.DoesNotContain("Dismounted", _moments.Names);
        Assert.Equal(0f, _world.Riding[Rider].Position.Y, 2);
        Assert.True(_world.Prompts.ContainsKey(Horse));
    }

    [Fact]
    public void CrouchInTheMiddleOfTheClimbGetsThemDownOnceTheySit()
    {
        Stand(-1, 0.2);
        _world.Press(Rider, Horse);
        Tick(45);
        Crouch();
        Tick(4.0);
        Assert.Equal(["Climbing", "Stepped", "Stepped", "InStirrup", "Mounted", "LeavingSeat", "FeetDown", "Dismounted"], _moments.Names);
        Assert.Equal(0, _world.Held);
    }

    [Fact]
    public void GettingOffEndsTheRideOnlyOnTheGround()
    {
        Mounts();
        _world.Way.Clear();
        Crouch();
        Tick(0.5);
        Assert.Equal(1, _saddle.RideCount);
        Assert.Equal("saddle_down_l", _world.Views[0].Moves[^1]);
        Assert.True(_world.Views[0].CameraGoesBack);
        Assert.False(_world.Prompts.ContainsKey(Horse));
        Tick(1.0);

        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(["LeavingSeat", "FeetDown", "Dismounted"], _moments.Names[^3..]);
        var last = _world.Riding[Rider].Position;
        Assert.Equal(0f, last.Y, 3);
        Assert.True(new Vector2(last.X, last.Z).Length() >= 1.25);
        for (var i = 1; i < _world.Way.Count; i++) Assert.True((_world.Way[i].Position - _world.Way[i - 1].Position).Length() < 0.15);
        Assert.True(_world.Prompts.ContainsKey(Horse));
        Assert.Equal(0, _world.Held);
        Assert.Empty(_world.Told);
    }

    [Fact]
    public void AWallOnTheLeftSendsThemDownOnTheRight()
    {
        Mounts();
        var horse = _world.TransformOf(Horse)!.Value;
        _world.Sight = (_, to) => SaddleRoom.OnHorse(horse, to).X < -0.7 ? Probe.No : Probe.Yes;
        Crouch();
        Tick(2.0);
        Assert.Contains(("LeavingSeat", MountSide.Right), _moments.Sides);
        Assert.True(_world.Riding[Rider].Position.X > 1);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void AChestOnTheLeftSendsThemDownOnTheRightUnlessSomethingStandsThereToo(bool rightIsFree)
    {
        Mounts();
        var horse = _world.TransformOf(Horse)!.Value;
        _world.Standing = at => rightIsFree && SaddleRoom.OnHorse(horse, at).X > 0 ? Probe.Yes : Probe.No;
        Crouch();
        Tick(2.0);
        Assert.Contains(("LeavingSeat", rightIsFree ? MountSide.Right : MountSide.Left), _moments.Sides);
        Assert.Equal(0, _saddle.RideCount);
    }

    [Fact]
    public void AWorldTooBusyToSayWhatStandsThereCostsNobodyTheirWayDown()
    {
        Mounts();
        _world.Standing = _ => Probe.Later;
        Crouch();
        Tick(Ride.LongestLook + 3);
        Assert.Contains(("LeavingSeat", MountSide.Left), _moments.Sides);
        Tick(2.0);
        Assert.Equal(["LeavingSeat", "FeetDown", "Dismounted"], _moments.Names[^3..]);
        Assert.Equal(0, _saddle.RideCount);
    }

    [Theory]
    [InlineData(1.2), InlineData(1.45), InlineData(1.6)]     // the rider's own middle ends 1.32 m from the horse's: behind their back needs room too
    public void BetweenTwoWallsTheyGetOffBehindTheHorse(double wall)
    {
        Mounts();
        var horse = _world.TransformOf(Horse)!.Value;
        _world.Sight = (_, to) => Math.Abs(SaddleRoom.OnHorse(horse, to).X) > wall ? Probe.No : Probe.Yes;
        _world.Way.Clear();
        Crouch();
        Tick(2.0);
        Assert.Equal(["LeavingSeat", "FeetDown", "Dismounted"], _moments.Names[^3..]);
        Assert.Equal("saddle_down_b", _world.Views[0].Moves[^1]);
        var last = _world.Riding[Rider].Position;
        Assert.True(last is { X: 0, Y: 0, Z: < -1.9f }, $"{last}");
        for (var i = 1; i < _world.Way.Count; i++) Assert.True((_world.Way[i].Position - _world.Way[i - 1].Position).Length() < 0.15);
    }

    [Theory]
    [InlineData(0, 0), InlineData(0, 12), InlineData(0, -12), InlineData(12, 0), InlineData(-12, 0), InlineData(8, 8)]
    public void EveryWayDownEndsClearOfTheHorseOnASlopeToo(double nose, double side)
    {
        const double degree = Math.PI / 180;
        var horse = new EntityTransform(new WorldPosition(100, 20, -40), Quaternion.CreateFromYawPitchRoll(0.6f, (float)(nose * degree), (float)(side * degree)), Vector3.One);
        // The ground lies as the horse stands.
        _world.GroundAt = above => (Probe.Yes, SaddleRoom.InWorld(horse, SaddleRoom.OnHorse(horse, above) with { Y = 0 }));
        foreach (var walls in new Func<float, bool>[] { _ => false, x => x < -0.7f, x => Math.Abs(x) > 0.7f })
        {
            _world.Sight = (_, to) => walls(SaddleRoom.OnHorse(horse, to).X) ? Probe.No : Probe.Yes;
            _world.Asked = false;
            Assert.Equal(Probe.Yes, SaddleRoom.Down(_world, WarHorse.Mounts.Default, Horse, Rider, horse, [], false, out var way));
            var end = SaddleRoom.InWorld(horse, way!.At(way.Seconds).Position);
            Assert.True(Vector3.Transform(Vector3.UnitY, horse.Rotation * way.At(way.Seconds).Orientation).Y > 0.99999f, $"{way.Clip} ends askew");
            foreach (var up in new[] { 0f, 0.6f, 1.2f })
            {
                var middle = SaddleRoom.InWorld(horse, new(0, up, 0));
                Assert.True(Math.Sqrt(Math.Pow(end.X - middle.X, 2) + Math.Pow(end.Z - middle.Z, 2)) >= 1.28, $"{way.Clip} ends inside the horse");
            }
        }
    }

    [Theory]
    [InlineData(20, 0), InlineData(-20, 3)]
    public void SomebodyWhoGetsOnAHorseOnAHillStaysUprightOnTheirFeet(double nose, double side)
    {
        const double degree = Math.PI / 180;
        var horse = new EntityTransform(new WorldPosition(100, 20, -40), Quaternion.CreateFromYawPitchRoll(0.6f, (float)(nose * degree), (float)(side * degree)), Vector3.One);
        _world.GroundAt = above => (Probe.Yes, SaddleRoom.InWorld(horse, SaddleRoom.OnHorse(horse, above) with { Y = 0 }));
        var player = new EntityTransform(SaddleRoom.InWorld(horse, new(-1.7f, 0, 0.5f)), Quaternion.CreateFromYawPitchRoll(2, 0, 0), Vector3.One);
        Assert.Equal(Probe.Yes, SaddleRoom.Up(_world, WarHorse.Mounts.Default, horse, player, out var way));
        for (var t = 0.0; t < ((ClimbWay)way!).Walk.Seconds; t += 0.02) Assert.True(Vector3.Transform(Vector3.UnitY, horse.Rotation * way.At(t).Orientation).Y > 0.99999f, $"askew at {t:0.00}");
        Assert.Equal(SaddlePolicy.SaddleOffset, way.At(way.Seconds));
    }

    /// <summary>A fall needs room to lie down in. Without it on their side they fall on the other, and with none at all they get off as anybody does.</summary>
    [Fact]
    public void WhoIsThrownOffFallsWhereThereIsRoomToLie()
    {
        var horse = OnAHill(0);
        _world.GroundAt = above => (Probe.Yes, SaddleRoom.InWorld(horse, SaddleRoom.OnHorse(horse, above) with { Y = 0 }));
        IWayDown Falls(MountSide near, Func<float, bool> walls)
        {
            _world.Sight = (_, to) => walls(SaddleRoom.OnHorse(horse, to).X) ? Probe.No : Probe.Yes;
            _world.Asked = false;
            Assert.Equal(Probe.Yes, SaddleRoom.Down(_world, WarHorse.Mounts.Default, Horse, Rider, horse, [], false, out var way, near, falls: true));
            return way!;
        }
        Assert.Equal("bare_off_l", Falls(MountSide.Left, _ => false).Clip);
        Assert.Equal("bare_off_r", Falls(MountSide.Right, _ => false).Clip);
        Assert.Equal("bare_off_r", Falls(MountSide.Left, x => x < -1.9f).Clip);
        Assert.Equal("saddle_down_l", Falls(MountSide.Left, x => Math.Abs(x) > 1.9f).Clip);
        Assert.Equal("saddle_down_r", Falls(MountSide.Right, x => Math.Abs(x) > 1.9f).Clip);
        Assert.Equal("saddle_down_b", Falls(MountSide.Left, x => Math.Abs(x) > 0.7f).Clip);
        // A game that doesn't have the fall.
        _world.NoClip.Add("bare_off_l");
        _world.NoClip.Add("bare_off_r");
        Assert.Equal("saddle_down_r", Falls(MountSide.Right, _ => false).Clip);
    }

    /// <summary>At the edge of a tar pit the crocodile threw them back into the tar, with firm ground on its other side (bait-7).</summary>
    [Theory]
    [InlineData(true, true, "bare_off_l", "bare_off_r"), InlineData(false, true, "bare_off_r", "bare_off_l")]
    [InlineData(true, false, "saddle_down_l", "saddle_down_r"), InlineData(false, false, "saddle_down_r", "saddle_down_l")]
    public void BesideTarTheyComeOffOnTheFirmSide(bool left, bool falls, string nearest, string other)
    {
        var near = left ? MountSide.Left : MountSide.Right;
        var horse = OnAHill(0);
        _world.GroundAt = above => (Probe.Yes, SaddleRoom.InWorld(horse, SaddleRoom.OnHorse(horse, above) with { Y = 0 }));
        string Off(Func<Vector3, bool> tar, Func<float, bool>? stands = null)
        {
            _world.Tar = at => tar(SaddleRoom.OnHorse(horse, at));
            _world.Standing = at => stands?.Invoke(SaddleRoom.OnHorse(horse, at).X) == true ? Probe.No : Probe.Yes;
            // One such question in a step: the answers are kept for the next one.
            Dictionary<string, Probe> known = [];
            for (var step = 0; step < 6; step++)
            {
                _world.Asked = false;
                var room = SaddleRoom.Down(_world, WarHorse.Mounts.Default, Horse, Rider, horse, known, false, out var way, near, falls);
                if (room != Probe.Later) return room == Probe.Yes ? way!.Clip : "stays";
            }
            return "none";
        }
        var out1 = Sides.Out(near);
        Assert.Equal(nearest, Off(_ => false));
        Assert.Equal(nearest, Off(at => at.X * out1 < -0.5f));
        Assert.Equal(other, Off(at => at.X * out1 > 0.5f));
        Assert.Equal("saddle_down_b", Off(at => Math.Abs(at.X) > 0.5f));
        // A chest on the firm side is still better than the tar.
        Assert.Equal(other, Off(at => at.X * out1 > 0.5f || at.Z < -1, x => x * out1 < -0.5f));
        // Tar that begins less than a step beyond where they would stand takes hold of them (bait-10): the other side, if there is one.
        var times = WarHorse.Mounts.Default.Times;
        var edge = Math.Abs((falls ? times.FallsTo(near) : times.StandsAfter(near)).X) + 0.2f;
        Assert.Equal(other, Off(at => at.X * out1 > edge));
        if (!falls) Assert.Equal(nearest, Off(at => Math.Abs(at.X) > edge || at.Z < -1));
        // Nothing but tar around one that has firm ground under itself: nobody is let down into it.
        Assert.Equal("stays", Off(at => Math.Abs(at.X) > 0.5f || at.Z < -1));
        // In the middle of it there is only tar, and all is as it was.
        Assert.Equal(nearest, Off(_ => true));
        Assert.Equal(other, Off(_ => true, x => x * out1 > 0.5f));
    }

    /// <summary>The bank beside the crocodile was firm and leaned like a roof: whoever was put down on it slid into the pool below (bait-10).</summary>
    [Theory]
    [InlineData(true, 1.2, true), InlineData(false, 1.2, true)]
    [InlineData(true, 0.4, true), InlineData(true, 1.2, false)]
    public void NobodyIsPutDownWhereTheyWouldSlideIntoTar(bool left, double steep, bool pool)
    {
        var (near, horse, stands) = (left ? MountSide.Left : MountSide.Right, OnAHill(0), WarHorse.Mounts.Default.Times.StandsAfter(left ? MountSide.Left : MountSide.Right));
        double Down(Vector3 at) => at.X * Sides.Out(near) > 0.5 ? Math.Max(0, at.Z - stands.Y) * steep : 0;
        _world.GroundAt = above => (Probe.Yes, SaddleRoom.InWorld(horse, SaddleRoom.OnHorse(horse, above) with { Y = (float)-Down(SaddleRoom.OnHorse(horse, above)) }));
        _world.Tar = at => pool && SaddleRoom.OnHorse(horse, at) is var there && there.X * Sides.Out(near) > 0.5 && there.Z > stands.Y + 1;
        IWayDown? way = null;
        Dictionary<string, Probe> known = [];
        for (var (step, room) = (0, Probe.Later); step < 6 && room == Probe.Later; step++)
        {
            _world.Asked = false;
            room = SaddleRoom.Down(_world, WarHorse.Mounts.Default, Horse, Rider, horse, known, false, out way, near);
        }
        Assert.Equal(MountTimes.DownClip(steep > 1 && pool ? Sides.Other(near) : near), way!.Clip);
    }

    [Theory]
    [InlineData(0, 0), InlineData(12, 0), InlineData(0, -8), InlineData(8, 8)]
    public void WhoFellStandsUprightAndClearOfTheHorseOnASlopeToo(double nose, double side)
    {
        var horse = OnAHill(nose, side);
        _world.GroundAt = above => (Probe.Yes, SaddleRoom.InWorld(horse, SaddleRoom.OnHorse(horse, above) with { Y = 0 }));
        foreach (var near in Enum.GetValues<MountSide>())
        {
            _world.Asked = false;
            Assert.Equal(Probe.Yes, SaddleRoom.Down(_world, WarHorse.Mounts.Default, Horse, Rider, horse, [], false, out var way, near, falls: true));
            Assert.IsType<FallWay>(way);
            Assert.True((way.At(0).Position - SaddlePolicy.SaddleOffset.Position).Length() < 1e-4f);
            Assert.True(Vector3.Transform(Vector3.UnitY, horse.Rotation * way.At(way.Seconds).Orientation).Y > 0.99999f, $"{way.Clip} ends askew");
            var end = SaddleRoom.InWorld(horse, way.At(way.Seconds).Position);
            foreach (var up in new[] { 0f, 1.2f }) Assert.True(Aside(end, SaddleRoom.InWorld(horse, new(0, up, 0))) >= 1.28, $"{way.Clip} ends inside the horse");
            // No step of the server is longer than the drawing can follow.
            for (var t = 0.0; t < way.Seconds; t += Step) Assert.True((way.At(t + Step).Position - way.At(t).Position).Length() < MountTimes.LongestMove);
        }
    }

    private static EntityTransform OnAHill(double nose, double side = 0) =>
        new(new WorldPosition(100, 20, -40), Quaternion.CreateFromYawPitchRoll(0.6f, (float)(nose * Math.PI / 180), (float)(side * Math.PI / 180)), Vector3.One);

    private static double Aside(WorldPosition a, WorldPosition b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>A body stands upright on a hill too: what is over or under its feet is straight over or under them, not along the horse's back.</summary>
    [Theory]
    [InlineData(-30, 0), InlineData(30, 0), InlineData(0, 25), InlineData(-20, 12)]
    public void OnAHillTheGroundIsLookedForStraightUnderTheirFeet(double nose, double side)
    {
        var horse = OnAHill(nose, side);
        List<WorldPosition> asked = [];
        _world.GroundAt = above =>
        {
            asked.Add(above);
            return (Probe.Yes, SaddleRoom.InWorld(horse, SaddleRoom.OnHorse(horse, above) with { Y = 0 }));
        };
        var player = new EntityTransform(SaddleRoom.InWorld(horse, new(-1.7f, 0, 0.5f)), Quaternion.CreateFromYawPitchRoll(2, 0, 0), Vector3.One);
        Assert.Equal(Probe.Yes, SaddleRoom.Up(_world, WarHorse.Mounts.Default, horse, player, out var up));
        var stirrup = WarHorse.Mounts.Default.Times.Stand(MountSide.Left);
        Assert.Equal(0, Aside(Assert.Single(asked), SaddleRoom.InWorld(horse, new(stirrup.X, 0, stirrup.Y))), 3);

        asked.Clear();
        Assert.Equal(Probe.Yes, SaddleRoom.Down(_world, WarHorse.Mounts.Default, Horse, Rider, horse, [], false, out var down));
        // Where the horse leans far over its left side they get off on the other.
        Assert.Equal(side > 20 ? MountSide.Right : MountSide.Left, down!.Side);
        var (land, stands) = (WarHorse.Mounts.Default.Times.Land(down.Side), down.Note.Stands);
        Assert.Equal([0, 0], asked.Zip(new[] { land, stands }, (a, at) => Math.Round(Aside(a, SaddleRoom.InWorld(horse, new(at.X, 0, at.Y))), 3)));
        Assert.NotNull(up);
    }

    [Theory]
    [InlineData(-30), InlineData(30)]
    public void APostWhereTheyWouldStandOnAHillSendsThemToTheOtherSide(double nose)
    {
        var horse = OnAHill(nose);
        _world.GroundAt = above => (Probe.Yes, SaddleRoom.InWorld(horse, SaddleRoom.OnHorse(horse, above) with { Y = 0 }));
        Assert.Equal(Probe.Yes, SaddleRoom.Down(_world, WarHorse.Mounts.Default, Horse, Rider, horse, [], false, out var free));
        Assert.Equal(MountSide.Left, free!.Side);
        var land = WarHorse.Mounts.Default.Times.Land(MountSide.Left);
        var post = SaddleRoom.InWorld(horse, new(land.X, 0, land.Y));
        _world.Sight = (_, to) => Aside(to, post) < 0.25 ? Probe.No : Probe.Yes;
        _world.Asked = false;                                  // the next step
        Assert.Equal(Probe.Yes, SaddleRoom.Down(_world, WarHorse.Mounts.Default, Horse, Rider, horse, [], false, out var other));
        Assert.Equal(MountSide.Right, other!.Side);
    }

    [Fact]
    public void BesideAnAbyssTheRideEndsInTheSaddleAsItAlwaysDid()
    {
        Mounts();
        _world.GroundAt = _ => (Probe.No, default);
        Crouch();
        Tick(4);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(SaddlePolicy.SaddleOffset, _world.Riding[Rider]);
        Assert.Equal("Dismounted", _moments.Names[^1]);
        Assert.DoesNotContain("LeavingSeat", _moments.Names);
    }

    [Fact]
    public void AHorseAtAGallopStopsBeforeItsRiderGetsOff()
    {
        Mounts();
        void Run(int steps, double metres)
        {
            for (var i = 0; i < steps; i++)
            {
                _world.Places[Horse] = _world.Places[Horse] with { X = _world.Places[Horse].X + metres };
                Tick();
            }
        }
        Run(30, 0.2);
        Crouch();
        Run(20, 0.1);
        Assert.DoesNotContain("LeavingSeat", _moments.Names);
        Tick(1.5);
        Assert.Contains("LeavingSeat", _moments.Names);
        Tick(1.0);
        Assert.Equal("Dismounted", _moments.Names[^1]);
    }

    [Fact]
    public void AHorseThatNeverStopsLetsItsRiderGoAllTheSame()
    {
        _world.CanHoldStill = false;
        Mounts();
        for (var i = 0; i < 120; i++)
        {
            if (i == 20) Crouch();
            _world.Places[Horse] = _world.Places[Horse] with { X = _world.Places[Horse].X + 0.2 };
            Tick();
        }
        Assert.Equal(0, _saddle.RideCount);
        Assert.DoesNotContain("LeavingSeat", _moments.Names);
    }

    [Theory]
    [InlineData(5), InlineData(45), InlineData(70), InlineData(400)]
    public void AHorseThatFallsLetsGoOfItsRiderAtAnyMoment(int after)
    {
        _world.Press(Rider, Horse);
        Tick(after);
        _saddle.HorseFell(Horse);
        Tick(3);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _world.Held);
    }

    [Theory]
    [InlineData(5), InlineData(45), InlineData(70), InlineData(400)]
    public void APlayerWhoLeavesTheGameTakesNothingWithThem(int after)
    {
        _world.Press(Rider, Horse);
        Tick(after);
        _world.Characters.Remove(Rider);
        Tick();
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _world.Held);
        Assert.Empty(_world.Told);
    }

    [Theory]
    [InlineData(0), InlineData(5), InlineData(45), InlineData(400)]
    public void TheWorldsEndGivesEverythingBackAtAnyMoment(int after)
    {
        if (after == 0) _world.Walking.Add(Rider);
        _world.Press(Rider, Horse);
        Tick(after);
        _saddle.Reset();
        Assert.Equal(0, _world.Held);
        Assert.Equal(EntityId.None, _saddle.RiderOf(Horse));
        Tick(3);
    }

    [Fact]
    public void AnOwnerWhoSendsTheHorseHomeGetsAFriendOutOfAMovingSeat()
    {
        _world.Press(Rider, Horse);
        Tick(40);
        _world.MoveRider(_world.Seats.Values.Last(), new(new(9, 9, 9), Quaternion.Identity));
        _saddle.EndRide(Horse, StableReply.No("ride/sent-home"));
        Tick(3);
        Assert.Equal(["ride/sent-home"], _world.KeysTold(Rider));
        Assert.Equal(0, _saddle.RideCount);
    }

    [Fact]
    public void TheCommandGetsThemDownTheSameWay()
    {
        Mounts();
        Assert.Equal("ride/down", _saddle.Dismount(Rider).Key);
        Tick(2.0);
        Assert.Equal(["LeavingSeat", "FeetDown", "Dismounted"], _moments.Names[^3..]);
    }

    [Fact]
    public void TheHorseNeitherJumpsNorRearsUnderSomebodyWhoClimbs()
    {
        _world.Press(Rider, Horse);
        Tick(10);
        _world.Dodge = true;
        _world.Input.Current = FakeWorld.Keys(_step + 1, PlayerInputButtons.Jump, forward: -1);
        Tick(20);
        Assert.Empty(_world.Clips);
        Assert.DoesNotContain("Jumped", _moments.Names);
    }
}
