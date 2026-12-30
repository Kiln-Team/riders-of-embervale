// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// The sky as the game has it: a body there goes exactly as it was told, but not into anything solid, where it loses what goes into it and slides along. What is
/// read of it is a step old, and its velocity one more.
/// </summary>
internal sealed class FakeSky(FakeWorld world, EntityId horse) : IFlightHost
{
    internal AirPlace Place { get; set; } = AirPlace.Ground;
    internal List<AirOrder> Orders { get; } = [];
    internal List<AirPicture> Pictures { get; } = [];
    internal List<(double Y, Vector3 Velocity)> Flown { get; } = [];
    /// <summary>Where each step has brought it, and whether something solid was in its way.</summary>
    internal List<(WorldPosition At, bool Touched)> Ways { get; } = [];
    internal Func<WorldPosition, double> GroundAt { get => world.Floor; set => world.Floor = value; }
    internal string? Refuses { get; set; }
    internal string? RefusesTouchDown { get; set; }
    internal LandNo Site { get; set; }
    /// <summary>What it says of a landing right there, where that isn't the same everywhere.</summary>
    internal Func<WorldPosition, LandNo>? SiteAt { get; set; }
    internal int TakeOffs, TouchDowns, Drops, KeptFlying, Back;
    /// <summary>Orders for a body that was told to stop flying: the game answers them all with "not ready".</summary>
    internal int Late;
    /// <summary>So many steps nothing is decided yet.</summary>
    internal int Later;
    internal EntityId Body => horse;
    private AirOrder _told;
    private AirNow _now;
    private WorldPosition _at;

    public bool PlainLooks { get; set; }
    public RollKey RollKeys { get; set; } = RollKey.Both;
    public AirNow Read(RideSnapshot ride) => _now with { Place = Place, Land = SiteAt?.Invoke(world.Places[horse]) ?? Site };
    /// <summary>The numbers it was last asked to take off with.</summary>
    internal Wings? TookOffWith;
    public string? TakeOff(RideSnapshot ride, Wings how, out bool later)
    {
        TookOffWith = how;
        if (later = Later-- > 0) return "NotReady";
        if (Refuses is { } no) return no;
        TakeOffs++;
        (_at, _told, _met, _stops, _falls) = (world.Places[horse], default, null, 0, 0);
        Place = AirPlace.Air;
        return null;
    }
    /// <summary>Kiln takes no orders for it any more.</summary>
    internal bool TakesNone { get; set; }
    public bool Fly(RideSnapshot ride, in AirOrder order)
    {
        if (TakesNone) return false;
        if (_stops > 0 || _falls > 0)
        {
            Late++;
            return false;
        }
        Orders.Add(order);
        _told = order;
        return true;
    }
    public string? TouchDown(RideSnapshot ride, out LandNo no)
    {
        no = Later-- > 0 ? LandNo.Later : LandNo.Uneven;
        if (no == LandNo.Later) return "Pending";
        if (RefusesTouchDown is { } why) return why;
        if ((SiteAt?.Invoke(_at) ?? Site) is var site && site != LandNo.None)
        {
            no = site;
            return no.ToString();
        }
        // Kiln looks for land and buildings so far down, and sees none of the game's own props.
        if (Rock.Any(r => r.Prop) && _at.Y - Bed(_at) > 32.5)
        {
            no = LandNo.NoGround;
            return "no ground within reach below";
        }
        TouchDowns++;
        (Place, _lands) = (AirPlace.Lands, 0);
        return null;
    }
    private double _lands;
    /// <summary>Something under its feet that nothing tells of holds it over the ground there: it lands and never stands, as in a wood of the game's (lab wood-12).</summary>
    internal Func<WorldPosition, bool>? Holds { get; set; }
    private int _stops;
    private double _falls;
    public bool Drop(RideSnapshot ride)
    {
        if (Place is AirPlace.Ground || Later-- > 0) return false;
        (Drops, Place, _stops) = (Drops + 1, AirPlace.Lands, 2);
        return true;
    }
    public void KeepFlying(RideSnapshot ride) => (KeptFlying, Place, _stops, _falls) = (KeptFlying + 1, AirPlace.Air, 0, 0);
    public void Landed(RideSnapshot ride) => Back++;
    public void Show(EntityId body, in AirPicture picture) => Pictures.Add(picture);
    /// <summary>Land and water are as high as <see cref="GroundAt"/>, and the bed is so much deeper (<see cref="FakeWorld.Lake"/>).</summary>
    private double Bed(WorldPosition at) => GroundAt(at) - world.Lake(at);
    public double WaterOver(WorldPosition ground) => world.Lake(ground) > 0 ? Math.Max(0, GroundAt(ground) - ground.Y) : 0;
    public string? Seen(EntityId body) => null;
    /// <summary>What the rider's own game was told, and how many orders were given before that. With a reason it is a Kiln that can't.</summary>
    internal List<(int Orders, AirLead Lead)> Leads { get; } = [];
    internal string? LeadsNot { get; set; }
    public string? Lead(RideSnapshot ride, in AirLead lead)
    {
        if (LeadsNot is null) Leads.Add((Orders.Count, lead));
        return LeadsNot;
    }

    /// <summary>What else is solid; the ground is always there.</summary>
    /// <param name="At">Metres that a place is inside of it, and straight away from it.</param>
    /// <param name="Up">The body as it is on foot meets it so high above its feet, and is so thick there.</param>
    /// <param name="Prop">One of the game's own: Kiln's look down doesn't see it, but the ray that carries the body does.</param>
    internal sealed record Solid(Func<WorldPosition, (double Inside, Vector3 Away)> At, double Up, double Thick, bool Alive = false, bool Prop = false);
    internal List<Solid> Rock { get; } = [];
    /// <summary>The ground stops the body and leaves its velocity as it was told: nobody knows yet whether the game does that.</summary>
    internal bool HeldByARay { get; set; }
    /// <summary>Whether the game says how high it is.</summary>
    internal bool KnowsGround { get; set; } = true;
    /// <summary>
    /// The game says itself what the body has met: the hardest of a step and nothing that costs less than a tenth of its way, but for the ground under its feet.
    /// And it flies with a shape of its own (LiveFlight's), which turns with it and holds the rider.
    /// </summary>
    internal bool Tells { get; set; }
    private static readonly Vector3[] Trunk = [new(0, 1.5f, 0.1f), new(0, 2, 0.1f), new(0, 2.5f, 0.1f)];
    /// <summary>A game that tells, but whose pegasus keeps the shape it has on foot: a metre wide and high, from so far over its feet. It doesn't lean with it.</summary>
    internal bool Walks { get; set; }
    private static readonly Vector3[] Legs = [.. new[] { 0.545f, 1.045f, 1.545f }.SelectMany(y => Enumerable.Range(0, 12).Select(i => new Vector3(0.5f * MathF.Sin(i * MathF.PI / 6), y, 0.5f * MathF.Cos(i * MathF.PI / 6))).Append(new(0, y, 0)))];
    private double TrunkThick => Walks ? 0 : 0.5;
    /// <summary>The game lets a body stand on what one ray under its middle finds, from a step's height over its feet down to them.</summary>
    private const double StepsUp = 0.55;
    private (double Lifts, Vector3 Away)? Ray(WorldPosition at)
    {
        (double, Vector3)? found = null;
        foreach (var prop in Rock.Where(r => r.Prop))
        {
            if (prop.At(at with { Y = at.Y + StepsUp }).Inside > 0) continue;
            for (var up = StepsUp; up >= -0.01; up -= 0.01)
            {
                var (inside, away) = prop.At(at with { Y = at.Y + up });
                if (inside < 0) continue;
                if (!(found?.Item1 >= up)) found = (Math.Max(0, up), away);
                break;
            }
        }
        return found;
    }
    /// <summary>A ball of leaves, or a boulder.</summary>
    internal void Ball(double x, double y, double z, double thick) => Rock.Add(new(p =>
    {
        var away = new Vector3((float)(p.X - x), (float)(p.Y - y), (float)(p.Z - z));
        var far = away.Length();
        return (thick - far, far < 1e-3 ? Vector3.UnitY : away / far);
    }, 0, 0, Prop: true));
    /// <summary>Its body for the game: so high.</summary>
    internal double Tall => Tells ? 3 : 1;
    /// <summary>Metres that the body is still inside of something once the last step is over.</summary>
    internal double Stuck { get; private set; }
    private Vector3 _real;
    private AirMet? _met;
    private ulong _steps;
    /// <summary>The step of <see cref="Flown"/> in which it went into something for the first time.</summary>
    internal int Struck { get; set; } = -1;

    internal void Roof(Func<WorldPosition, double> at) => Rock.Add(new(p => (p.Y - at(p), -Vector3.UnitY), 1, 0));
    internal void Wall(double x, double z, double facing, bool alive = false) => Rock.Add(new(p =>
    {
        var away = new Vector3((float)Math.Sin(facing * Math.PI / 180), 0, (float)Math.Cos(facing * Math.PI / 180));
        return (-((p.X - x) * away.X + (p.Z - z) * away.Z), away);
    }, 0, 0.5, alive));

    private static WorldPosition Off(WorldPosition at, Vector3 way, double far = 1) => new(at.X + way.X * far, at.Y + way.Y * far, at.Z + way.Z * far);
    /// <summary>How deep this body is in the ground (-1) or in one of the rocks.</summary>
    private (double Inside, Vector3 Away) Meets(int rock, WorldPosition at, Quaternion turned) => Meets(rock, at, turned, out _);
    private (double Inside, Vector3 Away) Meets(int rock, WorldPosition at, Quaternion turned, out WorldPosition where)
    {
        where = at;
        Func<WorldPosition, (double Inside, Vector3 Away)> solid = rock < 0 ? Floor : Rock[rock].At;
        var most = rock < 0 ? Floor(at) : (Inside: double.NegativeInfinity, Away: Vector3.UnitY);
        if (rock >= 0 && !Tells)
        {
            var (inside, away) = solid(at with { Y = at.Y + Rock[rock].Up });
            return (inside + Rock[rock].Thick, away);
        }
        if (Tells)
            foreach (var ball in Walks ? Legs : Trunk)
            {
                var middle = Off(at, Walks ? ball : Vector3.Transform(ball, turned));
                var (inside, away) = solid(middle);
                if (inside + TrunkThick > most.Inside) (most, where) = ((inside + TrunkThick, away), Off(middle, away, -TrunkThick));
            }
        return most;
    }

    private (double Inside, Vector3 Away) Floor(WorldPosition at)
    {
        var away = Vector3.Normalize(new Vector3((float)(Bed(at with { X = at.X - 0.5 }) - Bed(at with { X = at.X + 0.5 })), 1, (float)(Bed(at with { Z = at.Z - 0.5 }) - Bed(at with { Z = at.Z + 0.5 }))));
        return ((Bed(at) - at.Y) * away.Y, away);
    }

    internal bool Has => Place is not AirPlace.Ground;
    /// <summary>Where its feet are once the last step is over.</summary>
    internal WorldPosition Now => _at;

    /// <summary>One step of the game for a body in the air: the mod sees where it is as the step begins, and what it orders then counts in the next one.</summary>
    internal void Step(double seconds)
    {
        // The game moves a body for no longer than that in one step.
        seconds = Math.Min(seconds, 0.05);
        var (at, order) = (_at, _told);
        _told = default;
        if (_stops > 0 && --_stops == 0) _falls = 1e-3;
        if (_falls > 0)
        {
            // Nobody flies it any more: it swims, stands or falls.
            order = new AirOrder(new Vector3(0, -(float)(_falls += 25 * seconds), 0), default, null);
            if (world.Lake(at) >= FakeWorld.FloatsFrom && at.Y <= GroundAt(at) - FakeWorld.FloatsFrom + 0.3 || Floor(at).Inside > -0.05 || Ray(at) is not null)
            {
                (Place, world.Places[horse], _falls) = (AirPlace.Ground, at, 0);
                return;
            }
            Place = AirPlace.Falls;
        }
        // The wind of a storm is added for the way alone: of the body's velocity nothing is told of it.
        var goes = order.Velocity + (world.Gale?.Invoke(at, order.Velocity) ?? default);
        var to = new WorldPosition(at.X + goes.X * seconds, at.Y + goes.Y * seconds, at.Z + goes.Z * seconds);
        var (real, feet) = (order.Velocity, false);
        var turned = order.Attitude ?? Quaternion.CreateFromAxisAngle(Vector3.UnitY, order.Look == default ? 0 : MathF.Atan2(order.Look.X, order.Look.Z));
        AirMet? hardest = null;
        _steps++;
        for (var round = 0; round < 3; round++)
            for (var i = -1; i < Rock.Count; i++)
            {
                var treads = i < 0 && Floor(to).Inside >= 0;
                var (inside, away) = Meets(i, to, turned, out var where);
                feet |= treads;
                if (inside <= 0) continue;
                to = Off(to, away, inside);
                if (i >= 0 || !HeldByARay) real -= Math.Min(0, Vector3.Dot(real, away)) * away;
                var hits = -Vector3.Dot(order.Velocity, away);
                if (hits > (treads ? 0 : 0.1 * order.Velocity.Length()) && !(hardest?.Hits >= hits)) hardest = new AirMet(away, hits, i >= 0 && Rock[i].Alive, i >= 0 && Rock[i].Prop ? "Prop" : "Terrain", _steps, where);
            }
        // Too narrow between two of them: it doesn't get in there at all.
        if (Enumerable.Range(0, Rock.Count).Any(i => Rock[i].Prop && Meets(i, to, turned).Inside > 0.01)) to = at;
        if (Ray(to) is { } ray)
        {
            (to, feet) = (to with { Y = to.Y + ray.Lifts }, true);
            real -= Math.Min(0, Vector3.Dot(real, ray.Away)) * ray.Away;
            var hits = -Vector3.Dot(order.Velocity, ray.Away);
            if (hits > 0 && !(hardest?.Hits > hits)) hardest = new AirMet(ray.Away, hits, false, "Prop", _steps, to);
        }
        if (Holds?.Invoke(to) == true && to.Y < GroundAt(to) + 0.8) (to, feet) = (to with { Y = GroundAt(to) + 0.8 }, false);
        // Nothing that would end the landing comes under its feet.
        if (Place == AirPlace.Lands && _stops == 0 && !feet && Rock.Any(r => r.Prop) && (_lands += seconds) > 5) Place = AirPlace.Air;
        if (hardest is not null && Struck < 0) Struck = Flown.Count;
        Stuck = Enumerable.Range(-1, Rock.Count + 1).Max(i => Meets(i, to, turned).Inside);
        (world.Places[horse], _at) = (at, to);
        if (order.Look != default) world.Yaws[horse] = Math.Atan2(order.Look.X, order.Look.Z) * 180 / Math.PI;
        Flown.Add((to.Y - GroundAt(to), order.Velocity));
        Ways.Add((to, hardest is not null));
        _now = new AirNow(Place, KnowsGround ? at.Y - Bed(at) : null, _real, order.Velocity, Site, null, null, Tells ? _met : null);
        (_real, _met) = (real, hardest ?? _met);
        if (!feet || Place != AirPlace.Lands || _stops > 0) return;
        (Place, world.Places[horse]) = (AirPlace.Ground, to);
    }
}

/// <summary>Whole rides on a pegasus: up, about and down again, and everything that can end them.</summary>
public class FlightTests : IDisposable
{
    private static Reins Reins => Mounts.Default.Reins;
    /// <summary>The pegasus's numbers and looks, as its file has them: what these tests expect by.</summary>
    private protected static Wings Wings => Mounts.Of("pegasus").Air!.Wings;
    private protected static AirLooks AirLooks => Mounts.Of("pegasus").Air!.Looks;

    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private protected static readonly EntityId Rider = new(16), Horse = new(2048);
    private const PlayerInputButtons Jump = PlayerInputButtons.Jump, Sneak = PlayerInputButtons.Sneak, Sprint = PlayerInputButtons.Sprint;

    private protected readonly FakeWorld _world = new() { SeatBody = Horse, CanDrive = true, KnowsFeet = true };
    private protected readonly FakeSky _sky;
    private readonly SaddleCoordinator _saddle;
    private readonly HorseWind _wind = new(Mounts.Default.Gaits);
    private protected readonly Moments _moments = new();
    private readonly List<string> _left = [];
    private readonly Worn? _worn;
    private PlayerInputButtons _held;
    private ulong _step;
    private protected double _yaw, _pitch = Wings.LevelLook, _dt = 1 / 60.0;

    public FlightTests() : this(tells: false) { }

    private protected FlightTests(bool tells, Worn? worn = null)
    {
        _worn = worn;
        // Off for whoever doesn't ask for it: what loses nothing here loses nothing even so.
        _world.Rules.CrashHarm = true;
        _world.Characters[Rider] = Owner;
        _world.Places[Horse] = new(0, 0, 0);
        _world.SetHealth(Horse, 500, 500);
        _sky = new FakeSky(_world, Horse) { Tells = tells };
        _world.Sky = _sky;
        _saddle = new SaddleCoordinator(_world, new SaddleCombatEngine(_world), null!) { WindOf = _ => _wind };
        _saddle.LeftInTheAir += _ => _left.Add("air");
        _saddle.Dismounted += _ => _left.Add("ground");
        Mount("pegasus");
    }

    public void Dispose() => _moments.Dispose();

    private void Mount(string livery, HorseGifts? gifts = null, Func<CareFactors>? care = null)
    {
        _saddle.Offer(new HorseBody(Horse, Owner, default, livery, gifts, Worn: _worn, Care: care));
        _world.Press(Rider, Horse);
        _world.SeatAll();
        Go(0.6);
    }

    /// <summary>The wind of a dragon's storm drives it aside and back; it is no wall, and it flies as in still air: not one of its orders is another.</summary>
    [Theory]
    [InlineData(4.5f, 0)]
    [InlineData(0, -4.5f)]
    [InlineData(-3, 3)]
    public void AStormsWindIsNoWallInTheAir(float x, float z)
    {
        using FlightTests still = new();
        List<AirOrder> Flies(FlightTests one, bool blows)
        {
            one.Up(20);
            var before = one._sky.Orders.Count;
            if (blows) one._world.Gale = (_, _) => new(x, 0, z);
            one.Go(2);
            one.Go(3, 1);
            one.Go(2, 1, 1, Sprint);
            one.Go(1.5, -1);
            return [.. one._sky.Orders.Skip(before)];
        }
        var (calm, storm) = (Flies(still, false), Flies(this, true));
        Assert.True(_world.Places[Horse].DistanceTo(still._world.Places[Horse]) > 20);
        Assert.DoesNotContain(Notes, n => n.Contains("met something", StringComparison.Ordinal));
        Assert.Empty(_moments.Crashes);
        Assert.Equal(calm.Select(o => o.Velocity), storm.Select(o => o.Velocity));
    }

    private protected Ride Ride => _saddle.Rides.Single();
    private protected StableReply Lean() => _saddle.SwitchLead(Rider);
    private protected double Y => _world.Places[Horse].Y;
    private Quaternion Heading() => Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(_sky.Orders[^1].Look.X, _sky.Orders[^1].Look.Z));
    private protected IEnumerable<string> Notes => _world.Notes.Where(n => n.StartsWith("Pegasus", StringComparison.Ordinal));

    /// <param name="hold">Keys that are down all the time; one that wasn't is pressed in the first step.</param>
    private protected void Go(double seconds, float forward = 0, float side = 0, PlayerInputButtons hold = 0, Func<bool>? until = null)
    {
        for (var i = 0; i < (int)Math.Round(seconds / _dt) && until?.Invoke() != true; i++)
        {
            var pressed = hold & ~_held;
            _held = hold;
            _step++;
            var (yaw, pitch) = (_yaw * Math.PI / 180, _pitch * Math.PI / 180);
            _world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, new Vector2(side, forward),
                new Vector3((float)(Math.Sin(yaw) * Math.Cos(pitch)), (float)Math.Sin(pitch), (float)(Math.Cos(yaw) * Math.Cos(pitch))), hold, pressed, 0);
            if (_sky.Has) _sky.Step(_lags ?? _dt);
            else _world.Obey(Horse, _dt);
            if (_lags is not null) _lags = _dt;
            _saddle.Tick(new SaddleTick(_step, _dt));
            _wind.EndStep(_dt, WindRules.Of(_world.Rules));
            _world.StepMoves();
        }
    }

    private void Tap(PlayerInputButtons key, PlayerInputButtons hold = 0, float forward = 0)
    {
        Go(0.1, forward, hold: hold | key);
        Go(_dt, forward, hold: hold);
    }

    /// <summary>Its bar at this share, and its wings can't work if that is too little.</summary>
    private protected void Bar(double share)
    {
        _wind.Fly(1, new AirEffort(1000, 0, true), WindRules.Of(_world.Rules), Wings.Normal.Back);
        _wind.Fly(1e-3, new AirEffort(0, share * 12, false), WindRules.Of(_world.Rules), Wings.Normal.Back);
    }
    private protected double Share => _wind.Share;

    private void Rested() => _wind.Fly(1, new AirEffort(0, 40, false), WindRules.Of(_world.Rules));

    /// <summary>Up from a stand, and on until it flies about so high, with a full bar.</summary>
    private protected void Up(double height)
    {
        Go(2.2, hold: Jump);
        _pitch = 40;
        Go(25, 1, hold: Sprint, until: () =>
        {
            Rested();
            return Y >= height - 4;
        });
        _pitch = Wings.LevelLook;
        Go(2, 1, until: () => Math.Abs(_sky.Orders[^1].Velocity.Y) < 1);
        Go(6, 1, until: () => Ride.Flight!.Wings.Speed <= Wings.Powered);
        Assert.InRange(Y, height * 0.8, height + 12);
    }

    /// <summary>In the air their clips are made on the bare back and hold them lower by themselves, so their place is that of the saddle; aiming, and on the ground, it is the lower one. It goes from one to the other
    /// over some steps.</summary>
    [Fact]
    public void OnABareBackTheirPlaceGoesWithTheClipTheyAreIn()
    {
        using FlightTests bare = new(false, new Worn(null) { Bare = true });
        var times = Mounts.Of("pegasus").Times;
        Assert.Equal(times.Bare, bare._world.Boarded[^1].Offset.Position);
        bare._world.CanMoveRiders = true;
        bare._world.Riding[Rider] = bare._world.Boarded[^1].Offset;
        Vector3 Sits() => bare._world.Riding[Rider].Position;
        bare.Up(20);
        Assert.Equal(times.Seat.Position, Sits());
        bare._world.Views[^1].Aims = true;
        List<Vector3> way = [Sits()];
        for (var i = 0; i < 40; i++)
        {
            bare.Go(bare._dt, 1);
            way.Add(Sits());
        }
        Assert.Equal(times.Bare, way[^1]);
        Assert.All(way.Skip(1).Zip(way), step => Assert.InRange((step.First - step.Second).Length(), 0, 0.01));
        bare._world.Views[^1].Aims = false;
        bare.Go(1, 1);
        Assert.Equal(times.Seat.Position, Sits());
        // Under a saddle nothing of it moves.
        _world.CanMoveRiders = true;
        Up(20);
        Assert.All(_world.Way, place => Assert.Equal(times.Seat.Position, place.Position));
    }

    // ---------------------------------------------------------------------------------------------------------- taking off

    [Fact]
    public void ATapOfJumpIsAJumpAndHeldItTakesOff()
    {
        Go(0.1, hold: Jump);
        Go(1.5);
        Assert.Contains("Jumped", _moments.Names);
        Assert.Equal((0, 0), (_sky.TakeOffs, Y));
        Go(0.15, hold: Jump);
        Assert.Equal(0, _sky.TakeOffs);
        Go(0.1, hold: Jump);
        Assert.Equal(1, _sky.TakeOffs);
        // The clip crouches first: its hooves leave the ground when it says so.
        Assert.Equal(AirLook.TakeOff, _sky.Pictures[0].Look);
        Go(0.5);
        Assert.Equal(0, Y, 0.02);
        Go(1.2);
        Assert.InRange(Y, 2, 6);
        Go(1.5);
        Assert.InRange(Y, 6, 14);
        Assert.True(Ride.Flight!.Wings.Level > 5);
        Assert.InRange(_wind.Share, 0.84, 0.86);
        Assert.Equal(["saddle_air_takeoff"], _world.Views[^1].Flown.Take(1));
        Assert.Contains(Notes, n => n.Contains("takes off from a stand"));
    }

    /// <summary>The gift for stamina counts up there as it does at a gallop.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TheSameTakeOffCostsAPegasusWithMoreStaminaLess(double stamina)
    {
        var gifts = HorseGifts.Average with { Stamina = stamina, Flight = 0.5 };
        Again(gifts);
        Go(0.3, hold: Jump);
        Go(0.5);
        Assert.Equal(1, _sky.TakeOffs);
        Assert.Equal(1 - Wings.TakeOffTakes / (_world.Rules.GallopSeconds * HorseNumbers.Of(gifts).Stamina), _wind.Share, 0.01);
    }

    /// <summary>With little stamina on a server where horses tire fast the whole bar is less than a take-off takes. Rested it goes up all the same.</summary>
    [Fact]
    public void ARestedOneAlwaysTakesOff()
    {
        _world.Rules.GallopSeconds = 5;
        Again(HorseGifts.Average with { Stamina = 0, Flight = 0.5 });
        Assert.True(WindRules.Of(_world.Rules, Ride.Horse.Numbers).Lasts < Wings.TakeOffTakes);
        Go(0.3, hold: Jump);
        Go(0.5);
        Assert.Equal(1, _sky.TakeOffs);
        Assert.DoesNotContain("air/winded", _world.KeysTold(Rider));
    }

    [Fact]
    public void CareChangesFlightSpeedWithoutLandingOrChangingTheNextMount()
    {
        _saddle.Withdraw(Horse);
        Go(0.1);
        var care = new CareRecord { Rested = 0.65 };
        _world.Rules.MountsNeedCare = true;
        _world.Rules.HorsesTire = false;
        Mount("pegasus", HorseGifts.Average, () => CareRecord.FactorsOf(care, _world.Rules.Care));
        Up(30);
        var speed = Wings.Boosted;
        Go(6, 1, hold: Sprint);
        Assert.Equal(speed, Ride.Flight!.Wings.Speed, 0.3);
        care.Rested = 0;
        Go(6, 1, hold: Sprint);
        // Excess speed carries over, just as after a dive. Brake to a hover to measure the new limit from below.
        Assert.InRange(Ride.Flight.Wings.Speed, speed * 0.7, speed - 1);
        Go(4, -1, hold: Sprint);
        Assert.True(Ride.Flight.Wings.Hovers);
        // The first wing stroke adds speed above the limit too. Let that extra speed bleed off.
        Go(30, 1, hold: Sprint);
        Assert.Equal(speed * 0.7, Ride.Flight.Wings.Speed, 0.3);
        _world.Rules.MountsNeedCare = false;
        Go(6, 1, hold: Sprint);
        Assert.Equal(speed, Ride.Flight.Wings.Speed, 0.3);
        Assert.Equal(speed, Wings.Boosted);
    }

    private void Again(HorseGifts gifts)
    {
        _saddle.Withdraw(Horse);
        Go(0.1);
        Mount("pegasus", gifts);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void OutOfAGallopItGoesOnWithItsSpeed(int every)
    {
        _dt = every / 60.0;
        Go(3, 1, hold: Sprint);
        var from = _world.Places[Horse];
        Go(0.6, 1, hold: Sprint | Jump);
        Assert.Equal(1, _sky.TakeOffs);
        Assert.Contains(Notes, n => n.Contains("out of a leap"));
        Go(1.5, 1, hold: Sprint);
        var to = _world.Places[Horse];
        Assert.True(to.Z - from.Z > 2.1 * 11, $"{to.Z - from.Z:0.0} m");
        Assert.True(Y > 5, $"{Y:0.0} m");
        Assert.True(_sky.Flown.Min(f => new Vector2(f.Velocity.X, f.Velocity.Z).Length()) > 10);
        // The wings are thrown up out of the leap, press from .16 to .64 s and flap on; and it never comes down in between.
        Assert.StartsWith("LeapFly Flap", Looks(0));
        var over = AirLooks.Of(AirLook.LeapFly).GoOverAt;
        Assert.InRange(_sky.Pictures.Count(p => p.Look == AirLook.LeapFly) * _dt, over - 0.01, over + _dt + 0.01);
        Assert.Equal("saddle_air_leap", _sky.Pictures[0].Seat);
        var ups = _sky.Orders.Take((int)(1.5 / _dt)).Select(o => (double)o.Velocity.Y).ToArray();
        Assert.True(ups.Min() > 0, $"{ups.Min():0.0} m/s");
        Assert.InRange(Array.IndexOf(ups[(int)(0.2 / _dt)..], ups[(int)(0.2 / _dt)..].Max()) * _dt + 0.2, 0.4, 0.8);
    }

    /// <summary>The view of its rider is pushed as it leaves the ground, with each stroke of its wings, and as its hooves touch; and by nothing else.</summary>
    [Fact]
    public void ItsStrokesTakeOffsAndLandingsPushTheView()
    {
        var pushes = _world.Views[^1].Pushes;
        Go(0.4, hold: Jump);
        Assert.Empty(pushes);                                                                // it still crouches
        Go(1.8);
        Assert.Equal((AirPush.TakesOff, 0), Assert.Single(pushes));
        Up(25);
        pushes.Clear();
        Go(3, 1);
        Assert.Empty(pushes);
        Tap(Jump, forward: 1);
        Go(1, 1);
        Assert.Equal((AirPush.Beats, Wings.PressesFrom), Assert.Single(pushes));
        Go(2, -1, hold: Sprint);
        pushes.Clear();
        Tap(Sneak);
        Go(30, until: () => !Ride.Up);
        Assert.Equal((AirPush.Lands, 0), Assert.Single(pushes));
        pushes.Clear();
        Go(1);
        Go(3, 1, hold: Sprint);
        Go(0.6, 1, hold: Sprint | Jump);
        Assert.Equal((AirPush.TakesOff, Wings.LeapPresses), Assert.Single(pushes));
    }

    /// <summary>Not even the brake cuts the first beat off, and the simple looks flap at once.</summary>
    [Fact]
    public void TheBeatOutOfTheLeapIsShownToItsEnd()
    {
        Go(3, 1, hold: Sprint);
        Go(0.5, 1, hold: Sprint | Jump, until: () => Ride.Up);
        Go(2, -1);
        Assert.StartsWith("LeapFly Flap", Looks(0));
        Assert.True(_sky.Pictures.Count(p => p.Look == AirLook.LeapFly) * _dt > 0.79);
    }

    /// <summary>With a tenth of the bar it goes up, tired as it may be, and has something left for its wings.</summary>
    [Fact]
    public void LittleBreathIsEnoughToTakeOff()
    {
        _wind.Fly(1, new AirEffort(25, 0, true), WindRules.Of(_world.Rules));
        _wind.Fly(1, new AirEffort(0, 0.12 * 12, false), WindRules.Of(_world.Rules));
        Assert.True(_wind.Spent);                                                            // too tired to gallop
        Go(0.4, hold: Jump);
        Assert.Equal(1, _sky.TakeOffs);
        Assert.Empty(_world.Told);
        Assert.False(_wind.Spent);
        Assert.InRange(_wind.Share, 0.04, 0.09);
        Go(2);
        Assert.True(Y > 3, $"{Y:0.0} m");
    }

    /// <summary>
    /// Sprint and forward: one strong stroke at once, out of a glide and in the middle of a beat, and the push, the view and the wings come together. As
    /// long as the keys are held there is no other.
    /// </summary>
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 4)]
    public void ABoostBeginsWithOneStroke(bool flaps, int every)
    {
        Up(120);
        _dt = every / 60.0;
        Go(6, until: () => Ride.Flight!.Wings.Speed < 15);
        if (flaps) Go(1.3, 1, hold: Jump);
        Go(flaps ? 0.4 : 0);
        Rested();
        _world.Views[^1].Pushes.Clear();
        var from = _sky.Pictures.Count;
        Go(3, 1, hold: Sprint);
        var looks = _sky.Pictures[from..].Select(p => p.Look).ToArray();
        var began = Array.FindIndex(looks, l => AirLooks.Boosts(l));
        Assert.InRange(began * _dt, 0, 0.5);
        var (push, after) = Assert.Single(_world.Views[^1].Pushes);
        Assert.Equal(AirPush.Boosts, push);
        // The push of the model is hardest as the wings of that look press, and the view goes with it.
        var presses = began * _dt + AirLooks.BoostPressesAt(looks[began]);
        Assert.Equal(presses, after + Wings.StrokeHalf, 0.1 + _dt);
        var speeds = _sky.Orders[^looks.Length..].Select(o => (double)o.Velocity.Length()).ToArray();
        var pushes = speeds.Zip(speeds.Skip(1), (a, b) => b - a).ToArray();
        Assert.Equal(presses, Array.IndexOf(pushes, pushes.Max()) * _dt, 0.2 + _dt);
        Assert.True(Ride.Flight!.Wings.Boosts);
    }

    [Fact]
    public void TheSimpleLooksFlapOutOfTheLeap()
    {
        _sky.PlainLooks = true;
        Go(3, 1, hold: Sprint);
        Go(0.5, 1, hold: Sprint | Jump, until: () => Ride.Up);
        Go(1, 1, hold: Sprint);
        Assert.DoesNotContain(_sky.Pictures, p => p.Look == AirLook.LeapFly);
    }

    [Fact]
    public void ItStaysDownWithoutBreathOrLeave()
    {
        _wind.Fly(1, new AirEffort(23.5, 0, true), WindRules.Of(_world.Rules));
        Go(0.4, hold: Jump);
        Assert.Contains("air/winded", _world.KeysTold(Rider));
        Go(1);
        Assert.Contains("Jumped", _moments.Names);
        Rested();
        _sky.Refuses = "NotReady";
        Go(0.4, hold: Jump);
        Go(1);
        Assert.Equal(0, _sky.TakeOffs);
        Assert.Equal(2, Notes.Count(n => n.Contains("take-off refused")));
        Assert.Contains(Notes, n => n.Contains("NotReady"));
    }

    /// <summary>Kiln says "not yet" now and then: that is no refusal, and nobody hears of it.</summary>
    [Fact]
    public void NotYetIsAskedAgain()
    {
        _sky.Later = 5;
        Go(0.4, hold: Jump);
        Assert.Equal(1, _sky.TakeOffs);
        Up(10);
        Tap(Sneak);
        Go(20, until: () => Ride.Flight!.Part == FlightPart.SetsDown);
        _sky.Later = 6;
        Go(5, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Equal(1, _sky.TouchDowns);
        Assert.DoesNotContain(Notes, n => n.Contains("refused") || n.Contains("can't") || n.Contains("NotReady") || n.Contains("Pending"));
        Assert.Empty(_world.Told);
    }

    /// <summary>On a Kiln that can't let players fly, a pegasus is a horse; and no other horse ever flies.</summary>
    [Theory]
    [InlineData("pegasus", false)]
    [InlineData("bay", true)]
    public void EveryOtherRideGetsTheOrdersItAlwaysDid(string livery, bool sky)
    {
        List<HandlingOrder> Ridden(string coat, bool flies)
        {
            var world = new FakeWorld { SeatBody = Horse, CanDrive = true };
            world.Characters[Rider] = Owner;
            world.Places[Horse] = new(0, 0, 0);
            world.SetHealth(Horse, 500, 500);
            if (flies) world.Sky = new FakeSky(world, Horse);
            var saddle = new SaddleCoordinator(world, new SaddleCombatEngine(world), null!);
            saddle.Offer(new HorseBody(Horse, Owner, default, coat));
            world.Press(Rider, Horse);
            world.SeatAll();
            var (random, held) = (new Random(7), (PlayerInputButtons)0);
            var (move, hold) = (Vector2.Zero, (PlayerInputButtons)0);
            for (ulong step = 1; step < 3000; step++)
            {
                if (step % 25 == 0) (move, hold) = (new(random.Next(-1, 2), random.Next(-1, 2)), (random.Next(3) == 0 ? Jump : 0) | (random.Next(2) == 0 ? Sprint : 0));
                world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, step, step, move, Vector3.UnitZ, hold, hold & ~held, 0);
                held = hold;
                world.Obey(Horse, 1 / 60.0);
                saddle.Tick(new SaddleTick(step, 1 / 60.0));
            }
            return world.Driven;
        }
        var plain = Ridden("bay", false);
        Assert.True(plain.Count > 2900 && plain.Count(o => o.Jump) > 10);
        var other = Ridden(livery, sky);
        if (livery == "bay") Assert.Equal(plain, other);
        else
        {
            // It sets off with a push of its own (handling.momentum), and is a horse in everything else.
            Assert.True(other.Count > 2900 && other.Count(o => o.Jump) > 10);
            // In a jump an order flies too: no longer than a horse does.
            Assert.InRange(other.Count(o => o.Flies), 0.8 * plain.Count(o => o.Flies), 1.2 * plain.Count(o => o.Flies));
            Assert.InRange(other.Max(o => o.Speed), 0.9 * plain.Max(o => o.Speed), 1.1 * plain.Max(o => o.Speed));
        }
    }

    // -------------------------------------------------------------------------------------------------------- coming down

    [Theory]
    [InlineData(1, 12)]
    [InlineData(1, 45)]
    [InlineData(4, 20)]
    public void ATapOfSneakSetsItDownOnItsFeet(int every, double height)
    {
        _dt = every / 60.0;
        Up(height);
        Tap(Sneak);
        Assert.Equal(FlightPart.ComesDown, Ride.Flight!.Part);
        Go(20, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Equal((1, 1, 0.0), (_sky.TouchDowns, _sky.Back, Y));
        // Its feet touch softly, and the clip is where it counts on.
        var touch = _sky.Flown.FindIndex(200 / every, f => f.Y <= 0.001);
        Assert.InRange(_sky.Flown[touch].Velocity.Y, -1.2, 0);
        Assert.InRange(_sky.Flown.Min(f => f.Velocity.Y), -10, 0);
        Go(1);
        Assert.Equal(Legs.Stand, _world.Shows[^1]);
        Assert.Null(_world.Views[^1].Flown[^1]);
        Assert.Single(_saddle.Rides);
        // On its feet the same key gets off.
        Go(0.6);
        Tap(Sneak);
        Go(0.2);
        Assert.Empty(_saddle.Rides);
        Assert.Equal((1, 0), (_world.EndCalls, _world.LetGoCalls));
        Assert.Equal(["ground"], _left);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void SlowAndLowItTouchesDownAtARunAndRunsOn(int every)
    {
        _dt = every / 60.0;
        Up(15);
        _pitch = -25;
        Go(30, 1, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Contains(_sky.Pictures, p => p.Look == AirLook.TouchDownRun);
        var before = _world.Places[Horse].Z;
        Go(0.5, 1);
        var speed = (_world.Places[Horse].Z - before) / 0.5;
        Assert.InRange(speed, 6.5, 12);
        Go(1, 1);
        Assert.Contains(_world.Shows[^1], new[] { Legs.Canter, Legs.Gallop });
        Assert.InRange(_sky.Flown.TakeLast(30 / every).Min(f => f.Velocity.Y), -7, 0);
        Assert.Empty(_moments.Crashes);
    }

    [Fact]
    public void ALandingIsBrokenOffByJump()
    {
        Up(20);
        Tap(Sneak);
        Go(1.2);
        Tap(Jump);
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Go(1);
        Assert.True(Y > 10);
    }

    [Theory]
    [InlineData("Uneven", "air/not-here")]
    [InlineData("Blocked", "air/no-room")]
    public void WhereItCantStandItsRiderIsToldAndItFliesOn(string no, string told)
    {
        Up(18);
        _sky.Site = Enum.Parse<LandNo>(no);
        Tap(Sneak);
        Go(8, until: () => _world.KeysTold(Rider).Any());
        Assert.Contains(told, _world.KeysTold(Rider));
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Go(5, 1, hold: Sprint);
        Assert.True(Y > 0.2);
        Assert.Contains(Notes, n => n.Contains("landing refused"));
    }

    /// <summary>A server with too much to do makes steps of a sixth of a second and longer, and the game moves a body for 0.05 s in each. That is no wall in the open sky.</summary>
    [Theory]
    [InlineData(4)]
    [InlineData(10)]
    [InlineData(15)]
    public void OnAServerThatLagsNothingIsInItsWay(int every)
    {
        Up(40);
        _dt = every / 60.0;
        var from = _world.Places[Horse].Z;
        Go(8, 1);
        Assert.True(_world.Places[Horse].Z > from + 20, $"{_world.Places[Horse].Z - from:0.0} m");
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Assert.Empty(_moments.Crashes);
        Assert.DoesNotContain(Notes, n => n.Contains("brushes") || n.Contains("met something"));
    }

    // ------------------------------------------------------------------------------------------ the ground, rock and caves

    /// <summary>Nothing pulls it out and nothing holds it off: down it goes where its rider looks, and hits as hard as it came.</summary>
    [Theory]
    [InlineData(-85, 1, 40, 45, false)]
    [InlineData(-85, 4, 40, 45, false)]
    [InlineData(-50, 1, 24, 35, false)]
    [InlineData(-30, 1, 12, 20, false)]
    [InlineData(-85, 1, 40, 45, true)]
    [InlineData(-85, 4, 40, 45, true)]
    [InlineData(-30, 1, 12, 20, true)]
    public void ItFliesIntoTheGroundWhenItsRiderWantsTo(double pitch, int every, double least, double most, bool ray)
    {
        _sky.HeldByARay = ray;
        Up(120);
        _dt = every / 60.0;
        (_pitch, _sky.Struck) = (pitch, -1);
        Go(20, 1, until: () => _moments.Crashes.Count > 0);
        Assert.InRange(Assert.Single(_moments.Crashes), least, most);
        // To the very ground at full speed: in the step before it was no slower.
        var touch = _sky.Struck;
        Assert.True(_sky.Flown[touch - 1].Velocity.Length() >= _sky.Flown[touch - 30 / every].Velocity.Length() - 0.5);
        Assert.Equal((Horse, Wings.CrashShare(_moments.Crashes[0])), Assert.Single(_world.Lost));
        Assert.Equal(_moments.Crashes[0] / Wings.Fastest, Assert.Single(_world.Views[^1].Jolts), 0.001);
        Assert.Equal(AirLooks.Has(AirLook.Crash) ? AirLooks.CrashHits : 0, Assert.Single(_world.Views[^1].JoltsAfter));
        // It hears nobody for a second, and then it stands there with its rider in the saddle.
        var at = _world.Places[Horse];
        Go(0.8, 1, hold: Sprint);
        Assert.True(Ride.Up);
        Go(0.6, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Equal(0, Y);
        Assert.True(Math.Abs(_world.Places[Horse].Z - at.Z) < 8);
        Assert.Contains(Notes, n => n.Contains("crashes into the ground"));
        Go(1, 1);
        Assert.True(_world.Places[Horse].Z - at.Z > 2, "it runs again");
        Assert.Single(_saddle.Rides);
        Assert.Single(_moments.Crashes);
    }

    /// <summary>With speed along the ground it skids for a few metres, and straight down it stays where it is. The body does what the clip shows, to the step.</summary>
    [Theory]
    [InlineData(-85, false, 1)]
    [InlineData(-50, true, 1)]
    [InlineData(-30, true, 1)]
    [InlineData(-30, true, 4)]
    public void ItSkidsAsItsClipDoes(double pitch, bool skids, int every)
    {
        Up(120);
        _dt = every / 60.0;
        _pitch = pitch;
        var before = Vector3.Zero;
        Go(20, 1, until: () =>
        {
            if (_moments.Crashes.Count == 0) before = _sky.Orders[^1].Velocity;
            return _moments.Crashes.Count > 0;
        });
        var along = new Vector2(before.X, before.Z).Length();
        var look = skids ? AirLook.Crash : AirLook.CrashDown;
        Assert.Equal(look, AirLooks.CrashOf(along, -before.Y));
        // At first its feet swing under it as well, out of the lean of its dive.
        Go(0.2);
        var at = _world.Places[Horse];
        double Gone() => _world.Places[Horse].Z - at.Z;
        Go(0.6);
        // The body is up to two steps behind what it was told.
        double Goes(double from) => AirLooks.Slid(look, along, 1) - AirLooks.Slid(look, along, from);
        Assert.InRange(Gone(), Goes(0.2) - 0.2, Goes(0.2 - 2 * _dt) + 0.2);
        if (skids) Assert.True(Goes(0.2) > 1);
        var there = Gone();
        Go(0.3);
        Assert.Equal(there, Gone(), 0.05);
        Assert.Equal(AirLooks.Has(look) ? AirLooks.Of(look).Id : HorseClips.IdOf(Legs.Land), _sky.Pictures[^1].State);
        Go(0.4, until: () => !Ride.Up);
        Assert.False(Ride.Up);
    }

    /// <summary>Where the server wants it, a crash takes a share of its health, the same of each, by no hit of anybody's: Kiln takes none of those on a pet. The worst kills no healthy pegasus.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ACrashTakesTheSameShareOfEach(double health)
    {
        Again(HorseGifts.Average with { Health = health, Flight = 0.5 });
        _world.SetHealth(Horse, 500, 500);
        Up(120);
        _pitch = -85;
        Go(20, 1, until: () => _moments.Crashes.Count > 0);
        Go(3);
        Assert.NotEqual(1, Ride.Horse.Numbers.Health);
        var share = Wings.CrashShare(Assert.Single(_moments.Crashes));
        Assert.Equal(share, Assert.Single(_world.Lost).Share, 1e-6);
        Assert.Equal(500 - (int)Math.Round(500 * share), _world.Healths[Horse].Current);
    }

    /// <summary>One with the best gift for speed dives faster than any before there were gifts in the air. Straight into the ground it lives as well.</summary>
    [Fact]
    public void TheFastestDiveKillsNoHealthyOneEither()
    {
        Again(HorseGifts.Average with { Speed = 1, Flight = 0.5 });
        _world.SetHealth(Horse, 500, 500);
        Up(300);
        _pitch = -85;
        Go(30, 1, until: () => _moments.Crashes.Count > 0);
        Go(3);
        Assert.True(Assert.Single(_moments.Crashes) > Wings.Fastest + 1, $"{_moments.Crashes[0]:0.0} m/s");
        Assert.Equal(Wings.CrashShare(Wings.Fastest), Assert.Single(_world.Lost).Share, 1e-6);
        Assert.InRange(_world.Healths[Horse].Current, 1, 100);
    }

    /// <summary>As it is played by default. In the files of the servers there still is an older key that was on by default and never did anything.</summary>
    [Fact]
    public void ACrashTakesNothingUnlessTheServerSwitchesItOn()
    {
        Assert.False(new HorseRules().CrashHarm);
        _world.Rules.CrashHarm = false;
        _world.SetHealth(Horse, 500, 500);
        Up(120);
        _pitch = -85;
        Go(20, 1, until: () => _moments.Crashes.Count > 0);
        Go(1.5);
        Assert.Empty(_world.Lost);
        Assert.Equal(500, _world.Healths[Horse].Current);
        Assert.False(Ride.Up);
    }

    /// <summary>
    /// The game counts a fall from where a body last lost the ground, right through a flight, until it stands on ground again; on a wall too steep to stand on it counts on. So an animal that had flown down a canyon died of a
    /// soft landing (December 26). What a hard one costs is the mod's to say (<see cref="HorseRules.CrashHarm"/>), whatever the server has set.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoFallTheGameCountsHurtsOneWithWings(bool crashHarm)
    {
        _world.Rules.CrashHarm = crashHarm;
        Assert.NotNull(_world.Falls);
        Assert.True(_world.Falls(Horse, 23));
        // Without a rider as well: it may go down a slope after they got off.
        _saddle.Dismount(Rider);
        Go(3);
        Assert.Equal(0, _saddle.RideCount);
        Assert.True(_world.Falls(Horse, 60));
        // Who got off by themselves falls as anybody does.
        Assert.False(_world.Falls(Rider, 23));
    }

    /// <summary>In the saddle Kiln counts no fall for them, and for five seconds after it let go. On the canyon wall the owner hung for just as long.</summary>
    [Theory]
    [InlineData("dies")]
    [InlineData("sent home")]
    [InlineData("gone")]
    public void WhoLosesThePegasusUnderThemHasOneFallThatDoesNotHurt(string how)
    {
        Assert.False(_world.Falls!(Rider, 23));
        void Loses()
        {
            if (how == "dies") _saddle.HorseFell(Horse);
            else if (how == "sent home") _saddle.EndRide(Horse, StableReply.No("ride/sent-home"));
            else _world.SetSeat(RideStatus.Ended, RideReason.Stale);
            Go(0.1);
            Assert.Equal(0, _saddle.RideCount);
        }
        Loses();
        Go(7);
        Assert.True(_world.Falls!(Rider, 23));
        Assert.False(_world.Falls!(Rider, 23));
        // And not for good.
        _saddle.Offer(new HorseBody(Horse, Owner, default, "pegasus", null));
        _world.Press(Rider, Horse);
        _world.SeatAll();
        Go(0.6);
        Assert.Equal(1, _saddle.RideCount);
        Loses();
        Go(14);
        Assert.False(_world.Falls!(Rider, 23));
    }

    [Fact]
    public void ACrashHurtsAsHardAsItIs()
    {
        Assert.Equal(0.05, Wings.CrashShare(Wings.CrashFrom), 0.001);
        Assert.Equal(0.3, Wings.CrashShare(20), 0.001);
        Assert.InRange(Wings.CrashShare(Wings.Fastest), 0.9, 0.95);                       // a healthy one lives
        Assert.Equal(0, Wings.CrashShare(5));
    }

    /// <summary>From any height and without being slow first: it comes in flat, touches at a run, and runs off what is more than a gallop.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    public void FlatAndFastItLandsRunning(int every, bool ray)
    {
        _sky.HeldByARay = ray;
        Up(60);
        _pitch = -40;
        Go(2.6, 1);
        _dt = every / 60.0;
        _pitch = -18;
        Go(20, 1, until: () => Ride.Flight!.Part == FlightPart.TouchesDown);
        var fast = Ride.Flight!.Wings.Level;
        Assert.True(fast > 17, $"{fast:0.0} m/s");
        var from = _world.Places[Horse].Z;
        Go(5, 1, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.InRange(_world.Places[Horse].Z - from, 4, 45);
        Assert.Empty(_moments.Crashes);
        Assert.InRange(Ride.Flight!.LandedAt, 11, 12.1);
        from = _world.Places[Horse].Z;
        Go(0.5, 1, hold: Sprint);
        Assert.InRange(_world.Places[Horse].Z - from, 5, 6.5);
    }

    /// <summary>Pulling back into flight with Jump during a running landing costs the same breath as a beat in ordinary flight.</summary>
    [Theory]
    [InlineData(FlightStamina.Relaxed, 1)]
    [InlineData(FlightStamina.Normal, 1)]
    [InlineData(FlightStamina.Demanding, 1)]
    [InlineData(FlightStamina.Normal, 4)]
    public void FlyingOnOutOfARunningLandingCostsABeat(FlightStamina stamina, int every)
    {
        Up(60);
        _pitch = -40;
        Go(2.6, 1);
        _dt = every / 60.0;
        _pitch = -18;
        Go(20, 1, until: () => Ride.Flight!.Part == FlightPart.TouchesDown);
        Assert.Equal(FlightPart.TouchesDown, Ride.Flight!.Part);
        Assert.True(Ride.Flight.Wings.Level > 17, $"{Ride.Flight.Wings.Level:0.0} m/s");
        Bar(0.5);
        _world.Rules.FlightStamina = stamina;
        Go(_dt, 1);
        Assert.Equal(FlightPart.TouchesDown, Ride.Flight.Part);
        var before = Share;
        Go(_dt, 1, hold: Jump);
        Assert.Equal(FlightPart.Flies, Ride.Flight.Part);
        Assert.True(Ride.Flight.Wings.Beat);
        var toll = AirToll.Of(Wings, stamina);
        var rules = WindRules.Of(_world.Rules);
        var fastRest = _dt * toll.Fast * Wings.Smooth((Ride.Flight.Wings.Speed - Wings.FastFrom) / (Wings.FastAt - Wings.FastFrom)) / rules.Returns;
        Assert.Equal(Math.Clamp(before - toll.Beat / rules.Lasts + fastRest, 0, 1), Share, 0.002);
        _pitch = Wings.LevelLook;
        Go(1, 1);
        Assert.True(Ride.Up);
        Assert.True(Y > 2, $"{Y:0.0} m");
    }

    /// <summary>With just enough breath left for one last beat, flying on out of a running landing spends it.</summary>
    [Fact]
    public void FlyingOnOutOfARunningLandingCanSpendTheLastBreath()
    {
        Up(60);
        _pitch = -40;
        Go(2.6, 1);
        _pitch = -18;
        Go(20, 1, until: () => Ride.Flight!.Part == FlightPart.TouchesDown);
        Assert.Equal(FlightPart.TouchesDown, Ride.Flight!.Part);
        Rested();
        _wind.Fly(1, new AirEffort(0.97 * _world.Rules.GallopSeconds, 0, true), WindRules.Of(_world.Rules), Wings.Normal.Back);
        Assert.False(_wind.Spent);
        Go(_dt, 1);
        Assert.Equal(FlightPart.TouchesDown, Ride.Flight.Part);
        Go(_dt, 1, hold: Jump);
        Assert.Equal(FlightPart.Flies, Ride.Flight.Part);
        Assert.True(Ride.Flight.Wings.Beat);
        Assert.Equal(0, Share);
        Assert.True(_wind.Spent);
    }

    /// <summary>What is more than a gallop is more than its own gallop.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ItLandsAtItsOwnGallop(double speed)
    {
        var gifts = HorseGifts.Average with { Speed = speed, Flight = 0.5 };
        Again(gifts);
        Up(60);
        _pitch = -40;
        Go(2.6, 1);
        _pitch = -18;
        Go(20, 1, until: () => Ride.Flight!.Part == FlightPart.TouchesDown);
        Go(5, 1, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        var gallop = Reins.Gallop * HorseNumbers.Of(gifts).Speed;
        Assert.InRange(Ride.Flight!.LandedAt, gallop - 1, gallop + 0.1);
    }

    /// <summary>Whoever looks along the ground flies along it, as low as they like: over a gently rolling meadow, with the hooves in the grass.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    public void LowOverTheGrassItNeitherLandsNorCrashes(int every, bool ray)
    {
        _sky.HeldByARay = ray;
        Up(40);
        _sky.GroundAt = p => 1.5 * Math.Sin(p.Z / 14);                                       // up to 6 degrees
        _pitch = -30;
        Go(8, 1, hold: Sprint, until: () => Y < 3);
        _dt = every / 60.0;
        _pitch = Wings.LevelLook;
        Go(6, 1, hold: Sprint);
        Assert.True(Ride.Up);
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Assert.Equal((0, 0), (_moments.Crashes.Count, _sky.TouchDowns));
        Assert.True(_sky.Flown.TakeLast(300 / every).Min(f => f.Y) < 0.1);
        Assert.True(Ride.Flight.Wings.Speed > 18);
        // And up again whenever they want.
        _pitch = 30;
        Go(2, 1, hold: Sprint);
        Assert.True(Y > 10);
    }

    /// <summary>Along rock it slides, and pays for the angle; its body turns with its way and not with a jerk.</summary>
    [Theory]
    [InlineData(20, 0.85, 1)]
    [InlineData(20, 0.85, 4)]
    [InlineData(35, 0.55, 1)]
    public void ItSlidesAlongAWall(double angle, double keeps, int every)
    {
        Fast();
        _dt = every / 60.0;
        var (at, speed) = (_world.Places[Horse], Ride.Flight!.Wings.Speed);
        _sky.Wall(at.X, at.Z + 20, 180 - (90 - angle));                                      // it flies at 0 degrees, so many off the way the wall runs
        // As fast as a boost the steeper one would be a crash.
        Go(2.2, 1, hold: angle < 30 ? Sprint : 0);
        Assert.True(Ride.Up);
        Assert.Empty(_moments.Crashes);
        Assert.True(Ride.Flight!.Wings.Speed > keeps * speed, $"{Ride.Flight.Wings.Speed:0.0} of {speed:0.0} m/s");
        Assert.Contains(Notes, n => n.Contains("brushes a wall"));
        for (var i = 1; i < _sky.Orders.Count; i++)
        {
            var turned = Math.Abs(Handling.Off(Math.Atan2(_sky.Orders[i].Look.X, _sky.Orders[i].Look.Z) * 180 / Math.PI, Math.Atan2(_sky.Orders[i - 1].Look.X, _sky.Orders[i - 1].Look.Z) * 180 / Math.PI));
            Assert.True(turned < (every == 1 ? 7 : 16), $"{turned:0.0} degrees in step {i}");
        }
        // It leaves the wall as soon as its rider steers away.
        _yaw = 90;
        Go(2, 1);
        Assert.True(Ride.Flight.Wings.Speed > 12);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void HeadOnInAGlideItOnlyStops(int every)
    {
        Up(40);
        Go(12, -1, until: () => Ride.Flight!.Wings.Speed < 12);
        _dt = every / 60.0;
        var at = _world.Places[Horse];
        _sky.Wall(at.X, at.Z + 15, 180);
        Go(4);
        Assert.True(Ride.Up);
        Assert.Empty(_moments.Crashes);
        Assert.True(Ride.Flight!.Wings.Speed < 3);
        Assert.InRange(_world.Places[Horse].Z, at.Z + 13, at.Z + (_sky.Tells ? 15 : 14.51));    // with its nose up the rider is behind its hooves
        _yaw = 180;
        Go(4, 1, hold: Sprint);
        Assert.True(_world.Places[Horse].Z < at.Z, "it turns round and flies away");
    }

    /// <summary>Head-on and fast it crashes, falls back, and has its wings again after a second. Nobody is thrown off.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void HeadOnAndFastItCrashesIntoRockAndFliesOn(int every)
    {
        Fast();
        _dt = every / 60.0;
        var at = _world.Places[Horse];
        _sky.Wall(at.X, at.Z + 25, 180);
        Go(4, 1, hold: Sprint, until: () => _moments.Crashes.Count > 0);
        Assert.InRange(Assert.Single(_moments.Crashes), 26, 32);
        var high = Y;
        Go(0.9, 1, hold: Sprint);
        Assert.Equal(FlightPart.Crashes, Ride.Flight!.Part);
        Assert.InRange(high - Y, 1, 2);
        Assert.InRange(_sky.Orders[^1].Velocity.Y, -0.01, 0.01);                             // its wings have caught it by then
        Assert.True(_world.Places[Horse].Z < at.Z + 24.4);
        Go(0.4);
        Assert.Equal(FlightPart.Flies, Ride.Flight.Part);
        _yaw = 180;
        Go(4, 1, hold: Sprint);
        Assert.True(_world.Places[Horse].Z < at.Z);
        Assert.Single(_moments.Crashes);
        Assert.Single(_saddle.Rides);
    }

    /// <summary>Into rock on its side or on its back: it comes upright the shorter way, in a moment and not at once.</summary>
    [Theory]
    [InlineData(1, 0.2)]
    [InlineData(-1, 0.2)]
    [InlineData(1, 0.45)]
    [InlineData(1, 0.6)]
    public void ACrashInARollBringsItUprightAndNotAtOnce(int side, double into)
    {
        Fast();
        TapTwice(side, Sprint);
        Assert.True(Ride.Flight!.Wings.Rolls);
        Go(into - 0.1, 1, hold: Sprint);
        var (at, from) = (_world.Places[Horse], _sky.Orders.Count);
        _sky.Wall(at.X, at.Z + 1.5, 180);
        Go(0.5, 1, hold: Sprint, until: () => _moments.Crashes.Count > 0);
        Assert.Single(_moments.Crashes);
        Assert.False(Ride.Flight.Wings.Rolls);
        Go(0.35);
        var orders = _sky.Orders.Skip(from - 1).ToList();
        for (var i = 1; i < orders.Count; i++)
        {
            var turned = 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(orders[i - 1].Attitude!.Value, orders[i].Attitude!.Value)))) * 180 / Math.PI;
            Assert.True(turned < 22, $"{turned:0} degrees in one step");
        }
        Assert.True(Crown(_sky.Orders.Count - 1).Y > 0.8);                                    // but for the nose of the look itself
    }

    /// <summary>For a moment the game takes no orders, and the body hangs where it is: that is no wall.</summary>
    [Fact]
    public void AnOrderThatIsntTakenIsNoWall()
    {
        Fast();
        _sky.TakesNone = true;
        Go(0.3, 1, hold: Sprint);
        _sky.TakesNone = false;
        Go(1, 1, hold: Sprint);
        Assert.True(Ride.Up);
        Assert.Empty(_moments.Crashes);
        Assert.DoesNotContain(Notes, n => n.Contains("brushes"));
    }

    /// <summary>How long the step before was, once a test wants the game to move a body for that one: what is seen of it is then two steps old, as it is in the game.</summary>
    private double? _lags;

    /// <summary>
    /// A server that hangs for two steps after quick ones: what the body has done in a quick one, held against a long one, is no wall in the open sky. (December 10, in a game that was played: "crashes into a wall (felt,
    /// nobody knows where), 20.9 m/s" of its 31.5, 52 m up.)
    /// </summary>
    [Theory]
    [InlineData(0.05)]
    [InlineData(0.12)]
    [InlineData(0.7)]
    public void UnevenStepsAreNoWall(double hangs)
    {
        Fast();
        _lags = _dt;
        var steps = new Random(3);
        for (var i = 0; i < 200; i++)
        {
            _dt = steps.Next(2) == 0 ? 1 / 60.0 : hangs;
            Go(_dt, 1, hold: Sprint);
            if (_sky.Flown[^1].Y < 60) _pitch = 10;
        }
        Assert.True(Ride.Up);
        Assert.Empty(_moments.Crashes);
        Assert.DoesNotContain(Notes, n => n.Contains("brushes"));
    }

    /// <summary>A crash into a wall right over the ground ends on the ground.</summary>
    [Fact]
    public void OffAWallItCanFallToTheGround()
    {
        Fast();
        _sky.GroundAt = _ => 38;
        Go(1, 1, hold: Sprint, until: () => Y < 40);
        var at = _world.Places[Horse];
        _sky.GroundAt = _ => at.Y - 1;
        _sky.Wall(at.X, at.Z + 15, 180);
        Go(3, 1, hold: Sprint, until: () => _moments.Crashes.Count > 0);
        Go(3);
        Assert.False(Ride.Up);
        Assert.Single(_moments.Crashes);
    }

    /// <summary>A cave six metres high and ten wide that turns: in at speed, along its walls, a hover, beats against the roof, down, up again and out.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(1, false)]
    public void CavesAreForFlying(int every, bool knows)
    {
        Fast();
        _dt = every / 60.0;
        var at = _world.Places[Horse];
        var floor = at.Y - 3;
        (_sky.GroundAt, _sky.KnowsGround) = (_ => floor, knows);
        _sky.Roof(_ => floor + 6);
        double Middle(double z) => at.X + 12 * (1 - Math.Cos(Math.Max(0, z - at.Z - 20) / 25));
        _sky.Rock.Add(new(p => (p.X - (Middle(p.Z) + 5), -Vector3.UnitX), 0, 0.5));
        _sky.Rock.Add(new(p => (Middle(p.Z) - 5 - p.X, Vector3.UnitX), 0, 0.5));
        // A shape that leans with the body holds its rider off the rock, and lets the hooves swing out at it.
        var (rises, swings) = (_sky.Tells ? 1 : 0.01, _sky.Tells ? 1.6 : 0);
        bool Inside() => Y >= floor - 0.01 && Y <= floor + 6 - _sky.Tall + rises && Math.Abs(_world.Places[Horse].X - Middle(_world.Places[Horse].Z)) <= 4.6 + swings && _sky.Stuck < 0.1;
        // Its rider doesn't steer round the bends at all, and only boosts to keep the pace.
        for (var i = 0; i < 5; i++) Go(1, 1, hold: Ride.Flight!.Wings.Speed < 20 ? Sprint : 0, until: () => !Inside());
        Assert.True(Inside() && Ride.Up);
        Assert.Empty(_moments.Crashes);
        Assert.True(_world.Places[Horse].Z - at.Z > 60, $"{_world.Places[Horse].Z - at.Z:0} m");
        Go(3, -1, hold: Sprint);
        Assert.Equal(AirLook.Hover, _sky.Pictures[^1].Look);
        // Three beats under a roof just above it: it bumps, and comes away from it again.
        for (var i = 0; i < 3; i++) Go(0.7, 1, hold: i % 2 == 0 ? Jump : 0, until: () => !Inside());
        Assert.True(Inside() && Ride.Up);
        Assert.Empty(_moments.Crashes);
        // The last stroke ends as it ends; then nothing presses it up there any more.
        Go(0.4, until: () => !Inside());
        Assert.True(Inside() && Ride.Up);
        Assert.True(Ride.Flight!.Wings.Up < 3, $"{Ride.Flight!.Wings.Up:0.0} m/s up");
        Go(2, -1, hold: Sprint);
        Tap(Sneak);
        Go(12, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Equal(floor, Y, 0.01);
        Assert.Empty(_moments.Crashes);
        Rested();
        Go(2);
        Go(0.4, hold: Jump);
        Assert.True(Ride.Up);
        Go(2);
        Assert.True(Inside() && Ride.Up);
        _yaw = 180;
        Go(12, 1, hold: Sprint, until: () => _world.Places[Horse].Z < at.Z);
        Assert.True(_world.Places[Horse].Z < at.Z);
        Assert.Empty(_moments.Crashes);
        Assert.Single(_saddle.Rides);
        Assert.Empty(_world.Told);
    }

    /// <summary>Where nobody knows how far down it is, a rider who wants to land gets down all the same.</summary>
    [Theory]
    [InlineData(true, 90)]
    [InlineData(false, 30)]
    public void ALandingIsNeverRefusedForItsHeight(bool knows, double high)
    {
        Up(high);
        _sky.KnowsGround = knows;
        Tap(Sneak);
        Go(30, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Equal(0, Y);
        Assert.Empty(_moments.Crashes);
        Assert.Empty(_world.Told);
    }

    [Fact]
    public void ItRunsOffTheEdgeOfARockAndFliesOn()
    {
        Up(30);
        Go(12, -1, until: () => Ride.Flight!.Wings.Speed < 12);
        _pitch = -35;
        Go(1.5, 1);
        var at = _world.Places[Horse];
        var ground = Y - 1;
        double? edge = null;
        _sky.GroundAt = p => edge is { } z && p.Z > z ? ground - 25 : ground;
        Go(5, 1, until: () => Ride.Flight!.Part == FlightPart.TouchesDown);
        edge = _world.Places[Horse].Z + 3;
        Go(0.8, 1);
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Assert.Contains(Notes, n => n.Contains("falls away"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void OnlyWhatIsSolidIsFelt(int late)
    {
        var (random, feels, orders) = (new Random(late), new AirContact(), new List<Vector3>());
        var way = new Vector3(0, 0, 20);
        for (var i = 0; i < 4000; i++)
        {
            // As hard as a roll or a beat on a slow server changes it.
            way = Vector3.Clamp(way + new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f) * (i % 200 < 60 ? 14 : 2), new(-30), new(30));
            if (random.Next(300) == 0) way = Vector3.Zero;
            orders.Add(way);
            if (orders.Count > late) Assert.Null(feels.Feel(way, orders[^(late + 1)]));
        }
        // And a wall across its way: from the second reading on, where it is and how hard.
        var (away, met) = (Vector3.Normalize(new Vector3(-1, 0.2f, -1)), new List<AirMet?>());
        way = new Vector3(3, -2, 20);
        for (var i = 0; i < 6; i++) feels.Feel(way, way);
        for (var i = 0; i < 6; i++) met.Add(feels.Feel(way, way - Vector3.Dot(way, away) * away));
        Assert.Null(met[0]);
        Assert.All(met.Skip(1), m => Assert.True(m is { } wall && Vector3.Dot(wall.Normal, away) > 0.999f && Math.Abs(wall.Hits + Vector3.Dot(way, away)) < 0.01 && !wall.Ground && !wall.Roof));
    }

    // --------------------------------------------------------------------------------------------------------- into the water

    /// <summary>Down at a run, in the step in which its hooves touch.</summary>
    private void TouchDown()
    {
        Up(15);
        _pitch = -25;
        Go(30, 1, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.True(Ride.Flight!.RunsOut > 0);
        Assert.NotNull(_world.Views[^1].Flown[^1]);
    }

    /// <summary>It falls into a lake: once it floats its flight is over, and that is no landing on hooves.</summary>
    [Fact]
    public void WhereItFallsIntoDeepWaterItSwims()
    {
        Up(25);
        _sky.Place = AirPlace.Falls;
        Go(0.3, 1);
        Assert.True(Ride.Up);
        _world.Afloat.Add(Horse);
        Go(_dt, 1);
        Assert.False(Ride.Up);
        Assert.Equal(1, _sky.Back);
        Assert.Equal(HorseGait.Swimming, _world.Views[^1].Shown[^1].Gait);
        Assert.Null(_world.Views[^1].Flown[^1]);
        Go(0.2, 1);
        Assert.Contains(_world.Shows[^1], new[] { Legs.Swim, Legs.Tread });
        Assert.InRange(_world.Driven[^1].Speed, 0, Reins.Swim);
        Assert.DoesNotContain("Landed", _moments.Names);
    }

    /// <summary>Its hooves touch on the bank, and it runs off that into the lake before the game has it on the ground.</summary>
    [Fact]
    public void OffTheBankItRunsIntoTheLakeAndSwims()
    {
        Up(15);
        _pitch = -25;
        Go(30, 1, until: () => Ride.Flight!.Part == FlightPart.TouchesDown);
        Assert.Equal(FlightPart.TouchesDown, Ride.Flight!.Part);
        var bank = _world.Places[Horse].Z + 1;
        _world.Lake = at => at.Z > bank ? 8 : 0;
        Go(4, 1, until: () => !Ride.Up);
        SwimsNow();
        Assert.Contains(Notes, n => n.Contains("goes into the water"));
    }

    /// <summary>It is down in the water: nobody is hurt, nobody landed, and it was told to stop just once.</summary>
    private void SwimsNow()
    {
        Assert.False(Ride.Up);
        Assert.Equal((1, 0), (_sky.Drops, _sky.Late));
        Assert.True(_world.Swims(Horse));
        Assert.Equal(HorseGait.Swimming, _world.Views[^1].Shown[^1].Gait);
        Assert.InRange(Ride.Flight!.LandedAt, 0, Reins.Swim);
        Assert.DoesNotContain("Landed", _moments.Names);
        Assert.Empty(_moments.Crashes);
        Assert.Empty(_world.Lost);
        Assert.Contains(Notes, n => n.Contains("it swims"));
        Go(0.3, 1);
        Assert.Contains(_world.Shows[^1], new[] { Legs.Swim, Legs.Tread });
    }

    /// <summary>As steep and as fast as its rider likes: it goes under, deeper the harder it hits, and the flight is over. It is no crash.</summary>
    [Theory]
    [InlineData(-85, 1)]
    [InlineData(-85, 4)]
    [InlineData(-60, 1)]
    [InlineData(-30, 1)]
    [InlineData(-30, 4)]
    [InlineData(-15, 1)]
    public void IntoDeepWaterItsFlightEndsAndItSwims(double pitch, int every)
    {
        Up(120);
        _dt = every / 60.0;
        _world.Lake = _ => 12;
        _sky.Site = LandNo.Water;
        _pitch = pitch;
        // A shallow way down from there takes a while.
        Go(90, 1, until: () => Ride.Flight!.Part == FlightPart.Dives);
        Assert.Equal(FlightPart.Dives, Ride.Flight!.Part);
        var (hits, from, looks) = (Ride.Flight.Splash, _sky.Flown.Count, _sky.Pictures.Count - 1);
        Assert.True(hits > 0.5, $"{hits:0.0} m/s");
        Go(5, 1, until: () => !Ride.Up);
        SwimsNow();
        var under = _sky.Flown.Skip(from).ToArray();
        Assert.True(under.Length * _dt < 1.5, $"{under.Length * _dt:0.00} s under water");
        // Its hooves go in first, from the step on in which they touch, and it is level as soon as that shows.
        var shown = _sky.Pictures.Skip(looks).ToArray();
        Assert.All(shown, p => Assert.Equal((AirLook.WaterIn, "saddle_air_waterin"), (p.Look, p.Seat)));
        Assert.True(shown.Length * _dt < AirLooks.Of(AirLook.WaterIn).Seconds);
        // Straight down at full speed it is under in a quarter of a second: level even then, before it swims.
        var level = (int)Math.Ceiling(AirLooks.Of(AirLook.WaterIn).BlendIn / _dt);
        var leans = $"{shown.Length} steps of {_dt:0.000} s, W " + string.Join(' ', shown.Select(p => $"{Math.Abs(p.Lean.W):0.0000}"));
        Assert.True(Math.Abs(shown[^1].Lean.W) > 0.9999f, leans);
        Assert.True(shown.Skip(level).All(p => Math.Abs(p.Lean.W) > 0.9999f), leans);
        var deep = Reins.FloatsFrom + Math.Clamp((hits - Wings.PlungesOver) * Wings.Plunges, 0, Wings.PlungesMost);
        Assert.InRange(-under.Min(f => f.Y), deep - 0.25, deep + 0.25);
        Assert.Equal(hits > Wings.CrashFrom ? 1 : 0, _world.Views[^1].Jolts.Count);
        Assert.All(_world.Views[^1].Jolts, j => Assert.InRange(j, 0.05, 0.5));
    }

    /// <summary>Hooves in the water are still flying. With more than that in it, it swims, whatever its rider wants by then.</summary>
    [Theory]
    [InlineData(0.3, true)]
    [InlineData(1.1, false)]
    public void ALowPassOverTheWaterStaysAFlight(double wet, bool flies)
    {
        Fast();
        var (surface, from) = (Y + wet, _sky.Flown.Count);
        _world.Lake = _ => 9;
        _world.Floor = _ => surface;
        Go(1.5, 1, hold: Sprint);
        Assert.Equal(flies, Ride.Up);
        Assert.Equal(flies ? 0 : 1, _sky.Drops);
        if (!flies) return;
        Assert.True(Y > surface - 0.1, $"{Y - surface:0.00} m");
        Assert.True(_sky.Flown.Skip(from).Min(f => f.Y) > -Wings.HoovesIn);
        Assert.True(Ride.Flight!.Wings.Speed > 20);
    }

    /// <summary>At full speed too, and with its rider looking a little down as one does over a lake.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ALowPassAtFullSpeedStaysAFlight(int every)
    {
        Up(120);
        _dt = every / 60.0;
        _pitch = -60;
        Go(20, 1, until: () => Ride.Flight!.Wings.Speed > 40);
        _pitch = -12;
        Go(5, 1, until: () => Ride.Flight!.Wings.Path > -4);
        var (surface, from) = (Y - 0.2, _sky.Flown.Count);
        _world.Lake = _ => 9;
        _world.Floor = _ => surface;
        Go(1.5, 1);
        Assert.InRange(_sky.Flown.Skip(from + 2).Min(f => f.Y), -Wings.HoovesIn + 1e-6, -1e-6);
        Assert.True(Ride.Up);
        Assert.Equal(0, _sky.Drops);
        Assert.True(Ride.Flight!.Wings.Speed > 25, $"{Ride.Flight.Wings.Speed:0} m/s");
    }

    /// <summary>Nobody is told that this is no place to land: it comes down on the spot, and swims.</summary>
    [Fact]
    public void CalledDownOverALakeItSwims()
    {
        Up(18);
        _world.Lake = _ => 6;
        _sky.Site = LandNo.Water;
        Tap(Sneak);
        Go(20, until: () => !Ride.Up);
        SwimsNow();
        Assert.Empty(_world.Told);
        Assert.Empty(_world.Views[^1].Jolts);
        // Out of the hover the wings would be torn into it: it brakes just before.
        Assert.EndsWith("Hover Brake WaterIn", Looks(0));
        Assert.InRange(Enumerable.Reverse(_sky.Pictures).SkipWhile(p => p.Look == AirLook.WaterIn).TakeWhile(p => p.Look == AirLook.Brake).Count() * _dt, 0.5, 1);
    }

    /// <summary>With the simple setting only the first five looks are used here too.</summary>
    [Fact]
    public void TheSimpleLooksHaveNoneForTheWater()
    {
        _sky.PlainLooks = true;
        Afloat();
        Go(0.4, hold: Jump);
        Go(1.5, 1);
        Assert.StartsWith("Flap", Looks(0));
        _pitch = -40;
        Go(30, 1, until: () => !Ride.Up);
        SwimsNow();
        Assert.EndsWith("Brake", Looks(0));
        Assert.DoesNotContain(_sky.Pictures, p => p.Look is AirLook.WaterOff or AirLook.WaterIn or AirLook.LeapFly);
    }

    /// <summary>The game knows no landing in a ford, neither on the spot nor at a run. It stands in it all the same.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InAFordItLandsAsOnTheGround(bool spot)
    {
        Up(18);
        _world.Lake = _ => 0.8;
        _sky.Site = LandNo.Water;
        if (spot) Tap(Sneak);
        else _pitch = -20;
        Go(30, spot ? 0 : 1, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Equal((0, 1, 0), (_sky.TouchDowns, _sky.Drops, _sky.Late));
        Assert.Equal(-0.8, Y, 0.1);
        Assert.InRange(Ride.Flight!.LandedAt, 0, Reins.Trot + 0.02);
        Assert.Contains("Landed", _moments.Names);
        Assert.Empty(_moments.Crashes);
        Assert.Empty(_world.Told);
    }

    // ------------------------------------------------------------------------------------------------------- out of the water

    /// <summary>In the middle of a lake, on its feet no more.</summary>
    private void Afloat(double swims = 0)
    {
        _world.Lake = _ => 6;
        Go(0.5);
        if (swims > 0) Go(swims, 1);
        Assert.True(_world.Swims(Horse));
        Assert.Equal(-Reins.FloatsFrom, Y, 0.01);
        _moments.Names.Clear();
    }

    /// <summary>With W held it comes up over a ledge two metres high, right in front of it, and runs on there. It costs what a take-off costs.
    /// Below 20 steps a second it gets less far than its wings reckon: then it needs a little way to swim first, or a second try.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 1.5)]
    [InlineData(3, 0)]
    [InlineData(4, 1.5)]
    public void OutOfTheWaterItClimbsOverALedge(int every, double swims)
    {
        _dt = every / 60.0;
        Afloat(swims);
        var ledge = _world.Places[Horse].Z + 1.2;
        _world.Lake = at => at.Z < ledge ? 6 : 0;
        _world.Floor = at => at.Z < ledge ? 0 : 2;
        var bar = _wind.Share;
        Go(0.4, 1, hold: Jump, until: () => Ride.Up);
        Assert.True(Ride.Up);
        Assert.Equal(1, _sky.TakeOffs);
        Assert.InRange(bar - _wind.Share, 0.14, 0.17);
        Go(2.5, 1, until: () => _world.Places[Horse].Z > ledge + 1.5);
        var told = $"{_world.Places[Horse].Z - ledge:0.0} m past it, {Y:0.0} m high, {string.Join(" | ", _sky.Flown.Where((_, i) => i % (12 / every) == 0).Take(20).Select(f => $"{f.Y:0.0}: {f.Velocity.Y:0.0} {f.Velocity.Z:0.0}"))}, " +
            $"{string.Join(" ", _sky.Ways.Where((_, i) => i % (12 / every) == 0).Take(20).Select(w => $"{w.At.Z - ledge:0.0}{(w.Touched ? "!" : "")}"))}\n{string.Join("\n", Notes.TakeLast(12))}";
        Assert.True(_world.Places[Horse].Z > ledge, told);
        // With a little to spare, and no more than that. From there it goes on as after any take-off.
        Assert.True(Y - 2 is > 0.3 and < 3.5, told);
        Go(2, 1);
        Assert.True(Ride.Up);
        Assert.True(_sky.Flown.Max(f => f.Y) < 9, told);
        Assert.DoesNotContain(Notes, n => n.Contains("into the water") || n.Contains("it swims"));
        Go(15, 1, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Equal(2, Y, 0.1);
        Assert.True(_moments.Names.Count(n => n == "Landed") == 1 && _sky.Late == 0, string.Join(" | ", _moments.Names) + "\n" + string.Join("\n", Notes.TakeLast(12)));
        Assert.Empty(_moments.Crashes);
        Assert.Contains(Notes, n => n.Contains("takes off out of the water"));
    }

    /// <summary>In the first moments its body is still under the surface: that is no fall into the water, no landing and no crash.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void OutOfALakeItFliesOnLikeOutOfAnywhere(int every)
    {
        _dt = every / 60.0;
        Afloat();
        Go(0.4, hold: Jump);
        Assert.Equal(1, _sky.TakeOffs);
        // It rises at once, and never sinks back.
        Assert.All(_sky.Orders, o => Assert.True(o.Velocity.Y > 0));
        // As the horse swims it has no lean, and so it begins.
        Assert.Equal((AirLook.WaterOff, "saddle_air_wateroff"), (_sky.Pictures[0].Look, _sky.Pictures[0].Seat));
        Assert.True(Math.Abs(_sky.Pictures[0].Lean.W) > 0.999f, $"it leans: {_sky.Pictures[0].Lean}");
        Go(0.9, 1);
        Assert.True(Y > 0, $"{Y:0.0} m");
        // The wings come up out of the wet, strike and flap on, and the body goes up with that very stroke.
        Assert.StartsWith("WaterOff Flap", Looks(0));
        var over = AirLooks.Of(AirLook.WaterOff).GoOverAt;
        Assert.InRange(_sky.Pictures.Count(p => p.Look == AirLook.WaterOff) * _dt, over - 0.01, over + _dt + 0.01);
        var ups = _sky.Orders.Take((int)(1.2 / _dt)).Select(o => (double)o.Velocity.Y).ToArray();
        Assert.InRange(Array.IndexOf(ups, ups.Max()) * _dt, 0.4, 0.85);
        // The view is pushed with it too.
        Assert.Equal((AirPush.TakesOff, AirLooks.WaterPressesLater), _world.Views[^1].Pushes[0]);
        Go(1.5, 1, hold: Sprint);
        Assert.True(Ride.Up);
        Assert.DoesNotContain(_moments.Names, n => n is "Landed");
        Assert.DoesNotContain(Notes, n => n.Contains("into the water") || n.Contains("brushes") || n.Contains("touches"));
        Assert.Equal(0, _sky.Drops);
        // And with nothing asked of its wings it comes down again some time, and swims.
        _pitch = Wings.LevelLook;
        Go(60, 1, until: () => !Ride.Up);
        SwimsNow();
    }

    [Fact]
    public void ATapInTheWaterIsNothing()
    {
        Afloat();
        for (var i = 0; i < 3; i++)
        {
            Go(0.1, hold: Jump);
            Go(0.5);
        }
        Assert.Equal((0, -Reins.FloatsFrom), (_sky.TakeOffs, Y));
        Assert.DoesNotContain(_world.Driven, o => o.Jump);
        Assert.Empty(_world.Told);
    }

    /// <summary>The same answer as on land, and no half a leap.</summary>
    [Fact]
    public void WithoutBreathItStaysInTheWaterAndItsRiderIsTold()
    {
        Afloat();
        _wind.Fly(1, new AirEffort(23.5, 0, true), WindRules.Of(_world.Rules));
        Go(1, hold: Jump);
        Assert.Equal((0, -Reins.FloatsFrom), (_sky.TakeOffs, Y));
        Assert.Equal(["air/winded"], _world.KeysTold(Rider));
        Assert.DoesNotContain(_world.Driven, o => o.Jump);
    }

    /// <summary>Jump goes down in the last stride on the bank, and is still held in the lake: from there it takes off, and as one does out of the water.</summary>
    [Fact]
    public void APressFromTheBankCountsInTheWater()
    {
        var flight = new Flight(_sky, _world, new HorseBody(Horse, Owner, default, "pegasus"), null);
        for (var i = 0; i < 30 && !flight.Up; i++)
        {
            var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Jump, 9000 + (ulong)i, 9000 + (ulong)i,
                Vector2.UnitY, Vector3.UnitZ, Jump, i == 0 ? Jump : 0, 0);
            flight.Ground(new FlightTick(_dt, keys, false, new EntityTransform(new(0, -1, 0), Quaternion.Identity, Vector3.One)), Ride.Snapshot, ref keys, 8, false, 0, swims: i > 3);
        }
        Assert.True(flight.Up);
        Assert.Contains(Notes, n => n.Contains("out of the water"));
    }

    /// <summary>Under a bridge or a low rock it doesn't get out, and doesn't hang there for ever.</summary>
    [Fact]
    public void WhereSomethingIsOverItItSwimsAgain()
    {
        Afloat();
        _sky.Roof(_ => 0.9);
        Go(0.4, hold: Jump);
        Assert.True(Ride.Up);
        Go(4, until: () => !Ride.Up);
        SwimsNow();
        Assert.Contains(Notes, n => n.Contains("doesn't get out of the water"));
        Assert.Empty(_world.Views[^1].Jolts);
        Assert.Equal("WaterOff Flap WaterIn", Looks(0));
    }

    /// <summary>Its rider taps Sneak while it is still in the water: it swims again, and the beat that has begun isn't cut off for a splash that never was.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 0.15)]
    [InlineData(4, 0)]
    public void ATakeOffBrokenOffInTheWaterSwimsAgain(int every, double after)
    {
        _dt = every / 60.0;
        Afloat();
        Go(0.4, hold: Jump, until: () => Ride.Up);
        if (after > 0) Go(after);
        Assert.True(Ride.Up && Y < 0, $"{Y:0.0} m");
        Tap(Sneak);
        Go(4, until: () => !Ride.Up);
        SwimsNow();
        Assert.Empty(_world.Views[^1].Jolts);
        var over = AirLooks.Of(AirLook.WaterOff).GoOverAt;
        var beats = _sky.Pictures.TakeWhile(p => p.Look == AirLook.WaterOff).Count();
        Assert.True(beats == _sky.Pictures.Count || beats * _dt > over - 0.01, $"{Looks(0)}: {beats * _dt:0.00} s of the beat");
        Assert.All(_sky.Pictures.Skip(beats), p => Assert.Equal(AirLook.WaterIn, p.Look));
    }

    /// <summary>It touches down at a run on the bank and is in the deep before that stride is over.</summary>
    [Fact]
    public void TheStrideOfATouchdownEndsWhereItSwims()
    {
        TouchDown();
        _world.Afloat.Add(Horse);
        Go(_dt, 1);
        Assert.Equal(0, Ride.Flight!.RunsOut);
        Assert.Null(_world.Views[^1].Flown[^1]);
        Assert.Equal(Legs.Swim, _world.Shows[^1]);
    }

    [Fact]
    public void TheStrideOfATouchdownEndsForARiderWhoGetsOffToo()
    {
        TouchDown();
        _world.CanMoveRiders = true;
        Assert.True(_saddle.Dismount(Rider).Ok);
        Go(0.6);
        Assert.Equal(1, _saddle.RideCount);
        Assert.Null(_world.Views[^1].Flown[^1]);
    }

    /// <summary>The water it took off from doesn't hold it back where it comes down.</summary>
    [Fact]
    public void OutOfAFordItLandsOnDryGroundWithAllItsSpeed()
    {
        _world.Lake = at => at.Z < 15 ? 1 : 0;
        Go(0.3);
        TouchDown();
        Assert.True(_world.Places[Horse].Z > 15);
        Go(0.1, 1, hold: Sprint);
        Assert.InRange(_world.Driven[^1].Speed, Ride.Flight!.LandedAt, Reins.Gallop);
    }

    // --------------------------------------------------------------------------------------------------- nobody gets lost

    [Fact]
    public void SneakAndJumpGetsOffUpThere()
    {
        Up(25);
        Go(1, 1, 1);
        _pitch = -70;
        Go(0.4, 1, 1);
        Assert.False(Quaternion.Dot(_sky.Orders[^1].Attitude!.Value, Heading()) > 0.98);
        Go(0.1, hold: Sneak);
        Go(0.4, hold: Sneak | Jump, until: () => _saddle.RideCount == 0);
        Assert.Empty(_saddle.Rides);
        // Upright by then: a rider who is let go in a bank could keep it.
        Assert.True(Math.Abs(Quaternion.Dot(_sky.Orders[^2].Attitude!.Value, Heading())) > 0.999);
        Assert.Equal((0, 1), (_world.EndCalls - _world.LetGoCalls, _world.LetGoCalls));
        Assert.Equal(["air"], _left);
        Assert.Contains(Notes, n => n.Contains("its rider let go"));
        Assert.Equal(0, _world.Held);
    }

    [Fact]
    public void WhoeverEndsARideUpThereLetsTheRiderGoSafely()
    {
        Up(25);
        Go(3, 1);                                                              // level by now: nothing to wait for
        _saddle.EndRide(Horse, StableReply.No("ride/sent-home"));
        Assert.Equal(1, _world.LetGoCalls);
        Assert.Equal(["air"], _left);
        Assert.Contains(Notes, n => n.Contains("ride/sent-home"));
    }

    [Fact]
    public void APegasusThatDiesUpThereIsNoneThatWasLeft()
    {
        Up(25);
        Go(3, 1);
        _saddle.HorseFell(Horse);
        Assert.Equal(1, _world.LetGoCalls);
        Assert.Equal(["ground"], _left);
    }

    [Fact]
    public void ARiderWhoIsGoneLeavesItInTheAirForTheKeeper()
    {
        Up(25);
        _world.Characters.Remove(Rider);
        Go(0.1);
        Assert.Empty(_saddle.Rides);
        Assert.Equal(1, _world.LetGoCalls);
        Assert.Equal(["air"], _left);
    }

    [Fact]
    public void ToldToGetOffItLandsFirst()
    {
        Up(12);
        _world.CanMoveRiders = true;
        Assert.True(_saddle.Dismount(Rider).Ok);
        Go(20, until: () => _saddle.RideCount == 0);
        Assert.Empty(_saddle.Rides);
        Assert.Equal(0, Y);
        Assert.Equal(0, _world.LetGoCalls);
    }

    /// <summary>A server that can't move riders lets go up there. Asked only once, in a roll: the ride goes on asking by itself.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToldToGetOffWhereNobodyCanBeMovedTheyAreLetGoUpright(bool rolls)
    {
        Fast();
        if (rolls) TapTwice(1);
        Go(0.35, 1);
        Assert.True(_saddle.Dismount(Rider).Ok);
        Assert.Equal(rolls ? 0 : 1, _world.LetGoCalls);
        Go(2 * _dt, 1);
        Assert.Equal(1, _world.LetGoCalls);
        Assert.Empty(_saddle.Rides);
        if (rolls) Assert.Equal(1, Crown(_sky.Orders.Count - 1).Y, 0.001);
    }

    /// <summary>And if the seat never lets go, they are told so and fly on: nobody is left on a pegasus that hears no keys.</summary>
    [Fact]
    public void ASeatThatNeverLetsGoGivesTheReinsBack()
    {
        Fast();
        TapTwice(1);
        Go(0.35, 1);
        _world.EndAnswer = (RideStatus.Active, RideReason.None);
        _saddle.Dismount(Rider);
        Go(Ride.AsksFor + 0.2, 1);
        Assert.Equal(["horse/try-again"], _world.KeysTold(Rider));
        Assert.True(Ride.Up);
        var before = _sky.Orders[^1].Velocity;
        _yaw += 60;
        Go(3, 1);
        Assert.True(Vector3.Dot(Vector3.Normalize(before), Vector3.Normalize(_sky.Orders[^1].Velocity)) < 0.8);
        Assert.Equal(1, _saddle.RideCount);
    }

    /// <summary>The body goes, in a roll: that is said only once as well.</summary>
    [Fact]
    public void ABodyThatIsTakenAwayInARollLetsGoToo()
    {
        Fast();
        TapTwice(1);
        Go(0.35, 1);
        _saddle.Withdraw(Horse);
        Assert.Equal(0, _world.LetGoCalls);
        Go(2 * _dt, 1);
        Assert.Equal(1, _world.LetGoCalls);
        Assert.Empty(_saddle.Rides);
    }

    // ------------------------------------------------------------------------------------------------- keys, looks, numbers

    /// <summary>However long Sneak is held it is one press: letting go of it neither lands nor takes a landing back.</summary>
    [Fact]
    public void LettingGoOfSneakAsksForNothing()
    {
        Up(20);
        Go(1, hold: Sneak);
        Assert.Equal(FlightPart.ComesDown, Ride.Flight!.Part);
        Go(0.1, hold: Sneak | Jump);
        Go(1, hold: Sneak);
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Assert.Single(_saddle.Rides);
        Go(1);
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Go(1, hold: Sneak);
        Go(0.5);
        Assert.Equal(FlightPart.ComesDown, Ride.Flight!.Part);
    }

    [Fact]
    public void ItNeitherRearsNorKicksInTheAirNorFromAKeyThatIsStillHeld()
    {
        Up(12);
        _world.Dodge = true;
        Go(0.5, -1);
        Tap(Sneak);
        Go(20, until: () => !Ride.Up);
        Go(1.5);
        Assert.Empty(_world.Clips);
        _world.Dodge = false;
        Go(0.2);
        _world.Dodge = true;
        Go(0.3);
        Assert.NotEmpty(_world.Clips);
    }

    /// <summary>Along on its own power the wings go hard, and keep going.</summary>
    [Fact]
    public void OnItsOwnPowerItsWingsGoHard()
    {
        Up(60);
        _pitch = Wings.LevelLook;
        Go(5, 1, hold: Sprint);
        var from = _sky.Pictures.Count;
        Go(3, 1, hold: Sprint);
        Assert.Equal("FlapHard", Looks(from));
    }

    /// <summary>The game takes every order at once, so nothing of a flight may jump: not its way, not its lean, not the graph's numbers.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NothingJumpsInAWildFlight(bool plain)
    {
        _sky.PlainLooks = plain;
        Up(120);
        var random = new Random(11);
        for (var i = 0; i < 120 && Ride.Up; i++)
        {
            // Out of breath it only glides, and that is not all there is to see.
            if (i % 4 == 0) Rested();
            // Now and then somebody only wants to get on.
            if (i % 12 == 0)
            {
                _pitch = Wings.LevelLook;
                Go(2.5, 1, hold: Sprint);
            }
            (_yaw, _pitch) = (random.Next(-180, 180), Y < 40 ? 30 : random.Next(-80, 60));
            Go(random.NextDouble(), random.Next(-1, 2), random.Next(-1, 2), (random.Next(2) == 0 ? Sprint : 0) | (random.Next(3) == 0 ? Jump : 0));
        }
        var orders = _sky.Orders;
        Assert.True(orders.Count > 2500, $"{orders.Count} orders, {string.Join(" / ", Notes.TakeLast(4))}");
        for (var i = 1; i < orders.Count; i++)
        {
            var push = (orders[i].Velocity - orders[i - 1].Velocity).Length() / _dt;
            Assert.True(push < 330, $"{push:0} m/s² in step {i}");
            if (orders[i].Attitude is not { } now || orders[i - 1].Attitude is not { } was) continue;
            Assert.Equal(1, now.LengthSquared(), 0.0005);
            var turned = 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(was, now)))) * 180 / Math.PI / _dt;
            Assert.True(turned < 330, $"{turned:0} degrees a second in step {i}");
        }
        for (var i = 1; i < _sky.Pictures.Count; i++)
        {
            var (turn, climb) = (Math.Abs(_sky.Pictures[i].Turn - _sky.Pictures[i - 1].Turn), Math.Abs(_sky.Pictures[i].Climb - _sky.Pictures[i - 1].Climb));
            // The whole of one in half a second is quick, and still no jump.
            Assert.True(turn < 0.1 && climb < 0.1, $"turn {turn:0.000}, climb {climb:0.000} in step {i}");
        }
        var looks = _sky.Pictures.Select(p => p.Look).ToHashSet();
        Assert.True(looks.IsSupersetOf([AirLook.TakeOff, AirLook.Glide, AirLook.Flap, AirLook.FlapHard]), string.Join(' ', looks));
        Assert.True(plain != looks.Overlaps([AirLook.HoverOff, AirLook.Harder, AirLook.Easier, AirLook.ReinIn, AirLook.SurgeUp]), string.Join(' ', looks));
    }

    [Fact]
    public void ItLeansIntoItsTurnAndPutsItsNoseDownInADive()
    {
        Up(150);
        Go(1.5, 1, 1, Sprint);
        var up = Vector3.Transform(Vector3.UnitY, _sky.Orders[^1].Attitude!.Value);
        var look = _sky.Orders[^1].Look;
        var right = new Vector3(look.Z, 0, -look.X);
        Assert.True(Vector3.Dot(up, right) > 0.3, "leans to the right in a right turn");
        Go(2, 1);
        _pitch = -75;
        Go(2, 1);
        var nose = Vector3.Transform(Vector3.UnitZ, _sky.Orders[^1].Attitude!.Value);
        Assert.InRange(nose.Y, -1, -0.7);
        Assert.Equal(-1, _sky.Pictures[^1].Climb, 0.05);
        Assert.StartsWith("saddle_air_stoop", _sky.Pictures[^1].Seat);
    }

    /// <summary>The looks one after the other, each once.</summary>
    private string Looks(int from) => string.Join(' ', _sky.Pictures.Skip(from).Select(p => p.Look).Aggregate(new List<AirLook>(), (all, look) =>
    {
        if (all.Count == 0 || all[^1] != look) all.Add(look);
        return all;
    }));

    /// <summary>The wings close for the dive and open again as its rider pulls out of it.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void InAFastDiveItClosesItsWingsAndOpensThemToPullOut(int every)
    {
        Up(150);
        Go(3, 1);
        _dt = every / 60.0;
        var from = _sky.Pictures.Count;
        _pitch = -75;
        Go(12, 1, until: () => Y < 70);
        _pitch = Wings.LevelLook;
        Go(2.5, 1);
        Assert.EndsWith("Glide Tuck Stoop Unfurl Glide", Looks(from) + (Ride.Flight!.Look == AirLook.Unfurl ? " Glide" : ""));
        // It leans the same whether they are open or closed: no change of look moves the body.
        for (var i = from + 1; i < _sky.Pictures.Count; i++)
        {
            if (_sky.Pictures[i].Look == _sky.Pictures[i - 1].Look) continue;
            var turned = 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(_sky.Pictures[i].Lean, _sky.Pictures[i - 1].Lean)))) * 180 / Math.PI / _dt;
            Assert.True(turned < 130, $"{turned:0} degrees a second into {_sky.Pictures[i].Look}");
        }
        Assert.All(_sky.Pictures.Skip(from).Where(p => p.Look is AirLook.Tuck or AirLook.Stoop), p => Assert.StartsWith("saddle_air_stoop", p.Seat));
    }

    [Fact]
    public void AGentleGlideDownKeepsItsWingsOpenAndABeatOpensThemAtOnce()
    {
        Up(150);
        Go(3, 1);
        var from = _sky.Pictures.Count;
        _pitch = -14;
        Go(5, 1);
        Assert.DoesNotContain(_sky.Pictures.Skip(from), p => p.Look is AirLook.Tuck or AirLook.Stoop);
        _pitch = -60;
        Go(6, 1, until: () => Ride.Flight!.Look == AirLook.Stoop);
        Assert.Equal(AirLook.Stoop, Ride.Flight!.Look);
        Tap(Jump);
        Assert.Equal(AirLook.SurgeUp, Ride.Flight!.Look);
    }

    /// <summary>A press is answered in the same step by the wings, and the body rises as they press; then they stay open.</summary>
    [Fact]
    public void APressOfJumpIsOneStrongBeatAndTheBodyRisesWithIt()
    {
        Up(60);
        Go(4, 1);
        var (from, high) = (_sky.Pictures.Count, Y);
        Assert.Equal(AirLook.Glide, Ride.Flight!.Look);
        Go(_dt, 1, hold: Jump);
        Assert.Equal((AirLook.SurgeUp, "saddle_air_surge"), (Ride.Flight!.Look, _sky.Pictures[^1].Seat));
        double Pushes(double until)
        {
            var at = _sky.Orders[from - 1].Velocity.Y;
            return _sky.Orders.Skip(from).Take((int)(until / _dt)).Max(o => o.Velocity.Y) - at;
        }
        Go(2.5, 1);
        // Softly with the stroke: hardest at .38 s, fastest as the wings are down.
        Assert.InRange(Pushes(0.15), -0.5, 0.5);
        Assert.InRange(Pushes(0.38), 1.5, 5);
        Assert.True(Pushes(0.8) > 8 && Pushes(0.8) > 0.97 * Pushes(2), $"{Pushes(0.8):0.0} of {Pushes(2):0.0} m/s by .8 s");
        // What a beat is worth, less what a glide sinks meanwhile.
        Assert.InRange(Y - high, 3.5, 8.5);
        Assert.Equal("SurgeUp Glide", Looks(from));
    }

    [Fact]
    public void HeldItBeatsOneAfterTheOtherAndFlapsOnFromThem()
    {
        Up(30);
        Go(4, 1);
        var from = _sky.Pictures.Count;
        Go(2, 1, hold: Jump);
        Assert.Equal("SurgeUp SurgeAgain SurgeUp", Looks(from));
        // Out of the hover too, and back into it.
        Go(4, -1, hold: Sprint);
        Assert.Equal(AirLook.Hover, Ride.Flight!.Look);
        from = _sky.Pictures.Count;
        Tap(Jump, Sprint, -1);
        Go(2, -1, hold: Sprint);
        Assert.Equal("SurgeUp Hover", Looks(from));
    }

    /// <summary>With the simple setting only the first five looks are used.</summary>
    [Fact]
    public void TheSimpleLooksHaveNoDive()
    {
        _sky.PlainLooks = true;
        Up(150);
        _pitch = -75;
        Go(4, 1);
        Assert.DoesNotContain(_sky.Pictures, p => p.Look is AirLook.Tuck or AirLook.Stoop or AirLook.Unfurl);
    }

    [Fact]
    public void TheLogSaysWhatHappenedAndNoMore()
    {
        Up(15);
        Go(3);
        Tap(Sneak);
        Go(20, until: () => !Ride.Up);
        var lines = Notes.ToArray();
        Assert.Contains(lines, n => n.Contains("keys:") && n.Contains("Sprint pressed"));
        Assert.Contains(lines, n => n.Contains("on the ground after"));
        var seconds = _sky.Flown.Count * _dt;
        Assert.True(lines.Length < seconds + 16, $"{lines.Length} lines in {seconds:0} s");
    }

    // ------------------------------------------------------------------------------------------------------------ the roll

    /// <summary>Fast and level, high enough for a roll and low enough to land from. Not as fast as a boost.</summary>
    private protected void Fast()
    {
        Up(40);
        Go(3, 1, hold: Sprint);
        Go(6, 1, until: () => Ride.Flight!.Wings.Speed <= Wings.Powered);
        Assert.True(Ride.Flight!.Wings.Speed > 20);
    }

    private protected void TapTwice(float side, PlayerInputButtons hold = 0)
    {
        Go(0.1, 1, side, hold);
        Go(0.1, 1, 0, hold);
        Go(_dt, 1, side, hold);
    }

    // ------------------------------------------------------------------------------------------- what the animal's file says

    /// <summary>A rider gets on again: from here on they ride the pegasus as its file says now.</summary>
    private void Remounts() => Again(HorseGifts.Average);

    [Fact]
    public void OneThatCantStandInTheAirComesDownOnlyByTouchingDown()
    {
        using var heavy = FlightFileTests.Without("hover", "hover_off", "rein_in", "brake");
        Remounts();
        Up(15);
        Tap(Sneak);
        Go(1, 1);
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Assert.Contains(Notes, n => n.Contains("can't come down on the spot"));
        _pitch = -25;
        Go(30, 1, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Contains(_sky.Pictures, p => p.Look == AirLook.TouchDownRun);
        Assert.DoesNotContain(_sky.Pictures, p => p.Look is AirLook.Hover or AirLook.Brake);
    }

    [Fact]
    public void WithoutItsClipForTheWaterItStaysInTheLake()
    {
        using var dry = FlightFileTests.Without("water_off");
        Remounts();
        Afloat();
        Go(1, hold: Jump);
        Assert.Equal((0, -Reins.FloatsFrom), (_sky.TakeOffs, Y));
    }

    [Fact]
    public void WithoutItsClipsNoBeatAndNoRollIsSeen()
    {
        using var stiff = FlightFileTests.Without("surge_up", "surge_again", "roll_left", "roll_right");
        Remounts();
        Fast();
        var pushes = _world.Views[^1].Pushes;
        pushes.Clear();
        Tap(Jump, forward: 1);
        Go(1, 1);
        TapTwice(1, Sprint);
        Go(1, 1, hold: Sprint);
        Assert.DoesNotContain(pushes, p => p.Push == AirPush.Beats);
        Assert.DoesNotContain(_sky.Pictures, p => p.Look is AirLook.SurgeUp or AirLook.SurgeAgain or AirLook.RollLeft or AirLook.RollRight);
        Assert.DoesNotContain(Notes, n => n.Contains("barrel roll"));
    }

    [Fact]
    public void TheBodyItFliesWithIsTheAnimals()
    {
        var file = System.Text.Json.Nodes.JsonNode.Parse(Mounts.Files()["pegasus"])!;
        file["parts"]!["flies"]!["wings"]!["body"]!["flying"]!["radius"] = 3;
        using var broad = Mounts.With("pegasus", file.ToJsonString());
        Remounts();
        Go(0.4, hold: Jump);
        Assert.Equal(3f, _sky.TookOffWith!.BodyRadius);
    }

    private protected Vector3 Crown(int order) => Vector3.Transform(Vector3.UnitY, _sky.Orders[order].Attitude!.Value);

    /// <summary>Both ways in, with Sprint and forward held as the rider would: once round about its middle, which flies straight on meanwhile.</summary>
    [Theory]
    [InlineData(1, false, 1)]
    [InlineData(-1, false, 1)]
    [InlineData(1, true, 1)]
    [InlineData(-1, true, 1)]
    [InlineData(1, true, 4)]
    public void ABarrelRollTurnsItOnceRoundAboutItsMiddle(int side, bool dodge, int every)
    {
        Fast();
        _dt = every / 60.0;
        var bar = _wind.Share;
        if (dodge)
        {
            _world.Dodge = true;
            Go(_dt, 1, side, Sprint);
        }
        else TapTwice(side, Sprint);
        var (from, at) = (_sky.Pictures.Count - 1, _sky.Orders.Count - 1);
        Assert.Equal((AirLooks.Roll(side), "saddle_air_roll_" + (side < 0 ? "left" : "right")), (_sky.Pictures[from].Look, _sky.Pictures[from].Seat));
        Assert.True(_wind.Share < bar);
        // Its middle, step by step: where the feet are, and how the body stands on them. The order counts one step later.
        var middles = new List<Vector3>();
        var lowest = 1.0f;
        for (var i = 0; i < (int)Math.Round(1.2 / _dt); i++)
        {
            var told = _sky.Orders[^1].Attitude!.Value;
            Go(_dt, 1, dodge ? side : 0, Sprint);
            var feet = _sky.Now;
            middles.Add(new Vector3((float)feet.X, (float)feet.Y, (float)feet.Z) + Vector3.Transform(AirLooks.Pivot, told));
            lowest = Math.Min(lowest, Vector3.Transform(Vector3.UnitY, told).Y);
        }
        _world.Dodge = false;
        Assert.True(lowest < -0.8, $"it was never upside down: {lowest:0.00}");
        Assert.True(Crown(_sky.Orders.Count - 1).Y > 0.7);
        Assert.InRange(_sky.Pictures.Skip(from).Count(p => p.Look == AirLooks.Roll(side)) * _dt, 0.79, 0.81 + 2 * _dt);
        Assert.DoesNotContain(_sky.Pictures.Skip(from).SkipWhile(p => p.Look == AirLooks.Roll(side)), p => p.Look is AirLook.RollLeft or AirLook.RollRight);
        // The jink is four metres to that side; up and down the middle only drifts.
        var ahead = Vector3.Normalize((middles[^1] - middles[0]) with { Y = 0 });
        Assert.InRange(middles.Max(m => m.Y) - middles.Min(m => m.Y), 0, 1.5);
        for (var i = 2; i < middles.Count; i++)
        {
            var push = (middles[i] - 2 * middles[i - 1] + middles[i - 2]).Length() / _dt / _dt;
            Assert.True(push < 60, $"its middle is thrown about: {push:0} m/s² after {i * _dt:0.00} s");
        }
        Assert.True(ahead.Z > 0.95, $"{ahead}");
        Assert.Contains(Notes, n => n.Contains("barrel roll to the"));
    }

    [Fact]
    public void SteeringLeftRightLeftIsNoRoll()
    {
        Fast();
        foreach (var side in new[] { -1, 1, -1, 1, -1 })
        {
            Go(0.1, 1, side, Sprint);
            Go(0.05, 1, 0, Sprint);
        }
        Go(0.5, 1, hold: Sprint);
        Assert.DoesNotContain(_sky.Pictures, p => p.Look is AirLook.RollLeft or AirLook.RollRight);
    }

    [Theory]
    [InlineData("DoubleTap", true, false)]
    [InlineData("DodgeRoll", false, true)]
    [InlineData("Both", true, true)]
    [InlineData("Off", false, false)]
    public void TheSettingSaysWhichKeysRoll(string setting, bool taps, bool dodge)
    {
        _sky.RollKeys = AirReins.KeysFor(Enum.Parse<BarrelRoll>(setting));
        Fast();
        TapTwice(1);
        Assert.Equal(taps, Ride.Flight!.Wings.Rolls);
        Go(3, 1, hold: Sprint);
        _world.Dodge = true;
        Go(_dt, 1, -1);
        Assert.Equal(dodge, Ride.Flight!.Wings.Rolls);
    }

    /// <summary>Dodge Roll and Sneak may share a key: with a side held that is no tap that lands.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(0, 3)]
    public void DodgeRollWithASideNeverLands(int sneakLater, int dodgeLater)
    {
        Fast();
        for (var i = 0; i < 40; i++)
        {
            _world.Dodge = i >= dodgeLater;
            Go(_dt, 1, 1, i >= sneakLater ? Sneak : 0);
        }
        _world.Dodge = false;
        Go(1.5, 1);                                                            // and letting go of it is no tap either
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Assert.Single(Notes, n => n.Contains("barrel roll to the"));
        Assert.DoesNotContain(Notes, n => n.Contains("lands from"));
        // A Sneak still held from before, and let go in a dodge.
        Go(1, 1, hold: Sneak);
        Assert.Equal(FlightPart.ComesDown, Ride.Flight!.Part);
        Tap(Jump, Sneak, 1);
        Go(4, 1, hold: Sneak | Sprint);
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        _world.Dodge = true;
        Go(0.5, 1, -1);
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Assert.Equal(2, Notes.Count(n => n.Contains("barrel roll to the")));
        _world.Dodge = false;
        Go(1.5, 1);
        // Sneak alone still lands, and Sneak and Jump still get off.
        Tap(Sneak, 0, 1);
        Assert.Equal(FlightPart.ComesDown, Ride.Flight!.Part);
        Tap(Jump, 0, 1);
        Go(1, 1);
        Go(0.1, 1, hold: Sneak);
        Go(1, 1, hold: Sneak | Jump, until: () => _saddle.RideCount == 0);
        Assert.Equal(["air"], _left);
    }

    /// <summary>Whoever gets off in the middle of one is let go when it is round and level, not on their head.</summary>
    [Fact]
    public void WhoGetsOffInARollIsLetGoAfterIt()
    {
        Fast();
        TapTwice(1);
        Go(0.1, 1, hold: Sneak);
        Go(2, 1, hold: Sneak | Jump, until: () => _saddle.RideCount == 0);
        Assert.Equal(["air"], _left);
        Assert.Contains(Enumerable.Range(0, _sky.Orders.Count).Where(i => _sky.Orders[i].Attitude is not null), i => Crown(i).Y < -0.9);
        Assert.True(Math.Abs(Quaternion.Dot(_sky.Orders[^2].Attitude!.Value, Heading())) > 0.999);
    }

    /// <summary>
    /// Sent home, removed or dead in the middle of a roll: the body goes two steps later whatever we do, so there is no time to finish it. It stands up in one step, and only
    /// then its rider is let go. Whether the end comes before or after our own step of that moment.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoIsPutOffInARollStandsUpright(bool dies)
    {
        Fast();
        TapTwice(1);
        Go(0.35, 1);
        Assert.True(Crown(_sky.Orders.Count - 1).Y < 0);
        if (dies) _saddle.HorseFell(Horse);
        else _saddle.EndRide(Horse, StableReply.No("ride/sent-home"));
        Assert.Equal(0, _world.LetGoCalls);
        Assert.Equal(1, Crown(_sky.Orders.Count - 1).Y, 0.001);
        Go(_dt, 1);
        Assert.Equal(0, _world.LetGoCalls);                                    // told, and not yet sure to be done
        Assert.Equal(1, Crown(_sky.Orders.Count - 1).Y, 0.001);                // and the roll doesn't go on over it
        Go(_dt, 1);
        Assert.Equal(1, _world.LetGoCalls);
        Assert.Empty(_saddle.Rides);
        Assert.Equal([dies ? "ground" : "air"], _left);
        Assert.Equal(dies ? 0 : 1, _world.KeysTold(Rider).Count(k => k == "ride/sent-home"));
        Assert.True((_sky.Orders[^1].Velocity - _sky.Orders[^2].Velocity).Length() < 1);
    }

    [Fact]
    public void ABodyThatTakesNoOrdersIsNotWaitedFor()
    {
        Fast();
        TapTwice(1);
        Go(0.35, 1);
        _sky.TakesNone = true;
        _saddle.EndRide(Horse, StableReply.No("ride/sent-home"));
        Assert.Equal(1, _world.LetGoCalls);
    }

    /// <summary>To land or to brake it comes round first.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALandingOrABrakeInARollWaitsForItsEnd(bool lands)
    {
        Fast();
        TapTwice(-1);
        var from = _sky.Pictures.Count - 1;
        if (lands) Tap(Sneak);
        Go(2, lands ? 0 : -1, hold: lands ? 0 : Sprint);
        Assert.InRange(_sky.Pictures.Skip(from).TakeWhile(p => p.Look == AirLook.RollLeft).Count() * _dt, 0.79, 0.85);
        Assert.StartsWith("RollLeft ReinIn", Looks(from));
        if (!lands) return;
        Go(25, until: () => !Ride.Up);
        Assert.False(Ride.Up);
    }

    [Fact]
    public void ARefusedRollSaysWhyInTheLog()
    {
        Fast();
        Go(3, -1, hold: Sprint);
        _world.Dodge = true;
        Go(0.1, -1, 1, Sprint);
        Assert.Contains(Notes, n => n.Contains("no barrel roll"));
        Assert.DoesNotContain(_sky.Pictures, p => p.Look is AirLook.RollLeft or AirLook.RollRight);
    }

    // ------------------------------------------------------------------------------------------------------- the roll's keys

    private static List<int> Rolls(RollKey keys, params (double Seconds, double Side, bool Dodge)[] parts)
    {
        var (watch, rolls) = (new RollKeys(), new List<int>());
        foreach (var (seconds, side, dodge) in parts)
            for (var i = 0; i < (int)Math.Round(seconds * 60); i++)
                if (watch.Step(1 / 60.0, side, dodge, keys) is var roll and not 0) rolls.Add(roll);
        return rolls;
    }

    [Fact]
    public void TwoTapsToOneSideRollAndSteeringNever()
    {
        const RollKey Tap = RollKey.DoubleTap;
        Assert.Equal([1], Rolls(Tap, (0.1, 1, false), (0.1, 0, false), (0.5, 1, false)));
        Assert.Equal([-1], Rolls(Tap, (0.1, -1, false), (0.1, 0, false), (0.1, -1, false), (0.1, 0, false), (0.1, -1, false), (0.1, 0, false)));
        Assert.Empty(Rolls(Tap, (0.1, -1, false), (0.05, 0, false), (0.1, 1, false), (0.05, 0, false), (0.1, -1, false)));      // left, right, left
        Assert.Empty(Rolls(Tap, (0.1, -1, false), (0.1, 1, false), (0.1, -1, false), (0.1, 1, false)));
        Assert.Empty(Rolls(Tap, (0.25, 1, false), (0.03, 0, false), (0.3, 1, false)));                                          // the first one was held
        Assert.Empty(Rolls(Tap, (0.1, 1, false), (0.25, 0, false), (0.3, 1, false)));                                           // too late
        Assert.Empty(Rolls(RollKey.DodgeRoll, (0.1, 1, false), (0.1, 0, false), (0.5, 1, false)));
    }

    [Fact]
    public void DodgeRollWithASideRollsOncePerPress()
    {
        const RollKey Dodge = RollKey.DodgeRoll;
        Assert.Equal([1], Rolls(Dodge, (0.5, 1, false), (1, 1, true)));
        Assert.Equal([-1], Rolls(Dodge, (0.3, 0, true), (1, -1, true), (0.2, 0, true), (0.5, 1, true)));
        Assert.Empty(Rolls(Dodge, (1, 0, true)));
        Assert.Empty(Rolls(RollKey.DoubleTap, (0.5, 1, false), (1, 1, true)));
    }
}

/// <summary>All of it once more in a game that says itself what the body has met, and flies it with a shape that holds its rider.</summary>
public sealed partial class ToldFlightTests() : FlightTests(tells: true)
{
    /// <summary>A deer in its way, or another player: it slides along them, however hard, and nobody crashes.</summary>
    [Fact]
    public void IntoSomethingAliveItNeverCrashes()
    {
        Fast();
        var at = _world.Places[_sky.Body];
        _sky.Wall(at.X, at.Z + 20, 180, alive: true);
        Go(2, 1, hold: PlayerInputButtons.Sprint);
        Assert.True(Ride.Up);
        Assert.Empty(_moments.Crashes);
        Assert.Empty(_world.Lost);
        Assert.Contains(Notes, n => n.Contains("brushes something alive"));
        Assert.True(_world.Places[_sky.Body].Z < at.Z + 20);
        _yaw = 180;
        Go(8, 1, hold: PlayerInputButtons.Sprint, until: () => _world.Places[_sky.Body].Z < at.Z);
        Assert.True(_world.Places[_sky.Body].Z < at.Z);
    }

    /// <summary>It runs out along a wall and into it: the wall is hit harder than the ground, which isn't told of then, and is under its hooves all the same.</summary>
    [Fact]
    public void AlongAWallItStillRunsOnTheGround()
    {
        Up(40);
        _pitch = -18;
        Go(20, 1, until: () => Ride.Flight!.Part == FlightPart.TouchesDown);
        Assert.Equal(FlightPart.TouchesDown, Ride.Flight!.Part);
        var at = _world.Places[_sky.Body];
        _sky.Wall(at.X, at.Z + 3, 110);
        Go(5, 1, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        Assert.Empty(_moments.Crashes);
        Assert.True(_world.Places[_sky.Body].X > at.X + 1, "the wall turned it");
        Assert.DoesNotContain(Notes, n => n.Contains("falls away"));
    }

    /// <summary>What it met last stays in the reading for as long as it flies: that is one hit and not one in every step.</summary>
    [Fact]
    public void OneHitIsOneHit()
    {
        Fast();
        var at = _world.Places[_sky.Body];
        _sky.Wall(at.X, at.Z + 10, 110);
        Go(1.5, 1);
        _sky.Rock.Clear();
        var brushed = Notes.Count(n => n.Contains("brushes"));
        Assert.True(brushed > 0);
        _yaw = 180;
        Go(12, 1, until: () => _world.Places[_sky.Body].Z < at.Z);
        Assert.Equal(brushed, Notes.Count(n => n.Contains("brushes")));
        Assert.True(_world.Places[_sky.Body].Z < at.Z);
    }

    // ----------------------------------------------------------------------------------- the game's own trees and rocks, which its look down doesn't see

    /// <summary>It stands in the air over (0, 0), so high, with an empty bar in its body on foot or in the one it flies with, and nothing holds it there from now on.</summary>
    private WorldPosition Tired(double height, bool walks, int every, double bar = 0.05)
    {
        (_sky.Walks, _dt) = (walks, every / 60.0);
        Up(height);
        Go(4, -1, hold: PlayerInputButtons.Sprint);
        Bar(bar);
        return _sky.Now;
    }
    /// <summary>The longest time in which something touched it and it got no farther than a metre, since this step.</summary>
    private double Hung(int from)
    {
        var (longest, begins) = (0.0, from);
        for (var i = from; i < _sky.Ways.Count; i++)
        {
            var (at, _) = _sky.Ways[i];
            while (begins < i && (!_sky.Ways[begins].Touched || Far(_sky.Ways[begins].At, at) > 1)) begins++;
            if (_sky.Ways[i].Touched) longest = Math.Max(longest, (i - begins) * _dt);
        }
        return longest;
    }
    private static double Far(WorldPosition a, WorldPosition b) => new Vector3((float)(a.X - b.X), (float)(a.Y - b.Y), (float)(a.Z - b.Z)).Length();
    private int Said(string what) => Notes.Count(n => n.Contains(what));

    /// <summary>A treetop or a boulder that is under its feet carries it, as the ground does: it stands, once, and gets its breath back there.</summary>
    [Theory]
    [InlineData(true, 2, 60)]
    [InlineData(false, 2, 60)]
    [InlineData(true, 1, 60)]
    [InlineData(false, 4, 60)]
    [InlineData(true, 2, 25)]
    [InlineData(false, 2, 25)]
    public void OnATreetopThatCarriesItItStands(bool walks, int every, double height)
    {
        var at = Tired(height, walks, every);
        _sky.Ball(at.X, at.Y - 9, at.Z + 1, 8);
        Go(6, until: () => !Ride.Up);
        Assert.False(Ride.Up, string.Join("\n", Notes));
        Assert.InRange(Y, at.Y - 3, at.Y - 0.9);
        Assert.Equal((1, 0), (Said("touches down"), Said("flies on")));
        Assert.Contains(Notes, n => n.Contains("touches down") && n.Contains("Prop, under its feet"));
        Assert.Equal(AirPlace.Ground, _sky.Place);
        Assert.Empty(_moments.Crashes);
        // The ground of the horse's own steps, from here on.
        var top = Y;
        _sky.GroundAt = _ => top;
        var before = Share;
        Go(5);
        Assert.False(Ride.Up);
        Assert.True(Share > before + 0.25, $"{before:0.00} to {Share:0.00}");
    }

    /// <summary>Between two boughs that hold it by its body there is nothing under its feet: off to the side, within a second, and it flies. Where they leave it the way
    /// it goes it is only held for a moment, and nothing has to be done.</summary>
    [Theory]
    [InlineData(true, 2, 1, 0)]
    [InlineData(false, 2, 1, 0)]
    [InlineData(true, 2, 0, 1)]
    [InlineData(false, 2, 0, 1)]
    [InlineData(true, 4, 0, 1)]
    [InlineData(false, 1, 0, 1)]
    public void WhatHoldsItAndDoesntCarryItItSlidesOff(bool walks, int every, int x, int z)
    {
        var at = Tired(45, walks, every);
        var low = walks ? 1.0 : 1.4;
        foreach (var side in new[] { -1.3, 1.3 }) _sky.Ball(at.X + x * side, at.Y - 0.6 - 1.1 + low, at.Z + z * side, 1.1);
        var from = _sky.Ways.Count;
        Go(7);
        var says = $"{at} to {_sky.Now}, held for {Hung(from):0.00} s; " + string.Join("\n", Notes);
        Assert.True(Ride.Up, says);
        Assert.True(Said("Prop") > 0, says);
        Assert.True(Hung(from) < 1.2, says);
        Assert.True(z == 0 || Said("slides off") is 1 or 2, says);
        // On the round of a bough its feet may find something for a moment.
        Assert.True((Said("touches down"), Said("no ground to run on"), _sky.Drops) is (0 or 1, 0, 0), $"{_sky.Drops} drops; " + says);
        Assert.InRange(_sky.Now.Y, 1, at.Y - 3);
    }

    /// <summary>With boughs all round it no side is free. It beats itself free, however little breath it has.</summary>
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 2)]
    [InlineData(true, 4)]
    [InlineData(false, 1)]
    public void HeldAllRoundItBeatsItselfFree(bool walks, int every)
    {
        var at = Tired(45, walks, every);
        var low = walks ? 1.0 : 1.4;
        for (var i = 0; i < 6; i++) _sky.Ball(at.X + 1.6 * Math.Sin(i * Math.PI / 3), at.Y - 0.6 - 1.1 + low, at.Z + 1.6 * Math.Cos(i * Math.PI / 3), 1.25);
        Go(6, until: () => Said("slides off") > 0);
        Assert.True(Said("slides off") == 1, string.Join("\n", Notes));
        var (held, from) = (_sky.Now, _sky.Ways.Count);
        Go(5);
        var now = _sky.Now;
        Assert.True(Ride.Up, string.Join("\n", Notes));
        Assert.True(Hung(from) < 1.2, $"held for {Hung(from):0.00} s\n" + string.Join("\n", Notes));
        Assert.True(Math.Sqrt(Math.Pow(now.X - held.X, 2) + Math.Pow(now.Z - held.Z, 2)) > 5, $"{held} to {now}; " + string.Join("\n", Notes));
        Assert.InRange(Said("beats itself free"), 0, 2);
        Assert.InRange(Said("slides off"), 1, 3);
        Assert.Equal(0, Said("no ground to run on"));
    }

    /// <summary>Called down over a treetop it stands on that; and where that is only two boughs, it comes down between or beside them.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void CalledDownItStandsOnATreetopOrBesideIt(bool walks, bool carries)
    {
        var at = Tired(60, walks, 2, bar: 0.9);
        if (carries) _sky.Ball(at.X, at.Y - 13, at.Z, 8);
        else foreach (var side in new[] { -1.3, 1.3 }) _sky.Ball(at.X + side, at.Y - 5, at.Z, 1.1);
        Go(0.1, -1, hold: PlayerInputButtons.Sprint | PlayerInputButtons.Sneak);
        Go(30, until: () => !Ride.Up);
        Assert.False(Ride.Up, string.Join("\n", Notes));
        if (carries) Assert.InRange(Y, at.Y - 7, at.Y - 4.8);
        else Assert.Equal(0, Y, 0.05);
        Assert.Equal(0, Said("flies on"));
        Assert.Empty(_moments.Crashes);
    }

    /// <summary>Called down into a ring of boughs it can't stand there, and its rider is told.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CalledDownWhereItOnlyHangsItFliesOnAndItsRiderIsTold(bool walks)
    {
        var at = Tired(60, walks, 2, bar: 0.9);
        for (var i = 0; i < 6; i++) _sky.Ball(at.X + 1.6 * Math.Sin(i * Math.PI / 3), at.Y - 5, at.Z + 1.6 * Math.Cos(i * Math.PI / 3), 1.25);
        Go(0.1, -1, hold: PlayerInputButtons.Sprint | PlayerInputButtons.Sneak);
        Go(8, until: () => _world.KeysTold(Rider).Any());
        Assert.True(_world.KeysTold(Rider).Contains("air/not-here"), string.Join("\n", Notes));
        Assert.Equal(FlightPart.Flies, Ride.Flight!.Part);
        Go(3);
        Assert.True(Ride.Up);
        Assert.True(Far(_sky.Now, at) > 5, $"{at} to {_sky.Now}\n" + string.Join("\n", Notes));
    }

    /// <summary>Nose down its body reaches lower than its feet, a good step ahead of them. What it hits with that doesn't carry it: it falls off, catches itself and flies on, or
    /// its feet come onto the treetop as it turns upright. It never stops flying where nothing is under them.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void HeadFirstIntoATreetopItNeverLiesInTheAir(int every)
    {
        _dt = every / 60.0;
        Up(150);
        Go(2, 1);
        _pitch = -85;
        Go(10, 1, until: () => _sky.Now.Y < 95);
        var (now, told) = (_sky.Now, _sky.Orders[^1]);
        Assert.True(Vector3.Transform(Vector3.UnitY, told.Attitude!.Value).Y < 0.5, $"{told}");
        // Where the lower end of its body is in a third of a second: a bough's round top, and nothing below its feet.
        var hits = Vector3.Transform(new Vector3(0, 1.5f, 0.1f), told.Attitude.Value) + told.Velocity / 3 - new Vector3(0, 0.5f + 0.9f, 0);
        var bough = new WorldPosition(now.X + hits.X, now.Y + hits.Y, now.Z + hits.Z);
        _sky.Ball(bough.X, bough.Y, bough.Z, 0.9);
        Go(1, 1, until: () => Said("crashes into") > 0);
        _pitch = Wings.LevelLook;
        Go(4, 1);
        var says = $"{_sky.Drops} drops, {_sky.Now}, the bough {bough}\n" + string.Join("\n", Notes);
        Assert.True(Ride.Up ? _sky.Drops == 0 && Said("has its wings again") == 1 : Far(_sky.Now, bough) < 1, says);
        Assert.True(Notes.Any(n => n.Contains("crashes into a top (Prop") && n.Contains("beside its feet")), says);
    }

    /// <summary>Upside down in a roll its rider is what it touches a treetop with, and not its feet.</summary>
    [Fact]
    public void UpsideDownNothingIsUnderItsFeet()
    {
        Fast();
        TapTwice(1, Boost);
        var crown = 1.0f;
        // Past the middle of the roll its feet come down again, over its rider.
        Go(1, 1, hold: Boost, until: () => crown < -0.7f && Crown(_sky.Orders.Count - 1).Y > crown || (crown = Crown(_sky.Orders.Count - 1).Y) > 2);
        Assert.True(crown < -0.7f, $"{crown}");
        // The top of a wide tree, where its rider's head is.
        var top = _sky.Now.Y + Vector3.Transform(new Vector3(0, 2.5f, 0.1f), _sky.Orders[^1].Attitude!.Value).Y - 0.1;
        _sky.Rock.Add(new(p => (top - p.Y, Vector3.UnitY), 0, 0, Prop: true));
        Go(3 * _dt, 1, hold: Boost);
        var says = $"{_sky.Now}, the top {top:0.0}\n" + string.Join("\n", Notes);
        Assert.True(Said("a top (Prop") > 0, says);
        Assert.True(Said("the ground (Prop") == 0, says);
    }

    /// <summary>Slow past a tree, a cliff or under a roof nothing holds it: there it does what it always did.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AWallAndARoofHoldNobody(bool walks)
    {
        var at = Tired(45, walks, 2);
        _sky.Wall(at.X, at.Z + 2, 180);
        Go(5, 1);
        Assert.Equal(0, Said("slides off"));
        _sky.Rock.Clear();
        Bar(0.9);
        Go(3, -1, hold: PlayerInputButtons.Sprint);
        var roof = _sky.Now.Y + 4;
        _sky.Roof(_ => roof);
        Go(4, hold: PlayerInputButtons.Jump);
        Assert.Equal(0, Said("slides off"));
    }
}
