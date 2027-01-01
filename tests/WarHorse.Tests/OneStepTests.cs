// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OneStepTests
{
    private static readonly CharacterKey Ada = new(1, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")), Ben = new(2, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

    private static void Step(Action does)
    {
        OneStep.Begins();
        try { does(); }
        finally { OneStep.Ends(); }
    }

    [Fact]
    public void WithinAStepItIsAskedOnceAndBetweenTwoStepsEachTime()
    {
        var asked = 0;
        Once<int> players = new(() => ++asked);
        Assert.Equal((1, 2), (players.Now, players.Now));
        Step(() => Assert.Equal((3, 3, 3), (players.Now, players.Now, players.Now)));
        Assert.Equal(4, players.Now);
        Step(() => Assert.Equal((5, 5), (players.Now, players.Now)));
        Step(() => Assert.Equal((6, 6), (players.Now, players.Now)));
    }

    [Fact]
    public void WhatCouldNotBeAnsweredIsAskedAgainInTheSameStep()
    {
        var asked = 0;
        Once<int> players = new(() => ++asked == 1 ? throw new InvalidOperationException("no world yet") : asked);
        Step(() =>
        {
            Assert.Throws<InvalidOperationException>(() => players.Now);
            Assert.Equal((2, 2), (players.Now, players.Now));
        });
    }

    [Fact]
    public void AnotherThreadNeverHasTheAnswerOfTheStep()
    {
        var asked = 0;
        Once<int> players = new(() => Interlocked.Increment(ref asked));
        Step(() =>
        {
            Assert.Equal(1, players.Now);
            var (beside, inStep) = (0, 1ul);
            Thread other = new(() => (beside, inStep) = (players.Now, OneStep.Now));
            other.Start();
            other.Join();
            Assert.Equal((2, 0ul), (beside, inStep));
            Assert.Equal(1, players.Now);
        });
    }

    [Fact]
    public void TheSaveIsAskedOnceInAStepForEachCharacter()
    {
        List<CharacterKey> asked = [];
        Dictionary<CharacterKey, DragonStall> save = new() { [Ada] = new(), [Ben] = new() };
        Notes<DragonStall> notes = new("The note about the dragon", who => { asked.Add(who); return save[who]; }, DragonStall.Unreadable, _ => { });
        Step(() =>
        {
            for (var i = 0; i < 3; i++)
            {
                Assert.Same(save[Ada], notes.Of(Ada));
                Assert.Same(save[Ben], notes.Of(Ben));
            }
        });
        Assert.Equal([Ada, Ben], asked);
        // Another one in its place, between two steps: a world that was read anew.
        save[Ada] = new();
        Assert.Same(save[Ada], notes.Of(Ada));
        Step(() => Assert.Same(save[Ada], notes.Of(Ada)));
        notes.Forget();
        Step(() => Assert.Same(save[Ben], notes.Of(Ben)));
        Assert.Equal([Ada, Ben, Ada, Ada, Ben], asked);
    }
}
