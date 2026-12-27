// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The wild fox's thief game in the middle of the herds (src/Wild/Thief), played from its first look to the stable by somebody who sprints while it runs and sneaks while it hides.</summary>
public sealed class ThiefHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private const string Red = "fox-red", Arctic = "fox-arctic";
    private static readonly EntityId Ann = new(16), Ben = new(17);

    private readonly IDisposable _lives = Mounts.With("fox", Mounts.Files()["fox"]!);
    private readonly FakeWild _wild = new();
    private readonly HerdPlan _plan = (from x in Enumerable.Range(2, 3) from z in Enumerable.Range(2, 3) select HerdPlan.Of(5, new(x, z, "fox"))).MinBy(plan => plan.Luck)!;
    private readonly Flat _home;
    private readonly WildHerds _herds;
    private ulong _step;
    private double _looks;
    private Flat _stood;

    public ThiefHerdTests()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++)
            {
                _wild.Notes.Nothing(new(x, z), 1);
                _wild.Notes.Nothing(new(x, z, "fox"), 1);
            }
        _home = _plan.Spots().First();
        _wild.Notes.Found(_plan.Square, new(_home.X, 0, _home.Z), 1, 1);
        _herds = new WildHerds(_wild, _wild.World, null!);
        _wild.World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _wild.World.Characters[Ben] = new CharacterKey(6, Guid.NewGuid());
    }

    public void Dispose() => _lives.Dispose();

    private ThiefLife Life => _plan.Life.Steals!;
    private HerdHorse Fox => _herds.Herds.Single().Horses[0];
    private ThiefMind Mind => (ThiefMind)Fox.Play!;
    private Theft Does => Mind.Does;
    private Flat It => Flat.Of(_wild.World.Places[Fox.Body]);
    private Flat She => Flat.Of(_wild.Players[Ann].At);
    private string? Prompt => _wild.Prompts.TryGetValue(Fox.Body, out var prompt) ? prompt.Key : null;

    private void Put(Flat at, bool sneaks = false, bool armed = false, bool away = false, EntityId? who = null)
    {
        var (sin, cos) = Math.SinCos(_looks * Math.PI / 180);
        var one = who ?? Ann;
        _wild.Players[one] = new WildVisitor(one, one.Value, new(at.X, 0, at.Z), Sneaks: sneaks, Armed: armed, Looks: new((float)sin, 0, (float)cos), Away: away);
        _wild.World.Places[one] = new(at.X, 0, at.Z);
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var t = 0.0; t < most && !done(); t += Dt)
        {
            each?.Invoke();
            (_wild.World.Asked, _wild.Looked) = (false, 0);
            _herds.Tick(new SaddleTick(++_step, Dt));
            _wild.Obey(Dt);
            _wild.World.StepMoves();
            _wild.World.SeatAll();
        }
        return done();
    }

    /// <summary>So many metres a second towards it, up to so near.</summary>
    private Action Nears(double speed, double to) => () =>
    {
        _looks = She.Toward(It);
        var far = She.To(It);
        Put(far > to ? She.Along(She.Toward(It), Math.Min(speed * Dt, far - to)) : She, sneaks: speed <= Sneaks);
    };

    private const double Sneaks = 2, Jogs = 5, Runs = 8;

    private void Meets()
    {
        Put(_home.Along(0, 90));
        Assert.True(Until(() => _herds.Herds.Count == 1 && _wild.Bodies.Count == 1 && (Fox.Play as ThiefMind)?.Den is { Done: true }, 20), "no fox, or no den");
        _stood = It;
        // It is behind her.
        _looks = It.Toward(_home.Along(0, 90));
        Put(It.Along(_looks, 14));
    }

    /// <summary>The land has room for so many hiding places and no more; the way to them all over it is as it always is.</summary>
    private void HasRoomFor(int places)
    {
        _wild.World.GroundAt = above => _wild.Things.Count >= places ? (Probe.No, default) : (Probe.Yes, above with { Y = 0 });
        Meets();
        _wild.World.GroundAt = static above => (Probe.Yes, above with { Y = 0 });
        Assert.Equal(places, Mind.Den!.Places.Count);
    }

    /// <summary>Whoever came all that way has a game, if a shorter one: it hides once in each place it has, and comes out by itself the last time.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void WhereTheLandHasRoomForFewerItPlaysAShorterGame(int places)
    {
        HasRoomFor(places);
        Assert.True(Until(() => Mind.Carries, 60), $"it doesn't steal: {Does}, {It.To(She):0.0} m off");
        for (var i = 1; i <= places; i++)
        {
            Follows();
            // The bar fills up in as many parts as there are.
            Assert.Equal((i - 1 + 0.25) / (places + 0.25), Mind.Trust(Ann.Value)!.Value, 6);
            if (i < places) Tugs();
            else
            {
                Assert.True(Until(() => Does == Theft.Found, 20, () =>
                {
                    Nears(Sneaks, 2)();
                    Assert.NotEqual("prompt/tug-tail", Prompt);
                }), $"it stays in there: {Does}, {It.To(She):0.0} m off");
            }
            Assert.Equal(i, Mind.Finds);
        }
        Assert.True(Until(() => Does == Theft.Sits, 40), $"it doesn't bring it back: {Does}, {It.To(She):0.0} m off");
        Assert.Equal(1, Mind.Trust(Ann.Value));
    }

    /// <summary>With a single place it can only go back into the same leaves, and it does.</summary>
    [Fact]
    public void DrivenOutOfItsOnlyPlaceItGoesBackIntoIt()
    {
        HasRoomFor(1);
        Assert.True(Until(() => Mind.Carries, 60));
        for (var i = 0; i < 2; i++)
        {
            Follows();
            Assert.True(Until(() => Does == Theft.Whirls, 10, Nears(Runs, 1)), $"it stays: {Does}");
        }
        Follows();
        Assert.Equal(0, Mind.Finds);
        Assert.True(Mind.Carries);
    }

    private void IsRobbed()
    {
        Meets();
        Assert.True(Until(() => Mind.Carries, 60), $"it doesn't steal: {Does}, {It.To(She):0.0} m off");
    }

    /// <summary>Something stands between her and it as she looks its way: she doesn't see it, and a step in which the game can't say so changes nothing. It stopped for seconds at each of those.</summary>
    [Fact]
    public void AStepWithoutAnAnswerIsNoLook()
    {
        Meets();
        // So near that it minds being looked at.
        Put(It.Along(_looks, 10));
        _looks = She.Toward(It);
        Put(She);
        var asked = 0;
        _wild.World.Sight = (from, _) => Flat.Of(from).To(She) > 0.1 ? Probe.Yes : ++asked % 2 == 0 ? Probe.Later : Probe.No;
        Assert.True(Until(() => Does == Theft.Comes, 30), $"it doesn't come: {Does}");
        // Before the first stop it makes by itself.
        Until(() => Does != Theft.Comes, Life.Goes.Least - 0.1);
        Assert.True(asked > 4, $"asked {asked} times");
        Assert.Equal(Theft.Comes, Does);
    }

    /// <summary>She runs after it until it lies in its leaves.</summary>
    private void Follows() => Assert.True(Until(() => Does == Theft.Hides, 90, Nears(Runs, 9)), $"it doesn't hide: {Does}, {It.To(She):0.0} m off");

    private void Tugs()
    {
        Assert.True(Until(() => Prompt == "prompt/tug-tail", 20, Nears(Sneaks, 2)), $"no tail to pull at: {Does}, {It.To(She):0.0} m off");
        _wild.Prompts[Fox.Body].Accept(Ann);
        Assert.Equal(Theft.Found, Does);
    }

    private void IsBroughtTheBoot()
    {
        FindsItThreeTimes();
        Assert.True(Until(() => Does == Theft.Sits, 40), $"it doesn't bring it back: {Does}, {It.To(She):0.0} m off");
    }

    private void FindsItThreeTimes()
    {
        IsRobbed();
        for (var i = 1; i <= 3; i++)
        {
            Follows();
            if (i < 3) Tugs();
            else Assert.True(Until(() => Does == Theft.Found, 20, Nears(Sneaks, 2)), $"it stays in there: {Does}, {It.To(She):0.0} m off");
            Assert.Equal(i, Mind.Finds);
        }
    }

    /// <summary>A walk doesn't set off for the last bit of a way. The fox lays the boot down from there, and doesn't stand with it in its mouth.</summary>
    [Theory]
    [InlineData(-0.6)]
    [InlineData(0.6)]
    [InlineData(0.69)]
    public void WhoeverStandsAlmostWhereItWouldSitGetsTheBootAtOnce(double off)
    {
        FindsItThreeTimes();
        Assert.True(Until(() => Does == Theft.Brings, 10));
        Put(It.Along(It.Toward(She), Life.Brings + off));
        Assert.True(Until(() => Does == Theft.LaysDown, 5), $"it stands there: {Does}, {It.To(She):0.00} m off");
    }

    /// <summary>A lab, 24 December: it stood behind somebody for 49 s and didn't steal. It wanted them straighter before it than one that stands turns for.</summary>
    [Theory]
    [InlineData(15)]
    [InlineData(-20)]
    [InlineData(24)]
    public void WhoeverStandsALittleToItsSideIsStolenFromToo(double aside)
    {
        Meets();
        Assert.True(Until(() => Does == Theft.Comes && It.To(She) < 9, 30), $"it doesn't come: {Does}, {It.To(She):0.0} m off");
        // It is where it wants to be, behind them, only not straight.
        _looks = Fox.Yaw + aside;
        Put(It.Along(_looks, Life.Stands));
        Assert.True(Until(() => Does == Theft.Snatches, 12), $"it stands there: {Does}, {It.To(She):0.00} m off");
    }

    /// <summary>The same lab: it wanted one spot behind them, came by a little beside it, and walked round it for 25 s.</summary>
    [Theory]
    [InlineData(20)]
    [InlineData(-35)]
    [InlineData(45)]
    public void ItStealsFromAnyPlaceBehindThem(double off)
    {
        Meets();
        Assert.True(Until(() => Does == Theft.Comes && It.To(She) < 6, 40), $"it doesn't come: {Does}, {It.To(She):0.0} m off");
        // Their back isn't quite towards it any more.
        _looks = It.Toward(She) + off;
        Put(She);
        Assert.True(Until(() => Does == Theft.Snatches, 12), $"it goes round them: {Does}, {It.To(She):0.00} m off");
        Assert.InRange(It.To(She), Life.Stands - 1, Life.Stands + 1);
    }

    /// <summary>Kiln (33.31) hangs a model into a mouth only by a name of letters, digits, dots, dashes and underscores, or by an item of the game: with a slash in it there was no boot, and no game.</summary>
    [Fact]
    public void WhatHangsInAMouthHasANameKilnTakes()
    {
        var held = Mounts.All.Select(mount => mount.Wild?.Plays?.Held?.Model).OfType<string>().ToArray();
        Assert.NotEmpty(held);
        Assert.All(held, model => Assert.Matches("^(item:)?[A-Za-z0-9_.-]{1,128}$", model));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(-22)]
    public void WhoeverStandsALittleToItsSideGetsTheBoot(double aside)
    {
        FindsItThreeTimes();
        Assert.True(Until(() => Does == Theft.Brings, 10));
        Put(It.Along(Fox.Yaw + aside, Life.Brings));
        Assert.True(Until(() => Does == Theft.LaysDown, 5), $"it stands there: {Does}, {It.To(She):0.00} m off");
    }

    /// <summary>The whole game: she keeps what is hers, it shows her the way, and in the end it is hers.</summary>
    [Fact]
    public void FromTheFirstLookToTheStable()
    {
        IsBroughtTheBoot();
        Assert.Equal(5, Mind.Den!.Places.Count);
        Assert.Equal("wild/steals", _wild.Lines.First());
        Assert.False(Mind.Carries);
        Assert.Empty(_wild.Carried);
        var boot = Assert.Single(_wild.Things, thing => thing.Name == Life.Boot);
        // At her feet, between the two.
        Assert.InRange(Flat.Of(boot.At).To(She), 0.3, 2);
        Assert.InRange(It.To(She), 3, 5);
        Assert.Equal((100, 0), (_wild.Food, _wild.Harmed.Count));

        Assert.True(Until(() => Prompt == "prompt/take-back", 5));
        _wild.Prompts[Fox.Body].Accept(Ann);
        Assert.DoesNotContain(_wild.Things, thing => thing.Name == Life.Boot);
        Assert.True(Until(() => Prompt == "prompt/get-on", 5));
        var body = Fox.Body;
        _wild.Prompts[body].Accept(Ann);
        Assert.True(Until(() => _wild.TakenIn.Count == 1, 5), "nobody gets it");
        Assert.Equal(body, _wild.TakenIn[0].Body);
        // Nothing of its den goes before somebody's eyes, and all of it once they have left.
        Assert.NotEmpty(_wild.Things);
        Put(_home.Along(0, 400));
        Assert.True(Until(() => _wild.Things.Count == 0, 10), $"{_wild.Things.Count} still stand there");
        Assert.Empty(_wild.Carried);
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>Each time less of it is to be seen, and the last time it comes out by itself, without the pull at its tail.</summary>
    [Fact]
    public void ItHidesDeeperEachTime()
    {
        var shown = new List<string>();
        void Notes()
        {
            if (_herds.Herds.Count != 1 || Fox.Play is not ThiefMind { Does: Theft.Hides or Theft.Hushes or Theft.Found } || !_wild.Shows.TryGetValue(Fox.Body, out var step)) return;
            var name = Named(step.Shows);
            // The step in which it is in ends its leap.
            if (name != Life.DivesIn.Name && shown.LastOrDefault() != name) shown.Add(name);
        }
        IsRobbed();
        for (var i = 1; i <= 3; i++)
        {
            Assert.True(Until(() => Does == Theft.Hides, 90, Nears(Runs, 9)));
            Assert.True(Until(() => Does == Theft.Found, 30, () =>
            {
                Nears(Sneaks, 2)();
                Notes();
                if (Prompt == "prompt/tug-tail") _wild.Prompts[Fox.Body].Accept(Ann);
            }), $"{i}: {Does}");
            Until(() => false, 0.2, Notes);
        }
        Assert.Equal(["hide", "hush", "found", "hide_half", "hush_half", "found", "hide_deep", "hush_deep", "found_self"], shown);
    }

    private string Named(uint id) =>
        Life.Hidden.SelectMany(pair => (WildAct[])[pair.Hides, pair.Hushes]).Append(Life.Found).Append(Life.FoundItself).Append(Life.DivesIn).FirstOrDefault(act => act.Id == id)?.Name ?? $"{id:x8}";

    /// <summary>Rising ground ends its leap before it is over. It still lies in the middle of its leaves: beside it they wouldn't hide it.</summary>
    [Theory]
    [InlineData(0.7, 0.3, 1.3)]
    [InlineData(1.42, 1.4, 2.9)]
    public void ALeapThatEndsShortStillTakesItIntoTheMiddleOfItsLeaves(double rises, double least, double most)
    {
        _wild.Rises = rises;
        IsRobbed();
        Assert.True(Until(() => Does == Theft.DivesIn, 90, Nears(Runs, 9)), $"it doesn't leap: {Does}");
        Assert.InRange(Off(), least, most);
        Follows();
        Assert.InRange(Off(), 0, 0.15);

        double Off() => Mind.Den!.Places.Min(place => It.To(Flat.Of(place.At)));
    }

    /// <summary>The game refuses a take-off once in a while, in a server that hung for one. It leaps again, and only where it can't three times on end there is no such game: the first one had cost the square its fox for as
    /// long as the server ran.</summary>
    [Theory]
    [InlineData(1), InlineData(2), InlineData(3)]
    public void ATakeOffTheGameRefusesOnceIsTriedAgain(int times)
    {
        IsRobbed();
        for (var i = 0; i < times; i++)
        {
            Assert.True(Until(() => Does == Theft.Goes, 90, Nears(Runs, 9)), $"{i}: {Does}");
            _wild.Refuses = true;
            Assert.True(Until(() => Does == Theft.Leaps, 90, Nears(Runs, 9)), $"{i}: {Does}");
            Assert.True(Until(() => _herds.Herds.Count == 0 || _herds.Herds.Single().Horses.Count == 0 || Does != Theft.Leaps, 3), "it stands there for good");
            _wild.Refuses = false;
        }
        if (times < 3)
        {
            Follows();
            Assert.True(Mind.Carries);
            Assert.Null(Mind.Refused);
            // They count one after the other: one that worked and all is forgotten.
            Tugs();
            _wild.Refuses = true;
            Assert.True(Until(() => Does == Theft.Leaps, 90, Nears(Runs, 9)));
            Assert.True(Until(() => Does != Theft.Leaps, 3));
            Assert.Equal(Theft.Goes, Does);
        }
        else
        {
            Assert.Empty(_wild.Bodies);
            Assert.Contains(_wild.World.Warnings, line => line.Contains("doesn't let one take off", StringComparison.Ordinal));
        }
    }

    /// <summary>Where nothing can hang in its mouth it steals all the same, and says so once: it did in every step.</summary>
    [Fact]
    public void WithoutTheLookInItsMouthItSaysOnceThatItSteals()
    {
        _wild.HasLooks = false;
        Meets();
        Assert.True(Until(() => _wild.Lines.Contains("wild/steals"), 60), $"it doesn't steal: {Does}");
        Until(() => false, 3, Nears(Runs, 9));
        Assert.Single(_wild.Lines, line => line == "wild/steals");
    }

    /// <summary>A body that can't be taken away leaves nothing of its game behind: its leaves and the boot had stood there for good.</summary>
    [Fact]
    public void WhatGoesWrongWithItsBodyLeavesNothingOfItsGame()
    {
        IsRobbed();
        Assert.NotEmpty(_wild.Things);
        _wild.RemoveTrips = static () => throw new InvalidOperationException("the game can't take it away");
        Put(_home.Along(0, 600));
        Assert.True(Until(() => _wild.Things.Count == 0 && _wild.Carried.Count == 0, 20), $"{_wild.Things.Count} things and {_wild.Carried.Count} looks are left");
    }

    /// <summary>While it runs nobody can run too loud; who runs at its leaves drives it out of them, and that doesn't count.</summary>
    [Fact]
    public void WhoRunsAtItsLeavesDrivesItIntoOthers()
    {
        IsRobbed();
        Follows();
        var there = It;
        Assert.True(Until(() => Does == Theft.Whirls, 10, Nears(Runs, 1)), $"it stays: {Does}");
        Assert.Equal(0, Mind.Finds);
        Assert.Contains("wild/thief-heard", _wild.Lines);
        Follows();
        Assert.True(It.To(there) > 10, "it hides in the same place again");
        Assert.True(Mind.Carries);
    }

    /// <summary>Whoever holds the sneak key lets go of it as they stop at its tail: they stand there then, and the tail is still to be pulled at. Whoever jogs on from there is heard.</summary>
    [Fact]
    public void WhoStandsUpBesideItsTailHasNotJogged()
    {
        IsRobbed();
        Follows();
        Put(It.Along(90, 22), sneaks: true);
        Until(() => false, 1);
        Assert.True(Until(() => Prompt == "prompt/tug-tail", 20, Nears(Sneaks, 2)), $"no tail to pull at: {Does}, {It.To(She):0.0} m off");
        Assert.False(Until(() => Prompt != "prompt/tug-tail", 1.5, () => Put(She)), $"she only stood up: {Does}");
        Until(() => false, 0.2, Nears(Sneaks, 1));
        var away = It.Toward(She);
        Assert.True(Until(() => Does == Theft.Whirls, 0.5, () => Put(She.Along(away, Jogs * Dt))), $"she jogged beside it, and it stays: {Does}");
        Assert.Equal(0, Mind.Finds);
    }

    /// <summary>The ordinary way to move is no fright a few steps off, and it is one right at its leaves: from where it goes still they have to sneak.</summary>
    [Fact]
    public void WhoJogsUpToItsLeavesIsHeardFirstAndOnlyDrivesItOutRightBesideThem()
    {
        IsRobbed();
        Follows();
        Put(It.Along(90, 22), sneaks: true);
        Until(() => false, 1);
        // It has gone still by then, and that is their warning.
        Assert.False(Until(() => Does == Theft.Whirls, 6, Nears(Jogs, (Life.StartlesJogging + Life.Hears) / 2)), "a jog drives it out from as far off as a sprint");
        Assert.Equal(Theft.Hushes, Does);
        Assert.True(Until(() => Does == Theft.Whirls, 2, Nears(Jogs, 1)), $"it stays: {Does}");
        Assert.Contains("wild/thief-heard", _wild.Lines);
        // And with the last steps sneaked it is found.
        Follows();
        Put(It.Along(90, 22), sneaks: true);
        Until(() => false, 1);
        Until(() => false, 6, Nears(Jogs, (Life.StartlesJogging + Life.Hears) / 2));
        Tugs();
    }

    [Fact]
    public void WhoHitsItHasNoFoxTodayAndTheBootIsGone()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        IsRobbed();
        Until(() => false, 3, Nears(Runs, 9));
        _herds.Counts(Fox.Body, Ann);
        Until(() => false, 0.2);
        Assert.Equal(Theft.Flees, Does);
        Assert.Empty(_wild.Carried);
        Assert.Equal("wild/gone", _wild.Lines.Last());
        Put(_home.Along(0, 300));
        Assert.True(Until(() => _wild.Bodies.Count == 0 && _wild.Things.Count == 0, 60), "it is still there");
        Put(_home.Along(0, 90));
        Until(() => false, 20);
        Assert.Empty(_wild.Bodies);
    }

    /// <summary>It has Ann's boot. Ben may help her look for it, and is told so. His blow doesn't drive it off, he hears himself when he was too loud, and it brings the boot back to her.</summary>
    [Fact]
    public void SomebodyElseCanHelpAndNeverTakesIt()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        IsRobbed();
        Assert.Equal(Ann.Value, Mind.Keeps);
        Put(It.Along(90, 3), who: Ben);
        Until(() => false, 0.5);
        Assert.Equal([(Ben, StableReply.No("wild/taken").On(Fox.Mount))], _wild.Told.Where(t => t.Line.Key == "wild/taken"));
        Assert.Equal("fox:wild/taken", Fox.Mount.Words["wild/taken"]);
        Assert.Equal(0, _herds.Counts(Fox.Body, Ben));
        Put(_home.Along(0, 150), who: Ben);
        Follows();
        Assert.True(Mind.Carries);
        // He runs up to its leaves, and she doesn't.
        _wild.Told.Clear();
        var from = It.Along(90, 20);
        Assert.True(Until(() => Does == Theft.Whirls, 10, () => Put(from = from.Along(from.Toward(It), from.To(It) > 1 ? Runs * Dt : 0), who: Ben)), $"it stays: {Does}");
        Assert.Contains((Ben, "wild/thief-heard"), _wild.Told.Select(t => (t.Player, t.Line.Key)));
        Assert.DoesNotContain((Ann, "wild/thief-heard"), _wild.Told.Select(t => (t.Player, t.Line.Key)));
        Put(_home.Along(0, 150), who: Ben);
        Follows();
        // He finds it: that counts for her. Whoever is suddenly there counts as running, so he stands a second out of its hearing first.
        Put(from = It.Along(90, 14), sneaks: true, who: Ben);
        Until(() => false, 1);
        Assert.True(Until(() => Prompt == "prompt/tug-tail" && _wild.Prompts[Fox.Body].Reader == Ben, 20, () => Put(from = from.Along(from.Toward(It), from.To(It) > 1.5 ? 1.2 * Dt : 0), sneaks: true, who: Ben)), $"no tail for him: {Does}");
        _wild.Prompts[Fox.Body].Accept(Ben);
        Assert.Equal((Theft.Found, 1, Ann.Value), (Does, Mind.Finds, Mind.Mark));
    }

    /// <summary>It has brought Ann her boot, and her stable has no room for it. There is nothing left to look for, so Ben hears that it trusts somebody else: when he comes near, and when he hits it.</summary>
    [Fact]
    public void OnceItBringsTheBootBackNobodyIsToldToLookForIt()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        FindsItThreeTimes();
        Assert.Equal("wild/taken", Mind.TakenLine);
        Assert.True(Until(() => Does == Theft.Brings, 10));
        Assert.Equal("wild/trusts-another", Mind.TakenLine);
        Assert.True(Until(() => Does == Theft.Sits, 40), $"it doesn't bring it back: {Does}, {It.To(She):0.0} m off");
        _wild.Room = StableReply.No("stable/full", 8);
        Assert.True(Until(() => Prompt == "prompt/take-back", 5));
        _wild.Prompts[Fox.Body].Accept(Ann);
        Assert.Equal("stable/full", _wild.Told.Last(t => t.Player == Ann).Line.Key);
        _wild.Told.Clear();
        var line = StableReply.No("wild/trusts-another").On(Fox.Mount);
        Put(It.Along(90, 3), who: Ben);
        Until(() => false, 0.5);
        Assert.Equal([(Ben, line)], _wild.Told);
        Until(() => false, 6);
        Assert.Equal(0, _herds.Counts(Fox.Body, Ben));
        Until(() => false, 0.5);
        Assert.Equal([(Ben, line), (Ben, line)], _wild.Told);
        // In words that fit any animal: it needs none of its own.
        Assert.Equal("wild/trusts-another", Fox.Mount.Words["wild/trusts-another"]);
    }

    /// <summary>Whoever it stole from dies, leaves the server or goes away for good: it is nobody's then, goes home, and steals from Ben.</summary>
    [Theory]
    [InlineData("dies", 5), InlineData("leaves", 5), InlineData("goes", 130)]
    public void WhomItStoleFromDoesntKeepItForEver(string how, double within)
    {
        IsRobbed();
        Follows();
        if (how == "goes") Put(_home.Along(0, 150));
        else if (how == "dies") _wild.Players[Ann] = _wild.Players[Ann] with { Up = false };
        else _wild.Players.Remove(Ann);
        Put(It.Along(90, 40), who: Ben);
        Assert.True(Until(() => Mind.Keeps == 0, within), $"it is still hers: {Does}");
        Assert.True(Until(() => Does == Theft.Rests || Does == Theft.Watches, 60), $"it doesn't go home: {Does}");
        _looks = It.Toward(_home.Along(0, 90));
        Put(It.Along(_looks, 14), who: Ben);
        Assert.True(Until(() => Mind.Keeps == Ben.Value, 60), $"it doesn't steal from him: {Does}");
    }

    /// <summary>Nobody follows: it waits, comes back a bit, and after two minutes it lets go of the boot and trots home. Then it can steal again.</summary>
    [Fact]
    public void WithoutAnybodyBehindItItGoesHome()
    {
        IsRobbed();
        Put(It.Along(It.Toward(_home) + 180, 62));
        var did = new HashSet<Theft>();
        Assert.True(Until(() => Does == Theft.Rests, 260, () => did.Add(Does)), $"{Does}");
        Assert.Superset(new HashSet<Theft> { Theft.LooksBack, Theft.ComesBack, Theft.GivesUp, Theft.GoesHome }, did);
        // Home is where it stood as somebody came.
        Assert.InRange(It.To(_stood), 0, 3);
        Assert.Empty(_wild.Carried);
        Assert.Equal(0u, Mind.Mark);
    }

    /// <summary>As long as she looks at it, it wants nothing; a drawn weapon keeps it off for good.</summary>
    [Fact]
    public void ItComesFromBehindAndNotToAWeapon()
    {
        Meets();
        Put(She, armed: true);
        Assert.False(Until(() => Mind.Carries, 40), "it steals from somebody with a weapon in their hand");
        Put(She);
        var seen = 0.0;
        Assert.True(Until(() => Mind.Carries, 60, () =>
        {
            if (Does == Theft.Comes && _t0++ == 0) seen = It.To(She);
        }));
        // It stood behind her as it took it.
        Assert.True(Math.Abs(Handling.Off(She.Toward(It), _looks + 180)) < 60, $"{Handling.Off(She.Toward(It), _looks + 180):0} degrees from straight behind her");
    }

    private int _t0;

    /// <summary>Nothing stays when the world does.</summary>
    [Fact]
    public void NothingOfItIsLeftWhenTheWorldEnds()
    {
        IsRobbed();
        Assert.NotEmpty(_wild.Things);
        _herds.Reset();
        Assert.Empty(_wild.Things);
        Assert.Empty(_wild.Carried);
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>No ground at all for its hiding places: no game there, and no fox standing about that does nothing.</summary>
    [Fact]
    public void WithoutPlacesToHideInThereIsNoFox()
    {
        _wild.World.Water = at => Flat.Of(at).To(_home) > 8;
        Put(_home.Along(0, 90));
        Until(() => false, 30);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_wild.Things);
    }

    /// <summary>The red one lives in the basin and the white one in the snow, each in its own kind of thicket.</summary>
    [Fact]
    public void EachCoatLivesWhereItBelongs()
    {
        var life = _plan.Life;
        string[] both = [Red, Arctic];
        Assert.Equal([Red], life.CoatsIn(Biome.Wetland, both));
        Assert.Equal([Arctic], life.CoatsIn(Biome.ColdHeights, both));
        Assert.Equal(both, life.CoatsIn(null, both));
        Assert.Equal(("leaves", "kiln-warhorse.fox-thicket"), (Life.ThicketOf(Red).Kind, Life.ThicketOf(Red).Thing));
        Assert.Equal(("snow", "kiln-warhorse.fox-drift"), (Life.ThicketOf(Arctic).Kind, Life.ThicketOf(Arctic).Thing));
        var things = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "content", "fox-den.json"));
        Assert.All((string[])["kiln-warhorse.fox-thicket", "kiln-warhorse.fox-drift", Life.Boot], thing => Assert.Contains($"\"{thing}\"", things));
        Assert.All(both, coat => Assert.True(Mounts.Find("fox")!.Voice.Thickets.ContainsKey(Life.ThicketOf(coat).Kind)));
    }
}
