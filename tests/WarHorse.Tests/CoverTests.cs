// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What lasts as long as a key is held: the scorpion's claws up in front, the turtle in its shell, the crocodile flat on the ground.</summary>
public sealed class CoverTests
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048), Foe = new(3000);

    private static KeyMove Move(string animal, string name) => Mounts.Find(animal)!.KeyMoves.Single(move => move.Name == name && move.Held is not null);
    private static uint State(string name) => PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", name));

    // ---------------------------------------------------------------------------------------------------- by itself

    private sealed class Held(string animal, string name)
    {
        private readonly KeyMove _move = Move(animal, name);
        internal readonly Covering Cover = new(_ => true, _ => { });
        internal string Shows => Cover.Shows == 0 ? "" : Mounts.Find(animal)!.KeyMoves.Where(m => m.Held is not null).SelectMany(m => m.Held!.Looks).First(look => look.Look.State == Cover.Shows).Look.Clip;

        internal string Step(Legs legs, bool down = true, bool anew = false, bool free = true, double speed = 0, bool swims = false, double seconds = Dt)
        {
            for (var left = seconds; left > 1e-9; left -= Dt)
            {
                Cover.Step(new CoverStep(Dt, down ? _move : null, free, legs, anew, speed, swims));
                anew = false;
            }
            return Shows;
        }
    }

    [Fact]
    public void StandingItComesUpStaysIsStruckAndGoesDown()
    {
        var guard = new Held("scorpion", "guard");
        Assert.Equal("guard_up", guard.Step(Legs.Stand));
        Assert.Equal(1, guard.Cover.Lets(0, out _));
        Assert.Equal("guard_up", guard.Step(Legs.Stand, seconds: 0.25));
        Assert.Equal(0.25, guard.Cover.Lets(10, out var costs));
        Assert.True(costs > 0);
        Assert.Equal("guard", guard.Step(Legs.Stand, seconds: 0.3));
        Assert.Equal(0.25, guard.Cover.Lets(-79, out _));
        Assert.Equal("guard_hit", guard.Step(Legs.Stand));
        Assert.Equal("guard", guard.Step(Legs.Stand, seconds: 0.7));
        // From behind nothing is in the way, and nothing is seen.
        Assert.Equal(1, guard.Cover.Lets(170, out costs));
        Assert.Equal(0, costs);
        Assert.Equal("guard", guard.Step(Legs.Stand));
        Assert.Equal("guard_down", guard.Step(Legs.Stand, down: false));
        Assert.Equal(1, guard.Cover.Lets(0, out _));
        Assert.Equal("", guard.Step(Legs.Stand, down: false, seconds: 0.6));
    }

    [Fact]
    public void InAGaitItGoesOnInStepAndOneThatBeginsBeginsWithItsRider()
    {
        var guard = new Held("scorpion", "guard");
        Assert.Equal("guard_walk", guard.Step(Legs.Walk, speed: 2));
        Assert.Equal("guard_to_run", guard.Step(Legs.Canter, anew: true, speed: 4));
        Assert.Equal("guard_to_run", guard.Step(Legs.Canter, speed: 5, seconds: 0.5));
        // A gallop out of a canter: the same picture goes on, for it can't begin twice.
        Assert.Equal("guard_run", guard.Step(Legs.Gallop, anew: true, speed: 8));
        guard.Cover.Lets(0, out _);
        Assert.Equal("guard_hit_run", guard.Step(Legs.Gallop, speed: 8));
        Assert.Equal("guard_run", guard.Step(Legs.Gallop, speed: 8, seconds: 0.7));
        Assert.Equal("gallop_on", guard.Step(Legs.Gallop, down: false, speed: 8));
        Assert.Equal("gallop_on", guard.Step(Legs.Gallop, down: false, speed: 8, seconds: 20));
        Assert.Equal("guard_run", guard.Step(Legs.Gallop, speed: 8));
        Assert.Equal("gallop_on", guard.Step(Legs.Gallop, down: false, speed: 8));
        Assert.Equal("", guard.Step(Legs.Walk, down: false, anew: true, speed: 2));
    }

    [Fact]
    public void LetGoInTheStepInWhichAGaitBeginsItIsThatGait()
    {
        var guard = new Held("scorpion", "guard");
        guard.Step(Legs.Stand, seconds: 1);
        Assert.Equal("", guard.Step(Legs.Walk, down: false, anew: true, speed: 1));
    }

    [Fact]
    public void ABlowTakesItAwayAndItComesBackAfterIt()
    {
        var guard = new Held("scorpion", "guard");
        guard.Step(Legs.Walk, speed: 2, seconds: 1);
        Assert.Equal("", guard.Step(Legs.Walk, free: false, speed: 2, seconds: 1));
        Assert.Equal(1, guard.Cover.Lets(0, out _));
        Assert.Equal("guard_to_walk", guard.Step(Legs.Walk, anew: true, speed: 2));
        Assert.Equal(1, guard.Cover.Lets(0, out _));
    }

    [Fact]
    public void TheTurtleStopsFirstAndStandsUntilItIsOutAgain()
    {
        var shell = new Held("turtle", "shell");
        Assert.Equal("", shell.Step(Legs.Walk, speed: 1.5));
        Assert.True(shell.Cover.Halts && shell.Cover.Shuts);
        Assert.Equal("shell_in", shell.Step(Legs.Stand));
        shell.Step(Legs.Stand, seconds: 0.35);
        Assert.Equal(0.05, shell.Cover.Lets(180, out _));
        Assert.Equal("shell_out", shell.Step(Legs.Stand, down: false, seconds: 0.1));
        Assert.Equal(0.05, shell.Cover.Lets(0, out _));
        shell.Step(Legs.Stand, down: false, seconds: 0.2);
        Assert.Equal(1, shell.Cover.Lets(0, out _));
        Assert.True(shell.Cover.Halts);
        shell.Step(Legs.Stand, down: false, seconds: 0.6);
        Assert.False(shell.Cover.Halts);
        Assert.Equal("", shell.Step(Legs.Stand, down: false, seconds: 0.2));
        Assert.False(shell.Cover.Shuts);
        Assert.Equal("shell_water_in", shell.Step(Legs.Tread, swims: true));
        Assert.True(shell.Cover.Halts);
    }

    [Fact]
    public void TheCrocodileLiesDownCreepsAndIsHardToSee()
    {
        var low = new Held("croc", "lurk");
        Assert.Equal("", low.Step(Legs.Walk, speed: 2.5));
        Assert.Equal(0.75, low.Cover.Most);
        Assert.Equal("lie_walk", low.Step(Legs.Walk, speed: 0.9));
        Assert.Null(low.Cover.Hides);
        low.Step(Legs.Walk, speed: 0.75, seconds: 0.5);
        Assert.Equal(6, low.Cover.Hides);
        Assert.Equal("lie", low.Step(Legs.Stand));
        Assert.Equal("low_swim", low.Step(Legs.Swim, speed: 1.3, swims: true));
        Assert.Equal(1.3, low.Cover.Most);
        // It has no armour: a blow is a blow.
        Assert.Equal(1, low.Cover.Lets(0, out _));
        Assert.False(low.Cover.Halts || low.Cover.Shuts);
        Assert.Equal("", low.Step(Legs.Swim, down: false, swims: true));
        Assert.Null(low.Cover.Hides);
    }

    // ------------------------------------------------------------------------------------------------------ in a ride

    private sealed class Outing
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
        internal readonly SaddleCombatEngine Combat;
        internal readonly SaddleCoordinator Saddle;
        private ulong _step;

        internal Outing(string animal)
        {
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            Combat = new SaddleCombatEngine(World);
            Saddle = new SaddleCoordinator(World, Combat, null!);
            Saddle.Offer(new HorseBody(Body, Owner, default, Mounts.Find(animal)!.Coats[0].Key));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5);
        }

        internal uint Shows => World.Showing;

        /// <param name="holds">The mount key that is down, said again as the player's game does.</param>
        internal void Go(double seconds, float forward = 0, int holds = 0, PlayerInputButtons down = 0)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                if (holds > 0 && i % 12 == 0) Saddle.HoldsMove(Rider, holds);
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, new Vector2(0, forward), Vector3.UnitZ, down, 0, 0);
                World.Obey(Body, Dt);
                Saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
            }
        }

        /// <summary>An enemy so far ahead of it hits.</summary>
        internal int Hit(EntityId target, double ahead, int amount = 100)
        {
            var at = World.Places[Body];
            World.Places[Foe] = new(at.X, at.Y, at.Z + ahead);
            World.Enemies.Add(Foe);
            var hit = new SaddleHurtContext { Target = target, Attacker = Foe, Source = Foe, Amount = amount };
            Combat.ProcessHurt(ref hit);
            return hit.Canceled ? 0 : hit.Amount;
        }
    }

    [Fact]
    public void TheGuardTakesTheForceOutOfABlowFromTheFrontForBoth()
    {
        var game = new Outing("scorpion");
        Assert.Equal(100, game.Hit(Body, 3));
        game.Go(1, holds: 3);
        Assert.Equal(State("guard"), game.Shows);
        Assert.Equal(25, game.Hit(Body, 3));
        Assert.Equal(100, game.Hit(Body, -3));
        // The rider's goes to the animal, and only what gets through.
        game.World.Forwarded.Clear();
        Assert.Equal(0, game.Hit(Rider, 3));
        Assert.Equal(25, Assert.Single(game.World.Forwarded).Amount);
        game.Go(0.1, holds: 3);
        Assert.Equal(State("guard_hit"), game.Shows);
        game.Saddle.HoldsMove(Rider, 0);
        game.Go(0.1);
        Assert.Equal(100, game.Hit(Body, 3));
    }

    /// <summary>What a storm goes by: behind claws and in a shell it is on its guard. Whatever only lies flat isn't.</summary>
    [Theory]
    [InlineData("scorpion", 3, true)]
    [InlineData("turtle", 1, true)]
    [InlineData("croc", 0, false)]
    public void ItSaysWhenItIsOnItsGuard(string animal, int key, bool guards)
    {
        var game = new Outing(animal);
        var ride = game.Saddle.Rides.Single();
        Assert.False(ride.Guards);
        // The key it lies flat on.
        if (key == 0) key = Enumerable.Range(1, 4).First(k => { game.Go(1, holds: k); return ride.LiesLow is not null; });
        game.Go(1, holds: key);
        Assert.Equal((guards, !guards), (ride.Guards, ride.LiesLow is not null));
        game.Saddle.HoldsMove(Rider, 0);
        game.Go(1.5);
        Assert.False(ride.Guards);
    }

    [Fact]
    public void ItRunsOnBehindItsClawsAndItsRiderStaysInStep()
    {
        var game = new Outing("scorpion");
        game.Go(4, forward: 1);
        var poses = game.World.Views[^1];
        var before = poses.Through.Count;
        game.Go(1, forward: 1, holds: 3);
        Assert.Contains(game.Shows, new[] { State("guard_run"), State("guard_to_run"), State("guard_walk"), State("guard_to_walk") });
        // Their own clip of the gait goes on: nothing tells them to sit otherwise.
        Assert.Equal(before, poses.Through.Count);
        game.Saddle.HoldsMove(Rider, 0);
        game.Go(0.2, forward: 1);
        Assert.Contains(game.Shows, new[] { State("gallop_on"), State("walk_on") });
        Assert.Equal(before, poses.Through.Count);
    }

    [Fact]
    public void AKeyNobodyHearsOfAnyMoreIsLetGo()
    {
        var game = new Outing("scorpion");
        game.Go(1, holds: 3);
        game.Go(MountHoldWord.Lasts + 1);
        Assert.Equal(HorseClips.IdOf(Legs.Stand), game.Shows);
    }

    [Fact]
    public void TheTurtleDoesNotGoFromInsideItsShell()
    {
        var game = new Outing("turtle");
        game.Go(1, holds: 1);
        Assert.Equal(State("shell"), game.Shows);
        var at = game.World.Places[Body];
        game.Go(2, forward: 1, holds: 1);
        Assert.Equal(at.Z, game.World.Places[Body].Z, 2);
        Assert.Equal(5, game.Hit(Rider, -3) + game.World.Forwarded[^1].Amount);
        game.Saddle.HoldsMove(Rider, 0);
        game.Go(3, forward: 1);
        Assert.True(game.World.Places[Body].Z > at.Z + 0.5);
    }

    [Fact]
    public void AfloatTheTurtlesShellKeepsItAndItsRiderAsItDoesOnLand()
    {
        var game = new Outing("turtle");
        game.World.FloatsAt = Mounts.Find("turtle")!.Reins.FloatsFrom;
        game.World.Lake = _ => 2.5;
        game.Go(2);
        game.Go(1, holds: 1);
        Assert.Equal(State("shell_water"), game.Shows);
        Assert.Equal(5, game.Hit(Body, 3));
        game.World.Forwarded.Clear();
        Assert.Equal(0, game.Hit(Rider, -3));
        Assert.Equal(5, Assert.Single(game.World.Forwarded).Amount);
    }

    // --------------------------------------------------------------------------------------------- the player's screen

    [Fact]
    public void AHeldKeyIsSaidAgainAndAgainAndItsEndOnce()
    {
        var keys = new MountMoveModel();
        keys.Hears(new HorseHudMessage { Mode = HorseHudMode.Riding, Livery = Mounts.Find("scorpion")!.Coats[0].Key }, 0);
        Assert.Null(keys.Press(3, 10));
        Assert.NotNull(keys.Press(1, 10));
        Assert.Null(keys.Hold(_ => false, 20));
        // Only a move that is held takes notice of a key that is down.
        Assert.Null(keys.Hold(slot => slot == 1, 20));
        Assert.Equal(3, keys.Hold(slot => slot == 3, 30)!.Slot);
        Assert.Null(keys.Hold(slot => slot == 3, 30 + MountHoldWord.Every - 1));
        Assert.Equal(3, keys.Hold(slot => slot == 3, 30 + MountHoldWord.Every)!.Slot);
        Assert.Equal(0, keys.Hold(_ => false, 250)!.Slot);
        Assert.Null(keys.Hold(_ => false, 1000));
        Assert.True(MountHoldWord.Every * 3 < MountHoldWord.Lasts * 1000);
    }

    [Fact]
    public void WordsAboutAHeldKeyComeInOrder()
    {
        var pace = new MovePace();
        Assert.True(pace.Allows(Rider, new MountHoldWord(3, 7)));
        Assert.False(pace.Allows(Rider, new MountHoldWord(3, 7)));
        Assert.False(pace.Allows(Rider, new MountHoldWord(0, 6)));
        Assert.True(pace.Allows(Rider, new MountHoldWord(0, 8)));
        Assert.False(pace.Allows(Rider, new MountHoldWord(KeyMove.Slots + 1, 9)));
    }

    // ------------------------------------------------------------------------------------------------------ the files

    /// <summary>Each look is a state its graph has, and those that go on in a gait begin where the gait is; the ones that begin with it don't.</summary>
    [Fact]
    public void EveryLookIsInItsGraph()
    {
        var all = Mounts.All.SelectMany(mount => mount.KeyMoves.Where(move => move.Held is not null).Select(move => (mount.Key, move.Held))).ToArray();
        Assert.Equal(3, all.Length);
        foreach (var (animal, held) in all)
        {
            using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", animal + ".animations.json")));
            var graph = file.RootElement.GetProperty("animations").EnumerateObject().Single().Value;
            var states = graph.GetProperty("states");
            foreach (var (_, look) in held!.Looks) Assert.True(states.TryGetProperty(look.Clip, out _), $"{animal}: {look.Clip}");
            foreach (var legs in new[] { Legs.Walk, Legs.Gallop })
            {
                if (held.On(legs) is not { Begins: { } begins, Struck: { } struck, Out: { } goes } way) continue;
                Assert.False(states.GetProperty(begins.Clip).TryGetProperty("sync", out _));
                foreach (var name in new[] { way.Stays.Clip, struck.Clip, goes.Clip }) Assert.True(states.GetProperty(name).GetProperty("sync").GetBoolean(), name);
                var gait = graph.GetProperty(legs == Legs.Walk ? "walk" : "sprint").GetProperty("blend");
                foreach (var name in new[] { way.Stays.Clip, begins.Clip, struck.Clip, goes.Clip }) Assert.True(JsonElement.DeepEquals(gait, states.GetProperty(name).GetProperty("blend")), name);
            }
        }
    }
}
