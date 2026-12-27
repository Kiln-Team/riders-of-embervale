// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What those who are about to climb onto a dragon ask the running game.</summary>
internal interface IAskerHost
{
    EntityTransform? TransformOf(EntityId entity);
    /// <summary>How high the ground is below a place, not farther down than that; null: there is none, or nobody knows.</summary>
    double? Ground(WorldPosition from, double down);
    /// <summary>Tar, or water one can't stand in.</summary>
    bool Wet(WorldPosition ground);
    Probe Clear(WorldPosition from, WorldPosition to);
    /// <summary>They can't walk until it is given back; null: this server can't do that.</summary>
    IDisposable? HoldWalk(EntityId player);
}

/// <summary>
/// Those who are about to climb onto a dragon from the ground. As beside a horse (<see cref="SaddleRequest"/>) whoever walks is stopped first: the way begins at the place where the server has them, and
/// somebody who is a step farther by then would be pulled back.
/// </summary>
internal sealed class DragonAskers(IAskerHost host)
{
    /// <summary>Seconds after which they set out though they still move, or something about the land isn't known yet; and after which nobody is held any more who isn't asked for.</summary>
    internal const double LongestWait = 0.4, Forgets = 0.5;
    /// <summary>Metres a step: slower than this somebody stands.</summary>
    private const double Stands = 0.012;
    /// <summary>The ground beside her is looked for from so high over it, and so far down.</summary>
    private const float LooksFrom = 1.4f, LooksDown = 4;
    /// <summary>The height at which a player's body looks for walls.</summary>
    private const float Chest = 1.1f;

    private sealed class One(EntityId dragon, WorldPosition at, double since, IDisposable? hold)
    {
        internal EntityId Dragon => dragon;
        internal double Since => since;
        internal IDisposable? Hold => hold;
        internal WorldPosition At = at;
        internal double Asked = since;
    }

    private readonly Dictionary<EntityId, One> _all = [];
    private double _clock;

    internal void Tick(double seconds)
    {
        _clock += seconds;
        foreach (var (player, one) in _all.ToArray())
            if (_clock - one.Asked > Forgets) Done(player);
    }

    /// <summary>They sit, or nothing comes of it: they can walk again.</summary>
    internal void Done(EntityId player)
    {
        if (_all.Remove(player, out var one) && one.Hold is { } hold) SaddleCoordinator.Quietly(hold.Dispose);
    }

    internal void Forget()
    {
        foreach (var player in _all.Keys.ToArray()) Done(player);
    }

    /// <summary>Whether somebody gets on her from where they stand, as far as she herself goes.</summary>
    internal bool Reaches(EntityId dragon, EntityId rider, bool lies, float size) =>
        host.TransformOf(dragon) is { } her && host.TransformOf(rider) is { } they && ClimbsOnWay.Reaches(lies, SaddleRoom.OnHorse(her, they.Position), size);

    /// <summary>The way onto her from where they stand. To be asked in every step until it isn't Later any more.</summary>
    internal Probe Ask(EntityId dragon, EntityId rider, bool lies, float size, out ClimbsOnWay? way)
    {
        way = null;
        if (host.TransformOf(dragon) is not { } her || host.TransformOf(rider) is not { } they || !ClimbsOnWay.Reaches(lies, SaddleRoom.OnHorse(her, they.Position), size))
        {
            Done(rider);
            return Probe.No;
        }
        if (!_all.TryGetValue(rider, out var one) || one.Dragon != dragon)
        {
            Done(rider);
            _all[rider] = new(dragon, they.Position, _clock, host.HoldWalk(rider));
            return Probe.Later;
        }
        one.Asked = _clock;
        var late = _clock - one.Since >= LongestWait;
        var walks = one.At.DistanceTo(they.Position) > Stands;
        one.At = they.Position;
        if (walks && !late) return Probe.Later;
        var turned = Quaternion.Normalize(Quaternion.Inverse(her.Rotation) * they.Rotation);
        var found = ClimbsOnWay.Plan(lies, SaddleRoom.OnHorse(her, they.Position), turned, new Land(host, her, late), Slope.Of(her.Rotation), size, out way);
        if (found == Probe.No) Done(rider);
        return found;
    }

    /// <summary>The way down from her for somebody who sits there; null: there is none. It is asked for once, as they let go: what isn't known then is free.</summary>
    /// <param name="stands">Something stands at that place that is no part of the land.</param>
    /// <param name="on">The side they are on their way down on already.</param>
    internal ClimbsOffWay? Down(EntityTransform her, in AttachmentOffset seat, float size, Func<WorldPosition, bool>? stands = null, MountSide? on = null)
    {
        return ClimbsOffWay.Plan(seat, Higher, (from, to) => host.Clear(SaddleRoom.InWorld(her, from), SaddleRoom.InWorld(her, to)) != Probe.No, at => host.Wet(SaddleRoom.InWorld(her, at)), Slope.Of(her.Rotation), size,
            at => stands?.Invoke(SaddleRoom.InWorld(her, at)) == true, on);

        float? Higher(Vector3 place) =>
            SaddleRoom.InWorld(her, place) is var at && host.Ground(at with { Y = at.Y + LooksFrom }, LooksDown) is { } height ? (float)(height - at.Y) : null;
    }

    /// <summary>
    /// Where whoever is on that way down is put on their feet, on her, and which way they look. The land is asked once more: since they set out the ground may have been dug away there or built on, and
    /// she lies deeper, or is bigger. Where nobody can stand beside her any more it is up on her neck.
    /// </summary>
    internal (Vector3 At, double Yaw) Foot(EntityTransform her, in AttachmentOffset seat, float size, ClimbsOffWay way) => Down(her, seat, size, on: way.Side)?.Foot ?? ClimbsOffWay.OnTop(seat, size);

    /// <param name="late">There is no more time to ask: what isn't known is free.</param>
    private sealed class Land(IAskerHost host, EntityTransform her, bool late) : IClimbLand
    {
        // Looked for from not far over it: she may lie under a rock or a roof.
        public float? Ground(Vector2 at)
        {
            var over = Over(new(at.X, 0, at.Y), LooksFrom);
            return host.Ground(over, LooksDown) is { } height ? SaddleRoom.OnHorse(her, over with { Y = height }).Y : null;
        }

        public bool Wet(Vector3 ground) => host.Wet(SaddleRoom.InWorld(her, ground));
        public Probe Clear(Vector3 from, Vector3 to) => host.Clear(Over(from, Chest), Over(to, Chest)) is var free && free == Probe.Later && late ? Probe.Yes : free;

        private WorldPosition Over(Vector3 at, float up) => SaddleRoom.InWorld(her, at) is var there ? there with { Y = there.Y + up } : default;
    }
}
