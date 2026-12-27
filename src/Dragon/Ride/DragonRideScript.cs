// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One thing she does to get rid of her rider.</summary>
internal enum RideFigure : byte
{
    None, RollLeft, RollRight, Stop, Surge, Climb, Dive,
    /// <summary>Steeply up, and still for a moment at the top: only in a break, where nothing is asked.</summary>
    Rise,
}

/// <summary>From when a prompt's seconds count.</summary>
internal enum RideMoment
{
    Begins,
    /// <summary>The sign is over: the movement itself begins.</summary>
    Acts,
    PullsOut, ClimbsAgain,
}

/// <summary>A key that is asked for so many seconds after a moment.</summary>
internal readonly record struct RideAsk(RideKey Key, RideMoment From, double After);

/// <summary>Which figure comes when: all of it from a seed, so the same one gives the same ride. It has no end, for nobody knows how many a rider needs.</summary>
internal sealed class DragonRideScript(ulong seed)
{
    private static readonly IReadOnlyDictionary<RideFigure, IReadOnlyList<RideAsk>> s_asks = new Dictionary<RideFigure, IReadOnlyList<RideAsk>>
    {
        [RideFigure.None] = [],
        [RideFigure.Rise] = [],
        [RideFigure.RollLeft] = [new(RideKey.RollLeft, RideMoment.Acts, 0)],
        [RideFigure.RollRight] = [new(RideKey.RollRight, RideMoment.Acts, 0)],
        [RideFigure.Stop] = [new(RideKey.Rein, RideMoment.Acts, 0)],
        [RideFigure.Surge] = [new(RideKey.Spur, RideMoment.Acts, 0)],
        [RideFigure.Climb] = [new(RideKey.Beat, RideMoment.Acts, 0)],
        [RideFigure.Dive] =
        [
            new(RideKey.Hold, RideMoment.Begins, DragonRideNumbers.HoldAfter),
            new(RideKey.Rein, RideMoment.PullsOut, DragonRideNumbers.PullAfter),
            new(RideKey.Beat, RideMoment.ClimbsAgain, DragonRideNumbers.BeatAfter),
        ],
    };

    private readonly List<RideFigure> _row = [];
    private WildDice _dice = new(seed);

    internal static IReadOnlyList<RideAsk> Asks(RideFigure figure) => s_asks[figure];

    internal RideFigure this[int which]
    {
        get
        {
            while (_row.Count <= which) Deal();
            return _row[which];
        }
    }

    /// <summary>What comes at this place after what was there last. When the two are alike, one that comes later changes places with it: a break puts something between that isn't in the row.</summary>
    /// <param name="dives">False: a dive has to wait too.</param>
    internal RideFigure Next(int which, RideFigure last, bool dives = true)
    {
        for (var later = which + 1; !May(this[which]) && later < which + 5; later++)
            if (May(this[later])) (_row[which], _row[later]) = (_row[later], _row[which]);
        return this[which];

        bool May(RideFigure figure) => !Alike(figure, last) && (dives || figure != RideFigure.Dive);
    }

    internal static bool Alike(RideFigure one, RideFigure other) => one == other || one is RideFigure.Climb or RideFigure.Rise && other is RideFigure.Climb or RideFigure.Rise;

    /// <summary>One of each, in any order. The first one of all is easy, and none comes twice in a row.</summary>
    private void Deal()
    {
        List<RideFigure> hand = [_dice.Share() < 0.5 ? RideFigure.RollLeft : RideFigure.RollRight, RideFigure.Stop, RideFigure.Surge, RideFigure.Climb, RideFigure.Dive];
        while (hand.Count > 0)
        {
            var may = hand.FindAll(f => _row.Count == 0 ? f is RideFigure.RollLeft or RideFigure.RollRight or RideFigure.Surge : f != _row[^1]);
            var next = may[_dice.Whole(0, may.Count - 1)];
            hand.Remove(next);
            _row.Add(next);
        }
    }
}
