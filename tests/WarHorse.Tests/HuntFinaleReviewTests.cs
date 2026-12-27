// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The last act as its review found it wanting (branch finale-review).</summary>
public sealed class HuntFinaleReviewTests(ITestOutputHelper output)
{
    /// <summary>Somebody who stays at one place from the end of her climb out of the crater on: how many meteors were shown so near, and what they took of them in 40 s.</summary>
    private static (int Near, int Direct, int Rim, List<HuntHit> Hits, FakeHunt Hunt, FakeEarth Earth) Stays(ulong seed, Func<FakeHunt, Vector3, Vector3> where)
    {
        var (hunt, earth) = HuntFinaleTests.Last(seed, 1);
        HuntFinaleTests.UntilStruck(hunt);
        var crater = hunt.Signs.Last(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now }).Sign.At;
        hunt.Until(HuntStage.Loose, 30).For(1);
        var at = where(hunt, crater);
        hunt.Harmed.Clear();
        var heard = hunt.Signs.Count;
        // Their place stays the same, but what is dug out from under their feet lets them down with it.
        for (var (end, place) = (hunt.Clock + 40, at); hunt.Clock < end; hunt.Step()) hunt.Put(FakeHunt.Ada, at = place with { Y = place.Y > 1 ? place.Y : hunt.Mind.Ground(place) ?? 0 });
        List<HuntHit> hits = [.. hunt.Harmed.Where(h => h.Harm is { Blow: HuntBlow.Meteors, Lingers: false }).Select(h => h.Harm)];
        var near = hunt.Signs.Skip(heard).Count(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign } && DragonPrey.Flat(s.Sign.At - at) <= HuntFinale.Rim);
        return (near, hits.Count(h => h.Share >= HuntFinale.DirectTakes - 0.01), hits.Count(h => h.Share < HuntFinale.DirectTakes - 0.01), hits, hunt, earth);
    }

    /// <summary>On a rock, a roof or a wall one is as much in it as anybody on the grass.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(9)]
    public void WhoeverStandsHighUpIsNoSaferThanAnybodyElse(float high)
    {
        var (all, direct) = (0, 0);
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var found = Stays(seed, (hunt, _) => hunt.Beside(12, 14) with { Y = high });
            output.WriteLine($"{high} m up, seed {seed}: {found.Near} came down near them, {found.Direct} direct hits, {found.Rim} at the rim");
            (all, direct) = (all + found.Hits.Count, direct + found.Direct);
        }
        // Some fifty in thirty-two fights, and the more of her other blows get them.
        Assert.True(all >= 12 && direct >= 5, $"{high} m up: {all} hits in twelve fights, {direct} of them direct");
    }

    /// <summary>Nor on a rock so wide that nobody could walk away from under it over the ground.</summary>
    [Fact]
    public void AWideRockIsNoShelterEither()
    {
        var hits = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var (from, to) = (new WorldPosition(FakeHunt.Bait.X + 14, FakeHunt.Bait.Y - 1, FakeHunt.Bait.Z + 14), new WorldPosition(FakeHunt.Bait.X + 23, FakeHunt.Bait.Y + 5, FakeHunt.Bait.Z + 23));
            var (hunt, _) = HuntFinaleTests.Last(seed, 1, stand: new HuntSolid("rock", from, to));
            HuntFinaleTests.UntilStruck(hunt).Until(HuntStage.Loose, 30).For(1);
            var top = new Vector3(18.5f, 5, 18.5f);
            hunt.Harmed.Clear();
            for (var end = hunt.Clock + 40; hunt.Clock < end; hunt.Step()) hunt.Put(FakeHunt.Ada, top);
            hits += hunt.Harmed.Count(h => h.Harm is { Blow: HuntBlow.Meteors, Lingers: false });
            output.WriteLine($"seed {seed}: {hits} hits so far");
        }
        // Two or three in each fight of forty seconds; whoever has been thrown by another blow of hers is spared by them for a moment, and that comes more often or less.
        Assert.True(hits >= 15, $"{hits} hits in twelve fights");
    }

    /// <summary>They see it up there in as good time as below, right where they stand, and whoever jumps down a second after they could see it is out of it.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    public void OneJumpFromTheRockGetsThemOutOfIt(float high)
    {
        var up = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = HuntFinaleTests.Last(seed, 1);
            HuntFinaleTests.UntilStruck(hunt).Until(HuntStage.Loose, 30);
            var rock = hunt.Beside(12, 14) with { Y = high };
            var (jumps, heard) = (double.MaxValue, hunt.Signs.Count);
            hunt.Harmed.Clear();
            for (var end = hunt.Clock + 40; hunt.Clock < end; heard = hunt.Signs.Count)
            {
                hunt.Put(FakeHunt.Ada, hunt.Clock >= jumps && hunt.Clock < jumps + 2 ? rock with { Y = 0 } : rock);
                hunt.Step();
                foreach (var (at, sign) in hunt.Signs.Skip(heard).Where(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign, At.Y: > 1 }))
                {
                    (up, jumps) = (up + 1, at + 1);
                    Assert.True(sign.Seconds >= HuntFinale.SeenAtLeast && (sign.At - rock).Length() < 0.01f, $"seed {seed}: {sign}");
                }
            }
            Assert.DoesNotContain(hunt.Harmed, h => h.Harm is { Blow: HuntBlow.Meteors, Lingers: false, From.Y: > 1 });
        }
        Assert.True(up >= 8, $"{up} of them at whoever stood up there");
    }

    /// <summary>In a jump nobody is up there: theirs strikes the ground, and no sign hangs in the air.</summary>
    [Fact]
    public void AJumpIsNoRock()
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (hunt, _) = HuntFinaleTests.Last(seed, 1);
            HuntFinaleTests.UntilStruck(hunt).Until(HuntStage.Loose, 30);
            var at = hunt.Beside(12, 14);
            for (var (end, began) = (hunt.Clock + 40, hunt.Clock); hunt.Clock < end; hunt.Step()) hunt.Put(FakeHunt.Ada, at with { Y = (hunt.Clock - began) % 1 < 0.4 ? 4 : 0 });
            // On the ground, or on earth that her meteors have thrown up: never up where the jumper is.
            Assert.All(hunt.Signs.Where(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign }), s => Assert.True(s.Sign.At.Y < HuntGround.HeapHigh + 0.25f, $"seed {seed}: {s}"));
        }
    }

    /// <summary>On their own dragon, on the ground or in the air, they stand on nothing: no sign hangs in the air beside them, as it lies on a rock of the same height. While she stands on the ground theirs still reaches them.</summary>
    [Theory]
    [InlineData(4.35f, true)]
    [InlineData(40, false)]
    public void NoSignHangsInTheAirUnderWhoeverSitsOnTheirDragon(float high, bool reached)
    {
        var (rock, hits) = (0, 0);
        for (ulong seed = 1; seed <= 4; seed++)
            foreach (var rides in (bool[])[false, true])
            {
                var (hunt, _) = HuntFinaleTests.Last(seed, 1);
                HuntFinaleTests.UntilStruck(hunt).Until(HuntStage.Loose, 30).For(1);
                var at = hunt.Beside(12, 14) with { Y = high };
                hunt.Put(FakeHunt.Ada, at);
                hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Dragon = rides ? new(4096) : EntityId.None };
                hunt.Harmed.Clear();
                var heard = hunt.Signs.Count;
                hunt.For(40);
                var signs = hunt.Signs.Skip(heard).Where(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign }).ToList();
                Assert.NotEmpty(signs);
                if (!rides) rock += signs.Count(s => s.Sign.At.Y > 1);
                else
                {
                    // On the ground, or on earth that her meteors have thrown up.
                    Assert.All(signs, s => Assert.True(s.Sign.At.Y < HuntGround.HeapHigh + 0.25f, $"seed {seed}: {s}"));
                    hits += hunt.Harmed.Count(h => h.Harm is { Blow: HuntBlow.Meteors, Lingers: false });
                }
            }
        output.WriteLine($"{high} m up: {rock} signs up there on a rock, {hits} hits on a dragon");
        Assert.True(rock >= 8 && (reached ? hits >= 4 : hits == 0), $"{high} m up: {rock} signs on the rock, {hits} hits on the dragon");
    }

    /// <summary>From where it strikes it reaches six metres up, and whoever flies only as high as before.</summary>
    [Theory]
    [InlineData(5.5f, false, true)]
    [InlineData(6.5f, false, false)]
    [InlineData(3, true, true)]
    [InlineData(4, true, false)]
    public void ItReachesSoHigh(float high, bool flies, bool hurts)
    {
        var hits = HuntFinaleTests.Under(2, 1, who => who with { At = who.At with { Y = high }, Flies = flies });
        Assert.Equal(hurts, hits.Length > 0);
    }

    /// <summary>Beside a chest, an altar or a villager one comes down as beside anything else, on it none.</summary>
    [Fact]
    public void NoneStrikesWhatShallStayWhole()
    {
        var (near, all) = (0, 0);
        for (ulong seed = 1; seed <= 4; seed++)
        {
            FakeEarth earth = new();
            var (hunt, _) = HuntFinaleTests.Last(seed, 1, earth: earth);
            HuntFinaleTests.UntilStruck(hunt).Until(HuntStage.Loose, 30);
            var chest = hunt.Beside(12, 14);
            earth.Chests.Add(chest);
            // Whoever stands right beside it isn't safe there.
            var beside = chest + new Vector3(1, 0, 0);
            hunt.Harmed.Clear();
            var heard = hunt.Signs.Count;
            for (var end = hunt.Clock + 40; hunt.Clock < end; hunt.Step()) hunt.Put(FakeHunt.Ada, beside with { Y = hunt.Mind.Ground(beside) ?? 0 });
            var far = hunt.Signs.Skip(heard).Where(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign }).Select(s => (s.Sign.At - chest).Length()).ToArray();
            Assert.All(far, f => Assert.True(f >= HuntFinale.FromPrecious, $"seed {seed}: {f:0.0} m from the chest"));
            (near, all) = (near + hunt.Harmed.Count(h => h.Harm is { Blow: HuntBlow.Meteors, Lingers: false }), all + far.Length);
        }
        output.WriteLine($"{near} hits, {all} meteors");
        Assert.True(near >= 6 && all > 60, $"{near} hits, {all} meteors");
    }

    /// <summary>Whoever is in the world for something else, a hundred metres off or two hundred, sees it and is left alone; and nobody has more of them to dodge because of it.</summary>
    [Fact]
    public void WhoeverIsNotInTheFightIsLeftAlone()
    {
        var (alone, watched) = (0, 0);
        for (ulong seed = 1; seed <= 6; seed++)
            foreach (var others in (bool[])[false, true])
            {
                var (hunt, _) = HuntFinaleTests.Last(seed, 1);
                HuntFinaleTests.UntilStruck(hunt);
                if (others) hunt.Put(FakeHunt.Bo, new(0, 0, 100));
                if (others) hunt.Put(FakeHunt.Cy, new(150, 0, 0));
                var heard = hunt.Signs.Count;
                hunt.Harmed.Clear();
                hunt.For(40);
                var all = hunt.Signs.Skip(heard).Where(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign }).ToArray();
                if (others) watched += all.Length;
                else alone += all.Length;
                Assert.DoesNotContain(hunt.Harmed, h => h.Harm.Who == FakeHunt.Bo || h.Harm.Who == FakeHunt.Cy);
                Assert.All(all, s => Assert.True(DragonPrey.Flat(s.Sign.At - new Vector3(0, 0, 100)) > 40 && DragonPrey.Flat(s.Sign.At - new Vector3(150, 0, 0)) > 60, $"{s}"));
            }
        Assert.InRange(watched / (double)alone, 0.85, 1.15);
    }

    /// <summary>All of them are down: none comes any more, and what is in the air does nothing to them. Whoever gets up again has it as before.</summary>
    [Fact]
    public void WithAllOfThemDownNoneComes()
    {
        var (hunt, _) = HuntFinaleTests.Last(4, 2);
        HuntFinaleTests.UntilStruck(hunt).For(8);
        foreach (var who in hunt.Hunters.Keys.ToArray()) hunt.Hunters[who] = hunt.Hunters[who] with { Up = false };
        hunt.Harmed.Clear();
        hunt.For(0.1);
        var heard = hunt.Signs.Count;
        hunt.For(12);
        Assert.DoesNotContain(hunt.Signs.Skip(heard), s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign });
        Assert.Empty(hunt.Harmed);
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Up = true };
        heard = hunt.Signs.Count;
        hunt.For(8);
        Assert.Contains(hunt.Signs.Skip(heard), s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign });
    }

    /// <summary>What the course of it costs a step of the server, without the game's own work: with four of them, every place tried, sixty holes.</summary>
    [Fact]
    public void ItCostsAStepNextToNothing()
    {
        var (hunt, earth) = HuntFinaleTests.Last(5, 4);
        HuntFinaleTests.UntilStruck(hunt).Until(HuntStage.Loose, 30);
        List<double> took = [];
        for (var end = hunt.Clock + 90; hunt.Clock < end;)
        {
            var from = System.Diagnostics.Stopwatch.GetTimestamp();
            hunt.Step();
            took.Add(System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds);
        }
        took.Sort();
        output.WriteLine($"{hunt.Signs.Count(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Now })} meteors, {earth.Dug.Count} blasts in the ground; a step takes {took[took.Count / 2]:0.00} ms, one of a hundred more than {took[took.Count * 99 / 100]:0.00}, at most {took[^1]:0.0}");
        Assert.True(took[took.Count / 2] < 5, $"{took[took.Count / 2]:0.00} ms");
    }

    /// <summary>Nor is her own crater a shelter: at its bottom, at its slope and at its edge they come down as they do on the grass.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2.5f)]
    [InlineData(4)]
    [InlineData(6)]
    public void HerCraterIsNoShelter(float aside)
    {
        var (all, direct) = (0, 0);
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var found = Stays(seed, (hunt, crater) =>
            {
                var at = crater + new Vector3(aside, 0, 0);
                return at with { Y = hunt.Mind.Ground(at) ?? 0 };
            });
            output.WriteLine($"{aside} m from the middle of her crater, seed {seed}, {found.Hunt.Hunters[FakeHunt.Ada].At.Y:0.0} m: {found.Near} came down near them, {found.Direct} direct hits, {found.Rim} at the rim");
            (all, direct) = (all + found.Hits.Count, direct + found.Direct);
        }
        // From sixty to a hundred in thirty-two fights.
        Assert.True(all >= 14 && direct >= 6, $"{aside} m from the middle: {all} hits in twelve fights, {direct} of them direct");
    }
}
