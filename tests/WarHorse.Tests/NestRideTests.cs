// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Follow just the words on the screen. Flight, steering, the delayed orders and the catch are all real.</summary>
public sealed class NestRideTests
{
    [Theory]
    [InlineData(30, false, false, true, "miss")]
    [InlineData(10, false, true, true, "clear")]
    [InlineData(60, true, false, true, "clear")]
    [InlineData(30, false, true, false, "clear")]
    [InlineData(30, true, false, true, "blocked")]
    [InlineData(30, false, false, true, "unloaded")]
    [InlineData(30, false, false, true, "leave")]
    [InlineData(30, false, false, true, "stop")]
    [InlineData(30, true, false, true, "command")]
    [InlineData(30, true, false, true, "shelf")]
    [InlineData(30, true, false, true, "crumbles")]
    [InlineData(30, false, false, true, "walled")]
    [InlineData(30, true, false, true, "ridge")]
    public void HomeWithTheRider(int hz, bool helps, bool easy, bool powers, string trial)
    {
        using var both = TwoMounts.Load();
        var (body, ann) = (new EntityId(40), new EntityId(16));
        var life = Mounts.Find("gryphon")!.Wild!;
        var how = life.Nests!;
        var stepsOff = trial is "shelf" or "command";
        var cliff = new PerchCliff(stepsOff ? "narrow" : "snow");
        NestLedge ledge = new(new(0, 0, how.Setback), 180, default);
        var world = new FakeWorld { CanMoveRiders = true, CanDrive = true, SeatBody = body, KnowsFeet = true };
        var sky = new FakeSky(world, body) { Tells = true, GroundAt = at => at.Z < 0 ? -80 : 0 };
        world.GroundAt = above => (Probe.Yes, above with { Y = world.Floor(above) });
        world.Sky = sky;
        world.Places[body] = ledge.Home;
        world.Yaws[body] = ledge.Out - 90;
        world.Places[ann] = ledge.Over(-how.Setback - how.Ahead);
        world.Characters[ann] = new CharacterKey(5, Guid.NewGuid());
        if (easy) world.Settings.Taming.StayingOn = WildDifficulty.Easy;
        var rules = world.Rules;
        rules.Perching = rules.RisingAirEnabled = powers;
        if (powers) rules.RisingAir.Add(new(ledge.Over(how.Current, up: how.Ends.Foot), ledge.Over(how.Current, up: how.Ends.Top),
            how.Radius, how.Strength, double.PositiveInfinity, body));
        var bucking = new Bucking(1, HorseRarity.Common, rules.WildHard, life) { Answered = helps };
        var ride = new WildRide(world, new HorseBody(body, CharacterKey.None, default, "gryphon-gold", WasWild: true), ann,
            world.Characters[ann], default, bucking, () => true, null!);
        var run = Assert.IsType<SkyRide>(ride.Run);
        var flight = run.Flight!;
        flight.PerchSense = cliff.Sense();
        var blocked = trial == "blocked";
        run.Nest = new(how, ledge, world, _ => blocked || trial == "walled" ? Probe.Yes : Probe.No);
        // Level land all round, to be set down on. With a ridge something stands where it wants to turn for home, higher than it flies there.
        if (trial is "walled" or "ridge")
            world.Floor = at => trial == "ridge" && Flat.Of(at).To(Flat.Of(ledge.Over(how.Out, how.Wide))) < how.Placed * 2 ? how.Rise / 2 : 0;
        run.Climbs();
        Assert.Equal(how.Dips.Id, world.Showing);
        var dt = 1.0 / hz;
        List<string> lines = [], seats = [];
        var (missed, threw, low) = (0, 0, 0);
        var wait = trial == "miss" ? 10 * hz : 0;
        var gotOff = false;
        var height = double.NegativeInfinity;
        for (ulong step = 1; step < (ulong)hz * 240 && !run.Theirs && !ride.Over; step++)
        {
            var guide = run.Nest.Guide;
            var line = guide.Line;
            Assert.Equal(ledge.Lip, guide.Second);
            Assert.Equal(ledge.Over(how.Current), guide.First);
            if (lines.LastOrDefault() != line)
            {
                lines.Add(line);
                if (line == "wild/nest-again")
                {
                    missed++;
                    blocked = false;
                }
                cliff.Unknown = trial == "unloaded" && missed == 0 && line == "wild/nest-catch";
            }
            // The ledge is gone just as the talons go for it, and there again when it comes round.
            var perch = ride.Horse.Mount.Perches!;
            if (trial == "crumbles" && flight.Up)
            {
                if (missed == 0 && flight.Picture.State == perch.Catch) cliff.Gone = true;
                if (flight.Picture.State == perch.Miss!.Clip)
                {
                    threw++;
                    // It goes back from there, and never at the wall again while the clip lasts.
                    if (threw * dt > perch.Miss.LetsGo + 0.1) Assert.True(sky.Orders[^1].Velocity.Z < 0.05f, $"{sky.Orders[^1].Velocity} after {threw * dt:0.00} s");
                }
                if (missed > 0) cliff.Gone = false;
            }
            float x = 0;
            var brake = false;
            if (!helps)
            {
                if (line.Contains("bank")) x = (line.EndsWith("left") ? -1 : 1) * (wait-- > 0 ? -1 : 1);
                if (trial != "miss" || missed > 0) x = line switch { "wild/nest-right" => 1, "wild/nest-left" => -1, _ => x };
                brake = line == "wild/nest-flare" && (trial != "miss" || missed >= 2);
            }
            if (line == "wild/nest-rise") height = Math.Max(height, world.Places[body].Y);
            world.Input.Current = FakeWorld.Keys(step) with
            {
                Fields = PlayerInputFields.Move | PlayerInputFields.Sprint, Move = new(x, brake ? -1 : 0),
                Held = brake ? PlayerInputButtons.Sprint : 0,
            };
            if (!gotOff && line == "wild/nest-bank-left" && trial is "leave" or "stop")
            {
                gotOff = true;
                if (trial == "leave") world.Input.Current = FakeWorld.Keys(step, PlayerInputButtons.Sneak);
                else ride.Stop();
            }
            if (sky.Has) sky.Step(dt);
            else world.Obey(body, dt);
            var feet = world.Riding.TryGetValue(ann, out var before) ? before.Position : (Vector3?)null;
            ride.Tick(new SaddleTick(step, dt), false);
            world.StepMoves();
            world.SeatAll();
            // It holds its shoulder down while they walk up to it, and comes up under them as they climb.
            if (!run.Rides && !ride.Over && feet is { } from && world.Riding.TryGetValue(ann, out var on))
            {
                if (on.Position.Y > from.Y + 0.05f) Assert.NotEqual(how.Dips.Id, world.Showing);
                else if (on.Position.Y < 0.02f) low += world.Showing == how.Dips.Id ? 1 : 0;
            }
            Assert.Null(bucking.Sign);
            if (flight.Up && run.Pose is { } sits && seats.LastOrDefault() != sits.Name) seats.Add(sits.Name);
        }
        var notes = $"at {world.Places[body]} after {sky.Orders.Count} orders\n{string.Join(" ", lines.TakeLast(40))}\n{string.Join("\n", world.Notes.TakeLast(12))}";
        if (trial is "leave" or "stop" or "walled" or "ridge")
        {
            Assert.True(ride.Over && !run.Rides, notes);
            Assert.Equal(gotOff ? WildRideEnd.Threw : WildRideEnd.Stopped, ride.End);
            Assert.True((trial == "stop" ? 1 : 0) == world.LetGoCalls, notes);
            if (trial != "stop")
            {
                Assert.True(sky.Drops == 0, notes);
                var at = world.Places[body];
                Assert.InRange(Math.Abs(at.Y + world.Riding[ann].Position.Y - world.Floor(at)), 0, 0.4);
            }
            return;
        }
        Assert.True(run.Theirs && ride.End == WildRideEnd.Won, notes);
        Assert.Contains("wild/nest-bank-left", lines);
        Assert.True(low > 0, "it got up before they were there");
        Assert.Contains("wild/nest-bank-right", lines);
        Assert.True(height > how.Rise / 2, notes);
        Assert.Equal(trial switch { "miss" => 2, "blocked" or "unloaded" or "crumbles" => 1, _ => 0 }, missed);
        if (trial == "crumbles") Assert.InRange(threw * dt, 1.4, 1.7);
        else Assert.Equal(0, threw);
        Assert.Equal(0, sky.Drops);
        // There is no saddle under them. From the take-off to the ledge they never sit as in one, and nothing that lasts lets them hang over its back.
        seats.RemoveAll(seat => seat == WildPoses.Of(HorseClips.Waits));       // until it opens its wings
        Assert.Equal("bare_air_takeoff", seats[0]);
        Assert.All(seats, seat => Assert.Contains(seat, ride.Horse.Mount.Rider.InTheAir.Keys));
        Assert.All(new[] { "glide", "flap", "surge", "again" }, seat => Assert.Contains("bare_air_" + seat, seats));
        if (powers) Assert.Equal(["bare_air_hover", "bare_air_perch_in", "bare_air_perch"], seats.TakeLast(3));
        if (powers)
        {
            Assert.True(flight.Perched, notes);
            Assert.True(flight.CaughtLip!.Value.DistanceTo(ledge.Lip) < how.Placed);
            Assert.False(run.Nest.Won(true, ledge.Over(how.Current)));
            var first = MountainHud.JustWon(rules, flight);
            Assert.Equal(MountainCue.Spring, first.Cue);
            Assert.Empty(MountMoveModel.RowFor(ride.Horse.Mount, first));
        }
        if (stepsOff)
        {
            ride.LetsGo = trial == "command";
            world.MoveTakes = 2;
            for (var n = 0; n < 5 * hz && !ride.Over; n++)
            {
                var step = (ulong)(240 * hz + n);
                world.Input.Current = FakeWorld.Keys(step, n == 0 && trial == "shelf" ? PlayerInputButtons.Sneak : 0);
                if (sky.Has) sky.Step(dt);
                ride.Tick(new SaddleTick(step, dt), false);
                world.StepMoves();
                world.SeatAll();
            }
            Assert.True(ride.Over && !run.Rides, string.Join("\n", world.Notes.TakeLast(10)));
            Assert.Equal(WildRideEnd.Won, ride.End);
            Assert.Equal(0, sky.TouchDowns);
            var feet = WallSense.Add(sky.Now, Vector3.Transform(world.Riding[ann].Position, sky.Orders[^1].Attitude!.Value));
            Assert.InRange(feet.Z, 0.4, 0.6);
            Assert.InRange(Math.Abs(feet.Y), 0, 0.06);
        }
    }
}
