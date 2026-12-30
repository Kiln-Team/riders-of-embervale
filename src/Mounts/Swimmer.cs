// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// <c>parts.swims</c>: an animal that is at home in the water. Land and water are one movement for it (<see cref="Handling"/>): coming in at a run it keeps what
/// it can swim, going out what it can run, and nothing slows it in the shallows. Afloat it has two speeds, <c>water.speed</c> and with Sprint <see cref="Sprint"/>,
/// and it turns by its speed. How high it lies is <c>water.floats</c>, and <c>handling.water</c> says how it gathers its speed without Sprint and how it loses it.
/// </summary>
internal sealed class Swimmer
{
    /// <summary>Metres per second afloat with Sprint held.</summary>
    internal double Sprint { get; }
    internal double SprintPush { get; }
    /// <summary>Its turning afloat, by its speed, as on land: degrees each second at full rein, and how long the turn takes to build up.</summary>
    internal (double Speed, double Rate, double Ease)[] Turns { get; }
    /// <summary>What a full turn takes off its speed with Sprint; less when slower.</summary>
    internal double TurnCosts { get; }
    /// <summary>Its breath afloat: what a second at each of its two speeds costs, as a share of a second's gallop. At 0 the water carries it, and it gets its breath back.</summary>
    internal double Costs { get; }
    internal double SprintCosts { get; }
    /// <summary>It lies level in the water: no lean into a turn there, and its rider sits on it as on one that stands.</summary>
    internal bool Steady { get; }
    /// <summary>Its rider fights from it afloat: its own blows strike in the water too. A rider's bow asks nothing of the water anyway.</summary>
    internal bool Aims { get; }
    /// <summary>The spray as it goes under or comes out; may be left out. What the water does as it swims on top is every animal's own (<see cref="SwimShape"/>).</summary>
    internal AirEffect? Splash { get; }
    /// <summary>It goes under; null for one that stays on top.</summary>
    internal Dive? Dive { get; }
    /// <summary>The game's tar is water to it too; null for one that sinks there as everybody does.</summary>
    internal TarBath? Tar { get; }
    /// <summary>The state of its fast stroke; null where it has no clip for it, and <c>swim</c> shows at every speed.</summary>
    internal uint? Fast { get; }

    /// <param name="speed">Its speed afloat without Sprint (<c>water.speed</c>).</param>
    internal Swimmer(MountPart part, double speed)
    {
        (Sprint, SprintPush, TurnCosts) = (part.Number("sprint"), part.Number("sprint_push"), part.Number("turn_costs"));
        if (Sprint < speed) throw part.Wrong("sprint", "is slower than water.speed");
        if (TurnCosts is < 0 or >= 1) throw part.Wrong("turn_costs", "has to be from 0 to under 1");
        Turns = [.. part.Rows("turns", 3).Select(row => (row[0], row[1], row[2]))];
        if (Turns.Length == 0) throw part.Wrong("turns", "is empty");
        for (var i = 1; i < Turns.Length; i++)
            if (Turns[i].Speed <= Turns[i - 1].Speed) throw part.Wrong("turns", "has to go up from one speed to the next");
        var breath = part.Numbers("breath", 2);
        (Costs, SprintCosts) = (breath[0], breath[1]);
        if (Costs < 0 || SprintCosts < Costs) throw part.Wrong("breath", "has to be two shares from 0 up, the second no smaller than the first");
        (Steady, Aims) = (part.Flag("steady", false), part.Flag("aims", false));
        if (part.Find("splash") is { } splash) Splash = Effect(splash);
        var clips = part.Find("clips");
        Fast = State(clips, "fast");
        Tar = part.Find("tar") is { } tar ? new(tar) : null;
        Dive = part.Find("dive") is { } dive ? new(dive, State(clips, "dive")) : null;
    }

    /// <summary>Halfway between its two speeds afloat: from here on it is its fast stroke.</summary>
    /// <param name="speed">Its speed without Sprint.</param>
    /// <param name="own">What this one's speed gift makes of both.</param>
    internal double Halfway(double speed, double own) => (speed + Sprint) / 2 * own;

    /// <summary>What a second at this pace afloat costs. At a walk's pace and slower nothing.</summary>
    internal double CostAt(double pace, double walk, double speed, double own) => CostAt(pace, walk, speed, Sprint, own);

    /// <summary>What a second at this pace costs between two speeds. At a walk's pace and slower nothing.</summary>
    internal double CostAt(double pace, double walk, double speed, double sprint, double own) =>
        Math.Abs(pace) <= walk + 0.1 ? 0 : Math.Abs(pace) > (speed + sprint) / 2 * own ? SprintCosts : Costs;

    /// <summary>Whether a state of the graph is one of these clips.</summary>
    internal bool Owns(uint state) => state == Fast || state == Dive?.Clip;

    private static AirEffect Effect(MountPart part) => new(part.Text("effect"), part.Number("lasts"));

    private static uint? State(MountPart? clips, string name) =>
        clips is not null && clips.Has(name) ? PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", clips.Text(name))) : null;
}
