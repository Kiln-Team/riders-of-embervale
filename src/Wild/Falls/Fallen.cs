// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Somebody on foot whom an animal has thrown on their back (<see cref="KnockDown"/>): they lie, get up, and are free as soon as their feet carry them. It goes on whatever becomes of the animal.</summary>
internal sealed class Fallen : IDisposable
{
    private readonly IWildHost _host;
    private readonly ISaddleHost _saddle;
    private readonly EntityId _player;
    private readonly RiderClips _clips;
    private readonly KnockDown _how;
    private IDisposable? _pose, _walk, _dodge;
    private double _t;
    private bool _stopped, _rises;

    private Fallen(IWildHost host, ISaddleHost saddle, EntityId player, RiderClips clips, KnockDown how, double ago, IDisposable pose)
    {
        (_host, _saddle, _player, _clips, _how, _t, _pose) = (host, saddle, player, clips, how, ago, pose);
        try
        {
            Stops();
            _dodge = saddle.HoldDodge(player);
        }
        catch
        {
            // No entry in the herd's list yet. Nobody else can return their keys.
            Dispose();
            throw;
        }
    }

    /// <param name="ago">Seconds since the blow: the animal's clip is that far in, and theirs has to be as well.</param>
    /// <returns>Null: the pose can't be shown here, and nothing has happened to them.</returns>
    internal static Fallen? Begin(IWildHost host, ISaddleHost saddle, EntityId player, RiderClips clips, KnockDown how, double ago) =>
        host.Poses(player, clips.Full(how.Down), -ago) is { } pose ? new(host, saddle, player, clips, how, ago, pose) : null;

    /// <param name="there">They are alive, in the game and on foot.</param>
    /// <returns>False: it is over, and this has to be disposed of.</returns>
    internal bool Step(double seconds, bool there)
    {
        if (!there) return false;
        _t += seconds;
        Stops();
        var up = _t - _how.UpAfter;
        if (up < 0) return true;
        if (!_rises)
        {
            _rises = true;
            // The next pose first, then the old one goes, in the same step: they never stand in between.
            if (_host.Poses(_player, _clips.Full(_how.Up), -up) is not { } next) return false;
            var previous = _pose;
            _pose = next;
            previous?.Dispose();
        }
        if (up < _how.WalksAfter) return true;
        Frees();
        return up < _how.UpFor && !_saddle.Walks(_player);
    }

    private void Stops()
    {
        if (_stopped || _t < _how.StopsAfter) return;
        _stopped = true;
        _walk = _saddle.HoldWalk(_player);
    }

    /// <summary>Each by itself: whatever goes wrong with one of them, they get the others back.</summary>
    private void Frees()
    {
        var (walk, dodge) = (_walk, _dodge);
        (_walk, _dodge) = (null, null);
        if (walk is not null) SaddleCoordinator.Quietly(walk.Dispose);
        if (dodge is not null) SaddleCoordinator.Quietly(dodge.Dispose);
    }

    public void Dispose()
    {
        Frees();
        var pose = _pose;
        _pose = null;
        if (pose is not null) SaddleCoordinator.Quietly(pose.Dispose);
    }
}
