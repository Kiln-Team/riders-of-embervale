// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The crocodile's death roll (<see cref="Grabbing"/>): whom it takes, where they hang, what it takes from them, and which of the three ends follows.</summary>
public sealed class GrabTests
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048), Foe = new(3000), Other = new(3001);

    private static KeyMove Roll => Mounts.Find("croc")!.KeyMoves.Single(move => move.Grabs is not null);
    private static Grab How => Roll.Grabs!;

    private sealed class Hunt
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
        internal readonly SaddleCoordinator Saddle;
        internal readonly List<uint> Shown = [];
        private ulong _step;
        internal double Time { get; private set; }

        internal Hunt(double water = 0)
        {
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = static _ => null };
            Saddle.Offer(new HorseBody(Body, Owner, default, "croc-swamp"));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(1);
            if (water > 0)
            {
                // They got on at the bank; now it swims.
                World.FloatsAt = Mounts.Find("croc")!.Reins.FloatsFrom;
                World.Lake = _ => water;
                Go(1);
            }
            Shown.Clear();
        }

        internal void Put(EntityId foe, WorldPosition at, int health = 1000)
        {
            // As high as the animal is: beside it on the ground, or beside it in the water.
            World.Places[foe] = at with { Y = at.Y + World.Places[Body].Y };
            World.Enemies.Add(foe);
            World.SetHealth(foe, health, 1000);
        }

        internal void Key()
        {
            Saddle.AsksMove(Rider, Roll.Slot);
            Time = 0;
            Go(Dt);
            Time = 0;
        }

        internal void Go(double seconds, float forward = 0)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, new Vector2(0, forward), Vector3.UnitZ, 0, 0, 0);
                World.Obey(Body, Dt);
                Saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
                Time += Dt;
                if (Shown.Count == 0 || Shown[^1] != World.Showing) Shown.Add(World.Showing);
            }
        }

        internal void Until(double seconds) => Go(seconds - Time);
    }

    /// <summary>Kiln's breath for one in the water, and nothing else of it.</summary>
    private sealed class Breaths : IDiveHost
    {
        internal List<EntityId> Given { get; } = [];
        public AirNow Read(RideSnapshot ride) => default;
        public string? TakeOff(RideSnapshot ride, out bool later)
        {
            later = false;
            return "no";
        }
        public bool Fly(RideSnapshot ride, in AirOrder order) => false;
        public bool Drop(RideSnapshot ride) => false;
        public void Landed(RideSnapshot ride) { }
        public double WaterOver(WorldPosition ground) => 0;
        public void Breathe(EntityId one) => Given.Add(one);
    }

    [Theory]
    [InlineData(0, false), InlineData(3, true)]
    public void TheRiderKeepsTheirBreathOnlyWhileItRollsThemUnderWater(double water, bool given)
    {
        var game = new Hunt(water);
        var air = new Breaths();
        game.World.Depths = air;
        game.Put(Foe, new(0.4, 0, 3.6));
        game.Go(0.5);
        Assert.Empty(air.Given);
        game.Key();
        game.Until(2);
        Assert.Equal(given, air.Given.Contains(Rider));
        game.Until(5);
        var all = air.Given.Count;
        game.Go(1);
        Assert.Equal(all, air.Given.Count);
    }

    private static double Feet(AttachmentOffset place) => place.Position.Y;
    private static Vector3 Up(AttachmentOffset place) => Vector3.Transform(Vector3.UnitY, place.Orientation);

    [Theory]
    [InlineData(0), InlineData(3)]
    public void ItTakesThemRollsWithThemAndThrowsThem(double water)
    {
        var game = new Hunt(water);
        var way = water > 0 ? How.Water! : How.Land!;
        game.Put(Foe, new(0.4, 0, 3.6));
        game.Key();
        Assert.Equal(way.Rolls.State, game.World.Showing);
        game.Until(How.Bites - 0.05);
        Assert.Empty(game.World.Strikes);
        Assert.Empty(game.World.Hung);
        game.Until(How.Bites + 0.05);
        // The bite hurts, and from now on they can't do anything and hang on the animal.
        Assert.Equal(HitReaction.None, Assert.Single(game.World.Strikes).Reaction);
        var hung = Assert.Single(game.World.Hung);
        Assert.Equal((Foe, Body, false), (hung.Foe, hung.By, hung.LetGo));
        Assert.Equal(way.LetsGo - How.Bites, Assert.Single(game.World.Holds).Seconds, 0.001);
        foreach (var hit in way.Hits)
        {
            var before = game.World.Strikes.Count;
            game.Until(hit - 0.05);
            Assert.Equal(before, game.World.Strikes.Count);
            game.Until(hit + 0.05);
            Assert.Equal(before + 1, game.World.Strikes.Count);
        }
        game.Until(way.LetsGo - 0.05);
        Assert.False(hung.LetGo);
        game.Until(way.LetsGo + 0.05);
        Assert.True(hung.LetGo);
        var last = game.World.Strikes[^1];
        Assert.Equal((HitReaction.ThrowIntoAir, How.Push, Rider), (last.Reaction, last.Push, last.Attacker));
        Assert.Equal(way.Hits.Length + 2, game.World.Strikes.Count);
        Assert.InRange(last.Amount, game.World.Strikes[0].Amount * 1.4, game.World.Strikes[0].Amount * 1.6);
        // It showed one clip from the first picture to the last, and stood.
        game.Until(way.Rolls.Seconds - 0.1);
        Assert.Equal([way.Rolls.State], game.Shown);
        Assert.Equal(0, game.World.Places[Body].Z, 0.05);
        game.Until(way.Rolls.Seconds + 0.3);
        Assert.NotEqual(way.Rolls.State, game.World.Showing);
    }

    [Fact]
    public void WhoeverIsHeldHangsInTheJawsAndStandsUprightAsTheyAreThrown()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 4.2));
        game.Key();
        game.Until(How.Land!.LetsGo + 0.1);
        var hung = Assert.Single(game.World.Hung);
        // From where they stood into the jaws, without a jump, and never far into the ground.
        Assert.Equal(hung.From.Position.Z, hung.Places[0].Place.Position.Z, 0.35);
        for (var i = 1; i < hung.Places.Count; i++) Assert.InRange((hung.Places[i].Place.Position - hung.Places[i - 1].Place.Position).Length(), 0, 0.4);
        Assert.All(hung.Places, step => Assert.InRange(Feet(step.Place), -0.15, 1.2));
        // It rolls: they lie to the left, then to the right.
        Assert.Contains(hung.Places, step => Up(step.Place).X < -0.9);
        Assert.Contains(hung.Places, step => Up(step.Place).X > 0.9);
        Assert.InRange(Up(hung.Places[^1].Place).Y, 0.95, 1);
    }

    [Fact]
    public void OneThatIsTooStrongIsBittenTwiceAndStaysWhereItStands()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 3.5));
        game.World.Unthrowable.Add(Foe);
        game.Key();
        Assert.Equal(How.Land!.Slips.State, game.World.Showing);
        game.Until(How.Land.Slips.Seconds + 0.2);
        Assert.Empty(game.World.Hung);
        Assert.Empty(game.World.Holds);
        Assert.Equal([HitReaction.Medium, HitReaction.Medium], game.World.Strikes.Select(strike => strike.Reaction));
        Assert.NotEqual(How.Land.Slips.State, game.World.Showing);
    }

    [Fact]
    public void WithNobodyThereItSnapsAtNothing()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, -4));
        game.Put(Other, new(0, 0, 9));
        game.Key();
        Assert.Equal(How.Land!.Misses.State, game.World.Showing);
        game.Until(How.Land.Misses.Seconds + 0.2);
        Assert.Empty(game.World.Strikes);
        Assert.NotEqual(How.Land.Misses.State, game.World.Showing);
    }

    [Fact]
    public void OneThatGetsAwayBeforeTheJawsShutIsntDraggedBack()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 3.5));
        game.Key();
        game.Until(0.2);
        game.World.Places[Foe] = new(0, 0, 9);
        game.Until(0.6);
        Assert.Empty(game.World.Strikes);
        Assert.Empty(game.World.Hung);
        Assert.NotEqual(How.Land!.Rolls.State, game.World.Showing);
    }

    [Fact]
    public void ItTurnsToThemUntilTheJawsShut()
    {
        var game = new Hunt();
        var aside = 35 * Math.PI / 180;
        game.Put(Foe, new(Math.Sin(aside) * 3.3, 0, Math.Cos(aside) * 3.3));
        game.Key();
        game.Until(How.Bites + 0.05);
        Assert.Single(game.World.Hung);
        Assert.InRange(game.World.Yaws[Body], 30, 40);
        var yaw = game.World.Yaws[Body];
        game.Go(0.5);
        Assert.Equal(yaw, game.World.Yaws[Body], 0.01);
    }

    [Fact]
    public void OneThatDiesInTheJawsIsLetGoAndNobodyStrikesItAgain()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 3.4), health: 5);
        game.Key();
        game.Until(How.Bites + 0.05);
        game.World.SetHealth(Foe, 0, 1000);
        game.Until(How.Land!.Rolls.Seconds - 0.1);
        Assert.Single(game.World.Strikes);
        Assert.True(Assert.Single(game.World.Hung).LetGo);
        Assert.Equal(How.Land.Rolls.State, game.World.Showing);
    }

    [Fact]
    public void ARideThatEndsLetsThemGo()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 3.4));
        game.Key();
        game.Until(0.6);
        Assert.False(Assert.Single(game.World.Hung).LetGo);
        game.Saddle.EndRide(Body, StableReply.No("horse/not-ready"));
        game.Go(0.3);
        Assert.True(Assert.Single(game.World.Hung).LetGo);
    }

    /// <summary>Where the game can't hang one creature on another the roll goes on, and they are only held where they stand.</summary>
    [Fact]
    public void WithoutKilnsAttachmentsTheyAreHeldWhereTheyStand()
    {
        var game = new Hunt();
        game.World.CanCarry = false;
        game.Put(Foe, new(0, 0, 3.4));
        game.Key();
        game.Until(How.Land!.Rolls.Seconds);
        Assert.Single(game.World.Holds);
        Assert.Equal(How.Land.Hits.Length + 2, game.World.Strikes.Count);
    }

    [Fact]
    public void TheJawsGoTheShortWayRound()
    {
        // Between 168 and -113 degrees it goes on over the top, not back through 0.
        var way = How.Water!;
        for (var t = How.Bites; t < way.LetsGo; t += 0.01)
        {
            var (a, b) = (way.Jaws(t), way.Jaws(t + 0.01));
            Assert.InRange(Math.Abs(Math.IEEERemainder(b.Rolled - a.Rolled, 360)), 0, 12);
            Assert.InRange((b.At - a.At).Length(), 0, 0.2);
        }
    }
}
