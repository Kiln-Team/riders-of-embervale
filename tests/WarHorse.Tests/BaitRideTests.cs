// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// A whole ride on the crocodile (src/Wild/Bait/BaitRider.cs), from the moment they sit until they swim: the way down, the rolls, its air as the bar, won, lost and let go. The bank is at z = -2: behind it the water
/// is four metres deep, its surface at height 0.
/// </summary>
public sealed class BaitRideTests : IDisposable
{
    private const double Dt = 1.0 / 30, Deepest = 4;
    private static readonly EntityId Croc = new(70), Ann = new(16);
    private static readonly WorldPosition Deep = new(0, -Deepest, -12);

    /// <summary>Kiln's flight on the body: it goes exactly as ordered, and the ground stops it.</summary>
    /// <param name="surface">The height of the water's face; <see cref="FakeWorld.Lake"/> says how deep it is under it.</param>
    internal sealed class Sea(FakeWorld world, EntityId body, double surface = 0) : IDiveHost
    {
        internal bool Flying;
        internal string? Refuses;
        internal int Drops, Landings;
        internal List<EntityId> Breathed { get; } = [];
        private AirOrder? _order;

        public AirNow Read(RideSnapshot ride) =>
            new(Flying ? AirPlace.Air : AirPlace.Ground, world.Places[body].Y - surface + world.Lake(world.Places[body]), default, default, LandNo.None, null, null);

        public string? TakeOff(RideSnapshot ride, out bool later)
        {
            later = false;
            if (Refuses is not null) return Refuses;
            (Flying, _order) = (true, null);
            return null;
        }

        public bool Fly(RideSnapshot ride, in AirOrder order)
        {
            _order = order;
            return true;
        }

        public bool Drop(RideSnapshot ride)
        {
            if (!Flying) return false;
            Drops++;
            (Flying, _order) = (false, null);
            return true;
        }

        public void Landed(RideSnapshot ride) => Landings++;
        public double WaterOver(WorldPosition ground) => world.Lake(ground) > 0 ? Math.Max(0, surface - ground.Y) : 0;
        public void Breathe(EntityId one) => Breathed.Add(one);

        internal void Step(double seconds)
        {
            if (!Flying || _order is not { } order) return;
            var at = world.Places[body];
            var to = new WorldPosition(at.X + order.Velocity.X * seconds, at.Y + order.Velocity.Y * seconds, at.Z + order.Velocity.Z * seconds);
            world.Places[body] = to with { Y = Math.Max(to.Y, surface - world.Lake(to)) };
            world.Yaws[body] = Math.Atan2(order.Look.X, order.Look.Z) * 180 / Math.PI;
        }
    }

    private readonly IDisposable _lives = WildCroc.Lives();
    private readonly FakeWorld _world = new() { CanMoveRiders = true, CanDrive = true };
    private readonly Sea _sea;
    private WildRide _ride = null!;
    private ulong _step;
    private int _drowned, _drops;
    /// <summary>Seconds of the next steps. The game moves a body no further than <see cref="SaddleTick.Moved"/> in one.</summary>
    private double _dt = Dt;
    /// <summary>It is tar there and no water.</summary>
    private TarBath? _tar;
    /// <summary>Firm ground before its home there.</summary>
    private Flat? _land = new Flat(0, 4);
    /// <summary>Where it was after every step on it, and each pose they were told to take, once each time it changed.</summary>
    private readonly List<WorldPosition> _went = [];
    private readonly List<string> _poses = [];

    public BaitRideTests()
    {
        _sea = new Sea(_world, Croc);
        _world.Depths = _sea;
        _world.Lake = at => at.Z < -2 ? Deepest : 0;
    }

    public void Dispose() => _lives.Dispose();

    private static BaitLife Life => WildCroc.Life.Baits!;
    private static BaitRide Numbers => Life.Ride;
    private static double Floats => Mounts.Find(WildCroc.Key)!.Reins.FloatsFrom;
    private double Y => _world.Places[Croc].Y;
    private FakeView View => _world.Views[^1];

    private void Gets(HorseRarity rarity = HorseRarity.Common, ulong seed = 1)
    {
        _world.Places[Croc] = new(0, 0, 0);
        _world.Places[Ann] = new(1.6, 0, 0);
        _world.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _world.SeatBody = Croc;
        var row = new BaitRow(Life, rarity, _tar is null ? Deep : Deep with { Y = 0 }, _tar, _land, () => _drowned++, () => _drops++);
        _ride = new WildRide(_world, new HorseBody(Croc, CharacterKey.None, default, WildCroc.Coat), Ann, _world.Characters[Ann], default,
            new Bucking(seed, Numbers.Kind(rarity), 1, row), () => true, null!);
    }

    private void Run(double seconds, Action? each = null)
    {
        for (var i = 0; i < (int)Math.Round(seconds / _dt); i++)
        {
            each?.Invoke();
            var sat = _ride.Bucks;
            _ride.Tick(new SaddleTick(++_step, _dt), false);
            if (_tar is null) _sea.Step(SaddleTick.Moved(_dt));
            else InTar();
            _world.StepMoves();
            _world.SeatAll();
            if (sat || _ride.Bucks) _went.Add(_world.Places[Croc]);
            if (_world.Views.Count == 0) continue;
            var shown = View.Moves.Count > 0 && View.Moves[^1] is { } move ? move : View.Swayed.Count > 0 ? View.Swayed[^1]?.Name : null;
            if (shown is not null && (_poses.Count == 0 || _poses[^1] != shown)) _poses.Add(shown);
        }
    }

    /// <summary>The driver takes it along the top of the tar, and the game lowers its body by what it was told.</summary>
    private void InTar()
    {
        _world.Obey(Croc, SaddleTick.Moved(_dt));
        _world.Places[Croc] = _world.Places[Croc] with { Y = _world.Lain.Count > 0 ? -_world.Lain[^1] : 0 };
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var t = 0.0; t < most; t += _dt)
        {
            if (done()) return true;
            Run(_dt, each);
        }
        return done();
    }

    private void SitsOn(HorseRarity rarity = HorseRarity.Common, ulong seed = 1)
    {
        Gets(rarity, seed);
        Assert.True(Until(() => _ride.Bucks, 6), "they never sit on it");
    }

    private void Leans(Vector2 keys) => _world.Input.Current = FakeWorld.Keys(_step + 1) with { Move = keys };

    /// <summary>They lean where the sign says.</summary>
    private void Answers() => Leans(_ride.Bucking.Sign ?? default);

    /// <summary>A roll that goes round is told to their screen as one they didn't stand, though the bar is their air and not their grip.</summary>
    [Fact]
    public void ARollThatGoesRoundIsToldAsLost()
    {
        SitsOn();
        Assert.True(Until(() => _ride.Bucking.Decided == 1, 20, AnswersWrong));
        Assert.False(_ride.Bucking.Well);
        Assert.True(Until(() => _ride.Bucking.Decided == 2, 20, Answers));
        Assert.True(_ride.Bucking.Well);
    }

    /// <summary>And to the other side.</summary>
    private void AnswersWrong() => Leans(-(_ride.Bucking.Sign ?? default));

    [Theory]
    [InlineData((int)HorseRarity.Common, 3), InlineData((int)HorseRarity.Legendary, 5)]
    public void WhoWinsItsRollsComesUpWithItAndIsLetGoWhereItFloats(int nth, int rolls)
    {
        var rarity = (HorseRarity)nth;
        SitsOn(rarity);
        Assert.True(Until(() => !_ride.Bucks, 45, Answers));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.Equal(1, _drops);
        Assert.Equal((rolls, true), (_ride.Bucking.Decided, _ride.Bucking.Well));
        // Every roll they won went on into its held clip, at the picture the two part in.
        Assert.Equal(rolls, _world.Starts.Count);
        Assert.All(_world.Starts, one =>
        {
            Assert.EndsWith("_held", one.Name);
            Assert.InRange(one.In, -Numbers.Kick - 0.05, -Numbers.Kick + 0.001);
        });
        Assert.Contains(Numbers.Gets.Id, _world.States);
        Assert.Contains(Numbers.Glide.Id, _world.States);
        Assert.Equal(0, _drowned);
        Assert.True(Until(() => _ride.Over, 20));
        Assert.Contains(Numbers.Won.Id, _world.States);
        Assert.Equal(HorseClips.IdOf(Legs.Tread), _world.States[^1]);
        // They swim: the seat let them go where it floats, and Kiln flies it no more.
        Assert.Equal(1, _world.LetGoCalls);
        Assert.False(_sea.Flying);
        Assert.Equal(1, _sea.Landings);
        Assert.InRange(Y, -Floats - 0.1, -Floats + 0.1);
        // Neither of them drowned by the game's own breath.
        Assert.Contains(Ann, _sea.Breathed);
        Assert.Contains(Croc, _sea.Breathed);
    }

    [Fact]
    public void ItBacksThreeMetresIntoTheWaterSlowlyAtBothEndsAndIsDeepBeforeTheFirstRoll()
    {
        SitsOn();
        Run(2, Answers);
        var (from, until) = (Life.Slides.From, Life.Slides.Until);
        double At(double t) => _went[(int)Math.Round(t / Dt) - 1].Z;
        // Nothing before it pushes off, and then three metres back.
        Assert.Equal(0, At(from), 0.01);
        Assert.InRange(At(until), -Life.Back - 0.15, -Life.Back + 0.15);
        var speeds = _went.Zip(_went.Skip(1)).Select(two => Flat.Of(two.First).To(Flat.Of(two.Second)) / Dt).Take((int)(until / Dt)).ToList();
        Assert.All(speeds.Zip(speeds.Skip(1)), two => Assert.InRange(Math.Abs(two.Second - two.First), 0, 0.65));
        Assert.True(Until(() => _ride.Bucking.Phase == BuckPhase.Throwing, 15, Answers));
        // So much water over its long axis, and it has gone on towards the deep, turning to it gently.
        var down = -(Numbers.Deep + Numbers.Axis);
        Assert.InRange(Y, down - 0.05, down + 0.25);
        Assert.True(_world.Places[Croc].Z < -Life.Back - 1);
        Assert.NotEqual(0, _world.Yaws[Croc]);
    }

    /// <summary>In tar nobody would see anything of a ride under it: it rolls where it floats, half out of it.</summary>
    [Fact]
    public void InTarItRollsAtTheTopAndNobodyFliesIt()
    {
        ATarPool(at => at.Z < -2);
        SitsOn();
        Assert.True(Until(() => _ride.Bucking.Phase == BuckPhase.Throwing, 15, Answers));
        Assert.Contains(Ann, _world.Clean);
        Assert.InRange(Y, -Floats - 0.01, -Floats + 0.25);
        Assert.True(_world.Places[Croc].Z < -Life.Back + 0.2, $"it is still on the bank, at {_world.Places[Croc].Z:0.0}");
        Assert.True(Until(() => !_ride.Bucks, 45, Answers));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.True(Until(() => _ride.Over, 20));
        Assert.Contains(Numbers.Won.Id, _world.States);
        Assert.All(_went, at => Assert.InRange(at.Y, -Floats - 0.01, 0.01));
        Assert.False(_sea.Flying);
        Assert.Equal((0, 0), (_sea.Landings, _drowned));
        Assert.DoesNotContain(Ann, _world.Clean);
        Assert.Equal([(Ann, TarDepth.Spares)], _world.Spared);
        // It has swum to the bank with them, nose first: out in the tar they would have drowned beside it (bait-5).
        Assert.False(_world.Tar(_world.Places[Croc]));
        // A metre over firm ground, and there they get down from it as from any that stands.
        Assert.InRange(_world.Places[Croc].Z, -1.2, -0.7);
        Assert.InRange(Math.Abs(Handling.Off(_world.Yaws[Croc], 0)), 0, 15);
        Assert.Contains(Life.Away.Id, _world.States);
        Assert.Equal(HorseClips.IdOf(Legs.Stand), _world.States[^1]);
        Assert.Contains(View.Moves, Down);
        Assert.Equal(0, _world.LetGoCalls);
    }

    private static bool Down(string? move) => move?.StartsWith("saddle_down_", StringComparison.Ordinal) == true;

    private void ATarPool(Func<WorldPosition, bool> tar)
    {
        _tar = WildCroc.Life.Waters!.Tar!;
        _world.Lake = static _ => 0;
        _world.Tar = tar;
        // The crocodile itself is spared by whoever keeps its body (LiveWild), for as long as it lives.
        _world.Clean.Add(Croc);
    }

    private bool Off(string? move) => move?.StartsWith("bare_off_", StringComparison.Ordinal) == true;

    /// <summary>On foot nobody gets further than a metre in tar, and is dead after five seconds (bait-6): whoever loses it out there is taken to the bank before it shakes them off.</summary>
    [Fact]
    public void WhoLosesItInTarIsTakenToTheBankFirst()
    {
        ATarPool(at => at.Z < -2);
        var fell = 0;
        void Falls(HorseMoment _) => fell++;
        HorseEvents.Thrown += Falls;
        try
        {
            SitsOn();
            Assert.True(Until(() => !_ride.Bucks, 60, () => Leans(default)));
            Assert.True(_world.Tar(_world.Places[Croc]), "it lost them on the bank already");
            Assert.True(_ride.TakesBack);
            Assert.Null(_ride.Bucking.Sign);
            Assert.Equal(0, _ride.Bucking.Grip);
            Run(1);
            Assert.Equal(WildPoses.Of(Life.Ride.Glide.Name), View.Swayed[^1]!.Value.Name);
            Assert.True(Until(() => View.Moves.Any(Down), 12), string.Join(", ", View.Moves));
            // It isn't the way off into the water.
            Assert.DoesNotContain(View.Moves, Off);
            Assert.False(_ride.TakesBack);
            Assert.False(_world.Tar(_world.Places[Croc]));
            Assert.Contains(Life.Away.Id, _world.States);
            Assert.True(Until(() => _ride.Over, 5));
            Assert.InRange(_world.Places[Croc].Z, -1.2, -0.7);
            Assert.Equal((0, 1, 1), (_world.LetGoCalls, _drowned, fell));
            Assert.DoesNotContain(_world.Notes, line => line.Contains("no firm ground", StringComparison.Ordinal));
            Assert.Equal(WildRideEnd.Threw, _ride.End);
            Assert.DoesNotContain(Ann, _world.Clean);
            Assert.Equal([(Ann, TarDepth.Spares)], _world.Spared);
        }
        finally { HorseEvents.Thrown -= Falls; }
    }

    /// <summary>A slow server takes it to the bank as well, in as many steps. By the clock its 14 s were over half way, and they were let go in the middle of the tar, where nobody lives for longer than five.</summary>
    [Theory]
    [InlineData(0.1), InlineData(0.2)]
    public void ASlowServerTakesThemToTheBankAsWell(double dt)
    {
        ATarPool(at => at.Z < -2);
        SitsOn();
        Assert.True(Until(() => !_ride.Bucks, 60, () => Leans(default)));
        Assert.True(_world.Tar(_world.Places[Croc]), "it lost them on the bank already");
        // As far out as the largest of the pools has it.
        _world.Places[Croc] = _world.Places[Croc] with { Z = -12 };
        _dt = dt;
        Assert.True(Until(() => _ride.Over, 90));
        Assert.False(_world.Tar(_world.Places[Croc]), $"they are let go in the tar, at {_world.Places[Croc].Z:0.0}");
        Assert.Contains(View.Moves, Down);
        Assert.Equal(0, _world.LetGoCalls);
    }

    /// <summary>A server that hangs for two seconds takes no more of their air than one long step does: nobody could answer meanwhile.</summary>
    [Fact]
    public void AServerThatHangsTakesNoneOfTheirAir()
    {
        SitsOn();
        Run(6, Answers);
        var air = _ride.Bucking.Grip;
        _dt = 2;
        Run(2, Answers);
        _dt = Dt;
        Assert.InRange(air - _ride.Bucking.Grip, 0, 0.11 / Numbers.AirFor(HorseRarity.Common));
        Assert.True(_ride.Bucks);
    }

    /// <summary>The server can't always keep the tar's effects off somebody at once. It is asked again, and they are not left to them for the whole ride.</summary>
    [Fact]
    public void WhatTheTarDoesIsKeptOffAlsoIfItDoesntWorkAtOnce()
    {
        ATarPool(at => at.Z < -2);
        _world.TarBusy = 2;
        SitsOn();
        Run(0.2, Answers);
        Assert.DoesNotContain(Ann, _world.Clean);
        Run(1.2, Answers);
        Assert.Single(_world.Clean, who => who == Ann);
        _ride.LetsGo = true;
        Assert.True(Until(() => _ride.Over, 5));
        Assert.DoesNotContain(Ann, _world.Clean);
        Assert.Equal([(Ann, TarDepth.Spares)], _world.Spared);
    }

    /// <summary>A bank with tar along one side of it and a wall along the other, as at the home of bait-8: there the loser got down into the tar. It turns until there is firm ground beside it.</summary>
    [Theory]
    [InlineData(1, false), InlineData(-1, false), InlineData(1, true), InlineData(-1, true)]
    public void OnANarrowBankItTurnsUntilTheyCanGetDownOnFirmGround(int wall, bool wins)
    {
        ATarPool(at => at.Z < -2 || at.X * wall < -0.6);
        SitsOn();
        _world.GroundAt = above => (Probe.Yes, above with { Y = above.X * wall > 0.6 ? 1.5 : 0 });
        Assert.True(Until(() => !_ride.Bucks, 60, wins ? Answers : () => Leans(default)));
        Assert.True(Until(() => View.Moves.Any(Down), 14), string.Join(", ", View.Moves));
        var way = _world.Shown[^1].Note;
        Assert.Equal(WayKind.Down, way.Kind);
        var stands = SaddleRoom.InWorld(_world.TransformOf(Croc)!.Value, new(way.Stands.X, 0, way.Stands.Y));
        Assert.False(_world.Tar(stands), $"they are to stand in the tar, at {stands}");
        Assert.InRange(way.LastY, -0.01, 0.01);
        Assert.InRange(Math.Abs(Handling.Off(_world.Yaws[Croc], 0)), 40, 95);
        Assert.True(_world.States.Contains(HorseClips.IdOf(Legs.TurnLeft)) || _world.States.Contains(HorseClips.IdOf(Legs.TurnRight)));
        Assert.True(Until(() => _ride.Over, 5));
        Assert.False(_world.Tar(_world.Places[Croc]));
        Assert.Equal(0, _world.LetGoCalls);
        Assert.Equal(wins ? WildRideEnd.Won : WildRideEnd.Threw, _ride.End);
        Assert.DoesNotContain(_world.Notes, line => line.Contains("no firm ground", StringComparison.Ordinal));
    }

    /// <summary>A bank with tar along both sides of it: beside it as it comes in they would stand a hand's breadth from the tar, as in bait-9. It turns if that gives them a step, or goes on a little for it;
    /// where the bank ends before that, the edge will do.</summary>
    [Theory]
    [InlineData(100, false), InlineData(0.2, false), InlineData(-0.4, true)]
    public void ItDoesntPutThemAtTheVeryEdgeOfTheTarIfThereIsABetterPlace(double ends, bool edge)
    {
        // Firm ground only just as far as where they stand beside it, wherever it comes in.
        var room = Math.Abs(Mounts.Find(WildCroc.Key)!.Times.StandsAfter(MountSide.Left).X) + 0.1;
        ATarPool(at => at.Z < -2 || Math.Abs(at.X - _world.Places[Croc].X) > room || at.Z > ends);
        SitsOn();
        Assert.True(Until(() => !_ride.Bucks, 60, () => Leans(default)));
        Assert.True(Until(() => View.Moves.Any(Down), 14), string.Join(", ", View.Moves));
        var (way, body) = (_world.Shown[^1].Note, _world.TransformOf(Croc)!.Value);
        bool InTar(double x, double z) => _world.Tar(SaddleRoom.InWorld(body, new((float)(way.Stands.X + x), 0, (float)(way.Stands.Y + z))));
        Assert.False(InTar(0, 0));
        Assert.Equal(edge, InTar(0.4, 0) || InTar(-0.4, 0) || InTar(0, 0.4) || InTar(0, -0.4));
        Assert.InRange(Math.Abs(Handling.Off(_world.Yaws[Croc], 0)), edge ? 0 : 20, edge ? 15 : 95);
        Assert.InRange(_world.Places[Croc].Z, ends is > 0 and < 1 ? -0.7 : -1.2, ends is > 0 and < 1 ? 0.2 : -0.7);
        Assert.True(Until(() => _ride.Over, 5));
        Assert.Equal(0, _world.LetGoCalls);
    }

    /// <summary>Nobody has to stay on it until the time is up, and nobody is put beside it into the tar: where it stands is firm.</summary>
    [Fact]
    public void OnABankWithNoRoomBesideItTheyAreLetGoWhereItStands()
    {
        ATarPool(at => at.Z < -2);
        SitsOn();
        _world.GroundAt = static above => (Probe.Yes, above with { Y = 1.5 });
        Assert.True(Until(() => !_ride.Bucks, 60, () => Leans(default)));
        var begun = _step;
        Assert.True(Until(() => _ride.Over, 20));
        Assert.InRange((_step - begun) * Dt, 2, 13);
        Assert.False(_world.Tar(_world.Places[Croc]));
        Assert.DoesNotContain(View.Moves, Off);
        Assert.DoesNotContain(View.Moves, Down);
        Assert.Equal((1, 1), (_world.LetGoCalls, _drowned));
        Assert.Single(_world.Notes, line => line.Contains("no firm ground beside it", StringComparison.Ordinal) && line.Contains("on the bank at ", StringComparison.Ordinal));
    }

    /// <summary>On a narrow firm strip with tar beyond it and no room beside it, it stays on the firm ground and lets them go there instead of carrying them back into the tar.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void OnANarrowStripWithTarBeyondItTheyAreLetGoWhereItStands(bool wins)
    {
        ATarPool(at => at.Z < -2);
        SitsOn();
        _world.Tar = at => at.Z < -2 || at.Z > -0.4 || Math.Abs(at.X - _world.Places[Croc].X) > 0.5;
        Assert.True(Until(() => !_ride.Bucks, 60, wins ? Answers : () => Leans(default)));
        var begun = _step;
        Assert.True(Until(() => _ride.Over, 25));
        Assert.False(_world.Tar(_world.Places[Croc]), $"they are let go in the tar, at {_world.Places[Croc]}");
        Assert.InRange((_step - begun) * Dt, 2, (wins ? Numbers.Won.Seconds : 0) + 13);
        Assert.InRange(_world.Places[Croc].Z, -1.2, -0.7);
        Assert.DoesNotContain(View.Moves, Off);
        Assert.DoesNotContain(View.Moves, Down);
        Assert.Equal((1, wins ? 0 : 1), (_world.LetGoCalls, _drowned));
        Assert.Equal(wins ? WildRideEnd.Won : WildRideEnd.Threw, _ride.End);
        Assert.Single(_world.Notes, line => line.Contains("no firm ground beside it", StringComparison.Ordinal)
            && line.Contains("on the bank at ", StringComparison.Ordinal) && !line.Contains("in 14 s", StringComparison.Ordinal));
    }

    /// <summary>The key works all the way, at their own risk: before it is decided, and while it takes them back.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void WhoWantsOffInTarIsOffAtOnce(bool lost)
    {
        ATarPool(at => at.Z < -2);
        SitsOn();
        if (lost)
        {
            Assert.True(Until(() => !_ride.Bucks, 60, () => Leans(default)));
            Run(1.5);
        }
        else Assert.True(Until(() => _ride.Bucking.Phase == BuckPhase.Throwing, 15, Answers));
        var at = _world.Places[Croc];
        Assert.True(_world.Tar(at));
        _ride.LetsGo = true;
        Assert.True(Until(() => _ride.Over, 0.5));
        Assert.InRange(Flat.Of(at).To(Flat.Of(_world.Places[Croc])), 0, 0.3);
        Assert.Equal(1, _world.LetGoCalls);
        Assert.Equal(lost ? 1 : 0, _drowned);
        Assert.DoesNotContain(Ann, _world.Clean);
    }

    /// <summary>Nobody stays on one that is gone.</summary>
    [Fact]
    public void ABodyThatIsGoneOnTheWayLetsThemGoAtOnce()
    {
        ATarPool(at => at.Z < -2);
        SitsOn();
        Assert.True(Until(() => !_ride.Bucks, 60, () => Leans(default)));
        _world.Places.Remove(Croc);
        for (var i = 0; i < 10 && !_ride.Over; i++) _ride.Tick(new SaddleTick(++_step, Dt), false);
        Assert.True(_ride.Over);
        Assert.Equal(1, _world.LetGoCalls);
    }

    [Fact]
    public void WithoutABankInReachItLosesThemWhereItIs()
    {
        ATarPool(static _ => true);
        SitsOn();
        Assert.True(Until(() => !_ride.Bucks, 60, () => Leans(default)));
        var begun = _step;
        Assert.True(Until(() => _ride.Over, 30));
        Assert.InRange((_step - begun) * Dt, 14, 17);
        Assert.Contains(View.Moves, Off);
        Assert.Equal(1, _world.LetGoCalls);
        // One line with the place, so that somebody hears of such a home.
        Assert.Single(_world.Notes, line => line.Contains("no firm ground", StringComparison.Ordinal) && line.Contains("in 14 s", StringComparison.Ordinal) && line.Contains(" at ", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void InTarWithNoBankToGetToItLetsThemGoAllTheSame(bool land)
    {
        _tar = WildCroc.Life.Waters!.Tar!;
        _world.Lake = static _ => 0;
        _world.Tar = static _ => true;
        if (!land) _land = null;
        SitsOn();
        Assert.True(Until(() => !_ride.Bucks, 45, Answers));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        var begun = _step;
        Assert.True(Until(() => _ride.Over, 30));
        Assert.InRange((_step - begun) * Dt, Numbers.Won.Seconds + Numbers.Sits, Numbers.Won.Seconds + (land ? 14.5 : Numbers.Sits + 0.5));
        Assert.Equal(1, _world.LetGoCalls);
    }

    [Fact]
    public void AtTheSurfaceByTheSecondOfItsLastClipThatItsMakerGivesIt()
    {
        SitsOn();
        Assert.True(Until(() => !_ride.Bucks, 45, Answers));
        var deep = Y;
        Assert.True(deep < -1.8);
        Assert.True(Until(() => _world.States[^1] == Numbers.Won.Id, 1));
        Run(1);
        Assert.InRange(Y, deep, -1.2);
        Run(Numbers.Surfaces - 1);
        Assert.InRange(Y, -Floats - 0.1, -Floats + 0.1);
    }

    [Theory]
    [InlineData(false, ""), InlineData(true, "_to_")]
    public void WithoutTheRightLeanItGoesRoundAndHasToBeWonAgain(bool wrong, string pose)
    {
        SitsOn();
        Action keys = wrong ? AnswersWrong : () => Leans(default);
        Assert.True(Until(() => _ride.Bucking.Phase == BuckPhase.Throwing, 15, keys));
        var (side, bar) = (_ride.Bucking.Now!.Value.Kind, _ride.Bucking.Grip);
        var clip = side == BuckThrow.Right ? "bare_right" : "bare_left";
        Run(Numbers.Kick + 0.1, keys);
        // A piece of the bar more than the air alone takes, no held clip, and the same clip goes on.
        Assert.Equal(bar - Numbers.CostFor(HorseRarity.Common) - (Numbers.Kick + 0.1) / Numbers.AirFor(HorseRarity.Common), _ride.Bucking.Grip, 0.01);
        Assert.Empty(_world.Starts);
        var last = View.Swayed[^1]!.Value;
        Assert.StartsWith(clip + pose, last.Name);
        if (wrong) Assert.EndsWith(side == BuckThrow.Right ? "_to_right" : "_to_left", last.Name);
        Assert.InRange(last.StartsIn, -Numbers.Kick - 0.2, -Numbers.Kick);
        // Stood after all: they need as many as before.
        Assert.True(Until(() => !_ride.Bucks, 45, Answers));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.Equal(Numbers.RollsFor(HorseRarity.Common), _world.Starts.Count);
    }

    [Theory]
    [InlineData((int)HorseRarity.Common), InlineData((int)HorseRarity.Uncommon), InlineData((int)HorseRarity.Rare), InlineData((int)HorseRarity.Epic), InlineData((int)HorseRarity.Legendary)]
    public void EvenOnTheRarestOneRollMayGoRound(int nth)
    {
        var rarity = (HorseRarity)nth;
        SitsOn(rarity);
        var wrong = true;
        Assert.True(Until(() => !_ride.Bucks, 45, () =>
        {
            if (_ride.Bucking.Phase == BuckPhase.Throwing && _ride.Bucking.Into > Numbers.Kick + 0.05) wrong = false;
            if (wrong) Leans(default);
            else Answers();
        }));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.Equal(Numbers.RollsFor(rarity), _world.Starts.Count);
    }

    [Fact]
    public void TheBarIsTheirAirAndGoesByItself()
    {
        SitsOn();
        Run(10, Answers);
        Assert.Equal(1 - (10 - Life.Slides.Until) / Numbers.AirFor(HorseRarity.Common), _ride.Bucking.Grip, 0.02);
        Assert.True(Numbers.AirFor(HorseRarity.Legendary) < Numbers.AirFor(HorseRarity.Common));
        Assert.True(Numbers.RollsFor(HorseRarity.Legendary) > Numbers.RollsFor(HorseRarity.Common));
    }

    [Theory]
    [InlineData((int)HorseRarity.Common, 22, 29), InlineData((int)HorseRarity.Legendary, 18, 24)]
    public void WithoutAirTheWaterTakesThemToTheSideItRolledAndTheySwim(int nth, double least, double most)
    {
        var rarity = (HorseRarity)nth;
        SitsOn(rarity);
        var (seconds, side) = (0.0, BuckThrow.Left);
        Assert.True(Until(() => !_ride.Bucks, 60, () =>
        {
            Leans(default);
            seconds += Dt;
            if (_ride.Bucking is { Phase: BuckPhase.Throwing, Now: { } roll }) side = roll.Kind;
        }));
        Assert.InRange(seconds, least, most);
        Assert.Equal(WildRideEnd.Threw, _ride.End);
        Assert.Equal(1, _drowned);
        var off = side == BuckThrow.Right ? "bare_off_r" : "bare_off_l";
        Assert.True(Until(() => View.Moves.Contains(off), 3), $"no {off}: {string.Join(", ", View.Moves)}");
        // After the roll, not in the middle of it.
        Assert.StartsWith("bare_set", _poses[^2]);
        Assert.True(Until(() => _ride.Over, 8));
        Assert.Equal(1, _world.LetGoCalls);
        Assert.False(_sea.Flying);
    }

    [Fact]
    public void TheWayOffEndsBesideItAsItsMakerHasIt()
    {
        foreach (var (side, sign) in new[] { (MountSide.Left, -1), (MountSide.Right, 1) })
        {
            var way = new SwimOff(Mounts.Find(WildCroc.Key)!, side, Numbers.Off);
            Assert.Equal(2.62, way.Seconds, 2);
            var (first, last) = (way.At(0).Position, way.At(way.Seconds).Position);
            Assert.InRange(first.X, -0.01f, 0.01f);
            Assert.Equal(sign * 1.84, last.X, 2);
            Assert.Equal(0.15, last.Y, 2);
            Assert.Equal(0.16, last.Z, 2);
            Assert.Equal($"bare_off_{(side == MountSide.Left ? 'l' : 'r')}", way.Clip);
        }
    }

    [Fact]
    public void LettingGoWorksAtAnyTimeAndNobodyIsToBlame()
    {
        SitsOn();
        Run(5, Answers);
        _ride.LetsGo = true;
        Assert.True(Until(() => _ride.Over, 5));
        Assert.Equal(1, _world.LetGoCalls);
        Assert.False(_sea.Flying);
        Assert.Equal(0, _drowned);
        Assert.True(_ride.Bucking.Grip > 0.5);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void AKilnThatCannotFlyItLetsThemGetDownAgain(bool none)
    {
        if (none) _world.Depths = null;
        else _sea.Refuses = "no";
        Gets();
        Assert.True(Until(() => _ride.Over, 15));
        Assert.Equal(WildRideEnd.Stopped, _ride.End);
        // Off its back the ordinary way, onto the ground.
        Assert.Equal(0, _world.LetGoCalls);
        Assert.Contains(View.Moves, move => move?.StartsWith("saddle_down_", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void TheSameRollsForTheSameOneAndNeverThreeToOneSide()
    {
        var row = new BaitRow(Life, HorseRarity.Common, Deep, null, null, () => { }, () => { });
        var kind = Numbers.Kind(HorseRarity.Common);
        var first = row.Row(new WildDice(7), kind);
        Assert.Equal(first, row.Row(new WildDice(7), kind));
        Assert.NotEqual(first, row.Row(new WildDice(8), kind));
        Assert.All(first, one => Assert.True(one.Kind is BuckThrow.Left or BuckThrow.Right && one.Seconds == 2.4 && one.Pause == 2.4));
        Assert.DoesNotContain(Enumerable.Range(2, first.Length - 2), i => first[i].Kind == first[i - 1].Kind && first[i].Kind == first[i - 2].Kind);
        // More of them than the longest air is good for.
        Assert.True(first.Length * 4.8 > Numbers.Air.Max() * 2);
    }

    /// <summary>Nobody sits on it without a pose. A timed one on its way out reads the clip's number of the next one: so two timed ones follow each other only as a roll and what it goes on into, in one state.</summary>
    [Fact]
    public void WhateverItShowsWithSomebodyOnItHasARidersPoseThatCanBegin()
    {
        var rider = Mounts.Find(WildCroc.Key)!.Rider;
        foreach (var side in new[] { MountSide.Left, MountSide.Right })
            foreach (var walk in Mounts.Find(WildCroc.Key)!.Times.WalkUps.Where(walk => walk.Round is null))
                Assert.Contains(WildPoses.Up(MountTimes.UpClip(side, walk)), rider.Bare);
        Assert.Empty(rider.Bare.Where(name => RiderRoom.Of(rider.Full(name)) is null));
        SitsOn();
        Assert.True(Until(() => !_ride.Bucks, 45, Answers));
        Assert.True(Until(() => _ride.Over, 20));
        SitsOn(seed: 3);
        Assert.True(Until(() => !_ride.Bucks, 60, AnswersWrong));
        Assert.True(Until(() => _ride.Over, 20));
        var shown = _poses.Where(name => name.StartsWith(WildPoses.Prefix, StringComparison.Ordinal)).ToList();
        Assert.All(shown, name => Assert.Contains(name, rider.Bare));
        Assert.Contains("bare_won", shown);
        Assert.Contains("bare_sit", shown);
        foreach (var (before, after) in shown.Zip(shown.Skip(1)))
        {
            var (one, two) = (RiderRoom.Of(rider.Full(before))!.Value.State, RiderRoom.Of(rider.Full(after))!.Value.State);
            if (!one.Timed || !two.Timed) continue;
            Assert.Equal(one.Name, two.Name);
            Assert.StartsWith(before, after);
        }
        // What follows the climb and the rolls begins when it is asked for.
        Assert.All(new[] { "bare_in", "bare_set", "bare_won", "bare_sit" }, name => Assert.False(RiderRoom.Of(rider.Full(name))!.Value.State.Timed, name));
    }

    /// <summary>"Tame without quick keys": each sign is answered for them, whatever they press, and the ride goes its whole way.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void AnsweredForThemItIsWonThoughTheyPressAllTheWrongKeys(int rarity)
    {
        SitsOn((HorseRarity)rarity, (ulong)rarity + 3);
        _ride.Bucking.Answered = true;
        Assert.True(Until(() => !_ride.Bucks, 60, AnswersWrong));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.True(_ride.Bucking.Decided > 0);
        Assert.Equal(_ride.Bucking.Decided, _ride.Bucking.Rights);
    }
}
