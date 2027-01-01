// SPDX-License-Identifier: MIT
// 26 December, a player's game: the stick was read in the handler that Kiln calls with a player's keys. Kiln refuses that, and after five times it took the whole handler away: no fire of one's own dragon,
// no keys of the trap, no skipping, until the game was started again. Nothing here had seen it, because the double of the stick answered everywhere. This one asks Kiln itself whether it may.
using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class KeysAloneTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);

    /// <summary>A player's stick that is as strict as the game's: Kiln's own reading comes first, and throws where it may not be done.</summary>
    private sealed class StrictStick : IMoveStick
    {
        internal Vector2? Pushed;
        internal volatile int Reads, Opened;

        public Vector2? Read()
        {
            _ = WorldConcurrent.Open(new EntityId(1), WorldKind.Client);
            Interlocked.Increment(ref Reads);
            return Pushed;
        }

        internal IMoveStick Opens()
        {
            Interlocked.Increment(ref Opened);
            return this;
        }
    }

    /// <summary>A player who hosts: their game's main thread runs beside the server's tick.</summary>
    private static (KilnHarness Kiln, ModHandle Mod) Game()
    {
        KilnHarness kiln = new(new KilnHarnessOptions { Side = HarnessSide.HostingClient });
        var mod = kiln.Load<StandMod>(new ModManifest(HorseKinds.ModId));
        kiln.Step();
        return (kiln, mod);
    }

    private static T OnMain<T>(KilnHarness kiln, ModHandle mod, Func<T> work)
    {
        T made = default!;
        kiln.OnMainThread(() => made = kiln.As(mod, work));
        return made;
    }

    [Fact]
    public void KilnRefusesTheStickWhereAPlayersKeysAreHandled()
    {
        var (kiln, mod) = Game();
        using var _ = kiln;
        StrictStick stick = new() { Pushed = new(0, 1) };
        Exception? Tried() { try { stick.Read(); return null; } catch (Exception e) { return e; } }

        Exception? main = null, raw = null;
        kiln.OnMainThread(() => main = Tried());
        Thread thread = new(() => raw = Tried());
        thread.Start();
        thread.Join();
        Assert.All([main, raw], e => Assert.Contains("works inside a Kiln task or on the tick", Assert.IsType<InvalidOperationException>(e).Message));

        var task = kiln.As(mod, () => mod.Context.Tasks.Run("reads", async ctx => { stick.Read(); await Task.Delay(1, ctx.Cancellation); stick.Read(); }));
        kiln.Tasks.Settle();
        Assert.Equal((KilnTaskState.Completed, 2), (task.State, stick.Reads));
    }

    [Fact]
    public void WhoeverWishesForTheStickNeverReadsItThemselves()
    {
        var (kiln, mod) = Game();
        using var _ = kiln;
        var (now, world) = (1000L, 1u);
        StrictStick stick = new() { Pushed = new(-1, 0) };
        WishedStick wished = new(stick.Opens, reads => mod.Context.Tasks.Run("ride-stick", ctx => reads(ctx.Cancellation)), () => Volatile.Read(ref world), () => Interlocked.Read(ref now));
        Vector2? Now() => OnMain(kiln, mod, wished.Now);
        void Until(Func<bool> there) => Assert.True(SpinWait.SpinUntil(there, Soon));

        // The first wish knows nothing yet, and says so.
        Assert.False(wished.Known);
        Assert.Null(Now());
        Until(() => Now() == new Vector2(-1, 0));
        Assert.True(wished.Known);
        Assert.Equal(1, stick.Opened);

        // Whatever is pushed next is there with the next reading.
        stick.Pushed = new(0, 1);
        Until(() => Now() == new Vector2(0, 1));

        // It can't be read any more: what was seen last counts for a moment, and then no key stays lit.
        stick.Pushed = null;
        var read = stick.Reads;
        Until(() => stick.Reads > read + 1);
        Assert.Equal(new Vector2(0, 1), Now());
        Interlocked.Add(ref now, WishedStick.Stale + 1);
        Assert.Null(Now());
        stick.Pushed = new(1, 0);
        Until(() => Now() == new Vector2(1, 0));

        // Nobody wishes for it any more: the task ends by itself, and the next ride begins another.
        Interlocked.Add(ref now, WishedStick.EndsAfter);
        Until(() => kiln.Tasks.Live == 0);
        read = stick.Reads;
        Thread.Sleep(5 * WishedStick.Every);
        Assert.Equal(read, stick.Reads);
        Assert.Null(Now());
        Until(() => Now() is not null);
        Assert.Equal(2, stick.Opened);

        // Another world: that one ends too, and what was seen in the last one is forgotten.
        Volatile.Write(ref world, 2);
        Until(() => { Now(); return stick.Opened == 3; });
        Until(() => Now() is not null);

        // The mod goes.
        OnMain(kiln, mod, () => { wished.Ends(); return 0; });
        Until(() => kiln.Tasks.Live == 0);
        Assert.DoesNotContain("neither", kiln.DumpLogs());
    }

    [Fact]
    public void AGameWithoutAStickIsAskedOnce()
    {
        var (kiln, mod) = Game();
        using var _ = kiln;
        var asked = 0;
        WishedStick wished = new(() => { Interlocked.Increment(ref asked); return null; }, reads => mod.Context.Tasks.Run("ride-stick", ctx => reads(ctx.Cancellation)), static () => 1);
        for (var i = 0; i < 5; i++)
        {
            Assert.Null(OnMain(kiln, mod, wished.Now));
            Assert.True(SpinWait.SpinUntil(() => kiln.Tasks.Live == 0, Soon));
        }
        Assert.Equal((1, false), (asked, wished.Known));
    }

    [Fact]
    public void AReadingThatFailsIsLeftAloneForAWhile()
    {
        var (kiln, mod) = Game();
        using var _ = kiln;
        var (now, opened) = (1000L, 0);
        WishedStick wished = new(() => { Interlocked.Increment(ref opened); throw new InvalidOperationException("no stick today"); },
            reads => mod.Context.Tasks.Run("ride-stick", ctx => reads(ctx.Cancellation)), static () => 1, () => Interlocked.Read(ref now));
        void Asks()
        {
            for (var i = 0; i < 5; i++)
            {
                Assert.Null(OnMain(kiln, mod, wished.Now));
                Assert.True(SpinWait.SpinUntil(() => kiln.Tasks.Live == 0, Soon));
            }
        }
        Asks();
        Assert.Equal(1, opened);
        Interlocked.Add(ref now, WishedStick.RestsFor);
        Asks();
        Assert.Equal(2, opened);
    }

    [Fact]
    public void AJobThatFailsIsNamedOnceRestsAndIsTriedAgain()
    {
        using KilnHarness kiln = new();
        var mod = Stand.Start(kiln);
        var (now, ran, ended, fails) = (0L, 0, 0, true);
        Alone alone = new("The keys of a test", () => mod.Context.Log, () => { ended++; throw new InvalidOperationException("and that went wrong too"); }, () => now);
        bool Does() => alone.Does(() => { ran++; if (fails) throw new InvalidOperationException("no"); });

        foreach (var rests in (long[])[.. Alone.Rests, Alone.Rests[^1]])
        {
            Assert.False(Does());
            now += rests - 1;
            Assert.False(Does());  // it rests: nothing runs
            now++;
        }
        Assert.Equal((4, 4), (ran, ended));
        fails = false;
        Assert.True(Does());
        Assert.True(Does());
        // It had recovered: the next fault is a first one again.
        fails = true;
        Assert.False(Does());
        now += Alone.Rests[0];
        fails = false;
        Assert.True(Does());
        Assert.Single(Regex.Matches(kiln.DumpLogs(), "The keys of a test: that went wrong"));
    }

    /// <summary>Every handler of ours with more than one job in it: whichever of them fails, all the others run in that step and in all that come after it.</summary>
    [Fact]
    public void WhicheverJobOfTheKeysFailsTheOthersGoOn()
    {
        var jobs = Jobs<GameInputHandler>(new KitClient(null!, null!), "_sampled").Length;
        Assert.True(jobs >= 9);
        for (var bad = 0; bad < jobs; bad++)
        {
            KitClient kit = new(null!, null!);
            var ran = new int[jobs];
            var all = Jobs<GameInputHandler>(kit, "_sampled");
            for (var i = 0; i < jobs; i++)
            {
                var me = i;
                all[i].Does = me == bad ? (ref GameInputSample _) => { ran[me]++; throw new InvalidOperationException("no"); } : (ref GameInputSample _) => ran[me]++;
            }
            for (var step = 0; step < 10; step++)
            {
                GameInputSample sample = default;
                kit.OnSample(ref sample);
            }
            for (var i = 0; i < jobs; i++) Assert.Equal(i == bad ? 1 : 10, ran[i]);
        }
    }

    [Fact]
    public void WhicheverJobOfAStepFailsTheOthersGoOn()
    {
        using KilnHarness kiln = new();
        var mod = kiln.Load<LongLooksTests.LooksMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        kiln.As(mod, () =>
        {
            void Alike(Func<(Alone Alone, Action Does)[]> begins, Action step, int least)
            {
                var jobs = begins().Length;
                Assert.True(jobs >= least);
                for (var bad = 0; bad < jobs; bad++)
                {
                    var ran = new int[jobs];
                    var all = begins();
                    for (var i = 0; i < jobs; i++)
                    {
                        var me = i;
                        all[i].Does = me == bad ? () => { ran[me]++; throw new InvalidOperationException("no"); } : () => ran[me]++;
                    }
                    for (var s = 0; s < 10; s++) step();
                    for (var i = 0; i < jobs; i++) Assert.Equal(i == bad ? 1 : 10, ran[i]);
                }
            }

            KitClient? kit = null;
            Alike(() => Jobs<Action>(kit = new(null!, mod.Context), "_steps"), () => typeof(KitClient).GetMethod("OnTick", Any)!.Invoke(kit, [default(TickInfo)]), 4);

            WarHorseMod? horse = null;
            Alike(() =>
            {
                horse = new();
                typeof(Mod).GetProperty(nameof(Mod.Context), Any)!.SetValue(horse, mod.Context);
                var parts = typeof(WarHorseMod).GetMethod("Parts", Any)!.Invoke(horse, null);
                typeof(WarHorseMod).GetField("_parts", Any)!.SetValue(horse, parts);
                return ((Alone, Action)[])parts!;
            }, () => typeof(WarHorseMod).GetMethod("Tick", Any)!.Invoke(horse, [default(TickInfo)]), 26);

            try
            {
                DragonShows.Attach(mod.Context.Log);
                DragonShows.Fight(near: true, saddled: false);              // something is there to look at
                Alike(() =>
                {
                    var parts = typeof(DragonShows).GetMethod("Parts", Any)!.Invoke(null, [mod.Context.Log]);
                    typeof(DragonShows).GetField("_parts", Any)!.SetValue(null, parts);
                    return ((Alone, Action)[])parts!;
                }, () => typeof(DragonShows).GetMethod("OnStep", Any)!.Invoke(null, [default(TickInfo)]), 6);

                // And what is drawn of her in the round of the screen, which runs here at once: this one has no thread.
                ScreenRound? round = null;
                Alike(() => Jobs<Action>(round = new(new Beside("alone"), () => mod.Context.Log, DragonShows.Shown(() => mod.Context.Log)), "_jobs"), () => round!.Step(0.05), 13);
            }
            finally { DragonShows.Detach(); }
        });
    }

    /// <summary>The animals of the players, whose steps go wrong one after the other: after the fifth they are gone, and the mod is not.</summary>
    [Fact]
    public void HorsesThatOnlyFailEndByThemselves()
    {
        using KilnHarness kiln = new();
        var mod = Stand.Start(kiln);
        WarHorseMod horse = new();
        typeof(Mod).GetProperty(nameof(Mod.Context), Any)!.SetValue(horse, mod.Context);
        var herd = typeof(WarHorseMod).GetField("_herd", Any)!;
        herd.SetValue(horse, System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Herd)));
        var step = typeof(WarHorseMod).GetMethod("Horses", Any)!;
        for (var i = 0; i < 4; i++) step.Invoke(horse, [default(SaddleTick)]);
        Assert.NotNull(herd.GetValue(horse));
        step.Invoke(horse, [default(SaddleTick)]);
        Assert.Null(herd.GetValue(horse));
        step.Invoke(horse, [default(SaddleTick)]);
        Assert.Single(Regex.Matches(kiln.DumpLogs(), "Nobody can call or ride their own animal until"));
    }

    private static (Alone Alone, T Does)[] Jobs<T>(object? of, string field, Type? type = null) => ((Alone, T)[])(type ?? of!.GetType()).GetField(field, Any)!.GetValue(of)!;
}
