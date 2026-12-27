// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// Keeps a dragon that is on her feet where her clip has her, by velocities. Kiln carries an order out in the step after the one it is given in (docs/kiln/services/creature-control.md), so the place that is read still lacks the
/// last one. Whoever asks for all that is missing in one step asks for it twice, and she swings to and fro about her place for ever, six steps a round.
/// So her clip's own way goes out as it is, what is on its way already counts as done, and of what is missing then only a share goes with it in each step.
/// </summary>
internal sealed class DragonHold
{
    /// <summary>What is missing is made up for at this rate a second, and by no more than this share in one step: that comes to rest even if a place is two steps old, or not old at all.</summary>
    internal const float Pulls = 6, PullsMost = 0.25f;
    /// <summary>Metres that nobody sees: for less she doesn't move.</summary>
    internal const float Near = 0.01f;
    /// <summary>For so many seconds she is asked down, and if she hasn't come a quarter of that way the ground holds her up. She stays there then, and isn't pressed into it.</summary>
    private const float Tries = 0.3f;
    /// <summary>With each metre she goes on, so much of that is forgotten: the ground is another one there.</summary>
    private const float Forgets = 0.2f;

    private Vector3? _was;
    /// <summary>Metres the ground holds her over her place; how high over it she was when she was last asked down, how far that was, and for how long.</summary>
    private float _lift, _from, _asked, _tried;

    /// <summary>She is in the air: the next place is a new one.</summary>
    internal void Ends() => (_was, _lift, _asked, _tried) = (null, 0, 0, 0);

    /// <summary>The point she turns about is another one, and her feet are where they were: she has got another size. That is no way of hers.</summary>
    internal void Moves(Vector3 by) => _was += by;

    /// <summary>The velocity for this step.</summary>
    /// <param name="place">Where the point she turns about belongs now.</param>
    /// <param name="at">Where it is, as read in this step.</param>
    /// <param name="sent">The order of the step before, which is carried out in this one.</param>
    /// <param name="most">Metres a second, at most.</param>
    internal Vector3 Step(Vector3 place, Vector3 at, Vector3 sent, float seconds, float most)
    {
        var was = _was ?? place;
        var way = place - was;
        var misses = was - at - sent * seconds;
        _lift = MathF.Max(0, _lift - Forgets * (way with { Y = 0 }).Length());
        // Lower than the ground has held her: it does so no more.
        if (at.Y - was.Y < _lift) _lift = MathF.Max(0, at.Y - was.Y);
        misses.Y += _lift;
        var far = misses.Length();
        var pull = far <= Near ? Vector3.Zero : misses * ((1 - Near / far) * MathF.Min(Pulls, PullsMost / seconds));
        IsHeld(at.Y - was.Y, -pull.Y * seconds, seconds);
        _was = place;
        var velocity = way / seconds + pull;
        return velocity.Length() > most ? Vector3.Normalize(velocity) * most : velocity;
    }

    /// <summary>Whether something is under her that lets her go no lower.</summary>
    private void IsHeld(float over, float down, float seconds)
    {
        if (down <= 0 || _tried == 0)
        {
            (_from, _asked, _tried) = (over, MathF.Max(0, down), down <= 0 ? 0 : seconds);
            return;
        }
        (_asked, _tried) = (_asked + down, _tried + seconds);
        if (_tried < Tries) return;
        if (over > 0 && _from - over < _asked / 4) _lift = over;
        _tried = 0;
    }
}
