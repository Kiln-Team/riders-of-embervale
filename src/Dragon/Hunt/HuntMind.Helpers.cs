// SPDX-License-Identifier: MIT
// Somebody is down, and somebody else bends over them: she sees that. One short roar and a step towards them, one breath of time, and then the blow is for whoever still kneels there. Whoever lies there she leaves alone.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The numbers of what she does about whoever helps somebody up. Metres, seconds, degrees.</summary>
internal static class HuntHelpers
{
    /// <summary>So long somebody has been at it before she sees it; so near to her; and not again for so long.</summary>
    internal const double Sees = 0.3, Rests = 20;
    internal const float Within = 30;
    /// <summary>She turns to them until they are so near to straight before her, for so long at most.</summary>
    internal const float Before = 30;
    internal const double TurnsFor = 2.5;
    /// <summary>After her roar they have so long to let go and run, and so long after that the blow is still for them.</summary>
    internal const double Breath = 0.6, Waits = 2;
    /// <summary>Whoever stands up again has hardly any health left: for so long nothing of hers hurts them, not even burning ground.</summary>
    internal const double Up = 2.5;
}

internal sealed partial class HuntMind
{
    /// <summary>From when on she looks for somebody who helps, and for how long she has turned to one.</summary>
    private double _helpFrom, _helpTurns;
    /// <summary>At whom she has roared, and until when the next blow is theirs.</summary>
    private EntityId _warned;
    private double _warnedTill;

    /// <summary>At whom she has roared because they help somebody up.</summary>
    internal EntityId Warned => _warned;

    /// <param name="rested">She could strike now.</param>
    /// <returns>Whether that is what she is at.</returns>
    private bool SeesToHelper(bool rested)
    {
        if (Stage != HuntStage.Loose || _clock < _still || _move is HuntMove.WheelsLeft or HuntMove.WheelsRight) return false;
        if (!_warned.IsNone)
        {
            if (_hunters.GetValueOrDefault(_warned) is not { Helps: > 0 } still || !May(still.Now) || _clock > _warnedTill)
            {
                // They have let go: that is what she wanted.
                _warned = EntityId.None;
                return false;
            }
            if (!rested) return true;
            _warned = EntityId.None;
            if (Anything(still) is not (var blow and not HuntBlow.None)) return false;
            Begins(blow, still.Now.Entity);
            return true;
        }
        if (_clock < _helpFrom || _ready < HuntNumbers.RestAnswer
            || _hunters.Values.Where(h => h.Helps >= HuntHelpers.Sees && May(h.Now) && !Lies(h.Now.Entity) && DragonPrey.Flat(Local(h.Now.At)) <= HuntHelpers.Within).MinBy(h => DragonPrey.Flat(Local(h.Now.At))) is not { } helper) return false;
        var side = HuntStroke.Side(Local(helper.Now.At));
        if (Math.Abs(side) > HuntHelpers.Before)
        {
            if ((_helpTurns += _passes) > HuntHelpers.TurnsFor)
            {
                (_helpFrom, _helpTurns) = (_clock + HuntHelpers.Rests / 4, 0);
                return false;
            }
            Halts();
            if (_wheeled || Math.Abs(side) <= HuntNumbers.WheelsFor) (_turns, _way!.Wanted) = (true, _way.Yaw + side);
            else Moves(side < 0 ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
            return true;
        }
        Halts();
        var steps = Leads(1.5f);
        (_roarsFor, _roarsAt, _roarsTo) = steps ? (0, HuntClips.RoarsHardAt, HuntClips.RoarHardEnds) : (0, HuntClips.Roars, HuntClips.RoarEnds);
        Reels(steps ? HuntClips.RoarsHard : HuntClips.RoarsThere, _roarsTo);
        if (steps) _way!.Goes(HuntClips.RoarHardWay);
        (_warned, _warnedTill, _helpFrom, _helpTurns, _rest) = (helper.Now.Entity, _clock + _roarsTo + HuntHelpers.Breath + HuntHelpers.Waits, _clock + HuntHelpers.Rests, 0, HuntHelpers.Breath);
        _host.Say($"she roars at {helper.Now.Entity}, who helps {helper.Now.Helps} up");
        return true;
    }

    /// <summary>Who helps whom, and who has just stood up again.</summary>
    private void Helps(Hunter hunter, in DragonVisitor now, double seconds)
    {
        hunter.Helps = now.Helps.IsNone ? 0 : hunter.Helps + seconds;
        if (now.Up && !hunter.Now.Up) (hunter.SparedTill, _stands[now.Entity]) = (_clock + HuntHelpers.Up, _clock + HuntHelpers.Up);
    }
}
