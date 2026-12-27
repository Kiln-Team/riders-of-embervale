// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// Whole rides on the second flyer (<see cref="Drake"/>), in the sky of <see cref="FlightTests"/>: it flies by its own numbers, does without what it has no clips for, and
/// in no step is its graph handed a state it hasn't got.
/// </summary>
public sealed class DrakeFlightTests : IDisposable
{
    private const PlayerInputButtons Jump = PlayerInputButtons.Jump, Sneak = PlayerInputButtons.Sneak, Sprint = PlayerInputButtons.Sprint;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Horse = new(2048);

    private readonly IDisposable _lives = Drake.Lives();
    private readonly Moments _moments = new();
    private readonly Flyer _drake;

    public DrakeFlightTests() => _drake = new Flyer(Drake.Coat);

    public void Dispose()
    {
        _moments.Dispose();
        _lives.Dispose();
    }

    /// <summary>One animal under a rider in the test sky, and the keys to fly it, as <see cref="FlightTests"/> has them, for any coat.</summary>
    private sealed class Flyer
    {
        private const double Dt = 1 / 60.0;
        internal readonly FakeWorld World = new() { SeatBody = Horse, CanDrive = true, KnowsFeet = true };
        internal readonly FakeSky Sky;
        internal readonly HorseWind Wind = new(Mounts.Default.Gaits);
        private readonly SaddleCoordinator _saddle;
        private readonly HashSet<uint> _states;
        private readonly HashSet<string> _seats;
        private PlayerInputButtons _held;
        private ulong _step;
        private int _checked;
        internal double Pitch = Wings.LevelLook;
        internal readonly Wings How;
        internal readonly AirLooks Shows;

        internal Flyer(string coat)
        {
            var air = Mounts.Of(coat).Air!;
            (How, Shows) = (air.Wings, air.Looks);
            _states = [.. Shows.Ids, .. Enum.GetValues<Legs>().Select(HorseClips.IdOf)];
            _seats = [.. Shows.RiderSeats];
            World.Characters[Rider] = Owner;
            World.Places[Horse] = new(0, 0, 0);
            World.SetHealth(Horse, 500, 500);
            Sky = new FakeSky(World, Horse);
            World.Sky = Sky;
            World.Rules.CrashHarm = true;
            _saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = _ => Wind };
            _saddle.Offer(new HorseBody(Horse, Owner, default, coat));
            World.Press(Rider, Horse);
            World.SeatAll();
            Go(0.6);
        }

        internal Ride Ride => _saddle.Rides.Single();
        internal Flight Flight => Ride.Flight!;
        internal int Rides => _saddle.Rides.Count();
        internal double Y => World.Places[Horse].Y;
        internal IEnumerable<string> Notes => World.Notes;

        /// <param name="hold">Keys that are down all the time; one that wasn't is pressed in the first step.</param>
        internal void Go(double seconds, float forward = 0, float side = 0, PlayerInputButtons hold = 0, Func<bool>? until = null)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
            {
                var pressed = hold & ~_held;
                _held = hold;
                _step++;
                var pitch = Pitch * Math.PI / 180;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, new Vector2(side, forward),
                    new Vector3(0, (float)Math.Sin(pitch), (float)Math.Cos(pitch)), hold, pressed, 0);
                if (Sky.Has) Sky.Step(Dt);
                else World.Obey(Horse, Dt);
                _saddle.Tick(new SaddleTick(_step, Dt));
                Wind.EndStep(Dt, WindRules.Of(World.Rules));
                World.StepMoves();
                for (; _checked < Sky.Pictures.Count; _checked++)
                {
                    var picture = Sky.Pictures[_checked];
                    Assert.True(_states.Contains(picture.State), $"{picture.Look} hands the graph a state that is neither its own nor the ground's");
                    Assert.True(_seats.Contains(picture.Seat), $"{picture.Look} seats its rider in {picture.Seat}, which it has no clip for");
                }
            }
        }

        internal void Tap(PlayerInputButtons key, PlayerInputButtons hold = 0, float forward = 0)
        {
            Go(0.1, forward, hold: hold | key);
            Go(Dt, forward, hold: hold);
        }

        internal void TapTwice(float side, PlayerInputButtons hold = 0)
        {
            Go(0.1, 1, side, hold);
            Go(0.1, 1, 0, hold);
            Go(Dt, 1, side, hold);
        }

        /// <summary>Off the ground out of a stand, to the end of the clip for it.</summary>
        internal void TakeOff()
        {
            Go(0.5, hold: Jump);
            Go(8, until: () => Flight.Part == FlightPart.Flies);
            Assert.Equal(FlightPart.Flies, Flight.Part);
        }

        /// <summary>Up from a stand, and on until it flies about so high, level and with a full bar.</summary>
        internal void Up(double height)
        {
            TakeOff();
            Pitch = 40;
            Go(120, 1, hold: Sprint, until: () =>
            {
                Wind.Fly(1, new AirEffort(0, 40, false), WindRules.Of(World.Rules));
                return Y >= height - 4;
            });
            Pitch = Wings.LevelLook;
            Go(3, 1, until: () => Math.Abs(Sky.Orders[^1].Velocity.Y) < 1);
            Assert.InRange(Y, height * 0.85, height + 25);
        }

        /// <summary>The looks one after the other, each once.</summary>
        internal string Looks(int from) => string.Join(' ', Sky.Pictures.Skip(from).Select(p => p.Look).Aggregate(new List<AirLook>(), (all, look) =>
        {
            if (all.Count == 0 || all[^1] != look) all.Add(look);
            return all;
        }));

        /// <summary>Degrees to the right that the body leans in a picture.</summary>
        internal static double Roll(AirPicture picture)
        {
            var right = Vector3.Transform(Vector3.UnitX, picture.Lean);
            return Math.Acos(Math.Clamp(right.X, -1, 1)) * 180 / Math.PI * (right.Y > 0 ? -1 : 1);
        }

        /// <summary>Four seconds with the key to one side: the fastest it turns that way, in degrees a second, and the farthest it leans into it.</summary>
        internal (double Rate, double Lean) Bank(int side)
        {
            var (orders, pictures) = (Sky.Orders.Count, Sky.Pictures.Count);
            Go(4, 1, side);
            double Way(int i) => Math.Atan2(Sky.Orders[i].Look.X, Sky.Orders[i].Look.Z) * 180 / Math.PI;
            var rate = Enumerable.Range(orders, Sky.Orders.Count - orders).Max(i => side * Handling.Off(Way(i), Way(i - 1)) / Dt);
            return (rate, Sky.Pictures.Skip(pictures).Max(p => side * Roll(p)));
        }
    }

    [Fact]
    public void ItTakesOffFromAStandAsItsOwnClipLifts()
    {
        _drake.Go(0.5, hold: Jump);
        Assert.Equal((1, AirLook.TakeOff), (_drake.Sky.TakeOffs, _drake.Sky.Pictures[0].Look));
        Assert.Equal(_drake.How.BodyRadius, _drake.Sky.TookOffWith!.BodyRadius);
        _drake.Go(1.0);
        Assert.Equal(0, _drake.Y, 0.05);                                                     // it still crouches: its clip leaves the ground after 1.7 s
        _drake.Go(2.5);
        Assert.Equal(FlightPart.Flies, _drake.Flight.Part);
        Assert.InRange(_drake.Y, 3, 12);
        Assert.Equal((AirPush.TakesOff, 0), Assert.Single(_drake.World.Views[^1].Pushes));
        Assert.Contains(_drake.Notes, n => n.Contains("takes off from a stand"));
    }

    /// <summary>It has no leap of its own into the air: it flaps out of the horse's.</summary>
    [Fact]
    public void ItTakesOffAtARun()
    {
        _drake.Go(3, 1, hold: Sprint);
        var from = _drake.World.Places[Horse].Z;
        _drake.Go(0.7, 1, hold: Sprint | Jump);
        Assert.Equal(1, _drake.Sky.TakeOffs);
        Assert.Equal(AirLook.Flap, _drake.Sky.Pictures[0].Look);
        _drake.Go(2, 1, hold: Sprint);
        Assert.True(_drake.World.Places[Horse].Z - from > 20, $"{_drake.World.Places[Horse].Z - from:0.0} m");
        Assert.True(_drake.Y > 4, $"{_drake.Y:0.0} m");
    }

    [Fact]
    public void ItClimbsNoSteeperThanItsOwnWingsDo()
    {
        _drake.TakeOff();
        _drake.Pitch = 40;
        _drake.Go(9, 1, hold: Sprint);
        Assert.InRange(_drake.Flight.Wings.Path, 25, _drake.How.ClimbsAt + 0.5);
        Assert.True(_drake.Y > 50, $"{_drake.Y:0.0} m");
        Assert.Contains(_drake.Sky.Pictures, p => AirLooks.Boosts(p.Look));
    }

    /// <summary>The pegasus, asked the same, turns more than twice as fast. Its own widest bank is the pegasus's widest.</summary>
    [Fact]
    public void ItBanksBothWaysWithinItsOwnNumbers()
    {
        _drake.Up(120);
        var right = _drake.Bank(1);
        var left = _drake.Bank(-1);
        var fastest = _drake.How.TightTurns.Max(row => row.Rate);
        var widest = _drake.Shows.All.Max(look => _drake.Shows.Of(look).Bank);
        foreach (var (rate, lean) in new[] { right, left })
        {
            Assert.InRange(rate, 25, fastest + 0.5);
            Assert.InRange(lean, 30, widest + 0.5);
        }

        var pegasus = new Flyer("pegasus");
        pegasus.Up(120);
        var theirs = pegasus.Bank(1);
        Assert.True(right.Rate < theirs.Rate / 2, $"{right.Rate:0} and {theirs.Rate:0} degrees a second");
        Assert.True(right.Lean <= pegasus.Shows.All.Max(look => pegasus.Shows.Of(look).Bank) + 0.5, $"{right.Lean:0} degrees");
    }

    [Fact]
    public void ItClosesItsWingsForTheDiveAndPullsOut()
    {
        _drake.Up(450);
        _drake.Go(3, 1);
        var from = _drake.Sky.Pictures.Count;
        _drake.Pitch = -75;
        _drake.Go(20, 1, until: () => _drake.Flight.Look == AirLook.Stoop);
        Assert.Equal(AirLook.Stoop, _drake.Flight.Look);
        _drake.Go(0.5, 1);
        Assert.InRange(_drake.Flight.Wings.Speed, _drake.Shows.StoopsAt, _drake.How.Fastest + 0.01);
        _drake.Pitch = Wings.LevelLook;
        _drake.Go(4, 1);
        Assert.Contains("Tuck Stoop Unfurl", _drake.Looks(from));
        Assert.Equal(AirLook.Glide, _drake.Flight.Look);
        Assert.InRange(_drake.Flight.Wings.Path, -10, 10);
        Assert.True(_drake.Y > 40, $"{_drake.Y:0.0} m");
        Assert.Empty(_moments.Crashes);
    }

    [Fact]
    public void OutOfBreathInTheAirItComesDownGliding()
    {
        _drake.TakeOff();
        _drake.Pitch = 40;
        _drake.Go(60, 1, hold: Sprint, until: () => _drake.Wind.Spent);
        Assert.True(_drake.Wind.Spent);
        _drake.Go(2, 1, hold: Sprint);
        Assert.Equal((false, false), (_drake.Flight.Wings.Powers, _drake.Flight.Wings.Boosts));
        _drake.Pitch = Wings.LevelLook;
        _drake.Go(3, 1);
        var high = _drake.Y;
        _drake.Go(20, 1);
        Assert.InRange(high - _drake.Y, 15, 60);
        Assert.Equal(AirLook.Glide, _drake.Flight.Look);
        // Slow as a glide is for it, it stays down where it meets the ground.
        _drake.Go(180, 1, until: () => !_drake.Ride.Up);
        Assert.False(_drake.Ride.Up);
        Assert.Contains(_drake.Sky.Pictures, p => p.Look == AirLook.TouchDownRun);
        Assert.Empty(_moments.Crashes);
    }

    [Fact]
    public void ItTouchesDownAtARunAndStands()
    {
        _drake.Up(30);
        _drake.Pitch = -20;
        _drake.Go(40, 1, until: () => !_drake.Ride.Up);
        Assert.False(_drake.Ride.Up);
        Assert.Contains(_drake.Sky.Pictures, p => p.Look == AirLook.TouchDownRun);
        Assert.Empty(_moments.Crashes);
        Assert.Equal((1, 1, 0.0), (_drake.Sky.TouchDowns, _drake.Sky.Back, _drake.Y));
        Assert.InRange(_drake.Flight.LandedAt, _drake.How.TouchDownTo - 2, _drake.How.TouchDownTo + 0.5);
        _drake.Go(15);
        Assert.Equal(Legs.Stand, _drake.World.Shows[^1]);
        Assert.Equal(1, _drake.Rides);
    }

    [Fact]
    public void FlownIntoTheGroundTooFastItCrashesAsItsOwnNumbersSay()
    {
        _drake.Up(80);
        _drake.Pitch = -85;
        _drake.Go(20, 1, until: () => _moments.Crashes.Count > 0);
        var hits = Assert.Single(_moments.Crashes);
        Assert.InRange(hits, 25, 55);
        Assert.Equal(_drake.How.CrashShare(hits), Assert.Single(_drake.World.Lost).Share, 1e-6);
        Assert.Equal(hits / _drake.How.Fastest, Assert.Single(_drake.World.Views[^1].Jolts), 0.001);
        Assert.Equal(_drake.Shows.CrashHits, Assert.Single(_drake.World.Views[^1].JoltsAfter));
        _drake.Go(8, until: () => !_drake.Ride.Up);
        Assert.False(_drake.Ride.Up);
        Assert.Equal(0, _drake.Y, 0.01);
        Assert.Contains(_drake.Sky.Pictures, p => p.Look is AirLook.Crash or AirLook.CrashDown);
        Assert.Equal(1, _drake.Rides);
    }

    /// <summary>No standing in the air, no spot landing, no beat for a key and no barrel roll.</summary>
    [Fact]
    public void WhatItHasNoClipsForItDoesWithout()
    {
        _drake.Up(150);
        _drake.Go(8, -1, hold: Sprint);
        Assert.False(_drake.Flight.Wings.Hovers);
        Assert.Equal(_drake.How.Slowest, _drake.Flight.Wings.Speed, 0.5);

        _drake.Go(1, 1);
        _drake.Tap(Sneak, forward: 1);
        _drake.Go(1, 1);
        Assert.Equal(FlightPart.Flies, _drake.Flight.Part);
        Assert.Contains(_drake.Notes, n => n.Contains("can't come down on the spot"));

        var pushes = _drake.World.Views[^1].Pushes;
        pushes.Clear();
        var high = _drake.Y;
        _drake.Tap(Jump, forward: 1);
        _drake.Go(2, 1, hold: Jump);
        Assert.DoesNotContain(pushes, p => p.Push == AirPush.Beats);
        Assert.True(_drake.Y < high - 1, $"{_drake.Y - high:0.0} m");

        var from = _drake.Sky.Pictures.Count;
        _drake.TapTwice(1, Sprint);
        _drake.Go(1.5, 1, hold: Sprint);
        Assert.False(_drake.Flight.Wings.Rolls);
        Assert.DoesNotContain(_drake.Notes, n => n.Contains("barrel roll"));
        Assert.All(_drake.Sky.Pictures.Skip(from), p => Assert.InRange(Math.Abs(Flyer.Roll(p)), 0, 44.5));
    }
}
