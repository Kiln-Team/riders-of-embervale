// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Looks for the way up and the way down: which side of the horse is free, and how high the ground is there.</summary>
internal static class SaddleRoom
{
    /// <summary>Ground that is further than this over or under the horse's own is no place to step to.</summary>
    internal const double HighestStep = 0.7, DeepestStep = 0.9;
    /// <summary>The height at which a player's body looks for walls.</summary>
    private const float Chest = 1.1f;

    /// <summary>The way up from where the player stands: on their own side if it is free, else round the horse on the other. Afloat the way into the saddle itself must be free too.</summary>
    /// <param name="host">The world.</param>
    /// <param name="mount">What it is.</param>
    /// <param name="horse">Where it stands.</param>
    /// <param name="player">Where they stand.</param>
    /// <param name="way">The way.</param>
    /// <param name="afloat">It floats, in water or in tar, and is at home there (<see cref="Swimmer"/>). Nobody walks on the bed of a lake: from beside it they get up from the height they are at, swimming or
    /// on a bank. Who is on its back already goes over it into the saddle, and so does whoever has no room beside it.</param>
    /// <param name="straight">No walk to the stirrup. Afloat check the direct way anyway.</param>
    internal static Probe Up(ISaddleHost host, Mount mount, EntityTransform horse, EntityTransform player, out IPlaceWay? way, bool afloat = false, bool straight = false)
    {
        way = null;
        var start = OnHorse(horse, player.Position);
        var facing = Quaternion.Normalize(Quaternion.Inverse(horse.Rotation) * player.Rotation);
        var seat = mount.Times.Seat.Position;
        var chest = Over(horse, seat, Chest);
        if (afloat)
        {
            // The animal fits under a jetty or a cave roof that its rider wouldn't.
            var sits = InWorld(horse, seat);
            if (host.Clear(sits, Raised(sits, TarPull.Crown)) is not Probe.Yes and var room) return room;
            if (straight || start.Y > OnItsBack && mount.Times.Outline.Depth(new(start.X, start.Z)) > 0)
                return OverBack(out way);
        }
        var near = Sides.Of(start);
        foreach (var side in (MountSide[])[near, Sides.Other(near)])
        {
            var stand = mount.Times.Stand(side);
            var (ground, y, tar) = GroundAt(host, horse, stand);
            if (ground == Probe.Later) return Probe.Later;
            if (afloat && (ground == Probe.No || tar)) (ground, y) = (Probe.Yes, Math.Clamp(start.Y, -(float)DeepestStep, (float)mount.Reins.FloatsFrom));
            if (ground == Probe.No || ClimbWay.Plan(mount, side, start, facing, y, Slope.Of(horse.Rotation)) is not { } plan) continue;
            var from = Over(horse, start, Chest);
            var free = Probe.Yes;
            foreach (var corner in plan.Corners)
            {
                var to = Over(horse, new(corner.X, y, corner.Y), Chest);
                free = host.Clear(from, to);
                if (free != Probe.Yes) break;
                from = to;
            }
            if (afloat && free == Probe.Yes) free = host.Clear(from, chest);
            if (free == Probe.Later) return Probe.Later;
            if (free == Probe.No || !host.CanShow(mount.Rider.Full(plan.Clip))) continue;
            way = plan;
            return Probe.Yes;
        }
        return afloat ? OverBack(out way) : Probe.No;

        Probe OverBack(out IPlaceWay? over)
        {
            var from = Over(horse, start, Chest);
            var free = from.DistanceTo(chest) < 0.01 ? Probe.Yes : host.Clear(from, chest);
            over = free == Probe.Yes && !straight ? HurryWay.Over(mount, new(start, facing)) : null;
            return free;
        }
    }

    /// <summary>Metres over the feet of one that floats: whoever stands inside its outline higher than this stands on it.</summary>
    private const float OnItsBack = 0.3f;

    /// <summary>The way down: on the near side, the left, if there is room, else on the right, else behind the horse. Where something stands
    /// in all of these, a chest or only a branch, the first of them it is all the same: better than out of the saddle and through the horse.
    /// At the edge of tar first where it isn't within a step of them: the game takes hold of whoever touches it (bait-10). With nothing but tar
    /// around one that has firm ground under itself there is no way: they are off where they sit. Into tar only where it stands in it too.</summary>
    /// <param name="host">The world.</param>
    /// <param name="mount">What it is.</param>
    /// <param name="body">The horse.</param>
    /// <param name="rider">Who gets off.</param>
    /// <param name="horse">Where it stands.</param>
    /// <param name="stands">What is known already of what stands where: the world answers one such question in a step, so the search goes on over
    /// a few of them. For one place of the horse.</param>
    /// <param name="late">There is no more time to ask: what isn't known is free. Until then a piece of the world that Kiln still loads is waited for: taken for a place
    /// without ground it had riders drop out of the saddle on open land, wherever nobody had asked for the ground before.</param>
    /// <param name="way">The way.</param>
    /// <param name="near">The side to look at first.</param>
    /// <param name="falls">A wild horse throws them off: they fall, on that side or else on the other. Without the room for it they get off as anybody does.</param>
    /// <param name="sits">Where on it they sit; nothing: in the saddle.</param>
    internal static Probe Down(ISaddleHost host, Mount mount, EntityId body, EntityId rider, EntityTransform horse, Dictionary<string, Probe> stands, bool late, out IWayDown? way,
        MountSide near = MountSide.Left, bool falls = false, Vector3 sits = default)
    {
        way = null;
        IWayDown? first = null, close = null;
        List<IWayDown>? sinks = null;
        MountSide?[] sides = [near, Sides.Other(near), null];
        foreach (var (side, falling) in sides.Where(s => falls && s is not null).Select(s => (s, true)).Concat(sides.Select(s => (s, false))))
        {
            bool tar;
            var room = side is not { } beside ? Behind(host, mount, horse, sits, out var down, out tar, !late) : falling ? Falls(host, mount, horse, beside, out down, out tar, !late)
                : Beside(host, mount, horse, beside, sits, out down, out tar, !late);
            if (room == Probe.Later) return Probe.Later;
            if (room == Probe.No) continue;
            if (tar)
            {
                (sinks ??= []).Add(down!);
                continue;
            }
            var free = Goes(down!);
            if (free == Probe.No) continue;
            if (free == Probe.Later) return free;
            var apart = AwayFromTar(host, horse, down!.Note.Stands);
            if (apart == Probe.Later && !late) return apart;
            if (apart == Probe.No)
            {
                close ??= down;
                continue;
            }
            way = down;
            return Probe.Yes;
        }
        if ((way = close) is not null) return Probe.Yes;
        if (first is null && sinks is not null)
        {
            var (under, _, sunk) = GroundAt(host, horse, Vector2.Zero);
            if (under == Probe.Later && !late) return under;
            if (under == Probe.Yes && !sunk) return Probe.No;
            foreach (var down in sinks)
            {
                var free = Goes(down);
                if (free == Probe.No) continue;
                if (free == Probe.Yes) way = down;
                return free;
            }
        }
        way = first;
        return way is null ? Probe.No : Probe.Yes;

        Probe Goes(IWayDown down)
        {
            if (!stands.TryGetValue(down.Clip, out var free))
            {
                free = host.NothingStands(InWorld(horse, down.At(down.FeetDownAt).Position), InWorld(horse, down.At(down.Seconds).Position), body, rider);
                if (free != Probe.Later) stands[down.Clip] = free;
                else if (late) free = Probe.Yes;
            }
            if (free == Probe.No) first ??= down;
            return free;
        }
    }

    /// <summary>Whether somebody could get down onto firm ground from one that stood like this. What stands there isn't asked: that takes a step for each place.</summary>
    /// <param name="host">The world.</param>
    /// <param name="mount">What it is.</param>
    /// <param name="horse">How it stands, or would.</param>
    /// <param name="roomy">Only where there is no tar within a step of them either.</param>
    /// <param name="at">Where; null behind it.</param>
    internal static Probe Firm(ISaddleHost host, Mount mount, EntityTransform horse, bool roomy, out MountSide? at)
    {
        foreach (var side in (MountSide?[])[MountSide.Left, MountSide.Right, null])
        {
            at = side;
            var room = side is not { } beside ? Behind(host, mount, horse, default, out var way, out var tar) : Beside(host, mount, horse, beside, default, out way, out tar);
            if (room == Probe.Yes && tar) room = Probe.No;
            else if (room == Probe.Yes && roomy) room = AwayFromTar(host, horse, way!.Note.Stands);
            if (room != Probe.No) return room;
        }
        at = null;
        return Probe.No;
    }

    /// <summary>Metres to the next step of somebody who has just got down.</summary>
    private const float Step = 0.4f;
    /// <summary>Metres lower within one step: there they slide, and on as long as it goes down like that, so many steps at most.</summary>
    private const float Steep = 0.3f;
    private const int SlidesFor = 4;

    /// <summary>No tar within a step of the place, nor at the foot of a steep bank that they would slide down from it: the firm place beside the pool of bait-10 leaned like a roof, and they were in it.</summary>
    private static Probe AwayFromTar(ISaddleHost host, EntityTransform horse, Vector2 stands)
    {
        var (found, top, _) = Look(stands);
        if (found == Probe.Later) return found;
        foreach (var way in (Vector2[])[Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY])
        {
            var from = top;
            for (var step = 1; step <= SlidesFor; step++)
            {
                (found, var y, var tar) = Look(stands + way * (Step * step));
                if (found == Probe.Later) return found;
                if (tar) return Probe.No;
                if (found == Probe.No || from - y < Steep) break;
                from = y;
            }
        }
        return Probe.Yes;

        (Probe Found, double Y, bool Tar) Look(Vector2 at)
        {
            const float above = 1.3f, below = 2.5f;
            var (seen, ground) = host.Ground(Over(horse, new(at.X, 0, at.Y), above), above + below);
            return (seen, ground.Y, seen == Probe.Yes && host.InTar(ground));
        }
    }

    /// <summary>Whether the ground at a place on it is firm, and no wall or ditch.</summary>
    internal static Probe Firm(ISaddleHost host, EntityTransform horse, Vector2 at)
    {
        var (found, _, tar) = GroundAt(host, horse, at);
        return found == Probe.Yes && tar ? Probe.No : found;
    }

    /// <summary>Half of a person's shoulders.</summary>
    private const float HalfAPerson = 0.35f;
    /// <summary>A saddled rider's hips over the horse's feet.</summary>
    internal static float Hips(Mount mount) => (float)(mount.Times.Seat.Position.Y + 0.74);

    private static Probe Beside(ISaddleHost host, Mount mount, EntityTransform horse, MountSide side, Vector3 sits, out IWayDown? way, out bool tar, bool waits = false)
    {
        (way, tar) = (null, false);
        var (land, after, hips) = (mount.Times.Land(side), mount.Times.StandsAfter(side), Hips(mount));
        if (ClearOf(mount, horse, after, Vector2.Normalize(after - land)) is not { } stands || !host.CanShow(mount.Rider.Full(MountTimes.DownClip(side)))) return Probe.No;
        var (first, landY, landsIn) = GroundAt(host, horse, land, waits);
        if (first != Probe.Yes) return first;
        var (second, standY, standsIn) = GroundAt(host, horse, stands, waits);
        if (second != Probe.Yes) return second;
        tar = landsIn || standsIn;
        if (Math.Abs(standY - landY) > 0.4f) return Probe.No;
        // From the saddle out over the horse's side, down it, and back from it, with room for their back.
        var wall = stands + Vector2.Normalize(stands - land) * HalfAPerson;
        var free = Free(host, waits, InWorld(horse, new(0, hips, land.Y)), InWorld(horse, new(land.X, hips - 0.3f, land.Y)),
            Over(horse, new(land.X, landY, land.Y), Chest), Over(horse, new(wall.X, standY, wall.Y), Chest));
        if (free == Probe.Yes) way = new DownWay(mount, side, landY, standY, stands, Slope.Of(horse.Rotation), sits);
        return free;
    }

    /// <summary>Metres out from where somebody who fell will stand, that they need to lie there.</summary>
    private const float Lying = 0.8f;

    private static Probe Falls(ISaddleHost host, Mount mount, EntityTransform horse, MountSide side, out IWayDown? way, out bool tar, bool waits = false)
    {
        (way, tar) = (null, false);
        var (away, hips) = (new Vector2(Sides.Out(side), 0), Hips(mount));
        if (!mount.Times.HasFall || !host.CanShow(mount.Rider.Full(MountTimes.FallClip(side))) || ClearOf(mount, horse, mount.Times.FallsTo(side), away) is not { } stands) return Probe.No;
        (var found, var y, tar) = GroundAt(host, horse, stands, waits);
        if (found != Probe.Yes) return found;
        // They go over its side higher than they sat, and lie with the head away from it.
        var (lies, headY, _) = GroundAt(host, horse, stands + away * Lying, waits);
        if (lies != Probe.Yes) return lies;
        if (Math.Abs(headY - y) > 0.35f) return Probe.No;
        var free = Free(host, waits, InWorld(horse, new(0, hips + 0.5f, stands.Y)), InWorld(horse, new(stands.X, hips, stands.Y)), Over(horse, new(stands.X, y, stands.Y), 0.5f),
            Over(horse, new(stands.X + away.X * Lying, headY, stands.Y), 0.5f));
        if (free == Probe.Yes) way = new FallWay(mount, side, y, stands, Slope.Of(horse.Rotation));
        return free;
    }

    private static Probe Behind(ISaddleHost host, Mount mount, EntityTransform horse, Vector3 sits, out IWayDown? way, out bool tar, bool waits = false)
    {
        (way, tar) = (null, false);
        if (!mount.Times.HasBehind || ClearOf(mount, horse, new(0, (float)mount.Times.BehindZ), new(0, -1)) is not { } stands || !host.CanShow(mount.Rider.Full(MountTimes.BehindClip))) return Probe.No;
        (var found, var y, tar) = GroundAt(host, horse, stands, waits);
        if (found != Probe.Yes) return found;
        // They go over the cantle, higher than they sat.
        var hips = Hips(mount);
        var free = Free(host, waits, InWorld(horse, new(0, hips + 0.8f, 0)), InWorld(horse, new(0, hips + 0.6f, -0.8f)),
            Over(horse, new(0, y, stands.Y), Chest), Over(horse, new(0, y, stands.Y - HalfAPerson), Chest));
        if (free == Probe.Yes) way = new BehindWay(mount, y, stands.Y, Slope.Of(horse.Rotation), sits);
        return free;
    }

    private static Probe Free(ISaddleHost host, bool waits, params ReadOnlySpan<WorldPosition> line)
    {
        for (var i = 1; i < line.Length; i++)
            if ((waits ? host.AwaitsClear(line[i - 1], line[i]) : host.Clear(line[i - 1], line[i])) is var free && free != Probe.Yes) return free;
        return Probe.Yes;
    }

    /// <summary>The place, or the nearest one further <paramref name="along"/>, that is out of the horse's collider: its middle leans over the
    /// place when the horse stands across a slope. Null when none is near.</summary>
    private static Vector2? ClearOf(Mount mount, EntityTransform horse, Vector2 at, Vector2 along)
    {
        for (var i = 0; i < 8; i++, at += along * 0.05f)
        {
            var place = InWorld(horse, new(at.X, 0, at.Y));
            double Apart(float up)
            {
                var middle = InWorld(horse, new(0, up, 0));
                return Math.Sqrt((place.X - middle.X) * (place.X - middle.X) + (place.Z - middle.Z) * (place.Z - middle.Z));
            }
            if (Math.Min(Apart(0), Apart(1.2f)) >= mount.Times.ClearOfHorse) return at;
        }
        return null;
    }

    /// <summary>How high the ground is at a place on the horse, over the horse's own feet, and whether it is tar.</summary>
    private static (Probe Found, float Y, bool Tar) GroundAt(ISaddleHost host, EntityTransform horse, Vector2 at, bool waits = false)
    {
        const float above = 1.3f;
        var from = Over(horse, new(at.X, 0, at.Y), above);
        var (found, ground) = waits ? host.Awaits(from, above + DeepestStep) : host.Ground(from, above + DeepestStep);
        if (found != Probe.Yes) return (found, 0, false);
        var y = OnHorse(horse, ground).Y;
        // Asked at once: what the look has just met is known without another one.
        return y > HighestStep || host.DeepWater(ground) ? (Probe.No, 0, false) : (Probe.Yes, y, host.InTar(ground));
    }

    /// <summary>Straight over a place on the horse. A person stands upright on a hill, however the horse stands on it.</summary>
    private static WorldPosition Over(EntityTransform horse, Vector3 feet, float up) => Raised(InWorld(horse, feet), up);
    private static WorldPosition Raised(WorldPosition at, double up) => at with { Y = at.Y + up };

    internal static Vector3 OnHorse(EntityTransform horse, WorldPosition at) => Vector3.Transform(
        new Vector3((float)(at.X - horse.Position.X), (float)(at.Y - horse.Position.Y), (float)(at.Z - horse.Position.Z)), Quaternion.Inverse(horse.Rotation));

    internal static WorldPosition InWorld(EntityTransform horse, Vector3 at)
    {
        var turned = Vector3.Transform(at, horse.Rotation);
        return new(horse.Position.X + turned.X, horse.Position.Y + turned.Y, horse.Position.Z + turned.Z);
    }
}

/// <summary>
/// A player who asked to get on, until the seat takes them. A player who walks is stopped first: the ride begins at the place it is asked
/// for, and somebody who is a step further by then would be pulled back.
/// </summary>
/// <param name="host">The world.</param>
/// <param name="player">Who gets on.</param>
/// <param name="horse">The horse.</param>
/// <param name="character">The player's character.</param>
/// <param name="seat">The horse's body.</param>
/// <param name="isCurrent">Whether both are still who they were.</param>
/// <param name="straight">Into the saddle without a climb: the climb has just failed.</param>
internal sealed class SaddleRequest(ISaddleHost host, EntityId player, HorseBody horse, CharacterKey character, AttachmentEntity seat, Func<bool> isCurrent, bool straight)
{
    /// <summary>Seconds to wait for a clear way. On land they can still get straight into the saddle.</summary>
    internal const double LongestWait = 0.4;
    /// <summary>Metres a step: slower than this somebody stands.</summary>
    private const double Stands = 0.012;

    private IDisposable? _hold;
    private WorldPosition? _was;
    private double _waited;

    internal EntityId Player { get; } = player;
    internal HorseBody Horse { get; } = horse;
    internal CharacterKey Character { get; } = character;
    internal Func<bool> IsCurrent { get; } = isCurrent;
    /// <summary>Null: straight into the saddle, as on a server that can't move a rider.</summary>
    internal IPlaceWay? Way { get; private set; }
    internal RideSeat Seat => SaddlePolicy.CreateSeat(seat, Way?.At(0) ?? Horse.Mount.Times.SeatOn(Horse.IsBare ? 1 : 0), Horse.Mount.Times.Reach);

    /// <summary>Whether the ride can begin now. A horse on the bank when they asked can be afloat by the time they stand still.</summary>
    internal Probe Ready(double seconds)
    {
        var swims = host.Swims(Horse.Horse);
        var swimmer = Horse.Mount.Reins.Swimmer;
        if (swims && swimmer is null) return Probe.No;
        var afloat = swims || swimmer?.Tar is not null && host.SunkBy(Horse.Horse) > 0;
        var direct = straight || !host.CanMoveRiders;
        if (direct && !afloat) return Probe.Yes;
        _waited += seconds;
        var late = _waited >= LongestWait;
        if (host.TransformOf(Player) is not { } body || host.TransformOf(Horse.Horse) is not { } under) return afloat ? Probe.No : Probe.Yes;
        var walks = _was is { } was ? was.DistanceTo(body.Position) > Stands : host.Walks(Player);
        _was = body.Position;
        if (!direct && walks && !late)
        {
            _hold ??= host.HoldWalk(Player);
            return Probe.Later;
        }
        var room = SaddleRoom.Up(host, Horse.Mount, under, body, out var way, afloat, direct);
        if (room == Probe.Later && !late) return Probe.Later;
        if (afloat && room != Probe.Yes) return Probe.No;
        Way = way;
        return Probe.Yes;
    }

    /// <summary>Kiln says Stale without an input session and Unavailable without the movement field. Both also have other causes.
    /// Check only on a refusal. A rider standing still or waiting for a packet needs no fresh sample to get on.</summary>
    internal StableReply Refused(RideReason reason)
    {
        var noInput = (reason is RideReason.Stale or RideReason.Unavailable) && !host.CanReadMovement(Player);
        host.Info(SaddlePolicy.NoSeat(Player, Horse.Horse, $"the seat said {reason}" + (noInput ? ", Kiln can't read the rider's movement" : "")));
        return noInput ? StableReply.No("ride/no-input") : SaddlePolicy.Refused(reason);
    }

    /// <summary>The seat holds the player now, or nobody does.</summary>
    internal void Done()
    {
        if (_hold is { } hold) SaddleCoordinator.Quietly(hold.Dispose);
        _hold = null;
    }
}
