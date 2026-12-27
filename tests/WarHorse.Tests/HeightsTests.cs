// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where one lives that is at home on the heights (src/Wild/Heights.cs), and what else is its own of a herd's numbers: how good it is, and how long its place stays empty.</summary>
public sealed class HeightsTests
{
    private const string Its = "pegasus";
    private static WildLife Life => Mounts.Of(Its).Wild!;
    private static HerdPlan Plan => HerdPlan.Of(11, new(4, 4, Life.Map));
    private static readonly string[] Coats = [Its];

    /// <summary>Ground as high as one says, which comes as in the game: each question loads one more piece of 8 m, from the top down.</summary>
    private sealed class Land(Func<Flat, double> height) : ISpotHost
    {
        /// <summary>Rock is ground only for one that makes do.</summary>
        internal Func<Flat, bool> Used = _ => false, Bare = _ => false, Rock = _ => false, NeverThere = _ => false;
        public Biome? BiomeAt(Flat at) => Biome.ColdHeights;
        internal Func<Flat, double> Liked = _ => 1;
        internal bool Loads;
        internal int Looks;
        private readonly HashSet<(Flat, int)> _there = [];

        public double Likes(Flat at, WildLife life) => Liked(at);
        public bool Taken(Flat at, WildLife life) => Used(at);
        public bool Water(WorldPosition at) => false;
        public double? Depth(WorldPosition ground) => 0;
        public (Probe Found, WorldPosition At, bool Earth) Top(Flat at, double from, double down, WildLife life, MakesDo? makesDo = null)
        {
            Looks++;
            if (NeverThere(at)) return (Probe.Later, default, false);
            var y = height(at);
            for (var piece = (int)Math.Floor(from / 8); Loads && piece >= Math.Floor(Math.Max(from - down, Math.Min(y, from)) / 8); piece--)
                if (_there.Add((at, piece))) return (Probe.Later, default, false);
            if (y >= from) return (Probe.No, new(at.X, from, at.Z), false);
            return y >= from - down ? (Probe.Yes, new(at.X, y, at.Z), !Bare(at) && (makesDo is not null || !Rock(at))) : (Probe.No, default, false);
        }
    }

    private static (SpotSearch Search, int Steps) Look(Land land, HerdPlan plan, double chance = 1, int from = 0)
    {
        var search = new SpotSearch(plan, chance, from);
        for (var step = 1; step <= 3000; step++)
        {
            Assert.InRange(search.Step(land, WildNumbers.LooksPerStep), 0, WildNumbers.LooksPerStep);
            if (search.Over) return (search, step);
        }
        throw new InvalidOperationException("The search never ends.");
    }

    /// <summary>A level place around each spot, each as high as its number says.</summary>
    private static Func<Flat, double> Steps(Flat[] spots, Func<int, double> height) => at => height(Array.IndexOf(spots, spots.MinBy(spot => spot.To(at))));

    /// <summary>A spot whose looks at the ground touch no other spot's, or the land above would have a step in it.</summary>
    private static bool Alone(Flat[] spots, int one) => spots.Where((_, i) => i != one).All(other => other.To(spots[one]) > 50);

    [Fact]
    public void ItTakesTheHighestSpotOfItsSquare()
    {
        Flat[] spots = [.. Plan.Spots()];
        Assert.Equal(24, spots.Length);
        var first = Enumerable.Range(0, spots.Length).First(i => i > 3 && Alone(spots, i));
        var second = Enumerable.Range(0, spots.Length).Last(i => i != first && Alone(spots, i));
        var height = Steps(spots, i => i == first ? 900 : i == second ? 870 : 800 + i * 0.1);
        foreach (var loads in new[] { false, true })
        {
            var (search, _) = Look(new Land(height) { Loads = loads }, Plan);
            Assert.Equal((spots[first], 900.0, 0), (Flat.Of(search.Found!.Value), search.Found!.Value.Y, search.At));
            // Where that one is somebody's, or turned out to be bad, it is the next one down.
            (search, _) = Look(new Land(height) { Loads = loads, Used = at => at.To(spots[first]) < 40 }, Plan);
            Assert.Equal((spots[second], 1), (Flat.Of(search.Found!.Value), search.At));
            (search, _) = Look(new Land(height) { Loads = loads }, Plan, from: 1);
            Assert.Equal((spots[second], 1), (Flat.Of(search.Found!.Value), search.At));
        }
        // No other spot lies so much higher than the land around.
        Assert.Null(Look(new Land(height), Plan, from: 2).Search.Found);
    }

    /// <summary>It isn't the height that counts but how far a spot lies over the land around: on a high plain there is none, on a hill in the lowland there is.</summary>
    [Fact]
    public void ItIsHighOverTheLandAroundAndNotOnlyHigh()
    {
        Flat[] spots = [.. Plan.Spots()];
        var one = Enumerable.Range(0, spots.Length).First(i => Alone(spots, i));
        foreach (var land in new[] { 60.0, 800, 1240, 1600 })
        {
            Assert.Null(Look(new Land(_ => land), Plan).Search.Found);
            Assert.Null(Look(new Land(Steps(spots, i => i == one ? land + Life.Heights!.Over - 1 : land)), Plan).Search.Found);
            var (search, _) = Look(new Land(Steps(spots, i => i == one ? land + Life.Heights!.Over + 1 : land)) { Loads = true }, Plan);
            Assert.Equal(spots[one], Flat.Of(search.Found!.Value));
            Assert.Equal(land + Life.Heights!.Over + 1, search.Found!.Value.Y, 1e-9);
        }
    }

    [Fact]
    public void ASteepOrStonyTopIsPassedOver()
    {
        Flat[] spots = [.. Plan.Spots()];
        int[] alone = [.. Enumerable.Range(0, spots.Length).Where(i => Alone(spots, i)).Take(2)];
        var (top, next) = (spots[alone[0]], spots[alone[1]]);
        double Height(Flat at, double slope) => at.To(top) < 40 ? 900 + (at.X - top.X) * slope : at.To(next) < 40 ? 860 : 800;
        Assert.Equal(next, Flat.Of(Look(new Land(at => Height(at, 0.6)), Plan).Search.Found!.Value));
        Assert.Equal(next, Flat.Of(Look(new Land(at => Height(at, 0)) { Bare = at => at.To(top) < 40 }, Plan).Search.Found!.Value));
        // A hill has less level ground than a valley: this one is too steep for a herd of horses.
        Assert.Equal(top, Flat.Of(Look(new Land(at => Height(at, 0.4)), Plan).Search.Found!.Value));
        Assert.True(0.4 > WildNumbers.Slope);
    }

    /// <summary>One that lives up there and makes do with rock (<see cref="MakesDo"/>) still goes by height first: all its high spots once by its own rule, then all of them once more, the highest first again.</summary>
    [Fact]
    public void OneThatMakesDoLooksAtItsHighSpotsTwice()
    {
        var file = JsonNode.Parse(Mounts.Files()[Its])!;
        ((JsonObject)file["parts"]!["herds"]!)["makes_do"] = JsonNode.Parse("""{"lands": ["ColdHeights"], "ground": [1], "across": 3, "slope": 0.5, "may_slope": 0.25}""");
        using var content = Mounts.With(Its, file.ToJsonString());
        Assert.Empty(Mounts.Faults);
        Flat[] spots = [.. Plan.Spots()];
        int[] alone = [.. Enumerable.Range(0, spots.Length).Where(i => Alone(spots, i)).Take(2)];
        var (top, next) = (spots[alone[0]], spots[alone[1]]);
        double Height(Flat at) => at.To(top) < 40 ? 900 : at.To(next) < 40 ? 860 : 800;
        var (search, _) = Look(new Land(Height) { Rock = at => at.To(top) < 40 }, Plan);
        Assert.Equal((next, 1), (Flat.Of(search.Found!.Value), search.At));
        (search, _) = Look(new Land(Height) { Rock = _ => true, Loads = true }, Plan);
        Assert.Equal((top, 2), (Flat.Of(search.Found!.Value), search.At));
        // What it had already looked at before the server went down it doesn't look at again.
        (search, _) = Look(new Land(Height) { Rock = _ => true }, Plan, from: 3);
        Assert.Equal((next, 3), (Flat.Of(search.Found!.Value), search.At));
        Assert.Null(Look(new Land(Height) { Rock = _ => true }, Plan, from: 4).Search.Found);
    }

    /// <summary>It stands right there and comes down there. A lab stood on such a place: open enough by the looks at the ground 8 m apart, and a jagged peak between them, where it would have circled for ever.</summary>
    [Fact]
    public void ItsPlaceIsEvenRightWhereItStands()
    {
        Flat[] spots = [.. Plan.Spots()];
        int[] alone = [.. Enumerable.Range(0, spots.Length).Where(i => Alone(spots, i)).Take(2)];
        var (top, next) = (spots[alone[0]], spots[alone[1]]);
        double Height(Flat at, double jag) => at.To(top) is var far && far < 40 ? 900 + (far is > 1 and < 5 ? jag : 0) : at.To(next) < 40 ? 860 : 800;
        foreach (var loads in new[] { false, true })
        {
            Assert.Equal(top, Flat.Of(Look(new Land(at => Height(at, 0.7)) { Loads = loads }, Plan).Search.Found!.Value));
            foreach (var jag in new[] { 2.0, -2 }) Assert.Equal(next, Flat.Of(Look(new Land(at => Height(at, jag)) { Loads = loads }, Plan).Search.Found!.Value));
        }
    }

    /// <summary>The tops of the Albaneve Summits are bare granite. A herd that grazes doesn't stand there.</summary>
    [Fact]
    public void BareRockIsGroundToItAndToNoHorse()
    {
        var horse = Mounts.Of("horse").Wild!.Ground;
        Assert.Equal(3865976041u, Assert.Single(Life.Ground.Except(horse)));
        Assert.Empty(horse.Except(Life.Ground));
    }

    [Fact]
    public void WhereItDoesntLiveNothingIsAsked()
    {
        var land = new Land(_ => 800) { Liked = _ => 0 };
        var (search, steps) = Look(land, Plan);
        Assert.Null(search.Found);
        Assert.Equal((0, 1), (land.Looks, steps));
        // And as little where the square's luck is too small for it.
        land = new Land(_ => 800) { Liked = _ => 0.5 };
        Assert.Null(Look(land, Plan, chance: Plan.Luck * 1.9).Search.Found);
        Assert.Equal(0, land.Looks);
    }

    [Fact]
    public void AWholeSquareIsLookedOverInHalfAMinute()
    {
        Flat[] spots = [.. Plan.Spots()];
        var one = Enumerable.Range(0, spots.Length).First(i => Alone(spots, i));
        // Five steps a second.
        var (search, steps) = Look(new Land(Steps(spots, i => i == one ? 1000 : 842)) { Loads = true }, Plan);
        Assert.Equal(spots[one], Flat.Of(search.Found!.Value));
        TestContext.Current.SendDiagnosticMessage($"{steps} steps");
        Assert.InRange(steps, 20, 250);
    }

    [Fact]
    public void AFewSpotsThatNeverLoadKeepItFromNothing()
    {
        Flat[] spots = [.. Plan.Spots()];
        int[] alone = [.. Enumerable.Range(0, spots.Length).Where(i => Alone(spots, i)).Take(2)];
        var height = Steps(spots, i => i == alone[0] ? 900 : i == alone[1] ? 1000 : 800);
        var (search, _) = Look(new Land(height) { NeverThere = at => at.To(spots[alone[1]]) < 40 }, Plan);
        Assert.Equal(spots[alone[0]], Flat.Of(search.Found!.Value));
        // Where hardly any ground is there yet it waits, and says so.
        var land = new Land(height) { NeverThere = at => at.To(spots[alone[0]]) > 40 };
        var waits = new SpotSearch(Plan, 1);
        var inVain = 0;
        for (var step = 0; step < 1000; step++)
        {
            waits.Step(land, WildNumbers.LooksPerStep);
            inVain += waits.InVain ? 1 : 0;
        }
        Assert.False(waits.Over);
        Assert.InRange(inVain, 1, 10);
        land.NeverThere = _ => false;
        for (var step = 0; step < 300 && !waits.Over; step++) waits.Step(land, WildNumbers.LooksPerStep);
        Assert.Equal(spots[alone[1]], Flat.Of(waits.Found!.Value));
    }

    /// <summary>All searches have the looks of one step together, and it asks for its whole square at once: the horses beside somebody were found after 7 s or more instead of 1, and they had ridden past by then.</summary>
    [Fact]
    public void ItHoldsUpNobodyElsesSearch()
    {
        var square = (from x in Enumerable.Range(0, 20) from z in Enumerable.Range(0, 20) select new HerdSquare(x, z)).First(at => HerdPlan.Of(5, at with { Map = Life.Map }).Luck < Life.Chance / 2);
        var (own, horses) = (HerdPlan.Of(5, square with { Map = Life.Map }), HerdPlan.Of(5, square));
        HashSet<Flat> middles = [.. own.Spots(), .. horses.Spots()];
        int Takes(bool heights)
        {
            Dictionary<Flat, int> asked = [];
            FakeWild wild = new()
            {
                LikedBy = (at, life) => HerdSquare.Of(at) == square && (life == Mounts.Default.Wild || heights && life == Life) ? 1 : 0,
                // The way down from the sky is long, that beside a place whose height is known is short.
                Loads = at => (asked[at] = asked.GetValueOrDefault(at) + 1) <= (middles.Contains(at) ? 100 : 5),
            };
            wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
            EntityId ann = new(16);
            WorldPosition here = new(own.Middle.X, 0, own.Middle.Z);
            (wild.Players[ann], wild.World.Places[ann]) = (new WildVisitor(ann, ann.Value, here), here);
            var herds = new WildHerds(wild, wild.World, null!);
            for (var step = 1; step <= 3000; step++)
            {
                herds.Tick(new SaddleTick((ulong)step, 1 / 30.0));
                if (HerdBook.Stands(wild.Notes.Find(square))) return step;
            }
            throw new InvalidOperationException("The horses are never found.");
        }
        var (alone, beside) = (Takes(false), Takes(true));
        Assert.True(beside <= 2.5 * alone, $"{beside} steps instead of {alone}");
    }

    // ------------------------------------------------------------------------------------------------- what else is its own

    [Fact]
    public void ItLivesAloneAndIsBetterThanAHerdsBest()
    {
        var alone = from x in Enumerable.Range(0, 60) from z in Enumerable.Range(0, 60) select HerdPlan.Of(8, new(x, z, Life.Map));
        HorseGifts[] all = [.. alone.Select(plan => { Assert.Equal(1, plan.Size); return plan.Horse(0, 0, Coats).Gifts; })];
        // Every one of them can fly, some better than others.
        foreach (var gift in HorseGifts.Each) Assert.InRange(all.Average(gift), 0.58, 0.62);
        Assert.InRange(all.Average(gifts => gifts.Flight), 0.58, 0.62);
        Assert.All(all, gifts => Assert.InRange(gifts.Flight, 0.001, 1));
        Assert.InRange(all.Count(gifts => gifts.Rarity == HorseRarity.Legendary) / (double)all.Length, 0.005, 0.10);
    }

    /// <summary>The seventh gift comes after the six: no horse of any world is another one for it, and none of them has it.</summary>
    [Fact]
    public void TheGiftForFlyingChangesNoOther()
    {
        for (ulong seed = 0; seed < 500; seed++)
        {
            HorseGifts horse = HorseGifts.Deal(seed), wings = HorseGifts.Deal(seed, flies: true);
            Assert.Equal(0, horse.Flight);
            Assert.NotEqual(0, wings.Flight);
            Assert.Equal(horse, wings with { Flight = 0 });
        }
        var herd = HerdPlan.Of(8, new(1, 1)).Horse(0, 0, Mounts.Default.WildCoats);
        Assert.Equal(HorseGifts.Deal(herd.Seed, WildNumbers.LeadBetter), herd.Gifts);
    }

    [Fact]
    public void ItsPlaceStaysEmptyForAWeek()
    {
        var book = new HerdBook(new WildRecord { World = 9, Day = 40 });
        var before = Assert.Single(book.Horses(Plan, Coats));
        book.Lose(Plan, before);
        for (var day = 1; day <= 7; day++)
        {
            Assert.Empty(book.Horses(Plan, Coats));
            book.Morning();
        }
        var after = Assert.Single(book.Horses(Plan, Coats));
        Assert.Equal((0, 1), (after.Place, after.Turn));
        Assert.NotEqual(before.Gifts, after.Gifts);
    }

    /// <summary>All the rest is the horse's own, but for the times of its throws, which are flown (<see cref="SkyRowTests"/>).</summary>
    [Fact]
    public void ItIsWonLikeAHorseWithMoreMeals()
    {
        var horse = Mounts.Default.Wild!;
        Assert.Equal([4, 4, 5, 6, 7], Enum.GetValues<HorseRarity>().Order().Select(rarity => Life.Of(rarity).Meals));
        Assert.All(Enum.GetValues<HorseRarity>(), rarity =>
        {
            var own = Life.Of(rarity);
            Assert.Equal(horse.Of(rarity) with { Meals = own.Meals, Throws = own.Throws, Answer = own.Answer, PauseLeast = own.PauseLeast, PauseMost = own.PauseMost, Costs = own.Costs, Gives = own.Gives }, own);
        });
        Assert.Equal(horse.Food, Life.Food);
        Assert.Equal((null, null, null, null), ((object?)Life.Hunts, (object?)Life.Baits, (object?)Life.Steals, (object?)Life.Waters));
        Assert.NotEqual(horse.Map, Life.Map);
    }

    [Theory]
    [InlineData("""{"spots": 24, "over": 20, "across": 4, "slope": 0.45, "may_slope": 0.2, "about": 2.6, "even": 0.8}""", "heights.across")]
    [InlineData("""{"spots": 1, "over": 20, "across": 3, "slope": 0.45, "may_slope": 0.2, "about": 2.6, "even": 0.8}""", "heights.spots")]
    [InlineData("""{"spots": 24, "over": -1, "across": 3, "slope": 0.45, "may_slope": 0.2, "about": 2.6, "even": 0.8}""", "heights.over")]
    [InlineData("""{"spots": 24, "over": 20, "across": 3, "slope": 0.9, "may_slope": 0.2, "about": 2.6, "even": 0.8}""", "heights.slope")]
    [InlineData("""{"spots": 24, "over": 20, "across": 3, "slope": 0.45, "may_slope": 2, "about": 2.6, "even": 0.8}""", "heights.may_slope")]
    [InlineData("""{"spots": 24, "over": 20, "across": 3, "slope": 0.45, "may_slope": 0.2, "about": 2.6, "even": 0.8, "ovr": 3}""", "ovr")]
    [InlineData("""{"spots": 24, "over": 20, "across": 3, "slope": 0.45, "may_slope": 0.2, "about": 8, "even": 0.8}""", "heights.about")]
    [InlineData("""{"spots": 24, "over": 20, "across": 3, "slope": 0.45, "may_slope": 0.2, "about": 2.6, "even": 0}""", "heights.even")]
    public void AWrongNumberInItIsRefused(string heights, string says) => Refused(herds => herds["heights"] = JsonNode.Parse(heights), says);

    [Fact]
    public void AnEmptyWeekIsADayAtLeast() => Refused(herds => herds["days_until_next"] = 0, "days_until_next");

    private static void Refused(Action<JsonObject> change, string says)
    {
        var file = JsonNode.Parse(Mounts.Files()[Its])!;
        change((JsonObject)file["parts"]!["herds"]!);
        using var broken = Mounts.With(Its, file.ToJsonString());
        Assert.Contains(says, Assert.Single(Mounts.Faults));
        Assert.Null(Mounts.Find(Its));
    }
}
