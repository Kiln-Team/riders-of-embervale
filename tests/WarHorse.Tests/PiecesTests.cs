// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

public sealed class PiecesTests
{
    private readonly List<string> _done = [];

    private IEnumerable<bool> Work(string name, int pieces, Action<int>? each = null)
    {
        for (var i = 0; i < pieces; i++)
        {
            _done.Add(name + i);
            each?.Invoke(i);
            yield return true;
        }
    }

    [Fact]
    public void AStepDoesOnePieceAtLeastAndStopsWhenItsTimeIsUp()
    {
        Pieces pieces = new(0);
        pieces.Begins(Work("a", 3));
        pieces.Step();
        Assert.Equal(["a0"], _done);
        pieces.Step(); pieces.Step();
        Assert.True(pieces.Busy);
        pieces.Step();
        Assert.False(pieces.Busy);
        Assert.Equal(["a0", "a1", "a2"], _done);
    }

    [Fact]
    public void WithTimeLeftItGoesOnToWhatWasBegunAfterIt()
    {
        Pieces pieces = new(10_000);
        pieces.Begins(Work("a", 2));
        pieces.Begins(Work("b", 2));
        pieces.Step();
        Assert.Equal(["a0", "a1", "b0", "b1"], _done);
        Assert.False(pieces.Busy);
    }

    [Fact]
    public void WhatFailsIsOverAndTheNextOneGoesOn()
    {
        Pieces pieces = new(10_000);
        pieces.Begins(Work("a", 3, i => { if (i == 1) throw new InvalidOperationException("gone"); }));
        pieces.Begins(Work("b", 1));
        Assert.Throws<InvalidOperationException>(pieces.Step);
        pieces.Step();
        Assert.Equal(["a0", "a1", "b0"], _done);
        Assert.False(pieces.Busy);
    }

    /// <summary>It waits for a thread beside the game: the step must not stand there and ask again and again.</summary>
    [Fact]
    public void WhatWaitsGoesOnInTheNextStep()
    {
        Pieces pieces = new(10_000);
        pieces.Begins(Waits());
        pieces.Step();
        Assert.Equal(["asks"], _done);
        pieces.Step();
        Assert.Equal(["asks", "takes"], _done);
        Assert.False(pieces.Busy);

        IEnumerable<bool> Waits()
        {
            _done.Add("asks");
            yield return false;
            _done.Add("takes");
            yield return true;
        }
    }

    [Fact]
    public void WhatIsDroppedIsNotDone()
    {
        Pieces pieces = new(0);
        pieces.Begins(Work("a", 3));
        pieces.Step();
        pieces.Drops();
        pieces.Step();
        Assert.Equal(["a0"], _done);
    }
}
