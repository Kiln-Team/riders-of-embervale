// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal readonly record struct SaddleTick(ulong Step, double DeltaSeconds)
{
    /// <summary>Seconds of a step for which the game moves a body at most, however long the step was: below 20 steps a second everything gets less far.</summary>
    internal const double MovesFor = 0.05;

    internal static SaddleTick From(in TickInfo tick) => new(tick.Step, tick.ClockDeltaTime.TotalSeconds);

    /// <summary>So many seconds of a step this long a body really moved. Whoever takes the whole step for it sees one that goes as told and thinks something holds it.</summary>
    internal static double Moved(double seconds) => Math.Min(seconds, MovesFor);
}

/// <summary>Where the rider sits, who may, how they get down, and what a refusal is called in words.</summary>
internal static class SaddlePolicy
{
    internal const string ModId = HorseKinds.ModId;
    internal const byte BoardingRangeMetres = 4;
    // A one-step interaction of the game (Interaction_Mine_CancleMiningInteraction) without the standing reach of the default one, which
    // would hold the rider beside the horse for 1.67 s.
    internal const uint QuickInteractSequence = 0x3371D901u;
    /// <summary>A crouch held from before the ride must not end it.</summary>
    internal const ulong DismountGraceSteps = 30;

    /// <summary>The first animal's seat, for what doesn't know yet on which one somebody sits.</summary>
    internal static AttachmentOffset SaddleOffset => Mounts.Default.Times.Seat;

    /// <summary>The same view with its middle straight over the horse's feet, not along its back's up: on a slope the body tilts, and the view
    /// would go to and fro with it. On level ground there is no difference.</summary>
    internal static CameraProfile Steady(CameraProfile view) =>
        view with { OffsetLocal = view.OffsetLocal with { Y = 0 }, OffsetWorldY = view.OffsetWorldY + view.OffsetLocal.Y };

    /// <summary>The same view again, from the middle of the animal instead of from its feet. In the air it leans and rolls about its middle, and its feet go round:
    /// a view that hangs on them would swing with them. While it stands level there is no difference.</summary>
    /// <param name="middle">How high over its feet the animal's middle is (<see cref="AirLooks.Pivot"/>); 0 for one that doesn't fly.</param>
    internal static CameraProfile InFlight(CameraProfile steady, float scale, float middle) =>
        steady with { OffsetLocal = steady.OffsetLocal with { Y = middle * scale }, OffsetWorldY = steady.OffsetWorldY - middle * scale };

    /// <summary>The view of one that crawls, on level ground too. Its middle is over the back along the animal's own up: on a face it stands off the rock with it.</summary>
    internal static CameraProfile OverRock(CameraProfile view, CrawlSight how, float scale)
    {
        view = view with { Distance = how.Distance, OffsetLocal = new(0, how.OffRock * scale, -how.Behind * scale), OffsetWorldY = how.High * scale };
        return view.Collision == CameraCollisionPolicy.None ? view
            : view with { Closer = new CameraCloser { BallMetres = how.Closer.Ball, LeastMetres = how.Closer.Least, In = TimeSpan.FromMilliseconds(Math.Round(1000 * how.Closer.In)) } };
    }

    /// <param name="body">The horse.</param>
    /// <param name="from">Where the rider is at first: where they stand, or in the saddle.</param>
    /// <param name="reach">From how far they get on (<see cref="MountTimes.Reach"/>).</param>
    internal static RideSeat CreateSeat(AttachmentEntity body, AttachmentOffset from, double reach = Prompts.Reach) =>
        new(body, from, Prompts.RangeFor(reach), InheritScale: true);

    internal static float ResolveBodyScale(EntityTransform? transform)
    {
        if (transform is not { Scale: var scale }) return 1f;
        var max = MathF.Max(scale.X, MathF.Max(scale.Y, scale.Z));
        return float.IsFinite(max) && max is > 0.05f and <= 20f ? max : 1f;
    }

    /// <summary>Why this character may not sit up, or null when they may.</summary>
    internal static StableReply? Refuse(CharacterKey? rider, CharacterKey owner, bool friendsMayRide, bool fallen)
    {
        if (rider is not { IsNone: false } who || owner.Id == Guid.Empty) return StableReply.No("ride/not-now");
        if (who != owner && !friendsMayRide) return StableReply.No("ride/not-yours");
        return fallen ? StableReply.No("ride/fallen") : null;
    }

    /// <summary>A fresh press of crouch, each press once. One from before the ride or its first half second never counts, however long the
    /// sample stays readable.</summary>
    internal static bool PressedCrouch(ulong step, ulong activeStep, ref ulong lastSample, in PlayerInputSample sample)
    {
        if (sample.Status != PlayerInputStatus.Fresh || sample.SampleStep <= lastSample || sample.SampleStep > step) return false;
        lastSample = sample.SampleStep;
        var from = activeStep + DismountGraceSteps;
        return step >= from && sample.SampleStep >= from &&
            (sample.Fields & PlayerInputFields.Sneak) != 0 && (sample.Pressed & PlayerInputButtons.Sneak) != 0;
    }

    /// <summary>Why nobody could sit up.</summary>
    internal static StableReply Refused(RideReason reason) => StableReply.No(reason switch
    {
        RideReason.SeatBusy => "ride/taken",
        RideReason.RiderBusy => "ride/other-ride",
        RideReason.Stale => "ride/unconfirmed",
        RideReason.AuthorityLost => "ride/no-control",
        RideReason.OutOfRange => "ride/closer",
        RideReason.Ineligible => "ride/needs-mod",
        RideReason.ProtectionUnavailable or RideReason.Unavailable => "ride/off",
        _ => "ride/not-now",
    });

    /// <summary>For the log: the player reads one line for many reasons, and neither they nor Kiln's log say which it was.</summary>
    internal static string NoSeat(EntityId player, EntityId body, string why) => FormattableString.Invariant($"Player {player} can't get on {body}: {why}.");

    /// <summary>What a rider reads when a ride ends without their asking; null when they know, or are gone.</summary>
    internal static StableReply? Ended(RideReason reason) => reason switch
    {
        RideReason.None or RideReason.Voluntary or RideReason.Disconnected or RideReason.OwnerUnloaded or RideReason.Stale => null,
        RideReason.Forced => StableReply.No("ride/ended-for-you"),
        RideReason.TimedOut => StableReply.No("ride/not-now"),
        _ => StableReply.No("ride/slipped"),
    };
}
