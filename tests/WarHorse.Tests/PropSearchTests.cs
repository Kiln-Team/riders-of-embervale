// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class PropSearchTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);
    private static readonly Guid[] Ours = [Guid.Parse("11111111-1111-1111-1111-111111111111")];
    private static readonly WorldPosition A = new(0, 0, 0), B = new(36, 36, 36), C = new(72, 36, 36);

    private static (KilnHarness Kiln, Beside Beside) Game()
    {
        KilnHarness kiln = new();
        var mod = kiln.Load<StandMod>(new ModManifest(HorseKinds.ModId));
        kiln.Step();
        Beside beside = new("test");
        kiln.As(mod, () => { beside.Begins(mod.Context); return 0; });
        return (kiln, beside);
    }

    private static PropSearch.Answer Until(KilnHarness kiln, Func<PropSearch.Answer> asks)
    {
        var said = PropSearch.Answer.Later;
        Assert.True(SpinWait.SpinUntil(() => (said = kiln.Run(asks)) != PropSearch.Answer.Later, Soon));
        return said;
    }

    [Fact]
    public void ItLooksOnAnotherThreadAndAnswersInALaterStep()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        using ManualResetEventSlim may = new();
        var thread = 0;
        PropSearch search = new(beside, () => null, () => true, (middle, reach, templates, found) =>
        {
            may.Wait(Soon);
            thread = Environment.CurrentManagedThreadId;
            Assert.Equal(new(18, 18, 18), middle);
            Assert.True(reach >= middle.DistanceTo(B));
            Assert.Same(Ours, templates);
            found.Add(new(7));
            return true;
        });
        Assert.Equal(PropSearch.Answer.Later, kiln.Run(() => search.Asks(A, B, Ours)));
        Assert.Equal(PropSearch.Answer.Later, kiln.Run(() => search.Asks(A, B, Ours)));
        may.Set();
        Assert.Equal(PropSearch.Answer.Here, Until(kiln, () => search.Asks(A, B, Ours)));
        Assert.Equal([new EntityId(7)], search.Found);
        Assert.NotEqual(Environment.CurrentManagedThreadId, thread);
        beside.Ends();
    }

    /// <summary>The answer for another box is nobody's.</summary>
    [Fact]
    public void AnAnswerIsOnlyForTheBoxThatWasAskedFor()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        PropSearch search = new(beside, () => null, () => true, (middle, _, _, found) => { found.Add(new((uint)middle.X)); return true; });
        kiln.Run(() => search.Asks(A, B, Ours));
        Assert.Equal(PropSearch.Answer.Here, Until(kiln, () => search.Asks(A, C, Ours)));
        Assert.Equal([new EntityId(36)], search.Found);
        beside.Ends();
    }

    [Fact]
    public void WhereItCantLookTheStepDoes()
    {
        // No thread of its own: this walk would take longer in the step than the plain way.
        PropSearch without = new(new Beside("test"), () => null, () => true, (_, _, _, _) => throw new InvalidOperationException("never"));
        Assert.Equal(PropSearch.Answer.None, without.Asks(A, B, Ours));

        var (kiln, beside) = Game();
        using var _ = kiln;
        PropSearch unknown = new(beside, () => null, () => false, (_, _, _, _) => throw new InvalidOperationException("never"));
        Assert.Equal(PropSearch.Answer.None, kiln.Run(() => unknown.Asks(A, B, Ours)));
        // It looked, and could not say: this time the step looks, the next time it is tried again.
        var can = false;
        PropSearch now = new(beside, () => null, () => true, (_, _, _, _) => can);
        Assert.Equal(PropSearch.Answer.None, Until(kiln, () => now.Asks(A, B, Ours)));
        can = true;
        Assert.Equal(PropSearch.Answer.Here, Until(kiln, () => now.Asks(A, B, Ours)));
        beside.Ends();
    }

    [Fact]
    public void WhatWasAskedInAWorldThatEndsIsNeverAnswered()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        var world = 1u;
        PropSearch search = new(beside, () => null, () => true, (_, _, _, found) => { found.Add(new(Volatile.Read(ref world))); return true; });
        kiln.Run(() => search.Asks(A, B, Ours));
        beside.Rests();
        search.Forget();
        Volatile.Write(ref world, 2);
        Assert.Equal(PropSearch.Answer.Here, Until(kiln, () => search.Asks(A, B, Ours)));
        Assert.Equal([new EntityId(2)], search.Found);
        beside.Ends();
    }
}
