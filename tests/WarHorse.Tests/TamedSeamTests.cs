// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Kiln;
using Kiln.TestKit;
using WarHorseLab;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The herds and the stable together, each with its real code: a horse goes from the meadow into a stall, and back. Kiln.Pets is the
/// real one too; the ground, the seats and the keys are made up.</summary>
[Collection(nameof(HorseEvents))]
public sealed partial class TamedSeamTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly CharacterKey Ada = HarnessPets.Character(1), Ben = HarnessPets.Character(2);
    private static readonly HerdPlan Plan = HerdPlan.Of(5, new(3, 3));
    private static readonly Flat Home = Plan.Spots().First();
    private static readonly HorseGifts Swift = new(.9, .6, .5, .4, .3, .7);

    private readonly KilnHarness _kiln = new();
    private readonly FakeWild _wild = new();
    private readonly Moments _moments = new();
    /// <summary>For each body of a horse that came or went: whether that was on the spot, where nobody may see it.</summary>
    private readonly List<bool> _came = [], _left = [];
    private readonly ModHandle _mod;
    private readonly HorseKeeper _keeper;
    private readonly WildHerds _herds;
    private readonly EntityId _ada, _ben;
    private ulong _step;

    private FakeWorld World => _wild.World;

    public TamedSeamTests()
    {
        HorseEvents.Arrived += m => _came.Add(m.OnTheSpot);
        HorseEvents.Leaving += m => _left.Add(m.OnTheSpot);
        World.Rules.HorsesMustBeTamed = true;
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        // One herd in the middle of an empty country.
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++) _wild.Notes.Nothing(new(x, z), 1);
        _wild.Notes.Found(Plan.Square, new(Home.X, 0, Home.Z), 1, 1);
        _keeper = new HorseKeeper(World, null!);
        _herds = new WildHerds(_wild, World, null!);
        _keeper.LivesInTheWild = _herds.HasRoomFor;
        _keeper.SetFree += _herds.Release;
        _wild.Gate = player => _kiln.As(_mod!, () => _keeper.MayTame(player));
        _wild.Hint = player => _kiln.As(_mod!, () => _keeper.HintAboutHerds(player));
        _wild.Stall = (player, horse) => _kiln.As(_mod!, () => _keeper.Take(World.RefOf(player), horse));
        try
        {
            _mod = Stand.Start(_kiln);
            _kiln.As(_mod, () =>
            {
                Stand.Define(World.Rules);
                _keeper.Listen();
            });
            (_ada, _ben) = (Join(Ada), Join(Ben));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _moments.Dispose();
        _kiln.Dispose();
    }

    // --------------------------------------------------------------------------------------------------------- the scene

    private EntityId Join(CharacterKey who)
    {
        var player = _kiln.Pets.Join(who, new WorldPosition(0, 0, 0)).Entity.Id;
        World.Characters[player] = who;
        World.Places[player] = new(0, 0, 0);
        return player;
    }

    private void Put(EntityId player, Flat at)
    {
        World.Places[player] = new(at.X, 0, at.Z);
        _wild.Players[player] = new WildVisitor(player, player.Value, World.Places[player]);
    }

    private void Run(double seconds, Action? each = null)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Dt)
        {
            each?.Invoke();
            World.Asked = false;
            _herds.Tick(new SaddleTick(++_step, Dt));
            _wild.Obey(Dt);
            World.StepMoves();
            World.SeatAll();
            _kiln.Step();
        }
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var t = 0.0; t < most && !done(); t += Dt) Run(Dt, each);
        return done();
    }

    private StableReply Ask(EntityId player, Func<EntityId, Task<StableReply>> request)
    {
        World.UtcNow += TimeSpan.FromMinutes(0.1);
        var task = _kiln.As(_mod, () => request(player));
        _kiln.StepUntil(() => task.IsCompleted, maxSteps: 600);
        Assert.True(task.IsCompleted, "the request never ended");
        return task.GetAwaiter().GetResult();
    }

    private void Give(EntityId player, string coat, HorseGifts? gifts = null) => Assert.True(Ask(player, p => _keeper.Give(p, coat, gifts)).Ok);
    private IReadOnlyList<HorseState> HorsesOf(EntityId player) => _kiln.As(_mod, () => _keeper.HorsesOf(player));
    private EntityId BodyOf(CharacterKey owner) => Assert.Single(_kiln.Pets.Of(owner), p => !p.Body.IsNone).Body.Id;

    private List<HerdHorse> TheHerd => Assert.Single(_herds.Herds).Horses;

    private void Comes(EntityId player)
    {
        Put(player, Home.Along(0, 100));
        Run(4);
        Assert.Equal(Plan.Size, TheHerd.Count(h => !h.Body.IsNone));
    }

    private void Beside(EntityId player, HerdHorse horse, double metres = 2.4) => Put(player, Flat.Of(horse.At).Along(horse.Yaw + 90, metres));
    private bool Offers(HerdHorse horse, string key) => _wild.Prompts.TryGetValue(horse.Body, out var prompt) && prompt.Key == key;

    private void Accepts(EntityId player, HerdHorse horse, string prompt)
    {
        // It may graze on, or step away from somebody who stands there all at once: they go after it, as a player does.
        for (var tries = 0; tries < 3 && !Until(() => Offers(horse, prompt), 5); tries++) Beside(player, horse);
        Assert.True(Until(() => Offers(horse, prompt), 5), $"no {prompt}");
        _wild.Prompts[horse.Body].Accept(player);
    }

    /// <summary>From the first meal to its back.</summary>
    private void GetsOn(EntityId player, HerdHorse horse)
    {
        Beside(player, horse);
        for (var meals = 0; meals < 12 && !Offers(horse, "prompt/get-on"); meals++)
        {
            Accepts(player, horse, "prompt/feed");
            Run(TheWild.Acts.EatHand.Seconds + 0.5);
            Until(() => Offers(horse, "prompt/get-on"), horse.Bond.Trust > WildNumbers.FromMeals - 0.01 ? 20 : 0);
        }
        Beside(player, horse, 1.6);
        World.SeatBody = horse.Body;
        Accepts(player, horse, "prompt/get-on");
        Assert.True(Until(() => horse.Ride is { Bucks: true }, 6), "they never sit on it");
        Assert.True(_herds.Carries(player));
    }

    /// <summary>They lean where the sign says until it gives in, and get down.</summary>
    private void HoldsOn(EntityId player, HerdHorse horse)
    {
        Assert.True(Until(() => horse.Ride is null, 60, () => World.Input.Current =
            FakeWorld.Keys(_step + 1) with { Move = _herds.SeenBy(player)?.Sign ?? default }), "it never ends");
        Run(1);
        Assert.False(_herds.Carries(player));
    }

    private void Wins(EntityId player, HerdHorse horse)
    {
        GetsOn(player, horse);
        HoldsOn(player, horse);
    }

    private sealed class Horn(TamedSeamTests test) : IHornRecipeHost
    {
        internal List<(EntityId Player, bool Announced)> Taught { get; } = [];
        public IEnumerable<EntityId> Players => [test._ada, test._ben];
        public bool HorsesMustBeTamed => test.World.Rules.HorsesMustBeTamed;
        public bool? HasMount(EntityId player) => test._kiln.As(test._mod, () => test._keeper.HasHorse(player));
        public bool? Knows(EntityId player) => Taught.Exists(t => t.Player == player);
        public void Teach(EntityId player, bool announce) => Taught.Add((player, announce));
    }

    /// <summary>lab/WarHorseLab asks for all of this by name, and gives a horse away as if somebody had stayed on it.</summary>
    [Fact]
    public async Task TheLabProbeFindsTheWildHorsesAndGivesOneAway()
    {
        Reach.Find = static () => typeof(Stable).Assembly;
        Comes(_ada);
        Assert.NotNull(typeof(SaddleCoordinator).GetProperty("SitsElsewhere", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic));
        var herd = Assert.Single(((System.Collections.IEnumerable)Reach.Get(_herds, "All")!).Cast<object>());
        Assert.Equal(false, Reach.Get(herd, "Freed"));
        var horses = ((System.Collections.IEnumerable)Reach.Get(herd, "Horses")!).Cast<object>().ToArray();
        Assert.Equal(TheHerd.Select(h => h.Body), horses.Select(h => (EntityId)Reach.Get(h, "Body")!));
        var deal = Reach.Get(horses[0], "Deal")!;
        Assert.Equal((TheHerd[0].Deal.Coat, TheHerd[0].Deal.Gifts), (Reach.Get(deal, "Coat"), Reach.Get(deal, "Gifts")));

        var takes = _kiln.As(_mod, () => (Task)Reach.Call(_herds, "Takes", horses[0], _ada)!);
        _kiln.StepUntil(() => takes.IsCompleted, maxSteps: 600);
        await takes;
        Assert.Equal("Out", Reach.Get(Assert.Single(HorsesOf(_ada)), "Where")!.ToString());
        Assert.Equal(false, Reach.Set(World.Rules, "HorsesMustBeTamed", "false"));
        Assert.False(World.Rules.HorsesMustBeTamed);
    }

    // ----------------------------------------------------------------------------------------------------- into the stable

    [Fact]
    public void TheFirstHorseGoesFromTheMeadowIntoTheStableAndBringsTheHorn()
    {
        var horn = new Horn(this);
        var recipe = new HornRecipe(horn);
        Comes(_ada);
        recipe.Tick(1);
        Assert.Empty(horn.Taught);

        var horse = TheHerd[0];
        GetsOn(_ada, horse);
        var (deal, wild, at, yaw) = (horse.Deal, horse.Body, World.Places[horse.Body], World.Yaws[horse.Body]);
        HoldsOn(_ada, horse);
        var mine = Assert.Single(HorsesOf(_ada));
        Assert.Equal((deal.Coat, deal.Gifts, null, null, HorseWhereabouts.Out), (mine.Livery, mine.Gifts, mine.Armor, mine.Name, mine.Where));
        Assert.Equal(HorseOrder.Follow, mine.Order);
        // Its body stands where the wild one stood, the same way round, and nobody sees a fire.
        Assert.Equal((_ada, deal.Coat, at), Assert.Single(World.Expected));
        Assert.Equal(0, Handling.Off(yaw, Assert.Single(World.Facing)), 3);
        Assert.Equal(0.8, Assert.Single(World.Shares).Share, 3);
        Assert.DoesNotContain(wild, _wild.Bodies);
        Assert.Equal([true], _came);
        Assert.Empty(_left);
        Assert.Equal(Plan.Size - 1, TheHerd.Count);
        // They read what to do next, and the game tells them of the recipe.
        Assert.Equal("stable/tamed-first", _wild.Lines.Last());
        recipe.Tick(1);
        Assert.Equal([(_ada, true)], horn.Taught);

        // The second one: the first goes home as always, and nothing is said of the horn again.
        Wins(_ada, TheHerd[0]);
        Assert.Equal("stable/tamed", _wild.Lines.Last());
        Assert.Equal([HorseWhereabouts.Home, HorseWhereabouts.Out], HorsesOf(_ada).Select(h => h.Where));
        Assert.Equal([true, true], _came);
        Assert.Equal([false], _left);
        recipe.Tick(1);
        Assert.Single(horn.Taught);
        Run(1);
        Assert.Equal(0, World.Held);
    }

    [Fact]
    public void AFullStableSaysSoBeforeTheFirstMealAndAWonHorseWaitsForAStall()
    {
        World.Rules.HorsesPerPlayer = 2;
        Give(_ada, "bay");
        Give(_ada, "black");
        Comes(_ada);
        var horse = TheHerd[0];
        Beside(_ada, horse);
        Accepts(_ada, horse, "prompt/feed");
        Assert.Equal("Your stable is full: you have 2 horses. Set one free first.", _wild.Told.Last().Line.For(_ada));
        Assert.Equal((100, 0u), (_wild.Food, horse.Bond.Tamer));

        // They set the worse one free there and then: it trots off, and the wild one may be fed.
        Assert.True(Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[1].Id)).Ok);
        Run(0.2);
        Assert.Equal("black", Assert.Single(Assert.Single(_herds.Freed).Horses).Deal.Coat);
        GetsOn(_ada, horse);
        // An admin gives them another one meanwhile. It is won and has no stall: it waits for them.
        Give(_ada, "grey");
        HoldsOn(_ada, horse);
        Assert.Equal("stable/full", _wild.Lines.Last());
        Assert.Contains(horse, TheHerd);
        Assert.Equal(2, HorsesOf(_ada).Count);
        Beside(_ada, horse);
        Accepts(_ada, horse, "prompt/take-along");
        Assert.Equal("stable/full", _wild.Lines.Last());
        Assert.True(Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[1].Id)).Ok);
        Run(0.2);
        Accepts(_ada, horse, "prompt/take-along");
        Run(1);
        Assert.Equal("stable/tamed", _wild.Lines.Last());
        Assert.Equal(["bay", horse.Deal.Coat], HorsesOf(_ada).Select(h => h.Livery));
        Assert.DoesNotContain(horse, TheHerd);
    }

    [Fact]
    public void ATamedHorseThatFallsRestsAndIsNeitherLostNorWild()
    {
        Comes(_ada);
        Wins(_ada, TheHerd[0]);
        var pet = Assert.Single(_kiln.Pets.Of(Ada));
        _kiln.Pets.Down(pet.Id);
        Run(1);
        var mine = Assert.Single(HorsesOf(_ada));
        Assert.Equal(HorseWhereabouts.Downed, mine.Where);
        Assert.Equal((Plan.Size - 1, 0), (TheHerd.Count, _herds.Freed.Count));
        Assert.Equal("horse/fallen-first", Ask(_ada, p => _keeper.Free(p, mine.Id)).Key);

        // The next one takes its turn, and the fallen one goes on resting in its stall.
        Wins(_ada, TheHerd[0]);
        Assert.Equal([HorseWhereabouts.Downed, HorseWhereabouts.Out], HorsesOf(_ada).Select(h => h.Where));
        Assert.Equal("horse/rests", Ask(_ada, p => _keeper.Call(p, mine.Id)).Key);
        World.UtcNow += TimeSpan.FromHours(1);
        Assert.Equal("horse/rested", Ask(_ada, p => _keeper.Call(p, mine.Id)).Key);
        Assert.Equal([HorseWhereabouts.Out, HorseWhereabouts.Home], HorsesOf(_ada).Select(h => h.Where));
    }

    // ------------------------------------------------------------------------------------------------------- and out of it

    [Fact]
    public void AHorseSetFreeGoesOnAsAWildOneAndAFriendMayWinIt()
    {
        Give(_ada, "cream", Swift);
        Put(_ada, new(5000, 5000));
        Assert.True(Ask(_ada, _keeper.Call).Ok);
        Assert.True(_keeper.Rename(_ada, "Snow").Ok);
        var body = BodyOf(Ada);
        (World.Places[body], World.Yaws[body]) = (new(5012, 0, 5000), 75);
        Run(0.1);
        _came.Clear();

        Assert.Equal("stable/set-free", Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[0].Id)).Key);
        var free = Assert.Single(Assert.Single(_herds.Freed).Horses);
        Assert.Equal((new WorldPosition(5012, 0, 5000), 75.0), (World.Places[free.Body], Math.Round(World.Yaws[free.Body], 3)));
        Assert.Equal([true], _left);
        Assert.Empty(HorsesOf(_ada));
        Assert.Equal(["t4-gilded"], World.Armors.BagOf(_ada));

        var wild = free.Body;
        Run(25);
        Put(_ada, Flat.Of(free.At).Along(0, 20));
        Wins(_ben, free);
        var his = Assert.Single(HorsesOf(_ben));
        Assert.Equal(("cream", Swift, null, null, HorseWhereabouts.Out), (his.Livery, his.Gifts, his.Armor, his.Name, his.Where));
        Assert.Empty(HorsesOf(_ada));
        Assert.Empty(World.Armors.BagOf(_ben));
        Assert.Equal([true], _came);
        Run(3);
        Assert.Empty(_herds.Freed);
        // Its wild body is gone. A herd that lives there may have come meanwhile.
        Assert.DoesNotContain(wild, _wild.Bodies);
        Assert.Equal(_herds.Herds.SelectMany(h => h.Horses).Select(h => h.Body.Value).Where(b => b != 0).Order(), _wild.Bodies.Select(b => b.Value).Order());
    }

    /// <summary>A world without wild ones: it leaves as a horse does that is sent home.</summary>
    [Fact]
    public void WhereNothingLivesInTheWildItLeavesInItsFire()
    {
        _wild.Closed = true;
        Give(_ada, "pegasus");
        Put(_ada, new(5000, 5000));
        Assert.True(Ask(_ada, _keeper.Call).Ok);
        Assert.True(Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[0].Id)).Ok);
        Run(1);
        Assert.Equal([false], _left);
        Assert.Empty(_herds.Freed);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(HorsesOf(_ada));
    }

    /// <summary>No wild horse walks in deep water, so one that began there would tread it until nobody is near.</summary>
    [Fact]
    public void OneSetFreeWhereItSwimsIsNotLeftInTheWater()
    {
        Give(_ada, "cream", Swift);
        Put(_ada, new(5000, 5000));
        Assert.True(Ask(_ada, _keeper.Call).Ok);
        World.Places[BodyOf(Ada)] = new(5012, 0, 5000);
        World.Water = at => at.X > 5008;
        Run(0.1);
        Assert.Equal("stable/set-free", Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[0].Id)).Key);
        Run(1);
        Assert.Equal([false], _left);
        Assert.Empty(_herds.Freed);
        Assert.Empty(HorsesOf(_ada));
        Assert.Equal(["t4-gilded"], World.Armors.BagOf(_ada));
    }

    /// <summary>Full seam (WildHerds + HorseKeeper): leaving during Thanks when another character takes the slot never puts the mount into the next character's stable.</summary>
    [Fact]
    public void WinningDuringThanksNeverPutsTheMountInTheNextCharactersStable()
    {
        var file = (JsonObject)JsonNode.Parse(Mounts.Files()["horse"]!)!;
        file["parts"]!["herds"]!["tamed"]!["thanks"] = "shake";
        using var lives = Mounts.With("horse", file.ToJsonString());
        var plan = HerdPlan.Of(5, new(3, 3));
        var home = plan.Spots().First();
        var wild = new FakeWild();
        var world = wild.World;
        world.Rules.HorsesMustBeTamed = true;
        wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++) wild.Notes.Nothing(new(x, z), 1);
        wild.Notes.Found(plan.Square, new(home.X, 0, home.Z), 1, 1);
        var keeper = new HorseKeeper(world, null!);
        var herds = new WildHerds(wild, world, null!);
        wild.Gate = player => _kiln.As(_mod, () => keeper.MayTame(player));
        wild.Stall = (player, horse) => _kiln.As(_mod, () => keeper.Take(world.RefOf(player), horse));
        var ada = _ada;
        var ben = _ben;
        var cam = HarnessPets.Character(3);
        world.Characters[ada] = Ada;
        world.Characters[ben] = Ben;
        ulong step = 0;
        void PutOne(EntityId player, uint id, Flat at)
        {
            world.Places[player] = new(at.X, 0, at.Z);
            wild.Players[player] = new WildVisitor(player, id, world.Places[player]);
        }
        bool StepUntil(Func<bool> done, double most, Action? each = null)
        {
            for (var t = 0.0; t < most && !done(); t += Dt)
            {
                each?.Invoke();
                world.Asked = false;
                herds.Tick(new SaddleTick(++step, Dt));
                wild.Obey(Dt);
                world.StepMoves();
                world.SeatAll();
                _kiln.Step();
            }
            return done();
        }
        PutOne(ada, ada.Value, home.Along(0, 100));
        PutOne(ben, ben.Value, home.Along(0, 60));
        StepUntil(() => false, 4);
        var horse = Assert.Single(herds.Herds).Horses[0];
        void BesideOne(EntityId player, uint id, double metres = 2.4) => PutOne(player, id, Flat.Of(horse.At).Along(horse.Yaw + 90, metres));
        BesideOne(ada, ada.Value);
        for (var meals = 0; meals < 12 && !(wild.Prompts.TryGetValue(horse.Body, out var p) && p.Key == "prompt/get-on"); meals++)
        {
            for (var tries = 0; tries < 3 && !StepUntil(() => wild.Prompts.TryGetValue(horse.Body, out var q) && q.Key == "prompt/feed", 5); tries++) BesideOne(ada, ada.Value);
            Assert.True(StepUntil(() => wild.Prompts.TryGetValue(horse.Body, out var q) && q.Key == "prompt/feed", 5));
            wild.Prompts[horse.Body].Accept(ada);
            Assert.True(StepUntil(() => !horse.Eats, WildNumbers.EatsAnyway + horse.Life.Acts.EatHand.Seconds + 1));
            StepUntil(() => false, 0.5);
            StepUntil(() => wild.Prompts.TryGetValue(horse.Body, out var q) && q.Key == "prompt/get-on", horse.Bond.Trust > WildNumbers.FromMeals - 0.01 ? 20 : 0);
        }
        BesideOne(ada, ada.Value, 1.6);
        world.SeatBody = horse.Body;
        wild.Prompts[horse.Body].Accept(ada);
        Assert.True(StepUntil(() => horse.Ride is { Bucks: true }, 6));
        Assert.True(StepUntil(() => horse.Ride is null, 60, () =>
            world.Input.Current = FakeWorld.Keys(step + 1) with { Move = herds.SeenBy(ada)?.Sign ?? default }));
        Assert.NotNull(horse.Thanks);

        // Ada leaves during the thanks, and Cam occupies Ada's old slot.
        wild.Players.Remove(ada);
        world.Characters[ada] = cam;
        PutOne(ada, 900, Flat.Of(horse.At).Along(horse.Yaw + 90, 2.0));
        StepUntil(() => false, WildNumbers.ThanksMost + 1);

        Assert.Empty(world.StableOf(cam).Horses);
        Assert.Empty(world.StableOf(Ada).Horses);
        Assert.Contains(horse, Assert.Single(herds.Herds).Horses);
        Assert.NotEqual(WildMood.Held, horse.Mind.Mood);
    }
}
