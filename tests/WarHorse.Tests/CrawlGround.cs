// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using static WarHorse.WallSense;

namespace WarHorse.Tests;

/// <summary>Made-up ground: how far a place is from it, below zero inside. A ball rolls over it as over the game's, a ray meets it, and a body on its feet walks over what it can step onto.</summary>
internal sealed class ShapeLand(Func<Vector3, float> off, Func<Vector3, ushort>? made = null) : IRollingLand
{
    internal const ushort Rock = 0xff07, Lava = 0xff22, Tar = 0xff33, Block = 0xff9b;
    /// <summary>The game hasn't loaded it yet.</summary>
    internal bool Missing;
    /// <summary>Balls rolled since somebody looked.</summary>
    internal int Rolls;

    /// <summary>Solid from there on ahead (+Z), up to a height. Level ground at 0 before it.</summary>
    internal static ShapeLand Ledge(float high, ushort made = Rock) => new(p => Math.Min(p.Y, Corner(-p.Z, p.Y - high)), _ => made);
    /// <summary>High ground that ends at Z 0.</summary>
    internal static ShapeLand Brink(float high) => new(p => Math.Min(p.Y, Corner(p.Z, p.Y - high)), _ => Rock);
    /// <summary>Up a ledge at Z -14, and at Z 0 a drop.</summary>
    internal static ShapeLand LedgeAndBrink(float from, float high) =>
        new(p => Math.Min(p.Y, Math.Min(Corner(p.Z, p.Y - from), Corner(Math.Max(p.Z, -14 - p.Z), p.Y - high))), _ => Rock);
    /// <summary>Up a ledge it can only crawl over, and there a roof hangs over the ground ahead, so high up.</summary>
    internal static ShapeLand Under(float roof) => new(p => Math.Min(Math.Min(p.Y, Corner(-2.5f - p.Z, p.Y - 1.2f)), Corner(-p.Z, 1.2f + roof - p.Y)), _ => Rock);
    /// <summary>Level ground that rises ahead by so many degrees, up to a height.</summary>
    internal static ShapeLand Slope(double degrees, float high)
    {
        var (sin, cos) = MathF.SinCos((float)(degrees * Math.PI / 180));
        return new(p => Math.Min(p.Y, Math.Max(p.Y * cos - p.Z * sin, p.Y - high)), _ => Rock);
    }

    /// <summary>What lies behind two planes that stand square to each other.</summary>
    private static float Corner(float a, float b) => a > 0 && b > 0 ? MathF.Sqrt(a * a + b * b) : Math.Max(a, b);

    internal float Off(WorldPosition at) => off(new((float)at.X, (float)at.Y, (float)at.Z));

    public Rolled Roll(WorldPosition from, Vector3 way, float radius)
    {
        Rolls++;
        if (Missing) return default;
        var far = way.Length();
        if (Off(from) < radius) return new(true, true, true, 0);
        if (far < 1e-6f) return new(true, false, false, 0);
        for (float t = 0; ;)
        {
            var room = Off(Add(from, way * (t / far))) - radius;
            if (room < 0.0005f) return new(true, false, true, Math.Max(0, t - 0.0005f));
            if ((t += Math.Max(room, 0.001f)) >= far) return new(true, false, false, far);
        }
    }

    internal VoxelRayResult Ray(WorldPosition a, WorldPosition b)
    {
        if (Missing) return new(false, "NotLoaded", null);
        var on = Roll(a, Delta(b, a), 0.001f);
        if (!on.Hit) return new(true, null, null);
        var at = Add(a, Vector3.Normalize(Delta(b, a)) * on.Metres);
        return new(true, null, new(at, on.Metres, 999, made?.Invoke(new((float)at.X, (float)at.Y, (float)at.Z)) ?? Rock));
    }

    /// <summary>The ground under a place, no further down than that.</summary>
    internal GroundHeightReading Floor(WorldPosition top, double down)
    {
        if (Missing) return new(false, "NotLoaded", false, 0);
        if (Off(top) < 0) return new(true, null, true, top.Y) { Inside = true };
        var on = Roll(top, -Vector3.UnitY * (float)down, 0.001f);
        return on.Hit ? new(true, null, true, top.Y - on.Metres) : new(true, null, false, 0);
    }
}

/// <summary>A whole ride on such ground, from the rider's keys to where the body is: on its feet it goes as the mod drives it, and over rock where the crawl puts it.</summary>
internal sealed class CrawlRide : IWallHost, IDisposable
{
    internal static readonly EntityId Body = new(2048), Rider = new(16);
    private const double Steps = 0.85;
    private readonly IDisposable _both = TwoMounts.Load();
    private readonly double _dt;
    private ulong _step;
    private bool _stands = true;
    private FlightVelocity? _next;
    private double _top, _rises;
    internal readonly FakeWorld Game = new() { SeatBody = Body, CanDrive = true, CanMoveRiders = true, KnowsFeet = true, FloatsAt = 0.5 };
    internal readonly SaddleCoordinator Saddle;
    internal readonly HorseWind Wind;
    internal readonly ShapeLand Ground;

    /// <summary>Where it was in each step, how it lay, how fast it went there, and how fast it goes along what is under it.</summary>
    internal readonly record struct Was(double When, WorldPosition At, Quaternion Lies, double Pace, double Goes, bool Crawls, bool Clings, bool Air);
    internal readonly List<Was> Went = [];
    /// <summary>Metres it fell through the air, each time it came down.</summary>
    internal readonly List<double> Falls = [];
    internal int Launches, Drops, Landings;
    internal Action<CrawlRide>? Told;
    internal bool Flying, Refuses, RefusesOrders;
    /// <summary>A bush, a root, somebody's cart: nothing that any look finds. It stops a body that is laid somewhere until that is lifted over it; feet get over it. From where to where, and so high.</summary>
    internal (double From, double To, double Top)? Unseen;
    internal int Stopped;

    internal Ride Ride => Saddle.Rides.Single();
    internal bool Rides => Saddle.Rides.Any();
    internal WorldPosition Feet => Game.Places[Body];
    internal Quaternion Lies { get; private set; } = Quaternion.Identity;
    internal double Seconds => _step * _dt;
    internal bool OnItsFeet => _stands && !Flying;
    internal Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, Lies);

    internal CrawlRide(ShapeLand ground, WorldPosition from, double yaw = 0, int hertz = 30)
    {
        (Ground, _dt) = (ground, 1.0 / hertz);
        var mount = Mounts.Find("salamander")!;
        var owner = new CharacterKey(5, Guid.NewGuid());
        Wind = new HorseWind(mount.Gaits);
        Game.Depths = this;
        Game.Fire = new FakeHeat(Game);
        Game.FloorUnder = (at, down) => Ground.Floor(at, down);
        Game.Floor = at => _stands ? at.Y : at.Y - 1;
        (Game.Places[Body], Game.Yaws[Body]) = (from, yaw);
        Game.Characters[Rider] = owner;
        Game.SetHealth(Body, 500, 500);
        Lies = Upright();
        Saddle = new SaddleCoordinator(Game, new SaddleCombatEngine(Game), null!) { WindOf = _ => Wind };
        Saddle.Offer(new HorseBody(Body, owner, default, mount.Coats[0].Key));
        Game.Press(Rider, Body);
        Game.SeatAll();
        Go(0.5);
        Went.Clear();
    }

    private Quaternion Upright() => Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(Game.Yaws[Body] * Math.PI / 180));

    /// <summary>Forward, at a trot or at a gallop.</summary>
    internal void Forward(double seconds, bool gallop = false, Func<bool>? until = null) => Go(seconds, Vector2.UnitY, gallop, until: until);

    internal void Go(double seconds, Vector2 move = default, bool sprint = false, bool tap = false, bool crouch = false, Func<bool>? until = null)
    {
        for (var i = 0; i < (int)Math.Round(seconds / _dt) && until?.Invoke() != true; i++)
        {
            _step++;
            var press = i > 0 ? 0 : (tap ? PlayerInputButtons.Jump : 0) | (crouch ? PlayerInputButtons.Sneak : 0);
            Game.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                PlayerInputFields.Move | PlayerInputFields.Jump | PlayerInputFields.Sprint | PlayerInputFields.Look | PlayerInputFields.Sneak,
                _step, _step, move, Vector3.UnitZ, press | (sprint ? PlayerInputButtons.Sprint : 0), press, 0);
            var (was, stood) = (Feet, OnItsFeet);
            if (Flying) Lays();
            else Walks();
            Saddle.Tick(new(_step, _dt));
            Wind.EndStep(_dt, WindRules.Of(Game.Rules));
            Game.StepMoves();
            Game.SeatAll();
            var ride = Saddle.Rides.FirstOrDefault();
            // On its feet it steps up and down as every animal does.
            var went = Delta(Feet, was);
            var pace = (stood && OnItsFeet ? went with { Y = 0 } : went).Length() / _dt;
            Went.Add(new(Seconds, Feet, Lies, pace, ride?.Crawls == true ? Math.Abs(ride.Crawling!.Speed) : pace, ride?.Crawls == true, ride?.Clings == true, !_stands && !Flying));
            Told?.Invoke(this);
        }
    }

    private void Walks()
    {
        var order = Game.Driven.Count > 0 ? Game.Driven[^1] : default;
        var travel = new Vector3(order.Move.X, 0, order.Move.Y) * (float)(order.Speed * _dt);
        if (_stands && order.Jump) (_stands, _rises, _top) = (false, 7, Feet.Y);
        var at = Feet;
        var to = Add(at, travel);
        // What it can't step onto stops it.
        if (Ground.Off(to with { Y = to.Y + Steps }) < 0.02) to = at;
        if (_stands)
        {
            if (Ground.Floor(to with { Y = to.Y + Steps }, 2 * Steps) is { Found: true, Inside: false } floor) to = to with { Y = floor.Height };
            else (_stands, _rises, _top) = (false, 0, at.Y);
        }
        if (!_stands)
        {
            _rises = Math.Max(_rises - 25 * _dt, -20);
            var y = to.Y + _rises * _dt;
            if (_rises < 0 && Ground.Floor(to with { Y = to.Y + 0.1 }, to.Y + 0.1 - y) is { Found: true } floor)
            {
                (y, _stands) = (floor.Inside ? to.Y : floor.Height, true);
                Falls.Add(_top - y);
            }
            to = to with { Y = y };
            _top = Math.Max(_top, y);
        }
        Game.Places[Body] = to;
        if (order.Look != default) Game.Yaws[Body] = Math.Atan2(order.Look.X, order.Look.Y) * 180 / Math.PI;
        Lies = Upright();
    }

    /// <summary>It obeys an order a step later, no faster than that allows.</summary>
    private void Lays()
    {
        if (_next is not { } order) return;
        _next = null;
        var pivot = order.Pivot!.Value;
        var was = Add(Feet, Vector3.Transform(pivot, Lies));
        var travel = Delta(order.Place!.Value, was);
        var most = (float)(order.MaxMetresPerSecond!.Value * _dt);
        if (travel.Length() > most) travel = Vector3.Normalize(travel) * most;
        Lies = order.Attitude!.Value;
        var to = Add(Add(was, travel), -Vector3.Transform(pivot, Lies));
        if (Unseen is { } thing && to.Z > thing.From && Feet.Z < thing.To && to.Y < thing.Top) (to, Stopped) = (Feet with { Y = to.Y }, Stopped + 1);
        Game.Places[Body] = to;
        if (Math.Abs(Ahead.Y) < 0.99f) Game.Yaws[Body] = Math.Atan2(Ahead.X, Ahead.Z) * 180 / Math.PI;
    }

    public IRollingLand Land => Ground;
    public WallSense WallSense() => new(Ground.Ray);
    public AirNow Read(RideSnapshot ride) => new(Flying ? AirPlace.Air : AirPlace.Ground, null, default, default, LandNo.None, null, null);
    public string? TakeWall(RideSnapshot ride, Clings how, double height, out bool later)
    {
        later = false;
        if (Refuses) return "No";
        Launches++;
        (Flying, _next, Lies) = (true, null, Upright());
        return null;
    }
    public bool Grip(RideSnapshot ride, in FlightVelocity order)
    {
        if (RefusesOrders) return false;
        _next = order;
        return true;
    }
    public bool Drop(RideSnapshot ride)
    {
        if (!Flying) return true;
        Drops++;
        (Flying, _stands, _rises, _top) = (false, false, 0, Feet.Y);
        if (Ground.Floor(Feet with { Y = Feet.Y + 0.3 }, 0.6) is { Found: true, Inside: false } floor) (Game.Places[Body], _stands) = (Feet with { Y = floor.Height }, true);
        Lies = Upright();
        return true;
    }
    public void Landed(RideSnapshot ride)
    {
        Landings++;
        Drop(ride);
    }
    public double WaterOver(WorldPosition ground) => 0;
    public void Breathe(EntityId horse) { }
    public string? TakeOff(RideSnapshot ride, out bool later) => throw new NotSupportedException();
    public bool Fly(RideSnapshot ride, in AirOrder order) => throw new NotSupportedException();
    public void Dispose() => _both.Dispose();
}
