// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How somebody on foot moves. A keyboard knows these and no walk: a stick that is tilted by half is a slow jog, and no quieter than a fast one.</summary>
internal enum Gear { Stands, Sneaks, Jogs, Sprints }

/// <summary>A player as a wild horse sees them.</summary>
/// <param name="Id">Whom a horse may trust.</param>
/// <param name="Speed">Metres per second they really move.</param>
/// <param name="Armed">They use a weapon at this moment, or hold one ready to shoot.</param>
/// <param name="Keeps">They sprinted at the look before this one, too: no hiccup of their connection, but a sprint.</param>
/// <param name="Above">Metres they are above the herd, or below it: on a winged horse, on a cliff, in a cave.</param>
internal readonly record struct Passer(uint Id, Flat At, double Speed, bool Sneaks = false, bool Armed = false, bool Keeps = false, double Above = 0)
{
    /// <summary>Metres to a horse, also through the air.</summary>
    internal double From(Flat horse) => Above == 0 ? At.To(horse) : Math.Sqrt(At.To(horse) * At.To(horse) + Above * Above);
    /// <summary>By their speed and not by their keys: who runs against a tree is still. Only sneaking is what the game says it is, however fast their boots make them.</summary>
    internal Gear Gear => Speed < WildNumbers.StandsBelow ? Gear.Stands : Speed >= WildNumbers.SprintsFrom ? Gear.Sprints : Sneaks ? Gear.Sneaks : Gear.Jogs;
    /// <summary>They stand on its ground, and can be in its way.</summary>
    internal bool IsBeside => Math.Abs(Above) < WildNumbers.OverIt;
}

/// <summary>What frightens an animal, and how fast it forgets it.</summary>
internal sealed class WildNerves(MountPart nerves)
{
    /// <summary>It notices nobody farther off than this.</summary>
    internal double Notices { get; } = nerves.Number("notices");
    /// <summary>Fear in a second from the loudness 1 right beside it; it falls with the square of the way to there.</summary>
    internal double Grows { get; } = nerves.Number("grows");
    internal double Falls { get; } = nerves.Number("falls");
    /// <summary>Whoever is seen sprinting twice so near it, in metres, is so loud at least: that is all the fear there is, and it goes at once.</summary>
    internal double StartlesWithin { get; } = nerves.Number("startles_within");
    internal double Startles { get; } = nerves.Number("startles");

    /// <summary>How loud somebody is.</summary>
    internal static double Noise(in Passer passer) =>
        passer.Gear switch { Gear.Stands => 0, Gear.Sneaks => WildNumbers.Sneaking, Gear.Jogs => WildNumbers.Jogging, _ => WildNumbers.Sprinting } + (passer.Armed ? WildNumbers.Armed : 0);

    /// <summary>How near somebody is, for the nerves: 0 at the edge of what a horse notices, 1 right beside it.</summary>
    internal double Nearness(double metres)
    {
        var near = Math.Clamp(1 - metres / Notices, 0, 1);
        return near * near;
    }

    /// <summary>Whether it hears somebody well enough to be afraid of them if they go on so. It lifts its head then, long before it goes.</summary>
    internal bool Frightens(Flat horse, double nerves, in Passer passer) => Noise(passer) * Nearness(passer.From(horse)) * Grows * nerves > Falls;

    /// <summary>The fear after some time.</summary>
    /// <param name="fear">Now, 0 to 1.</param>
    /// <param name="nerves">How easily this horse is frightened.</param>
    /// <param name="trusts">Whom it trusts, and how much.</param>
    internal double After(double fear, double seconds, Flat horse, double nerves, IReadOnlyList<Passer> passers, (uint Id, double Trust)? trusts)
    {
        var grows = 0.0;
        foreach (var passer in passers)
        {
            var one = Noise(passer) * Nearness(passer.From(horse));
            if (trusts is { } known && known.Id == passer.Id) one *= 1 - WildNumbers.TrustCalms * Math.Clamp(known.Trust, 0, 1);
            // Somebody sprints right beside it: it doesn't think that over. One quick look at them is no sprint yet, whatever it feared before.
            else if (passer is { Keeps: true, Gear: Gear.Sprints } && passer.From(horse) < StartlesWithin) one = Math.Max(one, Startles);
            grows += one;
        }
        return Math.Clamp(fear + (grows * Grows * nerves - Falls) * seconds, 0, 1);
    }

    /// <summary>Who a horse looks at and goes away from: the one who frightens it most, else the nearest it notices.</summary>
    internal Passer? Scariest(Flat horse, IReadOnlyList<Passer> passers)
    {
        Passer? worst = null;
        var most = 0.0;
        foreach (var passer in passers)
        {
            var near = Nearness(passer.From(horse));
            if (near <= 0) continue;
            // Somebody who stands there quietly still counts, only less than anybody who moves.
            var one = near * (0.02 + Noise(passer));
            if (one <= most) continue;
            (worst, most) = (passer, one);
        }
        return worst;
    }
}
