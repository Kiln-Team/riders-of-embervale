// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The animal that doesn't exist (<see cref="Strider"/>) in the wild: herds of its own on the same map, a day without what it has no clip for, and one that is won by trust alone.</summary>
public sealed class StriderHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16);

    private readonly IDisposable _lives = Strider.Lives();
    private readonly Moments _moments = new();
    private readonly FakeWild _wild = new();
    private readonly WildLife _life = Strider.Mount.Wild!;
    /// <summary>A square its own rare herds stand in: it has half as many as the horses.</summary>
    private readonly HerdPlan _plan = (from x in Enumerable.Range(0, 7) from z in Enumerable.Range(0, 7) select HerdPlan.Of(5, new(x, z, "strider"))).First(plan => plan.Luck < 0.2 && plan.Size == 2);
    private readonly Flat _home;
    private readonly WildHerds _herds;
    private ulong _step;

    public StriderHerdTests()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++)
            {
                _wild.Notes.Nothing(new(x, z), 1);
                _wild.Notes.Nothing(new(x, z, "strider"), 1);
            }
        _home = _plan.Spots().First();
        _wild.Notes.Found(_plan.Square, new(_home.X, 0, _home.Z), 1, 1);
        _herds = new WildHerds(_wild, _wild.World, null!);
        _wild.World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
    }

    public void Dispose()
    {
        _moments.Dispose();
        _lives.Dispose();
    }

    private void Put(Flat at)
    {
        _wild.Players[Ann] = new WildVisitor(Ann, Ann.Value, new(at.X, 0, at.Z));
        _wild.World.Places[Ann] = new(at.X, 0, at.Z);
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

    private HerdHorse First => _herds.Herds.Single().Horses[0];

    [Fact]
    public void ItsHerdsAreItsOwnOnTheSameMap()
    {
        Assert.Equal("strider:3,3", HerdBook.Key(new(3, 3, "strider")));
        Assert.Equal("3,3", HerdBook.Key(new(3, 3)));
        var horses = HerdPlan.Of(5, new(_plan.Square.X, _plan.Square.Z));
        Assert.NotEqual(horses.Seed, _plan.Seed);
        Assert.Same(TheWild, horses.Life);
        Assert.Same(_life, _plan.Life);
        for (var x = 0; x < 12; x++) Assert.InRange(HerdPlan.Of(5, new(x, 4, "strider")).Size, 1, 2);
        Assert.Equal((1.0, 0.5, 0.0), (_life.Likes(Biome.Wetland), _life.Likes(Biome.Desert), _life.Likes(Biome.Grassland)));
        Assert.Equal((2.0, 0.0), (_life.WorthOf(78), _life.WorthOf(1800945978)));

        Put(_home.Along(0, 90));
        Assert.True(Until(() => _wild.Bodies.Count == _plan.Size, 5));
        Assert.All(_wild.CoatOf.Values, coat => Assert.Contains(coat, Strider.Mount.WildCoats));
    }

    /// <summary>What goes wrong with one of them takes that one away, once: after five errors in a minute Kiln would switch the mod off for everybody.</summary>
    [Fact]
    public void AnErrorInOneOfThemTakesOnlyThatOneAway()
    {
        Put(_home.Along(0, 90));
        Assert.True(Until(() => _wild.Bodies.Count == _plan.Size, 5));
        var broken = First.Body;
        _wild.Trips = body => { if (body == broken) throw new IndexOutOfRangeException("made up"); };
        Until(() => false, 5);
        Assert.Contains("made up", Assert.Single(_wild.World.Warnings), StringComparison.Ordinal);
        Assert.DoesNotContain(broken, _wild.Bodies);
        Assert.Equal(_plan.Size - 1, _wild.Bodies.Count);
        Assert.NotEqual(broken, First.Body);
    }

    /// <summary>Somebody stands far off, then sprints at them: they do nothing they have no clip for, and run off all the same.</summary>
    [Fact]
    public void ADayWithoutWhatItHasNoClipFor()
    {
        Put(_home.Along(0, 90));
        Assert.True(Until(() => _wild.Bodies.Count == _plan.Size, 5));
        HashSet<uint> seen = [];
        void Look() => seen.UnionWith(_wild.Shows.Values.Select(s => s.Shows));
        Until(() => false, 90, Look);
        Assert.Contains(PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", "idle_dig")), seen);
        var way = 60.0;
        Assert.True(Until(() => First.Mind.Mood == WildMood.Running, 20, () => { Look(); Put(Flat.Of(First.At).Along(0, way = Math.Max(2, way - 8 * Dt))); }), "nothing frightens it");
        var from = Flat.Of(First.At);
        Assert.True(Until(() => First.Mind.Mood != WildMood.Running, 20, Look), "it runs for ever");
        Assert.InRange(Flat.Of(First.At).To(from), 10, 40);
        Until(() => false, 20, Look);
        var may = _life.Acts.All.Select(act => act.Id).Concat(((Legs[])[Legs.Stand, Legs.Walk, Legs.Trot, Legs.Canter, Legs.TurnLeft, Legs.TurnRight]).Select(HorseClips.IdOf)).ToHashSet();
        Assert.All(seen, state => Assert.True(may.Contains(state), $"it shows {state}"));
        Assert.Empty(_wild.Sounds);
    }

    [Fact]
    public void OneThatThrowsNobodyOffIsTheirsOnceItTrustsThem()
    {
        Put(_home.Along(0, 90));
        Assert.True(Until(() => _wild.Bodies.Count == _plan.Size, 5));
        var animal = First;
        void Beside() => Put(Flat.Of(animal.At).Along(animal.Yaw + 90, 2));
        bool Offers(string key) => _wild.Prompts.TryGetValue(animal.Body, out var prompt) && prompt.Key == key;
        Beside();
        for (var meals = 0; meals < 8 && !Offers("prompt/take-along"); meals++)
        {
            Assert.True(Until(() => Offers("prompt/feed") || Offers("prompt/take-along"), 60), "nobody may feed it");
            if (Offers("prompt/take-along")) break;
            _wild.Prompts[animal.Body].Accept(Ann);
            Assert.True(Until(() => !animal.Eats, WildNumbers.EatsAnyway + 3), "it never ends its meal");
        }
        Assert.True(Offers("prompt/take-along"), "it never trusts them");
        Assert.Contains(_wild.Sounds, s => s.Cue == "strider-click");
        _wild.Prompts[animal.Body].Accept(Ann);
        Assert.True(Until(() => _wild.TakenIn.Count > 0, 2));
        Assert.Equal(animal.Deal.Coat, Assert.Single(_wild.TakenIn).Coat);
        Assert.Null(animal.Ride);
    }
}
