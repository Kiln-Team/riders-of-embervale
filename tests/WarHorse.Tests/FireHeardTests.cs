// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What is heard where a tamed dragon's fire comes down (<see cref="FireHeard"/>).</summary>
public sealed class FireHeardTests
{
    private sealed class Ears : IFireSounds
    {
        internal readonly List<(string Cue, double X)> Once_ = [];
        internal readonly Dictionary<uint, double> Loops_ = [];
        internal readonly List<double> Faded = [];
        private uint _next;
        public void Once(DragonCue cue, WorldPosition at) => Once_.Add((cue.Cue, at.X));
        public SoundHandle Loops(DragonCue cue, WorldPosition at)
        {
            Assert.Same(DragonKinds.Crackle, cue);
            Loops_[++_next] = at.X;
            return new(_next);
        }
        public void Ends(SoundHandle loop, TimeSpan fades)
        {
            Assert.True(Loops_.Remove(loop.Value));
            Faded.Add(fades.TotalSeconds);
        }
    }

    private static WorldPosition At(double x) => new(x, 100, 0);

    [Fact]
    public void ABlowIsHeardOnceAsTheFireComesDown()
    {
        var ears = new Ears();
        var heard = new FireHeard(ears);
        for (var t = 0.0; t < 3; t += 0.05) heard.Strikes(At(t * 20), false, t);
        Assert.Equal([("dragon-blow", 0.0)], ears.Once_);
        // Over an edge and down again is one strike; lifted for a second it is another.
        heard.Strikes(At(70), false, 3.2);
        Assert.Single(ears.Once_);
        heard.Strikes(At(80), false, 4.3);
        Assert.Equal(2, ears.Once_.Count);
        // Water only hisses.
        heard.Strikes(At(90), true, 6);
        Assert.Equal(2, ears.Once_.Count);
    }

    [Fact]
    public void WallsFallAsOftenAsTheyAreSeenTo()
    {
        var ears = new Ears();
        var heard = new FireHeard(ears);
        for (var i = 0; i < 40; i++) heard.Breaks(At(i), i * 0.05);
        Assert.InRange(ears.Once_.Count, 3, 4);
        Assert.All(ears.Once_, o => Assert.Equal("dragon-wall", o.Cue));
    }

    /// <summary>She flies on at 20 metres a second and sets the ground alight every 7.5: the crackling goes after her and dies away behind her.</summary>
    [Fact]
    public void TheCracklingFollowsTheTrenchAndDiesAway()
    {
        var ears = new Ears();
        var heard = new FireHeard(ears);
        var lit = 0;
        for (var t = 0.0; t < 8; t += 0.05)
        {
            if (t * 20 >= lit * 7.5) heard.Lit(At(lit++ * 7.5), t);
            heard.Step(t);
            Assert.InRange(ears.Loops_.Count, 1, FireHeard.Most);
            // The nearest one to her fire is never far behind it.
            Assert.True(ears.Loops_.Values.Max() > t * 20 - FireHeard.Stretch - 7.5);
        }
        Assert.All(ears.Loops_.Values, x => Assert.True(x > 80, $"{x}"));
        for (var t = 8.0; t < 8 + FireHeard.BurnsFor + 0.1; t += 0.05) heard.Step(t);
        Assert.Empty(ears.Loops_);
        Assert.All(ears.Faded, f => Assert.Equal(FireHeard.DiesFor, f));
    }

    [Fact]
    public void AFireHeldOnOnePlaceCracklesOnceAndWhenSheGoesItStops()
    {
        var ears = new Ears();
        var heard = new FireHeard(ears);
        for (var t = 0.0; t < 20; t += 0.5)
        {
            heard.Lit(At(t / 10), t);
            heard.Step(t);
        }
        Assert.Single(ears.Loops_);
        heard.Stop();
        Assert.Empty(ears.Loops_);
        Assert.Equal([0], ears.Faded);
    }
}
