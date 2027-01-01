// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Herds that come and go with the players, and a horse from the first meal to its stall, with everything that can come between.</summary>
public sealed class WildLifeTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly HerdPlan Plan = HerdPlan.Of(5, new(3, 3));
    private static readonly Flat Home = Plan.Spots().First();
    private static readonly EntityId Ann = new(16), Ben = new(17);

    private readonly FakeWild _wild = new();
    private readonly WildHerds _herds;
    private readonly Moments _moments = new();
    private ulong _step;

    public WildLifeTests()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        // One herd in the middle of an empty country.
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++) _wild.Notes.Nothing(new(x, z), 1);
        _wild.Notes.Found(Plan.Square, new(Home.X, 0, Home.Z), 1, 1);
        _herds = new WildHerds(_wild, _wild.World, null!);
        _wild.World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _wild.World.Characters[Ben] = new CharacterKey(6, Guid.NewGuid());
    }

    public void Dispose() => _moments.Dispose();

    // --------------------------------------------------------------------------------------------------------- the scene

    private void Put(EntityId player, Flat at, bool sneaks = false, double y = 0)
    {
        _wild.Players[player] = new WildVisitor(player, player.Value, new(at.X, y, at.Z), Sneaks: sneaks);
        _wild.World.Places[player] = new(at.X, y, at.Z);
    }

    private void Leaves(EntityId player)
    {
        _wild.Players.Remove(player);
        _wild.World.Characters.Remove(player);
        _wild.World.Gone.Add(player);
    }

    private void Run(double seconds, Action? each = null)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Dt)
        {
            each?.Invoke();
            (_wild.World.Asked, _wild.Looked) = (false, 0);
            _herds.Tick(new SaddleTick(++_step, Dt));
            _wild.Obey(Dt);
            _wild.World.StepMoves();
            _wild.World.SeatAll();
        }
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var t = 0.0; t < most; t += Dt)
        {
            if (done()) return true;
            Run(Dt, each);
        }
        return done();
    }

    private LiveHerd Herd => Assert.Single(_herds.Herds);
    private List<HerdHorse> Horses => Herd.Horses;

    private void Comes()
    {
        Put(Ann, Home.Along(0, 100));
        Run(4);
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
    }

    /// <summary>The player stands beside the horse, a little ahead of its shoulder, and stays there as it turns.</summary>
    private void Beside(EntityId player, HerdHorse horse, double metres = 2.4) => Put(player, Flat.Of(horse.At).Along(horse.Yaw + 90, metres));

    /// <summary>In front of its nose, so far from its middle.</summary>
    private void Before(EntityId player, HerdHorse horse, double metres) => Put(player, Flat.Of(horse.At).Along(horse.Yaw, metres));

    private void Accept(EntityId player, HerdHorse horse) => _wild.Prompts[horse.Body].Accept(player);

    private bool Offers(HerdHorse horse, string key) => _wild.Prompts.TryGetValue(horse.Body, out var prompt) && prompt.Key == key;

    private void Feeds(EntityId player, HerdHorse horse)
    {
        Assert.True(Until(() => Offers(horse, "prompt/feed"), 20), "nobody may feed it");
        Accept(player, horse);
    }

    /// <summary>Until it has eaten: it comes up to the hand first.</summary>
    private void Eaten(HerdHorse horse) => Assert.True(Until(() => !horse.Eats, WildNumbers.EatsAnyway + TheWild.Acts.EatHand.Seconds + 1), "it never ends its meal");

    /// <summary>From the far edge of the meadow to its back.</summary>
    private HerdHorse Trusted()
    {
        Comes();
        var horse = Horses[0];
        Beside(Ann, horse);
        for (var meals = 0; meals < 12 && !Offers(horse, "prompt/get-on"); meals++)
        {
            Feeds(Ann, horse);
            Eaten(horse);
            Run(0.5);
            Until(() => Offers(horse, "prompt/get-on"), horse.Bond.Trust > WildNumbers.FromMeals - 0.01 ? 20 : 0);
        }
        Assert.True(Offers(horse, "prompt/get-on"), "it never trusts them");
        // That it has eaten enough is all they read until then.
        Assert.All(_wild.Lines, line => Assert.Equal("wild/sated", line));
        _wild.Told.Clear();
        return horse;
    }

    private HerdHorse Mounted()
    {
        var horse = Trusted();
        Beside(Ann, horse, 1.6);
        _wild.World.SeatBody = horse.Body;
        Accept(Ann, horse);
        Assert.NotNull(horse.Ride);
        Assert.True(Until(() => horse.Ride is { Bucks: true }, 6), "they never sit on it");
        return horse;
    }

    /// <summary>The player leans where the sign says, some time after it shows.</summary>
    private void Answers(HerdHorse horse) => _wild.World.Input.Current =
        FakeWorld.Keys(_step + 1) with { Move = _herds.SeenBy(Ann)?.Sign ?? default };

    /// <summary>Everything goes wrong once: in the ride, as it ends, and in the view after it. The rider's camera is waited for as long as it can be, and the herd goes on.</summary>
    [Fact]
    public void ErrorsInAWildRideAndInItsViewEndNothingElse()
    {
        _wild.World.CamerasLinger = true;
        var horse = Mounted();
        var (view, stops, others) = (_wild.World.Views[^1], 0, _wild.Bodies.Count - 1);
        view.Trips = what => { if (what == "tick" || ++stops == 1) throw new IndexOutOfRangeException("made up"); };
        Run(Dt);
        Assert.Equal((true, true, null), (view.Stopped, _herds.HoldsCamera(Ann), horse.Ride));
        Run(Dt);
        Assert.False(_herds.HoldsCamera(Ann));
        Assert.Equal(3, _wild.World.Warnings.Count(line => line.Contains("made up", StringComparison.Ordinal)));
        Run(2);
        Assert.Equal((others, 3), (_wild.Bodies.Count, _wild.World.Warnings.Count));
    }

    // ------------------------------------------------------------------------------------------------------- come and go

    [Theory, InlineData(false), InlineData(true)]
    public void AHelpersFirstBlowCannotGetInBeforeTheNextLookAtTheHerd(bool later)
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        Put(Ann, Home.Along(0, 100));
        if (later) _wild.Birth = new();
        Run(Dt);
        if (later) _wild.Birth!.SetResult(_wild.Body("bay", default, 0));
        var body = Assert.Single(_wild.Bodies);
        var helper = new WildBlow(new(4712), Ann, Faction.PlayerAlly);
        Assert.Equal(0, LiveWild.Share(_wild.Guarded, body, helper, _herds.Counts));
        Assert.Equal(1, LiveWild.Share(_wild.Guarded, body, new(Ann, Ann), _herds.Counts));
    }

    [Fact]
    public void AHerdIsThereWhenSomebodyComesNearAndGoesWithThem()
    {
        Put(Ann, Home.Along(0, 250));
        Run(3);
        Assert.Empty(_wild.Bodies);
        Put(Ann, Home.Along(0, 130));
        Run(4);
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
        Assert.InRange(Plan.Size, TheWild.Herd.Least, TheWild.Herd.Most);
        Assert.Equal(_wild.Bodies.OrderBy(b => b.Value), _wild.Guarded.OrderBy(b => b.Value));
        var coats = Horses.Select(h => _wild.CoatOf[h.Body]).ToArray();
        Assert.Equal(_wild.Notes.Horses(Plan, Mounts.Default.WildCoats).Select(h => h.Coat), coats);
        // A few steps back changes nothing.
        Put(Ann, Home.Along(0, 170));
        Run(3);
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
        Put(Ann, Home.Along(0, 230));
        Run(3);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_herds.Herds);
        // The same ones tomorrow.
        _wild.Notes.Morning();
        Put(Ann, Home.Along(90, 120));
        Run(4);
        Assert.Equal(coats, Horses.Select(h => _wild.CoatOf[h.Body]));
        Assert.Equal(Plan.Size, _wild.Most);
        Assert.Equal(_wild.Bodies.OrderBy(b => b.Value), _wild.Shows.Keys.OrderBy(b => b.Value));
    }

    /// <summary>Somebody flies over the herd. High up they are far off, and nobody runs; right over its heads it runs.</summary>
    [Theory, InlineData(60, false), InlineData(4, true)]
    public void WhoFliesHighOverTheHerdFrightensNobody(double height, bool frightens)
    {
        Comes();
        var (ran, looked) = (false, false);
        for (var way = -80.0; way < 80; way += 15 * Dt)
        {
            Put(Ann, Home.Along(90, way));
            _wild.Players[Ann] = _wild.Players[Ann] with { At = new(Home.X + way, height, Home.Z) };
            Run(Dt);
            ran |= Horses.Exists(h => h.Mind.Mood == WildMood.Running);
            looked |= Horses.Exists(h => h.Mind.Mood is WildMood.Watching or WildMood.Leaving);
        }
        Assert.Equal(frightens, ran);
        if (!frightens) Assert.False(looked);
    }

    /// <summary>The last player goes, or the world ends, while the herd is being thrown round: nothing of it stays, and the next time it grazes as if nothing had been.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void AStartleThatNobodySeesTheEndOfLeavesNothingBehind(bool worldEnds)
    {
        Comes();
        var way = 40.0;
        Assert.True(Until(() => Horses.Exists(h => h.Walk.Shying), 20, () => Put(Ann, Home.Along(90, way = Math.Max(3, way - 8 * Dt)))), "nothing startles it");
        if (worldEnds) _herds.Reset();
        _wild.Players.Clear();
        Run(3);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_wild.Shows);
        Assert.Empty(_herds.All);
        Assert.Equal(0, _wild.Held);
        Assert.DoesNotContain(_wild.Notes.Record.Herds.Values, h => h.Lost is { Count: > 0 });
        Comes();
        Run(3);
        Assert.All(Horses, h => Assert.True(!h.Walk.Shying && h.Mind.Mood is WildMood.Grazing or WildMood.Looking or WildMood.Wandering, $"{h.Mind.Mood}"));
    }

    /// <summary>Somebody gets on while the horse is stepping aside: from then on nothing steers it but the ride, and after it the horse begins anew.</summary>
    [Fact]
    public void WhoGetsOnInTheMiddleOfAStepAsideHasTheHorseToThemselves()
    {
        var horse = Trusted();
        horse.Mind.Do(WildMood.Watching, 0, act: HorseActs.UneasyLeft);
        Assert.True(Until(() => horse.Mind is { Act: { } act, Acted: > 0.2 } && act == HorseActs.UneasyLeft, 2), "it never steps aside");
        Beside(Ann, horse, 1.6);
        _wild.World.SeatBody = horse.Body;
        Accept(Ann, horse);
        Assert.NotNull(horse.Ride);
        // What it was told last it still does.
        Run(Dt);
        var at = horse.At;
        Run(0.5);
        Assert.False(_wild.Shows.ContainsKey(horse.Body));
        Assert.Equal(at, horse.At);
        Assert.True(Until(() => horse.Ride is { Bucks: true }, 6), "they never sit on it");
        _herds.LetsGo(Ann);
        Assert.True(Until(() => horse.Ride is null, 6), "they never get off");
        Run(1);
        Assert.True(_wild.Shows.ContainsKey(horse.Body));
        Assert.NotEqual(HorseActs.UneasyLeft, horse.Mind.Act);
    }

    /// <summary>Somebody jogs beside a horse, and their connection hangs for a moment: where they are jumps on once. That isn't a sprint, and the herd stays. A sprint is one.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void AHiccupOfTheLineStartlesNoHerd(bool runs)
    {
        Comes();
        var horse = Horses[0];
        // Round it, always as near: first they stand there until it is used to them.
        double way = 0;
        void Goes(double speed) => Put(Ann, Flat.Of(horse.At).Along(way += speed * Dt / 5 * 180 / Math.PI, 5));
        Run(4, () => Goes(0));
        for (var i = 0; i < 4; i++)
        {
            Run(0.5, () => Goes(5));
            if (runs) Run(0.75, () => Goes(8));
            // A third of a second of the way at once.
            else Run(Dt, () => Goes(5 / Dt / 3));
            Run(8, () => Goes(0));
        }
        Assert.Equal(runs, horse.Mind.Mood is WildMood.Running or WildMood.Settling || Flat.Of(horse.At).To(Home) > 40);
    }

    [Fact]
    public void AHorseSetFreeTrotsOffAndIsGoneOnceNobodySeesIt()
    {
        // Also where the server has no wild horses.
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Put(Ann, new(5000, 5000));
        Run(1);
        var mine = new TamedHorse { Coat = "cream", Gifts = new(.9, .8, .7, .6, .5, .4) };
        _herds.Release(mine, new(5003, 0, 5000), 160);
        // As it stood: nobody sees that it is another body.
        Assert.Equal(160, _wild.World.Yaws[Assert.Single(_wild.Bodies)]);
        Run(0.2);
        var free = Assert.Single(Assert.Single(_herds.Freed).Horses);
        Assert.Equal(("cream", mine.Gifts), (_wild.CoatOf[free.Body], free.Deal.Gifts));
        Assert.InRange(Flat.Of(free.At).To(new(5000, 5000)), 2, 5);
        Assert.NotEqual(WildPace.Gallop, free.Mind.Pace);
        Run(25);
        Assert.InRange(Flat.Of(free.At).To(new(5000, 5000)), 35, 60);
        Assert.NotEqual(WildMood.Running, free.Mind.Mood);
        Assert.Equal("cream", _wild.CoatOf[free.Body]);
        // It is a wild horse like any other: whoever comes with food may win it.
        Beside(Ann, free);
        Feeds(Ann, free);
        Run(1);
        Assert.Equal(Ann.Value, free.Bond.Tamer);
        // The world never hears of it.
        Put(Ann, new(5000, 5400));
        Run(3);
        Assert.Empty(_herds.Freed);
        Assert.Empty(_wild.Bodies);
        Assert.DoesNotContain(_wild.Notes.Record.Herds.Values, h => h.Lost is { Count: > 0 });
    }

    [Fact]
    public void AHorseSetFreeFromItsStallComesBesideItsOwnerNotOnThem()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Put(Ann, new(5000, 5000));
        Run(1);
        _herds.Release(new TamedHorse(), new(5000, 0, 5000), null);
        Run(0.1);
        Assert.InRange(Flat.Of(Assert.Single(_herds.Freed).Horses[0].At).To(new(5000, 5000)), TheWild.Needs, 6);
        _herds.Reset();
        Assert.Empty(_wild.Bodies);
    }

    /// <summary>The answer to /horse herd, which can take some steps.</summary>
    private StableReply Visit(EntityId player, double yaw)
    {
        var answer = _herds.Visit(player, yaw);
        Assert.True(Until(() => answer.IsCompleted, WildNumbers.VisitWaits + 2), "they never hear of it");
        return answer.Result;
    }

    /// <summary>What /horse herd does: on any level ground, also where the world has no herds.</summary>
    [Fact]
    public void AnAdminsHerdStandsBeforeThemAndIsGoneOnceNobodySeesIt()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Assert.False(Visit(Ann, 0).Ok);
        Put(Ann, new(5000, 5000));
        Run(1);
        Assert.Equal((true, "admin/herd"), (Visit(Ann, 90).Ok, Visit(Ann, 90).Key));
        _herds.Reset();
        Assert.Equal("admin/herd", Visit(Ann, 90).Key);
        Run(6);
        var horses = Assert.Single(_herds.Freed).Horses;
        Assert.Equal(WildHerds.VisitorsAtOnce, horses.Count);
        // All of them are there, in the way Ann faces (90 is along X), and none so near that it runs from her.
        Assert.All(horses, h => Assert.False(h.Body.IsNone));
        Assert.All(horses, h => Assert.InRange(Flat.Of(h.At).To(new(5030, 5000)), 0, WildNumbers.HerdWide + 4));
        Assert.DoesNotContain(horses, h => h.Mind.Mood == WildMood.Running);
        Assert.Empty(_herds.Herds);
        // It is won like any other.
        Beside(Ann, horses[0]);
        Feeds(Ann, horses[0]);
        Run(1);
        Assert.Equal(Ann.Value, horses[0].Bond.Tamer);

        Put(Ann, new(5000, 5400));
        Run(3);
        Assert.Empty(_herds.Freed);
        Assert.Empty(_wild.Bodies);
        Assert.DoesNotContain(_wild.Notes.Record.Herds.Values, h => h.Lost is { Count: > 0 });
    }

    [Fact]
    public void AnAdminsHerdStandsBesideThemWhenThereIsWaterAheadAndThereAreNeverTooMany()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Put(Ann, new(5000, 5000));
        _wild.World.Water = at => at.X > 5010;
        Assert.True(Visit(Ann, 90).Ok);
        Run(6);
        Assert.All(Assert.Single(_herds.Freed).Horses, h => Assert.InRange(h.At.X, 4900, 5010));
        for (var i = 1; i < WildNumbers.BodiesAtOnce / WildHerds.VisitorsAtOnce; i++) Assert.True(Visit(Ann, 90).Ok);
        Assert.Equal("admin/herd-many", Visit(Ann, 90).Key);
        _herds.Reset();
        _wild.World.Water = _ => true;
        Assert.Equal("admin/herd-no-place", Visit(Ann, 90).Key);
        Assert.Empty(_herds.Freed);
    }

    /// <summary>With shroud ahead it stands beside them, also where the game says so only after a while; with shroud all round they hear that there is no place.</summary>
    [Fact]
    public void AnAdminsHerdDoesntStandInTheShroud()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Put(Ann, new(5000, 5000));
        foreach (var asks in (int[])[0, 20])
        {
            var asked = 0;
            _wild.Fog = at => ++asked <= asks ? Probe.Later : at.X > 5015 ? Probe.Yes : Probe.No;
            Assert.Equal("admin/herd", Visit(Ann, 90).Key);
            Assert.InRange(Assert.Single(_herds.Freed).Home.X, 4900, 5015);
            _herds.Reset();
        }
        _wild.Fog = _ => Probe.Yes;
        Assert.Equal("admin/herd-no-place", Visit(Ann, 90).Key);
        Assert.Empty(_herds.Freed);
        // Nobody can say anything about it at all.
        _wild.Fog = _ => Probe.Later;
        Assert.Equal("admin/herd", Visit(Ann, 90).Key);
    }

    /// <summary>The game answers only so many questions to the ground in a step, Kiln's 64 are for all mods together. In rough country more are needed.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(64)]
    public void AnAdminsHerdFindsTheOneLevelSpot(int looks)
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Put(Ann, new(5000, 5000));
        _wild.LooksAStep = looks;
        // Each spot that is looked at has a hole on one side, but for the last one but one.
        Flat[] spots = [.. from far in (double[])[30, 24, 38] from way in (double[])[0, 25, -25, 50, -50, 90, -90] select new Flat(5000, 5000).Along(90 + way, far)];
        var spot = spots[^2];
        Flat[] holes = [.. spots.Where(s => s != spot).Select(s => s.Along(270, WildNumbers.LookApart))];
        _wild.Land = at => (Probe.Yes, new(at.X, holes.Any(h => h.To(at) < 0.5) ? -10 : 0, at.Z), true);
        Assert.Equal("admin/herd", Visit(Ann, 90).Key);
        Assert.Equal(0, Flat.Of(Assert.Single(_herds.Freed).Home).To(spot), 0.01);
    }

    /// <summary>Whoever asks where the ground never comes hears of it, and so does whoever asks as the world ends.</summary>
    [Fact]
    public void WhoAsksForAHerdAlwaysGetsAnAnswer()
    {
        Put(Ann, new(5000, 5000));
        _wild.LooksAStep = 0;
        Assert.Equal("admin/herd-no-place", Visit(Ann, 90).Key);
        var late = _herds.Visit(Ann, 90);
        Run(0.1);
        Assert.False(late.IsCompleted);
        _wild.Closed = true;
        Run(0.1);
        Assert.Equal("horse/not-ready", late.Result.Key);
        Assert.Empty(_herds.Freed);
    }

    /// <summary>What players have built is ground too: no horse comes to stand on a wall, or beside one with its head in it.</summary>
    [Fact]
    public void NoHorseComesIntoTheWorldInAWall()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Put(Ann, new(5000, 5000));
        // Walls three metres high and half a metre thick, nine metres apart.
        static double Wall(double x) => Math.Abs(x - Math.Round(x / 9) * 9);
        _wild.Land = at => (Probe.Yes, new(at.X, Wall(at.X) < 0.25 ? 3 : 0, at.Z), true);
        _wild.World.GroundAt = above => Wall(above.X) < 0.25 ? above.Y > 3 ? (Probe.Yes, above with { Y = 3 }) : (Probe.No, default) : (Probe.Yes, above with { Y = 0 });
        _wild.World.Sight = (from, to) => Math.Floor(from.X / 9) != Math.Floor(to.X / 9) && Math.Min(from.Y, to.Y) < 3 ? Probe.No : Probe.Yes;
        Assert.True(Visit(Ann, 90).Ok);
        Run(12);
        Assert.Equal(WildHerds.VisitorsAtOnce, _wild.Born.Count);
        Assert.All(_wild.Born, at => Assert.True(at.Y == 0 && Wall(at.X) >= TheWild.Reaches, $"{Wall(at.X):0.0} m from a wall, {at.Y:0.0} m up"));
    }

    /// <summary>Where they stand under a roof there is no room for a horse to come out of nowhere. One that stood there already goes on from there.</summary>
    [Fact]
    public void AHorseSetFreeFromItsStallDoesNotComeIntoAHouse()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Put(Ann, new(5000, 5000));
        Run(1);
        _wild.World.Sight = (_, to) => to.Y > 3 ? Probe.No : Probe.Yes;
        _herds.Release(new TamedHorse(), new(5000, 0, 5000), null);
        Run(1);
        Assert.Empty(_herds.Freed);
        Assert.Empty(_wild.Bodies);
        _herds.Release(new TamedHorse(), new(5004, 0, 5000), 90);
        Run(0.1);
        Assert.Single(_wild.Bodies);
    }

    /// <summary>All squares about them have a herd, and more horses than may be there at once.</summary>
    [Fact]
    public void TheHerdsNextToAPlayerComeFirst()
    {
        var at = new Flat(Plan.Square.X * WildNumbers.Square + WildNumbers.Square / 2, Plan.Square.Z * WildNumbers.Square + WildNumbers.Square / 2);
        var plans = HerdSquare.Near(at, WildNumbers.SearchWithin).Select(s => HerdPlan.Of(5, s)).ToArray();
        Assert.True(plans.Sum(p => p.Size) > WildNumbers.BodiesAtOnce + TheWild.Herd.Most);
        // The farther off the earlier it is looked at.
        double Far(int i) => 130 - 10 * i;
        for (var i = 0; i < plans.Length; i++)
        {
            var home = at.Along(40 * i, Far(i));
            _wild.Notes.Found(plans[i].Square, new(home.X, 0, home.Z), 1, 1);
        }
        Put(Ann, at);
        Run(0.1);
        // Four herds always have room.
        Assert.All(plans.TakeLast(4), p => Assert.Contains(_herds.Herds, h => h.Plan.Square == p.Square));
        Assert.True(_herds.Herds.Sum(h => h.Horses.Count) <= WildNumbers.BodiesAtOnce);
    }

    /// <summary>Somebody who travels right into a meadow has no horse come where they stand.</summary>
    [Fact]
    public void NoHorseComesWhereAPlayerStands()
    {
        var place = HerdMind.Places(Home, WildDice.Mix(Plan.Seed, (ulong)_wild.Notes.Record.Day), Plan.Size + 4)[0];
        Put(Ann, place);
        Run(4);
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
        Assert.All(_wild.Born, at => Assert.True(Flat.Of(at).To(place) >= 2 * TheWild.Needs));
    }

    /// <summary>The next spot of a square may be its farthest one. The search used to wait there until a player came near, also with a meadow right beside them.</summary>
    [Fact]
    public void AHerdIsFoundAlsoWhereTheFirstSpotIsFarFromThePlayer()
    {
        _wild.Notes.Record.Herds.Clear();
        var spots = Plan.Spots().ToArray();
        var player = Enumerable.Range(0, 360).Select(way => spots[0].Along(way, 420)).First(at => HerdSquare.Near(at, WildNumbers.SearchWithin).Contains(Plan.Square));
        Put(Ann, player);
        Run(6);
        Assert.True(HerdBook.Stands(_wild.Notes.Find(Plan.Square)));
        Assert.Equal((spots[0].X, spots[0].Z), (_wild.Notes.Find(Plan.Square)!.X, _wild.Notes.Find(Plan.Square)!.Z));
    }

    /// <summary>Two players at the two ends of the map: each has their herds looked for, though only so many looks are taken in a step for all of them.</summary>
    [Fact]
    public void PlayersFarApartHaveTheirHerdsLookedForSideBySide()
    {
        _wild.Notes.Record.Herds.Clear();
        _wild.LooksAStep = WildNumbers.LooksPerStep;
        var far = new Flat(9000, 7000);
        Put(Ann, Home.Along(0, 60));
        Put(Ben, far);
        Run(12);
        Assert.True(HerdBook.Stands(_wild.Notes.Find(Plan.Square)));
        Assert.All(HerdSquare.Near(far, WildNumbers.SearchWithin / 2), square => Assert.NotNull(_wild.Notes.Find(square)));
    }

    /// <summary>Whoever leaves in the middle of a search, by the door or on wings, takes it with them: nothing is asked any more, nothing is struck off, and the next one who comes finds the meadow.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoLeavesInTheMiddleOfASearchTakesItWithThem(bool flies)
    {
        _wild.Notes.Record.Herds.Clear();
        var here = 0;
        _wild.Loads = at =>
        {
            if (at.X >= 5000) return false;
            here++;
            return true;
        };
        Put(Ann, Home.Along(0, 60));
        Run(2);
        Assert.True(here > 0);
        Assert.Empty(_wild.Notes.Record.Herds);

        if (flies) Put(Ann, new(9000, 7000));
        else Leaves(Ann);
        here = 0;
        Run(20);
        // Another second of it at the most: that often it is seen who is there.
        Assert.InRange(here, 0, WildNumbers.LooksPerStep * 31);
        Assert.DoesNotContain(_wild.Notes.Record.Herds.Keys, key => HerdSquare.Near(Home, WildNumbers.SearchWithin).Any(s => HerdBook.Key(s) == key));

        _wild.Loads = _ => false;
        Put(Ben, Home.Along(0, 60));
        Run(12);
        Assert.True(HerdBook.Stands(_wild.Notes.Find(Plan.Square)));
    }

    [Fact]
    public void ANewCountryIsLookedThroughAndNeverHoldsMoreHorsesThanAllowed()
    {
        _wild.Notes.Record.Herds.Clear();
        for (var i = 0; i < 400; i++)
        {
            Put(Ann, new(200 + i * 5, 900 + 200 * Math.Sin(i / 20.0)));
            Run(0.5);
        }
        Assert.InRange(_wild.Notes.Record.Herds.Values.Count(HerdBook.Stands), 5, 60);
        Assert.InRange(_wild.Most, TheWild.Herd.Least, WildNumbers.BodiesAtOnce);
        // Without players there is nothing.
        _wild.Players.Clear();
        Run(3);
        Assert.Empty(_wild.Bodies);
    }

    [Fact]
    public void WhereABaseStandsNowOrTheShroudIsNoHerdComes()
    {
        _wild.Base = at => at.To(Home) < 50;
        Put(Ann, Home.Along(0, 100));
        Run(0.5);
        Assert.False(_wild.Notes.Record.Herds[HerdBook.Key(Plan.Square)].Likes > 0);
        Run(10);
        Assert.All(_herds.Herds, h => Assert.True(Flat.Of(h.Home).To(Home) >= 50));

        _herds.Reset();
        _wild.Base = _ => false;
        _wild.Notes.Found(Plan.Square, new(Home.X, 0, Home.Z), 1, 1);
        Put(Ann, Home.Along(0, 10));
        _wild.Players[Ann] = _wild.Players[Ann] with { InShroud = true };
        Run(0.5);
        Assert.Empty(_wild.Bodies);
    }

    /// <summary>A valley full of shroud: the herd stands on the next of its spots that lies free, and nobody has to go into the shroud first to show it.</summary>
    [Fact]
    public void AMeadowInTheShroudIsNone()
    {
        _wild.Notes.Record.Herds.Remove(HerdBook.Key(Plan.Square));
        var spots = Plan.Spots().ToArray();
        var asked = 0;
        _wild.Fog = at => at != spots[0] && at != spots[1] ? Probe.No : ++asked < 20 ? Probe.Later : Probe.Yes;
        Put(Ann, Home.Along(0, 100));
        Run(12);
        var herd = _wild.Notes.Find(Plan.Square)!;
        Assert.Equal((spots[2].X, spots[2].Z, 3), (herd.X, herd.Z, herd.Tried));
        Assert.True(HerdBook.Stands(herd));
    }

    /// <summary>What an earlier version put into the shroud goes from there when somebody comes near.</summary>
    [Fact]
    public void AHerdOfAnEarlierVersionInTheShroudMovesOn()
    {
        _wild.Fog = at => at == Home ? Probe.Yes : Probe.No;
        Put(Ann, Home.Along(0, 100));
        Run(12);
        Assert.NotEqual(Home, new Flat(_wild.Notes.Find(Plan.Square)!.X, _wild.Notes.Find(Plan.Square)!.Z));
        Assert.True(HerdBook.Stands(_wild.Notes.Find(Plan.Square)));
        Assert.All(_wild.Born, at => Assert.True(Flat.Of(at).To(Home) > WildNumbers.HerdWide));
    }

    /// <summary>Somebody is there all at once, and the game has nothing loaded of the place yet: a herd in the book waits for the answer, or it would stand in the shroud.</summary>
    [Fact]
    public void AHerdOfAnEarlierVersionWaitsUntilTheShroudIsKnown()
    {
        var asked = 0;
        _wild.Fog = at => at != Home ? Probe.No : ++asked < 4 ? Probe.Later : Probe.Yes;
        Put(Ann, Home.Along(0, 100));
        Run(12);
        Assert.NotEqual(Home, new Flat(_wild.Notes.Find(Plan.Square)!.X, _wild.Notes.Find(Plan.Square)!.Z));
        Assert.All(_wild.Born, at => Assert.True(Flat.Of(at).To(Home) > WildNumbers.HerdWide));
    }

    /// <summary>The same in the open: the herd in the book comes as soon as the answer is there.</summary>
    [Fact]
    public void AHerdInTheOpenComesOnceTheShroudIsKnown()
    {
        var asked = 0;
        _wild.Fog = _ => ++asked < 4 ? Probe.Later : Probe.No;
        Put(Ann, Home.Along(0, 100));
        Run(12);
        Assert.Equal(Home, new Flat(_wild.Notes.Find(Plan.Square)!.X, _wild.Notes.Find(Plan.Square)!.Z));
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
    }

    /// <summary>Where the game never says whether there is shroud a herd comes all the same.</summary>
    [Fact]
    public void AShroudThatNobodyKnowsKeepsNoHerdAway()
    {
        _wild.Notes.Record.Herds.Remove(HerdBook.Key(Plan.Square));
        _wild.Fog = _ => Probe.Later;
        Put(Ann, Home.Along(0, 100));
        Run(20);
        Assert.True(HerdBook.Stands(_wild.Notes.Find(Plan.Square)));
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
    }

    [Fact]
    public void FewerHerdsOnTheServerGoOnlyWhereNobodySeesIt()
    {
        Comes();
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Run(3);
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
        Put(Ann, Home.Along(0, 150));
        Run(3);
        Assert.Empty(_wild.Bodies);
    }

    [Fact]
    public void ABodyTheGameTookAwayComesBackWhereNobodySeesIt()
    {
        Comes();
        var lost = Horses[1];
        // Where it is can't be said any more. Should it still be somewhere, it must not be there beside the new one.
        _wild.World.Gone.Add(lost.Body);
        Put(Ann, Home.Along(0, 60));
        Run(5);
        Assert.Equal(Plan.Size - 1, _wild.Bodies.Count);
        Put(Ann, Home.Along(0, 130));
        Run(5);
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
    }

    [Fact]
    public void ABodyThatComesTooLateIsTakenAwayAgain()
    {
        _wild.Birth = new();
        Put(Ann, Home.Along(0, 100));
        Run(1);
        Put(Ann, Home.Along(0, 400));
        Run(2);
        Assert.Empty(_herds.Herds);
        _wild.Birth.SetResult(_wild.Body("bay", default, 0));
        Assert.Empty(_wild.Bodies);
    }

    /// <summary>Said once, not in every step; and as soon as nothing is wrong any more they are there.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatGoesWrongAsOneIsToComeIsSaidOnceAndItTriesAgainLater(bool asItIsMade)
    {
        var land = _wild.Land;
        if (asItIsMade) (_wild.Birth = new()).SetException(new IndexOutOfRangeException("made up"));
        Put(Ann, Home.Along(0, 100));
        // It has found its meadow; from now on the game can't say anything about the ground there.
        Assert.True(Until(() => _herds.Herds.Count == 1, 5));
        var had = _wild.Bodies.Count;
        if (!asItIsMade) _wild.Land = at => at.To(Home) < 60 ? throw new IndexOutOfRangeException("made up") : land(at);
        Run(5);
        Assert.Contains("made up", Assert.Single(_wild.World.Warnings, said => said.Contains("come into the world", StringComparison.Ordinal)), StringComparison.Ordinal);
        // Other animals look for their homes there too: each says it once, and none of them holds up the rest.
        var looks = _wild.World.Warnings.Where(said => said.Contains("couldn't be looked at", StringComparison.Ordinal)).ToArray();
        Assert.Equal(looks.Length, looks.Select(said => said[..said.IndexOf(", it is tried", StringComparison.Ordinal)]).Distinct().Count());
        Assert.Equal(_wild.World.Warnings.Count, looks.Length + 1);
        Assert.Equal(had, _wild.Bodies.Count);
        (_wild.Birth, _wild.Land) = (null, land);
        Run(WildNumbers.BornAgain + 5);
        Assert.Equal(Plan.Size, _wild.Bodies.Count);
    }

    // --------------------------------------------------------------------------------------------------------- they live

    [Fact]
    public void TheyGrazeAndWanderAndNoneSlidesInAClipThatStands()
    {
        Comes();
        HashSet<uint> seen = [];
        uint[] stands = [.. HorseActs.All.Where(a => a != HorseActs.WalkLow).Select(a => a.Id), HorseClips.IdOf(Legs.Stand)];
        Dictionary<EntityId, WorldPosition> were = [];
        Run(120, () =>
        {
            foreach (var horse in Horses)
            {
                var now = _wild.World.Places[horse.Body];
                var moves = were.TryGetValue(horse.Body, out var was) && was.DistanceTo(now) > 1e-6;
                if (_wild.Shows.TryGetValue(horse.Body, out var step))
                {
                    Assert.False(moves && stands.Contains(step.Shows), "it slides in a clip");
                    seen.Add(step.Shows);
                }
                were[horse.Body] = now;
            }
        });
        Assert.All((WildAct[])[.. HorseActs.Grazing, HorseActs.WalkLow, HorseActs.Rest], act => Assert.Contains(act.Id, seen));
        Assert.Contains(HorseClips.IdOf(Legs.Walk), seen);
        Assert.Empty(_wild.Prompts);
    }

    [Fact]
    public void WhoRunsAtThemSendsThemOffAndOneOfThemCalls()
    {
        Comes();
        var at = Home.Along(0, 60);
        var ran = Until(() => Horses.Any(h => h.Mind.Mood == WildMood.Running), 12, () =>
        {
            at = at.Along(at.Toward(Home), 8 * Dt);
            Put(Ann, at);
        });
        Assert.True(ran, "nobody runs");
        Run(1.5);
        Assert.All(Horses, h => Assert.Equal(WildMood.Running, h.Mind.Mood));
        Assert.Single(_wild.Sounds, s => s.Cue == "whinny");
        Assert.Empty(_wild.Prompts);
    }

    [Fact]
    public void WhoeverMadeThemRunWasTooQuickAndNobodyElse()
    {
        Comes();
        Put(Ben, Home.Along(180, 25), sneaks: true);
        var at = Home.Along(0, 60);
        Assert.True(Until(() => Horses.Any(h => h.Mind.Mood == WildMood.Running), 12, () => Put(Ann, at = at.Along(at.Toward(Home), 8 * Dt))), "nobody runs");
        Run(1.5);
        Assert.All(Horses, h => Assert.Equal(WildMood.Running, h.Mind.Mood));
        // The others ran because the first one did.
        Assert.Equal([Ann], _wild.Hasty);
    }

    /// <summary>"Don't sprint, and sneak" is no help to somebody who stands there.</summary>
    [Fact]
    public void AHorseThatRunsFromAWeaponDoesNotRunFromSteps()
    {
        Comes();
        var horse = Horses[0];
        // They stand there with a drawn bow.
        Beside(Ann, horse, 6);
        _wild.Players[Ann] = _wild.Players[Ann] with { Armed = true };
        Assert.True(Until(() => horse.Mind.Mood == WildMood.Running, 10), "it stays");
        Assert.Empty(_wild.Hasty);
        Run(20);
        Assert.True(_herds.MayBeHit(horse.Body, Ann));
        Assert.Empty(_wild.Hasty);
    }

    [Fact]
    public void OnlyPlayersHurtThemAndOnlyWhereTheServerSaysSo()
    {
        Comes();
        var horse = Horses[0];
        Beside(Ann, horse);
        Run(0.3);
        Assert.False(_herds.MayBeHit(horse.Body, EntityId.None));
        Assert.NotEqual(WildMood.Running, horse.Mind.Mood);
        Assert.True(_herds.MayBeHit(horse.Body, Ann));
        Assert.Equal(WildMood.Running, horse.Mind.Mood);
        Run(20);
        _wild.Settings.Taming.WildHorsesCanBeHurt = false;
        Assert.False(_herds.MayBeHit(horse.Body, Ann));
        Assert.Equal(WildMood.Running, horse.Mind.Mood);
    }

    [Fact]
    public void ADeadHorseIsMissedForSomeDays()
    {
        Comes();
        var dead = Horses[0];
        _wild.Dead.Add(dead.Body);
        Run(1);
        Assert.DoesNotContain(dead, Horses);
        Assert.Contains(dead.Body, _wild.Bodies);                       // it lies there, and the game takes it away
        Assert.Equal([dead.Body], _wild.Forgotten);
        Assert.Equal(Plan.Size - 1, _wild.Notes.Horses(Plan, ["bay"]).Count);
        for (var day = 0; day < WildNumbers.DaysUntilNext; day++) _wild.Notes.Morning();
        Assert.Equal(Plan.Size, _wild.Notes.Horses(Plan, ["bay"]).Count);
    }

    [Fact]
    public void AReplacementJoinsALoadedHerdOnceNobodySeesItsMeadow()
    {
        Comes();
        var herd = Herd;
        var dead = Horses[0];
        var kept = Horses.Skip(1).ToArray();
        var keptBodies = kept.Select(h => h.Body).ToArray();
        _wild.Dead.Add(dead.Body);
        Run(1);
        Assert.Equal(Plan.Size - 1, Horses.Count);

        // One day short, out of sight but within GoBeyond: the old herd stays loaded and waits for the timer.
        Put(Ann, Home.Along(0, 125));
        for (var day = 1; day < WildNumbers.DaysUntilNext; day++) _wild.Notes.Morning();
        Run(3);
        Assert.Same(herd, Herd);
        Assert.Equal(Plan.Size - 1, Horses.Count);

        // On the return day while somebody watches the meadow, nothing pops in before their eyes.
        Put(Ann, Home.Along(0, 80));
        _wild.Notes.Morning();
        Run(3);
        Assert.Same(herd, Herd);
        Assert.Equal(Plan.Size - 1, Horses.Count);

        // Out of sight again (still within GoBeyond): the replacement joins while existing members stay intact.
        Put(Ann, Home.Along(0, 125));
        Assert.True(Until(() => Horses.Count == Plan.Size && Horses.All(h => !h.Body.IsNone), 6));
        Assert.Same(herd, Herd);
        Assert.All(kept, h => Assert.Contains(h, Horses));
        Assert.Equal(keptBodies, kept.Select(h => h.Body));
        var added = Assert.Single(Horses, h => h.Deal.Place == dead.Deal.Place);
        Assert.Equal(dead.Deal.Turn + 1, added.Deal.Turn);
        Assert.NotEqual(dead.Deal.Seed, added.Deal.Seed);
        Assert.Contains(added.Body, _wild.Bodies);
    }

    [Fact]
    public void ReplacementsInALoadedHerdRespectTheBodyCap()
    {
        Comes();
        var herd = Herd;
        _wild.Dead.Add(Horses[0].Body);
        _wild.Dead.Add(Horses[1].Body);
        Run(1);
        Assert.Equal(Plan.Size - 2, herd.Horses.Count);

        var stand = Home.Along(0, 125);
        Put(Ann, stand);
        Run(1);
        var spot = 0;
        while (_herds.All.Sum(h => h.Horses.Count) < WildNumbers.BodiesAtOnce)
        {
            var at = stand.Along(spot++ * 17, 5);
            _herds.Release(new TamedHorse(), new(at.X, 0, at.Z), 0);
        }
        Assert.Equal(WildNumbers.BodiesAtOnce, _herds.All.Sum(h => h.Horses.Count));

        for (var day = 0; day < WildNumbers.DaysUntilNext; day++) _wild.Notes.Morning();
        Run(3);
        Assert.Equal(Plan.Size - 2, herd.Horses.Count);
        Assert.Equal(WildNumbers.BodiesAtOnce, _herds.All.Sum(h => h.Horses.Count));

        // Free one slot: only one of the two waiting replacements joins.
        _wild.Dead.Add(_herds.Freed[0].Horses[0].Body);
        Run(3);
        Assert.Equal(Plan.Size - 1, herd.Horses.Count);
        Assert.Equal(WildNumbers.BodiesAtOnce, _herds.All.Sum(h => h.Horses.Count));

        // Free one more slot: the second joins too.
        _wild.Dead.Add(_herds.Freed[0].Horses[0].Body);
        Run(3);
        Assert.Equal(Plan.Size, herd.Horses.Count);
        Assert.Equal(WildNumbers.BodiesAtOnce, _herds.All.Sum(h => h.Horses.Count));
        Assert.All(herd.Horses, h => Assert.False(h.Body.IsNone));
    }

    [Fact]
    public void ABrokenOrTakenLoadedHerdDoesNotRepopulate()
    {
        Comes();
        var herd = Herd;
        var broken = Horses[0];
        Put(Ann, Home.Along(0, 145));
        _wild.Trips = body => { if (body == broken.Body) throw new InvalidOperationException("made up"); };
        Run(0.5);
        _wild.Trips = null;
        Assert.Equal(Plan.Size - 1, Horses.Count);
        Run(3);
        Assert.Equal(Plan.Size - 1, Horses.Count);

        // An unwanted herd that stays loaded only for a busy horse does not repopulate.
        _wild.Dead.Add(Horses[0].Body);
        Run(1);
        Assert.Equal(Plan.Size - 2, Horses.Count);
        var busy = Horses[0];
        busy.Taken = true;
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
        for (var day = 0; day < WildNumbers.DaysUntilNext; day++) _wild.Notes.Morning();
        Run(3);
        Assert.Same(herd, Herd);
        Assert.Equal(Plan.Size - 2, Horses.Count);

        // A base built at the meadow before the return day stops the replacement and gives up the spot.
        busy.Taken = false;
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        _wild.Base = at => at.To(Home) < 50;
        var born = _wild.Born.Count;
        Run(3);
        Assert.DoesNotContain(herd, _herds.Herds);
        Assert.All(_wild.Born.Skip(born), at => Assert.True(Flat.Of(at).To(Home) >= 50));
        Assert.All(_herds.Herds, h => Assert.True(Flat.Of(h.Home).To(Home) >= 50));
        var record = _wild.Notes.Find(Plan.Square)!;
        Assert.True(!HerdBook.Stands(record) || new Flat(record.X, record.Z).To(Home) >= 50);
    }

    // ----------------------------------------------------------------------------------------------------------- a taming

    [Fact]
    public void AHorseIsFedAndMountedAndWonAndGoesToItsStall()
    {
        var horse = Mounted();
        var body = horse.Body;
        Assert.Contains(_wild.Sounds, s => s == (body, "nicker"));
        Assert.False(_herds.MayBeHit(body, Ben));
        Assert.True(Until(() => horse.Ride is null, 60, () => Answers(horse)), "it never ends");
        var taken = Assert.Single(_wild.TakenIn);
        Assert.Equal((body, horse.Deal.Coat, horse.Deal.Gifts, 0.8), (taken.Body, taken.Coat, taken.Gifts, taken.Share));
        Assert.DoesNotContain(body, _wild.Bodies);
        Assert.Equal(["stable/tamed"], _wild.Lines);
        Assert.Equal(Plan.Size - 1, _wild.Notes.Horses(Plan, ["bay"]).Count);
        Assert.Contains("FeetDown", _moments.Names);
        // Nothing of a ridden war horse: no tack to hear, no tips, no mounted moment.
        Assert.DoesNotContain(_moments.Names, n => n is "Mounted" or "Dismounted" or "InStirrup" or "LeavingSeat" or "Climbing");
        Run(1);
        Assert.Equal(0, _wild.World.Held);
    }

    /// <summary>Throw and pose, lean and lean back: what the players see while it bucks. Horse and rider are asked for the same part in the same step, with the same start.</summary>
    [Fact]
    public void WhileItBucksTheHorseStandsAndTheRiderLeansWithTheKeys()
    {
        var horse = Mounted();
        var stands = _wild.World.Places[horse.Body];
        var held = _wild.World.HeldStill;
        Until(() => horse.Ride is null || !horse.Ride.Bucks, 60, () => Answers(horse));
        Assert.Equal(stands, _wild.World.Places[horse.Body]);
        Assert.True(_wild.World.HeldStill > held + 100);
        var ride = horse.Ride!;
        string[] clips = [HorseClips.Gathers, .. ride.Bucking.Row.SelectMany(m => (string[])[HorseClips.Waits, WildClips.Of(m.Kind)]), HorseClips.GivesUp];
        Assert.Equal(clips, _wild.World.Clips.Select(c => c.Name));
        Assert.Equal(clips, _wild.World.Starts.Select(s => s.Name));
        // The clip before goes only when the next one is there, in the same step.
        Assert.All(_wild.World.Clips.SkipLast(1), c => Assert.True(c.Clip.Disposed));
        Assert.False(_wild.World.Clips[^1].Clip.Disposed);

        var view = _wild.World.Views.Single();
        var swayed = view.Swayed.OfType<BarePose>().ToArray();
        var parts = swayed.Where((s, i) => i == 0 || swayed[i - 1].Name != s.Name).ToArray();
        Assert.Equal(_wild.World.Starts.Select(s => (WildPoses.Of(s.Name), s.In)), parts.Select(p => (p.Name, p.StartsIn)));
        // Against each kind of throw that this row had.
        foreach (var kind in ride.Bucking.Row.Select(m => m.Kind).Distinct())
            if (Bucking.Against(kind) is { } against) Assert.Contains(swayed, s => System.Numerics.Vector2.Dot(s.Lean, against) > 0.9f);
        // The body leans in its pose, and its place stays where the horse carries it.
        Assert.Equal(SaddlePolicy.SaddleOffset, _wild.World.Riding[Ann]);
        Assert.All(view.Shown, s => Assert.Equal(RiderAct.None, s.Act));
        Assert.StartsWith("bare_on_", view.Moves[0]);

        // It pants while they get down.
        Until(() => horse.Ride is null, Bucking.SecondsWon + 0.1);
        Assert.Equal(HorseClips.Winded, _wild.World.Clips[^1].Name);
        Assert.Equal(clips.Length + 1, _wild.World.Clips.Count);
    }

    /// <summary>On a Kiln that can't start two bodies together the horse kicks and rears as a ridden one does, and nobody falls: they get off.</summary>
    [Fact]
    public void WithoutTheClockItBucksWithTheClipsOfARiddenHorse()
    {
        _wild.World.KeepsTime = false;
        var horse = Mounted();
        Assert.True(Until(() => horse.Ride is null || !horse.Ride.Bucks, 60));
        var ride = horse.Ride!;
        Assert.Empty(_wild.World.Starts);
        var clips = ride.Bucking.Row.Take(ride.Bucking.At + 1).Select(m => WildClips.StandIn(horse.Mount, m.Kind)).OfType<string>();
        Assert.Equal(clips, _wild.World.Clips.Select(c => c.Name));
        var view = _wild.World.Views.Single();
        Assert.Contains(view.Shown, s => s.Act is RiderAct.Kick or RiderAct.Rear);
        Assert.All(view.Swayed, Assert.Null);
        Assert.True(Until(() => horse.Ride is null, 5));
        Assert.DoesNotContain(view.Moves, m => m is not null && WildPoses.Is(m));
        Assert.DoesNotContain(_wild.World.Shown, s => s.Note.Kind == WayKind.Fall);
    }

    [Fact]
    public void WhoDoesNothingFallsAndMayTryAgainOnceItIsCalm()
    {
        var horse = Mounted();
        Assert.True(Until(() => horse.Ride is null, 60));
        Assert.Empty(_wild.TakenIn);
        Assert.Equal(["wild/threw"], _wild.Lines);
        Assert.Equal(WildMood.Running, horse.Mind.Mood);
        Assert.Equal(WildNumbers.AfterFall, horse.Bond.Trust, 0.02);
        Assert.InRange(_wild.World.Riding[Ann].Position.Y, -0.1, 0.1);  // both feet on the ground
        Run(1);
        Assert.All(Horses.Where(h => h != horse), h => Assert.NotEqual(WildMood.Running, h.Mind.Mood));
        Run(14);
        Assert.NotEqual(WildMood.Running, horse.Mind.Mood);
        Beside(Ann, horse);
        Run(2);
        Assert.Empty(_wild.Prompts);
        // They wait beside it, and it comes to them.
        Run(TheWild.Of(horse.Deal.Rarity).CalmAfterFall);
        Assert.True(Until(() => Offers(horse, "prompt/feed"), 20));
        Assert.True(horse.Bond.Trust > 0.4);
    }

    /// <summary>A meal too many would be food for nothing: what is missing then is only their company.</summary>
    [Fact]
    public void AHorseThatHasEatenEnoughTakesNoMoreFood()
    {
        Comes();
        // One that wants few meals: a better horse knows her long enough by the last one.
        var horse = Horses.MinBy(h => h.Deal.Rarity)!;
        Beside(Ann, horse);
        while (!horse.Bond.Sated)
        {
            Feeds(Ann, horse);
            Eaten(horse);
            Run(0.3);
        }
        Assert.False(horse.Bond.Full);
        var food = _wild.Food;
        Assert.False(_wild.Prompts.ContainsKey(horse.Body));
        Assert.Equal(["wild/sated"], _wild.Lines);
        // A prompt from before.
        _ = _herds.Accepts(horse, Ann);
        // Ben stands nearer to its skin, so the prompt is his. She may press it too.
        Put(Ben, Flat.Of(horse.At).Along(horse.Yaw - 90, 1.3));
        Run(0.5);
        Assert.Equal(("prompt/feed", Ben), (_wild.Prompts[horse.Body].Key, _wild.Prompts[horse.Body].Reader));
        Accept(Ann, horse);
        Assert.Equal((food, Ann.Value), (_wild.Food, horse.Bond.Tamer));
        Assert.Equal(["wild/sated", "wild/sated"], _wild.Lines);
        Leaves(Ben);
        Assert.True(Until(() => Offers(horse, "prompt/get-on"), 20));
        Assert.Equal(food, _wild.Food);
    }

    /// <summary>The server stood still for a moment: nobody can have answered a sign in it.</summary>
    [Fact]
    public void ALongStepOfTheServerThrowsNobodyOff()
    {
        var horse = Mounted();
        for (var i = 0; i < 5; i++)
        {
            _herds.Tick(new SaddleTick(++_step, 5));
            Answers(horse);
        }
        Assert.True(horse.Ride is { Bucks: true });
        Assert.Equal(1, horse.Ride!.Bucking.Grip);
    }

    /// <summary>/dismount, for those who don't get on with the key.</summary>
    [Fact]
    public void TheCommandLetsGoToo()
    {
        var horse = Mounted();
        Assert.False(_herds.LetsGo(Ben));
        Assert.True(_herds.LetsGo(Ann));
        Assert.True(Until(() => horse.Ride is null, 5));
        Assert.Equal(["wild/threw"], _wild.Lines);
        Assert.False(_herds.LetsGo(Ann));
    }

    [Fact]
    public void WhoCrouchesLetsGo()
    {
        var horse = Mounted();
        Run(1.2);
        Until(() => horse.Ride is null, 5, () => _wild.World.Input.Current = FakeWorld.Keys(_step + 1, PlayerInputButtons.Sneak));
        Assert.Null(horse.Ride);
        Assert.Equal(["wild/threw"], _wild.Lines);
    }

    /// <summary>A controller's click of the stick is Sprint and Sneak at once. Pushed aside, as the signs ask for, it lets go of nothing.</summary>
    [Fact]
    public void AClickOfAPushedStickDoesntLetGo()
    {
        var horse = Mounted();
        Run(1.2);
        const PlayerInputButtons click = PlayerInputButtons.Sprint | PlayerInputButtons.Sneak;
        void Clicks(float side) => _wild.World.Input.Current = FakeWorld.Keys(_step + 1, click) with
        {
            Fields = PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, Move = new(side, 0),
        };
        Run(0.3, () => Clicks(1));
        Assert.True(horse.Ride is { Bucks: true });
        Until(() => horse.Ride is null, 5, () => Clicks(0));
        Assert.Null(horse.Ride);
        Assert.Equal(["wild/threw"], _wild.Lines);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void TheyFallWhereTheThrowSendsThem(int side)
    {
        var kind = side < 0 ? BuckThrow.Left : BuckThrow.Right;
        // The first horse that throws them off with this throw.
        for (var tries = 0; tries < 40; tries++)
        {
            using var scene = new WildLifeTests();
            var horse = scene.Mounted();
            scene.Until(() => horse.Ride!.Bucking.Phase == BuckPhase.Fell, 60);
            if (horse.Ride!.Bucking.Fallen != kind) continue;
            var ride = horse.Ride;
            // They hit the ground once, when the clip does.
            List<double> thuds = [];
            var since = 0.0;
            HorseEvents.Thrown += _ => thuds.Add(since);
            // Off with the kick: the way begins in that very step, and the horse finishes its throw without them.
            var world = scene._wild.World;
            Assert.Equal((WayKind.Fall, side < 0 ? MountSide.Left : MountSide.Right), (world.Shown[^1].Note.Kind, world.Shown[^1].Note.Side));
            Assert.Equal(side < 0 ? "bare_off_l" : "bare_off_r", world.Views.Single().Moves[^1]);
            Assert.Equal((WildClips.Of(kind), false), (world.Clips[^1].Name, world.Clips[^1].Clip.Disposed));
            var throws = ride.Bucking.Left;
            scene.Run(throws - 0.05);
            Assert.False(world.Clips[^1].Clip.Disposed);
            scene.Run(0.1);
            Assert.True(world.Clips[^1].Clip.Disposed);
            since = throws + 0.05;
            Assert.True(scene.Until(() => horse.Ride is null, 6, () => since += Dt));
            Assert.InRange(Assert.Single(thuds), Mounts.Default.Times.FallLandsAt - 0.1, Mounts.Default.Times.FallLandsAt + 0.15);
            Assert.Equal(side, Math.Sign(scene._wild.World.Riding[Ann].Position.X));
            Assert.Equal(WildRideEnd.Threw, ride.End);
            return;
        }
        Assert.Fail("no throw of this kind");
    }

    // ---------------------------------------------------------------------------------------------------------- bad ends

    /// <summary>It comes up to the hand, eats out of it to the end of its clip, and the hand is there for just that long.</summary>
    [Fact]
    public void AFedHorseComesToTheHandAndEatsOutOfIt()
    {
        Comes();
        var horse = Horses[0];
        Before(Ann, horse, 3.8);
        Feeds(Ann, horse);
        Assert.Empty(_wild.Hands);
        bool Shows() => _wild.Shows[horse.Body].Shows == HorseActs.EatHand.Id;
        var held = 0.0;
        Assert.True(Until(Shows, WildNumbers.EatsAnyway, () => held += _wild.Hands.Count > 0 ? Dt : 0), "it eats at once, or never");
        // The hand is out for its mouth, and hasn't gone down again before its lips have left it.
        Assert.InRange(held, 0.1, HandAhead);
        var ann = Flat.Of(_wild.Players[Ann].At);
        Assert.InRange(Flat.Of(horse.At).To(ann), TheWild.ComesTo - WildNumbers.HandSlack, TheWild.ComesTo + WildNumbers.HandSlack);
        Assert.InRange(LipsOffFood(horse), 0, 0.15);
        var hand = Assert.Single(_wild.Hands);
        Assert.Equal((Ann, FakeWild.Apple, false), (hand.Player, hand.Item, hand.IsEmpty));
        double empty = -1, seen = 0;
        Until(() => !Shows(), 9, () =>
        {
            seen += Dt;
            if (hand.IsEmpty && empty < 0) empty = seen;
        });
        Assert.InRange(empty, TheWild.Acts.TakesIt - 0.05, TheWild.Acts.TakesIt + 0.1);
        Assert.InRange(seen, TheWild.Acts.EatHand.Seconds - 0.05, TheWild.Acts.EatHand.Seconds + 0.3);
        Run(0.3);
        Assert.True(hand.Disposed);
        Assert.Single(_wild.Hands);
    }

    /// <summary>How far its lips are from the food in Ann's hand: 0.50 m to their right and 0.66 m ahead of them, as the clip holds it out, and 2.52 m before its middle, as its own clip reaches for it (art/anim/feeding.py).</summary>
    private double LipsOffFood(HerdHorse horse)
    {
        var (they, it) = (_wild.World.Yaws.GetValueOrDefault(Ann), horse.Yaw);
        var food = Flat.Of(_wild.Players[Ann].At).Along(they, 0.66).Along(they + 90, 0.50);
        return Flat.Of(horse.At).Along(it, 2.52).Along(it - 90, 0.075).To(food);
    }

    /// <summary>So many seconds at the most a hand comes out before the animal begins to reach for it. In the clips the hand begins to go down 0.27 s after the lips have left it (art/anim/feeding.py); much sooner, and it would go
    /// from under them.</summary>
    private const double HandAhead = 0.4;

    /// <summary>What the log says of the last feeding.</summary>
    private string Fed => _wild.Infos.Last(line => line.Contains("feeds the wild"));

    /// <summary>
    /// From wherever the prompt reaches, and before a wall that lets it no farther back: whoever pressed the key sees their hand held out with the food in it, once, turned towards it, and stands still for it
    /// until it has the food.
    /// </summary>
    [Theory]
    [InlineData(0, 0.3), InlineData(0, 1.4), InlineData(35, 0.8), InlineData(70, 0.2), InlineData(70, 1.4), InlineData(110, 0.4), InlineData(100, 1.3)]
    [InlineData(0, 0.3, true), InlineData(70, 0.2, true), InlineData(110, 0.4, true)]
    public void WhoeverPressesTheKeyHoldsOutTheirHand(double aside, double fromSkin, bool walled = false)
    {
        Comes();
        var horse = Horses[0];
        var (from, yaw) = (Flat.Of(horse.At), horse.Yaw);
        double SkinAt(double metres) => Hand.Skin(horse.Mount, Hand.On(new(from.X, 0, from.Z), yaw, new(from.Along(yaw + aside, metres).X, 0, from.Along(yaw + aside, metres).Z)));
        var far = 0.1;
        while (SkinAt(far) < fromSkin) far += 0.02;
        Put(Ann, from.Along(yaw + aside, far));
        if (walled) _wild.World.Sight = (_, _) => Probe.No;
        Feeds(Ann, horse);
        var at = Flat.Of(_wild.Players[Ann].At);
        var waited = 0.0;
        Assert.True(Until(() => _wild.Hands.Count > 0, WildNumbers.EatsAtLast + 1, () => waited += Dt), $"no hand: {Fed}");
        var hand = Assert.Single(_wild.Hands);
        Assert.Equal((Ann, FakeWild.Apple, false), (hand.Player, hand.Item, hand.IsEmpty));
        Assert.Contains("their hand is held out", Fed);
        // Whoever stands before it isn't kept waiting, though it has its nose in the grass.
        if (aside == 0) Assert.InRange(waited, 0, 1.2);
        var ahead = 0.0;
        Assert.True(Until(() => _wild.Shows[horse.Body].Shows == HorseActs.EatHand.Id, 2, () => ahead += Dt), "it doesn't eat what they hold out");
        Assert.InRange(ahead, 0, HandAhead);
        Assert.False(hand.IsEmpty);
        // They and it look at each other, and only a wall keeps it off its place.
        var off = Flat.Of(horse.At).To(at) - TheWild.ComesTo;
        if (!walled) Assert.True(Math.Abs(off) <= WildNumbers.HandSlack * 2, $"{off:0.00} m off after {waited:0.0} s");
        Assert.InRange(Math.Abs(Handling.Off(at.Toward(Flat.Of(horse.At)), _wild.World.Yaws.GetValueOrDefault(Ann))), 0, WildNumbers.HandTurns);
        if (!walled) Assert.InRange(LipsOffFood(horse), 0, 0.25);
        Assert.Equal(0, at.To(Flat.Of(_wild.Players[Ann].At)), 6);
        Assert.Equal((1, 1), (_wild.World.WalkHolds.Count(h => !h.Disposed), _wild.World.DodgeHolds.Count(h => !h.Disposed)));
        Assert.True(Until(() => hand.IsEmpty, TheWild.Acts.TakesIt + 0.1));
        Assert.Equal((false, 0, 0), (hand.Disposed, _wild.World.WalkHolds.Count(h => !h.Disposed), _wild.World.DodgeHolds.Count(h => !h.Disposed)));
        Eaten(horse);
        Assert.True(hand.Disposed);
        Assert.Single(_wild.Hands);
        Assert.Single(_wild.Infos, line => line.Contains("feeds the wild"));
    }

    /// <summary>A step aside while it comes: it comes to where they stand then.</summary>
    [Fact]
    public void ItComesToWhoeverHasTakenAStepMeanwhile()
    {
        Comes();
        var horse = Horses[0];
        Beside(Ann, horse, 1.8);
        Feeds(Ann, horse);
        Run(0.3);
        Assert.Empty(_wild.Hands);
        var at = Flat.Of(_wild.Players[Ann].At).Along(horse.Yaw + 180, 0.7);
        Put(Ann, at);
        Assert.True(Until(() => _wild.Hands.Count > 0, WildNumbers.EatsAtLast + 1), "no hand");
        Assert.True(Until(() => _wild.Shows[horse.Body].Shows == HorseActs.EatHand.Id, HandAhead), "it doesn't eat what they hold out");
        Assert.InRange(Flat.Of(horse.At).To(at), TheWild.ComesTo - WildNumbers.HandSlack * 2, TheWild.ComesTo + WildNumbers.HandSlack * 2);
    }

    /// <summary>With the food gone from their hand they may go, and take it back at the first step: in the clip their feet would slide.</summary>
    [Fact]
    public void OnceItHasTheFoodTheirFirstStepEndsIt()
    {
        Comes();
        var horse = Horses[0];
        Before(Ann, horse, 3.2);
        _wild.World.Walking.Add(Ann);
        Feeds(Ann, horse);
        Assert.True(Until(() => _wild.Hands.Count > 0, WildNumbers.EatsAtLast + 1), "no hand");
        Assert.True(Until(() => _wild.Hands[0].IsEmpty, HandAhead + TheWild.Acts.TakesIt + 0.1, () => Assert.True(_wild.Hands[0].IsEmpty || !_wild.Hands[0].Disposed)));
        Run(2 * Dt);
        Assert.True(_wild.Hands[0].Disposed);
        Assert.True(horse.Eats);
    }

    /// <summary>Where nothing is to be seen the log says why, once for each feeding, and it eats all the same.</summary>
    [Fact]
    public void WhereNoHandIsShownTheLogSaysWhy()
    {
        Comes();
        var horse = Horses[0];
        Before(Ann, horse, 3.2);
        _wild.NoHand = "the pose has no start";
        Feeds(Ann, horse);
        Eaten(horse);
        Assert.EndsWith("no hand is held out, for the pose has no start.", Fed);
        Assert.True(horse.Bond.Trust > 0);
        _wild.NoHand = null;
        // It has to turn and to go back first, and meanwhile they are off.
        Beside(Ann, horse, 1.8);
        Feeds(Ann, horse);
        Put(Ann, Flat.Of(horse.At).Along(horse.Yaw, 9));
        Eaten(horse);
        Assert.Contains("they have walked off", Fed);
        Assert.Equal((2, 0, 0), (_wild.Infos.Count(line => line.Contains("feeds the wild")), _wild.Hands.Count, _wild.World.WalkHolds.Count));
    }

    [Fact]
    public void WhoWalksOffWhileItEatsTakesTheirHandWithThem()
    {
        Comes();
        var horse = Horses[0];
        Before(Ann, horse, 3.2);
        Feeds(Ann, horse);
        Assert.True(Until(() => _wild.Hands.Count > 0, 6));
        Put(Ann, Flat.Of(_wild.Players[Ann].At).Along(90, 1.5));
        Run(0.4);
        Assert.True(_wild.Hands[0].Disposed);
        // It eats on: what is in its mouth is its own.
        Assert.Equal(HorseActs.EatHand.Id, _wild.Shows[horse.Body].Shows);
        // A blow in the middle of the next meal: it runs, and no hand is held out to nobody.
        Eaten(horse);
        Before(Ann, horse, 3.2);
        Feeds(Ann, horse);
        Assert.True(Until(() => _wild.Hands.Count > 1, 6));
        _herds.MayBeHit(horse.Body, Ben);
        Run(0.1);
        Assert.True(_wild.Hands[1].Disposed);
        Run(6);
        Assert.False(horse.Eats);
        Assert.Equal(WildMood.Running, horse.Mind.Mood);
        Assert.Equal(2, _wild.Hands.Count);
    }

    [Fact]
    public void NoFoodIsSaidAndNothingChanges()
    {
        Comes();
        _wild.Food = 0;
        var horse = Horses[0];
        Beside(Ann, horse);
        Feeds(Ann, horse);
        Assert.Equal(["wild/no-food"], _wild.Lines);
        Assert.Equal((0u, 0.0), (horse.Bond.Tamer, horse.Bond.Trust));
    }

    [Fact]
    public void AMealForAHorseThatRanMeanwhileIsGivenBack()
    {
        Comes();
        var horse = Horses[0];
        Beside(Ann, horse);
        _wild.Bag = new();
        Feeds(Ann, horse);
        Run(0.2);
        Assert.Empty(_wild.Prompts);
        _herds.MayBeHit(horse.Body, Ben);
        _wild.Bag.SetResult(_wild.Meal());
        Assert.Equal(1, _wild.GivenBack);
        Assert.Equal(0, horse.Bond.Trust);

        // The same when the horse is gone.
        _wild.Bag = new();
        Run(25);
        Beside(Ann, horse);
        Feeds(Ann, horse);
        _wild.Dead.Add(horse.Body);
        Run(0.5);
        _wild.Bag.SetResult(_wild.Meal());
        Assert.Equal(2, _wild.GivenBack);
    }

    [Fact]
    public void APressFromBehindDoesNotSpendFoodOnSomebodyElsesPrompt()
    {
        Comes();
        var horse = Horses[0];
        Before(Ann, horse, 2.4);
        Before(Ben, horse, -2.0);
        Assert.True(Until(() => Offers(horse, "prompt/feed"), 2));
        Assert.Equal(Ann, _wild.Prompts[horse.Body].Reader);
        var food = _wild.Food;
        Accept(Ben, horse);
        Assert.Equal(food, _wild.Food);
        Assert.False(horse.Eats);
        Accept(Ann, horse);
        Assert.Equal(food - 1, _wild.Food);
    }

    [Fact]
    public void SteppingBehindBeforePressingKeepsTheMealInTheBag()
    {
        Comes();
        var horse = Horses[0];
        Before(Ann, horse, 2.4);
        Assert.True(Until(() => Offers(horse, "prompt/feed"), 2));
        var food = _wild.Food;
        Before(Ann, horse, -2.0);
        Accept(Ann, horse);
        Assert.Equal(food, _wild.Food);
        Assert.False(horse.Eats);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(-5, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void APlayerAboveOrBelowDoesNotBlockTheFeedPrompt(double height, bool bridgeDeck)
    {
        Comes();
        var horse = Horses[0];
        if (bridgeDeck) _wild.World.GroundAt = above => (Probe.Yes, above with { Y = height });
        // Ben stands directly above or below the horse; nobody within reach gets a prompt yet.
        Put(Ben, Flat.Of(horse.At), y: height);
        Run(0.5);
        Assert.False(_wild.Prompts.ContainsKey(horse.Body));
        // Ann steps up to its nose while Ben stays directly overhead/underneath: Ann gets the prompt and feeds it.
        var nose = horse.Mount.Times.Outline.Front + 0.8;
        void Place()
        {
            Put(Ben, Flat.Of(horse.At), y: height);
            Before(Ann, horse, nose);
        }
        Place();
        Assert.True(Until(() => Offers(horse, "prompt/feed") && _wild.Prompts[horse.Body].Reader == Ann, 2, Place), "Ann never got the feed prompt");
        // PromptReach agrees: Ann has the prompt and Ben has none.
        var reach = new FakeReach
        {
            Height = _ => bridgeDeck ? height : 0,
            Places = { [horse.Body] = _wild.World.TransformOf(horse.Body)!.Value },
            People = { [Ann] = (_wild.Players[Ann].At, default), [Ben] = (_wild.Players[Ben].At, default) },
            Lit = { [horse.Body] = new(horse.Mount, "prompt/feed", _wild.Prompts[horse.Body].Reader) },
        };
        reach.Steps();
        Assert.Equal(horse.Body, reach.Picks.Of(Ann)?.Body);
        Assert.Equal(EntityId.None, reach.Picks.Of(Ben)?.Body);
        var food = _wild.Food;
        Accept(Ann, horse);
        Assert.Equal(food - 1, _wild.Food);
        Assert.True(horse.Eats);
        Assert.Equal(Ann.Value, horse.Bond.Tamer);
    }

    [Fact]
    public void ASatedFriendAboveDoesNotBlockAnotherPlayer()
    {
        Comes();
        var horse = Horses.MinBy(h => h.Deal.Rarity)!;
        Beside(Ann, horse);
        while (!horse.Bond.Sated)
        {
            Feeds(Ann, horse);
            Eaten(horse);
            Run(0.3);
        }
        Assert.False(horse.Bond.Full);
        Put(Ann, Flat.Of(horse.At).Along(0, WildNumbers.NearnessWithin + 5));
        Run(0.5);
        _wild.Told.Clear();
        // Ann (the sated friend) stands on a bridge directly above the horse; Ben stands at its nose below.
        var nose = horse.Mount.Times.Outline.Front + 0.8;
        void Place()
        {
            Put(Ann, Flat.Of(horse.At), y: 5);
            Before(Ben, horse, nose);
        }
        Place();
        Assert.True(Until(() => Offers(horse, "prompt/feed") && _wild.Prompts[horse.Body].Reader == Ben, 2, Place), "Ben was blocked by the sated friend overhead");
        Assert.Empty(_wild.Lines);
    }

    [Fact]
    public void APlayerOnAnEvenSlopeWithinReachStillGetsTheFeedPrompt()
    {
        Comes();
        var horse = Horses[0];
        var (origin, yaw) = (Flat.Of(horse.At), horse.Yaw);
        var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
        double Slope(WorldPosition p) => Math.Clamp(0.45 * ((p.X - origin.X) * sin + (p.Z - origin.Z) * cos), 0, 2.2);
        _wild.World.GroundAt = above => (Probe.Yes, above with { Y = Slope(above) });
        var stand = origin.Along(yaw, 3.6);
        Put(Ann, stand, y: Slope(new(stand.X, 0, stand.Z)));
        Assert.True(Until(() => Offers(horse, "prompt/feed") && _wild.Prompts[horse.Body].Reader == Ann, 2));
        var food = _wild.Food;
        Accept(Ann, horse);
        Assert.Equal(food - 1, _wild.Food);
        Assert.True(horse.Eats);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void AMealIsGivenBackWhenTheFeederIsGoneBeforeItComes(bool replaced)
    {
        Comes();
        var horse = Horses[0];
        Beside(Ann, horse);
        _wild.Bag = new();
        Feeds(Ann, horse);
        if (replaced) _wild.Players[Ann] = _wild.Players[Ann] with { Id = 900 };
        else Leaves(Ann);
        _wild.Bag.SetResult(_wild.Meal());
        Assert.Equal(1, _wild.GivenBack);
        Assert.Equal(0u, horse.Bond.Tamer);
        Assert.False(horse.Eats);
    }

    [Fact]
    public void AFailedLookAfterPaymentGivesTheMealBack()
    {
        Comes();
        var horse = Horses[0];
        Beside(Ann, horse);
        _wild.Bag = new();
        Feeds(Ann, horse);
        _wild.MissesNextLook = true;
        _wild.Bag.SetResult(_wild.Meal());
        Assert.Equal(1, _wild.GivenBack);
        Assert.Equal(0u, horse.Bond.Tamer);
        Assert.False(horse.Eats);
    }

    [Fact]
    public void TwoPlayersAtOnceOneIsServed()
    {
        Comes();
        var horse = Horses[0];
        var (at, side) = (Flat.Of(horse.At), horse.Yaw + 90);
        Put(Ann, at.Along(side, 2.4));
        Put(Ben, at.Along(side + 20, 2.7));
        Feeds(Ann, horse);
        Eaten(horse);
        // She steps back, and Ben is nearer now: the prompt is his, and the horse isn't.
        for (var step = 1; step <= 10; step++)
        {
            Put(Ann, at.Along(side, 2.4 + 0.05 * step));
            Run(WildNumbers.ThinksEvery);
        }
        Assert.True(Until(() => _wild.Prompts.TryGetValue(horse.Body, out var p) && p.Reader == Ben, 3));
        Accept(Ben, horse);
        Assert.Equal((Ben, "wild/taken"), (_wild.Told.Single().Player, _wild.Told.Single().Line.Key));
        Assert.Equal(Ann.Value, horse.Bond.Tamer);
        Assert.True(_herds.SeenBy(Ben)!.Value.Theirs);
        Assert.False(_herds.SeenBy(Ann)!.Value.Theirs);
    }

    [Fact]
    public void AFullStableIsSaidBeforeTheFirstMealAndAWonHorseWaitsForRoom()
    {
        Comes();
        _wild.Room = StableReply.No("stable/full", 8);
        var horse = Horses[0];
        Beside(Ann, horse);
        Feeds(Ann, horse);
        Assert.Equal(["stable/full"], _wild.Lines);
        Assert.Equal(100, _wild.Food);

        using var other = new WildLifeTests();
        horse = other.Mounted();
        other._wild.Answer = StableReply.No("stable/full", 8);
        Assert.True(other.Until(() => horse.Ride is null, 60, () => other.Answers(horse)));
        Assert.Equal(["stable/full"], other._wild.Lines);
        Assert.Contains(horse, other.Horses);
        Assert.NotEqual(WildMood.Running, horse.Mind.Mood);
        // They set one free, and the horse still knows them.
        other._wild.Answer = StableReply.Done("stable/tamed");
        Assert.True(other.Until(() => other.Offers(horse, "prompt/take-along"), 10, () => other.Beside(Ann, horse)));
        other.Accept(Ann, horse);
        Assert.DoesNotContain(horse, other.Horses);
        Assert.Equal(2, other._wild.TakenIn.Count);
    }

    [Fact]
    public void WhoIsGoneInTheMiddleLeavesNothingBehind()
    {
        var horse = Mounted();
        Run(1);
        Leaves(Ann);
        Run(0.2);
        Assert.Null(horse.Ride);
        Assert.Equal(0, _wild.World.Held);
        Assert.Contains(horse, Horses);
        Assert.Equal(WildNumbers.AfterFall, horse.Bond.Trust, 0.05);
        Assert.DoesNotContain(_wild.World.Seats.Values, s => s.Status is RideStatus.Boarding or RideStatus.Active);
    }

    /// <summary>At every other moment too: the connection is lost, or they fall dead, and the seat ends by itself.</summary>
    [Theory]
    [InlineData("climbs", false)]
    [InlineData("climbs", true)]
    [InlineData("has won", false)]
    [InlineData("has won", true)]
    [InlineData("falls", false)]
    [InlineData("falls", true)]
    public void AtNoMomentDoesARiderWhoIsGoneLeaveAnythingBehind(string moment, bool dies)
    {
        HerdHorse horse;
        if (moment == "climbs")
        {
            horse = Trusted();
            Beside(Ann, horse, 1.6);
            _wild.World.SeatBody = horse.Body;
            Accept(Ann, horse);
            Run(0.8);
            Assert.False(horse.Ride!.Bucks);
        }
        else
        {
            horse = Mounted();
            Assert.True(Until(() => !horse.Ride!.Bucks, 60, moment == "has won" ? () => Answers(horse) : null));
            Assert.Equal(moment == "has won" ? WildRideEnd.Won : WildRideEnd.Threw, horse.Ride!.End);
            Run(0.2);
        }
        // The stable knows nobody who has gone, and nobody's horse is given away.
        _wild.Answer = StableReply.No("horse/not-ready");
        Assert.NotNull(horse.Ride);
        // Somebody else is far off: with nobody at all the herd would go too.
        Put(Ben, Home.Along(0, 120));
        if (dies)
        {
            _wild.Players[Ann] = _wild.Players[Ann] with { Up = false };
            _wild.World.SetSeat(RideStatus.Ended, RideReason.Forced);
        }
        else Leaves(Ann);
        Run(1);
        Assert.Null(horse.Ride);
        Assert.Equal(0, _wild.World.Held);
        Assert.DoesNotContain(_wild.World.Seats.Values, s => s.Status is RideStatus.Boarding or RideStatus.Active);
        Assert.Contains(horse, Horses);
        Assert.NotEqual(WildMood.Held, horse.Mind.Mood);
        Assert.Equal(0u, horse.Bond.Tamer);
        // The herd goes on with its day, and somebody else may try.
        Run(40);
        Assert.Contains(horse.Body, _wild.Bodies);
        Assert.NotEqual(WildMood.Running, horse.Mind.Mood);
        Assert.True(horse.Bond.MayTame(Ben.Value));
        // And with the last player the whole herd is gone.
        Leaves(Ann);
        Leaves(Ben);
        Run(3);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_herds.Herds);
        Assert.Equal(0, _wild.Held);
    }

    [Fact]
    public void WhoIsGoneWhileTheirFoodIsOnItsWayLeavesAHorseThatIsFree()
    {
        Comes();
        var horse = Horses[0];
        Beside(Ann, horse);
        _wild.Bag = new();
        Feeds(Ann, horse);
        Assert.True(horse.Pays);
        // Somebody else is far off, so the herd stays.
        Put(Ben, Home.Along(0, 120));
        Leaves(Ann);
        Run(0.5);
        _wild.Bag.SetResult(_wild.Meal());
        Eaten(horse);
        Assert.Contains(horse, Horses);
        Assert.Contains(horse.Body, _wild.Bodies);
        Assert.True(horse.Bond.MayTame(Ben.Value));
        Assert.False(horse.Busy);
        Assert.NotEqual(WildMood.Held, horse.Mind.Mood);
        Assert.Equal(0u, horse.Bond.Tamer);
        Assert.Empty(_wild.Prompts);
    }

    [Fact]
    public void ADeadRiderIsThrownAndAHorseThatDiesLetsItsRiderGo()
    {
        var horse = Mounted();
        Run(1);
        _wild.World.SetSeat(RideStatus.Ended, RideReason.Forced);
        Run(0.1);
        Assert.Null(horse.Ride);
        Assert.Equal(WildMood.Running, horse.Mind.Mood);

        using var other = new WildLifeTests();
        horse = other.Mounted();
        other._wild.Dead.Add(horse.Body);
        other.Run(1);
        Assert.DoesNotContain(horse, other.Horses);
        Assert.Equal(0, other._wild.World.Held);
        Assert.DoesNotContain(other._wild.World.Seats.Values, s => s.Status is RideStatus.Boarding or RideStatus.Active);
    }

    [Fact]
    public void TheEndOfTheWorldGivesEverythingBack()
    {
        Mounted();
        Run(1);
        _wild.Closed = true;
        Run(Dt);
        Assert.Empty(_herds.Herds);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_wild.Prompts);
        Assert.Empty(_wild.Guarded);
        Assert.Equal(0, _wild.Held);
        _herds.Reset();
    }

    /// <summary>The stable answers after the world has ended: its horse is none of the next world's.</summary>
    [Fact]
    public void AnAnswerOfTheStableForAWorldThatEndedChangesNothing()
    {
        var horse = Mounted();
        _wild.Desk = new();
        Until(() => _wild.TakenIn.Count > 0, 60, () => Answers(horse));
        Run(1);
        Assert.DoesNotContain(horse.Body, _wild.Prompts.Keys);
        Assert.Contains(horse, Horses);
        _herds.Reset();
        _wild.TakenIn[0].Leave();
        _wild.Desk.SetResult(new TameResult(StableReply.Done("stable/tamed"), new TamedHorse()));
        Assert.Equal(Plan.Size, _wild.Notes.Horses(Plan, ["bay"]).Count);
    }

    [Fact]
    public void SomebodyWhoCantBeSeatedReadsWhy()
    {
        var horse = Trusted();
        Beside(Ann, horse, 1.6);
        _wild.World.SeatBody = horse.Body;
        _wild.World.RefuseBoarding = RideReason.OutOfRange;
        Accept(Ann, horse);
        Run(1);
        Assert.Null(horse.Ride);
        Assert.Equal(["ride/closer"], _wild.Lines);
        Assert.Contains(_wild.World.Notes, n => n.Contains("the seat said OutOfRange"));
        Assert.True(horse.Bond.Full);
        // On a horse of their own there is no prompt at all.
        _wild.Riding.Add(Ann);
        Run(0.5);
        Assert.Empty(_wild.Prompts);
    }

    [Theory]
    [InlineData(RideReason.Stale, true, "ride/no-input")]
    [InlineData(RideReason.Unavailable, true, "ride/no-input")]
    [InlineData(RideReason.Stale, false, "ride/unconfirmed")]
    [InlineData(RideReason.Unavailable, false, "ride/off")]
    [InlineData(RideReason.AuthorityLost, false, "ride/no-control")]
    [InlineData(RideReason.RiderBusy, false, "ride/other-ride")]
    public void AFullBarSurvivesASeatRefusalAndTheRiderKnowsWhy(RideReason reason, bool missingMovement, string key)
    {
        var horse = Trusted();
        Beside(Ann, horse, 1.6);
        _wild.World.SeatBody = horse.Body;
        _wild.World.MissingMovement = missingMovement;
        _wild.World.RefuseBoarding = reason;
        Accept(Ann, horse);
        Run(1);
        Assert.Equal([key], _wild.Lines);
        var note = Assert.Single(_wild.World.Notes, n => n.Contains($"the seat said {reason}"));
        Assert.Equal(missingMovement, note.Contains("can't read the rider's movement"));
        Assert.True(horse.Bond.Full);
        Assert.Null(horse.Ride);
        Assert.Empty(_wild.World.Seats);
        _wild.World.RefuseBoarding = RideReason.None;
        _wild.World.MissingMovement = false;
        Beside(Ann, horse, 1.6);
        Accept(Ann, horse);
        Assert.True(Until(() => horse.Ride is { Bucks: true }, 6));
    }

    /// <summary>Kiln started without what a seat needs: wild horses come and eat, but nobody can ever sit on one. They read it at the first apple, and keep it.</summary>
    [Fact]
    public void WhereNobodyCanBeSeatedTheyReadItBeforeTheyGiveTheirFood()
    {
        Comes();
        var horse = Horses[0];
        Beside(Ann, horse);
        _wild.World.NoSeats = "attachments.root did not start";
        var food = _wild.Food;
        Feeds(Ann, horse);
        Run(1);
        Assert.Equal(["ride/start-again"], _wild.Lines);
        Assert.Equal((food, 0), (_wild.Food, _wild.GivenBack));
        Assert.False(horse.Eats);
        Assert.Equal(0, horse.Bond.Trust);
        Assert.Contains(_wild.World.Notes, n => n.Contains("attachments.root did not start"));
        _wild.World.NoSeats = null;
        Feeds(Ann, horse);
        Eaten(horse);
        Assert.True(horse.Bond.Trust > 0);
    }

    /// <summary>It stopped working while they tamed one: the full bar is theirs, and they read what helps.</summary>
    [Theory]
    [InlineData(null), InlineData("nobody can get on a seat until the next start")]
    public void WithAFullBarTheyReadThatRidingHasToBeStartedAgain(string? riding)
    {
        var horse = Trusted();
        Beside(Ann, horse, 1.6);
        _wild.World.SeatBody = horse.Body;
        _wild.World.NoSeats = "attachments.root did not start";
        _wild.World.NoRiding = riding;
        _wild.World.Nameless.UnionWith([Ann, horse.Body]);
        Accept(Ann, horse);
        Run(1);
        Assert.Equal(["ride/start-again"], _wild.Lines);
        Assert.Contains(_wild.World.Notes, n => n.Contains("attachments.root did not start"));
        Assert.True(horse.Bond.Full);
        Assert.Null(horse.Ride);
        _wild.World.NoSeats = _wild.World.NoRiding = null;
        _wild.World.Nameless.Clear();
        Beside(Ann, horse, 1.6);
        Accept(Ann, horse);
        Assert.True(Until(() => horse.Ride is { Bucks: true }, 6));
    }

    /// <summary>Kiln has lost track of the player's body or the animal's: they read what helps, and the bar stays full.</summary>
    [Theory]
    [InlineData(true, "Kiln can't name the player's body")]
    [InlineData(false, "Kiln can't name the animal's body")]
    public void SomebodyKilnCantNameReadsWhatHelps(bool player, string why)
    {
        var horse = Trusted();
        Beside(Ann, horse, 1.6);
        _wild.World.SeatBody = horse.Body;
        _wild.World.Nameless.Add(player ? Ann : horse.Body);
        Accept(Ann, horse);
        Run(1);
        Assert.Equal(["ride/unconfirmed"], _wild.Lines);
        Assert.Contains(_wild.Infos, n => n.Contains(why));
        Assert.True(horse.Bond.Full);
        _wild.World.Nameless.Clear();
        Beside(Ann, horse, 1.6);
        Accept(Ann, horse);
        Assert.True(Until(() => horse.Ride is { Bucks: true }, 6));
    }

    /// <summary>The seat took them and gave up: they read it, the log says why, and they can try again at once.</summary>
    [Fact]
    public void SomebodyWhoseSeatGivesUpReadsItToo()
    {
        var horse = Trusted();
        Beside(Ann, horse, 1.6);
        _wild.World.SeatBody = horse.Body;
        _wild.World.GivesUpBoarding = RideReason.TimedOut;
        Accept(Ann, horse);
        Run(1);
        Assert.Null(horse.Ride);
        Assert.Equal(["ride/not-now"], _wild.Lines);
        Assert.Contains(_wild.World.Notes, n => n.Contains("the seat gave up before they sat, TimedOut"));
        Assert.True(horse.Bond.Full);
        _wild.World.GivesUpBoarding = RideReason.None;
        Beside(Ann, horse, 1.6);
        Accept(Ann, horse);
        Assert.True(Until(() => horse.Ride is { Bucks: true }, 6));
    }

    /// <summary>A server that can't move riders: straight onto its back, and off it on the spot.</summary>
    [Fact]
    public void WithoutMovingRidersItWorksToo()
    {
        _wild.World.CanMoveRiders = false;
        var horse = Mounted();
        Assert.True(Until(() => horse.Ride is null, 60, () => Answers(horse)));
        Assert.Single(_wild.TakenIn);
    }

    /// <summary>One whose place on the horse can't be changed sits there without the climb.</summary>
    [Fact]
    public void AClimbThatDoesNotWorkIsLeftOut()
    {
        var horse = Trusted();
        Beside(Ann, horse, 1.6);
        _wild.World.SeatBody = horse.Body;
        _wild.World.MoveRefusal = MoveAnswer.Never;
        Accept(Ann, horse);
        Assert.True(Until(() => horse.Ride is { Bucks: true }, 6));
        Assert.Equal(2, _wild.World.Seats.Count);
        Assert.Single(_wild.World.Views, v => !v.Stopped);
    }

    [Fact]
    public void ThePanelShowsTheNearestAndTheOneTheySitOn()
    {
        Comes();
        Assert.Null(_herds.SeenBy(Ann));
        var horse = Horses[1];
        Beside(Ann, horse, 1.5);
        Run(0.3);
        var seen = _herds.SeenBy(Ann)!.Value;
        Assert.Equal((horse.Body, horse.Deal.Gifts, 0.0, false), (seen.Body, seen.Gifts, seen.Trust, seen.Rides));
        Assert.Null(_herds.SeenBy(Ben));

        using var other = new WildLifeTests();
        horse = other.Mounted();
        var signs = 0;
        other.Until(() => horse.Ride is not { Bucks: true }, 60, () =>
        {
            var now = other._herds.SeenBy(Ann)!.Value;
            Assert.True(now.Rides || !horse.Ride!.Bucks);
            if (now.Sign is not null) signs++;
            other.Answers(horse);
        });
        Assert.True(signs > 20);
    }

    private static string WithThanks()
    {
        var file = (JsonObject)JsonNode.Parse(Mounts.Files()["horse"]!)!;
        file["parts"]!["herds"]!["tamed"]!["thanks"] = "shake";
        return file.ToJsonString();
    }

    /// <summary>Winning a mount that thanks its winner, then leaving during the thanks while another character takes that slot, must never hand the mount to the replacement character.</summary>
    [Fact]
    public void AWinDuringThanksIsNeverGivenToTheNextCharacterInThatSlot()
    {
        using var lives = Mounts.With("horse", WithThanks());
        var plan = HerdPlan.Of(5, new(3, 3));
        var home = plan.Spots().First();
        var wild = new FakeWild();
        wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++) wild.Notes.Nothing(new(x, z), 1);
        wild.Notes.Found(plan.Square, new(home.X, 0, home.Z), 1, 1);
        var herds = new WildHerds(wild, wild.World, null!);
        var annKey = new CharacterKey(5, Guid.NewGuid());
        var benKey = new CharacterKey(6, Guid.NewGuid());
        var camKey = new CharacterKey(7, Guid.NewGuid());
        wild.World.Characters[Ann] = annKey;
        wild.World.Characters[Ben] = benKey;
        ulong step = 0;
        void PutOne(EntityId player, uint id, Flat at)
        {
            wild.Players[player] = new WildVisitor(player, id, new(at.X, 0, at.Z));
            wild.World.Places[player] = new(at.X, 0, at.Z);
        }
        bool StepUntil(Func<bool> done, double most, Action? each = null)
        {
            for (var t = 0.0; t < most && !done(); t += Dt)
            {
                each?.Invoke();
                (wild.World.Asked, wild.Looked) = (false, 0);
                herds.Tick(new SaddleTick(++step, Dt));
                wild.Obey(Dt);
                wild.World.StepMoves();
                wild.World.SeatAll();
            }
            return done();
        }
        // Keep Ben nearby so the herd stays loaded after Ann leaves.
        PutOne(Ann, Ann.Value, home.Along(0, 100));
        PutOne(Ben, Ben.Value, home.Along(0, 60));
        StepUntil(() => false, 4);
        var horse = Assert.Single(herds.Herds).Horses[0];
        void BesideOne(EntityId player, uint id, double metres = 2.4) => PutOne(player, id, Flat.Of(horse.At).Along(horse.Yaw + 90, metres));
        BesideOne(Ann, Ann.Value);
        for (var meals = 0; meals < 12 && !(wild.Prompts.TryGetValue(horse.Body, out var p) && p.Key == "prompt/get-on"); meals++)
        {
            Assert.True(StepUntil(() => wild.Prompts.TryGetValue(horse.Body, out var q) && q.Key == "prompt/feed", 20));
            wild.Prompts[horse.Body].Accept(Ann);
            Assert.True(StepUntil(() => !horse.Eats, WildNumbers.EatsAnyway + horse.Life.Acts.EatHand.Seconds + 1));
            StepUntil(() => false, 0.5);
            StepUntil(() => wild.Prompts.TryGetValue(horse.Body, out var q) && q.Key == "prompt/get-on", horse.Bond.Trust > WildNumbers.FromMeals - 0.01 ? 20 : 0);
        }
        BesideOne(Ann, Ann.Value, 1.6);
        wild.World.SeatBody = horse.Body;
        wild.Prompts[horse.Body].Accept(Ann);
        Assert.True(StepUntil(() => horse.Ride is { Bucks: true }, 6));
        Assert.True(StepUntil(() => horse.Ride is null, 60, () =>
            wild.World.Input.Current = FakeWorld.Keys(step + 1) with { Move = herds.SeenBy(Ann)?.Sign ?? default }));
        Assert.NotNull(horse.Thanks);
        Assert.Equal(Ann.Value, horse.WonBy);

        // Ann leaves during the rub, and Cam takes Ann's EntityId slot.
        wild.Players.Remove(Ann);
        wild.World.Characters[Ann] = camKey;
        PutOne(Ann, 900, Flat.Of(horse.At).Along(horse.Yaw + 90, 2.0));
        StepUntil(() => false, WildNumbers.ThanksMost + 1);

        Assert.Empty(wild.TakenIn);
        Assert.Null(horse.Thanks);
        Assert.Contains(horse, Assert.Single(herds.Herds).Horses);
        Assert.NotEqual(WildMood.Held, horse.Mind.Mood);
        Assert.False(wild.Prompts.TryGetValue(horse.Body, out var prompt) && prompt.Key == "prompt/take-along");

        // When the winning character returns in a new slot, only they can take the mount.
        var annBack = new EntityId(25);
        wild.World.Characters[annBack] = annKey;
        BesideOne(annBack, Ann.Value, 2.0);
        Assert.True(StepUntil(() => wild.Prompts.TryGetValue(horse.Body, out var q) && q.Key == "prompt/take-along" && q.Reader == annBack, 5));
        wild.Prompts[horse.Body].Accept(annBack);
        Assert.Single(wild.TakenIn);
        Assert.DoesNotContain(horse, Assert.Single(herds.Herds).Horses);
    }

    /// <summary>Leaving after winning the bucking while dismounting, and having another character take the slot, must not give them the mount.</summary>
    [Fact]
    public void AWinDuringDismountIsNeverGivenToTheNextCharacterInThatSlot()
    {
        var horse = Mounted();
        Put(Ben, Home.Along(0, 60));
        Assert.True(Until(() => horse.Ride is { End: WildRideEnd.Won }, 60, () => Answers(horse)));
        Assert.NotNull(horse.Ride);

        _wild.Told.Clear();
        _wild.World.Characters[Ann] = new CharacterKey(7, Guid.NewGuid());
        _wild.Players[Ann] = new WildVisitor(Ann, 900, new(horse.At.X + 2, 0, horse.At.Z));
        _wild.World.Places[Ann] = new(horse.At.X + 2, 0, horse.At.Z);
        Run(1);

        Assert.Null(horse.Ride);
        Assert.Empty(_wild.TakenIn);
        Assert.Empty(_wild.Told);
        Assert.Contains(horse, Horses);
        Assert.NotEqual(WildMood.Held, horse.Mind.Mood);
    }
}
