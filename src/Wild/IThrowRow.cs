// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// How an animal of its own kind tries to get rid of whoever has got on its bare back (parts.herds): the row of its throws, when the lean counts in each, and what its body does under them.
/// Null in <see cref="WildLife.Throws"/>: it bucks on its place as a horse does. What everybody shares, the sign, the lean and the grip, is in <see cref="Bucking"/>.
/// </summary>
internal interface IThrowRow
{
    /// <summary>Seconds from the moment they sit until the first throw is counted down.</summary>
    double SecondsIn { get; }
    /// <summary>In a throw's own time: from when to when the lean counts, and when they are thrown.</summary>
    (double From, double Until) Counts { get; }
    double Kick { get; }
    /// <summary>One look at each throw, at its <see cref="Kick"/>: whoever leans against it then has stood it whole, and whoever doesn't is off. Otherwise the lean takes from the grip and gives to it.</summary>
    bool Once { get; }
    /// <summary>With <see cref="Once"/>: one press of a key is a lean until that throw is over (<see cref="StabKeys"/>), and it has to have come before the lean begins to count. A mistake costs its share of the grip, all
    /// at once, and they are off when nothing is left of it.</summary>
    bool Presses => false;
    /// <summary>Its signs leave so little time that a slow line would take most of it: how long theirs takes is measured, and the signs come so much sooner (<see cref="LineWatch"/>).</summary>
    bool Hurries => Presses;
    /// <summary>With <see cref="Presses"/>: one more at the end of the row, after one they didn't stand and are still on it. Null: no more than there were.</summary>
    BuckMove? Again(IReadOnlyList<BuckMove> row, ref WildDice dice, WildNumbers.Kind kind) => null;
    /// <summary>They go off to the other side than it strikes from.</summary>
    bool Across => false;
    /// <summary>Seconds of one throw of this kind.</summary>
    double SecondsOf(BuckThrow kind);
    /// <summary>The whole row, the same one for the same dice.</summary>
    BuckMove[] Row(WildDice dice, WildNumbers.Kind kind);
    IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking);
}

/// <summary>What somebody's animal is doing with them on its back.</summary>
internal enum RunPart
{
    /// <summary>It tries to get rid of them.</summary>
    Runs,
    /// <summary>It has given up: it comes to a stand and gets its breath.</summary>
    GivesUp,
    /// <summary>Its rider is off it, or wants off: it stops as short as it can.</summary>
    Stops,
    /// <summary>They have lost it, and it takes them to where they can get off (<see cref="IUnderRider.Brings"/>).</summary>
    Brings,
}

/// <summary>What an animal's body does under somebody on its bare back, where that isn't a clip on its place. <see cref="WildRide"/> has the rest: up, the grip, and down again.</summary>
internal interface IUnderRider
{
    /// <summary>It is this one that moves the body now.</summary>
    bool Rides { get; }
    /// <summary>A ride won by reaching a goal. Null for an ordinary row of throws.</summary>
    bool? Arrived => null;
    /// <summary>Metres a second. They get off once it is slower than <see cref="RunNumbers.GetsOffBelow"/>.</summary>
    double Speed { get; }
    HorseGait Gait { get; }
    /// <summary>How they sit through what it shows; null: as on one that stands.</summary>
    BarePose? Pose { get; }
    /// <summary>It stays on its place: where somebody it throws comes down can be looked for before.</summary>
    bool Stays => false;
    /// <summary>It can't do it here: it lets them off, and nobody is to blame.</summary>
    bool Lost { get; }
    /// <summary>It has given up, stands, and has got its breath.</summary>
    bool Rested { get; }
    /// <summary>Seconds they have sat quietly by now. The clips for getting off begin in that picture (<see cref="WildNumbers.SitsFirst"/>).</summary>
    double Quiet => double.PositiveInfinity;
    /// <summary>Somebody is about to climb up on it: what it shows until they sit. <see cref="Ends"/> comes after it in any case.</summary>
    void Climbs() { }
    /// <summary>And now their feet leave the ground for its back.</summary>
    void Lifts() { }
    /// <summary>They sit on it.</summary>
    void Starts();
    void Step(double seconds, RunPart part);
    /// <summary>It is nobody's to steer any more. Twice is fine.</summary>
    void Ends();
    /// <summary>The seat they sit on, before each step: what moves the body under them by the seat goes by it.</summary>
    void Seated(RideSnapshot seat) { }
    /// <summary>A way off its back of its own; null: the way down to the ground is looked for.</summary>
    /// <param name="thrown">The grip is gone: they didn't ask to get off.</param>
    IWayDown? Off(bool thrown) => null;
    /// <summary>Nobody stands anywhere here: they are let go where they are.</summary>
    bool Drops => false;
    /// <summary>It is still on its way with them to where they can get off: until then it doesn't shake them off. Who wants to can get off all the same.</summary>
    bool Brings => false;
    /// <summary>It has taken them there: they get down from it as from one that stands, also where it threw them.</summary>
    bool Brought => false;
    /// <summary>The side of it to look at first when they get down.</summary>
    MountSide Near => MountSide.Left;
    /// <summary>Whoever is off it now without having won it got off by themselves: it didn't throw them.</summary>
    bool LetGo => false;
    /// <summary>The share of what there is to stand that they have behind them; null: the share of the row.</summary>
    double? Done => null;
    /// <summary>It is in the air with them: nobody gets off it, and no time of theirs runs out, before it is down. If it has to end up there all the same, the seat lets them go, and no fall hurts them.</summary>
    bool Up => false;
    /// <summary>Nobody has it in hand up there any more, or its rider wants off where it is: the seat lets them go now.</summary>
    bool LetsGoNow => false;
    /// <summary>It is down with whoever it has carried back, and shakes them off in a moment: where they will lie can be looked for.</summary>
    bool Shakes => false;
    /// <summary>What its rider presses in this step, and whether they hold their dodge: before the step.</summary>
    void Hears(in PlayerInputSample keys, bool dodge) { }
    /// <summary>What its rider sees and shows, for what the pose alone doesn't say: before the step.</summary>
    void Shows(ISaddleView? view) { }
}
