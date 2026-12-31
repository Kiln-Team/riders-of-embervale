// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>One blow of an animal. The point is in its own frame: metres ahead of (or behind) its middle.</summary>
/// <param name="Move">Its clip.</param>
/// <param name="HitAt">Seconds into the clip when it lands (models/footfalls.json).</param>
/// <param name="Ahead">Where it lands: metres ahead of the horse's middle; negative behind.</param>
/// <param name="Radius">Metres around that point.</param>
/// <param name="Cooldown">Seconds until the same blow again.</param>
/// <param name="Strength">Its damage as a share of <see cref="Balance.Strike"/>.</param>
/// <param name="TopSpeed">Metres per second: faster than this the horse can't do it.</param>
internal sealed record Blow(HorseBlow Kind, Move Move, double HitAt, double Ahead, double Radius, double Cooldown,
    double Strength, HitReaction Reaction, byte PushBack, double TopSpeed)
{
    internal string Sequence => Move.Sequence;
    /// <summary>Seconds of the whole clip.</summary>
    internal double Lasts => Move.Seconds;
}

/// <summary>The numbers of the fighting that are the same for all animals; the rest is in their files (<see cref="Fights"/>). Where they come from: docs/BALANCE.md.</summary>
internal static class Balance
{
    // ---- an animal on its own
    /// <summary>It fights within this many metres of its owner, and lets go of what is farther.</summary>
    internal const double GuardRange = 45;
    /// <summary>The horse itself is called back from this many metres: beside a foe at the edge of <see cref="GuardRange"/> it is a little
    /// farther out than that foe.</summary>
    internal const double StrayRange = GuardRange + 5;
    /// <summary>Seconds without a hit until wounds close.</summary>
    internal const double PeaceAfter = 12;
    /// <summary>Seconds between two rears of a horse that fights alone (blocks/creatures.json). Less than under a rider: it doesn't
    /// trample, and it kicks only what is behind it.</summary>
    internal const double AloneRearAgain = 4;
    /// <summary>The level at which the damage in blocks/creatures.json is right as it stands there.</summary>
    internal const int BlockLevel = 12;

    /// <summary>The blunt damage of a plain strike of a horse of this level. The game's own curve for what a player's weapon does at a
    /// level, at two fifths of it: the horse helps at level 5 as much as at level 40, and never does the rider's work.</summary>
    internal static double Strike(int level)
    {
        var l = Math.Clamp(level, 1, 100);
        return (7 + l) * Math.Pow(1 + l / 100.0, 4);
    }

    /// <summary>What makes the fixed numbers in blocks/creatures.json right for a horse of this level that fights on its own.</summary>
    internal static double AloneFactor(int level, double factor) => Strike(level) / Strike(BlockLevel) * Math.Max(0, factor);

    internal static int Damage(Blow blow, int level, double factor) => Whole(Strike(level) * blow.Strength * factor);

    /// <summary>One second in burning prints, however many are underfoot.</summary>
    internal static int Scorch(Heat.Prints prints, int level, double factor) => Whole(Strike(level) * prints.Strength * factor);

    /// <summary>What a poison does each second.</summary>
    internal static int Poison(Poisoning poison, int level, double factor) => Whole(Strike(level) * poison.Strength * factor / poison.Seconds);

    /// <summary>What it does to somebody it runs down; 0 for one that runs nobody down.</summary>
    internal static int TrampleDamage(Mount mount, double speed, int level, double factor)
    {
        if (mount.Fights.Trample is not { } trample) return 0;
        var share = Reins.Share(speed, mount.Gaits.Until(HorseGait.Canter), trample.FullAt);
        return Whole(Strike(level) * (trample.Slow + (trample.Fast - trample.Slow) * share) * factor);
    }

    internal static byte TramplePush(double speed) => (byte)Math.Clamp(speed * 4, 20, 50);
    internal static HitReaction TrampleReaction(Gaits gaits, double speed) => speed >= gaits.Until(HorseGait.Gallop) ? HitReaction.Heavy : HitReaction.Medium;

    // Factor 0 turns the horse's damage off. Anything above it does at least one point.
    private static int Whole(double damage) => damage <= 0 ? 0 : Math.Max(1, (int)Math.Round(damage));
}
