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
    private static readonly EntityId Rider = new(16), Body = new(2048), Foe = new(3000), Dragon = new(3);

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

    [Fact]
    public void DroppingACoverStartsItsWaitOnceAndNeverAgainWhileComingOut()
    {
        var starts = 0;
        var shell = Move("turtle", "shell");
        var cover = new Covering(_ => true, _ => starts++);
        // Slowing down before entering: dropping clears the ask without starting a wait.
        cover.Step(new CoverStep(Dt, shell, true, Legs.Walk, false, 1.5, false));
        Assert.True(cover.Asked && cover.Halts);
        cover.Drop();
        Assert.Equal(0, starts);
        Assert.False(cover.Asked || cover.Halts);

        // Active cover: dropping ends cover and starts the wait once.
        for (var i = 0; i < 30; i++) cover.Step(new CoverStep(Dt, shell, true, Legs.Stand, false, 0, false));
        Assert.True(cover.Covers && cover.Guards);
        cover.Drop();
        Assert.Equal(1, starts);
        Assert.False(cover.Covers || cover.Guards || cover.Asked || cover.Shows != 0);
        cover.Drop();
        Assert.Equal(1, starts);

        // Already coming out (Part.Out): releasing started the wait, so dropping ends the clip without restarting it.
        for (var i = 0; i < 30; i++) cover.Step(new CoverStep(Dt, shell, true, Legs.Stand, false, 0, false));
        cover.Step(new CoverStep(Dt, null, true, Legs.Stand, false, 0, false));
        Assert.Equal(2, starts);
        Assert.True(cover.Halts && cover.Shuts && cover.Shows != 0);
        cover.Drop();
        Assert.Equal(2, starts);
        Assert.False(cover.Covers || cover.Halts || cover.Shuts || cover.Shows != 0);
    }

    // ------------------------------------------------------------------------------------------------------ in a ride

    private sealed class Outing
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
        internal readonly SaddleCombatEngine Combat;
        internal readonly SaddleCoordinator Saddle;
        internal readonly HorseWind? Wind;
        private ulong _step;

        internal Outing(string animal, bool withWind = false)
        {
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            Combat = new SaddleCombatEngine(World);
            Wind = withWind ? new HorseWind(Mounts.Find(animal)!.Gaits) : null;
            Saddle = new SaddleCoordinator(World, Combat, null!) { WindOf = _ => Wind };
            Saddle.Offer(new HorseBody(Body, Owner, default, Mounts.Find(animal)!.Coats[0].Key));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5);
        }

        internal uint Shows => World.Showing;

        /// <param name="holds">The mount key that is down, said again as the player's game does.</param>
        internal void Go(double seconds, float forward = 0, int holds = 0, PlayerInputButtons down = 0, float side = 0)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                if (holds > 0 && i % 12 == 0) Saddle.HoldsMove(Rider, holds);
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, new Vector2(side, forward), Vector3.UnitZ, down, 0, 0);
                World.Obey(Body, Dt);
                Saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
            }
        }

        /// <summary>An enemy so far ahead of it hits.</summary>
        internal int Hit(EntityId target, double ahead, int amount = 100, uint blow = 0)
        {
            var at = World.Places[Body];
            World.Places[Foe] = new(at.X, at.Y, at.Z + ahead);
            World.Enemies.Add(Foe);
            var hit = new SaddleHurtContext { Target = target, Attacker = Foe, Source = Foe, Amount = amount, Blow = blow };
            Combat.ProcessHurt(ref hit);
            return hit.Canceled ? 0 : hit.Amount;
        }

        /// <summary>A dragon so far ahead of it hits the mount directly.</summary>
        internal double DragonStruck(double ahead, double share = 0.45, Vector3 way = default, bool covers = true)
        {
            var at = World.Places[Body];
            World.Places[Dragon] = new(at.X, at.Y, at.Z + ahead);
            return Saddle.Struck(Body, Dragon, through => HuntHarm.OnMount(share, 1, through), way, covers);
        }

        /// <summary>A dragon's blow lands on the seated rider through the game's hurt event.</summary>
        internal int DragonHurt(double ahead, int amount = 100, uint blow = 0)
        {
            var at = World.Places[Body];
            World.Places[Dragon] = new(at.X, at.Y, at.Z + ahead);
            var hit = new SaddleHurtContext { Target = Rider, Attacker = Dragon, Source = Dragon, Amount = amount, Blow = blow };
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

    [Fact]
    public void GuardingOneBiteCostsStaminaOnce()
    {
        var game = new Outing("scorpion", withWind: true);
        game.Go(1, holds: 3);
        Assert.Equal(State("guard"), game.Shows);
        Assert.Equal(1, game.Wind!.Share, 6);

        // One bite repeated over five steps spends stamina once.
        for (var step = 0; step < 5; step++)
        {
            Assert.Equal(0, game.Hit(Rider, 3, amount: 13, blow: 7));
            game.Go(Dt, holds: 3);
        }
        Assert.Equal(0.96, game.Wind.Share, 6);
        Assert.Equal(3, Assert.Single(game.World.Forwarded).Amount);

        // One swing that hits both mount and rider spends stamina once.
        Assert.Equal(10, game.Hit(Body, 3, amount: 40, blow: 8));
        Assert.Equal(0, game.Hit(Rider, 3, amount: 40, blow: 8));
        Assert.Equal(0.92, game.Wind.Share, 6);

        // Another bite after a rest spends stamina again.
        game.Go(0.2, holds: 3);
        Assert.Equal(0, game.Hit(Rider, 3, amount: 13, blow: 7));
        Assert.Equal(0.88, game.Wind.Share, 6);
    }

    [Fact]
    public void GuardingOneDragonSlamCostsStaminaOnceAndProtectsBoth()
    {
        var game = new Outing("scorpion", withWind: true);
        game.Go(1, holds: 3);
        Assert.Equal(State("guard"), game.Shows);
        Assert.Equal(1, game.Wind!.Share, 6);

        // One slam reaches the mount directly, then unseats the rider before damage lands.
        var mountLoss = game.DragonStruck(3, share: 0.45, way: -Vector3.UnitZ);
        Assert.Equal(HuntHarm.OnMount(0.45, 1, 0.25), mountLoss, 6);
        Assert.Equal(new ThrownOff(0.25, false), game.Saddle.ThrowsOff(Rider, Dragon));
        Assert.Equal(0.96, game.Wind.Share, 6);
        Assert.Equal(0, game.Saddle.RideCount);

        // With just enough breath left for one guard, one slam must not exhaust the mount.
        var low = new Outing("scorpion", withWind: true);
        low.Go(1, holds: 3);
        low.Wind!.Spend(0.95, WindRules.Of(low.World.Rules));
        Assert.Equal(HuntHarm.OnMount(0.45, 1, 0.25), low.DragonStruck(3, share: 0.45, way: -Vector3.UnitZ), 6);
        Assert.Equal(new ThrownOff(0.25, false), low.Saddle.ThrowsOff(Rider, Dragon));
        Assert.Equal(0.01, low.Wind.Share, 6);
        Assert.False(low.Wind.Spent);
    }

    [Fact]
    public void GuardingOneSeatedDragonBlowCostsStaminaOnceAndKeepsRiderCovered()
    {
        var game = new Outing("scorpion", withWind: true);
        game.Go(1, holds: 3);

        // A non-throwing blow hits the mount via Struck, then the seated rider via ProcessHurt (and PastShield if blocked).
        Assert.Equal(HuntHarm.OnMount(0.2, 1, 0.25), game.DragonStruck(3, share: 0.2), 6);
        game.Go(Dt, holds: 3);
        Assert.Equal(25, game.DragonHurt(3, amount: 100));
        game.Go(Dt, holds: 3);
        Assert.Equal(6, game.DragonHurt(3, amount: 25));
        Assert.Equal(0.96, game.Wind!.Share, 6);

        // Another attacker in the same window still pays its own guard cost.
        Assert.Equal(0, game.Hit(Rider, 3, amount: 40, blow: 11));
        Assert.Equal(0.92, game.Wind.Share, 6);

        // A second dragon blow charges guard again.
        Assert.Equal(HuntHarm.OnMount(0.2, 1, 0.25), game.DragonStruck(3, share: 0.2), 6);
        game.Go(Dt, holds: 3);
        Assert.Equal(25, game.DragonHurt(3, amount: 100));
        Assert.Equal(0.88, game.Wind.Share, 6);

        // Dropping guard before the next dragon blow does not carry over stale protection.
        game.Saddle.HoldsMove(Rider, 0);
        game.Go(0.2);
        Assert.Equal(HuntHarm.OnMount(0.2, 1, 1), game.DragonStruck(3, share: 0.2), 6);
        Assert.Equal(new ThrownOff(1, false), game.Saddle.ThrowsOff(Rider, Dragon));
        Assert.Equal(0.88, game.Wind.Share, 6);

        // Spending the last 0.04 stamina on the mount still covers the rider's half of that same blow next step even after guard drops.
        var lastBreath = new Outing("scorpion", withWind: true);
        lastBreath.Go(1, holds: 3);
        lastBreath.Wind!.Spend(0.96, WindRules.Of(lastBreath.World.Rules));
        lastBreath.Go(Dt, holds: 3);
        Assert.True(lastBreath.Saddle.Rides.Single().Guards);
        Assert.Equal(HuntHarm.OnMount(0.2, 1, 0.25), lastBreath.DragonStruck(3, share: 0.2), 6);
        Assert.Equal(0, lastBreath.Wind.Share, 6);
        lastBreath.Go(Dt, holds: 3);
        Assert.False(lastBreath.Saddle.Rides.Single().Guards);
        Assert.Equal(25, lastBreath.DragonHurt(3, amount: 100));
    }

    [Fact]
    public void RefusedUnseatAndBurningGroundHandleDragonGuardOnce()
    {
        // If another mod refuses the unseat, the seated hit after HuntUnseats.Most still reuses the blow's guard.
        var refused = new Outing("scorpion", withWind: true);
        refused.Go(1, holds: 3);
        refused.World.EndAnswer = (RideStatus.Active, RideReason.None);
        Assert.Equal(HuntHarm.OnMount(0.45, 1, 0.25), refused.DragonStruck(3, share: 0.45, way: -Vector3.UnitZ), 6);
        Assert.Equal(new ThrownOff(0.25, false), refused.Saddle.ThrowsOff(Rider, Dragon));
        refused.Go(HuntUnseats.Most + Dt, holds: 3);
        Assert.Equal(25, refused.DragonHurt(3, amount: 100));
        Assert.Equal(0.96, refused.Wind!.Share, 6);

        // Burning ground (covers: false) does not guard the mount, so a real throwing blow still guards and pays once.
        var burn = new Outing("scorpion", withWind: true);
        burn.Go(1, holds: 3);
        Assert.Equal(HuntHarm.OnMount(0.1, 1, 1), burn.DragonStruck(3, share: 0.1, covers: false), 6);
        Assert.Equal(1, burn.Wind!.Share, 6);
        Assert.Equal(new ThrownOff(0.25, false), burn.Saddle.ThrowsOff(Rider, Dragon));
        Assert.Equal(0.96, burn.Wind.Share, 6);

        // Unseating after an already-landed hit (no attacker passed) does not charge guard again.
        var after = new Outing("scorpion", withWind: true);
        after.Go(1, holds: 3);
        Assert.Equal(HuntHarm.OnMount(0.45, 1, 0.25), after.DragonStruck(3, share: 0.45), 6);
        after.Go(Dt, holds: 3);
        Assert.Equal(25, after.DragonHurt(3, amount: 100));
        after.Go(0.2, holds: 3);
        Assert.Equal(new ThrownOff(1, false), after.Saddle.ThrowsOff(Rider));
        Assert.Equal(0.96, after.Wind!.Share, 6);
        Assert.Equal(0, after.Saddle.RideCount);

        // Once the direct-blow guard window expires, a later standalone hit pays guard fresh.
        var expires = new Outing("scorpion", withWind: true);
        expires.Go(1, holds: 3);
        Assert.Equal(HuntHarm.OnMount(0.2, 1, 0.25), expires.DragonStruck(3, share: 0.2), 6);
        expires.Go(0.2, holds: 3);
        Assert.Equal(25, expires.DragonHurt(3, amount: 100));
        Assert.Equal(0.92, expires.Wind!.Share, 6);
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

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void BackingUpTheTurtleStopsAndEntersItsShell(float forward)
    {
        var game = new Outing("turtle");
        game.Go(1.5, forward: -1);
        var z = game.World.Places[Body].Z;
        Assert.True(z < -0.5, $"backed to {z:0.00} m");
        game.Go(1.5, forward: forward, holds: 1);
        Assert.Equal(State("shell"), game.Shows);
        var stopped = game.World.Places[Body].Z;
        Assert.True(stopped > z - 0.5, $"backed {z - stopped:0.00} m more after holding shell");
        game.Go(0.5, forward: forward, holds: 1);
        Assert.Equal(stopped, game.World.Places[Body].Z, 3);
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

    [Fact]
    public void AfloatTheCrocodileKeepsItsLowPaceAndSlowsDownFromASprint()
    {
        var game = new Outing("croc");
        var ride = game.Saddle.Rides.Single();
        var slot = Move("croc", "lurk").Slot;
        game.World.FloatsAt = Mounts.Find("croc")!.Reins.FloatsFrom;
        game.World.Lake = _ => 2.5;
        game.Go(1);
        game.Go(1, holds: slot);
        Assert.Equal(State("low"), game.Shows);
        Assert.Equal(6, ride.LiesLow);

        // Sprinting forward while already lying low keeps the move's swim pace.
        var from = game.World.Driven.Count;
        game.Go(3, forward: 1, holds: slot, down: PlayerInputButtons.Sprint);
        Assert.All(game.World.Driven.Skip(from), order => Assert.True(order.Speed <= 1.3 + 0.05, $"{order.Speed:0.00} m/s"));
        Assert.Equal(1.3, game.World.Driven[^1].Speed, 0.05);
        Assert.Equal(State("low_swim"), game.Shows);
        Assert.Equal(6, ride.LiesLow);

        // Starting the move from a full swim sprint slows it down instead of waiting forever.
        game.Saddle.HoldsMove(Rider, 0);
        game.Go(4, forward: 1, down: PlayerInputButtons.Sprint);
        Assert.True(game.World.Driven[^1].Speed > 12, $"only reached {game.World.Driven[^1].Speed:0.00} m/s");
        Assert.Equal(State("swim_fast"), game.Shows);
        Assert.Null(ride.LiesLow);

        game.Go(6, forward: 1, holds: slot, down: PlayerInputButtons.Sprint);
        Assert.Equal(1.3, game.World.Driven[^1].Speed, 0.05);
        Assert.Equal(State("low_swim"), game.Shows);
        Assert.Equal(6, ride.LiesLow);
    }

    [Fact]
    public void AfloatTheTurtleSlowsFromASprintIntoItsShell()
    {
        var game = new Outing("turtle");
        var ride = game.Saddle.Rides.Single();
        game.World.FloatsAt = Mounts.Find("turtle")!.Reins.FloatsFrom;
        game.World.Lake = _ => 2.5;
        game.Go(4, forward: 1, down: PlayerInputButtons.Sprint);
        Assert.True(game.World.Driven[^1].Speed > 11, $"only reached {game.World.Driven[^1].Speed:0.00} m/s");
        Assert.Equal(State("swim_fast"), game.Shows);

        game.Go(4, forward: 1, holds: 1, down: PlayerInputButtons.Sprint);
        Assert.Equal(0, game.World.Driven[^1].Speed, 0.05);
        Assert.Equal(State("shell_water"), game.Shows);
        Assert.True(ride.Guards);
    }

    [Fact]
    public void SteppingAsideOnLandTheCrocodileKeepsItsLowPace()
    {
        var game = new Outing("croc");
        var ride = game.Saddle.Rides.Single();
        var slot = Move("croc", "lurk").Slot;
        game.World.Stance = RiderStance.Guards;
        game.Go(1, holds: slot);
        Assert.Equal(6, ride.LiesLow);

        var from = game.World.Driven.Count;
        game.Go(2, side: 1, holds: slot);
        Assert.All(game.World.Driven.Skip(from), order => Assert.True(order.Speed <= 0.75 + 0.05, $"{order.Speed:0.00} m/s"));
        Assert.Equal(0.75, game.World.Driven[^1].Speed, 0.05);
        Assert.Equal(State("lie_walk"), game.Shows);
        Assert.Equal(6, ride.LiesLow);

        game.Saddle.HoldsMove(Rider, 0);
        game.Go(1.5, side: 1);
        Assert.True(game.World.Driven[^1].Speed > 1.5, $"only reached {game.World.Driven[^1].Speed:0.00} m/s");
        Assert.Null(ride.LiesLow);

        game.Go(2, side: 1, holds: slot);
        Assert.Equal(0.75, game.World.Driven[^1].Speed, 0.05);
        Assert.Equal(State("lie_walk"), game.Shows);
        Assert.Equal(6, ride.LiesLow);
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
