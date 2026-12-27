// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The surface of the game's own water under an animal that swims: <see cref="SwimRipples"/>, and that <see cref="SwimWater"/> has it move.</summary>
public sealed class SwimRipplesTests
{
    private static readonly SwimShape Shape = new(0.7, 1.3, 4.1, 0.5);

    private sealed class Swim
    {
        internal readonly OwnRipplesTests.Surface Water = new() { Drops = true };
        internal readonly SwimRipples Ripples;
        internal double Clock = 5, Z, Speed, Share = 1;
        internal bool Gone;
        private readonly double _pictures;
        private double _stepAt;

        internal Swim(double pictures, SwimShape? shape = null) => (_pictures, Ripples) = (pictures, new(Water, shape ?? Shape));

        /// <param name="pushes">Seconds from one push to the next, by turns with its left and its right.</param>
        internal void Go(double seconds, double pushes = 0)
        {
            for (var end = Clock + seconds; Clock < end - 1e-9;)
            {
                Clock += 1 / _pictures;
                Z += Speed / _pictures;
                var beat = pushes > 0 ? Clock / pushes : 0;
                var push = beat % 1 < 0.4 ? Math.Sin(Math.PI * (beat % 1) / 0.4) * ((int)beat % 2 == 0 ? -1 : 1) : 0;
                WaterWord word = new(new(0, 12, Z), Quaternion.Identity, Speed, 0, Share, push);
                Water.Clock = Clock;
                if (Clock >= _stepAt) { Ripples.Step(word, Clock); _stepAt = Clock + 1 / 30.0 - 1e-6; }
                if (!Gone) Ripples.Drawn(word, Clock);
                Water.Picture(Clock);
            }
        }
    }

    [Theory]
    [InlineData(30, 2.5), InlineData(60, 2.5), InlineData(144, 2.5), InlineData(60, 10)]
    public void ItsChestDrawsAFurrowAsDeepAtEverySpeed(double pictures, double speed)
    {
        var it = new Swim(pictures);
        it.Speed = speed;
        it.Go(1.5);
        it.Water.Watch(0, it.Z + 4);
        it.Water.Watch(3, it.Z + 4);
        it.Go(8 / speed);
        Assert.InRange(it.Water.Deep[0], 0.75 * SwimRipples.Furrow, 1.3 * SwimRipples.Furrow);
        Assert.Equal(0, it.Water.Deep[1]);
        Assert.All(it.Water.Now, one => Assert.Equal(12, one.Y));
        Assert.InRange(it.Water.Most, 1, 3);
    }

    [Fact]
    public void AtRestOnlyThePushesOfItsLegsMoveTheWaterByTurnsOnBothSides()
    {
        var it = new Swim(60);
        it.Go(2);
        Assert.Empty(it.Water.Ever);
        it.Go(4.2, pushes: 0.7);
        Assert.InRange(it.Water.Ever.Count, 5, 7);
        Assert.All(it.Water.Ever, one => Assert.Equal((0.7 * Shape.Half, Shape.Push), (Math.Abs(one.X), one.Z), (a, b) => Math.Abs(a.Item1 - b.Item1) + Math.Abs(a.Item2 - b.Item2) < 1e-3));
        Assert.All(it.Water.Ever.Zip(it.Water.Ever.Skip(1)), two => Assert.True(two.First.X * two.Second.X < 0));
        // One with a tail pushes there, in the middle.
        it = new Swim(60, Shape with { Push = -Shape.Rump });
        it.Go(2, pushes: 0.7);
        Assert.NotEmpty(it.Water.Ever);
        Assert.All(it.Water.Ever, one => Assert.Equal(0, one.X, 3));
        Assert.All(it.Water.Ever, one => Assert.Equal(-Shape.Rump, one.Z, 3));
    }

    [Fact]
    public void AshoreItEndsAtOnce()
    {
        var it = new Swim(60);
        it.Speed = 3;
        it.Go(2, pushes: 0.5);
        Assert.NotEmpty(it.Water.Now);
        it.Share = 0;
        it.Go(0.1);
        Assert.Empty(it.Water.Now);
        Assert.Equal(0, it.Ripples.Presses);
        it.Share = 1;
        it.Go(0.6);
        Assert.NotEmpty(it.Water.Now);
        it.Ripples.End();
        Assert.Empty(it.Water.Now);
    }

    [Theory]
    [InlineData(20, 10), InlineData(60, 3), InlineData(60, 10), InlineData(144, 10)]
    public void WhereItStopsOrIsntDrawnAnyMoreNoHoleIsDug(double pictures, double speed)
    {
        foreach (var ends in (Action<Swim>[])[it => it.Gone = true, it => it.Speed = 0])
        {
            var it = new Swim(pictures);
            it.Speed = speed;
            it.Go(1.5);
            it.Water.Watch(0, it.Water.Now.Single().Z);
            ends(it);
            it.Go(0.6);
            Assert.InRange(it.Water.Deep[0], 0, 1.4 * SwimRipples.Furrow);
            Assert.Empty(it.Water.Now);
        }
    }

    [Fact]
    public void AFastOneLeavesAFurrowWithFewPicturesToo()
    {
        var it = new Swim(20);
        it.Speed = 12;
        it.Go(1.5);
        for (var i = 0; i < 8; i++) it.Water.Watch(0, it.Z + 6 + 0.2 * i);
        it.Go(1.5);
        Assert.InRange(it.Water.Deep.Min(), 0.7 * SwimRipples.Furrow, it.Water.Deep.Max());
        Assert.InRange(it.Water.Deep.Max(), 0, 1.5 * SwimRipples.Furrow);
    }

    [Fact]
    public void FarFromTheCameraItLeavesTheRoomToOthers()
    {
        var mount = Mounts.Find("horse")!;
        OwnRipplesTests.Surface surface = new();
        var (now, z, close) = (100.0, 0.0, false);
        SwimWater water = new(new Nothing(), _ => mount, _ => null, clock: () => now, presses: surface, near: _ => close);
        void Go(double seconds)
        {
            for (var i = 0; i < seconds * 60; i++)
            {
                (now, z) = (now + 1 / 60.0, z + 3 / 60.0);
                surface.Clock = now;
                water.Swims(new(9), 0, 30 - mount.Reins.FloatsFrom, z, new(0, 0.1f, 1.2f));
                water.Step();
            }
        }
        Go(1.5);
        Assert.Empty(surface.Ever);
        close = true;
        Go(1);
        Assert.NotEmpty(surface.Now);
        close = false;
        Go(0.1);
        Assert.Empty(surface.Now);
    }

    private sealed class Nothing : ISwimPlayer
    {
        public VfxHandle Begin(SwimShape shape, in WaterWord word) => VfxHandle.None;
        public bool Plays(VfxHandle water) => false;
        public void Tell(VfxHandle water, in WaterWord word) { }
        public void End(VfxHandle water) { }
    }

    [Theory]
    [InlineData("horse"), InlineData("pegasus"), InlineData("leopard"), InlineData("fox"), InlineData("croc"), InlineData("turtle"), InlineData("scorpion")]
    public void EveryAnimalThatSwimsMovesTheWater(string animal)
    {
        var mount = Mounts.Find(animal)!;
        OwnRipplesTests.Surface surface = new();
        var (now, z) = (100.0, 0.0);
        SwimWater water = new(new Nothing(), _ => mount, _ => null, clock: () => now, presses: surface);
        void Go(double seconds, bool swims)
        {
            for (var i = 0; i < seconds * 60; i++)
            {
                (now, z) = (now + 1 / 60.0, z + 3 / 60.0);
                surface.Clock = now;
                if (swims) water.Swims(new(9), 0, 30 - mount.Reins.FloatsFrom, z, new(0, 0.1f, 1.2f));
                water.Step();
            }
        }
        Go(1.5, true);
        Assert.NotEmpty(surface.Now);
        Assert.All(surface.Now, one => Assert.Equal(30, one.Y, 3));
        Go(0.5, false);
        Assert.Empty(surface.Now);
        Go(1, true);
        water.End();
        Assert.Empty(surface.Now);
    }
}
