// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The leopard's leap at an enemy, on her own key (<see cref="Pouncing"/>): where she goes, when the blow falls, and which of the three ends follows.</summary>
public sealed class PounceTests
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048), Foe = new(3000), Other = new(3001);

    private static Mount Leopard => Mounts.Find("leopard")!;
    private static KeyMove Pounce => Leopard.KeyMoves.Single(move => move.Springs is not null);
    private static Spring How => Pounce.Springs!;

    private sealed class Hunt
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
        internal readonly SaddleCoordinator Saddle;
        /// <summary>Where she was, how high, how fast and what she showed, step by step.</summary>
        internal readonly List<(double T, WorldPosition At, double Yaw, uint Shows)> Way = [];
        /// <summary>The foe's own way, by the seconds since it was put there.</summary>
        internal Func<double, WorldPosition>? Runs;
        private ulong _step;
        private double _time;
        /// <summary>Seconds from one step of the server to the next.</summary>
        internal double Every = Dt;

        internal Hunt(string coat = "leopard-snow")
        {
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = static _ => null };
            Saddle.Offer(new HorseBody(Body, Owner, default, coat));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5);
            Way.Clear();
            _time = 0;
        }

        internal void Put(EntityId foe, WorldPosition at, int health = 1000)
        {
            World.Places[foe] = at;
            World.Enemies.Add(foe);
            World.SetHealth(foe, health, 1000);
        }

        internal void Key() => Saddle.AsksMove(Rider, Pounce.Slot);

        internal void Go(double seconds, float forward = 0)
        {
            for (var i = 0; i < Math.Max(1, (int)Math.Round(seconds / Every)); i++)
            {
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, new Vector2(0, forward), Vector3.UnitZ, 0, 0, 0);
                if (Runs is { } runs) World.Places[Foe] = runs(_time);
                World.Obey(Body, SaddleTick.Moved(Every));
                Saddle.Tick(new SaddleTick(_step, Every));
                World.StepMoves();
                // Whoever runs there gets as far in a long step as everybody else.
                _time += SaddleTick.Moved(Every);
                Way.Add((_time, World.Places[Body], World.Yaws.GetValueOrDefault(Body), World.Showing));
            }
        }

        /// <summary>Until the blow falls, or the time is over.</summary>
        internal void Down(double most = 2)
        {
            for (var t = 0.0; t < most && World.Showing != End(How.Fells) && World.Showing != End(How.Meets) && World.Showing != End(How.Misses); t += Dt) Go(Dt);
        }

        internal WorldPosition At => World.Places[Body];
    }

    private static uint End(PounceEnd end) => end.Clip.State;
    private static double Flat(WorldPosition a, WorldPosition b) => Pouncing.Flat(a, b);

    [Theory]
    [InlineData(0, 4), InlineData(0, 6), InlineData(0, 9.5), InlineData(30, 6), InlineData(-55, 5), InlineData(0, 2.6)]
    public void SheComesDownJustShortOfThemWhereverTheyStand(double aside, double away)
    {
        var game = new Hunt();
        WorldPosition foe = new(Math.Sin(aside * Math.PI / 180) * away, 0, Math.Cos(aside * Math.PI / 180) * away);
        game.Put(Foe, foe);
        game.Key();
        game.Go(Dt);
        Assert.Equal(How.Up.State, game.World.Showing);
        game.Down();
        Assert.Equal(Foe, Assert.Single(game.World.Strikes).Target);
        Assert.InRange(Flat(game.At, foe), How.Near - 0.35, How.Near + 0.35);
        Assert.Equal(0, Math.IEEERemainder(game.World.Yaws[Body] - Math.Atan2(foe.X - game.At.X, foe.Z - game.At.Z) * 180 / Math.PI, 360), 6.0);
        // Flat, as a cat goes at something, and higher the farther it is.
        Assert.InRange(game.Way.Max(step => step.At.Y), 0.3, 2.7);
        Assert.InRange(game.Way[^1].T, How.Shortest, How.Longest + 0.25);
        Assert.Contains(game.Way, step => step.Shows == How.Up.State);
    }

    /// <summary>They don't stand there and wait.</summary>
    [Theory]
    [InlineData(3, 0), InlineData(0, 3), InlineData(-2.5, 0), InlineData(2, -2)]
    public void SheFollowsOneThatRuns(double x, double z)
    {
        var game = new Hunt { Runs = t => new(x * t, 0, 6 + z * t) };
        game.Put(Foe, new(0, 0, 6));
        game.Key();
        game.Down();
        Assert.Single(game.World.Strikes);
        Assert.InRange(Flat(game.At, game.World.Places[Foe]), How.Near - 0.6, How.Near + 0.6);
    }

    /// <summary>The game moves a body for 0.05 s of a step at most. By the clock she was half as high on a slow server, came down before she was there, and hit nobody.</summary>
    [Theory]
    [InlineData(15, 6, 0), InlineData(10, 4, 0), InlineData(10, 6, 0), InlineData(10, 9.5, 0), InlineData(10, 6, 3), InlineData(5, 6, 0)]
    public void OnASlowServerSheGetsThereToo(int stepsASecond, double away, double runs)
    {
        var game = new Hunt { Every = 1.0 / stepsASecond, Runs = t => new(runs * t, 0, away) };
        game.Put(Foe, new(0, 0, away));
        game.Key();
        game.Down(most: 6);
        Assert.Equal(Foe, Assert.Single(game.World.Strikes).Target);
        Assert.InRange(Flat(game.At, game.World.Places[Foe]), How.Near - 0.8, How.Near + 0.8);
    }

    /// <summary>The server hangs for two seconds in the middle of it: one long step, and she lands and strikes as ever.</summary>
    [Theory]
    [InlineData(3), InlineData(8), InlineData(15)]
    public void AServerThatHangsDoesntEndIt(int steps)
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 6));
        game.Key();
        game.Go(steps * Dt);
        game.Every = 2;
        game.Go(2);
        game.Every = Dt;
        game.Down();
        Assert.Equal(Foe, Assert.Single(game.World.Strikes).Target);
    }

    [Fact]
    public void OneThatStaysStandingIsRakedAndSheStandsStillAndPushesOff()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 6));
        game.Key();
        game.Down();
        Assert.Equal(End(How.Meets), game.World.Showing);
        var down = game.At;
        game.World.SetHealth(Foe, 900, 1000);
        game.Go(0.25);
        Assert.Equal(0, Flat(down, game.At), 0.15);
        var stood = game.At;
        game.Go(0.4);
        Assert.Equal(How.Meets.Back, stood.Z - game.At.Z, 0.06);
        Assert.Equal(End(How.Meets), game.World.Showing);
        game.Go(0.6);
        Assert.NotEqual(End(How.Meets), game.World.Showing);
        Assert.Single(game.World.Strikes);
    }

    [Fact]
    public void OneThatDiesOfItIsPressedDownAndSheGoesOnOverThem()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 6), health: 5);
        game.Key();
        game.Down();
        Assert.Equal(End(How.Fells), game.World.Showing);
        var down = game.At;
        game.World.SetHealth(Foe, 0, 1000);
        game.Go(0.5);
        // 7 m/s braked to nothing in .3 s, less what she stood for the game's answer.
        Assert.InRange(game.At.Z - down.Z, 0.6, 1.2);
        Assert.Equal(End(How.Fells), game.World.Showing);
    }

    /// <summary>Armour, a shield, another player's blow at the same moment: what the game says counts, and not what was reckoned.</summary>
    [Theory]
    [InlineData(5, 3, true), InlineData(1000, 0, false), InlineData(5, null, true)]
    public void WhatTheGameSaysOfTheEnemyCounts(int had, int? has, bool fells)
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 6), had);
        game.Key();
        game.Down();
        Assert.Equal(End(fells ? How.Fells : How.Meets), game.World.Showing);
        if (has is { } left) game.World.SetHealth(Foe, left, 1000);
        else game.World.Healths.Remove(Foe);
        game.Go(0.1);
        Assert.Equal(End(has is > 0 ? How.Meets : How.Fells), game.World.Showing);
    }

    [Fact]
    public void WithNobodyThereSheLeapsAheadAndRunsOutOfIt()
    {
        var game = new Hunt();
        game.Key();
        game.Down();
        Assert.Empty(game.World.Strikes);
        Assert.Equal(End(How.Misses), game.World.Showing);
        Assert.InRange(game.At.Z, How.Alone - 0.4, How.Alone + 0.4);
        var down = game.At.Z;
        game.Go(1.4);
        Assert.InRange(game.At.Z - down, 2.9, 3.8);
        Assert.NotEqual(End(How.Misses), game.World.Showing);
        var stood = game.At.Z;
        game.Go(0.5);
        Assert.Equal(stood, game.At.Z, 0.05);
    }

    /// <summary>One that wants to go on doesn't stop first.</summary>
    [Fact]
    public void AfterAMissHerRiderHasTheReinsAgainAtOnce()
    {
        var game = new Hunt();
        game.Key();
        game.Down();
        game.Go(How.Misses.Free + 0.05, 1);
        Assert.NotEqual(End(How.Misses), game.World.Showing);
        Assert.InRange(game.World.Driven[^1].Speed, 5, 9);
        game.Go(1, 1);
        Assert.InRange(game.World.Driven[^1].Speed, 6, 14);
    }

    [Theory]
    [InlineData(0, 12), InlineData(100, 6), InlineData(180, 4)]
    public void NobodyFarAwayOrBehindHerIsMeant(double aside, double away)
    {
        var game = new Hunt();
        game.Put(Foe, new(Math.Sin(aside * Math.PI / 180) * away, 0, Math.Cos(aside * Math.PI / 180) * away));
        game.Key();
        game.Down();
        Assert.Empty(game.World.Strikes);
        Assert.Equal(0, game.At.X, 0.1);
    }

    [Fact]
    public void TheOneAheadIsMeantAndNotTheNearerOneAtTheSide()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 6));
        game.Put(Other, new(4, 0, 3));
        game.Key();
        game.Down();
        Assert.Equal(Foe, Assert.Single(game.World.Strikes).Target);
    }

    /// <summary>Nothing else can be asked of her until she is through, and the wait counts from the press.</summary>
    [Fact]
    public void ItIsOneMoveWithOneWait()
    {
        var game = new Hunt();
        game.Put(Foe, new(0, 0, 6));
        for (var i = 0; i < 60; i++)
        {
            game.Key();
            game.Go(Dt);
        }
        Assert.Single(game.World.Strikes);
        Assert.Equal((Rider, Pounce.Slot, Pounce.Blow.Cooldown), Assert.Single(game.World.Waits));
        game.Go(Pounce.Blow.Cooldown);
        game.Key();
        game.Go(1.5);
        Assert.Equal(2, game.World.Strikes.Count);
    }

    /// <summary>Off a cliff she falls as any animal does, and has her own legs in the air.</summary>
    [Fact]
    public void OverAnEdgeItIsAFall()
    {
        var game = new Hunt();
        game.World.Floor = static at => at.Z > 2 ? -30 : 0;
        game.Key();
        game.Go(1.4);
        Assert.True(game.At.Y < -3);
        Assert.DoesNotContain(game.World.Showing, new[] { How.Up.State, How.Flies.State, End(How.Misses) });
    }

    [Fact]
    public void HerRiderSitsThroughEveryPartOfIt()
    {
        var rider = Leopard.Rider;
        Assert.All(new[] { How.Up, How.Fells.Clip, How.Meets.Clip, How.Misses.Clip }, clip => Assert.Equal("saddle_" + clip.Clip, rider.Through(clip.State)));
        Assert.Null(rider.Through(How.Flies.State));
    }
}
