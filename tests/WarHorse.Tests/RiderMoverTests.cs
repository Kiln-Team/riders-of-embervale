// SPDX-License-Identifier: MIT
using System.Reflection;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a refused move of a rider means, and the two internals of Kiln it goes through.</summary>
public sealed class RiderMoverTests
{
    [Theory]
    // This ride is over, or its last move is still on its way: the seat says so itself, and the next rider climbs as ever.
    [InlineData(AttachmentReason.Busy), InlineData(AttachmentReason.Stale), InlineData(AttachmentReason.ChildDied), InlineData(AttachmentReason.ParentDied)]
    [InlineData(AttachmentReason.ChildGone), InlineData(AttachmentReason.ParentGone), InlineData(AttachmentReason.Disconnected), InlineData(AttachmentReason.WorldEnded)]
    [InlineData(AttachmentReason.WorldMismatch), InlineData(AttachmentReason.OwnerUnloaded), InlineData(AttachmentReason.Forced), InlineData(AttachmentReason.Voluntary)]
    [InlineData(AttachmentReason.Replaced), InlineData(AttachmentReason.GuardUnavailable), InlineData(AttachmentReason.PointUnavailable)]
    public void ARideThatEndsInTheMiddleIsNobodyElsesTrouble(AttachmentReason reason) => Assert.Equal((MoveAnswer.Busy, false), RiderMover.Means(reason));

    [Theory]
    [InlineData(AttachmentReason.Vetoed), InlineData(AttachmentReason.EngineConflict), InlineData(AttachmentReason.Invalid), InlineData(AttachmentReason.Cycle)]
    public void AMoveSomebodyRefusesIsThatRidersOnly(AttachmentReason reason) => Assert.Equal((MoveAnswer.Never, false), RiderMover.Means(reason));

    [Theory]
    [InlineData(AttachmentReason.NotOwner), InlineData(AttachmentReason.CapabilityLost)]
    public void AServerThatCannotMoveRidersIsNotAskedAgain(AttachmentReason reason) => Assert.Equal((MoveAnswer.Never, true), RiderMover.Means(reason));

    /// <summary>Red with a newer Kiln: then nobody climbs any more (they sit up at once, and the log says why), and RiderMover has to change.</summary>
    [Fact]
    public void KilnStillHasTheTwoInternalsAMoveGoesThrough()
    {
        const BindingFlags inside = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Assert.NotNull(typeof(AttachmentHandle).GetConstructor(inside, [typeof(ulong), typeof(ulong)]));
        Assert.Equal(typeof(ulong), typeof(ModContext).GetMethod("get_Owner", inside, [])?.ReturnType);
    }
}
