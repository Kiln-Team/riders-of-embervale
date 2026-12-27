// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How the rider of a tamed dragon sits while she flies. Each short answer of hers to a key has one of theirs, made for it second for second (out/dragon/FLY.md, "The rider in free flight"): it begins
/// with hers, plays once, and its last picture stays until they are back in the seat. In a hard turn they lean into it, and with a weapon up they stay as they are.
/// </summary>
internal sealed class OwnSeat
{
    /// <summary>Degrees of her wings from which on they lean with her, and below which they sit up again.</summary>
    internal const double LeansFrom = 40, LeansUntil = 30;
    /// <summary>Her speed from which on the wind makes them crouch, and below which they sit up again, in m/s: between her work and her boost, where their view begins to tremble.</summary>
    internal const double CrouchesFrom = 48, CrouchesUntil = 42;
    /// <summary>And close over the ground (<see cref="OwnMoments.Low"/>), at any speed at which that counts.</summary>
    internal const double DucksFrom = 0.6, DucksUntil = 0.3;

    /// <summary>Hers are asked for again before theirs is over; then it begins again, too.</summary>
    internal static double Lasts(RidePose pose) => pose switch
    {
        RidePose.Goes => 1.65,
        RidePose.GoesOverLeft or RidePose.GoesOverRight => 1.6,
        RidePose.Brakes => 2,
        RidePose.Pulls => 1.8,
        RidePose.Lifts => 2.2,
        RidePose.Bumps => 1.1,
        _ => 0,
    };

    private static RidePose? Of(OwnLook? look) => look switch
    {
        OwnLook.Surge or OwnLook.Tip => RidePose.Goes,
        OwnLook.RollLeft => RidePose.GoesOverLeft,
        OwnLook.RollRight => RidePose.GoesOverRight,
        OwnLook.Brake => RidePose.Brakes,
        OwnLook.Unfold or OwnLook.Burst => RidePose.Pulls,
        OwnLook.Flap => RidePose.Lifts,
        OwnLook.Bump => RidePose.Bumps,
        _ => null,
    };

    private (RidePose Pose, bool Again) _shows = (RidePose.Sits, false);
    /// <summary>One that begins in a moment.</summary>
    private (RidePose Pose, double In)? _due;
    /// <summary>Seconds of the one that plays; 0: none does.</summary>
    private double _left;
    private int _leans;
    private bool _crouches;

    /// <summary>She is on the ground, or nobody flies her.</summary>
    internal void Forget() => (_shows, _due, _left, _leans, _crouches) = ((RidePose.Sits, false), null, 0, 0, false);

    /// <summary>One step, right after hers (<see cref="OwnLooks.Step"/>).</summary>
    /// <param name="began">She shows something else since this step.</param>
    /// <param name="bank">Degrees, her right wing down.</param>
    /// <param name="armed">They aim, shoot or strike: the game shows that itself, and another pose would end it.</param>
    /// <param name="low">0 to 1: fast and close over the ground.</param>
    /// <returns>Again: the same one as before, from its beginning.</returns>
    internal (RidePose Pose, bool Again) Step(double seconds, OwnLooks looks, OwnWay way, bool began, double bank, bool armed, double low = 0)
    {
        _left = Math.Max(0, _left - seconds);
        if (_due is { } waits) _due = waits with { In = waits.In - seconds };
        if (way.Struck > 0 && way.Rolls == 0 && !way.Dives) _due = (RidePose.Bumps, 0);
        else if (began && Of(looks.Look) is { } answer) _due = (answer, looks.Later);
        // Her wings shut: they lie down on her neck with that, whatever they were doing.
        else if (way.Dives) (_due, _left) = (null, 0);
        if (armed)
        {
            (_due, _left) = (null, 0);
            return _shows;
        }
        if (_due is { } due)
        {
            // Until then they stay as they are: she is still in the beat before it.
            if (due.In > seconds / 2) return _shows;
            (_due, _left) = (null, Lasts(due.Pose));
            return _shows = (due.Pose, _shows.Pose == due.Pose && !_shows.Again);
        }
        _crouches = way.Speed >= (_crouches ? CrouchesUntil : CrouchesFrom) || low >= (_crouches ? DucksUntil : DucksFrom);
        // Nobody sits up before she is the right way up again.
        if (_left > seconds / 2 || way.Rolls != 0 && _shows.Pose is RidePose.GoesOverLeft or RidePose.GoesOverRight) return _shows;
        return _shows = (Calm(looks, way, bank), false);
    }

    /// <summary>What they do when no key asked for anything. The poses for a wild one's roll and surge are as long as those.</summary>
    private RidePose Calm(OwnLooks looks, OwnWay way, double bank)
    {
        if (way.Rolls != 0) return looks.Look is OwnLook.RollLeft or OwnLook.RollRight ? RidePose.Low : way.Rolls > 0 ? RidePose.LeansRight : RidePose.LeansLeft;
        if (looks.Clip.Name == "surge") return RidePose.Surges;
        if (way.Dives || looks.Clip == DragonClips.PullOut) return RidePose.Low;
        _leans = looks.Look is OwnLook.WhipRight || bank >= LeansFrom ? 1 : looks.Look is OwnLook.WhipLeft || bank <= -LeansFrom ? -1 : _leans * bank > LeansUntil ? _leans : 0;
        if (_leans != 0) return _leans > 0 ? RidePose.LeansInRight : RidePose.LeansInLeft;
        return looks.Look is OwnLook.Surge or OwnLook.Tip || way.Boosts || _crouches || way.Works && way.Path > OwnNumbers.ClimbsAt ? RidePose.Low : RidePose.Sits;
    }
}
