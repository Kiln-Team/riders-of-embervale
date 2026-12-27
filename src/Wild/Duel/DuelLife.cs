// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>A blow of an animal that fights (<see cref="DuelLife"/>).</summary>
/// <param name="At">Seconds into its clip at which it lands.</param>
/// <param name="From">It hits whoever is so near to the line from here ...</param>
/// <param name="To">... to here, metres ahead of the middle of its body.</param>
/// <param name="Within">So near to that line.</param>
/// <param name="Harm">A share of their full health. Armour takes from it what it takes from any enemy's blow; a shield nothing, for a blow from Kiln can't be blocked.</param>
internal readonly record struct DuelBlow(double At, double From, double To, double Within, double Harm)
{
    internal static DuelBlow Read(MountPart part)
    {
        var (from, to) = part.Two("ahead");
        DuelBlow blow = new(part.Number("at"), from, to, part.Number("within"), part.Number("harm"));
        if (!(blow is { At: >= 0, Within: > 0 } && to >= from)) throw part.Wrong("ahead", "has to go from near to far, and within has to be more than 0");
        return blow.Harm is >= 0 and < 1 ? blow : throw part.Wrong("harm", "has to be a share of their health: it never kills");
    }
}

/// <summary>
/// How a wild animal lives that fights whoever comes near (parts.herds.duels): it is alone and lies on its spot. It gets up, threatens, and strikes with its claws; every few blows is one with its sting, which is
/// seen and heard before it comes. Whoever steps aside in time makes it miss: the sting sticks in the ground for a while, and they can get on its back from one side. What it does when: <c>DuelMind</c>. Metres are
/// from the middle of its body, seconds from the beginning of a part.
/// </summary>
internal sealed class DuelLife : IPlayLife
{
    // ---- who it fights
    public double OffersWithin => MountsWithin;
    /// <summary>It gets up when somebody is so near.</summary>
    internal double WakesWithin { get; }
    /// <summary>It threatens for so long; whoever is farther off then than the second has gone, and it lies down again.</summary>
    internal double Threatens { get; }
    internal double LetsGoBeyond { get; }
    /// <summary>It goes no farther from its spot, and home once nobody has been in its reach for so many seconds.</summary>
    internal double Leash { get; }
    internal double LosesAfter { get; }
    /// <summary>Metres above it or below from which on somebody is out of its reach.</summary>
    internal double Over { get; }
    /// <summary>So many blows that landed and it has won: it goes home and lies there in peace until nobody is within the second.</summary>
    internal int Wins { get; }
    internal double ForgetsBeyond { get; }
    /// <summary>No blow leaves anybody less than this share of their health.</summary>
    internal double Leaves { get; }
    /// <summary>For so many seconds after a blow no fall hurts them.</summary>
    internal double FallsFree { get; }
    /// <summary>The share of a blow of theirs that goes through its shell.</summary>
    internal double Shell { get; }

    // ---- how it fights
    /// <summary>Nothing may stand in its way at this height.</summary>
    internal double Height { get; }
    /// <summary>It strikes once somebody is so near, and within so many degrees of straight ahead: with both claws within the second, with the one on their side else.</summary>
    internal double Reach { get; }
    internal double Aims { get; }
    internal double AimsBoth { get; }
    /// <summary>It runs after whoever is farther off than this.</summary>
    internal double RunsBeyond { get; }
    /// <summary>Seconds between two blows.</summary>
    internal (double Least, double Most) Pauses { get; }
    /// <summary>After so many blows with its claws comes one with its sting.</summary>
    internal (int Least, int Most) Between { get; }
    internal DuelBlow Claws { get; }

    // ---- its sting
    /// <summary>Somebody has to be so near and so straight ahead for it.</summary>
    internal double StingReach { get; }
    internal double StingAims { get; }
    /// <summary>It turns after them for so long while it draws its tail back; then no more. That is when they step aside.</summary>
    internal double Follows { get; }
    /// <summary>So long after its tail began to go back it is heard: its raised tail trembles from then on.</summary>
    internal double Signs { get; }
    internal DuelBlow Sting { get; }
    /// <summary>Where the sting comes down that misses: metres to its right and ahead. Whoever stands there is hit all the same, and it sticks all the same.</summary>
    internal (double Right, double Ahead) Lands { get; }
    internal double LandsWithin { get; }
    /// <summary>It uses its sting only where nothing within so many metres falls off more than so far: whoever gets on its back is thrown off beside it.</summary>
    internal double Edge { get; }
    internal double Drop { get; }

    // ---- its sting sticks
    /// <summary>For so many seconds from where it landed, and so long after that they can get on: when it stands still.</summary>
    internal double Sticks { get; }
    internal double Opens { get; }
    /// <summary>They have to be so near, and so far to its left: its tail lies along its right side.</summary>
    internal double MountsWithin { get; }
    internal double MountsLeft { get; }

    // ---- what it shows
    internal WildAct Lies { get; }
    internal WildAct GetsUp { get; }
    internal WildAct LiesDown { get; }
    internal WildAct Alert { get; }
    internal WildAct Stands { get; }
    internal WildAct BothClaws { get; }
    internal WildAct ClawLeft { get; }
    internal WildAct ClawRight { get; }
    /// <summary>It draws its tail back; null: its blow comes without that, and the clips of it show it.</summary>
    internal WildAct? Draws { get; }
    internal WildAct Strikes { get; }
    internal WildAct Misses { get; }
    internal WildAct Stuck { get; }
    internal WildAct TearsLoose { get; }

    internal DuelLife(MountPart part, MountPart seconds)
    {
        (WakesWithin, Threatens, LetsGoBeyond) = (part.Number("wakes_within"), part.Number("threatens"), part.Number("lets_go_beyond"));
        (Leash, LosesAfter, Over) = (part.Number("leash"), part.Number("loses_after"), part.Number("over"));
        (Wins, ForgetsBeyond, Leaves, FallsFree, Shell) = (part.Whole("wins"), part.Number("forgets_beyond"), part.Number("leaves"), part.Number("falls_free"), part.Number("shell"));
        if (LetsGoBeyond < WakesWithin || ForgetsBeyond <= WakesWithin) throw part.Wrong("lets_go_beyond", "and forgets_beyond can't be nearer than wakes_within: it would get up and lie down again and again");
        if (!(Shell is >= 0 and <= 1)) throw part.Wrong("shell", "has to be a share");
        if (!(Leaves is > 0 and < 1)) throw part.Wrong("leaves", "has to be a share of their health: it never kills");

        var strikes = part["strikes"];
        (Height, Reach, Aims, AimsBoth) = (strikes.Number("height"), strikes.Number("reach"), strikes.Number("aims"), strikes.Number("aims_both"));
        (RunsBeyond, Pauses) = (strikes.Number("runs_beyond"), strikes.Two("pauses"));
        var between = strikes.Two("between");
        Between = ((int)between.Item1, (int)between.Item2);
        if (!(Between.Least >= 0 && Between.Most >= Between.Least)) throw strikes.Wrong("between", "has to go from few to many");
        Claws = DuelBlow.Read(strikes["claws"]);

        var sting = part["sting"];
        (StingReach, StingAims, Follows, Sting) = (sting.Number("reach"), sting.Number("aims"), sting.Number("follows"), DuelBlow.Read(sting));
        Signs = sting.Number("signs");
        (Lands, LandsWithin, Edge, Drop) = (sting.Two("lands"), sting.Number("lands_within"), sting.Number("edge"), sting.Number("drop"));
        var stuck = part["stuck"];
        (Sticks, Opens, MountsWithin, MountsLeft) = (stuck.Number("seconds"), stuck.Number("opens"), stuck.Number("within"), stuck.Number("left"));

        var clips = part["clips"];
        (Lies, GetsUp, LiesDown) = (Read("lies", loops: true), Read("gets_up"), Read("lies_down"));
        (Alert, Stands) = (Read("alert", loops: true), Read("stands", loops: true));
        (BothClaws, ClawLeft, ClawRight) = (Read("claws"), Read("claw_left"), Read("claw_right"));
        (Draws, Strikes, Misses) = (clips.Has("draws") ? Read("draws") : null, Read("strikes"), Read("misses"));
        (Stuck, TearsLoose) = (Read("stuck", loops: true), Read("tears_loose"));
        if (Sticks < Misses.Seconds - Sting.At) throw stuck.Wrong("seconds", "ends before the blow does that missed");
        if (Signs < 0 || Draws is { } back && Signs >= back.Seconds) throw sting.Wrong("signs", "comes after its tail is back");
        if (Sting.At >= Math.Min(Strikes.Seconds, Misses.Seconds) || Claws.At >= new[] { BothClaws, ClawLeft, ClawRight }.Min(act => act.Seconds)) throw part.Wrong("clips", "end before the blow in them lands");

        WildAct Read(string name, bool loops = false) => WildAct.Read(clips.Text(name), seconds, loops);
    }

    /// <summary>Only its fight wins it.</summary>
    bool IPlayLife.Eats => false;
    IWildPlay IPlayLife.Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with) => new DuelMind(this, mind, walk, host);
}
