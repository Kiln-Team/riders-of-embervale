// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The animal that doesn't exist (<see cref="Strider"/>) does all that can be done with a mount, by its own numbers.</summary>
public sealed class StriderTests : IDisposable
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048);

    private readonly IDisposable _lives = Strider.Lives();
    private readonly Moments _moments = new();

    public void Dispose()
    {
        _moments.Dispose();
        _lives.Dispose();
    }

    private sealed class Outing
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true, FloatsAt = Strider.Mount.Reins.FloatsFrom };
        private readonly SaddleCoordinator _saddle;
        private ulong _step;

        /// <param name="from">Where they stand on the animal and climb up from; null: they are put on it.</param>
        internal Outing(Vector3? from = null)
        {
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            if (from is { } stands)
            {
                World.CanMoveRiders = true;
                World.GroundAt = above => (Probe.Yes, above with { Y = 0 });
                World.Places[Rider] = new(stands.X, stands.Y, stands.Z);
                World.Yaws[Rider] = Math.Atan2(-stands.X, -stands.Z) * 180 / Math.PI;
            }
            _saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!);
            _saddle.Offer(new HorseBody(Body, Owner, default, Strider.Coat));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(from is null ? 0.6 : 3);
        }

        internal double Z => World.Places[Body].Z;
        internal double Speed => World.Driven[^1].Speed;
        internal int Rides => _saddle.RideCount;

        internal void Go(double seconds, float forward = 0, float side = 0, PlayerInputButtons press = 0, bool sprint = false, Func<bool>? until = null)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
            {
                var pressed = i == 0 ? press : 0;
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step,
                    new Vector2(side, forward), Vector3.UnitZ, press | (sprint ? PlayerInputButtons.Sprint : 0), pressed, 0);
                World.Obey(Body, Dt);
                _saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
                if (World.CanMoveRiders) World.SeatAll();
            }
        }
    }

    // ----------------------------------------------------------------------------------------------------------- its body

    /// <summary>Its rider walks round a broader body to another place, sits lower, and gets off where its own file says.</summary>
    [Theory]
    [InlineData(-3.2f, 1.1f, false)]
    [InlineData(2.4f, -1.6f, true)]
    public void ItsRiderGetsOnAndOffByItsOwnPlaces(float x, float z, bool right)
    {
        var side = right ? MountSide.Right : MountSide.Left;
        var ride = new Outing(new(x, 0, z));
        var times = Strider.Mount.Times;
        Assert.Contains("Mounted", _moments.Names);
        Assert.All(_moments.Sides, s => Assert.Equal(side, s.Side));
        Assert.Equal(new(0, 0.9f, -0.1f), ride.World.Riding[Rider].Position);
        Assert.All(ride.World.Way.Where(at => at.Position.Y < 0.05f), at => Assert.True(times.Outline.Depth(new(at.Position.X, at.Position.Z)) < 0.12f, $"{at.Position} is inside it"));
        for (var i = 1; i < ride.World.Way.Count; i++) Assert.True((ride.World.Way[i].Position - ride.World.Way[i - 1].Position).Length() < 0.15, $"move {i}");

        ride.Go(0.1, press: PlayerInputButtons.Sneak);
        ride.Go(2);
        Assert.Equal(0, ride.Rides);
        Assert.Equal(["LeavingSeat", "FeetDown"], _moments.Names.Where(n => n is "LeavingSeat" or "FeetDown"));
        // Down on the near side, whichever they came from.
        var stands = times.StandsAfter(MountSide.Left);
        Assert.True(Vector2.Distance(stands, new(ride.World.Way[^1].Position.X, ride.World.Way[^1].Position.Z)) < 0.01f, $"{ride.World.Way[^1].Position} and not {stands}");
    }

    /// <summary>Between two walls a horse's rider gets off over its croup. Here there is no such way, and nobody looks for one.</summary>
    [Fact]
    public void NobodyGetsOffOverItsBackEnd()
    {
        var world = new FakeWorld { GroundAt = above => (Probe.Yes, above with { Y = 0 }), Sight = (_, to) => Math.Abs(to.X) > 0.7 ? Probe.No : Probe.Yes };
        var stands = new EntityTransform(new(0, 0, 0), Quaternion.Identity, Vector3.One);
        Assert.Equal(Probe.Yes, SaddleRoom.Down(world, Mounts.Default, Body, Rider, stands, [], false, out var way));
        Assert.IsType<BehindWay>(way);
        Assert.Equal(Probe.No, SaddleRoom.Down(world, Strider.Mount, Body, Rider, stands, [], false, out way));
        Assert.Null(way);
    }

    [Fact]
    public void AWildOneThrowsThemItsOwnWay()
    {
        var world = new FakeWorld { GroundAt = above => (Probe.Yes, above with { Y = 0 }) };
        Assert.Equal(Probe.Yes, SaddleRoom.Down(world, Strider.Mount, Body, Rider, new(new(0, 0, 0), Quaternion.Identity, Vector3.One), [], false, out var way, MountSide.Right, falls: true));
        var falls = Assert.IsType<FallWay>(way);
        Assert.Equal((0.7, 1.9), (falls.FeetDownAt, falls.Seconds));
        Assert.True((falls.At(0).Position - Strider.Mount.Times.Seat.Position).Length() < 1e-4f);
        Assert.True((falls.At(1.9).Position - new Vector3(1.6f, 0, 0.1f)).Length() < 1e-4f, $"{falls.At(1.9).Position}");
        for (var t = 0.0; t < 1.9; t += Dt) Assert.True((falls.At(t + Dt).Position - falls.At(t).Position).Length() < MountTimes.LongestMove);
    }

    /// <summary>Another player's game is told which animal it is: the same words on a horse are another way. One that it doesn't have it leaves alone.</summary>
    [Fact]
    public void AnotherGameDrawsItsRiderOnItsOwnWay()
    {
        var way = ClimbWay.Plan(Strider.Mount, MountSide.Left, new(-2.6f, 0, 0.6f), Quaternion.Identity, 0)!;
        var writer = new NetWriter();
        new RiderWayMessage(Rider, way.Note).Encode(writer);
        var bytes = writer.ToArray();
        var reader = new NetReader(bytes);
        var same = RiderWayMessage.Decode(ref reader).Way.Way()!;
        for (var t = 0.0; t < way.Seconds + 0.1; t += 0.05) Assert.Equal(way.At(t), same.At(t));
        Assert.Equal(Strider.Mount.Times.Seat, same.At(5));

        _lives.Dispose();
        var older = new NetReader(bytes);
        var read = RiderWayMessage.Decode(ref older);
        Assert.True(read.Sound);
        Assert.Null(read.Way.Way());
    }

    /// <summary>Six feet on a slope, up a step and over a hole: the body goes by all of them.</summary>
    [Fact]
    public void ItStandsOnAllItsFeet()
    {
        Assert.Equal((6, 4), (Strider.Mount.Footing.Feet, Mounts.Default.Footing.Feet));
        var springs = new BodySprings(Strider.Mount.Footing);
        double[] ahead = [0.8, 0.8, 0, 0, -0.8, -0.8];
        var rise = Math.Tan(15 * Math.PI / 180);
        for (var i = 0; i < 600; i++)
        {
            springs.Step(Dt, 0, 15 * Math.PI / 180, 0, false, i > 0);
            springs.Feel([.. ahead.Select((z, n) => new Hoof(z, n % 2 == 0 ? -0.6 : 0.6, z * rise - springs.Height - z * Math.Tan(springs.Tilt)))], 0);
        }
        // The body lies on the slope as it says: none of it is left to the legs.
        Assert.Equal(15, springs.Tilt * 180 / Math.PI, 0.5);
        Assert.InRange(springs.Height, -0.01, 0.01);

        // The ground under the last two feet alone is gone: the body goes down for them, but no more than such legs can fold.
        springs = new BodySprings(Strider.Mount.Footing);
        for (var i = 0; i < 600; i++)
        {
            springs.Step(Dt, 0, 0, 0, false, i > 0);
            springs.Feel([.. ahead.Select((z, n) => new Hoof(z, n % 2 == 0 ? -0.6 : 0.6, (n < 4 ? 0 : -0.4) - springs.Height - z * Math.Tan(springs.Tilt)))], 0);
        }
        Assert.True(springs.Tilt > 0.01, $"{springs.Tilt}");
        Assert.InRange(springs.Height, -0.3, -0.01);
    }

    /// <summary>A player's game knows by the number of the foot solver whose legs it draws: each graph has a solver of its own name, and an animal without one has none.</summary>
    [Fact]
    public void ItsLegsAreKnownByASolverOfItsOwn()
    {
        var (horse, strider) = (Mounts.Default.Footing.Solver, Strider.Mount.Footing.Solver);
        Assert.NotEqual(horse, strider);
        Assert.Equal(0u, Mounts.Find("pegasus")!.Footing.Solver);
        Assert.True(Mounts.HasSolver(horse) && Mounts.HasSolver(strider));
        Assert.False(Mounts.HasSolver(0) || Mounts.HasSolver(12345));
    }

    /// <summary>The slots its feet are drawn by: those of a horse first, and none twice.</summary>
    [Fact]
    public void EveryFootHasItsOwnSlots()
    {
        Assert.Equal([4, 5, 6, 7], Enumerable.Range(0, 4).Select(HorseSprings.FootSlot));
        Assert.Equal([18, 19, 20, 21], Enumerable.Range(0, 4).Select(HorseSprings.SoleSlot));
        var all = Enumerable.Range(0, HorseSprings.MostFeet).SelectMany(foot => new[] { HorseSprings.FootSlot(foot), HorseSprings.SoleSlot(foot) }).ToArray();
        Assert.Equal(all.Length, all.Distinct().Count());
        Assert.All(all, slot => Assert.InRange(slot, 0, HorseSprings.AllSlots - 1));
        // The seat and the nose have the first two of those that mean nothing by themselves.
        Assert.DoesNotContain(16, all);
        Assert.DoesNotContain(17, all);
    }

    /// <summary>On a player's screen it is a horse until its model is known. Then its rider leans with it and sits in its own saddle.</summary>
    [Fact]
    public void APlayersScreenKnowsItByItsModel()
    {
        var horse = new RiderLeans.Horse();
        Assert.Equal((Mounts.Default, false), (horse.Mount, horse.Known));
        horse.Is(Strider.Mount);
        horse.Take(1, 5.2, HorseClips.IdOf(Legs.Canter), 0);
        var leans = horse.Mount.Lean.Of(horse.Mount.Times.Seat, horse.Bend, horse.Like);
        Assert.True(RiderLeans.InTheSaddle(leans, Strider.Mount));
        Assert.False(RiderLeans.InTheSaddle(leans, Mounts.Default));
        Assert.Equal(6, 2 * Math.Atan2(-leans.Orientation.Z, leans.Orientation.W) * 180 / Math.PI, 0.01);
    }

    /// <summary>It fits under a roof that a horse waits outside of.</summary>
    [Fact]
    public void ItNeedsItsOwnRoom()
    {
        var world = new FakeWorld();
        world.UnderLowRoof(Rider, new HorseBody(Body, Owner, default, Strider.Coat).Mount);
        Assert.True(world.RoomFor(Rider, Strider.Coat));
        Assert.True(world.RoomFor(Rider, "bay"));
        Assert.Equal([2.6, 2.6, 3.4], world.Headrooms);
        Assert.Equal(2.7f, Strider.Mount.CameraBounds.Max.Y);
    }

    // -------------------------------------------------------------------------------------------------------- its ways

    [Fact]
    public void ItComesUpThroughTheGaitsItHasAndGoesNoFaster()
    {
        var ride = new Outing();
        ride.Go(4, 1, sprint: true);
        Assert.Equal(5.2, ride.Speed, 0.05);
        ride.Go(5);
        Assert.Equal([Legs.Stand, Legs.Walk, Legs.Trot, Legs.Canter, Legs.Trot, Legs.Walk, Legs.Stand], ride.World.Shows);
        Assert.Equal(["Mounted", "Walk", "Trot", "Canter", "Trot", "Walk", "Standing"], _moments.Names);
        Assert.InRange(ride.World.Driven.Max(o => o.Speed), 5.1, 5.2);
    }

    /// <summary>Its run has one side only, so no turn makes it change.</summary>
    [Fact]
    public void InATurnItKeepsItsOnlyLead()
    {
        var ride = new Outing();
        ride.Go(3, 1, sprint: true);
        ride.Go(3, 1, 1, sprint: true);
        ride.Go(3, 1, -1, sprint: true);
        Assert.Equal([Legs.Stand, Legs.Walk, Legs.Trot, Legs.Canter], ride.World.Shows);
    }

    [Fact]
    public void ItTurnsAsSlowlyAsItsFileSays()
    {
        var handling = new Handling(Strider.Mount.Reins);
        handling.Take(0, 0, 10);
        var (yaw, most) = (0.0, 0.0);
        for (var step = 11UL; step < 200; step++)
        {
            handling.Step(new HandlingStep(Dt, new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move, step, step, Vector2.UnitX, Vector3.UnitZ, 0, 0, 0),
                RiderStance.None, 0, yaw, false, false));
            (yaw, most) = (handling.Heading, Math.Max(most, handling.Turn));
        }
        Assert.Equal(75, most, 0.5);
    }

    [Fact]
    public void ItLeapsAndLandsOnItsOnlyLead()
    {
        var ride = new Outing();
        ride.Go(3, 1, sprint: true);
        ride.Go(2, 1, 1, PlayerInputButtons.Jump, sprint: true);
        Assert.Equal([Legs.Canter, Legs.Leap, Legs.LandRunning, Legs.Canter], ride.World.Shows.Skip(3));
        Assert.Contains("Jumped", _moments.Names);
    }

    /// <summary>It is fast enough for the long stop, and has only the short one.</summary>
    [Fact]
    public void ItStopsInTheOneWayItHas()
    {
        var ride = new Outing();
        ride.Go(4, 1, sprint: true);
        ride.Go(1, -1);
        Assert.Contains(Legs.StopShort, ride.World.Shows);
        Assert.DoesNotContain(Legs.Stop, ride.World.Shows);
    }

    [Fact]
    public void ItSwimsWhereAHorseStillWalks()
    {
        var ride = new Outing { World = { Lake = at => Math.Clamp(Math.Min(at.Z - 20, 90 - at.Z) / 10, 0, 1.2) } };
        ride.Go(60, 1, sprint: true, until: () => ride.Z > 55);
        Assert.Equal(Legs.Swim, ride.World.Shows[^1]);
        Assert.Equal(4.5, ride.Speed, 0.05);
        ride.Go(60, 1, sprint: true, until: () => ride.Z > 110);
        Assert.Equal([Legs.Wade, Legs.Swim, Legs.Wade], ride.World.Shows.Where(l => l is Legs.Wade or Legs.Swim or Legs.Tread));
        Assert.Equal(Legs.Canter, ride.World.Shows[^1]);
        Assert.Equal(1, ride.Rides);
    }

    /// <summary>A horse in the same water walks, and its numbers haven't changed because there is another animal.</summary>
    [Fact]
    public void BesideItAHorseIsAHorse()
    {
        Assert.Equal((12.0, 1.85, 118.0), (Mounts.Default.Reins.Gallop, Mounts.Default.Reins.FloatsFrom, Mounts.Default.Reins.TurnRate(0)));
        Assert.Equal("horse", Mounts.Of("bay").Key);
        Assert.Equal("strider", new HorseBody(Body, Owner, default, Strider.Coat).Mount.Key);
        Assert.Equal(5.2, Strider.Mount.Reins.Gallop);
    }

    /// <summary>In a herd nobody steers it: it runs from somebody as fast as it can, and shows only what it has.</summary>
    [Fact]
    public void WildItRunsAsFastAsItCan()
    {
        var walk = new WildWalk(Strider.Mount);
        var deal = HerdPlan.Of(5, new(3, 3)).Horse(0, 0, [Strider.Coat]);
        var mind = new WildMind(deal);
        mind.Do(WildMood.Running, 60, new Flat(0, 200), WildPace.Gallop);
        var (at, yaw, most) = (new Flat(0, 0), 0.0, 0.0);
        HashSet<uint> shown = [];
        for (var t = 0.0; t < 8; t += Dt)
        {
            var step = walk.Next(Dt, at, yaw, mind, static _ => Probe.Yes);
            (at, yaw, most) = (at.Along(step.Way, step.Speed * Dt), step.Yaw, Math.Max(most, step.Speed));
            shown.Add(step.Shows);
        }
        Assert.Equal(5.2, most, 0.05);
        Assert.Contains(HorseClips.IdOf(Legs.Canter), shown);
        Assert.DoesNotContain(HorseClips.IdOf(Legs.Gallop), shown);
        Assert.DoesNotContain(HorseClips.IdOf(Legs.CanterOff), shown);
    }

    /// <summary>What a save, a block and the game's models know it by.</summary>
    [Fact]
    public void ItHasNamesAndModelsOfItsOwn()
    {
        Assert.Equal(["strider", "strider-dusk"], Strider.Mount.Coats.Select(c => HorseKinds.CreatureOf(c.Key)));
        Assert.Equal(("wild-strider-dusk", "kiln-warhorse:strider-dusk"), (WildKinds.CreatureOf("dusk"), HorseKinds.DefinitionOf("dusk")));
        // A coat of it that an update took away is still one of these animals.
        Assert.Equal(("dusk", "reed", "bay"), (HorseKinds.LiveryOf("kiln-warhorse:strider-dusk"), HorseKinds.LiveryOf("kiln-warhorse:strider-gone"), HorseKinds.LiveryOf("kiln-warhorse:horse-gone")));
        Assert.Null(HorseKinds.LiveryOf("kiln-warhorse:lizard-dusk"));

        var models = HorseModels.Made;
        var dusk = HorseModels.IdOf("models/strider_dusk");
        Assert.Equal(("models/strider_dusk", dusk, null), (models.NameOf("dusk", null), models.ModelOn("reed", "dusk", null)!.Value, models.ModelOn("reed", "reed", "t4")));
        Assert.Equal(("dusk", null, true, false), (models.CoatOf(dusk), models.ArmorOf(dusk), models.Knows(dusk), models.IsTack(dusk)));
        Assert.Empty(models.ArmorsOn("dusk"));
        Assert.Equal(["reed", "dusk"], models.CoatsBeside("dusk"));
        _lives.Dispose();
        Assert.False(models.Knows(dusk));
        Assert.Equal("bay", models.CoatOf(HorseModels.IdOf("models/tack_bay")));
    }

    // ------------------------------------------------------------------------------------------------- its clips and its voice

    [Fact]
    public void ItStrikesWithItsClawsAndHasNothingToKickWith()
    {
        var claws = Strider.Mount.Fights.Front!;
        foreach (var back in (bool[])[false, true])
        {
            var world = new FakeWorld();
            var foe = new EntityId(3000);
            world.Places[foe] = new(0, 0, claws.Ahead);
            world.Enemies.Add(foe);
            var blows = new HorseBlows(world, Strider.Mount, new HorseMoment(Body, Rider, Rider), null!);
            void Go(double seconds, bool dodge) { for (var t = 0.0; t < seconds - 1e-9; t += Dt) blows.Tick(new RideStep(Dt, default, 0, 0, HorseGait.Standing, dodge, back)); }
            Go(Dt, true);
            Assert.Equal((RiderAct.Rear, "nips"), (blows.Act, Assert.Single(world.Clips).Name));
            Go(0.6 - 3 * Dt, true);
            Assert.Empty(world.Strikes);
            Go(5 * Dt, false);
            Assert.Equal((foe, Balance.Damage(claws, world.Level, world.Rules.DamageFactor), HitReaction.Medium), (world.Strikes.Single().Target, world.Strikes[0].Amount, world.Strikes[0].Reaction));
        }
        Assert.Null(Strider.Mount.Fights.Behind);
        // The numbers its file doesn't speak of are the horse's.
        Assert.Equal((1.0, 1.1, 1.2, 0.35, 0.8, 5.2), (Strider.Mount.Fights.Trample!.Ahead, Strider.Mount.Fights.Trample.Radius, Strider.Mount.Fights.Trample.Again, Strider.Mount.Fights.Trample.Slow,
            Strider.Mount.Fights.Trample.Fast, Strider.Mount.Fights.Trample.FullAt));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OfItselfItDoesWhatItHasClipsFor(bool onDryGround)
    {
        var world = new FakeWorld { SaysDepth = onDryGround };
        world.Places[Body] = new(0, 0, 0);
        var manners = new HorseManners(world, new Random(7));
        var body = new HorseBody(Body, Owner, default, Strider.Coat);
        manners.Add(body);
        ulong step = 0;
        void Go(double seconds) { for (var t = 0.0; t < seconds; t += 1 / 30.0) manners.Tick(new SaddleTick(++step, 1 / 30.0)); }
        Go(600);
        Assert.Equal(onDryGround ? ["idle_dig", "idle_yawn"] : ["idle_yawn"], world.Manners.Select(m => m.Name).Distinct().Order());

        // It gets up in its own time. Kiln knows one length for each name, and "rise" is the horse's.
        manners.Rise(body);
        Go(0.1);
        Assert.Equal("strider.rise", world.Manners[^1].Name);
        Go(1.7);
        Assert.True(manners.IsRising(Body));
        Go(0.2);
        Assert.False(manners.IsRising(Body));
    }

    [Fact]
    public void KilnIsToldOfEachClipOnceWithItsLength()
    {
        var told = HorseClips.All;
        // The horse's first, and this one's at the end; what the other animals have of their own lies between.
        var names = told.Select(c => c.Name).ToArray();
        Assert.Equal(names.Distinct(), names);
        Assert.Equal(["rear", "kick", "rise", "idle_winded", "idle_look", "idle_graze"], names.Take(6));
        Assert.Equal(["nips", "strider.rise", "idle_dig", "idle_yawn"], names.TakeLast(4));
        Assert.Equal((2.8, 1.9), (told.Single(c => c.Name == "rise").Seconds, told.Single(c => c.Name == "strider.rise").Seconds));
        Assert.Equal(told.Single(c => c.Name == "rise").State, told.Single(c => c.Name == "strider.rise").State);
    }

    [Fact]
    public void ItHasItsOwnVoiceAndIsSilentWhereItHasNone()
    {
        List<string> heard = [];
        var director = new HorseSoundDirector((cue, _, _) => heard.Add(cue), (_, _) => 1) { VoiceOf = horse => (horse == Body ? Strider.Mount : Mounts.Default).Voice };
        director.Listen();
        void Go(double seconds) { for (var t = 0.0; t < seconds; t += 0.05) director.Advance(0.05); }
        HorseMoment its = new(Body, Rider, EntityId.None), ridden = its with { Rider = Rider };
        HorseEvents.RaiseCalled(its, null!);
        Go(3);
        HorseEvents.RaiseInStirrup(ridden, MountSide.Left, null!);
        HorseEvents.RaiseMounted(ridden, null!);
        Go(3);
        HorseEvents.RaiseGaitChanged(ridden, HorseGait.Canter, HorseGait.Gallop, null!);
        Go(HorseSoundDirector.WindedAfter + 1);
        HorseEvents.RaiseGaitChanged(ridden, HorseGait.Gallop, HorseGait.Standing, null!);
        Go(4);
        HorseEvents.RaiseBlowLanded(ridden, HorseBlow.Rear, new(3000), 0, null!);
        director.Stop();
        Assert.Equal(["strider-click", "tack-shift", "mount", "strider-hiss", "strider-hiss", "strider-claws"], heard);
        Assert.Equal((HorseGait.Walk, HorseGait.Canter, HorseGait.Walk), (HorseSteps.Hooves["strider-walk"], HorseSteps.Hooves["strider-run"], HorseSteps.Hooves["hoof-walk"]));
    }

    [Fact]
    public void ItsRiderHasClipsOfTheirOwnForWhatItDoes()
    {
        var rider = Strider.Mount.Rider;
        Assert.False(rider.Shared);
        Assert.Contains("saddle_canter_left", rider.Names);
        Assert.Contains("saddle_up_r3", rider.Names);
        // Nothing for what it never does: a gallop, the other lead, a kick, getting off behind, flying.
        Assert.DoesNotContain(rider.Names, name => name.Contains("gallop", StringComparison.Ordinal) || name.EndsWith("_off", StringComparison.Ordinal) || name is "saddle_kick" or "saddle_down_b" or "saddle_up_l1h" || AirLooks.IsSeat(name));
        Assert.Equal(rider.Names.Select(name => "strider/" + name), RiderPose.Others.Select(c => c.Name).Where(name => name.StartsWith("strider/", StringComparison.Ordinal)));
        Assert.Empty(RiderPose.Others.Select(c => c.Clip).Intersect(RiderPose.Clips.Select(c => c.Clip)));
        // Its poses lie in one state with other animals' of the same kind, and the number says that they are its own.
        Assert.Equal(("strider/saddle_walk", 7, "w"), (rider.Full("saddle_walk"), RiderRoom.WhoseIs("strider/saddle_walk"), RiderClips.StateFor("saddle_walk")));
        var places = RiderPose.Others.Select(c => (RiderClips.StateFor(c.Name), RiderRoom.WhoseIs(c.Name), RiderRoom.Of(c.Name)!.Value.Seat.Way, RiderRoom.Of(c.Name)!.Value.Seat.At)).ToArray();
        Assert.Equal(places.Length, places.Distinct().Count());
        Assert.Empty(places.Select(place => place.Item1).Intersect(RiderPose.Clips.Select(c => RiderClips.StateFor(c.Name))));
        Assert.Equal(RiderStates.All.Count(), RiderStates.All.Distinct(StringComparer.Ordinal).Count());
        // The other animals' clips are what they are without it.
        Assert.All(RiderPose.Clips, c => Assert.DoesNotContain('/', c.Name));
        Assert.Equal((Strider.Mount.Clips.StrideOf(Legs.Trot), null), (rider.StrideOf("saddle_trot_left"), rider.StrideOf("saddle_land")));
    }
}
