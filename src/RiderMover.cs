// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>What became of a wish to move a rider's place on the horse.</summary>
internal enum MoveAnswer
{
    /// <summary>The rider is there.</summary>
    There,
    /// <summary>On its way.</summary>
    Sent,
    /// <summary>An earlier one is still on its way: ask again in the next step.</summary>
    Busy,
    /// <summary>Not this rider, or nobody on this server.</summary>
    Never,
}

/// <summary>
/// Moves a rider's place on the horse during a ride. Kiln's ride seat keeps its attachment to itself and has no call for this, so this file
/// goes round it: the relation's number comes from <see cref="Attachments.Watch"/>, and the handle for it is made with the constructor
/// Kiln keeps internal. It is our own relation (the seat attaches in the name of the mod that boards), and
/// <see cref="AttachmentHandle.Update"/> is the public call for it. When Kiln has RideSeats.Move, only this file goes.
/// </summary>
internal sealed class RiderMover(Mod mod, Logger log)
{
    private readonly Dictionary<EntityId, (EntityId Horse, AttachmentHandle Handle)> _riders = [];
    private IDisposable? _watch;
    private ulong _owner;
    private bool _broken;
    private readonly HashSet<AttachmentReason> _said = [];

    /// <summary>Whether riders can be moved here. False for good once it has failed: they get straight into the saddle then.</summary>
    internal bool Ready
    {
        get
        {
            if (_broken) return false;
            if (_watch is not null) return true;
            try
            {
                _owner = OwnerOf(mod.Context);
                if (Handle(_owner, 1).Id != 1) return Broken("the handle doesn't hold its number");
                _watch = Attachments.Watch(See);
                return true;
            }
            // What .NET says when Kiln's internals are others than they were is not one kind of exception.
            catch (Exception e) when (e is not OutOfMemoryException) { return Broken(e.Message); }
        }
    }

    internal MoveAnswer Move(EntityId rider, EntityId horse, AttachmentOffset to)
    {
        if (_broken) return MoveAnswer.Never;
        if (!_riders.TryGetValue(rider, out var seat) || seat.Horse != horse) return MoveAnswer.Busy;
        var now = seat.Handle.Current;
        if (now.Status == AttachmentStatus.Active && now.Relation.Offset == to) return MoveAnswer.There;
        var answer = seat.Handle.Update(to);
        if (answer.Status != AttachmentStatus.Refused) return MoveAnswer.Sent;
        var (means, forAll) = Means(answer.Reason);
        if (forAll) Broken(answer.Reason.ToString());
        else if (means == MoveAnswer.Never && _said.Add(answer.Reason)) log.Info($"The rider on War Horse {horse} could not be moved: {answer.Reason}");
        return means;
    }

    /// <summary>What a refusal means for this rider, and whether it holds for every other one too.</summary>
    internal static (MoveAnswer Answer, bool ForEverybody) Means(AttachmentReason refusal) => refusal switch
    {
        AttachmentReason.NotOwner or AttachmentReason.CapabilityLost => (MoveAnswer.Never, true),
        AttachmentReason.Vetoed or AttachmentReason.EngineConflict or AttachmentReason.Invalid or AttachmentReason.Cycle => (MoveAnswer.Never, false),
        // This ride is ending, or its last move is still on its way: the seat itself says which.
        _ => (MoveAnswer.Busy, false),
    };

    /// <summary>Riders get straight into the saddle from now on.</summary>
    internal bool Broken(string why)
    {
        if (!_broken) log.Warn($"A rider can't be moved on the horse here ({why}): players get straight into the saddle, without the climb.");
        _broken = true;
        return false;
    }

    // Only looks: true lets every change go on.
    private bool See(AttachmentNotice notice)
    {
        var (parent, child) = (notice.Snapshot.Relation.Parent.Id, notice.Snapshot.Relation.Child.Id);
        if (notice.Phase == AttachmentPhase.Attached && child.IsPlayer) _riders[child] = (parent, Handle(_owner, notice.Snapshot.Id));
        else if (notice.Phase == AttachmentPhase.FinalEnd && _riders.TryGetValue(child, out var seat) && seat.Handle.Id == notice.Snapshot.Id) _riders.Remove(child);
        return true;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern AttachmentHandle Handle(ulong owner, ulong id);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Owner")]
    private static extern ulong OwnerOf(ModContext context);
}
