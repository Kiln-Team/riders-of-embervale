// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Which herds a world has, that they are the same tomorrow, and where they may stand.</summary>
public sealed class WildHerdTests
{
    private static readonly string[] Five = ["bay", "black", "grey", "chestnut", "cream"];
    private static IEnumerable<HerdPlan> Map(ulong world) =>
        from x in Enumerable.Range(0, 26) from z in Enumerable.Range(0, 26) select HerdPlan.Of(world, new(x, z));

    [Fact]
    public void TheSameWorldHasTheSameHerdsAndAnotherWorldHasOthers()
    {
        foreach (var (one, again) in Map(7).Zip(Map(7)))
        {
            Assert.Equal(one, again);
            Assert.Equal(one.Spots(), again.Spots());
            for (var place = 0; place < one.Size; place++) Assert.Equal(one.Horse(place, 0, Five), again.Horse(place, 0, Five));
        }
        Assert.True(Map(7).Zip(Map(8)).Count(p => p.First.Luck == p.Second.Luck) < 5);
    }

    /// <summary>These very horses stand in players' worlds: a change of the dealing would swap all of them in one night.</summary>
    [Fact]
    public void AHerdOfTodayIsAHerdOfAnyLaterVersion()
    {
        var plan = HerdPlan.Of(1234567, new(10, 4));
        var horse = plan.Horse(0, 0, Five);
        // Worked out apart from this code, in Python.
        Assert.Equal((0x82AE0B97110CA163UL, 6, 0xA2C55892FBAE914CUL, "cream"), (plan.Seed, plan.Size, horse.Seed, horse.Coat));
        Assert.Equal(0.7288018330355008, plan.Luck, 1e-12);
        Assert.Equal(0.4325926341120294, horse.Gifts.Speed, 1e-9);
        // SplitMix64's own first numbers for the seed 0, from its author's program.
        var dice = new WildDice(0);
        Assert.Equal(0xE220A8397B1DCDAFUL, dice.Next());
        Assert.Equal(0x6E789E6AA1B965F4UL, dice.Next());
        Assert.Equal(0xAF63DC4C8601EC8CUL, WildDice.Of("a"));
    }

    [Fact]
    public void HerdsAreSmallAndKeepOffTheEdgeOfTheirSquare()
    {
        var plans = Map(3).ToArray();
        Assert.Equal([3, 4, 5, 6], plans.Select(p => p.Size).Distinct().Order());
        foreach (var plan in plans)
        {
            Assert.Equal(WildNumbers.Spots, plan.Spots().Count());
            foreach (var spot in plan.Spots())
            {
                Assert.Equal(plan.Square, HerdSquare.Of(spot));
                Assert.Equal(plan.Square, HerdSquare.Of(spot.Along(90, WildNumbers.HerdRoams + WildNumbers.HerdWide - 0.01)));
            }
        }
    }

    /// <summary>What the design promises: every second or third herd has a rare or better horse, a legendary one is a find.</summary>
    [Fact]
    public void GoodHorsesAreRare()
    {
        var herds = Enumerable.Range(0, 12).SelectMany(w => Map((ulong)w + 100)).Select(p => Enumerable.Range(0, p.Size).Select(i => p.Horse(i, 0, Five)).ToArray()).ToArray();
        double Share(HorseRarity from) => herds.Count(h => h.Any(horse => horse.Rarity >= from)) / (double)herds.Length;
        TestContext.Current.SendDiagnosticMessage($"herds with rare {Share(HorseRarity.Rare):0.00}, epic {Share(HorseRarity.Epic):0.00}, legendary {Share(HorseRarity.Legendary):0.000}");
        Assert.InRange(Share(HorseRarity.Rare), 0.40, 0.75);
        Assert.InRange(Share(HorseRarity.Epic), 0.12, 0.35);
        Assert.InRange(Share(HorseRarity.Legendary), 0.02, 0.10);
    }

    [Fact]
    public void NewCoatsChangeOnlyTheHorsesThatGetThem()
    {
        string[] more = [.. Five, "palomino", "dun"];
        var changed = 0;
        for (ulong seed = 1; seed <= 3000; seed++)
        {
            var (old, now) = (HerdPlan.Coat(seed, Five), HerdPlan.Coat(seed, more));
            if (old == now) continue;
            changed++;
            Assert.Contains(now, (string[])["palomino", "dun"]);
        }
        Assert.InRange(changed, 3000 * 2 / 7 - 150, 3000 * 2 / 7 + 150);
        Assert.All(Five, coat => Assert.InRange(Enumerable.Range(1, 3000).Count(s => HerdPlan.Coat((ulong)s, Five) == coat), 480, 720));
        Assert.Equal(Liveries.Default, HerdPlan.Coat(5, []));
        // One with a number turns up so many times as often as one without. Nobody has one but who says so.
        Dictionary<string, double> often = new() { [Five[1]] = 3 };
        Assert.InRange(Enumerable.Range(1, 4000).Count(s => HerdPlan.Coat((ulong)s, Five[..2], often) == Five[0]), 900, 1100);
        Assert.InRange(Enumerable.Range(1, 7000).Count(s => HerdPlan.Coat((ulong)s, Five, often) == Five[1]), 2850, 3150);
        Assert.All(Mounts.All, mount => Assert.Empty(mount.Wild?.Often ?? new Dictionary<string, double>()));
    }

    // ------------------------------------------------------------------------------------------------------- what is kept

    [Fact]
    public void ALostHorseIsMissedForThreeDaysAndThenAnotherOneComes()
    {
        var book = new HerdBook(new WildRecord { World = 9, Day = 40 });
        var plan = HerdPlan.Of(book.World, new(2, 3));
        var before = book.Horses(plan, Five);
        Assert.Equal(plan.Size, before.Count);

        book.Lose(plan, before[1]);
        book.Lose(plan, before[1]);                                                              // a second word of the same loss
        Assert.Equal(before.Where(h => h.Place != 1), book.Horses(plan, Five));
        for (var day = 1; day < WildNumbers.DaysUntilNext; day++) book.Morning();
        Assert.Equal(plan.Size - 1, book.Horses(plan, Five).Count);
        book.Morning();
        var after = book.Horses(plan, Five);
        Assert.Equal(plan.Size, after.Count);
        Assert.Equal((1, 1), (after[1].Place, after[1].Turn));
        Assert.NotEqual(before[1].Gifts, after[1].Gifts);
        Assert.Equal(before.Where(h => h.Place != 1), after.Where(h => h.Place != 1));

        // An old horse's news come late: the new one stays.
        book.Lose(plan, before[1]);
        Assert.Equal(plan.Size, book.Horses(plan, Five).Count);
        book.Lose(plan, after[1]);
        Assert.Equal(plan.Size - 1, book.Horses(plan, Five).Count);
    }

    [Fact]
    public void ARestartChangesNothing()
    {
        var book = new HerdBook(new WildRecord());
        var plan = HerdPlan.Of(book.World, new(-1, 5));
        Assert.True(book.Changed);
        book.Found(plan.Square, new WorldPosition(-100.5, 830, 2000), 0.5, 3);
        book.Lose(plan, plan.Horse(2, 0, Five));
        var again = new HerdBook(JsonSerializer.Deserialize<WildRecord>(JsonSerializer.Serialize(book.Record))!);
        Assert.Equal(book.World, again.World);
        Assert.False(again.Changed);
        Assert.Equal(book.Horses(plan, Five), again.Horses(plan, Five));
        Assert.Equal((-100.5, 830.0, 2000.0, 3), (again.Find(plan.Square)!.X, again.Find(plan.Square)!.Y, again.Find(plan.Square)!.Z, again.Find(plan.Square)!.Tried));
        Assert.True(HerdBook.Stands(again.Find(plan.Square)));
        again.GiveUp(plan.Square);
        Assert.False(HerdBook.Stands(again.Find(plan.Square)));
        Assert.False(again.Find(plan.Square)!.None);
    }

    /// <summary>What was struck off up to 12-23 may have been looked at from too high up. It is looked through once more, and the herds that stand stay.</summary>
    [Fact]
    public void ASquareThatAnEarlierVersionStruckOffIsLookedThroughAgain()
    {
        var plan = HerdPlan.Of(5, new(3, 4));
        const string saved = """{"World":5,"Day":2,"Herds":{"3,4":{"None":true,"Chance":1,"Tried":12,"X":0,"Y":0,"Z":0,"Likes":0,"Lost":null},"5,5":{"None":false,"Chance":0,"Tried":3,"X":10,"Y":20,"Z":30,"Likes":1,"Lost":[{"Place":1,"Times":2,"Day":1}]}}}""";
        var book = new HerdBook(JsonSerializer.Deserialize<WildRecord>(saved)!);
        Assert.Equal(0, book.LooksFrom(plan, 1));
        // Also one whose herd had to leave its first spot: the ones before and after it were struck off the same way.
        book.Record.Herds["3,4"] = JsonSerializer.Deserialize<HerdRecord>("""{"None":false,"Chance":0,"Tried":7,"X":10,"Y":20,"Z":30,"Likes":0}""")!;
        Assert.Equal(0, book.LooksFrom(plan, 1));
        // And what was struck off when no ground was earth.
        book.Record.Herds["3,4"] = JsonSerializer.Deserialize<HerdRecord>("""{"Rules":1,"None":true,"Chance":1,"Tried":12,"X":0,"Y":0,"Z":0,"Likes":0}""")!;
        Assert.Equal(0, book.LooksFrom(plan, 1));
        Assert.True(HerdBook.Stands(book.Find(new(5, 5))));
        Assert.Equal(2, book.Find(new(5, 5))!.Lost!.Single().Times);
        // What this version strikes off stays so.
        book.Nothing(plan.Square, 1);
        Assert.Null(new HerdBook(JsonSerializer.Deserialize<WildRecord>(JsonSerializer.Serialize(book.Record))!).LooksFrom(plan, 1));
        // An older version reads it as it always did, should somebody go back to one.
        Assert.Contains("\"None\":true", JsonSerializer.Serialize(book.Find(plan.Square)));
    }

    /// <summary>What riders-all-12 wrote: its herds stand where they stood with the horses they had, and none of them is away. A day away is kept through a restart, and is over the next morning.</summary>
    [Fact]
    public void ASaveOfTheLastVersionLoadsAndADayAwayIsKept()
    {
        const string saved = """{"World":5,"Day":9,"Herds":{"3,4":{"Rules":2,"None":false,"Chance":0,"Tried":3,"X":10,"Y":20,"Z":30,"Likes":0.75,"Lost":[{"Place":1,"Times":1,"Day":8}]},"2,2":{"Rules":2,"None":false,"Chance":0,"Tried":1,"X":1,"Y":2,"Z":3,"Likes":1,"Lost":null}}}""";
        var book = new HerdBook(JsonSerializer.Deserialize<WildRecord>(saved)!);
        var plan = HerdPlan.Of(book.World, new(3, 4));
        Assert.Equal((5ul, 9, false), (book.World, book.Record.Day, book.Changed));
        Assert.Equal(new WorldPosition(10, 20, 30), book.Home(plan, 10));
        Assert.Null(book.LooksFrom(plan, 10));
        Assert.Equal(plan.Size - (plan.Size > 1 ? 1 : 0), book.Horses(plan, Five).Count);
        Assert.False(book.IsAway(plan.Square) || book.IsAway(new(2, 2)));
        // Nothing new is written for what has nothing new.
        var json = JsonSerializer.Serialize(book.Record);
        Assert.DoesNotContain("Fled", json);
        Assert.DoesNotContain("Owed", json);

        var owed = new OwedMealRecord { Id = Guid.NewGuid(), Owner = new CharacterKey(5, Guid.NewGuid()).Text, Item = 77, Count = 1 };
        book.Record.Owed = [owed];
        var withOwed = JsonSerializer.Deserialize<WildRecord>(JsonSerializer.Serialize(book.Record))!;
        var restored = Assert.Single(withOwed.Owed!);
        Assert.Equal((owed.Id, owed.Owner, owed.Item, owed.Count, true), (restored.Id, restored.Owner, restored.Item, restored.Count, restored.Sound));
        book.Record.Owed = null;

        HerdSquare cat = new(3, 4, "leopard");
        book.Found(cat, new(5, 6, 7), 1, 1);
        book.Flees(cat);
        Assert.True(book.Changed);
        var again = new HerdBook(JsonSerializer.Deserialize<WildRecord>(JsonSerializer.Serialize(book.Record))!);
        Assert.True(again.IsAway(cat));
        Assert.False(again.IsAway(plan.Square));
        again.Record.Day++;
        Assert.False(again.IsAway(cat));
        Assert.True(HerdBook.Stands(again.Find(cat)));
    }

    /// <summary>Only ground that was seen and doesn't suit is struck off. Where the whole way down from the sky shows none, nobody knows what is there.</summary>
    [Fact]
    public void ASpotWithoutAnyGroundIsNotStruckOff()
    {
        var plan = HerdPlan.Of(11, new(4, 4));
        var first = plan.Spots().First();
        var land = new Land { Height = at => at.To(first) < 40 ? 5000 : 800 };
        Assert.Equal(plan.Spots().ElementAt(1), Flat.Of(Look(land, plan).Search.Found!.Value));
        land.Liked = at => at == first ? 1 : 0;
        var search = new SpotSearch(plan, 1);
        search.Step(land, WildNumbers.LooksPerStep);
        Assert.True(search.InVain);                              // it rests before it asks again
        for (var step = 0; step < 1000; step++) search.Step(land, WildNumbers.LooksPerStep);
        Assert.False(search.Over);
        land.Height = _ => 800;
        for (var step = 0; step < 100 && !search.Over; step++) search.Step(land, WildNumbers.LooksPerStep);
        Assert.Equal(first, Flat.Of(search.Found!.Value));
    }

    /// <summary>The owner of a server changes how many herds there are, on a world that has been looked through already.</summary>
    [Fact]
    public void AnotherShareOfHerdsAsksOnlyForWhatIsNotKnown()
    {
        var plan = Map(5).First(p => p.Luck is > 0.35 and < 0.45);
        var book = new HerdBook(new WildRecord { World = 5 });
        Assert.Null(book.LooksFrom(plan, 0.3));                  // no herd here with so few
        Assert.Equal(0, book.LooksFrom(plan, 0.6));
        // Nobody liked it here. With more herds a worse place is good enough, with fewer not.
        book.Nothing(plan.Square, 0.6);
        Assert.Null(book.LooksFrom(plan, 0.6));
        Assert.Equal(0, book.LooksFrom(plan, 1));
        Assert.Null(book.Home(plan, 1));
        // A spot that is liked half: a herd with 1, none with 0.6 (0.6 of a half is less than its luck), and it is not looked for again.
        book.Found(plan.Square, new WorldPosition(10, 20, 30), 0.5, 4);
        Assert.Equal(new WorldPosition(10, 20, 30), book.Home(plan, 1));
        Assert.Null(book.Home(plan, 0.6));
        Assert.Null(book.LooksFrom(plan, 0.6));
        // A base was built there: the next spots, and after the last one never again.
        book.GiveUp(plan.Square);
        Assert.Null(book.Home(plan, 1));
        Assert.Equal(4, book.LooksFrom(plan, 1));
        book.Found(plan.Square, new WorldPosition(10, 20, 30), 1, WildNumbers.Spots);
        book.GiveUp(plan.Square);
        Assert.Null(book.LooksFrom(plan, 1));
    }

    /// <summary>Once the whole map was counted some animals got a higher chance than they were first given (lab/homes_worlds.py). In a world that knows its homes already nobody loses one, and a square that had nothing with the lower
    /// chance is looked through once more. So a chance may go up and never down.</summary>
    [Theory, InlineData("fox", 0.35), InlineData("turtle", 0.35), InlineData("croc", 1)]
    public void AHigherChanceTakesNobodysHome(string key, double before)
    {
        var life = Mounts.Find(key)!.Wild!;
        Assert.True(life.Chance > before);
        // Nor does one in a land it now likes less than another.
        Assert.All(Enum.GetValues<Biome>().Where(land => life.Likes(land) > 0), land => Assert.True(life.Chance * life.Likes(land) >= before, $"{land}"));
        foreach (var share in new[] { 0.3, 0.6, 1 })
        {
            var (old, now) = (share * before, Math.Min(1, share * life.Chance));
            foreach (var plan in from x in Enumerable.Range(0, 27) from z in Enumerable.Range(0, 27) select HerdPlan.Of(5, new(x, z, life.Map)))
            {
                var book = new HerdBook(new WildRecord { World = 5 });
                if (plan.Luck < old)
                {
                    book.Found(plan.Square, new WorldPosition(10, 20, 30), 1, 4);
                    Assert.Equal(new WorldPosition(10, 20, 30), book.Home(plan, now));
                    Assert.Null(book.LooksFrom(plan, now));
                    book.Nothing(plan.Square, old);
                }
                Assert.Equal(plan.Luck < now && (now > old || plan.Luck >= old) ? 0 : null, book.LooksFrom(plan, now));
            }
        }
    }

    /// <summary>A world whose every square has been looked at and has lost horses.</summary>
    [Fact]
    public void AWholeMapIsSmallInTheSave()
    {
        var book = new HerdBook(new WildRecord { World = 5 });
        foreach (var plan in Map(5))
        {
            if (plan.Luck > 0.6) book.Nothing(plan.Square, 0.6);
            else book.Found(plan.Square, new WorldPosition(1234.5678, 834.25, 9876.54321), 1, 4);
            if (plan.Luck < 0.1) book.Lose(plan, plan.Horse(0, 0, Five));
        }
        Assert.InRange(JsonSerializer.Serialize(book.Record).Length, 10_000, 90_000);
    }

    // -------------------------------------------------------------------------------------------------------- the spot

    private sealed class Land : ISpotHost
    {
        internal Func<Flat, double> Height = _ => 800;
        /// <summary>Rock is ground for one that makes do, where nothing grows for anybody.</summary>
        internal Func<Flat, bool> Bare = _ => false, Rock = _ => false, Wet = _ => false, Used = _ => false;
        internal Biome? In;
        internal Func<Flat, double> Liked = _ => 1;
        internal int Looks, Unloaded;
        /// <summary>The world comes as in the game (lab 23): each question loads one more piece of 8 m, from the top down.</summary>
        internal bool Loads;
        internal Func<Flat, bool> NeverThere = _ => false;
        internal Action<Flat, double> Hears = (_, _) => { };
        private readonly HashSet<(Flat, int)> _there = [];

        public double Likes(Flat at, WildLife life) => Liked(at);
        public Biome? BiomeAt(Flat at) => In;
        public bool Taken(Flat at, WildLife life) => Used(at);
        public (Probe Found, WorldPosition At, bool Earth) Top(Flat at, double from, double down, WildLife life, MakesDo? makesDo = null)
        {
            Looks++;
            Hears(at, from);
            Assert.InRange(down, 1, Queries.MaxRayLength);
            if (Unloaded > 0 && Unloaded-- > 0 || NeverThere(at)) return (Probe.Later, default, false);
            var y = Height(at);
            for (var piece = (int)Math.Floor(from / 8); Loads && piece >= Math.Floor(Math.Max(from - down, Math.Min(y, from)) / 8); piece--)
                if (_there.Add((at, piece))) return (Probe.Later, default, false);
            if (y >= from) return (Probe.No, new(at.X, from, at.Z), false);
            return y >= from - down ? (Probe.Yes, new(at.X, y, at.Z), !Bare(at) && (makesDo is not null || !Rock(at))) : (Probe.No, default, false);
        }
        public bool Water(WorldPosition at) => Wet(Flat.Of(at));
        public double? Depth(WorldPosition ground) => Wet(Flat.Of(ground)) ? 2 : 0;
    }

    private static (SpotSearch Search, int Steps) Look(Land land, HerdPlan plan, double chance = 1)
    {
        var search = new SpotSearch(plan, chance);
        for (var step = 1; step <= 2000; step++)
        {
            Assert.InRange(search.Step(land, WildNumbers.LooksPerStep), 0, WildNumbers.LooksPerStep);
            if (search.Over) return (search, step);
        }
        throw new InvalidOperationException("The search never ends.");
    }

    [Fact]
    public void AMeadowIsFoundWithAFewLooksInEachStep()
    {
        var plan = HerdPlan.Of(11, new(4, 4));
        var land = new Land { Unloaded = 10 };
        var (search, steps) = Look(land, plan);
        Assert.Equal(plan.Spots().First(), Flat.Of(search.Found!.Value));
        // The middle from the top of the world down, and once everything around it; what isn't there yet again.
        Assert.InRange(land.Looks, 25 + 10, WildNumbers.SkyPieces + 24 + 10);
        Assert.InRange(steps, 3, 12);
    }

    [Fact]
    public void NoHerdOnASlopeInWaterOnRockOrBesideABase()
    {
        var plan = HerdPlan.Of(11, new(4, 4));
        var first = plan.Spots().First();
        bool Near(Flat at) => at.To(first) < 40;
        Land[] lands =
        [
            new() { Height = at => Near(at) ? 800 + (at.X - first.X) * 0.5 : 800 },
            new() { Height = at => Near(at) && at.X > first.X ? 820 : 800 },                        // a cliff through the middle
            new() { Bare = Near },
            new() { Wet = at => at.To(first) < 5 },
            new() { Used = Near },
            new() { Liked = at => Near(at) ? 0 : 1 },
        ];
        Assert.All(lands, land => Assert.Equal(plan.Spots().ElementAt(1), Flat.Of(Look(land, plan).Search.Found!.Value)));

        // A hillock, a few stones and a gentle slope are a meadow all the same.
        Assert.Equal(first, Flat.Of(Look(new Land { Height = at => 800 + (at.Z - first.Z) * 0.2, Bare = at => at.To(first) < 9 && at.X >= first.X }, plan).Search.Found!.Value));
    }

    /// <summary>The animals of the snow and of the desert, in a square of theirs: hardly any of it is a meadow (end lab of 12-25: 1 square of 21 and none of 32, and no server ever had a wild leopard or a
    /// white fox).</summary>
    private static HerdPlan InAHardLand(string animal) => HerdPlan.Of(11, new(20, 16, Mounts.Find(animal)!.Wild!.Map));

    [Theory]
    [InlineData("leopard", Biome.ColdHeights, Biome.Wetland)]
    [InlineData("fox", Biome.ColdHeights, Biome.Wetland)]
    [InlineData("scorpion", Biome.Desert, Biome.ColdHeights)]
    public void InAHardLandTheyMakeDoWithSteepRock(string animal, Biome hard, Biome elsewhere)
    {
        var plan = InAHardLand(animal);
        Land Hill(double rises, Biome? land = null) => new() { In = land ?? hard, Rock = _ => true, Height = at => 1500 + (at.X - 20 * WildNumbers.Square) * rises };
        Assert.Equal(plan.Spots().First(), Flat.Of(Look(Hill(0.45), plan).Search.Found!.Value));
        // No animal has its home on a wall of rock, nor on ice.
        Assert.Null(Look(Hill(0.6), plan).Search.Found);
        var ice = Hill(0);
        ice.Bare = _ => true;
        Assert.Null(Look(ice, plan).Search.Found);
        // The red fox has its meadows in the jungle, and the horse is no animal of the rocks, wherever it is.
        Assert.Null(Look(Hill(0.45, elsewhere), plan).Search.Found);
        Assert.Null(Look(Hill(0.45), HerdPlan.Of(11, new(20, 16))).Search.Found);
    }

    /// <summary>Wherever one has lived so far it lives on, in a new world too: a meadow goes before all rock, and be it the last of its square's spots.</summary>
    [Theory]
    [InlineData("leopard", Biome.ColdHeights)]
    [InlineData("fox", Biome.ColdHeights)]
    [InlineData("scorpion", Biome.Desert)]
    public void AMeadowInAHardLandGoesBeforeAllRock(string animal, Biome hard)
    {
        var plan = InAHardLand(animal);
        // The last one none of the others lies near.
        var meadow = Enumerable.Range(0, WildNumbers.Spots).Last(i => plan.Spots().Where((_, other) => other != i).All(other => other.To(plan.Spots().ElementAt(i)) > 60));
        Assert.True(meadow > 0);
        var at = plan.Spots().ElementAt(meadow);
        var land = new Land { In = hard, Rock = spot => spot.To(at) > 30, Height = _ => 1500 };
        var (search, _) = Look(land, plan);
        Assert.Equal((at, meadow), (Flat.Of(search.Found!.Value), search.At));

        // A base is built there: now the rock has its turn, from the first spot on, and that one is given up as well some day.
        var book = new HerdBook(new WildRecord { World = 11 });
        book.Found(plan.Square, search.Found!.Value, 1, search.At + 1);
        book.GiveUp(plan.Square);
        var next = new SpotSearch(plan, 1, book.LooksFrom(plan, 1)!.Value);
        for (var step = 0; step < 2000 && !next.Over; step++) next.Step(land, WildNumbers.LooksPerStep);
        Assert.Equal((plan.Spots().First(), WildNumbers.Spots), (Flat.Of(next.Found!.Value), next.At));
        book.Found(plan.Square, next.Found!.Value, 1, 2 * WildNumbers.Spots);
        book.GiveUp(plan.Square);
        Assert.Null(book.LooksFrom(plan, 1));
    }

    /// <summary>A world from before that: what stands there stays, and every square without a home is looked through again.</summary>
    [Fact]
    public void AnOlderWorldKeepsItsHomesAndLooksAgainWhereItFoundNone()
    {
        var (home, none) = (HerdPlan.Of(5, new(20, 16, "leopard")), HerdPlan.Of(5, new(21, 16, "leopard")));
        var book = new HerdBook(new WildRecord { World = 5 });
        book.Record.Herds[HerdBook.Key(home.Square)] = new() { Rules = 3, X = 7786, Y = 1604, Z = 6350, Likes = 1, Tried = 4 };
        book.Record.Herds[HerdBook.Key(none.Square)] = new() { Rules = 3, None = true, Chance = 1, Tried = WildNumbers.Spots };
        Assert.Null(book.LooksFrom(home, 1));
        Assert.Equal(new WorldPosition(7786, 1604, 6350), book.Home(home, 1));
        Assert.Equal(0, book.LooksFrom(none, 1));
    }

    /// <summary>Up to 12-23 the ground was looked for from 120 m above a player to 120 m below them. Whoever looked down from a mountain, or flew, had each place
    /// in the valley struck off, and the world kept that (labs 17, 19 and 22). And the snow of the Albaneve Summits lies above the height it is looked for from at first.</summary>
    [Theory]
    [InlineData(40)]
    [InlineData(640)]
    [InlineData(842)]
    [InlineData(1078)]
    [InlineData(1190)]
    [InlineData(1249.9)]
    [InlineData(1250)]
    [InlineData(1251)]
    [InlineData(1700)]
    [InlineData(2419)]
    public void AMeadowIsFoundHoweverHighItLies(double height)
    {
        var plan = HerdPlan.Of(11, new(4, 4));
        foreach (var loads in new[] { false, true })
        {
            var (search, _) = Look(new Land { Height = _ => height, Loads = loads }, plan);
            Assert.Equal(plan.Spots().First(), Flat.Of(search.Found!.Value));
            Assert.Equal(height, search.Found!.Value.Y);
        }
    }

    /// <summary>A steep mountain, and a meadow in the valley beside it: the height the last spot was looked for from is not the next one's.</summary>
    [Fact]
    public void AfterAMountainTheNextSpotIsLookedForFromBelowAgain()
    {
        var plan = HerdPlan.Of(11, new(4, 4));
        var first = plan.Spots().First();
        var asked = new List<double>();
        var land = new Land { Height = at => at.To(first) < 40 ? 1600 + (at.X - first.X) : 700 };
        land.Hears = (at, from) => { if (at.To(first) >= 40) asked.Add(from); };
        var (search, _) = Look(land, plan);
        Assert.Equal(plan.Spots().ElementAt(1), Flat.Of(search.Found!.Value));
        Assert.Equal(WildNumbers.SkyTop, asked.Max());
    }

    /// <summary>Each look has to be asked for piece by piece until it answers. One after the other, five times a second and from 120 m up, a single spot took over two minutes, and no
    /// herd ever came by itself.</summary>
    [Fact]
    public void GroundThatHasToLoadIsThereInAFewSeconds()
    {
        var plan = HerdPlan.Of(11, new(4, 4));
        var (search, steps) = Look(new Land { Loads = true, Height = _ => 842 }, plan);
        Assert.Equal(plan.Spots().First(), Flat.Of(search.Found!.Value));
        Assert.InRange(steps, 10, 40);
        // And a whole square of bad ones in about fifteen seconds.
        var first = plan.Spots().Last();
        (search, steps) = Look(new Land { Loads = true, Height = at => at.To(first) < 40 ? 842 : 842 + 0.6 * (at.X + at.Z) % 60 }, plan);
        Assert.InRange(steps, 20, 450);
    }

    [Fact]
    public void ASpotThatNeverLoadsKeepsNobodyFromTheNextOne()
    {
        var plan = HerdPlan.Of(11, new(4, 4));
        var first = plan.Spots().First();
        var land = new Land { NeverThere = at => at.To(first) < 40 };
        var (search, _) = Look(land, plan);
        Assert.Equal((plan.Spots().ElementAt(1), 1), (Flat.Of(search.Found!.Value), search.At));
        // It isn't struck off: it is asked again after the others.
        land = new Land { NeverThere = at => at.To(first) < 40, Liked = at => at == first ? 1 : 0 };
        var waits = new SpotSearch(plan, 1);
        for (var step = 0; step < 1000; step++) waits.Step(land, WildNumbers.LooksPerStep);
        Assert.False(waits.Over);
        land.NeverThere = _ => false;
        for (var step = 0; step < 100 && !waits.Over; step++) waits.Step(land, WildNumbers.LooksPerStep);
        Assert.Equal((first, 0), (Flat.Of(waits.Found!.Value), waits.At));
    }

    [Fact]
    public void ALandWithoutMeadowsHasNoHerdAndIsAskedNothing()
    {
        var land = new Land { Liked = _ => 0 };
        var (search, steps) = Look(land, HerdPlan.Of(11, new(4, 4)));
        Assert.Null(search.Found);
        Assert.Equal((0, 1), (land.Looks, steps));
    }

    [Fact]
    public void MoreHerdsOnAServerKeepTheOnesThatWereThere()
    {
        var plans = Map(21).ToArray();
        bool Has(HerdPlan plan, double chance) => Look(new Land(), plan, chance).Search.Found is not null;
        var few = plans.Where(p => Has(p, 0.3)).ToArray();
        var some = plans.Where(p => Has(p, 0.6)).ToArray();
        Assert.All(few, plan => Assert.Contains(plan, some));
        Assert.InRange(few.Length, 676 * 0.25, 676 * 0.35);
        Assert.InRange(some.Length, 676 * 0.54, 676 * 0.66);
        Assert.Equal(676, plans.Count(p => Has(p, 1)));
        Assert.Equal(0, plans.Count(p => Has(p, 0)));
    }

    /// <summary>The spot turned out to be bad: the search goes on behind it.</summary>
    [Fact]
    public void ASearchGoesOnWhereTheLastOneEnded()
    {
        var plan = HerdPlan.Of(11, new(4, 4));
        var search = new SpotSearch(plan, 1, from: 1);
        while (!search.Over) search.Step(new Land(), 4);
        Assert.Equal((plan.Spots().ElementAt(1), 1), (Flat.Of(search.Found!.Value), search.At));
        var none = new SpotSearch(plan, 1, from: WildNumbers.Spots);
        Assert.Null(none.Next(new Land()));
        Assert.True(none.Over);
    }

    [Fact]
    public void FoodIsNamedOnceAndSweetFoodIsWorthMore()
    {
        Assert.Equal(TheWild.Food.Count, TheWild.Food.Select(f => f.Item).Distinct().Count());
        Assert.Equal((1.0, 1.5, 0.0), (TheWild.WorthOf(2435149273), TheWild.WorthOf(1800945978), TheWild.WorthOf(1)));
        Assert.Equal(0, TheWild.Likes(null));
        Assert.Equal(0, TheWild.Likes(Biome.TallTrees));
    }
}
