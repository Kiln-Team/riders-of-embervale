// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Somebody's water plant on its way into its mouth, as <see cref="Feeding"/> does it.</summary>
internal sealed class FakeMorsel(uint from, double worth) : IFeeding
{
    internal int Started, Ended;
    internal WorldPosition Began;
    internal double BeganYaw;
    public uint From => from;
    public Fed Is { get; internal set; } = Fed.Ready;
    public bool Gave { get; private set; }
    public double Since { get; private set; }
    public double Worth => worth;

    public void Starts(WorldPosition animal, double yaw)
    {
        if (Is != Fed.Ready) return;
        (Is, Began, BeganYaw) = (Fed.Runs, animal, yaw);
        Started++;
    }

    public void Ends()
    {
        Is = Fed.Over;
        Ended++;
    }

    /// <summary>It leaves their hand at 1.42, and their clip is over at 4.5.</summary>
    internal void Step(double seconds)
    {
        if (Is is not (Fed.Runs or Fed.Given)) return;
        Since += seconds;
        if (Since >= 1.42 && Is == Fed.Runs) (Is, Gave) = (Fed.Given, true);
        if (Since >= 4.5) Is = Fed.Over;
    }
}

/// <summary>The game's enemies, as the test lets them live and come near.</summary>
internal sealed class FakeRaid : IRaid
{
    internal List<(string Kind, WorldPosition At)> Came { get; } = [];
    internal int Dead, Near;
    internal bool Gone;
    internal List<double> Reaches { get; } = [];
    public void Comes(string kind, WorldPosition at, double reach)
    {
        Came.Add((kind, at));
        Reaches.Add(reach);
    }
    public (int Alive, int Near) Count() => (Came.Count - Dead, Math.Min(Near, Came.Count - Dead));
    internal bool Ran;
    public void BreaksOff() => Gone = Ran = true;
    public void Dispose() => Gone = true;
}

/// <summary>A flat lake and its bank for the mind of one that lies like an island (src/Wild/Island/IslandMind.cs): what it said and asked for.</summary>
internal sealed class FakeIsland : IPlayHost
{
    internal bool Food = true, NoRaids;
    internal double Worth = 1;
    /// <summary>So far from the middle of the lake there is water.</summary>
    internal double Lake = 12;
    internal FakeMorsel? Meal;
    internal FakeRaid? Raid;
    internal List<(EntityId Player, string Line)> Told { get; } = [];
    internal List<string> Played { get; } = [];
    internal List<WildVisitor> GotOn { get; } = [];

    public (Probe Found, WorldPosition At) Ground(WorldPosition above, double down) => (Probe.Yes, above with { Y = 0 });
    public Probe Clear(WorldPosition from, WorldPosition to) => Probe.Yes;
    public bool Water(WorldPosition at) => Flat.Of(at).To(new(0, 0)) < Lake;
    public LeapAnswer Leap(in ProwlOrder order) => LeapAnswer.Refused;
    public void Says(Call call) { }
    public bool Carries(EntityId player) => Food;
    public void Harms(EntityId player, double share, double leaves) => Assert.Fail("it harms nobody");
    public void Strikes(EntityId player, double share, double leaves) => Assert.Fail("it strikes nobody");
    public void Hushes(EntityId player, double seconds) { }
    public void Tells(EntityId player, StableReply line) => Told.Add((player, line.Key));
    public IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within) => null;
    public void Plays(string cue, EntityId? at) => Played.Add(cue);
    public IFeeding Feeds(in WildVisitor who, MealLife how) => Meal = new(who.Id, Worth);
    public IRaid? Raids(EntityId feeder) => NoRaids ? null : Raid = new();
    public bool GetsOn(WildVisitor who)
    {
        GotOn.Add(who);
        return true;
    }
    public bool Won(WildVisitor who) => throw new InvalidOperationException("it is won by sitting on it");
}

/// <summary>The turtle without the game: it lies like an island, is fed until it wakes, hides while what has seen it is kept off, and trusts.</summary>
public sealed class IslandMindTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private static readonly EntityId Ann = new(500), Ben = new(501);

    private readonly IDisposable _lives = WildTurtle.Lives();
    private readonly FakeIsland _game = new();
    private IslandMind? _made;
    private WildVisitor _who = new(Ann, 5, new(0, 0, 3.9));
    private WildVisitor? _other;
    private WorldPosition _at;
    private double _yaw;
    private WildStep _last;

    public void Dispose() => _lives.Dispose();

    private static IslandLife Life => WildTurtle.Life.Islands!;
    private IslandMind Turtle => _made ??= Make(0.1);
    private bool Shows(WildAct act) => _last.Shows == act.Id;
    private IReadOnlyList<WildVisitor> Players => _other is { } other ? [_who, other] : [_who];
    private string? Prompt => Turtle.Offer(Players)?.Key;
    private FakeRaid Raid => _game.Raid!;

    /// <summary>One whose gifts are all this good.</summary>
    private IslandMind Make(double each)
    {
        var mind = new WildMind(new WildHorseDeal(0, 0, 77, new HorseGifts(each, each, each, each, each, each), WildTurtle.Coat));
        var walk = new WildWalk(mind.Mount);
        return _made = new IslandMind(Life, mind, () => walk, _game);
    }

    private void Step()
    {
        _game.Meal?.Step(Dt);
        _last = Turtle.Step(Dt, _at, _yaw, Players)!.Value;
        var to = Flat.Of(_at).Along(_last.Way, _last.Speed * Dt);
        (_at, _yaw) = (new(to.X, 0, to.Z), _last.Yaw);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt); i++) Step();
    }

    private void Until(Isle what, double most = 30)
    {
        for (var t = 0.0; t < most && Turtle.Does != what; t += Dt) Step();
        Assert.Equal(what, Turtle.Does);
    }

    private void Stands(double x, double z) => _who = _who with { At = new(x, 0, z) };

    /// <summary>Before its head, wherever that is now.</summary>
    private void Before(double far = 3.9)
    {
        var at = Flat.Of(_at).Along(_yaw, far);
        Stands(at.X, at.Z);
    }

    /// <summary>One plant, from the prompt to the step in which it begins to eat. Answers with what it shows then.</summary>
    private WildAct Feeds()
    {
        Run(Life.Peace + 1);
        Before();
        Step();
        Assert.Equal("prompt/feed", Prompt);
        Turtle.Accepts(_who);
        Assert.Equal(Isle.Turns, Turtle.Does);
        Until(Isle.Eats);
        return new[] { Life.Munches, Life.Peeks, Life.Wakes }.Single(Shows);
    }

    /// <summary>Fed until it wakes, and on to when it has hidden itself.</summary>
    private void Wakes()
    {
        while (Turtle.Eaten + _game.Worth < Turtle.Needs)
        {
            Feeds();
            Until(Isle.Dozes);
        }
        Assert.Equal(Life.Wakes, Feeds());
        Until(Isle.Hides);
    }

    [Fact]
    public void ItsFileSaysWhereItLivesAndWhatItDoes()
    {
        var life = WildTurtle.Life;
        Assert.Empty(Mounts.Faults);
        Assert.Equal((1, 1), life.Herd);
        Assert.Equal((0.85, 1.05), (life.Waters!.Least, life.Waters.Most));
        Assert.Equal((1, 0), (life.Likes(Biome.Wetland), life.Likes(Biome.Grassland)));
        Assert.Equal(0, life.Likes(Biome.TallTrees));
        Assert.Equal(0.7, life.Chance);      // about 7 on the whole map
        Assert.False(life.Bucks);
        Assert.Same(life.Islands, life.Plays);
        Assert.Equal((1.5, 1), (life.WorthOf(806123624), life.WorthOf(1682430863)));
        Assert.Equal("feed", life.Islands!.Meal.Clip);
        Assert.Contains("feed", Mounts.Find(WildTurtle.Key)!.Rider.OnFoot);
    }

    [Fact]
    public void ItLiesLikeAnIslandAndNothingSaysItIsAnAnimal()
    {
        Stands(0, 20);
        Run(20);
        Assert.Equal(Isle.Dozes, Turtle.Does);
        Assert.True(Shows(Life.Lies));
        Assert.Equal((0.0, 0.0), (_last.Speed, _yaw));
        Assert.Null(Prompt);
        Assert.Null(Turtle.Trust(_who.Id));
        Assert.Empty(_game.Told);
        Assert.Empty(_game.Played);
    }

    [Theory]
    [InlineData(0, 4.5, true), InlineData(2.5, 3, true), InlineData(0, 6, false), InlineData(4, 2, false), InlineData(0, -5, false)]
    public void TheWaterPlantsAreOfferedOnlyBeforeItsHead(double x, double z, bool offered)
    {
        Stands(x, z);
        Step();
        Assert.Equal(offered ? "prompt/feed" : null, Prompt);
    }

    [Fact]
    public void WithNothingItEatsInTheirBagNothingIsOffered()
    {
        _game.Food = false;
        Step();
        Assert.Null(Prompt);
    }

    [Theory]
    [InlineData(1.6, 3.6), InlineData(0, 4.4), InlineData(-1, 3.0)]
    public void ItBringsItsHeadToThemAndBothClipsBeginInOneStep(double x, double z)
    {
        Stands(x, z);
        Step();
        Turtle.Accepts(_who);
        var meal = _game.Meal!;
        var took = 0.0;
        for (; took < 6 && meal.Started == 0; took += Dt) Step();
        Assert.Equal(1, meal.Started);
        // It got there, and didn't only run out of time (4 s).
        Assert.InRange(took, 0, 3.8);
        // In this very step its own clip is told too.
        Assert.True(Shows(Life.Munches));
        // Their place is where their clip is made for, a little to its side with the food before its mouth, and it has not come farther than a metre from where it lay.
        var place = Life.Meal.Before(Flat.Of(meal.Began), meal.BeganYaw).At;
        Assert.InRange(place.To(new(x, z)), 0, 0.25);
        Assert.InRange(Flat.Of(_at).To(new(0, 0)), 0, Life.Glides.Most + 0.01);
    }

    [Theory]
    [InlineData(0.1, 3, 2), InlineData(1.0, 6, 5)]
    public void ItIsFedAsOftenAsItsRarityAsksOpensAnEyeBeforeTheLastAndThenWakes(double each, int meals, int comers)
    {
        Make(each);
        Assert.Equal(meals, Turtle.Needs);
        Assert.Equal(comers, Life.Comers[(int)new HorseGifts(each, each, each, each, each, each).Rarity]);
        for (var meal = 1; meal < meals; meal++)
        {
            Assert.Equal(meal == meals - 1 ? Life.Peeks : Life.Munches, Feeds());
            Until(Isle.Dozes);
            Assert.Equal(meal, Turtle.Eaten);
            Assert.Equal((double)meal / meals, Turtle.Trust(_who.Id)!.Value, 3);
        }
        Assert.Contains((Ann, "island/eye"), _game.Told);
        Assert.Equal(Life.Wakes, Feeds());
        Until(Isle.Hides);
        Run(comers * Life.Gap.Then + 5);
        Assert.Equal(comers, Raid.Came.Count);
    }

    [Fact]
    public void AWaterPlantCountsForMore()
    {
        _game.Worth = 1.5;
        Assert.Equal(Life.Munches, Feeds());
        Until(Isle.Dozes);
        Assert.Equal(Life.Wakes, Feeds());
    }

    [Fact]
    public void ItTakesNoSecondMealAtOnce()
    {
        Feeds();
        Until(Isle.Dozes);
        Before();
        Run(Life.Peace - 1);
        Assert.Null(Prompt);
        Turtle.Accepts(_who);
        Assert.Equal(Isle.Dozes, Turtle.Does);
        Run(2);
        Assert.Equal("prompt/feed", Prompt);
    }

    [Fact]
    public void WhoBreaksOffWithThePlantStillInTheirHandHasFedItNothing()
    {
        Feeds();
        _game.Meal!.Ends();
        Step();
        Assert.Equal(Isle.Dozes, Turtle.Does);
        Assert.Equal(0, Turtle.Eaten);
    }

    [Fact]
    public void StruckItDrawsInAndForgetsAMealAndTheThirdTimeItSinksUntilTomorrow()
    {
        Feeds();
        Until(Isle.Dozes);
        Turtle.Hurt(_who.Id);
        Step();
        Assert.Equal(Isle.Shut, Turtle.Does);
        Assert.True(Shows(Life.DrawsIn));
        Assert.Equal(0, Turtle.Eaten);
        Run(2);
        Assert.True(Shows(Life.Hidden));
        // More blows while it is shut in count for nothing.
        Turtle.Hurt(_who.Id);
        Run(Life.Shut - 3);
        Assert.Equal(Isle.Shut, Turtle.Does);
        Assert.Null(Prompt);
        Run(1.5);
        Assert.True(Shows(Life.ComesOut));
        Until(Isle.Dozes);
        Turtle.Hurt(_who.Id);
        Until(Isle.Shut);
        Until(Isle.Dozes, 40);
        Turtle.Hurt(_who.Id);
        Step();
        Assert.Equal(Isle.Sinks, Turtle.Does);
        Assert.True(Turtle.GoneToday);
        Assert.False(Turtle.Gone);
        Assert.Contains((Ann, "wild/gone"), _game.Told);
        Run(Life.Sinks.Seconds + 0.1);
        Assert.True(Turtle.Gone);
        Assert.True(Shows(Life.Hidden));
        // Back from the land, into the deep.
        Assert.True(_at.Z < -2);
    }

    [Fact]
    public void WokenItHidesAndWhatHasSeenItComesOneAfterTheOtherFromTheLandSide()
    {
        Make(1.0);
        Wakes();
        Assert.True(Shows(Life.DrawsIn));
        Assert.Contains((Ann, "island/coming"), _game.Told);
        Assert.Equal(new[] { Life.Warns }, _game.Played);
        Assert.Equal(1.0, Turtle.Trust(_who.Id));
        Run(1);
        Assert.True(Shows(Life.Hidden));
        Assert.Empty(Raid.Came);
        Run(Life.Gap.First);
        Assert.Single(Raid.Came);
        Run(Life.Gap.Then - 2);
        Assert.Single(Raid.Came);
        Run(Life.Gap.Then * 4 + 2);
        Assert.Equal(5, Raid.Came.Count);
        Run(20);
        Assert.Equal(5, Raid.Came.Count);
        // Each of them has to come to the shell: what threw at it from afar stood where nobody looked for it.
        Assert.All(Raid.Came, one => Assert.Contains(one.Kind, Life.Raiders));
        Assert.All(Raid.Reaches, reach => Assert.Equal(Life.Reach.Within, reach));
        foreach (var (_, at) in Raid.Came)
        {
            var it = Flat.Of(_at);
            Assert.InRange(it.To(Flat.Of(at)), Life.From.Least, Life.From.Most);
            Assert.InRange(Math.Abs(Handling.Off(it.Toward(Flat.Of(at)), _yaw)), 0, Life.Spread);
            Assert.False(_game.Water(at));
        }
    }

    [Fact]
    public void NoneComesIntoTheWorldWhereSomebodyLooks()
    {
        // They look to the land all the while.
        _who = _who with { Looks = new(0, 0, 1) };
        Wakes();
        Run(Life.Gap.First + Life.Gap.Then + 2);
        Assert.Equal(2, Raid.Came.Count);
        Assert.All(Raid.Came, one => Assert.True(Math.Abs(Handling.Off(Flat.Of(_who.At).Toward(Flat.Of(one.At)), 0)) >= 55));
        Assert.Contains("in sight", Turtle.Seen);
    }

    [Fact]
    public void WhereTheyLookAtEveryPlaceItComesAllTheSameAfterAWhile()
    {
        using var narrow = WildTurtle.Lives(herds => herds["islands"]!["defence"]!["spread"] = 10);
        _who = _who with { Looks = new(0, 0, 1) };
        Wakes();
        Run(Life.Gap.First + 8);
        Assert.Empty(Raid.Came);
        Run(5);
        Assert.NotEmpty(Raid.Came);
    }

    [Fact]
    public void TheBarGoesDownByThoseWhoAreNearAndWithAllOfThemDeadItComesOutAndTrusts()
    {
        Wakes();
        Run(Life.Gap.First + Life.Gap.Then + 1);
        Assert.Equal(2, Raid.Came.Count);
        var (blow, both) = (Life.Blow(1, 2), Life.Blow(2, 2));
        Raid.Near = 1;
        Step();
        Assert.Equal(1 - blow, Turtle.Bar, 6);
        Assert.True(Shows(Life.Struck));
        Run(Life.Reach.Every + 0.2);
        Assert.Equal(1 - 2 * blow, Turtle.Bar, 6);
        // Both of them: the new one at once, and then twice as often.
        Raid.Near = 2;
        Step();
        Assert.Equal(1 - 2 * blow - both, Turtle.Bar, 6);
        Run(Life.Reach.Every + 0.2);
        Assert.Equal(1 - 2 * blow - 3 * both, Turtle.Bar, 6);
        (Raid.Dead, Raid.Near) = (2, 0);
        Step();
        Assert.Equal(Isle.Opens, Turtle.Does);
        Assert.True(Shows(Life.ComesOut));
        Assert.True(Raid.Gone);
        Until(Isle.Trusts);
        Assert.True(Shows(Life.Trusts));
        Before(3);
        Run(Life.Prompt - 0.2);
        Assert.Null(Prompt);
        Run(0.4);
        Assert.Equal("prompt/get-on", Prompt);
        Until(Isle.Waits);
        Assert.Equal(HorseClips.IdOf(Legs.Tread), _last.Shows);
        Assert.Equal("prompt/get-on", Prompt);
        Assert.Equal(1.0, Turtle.Trust(_who.Id));
    }

    [Fact]
    public void OnlyWhoFedItIsOfferedToGetOnAndItIsTheirsAsTheySit()
    {
        _game.NoRaids = true;
        while (Turtle.Eaten + 1 < Turtle.Needs)
        {
            Feeds();
            Until(Isle.Dozes);
        }
        Feeds();
        Until(Isle.Trusts);
        Until(Isle.Waits);
        _other = new WildVisitor(Ben, 6, new(_at.X + 2, 0, _at.Z));
        Stands(_at.X + 20, _at.Z);
        Step();
        Assert.Null(Prompt);
        Turtle.Accepts(_other.Value);
        Assert.Empty(_game.GotOn);
        Before(3);
        Step();
        Assert.Equal(("prompt/get-on", Ann), Turtle.Offer(Players));
        Turtle.Accepts(_who);
        Assert.Equal(Isle.Ridden, Turtle.Does);
        // The seat didn't take them after all: it waits on.
        Step();
        Assert.Equal(Isle.Waits, Turtle.Does);
        Turtle.Accepts(_who);
        var (kind, row) = Turtle.Rides(HorseRarity.Common)!.Value;
        Assert.Empty(row.Row(new WildDice(1), kind));
        Turtle.Rode(WildRideEnd.Won, _who.Id);
        Assert.False(Turtle.Plays);
        // Everybody tames it together: nobody is kept from it by one of them.
        Assert.False(((IWildPlay)Turtle).TamedByOne);
        // Nobody took it along: it is an island again.
        Turtle.Looks(Dt, _at, _yaw, Players);
        Assert.Equal((Isle.Dozes, 0.0, true), (Turtle.Does, Turtle.Eaten, Turtle.Plays));
    }

    /// <summary>Several may feed it. It is theirs who gave it the most meals, and with as many of two of them theirs who began; as long as they are there.</summary>
    [Theory]
    [InlineData(0, "ABB", 'B'), InlineData(0, "BAA", 'A'), InlineData(2, "ABAB", 'A'), InlineData(2, "BAAB", 'B'), InlineData(2, "ABBB", 'B')]
    public void ItIsTheirsWhoFedItMost(int rarity, string meals, char whose)
    {
        Make(Enumerable.Range(1, 100).Select(one => one / 100.0).First(each => (int)new HorseGifts(each, each, each, each, each, each).Rarity == rarity));
        Assert.Equal(meals.Length, Turtle.Needs);
        _game.NoRaids = true;
        var all = new Dictionary<char, WildVisitor> { ['A'] = new(Ann, 5, default), ['B'] = new(Ben, 6, default) };
        foreach (var one in meals)
        {
            (_who, _other) = (all[one], all[one == 'A' ? 'B' : 'A'] with { At = new(_at.X + 10, 0, _at.Z) });
            Feeds();
            Until(Turtle.Eaten + 1 < Turtle.Needs ? Isle.Dozes : Isle.Waits, 60);
        }
        // Both of them stand right before it.
        Before(3);
        _other = _other!.Value with { At = _who.At };
        Step();
        Assert.Equal(("prompt/get-on", all[whose].Entity), Turtle.Offer(Players));
        Turtle.Accepts(Players.First(who => who.Entity != all[whose].Entity));
        Assert.Empty(_game.GotOn);
        // They have gone: it is the other's.
        var other = Players.First(who => who.Entity != all[whose].Entity);
        (_who, _other) = (all[whose] with { At = new(200, 0, 0) }, other);
        Step();
        Assert.Equal(("prompt/get-on", other.Entity), Turtle.Offer(Players));
        Turtle.Accepts(other);
        Assert.Equal(other.Entity, Assert.Single(_game.GotOn).Entity);
    }

    [Fact]
    public void WithTheBarEmptyItSinksAndIsGoneForTheDay()
    {
        Make(1.0);
        Wakes();
        Run(30);
        Raid.Near = 5;
        for (var t = 0.0; t < 60 && Turtle.Does == Isle.Hides; t += Dt) Step();
        Assert.Equal(Isle.Sinks, Turtle.Does);
        Assert.True(Turtle.GoneToday);
        Assert.True(Raid.Gone);
        Assert.Contains((Ann, "island/lost"), _game.Told);
        Run(Life.Sinks.Seconds + 0.1);
        Assert.True(Turtle.Gone);
    }

    [Fact]
    public void WithNobodyNearTheEnemiesGoAndOneMoreMealWakesIt()
    {
        Wakes();
        Run(10);
        Stands(0, 100);
        Run(Life.Left.After + 0.2);
        Assert.Equal(Isle.Dozes, Turtle.Does);
        Assert.True(Raid.Gone);
        Assert.Equal(Turtle.Needs - 1, Turtle.Eaten);
        Assert.Equal(Life.Wakes, Feeds());
    }

    [Fact]
    public void LeftForLongItForgetsWhatItWasFed()
    {
        Feeds();
        Until(Isle.Dozes);
        Stands(0, 100);
        Run(Life.Forgets.After - 5);
        Assert.Equal(1, Turtle.Eaten);
        Run(10);
        Assert.Equal(0, Turtle.Eaten);
    }

    /// <summary>With nobody to help it, it is lost 50 to 80 seconds after the first blow, whatever it is worth: more of them come for a better one, and each blow takes less. In a lab they ran at 7.3 m a second: from where
    /// they come that is 5 seconds, and it may be a few more. One of them may come late.</summary>
    [Theory]
    [InlineData(0, 5, 0), InlineData(1, 5, 0), InlineData(2, 5, 0), InlineData(3, 5, 0), InlineData(4, 5, 0), InlineData(0, 10, 0), InlineData(4, 10, 0)]
    [InlineData(0, 5, 25), InlineData(1, 5, 25), InlineData(3, 5, 25), InlineData(4, 5, 25)]
    public void LeftToItselfItIsLostAfterAboutAMinute(int rarity, double run, double late)
    {
        Make(Enumerable.Range(1, 100).Select(one => one / 100.0).First(each => (int)new HorseGifts(each, each, each, each, each, each).Rarity == rarity));
        Wakes();
        var (seconds, first, came) = (0.0, 0.0, new List<double>());
        while (Turtle.Does == Isle.Hides && seconds < 120)
        {
            Step();
            seconds += Dt;
            while (Raid.Came.Count > came.Count) came.Add(seconds);
            Raid.Near = came.Where((at, nth) => seconds - at >= (nth == 1 ? run + late : run)).Count();
            if (first == 0 && Raid.Near > 0) first = seconds;
        }
        Assert.Equal(Life.Comers[rarity], came.Count);
        Assert.Equal(Isle.Sinks, Turtle.Does);
        Assert.InRange(seconds - first, 50, 80);
    }

    /// <summary>The game lets one enemy have its turn and the others wait (isle-4): the shell doesn't last three times as long for it.</summary>
    [Theory]
    [InlineData(0, 1), InlineData(1, 1), InlineData(1, 2), InlineData(3, 1), InlineData(4, 1), InlineData(4, 3), InlineData(4, 5)]
    public void HoweverManyAreAtItTheShellLastsAboutAMinute(int rarity, int near)
    {
        Make(Enumerable.Range(1, 100).Select(one => one / 100.0).First(each => (int)new HorseGifts(each, each, each, each, each, each).Rarity == rarity));
        Wakes();
        Raid.Near = near;
        var seconds = 0.0;
        while (Turtle.Does == Isle.Hides && seconds < 120)
        {
            Step();
            seconds += Dt;
        }
        Assert.Equal(Isle.Sinks, Turtle.Does);
        Assert.InRange(seconds, 50, 80);
    }

    /// <summary>One that is there for a moment again and again, and that nobody gets at: it isn't in its shell for good.</summary>
    [Fact]
    public void ThreeMinutesAfterTheFirstStrikeItIsOverInAnyCase()
    {
        Wakes();
        var (seconds, first) = (0.0, 0.0);
        while (Turtle.Does == Isle.Hides && seconds < 400)
        {
            Raid.Near = seconds % 40 < 0.1 ? 1 : 0;
            Step();
            seconds += Dt;
            if (first == 0 && Turtle.Bar < 1) first = seconds;
        }
        Assert.Equal(Isle.Opens, Turtle.Does);
        Assert.InRange(seconds - first, Life.GivesUp.AtMost - 1, Life.GivesUp.AtMost + 1);
        Assert.True(Raid.Gone);
    }

    /// <summary>An enemy that dances about at the edge of its reach strikes no more often than one that stays.</summary>
    [Fact]
    public void WhoStepsBackAndForthStrikesNoMoreOften()
    {
        Wakes();
        Run(Life.Gap.First + Life.Gap.Then + 1);
        for (var i = 0; i < 46; i++)
        {
            Raid.Near = i % 2;
            Run(0.2);
        }
        // Nine seconds, half of them near it: one blow as it came and one after that.
        Assert.Equal(1 - 2 * Life.Blow(1, 2), Turtle.Bar, 6);
        // One that was away for long has come anew.
        Raid.Near = 0;
        Run(Life.Reach.Every + 1);
        var bar = Turtle.Bar;
        Raid.Near = 1;
        Step();
        Assert.Equal(bar - Life.Blow(1, 2), Turtle.Bar, 6);
    }

    /// <summary>In the middle of a lake nothing can come for it, and it isn't shut up in its shell for good.</summary>
    [Fact]
    public void WithoutLandAroundItItTrustsAfterAWhile()
    {
        _game.Lake = 500;
        Wakes();
        Run(Life.Gap.First + 20);
        Assert.Equal(Isle.Hides, Turtle.Does);
        Until(Isle.Trusts, 15);
        Assert.Empty(Raid.Came);
        Assert.Equal(1.0, Turtle.Bar);
    }

    /// <summary>Some of its enemies are there, and then the land has no room for more: those that came decide it.</summary>
    [Fact]
    public void WhereNoMoreFindAPlaceThoseThatCameDecideIt()
    {
        Make(1.0);
        Wakes();
        Run(Life.Gap.First + 1);
        Assert.Single(Raid.Came);
        _game.Lake = 500;
        Run(Life.Gap.Then + 40);
        Assert.Equal(Isle.Hides, Turtle.Does);
        Raid.Dead = 1;
        Step();
        Assert.Equal(Isle.Opens, Turtle.Does);
    }

    [Fact]
    public void ThoseThatNeverGetNearGiveUp()
    {
        Wakes();
        Run(Life.Gap.First + Life.Gap.Then + Life.GivesUp.Quiet - 2);
        Assert.Equal(Isle.Hides, Turtle.Does);
        Run(4);
        Assert.NotEqual(Isle.Hides, Turtle.Does);
        Assert.True(Raid.Ran);
        Assert.Equal(1.0, Turtle.Bar);
    }

    /// <summary>Accepts uses the current visitor handed to it, not a visitor remembered from an earlier prompt check.</summary>
    [Fact]
    public void AcceptsUsesTheCurrentVisitorRatherThanAnEarlierOffer()
    {
        Before();
        Step();
        Assert.Equal("prompt/feed", Prompt);
        Turtle.Accepts(_who with { At = new(0, 0, -5) });
        Turtle.Accepts(_who with { Id = 99, At = new(0, 0, -5) });
        Assert.Equal(Isle.Dozes, Turtle.Does);
        Assert.Null(_game.Meal);
    }
}
