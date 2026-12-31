// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class CoolHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16);
    private sealed class Cliff : FakeWild, IWildHost, IDenGround
    {
        private HorseRules? _shared;
        HorseRules IWildHost.Rules => _shared ??= new(Settings);
        internal TaskCompletionSource<bool>? Waiting;
        internal int Charges = 1, Pours;
        internal Probe Wall = Probe.Yes;
        /// <summary>How far the rock stands out, by the height over the foot.</summary>
        internal Func<double, double> Face = static _ => 0;
        internal DenSite Site = new(new(0, 0, 20), 180, 1, 11, 0, false);
        public bool Dusk { get; set; }
        public bool NearPlace(uint tag, WorldPosition at, double range) => tag == Site.Place;
        public (Probe, WorldPosition, uint) Rock(WorldPosition from, WorldPosition to)
        {
            var face = Face(from.Y - Site.Foot.Y);
            var distance = Site.Out(from) - face;
            if (distance <= 0 || Site.Out(to) >= face) return (Probe.No, default, 0);
            var scale = distance / (distance + face - Site.Out(to));
            return (Wall, new(from.X + scale * (to.X - from.X), from.Y, from.Z + scale * (to.Z - from.Z)), 3445636557);
        }

        public Task<bool> Pour(EntityId player, CoolLife life)
        {
            Pours++;
            if (Charges <= 0) return Task.FromResult(false);
            Charges--;
            return Waiting?.Task ?? Task.FromResult(true);
        }
    }

    // Resolve Kiln's turning capsule and the orders for the pivot, as it does on a tame ride.
    private sealed class GripFlight(FakeWorld world, EntityId animal) : IWallHost
    {
        private FlightVelocity? _order, _pending;
        internal bool Delayed;
        private Quaternion _turn = Quaternion.Identity;
        internal List<(WorldPosition At, Vector3 Facing)> Went { get; } = [];
        internal bool Flying, Refuse;
        internal int Landings;
        internal Func<WorldPosition, Vector3, WorldPosition>? Contact;
        public AirNow Read(RideSnapshot ride) => new(Flying ? AirPlace.Air : AirPlace.Ground, null, default, default, LandNo.None, null, null);
        public string? TakeWall(RideSnapshot ride, Clings how, double height, out bool later)
        {
            later = false;
            if (Refuse) return "no";
            Flying = true;
            return null;
        }
        public bool Grip(RideSnapshot ride, in FlightVelocity order)
        {
            if (Delayed) (_order, _pending) = (_pending, order);
            else _order = order;
            return true;
        }
        internal void Step(double seconds)
        {
            if (!Flying || _order is not { } order) return;
            _order = null;
            var pivot = order.Pivot!.Value;
            var was = WallSense.Add(world.Places[animal], Vector3.Transform(pivot, _turn));
            var travel = WallSense.Delta(order.Place!.Value, was);
            var max = (float)(order.MaxMetresPerSecond!.Value * seconds);
            if (travel.Length() > max) travel = Vector3.Normalize(travel) * max;
            _turn = order.Attitude!.Value;
            world.Yaws[animal] = Math.Atan2(order.Look.X, order.Look.Z) * 180 / Math.PI;
            var feet = WallSense.Add(was, travel - Vector3.Transform(pivot, _turn));
            var facing = Vector3.Transform(Vector3.UnitZ, _turn);
            world.Places[animal] = Contact?.Invoke(feet, facing) ?? feet;
            Went.Add((world.Places[animal], facing));
        }
        public bool Drop(RideSnapshot ride) { Flying = false; return true; }
        public void Landed(RideSnapshot ride) => Landings++;
        public double WaterOver(WorldPosition ground) => 0;
        public void Breathe(EntityId horse) { }
        public string? TakeOff(RideSnapshot ride, out bool later) => throw new NotSupportedException();
        public bool Fly(RideSnapshot ride, in AirOrder order) => throw new NotSupportedException();
    }

    private readonly IDisposable _drafts = TwoMounts.Load();
    private readonly Cliff _field = new();
    private readonly WildHerds _herds;
    private GripFlight? _air;
    private HerdHorse _one = null!;
    private ulong _step;
    private FakeWorld World => _field.World;
    private readonly FakeHeat _fire;
    private static Mount Kind => Mounts.Find("salamander")!;
    private static CoolLife Life => Kind.Wild!.Cools!;
    private WorldPosition At => World.Places[_one.Body];
    private Den Den => _one.Den!;
    private string? Line => _herds.SeenBy(Ann)?.Guide?.Line;
    private string? Prompt => _field.Prompts.GetValueOrDefault(_one.Body).Key;

    public CoolHerdTests()
    {
        World.Fire = _fire = new(World);
        World.CanDrive = World.KnowsFeet = true;
        World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _field.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        _field.LikedBy = (_, _) => 0;
        _field.Land = at =>
        {
            var site = _field.Site;
            return (Probe.Yes, new(at.X, site.Foot.Y + (site.Out(new(at.X, 0, at.Z)) < 0 ? site.Height : 0), at.Z), true);
        };
        Put(default);
        _herds = new(_field, World, null!);
    }

    public void Dispose()
    {
        _herds.Reset();
        _drafts.Dispose();
    }

    private void Put(WorldPosition at, bool crouch = false)
    {
        World.Places[Ann] = at;
        _field.Players[Ann] = new(Ann, 5, at, Sneaks: crouch);
    }

    private void Until(Func<bool> done, double seconds = 5, Vector2 move = default)
    {
        for (var t = 0.0; t < seconds && !done(); t += Dt)
        {
            World.Input.Current = FakeWorld.Keys(_step + 1) with { Move = move };
            (World.Asked, _field.Looked) = (false, 0);
            _herds.Tick(new(++_step, Dt));
            _field.Obey(Dt);
            // FakeWild walks at sea level. Put it back on the bank at the surveyed dens.
            if (_air is { Flying: false } && At.Y == 0) World.Places[_one.Body] = World.GroundAt(At).Item2;
            _air?.Step(Dt);
            World.StepMoves();
            World.SeatAll();
        }
        Assert.True(done(), $"Step {_step}, line {Line}, prompt {_field.Prompts.Values.FirstOrDefault().Key}, {string.Join(", ", _field.Lines)}, born {_field.Born.Count}, at {(_one is null ? null : World.Places.GetValueOrDefault(_one.Body).ToString())}");
    }

    private void Run(double seconds, Vector2 move = default)
    {
        var then = _step + (ulong)Math.Ceiling(seconds / Dt);
        Until(() => _step >= then, seconds + Dt, move);
    }

    private void Visit()
    {
        var asked = _herds.Visit(Ann, 0, Kind);
        Until(() => asked.IsCompleted);
        Assert.Equal("cool/found", asked.Result.Key);
        Until(() => _field.Born.Count > 0);
        _one = _herds.All.Single(h => h.Visits).Horses[0];
        World.SeatBody = _one.Body;
        World.Depths = _air = new(World, _one.Body);
        Run(0.5);
    }

    private void Accept(string key)
    {
        Until(() => Prompt == key);
        _field.Prompts[_one.Body].Accept(Ann);
    }

    private void Approach()
    {
        Visit();
        Put(Den.Site.At(Life.Out + 1.6));
        Until(() => Line == "cool/stone");
        Accept("cool/pour");
        Until(() => Line == "cool/back");
        Put(Den.Site.At(Life.Out + Life.Back + 1));
        Until(() => Line == "cool/settle");
        Until(() => Line == "cool/side", 18);
        Assert.Equal(byte.MaxValue, _fire.Lights[0]);
        Assert.InRange(_fire.Lights[^1]!.Value - 255 * Life.Amber, -4, 4);
        var side = _herds.SeenBy(Ann)!.Value.Guide!.Value.First!.Value;
        Assert.Equal(Life.Beside, Den.Stone.DistanceTo(side), 4);
        Put(Den.Site.At(Life.Out + 3.5), true);
        Until(() => Line == "cool/still");
        Run(2);
        Put(Den.Site.At(Life.Out + 3), true);
        Run(2);
        Assert.Equal("cool/still", Line);
        Until(() => Line == "cool/side");
        Put(Den.Site.At(Life.Out, 0, 1.6), true);
        Run(0.5);
        Assert.Null(Prompt);
        Put(Den.Site.At(Life.Out + 1.6), true);
        Until(() => Line == "cool/belly");
        Until(() => Line == "cool/up");
    }

    private void Sit()
    {
        Accept("prompt/get-on");
        Until(() => _one.Ride is { Bucks: true }, 10);
        Assert.IsType<CoolRider>(_one.Ride!.Run);
    }

    [Fact]
    public void KeyboardFromTheVentToTheStableEvenAfterOverheating()
    {
        Approach();
        Sit();
        Until(() => Line == "cool/down", 15);
        var start = At;
        var sight = _herds.SeenBy(Ann)!.Value;
        Assert.True(sight.Rides);
        Assert.Equal(Den.Seam, sight.Guide!.Value.First);
        Assert.Equal(Den.Puddle, sight.Guide.Value.Second);
        Assert.Contains(_air!.Went, step => step.At.DistanceTo(Den.Shelf) < 0.1);
        Assert.True(_air.Went[^1].Facing.Y < -0.99);
        Until(() => Line == "cool/higher", 12, -Vector2.UnitY);
        Until(() => Line == "cool/return", 35);
        Until(() => Line == "cool/down", 18);
        Assert.InRange(At.DistanceTo(start), 0, 0.6);
        Until(() => Line == "cool/right", 12, -Vector2.UnitY);
        Run(0.5, -Vector2.UnitY);
        Until(() => Line == "cool/stop", 8, Vector2.UnitX);
        Run(1, Vector2.UnitX);
        Assert.Equal("cool/stop", Line);
        Run(Life.Hold - 0.5);
        Assert.Equal("cool/stop", Line);
        Until(() => Line == "cool/pool");
        Assert.InRange(_fire.Lights[^1]!.Value - 255 * Life.Dim, -4, 4);
        Until(() => Line == "cool/pool-right", 5, -Vector2.UnitX);
        Until(() => Line == "cool/pool", 5, Vector2.UnitX);
        Run(0.7, Vector2.UnitX);
        Until(() => Line == "cool/land", 15, -Vector2.UnitY);
        Until(() => _field.TakenIn.Count > 0, 15);
        Assert.Single(_field.TakenIn);
        Assert.InRange(_air!.Went[^1].At.DistanceTo(Den.Pool), 0, Life.Approach);
        Assert.Equal(1, _field.Pours);
        Assert.Equal(1, _air!.Landings);
        Assert.False(_air.Flying);
        Assert.Empty(_field.Prints);
    }

    // The first row's floor, shelf and stop are displaced as recorded on the server, at a place that is no den any more.
    [Theory]
    [InlineData(0, 0.33, 0.03, -0.29)]
    [InlineData(1, 0.30, -0.35, 0)]
    [InlineData(2, 0.80, 0.25, 0)]
    [InlineData(3, 0.55, -0.45, 0)]
    [InlineData(4, 0.40, 0.30, 0)]
    [InlineData(5, 0.65, -0.20, 0)]
    [InlineData(6, 0.75, 0.40, 0)]
    public void TurnsWhereTheRockLetsItStandAndFollowsTheKeysToThePool(int index, double outwards, double height, double sideways)
    {
        var site = _field.Site = Life.Sites[index];
        Put(site.At(13));
        var floor = site.Foot.Y + (index == 0 ? 0.39 : 0);
        var shelf = site.Foot.Y + site.Height + (index == 0 ? 0.66 : 0);
        _field.Land = p => (Probe.Yes, new(p.X, site.Out(new(p.X, 0, p.Z)) < 0 ? shelf : floor, p.Z), true);
        World.GroundAt = p => (Probe.Yes, p with { Y = floor });
        Approach();
        Assert.Equal(site, Den.Site);
        var stop = site.At(-Life.Bank + outwards, shelf - site.Foot.Y + height, sideways);
        _air!.Contact = (p, _) => site.Out(p) < site.Out(stop) ? stop : p;
        Sit();
        Until(() => Line == "cool/down", 25);
        Assert.Contains(_air.Went, step => step.At.DistanceTo(stop) < 0.01 && Vector3.Dot(step.Facing, site.Normal) > 0.99);
        if (index == 0)
        {
            Until(() => Line == "cool/return", 25);
            Until(() => Line == "cool/down", 25);
        }
        Until(() => Line == (site.Side > 0 ? "cool/right" : "cool/left"), 14, -Vector2.UnitY);
        Run(0.5, -Vector2.UnitY);
        Until(() => Line == "cool/stop", 10, site.Side * Vector2.UnitX);
        Until(() => Line == "cool/pool", 8);
        Until(() => Line == "cool/land", 15, -Vector2.UnitY);
        Until(() => _field.TakenIn.Count > 0, 10);
        Assert.Single(_field.TakenIn);
        Assert.Equal(1, _air.Landings);
    }

    [Theory]
    [InlineData("join")]
    [InlineData("rim")]
    [InlineData("down")]
    [InlineData("seam")]
    [InlineData("foot")]
    [InlineData("bank")]
    [InlineData("shelf")]
    [InlineData("lip")]
    public void TheRideCanFinishAgainstUnevenRock(string where)
    {
        // The shelf stands out past the wall: the way down ends straight below its rim.
        if (where == "lip") _field.Face = static up => up > 8 ? -0.5 : 0;
        Approach();
        Sit();
        var site = Den.Site;
        _air!.Contact = (p, facing) => where switch
        {
            "join" when p.Y < 3 && facing.Y > 0.9f && site.Out(p) < 0.55 => site.At(0.55, p.Y, site.Across(p)),
            "rim" when facing.Y > 0.99f && p.Y > Den.Height - 1.6 => p with { Y = Den.Height - 1.6 },
            "down" when facing.Y < -0.95f && p.Y > Den.Height - 2 && site.Out(p) < 0.6 => site.At(0.6, p.Y, site.Across(p)),
            "seam" when site.Across(p) > 1 && site.Out(p) < 0.45 => site.At(0.45, p.Y, site.Across(p)),
            "foot" when facing.Y < -0.99f && p.Y < Life.Clear + 0.6 => p with { Y = Life.Clear + 0.6 },
            "bank" when site.Across(p) > 1 && p.Y < 0.6 => p with { Y = 0.6 },
            // Rock behind the shelf that it trembles against.
            "shelf" when p.Y > Den.Height - 0.1 && site.Out(p) < 0.5 - Life.Bank => site.At(0.5 - Life.Bank + _step % 2 * 0.02, p.Y, site.Across(p)),
            // The game looks for ground up to a quarter of the body's width beside the feet, and puts them back on what it finds within a step's height, as far as they moved.
            "lip" when site.Out(p) < 0.25 && p.Y < Den.Height + 0.04 && p.Y > Den.Height - 0.8 =>
                p with { Y = Math.Min(Den.Height + 0.04, p.Y + Math.Max(At.Y - p.Y, Flat.Of(At).To(Flat.Of(p)))) },
            _ => p,
        };
        _herds.Answers(Ann, true);
        Until(() => Line == "cool/stop", 25);
        Until(() => Line == "cool/pool", 8);
        Until(() => _field.TakenIn.Count > 0, 20);
        Assert.Single(_field.TakenIn);
        Assert.InRange(_air.Went[^1].At.DistanceTo(Den.Pool), 0, Life.Near);
        Assert.Equal(1, _air.Landings);
    }

    // Rock in half-metre cells: ledges stand out, and between two of them the ray looks into a crack where the body has no room.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ItsThickBodyGetsPastLedgesAndCracksInTheWall(int first)
    {
        double[] ledges = [0, 0.5, 0, 0.3, 0.8, 0, 0, 0.6];
        _field.Face = up => up is < 2.5 or > 9 ? 0 : ledges[((int)(up * 2) + first) % ledges.Length] * (up * 2 % 1 > 0.85 ? 0 : 1);
        Approach();
        var site = _field.Site;
        _air!.Contact = (feet, facing) => Math.Abs(Vector3.Dot(facing, site.Normal)) < 0.1f ? Pushed(feet) : feet;
        Sit();
        Until(() => Line == "cool/down", 25);
        for (var t = 0.0; t < 90 && _field.TakenIn.Count == 0; t += Dt)
        {
            var then = _step + 1;
            Until(() => _step >= then, 1, Line switch
            {
                "cool/down" or "cool/pool" => -Vector2.UnitY,
                "cool/higher" => Vector2.UnitY,
                "cool/right" or "cool/pool-right" => Vector2.UnitX,
                "cool/left" or "cool/pool-left" => -Vector2.UnitX,
                _ => default,
            });
        }
        Assert.Single(_field.TakenIn);

        // The end of the capsule next to the rock, pushed out of every cell it touches.
        WorldPosition Pushed(WorldPosition feet)
        {
            const double Low = 0.62, Radius = 0.465;
            double up = feet.Y - site.Foot.Y, middle = site.Out(feet) + Low;
            for (var again = 0; again < 20; again++)
            {
                var (deep, y, z) = (0.0, 0.0, 0.0);
                for (var cell = Math.Floor((up - Radius) * 2) / 2; cell < up + Radius; cell += 0.5)
                {
                    double dy = up - Math.Clamp(up, cell, cell + 0.42), dz = Math.Max(0, middle - _field.Face(cell + 0.2)), off = double.Hypot(dy, dz);
                    if (Radius - off > deep) (deep, y, z) = off > 1e-6 ? (Radius - off, dy / off, dz / off) : (Radius, 0, 1);
                }
                if (deep < 1e-4) break;
                (up, middle) = (up + y * deep, middle + z * deep);
            }
            return site.At(middle - Low, up, site.Across(feet));
        }
    }

    // An order takes effect a step after the reading. Going out over a ledge and in again it still moves in one line.
    [Fact]
    public void ItDoesNotTrembleOnTheWayOverALedge()
    {
        _field.Face = static up => up is > 4 and < 6 ? 0.5 : 0;
        Approach();
        var site = Den.Site;
        _air!.Delayed = true;
        Sit();
        Until(() => Line == "cool/down", 25);
        var outs = _air.Went.Where(step => step.Facing.Y > 0.99).Select(step => site.Out(step.At)).ToArray();
        Assert.True(outs.Max() - outs.Min() > 0.4);
        var steps = outs.Zip(outs.Skip(1), static (a, b) => b - a).Where(static step => Math.Abs(step) > 0.002).ToArray();
        Assert.InRange(steps.Zip(steps.Skip(1)).Count(static two => two.First * two.Second < 0), 0, 3);
    }

    // An order takes effect a step after the reading. That alone is nothing that holds it up.
    [Fact]
    public void OverAFreeRimItDoesNotHop()
    {
        Approach();
        _air!.Delayed = true;
        Sit();
        Until(() => Line == "cool/down", 25);
        Assert.InRange(_air.Went.Max(static step => step.At.Y), Den.Shelf.Y, Den.Shelf.Y + 0.02);
        Assert.InRange(_air.Went.Max(step => Den.Site.Out(step.At) - (step.At.Y > Den.Height - 2 ? 0 : 100)), 0, 0.1);
    }

    [Fact]
    public void AStepBetweenReadingAndMovingStillLeavesTimeToReachTheSeamOnTheTallestWall()
    {
        _field.Settings.Taming.StayingOn = WildDifficulty.Hard;
        _field.Site = Life.Sites.MaxBy(site => site.Height)!;
        Put(_field.Site.At(13));
        World.GroundAt = p => (Probe.Yes, p with { Y = _field.Site.Foot.Y });
        Approach();
        _air!.Delayed = true;
        Sit();
        Until(() => Line == "cool/down", 30);
        Until(() => Line == "cool/right", 13, -Vector2.UnitY);
        Run(0.5, -Vector2.UnitY);
        Until(() => Line == "cool/stop", 8, Vector2.UnitX);
        Until(() => Line == "cool/pool", 8);
        Until(() => Line == "cool/land", 17, -Vector2.UnitY);
        Until(() => _field.TakenIn.Count > 0, 10);
    }

    [Fact]
    public void GettingOffOnRaisedStoneDoesNotLeaveTheNextAttemptWaiting()
    {
        Approach();
        Sit();
        Until(() => Line == "cool/down", 16);
        _air!.Contact = (p, _) => p with { Y = Math.Max(0.6, p.Y) };
        World.GroundAt = p => (Probe.Yes, p with { Y = 0.6 });
        _one.Ride!.LetsGo = true;
        Until(() => _one.Ride is null, 15);
        Put(Den.Site.At(Life.Out + 1.6, 0.6), true);
        Until(() => Prompt == "prompt/get-on");
        Assert.Equal(1, _field.Pours);
        Assert.Empty(_field.TakenIn);
    }

    [Fact]
    public void HangingUnderTheLipIsNotStandingOnTheShelf()
    {
        Approach();
        Sit();
        var site = Den.Site;
        _air!.Contact = (p, _) => site.At(Math.Max(site.Out(p), 0.7 - Life.Bank), Math.Min(p.Y, Den.Height - 0.7), site.Across(p));
        Until(() => _one.Ride is null, 20);
        Assert.DoesNotContain(_air.Went, step => Vector3.Dot(step.Facing, site.Normal) > 0.9);
        Assert.Empty(_field.TakenIn);
    }

    [Fact]
    public void ABlockedClimbStillLetsTheRiderOff()
    {
        Approach();
        Sit();
        _air!.Contact = (p, _) => p with { Y = Math.Min(p.Y, Den.Height / 2) };
        Until(() => _one.Ride is null, 15);
        Assert.Empty(_field.TakenIn);
        Assert.False(_air.Flying);
    }

    [Fact]
    public void EasyAnswersCanFinishTheWholeDescent()
    {
        _field.Settings.Taming.StayingOn = WildDifficulty.Easy;
        Approach();
        Sit();
        _herds.Answers(Ann, true);
        Until(() => _field.TakenIn.Count > 0, 50);
        Assert.Single(_field.TakenIn);
        Assert.Equal(1, _field.Pours);
    }

    /// <summary>Its tail is longer than the way from the wall to where it lets them off: as on a tame one it lies up the rock behind it there, and isn't in it.</summary>
    [Fact]
    public void WhereItLetsThemOffItsTailStillLiesUpTheRock()
    {
        var how = Kind.Clings!;
        Approach();
        Sit();
        Until(() => Line == "cool/down", 15);
        Run(1);
        _one.Ride!.LetsGo = true;
        LiesUpTheRock(() => Line == "cool/up", Den.Stone);

        _field.Settings.Taming.StayingOn = WildDifficulty.Easy;
        Put(Den.Site.At(Life.Out + 1.6), true);
        Sit();
        _herds.Answers(Ann, true);
        LiesUpTheRock(() => _field.TakenIn.Count > 0, Den.Pool);
        Assert.Null(_one.Ride);
        Assert.Equal(how.TailAlong(Den.Site.Out(At)), World.Brakes!.Value, 0.01);

        void LiesUpTheRock(Func<bool> done, WorldPosition where)
        {
            var rider = (CoolRider)_one.Ride!.Run!;
            List<(uint Shows, double? Tail, WorldPosition At)> stands = [];
            var was = false;
            Until(() =>
            {
                // The step in which it lands counts too.
                if (rider is { Rides: true, Up: false } && was) stands.Add((World.Showing, World.Brakes, At));
                was |= rider.Up;
                return done();
            }, 60);
            Assert.True(stands.Count > 5, $"{stands.Count} steps");
            Assert.All(stands, step =>
            {
                Assert.InRange(step.At.DistanceTo(where), 0, how.Length);
                Assert.Equal(HorseClips.IdOf(Legs.Stand), step.Shows);
                Assert.Equal(how.TailAlong(Den.Site.Out(step.At)), step.Tail!.Value, 0.01);
                Assert.InRange(step.Tail.Value, 0.3, 1);
            });
        }
    }

    /// <summary>There is no saddle under them: for each of its clips on the wall they have the pose made on its bare back. A climb goes round for as long as it lasts, the way over an edge is played once, with it.</summary>
    [Fact]
    public void OnItsBareBackTheyGoUpAndDownTheWallWithIt()
    {
        _field.Settings.Taming.StayingOn = WildDifficulty.Easy;
        Approach();
        Sit();
        var rider = (CoolRider)_one.Ride!.Run!;
        List<BarePose> poses = [];
        _herds.Answers(Ann, true);
        Until(() =>
        {
            if (rider.Pose is { } pose && (poses.Count == 0 || poses[^1].Name != pose.Name)) poses.Add(pose);
            return _field.TakenIn.Count > 0;
        }, 50);
        var names = poses.Select(pose => pose.Name).Where(name => name != "bare_climb_idle").ToArray();
        Assert.Equal(["bare_climb_in", "bare_climb", "bare_climb_over", "bare_climb", "bare_climb_in", "bare_sit"], names.SkipWhile(name => name == "bare_sit").Where((name, at) => at == 0 || name != names[at - 1]).ToArray());
        Assert.Contains(poses, pose => pose.Name == "bare_climb_idle");
        // Those that are played once are asked for as its own clip begins.
        Assert.All(poses.Where(pose => pose.Name is "bare_climb_in" or "bare_climb_over"), pose => Assert.InRange(pose.StartsIn, -0.1, 0));
        // What the player's screen was told is the same.
        Assert.Equal(poses.Select(pose => pose.Name).Distinct().Order(), World.Views[^1].Swayed.OfType<BarePose>().Select(pose => pose.Name).Distinct().Order());
        bool Once(string pose) => RiderRoom.Of(Kind.Rider.Full(pose))!.Value.State.Timed;
        Assert.All(new[] { "bare_climb", "bare_climb_idle", "bare_sit" }, pose => Assert.False(Once(pose), pose));
        Assert.All(new[] { "bare_climb_in", "bare_climb_over" }, pose => Assert.True(Once(pose), pose));
    }

    [Fact]
    public void IfTakeOffIsRefusedTheyCanGetOnAgainWithoutAnotherPour()
    {
        Approach();
        _air!.Refuse = true;
        Accept("prompt/get-on");
        Until(() => _field.Lines.Contains("wild/no-way"), 12);
        _air.Refuse = false;
        Put(Den.Site.At(Life.Out + 1.6), true);
        Sit();
        Until(() => Line == "cool/down", 16);
        _one.Ride!.LetsGo = true;
        Until(() => _one.Ride is null, 15);
        Assert.False(_air.Flying);
        Assert.Empty(_field.TakenIn);
        Assert.InRange(At.DistanceTo(Den.Stone), 0, Life.Approach);
        Assert.Equal(1, _field.Pours);
    }

    [Fact]
    public void LosingTheWallLetsThemOffAndTheyCanTryAgain()
    {
        Approach();
        Sit();
        Until(() => Line == "cool/down", 15);
        _field.Wall = Probe.Later;
        Until(() => Line == "cool/safe");
        _field.Wall = Probe.Yes;
        Until(() => Line == "cool/down");
        _field.Wall = Probe.No;
        Until(() => _one.Ride is null);
        Assert.Single(_field.Lines, "wild/no-way");
        Assert.DoesNotContain("ride/not-now", _field.Lines);
        Assert.Empty(_field.TakenIn);
        Assert.False(_air!.Flying);
        Assert.Single(World.Views);
        Assert.True(_one.Plays);
        Assert.Equal(0.5, _one.Play!.Trust(_one.Play.Keeps));
    }

    [Fact]
    public void FindPutsTheMarkWhereTheFirstDenComesUp()
    {
        var site = _field.Site = Life.Sites[0];
        _field.LikedBy = (at, wild) => wild.Cools == Life && at == Life.Home(site) ? 1 : 0;
        var from = site.At(45);
        Put(from);
        var answer = _herds.Seek(Ann, from, Kind).Then;
        Until(() => answer.IsCompleted, 15);
        Assert.Equal(site.At(Life.Out), _field.Pins[Ann].At);
        Until(() => _field.Born.Count > 0);
        Assert.Equal(site.At(Life.Out, 0, -Life.Vent), Assert.Single(_field.Born));
    }

    [Fact]
    public void ItWillNotComeToAFlatField()
    {
        _field.Wall = Probe.No;
        var asked = _herds.Visit(Ann, 0, Kind);
        Until(() => asked.IsCompleted);
        Assert.Equal("cool/no-place", asked.Result.Key);
        Assert.Empty(_field.Born);
    }

    /// <summary>As at the second basalt den: half a metre further out below the seam, and the ground there lower than the stone.</summary>
    [Fact]
    public void TheStainLiesOnTheWallAndThePuddleOnTheRealGroundUnderIt()
    {
        var (site, land) = (_field.Site, _field.Land);
        _field.Face = static up => up < 4 ? 0.5 : 0;
        _field.Land = at => land(at) is var (found, ground, earth) && site.Out(ground) is > 0 and < 2 ? (found, ground with { Y = ground.Y - 0.4 }, earth) : (found, ground, earth);
        Visit();
        var wet = _field.Prints.Where(print => print.Effect == Life.Wet).ToArray();
        Assert.Equal(2, wet.Length);
        var puddle = Assert.Single(wet, print => Vector3.Transform(Vector3.UnitY, print.Turn).Y > 0.99);
        Assert.Equal((0.5 + Life.Drip, Life.Width, site.Foot.Y - 0.4), (Math.Round(site.Out(puddle.At), 4), Math.Round(site.Across(puddle.At), 4), puddle.At.Y));
        var stain = Assert.Single(wet, print => Vector3.Dot(Vector3.Transform(Vector3.UnitY, print.Turn), site.Normal) > 0.99);
        Assert.Equal((0.5, Life.Width, Den.Seam.Y), (Math.Round(site.Out(stain.At), 4), Math.Round(site.Across(stain.At), 4), stain.At.Y));
        // The way the drops run is down the wall. What the rider has to reach stays where it was.
        Assert.True(Vector3.Transform(Vector3.UnitZ, stain.Turn).Y > 0.99);
        Assert.Equal((0.0, Life.Out), (Math.Round(site.Out(Den.Seam), 4), Math.Round(Den.Site.Out(Den.Pool), 4)));
    }

    [Fact]
    public void NightPrintsFadeWithHeightAndLeaveAtDawn()
    {
        Visit();
        Assert.Contains((_one.Body, Life.Hiss), _field.Sounds);
        var vents = ((IWildHost)_field).Rules.Vents;
        var vent = Den.Vent;
        Assert.True(vents.Near(vent, 0.1));
        Assert.DoesNotContain(_field.Prints, p => p.Effect == Life.Print);
        _field.Dusk = true;
        Run(1);
        var marks = _field.Prints.Where(p => p.Effect == Life.Print).ToArray();
        Assert.True(marks.Length >= 6);
        Assert.Equal((int)(Den.Height / Life.TrackStep), marks.Length);
        Assert.All(marks, mark => Assert.InRange(Math.Abs(Den.Site.Out(mark.At) - Life.Offset), 0, 0.01));
        for (int i = 1; i < marks.Length; i++)
        {
            Assert.True(marks[i - 1].At.Y < marks[i].At.Y);
            Assert.True(marks[i - 1].Numbers![0] > marks[i].Numbers![0]);
        }
        var bob = new EntityId(17);
        _field.Players[bob] = new(bob, 6, Den.Site.At(110));
        Run(1);
        Assert.DoesNotContain(_field.Prints, mark => mark.Reached(6));
        _field.Players[bob] = _field.Players[bob] with { At = Den.Site.At(40) };
        Run(1);
        Assert.Equal(marks.Length, _field.Prints.Count(p => p.Effect == Life.Print));
        Assert.All(_field.Prints, mark => Assert.True(mark.Reached(6)));
        _field.Dusk = false;
        Run(1);
        Assert.DoesNotContain(_field.Prints, p => p.Effect == Life.Print);
        _herds.Reset();
        Assert.Empty(_field.Prints);
        Assert.False(vents.Near(vent, 0.1));
        Assert.Null(_fire.Lights[^1]);
    }

    [Fact]
    public void OnePourIsNotChargedTwiceAndASecondPlayerCannotTakeTheRide()
    {
        Visit();
        Put(Den.Site.At(Life.Out + 1.6));
        _field.Waiting = new();
        Until(() => Prompt == "cool/pour");
        var press = _field.Prompts[_one.Body].Accept;
        press(Ann);
        press(Ann);
        Until(() => Line == "cool/pouring");
        var bob = new EntityId(17);
        World.Characters[bob] = new CharacterKey(6, Guid.NewGuid());
        World.Places[bob] = Den.Site.At(Life.Out + 1);
        _field.Players[bob] = new(bob, 6, World.Places[bob]);
        Run(1);
        press(bob);
        Assert.Equal(1, _field.Pours);
        Assert.Null(Prompt);
        Assert.Null(_herds.SeenBy(bob));
        _field.Waiting.SetResult(true);
        Until(() => Line == "cool/back");
        _field.Players[Ann] = _field.Players[Ann] with { Up = false };
        Until(() => Prompt == "cool/pour");
        Assert.Equal(bob, _field.Prompts[_one.Body].Reader);
    }

    [Fact]
    public void EmptyPouchThenASplashThenACleanPour()
    {
        Visit();
        _field.Charges = 0;
        Put(Den.Site.At(Life.Out + 1.6));
        Accept("cool/pour");
        Until(() => _field.Lines.Contains("cool/empty"));
        Assert.Equal(0u, _one.Play!.Keeps);
        int Doused() => _field.Sounds.Count(sound => sound.Cue == Life.Douse);
        Assert.Equal(0, Doused());
        _field.Charges = 2;
        Put(Den.Site.At(Life.Out + 1.6, 0, -Life.Vent));
        Accept("cool/splash");
        Until(() => Line == "cool/steam");
        Assert.Equal(1, Doused());
        Until(() => At.Y > 4);
        Assert.Null(Prompt);
        Until(() => Prompt == "cool/splash", 15);
        Assert.Equal(1, _field.Charges);
        Put(Den.Site.At(Life.Out + 1.6));
        Accept("cool/pour");
        Until(() => Line == "cool/back");
        Assert.Equal((0, 2), (_field.Charges, Doused()));
        Put(Den.Site.At(Life.Leaves + 10));
        Until(() => _one.Play.Keeps == 0);
    }
}
