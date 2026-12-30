// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>An animal's own game in the middle of the herds (src/Wild/Play/WildHerds.Play.cs), with a game made up here: a prompt, a ride and a prize in the middle of it, and what the herd does before and after.</summary>
public sealed class WildPlayHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16), Ben = new(17);

    /// <summary>Each of them has a game of its own.</summary>
    private sealed class Games : IPlayLife
    {
        internal bool Food = true;
        public bool Eats => Food;
        public IWildPlay Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with) => new Game(host);
    }

    /// <summary>It begins when somebody is within two metres, and does what the test says.</summary>
    private sealed class Game(IPlayHost host) : IWildPlay
    {
        internal IPlayHost Host { get; } = host;
        internal bool Begun, Over;
        internal double Share = 1;
        internal (string, EntityId)? Prompt;
        public bool TamedByOne { get; internal set; } = true;
        public uint Keeps { get; internal set; }
        public double Spares { get; internal set; }
        public bool Brawls { get; internal set; }
        internal List<WildRideEnd> Ends { get; } = [];
        internal List<uint> Hurts { get; } = [];
        internal int Settled;
        /// <summary>The longest step it was told of.</summary>
        internal double Longest;
        internal Action<WildVisitor> OnAccept = _ => { };
        internal Func<IReadOnlyList<WildVisitor>, (string Key, EntityId Reader)?>? OnOffer;

        public bool Plays => Begun && !Over;
        public bool Gone => false;
        public bool GoneToday => false;
        public void Looks(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players) => Begun |= !Over && players.Any(one => Flat.Of(one.At).To(Flat.Of(at)) < 2);
        public WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine)
        {
            Longest = Math.Max(Longest, seconds);
            return new(yaw, yaw, 0, 0, 0);
        }
        public void Hurt(uint by) => Hurts.Add(by);
        public double Takes(uint by) => Share;
        public (string Key, EntityId Reader)? Offer(IReadOnlyList<WildVisitor> players) => OnOffer is not null ? OnOffer(players) : Prompt;
        public void Accepts(WildVisitor who) => OnAccept(who);
        public void Rode(WildRideEnd end, uint who)
        {
            Ends.Add(end);
            if (end == WildRideEnd.Won) Over = true;
        }
        public double? Trust(uint who) => 0.4;
        public void Settles() => Settled++;
    }

    private readonly IDisposable _lives = Mounts.With("horse", Mounts.Files()["horse"]!);
    private readonly Games _games = new();
    private Game _game = null!;
    private readonly FakeWild _wild = new();
    private readonly WildHerds _herds;
    private readonly Flat _home;
    private ulong _step;

    public WildPlayHerdTests()
    {
        Mounts.Default.Wild!.Plays = _games;
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        var plan = HerdPlan.Of(5, new(3, 3));
        _home = plan.Spots().First();
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++) _wild.Notes.Nothing(new(x, z), 1);
        _wild.Notes.Found(plan.Square, new(_home.X, 0, _home.Z), 1, 1);
        _herds = new WildHerds(_wild, _wild.World, null!);
        _wild.World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _wild.World.Characters[Ben] = new CharacterKey(6, Guid.NewGuid());
    }

    public void Dispose() => _lives.Dispose();

    private void Put(EntityId player, Flat at)
    {
        _wild.Players[player] = new WildVisitor(player, player.Value, new(at.X, 0, at.Z), Sneaks: true);
        _wild.World.Places[player] = new(at.X, 0, at.Z);
    }

    private bool Until(Func<bool> done, double most)
    {
        for (var t = 0.0; t < most && !done(); t += Dt)
        {
            (_wild.World.Asked, _wild.Looked) = (false, 0);
            _herds.Tick(new SaddleTick(++_step, Dt));
            _wild.Obey(Dt);
            _wild.World.StepMoves();
            _wild.World.SeatAll();
        }
        return done();
    }

    private HerdHorse _horse = null!;
    private string? Prompt => _wild.Prompts.TryGetValue(_horse.Body, out var prompt) ? prompt.Key : null;

    private HerdHorse Begins()
    {
        Put(Ann, _home.Along(0, 100));
        Until(() => false, 4);
        _horse = _herds.Herds.Single().Horses[0];
        Assert.False(_horse.Plays);
        Put(Ann, Flat.Of(_horse.At).Along(_horse.Yaw + 90, 1.6));
        Assert.True(Until(() => _horse.Plays, 5), "it doesn't begin its game");
        _game = (Game)_horse.Play!;
        return _horse;
    }

    /// <summary>At its game it has no prompt but its game's, it stands in front of them, and its game says how far they have come.</summary>
    [Fact]
    public void AtItsGameItHasThePromptAndTheBarOfItsGame()
    {
        var horse = Begins();
        Until(() => false, 1);
        Assert.Null(Prompt);
        Assert.Equal(0.4, _herds.SeenBy(Ann)!.Value.Trust);
        _game.Prompt = ("prompt/get-on", Ann);
        Assert.True(Until(() => Prompt == "prompt/get-on", 1));
        // Whoever else presses a key there is nobody to it.
        uint? pressed = null;
        _game.OnAccept = who => pressed = who.Id;
        Put(Ben, Flat.Of(horse.At).Along(horse.Yaw - 90, 1.6));
        Until(() => false, 0.1);
        _wild.Prompts[horse.Body].Accept(Ben);
        Assert.Null(pressed);
        _wild.Prompts[horse.Body].Accept(Ann);
        Assert.Equal(16u, pressed);
    }

    /// <summary>A press on an animal at its game reads players once, checking the prompt and handling the press with the same current visitor.</summary>
    [Fact]
    public void AKeyPressChecksThePromptAndHandlesItFromOneVisitorLook()
    {
        var horse = Begins();
        var (looks, offered, accepted) = (0, (WildVisitor?)null, (WildVisitor?)null);
        _game.OnOffer = players =>
        {
            var ann = players.FirstOrDefault(p => p.Entity == Ann);
            if (ann.Entity.IsNone || Flat.Of(ann.At).To(Flat.Of(horse.At)) > 3) return null;
            offered = ann;
            return ("prompt/get-on", Ann);
        };
        _game.OnAccept = who => accepted = who;
        Put(Ann, Flat.Of(horse.At).Along(horse.Yaw + 90, 6));
        Until(() => false, WildNumbers.ThinksEvery + Dt);
        Assert.Null(Prompt);
        var inside = Flat.Of(horse.At).Along(horse.Yaw - 90, 1.6);
        Put(Ann, inside);
        Until(() => false, Dt);
        Assert.Equal("prompt/get-on", Prompt);
        offered = null;
        _wild.OnVisitors = () =>
        {
            if (++looks > 1) _wild.Players[Ann] = _wild.Players[Ann] with { At = new(99, 0, 99), Id = Ann.Value + 1 };
        };
        _wild.Prompts[horse.Body].Accept(Ann);
        _wild.OnVisitors = null;
        Assert.Equal(1, looks);
        Assert.NotNull(offered);
        Assert.Equal(offered, accepted);
        Assert.Equal(inside, Flat.Of(accepted!.Value.At));
    }

    /// <summary>It takes the share of a blow that its game says, and hears of each.</summary>
    [Theory]
    [InlineData(1), InlineData(0.25), InlineData(0)]
    public void OfABlowItTakesWhatItsGameSays(double share)
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        var horse = Begins();
        _game.Share = share;
        Assert.Equal(share, _herds.Counts(horse.Body, Ann));
        Assert.Equal([16u], _game.Hurts);
        Assert.Equal(0, _herds.Counts(horse.Body, EntityId.None));
    }

    /// <summary>Ann has done something for it already. Ben's blow does nothing and he is told why; hers counts, and in a fight everybody's does. Dead, she keeps nobody from it.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void NobodyLosesItToSomebodyElsesBlow(bool brawls)
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        var horse = Begins();
        (_game.Keeps, _game.Brawls) = (Ann.Value, brawls);
        Put(Ben, _home.Along(0, 60));
        Until(() => false, 1);
        Assert.Empty(_wild.Told);
        Assert.Equal(brawls ? 1 : 0, _herds.Counts(horse.Body, Ben));
        Assert.Equal(brawls ? [17u] : [], _game.Hurts);
        Until(() => false, 1);
        Assert.Equal(brawls ? [] : [(Ben, "wild/taken")], _wild.Told.Select(t => (t.Player, t.Line.Key)));
        _game.Hurts.Clear();
        Assert.Equal(1, _herds.Counts(horse.Body, Ann));
        Assert.Equal([16u], _game.Hurts);
        _wild.Players[Ann] = _wild.Players[Ann] with { Up = false };
        Until(() => false, 1);
        Assert.Equal(1, _herds.Counts(horse.Body, Ben));
    }

    /// <summary>Its game over, it stays Ann's to feed: Ben, who stands nearer, neither has the prompt nor keeps it from her, and is told that somebody tames it. Once she is gone it is anybody's.</summary>
    [Fact]
    public void AfterItsGameWhoeverPlayedItFeedsIt()
    {
        var horse = Begins();
        _game.Keeps = Ann.Value;
        Until(() => false, 0.2);
        _game.Over = true;
        Put(Ben, Flat.Of(horse.At).Along(horse.Yaw - 90, 1.2));
        Assert.True(Until(() => Prompt == "prompt/feed", 15));
        Until(() => false, 1);
        Assert.Equal(Ann, _wild.Prompts[horse.Body].Reader);
        Assert.Equal([(Ben, "wild/taken")], _wild.Told.Select(t => (t.Player, t.Line.Key)));
        Assert.False(horse.Bond.MayTame(Ben.Value));
        // She is too far off for the prompt: Ben doesn't get it for that (lab three-1: he read "Feed", and pressing it only said that somebody tames it).
        Put(Ann, Flat.Of(horse.At).Along(horse.Yaw, 9));
        Until(() => false, 1);
        Assert.Null(Prompt);
        // Dead she keeps it from nobody.
        _wild.Players[Ann] = _wild.Players[Ann] with { Up = false };
        Assert.True(Until(() => Prompt == "prompt/feed", 5));
        Assert.Equal(Ben, _wild.Prompts[horse.Body].Reader);
    }

    /// <summary>Nobody keeps it for ever once its game is over: not who dies, leaves the server or goes away, not who stands there and does nothing, and not who fell off and gave up.</summary>
    [Theory]
    [InlineData("dies", 1), InlineData("leaves", 1), InlineData("goes", WildNumbers.TamerAway + 1), InlineData("stands", WildNumbers.TamerIdle + 1), InlineData("fell", WildNumbers.TamerAway + 1), InlineData("strikes", 3)]
    public void WhoeverPlayedItDoesntKeepItForEver(string how, double within)
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        var horse = Begins();
        _game.Keeps = Ann.Value;
        Until(() => false, 0.2);
        _game.Over = true;
        Put(Ben, Flat.Of(horse.At).Along(horse.Yaw - 90, 1.2));
        Until(() => false, 1);
        Assert.False(horse.Bond.MayTame(Ben.Value));
        Assert.Equal(0, _herds.Counts(horse.Body, Ben));
        switch (how)
        {
            case "dies": _wild.Players[Ann] = _wild.Players[Ann] with { Up = false }; break;
            case "leaves": _wild.Players.Remove(Ann); break;
            case "goes": Put(Ann, _home.Along(0, 60)); break;
            case "fell":
                horse.Bond.Threw();
                Put(Ann, _home.Along(0, 60));
                break;
            // Its game begins again, and says itself whose it is.
            case "strikes":
                (_game.Over, _game.Begun, _game.Keeps) = (false, true, 0);
                break;
        }
        Assert.True(Until(() => horse.Bond.MayTame(Ben.Value), within), "it is still hers");
        Assert.NotEqual(0, _herds.Counts(horse.Body, Ben));
    }

    /// <summary>One that several tame together, as the turtle: that one of them has won it changes nothing for the others. Their blows count as before, and nobody is told anything.</summary>
    [Fact]
    public void OneThatSeveralTameTogetherIsNobodysAlone()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        var horse = Begins();
        _game.TamedByOne = false;
        _wild.Answer = StableReply.No("stable/full");
        Assert.True(_game.Host.Won(_wild.Players[Ann]));
        _game.Over = true;
        Until(() => false, 1);
        Assert.Equal((false, Ann.Value, Ann.Value), (horse.Plays, horse.WonBy, horse.Bond.Tamer));
        Put(Ben, Flat.Of(horse.At).Along(horse.Yaw - 90, 1.2));
        Until(() => false, 1);
        Assert.Equal(1, _herds.Counts(horse.Body, Ben));
        Assert.DoesNotContain("wild/taken", _wild.Told.Select(t => t.Line.Key));
    }

    /// <summary>Ann has won it, and her stable has no room. After two minutes in which she did nothing for it Ben could kill it before her eyes, or have it for one meal.</summary>
    [Fact]
    public void WhoeverHasWonItDoesntLoseItWhileTheirStableIsFull()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        var horse = Begins();
        _wild.Answer = StableReply.No("stable/full");
        Assert.True(_game.Host.Won(_wild.Players[Ann]));
        _game.Over = true;
        Until(() => false, 1);
        Put(Ann, Flat.Of(horse.At).Along(0, 12));
        Until(() => false, WildNumbers.TamerIdle + 5);
        Assert.Equal((0u, Ann.Value), (horse.Bond.Tamer, horse.WonBy));
        _wild.Told.Clear();
        Put(Ben, Flat.Of(horse.At).Along(horse.Yaw - 90, 1.2));
        Until(() => false, 2);
        Assert.Null(Prompt);
        Assert.Equal([(Ben, "wild/taken")], _wild.Told.Select(t => (t.Player, t.Line.Key)));
        Assert.Equal(0, _herds.Counts(horse.Body, Ben));
        Assert.Equal(Ann.Value, horse.WonBy);
        // Back beside it she has the prompt, though Ben stands nearer.
        Put(Ann, Flat.Of(horse.At).Along(horse.Yaw + 90, 2));
        Assert.True(Until(() => Prompt == "prompt/take-along", 5), $"no prompt: {Prompt}");
        Assert.Equal(Ann, _wild.Prompts[horse.Body].Reader);
        // Gone from the server she keeps nobody from it.
        _wild.Players.Remove(Ann);
        Until(() => false, 1);
        Assert.Equal(1, _herds.Counts(horse.Body, Ben));
    }

    /// <summary>A tenth is left of it while somebody tames it, and no more than that. The blows that a mod deals (Combat.Damage) tell no step: they were all taken for blows of one moment, so that none counted
    /// any more below half its health, and one of them beside a blow of the game's in the same step killed it.</summary>
    [Fact]
    public void BlowsBringItDownToATenthAndNotFurther()
    {
        var horse = Begins();
        Assert.Equal(700, _herds.MostOf(horse.Body, 700, 500, 1000));
        _game.Spares = 0.1;
        var health = 1000;
        for (var i = 0; i < 12; i++)
        {
            health -= _herds.MostOf(horse.Body, 100, health, 1000);
            Until(() => false, 10 * Dt);
        }
        Assert.Equal(100, health);
        // Two in one step, each of which tells its health from before the other.
        Assert.Equal(200, _herds.MostOf(horse.Body, 250, 300, 1000) + _herds.MostOf(horse.Body, 250, 300, 1000));
    }

    /// <summary>A lab, 24 December: the scorpion's blows did nothing. Kiln hands over the hits it deals as well as those it takes, and nobody's hit on a player doesn't count for a horse.</summary>
    [Fact]
    public void ABlowItDealsIsLeftAsItIs()
    {
        var horse = Begins();
        Assert.Equal(1, LiveWild.Share([horse.Body], Ann, new(horse.Body, EntityId.None), _herds.Counts));
        Assert.Equal(0, LiveWild.Share([horse.Body], horse.Body, new(new(4711), EntityId.None), _herds.Counts));
    }

    /// <summary>Ann's wolves tear at it: that does nothing to it, it feels nothing of it, and nobody has struck it. Her own blow right after does what it always did.</summary>
    [Fact]
    public void WhatHerSummonsDoToItIsNoBlowOfHers()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        var horse = Begins();
        var trust = horse.Bond.Trust;
        WildBlow[] theirs = [new(new(4711), Ann, Faction.PlayerAlly), new(new(4712), EntityId.None, Faction.PlayerAlly), new(Ann, Ann, Summoned: true)];
        foreach (var blow in theirs) Assert.Equal(0, LiveWild.Share([horse.Body], horse.Body, blow, _herds.Counts));
        Until(() => false, 1);
        Assert.Empty(_game.Hurts);
        Assert.True(horse.Plays);
        Assert.NotEqual(WildMood.Running, horse.Mind.Mood);
        Assert.Equal(trust, horse.Bond.Trust);
        Assert.Equal(1, LiveWild.Share([horse.Body], horse.Body, new(Ann, Ann), _herds.Counts));
        Assert.Equal([16u], _game.Hurts);
    }

    /// <summary>In the middle of its game somebody gets on it. Thrown off, the game goes on, and it runs from nobody; won, it is theirs.</summary>
    [Fact]
    public void SomebodyGetsOnInTheMiddleOfItAndIsThrownOffAndItGoesOn()
    {
        var horse = Begins();
        _wild.World.SeatBody = horse.Body;
        _game.Prompt = ("prompt/get-on", Ann);
        _game.OnAccept = who => _game.Host.GetsOn(who);
        Assert.True(Until(() => Prompt == "prompt/get-on", 1));
        _wild.Prompts[horse.Body].Accept(Ann);
        Assert.NotNull(horse.Ride);
        Assert.True(Until(() => horse.Ride is null, 60), "nobody ever falls off");
        Assert.Equal(WildRideEnd.Threw, Assert.Single(_game.Ends));
        Assert.True(horse.Plays);
        Assert.Contains("wild/threw", _wild.Lines);
        Until(() => false, 1);
        Assert.NotEqual(WildMood.Running, horse.Mind.Mood);
        Assert.Equal("prompt/get-on", Prompt);
    }

    [Fact]
    public void WhatItsGameSaysIsWonGoesIntoTheStable()
    {
        var horse = Begins();
        _game.Over = true;
        _game.Host.Won(new WildVisitor(Ann, Ann.Value, horse.At));
        Assert.True(Until(() => _wild.TakenIn.Count == 1, 5), "nobody gets it");
        Assert.Equal(horse.Deal.Gifts, _wild.TakenIn[0].Gifts);
        Assert.DoesNotContain(horse, _herds.Herds.SelectMany(herd => herd.Horses));
    }

    /// <summary>It thanks whoever has won it, and then goes with them: somebody else's blow doesn't begin its game again.</summary>
    [Fact]
    public void NobodyElseTakesItFromWhomItThanks()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        var horse = Begins();
        horse.Thanks = (Ann, Ann.Value, default, 0);
        Assert.Equal(0, _herds.Counts(horse.Body, Ben));
        Assert.Empty(_game.Hurts);
        horse.Thanks = null;
        Assert.NotEqual(0, _herds.Counts(horse.Body, Ben));
    }

    /// <summary>A game that is told nothing would wait for ever for the end of a ride that never began.</summary>
    [Fact]
    public void ItsGameHearsThatNobodyGotOnAndThatSomebodyElseHasIt()
    {
        var horse = Begins();
        var ann = new WildVisitor(Ann, Ann.Value, horse.At);
        _wild.World.NoRiding = "not now";
        Assert.False(_game.Host.GetsOn(ann));
        Assert.Null(horse.Ride);
        _wild.World.NoRiding = null;
        _game.Over = true;
        Assert.True(_game.Host.Won(ann));
        Assert.False(_game.Host.Won(new WildVisitor(Ben, Ben.Value, horse.At)));
    }

    /// <summary>Its game over, it is a horse like any other; one that takes no food has no prompt for it.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void AfterItsGameItLivesOnWithTheOthers(bool eats)
    {
        var horse = Begins();
        (_game.Over, _games.Food) = (true, eats);
        Assert.True(Until(() => !horse.Plays, 1));
        Assert.Equal(1, _game.Settled);
        Assert.Equal(eats, Until(() => Prompt == "prompt/feed", 15));
    }

    private void Hangs(double seconds)
    {
        _herds.Tick(new SaddleTick(++_step, seconds));
        _wild.Obey(SaddleTick.Moved(seconds));
    }

    /// <summary>A server that hangs for two seconds moves nobody meanwhile: in the very next step the blow they had just seen coming had struck.</summary>
    [Fact]
    public void AServerThatHangsIsOneLongStepOfItsGameAndNoMore()
    {
        Begins();
        Hangs(2);
        Assert.InRange(_game.Longest, Dt, WildNumbers.LongestStep);
    }

    /// <summary>Somebody may still be on their way down from the last throw as another hush begins: the shorter one ended the longer, and they fell to their death.</summary>
    [Fact]
    public void AShortHushDoesntEndALongerOne()
    {
        Begins();
        _game.Host.Hushes(Ann, 3);
        _game.Host.Hushes(Ann, 0.2);
        Until(() => false, 2);
        Assert.True(_wild.World.Falls?.Invoke(Ann, 50));
        Until(() => false, 1.2);
        Assert.False(_wild.World.Falls?.Invoke(Ann, 50) ?? false);
    }

    private static KnockDown Throws => Mounts.Find(WildCat.Key)!.Wild!.Hunts!.Knocks!;

    /// <summary>Kiln applies the hits together, so each one sees the health from before either hit.</summary>
    [Theory]
    [InlineData(25, 15), InlineData(40, 30), InlineData(100, 40)]
    public void TwoBlowsInOneStepLeaveThemAlive(int health, int harm)
    {
        Begins();
        _game.Host.Harms(Ann, 0.2, 0.1);
        _game.Host.Harms(Ann, 0.2, 0.1);
        _game.Host.Harms(Ben, 0.2, 0.1);
        double Taken(EntityId who) => _wild.Harmed.Where(hit => hit.Player == who).Sum(hit => (int)HunterLeap.Harm(health, 100, hit.Share, hit.Leaves));
        Assert.Equal(harm, Taken(Ann));
        Assert.Equal(Math.Min(health - 10, 20), Taken(Ben));
        Until(() => false, Dt);
        _game.Host.Harms(Ann, 0.2, 0.1);
        Assert.Equal(0.1, _wild.Harmed[^1].Leaves);
    }

    private bool Knocked(double ago = 0.1) => _game.Host.Knocks(_wild.Players[Ann], Throws, _wild.Players[Ann].At, 0, ago) == Probe.Yes;

    /// <summary>The ground behind them is still loading as the blow comes: they fall a moment later, and not at all only if nobody can say it in time.</summary>
    [Fact]
    public void WhereTheGroundStillLoadsTheyFallAMomentLater()
    {
        Begins();
        var loads = true;
        _wild.Unloaded = _ => loads;
        Assert.False(Knocked());
        Until(() => false, 0.1);
        Assert.Empty(_wild.OnFoot);
        loads = false;
        Until(() => false, 0.1);
        Assert.Single(_wild.OnFoot);
        Assert.Single(_wild.World.WalkHolds);
    }

    /// <summary>Something goes wrong while they lie there: that is said once, they are free, and the herds go on. It came again in every step, and after five of those in a minute Kiln switches the whole mod off.</summary>
    [Fact]
    public void WhatGoesWrongWithSomebodyWhoLiesThereIsOverAtOnceForThem()
    {
        var horse = Begins();
        Assert.True(Knocked());
        _wild.PoseTrips = static () => throw new InvalidOperationException("the game can't show it");
        Until(() => false, 6);
        Assert.Single(_wild.World.Warnings);
        NothingIsHeld();
        Assert.All(_wild.OnFoot, pose => Assert.True(pose.Over));
        Assert.True(horse.Plays);
    }

    private static MealLife Meal => new(MountPart.File("somebody", _ => """{"key": "somebody", "meal": {"clip": "feed", "stands": [0, 1.6], "gives": 1.4, "lasts": 4.5, "reaches": 3}}""")["meal"]);

    /// <summary>Somebody feeds it in the middle of its game: the herd carries that on step by step, and both clips count the same time.</summary>
    [Fact]
    public void SomebodyFeedsItInTheMiddleOfItsGame()
    {
        var horse = Begins();
        var meal = _game.Host.Feeds(_wild.Players[Ann], Meal)!;
        Assert.Equal((Fed.Ready, Ann.Value), (meal.Is, meal.From));
        // Asked twice it is still the one meal.
        Assert.Same(meal, _game.Host.Feeds(_wild.Players[Ann], Meal));
        meal.Starts(horse.At, horse.Yaw);
        Assert.Equal(1.6, Flat.Of(_wild.Players[Ann].At).To(Flat.Of(horse.At)), 3);
        Until(() => false, 0.5);
        Assert.InRange(meal.Since, 0.5 - Dt, 0.5 + 2 * Dt);
        Assert.True(Until(() => meal.Gave, 2));
        // It has it, and its game ends with that: they still stand up as they would.
        _game.Over = true;
        Until(() => false, 1);
        Assert.Equal(Fed.Given, meal.Is);
        Assert.True(Until(() => meal.Is == Fed.Over, 4));
        Assert.Equal((99, 0), (_wild.Food, _wild.GivenBack));
        NothingIsHeld();
    }

    private void NothingIsHeld()
    {
        Assert.All(_wild.Hands, hand => Assert.True(hand.Disposed));
        Assert.All(_wild.World.WalkHolds, hold => Assert.True(hold.Disposed));
        Assert.All(_wild.World.DodgeHolds, hold => Assert.True(hold.Disposed));
    }

    /// <summary>Its game ends, its body goes, the world does or another character takes their slot before it has bitten: they have their food back.</summary>
    [Theory]
    [InlineData("game"), InlineData("world"), InlineData("gone"), InlineData("another")]
    public void WhatEndsBeforeItHasBittenGivesTheFoodBack(string what)
    {
        var horse = Begins();
        var meal = _game.Host.Feeds(_wild.Players[Ann], Meal)!;
        meal.Starts(horse.At, horse.Yaw);
        Until(() => false, 0.3);
        Assert.Equal(Fed.Runs, meal.Is);
        if (what == "game") _game.Over = true;
        else if (what == "world") _herds.Reset();
        else if (what == "another") _wild.Players[Ann] = _wild.Players[Ann] with { Id = Ann.Value + 1 };
        else _wild.Players.Remove(Ann);
        Until(() => false, 0.2);
        Assert.Equal((Fed.Over, false, 1), (meal.Is, meal.Gave, _wild.GivenBack));
        NothingIsHeld();
    }

    /// <summary>Another character taking the same slot does not reuse the departed character's pending meal: it ends and returns their food, and starts a new one.</summary>
    [Fact]
    public void AnotherCharacterInTheSameSlotStartsANewMeal()
    {
        _ = Begins();
        var first = _game.Host.Feeds(_wild.Players[Ann], Meal)!;
        var other = _wild.Players[Ann] with { Id = Ann.Value + 1 };
        _wild.Players[Ann] = other;
        var second = _game.Host.Feeds(other, Meal)!;
        Assert.NotSame(first, second);
        Assert.Equal((Fed.Over, 1, Fed.Ready, other.Id), (first.Is, _wild.GivenBack, second.Is, second.From));
    }

    /// <summary>To make a body is the dearest thing the herds do: where several come into the world at once, a step has one at the most. One whose ground never comes holds up none of the others.</summary>
    [Fact]
    public void SeveralHerdsAtOnceComeOneBodyAtATimeAndNoneWaitsForAnother()
    {
        // About the corner of four squares, so that whoever stands there is near all four.
        var corner = new Flat(5 * WildNumbers.Square, 5 * WildNumbers.Square);
        for (var i = 0; i < 4; i++)
        {
            var home = corner.Along(45 + 90 * i, 100);
            _wild.Notes.Found(new((int)Math.Floor(home.X / WildNumbers.Square), (int)Math.Floor(home.Z / WildNumbers.Square)), new(home.X, 0, home.Z), 1, 1);
        }
        Put(Ann, corner);
        var (lost, most, had) = ((LiveHerd?)null, 0, 0);
        _wild.Loads = at => lost is null || Flat.Of(lost.Home).To(at) < 40;
        Until(() =>
        {
            lost ??= _herds.All.FirstOrDefault();
            (most, had) = (Math.Max(most, _wild.Bodies.Count - had), _wild.Bodies.Count);
            return false;
        }, 5);
        Assert.Equal(4, _herds.All.Count);
        Assert.Equal(1, most);
        foreach (var herd in _herds.All) Assert.All(herd.Horses, horse => Assert.Equal(herd == lost, horse.Body.IsNone));
    }
}
