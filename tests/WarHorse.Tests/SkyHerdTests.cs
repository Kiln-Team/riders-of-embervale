// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>One with wings in its herd (src/Wild/Air/WildHerds.Sky.cs): from the first look at it in the sky to the stable of whoever has won it. The herds, its flight and the ride are the real ones; the ground is flat.</summary>
public sealed class SkyHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16), Bob = new(17);

    private readonly IDisposable _lives = WildWings.Lives();
    private readonly Moments _moments = new();
    private readonly FakeWild _wild = new();
    private readonly HerdPlan _plan;
    private readonly Flat _home;
    private readonly WildHerds _herds;
    private ulong _step;

    public SkyHerdTests()
    {
        var map = WildWings.Life.Map;
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        foreach (var mount in Mounts.All)
            if (mount.Wild is { } life)
                for (var x = 0; x < 7; x++)
                    for (var z = 0; z < 7; z++) _wild.Notes.Nothing(new(x, z, life.Map), 1);
        _plan = (from x in Enumerable.Range(1, 5) from z in Enumerable.Range(1, 5) select HerdPlan.Of(5, new(x, z, map))).MinBy(plan => plan.Luck)!;
        _home = _plan.Spots().First();
        _wild.Notes.Found(_plan.Square, new(_home.X, 0, _home.Z), 1, 1);
        (_wild.World.CanDrive, _wild.World.KnowsFeet) = (true, true);
        _herds = new WildHerds(_wild, _wild.World, null!);
        foreach (var player in (EntityId[])[Ann, Bob]) _wild.World.Characters[player] = new CharacterKey(player.Value, Guid.NewGuid());
    }

    public void Dispose()
    {
        _moments.Dispose();
        _lives.Dispose();
    }

    private void Put(EntityId who, Flat at, bool sneaks = false)
    {
        _wild.Players[who] = new WildVisitor(who, who.Value, new(at.X, 0, at.Z), Sneaks: sneaks);
        _wild.World.Places[who] = new(at.X, 0, at.Z);
    }

    private void Run(double seconds, Action? each = null) => Until(() => false, seconds, each);

    /// <summary>Called in every step of everything here.</summary>
    private Action? _hears;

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
            _hears?.Invoke();
        }
        return done();
    }

    // Who flies on for long enough comes near other herds.
    private HerdHorse One => Assert.Single(Assert.Single(_herds.All, herd => herd.Plan.Square == _plan.Square).Horses);
    private WorldPosition At => _wild.World.Places[One.Body];
    private bool Offers(string key) => _wild.Prompts.TryGetValue(One.Body, out var prompt) && prompt.Key == key;
    private string Notes => string.Join("\n", _wild.Infos.Concat(_wild.World.Notes).Concat(_wild.World.Warnings).TakeLast(40)) + "\n" + string.Join(", ", _wild.Lines);

    private void Beside(EntityId who, double metres = 2.4) => Put(who, Flat.Of(One.At).Along(One.Yaw + 90, metres));

    /// <summary>Somebody comes up to its height, quietly, and it comes down to them.</summary>
    private void ComesDown(EntityId who)
    {
        Put(who, _home.Along(0, 120));
        Assert.True(Until(() => _herds.All.Count == 1 && One.Aloft, 6), $"it doesn't fly\n{Notes}");
        Run(8);
        Put(who, _home.Along(0, 20), sneaks: true);
        Assert.True(Until(() => !One.Aloft, 60), $"it doesn't come down\n{Notes}");
        Run(2);
    }

    private void GetsOn(EntityId who)
    {
        Beside(who);
        var hands = _wild.Hands.Count;
        for (var meals = 0; meals < 12 && !Offers("prompt/get-on"); meals++)
        {
            Assert.True(Until(() => Offers("prompt/feed") || Offers("prompt/get-on"), 40), $"nobody may feed it\n{Notes}");
            if (Offers("prompt/get-on")) break;
            _wild.Prompts[One.Body].Accept(who);
            Assert.True(Until(() => !One.Eats, WildNumbers.EatsAnyway + 4), "it never ends its meal");
            // Each time they are seen to do it.
            Assert.Equal((hands + meals + 1, true), (_wild.Hands.Count, _wild.Hands[^1].Disposed));
            Beside(who);
        }
        Assert.True(Until(() => Offers("prompt/get-on"), 40), $"nobody may get on it\n{Notes}");
        Beside(who, 1.6);
        _wild.World.SeatBody = One.Body;
        Run(Dt);
        _wild.Prompts[One.Body].Accept(who);
        Assert.True(Until(() => One.Ride is { Bucks: true }, 6), $"they never sit on it\n{Notes}");
        // Up there nobody sees where they stood.
        _wild.Players.Remove(who);
    }

    private void Answers() => _wild.World.Input.Current = FakeWorld.Keys(_step + 1) with { Move = One.Ride?.Bucking.Sign ?? default };
    private void Nothing() => _wild.World.Input.Current = FakeWorld.Keys(_step + 1);
    private void Follows(EntityId who)
    {
        var at = _wild.World.Places[One.Body];
        _wild.Players[who] = new WildVisitor(who, who.Value, at, Away: true);
        _wild.World.Places[who] = at;
    }

    private SkyRide Ride => Assert.IsType<SkyRide>(One.Ride?.Run);

    private void Wins(EntityId who)
    {
        ComesDown(who);
        GetsOn(who);
        Assert.True(Until(() => One.Ride is { Run: SkyRide { Theirs: true } }, 80, () => { Answers(); Follows(who); }), $"they don't win it\n{Notes}");
    }

    [Fact]
    public void WhoComesInSightSeesItFlyAndNobodyCanDoAnythingWithItUpThere()
    {
        Put(Ann, _home.Along(0, 120));
        Assert.True(Until(() => _herds.All.Count == 1 && One.Aloft, 6), Notes);
        _wild.Shows.Clear();
        Run(40, () =>
        {
            Assert.True(One.Aloft);
            Assert.Null(_herds.SeenBy(Ann));
            Assert.Empty(_wild.Prompts);
        });
        // Nothing steers its hooves meanwhile, and it calls.
        Assert.Empty(_wild.Shows);
        Assert.True(At.Y > 15, $"{At.Y:0} m up");
        Assert.InRange(_wild.Sounds.Count, 1, 4);
        Assert.Empty(_wild.Told);
        Assert.Empty(_wild.World.Warnings);
    }

    [Fact]
    public void ItComesDownToWhoeverIsQuietAndLivesThereAsAnyOther()
    {
        ComesDown(Ann);
        Assert.InRange(Flat.Of(At).To(_home), 0, SkyNumbers.AtHome + 10);
        Assert.Equal(0, At.Y, 1);
        Assert.NotEmpty(_wild.Shows);
        Beside(Ann);
        Assert.True(Until(() => Offers("prompt/feed"), 10), Notes);
        Assert.NotNull(_herds.SeenBy(Ann));
        // As long as somebody is there it stays.
        Run(200, () => Assert.False(One.Aloft));
    }

    /// <summary>They run at it with a wild cry. It is off, and they read once where it has gone; the rest is a walk there.</summary>
    [Fact]
    public void FrightenedItFliesOffAndWhoeverDidItReadsWhereTo()
    {
        ComesDown(Ann);
        Beside(Ann);
        Assert.True(Until(() => Offers("prompt/feed"), 10), Notes);
        _wild.Prompts[One.Body].Accept(Ann);
        Assert.True(Until(() => !One.Eats, WildNumbers.EatsAnyway + 4));
        Run(3);
        var (trust, from) = (One.Bond.Trust, Flat.Of(At));
        Assert.True(trust > 0);
        Put(Ann, from.Along(0, 40));
        Run(1);
        var far = 40.0;
        Assert.True(Until(() => One.Aloft, 8, () => Put(Ann, from.Along(0, far = Math.Max(4, far - 8 * Dt)))), $"nothing frightens it\n{Notes}");
        Assert.Null(One.Meal);
        Assert.True(Until(() => !One.Aloft, 60), Notes);
        Assert.InRange(Flat.Of(At).To(from), WildWings.Life.Soars!.FleesLeast * 0.7, WildWings.Life.Soars!.FleesMost + 20);
        var line = Assert.Single(_wild.Told, told => told.Line.Key.StartsWith("wild/flew", StringComparison.Ordinal));
        Assert.Equal((Ann, "wild/flew-off"), (line.Player, line.Line.Key));
        Assert.Matches("^It flew off\\. Look for it about [0-9]+0 m [a-z-]+ of here, and sneak the last steps\\.$", line.Line.For(Ann));
        // What helps with a herd that ran is not said of it: it isn't where they look for it.
        Assert.Empty(_wild.Hasty);
        Assert.True(One.Bond.Trust < trust, "a fright costs trust");
        // They can go on there.
        Put(Ann, Flat.Of(At).Along(0, 30), sneaks: true);
        Run(20);
        Beside(Ann);
        Assert.True(Until(() => Offers("prompt/feed"), 30), Notes);
    }

    /// <summary>The one an admin has put there flies as far as any when it is frightened, or has lost its rider. It waits there for whoever goes after it.</summary>
    [Fact]
    public void OneFromTheCommandIsStillThereWhereItFlewTo()
    {
        Put(Ann, _home.Along(0, 2500));
        _ = _herds.Visit(Ann, 90, Mounts.Of(WildWings.Coat));
        HerdHorse? There() => _herds.All.SingleOrDefault(static herd => herd.Visits)?.Horses.SingleOrDefault();
        Assert.True(Until(() => There() is { Body.IsNone: false, Sky: not null }, 20), Notes);
        Run(3);
        // It goes its round there, to whichever side: so far nearer or farther than its home it may be at any moment.
        var sky = WildWings.Life.Soars!;
        var (home, round) = (Flat.Of(_herds.All.Single(static herd => herd.Visits).Home), sky.Wide + 30);
        Put(Ann, home.Along(0, sky.FleesMost + SkyNumbers.StaysFor - round));
        Run(10);
        Assert.True(There() is { Body.IsNone: false }, $"it is gone\n{Notes}");
        Put(Ann, home.Along(0, sky.FleesMost + SkyNumbers.StaysFor + round));
        Assert.True(Until(() => There() is null, 10), $"it never goes\n{Notes}");
    }

    [Fact]
    public void ABlowSendsItOffTooAndNoneEverTakesItsHealthInTheAir()
    {
        ComesDown(Ann);
        Assert.Equal(_wild.Rules.WildCanBeHurt, _herds.MayBeHit(One.Body, Ann));
        Assert.True(Until(() => One.Aloft, 2), Notes);
        Run(8);
        _herds.MayBeHit(One.Body, Ann);
        Assert.False(_herds.MayBeHit(One.Body, EntityId.None));
        Run(3, () => Assert.True(One.Aloft));
        Assert.True(Until(() => !One.Aloft, 60), Notes);
    }

    /// <summary>It is won: it is in the stable from that step on and lost to the wild, they have the reins, land it themselves, and it stays with them where it stands.</summary>
    [Fact]
    public void WonItIsInTheStableAtOnceAndGoesWithThemOnceTheyLand()
    {
        ComesDown(Ann);
        GetsOn(Ann);
        var (one, body) = (One, One.Body);
        Assert.False(_herds.HasUpThere(Ann));
        Assert.True(Until(() => _wild.Won.Count > 0, 80, () => { Answers(); Follows(Ann); }), Notes);
        var (player, horse, id) = Assert.Single(_wild.Won);
        Assert.Equal((Ann, one.Deal.Coat, one.Deal.Gifts, Guid.Empty), (player, horse.Coat, horse.Gifts, horse.Kept));
        Assert.Equal("wild/yours-up-there", _wild.Lines.Last());
        Assert.True(At.Y > 20);
        Assert.True(_herds.HasUpThere(Ann));
        Assert.Empty(_wild.TakenIn);
        // Whatever comes now: the wild has it no more.
        Assert.Empty(_wild.Notes.Horses(_plan, [WildWings.Coat]));
        // First it goes level by itself, and their bars of the taming stay until they have the reins.
        Assert.False(Ride.Theirs);
        Assert.NotNull(_herds.SeenBy(Ann));
        Assert.True(Until(() => Ride.Theirs, 5, () => { Nothing(); Follows(Ann); }));
        Assert.Null(_herds.SeenBy(Ann));
        Assert.Equal((one.Deal.Coat, 0.8), (_herds.FlownBy(Ann)!.Value.Coat, _herds.FlownBy(Ann)!.Value.Share));
        Run(20, () => { Nothing(); Follows(Ann); });
        Assert.True(At.Y > 5, "it comes down by itself");
        Assert.Single(_wild.Won);

        Assert.True(Until(() => _wild.TakenIn.Count > 0, 90, () =>
        {
            _wild.World.Input.Current = FakeWorld.Keys(_step + 1, _step % 60 < 3 ? PlayerInputButtons.Sneak : 0);
            // It is theirs down there too: no sign of a wild one again, and no music of a taming.
            Assert.NotEqual(body, _herds.SeenBy(Ann)?.Body);
            if (one.Ride is null) return;
            Assert.Null(_herds.Tune(Ann, 30));
            Assert.NotNull(_herds.FlownBy(Ann));
            Follows(Ann);
        }), $"they never land\n{Notes}");
        var taken = Assert.Single(_wild.TakenIn);
        Assert.Equal((id, false, body), (taken.Kept, taken.IsAloft, taken.Body));
        Assert.Equal(0, taken.At.Y, 1);
        Run(1);
        Assert.False(_herds.HasUpThere(Ann));
        // They may have come near another herd by now.
        Assert.Empty(_herds.All.Where(herd => herd.Plan.Square == _plan.Square).SelectMany(herd => herd.Horses));
        Assert.DoesNotContain(body, _herds.All.SelectMany(herd => herd.Horses).Select(horse => horse.Body));
        Assert.Equal(0, _wild.Held);
        Assert.Empty(_wild.World.Warnings);
    }

    /// <summary>The music hears of a taming from the first trust on, with each right answer up there, and of its end. It hears nothing where nobody has fed it, and nothing any more once they have the reins.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void TheMusicIsToldOfTheTamingAndHowItEnds(bool won)
    {
        List<TuneStage?> told = [];
        var rights = new List<int>();
        void Listens()
        {
            var now = _herds.Tune(Ann, 30);
            if (told.Count == 0 || told[^1] != now?.Stage) told.Add(now?.Stage);
            if (now is { Stage: TuneStage.SkyRide } up && (rights.Count == 0 || rights[^1] != up.Mood!.Value.Right)) rights.Add(up.Mood!.Value.Right);
            Assert.Null(_herds.Tune(Bob, 30));
        }
        _hears = Listens;
        ComesDown(Ann);
        Assert.Equal([null], told);
        GetsOn(Ann);
        var one = One;
        Assert.True(Until(() => won ? one.Ride is { Run: SkyRide { Theirs: true } } : one.Ride is null, 100, () =>
        {
            if (won) Answers();
            else Nothing();
            if (one.Ride is not null) Follows(Ann);
        }), Notes);
        // It flies off again, or waits for them to land; there is no music to either.
        Run(6);
        Assert.True(told.Count == 5, string.Join(' ', told.Select(t => t?.ToString() ?? "-")));
        Assert.Equal([null, TuneStage.SkyCall, TuneStage.SkyRide, won ? TuneStage.SkyWon : TuneStage.SkyLost, null], told);
        Assert.Equal(Enumerable.Range(0, rights.Count), rights);
        Assert.True(won ? rights.Count > 4 : rights.Count == 1, $"{rights.Count - 1} right answers");
    }

    /// <summary>Two came to it. While one of them is up there with it, and once it is theirs, the other can neither feed it, get on it, hit it nor win it.</summary>
    [Fact]
    public void WhileSomebodyIsUpThereWithItNobodyElseGetsAnythingOfIt()
    {
        ComesDown(Ann);
        Put(Bob, Flat.Of(One.At).Along(One.Yaw - 90, 9), sneaks: true);
        GetsOn(Ann);
        var body = One.Body;
        Assert.True(Until(() => _wild.TakenIn.Count > 0, 200, () =>
        {
            if (One.Ride is { } ride && !(ride.Run is SkyRide { Theirs: true })) Answers();
            else _wild.World.Input.Current = FakeWorld.Keys(_step + 1, _step % 60 < 3 ? PlayerInputButtons.Sneak : 0);
            if (One.Ride is not null) Follows(Ann);
            // Bob is wherever it is, as close as anybody gets.
            var at = _wild.World.Places[body];
            _wild.Players[Bob] = new WildVisitor(Bob, Bob.Value, at with { X = at.X + 1.5 });
            _wild.World.Places[Bob] = at with { X = at.X + 1.5 };
            Assert.False(_herds.MayBeHit(body, Bob));
            Assert.False(_herds.Carries(Bob));
            if (_wild.Prompts.TryGetValue(body, out var prompt)) prompt.Accept(Bob);
        }), Notes);
        Assert.Equal(Ann, Assert.Single(_wild.Won).Player);
        Assert.False(_herds.HasUpThere(Bob));
    }

    private void GetsOffInTheAir(HerdHorse one)
    {
        Assert.True(Until(() => one.Ride is null, 6, () =>
        {
            var step = _step % 20;
            _wild.World.Input.Current = FakeWorld.Keys(_step + 1, step is >= 5 and < 9 ? PlayerInputButtons.Sneak | (step == 7 ? PlayerInputButtons.Jump : 0) : 0);
        }), Notes);
    }

    /// <summary>They get off up there. Its body goes, and it comes to them later; nobody finds a wild one that is somebody's.</summary>
    [Fact]
    public void WhoGetsOffTheirNewOneInTheAirKeepsIt()
    {
        Wins(Ann);
        var (body, id) = (One.Body, Assert.Single(_wild.Won).Id);
        GetsOffInTheAir(One);
        var taken = Assert.Single(_wild.TakenIn);
        Assert.Equal((id, true), (taken.Kept, taken.IsAloft));
        Assert.DoesNotContain(body, _wild.Bodies);
        Assert.Empty(_herds.All.SelectMany(herd => herd.Horses));
        Run(5);
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>Something goes wrong as its body is taken away: it is theirs all the same, and nobody meets it in the wild.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatGoesWrongWithItsBodyDoesNotKeepItFromThem(bool disconnected)
    {
        Wins(Ann);
        var (body, id) = (One.Body, Assert.Single(_wild.Won).Id);
        _wild.RemoveTrips = static () => throw new InvalidOperationException("the game can't take it away");
        if (disconnected)
        {
            _wild.World.Characters.Remove(Ann);
            _wild.Players.Remove(Ann);
            Run(1);
            Assert.Empty(_wild.TakenIn);
        }
        else
        {
            GetsOffInTheAir(One);
            var taken = Assert.Single(_wild.TakenIn);
            Assert.Equal((id, true), (taken.Kept, taken.IsAloft));
        }
        var win = Assert.Single(_wild.Won);
        Assert.Equal((Ann, body, id), (win.Player, win.Horse.Body, win.Id));
        Assert.Empty(_herds.All.SelectMany(herd => herd.Horses));
        Assert.Contains(_wild.World.Warnings, line => line.Contains("the game can't take it away"));
    }

    /// <summary>They come down with one that isn't in their stable any more: they read that, and not that it waits for them at home.</summary>
    [Theory]
    [InlineData("stable/not-here", "stable/not-here")]
    [InlineData("horse/no-room", "horse/at-home")]
    public void WhenItCannotStayWithThemTheyReadWhatIsTrue(string answer, string reads)
    {
        Wins(Ann);
        var (one, body) = (One, One.Body);
        _wild.Answer = StableReply.No(answer);
        Assert.True(Until(() => _wild.TakenIn.Count > 0, 90, () =>
        {
            _wild.World.Input.Current = FakeWorld.Keys(_step + 1, _step % 60 < 3 ? PlayerInputButtons.Sneak : 0);
            if (one.Ride is not null) Follows(Ann);
        }), $"they never land\n{Notes}");
        Run(1);
        Assert.Equal(reads, _wild.Lines.Last());
        Assert.DoesNotContain(body, _wild.Bodies);
        Assert.Single(_wild.TakenIn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItsRiderIsGoneAllAtOnce(bool won)
    {
        if (won) Wins(Ann);
        else
        {
            ComesDown(Ann);
            GetsOn(Ann);
            Run(12, () => { Answers(); Follows(Ann); });
        }
        var (body, kept) = (One.Body, One.Kept);
        Assert.True(At.Y > 20, Notes);
        _wild.World.Characters.Remove(Ann);
        _wild.Players.Remove(Ann);
        Put(Bob, _home.Along(0, 100));
        if (won)
        {
            // The stable already has it. A departed player cannot receive another handover.
            Assert.True(Until(() => !_wild.Bodies.Contains(body), 1), Notes);
            var win = Assert.Single(_wild.Won);
            Assert.Equal((Ann, body), (win.Player, win.Horse.Body));
            Assert.Equal(win.Id, kept);
            Assert.Empty(_wild.TakenIn);
            Assert.False(_herds.HasUpThere(Ann));
        }
        else
        {
            // It flies on by itself, and is as wild as it was.
            Assert.True(Until(() => One.Ride is null, 1), Notes);
            Run(10, () => Assert.True(One.Aloft || At.Y < 1));
            Assert.Contains(body, _wild.Bodies);
            Assert.Empty(_wild.Won);
            Assert.Empty(_wild.TakenIn);
            Put(Bob, _home.Along(0, 25));
            Assert.True(Until(() => !One.Aloft, 90), Notes);
            Assert.Equal(0, At.Y, 1);
        }
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>The game takes the body away while they fly it as theirs: it is in the stable, and the wild gets no other one for it.</summary>
    [Fact]
    public void ItsBodyIsLostAfterTheWin()
    {
        Wins(Ann);
        var body = One.Body;
        _wild.World.Gone.Add(body);
        Run(8);
        Assert.Empty(_herds.All.SelectMany(herd => herd.Horses));
        Assert.Empty(_wild.Bodies);
        Assert.Single(_wild.Won);
        // It comes to them by itself, as one that they got off up there.
        Assert.True(Assert.Single(_wild.TakenIn).IsAloft);
        Assert.Equal(0, _wild.Held);
    }

    [Fact]
    public void WhoLosesItIsCarriedDownAndToldAndItFliesOffAgain()
    {
        ComesDown(Ann);
        GetsOn(Ann);
        var one = One;
        Assert.True(Until(() => _wild.Lines.Contains("wild/carries-down"), 60, () => { Nothing(); Follows(Ann); }), Notes);
        Assert.True(At.Y > 20);
        Assert.True(Until(() => one.Ride is null, 40, () => { Nothing(); if (one.Ride is not null) Follows(Ann); }), Notes);
        Assert.Equal(0, At.Y, 1);
        Assert.Equal("wild/threw", _wild.Lines.Last());
        Put(Ann, Flat.Of(At).Along(90, 2));
        Assert.True(Until(() => one.Aloft, 3), Notes);
        Assert.True(Until(() => _wild.Lines.Last() == "wild/flew-off", 10), Notes);
        Assert.Empty(_wild.Won);
        Assert.Empty(_wild.Harmed);
        Assert.Contains(one, _herds.All.SelectMany(herd => herd.Horses));
    }

    /// <summary>In their stable there is no place any more as they win it: it comes down with them, waits, and can be taken along later.</summary>
    [Fact]
    public void WithoutAStallItIsWonOnTheGroundLikeAnyOther()
    {
        ComesDown(Ann);
        GetsOn(Ann);
        (_wild.Room, _wild.Answer) = (StableReply.No("stable/full"), StableReply.No("stable/full"));
        var one = One;
        Assert.True(Until(() => Ride.Theirs, 80, () => { Answers(); Follows(Ann); }), Notes);
        Assert.True(Until(() => _wild.TakenIn.Count > 0, 90, () =>
        {
            _wild.World.Input.Current = FakeWorld.Keys(_step + 1, _step % 60 < 3 ? PlayerInputButtons.Sneak : 0);
            if (one.Ride is not null) Follows(Ann);
        }), Notes);
        Assert.Equal(Guid.Empty, Assert.Single(_wild.TakenIn).Kept);
        Assert.Contains(one, _herds.All.SelectMany(herd => herd.Horses));
        (_wild.Room, _wild.Answer) = (StableReply.Done(""), StableReply.Done("stable/tamed"));
        Beside(Ann);
        Assert.True(Until(() => Offers("prompt/take-along"), 20), Notes);
        _wild.Prompts[one.Body].Accept(Ann);
        Run(1);
        Assert.Equal(2, _wild.TakenIn.Count);
        Assert.Empty(_herds.All.SelectMany(herd => herd.Horses));
    }

    /// <summary>It can't stay with them where they came down with it. It is in their stable all the same, and never a wild one again.</summary>
    [Fact]
    public void WhereItCanNotStayWithThemItWaitsInTheStable()
    {
        Wins(Ann);
        _wild.Answer = StableReply.No("horse/busy");
        var one = One;
        Assert.True(Until(() => _wild.TakenIn.Count > 0, 90, () =>
        {
            _wild.World.Input.Current = FakeWorld.Keys(_step + 1, _step % 60 < 3 ? PlayerInputButtons.Sneak : 0);
            if (one.Ride is not null) Follows(Ann);
        }), Notes);
        Run(1);
        Assert.Equal("horse/at-home", _wild.Lines.Last());
        Assert.Empty(_wild.Bodies);
        Assert.Empty(_herds.All.SelectMany(herd => herd.Horses));
    }

    /// <summary>Where nothing of ours can fly it is a horse with wings: it grazes, runs and bucks on its place.</summary>
    [Fact]
    public void WhereNothingCanFlyItLivesAsAHorse()
    {
        _wild.HasWings = false;
        Put(Ann, _home.Along(0, 60));
        Assert.True(Until(() => _wild.Bodies.Count == 1, 6));
        Run(20, () => Assert.False(One.Aloft));
        Assert.NotEmpty(_wild.Shows);
        Put(Ann, _home.Along(0, 20), sneaks: true);
        Run(5);
        GetsOn(Ann);
        Assert.Null(One.Ride!.Run);
        var one = One;
        Assert.True(Until(() => one.Ride is null, 80, () => { Answers(); Beside(Ann, 1); }), Notes);
        Assert.Single(_wild.TakenIn);
        Assert.Empty(_wild.Won);
    }

    [Fact]
    public void TheWorldEndsWhileItIsUp()
    {
        Wins(Ann);
        _herds.Reset();
        Assert.Empty(_wild.Bodies);
        Assert.Single(_wild.Won);
        for (var i = 0; i < 90; i++) _wild.World.StepMoves();
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>Tamed while someone stays beyond sight of its home, the next one comes after its days away and /horse find does not send anybody to an empty meadow.</summary>
    [Fact]
    public void AfterItsDaysAwayANewOneComesWhileSomebodyStaysNear()
    {
        _wild.LikedBy = (at, life) => HerdSquare.Of(at, life.Map) == _plan.Square ? 1 : 0;
        Wins(Ann);
        Put(Bob, _home.Along(180, 125));
        var (first, body) = (One, One.Body);
        Assert.True(Until(() => first.Ride is null, 6, () =>
        {
            var step = _step % 20;
            _wild.World.Input.Current = FakeWorld.Keys(_step + 1, step is >= 5 and < 9 ? PlayerInputButtons.Sneak | (step == 7 ? PlayerInputButtons.Jump : 0) : 0);
        }), Notes);
        _wild.Players.Remove(Ann);
        Run(2);
        var herd = Assert.Single(_herds.Herds, h => h.Plan.Square == _plan.Square);
        Assert.Empty(herd.Horses);
        Assert.Empty(_wild.Bodies);

        // One day short: the book and the meadow both wait.
        for (var day = 1; day < WildWings.Life.DaysUntilNext; day++) _wild.Notes.Morning();
        Run(3);
        Assert.Same(herd, Assert.Single(_herds.Herds, h => h.Plan.Square == _plan.Square));
        Assert.Empty(herd.Horses);
        var wait = _herds.Seek(Bob, _wild.Players[Bob].At, Mounts.Winged).Then;
        Assert.True(Until(() => wait.IsCompleted, 5));
        Assert.Equal(["admin/find-back-tomorrow"], wait.Result.Select(line => line.Key));
        Assert.Empty(_wild.Pins);

        // On the return day while somebody watches the meadow, nothing pops in before their eyes.
        Put(Bob, _home.Along(180, 80));
        _wild.Notes.Morning();
        Run(3);
        Assert.Empty(herd.Horses);
        Assert.Empty(_wild.Bodies);

        // Once nobody sees the meadow (still within GoBeyond so the old herd stays loaded), the replacement comes and matches /horse find.
        Put(Bob, _home.Along(180, 125));
        var found = _herds.Seek(Bob, _wild.Players[Bob].At, Mounts.Winged).Then;
        Assert.True(Until(() => found.IsCompleted, 5));
        Assert.Equal(herd.Home, _wild.Pins[Bob].At);
        Assert.True(Until(() => herd.Horses.Count == 1 && !herd.Horses[0].Body.IsNone && herd.Horses[0].Aloft, 10), Notes);
        Assert.Same(herd, Assert.Single(_herds.Herds, h => h.Plan.Square == _plan.Square));
        Assert.Equal((first.Deal.Place, first.Deal.Turn + 1, WildWings.Coat), (herd.Horses[0].Deal.Place, herd.Horses[0].Deal.Turn, herd.Horses[0].Deal.Coat));
        Assert.NotEqual(body, herd.Horses[0].Body);
    }
}
