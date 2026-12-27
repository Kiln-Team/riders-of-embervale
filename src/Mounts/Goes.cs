// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The gaits of an animal that take the stride over from each other (<c>made.in_step</c>). All of them lie in one state of its graph, one beside the other, and a number says which one shows; the poses of its rider in
/// them lie in one state in the same way, at the same numbers. The number glides to a new gait, and as long as two of them are mixed the clip goes on by the mix of their lengths: the legs never stop, and nothing
/// begins anew. A state of its own for each gait can't do that. It begins at its first picture, or with Kiln's "sync" where the last one is; but then both stand still until it is all there.
/// <para>Measured with the game's own code: the state begins at once with the gait its number says; the glide is the game's own, <c>1 - e^(-t / <see cref="Glides"/>)</c>; the mix goes by the seconds the clips last. And in
/// a blend that is a circle a number that is some whole turns further on is the same place, while one around it that is none sees the difference. So one number says two things here: where on the circle, and which circle.</para>
/// </summary>
internal static class Goes
{
    /// <summary>The state in an animal's graph, and the numbers. A rider has the second one as well: whether they sit round a turn, and whether they aim.</summary>
    internal const string State = "goes", Gait = "gait", Seat = "seat";

    /// <summary>Seconds in which the number has gone two thirds of the way.</summary>
    internal const double Glides = 0.2;
    /// <summary>So much further on it is the other circle: the gaits gathered for a leap, the seats of somebody who aims.</summary>
    internal const int Round = 1440;
    /// <summary>A seat in a turn to the right; the one to the left lies as far on the other side of 0.</summary>
    internal const int Turned = 60;
    /// <summary>Where a rider's gaits begin: those of two animals lie in one row, one after the other, and no way from one gait to another leads through those of the other animal.</summary>
    /// <param name="whose">The number of the animal (<see cref="RiderClips.Whose"/>). The leopard shares with the fox, the crocodile with the turtle: they take about as long to go over into a gait.</param>
    internal static int From(int whose) => (whose < RiderRoom.Crosses ? whose : whose / RiderRoom.Crosses) > 3 ? 180 : 0;

    internal static uint StateId { get; } = PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", State));
    internal static uint GaitId { get; } = PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "input", Gait));
    internal static uint SeatId { get; } = PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "input", Seat));

    /// <summary>Where a gait lies (art/kit/game.py, AT); null: it is none of those. In shallow water it is the walk: these animals have no other clip for that, and out of a state of its own a trot would begin anew
    /// while the rider goes on in theirs.</summary>
    internal static int? At(Legs legs) => legs switch
    {
        Legs.Walk or Legs.Wade => 0,
        Legs.Trot => 30,
        Legs.Canter => 60,
        Legs.Gallop => 90,
        _ => null,
    };

    /// <summary>What a body shows, by the state that has only that: the gait its number says where all of them lie in one, gathered for a leap or not.</summary>
    internal static uint Plain(uint state, double? gait) => state != StateId ? state
        : HorseClips.IdOf(((gait ?? 0) % Round) switch { < 30 => Legs.Walk, < 60 => Legs.Trot, < 90 => Legs.Canter, _ => Legs.Gallop });
}
