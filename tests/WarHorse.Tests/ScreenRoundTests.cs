// SPDX-License-Identifier: MIT
// What only a player's own screen shows runs in a round of its own beside the game (ScreenRound): off both of the game's threads, never waited for, and nothing of it is left when a world ends in the middle of one.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class ScreenRoundTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);
    private static readonly EntityId She = new(500);
    private static readonly WorldPosition Feet = new(1000, 100, 2000);

    private static int Me => Environment.CurrentManagedThreadId;
    private static void Until(Func<bool> it) => Assert.True(SpinWait.SpinUntil(it, Soon));

    /// <summary>A player's game: one who hosts has the server's world beside their own, one who has joined only their own.</summary>
    private sealed class Game : IDisposable
    {
        internal readonly KilnHarness Kiln;
        internal readonly ModHandle Mod;
        internal readonly Beside Beside = new("test-screen");
        /// <summary>The game's threads: the one that draws and steps this player's own world, and the one of the server's.</summary>
        internal readonly int Main, World;

        internal Game(HarnessSide side)
        {
            Kiln = new(new KilnHarnessOptions { Side = side });
            Mod = Kiln.Load<StandMod>(new ModManifest(HorseKinds.ModId));
            Kiln.Step();
            Kiln.As(Mod, () => { Beside.Begins(Mod.Context); return 0; });
            Main = OnMain(() => Me);
            World = Kiln.Run(() => Me);
        }

        internal T OnMain<T>(Func<T> work)
        {
            T made = default!;
            Kiln.OnMainThread(() => made = work());     // not As: that is the server's tick
            return made;
        }

        internal void OnMain(Action work) => OnMain(() => { work(); return 0; });

        public void Dispose()
        {
            Beside.Ends();
            Kiln.Dispose();
        }
    }

    private static ScreenRound Round(Game game, params Action[] jobs) => new(game.Beside, () => game.Mod.Context.Log, [.. jobs.Select((job, i) => ScreenRound.Job($"Job {i} of ScreenRoundTests", () => game.Mod.Context.Log, job))]);

    [Theory]
    [InlineData(HarnessSide.HostingClient)]
    [InlineData(HarnessSide.JoinedClient)]
    public void ItRunsOffTheGamesThreadsOneJobAfterTheOther(HarnessSide side)
    {
        using Game game = new(side);
        Assert.Equal(side == HarnessSide.JoinedClient, game.Main == game.World);
        ConcurrentQueue<(int Job, int Thread)> ran = new();
        var round = Round(game, () => ran.Enqueue((0, Me)), () => ran.Enqueue((1, Me)), () => ran.Enqueue((2, Me)));
        for (var i = 1; i <= 20; i++)
        {
            game.OnMain(() => round.Step(1 / 60.0));
            Until(() => ran.Count == 3 * i);
            // The next step may come before the round is back with that; it gives one as soon as it is.
            Until(() => game.OnMain(() => Back(round)));
        }
        Assert.Equal(Enumerable.Repeat(new[] { 0, 1, 2 }, 20).SelectMany(r => r), ran.Select(r => r.Job));
        Assert.DoesNotContain(ran, r => r.Thread == game.Main || r.Thread == game.World);
    }

    private static bool Back(ScreenRound round) => typeof(ScreenRound).GetField("_errand", Any)!.GetValue(round) is Errand { Done: true } or Errand { Free: true };

    [Fact]
    public void OneThatIsNotBackIsNotWaitedForAndNoTimeIsLost()
    {
        using Game game = new(HarnessSide.HostingClient);
        using SemaphoreSlim may = new(0);
        ConcurrentQueue<double> passed = new();
        ScreenRound? round = null;
        round = Round(game, () => { passed.Enqueue(round!.Seconds); may.Wait(Soon); });
        game.OnMain(() => round.Step(0.25));
        Until(() => passed.Count == 1);
        // It hangs; ten steps of the game go on, and give none.
        for (var i = 0; i < 10; i++) game.OnMain(() => round.Step(0.5));
        Assert.Equal(new[] { 0.25 }, passed.ToArray());
        may.Release();
        Until(() => Back(round));
        game.OnMain(() => round.Step(0.75));
        Until(() => passed.Count == 2);
        may.Release();
        Assert.Equal(new[] { 0.25, 5.75 }, passed.ToArray());
    }

    [Theory]
    [InlineData(HarnessSide.HostingClient)]
    [InlineData(HarnessSide.JoinedClient)]
    public void WhereKilnHasNoTasksItRunsInTheStep(HarnessSide side)
    {
        using Game game = new(side);
        game.Kiln.Capabilities.Override(Beside.Capability, false);
        List<(double Seconds, int Thread)> ran = [];
        ScreenRound? round = null;
        round = Round(game, () => ran.Add((round!.Seconds, Me)), () => ran.Add((round!.Seconds, Me)));
        for (var i = 1; i <= 5; i++)
        {
            game.OnMain(() => round.Step(i));
            Assert.Equal(2 * i, ran.Count);     // done when the step is
        }
        Assert.Equal([.. new[] { 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 }.Select(s => ((double)s, game.Main))], ran);
        // And the end of a world is the same as ever: at once.
        var ends = 0;
        game.OnMain(() => round.Leaves(() => ends = Me));
        Assert.Equal(game.Main, ends);
        game.OnMain(() => round.Step(6));
        Assert.Equal(12, ran.Count);
    }

    [Fact]
    public void AJobThatGoesWrongTakesNoOtherWithIt()
    {
        using Game game = new(HarnessSide.JoinedClient);
        var (first, last) = (0, 0);
        var round = Round(game, () => Interlocked.Increment(ref first), () => throw new InvalidOperationException("no"), () => Interlocked.Increment(ref last));
        for (var i = 1; i <= 5; i++)
        {
            game.OnMain(() => round.Step(1 / 60.0));
            Until(() => Volatile.Read(ref last) == i && Back(round));
        }
        Assert.Equal(5, first);
        Assert.Single(game.Kiln.LogsOf(game.Mod), line => line.Level == LogLevel.Error);
    }

    [Theory]
    [InlineData(HarnessSide.HostingClient)]
    [InlineData(HarnessSide.JoinedClient)]
    public void LeavingTheWorldInTheMiddleOfARoundLeavesNothing(HarnessSide side)
    {
        using Game game = new(side);
        using ManualResetEventSlim began = new(), may = new();
        ConcurrentDictionary<string, int> shown = new();
        var hangs = true;
        var round = Round(game,
            () => { began.Set(); if (hangs) may.Wait(Soon); shown["fire"] = Me; },
            () => shown["dust"] = Me);
        game.OnMain(() => round.Step(1 / 60.0));
        Assert.True(began.Wait(Soon));

        // The job hangs for longer than the game waits: it isn't held up, and what the job still shows is taken away as the round's last act.
        var ended = 0;
        var took = Stopwatch.StartNew();
        game.OnMain(() => round.Leaves(() => { shown.Clear(); Volatile.Write(ref ended, Me); }));
        Assert.True(took.Elapsed < Soon / 2, $"{took.Elapsed}");
        Assert.Equal(0, Volatile.Read(ref ended));
        game.Kiln.LeaveWorld();
        may.Set();
        Until(() => Volatile.Read(ref ended) != 0);
        Assert.NotEqual(game.Main, ended);
        Thread.Sleep(20);
        Assert.Empty(shown);

        // The next world has a round of its own, and as nothing hangs its end is done on the thread that says so.
        hangs = false;
        game.Kiln.EnterWorld();
        game.OnMain(() => round.Step(1 / 60.0));
        Until(() => shown.Count == 2 && Back(round));
        Assert.DoesNotContain(shown.Values, thread => thread == game.Main || thread == game.World);
        game.OnMain(() => round.Leaves(() => { shown.Clear(); ended = Me; }));
        Assert.Equal(game.Main, ended);
        Assert.Empty(shown);
    }

    /// <summary>The same at every moment of a round there is: whatever it was at, once the world has been left nothing is there, and nothing comes.</summary>
    [Fact]
    public void AtWhateverMomentTheWorldIsLeftNothingIsLeftBehind()
    {
        using Game game = new(HarnessSide.HostingClient);
        ConcurrentDictionary<int, int> shown = new();
        var (inside, both, rounds) = (0, 0, 0);
        Action Shows(int what) => () =>
        {
            if (Interlocked.Increment(ref inside) != 1) Interlocked.Increment(ref both);
            shown[what] = what;
            Thread.SpinWait(what * 50);
            Interlocked.Decrement(ref inside);
        };
        var round = Round(game, [() => Interlocked.Increment(ref rounds), .. Enumerable.Range(1, 8).Select(Shows)]);
        for (var i = 0; i < 400; i++)
        {
            game.OnMain(() => round.Step(1 / 60.0));
            Thread.SpinWait(i * 20);
            game.OnMain(() => round.Leaves(() =>
            {
                if (Interlocked.Increment(ref inside) != 1) Interlocked.Increment(ref both);
                shown.Clear();
                Interlocked.Decrement(ref inside);
            }));
            Assert.Empty(shown);
        }
        Assert.Equal(0, both);          // whoever ends it and whoever shows it never were at it together
        Assert.InRange(rounds, 1, 400);
        // And it goes on after all that.
        game.OnMain(() => round.Step(1 / 60.0));
        Until(() => shown.Count == 8);
        Assert.True(game.Beside.Runs);
    }

    // ---------------------------------------------------------------------------------------------------- the mod's own round

    /// <summary>All jobs of the mod that there are, each with the thread it ran on.</summary>
    private static (ScreenRound Round, ConcurrentDictionary<string, int> Ran) OfTheMod(Game game)
    {
        WarHorseMod horse = new();
        typeof(Mod).GetProperty(nameof(Mod.Context), Any)!.SetValue(horse, game.Mod.Context);
        var round = (ScreenRound)typeof(WarHorseMod).GetMethod("Round", Any)!.Invoke(horse, null)!;
        typeof(WarHorseMod).GetField("_round", Any)!.SetValue(horse, round);
        typeof(ScreenRound).GetField("_beside", Any)!.SetValue(round, game.Beside);
        ConcurrentDictionary<string, int> ran = new();
        var jobs = ((Alone Alone, Action Does)[])typeof(ScreenRound).GetField("_jobs", Any)!.GetValue(round)!;
        for (var i = 0; i < jobs.Length; i++)
        {
            var (alone, does) = jobs[i];
            jobs[i].Does = () => { does(); ran[alone.What] = Me; };
        }
        typeof(Errand).GetFields(Any).Single(f => f.FieldType == typeof(Beside)).SetValue(typeof(ScreenRound).GetField("_errand", Any)!.GetValue(round), game.Beside);
        return (round, ran);
    }

    [Theory]
    [InlineData(HarnessSide.HostingClient)]
    [InlineData(HarnessSide.JoinedClient)]
    public void EveryJobOfTheModsScreenRunsBesideTheGame(HarnessSide side)
    {
        using Game game = new(side);
        game.Kiln.As(game.Mod, () => DragonShows.Attach(game.Mod.Context.Log));
        try
        {
            var (round, ran) = OfTheMod(game);
            var jobs = ((Alone, Action)[])typeof(ScreenRound).GetField("_jobs", Any)!.GetValue(round)!;
            game.OnMain(() => round.Step(1 / 60.0));
            Until(() => ran.Count == jobs.Length);
            Assert.True(jobs.Length >= 26, $"{jobs.Length}");
            Assert.DoesNotContain(ran, r => r.Value == game.Main || r.Value == game.World);
            game.OnMain(() => round.Leaves(DragonShows.EndShown));
        }
        finally { game.Kiln.As(game.Mod, DragonShows.Detach); }
        Assert.DoesNotContain(game.Kiln.LogsOf(game.Mod), line => line.Level == LogLevel.Error);
    }

    /// <summary>What a server says of a dragon, on and on, while the round draws her and the main thread moves the view; and now and then the world is left in the middle of it.</summary>
    [Fact]
    public void TheServersWordsMayComeWhileARoundRuns()
    {
        using Game game = new(HarnessSide.HostingClient);
        game.Kiln.As(game.Mod, () => DragonShows.Attach(game.Mod.Context.Log));
        try
        {
            var (round, ran) = OfTheMod(game);
            T Of<T>(string field) => (T)typeof(DragonShows).GetField(field, Any)!.GetValue(null)!;
            var feels = Of<DragonFeels>("_feels");
            var breaths = Of<DragonBreaths>("_breaths");
            var burns = Of<DragonBreaths>("_burns");
            var (charges, night, trees, clouds) = (Of<DragonCharges>("_charges"), Of<NightShow>("_night"), Of<TreesSeen>("_trees"), Of<DragonClouds>("_clouds"));
            var (burnt, strips) = (Of<BurntSeen>("_burntSeen"), Of<WildStrips>("_strips"));
            var hears = typeof(DragonShows).GetMethod("Hear", Any, [typeof(DragonFeltWord), typeof(bool)])!.CreateDelegate<Action<DragonFeltWord, bool>>();
            var steps = typeof(DragonShows).GetMethod("OnStep", Any)!.CreateDelegate<TickHandler>();
            var left = typeof(DragonShows).GetMethod("Leaves", Any)!.CreateDelegate<Action>();
            DragonShows.Fight(near: true, saddled: false);

            using CancellationTokenSource over = new();
            Exception? wrong = null;
            // The server's own words come on whatever thread Kiln has for them.
            Thread words = new(() =>
            {
                try
                {
                    var all = Enum.GetValues<DragonDoes>();
                    for (var i = 0; !over.IsCancellationRequested; i++)
                    {
                        var phase = (DragonPhase)(i / all.Length % 3);
                        hears(new DragonFeltWord(all[i % all.Length], phase, She, Feet, Vector3.UnitX, 1, DragonNumbers.MadeAt) { Seconds = 1, Far = 10 }, i % 5 == 0);
                        DragonBreathWord breath = new(She, phase, 2, 30, Feet with { Y = 110 }, Vector3.Normalize(new(1, -0.3f, 0)), null, DragonNumbers.MadeAt);
                        breaths.Hear(breath);
                        burns.Hear(breath);
                        charges.Hear(new(She, phase, 0.5f));
                        night.Hear(new DragonChargeWord(She, phase, 0.5f));
                        feels.Hear(new DragonStruckWord(Feet, Vector3.UnitY, 1, i % 2 == 0));
                        feels.Hear(new DragonLandedWord(She, DragonDoes.Tail, Vector3.UnitX, 0.3f, false));
                        trees.Hear(new(Feet, Vector3.UnitX, 1, 0.1f));
                        clouds.Hear(new(She, Feet, 0.4f, 1, [0, 0, 0, 0, 0, 0, 0]));
                        burnt.Hear(new(i % 7 == 0, [], [i % 3]));
                        strips.Hear(new(Feet, Quaternion.Identity, 2));
                        HarpoonsSeen.Hear(new HarpoonView((byte)(i % 2), new(71), new(72), She, Feet, 0.7f) { Does = ThrowerDoes.Loaded, Chained = i % 3 == 0 ? ChainDoes.Flies : ChainDoes.Holds, Shot = (ushort)i, Taken = true, Own = i % 4 == 0, Over = i % 11 == 0 });
                        // Far more than any server says, but not so much that nobody comes to anything else.
                        if (i % 20 == 0) Thread.Sleep(1);
                    }
                }
                catch (Exception e) { wrong = e; }
            });
            // One of the game's job threads, as it draws the harpoons.
            Thread draws = new(() =>
            {
                try
                {
                    while (!over.IsCancellationRequested)
                        foreach (var one in HarpoonsSeen.All)
                            if (one.Drawn(HarpoonsSeen.Now, null) is { } drawn && !float.IsFinite(drawn.Long)) throw new InvalidOperationException("a chain without an end");
                }
                catch (Exception e) { wrong = e; }
            });
            words.Start();
            draws.Start();
            var goes = Stopwatch.StartNew();
            var rounds = 0;
            for (var i = 1; goes.Elapsed.TotalSeconds < 3; i++)
            {
                game.OnMain(() =>
                {
                    steps(default);
                    if (Back(round)) rounds++;
                    round.Step(1 / 60.0);
                });
                if (i % 40 == 0)
                    game.OnMain(() =>
                    {
                        left();
                        round.Leaves(DragonShows.LeftShown);
                    });
            }
            over.Cancel();
            Assert.True(words.Join(Soon) && draws.Join(Soon));
            Assert.Null(wrong);
            Assert.True(rounds > 20, $"{rounds}");
            Assert.True(ran.Count >= 26, $"{ran.Count}");
            game.OnMain(() => round.Leaves(DragonShows.EndShown));
            HarpoonsSeen.Forgets();
        }
        finally
        {
            DragonShows.Fight(near: false, saddled: false);
            game.Kiln.As(game.Mod, DragonShows.Detach);
        }
        Assert.Empty(game.Kiln.LogsOf(game.Mod).Where(line => line.Level == LogLevel.Error).Select(line => line.ToString()));
    }

    // ------------------------------------------------------------------------------------------- what the game's own threads touch

    [Fact]
    public void TheGamesThreadsNeverWaitLongForWhatTheRoundHolds()
    {
        Lock gate = new();
        Assert.True(Briefly.Enter(gate));
        gate.Exit();
        using ManualResetEventSlim held = new(), may = new();
        Thread round = new(() => { lock (gate) { held.Set(); may.Wait(Soon); } });
        round.Start();
        Assert.True(held.Wait(Soon));
        var took = Stopwatch.StartNew();
        Assert.False(Briefly.Enter(gate));
        Assert.True(took.ElapsedMilliseconds < 1000, $"{took.Elapsed}");
        may.Set();
        Assert.True(round.Join(Soon));
        Assert.True(Briefly.Enter(gate));
        gate.Exit();
    }

    [Fact]
    public void AChainTheRoundIsAtIsDrawnAsItWas()
    {
        using ManualResetEventSlim held = new(), may = new();
        var hangs = false;
        ChainPicture picture = new((_, _) =>
        {
            if (Volatile.Read(ref hangs)) { held.Set(); may.Wait(Soon); }
            return Feet with { Z = Feet.Z + 20 };
        });
        picture.Hears(new HarpoonView(0, new(71), new(72), She, Feet, 0) { Does = ThrowerDoes.Loaded, Chained = ChainDoes.Holds, Taken = true }, 10);
        Assert.Null(new ChainPicture((_, _) => null).Drawn(10, null));
        var before = picture.Drawn(10.1, null);
        Assert.NotNull(before);
        Volatile.Write(ref hangs, true);
        Thread round = new(() => picture.Of(10.2));
        round.Start();
        Assert.True(held.Wait(Soon));
        Assert.Equal(before, picture.Drawn(10.2, null));
        may.Set();
        Assert.True(round.Join(Soon));
        Volatile.Write(ref hangs, false);
        Assert.NotNull(picture.Drawn(10.3, null));
        // It is gone, and so is what was drawn last.
        picture.Forgets();
        Assert.Null(picture.Drawn(10.4, null));
    }
}
