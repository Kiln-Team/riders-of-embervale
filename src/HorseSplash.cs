// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

/// <summary>
/// The part on a player's own game that sees to the splashes. The game splashes for whoever falls and has the water's surface within a metre of their
/// hips, each time they go down after they went up. A rider falls for the game as long as they sit in a saddle, and goes up and down with every step of
/// the horse: so there was a splash with each of them. Here riders on our horses make none, the player's own and those of everybody else they see.
/// The horse itself makes them, as every creature of the game does when it falls into the water; and where it runs in from a bank, which is no fall
/// for the game, it makes one too.
/// Where this can't be, it splashes as the game has it.
/// </summary>
/// <param name="water">What the water does around one that swims (<see cref="SwimWater"/>): the game's program for it knows who does.</param>
internal sealed class HorseSplash(Logger log, HorseSprings horses, RiderLeans ridden, SwimWater? water = null)
{
    internal const string Capability = "systems.wraps.client", Program = "water_fx", Component = "ClientWaterFx", Moves = "DynamicNetworkLocomotion", Pace = "NetworkMovementVelocity";
    /// <summary>What the game says of how somebody moves (keen::ecs::LocomotionState).</summary>
    internal const byte Falls = 2, Swims = 9;
    /// <summary>Seconds after which it counts no more that somebody was seen in the saddle.</summary>
    private const double Forgets = 0.25;
    private const double TriesAgain = 1;

    /// <summary>What the game keeps for the splashes of one creature (its component ClientWaterFx).</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Splashes
    {
        /// <summary>It went down into the water in this fall; a splash is to come, and that is one for going in, not for coming out.</summary>
        internal const byte Landed = 1, Comes = 4, GoesIn = 8;

        /// <summary>How high its hips were in the last frame.</summary>
        internal float Height;
        /// <summary>The game's own water that runs around it as long as it swims.</summary>
        internal readonly uint Loop;
        /// <summary>How it moved in the last frame.</summary>
        internal byte Moved;
        internal byte Flags;
        private readonly byte _player, _none;

        /// <summary>Somebody in the saddle: they fall, and don't go down. That is what the game does nothing about.</summary>
        internal void Seat() => (Height, Moved, Flags) = (float.NegativeInfinity, Falls, (byte)(Flags & ~(Comes | GoesIn)));

        internal void Splash() => Flags |= Comes | GoesIn;
    }

    /// <summary>What the server sends of how somebody moves.</summary>
    [StructLayout(LayoutKind.Explicit)]
    internal struct Way { [FieldOffset(36)] internal byte State; }

    /// <summary>A horse and the water: tells when it goes in so fast that it has to splash.</summary>
    internal sealed class Bather
    {
        /// <summary>So fast it runs in, or comes down, in m/s: no trot does. It's over so many seconds ago at most, for the water slows it down before it swims.</summary>
        internal const double Fast = 5, Since = 1;
        /// <summary>Seconds it has to be out of the water before it goes in again, and seconds between two splashes.</summary>
        internal const double Dry = 1.5;

        private double _ran = double.NegativeInfinity, _swam = double.NegativeInfinity, _splashed = double.NegativeInfinity, _seen = double.NegativeInfinity;
        internal double Seen => Volatile.Read(ref _seen);
        private double _high = double.NaN, _highAt;

        /// <summary>Metres per second it goes down, by how high it was in the last frame. One with wings can come straight down without falling.</summary>
        internal double Sinks(double high, double now)
        {
            var sinks = now - _highAt is > 1e-4 and < 0.25 ? (_high - high) / (now - _highAt) : 0;
            (_high, _highAt) = (high, now);
            return double.IsFinite(sinks) ? Math.Max(0, sinks) : 0;
        }

        /// <summary>One frame. <paramref name="flags"/>: what the game has noted down for its splashes.</summary>
        internal bool GoesIn(byte state, double speed, byte flags, double now)
        {
            var known = now - _seen < 1;
            Volatile.Write(ref _seen, now);
            if (state != Swims && speed >= Fast) _ran = now;
            // The game's own, for a fall.
            if ((flags & (Splashes.Landed | Splashes.Comes)) != 0) _splashed = now;
            if (state != Swims) return false;
            var goesIn = known && now - _swam > Dry && now - _ran < Since && now - _splashed > Dry;
            _swam = now;
            if (goesIn) _splashed = now;
            return goesIn;
        }
    }

    private readonly ConcurrentDictionary<EntityId, double> _riders = new();
    private readonly ConcurrentDictionary<EntityId, Bather> _bathers = new();
    private ProgramWrap? _seats, _water;
    private double _triesAt, _sweepsAt;
    private volatile bool _off;

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The tick thread, every step.</summary>
    internal void Tick()
    {
        if (_water is not null || _off) return;
        var now = Now;
        if (now >= _triesAt) Begin(now);
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>): forgets those that are gone.</summary>
    internal void Round()
    {
        var now = Now;
        if (now < _sweepsAt) return;
        _sweepsAt = now + 1;
        foreach (var (id, seen) in _riders)
            if (now - seen > 5) _riders.TryRemove(new(id, seen));
        foreach (var (id, horse) in _bathers)
            if (now - horse.Seen > 5) _bathers.TryRemove(new(id, horse));
    }

    private void Begin(double now)
    {
        _triesAt = now + TriesAgain;
        if (!Capabilities.Is(Capability)) return;
        try
        {
            var options = new WrapOptions { World = WorldKind.Client };
            if (_seats is null)
            {
                if (Systems.Wrap(RiderLeans.Riders, options) is not { Ok: true, Wrap: { } seats }) return;       // in the main menu there is no world yet
                _seats = seats;
                seats.Disabled += e => Off($"{RiderLeans.Riders}, {e.Stage}: {e.Reason}");
                seats.When(_ => !_off && AnyOfOurs).BeforeEach((ref EntityView e) => Sit(ref e));
            }
            if (Systems.Wrap(Program, options) is not { Ok: true, Wrap: { } splashes }) return;
            _water = splashes;
            splashes.Disabled += e => Off($"{Program}, {e.Stage}: {e.Reason}");
            splashes.When(_ => !_off && AnyOfOurs).BeforeEach((ref EntityView e) => Before(ref e));
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Off(e.Message); }
    }

    private void Off(string why)
    {
        if (_off) return;
        _off = true;
        log.Warn($"Near water it can splash under a rider with every step of the horse: {why}");
    }

    // The one with wings has no foot solver, by which the springs know a horse: it is known by the numbers of its ride.
    private bool Ours(EntityId horse) => horses.Has(horse) || ridden.Has(horse);
    private bool AnyOfOurs => horses.HasAny || ridden.HasAny;

    // These run on the game's own threads, one creature at a time.
    private void Sit(ref EntityView e)
    {
        if (Ours(new EntityId(e.Read<RiderLeans.Place>(RiderLeans.Component).Horse))) _riders[e.Entity] = Now;
    }

    private void Before(ref EntityView e)
    {
        var state = e.Read<Way>(Moves).State;
        // Unmarked: all this is this screen's own, neither saved nor sent.
        if (Ours(e.Entity))
        {
            var horse = _bathers.GetOrAdd(e.Entity, static _ => new Bather());
            var (own, now) = (e.Read<Splashes>(Component), Now);
            var speed = Math.Max(e.Has(Pace) ? e.Read<float>(Pace) : 0, horse.Sinks(own.Height, now));
            if (horse.GoesIn(state, speed, own.Flags, now)) e.WriteUnmarked<Splashes>(Component).Splash();
            if (state == Swims && water is not null && e.Has(HorseSprings.Joints)) water.Swims(e.Entity, e.Read<HorseSprings.Slotted>(HorseSprings.Joints), own.Loop);
        }
        else if (state == Falls && _riders.TryGetValue(e.Entity, out var seen) && Now - seen < Forgets) e.WriteUnmarked<Splashes>(Component).Seat();
    }
}
