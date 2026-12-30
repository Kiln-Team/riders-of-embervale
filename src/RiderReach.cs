// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Kiln;

namespace WarHorse;

/// <summary>A place in the world as the game keeps it: metres in 32.32 fixed point, a turn, a size.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct WorldPlace
{
    internal const double One = 4294967296.0;
    internal long X, Y, Z;
    internal Quaternion Turn;
    internal Vector3 Size;

    internal readonly bool Is(in WorldPlace other) => X == other.X && Y == other.Y && Z == other.Z && Turn == other.Turn;

    /// <summary>Metres from one to the other.</summary>
    internal readonly double From(in WorldPlace other) => Math.Sqrt(Math.Pow((X - other.X) / One, 2) + Math.Pow((Y - other.Y) / One, 2) + Math.Pow((Z - other.Z) / One, 2));
}

/// <summary>Which event of which attack a box belongs to (keen::ecs::SequenceEventCollider).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BoxEvent { internal uint Sequence; internal byte Part; internal Guid Id; }

/// <summary>What something hangs on (keen::ecs::ServerSlotAttachment): whose hand.</summary>
[StructLayout(LayoutKind.Explicit, Size = 0x30)]
internal struct OnHand { [FieldOffset(0x2c)] internal uint Target; }

/// <summary>Who sits where, whose blade is on its way, and where that puts the box of their blow. The mod's own steps tell it, and the game's threads ask it.</summary>
internal sealed class Reaches
{
    /// <summary>Seconds after which a seat nobody spoke of again is none.</summary>
    internal const double Forgets = .3;
    /// <summary>Seconds within which the sweep of a hit goes on from the one before, and metres it may have come by then. Whoever is farther off was set down there: nothing is swept on the way.</summary>
    private const double GoesOn = .15, Leaps = 4;

    private sealed record Seat(double X, double Y, double Z, double Yaw, double Look, MountBody Body, double At, Vector3 Goes);
    private sealed record Swing(BlowSide Side, double Began, double From, double To, double Ends, double Weight);

    private readonly ConcurrentDictionary<uint, Seat> _seats = new();
    private readonly ConcurrentDictionary<uint, Swing> _swings = new();
    private readonly ConcurrentDictionary<uint, (double Ground, double Free)> _lies = new();
    private readonly ConcurrentDictionary<Guid, BlowBox?> _boxes = new();
    private readonly ConcurrentDictionary<uint, (WorldPlace To, Guid Blow, double First, double At)> _went = new();
    // Asked for every slice of two programs whether anybody rides or not: an empty dictionary takes all its locks to say so.
    private volatile bool _strikes;

    /// <summary>Nobody strikes from up there. It becomes true on the tick thread alone, between two steps.</summary>
    internal bool Quiet => !_strikes;

    /// <summary>This rider's swing isn't over yet.</summary>
    internal bool Strikes(uint rider) => _swings.ContainsKey(rider);

    /// <summary>The side this rider's swing goes to, or null: they strike nobody just now.</summary>
    internal BlowSide? SideOf(EntityId rider) => _swings.TryGetValue(rider.Value, out var swing) ? swing.Side : null;

    /// <summary>In every step: where a rider sits, which way the nose is and how far to its right they look, in degrees.</summary>
    internal void Sits(EntityId rider, double x, double y, double z, double yaw, double look, in MountBody body, double now)
    {
        // The game counts its hits after everybody has gone on by one step.
        var goes = _seats.TryGetValue(rider.Value, out var was) && now - was.At is > 0 and < Forgets ? new Vector3((float)(x - was.X), (float)(y - was.Y), (float)(z - was.Z)) : default;
        _seats[rider.Value] = new(x, y, z, yaw, look, body, now, goes.LengthSquared() < 4 ? goes : default);
    }

    /// <summary>A swing begins: the blade passes from <paramref name="from"/> to <paramref name="to"/> seconds later.</summary>
    internal void Swings(EntityId rider, BlowSide side, double from, double to, double lasts, double now, double weight = 0)
    {
        _swings[rider.Value] = new(side, now, from, to, now + lasts, weight);
        _strikes = true;
    }

    /// <summary>How heavy the blow is that this rider strikes just now, or null: they strike none.</summary>
    internal double? Weight(EntityId rider) => _swings.TryGetValue(rider.Value, out var swing) ? swing.Weight : null;

    /// <summary>What the world is like where they strike at: how much higher the ground is there than under them, and how far from the seat the first wall is.</summary>
    internal void Lies(EntityId rider, double ground, double free) => _lies[rider.Value] = (ground, free);

    internal void Gone(EntityId rider)
    {
        _lies.TryRemove(rider.Value, out _);
        _seats.TryRemove(rider.Value, out _);
        _swings.TryRemove(rider.Value, out _);
        _strikes = !_swings.IsEmpty;
    }

    /// <summary>What isn't true any more, on the tick thread: swings that are over, seats nobody spoke of again, hits that are gone.</summary>
    internal void Tidy(double now)
    {
        foreach (var (rider, swing) in _swings)
            if (now > swing.Ends) _swings.TryRemove(new(rider, swing));
        foreach (var (rider, seat) in _seats)
            if (now - seat.At > Forgets && _seats.TryRemove(new(rider, seat))) _lies.TryRemove(rider, out _);
        foreach (var (hit, went) in _went)
            if (now - went.At > GoesOn) _went.TryRemove(new(hit, went));
        _strikes = !_swings.IsEmpty;
    }

    internal void Learn(Guid blow, BlowBox? box) => _boxes[blow] = box;

    /// <summary>From where to where the box of this hit is swept in this step, or null: it stays with the hand.</summary>
    internal (WorldPlace From, WorldPlace To)? Sweeps(uint hit, uint owner, Guid blow, Vector3 size, double now)
    {
        // On from where the sweep of the step before ended, if it was the same blow's: the game gives a number to one hit after the other.
        var goesOn = _went.TryGetValue(hit, out var went) && went.Blow == blow && now - went.At < GoesOn;
        var first = goesOn ? went.First : now;
        if (Leads(owner, blow, size, now, first) is not { } led) return null;
        _went[hit] = (led, blow, first, now);
        return (goesOn && led.From(went.To) < Leaps ? went.To : led, led);
    }

    /// <summary>Where the hand has to be for this box, or null: it stays where it is. <paramref name="size"/> is kept. <paramref name="first"/>: since when its hit counts.</summary>
    internal WorldPlace? Leads(uint owner, Guid blow, Vector3 size, double now, double first = double.NegativeInfinity)
    {
        if (!_swings.TryGetValue(owner, out var swing) || now > swing.Ends || !_seats.TryGetValue(owner, out var seat) || now - seat.At > Forgets) return null;
        if (BlowReach.Across(now - swing.Began, swing.From, swing.To, first - swing.Began) is not { } across || !_boxes.TryGetValue(blow, out var known) || known is not { } box) return null;
        var (ground, free) = _lies.TryGetValue(owner, out var lies) ? lies : (0, double.PositiveInfinity);
        if (BlowReach.At(seat.Body, box, BlowReach.Way(seat.Look, swing.Side), across, ground, free) is not { } at) return null;
        var nose = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(seat.Yaw * Math.PI / 180));
        var place = Vector3.Transform(at.Place, nose) + seat.Goes;
        var turn = Quaternion.Normalize(nose * at.Turn);
        // The game's physics never gets a place that is none.
        if (!double.IsFinite(seat.X + seat.Y + seat.Z + place.X + place.Y + place.Z) || !float.IsFinite(turn.LengthSquared())) return null;
        return new WorldPlace { X = Fixed(seat.X + place.X), Y = Fixed(seat.Y + place.Y), Z = Fixed(seat.Z + place.Z), Turn = turn, Size = size };
        static long Fixed(double metres) => (long)Math.Round(metres * WorldPlace.One);
    }
}

/// <summary>
/// Riders reach whom they strike at (<see cref="BlowReach"/>). Every blow of the game makes a hit that hangs on the hand, and in each step the game sweeps its box from where the hit was to where it is
/// (collider_physics_cast). For a rider's blow, both places are others for the moment of that sweep, and then its own again. All the rest is the game's: whom it may hit and how often, what it does to them,
/// blocks, players against players. Only on the server, where hits are counted.
/// </summary>
internal sealed class RiderReach(Logger log)
{
    /// <summary>The sweep, and what it reads: from where, to where, and which event of which attack the hit is of.</summary>
    internal const string Sweeps = "collider_physics_cast", Place = "CurrentTransform", Before = "LastTransform", Event = "SequenceEventCollider";
    /// <summary>What puts a hit where the hand is, earlier in the same step: from it, whose hand that is.</summary>
    internal const string Hands = "server_slot_attachment_write", Hand = "ServerSlotAttachment";
    private const double TriesAgain = 2;
    /// <summary>Seconds after which the world is asked anew in the middle of a blow: a horse at a gallop is two metres on by then.</summary>
    private const double AsksAgain = .15;
    /// <summary>Metres from the seat up to the shoulder that strikes, and how much higher or lower than under the horse the ground may be that a blow still goes along with.</summary>
    private const double Shoulder = .5, Slope = 1;
    private static RiderReach? _here;

    private readonly Reaches _reaches = new();
    private readonly ConcurrentDictionary<uint, uint> _whose = new();
    private readonly ConcurrentDictionary<uint, (WorldPlace From, WorldPlace To, WorldPlace LedFrom, WorldPlace LedTo)> _led = new();
    /// <summary>How many of them there are.</summary>
    private int _leads;
    private readonly HashSet<uint> _read = [];
    private readonly Dictionary<EntityId, (uint Attack, double At)> _asked = [];
    private ProgramWrap? _sweeps, _hands;
    private double _triesAt;
    private volatile bool _off;

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    internal static void Attach(Logger log) => _here = new(log);

    internal static void Detach()
    {
        _here?._sweeps?.Dispose();
        _here?._hands?.Dispose();
        _here = null;
    }

    /// <summary>The tick thread, every step.</summary>
    internal static void Tick()
    {
        if (_here is not { } here) return;
        var now = Now;
        // Without the wraps too: what a rider feels of a blow that lands goes by their swings.
        here._reaches.Tidy(now);
        // Between two steps nothing is led. What is left over was never asked for: its half of the sweep had been switched off.
        if (here._leads != 0)
        {
            here._led.Clear();
            here._leads = 0;
        }
        if (here._off) return;
        here.Forget(now);
        if (here._reaches.Quiet && !here._whose.IsEmpty) here._whose.Clear();
        if ((here._sweeps is null || here._hands is null) && now >= here._triesAt) here.Begin(now);
    }

    /// <summary>On the server, every step of a ride with a weapon to strike with: where they sit, how they look, what they sit on, and which attack they are at (0: none).</summary>
    internal static void Sits(EntityId rider, in EntityTransform seat, double yaw, double look, in MountBody body, uint attack)
    {
        if (_here is not { _off: false } here) return;
        var now = Now;
        here._reaches.Sits(rider, seat.Position.X, seat.Position.Y, seat.Position.Z, yaw, look, body, now);
        // The seat itself is an action too. A swing begins some steps before its hit.
        if (attack == 0 || here._reaches.SideOf(rider) is not { } side) return;
        if (here._read.Add(attack)) here.Read(attack);
        var again = here._asked.TryGetValue(rider, out var asked) && asked.Attack == attack && now - asked.At < Reaches.Forgets;
        if (again && now - asked.At < AsksAgain) return;
        if (here.Look(rider, seat.Position, yaw, BlowReach.Way(look, side), body, again)) here._asked[rider] = (attack, now);
    }

    // How the ground lies where they strike at, and whether a wall stands before it. False: the world has no answer in this step (all mods share its rays), and is asked again in the next.
    // Until then it is as it was, or, where a blow begins, level and free.
    private bool Look(EntityId rider, WorldPosition seat, double yaw, double way, in MountBody body, bool known)
    {
        if (!Capabilities.Is("queries.voxel_ray") || !Capabilities.Is("queries.ground")) return true;
        var (ground, free) = (0.0, double.PositiveInfinity);
        try
        {
            var nose = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180));
            WorldPosition At(Vector3 place, double up)
            {
                var turned = Vector3.Transform(place, nose);
                return new(seat.X + turned.X, seat.Y + turned.Y + up, seat.Z + turned.Z);
            }
            var (middle, end) = BlowReach.Asks(body, way);
            var feet = seat.Y - body.SeatHeight;
            // A ray that starts inside rock ends where it starts: the next one says that there is a wall.
            var below = Queries.GroundBelow(At(middle, Shoulder), Shoulder + body.SeatHeight + Slope + .5);
            if (below is { Ok: true, Hit: { Distance: > .01 } under }) ground = Math.Clamp(under.Position.Y - feet, -Slope, Slope);
            var ahead = Queries.RaycastVoxels(At(default, Shoulder), At(end, ground));
            if (ahead is { Ok: true, Hit: { } wall }) free = double.Hypot(wall.Position.X - seat.X, wall.Position.Z - seat.Z);
            if (!below.Ok || !ahead.Ok)
            {
                if (!known) _reaches.Lies(rider, ground, free);
                return false;
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { (ground, free) = (0, double.PositiveInfinity); }
        _reaches.Lies(rider, ground, free);
        return true;
    }

    /// <summary>On the server: one of our swings begins.</summary>
    internal static void Swings(EntityId rider, BlowSide side, (double From, double To) passes, double lasts, double weight) => _here?._reaches.Swings(rider, side, passes.From, passes.To, lasts, Now, weight);

    /// <summary>How heavy the blow is that this rider strikes just now, or null: they strike none.</summary>
    internal static double? Weight(EntityId rider) => _here?._reaches.Weight(rider);

    internal static void Gone(EntityId rider) => _here?._reaches.Gone(rider);

    // Riders who are gone, on the tick thread: the other half of what is known of them.
    private void Forget(double now)
    {
        foreach (var (rider, asked) in _asked)
            if (now - asked.At > 60) _asked.Remove(rider);
    }

    // The boxes of an attack, out of the game's own data, as somebody makes it for the first time: the hit comes some steps later.
    private void Read(uint attack)
    {
        try
        {
            var known = 0;
            if (Content.Sequences.Get(attack) is not { } sequence) return;
            for (var i = 0; i < 24; i++)
            {
                JsonNode? node;
                try { node = sequence.GetJson($"events[SpawnImpact#{i}]"); }
                catch (KeyNotFoundException) { break; }
                if (node?["absent"] is not null || BlowBoxes.Of(node?["value"]) is not { } blow) break;
                _reaches.Learn(blow.Id, blow.Box);
                if (blow.Box is not null) known++;
            }
            log.Debug($"Attack {attack:x8}: {known} boxes that riders can lead.");
        }
        catch (KilnUnavailableException e) { Off(e.Message); }
        // Only this attack stays with the hand.
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or KeyNotFoundException or FormatException) { log.Info($"The boxes of attack {attack:x8} can't be read, and riders strike no farther with it than their arms reach: {e.Message}"); }
    }

    private void Begin(double now)
    {
        _triesAt = now + TriesAgain;
        if (!Capabilities.Is("systems.wraps")) return;
        try
        {
            // Not yet: in the main menu there is no world.
            if (_hands is null)
            {
                if (Systems.Wrap(Hands, new WrapOptions { World = WorldKind.Server }) is not { Ok: true, Wrap: { } hands }) return;
                _hands = hands;
                hands.Disabled += e => Off($"{e.Stage}: {e.Reason}");
                hands.When(_ => !_reaches.Quiet);
                hands.BeforeEach((ref EntityView e) => Hangs(ref e));
            }
            if (Systems.Wrap(Sweeps, new WrapOptions { World = WorldKind.Server }) is not { Ok: true, Wrap: { } sweeps }) return;
            _sweeps = sweeps;
            sweeps.Disabled += e => Off($"{e.Stage}: {e.Reason}");
            // Asked once for each half of a step: a hit that was led has to get its own places back even if the swing is over by then.
            sweeps.When(_ => !_reaches.Quiet || Volatile.Read(ref _leads) != 0);
            sweeps.BeforeEach((ref EntityView e) => Leads(ref e));
            sweeps.AfterEach((ref EntityView e) => GivesBack(ref e));
            log.Info("Riders reach whom they strike at.");
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Off(e.Message); }
    }

    private void Off(string why)
    {
        if (_off) return;
        _off = true;
        log.Warn($"Riders reach no farther than their arms: {why}");
    }

    // These run on the game's own threads, one hit at a time.
    private void Hangs(ref EntityView e)
    {
        var on = e.Read<OnHand>(Hand).Target;
        if (!_off && _reaches.Strikes(on)) _whose[e.Entity.Value] = on;
        // The game gives a number to one thing after the other.
        else _whose.TryRemove(e.Entity.Value, out _);
    }

    private void Leads(ref EntityView e)
    {
        var hit = e.Entity.Value;
        if (_off || !_whose.TryGetValue(hit, out var rider) || !e.Has(Event)) return;
        ref var to = ref Unsafe.AsRef(in e.Read<WorldPlace>(Place));
        ref var from = ref Unsafe.AsRef(in e.Read<WorldPlace>(Before));
        if (_reaches.Sweeps(hit, rider, e.Read<BoxEvent>(Event).Id, to.Size, Now) is not { } led) return;
        if (!_led.ContainsKey(hit)) Interlocked.Increment(ref _leads);
        _led[hit] = (from, to, led.From, led.To);
        (from, to) = led;
    }

    private void GivesBack(ref EntityView e)
    {
        if (Volatile.Read(ref _leads) == 0 || !_led.TryRemove(e.Entity.Value, out var was)) return;
        Interlocked.Decrement(ref _leads);
        ref var to = ref Unsafe.AsRef(in e.Read<WorldPlace>(Place));
        ref var from = ref Unsafe.AsRef(in e.Read<WorldPlace>(Before));
        // Only what is still ours.
        if (to.Is(was.LedTo)) to = was.To;
        if (from.Is(was.LedFrom)) from = was.From;
    }
}

/// <summary>What the game's own data says of the box of a blow.</summary>
internal static class BlowBoxes
{
    /// <summary>The event's id and its box; the box is null for a ball, for more than one shape, and for one that isn't at a hand.</summary>
    internal static (Guid Id, BlowBox? Box)? Of(JsonNode? blow)
    {
        if (blow is not JsonObject || !Guid.TryParse((string?)blow["eventGuid"], out var id)) return null;
        var hand = blow["attachmentSlot"]?.ToString() is "HandR" or "HandL";
        if (!hand || blow["colliderData"]?["dataArray"] is not JsonArray { Count: 1 } shapes || shapes[0] is not JsonObject shape) return (id, null);
        var box = shape["value"] as JsonObject ?? shape;
        if (shape["$type"]?.ToString().EndsWith("BoxColliderData", StringComparison.Ordinal) == false) return (id, null);
        if (Vector(box["offset"]) is not { } offset || Vector(box["shape"]?["halfSize"]) is not { } half || box["orientation"] is not JsonObject q) return (id, null);
        var turn = new Quaternion(One(q["x"]), One(q["y"]), One(q["z"]), One(q["w"]));
        // No turn at all would make every place after it none.
        return turn.LengthSquared() is > .9f and < 1.1f ? (id, new BlowBox(offset, Quaternion.Normalize(turn), half)) : (id, null);
    }

    private static float One(JsonNode? n) => n is null ? 0 : (float)n.GetValue<double>();
    private static Vector3? Vector(JsonNode? n) => n is JsonObject v ? new(One(v["x"]), One(v["y"]), One(v["z"])) : null;
}
