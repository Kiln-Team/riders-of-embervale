// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// Somebody who stands at a harpoon thrower, on the server: they are fastened to it and go round with it as they turn it, their hands are empty, and their body has the crank or the two grips in them. Whoever can't be fastened
/// stands where they are and shoots all the same. However it ends, all of it comes off them.
/// </summary>
internal sealed class LiveHarpooner
{
    /// <summary>Seconds from one change of their place to the next: their own screen, and everybody else's, puts them there in every picture (<see cref="ChainPicture.Stands(double)"/>). And how long they are fastened again.</summary>
    private const double MovesEvery = 0.1, TriesFor = 2;
    /// <summary>Degrees they have to have turned, metres the ground has to be another, and degrees of the thrower's tilt that their hands go along with.</summary>
    private const float Turns = 0.7f, Rises = 0.02f, Tilts = 0.5f;
    /// <summary>On a slope their feet stand so much higher or lower than the thrower at the most.</summary>
    internal const float Slope = 0.6f;

    private readonly LiveSaddlePresentationHost _poses;
    private readonly Action<string, string> _once;
    private readonly IDisposable? _hold;
    private AttachmentHandle? _fastened;
    private IPoseHandle? _pose;
    private HarpoonerDoes? _shown;
    /// <summary>The number of the last bolt, and seconds since it left.</summary>
    private int? _shot;
    private double _shotFor = double.PositiveInfinity;
    private (float Turn, float High) _stands = (float.NaN, 0);
    private float _tilt = float.NaN;
    private double _moved, _tries;
    private bool _over, _bare;

    internal LiveHarpooner(EntityId player, LiveSaddlePresentationHost poses, Action<string, string> once)
    {
        (Player, _poses, _once) = (player, poses, once);
        _hold = Holds(player);
        Release(() => Bares(true));
    }

    internal EntityId Player { get; }
    /// <summary>They have let go, and nothing holds them any more.</summary>
    internal bool Rests => _over && !_bare && _fastened is null;

    /// <summary>In every step, also after they let go, until it <see cref="Rests"/>.</summary>
    /// <param name="top">The thrower as a creature.</param>
    /// <param name="aims">How it is turned, in degrees round the upright from the way it stands, and up.</param>
    /// <param name="high">How high the ground is where they stand, from the thrower's foot, by how it is turned.</param>
    internal void Step(double seconds, HuntThrower thrower, EntityRef top, (float Turn, float Tilt) aims, Func<float, float> high)
    {
        if (_over)
        {
            LetsGo();
            return;
        }
        if ((_moved += seconds) >= MovesEvery) Release(() => Stands(top, aims.Turn, high(aims.Turn)));
        if (_shot is { } last && last != thrower.Shot) _shotFor = thrower.Does == ThrowerDoes.Shoots ? thrower.In : 0;
        else _shotFor += seconds;
        _shot = thrower.Shot;
        var (does, since) = HarpoonPoses.At(thrower, _shotFor);
        // Those two lie in one state, and that can't follow itself: for one step their hands are on the grips.
        if (does != HarpoonerDoes.Aims && _shown is { } shown && shown != HarpoonerDoes.Aims && shown != does) does = HarpoonerDoes.Aims;
        Release(() => Shows(does, since, aims.Tilt));
    }

    private void Stands(EntityRef top, float turn, float high)
    {
        AttachmentOffset Off() => ChainPicture.Stands(turn) is var (at, turned) ? new(at with { Y = high }, turned) : default;
        switch (_fastened?.Current.Status)
        {
            case AttachmentStatus.Active:
                _tries = 0;
                if (Math.Abs(ChainPicture.Round(turn - _stands.Turn)) < Turns && Math.Abs(high - _stands.High) < Rises) return;
                // Refused while the last one is on its way: once more in the next step.
                if (_fastened.Update(Off()).Status != AttachmentStatus.Refused) (_stands, _moved) = ((turn, high), 0);
                return;
            case AttachmentStatus.Pending or AttachmentStatus.Ending:
                return;
        }
        if (_tries > TriesFor || !Capabilities.Is("attachments.player") || !top.HasSerial) return;
        _tries += Math.Max(_moved, MovesEvery);
        _moved = 0;
        if (Attachments.Capture(top) is not { } parent || Attachments.Capture(EntityRef.Of(Player)) is not { } child) return;
        var asked = Attachments.Attach(new AttachmentRelation(parent, child, AttachmentTarget.Root, Off(), InheritScale: true));
        if (asked.Handle is { } handle) (_fastened, _stands) = (handle, (turn, high));
        else if (_tries > TriesFor) _once("harpooner", $"Whoever stands at a harpoon isn't fastened to it here: {asked.Reason}");
    }

    /// <param name="since">Seconds since that began.</param>
    private void Shows(HarpoonerDoes does, double since, float tilt)
    {
        if (does != _shown)
        {
            // The new one first: between the two their body would fall back into standing there.
            var (last, name) = (_pose, HarpoonPoses.Of(does));
            var next = _poses.IsPoseLive(name) ? _poses.RequestPose(Player, name, -since).Lease : null;
            if (next is not null) _poses.SetPoseInput(next, HarpoonPoses.Which, HarpoonPoses.Number(does, _shown));
            (_shown, _pose, _tilt) = (does, next, float.NaN);
            if (last is not null) _poses.ReleasePose(last);
        }
        if (_pose is null || Math.Abs(tilt - _tilt) < Tilts) return;
        _poses.SetPoseInput(_pose, HarpoonPlay.Tilt, _tilt = tilt);
    }

    /// <summary>What they hold isn't seen meanwhile, on any screen; they keep it.</summary>
    private void Bares(bool hands)
    {
        if (_bare == hands || !Visuals.Available) return;
        if (hands) _bare = true;
        Visuals.Set(Player, hands ? [VisualOverride.Hide(VisualSlot.MainHand), VisualOverride.Hide(VisualSlot.Shield)] : [VisualOverride.Clear(VisualSlot.MainHand), VisualOverride.Clear(VisualSlot.Shield)]);
        _bare = hands;
    }

    private static IDisposable? Holds(EntityId player)
    {
        if (!Capabilities.Is("kiln.players") || Players.Find(player) is not { InGame: true } who) return null;
        try
        {
            const PlayerActions all = PlayerActions.Movement | PlayerActions.Glider;
            return (who.GetActionHoldAvailability(all).Available & all) is not 0 and var can ? who.HoldActions(can) : null;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or NotSupportedException) { return null; }
    }

    /// <summary>They let go of it, or are taken off it. <see cref="Step"/> goes on until it <see cref="Rests"/>.</summary>
    internal void Ends()
    {
        if (_over) return;
        _over = true;
        // Each by itself: whatever goes wrong with one of them, the others still come off.
        Release(LetsGo);
        Release(() => _hold?.Dispose());
        Release(() =>
        {
            if (_pose is { } pose) _poses.ReleasePose(pose);
            _pose = null;
        });
        Release(() => Bares(false));
    }

    private void LetsGo()
    {
        if (_bare) Release(() => Bares(false));
        if (_fastened is not { } fastened) return;
        try
        {
            if (fastened.Current.Status is AttachmentStatus.Ended or AttachmentStatus.Refused || fastened.End().Status is AttachmentStatus.Ended) _fastened = null;
        }
        // A handle that nobody knows any more holds nobody.
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { _fastened = null; }
    }

    private void Release(Action does)
    {
        try { does(); }
        catch (Exception e) when (e is not OutOfMemoryException) { _once("harpooner-does", $"Something about whoever stands at a harpoon went wrong: {e.Message}"); }
    }
}
