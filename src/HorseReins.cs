// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// Takes <see cref="Handling"/>'s orders to a ridden body, on the lease of Kiln's seat (<see cref="HorseHold"/>: the last order of a step
/// wins). The game knows three speeds for a body, walk, run and sprint, and gives it the whole of one of them. The horse's own body gets its
/// speed of the moment as all three while it is ridden, and its three back afterwards. Where that can't be done it goes by the nearest of the three.
/// The game's jump also takes most of a gallop away from a body and leaves it at 5 m/s: in the air it gets its own speed back.
/// </summary>
internal sealed class HorseReins(HorseHold hold, Logger log)
{
    private const string Speeds = "Movement", Slots = "dataStorage", Flight = "Velocity", Way = "velocity";
    /// <summary>Metres per second by which a flight may be off before it is put right.</summary>
    private const float Drift = 0.05f;
    /// <summary>Where the three stand (blocks/creatures.json tunes the same ones).</summary>
    private const int WalkSlot = 3, ShareSlot = 1;
    private readonly Dictionary<EntityId, Vector3> _own = [];
    private int _at = -1, _way = -1;
    private bool _looked;
    /// <summary>Each reason once, and only so many: one that means nothing, a herd that is just being let go of, hid all that came after it.</summary>
    private readonly HashSet<string> _said = [];
    private const int Most = 5;

    /// <summary>False when the horse goes on as Kiln's seat steers it.</summary>
    internal bool Drive(EntityId horse, Reins reins, in HandlingOrder order) => hold.Authority(horse) is { } authority && Drive(horse, reins, authority, order);

    /// <summary>The same for a horse that nobody rides, on a lease of its own (<see cref="LiveWild"/>).</summary>
    internal bool Drive(EntityId horse, Reins reins, ControlLeaseSnapshot authority, in HandlingOrder order)
    {
        try
        {
            if (order.Flies) Fly(horse, order.Move * (float)order.Speed, (float)order.Lift, order.Rise);
            var command = new GroundDriveCommand(order.Move, order.Look, SetSpeed(horse, reins, order.Speed) ? GroundGait.Run : Nearest(reins, order.Speed), order.Jump);
            var answer = CreatureControl.DriveGround(authority, command);
            if (answer == GroundDriveResult.JumpUnavailable) answer = CreatureControl.DriveGround(authority, command with { Jump = false });
            if (answer == GroundDriveResult.Queued) return true;
            Say(answer.ToString());
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Say(e.Message); }
        return false;
    }

    /// <summary>The nearest of the body's own three speeds.</summary>
    internal static GroundGait Nearest(Reins reins, double speed) =>
        speed < (reins.Walk + reins.Canter) / 2 ? GroundGait.Walk : speed < (reins.Canter + reins.Gallop) / 2 ? GroundGait.Run : GroundGait.Sprint;

    /// <summary>The speed over the ground. Up and down is the game's, but for the <paramref name="lift"/> of a horse that jumps higher or lower than others,
    /// and for the <paramref name="rise"/> of one on a great leap, which says all of it.</summary>
    private void Fly(EntityId horse, Vector2 to, float lift, double? rise)
    {
        if (!Looks() || _way < 0 || World.ReadBytes(horse, Flight) is not { } bytes || bytes.Length < _way + 12) return;
        if (rise is { } up) World.WriteRaw(horse, Flight, _way + 4, (float)up);
        else if (lift != 0) World.WriteRaw(horse, Flight, _way + 4, BitConverter.ToSingle(bytes, _way + 4) + lift);
        var now = new Vector2(BitConverter.ToSingle(bytes, _way), BitConverter.ToSingle(bytes, _way + 8));
        if ((now - to).Length() <= Drift) return;
        World.WriteRaw(horse, Flight, _way, to.X);
        World.WriteRaw(horse, Flight, _way + 8, to.Y);
    }

    /// <summary>Something shoves one that nobody rides (<see cref="Shoving"/>): so fast over the ground, and up.</summary>
    internal void Shove(EntityId horse, Vector2 to, double? up) => Fly(horse, to, 0, up);

    private bool SetSpeed(EntityId horse, Reins reins, double speed) => Knows(horse, reins) && (speed <= 0 || World.WriteRaw(horse, Speeds, _at, new Vector3((float)speed)));

    /// <summary>It floats and nobody rides it: it goes no faster than one that is ridden there. The game has no speeds of its own for a creature that swims.</summary>
    internal void Swim(EntityId horse, Reins reins)
    {
        if (Knows(horse, reins)) World.WriteRaw(horse, Speeds, _at, new Vector3((float)reins.Walk, (float)reins.Swim, (float)reins.Swim));
    }

    /// <summary>Whether its speeds can be set, so that it goes at any speed and not only at the game's three: its own three are kept then, for <see cref="Free"/>.</summary>
    internal bool Knows(EntityId horse, Reins reins)
    {
        if (!Looks()) return false;
        if (!_own.ContainsKey(horse))
        {
            if (Read(horse) is not { } now || IsHurried(reins, now)) return false;
            if (!AreOwn(reins, now))
            {
                // Only this body, and only now: one that has just come into the world may not have them yet, and all others keep theirs.
                if (now != default) Say($"its body goes {now.X:0.0}, {now.Y:0.0} and {now.Z:0.0} m/s");
                return false;
            }
            _own[horse] = now;
        }
        return true;
    }

    /// <summary>The share of any speed that the game lets a body have right now, by the grounds and effects that hold it back; null when it can't be read.</summary>
    internal double? Share(EntityId horse) =>
        Looks() && World.ReadBytes(horse, Speeds) is { } bytes && bytes.Length >= _at
        && BitConverter.ToSingle(bytes, _at - (WalkSlot - ShareSlot) * 4) is var share && float.IsFinite(share) && share >= 0
            ? share : null;

    /// <summary>The share of any speed that the game lets a body have right now, by the grounds and effects that hold it back; 1 when it doesn't say.</summary>
    internal double Leaves(EntityId horse) => Share(horse) is < 1 and var share ? share : 1;

    /// <summary>An animal's own three (blocks/creatures.json). With other numbers this game keeps something else there, and nothing is written over it.</summary>
    internal static bool AreOwn(Reins reins, Vector3 speeds) =>
        Math.Abs(speeds.X - reins.Walk) <= 0.05 && Math.Abs(speeds.Y - reins.Canter) <= 0.05 && Math.Abs(speeds.Z - reins.Gallop) <= 0.05;

    /// <summary>Nobody has changed its three speeds, here or elsewhere.</summary>
    internal bool HasOwn(EntityId horse, Reins reins) => Looks() && Read(horse) is { } now && AreOwn(reins, now);

    /// <summary>Its own three, all times the same factor: somebody lets this one run faster or slower for a while, as when it is called (<see cref="HorseArrival"/>).
    /// They are not ours to keep then, and say nothing of the other horses.</summary>
    internal static bool IsHurried(Reins reins, Vector3 speeds)
    {
        var factor = speeds.X / reins.Walk;
        return factor > 0.05 && Math.Abs(factor - 1) > 0.02 && Math.Abs(speeds.Y / factor - reins.Canter) < 0.05 && Math.Abs(speeds.Z / factor - reins.Gallop) < 0.05;
    }

    private Vector3? Read(EntityId horse) =>
        World.ReadBytes(horse, Speeds) is { } bytes && bytes.Length >= _at + 12
            ? new Vector3(BitConverter.ToSingle(bytes, _at), BitConverter.ToSingle(bytes, _at + 4), BitConverter.ToSingle(bytes, _at + 8)) : null;

    private bool Looks()
    {
        if (_looked) return _at >= 0;
        if (!World.Available || !GameTypes.Available) return false;
        _looked = true;
        if (GameTypes.Find(Speeds)?.Field(Slots) is { Type: { Kind: GameTypeKind.StaticArray, Inner.Size: 4, ArrayLength: > WalkSlot + 2 } } field)
            _at = field.Offset + WalkSlot * 4;
        else Say("this game keeps a body's speeds elsewhere");
        if (GameTypes.Find(Flight)?.Field(Way) is { Type.Size: 12 } way) _way = way.Offset;
        else Say("a jump keeps the game's own speed");
        return _at >= 0;
    }

    /// <summary>The ride is over, or the ground is there again: the body has its own three speeds back.</summary>
    internal void Free(EntityId horse)
    {
        if (_own.Remove(horse, out var own) && _at >= 0 && World.Available) World.WriteRaw(horse, Speeds, _at, own);
    }

    /// <summary>The body is gone: there is nothing to give back.</summary>
    internal void Forget(EntityId horse) => _own.Remove(horse);

    private void Say(string? why)
    {
        if (_said.Count < Most && _said.Add(why ?? "")) log.Info($"A horse answers more coarsely here: {why}");
    }
}
