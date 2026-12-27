// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Over which cliffs an animal carries off whoever has got on its bare back (parts.herds.runs.cliffs). Where there are none near it, it runs its ordinary round.</summary>
internal sealed class CliffLife
{
    /// <summary>How long a round over cliffs may be, metres, the best first.</summary>
    internal double[] Rounds { get; }
    /// <summary>How far it leaps up and down, metres: less it could walk, more it doesn't dare.</summary>
    internal (double Least, double Most) Up { get; }
    internal (double Least, double Most) Down { get; }
    /// <summary>How far such a leap goes along the ground.</summary>
    internal (double Least, double Most) Far { get; }
    /// <summary>No more leaps than this on one round.</summary>
    internal int Most { get; }

    internal CliffLife(MountPart part)
    {
        (Rounds, Up, Down, Far, Most) = (part.Numbers("rounds"), part.Two("up"), part.Two("down"), part.Two("far"), part.Whole("most"));
        if (Rounds.Length == 0 || Rounds.Any(round => round < 60)) throw part.Wrong("rounds", "has to be one at least, and none shorter than 60");
        foreach (var (name, (least, most)) in new[] { ("up", Up), ("down", Down), ("far", Far) })
            if (!(least > CliffNumbers.Bump && most >= least)) throw part.Wrong(name, $"has to be the least and the most, and more than {CliffNumbers.Bump}");
        if (Most < 1) throw part.Wrong("most", "has to be at least 1");
    }
}

/// <summary>The numbers of the search for such a round that are right for every animal. Metres.</summary>
internal static class CliffNumbers
{
    /// <summary>The ground is looked at in pieces about so long, and what differs by no more than this from one to the next it runs over (as <see cref="RunNumbers"/> has it).</summary>
    internal const double Piece = 2, Bump = 1;
    /// <summary>So many pieces before a leap have to be fit to run on, and so many after it.</summary>
    internal const int RunUp = 5, Lands = 2;
    /// <summary>It takes off so many pieces before the edge at the most, and one at least: the game takes a moment to let it off the ground.</summary>
    internal const int Before = 3;
    /// <summary>Its feet are at least so high over the edge it leaps up to, and over the ground on their way.</summary>
    internal const double Over = 1.2, Clears = 0.3;
    /// <summary>As a share of its pace: how slow and how fast a leap may carry it.</summary>
    internal const double Slowest = 0.6, Fastest = 1.15;
    /// <summary>Ways it looks at from its place, all round.</summary>
    internal const int Ways = 12;
    /// <summary>With so many leaps a round is good enough to look for no other.</summary>
    internal const int Enough = 2;
    /// <summary>Questions to the game in one step, and in how many steps the game may leave one unanswered before the round is given up.</summary>
    internal const int Asks = 6, Waits = 120;
    /// <summary>It looks anew once it is so far from where it looked from.</summary>
    internal const double Moved = 3;
    /// <summary>On its round it heads for the place so far on, and gives the round up once it is so far beside it.</summary>
    internal const double Aims = 5, Beside = 4;
    /// <summary>Degrees it may face away from its round to run onto it; else it turns first where it stands, until it is so near to it.</summary>
    internal const double TurnsFrom = 45, TurnsTo = 15;
    /// <summary>A leap of its row may wait so many seconds for the cliff that comes.</summary>
    internal const double WaitsFor = 3;
}
