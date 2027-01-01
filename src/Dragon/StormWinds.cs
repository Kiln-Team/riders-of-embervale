// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>One storm of hers, for whatever moves the bodies in it.</summary>
/// <param name="Middle">The ground under her.</param>
/// <param name="Course">Where its ring lights up, and all that follows from that.</param>
/// <param name="Begins">When she hangs over the middle, on the game's own clock on the server: nanoseconds.</param>
/// <param name="Ends">The second of it at which its wind drops. Struck down she can't blow any more.</param>
internal sealed record StormWind(WorldPosition Middle, StormCourse Course, long Begins, double Ends = double.PositiveInfinity)
{
    /// <summary>Seconds in which it drops then.</summary>
    internal const double Drops = 0.3;
    internal double At(long clock) => (clock - Begins) / 1e9;
    internal float Left(double t) => t <= Ends ? 1 : (float)Math.Max(0, 1 - (t - Ends) / Drops);
}

/// <summary>Somebody in it: a player, or a mount.</summary>
internal sealed record StormBlown(StormWind Wind, StormPace Pace, StormShare Share)
{
    /// <summary>What is added to their speed in a step of the game.</summary>
    internal Vector3 Pushed(double t, WorldPosition at, Vector3 goes, out StormFelt felt) =>
        StormPush.On(Wind.Course, t, new((float)(at.X - Wind.Middle.X), 0, (float)(at.Z - Wind.Middle.Z)), goes, Pace, Share.Now(t) * Wind.Left(t), out felt);
}

/// <summary>The server tells a player's own game what blows at them. Without a storm: it is over for them.</summary>
/// <param name="Said">The server's clock as it is said.</param>
/// <param name="Trip">Seconds a message takes to them and back, as far as the server knows.</param>
internal sealed record StormBlowsMessage(EntityId Who, long Said, float Trip, StormBlown? Blown) : INetMessage<StormBlowsMessage>
{
    public void Encode(NetWriter w)
    {
        w.Entity(Who).Int64(Said).Single(Trip).Bool(Blown is not null);
        if (Blown is { } b)
            w.Position(b.Wind.Middle).Single(b.Wind.Course.From).Int64(b.Wind.Begins).Double(b.Wind.Ends).Single(b.Pace.Runs).Single(b.Pace.Sprints).Single(b.Share.Was).Single(b.Share.To).Double(b.Share.At);
    }

    public static StormBlowsMessage Decode(ref NetReader r)
    {
        var (who, said, trip) = (r.Entity(), r.Int64(), r.Single());
        return new(who, said, trip, r.Bool() ? new(new(r.Position3(), new(r.Single()), r.Int64(), r.Double()), new(r.Single(), r.Single()), new(r.Single(), r.Single(), r.Double())) : null);
    }
}

/// <summary>
/// The wind of her storm on the bodies in it (<see cref="StormPush"/>). Right before the game moves a body by its speed the wind is added to that, and right after it is taken out again: so the game itself keeps
/// them out of walls and on the ground, nobody's controls are touched, and nothing of it is left in their speed. A player's own body is worked out ahead of the server on their own game, which
/// takes the same step more than once: the server tells it all it needs, and the same is done there (<see cref="WorldKind.Prediction"/>), by the second of the storm that step belongs to.
/// Where this can't be, there is no wind: the ring of fire stands all the same.
/// </summary>
internal sealed class StormWinds(Logger log)
{
    private const string ChannelName = "kiln-warhorse:storm", Moves = "velocity", Legs = "locomotion_execution", Speed = "Velocity", Place = "CurrentTransform", Input = "PlayerInput";
    private const double TriesAgain = 1;
    /// <summary>Metres are counted in so many parts by the game (32.32 fixed point).</summary>
    private const double Parts = 4294967296.0;
    /// <summary>A step says of itself when on the server's clock it is. If that is farther off than so many seconds from what this game reckons, and what a message takes, it isn't believed.</summary>
    private const double Believed = 0.75;

    private static StormWinds? _here;
    private static NetChannel? _channel;

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private readonly struct Fixed
    {
        private readonly long _x, _y, _z;
        internal WorldPosition Metres => new(_x / Parts, _y / Parts, _z / Parts);
    }

    private sealed class Side(WorldKind kind, string capability)
    {
        internal WorldKind Kind { get; } = kind;
        internal string Capability { get; } = capability;
        internal readonly ConcurrentDictionary<EntityId, StormBlown> Blown = new();
        /// <summary>Their speed without the wind, for as long as the game moves them.</summary>
        internal readonly ConcurrentDictionary<EntityId, Vector3> Own = new();
        /// <summary>How fast they went by themselves at most, and were driven at most; and what they were reckoned to do.</summary>
        internal readonly ConcurrentDictionary<EntityId, (float Goes, float Pushed, StormPace Pace)> Fastest = new();
        internal ProgramWrap? Moves, Legs;
        internal double TriesAt;
        internal bool Off, Said;
        internal string? Lacks;
    }

    private readonly Side _server = new(WorldKind.Server, "systems.wraps"), _own = new(WorldKind.Prediction, Systems.PredictionCapability);
    /// <summary>The server's clock in this step.</summary>
    private long _clock;

    // ---- a player's own game
    /// <summary>What the step says of itself; and what this game reckons: by so much the server's clock is ahead of this one's, by the message that came quickest, and so many seconds the steps here are ahead of that.</summary>
    private long _step;
    private double _ahead = double.NegativeInfinity, _trip, _off = double.NaN;
    private sealed record Blown(StormFelt Felt, double At);
    /// <summary>Written where the game moves the player, read by all that shows it.</summary>
    private volatile Blown? _felt;

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>On a player's own game: what the wind does to them just now. Null: nothing, or nobody can tell.</summary>
    internal static StormFelt? Felt => _here?._felt is { } last && Now - last.At < 0.25 ? last.Felt : null;

    internal static void Attach(Logger log)
    {
        _here = new(log);
        _channel = Network.Channel(ChannelName, version: "1").Register<StormBlowsMessage>((m, _) => _here?.Hears(m), NetDirection.ToClient);
        Network.Disconnected += Left;
    }

    private static void Left(NetPeer server) => _here?.Forget();

    internal static void Detach()
    {
        Network.Disconnected -= Left;
        if (_here is { } here)
            foreach (var wrap in (ProgramWrap?[])[here._server.Moves, here._own.Legs, here._own.Moves]) wrap?.Dispose();
        (_here, _channel) = (null, null);
    }

    /// <summary>The tick thread, every step, before the game moves anybody.</summary>
    internal static void Tick(in TickInfo tick)
    {
        if (_here is not { } here) return;
        here._clock = tick.ClockPeriod * tick.Clock;
        here.Begins(here._server);
        here.Begins(here._own);
    }

    // ------------------------------------------------------------------------------------------------ on the server

    /// <summary>On the server's clock, so many seconds ago or, below 0, from now on.</summary>
    internal static long Ago(double seconds) => (_here?._clock ?? 0) - (long)(seconds * 1e9);

    /// <summary>On the server: the wind of a storm blows at them.</summary>
    internal static bool BlowsAt(EntityId who) => _here?._server.Blown.ContainsKey(who) == true;

    /// <summary>On the server: what it adds to the speed of somebody in it who is there and goes like that by themself. Where it pushes nobody, nothing.</summary>
    internal static Vector3 On(EntityId who, WorldPosition at, Vector3 goes) =>
        _here is { _server: { Off: false, Moves: not null } side } here && side.Blown.TryGetValue(who, out var blown) ? blown.Pushed(here.Second(side, blown.Wind), at, goes, out _) : default;

    /// <summary>On the server: that is what blows at somebody from now on, or nothing any more. A player's own game is told.</summary>
    internal static void Blows(EntityId who, StormBlown? blown)
    {
        if (_here is not { } here) return;
        if (blown is null ? !here._server.Blown.TryRemove(who, out _) : here._server.Blown.TryGetValue(who, out var last) && last == blown) return;
        if (blown is not null) here._server.Blown[who] = blown;
        else if (here._server.Fastest.TryRemove(who, out var fast)) here.Tells(who, fast);
        if (who.IsPlayer) _channel?.SendTo(who, new StormBlowsMessage(who, here._clock, (float)(Network.PeerOf(who)?.RoundTrip?.TotalSeconds ?? 0), blown));
    }

    /// <summary>What it was like for somebody: by this one sees whether they are as fast as they are reckoned to be.</summary>
    private void Tells(EntityId who, (float Goes, float Pushed, StormPace Pace) fast)
    {
        // For somebody's own dragon nothing is reckoned: the wind is the same for all of them.
        var reckoned = who.IsPlayer || fast.Pace != StormPace.Player ? string.Create(CultureInfo.InvariantCulture, $" (reckoned: {fast.Pace.Runs:0.0} and {fast.Pace.Sprints:0.0})") : "";
        log.Info(string.Create(CultureInfo.InvariantCulture, $"The wind of a dragon's storm is over for {who}: they went {fast.Goes:0.0} m/s by themselves at most{reckoned}, and it drove them with {fast.Pushed:0.0} m/s at most."));
    }

    // ------------------------------------------------------------------------------------------ on a player's own game

    private void Hears(StormBlowsMessage told)
    {
        if (told.Blown is null)
        {
            _own.Blown.TryRemove(told.Who, out _);
            if (!double.IsNaN(_off)) log.Info(string.Create(CultureInfo.InvariantCulture, $"The storm is over. This game's own steps were {_off:0.000} s ahead of what the server had said."));
            (_ahead, _off) = (double.NegativeInfinity, double.NaN);
            return;
        }
        if (_own.Lacks is { } why) Says(_own, why);
        (_ahead, _trip) = (Math.Max(_ahead, told.Said / 1e9 - Now), told.Trip);
        _own.Blown[told.Who] = told.Blown;
    }

    private void Forget()
    {
        _own.Blown.Clear();
        _own.Own.Clear();
        (_felt, _ahead, _off) = (null, double.NegativeInfinity, double.NaN);
    }

    /// <summary>The second of the storm in the step the game takes just now: it takes the last few of them over and over, and each has to come out the same.</summary>
    private double Second(Side side, StormWind wind)
    {
        if (side == _server) return wind.At(_clock);
        // What a player does has to be there when the server takes that step: so this game is ahead of what it hears by what a message takes there and back.
        var reckoned = (long)((Now + _ahead + _trip) * 1e9);
        if (_step == 0 || Math.Abs(_step - reckoned) / 1e9 > Believed) return wind.At(reckoned);
        _off = (_step - reckoned) / 1e9;
        return wind.At(_step);
    }

    // ------------------------------------------------------------------------------------------- in the game's own step

    private void Begins(Side side)
    {
        if (side.Off || side.Moves is not null && (side == _server || side.Legs is not null) || Now < side.TriesAt) return;
        side.TriesAt = Now + TriesAgain;
        side.Lacks = Capabilities.Is(side.Capability) ? null : Capabilities.Why(side.Capability);
        if (side.Lacks is not null) return;
        if (side != _server) Puts(side, Legs, ref side.Legs, w => w.BeforeEach((ref EntityView e) => Steps(side, ref e)));
        Puts(side, Moves, ref side.Moves, w => w.BeforeEach((ref EntityView e) => Adds(side, ref e)).AfterEach((ref EntityView e) => TakesOut(side, ref e)));
        if (side.Moves is not null) log.Info($"The wind of a dragon's storm can push whoever stands in it ({side.Kind}).");
    }

    private void Puts(Side side, string program, ref ProgramWrap? at, Action<ProgramWrap> stage)
    {
        if (at is not null || side.Off) return;
        try
        {
            // Not yet: in the main menu there is no world.
            if (Systems.Wrap(program, new WrapOptions { World = side.Kind }) is not { Ok: true, Wrap: { } wrap }) return;
            at = wrap;
            wrap.Disabled += e => Ends(side, $"{e.Stage}: {e.Reason}");
            stage(wrap.When(_ => !side.Blown.IsEmpty));
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Ends(side, e.Message); }
    }

    private void Ends(Side side, string why)
    {
        side.Off = true;
        Says(side, why);
    }

    private void Says(Side side, string why)
    {
        if (side.Said) return;
        side.Said = true;
        log.Warn($"The wind of a dragon's storm pushes nobody here ({side.Kind}), only its ring of fire is there: {why}");
    }

    // On the game's own threads, one body at a time, like the next two. The steps of a player's own game come one after the other.
    private void Steps(Side side, ref EntityView e)
    {
        if (side.Blown.ContainsKey(e.Entity) && e.Has(Input)) _step = Unsafe.ReadUnaligned<long>(ref Unsafe.AsRef(in e.Read<byte>(Input)));
    }

    private void Adds(Side side, ref EntityView e)
    {
        if (!side.Blown.TryGetValue(e.Entity, out var blown)) return;
        // Unmarked: it is taken out again in the same step, and nobody is to be sent it.
        ref var speed = ref Unsafe.AsRef(in e.Read<Vector3>(Speed));
        var push = blown.Pushed(Second(side, blown.Wind), Unsafe.As<byte, Fixed>(ref Unsafe.AsRef(in e.Read<byte>(Place))).Metres, speed, out var felt);
        if (side != _server) _felt = new(felt, Now);
        if (push == default) return;
        side.Own[e.Entity] = speed;
        if (side == _server)
        {
            var (goes, pushed, _) = side.Fastest.GetValueOrDefault(e.Entity);
            side.Fastest[e.Entity] = (Math.Max(goes, new Vector2(speed.X, speed.Z).Length()), Math.Max(pushed, push.Length()), blown.Pace);
        }
        speed += push;
    }

    private static void TakesOut(Side side, ref EntityView e)
    {
        if (!side.Own.TryRemove(e.Entity, out var own)) return;
        // It blows along the ground: whatever the step has made of how they rise or fall stays.
        ref var speed = ref Unsafe.AsRef(in e.Read<Vector3>(Speed));
        speed = own with { Y = speed.Y };
    }
}
