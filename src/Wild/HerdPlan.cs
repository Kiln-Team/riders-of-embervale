// SPDX-License-Identifier: MIT
using System.Text;
using Kiln;

namespace WarHorse;

/// <summary>Where a herd lives. Only one kind so far; a second one would have its own rule for the spot.</summary>
internal enum HerdKind { Field }

/// <summary>A place on the map, seen from above.</summary>
internal readonly record struct Flat(double X, double Z)
{
    internal static Flat Of(WorldPosition at) => new(at.X, at.Z);
    internal double To(Flat other) => Math.Sqrt((X - other.X) * (X - other.X) + (Z - other.Z) * (Z - other.Z));
    /// <summary>So far on in a direction: 0 is along Z, 90 along X, as bodies' yaws are.</summary>
    internal Flat Along(double yawDegrees, double metres) =>
        new(X + Math.Sin(yawDegrees * Math.PI / 180) * metres, Z + Math.Cos(yawDegrees * Math.PI / 180) * metres);
    internal double Toward(Flat other) => Math.Atan2(other.X - X, other.Z - Z) * 180 / Math.PI;
}

/// <summary>Numbers that are the same for the same seed on every machine and in every version (SplitMix64).</summary>
internal struct WildDice(ulong seed)
{
    private ulong _state = seed;

    internal ulong Next()
    {
        var z = _state += 0x9E3779B97F4A7C15;
        z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9;
        z = (z ^ z >> 27) * 0x94D049BB133111EB;
        return z ^ z >> 31;
    }

    internal double Share() => (Next() >> 11) * (1.0 / (1UL << 53));
    internal double Between(double least, double most) => least + (most - least) * Share();
    internal int Whole(int least, int most) => least + (int)(Share() * (most - least + 1));

    /// <summary>A seed out of several numbers. Their order matters.</summary>
    internal static ulong Mix(params ReadOnlySpan<ulong> parts)
    {
        var mixed = 0x51_7C_C1_B7_27_22_0A_95UL;
        foreach (var part in parts) mixed = new WildDice(mixed ^ part).Next();
        return mixed;
    }

    internal static ulong Of(string word)
    {
        var hash = 0xCBF29CE484222325UL;
        foreach (var b in Encoding.UTF8.GetBytes(word)) hash = (hash ^ b) * 0x100000001B3;
        return hash;
    }
}

/// <param name="Map">Whose square it is (<see cref="WildLife.Map"/>): each animal has a map of its own over the same land.</param>
internal readonly record struct HerdSquare(int X, int Z, string Map = "")
{
    internal static HerdSquare Of(Flat at, string map = "") => new((int)Math.Floor(at.X / WildNumbers.Square), (int)Math.Floor(at.Z / WildNumbers.Square), map);

    /// <summary>Every square that has a point within <paramref name="reach"/> of a place.</summary>
    internal static IEnumerable<HerdSquare> Near(Flat at, double reach, string map = "")
    {
        var (least, most) = (Of(new(at.X - reach, at.Z - reach)), Of(new(at.X + reach, at.Z + reach)));
        for (var x = least.X; x <= most.X; x++)
            for (var z = least.Z; z <= most.Z; z++)
                yield return new(x, z, map);
    }
}

/// <summary>One horse of a herd.</summary>
/// <param name="Place">Its place in the herd, from 0.</param>
/// <param name="Turn">How many horses had this place before it.</param>
internal sealed record WildHorseDeal(int Place, int Turn, ulong Seed, HorseGifts Gifts, string Coat)
{
    internal HorseRarity Rarity => Gifts.Rarity;
}

/// <summary>What a square of the map holds. All of it comes from the world's own number, so nothing of it is saved, and the same herd stands there
/// tomorrow.</summary>
/// <param name="Luck">0 to 1: the square has a herd where the chance is higher than this. More herds on a server keep the ones that were there.</param>
internal sealed record HerdPlan(HerdSquare Square, HerdKind Kind, ulong Seed, double Luck, int Size)
{
    /// <summary>How they live who stand there.</summary>
    internal WildLife Life { get; } = LifeOf(Square);

    private static WildLife LifeOf(HerdSquare square)
    {
        foreach (var mount in Mounts.All)
            if (mount.Wild is { } life && life.Map == square.Map) return life;
        return Mounts.Default.Wild!;
    }

    internal static HerdPlan Of(ulong world, HerdSquare square)
    {
        var (seed, life) = (SeedOf(world, square), LifeOf(square));
        var dice = new WildDice(seed);
        var luck = dice.Share();
        return new(square, HerdKind.Field, seed, life.Spread > 1 ? Among(world, square, life.Spread, luck) : luck, dice.Whole(life.Herd.Least, life.Herd.Most));
    }

    // The horses' herds stand where they stood before there were others.
    private static ulong SeedOf(ulong world, HerdSquare square) => square.Map.Length == 0
        ? WildDice.Mix(world, (ulong)(uint)square.X, (ulong)(uint)square.Z, (ulong)HerdKind.Field)
        : WildDice.Mix(world, (ulong)(uint)square.X, (ulong)(uint)square.Z, (ulong)HerdKind.Field, WildDice.Of(square.Map));

    /// <summary>The luck of a square among those around it (<see cref="WildLife.Spread"/>): of 16 squares one has less than a sixteenth, the next less than two, and so on. Over the whole map it is as even as ever.</summary>
    private static double Among(ulong world, HerdSquare square, int spread, double luck)
    {
        var (x, z) = (Math.DivRem(square.X, spread).Quotient * spread, Math.DivRem(square.Z, spread).Quotient * spread);
        var less = 0;
        for (var i = 0; i < spread * spread; i++)
            if (new WildDice(SeedOf(world, square with { X = x + i % spread, Z = z + i / spread })).Share() < luck) less++;
        return (less + new WildDice(WildDice.Mix(SeedOf(world, square), 3)).Share()) / (spread * spread);
    }

    /// <summary>The spots the herd may stand on, in the order they are looked at: first the places in this square that are known to be good (<see cref="WildWaters.Known"/>).
    /// None of the others is so near the edge that two herds meet.</summary>
    internal IEnumerable<Flat> Spots()
    {
        if (Life.Cools is { } cool)
        {
            foreach (var site in cool.In(Square)) yield return cool.Home(site);
            yield break;
        }
        foreach (var known in KnownIn(Square, Life)) yield return known;
        var dice = new WildDice(WildDice.Mix(Seed, 1));
        const double edge = WildNumbers.HerdRoams + WildNumbers.HerdWide;
        for (var i = 0; i < Life.Spots; i++)
            yield return new(Square.X * WildNumbers.Square + dice.Between(edge, WildNumbers.Square - edge),
                Square.Z * WildNumbers.Square + dice.Between(edge, WildNumbers.Square - edge));
    }

    /// <summary>The middle of its square.</summary>
    internal Flat Middle => new((Square.X + 0.5) * WildNumbers.Square, (Square.Z + 0.5) * WildNumbers.Square);

    /// <summary>How many spots a square is looked through for: each of them once more by one that makes do (<see cref="WildLife.MakesDo"/>).</summary>
    internal static int SpotsOf(HerdSquare square)
    {
        var life = LifeOf(square);
        if (life.Cools is { } cool) return cool.In(square).Count();
        return (life.Spots + KnownIn(square, life).Count()) * life.SearchedTimes;
    }

    private static IEnumerable<Flat> KnownIn(HerdSquare square, WildLife life) => life.Waters is { } waters ? waters.Known.Where(at => HerdSquare.Of(at, square.Map) == square) : [];

    internal WildHorseDeal Horse(int place, int turn, IReadOnlyList<string> coats)
    {
        var seed = WildDice.Mix(Seed, 2, (ulong)place, (ulong)turn);
        // Whoever comes to a nest after another one has its coat: one nest, one coat, for good.
        var coat = Coat(Life.Nests is null ? seed : Seed, coats, Life.Often);
        var better = place == 0 ? Life.LeadBetter : 0;
        if (Life.Cools is { } cool && cool.In(Square).FirstOrDefault() is { Old: true }) better += cool.Better;
        return new(place, turn, seed, HorseGifts.Deal(seed, better, Liveries.Flies(coat)), coat);
    }

    /// <summary>Each coat draws a number for this horse, and the highest wins. When coats are added only the horses change that get a new one.</summary>
    /// <param name="often">How many times as often as another one a coat wins (<see cref="WildLife.Often"/>). Without any all win equally often.</param>
    internal static string Coat(ulong seed, IReadOnlyList<string> coats, IReadOnlyDictionary<string, double>? often = null)
    {
        if (coats.Count == 0) return Liveries.Default;
        ulong Draws(string coat) => WildDice.Mix(seed, WildDice.Of(coat));
        if (often is not { Count: > 0 }) return coats.MaxBy(Draws)!;
        // The number as a share between 0 and 1, to the power of 1 / often: so one with 3 wins three times out of four against one with 1.
        return coats.MaxBy(coat => Math.Log(((Draws(coat) >> 11) + 0.5) / (1UL << 53)) / often.GetValueOrDefault(coat, 1))!;
    }
}
