// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the test has stepped until it was
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The turtle in the herds, from where it lies to the stable: the plants, what comes for it, the getting on (src/Wild/Island), and what is left of it when that was won or lost.</summary>
public sealed class IslandHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    /// <summary>The land is at height 0. A lake about the middle of the world, so many metres to its shore: shallow along it, then as deep as the turtle lies in, then deep.</summary>
    private const double Surface = -0.1, Shore = 60, Shallows = 3, Lies = 12, Shallow = -0.4, Bed = -1.05, Deep = -4.1;
    private static readonly EntityId Ann = new(16);

    private readonly IDisposable _lives = WildTurtle.Lives();
    private readonly FakeWild _wild;
    private readonly WildHerds _herds;
    private HerdHorse? _turtle;
    private ulong _step;

    private static double Height(Flat at) => at.To(new(0, 0)) is var far && far >= Shore ? 0 : far >= Shore - Shallows ? Shallow : far >= Shore - Shallows - Lies ? Bed : Deep;

    public IslandHerdTests()
    {
        _wild = new FakeWild { Land = at => (Probe.Yes, new(at.X, Height(at), at.Z), true), Deep = static ground => Math.Clamp(Surface - ground.Y, 0, 4) };
        _wild.World.Water = static at => at.Y < Surface - 0.05;
        // The ground is the bed of the lake, not its face.
        _wild.World.GroundAt = static above => (Probe.Yes, above with { Y = Height(Flat.Of(above)) });
        _wild.World.Lake = static at => Math.Max(0, Surface - Height(Flat.Of(at)));
        (_wild.World.CanDrive, _wild.World.KnowsFeet) = (true, true);
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        _wild.World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        // The world has no herds of its own about here: only the one that is asked for.
        for (var x = -3; x < 3; x++)
            for (var z = -3; z < 3; z++)
                foreach (var mount in Mounts.All)
                    if (mount.Wild is { } wild) _wild.Notes.Nothing(new(x, z, wild.Map), 1);
        Put(new(78, 0));
        _herds = new WildHerds(_wild, _wild.World, null!);
    }

    public void Dispose() => _lives.Dispose();

    private HerdHorse Turtle => _turtle ?? throw new InvalidOperationException("none lies there yet");
    private IslandMind Mind => (IslandMind)Turtle.Play!;
    private Flat It => Flat.Of(_wild.World.Places[Turtle.Body]);
    private string? Prompt => _wild.Prompts.TryGetValue(Turtle.Body, out var prompt) ? prompt.Key : null;
    private static IslandLife Life => WildTurtle.Life.Islands!;
    private FakeRaid Raid => _wild.Raid!;

    private void Put(Flat at)
    {
        var y = Height(at);
        _wild.Players[Ann] = new WildVisitor(Ann, 5, new(at.X, y, at.Z));
        _wild.World.Places[Ann] = new(at.X, y, at.Z);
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

    private void Run(double seconds) => Until(() => false, seconds);

    /// <summary>An admin asks for one: it comes into the world in the water by the shore, and lies there.</summary>
    private void LiesThere()
    {
        var asked = _herds.Visit(Ann, 270, Mounts.Find(WildTurtle.Key));
        Assert.True(Until(() => _wild.Born.Count == 1, 30), "it doesn't come");
        Assert.True(asked.Result.Ok);
        _wild.World.SeatBody = Assert.Single(_wild.Bodies);
        Run(1);
        _turtle = _herds.All.Single(herd => herd.Visits).Horses[0];
        Assert.True(Turtle.Plays);
        Assert.Equal(Isle.Dozes, Mind.Does);
        // It came into the world in the water that its file wants.
        Assert.InRange(Surface - Assert.Single(_wild.Born).Y, 0.85, 1.05);
    }

    /// <summary>Somebody with plants wades up to its head and feeds it, until it wakes and hides.</summary>
    private void FedAwake()
    {
        var clips = new List<uint>();
        for (var meal = 0; meal < 8 && Mind.Does != Isle.Hides; meal++)
        {
            Assert.True(Until(() => Mind.Does == Isle.Dozes, 30), $"it doesn't doze again: {Mind.Does}");
            Put(It.Along(_wild.World.Yaws[Turtle.Body], 3.8));
            Assert.True(Until(() => Prompt == "prompt/feed", 20), $"nothing to feed: {Mind.Does}, {Prompt}");
            var hands = _wild.Hands.Count;
            _wild.Prompts[Turtle.Body].Accept(Ann);
            Assert.True(Until(() => _wild.Hands.Count > hands, 12), $"nothing is held out: {Mind.Does}, {string.Join(", ", _wild.Lines)}");
            // In the step in which their clip begins, its own does.
            clips.Add(_wild.Shows[Turtle.Body].Shows);
            // They wade, and were put before its head where their clip meets it.
            var put = _wild.Aside[^1];
            Assert.Equal(Ann, put.Player);
            Assert.Equal(Life.Meal.Stands.Ahead, It.To(Flat.Of(put.At)), 0.15);
            Assert.True(_wild.World.Water(put.At));
            Assert.True(Until(() => Mind.Does is Isle.Dozes or Isle.Hides, 12), $"the meal doesn't end: {Mind.Does}");
        }
        Assert.Equal(Isle.Hides, Mind.Does);
        Assert.Equal([.. Enumerable.Repeat(Life.Munches.Id, clips.Count - 2), Life.Peeks.Id, Life.Wakes.Id], clips);
    }

    [Fact]
    public void KeptSafeItIsTheirsAsTheySitOnItAndGoesIntoTheStableWithItsRarityAndGifts()
    {
        LiesThere();
        var deal = Turtle.Deal;
        FedAwake();
        var comers = Life.Comers[(int)deal.Rarity];
        Run(Life.Gap.First + Life.Gap.Then * comers + 1);
        Assert.Equal(comers, Raid.Came.Count);
        Assert.All(Raid.Came, one => Assert.False(_wild.World.Water(one.At)));
        Assert.Equal(1.0, _herds.SeenBy(Ann)!.Value.Trust);
        Raid.Dead = comers;
        Assert.True(Until(() => Prompt == "prompt/get-on", 10), $"no get-on: {Mind.Does}, {Prompt}");
        Assert.True(Raid.Gone);
        Put(It.Along(_wild.World.Yaws[Turtle.Body] - 90, 3));
        Run(1);
        _wild.Prompts[Turtle.Body].Accept(Ann);
        Assert.True(Until(() => Turtle.Ride is { Bucks: true } || _wild.TakenIn.Count > 0, 10), $"they never sit on it: {Mind.Does}, {string.Join(", ", _wild.Lines)}");
        // Nothing to stay on: no bars of a ride, and they sit as on one that stands, on a body that treads water.
        Assert.False(_herds.SeenBy(Ann)!.Value.Rides);
        Assert.Contains(Legs.Tread, _wild.World.Shows);
        Assert.True(Until(() => Turtle.Ride is null, 20), "they never get off");
        Run(1);
        var taken = Assert.Single(_wild.TakenIn);
        Assert.Equal((deal.Coat, deal.Gifts), (taken.Coat, taken.Gifts));
        Assert.Contains("stable/tamed", _wild.Lines);
        Assert.DoesNotContain("wild/threw", _wild.Lines);
        Assert.All(_wild.World.Views[^1].Shown, shown => Assert.Equal(HorseGait.Standing, shown.Gait));
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>Every state of it with somebody on it: it treads water, and their seat then is the plain one, with the ways up and down.</summary>
    [Fact]
    public void WhoeverIsOnItHasAClipOfTheirOwn()
    {
        var rider = Mounts.Find(WildTurtle.Key)!.Rider;
        Assert.Contains(RiderPose.Sit, rider.Names);
        Assert.Contains(MountTimes.DownClip(MountSide.Left), rider.Names);
        Assert.Contains(MountTimes.DownClip(MountSide.Right), rider.Names);
    }

    [Fact]
    public void WithTheBarEmptyItIsGoneAndDoesNotComeAgainThatDay()
    {
        LiesThere();
        FedAwake();
        var (body, mind) = (Turtle.Body, Mind);
        Run(Life.Gap.First + Life.Gap.Then * 5 + 1);
        Raid.Near = 5;
        Assert.True(Until(() => !_wild.Bodies.Contains(body), 90), $"it is still there: {mind.Does}");
        Assert.Contains("island/lost", _wild.Lines);
        Assert.True(Raid.Gone);
        Run(60);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_wild.TakenIn);
        Assert.Single(_wild.Born);
        Assert.Equal(0, _wild.Held);
    }

    [Fact]
    public void AnErrorInItsGameTakesItAwayAndNothingElse()
    {
        LiesThere();
        FedAwake();
        var broken = Turtle.Body;
        _wild.Trips = body => { if (body == broken) throw new IndexOutOfRangeException("made up"); };
        Run(5);
        Assert.Contains("made up", Assert.Single(_wild.World.Warnings), StringComparison.Ordinal);
        Assert.DoesNotContain(broken, _wild.Bodies);
        Assert.True(Raid.Gone);
    }

    /// <summary>Somebody starts feeding it, then leaves before the plant leaves their hand while another character takes their slot: the meal stops and the food goes back.</summary>
    [Fact]
    public void AnotherCharacterInTheirPlaceDoesNotFinishTheMeal()
    {
        LiesThere();
        Put(It.Along(_wild.World.Yaws[Turtle.Body], 3.8));
        Assert.True(Until(() => Prompt == "prompt/feed", 20), $"nothing to feed: {Mind.Does}, {Prompt}");
        _wild.Prompts[Turtle.Body].Accept(Ann);
        Assert.True(Until(() => _wild.Hands.Count == 1, 12), $"nothing is held out: {Mind.Does}, {string.Join(", ", _wild.Lines)}");
        Assert.Equal((Isle.Eats, 0.0), (Mind.Does, Mind.Eaten));
        var who = _wild.Players[Ann];
        _wild.Players[Ann] = who with { Id = who.Id + 1 };
        Run(Dt);
        Assert.Equal((Isle.Dozes, 0.0, 1, 0), (Mind.Does, Mind.Eaten, _wild.GivenBack, _wild.Held));
        Run(Life.Meal.Lasts);
        Assert.Equal((Isle.Dozes, 0.0, 1, 0), (Mind.Does, Mind.Eaten, _wild.GivenBack, _wild.Held));
    }

    /// <summary>Once the plant has left their hand, another character taking their slot drops the open hand at once without giving the food back.</summary>
    [Fact]
    public void AnotherCharacterInTheirPlaceDropsTheHandAfterTheBite()
    {
        LiesThere();
        Put(It.Along(_wild.World.Yaws[Turtle.Body], 3.8));
        Assert.True(Until(() => Prompt == "prompt/feed", 20), $"nothing to feed: {Mind.Does}, {Prompt}");
        _wild.Prompts[Turtle.Body].Accept(Ann);
        Assert.True(Until(() => Mind.Eaten > 0, 12), $"it never ate: {Mind.Does}, {string.Join(", ", _wild.Lines)}");
        Assert.Equal(1, _wild.Held);
        var who = _wild.Players[Ann];
        _wild.Players[Ann] = who with { Id = who.Id + 1 };
        Run(Dt);
        Assert.Equal((1.0, 0, 0), (Mind.Eaten, _wild.GivenBack, _wild.Held));
    }

    /// <summary>Stepping before its head before the next herd look gets the prompt and accepts the press immediately.</summary>
    [Fact]
    public void AFreshFeedPromptBeforeTheNextHerdLookWorks()
    {
        LiesThere();
        Put(It.Along(_wild.World.Yaws[Turtle.Body] + 180, 6));
        Run(WildNumbers.ThinksEvery + Dt);
        Assert.Null(Prompt);
        Put(It.Along(_wild.World.Yaws[Turtle.Body], 3.8));
        Run(Dt);
        Assert.Equal("prompt/feed", Prompt);
        var looks = 0;
        _wild.OnVisitors = () => looks++;
        _wild.Prompts[Turtle.Body].Accept(Ann);
        _wild.OnVisitors = null;
        Assert.Equal(1, looks);
        Assert.Equal(Isle.Turns, Mind.Does);
    }
}
