// SPDX-License-Identifier: MIT
// What stands where a tamed dragon's fire comes down: looked at in bites, ahead of the fire, and good for its own ground only.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeOwn
{
    /// <summary>Where it was said in each step that her fire will come down, and how often anything had been struck by then.</summary>
    internal readonly List<(WorldPosition At, int Struck)> Expected = [];
    public void Expects(EntityId rider, WorldPosition at)
    {
        Assert.Equal(Ann, rider);
        Expected.Add((at, Struck.Count));
    }
}

public sealed class OwnAboutTests
{
    private const double Step = 1 / 60.0, Ground = 100;
    private static readonly EntityId Dragon = new(1), Other = new(2), Ann = new(7), Ben = new(8);

    /// <summary>A land with things on it, some of which have to stay whole. What stands really there the digging never asks: only the look does.</summary>
    private sealed class Land : IOwnAboutWorld, IOwnDigWorld
    {
        internal readonly Dictionary<EntityId, WorldPosition> Things = [];
        internal readonly HashSet<EntityId> Whole = [];
        internal readonly OwnAbout About;
        internal readonly OwnDigs Digs;
        internal readonly List<OwnBreathDug> Breaths = [];
        /// <summary>Looks begun, and the most things gone over in one step.</summary>
        internal int Looks, Most, InStep;
        /// <summary>The world refuses an answer once, after so many more of them.</summary>
        internal int? Refuses;
        internal FireDestroys Destroys = FireDestroys.WildAndRuins;
        private uint _next = 100;

        internal Land(int aStep, double kept = OwnNumbers.AboutKept, double most = double.PositiveInfinity)
        {
            About = new(this) { AStep = aStep, Bite = double.PositiveInfinity, Kept = kept, Most = most };
            Digs = new(this);
        }

        internal Land Puts(double x, double z, bool whole = false)
        {
            EntityId one = new(_next++);
            Things[one] = new(x, Ground, z);
            if (whole) Whole.Add(one);
            return this;
        }

        /// <summary>So many things far away from everything: a look takes that much longer.</summary>
        internal Land Fills(int count)
        {
            for (var i = 0; i < count; i++) Puts(-5000 - i, 0);
            return this;
        }

        public IReadOnlyList<EntityId> All()
        {
            Looks++;
            Assert.Equal(0, InStep);
            // A step of its own.
            InStep = int.MinValue;
            return [.. Things.Keys];
        }

        public bool Stands(EntityId one, out WorldPosition at)
        {
            Assert.True(++InStep > 0, "the list and the places in one step");
            Most = Math.Max(Most, InStep);
            if (Refuses is { } more && (Refuses = more > 0 ? more - 1 : null) is null) throw new InvalidOperationException("not now");
            return Things.TryGetValue(one, out at);
        }

        double? IOwnDigWorld.Ground(WorldPosition place) => Ground;
        // As the running game's does (LiveOwnTrench).
        public OwnLand Whose(EntityId rider, WorldPosition at, float radius) => About.Near(at, radius + 1.5) is not { } near ? OwnLand.NotYet : near.Any(Whole.Contains) ? OwnLand.Spared : OwnLand.Wild;
        public void Breathed(EntityId rider, in OwnBreathDug came) => Breaths.Add(came);

        internal List<OwnBlast> Blasts(double seconds = Step)
        {
            InStep = 0;
            About.Step(seconds, Destroys != FireDestroys.Nothing);
            return [.. Digs.Step(seconds, Destroys).Select(b => b.Blast)];
        }

        /// <summary>One rider's fire goes over the land: held back for so long over where it begins, and then burning.</summary>
        internal List<OwnBlast> Sweeps(Func<double, WorldPosition> at, double held, double burns)
        {
            List<OwnBlast> all = [];
            for (var t = -held; t < burns; t += Step)
            {
                About.Expects(Ann, at(t));
                if (t >= 0) Digs.Strikes(Dragon, Ann, new(at(t), new(0, -0.7f, 0.7f), 40, OwnStruck.Ground, Step));
                all.AddRange(Blasts());
            }
            for (var i = 0; i < 2 / Step; i++) all.AddRange(Blasts());
            return all;
        }

        internal void NothingWasHurt(IEnumerable<OwnBlast> blasts)
        {
            foreach (var blast in blasts)
                foreach (var one in Whole)
                    Assert.True(Off(Things[one], blast.At) >= blast.Radius + 1.5, $"a blast at {blast.At} beside {Things[one]}");
        }
    }

    private static double Off(WorldPosition a, WorldPosition b) => new Vector3((float)(a.X - b.X), (float)(a.Y - b.Y), (float)(a.Z - b.Z)).Length();
    private static WorldPosition At(double z, double x = 0) => new(x, Ground, z);

    /// <summary>Out of empty land into a base, faster than the next look is through.</summary>
    [Theory]
    [InlineData(20, 50)]
    [InlineData(45, 50)]
    [InlineData(73, 50)]
    [InlineData(73, 400)]
    [InlineData(140, 400)]
    [InlineData(400, 400)]
    [InlineData(73, 4000)]
    public void OutOfEmptyLandIntoABaseItHurtsNothingWhileTheNextLookIsUnderWay(double speed, int things)
    {
        var land = new Land(aStep: 20).Fills(things);
        // A base of chests and altars, from 90 m on, with a street in between, and land behind it.
        for (var z = 90; z < 170; z += 4)
            for (var x = -12; x <= 12; x += 4) land.Puts(x, z, whole: true);
        var blasts = land.Sweeps(t => At(Math.Max(0, t) * speed), held: 0.6, burns: 400 / speed);
        land.NothingWasHurt(blasts);
        Assert.DoesNotContain(blasts, b => b.At.Z is > 87 and < 169);
        // A look over few things is through in time, and the land before it and behind it is dug.
        if (things > 50 || speed > 100) return;
        Assert.Contains(blasts, b => b.At.Z < 80);
        Assert.Contains(blasts, b => b.At.Z > 180);
    }

    /// <summary>And when it turns away from where it was going, or leaps to the other side.</summary>
    [Fact]
    public void WhereItWasNotExpectedNothingIsDugBeforeItIsKnown()
    {
        var land = new Land(aStep: 20).Fills(400);
        for (var x = 60; x < 400; x += 4) land.Puts(x, 0, whole: true);
        // Straight on for a second, and then at once 60 m a second to the side, along a row of chests.
        var blasts = land.Sweeps(t => t < 1 ? At(Math.Max(0, t) * 60) : At(60 - 60 * Math.Min(1, t - 1), 60 * (t - 1)), 0.6, 6);
        land.NothingWasHurt(blasts);
        Assert.NotEmpty(blasts);
        var leaps = land.Sweeps(t => t < 1 ? At(500 + 10 * t) : At(0, 80 + 10 * t), 0.6, 4);
        land.NothingWasHurt(leaps);
    }

    [Fact]
    public void AnAnswerIsForItsOwnGroundAndForAShortTime()
    {
        var land = new Land(aStep: 1000).Puts(3, 0).Puts(0, 30, whole: true).Puts(0, 59);
        Assert.Null(land.About.Near(At(0), 4));
        for (var i = 0; i < 5; i++)
        {
            land.About.Expects(Ann, At(0));
            land.Blasts();
        }
        Assert.Single(land.About.Near(At(0), 4)!);
        Assert.Empty(land.About.Near(At(0), 2)!);
        // As far as everything round a blast there is still in the circle, and no farther.
        var edge = OwnNumbers.AboutRound - OwnNumbers.AboutAsks;
        Assert.True(land.About.Knows(At(edge - 0.01)));
        Assert.False(land.About.Knows(At(edge + 0.01)));
        Assert.Null(land.About.Near(At(edge + 0.01), 1));
        // The place beside her head reaches farther than a blast. A partial answer could miss a chest.
        Assert.Null(land.About.Near(At(edge - 0.01), OwnNumbers.AboutAsks + 2));
        // Nobody burns any more: it is forgotten, and nothing more is asked.
        var looks = land.Looks;
        for (var t = 0.0; t < OwnNumbers.AboutKept + 0.1; t += Step) land.Blasts();
        Assert.False(land.About.Knows(At(0)));
        Assert.Equal(looks, land.Looks);
    }

    /// <summary>As the hunt has it: it stays where it is, and may take no more than so much of a step however long that is.</summary>
    [Fact]
    public void ALookThatStaysIsKeptLongerAndNeverTakesMoreOfAStepThanItMay()
    {
        var land = new Land(int.MaxValue, kept: 12, most: 0).Puts(3, 0).Fills(3000);
        WorldPosition at = new(0, Ground, 0);
        void Runs(double seconds, bool known)
        {
            for (var t = 0.0; t < seconds; t += Step)
            {
                land.About.Expects(Ann, at);
                land.Blasts();
                if (known) Assert.True(land.About.Knows(at), $"after {t:0.0} s");
            }
        }
        Runs(3, false);
        // Thirty-two things and it looks at the clock: no step went on longer.
        Assert.Equal(32, land.Most);
        // It goes over the world again before the last answer is too old, and no more often.
        Runs(30, true);
        Assert.InRange(land.Looks, 3, 6);
    }

    [Fact]
    public void WhatIsSetDownWhileItBurnsIsSeenAtTheNextLook()
    {
        var land = new Land(aStep: 100).Fills(500);
        for (var t = 0.0; t < 1; t += Step)
        {
            land.About.Expects(Ann, At(0));
            land.Blasts();
        }
        Assert.Empty(land.About.Near(At(0), 5)!);
        land.Puts(1, 0, whole: true);
        var after = 0.0;
        for (; after < 5 && !land.About.Near(At(0), 5)!.Any(); after += Step)
        {
            land.About.Expects(Ann, At(0));
            land.Blasts();
            Assert.True(land.About.Knows(At(0)));
        }
        Assert.InRange(after, 0, OwnNumbers.AboutKept);
    }

    /// <summary>A look as long as one in a wood is on a server that keeps up: a trench as if all had been known from the start.</summary>
    [Theory]
    [InlineData(5)]
    [InlineData(25)]
    [InlineData(45)]
    [InlineData(73)]
    public void ANormalSweepHasNoGaps(double speed)
    {
        // 18 steps for each look: 0.3 s.
        var land = new Land(aStep: 100).Fills(1700);
        var knows = new OwnDigs(new OwnTrenchTests.Land());
        List<OwnBlast> all = [];
        WorldPosition Goes(double t) => At(Math.Max(0, t) * speed);
        for (var t = 0.0; t < 6; t += Step)
        {
            knows.Strikes(Dragon, Ann, new(Goes(t), new(0, -0.7f, 0.7f), 40, OwnStruck.Ground, Step));
            all.AddRange(knows.Step(Step, FireDestroys.WildAndRuins).Select(b => b.Blast));
        }
        var blasts = land.Sweeps(Goes, DragonCharge.Ready, 6);
        Assert.InRange(all.Count - blasts.Count, 0, 1);
        var came = Assert.Single(land.Breaths);
        Assert.Equal(0, came.Unknown);
        // The first one as soon as ever: in the step after the first touch.
        Assert.InRange(came.First, 0, Step * 1.01);
        Assert.InRange(land.Most, 1, 100);
    }

    [Fact]
    public void OneWalkOverTheWorldIsForAllWhoBurn()
    {
        var land = new Land(aStep: 50).Fills(300).Puts(0, 2, whole: true).Puts(4000, 2, whole: true);
        for (var i = 0; i < 12; i++)
        {
            land.About.Expects(Ann, At(0));
            land.About.Expects(Ben, At(0, 4000));
            land.Blasts();
        }
        Assert.Equal(1, land.Looks);
        Assert.Single(land.About.Near(At(0), 4)!);
        Assert.Single(land.About.Near(At(0, 4000), 4)!);
        // One of them is gone: the other's goes on.
        land.About.Ended(Ben);
        for (var t = 0.0; t < 2 * OwnNumbers.AboutKept; t += Step)
        {
            land.About.Expects(Ann, At(0));
            land.Blasts();
            Assert.True(land.About.Knows(At(0)));
        }
        Assert.False(land.About.Knows(At(0, 4000)));
    }

    /// <summary>An altar the look had not come to yet, or came to just then, stands there all the same.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(150)]
    [InlineData(299)]
    [InlineData(300)]
    public void ALookThatBreaksOffSaysNothing(int after)
    {
        var land = new Land(aStep: 100).Fills(300).Puts(0, 2, whole: true);
        land.Refuses = after;
        var broke = false;
        for (var i = 0; i < 60; i++)
        {
            land.About.Expects(Ann, At(0));
            try { land.Blasts(); }
            catch (InvalidOperationException) { broke = true; }
            if (land.About.Near(At(0), 4) is { } near) Assert.Single(near);
        }
        Assert.True(broke && land.About.Knows(At(0)));
        Assert.Equal(2, land.Looks);
    }

    /// <summary>The setting is turned off while she burns and on again an hour later: by then an altar has been built.</summary>
    [Fact]
    public void WhatWasKnownBeforeFireBrokeNothingIsNotKnownAfterwards()
    {
        var land = new Land(aStep: 100).Fills(300);
        void Runs(double seconds)
        {
            for (var t = 0.0; t < seconds; t += Step)
            {
                land.About.Expects(Ann, At(0));
                land.Blasts();
            }
        }
        Runs(1);
        Assert.Empty(land.About.Near(At(0), 4)!);
        var looks = land.Looks;
        land.Destroys = FireDestroys.Nothing;
        Runs(10);
        Assert.Equal(looks, land.Looks);
        land.Puts(0, 2, whole: true).Destroys = FireDestroys.WildAndRuins;
        Assert.False(land.About.Knows(At(0)));
        Runs(1);
        Assert.Single(land.About.Near(At(0), 4)!);
    }

    /// <summary>She is in it herself.</summary>
    [Fact]
    public void AWorldWithNothingInItIsNoAnswer()
    {
        var land = new Land(aStep: 100);
        for (var i = 0; i < 30; i++)
        {
            land.About.Expects(Ann, At(0));
            land.Blasts();
        }
        Assert.False(land.About.Knows(At(0)));
    }

    /// <summary>She stands, and they hold the fire on one spot from the first moment on, before anything is known there: once it is, the spot is dug and the wall broken after all.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFireThatStaysWhereNothingWasKnownYetStillBreaksIt(bool wall)
    {
        // 1.2 s for a look.
        var land = new Land(aStep: 100).Fills(7000);
        List<(double When, OwnBlast Blast)> all = [];
        for (var t = 0.0; t < 3.5; t += Step)
        {
            land.About.Expects(Ann, At(8));
            land.Digs.Strikes(Dragon, Ann, new(wall ? At(8) with { Y = Ground + 3 } : At(8), wall ? new(0, 0, 1) : new(0, -0.7f, 0.7f), 4, wall ? OwnStruck.Wall : OwnStruck.Ground, Step));
            all.AddRange(land.Blasts().Select(b => (t, b)));
        }
        Assert.Equal(wall ? OwnNumbers.BlastsInto : 1, all.Count);
        Assert.InRange(all[0].When, 1.1, 1.7);
    }

    /// <summary>She stands and turns, and it comes down a few metres away or far out: a ring as if all had been known from the start, and round a base nothing is hurt.</summary>
    [Theory]
    [InlineData(8, 30)]
    [InlineData(8, 120)]
    [InlineData(25, 60)]
    [InlineData(60, 40)]
    [InlineData(60, 90)]
    [InlineData(150, 25)]
    [InlineData(150, 50)]
    public void SheStandsAndTurnsAndTheRingHasNoGaps(double far, double turns)
    {
        WorldPosition Goes(double t) => new(far * Math.Sin(Math.Max(0, t) * turns * Math.PI / 180), Ground, far * Math.Cos(Math.Max(0, t) * turns * Math.PI / 180));
        // 18 steps for each look: 0.3 s.
        var knows = new OwnDigs(new OwnTrenchTests.Land());
        List<OwnBlast> all = [];
        for (var t = 0.0; t < 3.2; t += Step)
        {
            knows.Strikes(Dragon, Ann, new(Goes(t), new(0, -0.7f, 0.7f), 40, OwnStruck.Ground, Step));
            all.AddRange(knows.Step(Step, FireDestroys.WildAndRuins).Select(b => b.Blast));
        }
        var free = new Land(aStep: 100).Fills(1700);
        var blasts = free.Sweeps(Goes, DragonCharge.Ready, 3.2);
        // Out there at 130 m a second a look can't quite keep up: a few are left out.
        Assert.InRange(all.Count - blasts.Count, 0, far * turns > 6000 ? all.Count / 20 : 1);
        if (far * turns <= 6000) Assert.Equal(0, Assert.Single(free.Breaths).Unknown);
        // And with things that stay whole in a quarter of it.
        var land = new Land(aStep: 100).Fills(1700);
        for (var i = 0; i < 40; i++) land.Puts(Goes(i * 90 / 40.0 / turns).X, Goes(i * 90 / 40.0 / turns).Z, whole: true);
        land.NothingWasHurt(land.Sweeps(Goes, DragonCharge.Ready, 3.2));
    }

    /// <summary>Whoever gives up before they let it go, and the end of the world.</summary>
    [Fact]
    public void NobodyLooksForAFireThatNeverComes()
    {
        var land = new Land(aStep: 1).Fills(1000);
        land.About.Expects(Ann, At(0));
        for (var i = 0; i < 120; i++) land.Blasts();
        Assert.Equal(1, land.Looks);
        Assert.InRange(land.About.Last.Things, 0, 0);
        land.About.Expects(Ann, At(0));
        land.Blasts();
        land.About.Reset();
        Assert.False(land.About.Knows(At(0)));
    }

    [Fact]
    public void ABlastNeverAsksFartherThanACircleAnswers()
    {
        Assert.True(OwnNumbers.AboutAsks >= OwnNumbers.BlastBig + 3);
        Assert.True(OwnNumbers.AboutAhead < OwnNumbers.AboutRound - OwnNumbers.AboutAsks);
        Assert.InRange(OwnNumbers.AboutAStep, 1, 10_000);
    }

    /// <summary>The ride says it from the moment on in which she gathers her fire, and it comes down there.</summary>
    [Fact]
    public void WhoHoldsItBackSaysWhereItWillComeDown()
    {
        var game = FakeOwn.Flying();
        game.Hold(1).Pitch = -30;
        game.Run(30, () => game.Dragon.At.Y < 60);
        Assert.Empty(game.Expected);
        game.Pitch = -40;
        game.Fires(true).Run(4);
        var before = game.Expected.Where(e => e.Struck == 0).ToArray();
        // At least half a second of it before anything burns.
        Assert.True(before.Length > 0.4 * 30, $"{before.Length}");
        Assert.NotEmpty(game.Struck);
        Assert.True(Off(before[^1].At, game.Struck[0].At) < 25, $"{before[^1].At} and {game.Struck[0].At}");
        // While it burns on the ground it is where it strikes.
        Assert.Contains(game.Expected, e => e.Struck > 0 && Off(e.At, game.Struck[^1].At) < 0.01);
        game.Fires(false).Run(3);
        var said = game.Expected.Count;
        game.Run(2);
        Assert.Equal(said, game.Expected.Count);
    }
}
