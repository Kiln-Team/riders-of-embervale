// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

internal enum WayKind : byte { Up, Down, Behind, Hurry, Fall, Off }

/// <summary>All that a way is made of: with it another game makes the same one.</summary>
/// <param name="Mount">The animal it leads onto or off. Null for one that this game doesn't have.</param>
/// <param name="From">Where they are on it as it begins; of a way down only where that isn't the saddle.</param>
internal sealed record WayNote(Mount? Mount, WayKind Kind, MountSide Side, Vector3 From, Quaternion Facing, float FirstY, float LastY, Vector2 Stands, Slope Slope)
{
    internal IPlaceWay? Way() => Mount is not { } mount ? null : Kind switch
    {
        WayKind.Up => ClimbWay.Plan(mount, Side, From, Facing, LastY, Slope),
        WayKind.Down => new DownWay(mount, Side, FirstY, LastY, Stands, Slope, From),
        WayKind.Behind when mount.Times.HasBehind => new BehindWay(mount, LastY, Stands.Y, Slope, From),
        WayKind.Hurry => new HurryWay(mount, new(From, Facing), FirstY),
        WayKind.Fall when mount.Times.HasFall => new FallWay(mount, Side, LastY, Stands, Slope),
        WayKind.Off when mount.Wild?.Baits is { } baits => new SwimOff(mount, Side, baits.Ride.Off),
        _ => null,
    };
}

/// <summary>The server to everybody near: this rider goes this way from now on.</summary>
internal sealed record RiderWayMessage(EntityId Rider, WayNote Way) : INetMessage<RiderWayMessage>
{
    public void Encode(NetWriter w)
    {
        w.Entity(Rider).String(Way.Mount?.Key).Byte((byte)Way.Kind).Byte((byte)Way.Side);
        var tilt = Way.Slope.Tilt;
        foreach (var v in (float[])[Way.From.X, Way.From.Y, Way.From.Z, Way.Facing.X, Way.Facing.Y, Way.Facing.Z, Way.Facing.W, Way.FirstY, Way.LastY, Way.Stands.X, Way.Stands.Y, tilt.X, tilt.Y, tilt.Z, tilt.W])
            w.Single(v);
    }

    public static RiderWayMessage Decode(ref NetReader r)
    {
        var (rider, mount, kind, side) = (r.Entity(), Mounts.Find(r.String()), (WayKind)r.Byte(), r.Byte() == (byte)MountSide.Right ? MountSide.Right : MountSide.Left);
        Vector3 from = new(r.Single(), r.Single(), r.Single());
        Quaternion facing = new(r.Single(), r.Single(), r.Single(), r.Single());
        return new(rider, new(mount, kind, side, from, facing, r.Single(), r.Single(), new(r.Single(), r.Single()), new(new Quaternion(r.Single(), r.Single(), r.Single(), r.Single()))));
    }

    /// <summary>Only numbers that a way can be made of.</summary>
    internal bool Sound =>
        Finite(Way.From) && Way.From.Length() < 20 && Math.Abs(Way.Facing.Length() - 1) < 0.01f && Math.Abs(Way.FirstY) < 20 && Math.Abs(Way.LastY) < 20
        && Way.Stands.Length() < 20 && Math.Abs(Way.Slope.Tilt.Length() - 1) < 0.01f;

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}

/// <summary>The rider's place on the horse as the game keeps it (its component EntityAttachment).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct RiderPlace
{
    internal uint Horse;
    internal Vector3 At, InWorld;
    internal Quaternion Turn;

    internal readonly AttachmentOffset Offset => new(At, Turn);
    /// <summary>What it is if the game keeps it as we think.</summary>
    internal readonly bool Sound => Horse != 0 && InWorld == default && Math.Abs(Turn.LengthSquared() - 1) < 0.01f && At.LengthSquared() < 400;
}

/// <summary>
/// The part on a player's own game: whoever gets on or off near them is drawn along the way frame by frame (<see cref="Glide"/>). The game's
/// program client_entity_attachment puts a rider where the horse is drawn, plus the place the server sent. Right before it the place is
/// swapped for the one of this frame, and right after it put back, so everything that goes by the drawn rider, what they hold and wear
/// too, comes along, and nothing else ever sees it: no other program of a player's game reads that place.
/// Where this can't be, riders are drawn as the game does it.
/// </summary>
internal sealed class RiderGlides(Logger log, HorseSprings? springs = null)
{
    internal const string Program = "client_entity_attachment", Component = "EntityAttachment", Capability = "systems.wraps.client";
    /// <summary>Seconds after which a rider nobody draws any more is forgotten.</summary>
    private const double Forgets = 1.5;
    private const double TriesAgain = 1;
    /// <summary>Seconds since a rider was last drawn, within which their next way goes on from that place.</summary>
    private const double GoesOnWithin = 0.25;

    internal sealed class Rider(Glide glide, WayKind kind, double told, Rider? earlier = null)
    {
        /// <summary>The way they were on, until this one is drawn for the first time.</summary>
        internal Rider? Earlier = earlier is { Glide.Frames: 0 } ? earlier.Earlier : earlier;
        internal Glide Glide { get; } = glide;
        internal WayKind Kind { get; } = kind;
        internal double Told { get; } = told;
        internal RiderPlace Sent, Written;
        internal bool Swapped, Ended;
    }

    private readonly ConcurrentDictionary<EntityId, Rider> _riders = new();
    /// <summary>For whoever adds one or takes one away: the count has to be right after both.</summary>
    private readonly Lock _counts = new();
    private volatile int _count;
    private ProgramWrap? _wrap;
    private double _triesAt;
    private string? _why;
    private bool _said;
    private volatile bool _off;

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The tick thread, every step.</summary>
    internal void Tick()
    {
        if (_wrap is not null || _off) return;
        var now = Now;
        if (now >= _triesAt) Begin(now);
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>): forgets those who are up or down, and says how it looked.</summary>
    internal void Round()
    {
        if (_count == 0) return;
        var now = Now;
        foreach (var (who, rider) in _riders)
        {
            var seen = double.IsNaN(rider.Glide.LastSeen) ? rider.Told : rider.Glide.LastSeen;
            if (!rider.Ended && now - seen < Forgets) continue;
            lock (_counts)
            {
                if (!_riders.TryRemove(new(who, rider))) continue;
                _count = _riders.Count;
            }
            Tell(who, rider);
        }
    }

    private void Begin(double now)
    {
        _triesAt = now + TriesAgain;
        if (!Capabilities.Is(Capability))
        {
            _why = Capabilities.Why(Capability) ?? "Kiln can't do it here";
            return;
        }
        try
        {
            var made = Systems.Wrap(Program, new WrapOptions { World = WorldKind.Client });
            if (made is not { Ok: true, Wrap: { } wrap })
            {
                _why = made.Reason ?? "refused";                 // in the main menu there is no world yet
                return;
            }
            _wrap = wrap;
            wrap.Disabled += e => Off($"{e.Stage}: {e.Reason}");
            wrap.BeforeEach((ref EntityView e) => Before(ref e));
            wrap.AfterEach((ref EntityView e) => After(ref e));
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Off(e.Message); }
    }

    private void Off(string why)
    {
        (_off, _why) = (true, why);
        Say();
    }

    private void Say()
    {
        if (_said) return;
        _said = true;
        log.Warn($"Riders getting on and off are drawn as the server sends them, in small steps: {_why}");
    }

    /// <summary>The server tells which way a rider goes from now on.</summary>
    internal void OnWay(RiderWayMessage message)
    {
        if (message.Rider.IsNone || !message.Sound || message.Way.Way() is not { } way) return;
        if (_wrap is null || _off)
        {
            // In a world's first second it is still to come: nothing to tell.
            if (_off || !Capabilities.Is(Capability)) Say();
            return;
        }
        if (_riders.TryGetValue(message.Rider, out var earlier) && !earlier.Ended) Tell(message.Rider, earlier);
        lock (_counts)
        {
            _riders[message.Rider] = new Rider(new Glide(way), message.Way.Kind, Now, earlier);
            _count = _riders.Count;
        }
    }

    // Both run on the game's own threads, one rider at a time.
    private void Before(ref EntityView e)
    {
        if (_count == 0 || !_riders.TryGetValue(e.Entity, out var rider) || rider.Ended) return;
        ref var place = ref Unsafe.AsRef(in e.Read<RiderPlace>(Component));
        Draw(rider, ref place, Now, springs?.Undone(new EntityId(place.Horse)));
    }

    /// <param name="undone">Where the server has the horse, seen from where it is drawn.</param>
    internal static void Draw(Rider rider, ref RiderPlace place, double now, AttachmentOffset? undone = null)
    {
        if (!place.Sound) return;
        // If it couldn't be put back last time, this is still ours.
        if (!Same(place, rider.Written)) rider.Sent = place;
        if (rider.Earlier is { } last)
        {
            rider.Earlier = null;
            // On another horse, or not drawn for a while, that place says nothing of where they are now.
            if (!last.Ended && last.Sent.Horse == place.Horse && now - last.Glide.LastSeen < GoesOnWithin) rider.Glide.GoesOnFrom(last.Glide);
        }
        var drawn = rider.Glide.Frame(rider.Sent.Offset, now);
        // Who stands on the ground stays there while the horse beside them sinks on its springs.
        var beside = undone is not null ? rider.Glide.OnFoot : 0;
        if (rider.Glide.Done && beside == 0)
        {
            place = rider.Sent;
            rider.Ended = true;
            return;
        }
        if (beside > 0)
        {
            var turn = Quaternion.Slerp(Quaternion.Identity, undone!.Value.Orientation, (float)beside);
            drawn = new(Vector3.Transform(drawn.Position, turn) + undone.Value.Position * (float)beside, Quaternion.Normalize(turn * drawn.Orientation));
        }
        var next = place with { At = drawn.Position, Turn = drawn.Orientation };
        // Whatever it was made of: no place goes to the game that nobody can be drawn at, for that one could not be told from another and taken back.
        if (!next.Sound) return;
        place = next;
        (rider.Written, rider.Swapped) = (place, true);
    }

    private void After(ref EntityView e)
    {
        if (_count == 0 || !_riders.TryGetValue(e.Entity, out var rider) || !rider.Swapped) return;
        PutBack(rider, ref Unsafe.AsRef(in e.Read<RiderPlace>(Component)));
    }

    internal static void PutBack(Rider rider, ref RiderPlace place)
    {
        // Only what is still ours: the game may have moved the rider, or taken them off the horse, in between.
        if (rider.Swapped && Same(place, rider.Written)) place = rider.Sent;
        rider.Swapped = false;
    }

    private static bool Same(in RiderPlace a, in RiderPlace b) => a.Horse == b.Horse && a.At == b.At && a.Turn == b.Turn;

    /// <summary>One line for each time somebody got on or off, as this screen drew it.</summary>
    private void Tell(EntityId who, Rider rider)
    {
        var g = rider.Glide;
        if (g.Frames == 0) return;
        var what = rider.Kind is WayKind.Up or WayKind.Hurry ? "on" : "off";
        log.Info(FormattableString.Invariant(
            $"Drew {who} getting {what}: {g.Frames} frames in {g.LastSeen - g.Began:0.00} s, largest step between two frames {100 * g.LongestStep:0.0} cm (sent: {100 * g.LongestSent:0.0} cm), longest wait between two places {1000 * g.LongestWait:0} ms, longest frame {1000 * g.LongestFrame:0} ms{(g.Done ? "" : ", not to the end")}"));
    }

    internal void Detach()
    {
        try { _wrap?.Dispose(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Debug($"The riders' drawing: {e.Message}"); }
        _wrap = null;
        lock (_counts)
        {
            _riders.Clear();
            _count = 0;
        }
    }
}

/// <summary>Both ends of it: the server tells everybody near, their games draw.</summary>
internal static class RiderWays
{
    private const string ChannelName = "kiln-warhorse:ways";
    /// <summary>Metres from which nobody sees a rider get on.</summary>
    private const double Near = 150;

    private static NetChannel? _channel;
    private static RiderGlides? _glides;

    internal static void Attach(Logger log, HorseSprings springs)
    {
        _glides = new RiderGlides(log, springs);
        _channel = Network.Channel(ChannelName, version: "3").Register<RiderWayMessage>((m, _) => _glides?.OnWay(m), NetDirection.ToClient);
    }

    internal static void Tick() => _glides?.Tick();

    /// <summary>In the round of this screen.</summary>
    internal static void Round() => _glides?.Round();

    internal static void Tell(EntityId rider, WorldPosition at, IPlaceWay way) => _channel?.SendNear(at, Near, new RiderWayMessage(rider, way.Note));

    internal static void Detach()
    {
        _glides?.Detach();
        (_glides, _channel) = (null, null);
    }
}
