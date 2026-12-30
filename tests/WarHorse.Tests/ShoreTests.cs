// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the test has stepped until it was
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where one lives that is at home at the water (src/Wild/Shore.cs, src/Mounts/WildWaters.cs): one at the edge with deep water beside it, one that floats in the shallows.</summary>
public sealed class ShoreTests : IDisposable
{
    private const double Level = 800;
    private readonly List<IDisposable> _lives = [];

    // The last first: each puts back what was there before it.
    public void Dispose()
    {
        for (var i = _lives.Count - 1; i >= 0; i--) _lives[i].Dispose();
    }

    /// <summary>A leopard that lives at the water: the numbers are what counts here, not whose they are.</summary>
    private WildLife Life(double least, double most, (double Within, double Deep)? beside)
    {
        _lives.Add(WildCat.Lives(herds =>
        {
            foreach (var none in new[] { "hunts", "runs", "makes_do" }) herds.Remove(none);
            // Out of a gallop she springs at nobody then either.
            var springs = herds.Root["made"]!["springs"]!.AsObject();
            foreach (var spring in springs.Select(s => s.Key).Where(key => key.StartsWith("pounce_run", StringComparison.Ordinal)).ToArray()) springs.Remove(spring);
            herds["waters"] = new JsonObject { ["depth"] = new JsonArray(least, most) };
            if (beside is { } deep) herds["waters"]!["beside"] = new JsonArray(deep.Within, deep.Deep);
        }));
        return WildCat.Life;
    }

    private WildLife AtTheEdge() => Life(0, 0.35, (12, 2.5));
    private WildLife InTheShallows() => Life(0.8, 1.1, null);

    /// <summary>Ground with one sheet of water over all of it that lies lower than <see cref="Level"/>.</summary>
    private sealed class Land(Func<Flat, double> height) : ISpotHost
    {
        internal double Of(Flat at) => height(at);
        internal Func<Flat, bool> Used = _ => false, NeverThere = _ => false;
        /// <summary>Where the ground is tar: a material, and no water.</summary>
        internal Func<Flat, bool> Pool = _ => false;
        internal int Asked;
        private readonly HashSet<(Flat, int)> _there = [];

        public double Likes(Flat at, WildLife life) => 1;
        public bool Taken(Flat at, WildLife life) => Used(at);
        public bool Water(WorldPosition at) => at.Y < Level - 0.5;
        public double? Depth(WorldPosition ground) => Math.Clamp(Level - ground.Y, 0, 4);
        public bool Tar(WorldPosition ground, WildLife life) => life.Waters?.Tar is not null && Pool(Flat.Of(ground));

        /// <summary>As in the game: each question loads one more piece of 8 m, from the top down.</summary>
        public (Probe Found, WorldPosition At, bool Earth) Top(Flat at, double from, double down, WildLife life, MakesDo? makesDo = null)
        {
            Asked++;
            if (NeverThere(at)) return (Probe.Later, default, false);
            var y = height(at);
            for (var piece = (int)Math.Floor(from / 8); piece >= Math.Floor(Math.Max(from - down, Math.Min(y, from)) / 8); piece--)
                if (_there.Add((at, piece))) return (Probe.Later, default, false);
            return y >= from ? (Probe.No, new(at.X, from, at.Z), false) : y >= from - down ? (Probe.Yes, new(at.X, y, at.Z), true) : (Probe.No, default, false);
        }
    }

    /// <summary>A round lake: so many metres from the middle to the shore, the ground falling so much a metre, no deeper than told.</summary>
    private static Func<Flat, double> Lake(double shore, double falls, double deepest = 20) => at => Level + Math.Max((at.To(new(0, 0)) - shore) * falls, -deepest);

    private static (Shore? Home, int Steps) Walk(Land land, Flat from, WildLife life)
    {
        var walk = new ShoreWalk(new(from.X, Height(land, from, life), from.Z), life);
        for (var step = 1; step <= 2000; step++)
        {
            var (left, asked) = (WildNumbers.LooksPerStep, land.Asked);
            var answer = walk.Step(land, ref left);
            Assert.InRange(left, 0, WildNumbers.LooksPerStep);
            Assert.Equal(WildNumbers.LooksPerStep - left, land.Asked - asked);
            if (answer != Probe.Later) return (walk.Found, step);
        }
        throw new InvalidOperationException("The search never ends.");
    }

    private static double Height(Land land, Flat at, WildLife life)
    {
        for (var ask = 0; ask < 2000; ask++)
            if (land.Top(at, 1000, 400, life) is { Found: Probe.Yes } top) return top.At.Y;
        throw new InvalidOperationException("no ground there");
    }

    [Theory]
    [InlineData(150, 0.12)]
    [InlineData(90, 0.35)]
    [InlineData(20, 0.35)]
    [InlineData(5, 0.5)]
    public void One_that_needs_deep_water_lies_at_the_edge_with_its_back_to_it(double from, double falls)
    {
        // Out of the hills around it, and out of the middle of the lake.
        var land = new Land(Lake(60, falls));
        var (home, _) = Walk(land, new(from, 30), falls < 0.21 ? Life(0, 0.35, (24, 2.5)) : AtTheEdge());
        Assert.NotNull(home);
        Assert.InRange(Level - home!.Home.Y, -0.3, 0.35);
        Assert.InRange(Level - home.Deep!.Value.Y, 2.5, 20);
        // The land is on the far side from the middle.
        Assert.InRange(Math.Abs(Handling.Off(home.Faces, new Flat(0, 0).Toward(Flat.Of(home.Home)))), 0, 8);
    }

    [Theory]
    [InlineData(80, 20)]
    [InlineData(80, 1)]
    [InlineData(0, 20)]
    public void One_that_floats_lies_where_somebody_can_still_stand(double from, double deepest)
    {
        var (home, _) = Walk(new(Lake(60, 0.2, deepest)), new(from, 0), InTheShallows());
        Assert.NotNull(home);
        Assert.InRange(Level - home!.Home.Y, 0.8, 1.1);
        Assert.Null(home.Deep);
    }

    [Fact]
    public void No_home_where_there_is_no_water_or_only_a_puddle()
    {
        Assert.Null(Walk(new(static at => Level + 5 + at.X * 0.001), new(0, 0), AtTheEdge()).Home);
        Assert.Null(Walk(new(Lake(60, 0.3, 1)), new(80, 0), AtTheEdge()).Home);
        Assert.Null(Walk(new(Lake(60, 0.3, 0.4)), new(80, 0), InTheShallows()).Home);
    }

    [Fact]
    public void A_wall_down_into_the_water_is_no_shore()
    {
        var quay = new Land(static at => at.To(new(0, 0)) < 60 ? Level - 5 : Level + 3 + at.To(new(0, 0)) * 0.02);
        Assert.Null(Walk(quay, new(90, 0), AtTheEdge()).Home);
    }

    /// <summary>A pool of the game: a metre of water, and round it a bank of so many metres that goes up within two of them, but for a ramp there may be (isle-1: before one head the bank was 2.7 m high, and nobody could
    /// stand anywhere to feed it).</summary>
    [Theory]
    [InlineData(2.7, null, false)]
    [InlineData(2.7, 0, true)]
    [InlineData(2.7, 45, true)]
    [InlineData(2.7, -90, true)]
    [InlineData(1.4, null, true)]
    public void One_that_is_fed_lies_where_somebody_can_stand_before_it(double bank, int? ramp, bool lives)
    {
        var life = Mounts.Of("turtle-moss").Wild!;
        var home = new Flat(0, 0);
        double Height(Flat at)
        {
            var far = at.To(home);
            var low = ramp is { } way && far > 0 && Math.Abs(Handling.Off(home.Toward(at), way)) < 24;
            return Level - 0.95 + (low ? far * 0.2 : Math.Clamp((far - 0.5) / 1.5, 0, 1) * bank);
        }
        var (land, shore, answer) = (new Land(Height), new Shore(new(0, (float)Height(home), 0), life), Probe.Later);
        for (var step = 0; step < 500 && answer == Probe.Later; step++)
        {
            var left = WildNumbers.LooksPerStep;
            answer = shore.Look(land, ref left);
        }
        Assert.Equal(lives ? Probe.Yes : Probe.No, answer);
        if (lives) Assert.InRange(Height(life.Islands!.Meal.Before(home, shore.Faces).At) - Height(home), 0, life.Waters!.Before);
    }

    /// <summary>What comes for a turtle comes on foot. A lake with a way in from the land is a home, also a crooked one and one of which only a side is open; one in a pit with a wall round it is none: there it would be
    /// won without a fight.</summary>
    [Theory]
    // Walls: from so many metres on, so high, and open within so many degrees round this way; less than 0: nowhere.
    [InlineData(0, 0, 0, 0, true)]
    [InlineData(9, 6, 0, -1, false)]
    [InlineData(9, 6, 0, 25, true)]
    [InlineData(9, 6, 50, 25, true)]
    [InlineData(9, 6, 180, 25, false)]
    [InlineData(9, -5, 0, -1, false)]
    public void One_that_enemies_come_for_lies_where_they_can_walk_to_it(double wall, double high, double open, double wide, bool lives)
    {
        var life = Mounts.Of("turtle-moss").Wild!;
        var home = new Flat(0, 0);
        double Height(Flat at)
        {
            var far = at.To(home);
            var ground = Level - 0.95 + at.Z * 0.12;
            return wall > 0 && far > wall && Math.Abs(Handling.Off(home.Toward(at), open)) > wide ? ground + high : ground;
        }
        var (land, shore, answer) = (new Land(Height), new Shore(new(0, (float)Height(home), 0), life), Probe.Later);
        for (var step = 0; step < 1000 && answer == Probe.Later; step++)
        {
            var left = WildNumbers.LooksPerStep;
            answer = shore.Look(land, ref left);
        }
        Assert.Equal(lives ? Probe.Yes : Probe.No, answer);
        if (!lives) return;
        Assert.NotEmpty(shore.WaysIn);
        // Dry ground at the end of each of them, and in the open.
        Assert.All(shore.WaysIn, way => Assert.InRange(Height(home.Along(way, life.Waters!.Lands)), Level, Level + 5));
        if (wall > 0) Assert.All(shore.WaysIn, way => Assert.InRange(Math.Abs(Handling.Off(way, open)), 0, wide));
    }

    [Fact]
    public void Nobody_moves_in_beside_a_base()
    {
        var land = new Land(Lake(60, 0.35)) { Used = static at => at.X > 0 };
        Assert.Null(Walk(land, new(90, 0), AtTheEdge()).Home);
        Assert.NotNull(Walk(land, new(-90, 0), AtTheEdge()).Home);
    }

    /// <summary>A crocodile, for which tar is water.</summary>
    private WildLife InTheTar()
    {
        _lives.Add(WildCroc.Lives());
        return WildCroc.Life;
    }

    /// <summary>A pool of tar: so many metres from the middle to its edge, level, and the bank round it goes up so much a metre.</summary>
    private static Land Pool(double edge, double bank) => new(at => Level + 5 + Math.Max(0, (at.To(new(0, 0)) - edge) * bank)) { Pool = at => at.To(new(0, 0)) < edge };

    [Theory]
    [InlineData(20, 0.3)]
    [InlineData(9, 0.2)]
    [InlineData(45, 0.08)]
    public void In_tar_it_lies_out_in_the_pool_and_looks_to_the_bank(double edge, double bank)
    {
        var life = InTheTar();
        var land = Pool(edge, bank);
        var home = Walk(land, new(edge + 14, 3), life).Home;
        Assert.NotNull(home);
        Assert.True(home!.InTar);
        var at = Flat.Of(home.Home);
        Assert.InRange(edge - at.To(new(0, 0)), life.Waters!.Tar!.Home - 1, life.Waters.Tar.Home + 1.5);
        Assert.Equal(Level + 5, home.Home.Y, 3);
        // It looks out of the pool, and has the pool behind it.
        Assert.InRange(Math.Abs(Handling.Off(home.Faces, new Flat(0, 0).Toward(at))), 0, 30);
        Assert.NotNull(home.Deep);
        Assert.True(land.Pool(Flat.Of(home.Deep!.Value)));
    }

    [Fact]
    public void In_tar_any_bank_will_do_that_has_open_tar_across_from_it()
    {
        // A hole of tar with one arm to the west, and the highest banks beside that arm: uphill there is no tar behind it.
        var life = InTheTar();
        var home = new WorldPosition(1300, Level + 5, 1250);
        double Way(Flat at) => Math.Abs(Handling.Off(Flat.Of(home).Toward(at), 270));
        bool Tar(Flat at) => Flat.Of(home).To(at) < 3 || Way(at) < 20;
        var land = new Land(at => home.Y + (Tar(at) ? 0 : Way(at) < 60 ? 4.5 : 0.2)) { Pool = Tar };
        Assert.Equal(Probe.No, Looked(false).Fits);
        var (fits, shore) = Looked(true);
        Assert.Equal(Probe.Yes, fits);
        Assert.InRange(Way(Flat.Of(shore.Deep!.Value)), 0, 1);
        Assert.InRange(Math.Abs(Handling.Off(shore.Faces, 270)), 90, 180);
        Assert.False(Tar(Flat.Of(home).Along(shore.Faces, 6)));

        (Probe Fits, Shore Shore) Looked(bool tar)
        {
            var shore = new Shore(home, life) { InTar = tar };
            for (var step = 0; step < 100; step++)
            {
                var left = WildNumbers.LooksPerStep;
                if (shore.Look(land, ref left) is var fits && fits != Probe.Later) return (fits, shore);
            }
            return (Probe.Later, shore);
        }
    }

    [Fact]
    public void Tar_is_nothing_to_one_that_isnt_at_home_in_it()
    {
        Assert.Null(Walk(Pool(20, 0.3), new(34, 3), AtTheEdge()).Home);
    }

    [Fact]
    public void Tar_under_a_wall_is_no_shore()
    {
        var life = InTheTar();
        Assert.Null(Walk(new(at => at.To(new(0, 0)) < 20 ? Level + 5 : Level + 12) { Pool = at => at.To(new(0, 0)) < 20 }, new(26, 3), life).Home);
    }

    /// <summary>The same crocodile, with places that are known to be good.</summary>
    private WildLife Knowing(params (double X, double Z)[] places)
    {
        _lives.Add(WildCroc.Lives(herds => herds["waters"]!["known"] = new JsonArray([.. places.Select(at => (JsonNode)new JsonArray(at.X, at.Z))])));
        return WildCroc.Life;
    }

    [Fact]
    public void A_place_that_is_known_to_be_good_comes_first_and_it_lies_right_there()
    {
        var middle = new Flat(1300, 1250);
        var life = Knowing((1300, 1267), (1500, 1300), (4000, 1250));
        var plan = HerdPlan.Of(5, new(3, 3, life.Map));
        Assert.Equal([new(1300, 1267), new(1500, 1300)], plan.Spots().Take(2));
        Assert.Equal(WildNumbers.Spots + 2, plan.Spots().Count());
        Assert.Equal(WildNumbers.Spots + 2, HerdPlan.SpotsOf(plan.Square));
        Assert.Equal(WildNumbers.Spots, HerdPlan.SpotsOf(new(3, 3)));
        // It is one pool of twenty metres in 150,000 square metres, in a hollow: from anywhere else the way there would be luck.
        var pool = new Land(at => Level + Math.Clamp((at.To(middle) - 20) * 0.2, 0, 4)) { Pool = at => at.To(middle) < 20 };
        Assert.InRange(Flat.Of(Searched(pool, plan).Found!.Value).To(new(1300, 1267)), 0, 1);
        // Somebody built there, and the next one is dry by now: neither is its home.
        pool.Used = at => at.To(middle) < 25;
        Assert.False(Searched(pool, plan).Found is { } other && Flat.Of(other).To(middle) < 25);
    }

    private static SpotSearch Searched(Land land, HerdPlan plan)
    {
        var search = new SpotSearch(plan, 1);
        for (var step = 0; step < 20000 && !search.Over; step++) Assert.InRange(search.Step(land, WildNumbers.LooksPerStep), 0, WildNumbers.LooksPerStep);
        Assert.True(search.Over);
        return search;
    }

    /// <summary>A lake can lie within the reach of a place somebody only discovers from there. A home that was picked by hand keeps off its middle, any other off all of it.</summary>
    [Fact]
    public void A_place_that_is_known_only_keeps_off_the_middle_of_a_village()
    {
        Assert.Equal(145, LiveWild.Around(120, false));
        Assert.Equal(40, LiveWild.Around(120, true));
        Assert.Equal(LiveWild.Around(8, false), LiveWild.Around(8, true));
    }

    [Fact]
    public void Two_of_the_same_dont_live_side_by_side()
    {
        // Two squares meet in the pool, and each knows a good place in it.
        var middle = new Flat(4 * WildNumbers.Square, 1340);
        var life = Knowing((middle.X - 17, middle.Z), (middle.X + 17, middle.Z), (middle.X + 195, middle.Z));
        var land = new Land(at => Level + Math.Clamp((Math.Min(at.To(middle), at.To(new(middle.X + 212, middle.Z))) - 20) * 0.2, 0, 4)) { Pool = at => Math.Min(at.To(middle), at.To(new(middle.X + 212, middle.Z))) < 20 };
        var wild = new FakeWild { Land = at => (Probe.Yes, new(at.X, land.Of(at), at.Z), true), Deep = static _ => 0, Pool = land.Pool };
        wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        var ann = new EntityId(16);
        wild.World.Characters[ann] = new CharacterKey(5, Guid.NewGuid());
        wild.Players[ann] = new(ann, 1, new(middle.X - 5, Level, middle.Z + 30));
        var herds = new WildHerds(wild, wild.World, null!);
        HerdSquare one = new(3, 3, life.Map), two = new(4, 3, life.Map);
        for (ulong step = 1; step < 6000 && !(HerdBook.Stands(wild.Notes.Find(one)) && HerdBook.Stands(wild.Notes.Find(two))); step++) herds.Tick(new SaddleTick(step, 1 / 30.0));
        var (first, second) = (wild.Notes.Find(one)!, wild.Notes.Find(two)!);
        Assert.True(HerdBook.Stands(first) && HerdBook.Stands(second));
        Assert.InRange(new Flat(first.X, first.Z).To(new(second.X, second.Z)), WildNumbers.ShoreApart, 1000);
    }

    /// <summary>An admin's one goes to the nearest place that is known to be good, though the pool lies higher than they stand; to the next where somebody has built or one lies already; and without
    /// any near to the nearest pool, as before.</summary>
    [Theory]
    [InlineData(90, 0, false, 90), InlineData(90, 1, false, -120), InlineData(90, 0, true, -120), InlineData(150, 2, false, 0)]
    public void An_admins_one_goes_to_a_place_that_is_known(double near, int built, bool lies, double at)
    {
        var middle = new Flat(1300, 1250);
        Flat[] pools = [middle, new(middle.X + near, middle.Z), new(middle.X - 120, middle.Z)];
        _ = Knowing((pools[1].X, pools[1].Z + 17), (pools[2].X, pools[2].Z + 17));
        double To(Flat place) => pools.Min(pool => pool.To(place));
        var land = new Land(place => Level + (Math.Abs(place.X - middle.X) > 45 ? 9 : 0) + Math.Clamp((To(place) - 20) * 0.2, 0, 4)) { Pool = place => To(place) < 20 };
        var wild = new FakeWild { Land = place => (Probe.Yes, new(place.X, land.Of(place), place.Z), true), Deep = static _ => 0, Pool = land.Pool };
        wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        wild.Base = place => pools.Skip(1).Take(built).Any(pool => pool.To(place) < 25);
        var ann = new EntityId(16);
        wild.World.Characters[ann] = new CharacterKey(5, Guid.NewGuid());
        var stands = middle.Along(0, 26);
        wild.Players[ann] = new(ann, 1, new(stands.X, land.Of(stands), stands.Z));
        var herds = new WildHerds(wild, wild.World, null!);
        ulong step = 0;
        if (lies) Assert.InRange(Asks().X - middle.X, near - 1, near + 1);
        Assert.InRange(Asks().X - middle.X, at - 21, at + 21);

        Flat Asks()
        {
            var asked = herds.Visit(ann, 0, Mounts.Find(WildCroc.Key));
            for (var i = 0; i < 900 && !asked.IsCompleted; i++) herds.Tick(new SaddleTick(++step, 1 / 30.0));
            Assert.Equal((true, "admin/herd-water"), (asked.Result.Ok, asked.Result.Key));
            Assert.Equal(WildCroc.Key, asked.Result.About?.Key);
            return Flat.Of(herds.Freed.Last().Home);
        }
    }

    [Fact]
    public void The_places_known_for_the_crocodile_are_far_enough_apart()
    {
        var known = Mounts.Find("croc")!.Wild!.Waters!.Known;
        Assert.Equal(known.Count, known.Distinct().Count());
        // The first of each square is where it lives, as long as nobody builds there.
        var homes = known.GroupBy(at => HerdSquare.Of(at)).Select(square => square.First()).ToArray();
        Assert.InRange(homes.Length, 5, 30);
        for (var i = 0; i < homes.Length; i++)
            for (var k = 0; k < i; k++) Assert.InRange(homes[i].To(homes[k]), WildNumbers.ShoreApart, 10000);
    }

    [Fact]
    public void Ground_that_never_comes_ends_it()
    {
        var life = AtTheEdge();
        var walk = new ShoreWalk(new(0, Level, 0), life);
        var land = new Land(static _ => Level) { NeverThere = static _ => true };
        for (var step = 0; step < WildNumbers.AsksInVain - 1; step++)
        {
            var left = WildNumbers.LooksPerStep;
            Assert.Equal(Probe.Later, walk.Step(land, ref left));
        }
        var last = WildNumbers.LooksPerStep;
        Assert.Equal(Probe.No, walk.Step(land, ref last));
        Assert.True(walk.InVain);
    }

    [Fact]
    public void Shore_look_advances_through_all_points_and_times_out_under_small_budgets()
    {
        var life = AtTheEdge();
        List<Flat> seen = [];
        var land = new Land(Lake(60, 0.35))
        {
            NeverThere = at =>
            {
                var i = seen.IndexOf(at);
                if (i < 0)
                {
                    i = seen.Count;
                    seen.Add(at);
                }
                return i < WildNumbers.LooksPerStep;
            },
        };
        var shore = new Shore(new(60, Level, 0), life);
        var answer = Probe.Later;
        for (var step = 0; step < 3 * WildNumbers.AsksInVain && answer == Probe.Later; step++)
        {
            var left = WildNumbers.LooksPerStep;
            answer = shore.Look(land, ref left);
        }
        Assert.Equal(Probe.No, answer);
        Assert.True(shore.InVain);
        Assert.Equal(2 * Looks.Ways, seen.Count);

        // Even a smaller budget advances across steps and reaches the same silent-round timeout.
        HashSet<Flat> smallSeen = [];
        var stuck = new Land(static _ => Level) { NeverThere = at => { smallSeen.Add(at); return true; } };
        var small = new Shore(new(0, Level, 0), life);
        var smallSteps = 0;
        var smallAnswer = Probe.Later;
        for (var max = 5 * WildNumbers.AsksInVain; smallSteps < max && smallAnswer == Probe.Later; smallSteps++)
        {
            var left = 5;
            smallAnswer = small.Look(stuck, ref left);
        }
        Assert.Equal(Probe.No, smallAnswer);
        Assert.True(small.InVain);
        Assert.Equal(2 * Looks.Ways, smallSeen.Count);
        Assert.Equal(4 * WildNumbers.AsksInVain, smallSteps);
    }

    [Fact]
    public void Visit_switches_spots_or_gives_up_when_shore_ring_never_loads()
    {
        var middle = new Flat(1300, 1250);
        Flat[] pools = [new(middle.X + 90, middle.Z), new(middle.X - 120, middle.Z)];
        _ = Knowing((pools[0].X, pools[0].Z + 17), (pools[1].X, pools[1].Z + 17));
        double To(Flat place) => pools.Min(pool => pool.To(place));
        var land = new Land(place => Level + Math.Clamp((To(place) - 20) * 0.2, 0, 4)) { Pool = place => To(place) < 20 };
        var stuckSpot = new Flat(pools[0].X, pools[0].Z + 17);
        List<Flat> ring = [];
        var wild = new FakeWild
        {
            Land = place => (Probe.Yes, new(place.X, land.Of(place), place.Z), true),
            Deep = static _ => 0,
            Pool = land.Pool,
            Loads = place =>
            {
                if (place.To(stuckSpot) < 1 || place.To(stuckSpot) > 25) return false;
                var i = ring.IndexOf(place);
                if (i < 0)
                {
                    i = ring.Count;
                    ring.Add(place);
                }
                return i < WildNumbers.LooksPerStep;
            },
        };
        wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        var ann = new EntityId(16);
        wild.World.Characters[ann] = new CharacterKey(5, Guid.NewGuid());
        wild.Players[ann] = new(ann, 1, new(middle.X, land.Of(middle), middle.Z));
        var herds = new WildHerds(wild, wild.World, null!);
        ulong step = 0;

        var switched = herds.Visit(ann, 0, Mounts.Find(WildCroc.Key));
        for (var i = 0; i < 4 * WildNumbers.AsksInVain + 200 && !switched.IsCompleted; i++) herds.Tick(new SaddleTick(++step, 1 / 30.0));
        Assert.True(switched.IsCompleted);
        Assert.Equal((true, "admin/herd-water"), (switched.Result.Ok, switched.Result.Key));
        Assert.Equal(2 * Looks.Ways, ring.Count);
        Assert.InRange(herds.Freed.Last().Home.X - middle.X, -141, -99);

        ring.Clear();
        var gaveUp = herds.Visit(ann, 0, Mounts.Find(WildCroc.Key));
        for (var i = 0; i < 4 * WildNumbers.AsksInVain + 200 && !gaveUp.IsCompleted; i++) herds.Tick(new SaddleTick(++step, 1 / 30.0));
        Assert.True(gaveUp.IsCompleted);
        Assert.Equal((false, "admin/herd-no-water"), (gaveUp.Result.Ok, gaveUp.Result.Key));
        Assert.Equal(2 * Looks.Ways, ring.Count);
    }

    [Fact]
    public void A_square_of_the_map_with_a_lake_in_it_has_a_home_for_one()
    {
        var life = AtTheEdge();
        var plan = HerdPlan.Of(5, new(3, 3, life.Map));
        var middle = new Flat(3.5 * WildNumbers.Square, 3.5 * WildNumbers.Square);
        var land = new Land(at => Level + Math.Max((at.To(middle) - 70) * 0.3, -12));
        var search = new SpotSearch(plan, 1);
        for (var step = 0; step < 4000 && !search.Over; step++) Assert.InRange(search.Step(land, WildNumbers.LooksPerStep), 0, WildNumbers.LooksPerStep);
        Assert.NotNull(search.Found);
        Assert.InRange(Flat.Of(search.Found!.Value).To(middle), 68, 73);
    }

    [Fact]
    public void Its_body_comes_into_the_world_there_and_faces_the_land()
    {
        var life = AtTheEdge();
        var wild = new FakeWild { Land = at => (Probe.Yes, new(at.X, Lake(60, 0.35)(at), at.Z), true), Deep = static ground => Math.Clamp(Level - ground.Y, 0, 4) };
        wild.World.Water = static at => at.Y < Level - 0.5;
        wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        var ann = new EntityId(16);
        wild.World.Characters[ann] = new CharacterKey(5, Guid.NewGuid());
        wild.Players[ann] = new(ann, 1, new(95, Lake(60, 0.35)(new(95, 0)), 0));
        var herds = new WildHerds(wild, wild.World, null!);
        var asked = herds.Visit(ann, 0, Mounts.Find(WildCat.Key));
        for (ulong step = 1; step < 600 && wild.Born.Count == 0; step++) herds.Tick(new SaddleTick(step, 1 / 30.0));
        Assert.True(asked.Result.Ok);
        Assert.Equal("admin/herd-water", asked.Result.Key);
        var body = Assert.Single(wild.Bodies);
        Assert.InRange(Level - Assert.Single(wild.Born).Y, -0.3, 0.35);
        Assert.InRange(Math.Abs(Handling.Off(wild.World.Yaws[body], 90)), 0, 8);
    }
}
