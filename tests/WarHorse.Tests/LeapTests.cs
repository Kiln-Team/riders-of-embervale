// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The great leap: Jump held and let go, on an animal whose file has one.</summary>
public sealed class LeapTests : IDisposable
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048);

    private readonly IDisposable _lives = Leaper.Lives();
    private readonly Moments _moments = new();

    public void Dispose()
    {
        _moments.Dispose();
        _lives.Dispose();
    }

    internal sealed class Outing
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
        internal readonly SaddleCoordinator Saddle;
        private ulong _step;
        private PlayerInputButtons _down;
        /// <summary>Seconds from one step of the server to the next.</summary>
        internal double Every = Dt;
        /// <summary>The highest its body has been since this was last set.</summary>
        internal double Top;

        internal Outing(string coat = Leaper.Coat, HorseWind? wind = null)
        {
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = _ => wind };
            Saddle.Offer(new HorseBody(Body, Owner, default, coat));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5);
        }

        internal WorldPosition At => World.Places[Body];
        internal double Speed => World.Driven[^1].Speed;
        internal bool InAir => World.InAir(Body) == true;

        internal void Go(double seconds, float forward = 0, bool jump = false, bool sprint = false, bool sneak = false)
        {
            for (var i = 0; i < Math.Max(1, (int)Math.Round(seconds / Every)); i++)
            {
                var down = (jump ? PlayerInputButtons.Jump : 0) | (sprint ? PlayerInputButtons.Sprint : 0) | (sneak ? PlayerInputButtons.Sneak : 0);
                var (pressed, released) = (down & ~_down, _down & ~down);
                _down = down;
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step,
                    new Vector2(0, forward), Vector3.UnitZ, down, pressed, released);
                World.Obey(Body, SaddleTick.Moved(Every));
                Saddle.Tick(new SaddleTick(_step, Every));
                World.StepMoves();
                Top = Math.Max(Top, At.Y);
            }
        }

        /// <summary>Holds Jump so long, lets go, and goes on until it is down. How high it got above where it began.</summary>
        internal double Leap(double hold, float forward = 0, bool sprint = false)
        {
            var from = At.Y;
            Top = from;
            Go(hold, forward, jump: true, sprint: sprint);
            Go(Math.Max(0.2, 3 * Every), forward, sprint: sprint);
            for (var i = 0; i < 600 && InAir; i++) Go(Dt, forward, sprint: sprint);
            return Top - from;
        }
    }

    // ------------------------------------------------------------------------------------------------------------- how high

    [Fact]
    public void ATapIsTheJumpEveryHorseHas()
    {
        Assert.Equal(new Outing("bay").Leap(Dt, 1), new Outing().Leap(Dt, 1), 1);
    }

    [Theory]
    [InlineData(0.7, 6)]
    [InlineData(1.2, 10)]
    [InlineData(3, 10)]
    public void TheLongerJumpIsHeldTheHigherItLeaps(double hold, double metres) => Assert.InRange(new Outing().Leap(hold + Dt), metres - 0.5, metres + 0.6);

    /// <summary>The game moves a body for 0.05 s of a step at most: by the clock the leap of a server at ten steps a second was half as high.</summary>
    [Theory]
    [InlineData(20), InlineData(15), InlineData(10), InlineData(5)]
    public void ASlowServersLeapIsAsHigh(int stepsASecond) => Assert.InRange(new Outing { Every = 1.0 / stepsASecond }.Leap(1.4), 8.8, 10.9);

    [Fact]
    public void AHorseHeldDownJumpsAsItAlwaysDid()
    {
        var horse = new Outing("bay");
        Assert.InRange(horse.Leap(1.5), 1.5, 2.5);
        Assert.Empty(horse.World.States);
    }

    [Fact]
    public void FromAStandAWholeLeapCarriesItFarForward()
    {
        var leaper = new Outing();
        leaper.Leap(1.3);
        Assert.InRange(leaper.At.Z, 12, 24);
        Assert.Equal(0, leaper.At.Y, 3);
    }

    [Fact]
    public void AtAGallopItGathersSlowerAndStillLeapsFast()
    {
        var leaper = new Outing();
        leaper.Go(3, 1, sprint: true);
        var gallop = leaper.Speed;
        leaper.Go(1.3, 1, jump: true, sprint: true);
        Assert.False(leaper.InAir);
        Assert.InRange(leaper.Speed, 5, gallop - 1);
        var from = leaper.At;
        leaper.Top = 0;
        leaper.Go(0.2, 1, sprint: true);
        Assert.True(leaper.InAir);
        Assert.True(leaper.Speed >= 8.9, $"{leaper.Speed:0.0} m/s");
        for (var i = 0; i < 600 && leaper.InAir; i++) leaper.Go(Dt, 1, sprint: true);
        Assert.InRange(leaper.Top, 9.5, 10.7);
        Assert.True(leaper.At.Z - from.Z > 14, $"{leaper.At.Z - from.Z:0.0} m");
        leaper.Go(2, 1, sprint: true);
        Assert.Equal(gallop, leaper.Speed, 1);
    }

    // ------------------------------------------------------------------------------------------------------------- not always

    [Fact]
    public void ItWaitsBeforeItCanLeapAgain()
    {
        var leaper = new Outing();
        Assert.True(leaper.Leap(1.3) > 9);
        // Too soon: Jump is the plain jump.
        Assert.InRange(leaper.Leap(1.3), 1.5, 2.5);
        leaper.Go(2.5);
        Assert.True(leaper.Leap(1.3) > 9);
    }

    [Fact]
    public void ALeapTakesBreathAndWithLittleLeftItIsLower()
    {
        var wind = new HorseWind(Mounts.Find(Leaper.Key)!.Gaits);
        var leaper = new Outing(wind: wind);
        var rules = WindRules.Of(leaper.World.Rules);
        Assert.True(leaper.Leap(1.3) > 9);
        Assert.InRange(wind.Share, 0.7, 0.85);

        leaper.Go(2.5);
        wind.Spend(wind.Share - 0.15, rules);
        Assert.InRange(leaper.Leap(1.3), 5.5, 7.5);

        leaper.Go(2.5);
        wind.Spend(wind.Share - 0.03, rules);
        Assert.InRange(leaper.Leap(1.3), 1.5, 2.5);
    }

    // ------------------------------------------------------------------------------------------------------------- the world

    [Fact]
    public void UnderARoofItDoesNotHangThere()
    {
        var leaper = new Outing();
        leaper.World.Ceiling = _ => 3;
        leaper.Go(1.3, jump: true);
        var air = 0;
        for (var i = 0; i < 120; i++)
        {
            leaper.Go(Dt);
            if (leaper.InAir) air++;
        }
        Assert.InRange(leaper.Top, 2.5, 3);
        Assert.InRange(air * Dt, 0.3, 1);
    }

    [Fact]
    public void ItLeapsUpOntoALedge()
    {
        var leaper = new Outing();
        leaper.World.Floor = at => at.Z >= 8 ? 6 : 0;
        leaper.Leap(1.3);
        Assert.Equal(6, leaper.At.Y, 3);
        Assert.True(leaper.At.Z > 8);
        Assert.Equal("Landed", _moments.Names.Last(name => name is "Jumped" or "Landed"));
    }

    [Fact]
    public void OffACliffOfSixtyMetresNothingHurtsItOrItsRider()
    {
        var leaper = new Outing();
        leaper.World.Floor = at => at.Z > 3 ? -60 : 0;
        for (var i = 0; i < 1800 && leaper.At.Y > -60; i++) leaper.Go(Dt, 0.3f);
        Assert.Equal(-60, leaper.At.Y, 3);
        leaper.Go(0.2);
        Assert.True(leaper.World.Falls!(Body, 60));
        Assert.True(leaper.World.Falls!(Rider, 60));
        Assert.Contains(Leaper.Numbers.LandsHard!.State, leaper.World.States);
        Assert.Equal(1, leaper.Saddle.RideCount);
    }

    [Fact]
    public void AFallFromHigherThanItsFileSaysStillHurts()
    {
        using var lives = Leaper.Lives(Leaper.Leaps.Replace("\"any\"", "20"));
        var leaper = new Outing();
        Assert.True(leaper.World.Falls!(Body, 20));
        Assert.False(leaper.World.Falls!(Body, 21));
    }

    [Fact]
    public void AHorsesFallIsAsItWas() => Assert.Null(new Outing("bay").World.Falls);

    // ------------------------------------------------------------------------------------------------------------- getting off

    [Fact]
    public void WhoWantsOffInTheMiddleOfALeapGetsOffOnceItIsDown()
    {
        var leaper = new Outing();
        leaper.Go(1.3, jump: true);
        leaper.Go(0.4);
        Assert.True(leaper.InAir);
        leaper.Go(Dt, sneak: true);
        leaper.Go(0.5);
        Assert.Equal(1, leaper.Saddle.RideCount);
        leaper.Go(3);
        Assert.Equal(0, leaper.Saddle.RideCount);
    }

    [Fact]
    public void ARideThatIsEndedInTheMiddleOfALeapCostsItsRiderNothing()
    {
        var leaper = new Outing();
        leaper.Go(1.3, jump: true);
        leaper.Go(0.4);
        leaper.Saddle.Dismount(Rider);
        leaper.Go(0.2);
        Assert.Equal(0, leaper.Saddle.RideCount);
        Assert.True(leaper.World.Falls!(Rider, 9));
        // That one fall, not the next.
        Assert.False(leaper.World.Falls!(Rider, 9));
    }

    // ------------------------------------------------------------------------------------------------------------- what is seen

    [Fact]
    public void ItShowsItsLooksInTurn()
    {
        var leaper = new Outing();
        var looks = Leaper.Numbers;
        // Low enough for a soft landing, and hardly faster than a walk.
        leaper.Leap(0.2 + 2 * Dt);
        leaper.Go(1);
        Assert.Equal([looks.Gathers!.State, looks.Springs!.State, looks.Flies!.State, looks.LandsSoft!.State], leaper.World.States);

        // Farther, and it lands in its stride: that isn't worth stopping its legs for.
        leaper.World.States.Clear();
        leaper.Go(2);
        leaper.Leap(0.45);
        leaper.Go(Dt);
        Assert.Equal([looks.Gathers!.State, looks.Springs!.State, looks.Flies!.State], leaper.World.States);
        Assert.Equal(Legs.LandRunning, leaper.World.Shows[^1]);

        leaper.World.States.Clear();
        leaper.Go(2);
        leaper.Leap(1.3);
        Assert.Equal(looks.LandsHard!.State, leaper.World.States[^1]);
    }

    [Fact]
    public void ALookThatIsLeftOutShowsWhatIsThereAlready()
    {
        using var lives = Leaper.Lives(Leaper.Leaps.Replace("\"gather\",", "false,").Replace("\"spring\"", "false").Replace("\"fly\"", "false").Replace("\"soft\"", "false").Replace("\"hard\"", "false"));
        var leaper = new Outing();
        Assert.True(leaper.Leap(1.3) > 9);
        Assert.Empty(leaper.World.States);
        Assert.Contains(Legs.Leap, leaper.World.Shows);
    }

    // ------------------------------------------------------------------------------------------------- how it comes to a stand, or doesn't

    /// <summary>Up to the step in which it is down again after a whole leap.</summary>
    private static Outing Down(float forward = 0, bool sprint = false, double run = 0, double hold = 1.3)
    {
        var leaper = new Outing();
        leaper.Go(run, forward, sprint: sprint);
        leaper.Leap(hold, forward, sprint);
        Assert.False(leaper.InAir);
        return leaper;
    }

    /// <summary>After a landing the dust fell apart and the animal slid along the ground.</summary>
    [Fact]
    public void WithNobodyAskingItOnItBrakesJustAsItsClipWasMade()
    {
        using var lives = Leaper.Lives(Leaper.Lands);
        var (leaper, brakes) = (Down(), Leaper.Numbers.Brakes!);
        leaper.Go(Dt);
        var came = leaper.World.Brakes!.Value;
        Assert.InRange(came, 8.9, 9.1);
        Assert.Equal(brakes.Look.State, leaper.World.States[^1]);
        // Down for one step: what it goes from here is what is left of its clip's way.
        var from = leaper.At.Z;
        for (var t = Dt; t < 1.35; t += Dt)
        {
            leaper.Go(Dt);
            if (t is > 0.15 and < 0.65) Assert.InRange(leaper.Speed, came * (0.7 - t) / 0.6 - 0.4, came * (0.7 - t) / 0.6 + 0.4);
            if (t > 0.75) Assert.Equal(0, leaper.Speed);
            Assert.Equal(brakes.Look.State, leaper.World.States[^1]);
        }
        Assert.InRange(leaper.At.Z - from, came * 0.4 - 0.4, came * 0.4 + 0.1);
        // The number stays while its look goes over into the next.
        leaper.Go(1);
        Assert.Equal(came, leaper.World.Brakes!.Value);
        Assert.Equal(0, leaper.Speed);
        Assert.Equal(Legs.Stand, leaper.World.Shows[^1]);
    }

    [Fact]
    public void FromThenOnItGoesWhenItsRiderAsksAndNotBefore()
    {
        using var lives = Leaper.Lives(Leaper.Lands);
        var leaper = Down();
        leaper.Go(0.3);
        // Too early: it is still braking.
        leaper.Go(0.35, 1);
        Assert.InRange(leaper.Speed, 0, 1.5);
        leaper.Go(0.25, 1);
        Assert.InRange(leaper.Speed, 0.3, 3);
        Assert.True(leaper.World.Shows[^1] is Legs.Walk or Legs.Trot, $"{leaper.World.Shows[^1]}");
        leaper.Go(3, 1);
        Assert.InRange(leaper.Speed, 7, 8);
    }

    [Theory]
    [InlineData(false, 0), InlineData(true, 3)]
    public void ItRunsOnWithoutLosingPaceWhenItsRiderDoes(bool sprint, double run)
    {
        using var lives = Leaper.Lives(Leaper.Lands);
        var leaper = Down(1, sprint, run);
        var (came, looks) = (leaper.Speed, Leaper.Numbers);
        leaper.Go(Dt, 1, sprint: sprint);
        Assert.Equal(looks.LandsRunning!.State, leaper.World.States[^1]);
        for (var i = 0; i < 90; i++)
        {
            leaper.Go(Dt, 1, sprint: sprint);
            Assert.True(leaper.Speed > Math.Min(came, 7.4) - 0.1, $"{leaper.Speed:0.0} m/s, and it came with {came:0.0}");
        }
        Assert.DoesNotContain(looks.LandsHard!.State, leaper.World.States);
        Assert.DoesNotContain(looks.Brakes!.Look.State, leaper.World.States);
        // The landing lasts as long as that of a jump, and then it is in its gait.
        Assert.Contains(leaper.World.Shows[^1], new[] { Legs.Canter, Legs.Gallop });
        Assert.Equal(HorseClips.IdOf(leaper.World.Shows[^1]), leaper.World.Showing);
    }

    /// <summary>Faster than its clips can brake, it runs on whatever its rider holds.</summary>
    [Fact]
    public void FasterThanItCouldBrakeItRunsOut()
    {
        using var lives = Leaper.Lives(Leaper.Lands.Replace("\"speeds\": [4, 10]", "\"speeds\": [4, 8]"));
        var leaper = Down();
        leaper.Go(2 * Dt);
        Assert.Equal(Leaper.Numbers.LandsRunning!.State, leaper.World.States[^1]);
        Assert.InRange(leaper.Speed, 8, 9.1);
        leaper.Go(6);
        Assert.Equal(0, leaper.Speed);
    }

    /// <summary>Down a cliff at a walk: it lands hard on the spot, stands at once and goes on when it can.</summary>
    [Fact]
    public void SlowItStandsWhereItLands()
    {
        using var lives = Leaper.Lives(Leaper.Lands);
        var leaper = new Outing();
        leaper.World.Floor = at => at.Z > 1 ? -12 : 0;
        for (var i = 0; i < 1800 && leaper.At.Y > -12; i++) leaper.Go(Dt, 0.3f);
        Assert.Equal(-12, leaper.At.Y, 3);
        leaper.Go(0.15, 0.3f);
        Assert.Equal(Leaper.Numbers.LandsHard!.State, leaper.World.States[^1]);
        var stands = leaper.At.Z;
        leaper.Go(0.4, 0.3f);
        Assert.Equal(stands, leaper.At.Z, 2);
        leaper.Go(0.5, 0.3f);
        Assert.True(leaper.At.Z > stands + 0.2);
    }

    /// <summary>What an animal's file doesn't say it doesn't do: without landings of its own it is as it was.</summary>
    [Fact]
    public void WithoutThoseLandingsItsFileSaysNothingOfThem()
    {
        Assert.Equal((null, null, null), (Leaper.Numbers.GoesOn, Leaper.Numbers.Brakes, Leaper.Numbers.LandsRunning));
        var leaper = Down();
        leaper.Go(2 * Dt);
        Assert.Null(leaper.World.Brakes);
        Assert.Equal(Leaper.Numbers.LandsHard!.State, leaper.World.States[^1]);
        // With the key held there is the horse's landing in the stride.
        leaper = Down(1);
        leaper.Go(2 * Dt, 1);
        Assert.Equal(Legs.LandRunning, leaper.World.Shows[^1]);
        Assert.DoesNotContain(Leaper.Numbers.LandsHard!.State, leaper.World.States);
    }

    [Theory]
    [InlineData("\"lands_running\": \"run\"", "\"lands_running\": \"hard\"", "it takes the place of land_run, and that lasts 0.667 s")]
    [InlineData("\"brake_fast\"]", "\"hard\"]", "leaper.parts.leaps.lands.brakes.clips are mixed, and they aren't of the same length")]
    [InlineData("\"brake_fast\"]", "\"brake_most\"]", "leaper.parts.leaps.lands.brakes.clips has brake_most, and made.seconds has no such clip")]
    [InlineData("[0.1, 0.7]", "[0.7, 0.1]", "leaper.parts.leaps.lands.brakes.stops has to be two moments")]
    [InlineData("[0.1, 0.7]", "[0.1, 1.7]", "leaper.parts.leaps.lands.brakes.stops ends after the clips do")]
    [InlineData("\"from\": 3", "\"from\": 30", "leaper.parts.leaps.lands.brakes.from has to be above 0")]
    [InlineData("\"goes_on\": 0.6, ", "", "leaper.parts.leaps.lands.goes_on is missing")]
    public void AMistakeInItsLandingsIsRefusedWithThePlaceNamed(string was, string becomes, string says)
    {
        Assert.Contains(was, Leaper.Lands);
        Assert.Contains(says, WhyNot(Leaper.Text(Leaper.Lands.Replace(was, becomes))));
    }

    // ------------------------------------------------------------------------------------------------------------- out of its stride

    private static uint Id(string state) => PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", state));

    /// <summary>The fox blends its running with the gathering for its leap and with the pounce.</summary>
    [Fact]
    public void AtAGallopItGathersInItsStrideAndStaysInItsGait()
    {
        using var lives = Leaper.Lives(Leaper.Running);
        var leaper = new Outing();
        leaper.Go(3, 1, sprint: true);
        var gallop = leaper.Speed;
        leaper.World.States.Clear();
        leaper.Go(1.3, 1, jump: true, sprint: true);
        // The same gait all along, only lower, and in step: it began in the middle of it.
        Assert.Equal([Id("low_gallop")], leaper.World.States);
        Assert.Equal(Legs.Gallop, leaper.World.Shows[^1]);
        Assert.InRange(leaper.Speed, gallop * 0.78, gallop * 0.82);
    }

    /// <summary>The fox: its gaits lie in one state, and there they are gathered as well. Nothing begins anew in all of it until it springs; the number says low as long as that gait is on its way out.</summary>
    [Fact]
    public void WhereItsGaitsLieInOneStateItGathersByANumber()
    {
        using var lives = Mounts.With(Leaper.Key, Leaper.InStep());
        Assert.True(Leaper.Numbers.Running!.ByNumber);
        var leaper = new Outing();
        leaper.Go(3, 1, sprint: true);
        Assert.Equal((Goes.StateId, 90.0, 0.0), (leaper.World.Showing, leaper.World.Goes, leaper.World.Brakes));
        var gallop = leaper.Speed;
        leaper.World.States.Clear();
        leaper.Go(0.1, 1, jump: true, sprint: true);
        Assert.Equal((90.0, 0.0), (leaper.World.Goes, leaper.World.Brakes));
        leaper.Go(1.2, 1, jump: true, sprint: true);
        Assert.Equal((90.0, RunningLeap.Low), (leaper.World.Goes, leaper.World.Brakes));
        Assert.Equal([Goes.StateId], leaper.World.States);
        Assert.InRange(leaper.Speed, gallop * 0.78, gallop * 0.82);
        for (var i = 0; i < 60 && !leaper.InAir; i++)
        {
            leaper.Go(Dt, 1, sprint: true);
            Assert.Equal((90.0, RunningLeap.Low), (leaper.World.Goes, leaper.World.Brakes));
        }
        leaper.Go(0.1, 1, sprint: true);
        Assert.Contains(leaper.World.States[^1], new[] { Id("spring_1"), Id("spring_2"), Id("spring") });
        for (var i = 0; i < 600 && leaper.InAir; i++) leaper.Go(Dt, 1, sprint: true);
        leaper.Go(2, 1, sprint: true);
        Assert.Equal((Goes.StateId, 90.0, 0.0), (leaper.World.Showing, leaper.World.Goes, leaper.World.Brakes));
        // Standing it has a look of its own for that, as any other.
        var stands = new Outing();
        stands.Go(1, 0, jump: true);
        Assert.Equal(Id("gather"), stands.World.Showing);
    }

    [Fact]
    public void WithoutLooksItsGaitsHaveToLieInOneState() => Assert.Contains("leaper.parts.leaps.running.looks are missing", WhyNot(Leaper.InStep(step: false)));

    /// <summary>Whenever the key is let go: the spring whose moment comes first, a moment of its last feet on the ground, and off, no slower than it ran.</summary>
    [Fact]
    public void ItSpringsOutOfItsStrideWheneverTheKeyIsLetGo()
    {
        using var lives = Leaper.Lives(Leaper.Running);
        var (used, most) = (new HashSet<uint>(), 0.0);
        for (var later = 0; later < 36; later++)
        {
            var leaper = new Outing();
            leaper.Go(3 + later * Dt, 1, sprint: true);
            leaper.Go(1.3, 1, jump: true, sprint: true);
            var pace = leaper.Speed;
            leaper.World.States.Clear();
            var waits = 0;
            for (; !leaper.InAir; waits++)
            {
                Assert.True(waits * Dt < 0.5, $"{later}: still on the ground");
                leaper.Go(Dt, 1, sprint: true);
                Assert.True(leaper.Speed > pace - 0.1);
            }
            most = Math.Max(most, waits * Dt);
            leaper.Go(0.1, 1, sprint: true);
            var spring = leaper.World.States[^1];
            // The standing one is there for when neither is near; it goes off at once.
            if (spring == Id("spring")) Assert.True(waits <= 2);
            else Assert.Contains(spring, new[] { Id("spring_1"), Id("spring_2") });
            used.Add(spring);
            leaper.Go(0.8, 1, sprint: true);
            Assert.Equal(Id("fly"), leaper.World.States[^1]);
            for (var i = 0; i < 600 && leaper.InAir; i++) leaper.Go(Dt, 1, sprint: true);
            Assert.InRange(leaper.Top, 9, 10.7);
        }
        Assert.Contains(Id("spring_1"), used);
        Assert.Contains(Id("spring_2"), used);
        Assert.InRange(most, 0.1, RunningLeap.Waits + 0.2 + 3 * Dt);
    }

    [Fact]
    public void AnotherPressWhileItSpringsIsNoJumpOfItsOwn()
    {
        using var lives = Leaper.Lives(Leaper.Running);
        for (var later = 0; later < 36; later++)
        {
            var leaper = new Outing();
            leaper.Go(3 + later * Dt, 1, sprint: true);
            leaper.Go(1.3, 1, jump: true, sprint: true);
            leaper.Go(Dt, 1, sprint: true);
            leaper.Go(2 * Dt, 1, sprint: true, jump: true);
            for (var i = 0; i < 60 && !leaper.InAir; i++) leaper.Go(Dt, 1, sprint: true);
            for (var i = 0; i < 600 && leaper.InAir; i++) leaper.Go(Dt, 1, sprint: true);
            Assert.InRange(leaper.Top, 9, 10.7);
        }
    }

    [Theory]
    [InlineData("Gallop", 0.4, 0, 0.06), InlineData("Gallop", 0.55, 0, 0), InlineData("Gallop", 0.7, 1, 0.15), InlineData("Gallop", 0.97, 1, 0), InlineData("Canter", 0.1, -1, 0)]
    [InlineData("Trot", 0.5, -1, 0), InlineData("Standing", 0, -1, 0)]
    public void ItTakesTheSpringThatIsOffFirst(string gait, double share, int spring, double comesIn)
    {
        using var lives = Leaper.Lives(Leaper.Running);
        var running = Leaper.Numbers.Running!;
        var next = running.Next(Enum.Parse<HorseGait>(gait), share, 0.6);
        Assert.Equal(spring, next is { } there ? running.Springs.ToList().IndexOf(there.Spring) : -1);
        Assert.Equal(comesIn, next?.In ?? 0, 3);
    }

    /// <summary>On top of a gait it goes on in step; with one that begins it begins; and the gait goes on in step after it.</summary>
    [Fact]
    public void WhatLiesOverAGaitKeepsTheStride()
    {
        using var lives = Leaper.Lives(Leaper.Running);
        var looks = new StrideLooks(Leaper.Numbers.Running!.On);
        List<string?> seen = [];
        void Goes(bool does, Legs legs, bool anew = false) => seen.Add(looks.Step(does, legs, anew)?.Clip);
        Goes(false, Legs.Gallop, true);
        Goes(true, Legs.Gallop);
        Goes(true, Legs.Gallop);
        Goes(true, Legs.Canter, true);
        Goes(true, Legs.CanterOff, true);
        Goes(true, Legs.CanterOff);
        Goes(false, Legs.CanterOff);
        Goes(false, Legs.CanterOff);
        Goes(false, Legs.Trot, true);
        Goes(true, Legs.Trot);
        Goes(true, Legs.Walk, true);
        Goes(true, Legs.Trot, true);
        Goes(false, Legs.Stand, true);
        Assert.Equal([null, "low_gallop", "low_gallop", "low_to_canter", "low_canter", "low_canter", "canter_on", "canter_on", null, "low_trot", null, "low_to_trot", null], seen);
    }

    /// <summary>Its rider sits on as in the gait until its last foot is off the ground and rises with it then, or just so much sooner as its file says.</summary>
    [Theory]
    [InlineData(0), InlineData(0.08)]
    public void ItsRiderRisesWithItAndNotBefore(double sooner)
    {
        using var lives = Leaper.Lives(sooner == 0 ? Leaper.Running : Leaper.Running.Replace("\"running\": {", "\"running\": {\"rider_sooner\": 0.08, "),
            rider: """{"clips": "leaper", "short": "6", "own": ["gather", "spring", "fly"], "through": {"spring_1": "spring", "spring_2": "spring"}}""");
        Assert.Equal(sooner, Leaper.Numbers.Running!.RiderSooner);
        var most = 0.0;
        for (var later = 0; later < 36; later += 5)
        {
            var leaper = new Outing();
            leaper.Go(3 + later * Dt, 1, sprint: true);
            leaper.Go(1.3, 1, jump: true, sprint: true);
            Assert.DoesNotContain("saddle_gather", leaper.World.Views[^1].Through);
            var rises = 0;
            for (var i = 0; i < 60 && !leaper.InAir; i++)
            {
                if (leaper.World.Views[^1].Through.Contains("saddle_spring")) rises++;
                leaper.Go(Dt, 1, sprint: true);
            }
            most = Math.Max(most, rises * Dt);
            leaper.Go(0.1, 1, sprint: true);
            Assert.Equal("saddle_spring", leaper.World.Views[^1].Through[^1]);
        }
        // Sooner than its last foot is off by its clip. The body leaves the ground within a step or two of that.
        Assert.InRange(most, sooner == 0 ? 0 : sooner - 2.5 * Dt, sooner == 0 ? 0 : sooner + 1.5 * Dt);
    }

    [Theory]
    [InlineData("\"spring_2\"]", "\"spring_9\"]", "leaper.parts.leaps.running.springs has spring_9, and made.springs has no such clip")]
    [InlineData(", \"out\": \"trot_on\"", "", "leaper.parts.leaps.running.looks.trot has no \"out\"")]
    [InlineData("{\"trot\":", "{\"hover\":", "leaper.parts.leaps.running.looks.hover is nothing that legs do")]
    [InlineData("\"running\": {", "\"running\": {\"rider_sooner\": -1, ", "leaper.parts.leaps.running.rider_sooner has to be seconds")]
    public void AMistakeInTheLeapOutOfItsStrideIsRefused(string was, string becomes, string says)
    {
        Assert.Contains(was, Leaper.Running);
        Assert.Contains(says, WhyNot(Leaper.Text(Leaper.Running.Replace(was, becomes))));
    }

    /// <summary>Its rider's screen hears when it begins to gather itself and what the leap went off with, and nothing in between.</summary>
    [Theory]
    [InlineData(0.6), InlineData(3)]
    public void ItsRidersScreenHearsHowFarItHasGatheredItself(double hold)
    {
        var (leaper, how) = (new Outing(), Leaper.Numbers);
        leaper.Go(how.Tap - 2 * Dt, jump: true);
        Assert.Empty(leaper.World.Charges);
        leaper.Go(hold - how.Tap + 2 * Dt, jump: true);
        var began = Assert.Single(leaper.World.Charges);
        Assert.Equal(Rider, began.Rider);
        Assert.InRange(began.Share, 0, 0.05);
        Assert.Equal(1, began.Most, 6);
        Assert.InRange(began.Seconds, how.Full - how.Tap - 2 * Dt, how.Full - how.Tap + 1e-6);
        leaper.Go(3 * Dt);
        Assert.Equal(2, leaper.World.Charges.Count);
        var (_, share, _, seconds) = leaper.World.Charges[1];
        Assert.Equal(0, seconds);
        Assert.InRange(share, Math.Min(1, (hold - how.Tap) / (how.Full - how.Tap)) - 0.05, 1);
        leaper.Go(3);
        Assert.Equal(2, leaper.World.Charges.Count);
    }

    [Fact]
    public void ATapAndAnAnimalWithoutALeapSayNothingOfThat()
    {
        var (leaper, horse) = (new Outing(), new Outing("bay"));
        leaper.Leap(Dt);
        horse.Leap(1.5);
        Assert.Empty(leaper.World.Charges);
        Assert.Empty(horse.World.Charges);
    }

    /// <summary>Whoever wants off at a gallop with the key still down: it slows down first, and nothing is left on their screen.</summary>
    [Fact]
    public void ALeapThatNeverComesIsTakenOffTheScreen()
    {
        var leaper = new Outing();
        leaper.World.CanMoveRiders = true;
        leaper.Go(3, 1, sprint: true);
        leaper.Go(0.6, 1, jump: true, sprint: true);
        Assert.Single(leaper.World.Charges);
        leaper.Go(0.2, 1, jump: true, sneak: true);
        Assert.Equal(2, leaper.World.Charges.Count);
        Assert.Equal((0, 0), (leaper.World.Charges[1].Share, leaper.World.Charges[1].Seconds));
    }

    // ------------------------------------------------------------------------------------------------------- a leap that ends in a blow

    private static readonly EntityId Foe = new(4096);

    /// <summary>Stands an enemy where the blow of a leap from here reaches, so far ahead of where the animal comes down.</summary>
    private static void Waiting(Outing leaper, double ahead)
    {
        leaper.World.Places[Foe] = new(0, leaper.World.Floor(new(0, 0, ahead)), ahead + 1.5);
        leaper.World.Enemies.Add(Foe);
    }

    /// <summary>What one leap's blow does to an enemy that stands where it comes down.</summary>
    private static int Pounce(double hold, Func<WorldPosition, double>? floor = null)
    {
        var (dry, leaper) = (new Outing(), new Outing());
        if (floor is not null) dry.World.Floor = leaper.World.Floor = floor;
        dry.Leap(hold);
        Waiting(leaper, dry.At.Z);
        leaper.Leap(hold);
        leaper.Go(0.3);
        return Assert.Single(leaper.World.Strikes).Amount;
    }

    /// <summary>What only this animal does its rider sits through in a pose of its own, as far as there is a clip for it.</summary>
    [Fact]
    public void ItsRiderHasAPoseForEachPartOfTheLeapThatHasOne()
    {
        using var lives = Leaper.Lives(moves: Leaper.Pounce, rider: """{"clips": "leaper", "short": "6", "own": ["gather", "spring", "fly", "pounce", "turn_left"]}""");
        var rider = Mounts.Find(Leaper.Key)!.Rider;
        Assert.Equal(["leaper/saddle_gather", "leaper/saddle_pounce"], new[] { "saddle_gather", "saddle_pounce" }.Select(rider.Full));
        Assert.Equal(("saddle_turn_left", null), (rider.Through(HorseClips.IdOf(Legs.TurnLeft)), Mounts.Default.Rider.Through(HorseClips.IdOf(Legs.TurnLeft))));       // it turns on the spot: with a clip for it they follow
        var places = new[] { "saddle_gather", "saddle_pounce", "saddle_walk" }.Select(name => RiderRoom.Of(rider.Full(name))!.Value).ToArray();
        Assert.Equal((3, true), (places.Select(place => place.State.Name).Distinct().Count(), places.All(place => place.Seat.Whose == 6)));
        var leaper = new Outing();
        leaper.Leap(1.3);
        leaper.Go(3);
        Assert.Equal(["saddle_gather", "saddle_spring", "saddle_fly", null], leaper.World.Views[^1].Through);
        // And through a move that strikes.
        var dry = new Outing();
        dry.Leap(1.3);
        var other = new Outing();
        Waiting(other, dry.At.Z);
        other.Leap(1.3);
        other.Go(3);
        Assert.Equal(["saddle_gather", "saddle_spring", "saddle_fly", "saddle_pounce", null], other.World.Views[^1].Through);
        Assert.Null(Mounts.Default.Rider.Through(PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", "gather"))));
    }

    [Fact]
    public void ALeapThatComesDownByAnEnemyStrikesItThere()
    {
        using var lives = Leaper.Lives(moves: Leaper.Pounce);
        var dry = new Outing();
        dry.Leap(1.3);
        var leaper = new Outing();
        Waiting(leaper, dry.At.Z);
        leaper.Go(1.3, jump: true);
        leaper.Go(0.2);
        while (leaper.InAir)
        {
            Assert.Empty(leaper.World.Clips);
            leaper.Go(Dt);
        }
        leaper.Go(0.3);
        var hit = Assert.Single(leaper.World.Strikes);
        Assert.Equal((Foe, HitReaction.Heavy), (hit.Target, hit.Reaction));
        Assert.Equal(["pounce"], leaper.World.Clips.Select(c => c.Name));
        // It comes by itself: no key does it.
        Assert.Empty(Mounts.Find(Leaper.Key)!.KeyMoves);
    }

    [Fact]
    public void TheFartherItFallsTheHarderItStrikesUpToItsMost()
    {
        using var lives = Leaper.Lives(moves: Leaper.Pounce);
        // Some 2.5 m and 10 m up: a quarter more, and the most.
        var (low, high) = (Pounce(0.25), Pounce(1.3));
        Assert.InRange(high / (double)low, 1.35, 1.55);
        // Off a cliff of 60 m it is no more than the most.
        Assert.Equal(high, Pounce(1.3, at => at.Z > 3 ? -60 : 0));
    }

    [Fact]
    public void WithNobodyThereItOnlyLandsAndATapStrikesNobody()
    {
        using var lives = Leaper.Lives(moves: Leaper.Pounce);
        var leaper = new Outing();
        leaper.Leap(1.3);
        leaper.Go(3);
        Assert.Empty(leaper.World.Clips);
        Waiting(leaper, leaper.At.Z);
        leaper.Leap(Dt);
        leaper.Go(1);
        Assert.Empty(leaper.World.Strikes);
    }

    [Fact]
    public void TheBlowHasItsOwnWait()
    {
        using var lives = Leaper.Lives(moves: Leaper.Pounce.Replace("\"again\": 3", "\"again\": 30"));
        var dry = new Outing();
        dry.Leap(1.3);
        var leaper = new Outing();
        Waiting(leaper, dry.At.Z);
        leaper.Leap(1.3);
        leaper.Go(4);
        Waiting(leaper, leaper.At.Z + dry.At.Z);
        Assert.True(leaper.Leap(1.3) > 9);
        leaper.Go(0.3);
        // What still runs into them there is the trample of one that is like a horse.
        Assert.Single(leaper.World.Clips, c => c.Name == "pounce");
    }

    [Theory]
    [InlineData(0.2, 1)]
    [InlineData(0.9, 0)]
    public void TheBlowTakesBreathAndWithoutItThereIsOnlyTheLanding(double stamina, int blows)
    {
        using var lives = Leaper.Lives(moves: Leaper.Pounce.Replace("\"stamina\": 0.2", FormattableString.Invariant($"\"stamina\": {stamina}")));
        var dry = new Outing();
        dry.Leap(1.3);
        var wind = new HorseWind(Mounts.Find(Leaper.Key)!.Gaits);
        var leaper = new Outing(wind: wind);
        Waiting(leaper, dry.At.Z);
        leaper.Leap(1.3);
        leaper.Go(0.3);
        Assert.Equal(blows, leaper.World.Clips.Count(c => c.Name == "pounce"));
        // The leap has had its quarter already.
        Assert.InRange(wind.Share, 0.75 - blows * stamina - 0.02, 0.75 - blows * stamina + 0.05);
    }

    [Theory]
    [InlineData("\"after\": \"leap\"", "\"after\": \"jump\"", "leaper.parts.moves[0].after can only be \"leap\"")]
    [InlineData("\"after\": \"leap\"", "\"after\": \"leap\", \"slot\": 1", "leaper.parts.moves[0].slot is for a move on a key")]
    [InlineData("\"falls\": {\"per_metre\": 0.1, \"most\": 1.8}, ", "", "leaper.parts.moves[0].falls is missing")]
    [InlineData("\"most\": 1.8", "\"most\": 0.5", "leaper.parts.moves[0].falls.most has to be 1 or more")]
    [InlineData("\"per_metre\": 0.1", "\"per_metre\": -1", "leaper.parts.moves[0].falls.per_metre can't be below 0")]
    public void AMistakeInTheLeapsBlowIsRefusedWithThePlaceNamed(string was, string becomes, string says)
    {
        Assert.Contains(was, Leaper.Pounce);
        Assert.Contains(says, WhyNot(Leaper.Text(moves: Leaper.Pounce.Replace(was, becomes))));
    }

    [Fact]
    public void ALeapComesDownOnceSoItHasOneSuchBlow()
    {
        var one = Leaper.Pounce.Trim()[1..^1];
        Assert.Contains("leaper.parts.moves[1].after is said by two moves", WhyNot(Leaper.Text(moves: $"[{one}, {one.Replace("\"pounce\",", "\"claws\",")}]")));
    }

    // ------------------------------------------------------------------------------------------------------------- its file

    private static string WhyNot(string text) =>
        Assert.Throws<MountFileException>(() => Mount.Read(Leaper.Key, name => name == Leaper.Key ? text : Mounts.Files().GetValueOrDefault(name))).Message;

    [Theory]
    [InlineData("\"full\": 1.2", "\"full\": 0.1", "leaper.parts.leaps.full has to be after tap")]
    [InlineData("\"height\": [2, 10]", "\"height\": [10, 2]", "leaper.parts.leaps.height")]
    [InlineData("\"unhurt\": \"any\"", "\"unhurt\": \"some\"", "leaper.parts.leaps.unhurt has to be a number, or \"any\"")]
    [InlineData("\"flies\": \"fly\"", "\"flies\": \"flap\"", "leaper.parts.leaps.clips.flies is flap")]
    [InlineData("\"gathers_at\": 0.6", "\"gathers_at\": 2", "leaper.parts.leaps.gathers_at")]
    [InlineData("\"stamina\": 0.25", "\"stamnia\": 0.25", "leaper.parts.leaps.stamina is missing")]
    [InlineData("\"hard_from\": 6", "\"hard_from\": 6, \"softly\": 1", "nothing reads leaper.parts.leaps.softly")]
    public void AMistakeInItIsRefusedWithThePlaceNamed(string was, string becomes, string says) =>
        Assert.Contains(says, WhyNot(Leaper.Text(Leaper.Leaps.Replace(was, becomes))));

    [Fact]
    public void OneThatFliesCannotAlsoLeap() =>
        Assert.Contains("leaper.parts.leaps can't go with flies", WhyNot(Leaper.Text().Replace("\"like\": \"horse\"", "\"like\": \"pegasus\"")));
}
