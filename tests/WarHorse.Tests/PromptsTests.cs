// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A horse whose prompt changes has one again a moment later. On a server (lab, 12-23) a player stood beside a wild horse for over a minute
/// without any: the old prompt was still going when the new one was put on, and nobody asked twice.</summary>
public sealed class PromptsTests : IPromptHost
{
    private const int LeavesWithin = 2;   // steps, as Kiln's Offers
    private static readonly EntityId Horse = new(7), Other = new(8);
    private static readonly EntityId Player = new(70);
    private readonly Dictionary<EntityId, string?> _on = [];
    private readonly Dictionary<EntityId, (Action<OfferAccepted> Accept, OfferOptions Options)> _put = [];
    private readonly Dictionary<EntityId, WorldPosition> _places = [];
    private readonly List<string> _told = [];
    private int _pressed;
    private readonly Dictionary<EntityId, int> _leaves = [];
    private readonly List<string> _warned = [];
    private readonly HashSet<EntityId> _gone = [];
    private string? _refuses;
    private bool _refusesAll;
    private int _asked;
    private readonly Prompts _prompts;

    public PromptsTests() => _prompts = new(this);

    bool IPromptHost.Exists(EntityId horse) => !_gone.Contains(horse);
    bool IPromptHost.Leaves(EntityId horse) => _leaves.ContainsKey(horse);
    void IPromptHost.Warn(string message) => _warned.Add(message);
    void IPromptHost.Tell(EntityId player, StableReply line) => _told.Add(line.Key);
    EntityTransform? IPromptHost.TransformOf(EntityId entity) => _places.TryGetValue(entity, out var at) ? new EntityTransform(at, Quaternion.Identity, Vector3.One) : null;

    bool IPromptHost.TryAdd(EntityId horse, string? text, Action<OfferAccepted> accept, OfferOptions options, out string? reason)
    {
        _asked++;
        reason = _leaves.ContainsKey(horse) ? "an earlier offer is still being taken off it: try again in a moment" : _refusesAll || text is not null ? _refuses : null;
        if (reason is null) (_on[horse], _put[horse]) = (text, (accept, options));
        return reason is null;
    }

    void IPromptHost.Remove(EntityId horse)
    {
        if (_on.Remove(horse)) _leaves[horse] = LeavesWithin;
    }

    private void Steps(int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            foreach (var horse in _leaves.Keys.ToArray()) if (--_leaves[horse] <= 0) _leaves.Remove(horse);
            _prompts.Step();
        }
    }

    private bool Add(EntityId horse, string? text) => _prompts.TryAdd(horse, text, _ => _pressed++, out _);

    [Fact]
    public void APromptPutOnRightAfterAnotherComesAsSoonAsThatOneIsGone()
    {
        Assert.True(Add(Horse, "Feed"));
        _prompts.Remove(Horse);
        Assert.True(Add(Horse, "Get on"));
        Assert.Empty(_on);
        Steps(LeavesWithin);
        Assert.Equal("Get on", _on[Horse]);
        Steps(100);
        Assert.Equal((2, 0), (_asked, _warned.Count));
    }

    [Fact]
    public void AReplacementDoesNotPickTheOldOfferWhileItLeaves()
    {
        _prompts.About(Horse, Mounts.Default, "prompt/feed", Player);
        Assert.True(Add(Horse, "Feed"));
        _prompts.Remove(Horse);
        _prompts.About(Horse, Mounts.Default, "prompt/get-on", Player);
        Assert.True(Add(Horse, "Get on"));
        Assert.Empty(_prompts.Lit);
        Steps(LeavesWithin);
        Assert.Equal("prompt/get-on", _prompts.Lit[Horse].Key);
    }

    [Fact]
    public void ARefusedOfferIsNeverPickedEvenIfTheGameHasItsOwnOnThatBody()
    {
        _refuses = "not available";
        _prompts.About(Horse, Mounts.Default, "prompt/ride", Player);
        Assert.False(Add(Horse, "Get on"));
        Assert.Empty(_prompts.Lit);
        Assert.True(Add(Horse, null));
        Assert.Equal("prompt/ride", _prompts.Lit[Horse].Key);
    }

    [Fact]
    public void TheLastWordCounts()
    {
        Add(Horse, "Feed");
        _prompts.Remove(Horse);
        Add(Horse, "Get on");
        _prompts.Remove(Horse);
        Steps(5);
        Assert.Empty(_on);
        Add(Horse, "Feed");
        _prompts.Remove(Horse);
        Add(Horse, "Get on");
        Add(Horse, "Take along");
        Add(Other, "Feed");
        Steps(5);
        Assert.Equal(("Take along", "Feed"), (_on[Horse], _on[Other]));
    }

    [Fact]
    public void OneThatIsRefusedForGoodIsSaidOnceAndAHorseThatIsGoneIsForgotten()
    {
        Add(Horse, "Feed");
        _prompts.Remove(Horse);
        Add(Horse, "Get on");
        _leaves[Horse] = 1000;
        Steps(300);
        Assert.Single(_warned);
        Add(Other, "Feed");
        _prompts.Remove(Other);
        Add(Other, "Get on");
        _gone.Add(Other);
        Steps(300);
        Assert.Equal((1, 0), (_warned.Count, _on.Count));
    }

    [Fact]
    public void AWordOfOursThatIsRefusedLaterGivesWayToTheGamesOwn()
    {
        Add(Horse, "Feed");
        _prompts.Remove(Horse);
        _refuses = "too many texts";
        Assert.False(Add(Other, "Feed"));
        Add(Horse, "Get on");
        Steps(3);
        Assert.True(_on.TryGetValue(Horse, out var word));
        Assert.Null(word);
    }

    // ------------------------------------------------------------------------------------------------------- how near

    /// <summary>The game's own rule for a prompt that is dark: lit within two metres less than its range, and both places are
    /// cut to whole metres first. So a prompt with a range of 4 was dark for a player who stood 3 m away, until one of the two took a step (lab 13).
    /// Kiln adds 4 m of its own to what a mod asks for (Offers.RangeBytes, from 33.29 on).</summary>
    private static bool Lights(double range, WorldPosition a, WorldPosition b)
    {
        double x = Math.Floor(a.X) - Math.Floor(b.X), y = Math.Floor(a.Y) - Math.Floor(b.Y), z = Math.Floor(a.Z) - Math.Floor(b.Z);
        return x * x + y * y + z * z <= (range + 4 - 2) * (range + 4 - 2);
    }

    /// <summary>In how many of a hundred places a player who stands still this far away has the prompt.</summary>
    private static double Lit(double range, double metres)
    {
        var random = new Random(1223);
        const int Places = 4000;
        var lit = 0;
        for (var i = 0; i < Places; i++)
        {
            var horse = new WorldPosition(3000 + 50 * random.NextDouble(), 300 + 50 * random.NextDouble(), 1000 + 50 * random.NextDouble());
            var (way, slope) = (2 * Math.PI * random.NextDouble(), 0.2 * (2 * random.NextDouble() - 1));
            var flat = metres / Math.Sqrt(1 + slope * slope);
            if (Lights(range, new(horse.X + flat * Math.Cos(way), horse.Y + flat * slope, horse.Z + flat * Math.Sin(way)), horse)) lit++;
        }
        return 100.0 * lit / Places;
    }

    [Fact]
    public void WhoeverStandsStillWithinReachHasThePromptWithoutTakingAStep()
    {
        Add(Horse, "Get on");
        var (_, options) = _put[Horse];
        Assert.Equal(SaddlePolicy.QuickInteractSequence, options.Sequence);
        foreach (var metres in new[] { 1, 2, 3, Prompts.Reach }) Assert.Equal(100, Lit(options.RangeMeters, metres));
        // The mod adds nothing to it: further out it would be lit for nothing.
        Assert.InRange(Lit(options.RangeMeters, Prompts.Reach + 3), 0, 2);
        Assert.Equal(0, Lit(options.RangeMeters, Prompts.Reach + 4));
    }

    [Theory]
    [InlineData(0.5, true)]
    [InlineData(3.9, true)]
    [InlineData(4.1, false)]
    [InlineData(5, false)]
    [InlineData(6.9, false)]
    public void APressCountsFromAsFarAsBeforeAndFromFurtherAwayItSaysSo(double metres, bool counts)
    {
        _places[Horse] = new(100, 20, 100);
        _places[Player] = new(100, 20, 100 + metres);
        Add(Horse, "Get on");
        _put[Horse].Accept(new OfferAccepted(Player, Horse));
        Assert.Equal(counts ? 1 : 0, _pressed);
        Assert.Equal(counts ? [] : ["ride/closer"], _told);
    }

    /// <summary>The fox offers their boot from 5.5 m. Kiln took 4 m only, turned the press down and said nothing (lab thief-13).</summary>
    [Theory]
    [InlineData(5.4, true, false)]
    [InlineData(5.4, true, true)]
    [InlineData(6.5, false, false)]
    public void APromptThatIsOfferedFromFartherIsTakenFromThere(double metres, bool counts, bool waits)
    {
        _places[Horse] = new(100, 20, 100);
        _places[Player] = new(100, 21, 100 + metres);
        if (waits)
        {
            Add(Horse, "Pull");
            _prompts.Remove(Horse);
        }
        _prompts.TryAdd(Horse, "Take", _ => _pressed++, out _, 5.5);
        Steps(LeavesWithin);
        var (accept, options) = _put[Horse];
        Assert.Equal((6, Prompts.Options.Sequence), (options.RangeMeters, options.Sequence));
        accept(new OfferAccepted(Player, Horse));
        Assert.Equal((counts ? 1 : 0, counts ? 0 : 1), (_pressed, _told.Count));
    }

    /// <summary>Each animal's game says how far its prompts go, and none of them is beyond what Kiln takes. The horse's stays as it was.</summary>
    [Fact]
    public void EveryAnimalsPromptIsTakenFromWhereItIsOffered()
    {
        var animals = Mounts.All.Where(m => m.Wild is not null).ToList();
        Assert.All(animals, m => Assert.True(Prompts.RangeFor(m.Wild!.PromptsWithin) >= m.Wild.PromptsWithin, m.Key));
        Assert.Equal([("croc", 9), ("fox", 6), ("horse", 4), ("leopard", 4), ("pegasus", 4), ("scorpion", 6), ("turtle", 6)],
            animals.Select(m => (m.Key, (int)Prompts.RangeFor(m.Wild!.PromptsWithin))).Order());
    }

    /// <summary>Kiln turns a press from beyond a prompt's range down and says nothing. So wherever one of our own rules lets somebody do a thing, its prompt has to reach there: on every tamed animal,
    /// in the stable's window, on a dragon that is down, and on one's own.</summary>
    [Fact]
    public void NoPromptIsOfferedFromFartherThanItIsTaken()
    {
        Assert.True(HorseKeeper.MountRange <= Prompts.Options.RangeMeters && HorseKeeper.MountRange <= SaddlePolicy.CreateSeat(default, SaddlePolicy.SaddleOffset).BoardingRange);
        Assert.True(HorseKinds.ReviveRange <= Prompts.Options.RangeMeters);
        // The prompt is at her feet, the place to climb on at her neck. On a slope somebody may stand 2 m higher or lower there.
        var neck = MathF.Sqrt(DragonMeasures.Seat.X * DragonMeasures.Seat.X + DragonMeasures.Seat.Z * DragonMeasures.Seat.Z);
        Assert.InRange(Math.Sqrt(Math.Pow(neck + HuntNumbers.ClimbWithin, 2) + 2 * 2), 0, HuntNumbers.OffersWithin);
        // The own one has no such rule: beside her neck it counts, also when she is as big as she can be made.
        Assert.InRange(neck * OwnNumbers.SizeMost / 100 + HuntNumbers.ClimbWithin, 0, HuntNumbers.OffersWithin);
        Assert.True(DragonSeats.SeatOn(default, OwnNumbers.SizeMost / 100f).BoardingRange >= HuntNumbers.OffersWithin);
    }

    /// <summary>A tail reaches farther than four metres on three of them, and at its tip the prompt shows as well. The seat takes them from as far.</summary>
    [Fact]
    public void WhereTheTailIsLongThePromptIsTakenAtItsTipToo()
    {
        Assert.Equal([("croc", 5), ("fox", 4), ("horse", 4), ("leopard", 5), ("pegasus", 4), ("scorpion", 4), ("turtle", 5)],
            Mounts.All.Select(m => (m.Key, (int)Prompts.RangeFor(m.Times.Reach))).Order());
        Assert.All(Mounts.All, m => Assert.Equal(Prompts.RangeFor(m.Times.Reach), SaddlePolicy.CreateSeat(default, m.Times.Seat, m.Times.Reach).BoardingRange));
    }

    [Fact]
    public void AlsoOneThatHadToWaitAndOneInTheGamesOwnWord()
    {
        (_places[Horse], _places[Player]) = (new(100, 20, 100), new(103, 20, 104));
        Add(Horse, "Feed");
        _prompts.Remove(Horse);
        _refuses = "too many texts";
        Add(Horse, "Get on");
        Steps(3);
        Assert.Null(_on[Horse]);
        _put[Horse].Accept(new OfferAccepted(Player, Horse));
        Assert.Equal((0, "ride/closer"), (_pressed, Assert.Single(_told)));
        _places[Player] = new(102, 20, 102);
        _put[Horse].Accept(new OfferAccepted(Player, Horse));
        Assert.Equal((1, 1), (_pressed, _told.Count));
    }

    /// <summary>Somebody whose place isn't known is no matter of distance: whoever put the prompt on asks for more than that.</summary>
    [Fact]
    public void WithoutAPlaceTheHorseAnswers()
    {
        _places[Horse] = new(100, 20, 100);
        Add(Horse, "Get on");
        _put[Horse].Accept(new OfferAccepted(Player, Horse));
        Assert.Equal((1, 0), (_pressed, _told.Count));
    }

    [Fact]
    public void AWildAnimalFallsBackToTheGamesOwnWordWhenCustomTextIsRefused()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var log = mod.Context.Log;
        var world = new LiveWorld(null!, log);
        var saddle = new LiveSaddle(null!, world, log) { PromptHost = this };
        world.Herd = new Herd(world, saddle, saddle, world, world, world, world, log);
        var wild = new LiveWild(world, saddle, log);
        var body = kiln.Entities.Create(new WorldPosition(100, 20, 100));
        kiln.Step();

        var accepted = EntityId.None;
        _refuses = "too many texts";
        kiln.As(mod, () =>
        {
            wild.Track(body, Mounts.Default);
            wild.Offer(body, "prompt/feed", Player, Prompts.Reach, false, who => accepted = who);
        });

        Assert.True(_on.TryGetValue(body, out var word));
        Assert.Null(word);
        Assert.Equal("prompt/feed", saddle.Prompts.Lit[body].Key);
        Assert.Equal(Player, saddle.Prompts.Lit[body].Reader);
        _put[body].Accept(new OfferAccepted(Player, body));
        Assert.Equal(Player, accepted);
        Assert.DoesNotContain("No prompt on the wild horse", kiln.DumpLogs());

        // When even the game's own word is refused, nothing is lit and the warning is logged once.
        var other = kiln.Entities.Create(new WorldPosition(105, 20, 100));
        kiln.Step();
        _refusesAll = true;
        kiln.As(mod, () =>
        {
            wild.Track(other, Mounts.Default);
            wild.Offer(other, "prompt/feed", Player, Prompts.Reach, false, static _ => { });
            wild.Offer(other, "prompt/get-on", Player, Prompts.Reach, false, static _ => { });
        });
        Assert.False(_on.ContainsKey(other));
        Assert.False(saddle.Prompts.Lit.ContainsKey(other));
        var warn = $"No prompt on the wild horse {other}: too many texts";
        var logs = kiln.DumpLogs();
        var first = logs.IndexOf(warn, StringComparison.Ordinal);
        Assert.True(first >= 0);
        Assert.Equal(-1, logs.IndexOf(warn, first + warn.Length, StringComparison.Ordinal));
    }

    [Fact]
    public void ARunawayFallsBackToTheGamesOwnWordWhenCustomTextIsRefused()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var log = mod.Context.Log;
        var world = new LiveWorld(null!, log);
        var saddle = new LiveSaddle(null!, world, log) { PromptHost = this };
        var runaways = new LiveRunaways(world, saddle, null!, null!, null!, null!, log);
        var runawayBody = kiln.Entities.Create(new WorldPosition(100, 20, 100));
        kiln.Step();

        var fed = EntityId.None;
        var mount = new TrackedMount(Guid.NewGuid(), CharacterKey.None, false, Mounts.Default, Liveries.Default, null, new CareRecord(), null, runawayBody, false, false, false, false, false, null, false, false);

        _refuses = "too many texts";
        var offered = false;
        string? reason = null;
        kiln.As(mod, () => offered = runaways.OfferWinBack(runawayBody, mount, feeder => fed = feeder, out reason));

        Assert.True(offered, reason);
        Assert.True(_on.TryGetValue(runawayBody, out var runawayWord));
        Assert.Null(runawayWord);
        Assert.Equal("prompt/feed", saddle.Prompts.Lit[runawayBody].Key);
        _put[runawayBody].Accept(new OfferAccepted(Player, runawayBody));
        Assert.Equal(Player, fed);
    }

    [Fact]
    public void APlaceFallsBackToTheGamesOwnWordWhenCustomTextIsRefused()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var log = mod.Context.Log;
        var world = new LiveWorld(null!, log);
        var saddle = new LiveSaddle(null!, world, log) { PromptHost = this };
        var places = new LivePlaces(world, saddle.Prompts, log);
        var bedEntity = kiln.Entities.Create(new WorldPosition(104, 20, 100));
        kiln.Step();

        var place = new PlaceEntry(new PlaceRecord(), StableBlocks.Of(StablePieceKind.StrawBed)) { LiveEntity = bedEntity };
        _refuses = "too many texts";
        kiln.As(mod, () => places.UpdatePlacePrompt(place));

        Assert.True(_on.TryGetValue(bedEntity, out var bedWord));
        Assert.Null(bedWord);
    }
}
