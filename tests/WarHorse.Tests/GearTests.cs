// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The way up to each wild animal with what a keyboard has (src/Wild/WildNerves.cs): one stands, sneaks, jogs or sprints, and nothing asks for anything else.</summary>
public sealed class GearTests
{
    /// <summary>Metres per second the game's players really go.</summary>
    private const double Sneaks = 2, Jogs = 5, Sprints = 8;
    /// <summary>Longer than that nobody likes to sneak on end.</summary>
    private const double Dull = 12;
    private static readonly HorseRarity[] s_all = Enum.GetValues<HorseRarity>();

    private static IDisposable? With(string key) => key switch
    {
        WildCat.Key => WildCat.Lives(),
        WildCroc.Key => WildCroc.Lives(),
        WildTurtle.Key => WildTurtle.Lives(),
        WildSting.Key => WildSting.Lives(),
        "horse" => null,
        _ => Mounts.With(key, Mounts.Files()[key]),
    };

    /// <summary>Somebody comes straight at one that stands and has its head down, from 60 m.</summary>
    /// <param name="until">Metres from it where they stand still.</param>
    /// <returns>The most it feared, how near they were when it wanted to walk away and when it wanted to run (0: never), and the seconds they sneaked.</returns>
    private static (double Fear, double LeftAt, double RanAt, double Sneaked) Comes(WildLife life, HorseRarity rarity, double sneaksFrom, double speed, double until)
    {
        double fear = 0, most = 0, left = 0, ran = 0, sneaked = 0, before = 0;
        for (var far = 60.0; far > until;)
        {
            var sneaks = far <= sneaksFrom;
            var goes = sneaks ? Sneaks : speed;
            far -= goes * WildNumbers.ThinksEvery;
            if (sneaks) sneaked += WildNumbers.ThinksEvery;
            fear = life.Nerves.After(fear, WildNumbers.ThinksEvery, default, life.Of(rarity).Nerves, [new Passer(1, new(far, 0), goes, sneaks, Keeps: before >= WildNumbers.SprintsFrom)], null);
            before = goes;
            most = Math.Max(most, fear);
            if (left == 0 && fear >= WildNumbers.LeaveFrom) left = far;
            if (ran == 0 && fear >= WildNumbers.BoltFrom) ran = far;
        }
        return (most, left, ran, sneaked);
    }

    /// <summary>Where it lifts its head at somebody who jogs.</summary>
    private static double HearsFrom(WildLife life, HorseRarity rarity)
    {
        var far = 60.0;
        while (!life.Nerves.Frightens(default, life.Of(rarity).Nerves, new Passer(1, new(far, 0), Jogs))) far -= 0.1;
        return far;
    }

    public static TheoryData<string> Animals => ["horse", "fox", WildCat.Key, WildSting.Key, WildCroc.Key, WildTurtle.Key];

    /// <summary>What the players are told, "jog until it lifts its head, then sneak", is right for each of them however rare, and nobody has to sneak for long.</summary>
    [Theory, MemberData(nameof(Animals))]
    public void JoggingUntilItLooksUpAndSneakingFromThereIsAlwaysRight(string key)
    {
        using var lives = With(key);
        var life = Mounts.Find(key)!.Wild!;
        foreach (var rarity in s_all)
        {
            var from = HearsFrom(life, rarity);
            Assert.InRange(from, 12, 30);
            var way = Comes(life, rarity, from, Jogs, life.OffersWithin);
            Assert.InRange(way.Fear, 0, WildNumbers.LeaveFrom - 0.05);
            Assert.InRange(way.Sneaked, 3, Dull);
        }
    }

    /// <summary>Who never sneaks loses it, but only in the last bit of the way: farther off, jogging is no fault. A sprint is one from much farther off, and has it run instead of walk.</summary>
    [Theory, MemberData(nameof(Animals))]
    public void JoggingCostsItOnlyCloseByAndSprintingFromFarOff(string key)
    {
        using var lives = With(key);
        var life = Mounts.Find(key)!.Wild!;
        foreach (var rarity in s_all)
        {
            var (jog, sprint) = (Comes(life, rarity, 0, Jogs, 1), Comes(life, rarity, 0, Sprints, 1));
            Assert.InRange(jog.LeftAt, 1, 15);
            Assert.True(jog.RanAt < jog.LeftAt / 1.5, $"{rarity}: a jog has it run from {jog.RanAt:0.0} m");
            Assert.InRange(sprint.RanAt, jog.LeftAt + 0.5, 22);
        }
        // The rarest of them don't let anybody jog into their reach.
        Assert.True(Comes(life, HorseRarity.Legendary, 0, Jogs, 1).LeftAt >= life.OffersWithin - 0.01);
    }

    /// <summary>A stick can be tilted by half and a key can't. That is no quieter than a jog, so nobody has an easier time with a pad; and boots that make somebody sneak faster don't make them loud.</summary>
    [Fact]
    public void AHalfTiltedStickIsNoBetterThanAKeyboard()
    {
        double Noise(double speed, bool sneaks = false) => WildNerves.Noise(new Passer(1, default, speed, sneaks));
        foreach (var slow in (double[])[0.3, 1, 2.3, 3.3, 6.4]) Assert.Equal(Noise(Jogs), Noise(slow));
        foreach (var quiet in (double[])[0.5, Sneaks, 2.6, 4]) Assert.InRange(Noise(quiet, sneaks: true), 0.01, Noise(Jogs) / 4);
        Assert.True(Noise(Sprints) > 2 * Noise(Jogs));
        // Who stands is still, whatever keys they hold.
        Assert.Equal(0, Noise(0.1));
        Assert.Equal(0, Noise(0.1, sneaks: true));
    }

    /// <summary>Nothing the mod says asks for a gear that a keyboard doesn't have.</summary>
    [Fact]
    public void NoLineAboutTheWildTellsAnybodyToWalkOrToComeSlowly()
    {
        var root = AssetAndProjectTests.RepoRoot;
        foreach (var (language, words) in (ReadOnlySpan<(string, string[])>)[("en", ["walk", "slowly"]), ("de", ["langsam", "im schritt"]), ("fr", ["marche", "lentement"])])
        {
            using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "i18n", $"{language}.json")));
            foreach (var line in file.RootElement.EnumerateObject())
            {
                // Its own walk is meant there, and a rider's.
                if (!line.Name.Contains("wild/", StringComparison.Ordinal) && !line.Name.Contains("admin/herd", StringComparison.Ordinal)) continue;
                var text = line.Value.ValueKind == System.Text.Json.JsonValueKind.Object ? line.Value.GetProperty("text").GetString()! : line.Value.GetString()!;
                foreach (var word in words) Assert.False(text.Contains(word, StringComparison.OrdinalIgnoreCase), $"{language} {line.Name}: {text}");
            }
        }
    }
}
