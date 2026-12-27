// SPDX-License-Identifier: MIT
#pragma warning disable KILNX038  // a seat that the mod steers, a slot that carries the rider: since Kiln 33.28, and still experimental there
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The way onto a dragon's back, and down from it, in the running game, wild or tamed: whoever is too far away is put up beside her first, and back home when it comes to nothing.</summary>
internal sealed class DragonSeats(LiveWorld world, Logger log)
{
    /// <summary>Kiln takes a rider from at most 32 m to her feet. So near to the seat they are asked for; from farther away they are put beside her, a little ahead of where she is.</summary>
    private const double SitsWithin = 22, Ahead = 0.25;
    /// <summary>So long, in milliseconds, until somebody is put there again; a fall costs them nothing after they were put up to her; and so long once they are home again.</summary>
    private const long PutsAgain = 700, FallsFree = 30_000, HomeFree = 3_000;

    /// <summary>Who is on their way up to her or home, and since when. Kiln moves nobody who is on their way already.</summary>
    private readonly Dictionary<EntityId, (Task<bool> Moves, long Since)> _puts = [];
    /// <summary>Whoever was put up there and doesn't sit falls through no fault of their own; until when, by the computer's clock: it ends when nothing ticks here any more, too. As soon as they sit,
    /// Kiln sees to their fall.</summary>
    private readonly Dictionary<EntityId, long> _spared = [];
    private IDisposable? _falls;
    private bool _said;

    /// <summary>The clip their body holds on the way up or down, over any other; null: that is over, or there is no such way for them.</summary>
    internal Action<EntityId, string?> Moves { get; init; } = static (_, _) => { };

    private readonly DragonAskers _askers = new(new Asks(world));

    private sealed class Asks(LiveWorld world) : IAskerHost
    {
        public EntityTransform? TransformOf(EntityId entity) => world.TransformOf(entity);
        public double? Ground(WorldPosition from, double down) => world.GroundFar(from, down);
        public bool Wet(WorldPosition ground) => world.DeepWater(ground) || world.InTar(ground);
        // On a server that can't look for walls, or as long as a piece of the land isn't loaded, there is none: else nobody would get on her there.
        public Probe Clear(WorldPosition from, WorldPosition to) => Capabilities.Is("queries.voxel_ray") ? world.Clear(from, to, waits: true) : Probe.Yes;
        public IDisposable? HoldWalk(EntityId player) => LiveSaddle.HoldsWalk(player);
    }

    internal void Tick(double seconds)
    {
        _askers.Tick(seconds);
        foreach (var (rider, one) in _climbers.ToArray()) Climbs(rider, one, seconds);
        foreach (var (player, until) in _spared.ToArray())
            if (Environment.TickCount64 > until && !OnTheirWay(player)) (_, _) = (_spared.Remove(player), _puts.Remove(player));
        if (_spared.Count > 0) return;
        _falls?.Dispose();
        _falls = null;
    }

    /// <param name="velocity">How she flies.</param>
    /// <param name="size">Hers, times what she is made as.</param>
    /// <returns>Null: they aren't near enough yet, ask again.</returns>
    internal RideSnapshot? Board(EntityId dragon, EntityId rider, Vector3 velocity, float size = 1)
    {
        if (OnTheirWay(rider) || world.TransformOf(dragon) is not { } her || world.PositionOf(rider) is not { } at) return null;
        var place = Vector3.Transform(DragonMeasures.Rider * size, her.Rotation);
        WorldPosition seat = new(her.Position.X + place.X, her.Position.Y + place.Y, her.Position.Z + place.Z);
        if (at.DistanceTo(seat) > SitsWithin)
        {
            if (_puts.TryGetValue(rider, out var last) && Environment.TickCount64 - last.Since < PutsAgain) return null;
            var way = velocity * (float)Ahead;
            Spares(rider);
            Goes(rider, new(seat.X + way.X, seat.Y + way.Y + 1, seat.Z + way.Z), her.YawDegrees);
            return null;
        }
        if (!Capabilities.Is("identity.entities") || Attachments.Capture(EntityRef.Of(dragon)) is not { } body) return null;
        if (_climbers.TryGetValue(rider, out var one)) return Board(body, rider, one, size);
        Moves(rider, null);
        return RideSeats.Board(SeatOn(body, size), rider);
    }

    /// <summary>Somebody who climbs on sits, for the game, from the first step on: in a seat that is still where they stand, and goes with them.</summary>
    private RideSnapshot Board(AttachmentEntity body, EntityId rider, Climber one, float size)
    {
        if (one.Way is not ClimbsOnWay way || SeatNow(body, size) is not var (seat, slot))
        {
            _climbers.Remove(rider);
            _askers.Done(rider);
            Moves(rider, null);
            return RideSeats.Board(SeatOn(body, size), rider);
        }
        var asked = RideSeats.Board(SeatOn(body, size) with { Offset = AtRest(way.At(0, seat), slot, size) }, rider);
        one.Ride = asked.Id;
        log.Info(string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{rider} climbs on the dragon from the {(way.Side == MountSide.Left ? "left" : "right")}: {way.Metres:0.0} m to her neck in {way.Walk.Seconds:0.00} s, on her after {way.Sits:0.00} s"));
        return asked;
    }

    internal RideSnapshot Inspect(RideSessionId ride)
    {
        try
        {
            var now = RideSeats.Inspect(ride);
            if (now.Status == RideStatus.Active) _spared.Remove(now.Rider);
            return now;
        }
        catch (InvalidOperationException) { return new(ride, default, SaddlePolicy.ModId, RideStatus.Ended, RideReason.Stale); }
    }

    // --------------------------------------------------------------------------------- onto her where she lies, and down from her

    private sealed class Climber(IWayOnHer way, float size)
    {
        internal IWayOnHer Way => way;
        internal float Size = size;
        internal RideSessionId? Ride;
        /// <summary>They have been let go, and are on their way to where they stand.</summary>
        internal bool IsPut;
        /// <summary>Seconds since the first step; below 0: they aren't seated yet.</summary>
        internal double At = -1;
        internal double Next, Waits;
    }

    private readonly Dictionary<EntityId, Climber> _climbers = [];

    /// <summary>Seconds from one piece of their way to the next, and how far ahead each of them leads: the last one is never over before the next one comes. And how long a way is good for that nobody
    /// has set out on.</summary>
    private const double PieceEvery = 0.1, PieceLeads = 0.15, PlanLasts = 1;

    /// <summary>They are about to climb onto her from where they stand now: asked in every step until it isn't Later any more. Then <see cref="Board"/> seats them at the beginning of that way.</summary>
    /// <param name="lies">For her own rider; or dazed.</param>
    /// <param name="climb">With Yes: how.</param>
    /// <returns>No: there is no way from here.</returns>
    internal Probe Climbs(EntityId dragon, EntityId rider, bool lies, float size, out DragonClimb climb)
    {
        climb = default;
        // Whoever has only just got off is still on her for a few steps: forgotten now, they would keep the last picture of that for good.
        if (_climbers.TryGetValue(rider, out var last) && last.Ride is not null) return Probe.Later;
        _climbers.Remove(rider);
        if (_askers.Ask(dragon, rider, lies, size, out var way) is var found && (found != Probe.Yes || way is null)) return found;
        _climbers[rider] = new(way, size);
        climb = way.Climb;
        return Probe.Yes;
    }

    /// <summary>The way they are about to take; null: there is none.</summary>
    internal DragonClimb? Planned(EntityId rider) => _climbers.TryGetValue(rider, out var one) && one.Way is ClimbsOnWay way ? way.Climb : null;

    /// <summary>Whether somebody gets on her from where they stand.</summary>
    internal bool Reaches(EntityId dragon, EntityId rider, bool lies, float size = 1) => _askers.Reaches(dragon, rider, lies, size);

    /// <summary>They climb down from her where she lies, from now on, and stand there after <see cref="ClimbsOffWay.ClipLasts"/> until they are let go (<see cref="LetGo"/>).</summary>
    /// <param name="stands">Something stands at that place that is no part of the land.</param>
    /// <returns>False: there is no way down beside her, or her body can't say where they sit. Then whoever is let go is off her where they sit.</returns>
    internal bool ClimbsOff(RideSessionId ride, EntityId rider, float size, Func<WorldPosition, bool> stands)
    {
        if (world.TransformOf(ride.Body) is not { } her || Attachments.Capture(EntityRef.Of(ride.Body)) is not { } body || SeatNow(body, size) is not var (seat, _)) return false;
        if (_askers.Down(her, seat, size, stands) is not { } way)
        {
            log.Info($"{rider} gets off on the dragon's neck: nobody can stand beside it");
            return false;
        }
        _climbers[rider] = new(way, size) { Ride = ride };
        log.Info(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{rider} climbs down on the dragon's {(way.Side == MountSide.Left ? "left" : "right")}, where the ground is {way.Higher:+0.00;-0.00;0.00} m higher than she lies"));
        return true;
    }

    /// <summary>One step of their way: their place goes along it, and their body holds the clip that belongs there.</summary>
    private void Climbs(EntityId rider, Climber one, double seconds)
    {
        if (one.Ride is not { } ride)
        {
            // Planned, and then nobody asked for the seat.
            if ((one.Waits += seconds) <= PlanLasts) return;
            _climbers.Remove(rider);
            _askers.Done(rider);
            return;
        }
        var now = Inspect(ride);
        if (now.Status is RideStatus.Ended or RideStatus.Refused)
        {
            Arrives(rider);
            return;
        }
        if (now.Status != RideStatus.Active) return;
        // From here on the seat holds them.
        _askers.Done(rider);
        one.At = one.At < 0 ? 0 : one.At + seconds;
        if (one.Way.Clip(one.At) is not { } clip)
        {
            Arrives(rider);
            return;
        }
        Moves(rider, clip);
        if (one.At < one.Next) return;
        one.Next = one.At + PieceEvery;
        // On a slow server each piece is as long as its steps are.
        var leads = Math.Max(PieceLeads, 1.5 * seconds);
        try
        {
            if (Attachments.Capture(EntityRef.Of(ride.Body)) is not { } body || SeatNow(body, one.Size) is not var (seat, slot)) return;
            var place = one.Way.Sits(one.At + leads) ? PlaceOf(one.Size) : AtRest(one.Way.At(one.At + leads, seat), slot, one.Size);
            _ = RideSeats.Move(ride, place, TimeSpan.FromSeconds(leads));
        }
        catch (InvalidOperationException) { }  // over in this very step
    }

    /// <summary>Nothing goes on here: nobody is held on their feet any more.</summary>
    internal void Forget() => _askers.Forget();

    private void Arrives(EntityId rider)
    {
        _askers.Done(rider);
        if (_climbers.Remove(rider)) Moves(rider, null);
    }

    /// <summary>Where the seat is on her now, and the slot that carries it. Null: her body can't say.</summary>
    private static (AttachmentOffset Seat, AttachmentOffset Slot)? SeatNow(AttachmentEntity body, float size) =>
        RideSeats.SlotPlace(body, DragonMeasures.SeatSlot) is { } slot ? (ClimbsOnWay.Carried(PlaceOf(size), RestOf(size), slot), slot) : null;

    private static AttachmentOffset AtRest(in AttachmentOffset at, in AttachmentOffset slot, float size) => ClimbsOnWay.AtRest(at, RestOf(size), slot);

    /// <summary>
    /// The ride ends. Up there they fall with their glider at hand, and the fall doesn't hurt them. Whoever is halfway up her side when it comes to nothing is put on their feet beside her instead, where
    /// they began to climb, and whoever is on their way down where they come to. Being put there ends their ride by itself. Where it doesn't, for the game didn't move them, a second time ends it.
    /// </summary>
    internal void LetGo(RideSessionId ride)
    {
        foreach (var (rider, one) in _climbers.ToArray())
        {
            if (one.Ride != ride) continue;
            var puts = !one.IsPut && one.Way.Hangs(one.At);
            // Whoever is on the way down stays in its picture until they are off her.
            if (!puts || one.Way is not ClimbsOffWay) Arrives(rider);
            if (puts && world.TransformOf(ride.Body) is { } her)
            {
                one.IsPut = true;
                var (at, looks) = one.Way is ClimbsOffWay way && Attachments.Capture(EntityRef.Of(ride.Body)) is { } body && SeatNow(body, one.Size) is var (seat, _) ? _askers.Foot(her, seat, one.Size, way) : one.Way.Foot;
                _ = Goes(rider, SaddleRoom.InWorld(her, at), her.YawDegrees + looks);
                return;
            }
        }
        Ends(ride);
    }

    private static void Ends(RideSessionId ride)
    {
        try { _ = RideSeats.EndAs(ride, RideExit.SafeFall); }
        catch (InvalidOperationException) { }  // over already
    }

    /// <summary>Home again, if they were put up at all.</summary>
    internal void Put(EntityId player, WorldPosition at)
    {
        if (_spared.ContainsKey(player)) _ = PutHome(player, at);
    }

    internal void ToRim(EntityId rider, WorldPosition safe, Func<bool> stillHere)
    {
        Spares(rider);
        _ = PutHome(rider, safe, stillHere);
    }

    private static readonly OfferOptions s_offer = new() { RangeMeters = HuntNumbers.OffersWithin, Sequence = SaddlePolicy.QuickInteractSequence };

    /// <summary>The prompt on her, in the words of one of them: she has one for everybody.</summary>
    /// <param name="dragon">Or a thing beside her (<see cref="NeckPrompts"/>).</param>
    /// <param name="taken">Null: none any more.</param>
    /// <param name="fails">Reads once why there is none.</param>
    /// <param name="key">What it says.</param>
    /// <returns>Whether it is there now.</returns>
    internal static bool Offer(EntityId dragon, EntityId by, Action<EntityId>? taken, Action<string> fails, string key = "prompt/get-on", bool canFinish = false)
    {
        try
        {
            if (!Offers.Available) fails("Nobody can climb on a dragon here: this server has no prompts.");
            else if (taken is null) _ = Offers.Remove(dragon);
            else
            {
                var text = Texts.For(by, key);
                if (System.Text.Encoding.UTF8.GetByteCount(text) is 0 or > 63) text = null;
                // The game's own word rather than none.
                var how = canFinish ? LiveDown.Options(OfferVerbs.Sit, HuntNumbers.OffersWithin, canFinish) : s_offer;
                if (Offers.TryAdd(dragon, text, OfferVerbs.Sit, a => taken(a.Player), out var why, how) || text is not null && Offers.TryAdd(dragon, null, OfferVerbs.Sit, a => taken(a.Player), out why, how)) return true;
                fails($"Nobody can climb on this dragon: {why}");
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { fails($"Nobody can climb on a dragon here: {e.Message}"); }
        return false;
    }

    private bool OnTheirWay(EntityId player) => _puts.TryGetValue(player, out var put) && !put.Moves.IsCompleted;

    private Task<bool> Goes(EntityId player, WorldPosition at, double? yaw)
    {
        var moves = PutSoon(player, at, yaw);
        _puts[player] = (moves, Environment.TickCount64);
        return moves;
    }

    /// <summary>What still brings them up to her ends first: Kiln would refuse this one, and they would be left 250 m up without a seat.</summary>
    private async Task PutHome(EntityId player, WorldPosition at, Func<bool>? stillHere = null)
    {
        for (var tries = 0; tries < 3 && world.PositionOf(player) is not null; tries++)
        {
            if (_puts.TryGetValue(player, out var up)) await up.Moves;
            if (stillHere?.Invoke() == false) return;
            if (!await Goes(player, at, null)) continue;
            if (_spared.ContainsKey(player)) _spared[player] = Environment.TickCount64 + HomeFree;
            return;
        }
    }

    private async Task<bool> PutSoon(EntityId player, WorldPosition at, double? yaw)
    {
        try
        {
            var moved = await Teleport.To(player, at, yaw is { } turned ? new TeleportOptions { YawDegrees = turned } : new TeleportOptions());
            if (!moved.Ok) log.Info($"{player} wasn't put {(yaw is null ? "back on the ground" : "beside the dragon")}: {moved.Reason}");
            return moved.Ok;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or OperationCanceledException)
        {
            if (!_said) log.Warn($"Nobody can be put on a dragon here: {e.Message}");
            _said = true;
            return false;
        }
    }

    private void Spares(EntityId player)
    {
        _spared[player] = Environment.TickCount64 + FallsFree;
        _falls ??= Events.On<EntityFallEvent>(e =>
        {
            if (_spared.TryGetValue(e.Entity, out var until) && (Environment.TickCount64 <= until || OnTheirWay(e.Entity))) e.Cancel();
        });
    }

    /// <summary>Her rider's place goes along when she becomes bigger or smaller. Whoever is still on their way up sits there then: their way was for the size she had. Whoever is on their way down is off
    /// her at once.</summary>
    internal void Resize(RideSessionId ride, float size)
    {
        foreach (var (rider, one) in _climbers.ToArray())
        {
            if (one.Ride != ride) continue;
            if (one.Way is ClimbsOffWay)
            {
                one.Size = size;
                if (!one.IsPut) LetGo(ride);
                return;
            }
            Arrives(rider);
        }
        try
        {
            _ = RideSeats.SetSlot(ride, SlotOf(size));
            _ = RideSeats.Move(ride, PlaceOf(size));
        }
        catch (InvalidOperationException) { }  // over already
    }

    /// <summary>In metres, so they are other ones on a bigger one. The game draws a rider as much bigger or smaller as their mount, so the place on her neck stays the same.</summary>
    private static AttachmentOffset PlaceOf(float size) => new(DragonMeasures.Rider * size, DragonMeasures.RiderTurn);
    private static AttachmentOffset RestOf(float size) => new(DragonMeasures.Joint * size, DragonMeasures.JointTurn);
    private static RideSlot SlotOf(float size) => new(DragonMeasures.SeatSlot) { Rest = RestOf(size) };

    /// <summary>At the root of her neck, and with it in every frame.</summary>
    internal static RideSeat SeatOn(AttachmentEntity body, float size = 1) => new(body, PlaceOf(size), BoardingRange: 32, InheritScale: true)
    {
        Slot = SlotOf(size),
        Drive = RideDrive.Mod,
        // Without RideSeat.Flight, though she flies: such a seat starts the flight itself and takes no "not ready" for it, which is what a flight says that somebody has just taken over.
        // This one goes by the flight it finds. LiveDragons.Fly takes it over in the step the rider's lease drives her, and Kiln steers her a step later at the earliest: by then
        // she has to be on that flight, for on the ground she can't be steered, and the seat would end.
    };
}
