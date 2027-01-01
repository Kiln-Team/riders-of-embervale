// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

/// <summary>
/// The part on a player's own game: every rider near them leans with the horse, frame by frame. The server moves a rider's place on the horse
/// with each step (<see cref="Ride"/>), some 30 times a second, and the game draws exactly that, while the horse itself leans smoothly. So the
/// screen works the place out anew from the very numbers it gives the horse's graph in this frame.
/// Where this can't be, riders lean as the server sends it.
/// </summary>
/// <param name="sight">Hears of every creature that is drawn: this is the one place that sees them all.</param>
/// <param name="dragons">Has a word with the numbers of a dragon somebody sits on.</param>
/// <param name="aloft">Hears what each dragon shows.</param>
internal sealed class RiderLeans(Logger log, HorsesInSight? sight = null, DragonPictures? dragons = null, DragonsAloft? aloft = null)
{
    internal const string Capability = "systems.wraps.client", Graphs = "client_update_animation_graph_2", Input = "ClientAnimationGraphInput", Riders = "client_entity_attachment", Component = "EntityAttachment";
    internal const uint Speed = 0x251ea4f4;
    /// <summary>Seconds after which a horse's numbers count no more.</summary>
    private const double Forgets = 0.5;
    /// <summary>Seconds in which one gait's lean goes over into another's.</summary>
    private const double Settles = 0.07;
    private const double TriesAgain = 1;

    /// <summary>The rider's place on the horse as the game keeps it (its component EntityAttachment).</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Place
    {
        internal uint Horse;
        internal Vector3 At, InWorld;
        internal Quaternion Turn;

        internal readonly AttachmentOffset Offset => new(At, Turn);
        internal readonly bool Sound => Horse != 0 && InWorld == default && Math.Abs(Turn.LengthSquared() - 1) < 0.01f && At.LengthSquared() < 400;
    }

    internal sealed class Horse
    {
        /// <summary>Until this screen knows which animal it is (<see cref="Known"/>), the first one.</summary>
        internal Mount Mount { get; private set; } = Mounts.Default;
        internal bool Known { get; private set; }
        internal void Is(Mount mount) => (Mount, Known) = (mount, true);

        internal double Bend, Like, At = double.NaN;
        internal double RiddenAt = double.NegativeInfinity;
        /// <summary>What its graph shows.</summary>
        internal uint State;

        /// <summary>The numbers its graph gets in this frame.</summary>
        /// <param name="gait">Which of its gaits, where all of them lie in one state (<see cref="Goes"/>).</param>
        internal void Take(double bend, double speed, uint state, double now, double? gait = null)
        {
            var like = Mount.Lean.SpeedOf(Goes.Plain(state, gait), speed);
            var passed = now - At;
            Like = passed is >= 0 and < Forgets ? Like + (like - Like) * (1 - Math.Exp(-passed / Settles)) : like;
            (Bend, State, At) = (Math.Clamp(bend, -1, 1), state, now);
        }
    }

    /// <summary>Which animal it is, by the model it is drawn with; null as long as nobody knows (<see cref="DrawnLooks.MountOf"/>). Any thread.</summary>
    internal Func<EntityId, Mount?>? MountOf { get; set; }

    private readonly ConcurrentDictionary<EntityId, Horse> _horses = new();
    private readonly ConcurrentDictionary<EntityId, (Place Sent, Place Written)> _swapped = new();
    private ProgramWrap? _graphs, _riders;
    private double _triesAt;
    private volatile bool _off;
    // What the player at this screen sits on, how many frames in this ride, and when that was seen last.
    private uint _own, _under;
    private int _underFrames;
    private double _underAt = double.NegativeInfinity;

    /// <summary>Optional clock override (seconds) for deterministic tests; null uses the wall stopwatch.</summary>
    internal Func<double>? Clock { get; set; }
    private double Now => Clock?.Invoke() ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The tick thread, every step.</summary>
    internal void Tick()
    {
        Volatile.Write(ref _own, _horses.IsEmpty && !HarpoonsSeen.Any ? 0 : Client.LocalPlayer.Value);
        if (_riders is not null || _off) return;
        var now = Now;
        if (now >= _triesAt) Begin(now);
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>): forgets what isn't drawn any more.</summary>
    internal void Round()
    {
        var now = Now;
        dragons?.Drop();
        aloft?.Drop();
        foreach (var (id, horse) in _horses)
            if (now - Volatile.Read(ref horse.At) > 5) _horses.TryRemove(new(id, horse));
    }

    private void Begin(double now)
    {
        _triesAt = now + TriesAgain;
        if (!Capabilities.Is(Capability)) return;
        try
        {
            var options = new WrapOptions { World = WorldKind.Client };
            if (_graphs is null)
            {
                if (Systems.Wrap(Graphs, options) is not { Ok: true, Wrap: { } graphs }) return;                 // in the main menu there is no world yet
                _graphs = graphs;
                graphs.Disabled += e => Off($"{e.Stage}: {e.Reason}");
                graphs.BeforeEach((ref EntityView e) => See(ref e));
            }
            if (Systems.Wrap(Riders, options) is not { Ok: true, Wrap: { } riders }) return;
            _riders = riders;
            riders.Disabled += e => Off($"{e.Stage}: {e.Reason}");
            riders.BeforeEach((ref EntityView e) => Before(ref e));
            riders.AfterEach((ref EntityView e) => After(ref e));
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Off(e.Message); }
    }

    private void Off(string why)
    {
        if (_off) return;
        _off = true;
        log.Warn($"Riders lean with their horses as the server sends it, in small steps: {why}");
    }

    /// <summary>Whether that is a horse of ours on this screen, by the number its graph gets as it is ridden: the one with wings has it too, which goes without the foot solver.</summary>
    internal bool Has(EntityId horse) => _horses.ContainsKey(horse);
    internal bool HasAny => !_horses.IsEmpty;

    /// <summary>The states of all that fly, for an animal that this screen can't tell which it is (<see cref="MountOf"/>).</summary>
    private static readonly FrozenDictionary<uint, (AirLook Look, Mount Mount)> AnyFlyer = Mounts.All.Where(mount => mount.Air is not null)
        .SelectMany(mount => mount.Air!.Looks.All.Select(look => (mount.Air.Looks.Of(look).Id, Look: look, Mount: mount))).DistinctBy(one => one.Id).ToFrozenDictionary(one => one.Id, one => (one.Look, one.Mount));

    /// <summary>The look in which an animal with this state of its graph is in the air; null on the ground.</summary>
    internal static AirLook? Shown(Horse horse) => horse.Known ? horse.Mount.Air?.Looks.Shown(horse.State) ?? horse.Mount.Strikes?.Shown(horse.State) : AnyFlyer.TryGetValue(horse.State, out var any) ? any.Look : null;

    /// <summary>The look in which an animal flies on this screen in this moment; null on the ground, and for anything that doesn't fly.</summary>
    internal AirLook? FlightLook(EntityId horse) => aloft?.Is(horse) != true && _horses.TryGetValue(horse, out var it) && Now - it.At < Forgets ? Shown(it) : null;
    /// <summary>The dragons on this screen; null: nobody looks for them.</summary>
    internal DragonsAloft? Dragons => aloft;
    /// <summary>Whether this is in the air now, an animal with wings or a dragon.</summary>
    internal bool Flies(EntityId animal) => FlightLook(animal) is not null || aloft?.Of(animal) is not null;
    /// <summary>Which animal it is that flies there. When this screen can't tell, the first one that has such a look: some wind is better than none.</summary>
    internal Mount? FlyerOf(EntityId horse) => !_horses.TryGetValue(horse, out var it) ? null : it.Known ? it.Mount : AnyFlyer.TryGetValue(it.State, out var any) ? any.Mount : null;
    internal bool AnyFlies
    {
        get
        {
            foreach (var (_, horse) in _horses)
                if (Now - Volatile.Read(ref horse.At) < Forgets && Shown(horse) is not null) return true;
            return aloft?.AnyFlies == true;
        }
    }

    /// <summary>Whether the player at this screen sits on it; null if nobody can say who that player is or what they sit on.</summary>
    internal bool? IsOwn(EntityId horse) => Volatile.Read(ref _own) != 0 && Now - Volatile.Read(ref _underAt) < Forgets ? Volatile.Read(ref _under) == horse.Value : null;

    /// <summary>Keep full suspension for the local player and anyone else seen in a saddle, including across late frames.</summary>
    internal bool HasRider(EntityId horse) => _off || IsOwn(horse) == true ||
        _horses.TryGetValue(horse, out var it) && Now - Volatile.Read(ref it.RiddenAt) < Forgets;

    /// <summary>The mount the local player currently sits on and how many rendered frames they have been drawn on it in this ride; null when not riding.</summary>
    internal (EntityId Mount, int Frames)? CurrentRide()
    {
        if (Volatile.Read(ref _own) == 0 || Now - Volatile.Read(ref _underAt) >= Forgets) return null;
        var mount = Volatile.Read(ref _under);
        return mount == 0 ? null : (new EntityId(mount), Volatile.Read(ref _underFrames));
    }

    // These run on the game's own threads, one creature at a time.
    private void See(ref EntityView e)
    {
        var state = e.Read<GraphState>(Input).State;
        sight?.See(e.Entity, state);
        ref readonly var numbers = ref e.Read<GraphNumbers>(Input);
        // Unmarked: this screen's own. What the server says next is written over it.
        if (aloft is not null && DragonsAloft.IsDragon(numbers)) aloft.See(e.Entity, state);
        if (dragons is not null && DragonPictures.Carries(numbers)) dragons.Goes(e.Entity, ref e.WriteUnmarked<GraphNumbers>(Input));
        if (HarpoonsSeen.Has(e.Entity)) HarpoonsSeen.Goes(e.Entity, ref e.WriteUnmarked<GraphNumbers>(Input));
        if (_off) return;
        if (numbers.Get(HorseTurns.Turn) is not { } bend) return;                        // only our horses have it
        var horse = _horses.GetOrAdd(e.Entity, static _ => new Horse());
        if (!horse.Known && MountOf?.Invoke(e.Entity) is { } mount) horse.Is(mount);
        horse.Take(bend, numbers.Get(Speed) ?? 0, state, Now, numbers.Get(Goes.GaitId));
    }

    private void Before(ref EntityView e)
    {
        if (_off || _horses.IsEmpty && !HarpoonsSeen.Any) return;
        ref var place = ref Unsafe.AsRef(in e.Read<Place>(Component));
        if (HarpoonsSeen.Any && place.Sound && HarpoonsSeen.Stands(place.Horse) is { } stands)
        {
            // Round the thrower as this screen turns it. How high the ground is there the server knows, and says it in steps: their own view hangs on them, so on their own screen they stay as high as the thrower stands.
            var (at, own) = (place, e.Entity.Value == Volatile.Read(ref _own));
            (place.At, place.Turn) = (own ? stands.At : stands.At with { Y = place.At.Y }, stands.Turn);
            _swapped[e.Entity] = (at, place);
            if (own) HarpoonsSeen.Fastened(place.Horse);
            return;
        }
        if (e.Entity.Value == Volatile.Read(ref _own))
        {
            var now = Now;
            var prev = Volatile.Read(ref _under);
            var stale = now - Volatile.Read(ref _underAt) >= Forgets;
            if (prev != place.Horse || stale)
            {
                Volatile.Write(ref _under, place.Horse);
                Volatile.Write(ref _underFrames, place.Horse != 0 ? 1 : 0);
            }
            else if (place.Horse != 0) Interlocked.Increment(ref _underFrames);
            Volatile.Write(ref _underAt, now);
        }
        if (!place.Sound || !_horses.TryGetValue(new EntityId(place.Horse), out var horse) || Now - horse.At > Forgets || !InTheSaddle(place.Offset, horse.Mount)) return;
        Volatile.Write(ref horse.RiddenAt, Now);
        var sent = place;
        var leans = horse.Mount.Lean.Of(horse.Mount.Times.SeatAt(place.At.Z), horse.Bend, horse.Like);
        (place.At, place.Turn) = (leans.Position, leans.Orientation);
        _swapped[e.Entity] = (sent, place);
    }

    private void After(ref EntityView e)
    {
        if (_swapped.IsEmpty || !_swapped.TryRemove(e.Entity, out var was)) return;
        ref var place = ref Unsafe.AsRef(in e.Read<Place>(Component));
        // Only what is still ours: the game may have moved the rider in between.
        if (place.Horse == was.Written.Horse && place.At == was.Written.At && place.Turn == was.Written.Turn) place = was.Sent;
    }

    /// <summary>Whether a place is the saddle of an animal that leans by any angle, or its bare back, and not one on the way up or down.</summary>
    internal static bool InTheSaddle(in AttachmentOffset place, Mount mount)
    {
        var (at, turn) = (place.Position, place.Orientation);
        var seat = mount.Times.SeatAt(at.Z).Position;
        if (Math.Abs(at.Z - seat.Z) > 0.003f || Math.Abs(turn.X) > 0.003f || Math.Abs(turn.Y) > 0.003f) return false;
        var beyond = new Vector2(at.X, at.Y).Length() - seat.Y;
        if (beyond > 0.003f || beyond < -mount.Lean.SinksMost - 0.005) return false;
        var leans = 2 * Math.Atan2(turn.Z, turn.W) * 180 / Math.PI;
        var stands = -Math.Atan2(at.X, at.Y) * 180 / Math.PI;
        return Math.Abs(Handling.Off(leans, stands)) < 1.5 && Math.Abs(stands) < 25;
    }
}
