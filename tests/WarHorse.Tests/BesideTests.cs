// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class BesideTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);

    private static Alone One(string what = "A piece of BesideTests") => new(what, () => null) { Side = Side.Beside };

    private static (KilnHarness Kiln, Beside Beside) Game()
    {
        KilnHarness kiln = new();
        var mod = kiln.Load<StandMod>(new ModManifest(HorseKinds.ModId));
        kiln.Step();
        Beside beside = new("test");
        kiln.As(mod, () => { beside.Begins(mod.Context); return 0; });
        return (kiln, beside);
    }

    private static void Until(Func<bool> it) => Assert.True(SpinWait.SpinUntil(it, Soon));

    [Fact]
    public void WithoutAThreadBesideItIsDoneAtOnce()
    {
        var (runs, thread) = (0, 0);
        Errand errand = new(new Beside("test"), One(), () => (runs, thread) = (runs + 1, Environment.CurrentManagedThreadId));
        Assert.True(errand.Free);
        Assert.True(errand.Go());
        Assert.Equal((1, Environment.CurrentManagedThreadId), (runs, thread));
        Assert.True(errand.Done);
        Assert.False(errand.Free);
        Assert.False(errand.Go());  // what it found was not taken yet
        Assert.True(errand.Take());
        Assert.False(errand.Take());
        Assert.True(errand.Free);
    }

    [Fact]
    public void ItIsDoneOnAnotherThreadAndWhoeverGaveItGoesOn()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        using ManualResetEventSlim may = new();
        var thread = 0;
        Errand errand = new(beside, One(), () => { may.Wait(Soon); thread = Environment.CurrentManagedThreadId; });
        Assert.True(kiln.Run(errand.Go));
        Assert.False(errand.Done);  // it waits for this thread, so this thread did not wait for it
        Assert.False(errand.Free);
        Assert.False(errand.Go());
        may.Set();
        Until(() => errand.Done);
        Assert.NotEqual(Environment.CurrentManagedThreadId, thread);
        Assert.True(beside.Runs);
        beside.Ends();
    }

    [Fact]
    public void EachIsDoneInItsTurnAndNeverTwoAtOnce()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        List<int> order = [];
        var (inside, most) = (0, 0);
        Errand[] all = [.. Enumerable.Range(0, 20).Select(i => new Errand(beside, One(), () =>
        {
            most = Math.Max(most, Interlocked.Increment(ref inside));
            order.Add(i);
            Thread.Yield();
            Interlocked.Decrement(ref inside);
        }))];
        for (var round = 0; round < 10; round++)
        {
            foreach (var one in all) Assert.True(kiln.Run(one.Go));
            foreach (var one in all) Until(one.Take);
        }
        Assert.Equal(1, most);
        Assert.Equal(Enumerable.Repeat(Enumerable.Range(0, 20), 10).SelectMany(r => r), order);
        beside.Ends();
    }

    [Fact]
    public void WhatNobodyWantsAnyMoreIsNotBroughtBack()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        using ManualResetEventSlim may = new();
        using ManualResetEventSlim began = new();
        Errand errand = new(beside, One(), () => { began.Set(); may.Wait(Soon); });
        kiln.Run(errand.Go);
        Assert.True(began.Wait(Soon));
        errand.Forget();
        Assert.False(errand.Free);  // it still reads what it was given
        may.Set();
        Until(() => errand.Free);
        Assert.False(errand.Take());
        kiln.Run(errand.Go);
        Until(() => errand.Done);
        errand.Forget();
        Assert.True(errand.Free);
        beside.Ends();
    }

    [Fact]
    public void OneThatFailsRestsAndTheOthersGoOn()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        var now = 0L;
        var fails = true;
        Errand bad = new(beside, new Alone("A bad piece of BesideTests", () => null, clock: () => Volatile.Read(ref now)) { Side = Side.Beside }, () => { if (fails) throw new InvalidOperationException(); });
        Errand good = new(beside, One(), () => { });
        kiln.Run(bad.Go);
        kiln.Run(good.Go);
        Until(good.Take);
        Assert.False(bad.Done);
        Assert.False(bad.Free);
        Assert.False(bad.Go());
        fails = false;
        Volatile.Write(ref now, Alone.Rests[0]);
        Until(() => bad.Free);
        Assert.True(kiln.Run(bad.Go));
        Until(bad.Take);
        beside.Ends();
    }

    [Fact]
    public void WithTheNextWorldItBeginsAnew()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        using ManualResetEventSlim may = new();
        using ManualResetEventSlim began = new();
        Errand first = new(beside, One(), () => { began.Set(); may.Wait(Soon); });
        Errand waits = new(beside, One(), () => Assert.Fail("the world it was for has ended"));
        kiln.Run(first.Go);
        Assert.True(began.Wait(Soon));
        kiln.Run(waits.Go);
        beside.Rests();
        Assert.False(beside.Runs);
        Assert.True(waits.Free);
        var after = false;
        Errand next = new(beside, One(), () => after = true);
        Assert.True(kiln.Run(next.Go));
        Assert.False(next.Done);  // the thread before is still at its last one
        may.Set();
        Until(next.Take);
        Assert.True(after);
        beside.Ends();
        Assert.True(next.Go());  // at once
        Assert.True(next.Take());
    }

    [Fact]
    public void WhereKilnHasNoThreadsEverythingIsDoneInTheStep()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        kiln.Capabilities.Override(Beside.Capability, false);
        var thread = 0;
        Errand errand = new(beside, One(), () => thread = Environment.CurrentManagedThreadId);
        Assert.Equal((true, kiln.Run(() => Environment.CurrentManagedThreadId)), (kiln.Run(errand.Go), thread));
        Assert.False(beside.Runs);
    }
}
