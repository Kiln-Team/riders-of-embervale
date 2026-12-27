// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How a hunter finishes her where she lies: at once, or in a scene of some seconds (<see cref="FinishScene"/>). In it nothing else can be done with her and nothing hurts her; her time as she lies there stands still.</summary>
internal sealed partial class HuntMind
{
    private FinishScene? _finish;
    /// <summary>How long she had lain there as it began.</summary>
    private double _lay;

    /// <summary>Whether this player can finish her now.</summary>
    internal bool MaySlay(EntityId player) => MayBeClimbed && _hunters.TryGetValue(player, out var who) && who.Now.Up;

    /// <summary>Somebody finishes her. What she leaves is for all who hurt her, and for them.</summary>
    /// <param name="scene">In this one; null: at once.</param>
    /// <returns>False: she doesn't lie there any more, or somebody else has just begun it.</returns>
    internal bool Slay(EntityId player, FinishScene? scene = null)
    {
        if (!MaySlay(player)) return false;
        if (scene is null) Dies(player, HuntClips.Killed);
        else
        {
            (_finish, _lay) = (scene, _in);
            Go(HuntStage.Finishes);
        }
        return true;
    }

    private void Dies(EntityId by, DragonDeath how)
    {
        _hurt.TryAdd(by, 0);
        if (_steed.Dies([.. _hurt.Keys], how))
        {
            Finish(HuntEnd.Killed);
            return;
        }
        _host.Tell(HuntNews.CantBeKilled, by);
        if (Stage == HuntStage.Finishes) LiesAgain();
    }

    /// <summary>One step of it. The scene has had its own already.</summary>
    private void Finishes()
    {
        if (_finish is not { } scene) return;
        switch (scene.Says)
        {
            case FinishSays.Struck: Dies(scene.Who, HuntClips.SlainAt(scene.At ?? 0)); break;
            case FinishSays.AtOnce: Dies(scene.Who, HuntClips.Killed); break;
            case FinishSays.Lost: LiesAgain(); break;
        }
    }

    /// <summary>It came to nothing. Whoever is there has the time that was left, and never less than it takes to get to her.</summary>
    private void LiesAgain()
    {
        _finish = null;
        Go(HuntStage.Dazed);
        _in = Math.Max(HuntNumbers.Once(HuntClips.DazedIn), Math.Min(_lay, DazedFor - HuntNumbers.Once(HuntClips.DazedOut) - FinishTimes.LiesAgain));
    }

    /// <summary>With a clip for it she looks at whoever comes; without one she lies there until the blow.</summary>
    private DragonClip FinishLooks => _finish is { At: not null } && HuntClips.Slain is { } clip ? clip : HuntClips.Dazed;
}
