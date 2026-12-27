// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One of the numbers a turn is shown by: a spring that runs after what the rider asks for and what she does (models/dragon-flight.json, ride.numbers).</summary>
/// <param name="Middle">What it is as she flies straight on, and <paramref name="Sign"/> which way it goes in a turn to the right.</param>
/// <param name="Speed">Of the spring, in radians a second; and <paramref name="Damping"/>: below 1 it swings past once.</param>
/// <param name="Asked">So much of the lean her rider asks for, as it shows.</param>
/// <param name="Ahead">So much of what is still missing of it; <paramref name="Has"/>: of the lean she has, as it shows; <paramref name="Rolls"/>: of 100 degrees a second of rolling.</param>
/// <param name="Most">It never goes further from the middle.</param>
internal sealed record OwnLeanNumber(double Middle, double Sign, double Speed, double Damping, double Asked, double Ahead, double Has, double Rolls, double Most);

/// <summary>
/// How a turn runs through her: her head looks into it first, then wings and body lean, and her tail swings out late. Three numbers of her graph, worked out from the lean her rider asks for and the one
/// she has. The pose follows the hand on the mouse and not her weight, so she answers at once however heavy she flies. Only her head is heavy: it looks a little into the turn, and goes there as calmly as on the ground, whatever the clips under it do with her neck.
/// </summary>
internal sealed class OwnLean
{
    private const double Most = 1 / 120.0;
    /// <summary>Degrees up to which a lean shows by as much as there is of it: at the very first one the curve is as steep as a wall, and every tremble of a hand would be in it.</summary>
    private const double Straight = 3;

    private sealed class Spring(OwnLeanNumber number)
    {
        private double _at, _fast;

        internal void Step(double dt, double to)
        {
            var (w, z) = (number.Speed, number.Damping);
            _fast = (_fast + dt * w * w * (to - _at)) / (1 + 2 * dt * z * w + dt * dt * w * w);
            _at += dt * _fast;
        }

        internal void Is(double at) => (_at, _fast) = (at * number.Sign, 0);
        internal double Wants(double asked, double has, double rolls) =>
            number.Asked * Shape(asked) + number.Ahead * (asked - has) / DragonTables.RideBankAtTurn1 + number.Has * Shape(has) + number.Rolls * rolls / 100;

        /// <summary>From the middle. A screen is a moment late (<see cref="DragonPictures"/>): what it gets is where the spring will be by then.</summary>
        internal double Shown => number.Sign * Math.Clamp(_at + _fast * DragonPictures.Late, -number.Most, number.Most);
    }

    private readonly Spring _turn = new(DragonTables.RideTurn), _tail = new(DragonTables.RideTail);
    /// <summary>Degrees her head is beside straight on, to the right: all of it, what the clips do and what its own number adds.</summary>
    private readonly OwnNeck _looks = new(OwnNumbers.HeadSwings);
    private double _kept;
    private double? _aims;

    /// <summary>-1 to 1, to the right: wings, body and neck.</summary>
    internal double Turn => _turn.Shown;
    /// <summary>-1 to 1: where her head looks.</summary>
    internal double Head => _aims ?? Math.Clamp((Looks - OwnNumbers.ClipsBend * Turn) / OwnHead.SideMost, -DragonTables.RideHead.Most, DragonTables.RideHead.Most);
    /// <summary>Degrees her head is beside straight on while nobody aims, as one sees it.</summary>
    internal double Looks => _looks.At + _looks.Fast * DragonPictures.Late;
    /// <summary>From straight on: her tail, below 0 to the left.</summary>
    internal double Tail => _tail.Shown;

    /// <param name="asked">Degrees of lean her rider asks for, to the right; and <paramref name="has"/> those she has, <paramref name="rolls"/> how fast that changes.</param>
    /// <param name="aims">Where her head points while her rider aims her fire, -1 to 1; null: it goes with the turn.</param>
    /// <param name="keeps">The turn that was asked for is shown on though it isn't asked for any more: a hard one, that has just begun.</param>
    internal void Step(double seconds, double asked, double has, double rolls, double? aims = null, bool keeps = false)
    {
        const double most = DragonTables.RideBankMost;
        (asked, has) = (Math.Clamp(asked, -most, most), Math.Clamp(has, -most, most));
        _kept = !keeps ? asked : Math.Abs(asked) > Math.Abs(_kept) ? asked : _kept;
        if (keeps) asked = _kept;
        var parts = Math.Max(1, (int)Math.Ceiling(seconds / Most - 1e-6));
        for (var i = 0; i < parts; i++)
        {
            var dt = seconds / parts;
            _turn.Step(dt, _turn.Wants(asked, has, rolls));
            _tail.Step(dt, _tail.Wants(asked, has, rolls));
        }
        if (aims is null) _looks.Step(seconds, OwnNumbers.HeadInto * Shape(asked));
        // From there it comes back into the turn she flies.
        if ((_aims = aims) is { } to) Comes(to);
    }

    /// <summary>She flies again out of something she did by herself: from where her head and her wings are now.</summary>
    internal void From(double turn, double head)
    {
        _turn.Is(turn);
        Comes(head);
        _aims = null;
    }

    /// <summary>Its number is what something else has made of it, and it goes on from there.</summary>
    private void Comes(double head) => _looks.Is(OwnHead.SideMost * head + OwnNumbers.ClipsBend * Turn);

    /// <summary>How much of a turn shows: a gentle one already does.</summary>
    internal static double Shape(double lean)
    {
        var (much, first) = (Math.Abs(lean) / DragonTables.RideBankAtTurn1, Straight / DragonTables.RideBankAtTurn1);
        return Math.Sign(lean) * Math.Min(1, much >= first ? Math.Pow(much, DragonTables.RidePower) : much / first * Math.Pow(first, DragonTables.RidePower));
    }
}
