// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Water isn't ice: it takes the more the faster one swims, a way comes round behind the nose, and each push of a tail or a flipper is felt. The server goes at 20 steps a second.</summary>
public sealed class WaterFeelTests
{
    private const double Dt = 1 / 20.0;
    private const string Key = "otter", Strokes = ", 'strokes': {'swim': {'share': 0.2, 'pushes': 4, 'push': [0.05, 0.1]}, 'swim_fast': {'share': 0.1, 'pushes': 8, 'push': [0, 0.0625]}}";

    private static string Text(string water) => $$$$"""
        {"format": 1, "key": "otter", "like": "horse", "order": 60, "words": "any", "coats": [{"key": "brown", "model": "models/otter"}], "water": {"speed": 4},
         "parts": {"armour": false, "herds": false, "swims": {"sprint": 13, "sprint_push": 8, "turn_costs": 0, "breath": [0, 0], "turns": [[0, 60, 0.2], [13, 60, 0.2]], "clips": {"fast": "swim_fast"}}},
         "handling": {"water": {{{{{water.Replace('\'', '"')}}}}}}, "made": {"seconds": {"swim": 4, "swim_fast": 2}}}
        """;

    /// <summary>One that swims, with a body that does what it is told.</summary>
    private sealed class Swims : IDisposable
    {
        private readonly IDisposable _lives;
        private readonly Handling _otter;
        private ulong _step = 10;
        private double _speed, _yaw;
        internal readonly Mount Mount;
        internal bool Afloat = true;
        internal readonly List<(double Pace, double Heading, HandlingOrder Order)> Way = [];

        internal Swims(double speed, string water = "'brakes': [0.8, 0.07], 'drift': 0.25")
        {
            _lives = Mounts.With(Key, Text(water));
            Mount = Mounts.Find(Key) ?? throw new InvalidOperationException(string.Join("; ", Mounts.Faults));
            _otter = new(Mount.Reins);
            // Taken over at a gallop at most: from there it gets to its speed in the water.
            _otter.Take(0, _speed = Math.Min(speed, Mount.Reins.Gallop), _step);
            if (speed > Mount.Reins.Gallop) Go(5, 1, sprint: true);
            Way.Clear();
        }

        internal void Go(double seconds, float forward = 0, float side = 0, bool sprint = false, Func<double, double>? stroke = null)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                _step++;
                var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump,
                    _step, _step, new Vector2(side, forward), Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
                var order = _otter.Step(new HandlingStep(Dt, keys, RiderStance.None, _speed, _yaw, false, false, Water: 1.9, Swims: Afloat, Stroke: stroke?.Invoke(i * Dt) ?? 0));
                Way.Add((_otter.Pace, _otter.Heading, order));
                (_speed, _yaw) = (order.Speed, _otter.Heading);
            }
        }

        public void Dispose() => _lives.Dispose();
    }

    [Fact]
    public void LetGoAtFullSpeedItLosesMostAtOnceAndTheRestSoftly()
    {
        using var otter = new Swims(13);
        Assert.Equal(13, otter.Mount.Reins.Swimmer!.Sprint);
        otter.Go(8);
        var paces = otter.Way.Select(one => one.Pace).ToArray();
        // 13 m/s: 4.3 s and 19 m down to a walk's pace, where it was 6.5 s and 42 m to a stand.
        var slow = Array.FindIndex(paces, pace => pace <= 1);
        Assert.InRange(slow * Dt, 3.8, 5);
        Assert.InRange(paces.Take(slow).Sum() * Dt, 16, 23);
        Assert.Equal(0, paces[^1]);
        var lost = paces.Prepend(13).Zip(paces, (was, now) => (was - now) / Dt).ToArray();
        // It comes in over a moment, so nobody's head is thrown forward.
        Assert.InRange(lost[0], 0.5, 4);
        Assert.InRange(lost.Max(), 8, 13);
        Assert.InRange(lost[slow - 1], 0.5, 1.2);
    }

    [Fact]
    public void AsASprintEndsTheWaterBrakesItDownToItsSwimmingPaceAndNoFurther()
    {
        using var otter = new Swims(13);
        otter.Go(6, 1);
        var paces = otter.Way.Select(one => one.Pace).ToArray();
        Assert.All(paces.Zip(paces.Skip(1)), two => Assert.True(two.Second <= two.First));
        Assert.Equal(4, paces.Min(), 1e-9);
        Assert.InRange(Array.FindIndex(paces, pace => pace <= 4) * Dt, 1.2, 2.5);
    }

    [Fact]
    public void ItGoesOnWhereItWentWhileItsNoseIsRound()
    {
        static double Behind((double Pace, double Heading, HandlingOrder Order) now) => Handling.Off(now.Heading, Math.Atan2(now.Order.Move.X, now.Order.Move.Y) * 180 / Math.PI);
        using var otter = new Swims(4);
        otter.Go(3, 1, 1);
        // As far behind as it turns in the time of its drift.
        Assert.InRange(Behind(otter.Way[^1]), 60 * 0.25 - 2.5, 60 * 0.25 + 1);
        Assert.All(otter.Way, now => Assert.Equal(1, now.Order.Move.Length(), 1e-4));
        otter.Go(2, 1);
        Assert.Equal(0, Behind(otter.Way[^1]), 0.1);
        otter.Go(2, 1, -1);
        Assert.InRange(Behind(otter.Way[^1]), -60 * 0.25 - 1, -60 * 0.25 + 2.5);
        // On its feet again it goes where it looks.
        otter.Afloat = false;
        otter.Go(0.3, 1);
        Assert.Equal(0, Behind(otter.Way[^1]), 0.3);
    }

    [Fact]
    public void TheHorseGoesWhereItLooksAndEvenly()
    {
        Assert.Equal(0, Mounts.Default.Reins.Drift);
        using var otter = new Swims(4, "'brakes': [0.8, 0.25]");
        otter.Go(3, 1, 1);
        Assert.All(otter.Way, now => Assert.Equal((now.Order.Look, now.Pace), (now.Order.Move, now.Order.Speed)));
    }

    // ------------------------------------------------------------------------------------------------------------ strokes

    [Fact]
    public void WithEachPushItIsFasterThanItsPaceAndOnAverageItIsNot()
    {
        using var otter = new Swims(4, "'brakes': [0.8, 0.07]" + Strokes);
        var strokes = otter.Mount.Reins.Strokes!;
        var swim = HorseClips.IdOf(Legs.Swim);
        // Four pushes in the clip's four seconds, the first from .2 to .4 s: slowest as it begins, fastest as it ends.
        Assert.Equal(-0.2, strokes.At(swim, 0.2), 1e-6);
        Assert.Equal(0.2, strokes.At(swim, 0.4), 1e-6);
        for (var push = 1; push < 9; push++) Assert.Equal(strokes.At(swim, 0.37), strokes.At(swim, 0.37 + push), 1e-6);
        Assert.Equal(0, Enumerable.Range(0, 4000).Average(i => strokes.At(swim, i / 1000.0)), 1e-3);
        Assert.InRange(strokes.At(otter.Mount.Reins.Swimmer!.Fast!.Value, 0.125), 0.0999, 0.1001);
        Assert.Equal(0, strokes.At(HorseClips.IdOf(Legs.Tread), 0.4));
        Assert.Equal(0, strokes.At(swim, double.PositiveInfinity));

        otter.Go(8, 1, stroke: seconds => strokes.At(swim, seconds));
        var speeds = otter.Way.Skip(20).Take(120).Select(now => now.Order.Speed).ToArray();
        Assert.All(otter.Way, now => Assert.Equal(4, now.Pace, 0.02));
        Assert.InRange(speeds.Max(), 4.7, 4.81);
        Assert.InRange(speeds.Min(), 3.19, 3.3);
        Assert.Equal(4, speeds.Average(), 0.05);
    }

    /// <summary>The horse and the pegasus stir the water with their legs, and go as evenly as they always did.</summary>
    [Theory]
    [InlineData("horse")]
    [InlineData("pegasus")]
    public void AShareOfNothingShowsOnlyInTheWater(string key)
    {
        var (strokes, swim) = (Mounts.Find(key)!.Reins.Strokes!, HorseClips.IdOf(Legs.Swim));
        var moments = Enumerable.Range(0, 3800).Select(i => i / 1000.0).ToArray();
        Assert.All(moments, at => Assert.Equal(0, strokes.At(swim, at)));
        Assert.InRange(moments.Max(at => strokes.Push(swim, at)), 0.99, 1);
        Assert.Null(Mounts.Find("scorpion")!.Reins.Strokes);
    }

    [Fact]
    public void LetGoItGlidesWithoutAStroke()
    {
        using var otter = new Swims(4, "'brakes': [0.8, 0.07]" + Strokes);
        otter.Go(1, 1, stroke: _ => 0.2);
        Assert.Equal(4.8, otter.Way[^1].Order.Speed, 0.01);
        otter.Go(0.35, stroke: _ => 0.2);
        Assert.Equal(otter.Way[^1].Pace, otter.Way[^1].Order.Speed, 1e-6);
    }

    [Theory]
    [InlineData("'brakes': [0, 0.07]", "brakes")]
    [InlineData("'brakes': [1, -0.1]", "brakes")]
    [InlineData("'drift': -1", "drift")]
    [InlineData("'strokes': {'paddle': {'share': 0.2, 'pushes': 4, 'push': [0, 0.1]}}", "paddle")]
    [InlineData("'strokes': {'swim': {'share': 0.7, 'pushes': 4, 'push': [0, 0.1]}}", "share")]
    [InlineData("'strokes': {'swim': {'share': 0.2, 'pushes': 0, 'push': [0, 0.1]}}", "pushes")]
    [InlineData("'strokes': {'swim': {'share': 0.2, 'pushes': 4, 'push': [0, 0.25]}}", "push")]
    public void WhatCannotBeIsSaidAndLeavesTheAnimalOut(string water, string says)
    {
        using var lives = Mounts.With(Key, Text(water));
        Assert.Null(Mounts.Find(Key));
        Assert.Contains(says, string.Join("; ", Mounts.Faults), StringComparison.Ordinal);
    }

    /// <summary>What the animals' own files say.</summary>
    [Fact]
    public void EveryAnimalThatSwimsHasItsBrakesAndTheNewOnesTheirDrift()
    {
        Assert.Equal((new WaterBrakes(0.8, 0.25), new WaterBrakes(0.8, 0.25)), (Mounts.Find("horse")!.Reins.Brakes, Mounts.Find("pegasus")!.Reins.Brakes));
        Assert.Equal(["croc 0.8 0.07 0.25", "fox 0.8 0.25 0.2", "leopard 0.8 0.25 0.2", "scorpion 0.8 0.25 0.2", "turtle 0.7 0.08 0.3"],
            new[] { "croc", "fox", "leopard", "scorpion", "turtle" }.Select(key => Mounts.Find(key)!.Reins).Zip(["croc", "fox", "leopard", "scorpion", "turtle"],
                (reins, key) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{key} {reins.Brakes.Always} {reins.Brakes.Squared} {reins.Drift}")));
    }
}
