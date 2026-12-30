// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the test has stepped until it was
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The crocodile in the herds, from where it lies to the stable: the meat, the get-on, the ride under water (src/Wild/Bait), and what is left of it when that was won, lost or given up.</summary>
public sealed class BaitHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    /// <summary>The land is at height 0. A lake about the middle of the world, so many metres to its shore: shallow along it, deep further in.</summary>
    private const double Surface = -0.1, Shore = 60, Shallows = 4, Shallow = -0.3, Bed = -4.1;
    private static readonly EntityId Ann = new(16);

    private readonly IDisposable _lives = WildCroc.Lives();
    private readonly FakeWild _wild;
    private readonly WildHerds _herds;
    private BaitRideTests.Sea? _sea;
    private HerdHorse? _croc;
    /// <summary>Its water is a pool of tar.</summary>
    private bool _tar;
    private ulong _step;

    private static double Height(Flat at) => at.To(new(0, 0)) is var far && far >= Shore ? 0 : far >= Shore - Shallows ? Shallow : Bed;

    public BaitHerdTests()
    {
        _wild = new FakeWild { Land = at => (Probe.Yes, new(at.X, Height(at), at.Z), true), Deep = static ground => Math.Clamp(Surface - ground.Y, 0, 4) };
        _wild.World.Water = static at => at.Y < Surface - 0.05;
        _wild.World.Lake = static at => Math.Max(0, Surface - Height(Flat.Of(at)));
        (_wild.World.CanDrive, _wild.World.KnowsFeet) = (true, true);
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        _wild.World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        // The world has no herds of its own about here: only the one that is asked for.
        for (var x = -3; x < 3; x++)
            for (var z = -3; z < 3; z++)
                foreach (var mount in Mounts.All)
                    if (mount.Wild is { } wild) _wild.Notes.Nothing(new(x, z, wild.Map), 1);
        // On the flat land, near enough to the lake for its shore to be found from there.
        Put(new(78, 0));
        _herds = new WildHerds(_wild, _wild.World, null!);
    }

    public void Dispose() => _lives.Dispose();

    /// <summary>The one that was asked for, from when it lies there.</summary>
    private HerdHorse Croc => _croc ?? throw new InvalidOperationException("none lies there yet");
    private BaitMind Mind => (BaitMind)Croc.Play!;
    private static BaitLife Life => WildCroc.Life.Baits!;
    private Flat It => Flat.Of(_wild.World.Places[Croc.Body]);
    private string? Prompt => _wild.Prompts.TryGetValue(Croc.Body, out var prompt) ? prompt.Key : null;

    private void Put(Flat at) => Put(at, Height(at));

    private void Put(Flat at, double y)
    {
        _wild.Players[Ann] = new WildVisitor(Ann, 5, new(at.X, y, at.Z));
        _wild.World.Places[Ann] = new(at.X, y, at.Z);
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var t = 0.0; t < most && !done(); t += Dt)
        {
            each?.Invoke();
            (_wild.World.Asked, _wild.Looked) = (false, 0);
            _herds.Tick(new SaddleTick(++_step, Dt));
            _wild.Obey(Dt);
            _sea?.Step(Dt);
            // At a pool of tar nobody flies it, neither in it nor from the bank down into it: the driver takes it along, as on land.
            if (_croc is { Ride: not null } ridden && _tar) _wild.World.Obey(ridden.Body, Dt);
            _wild.World.StepMoves();
            _wild.World.SeatAll();
        }
        return done();
    }

    private void Run(double seconds) => Until(() => false, seconds);

    /// <summary>An admin asks for one: it comes into the world at the water, and lies there.</summary>
    private void LiesThere()
    {
        var asked = _herds.Visit(Ann, 270, Mounts.Find(WildCroc.Key));
        Assert.True(Until(() => _wild.Born.Count == 1, 30), "it doesn't come");
        Assert.True(asked.Result.Ok);
        var body = Assert.Single(_wild.Bodies);
        _wild.World.SeatBody = body;
        _sea = new BaitRideTests.Sea(_wild.World, body, Surface);
        _wild.World.Depths = _sea;
        Run(1);
        _croc = _herds.All.Single(herd => herd.Visits).Horses[0];
        Assert.True(Croc.Plays);
        Assert.Equal(Bait.Lies, Mind.Does);
    }

    /// <summary>Somebody with meat comes to the land side of it, lays it down, and it comes and eats.</summary>
    private void EatsTheirMeat(double from = 7)
    {
        Assert.True(Until(() => Mind.Does is Bait.Lies or Bait.Watches or Bait.Rises, 40), $"it doesn't lie down again: {Mind.Does}");
        Put(It.Along(_wild.World.Yaws[Croc.Body], from), 0);
        Assert.True(Until(() => Prompt == "prompt/lay-meat", 20), $"nothing to lay: {Mind.Does}, {Prompt}");
        _wild.Prompts[Croc.Body].Accept(Ann);
        // Beside where the meat comes to lie, so that they are not in its way.
        Assert.True(Until(() => Mind.Does == Bait.Eats, 30), $"it doesn't eat: {Mind.Does}");
    }

    private void GetsOn()
    {
        Put(It.Along(_wild.World.Yaws[Croc.Body] + 90, 2), _wild.World.Places[Croc.Body].Y);
        Assert.True(Until(() => Prompt == "prompt/get-on", 2), $"no get-on: {Mind.Does}, {Prompt}");
        _wild.Prompts[Croc.Body].Accept(Ann);
        var there = Until(() => Croc.Ride is { Bucks: true }, 8);
        Assert.True(there, $"they never sit on it: {Mind.Does}, ride {(Croc.Ride is { } ride ? $"{ride.End} {ride.Over}" : "none")}; {string.Join(", ", _wild.Lines)}; {string.Join(" | ", _wild.World.Warnings.Concat(_wild.World.Notes))}");
    }

    /// <summary>The ride until they are off it.</summary>
    /// <param name="keys">Their walk keys, by the sign that is there.</param>
    private void Rides(Func<WildRide, System.Numerics.Vector2> keys) =>
        Assert.True(Until(() => Croc.Ride is null, 70, () =>
        {
            if (Croc.Ride is { } ride) _wild.World.Input.Current = FakeWorld.Keys(_step + 1) with { Move = keys(ride) };
        }), "the ride doesn't end");

    private static System.Numerics.Vector2 Answers(WildRide ride) => ride.Bucking.Sign ?? default;

    /// <summary>The herd keeps only the place of its home. That it is tar has to be looked up there: without it the wild one lay at the edge as if there were ground, and its ride took off into the tar and
    /// ended 20 m over it (bait-4).</summary>
    [Fact]
    public void InAPoolOfTarItsHerdKnowsThatItIsTar()
    {
        ItIsAPoolOfTar();
        var bath = WildCroc.Life.Waters!.Tar!;
        Assert.InRange(Shore - It.To(new(0, 0)), bath.Home - 1, bath.Home + 1.5);
        var lies = _wild.Shows[Croc.Body];
        Assert.Equal((Life.Lurks!.Id, bath.Low, true), (lies.Shows, lies.Sinks, lies.Rests));
        // As far off as somebody may lay it down: it eats on the bank.
        EatsTheirMeat(8.5);
        Assert.False(Pool(It), $"it eats in the tar, {It}");
        GetsOn();
        var rolls = new HashSet<bool>();
        Rides(ride =>
        {
            if (ride.Bucking.Phase == BuckPhase.Throwing) rolls.Add(Pool(It));
            return Answers(ride);
        });
        Assert.Equal([true], rolls);
        Assert.False(Pool(It), $"it let them go in the tar, {It}");
        Assert.False(_sea!.Flying);
        Assert.Equal(0, _sea.Drops);
        Assert.Equal((Ann, TarDepth.Spares), _wild.World.Spared[0]);
        Run(1);
        Assert.Single(_wild.TakenIn);
    }

    private static bool Pool(Flat at) => at.To(new(0, 0)) < Shore;

    private void ItIsAPoolOfTar()
    {
        _wild.Land = static at => (Probe.Yes, new(at.X, Math.Max(0, (at.To(new(0, 0)) - Shore) * 0.1), at.Z), true);
        (_wild.Pool, _wild.Deep, _tar) = (Pool, static _ => 0, true);
        (_wild.World.Tar, _wild.World.Water, _wild.World.Lake) = (static at => Pool(Flat.Of(at)), static _ => false, static _ => 0);
        LiesThere();
    }

    /// <summary>All the way to the bank they see that it is lost: the bar is there and empty, no arrow, and one line says where it goes.</summary>
    [Fact]
    public void WhoLosesItInTarSeesThatAndStandsOnTheBankInTheEnd()
    {
        ItIsAPoolOfTar();
        EatsTheirMeat();
        GetsOn();
        Assert.True(Until(() => Croc.Ride is { TakesBack: true }, 60), "it never takes them back");
        Run(Dt);
        Assert.Single(_wild.Lines, "wild/to-bank");
        while (Croc.Ride is { TakesBack: true })
        {
            var sight = _herds.SeenBy(Ann)!.Value;
            Assert.Equal((true, 0.0), (sight.Rides, sight.Grip));
            Assert.Null(sight.Sign);
            Run(Dt);
        }
        Assert.False(_herds.SeenBy(Ann) is { Rides: true });
        Assert.True(Until(() => Croc.Ride is null, 8));
        Assert.False(Pool(It), $"it let them go in the tar, {It}");
        Assert.Single(_wild.Lines, "wild/to-bank");
        Assert.Contains("wild/shaken-off", _wild.Lines);
        Assert.DoesNotContain("wild/threw", _wild.Lines);
        Assert.DoesNotContain("wild/let-go", _wild.Lines);
        // It goes home, and takes meat again.
        Put(new(95, 0));
        EatsTheirMeat();
        Assert.Empty(_wild.TakenIn);
    }

    [Fact]
    public void WonItGoesIntoTheStableWithItsRarityAndGifts()
    {
        LiesThere();
        var deal = Croc.Deal;
        EatsTheirMeat();
        GetsOn();
        Rides(Answers);
        Run(1);
        var taken = Assert.Single(_wild.TakenIn);
        Assert.Equal((deal.Coat, deal.Gifts), (taken.Coat, taken.Gifts));
        Assert.Contains("stable/tamed", _wild.Lines);
        Assert.DoesNotContain("wild/threw", _wild.Lines);
        Assert.Equal(0, _wild.Held);
    }

    [Fact]
    public void WithoutAirItGoesHomeOnceAndAfterTheSecondTimeItIsGoneForTheDay()
    {
        LiesThere();
        EatsTheirMeat();
        GetsOn();
        Rides(static _ => default);
        Assert.Contains("wild/threw", _wild.Lines);
        Assert.Single(_wild.Bodies);
        // It goes home, and takes meat again.
        Put(new(95, 0));
        EatsTheirMeat();
        GetsOn();
        Rides(static _ => default);
        Assert.Equal(2, _wild.Lines.Count(line => line == "wild/threw"));
        Assert.True(Until(() => _wild.Bodies.Count == 0, 30), "it is still there");
        Run(5);
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_wild.TakenIn);
    }

    [Fact]
    public void ItsBiteDoesHarmAndABlowAtItCounts()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        _wild.Counts = _herds.Counts;
        LiesThere();
        // Nothing in their bag.
        _wild.Food = 0;
        Put(It.Along(_wild.World.Yaws[Croc.Body], Life.Snout + 2), 0);
        Assert.True(Until(() => _wild.Harmed.Count > 0, 20), $"it doesn't snap: {Mind.Does}");
        _wild.BlowsCountBothWays(Croc.Body, Ann, Life.Harm, 1);
    }

    [Fact]
    public void WhoLetsGoIsUnhurtAndItWaitsForMeatAgain()
    {
        LiesThere();
        EatsTheirMeat();
        GetsOn();
        Run(5);
        Croc.Ride!.LetsGo = true;
        Assert.True(Until(() => Croc.Ride is null, 8));
        Assert.Contains("wild/let-go", _wild.Lines);
        Assert.DoesNotContain("wild/threw", _wild.Lines);
        Assert.Single(_wild.Bodies);
        Assert.Empty(_wild.TakenIn);
        Put(new(95, 0));
        EatsTheirMeat();
    }

    /// <summary>Somebody starts laying meat down, then leaves before it lands while another character takes their slot: the meal stops and the meat goes back.</summary>
    [Fact]
    public void AnotherCharacterInTheirPlaceDoesNotFinishLayingMeat()
    {
        LiesThere();
        Put(It.Along(_wild.World.Yaws[Croc.Body], 7), 0);
        Assert.True(Until(() => Prompt == "prompt/lay-meat", 20), $"nothing to lay: {Mind.Does}, {Prompt}");
        _wild.Prompts[Croc.Body].Accept(Ann);
        Assert.True(Until(() => _wild.Hands.Count == 1, 12), $"nothing is held out: {Mind.Does}, {string.Join(", ", _wild.Lines)}");
        Assert.Equal(Bait.Comes, Mind.Does);
        var who = _wild.Players[Ann];
        _wild.Players[Ann] = who with { Id = who.Id + 1 };
        Run(Dt);
        Assert.Equal((Bait.Watches, 1, 0), (Mind.Does, _wild.GivenBack, _wild.Held));
        Run(Life.Meal.Lasts);
        Assert.Equal((Bait.Watches, 1, 0), (Mind.Does, _wild.GivenBack, _wild.Held));
        Assert.Empty(_wild.Things);
    }

    /// <summary>Stepping into lay-meat range before the next herd look gets the prompt and accepts the press immediately.</summary>
    [Fact]
    public void AFreshLayMeatPromptBeforeTheNextHerdLookWorks()
    {
        LiesThere();
        Put(It.Along(_wild.World.Yaws[Croc.Body], 12), 0);
        Assert.True(Until(() => Mind.Does == Bait.Watches, 20), $"never watches: {Mind.Does}");
        Run(WildNumbers.ThinksEvery + Dt);
        Assert.Null(Prompt);
        Put(It.Along(_wild.World.Yaws[Croc.Body], 7), 0);
        Run(Dt);
        Assert.Equal("prompt/lay-meat", Prompt);
        var looks = 0;
        _wild.OnVisitors = () => looks++;
        _wild.Prompts[Croc.Body].Accept(Ann);
        _wild.OnVisitors = null;
        Assert.Equal(1, looks);
        Assert.Equal(Bait.Awaits, Mind.Does);
    }
}
