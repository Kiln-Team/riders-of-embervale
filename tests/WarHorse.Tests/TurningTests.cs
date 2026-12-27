// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How the horse goes round a turn: its lean, its lead, and what of it the rider sits on.</summary>
public sealed class TurningTests
{
    private static Reins Reins => Mounts.Default.Reins;

    private readonly HorseLegs _legs = new(Mounts.Default);
    private double _time;

    private List<(double At, Legs Shows)> Go(double seconds, double pace, double bend)
    {
        List<(double, Legs)> seen = [];
        for (var end = _time + seconds; _time < end; _time += 1 / 30.0)
        {
            var legs = _legs.Step(new LegsStep(1 / 30.0, pace, bend * Reins.TurnRate(pace), JumpWatch.Moment.None, false, 0, bend));
            if (seen.Count == 0 || seen[^1].Item2 != legs) seen.Add((_time, legs));
        }
        return seen;
    }

    [Theory]
    [InlineData(7.5, -0.8, nameof(Legs.Canter))]
    [InlineData(7.5, 0.8, nameof(Legs.CanterOff))]
    [InlineData(12, -0.8, nameof(Legs.Gallop))]
    [InlineData(12, 0.8, nameof(Legs.GallopOff))]
    public void ItSetsOffOnTheInnerLead(double pace, double bend, string shows)
    {
        Go(1, 4.6, 0);
        Assert.Equal(Enum.Parse<Legs>(shows), Go(1, pace, bend)[^1].Shows);
    }

    [Fact]
    public void ItChangesItsLeadForATurnThatLastsAndNotForAFlick()
    {
        Go(2, 7.5, 0);
        Assert.Equal([Legs.Canter], Go(0.3, 7.5, 1).Select(s => s.Shows));
        Assert.Equal([Legs.Canter], Go(1.5, 7.5, 0).Select(s => s.Shows));
        var turn = Go(1.5, 7.5, 1);
        Assert.Equal([Legs.Canter, Legs.CanterOff], turn.Select(s => s.Shows));
        // Straight on again it keeps the lead it has.
        Assert.Equal([Legs.CanterOff], Go(2, 7.5, 0).Select(s => s.Shows));
        Assert.Equal([Legs.CanterOff, Legs.Canter], Go(1.5, 7.5, -1).Select(s => s.Shows));
    }

    /// <summary>All four hooves are off the ground from 0.7 of a canter's stride on and about 0.55 of a gallop's: there it changes its lead, and there one
    /// becomes the other.</summary>
    [Theory]
    [InlineData(7.5, 7.5, 1, 0.78)]
    [InlineData(7.5, 9.5, 0, 0.78)]
    [InlineData(11, 11, 1, 0.55)]
    [InlineData(11, 7.2, 0, 0.62)]
    public void OneRunGoesOverIntoAnotherInTheAir(double first, double pace, double bend, double at)
    {
        for (var more = 0; more < 12; more++)
        {
            _legs.Reset();
            var began = Go(2 + more * 0.05, first, 0)[^1];
            var change = Go(1.5, pace, bend).First(s => s.Shows != began.Shows);
            var strides = (change.At - began.At) / HorseClips.StrideOf(began.Shows)!.Value;
            Assert.InRange(strides % 1, at - 0.08, at + 0.08);
        }
    }

    /// <summary>The rider's clips all begin with a stride: they look into the turn when the next one begins.</summary>
    [Fact]
    public void TheRiderLooksIntoATurnFromTheNextStrideOn()
    {
        Go(2, 4.6, 0);
        Assert.Equal(0, _legs.Looks);
        List<double> changes = [];
        foreach (var (seconds, bend, looks) in ((double, double, int)[])[(1, 0.7, 1), (1, 0.3, 1), (1, 0.1, 0), (1, -0.7, -1), (1, 0.7, 1)])
        {
            for (var (end, was) = (_time + seconds, _legs.Looks); _time < end; was = _legs.Looks)
            {
                Go(1 / 60.0, 4.6, bend);
                if (_legs.Looks != was) changes.Add(_time);
            }
            Assert.Equal(looks, _legs.Looks);
        }
        Assert.Equal(4, changes.Count);
        Assert.All(changes.Zip(changes.Skip(1)), c => Assert.InRange(((c.Second - c.First) / HorseClips.StrideOf(Legs.Trot)!.Value + 0.5) % 1 - 0.5, -0.1, 0.1));
    }

    [Fact]
    public void OnTheOuterLeadTheRiderWaitsForTheChange()
    {
        Go(2, 7.5, 0);
        Assert.False(_legs.Off);
        for (var i = 0; i < 60; i++)
        {
            Go(1 / 60.0, 7.5, 0.8);
            Assert.True(_legs.Looks == 0 || _legs.Off);
        }
        Go(1, 7.5, 0.8);
        Assert.Equal((true, 1), (_legs.Off, _legs.Looks));
    }

    [Theory]
    [InlineData(HorseGait.Walk, RiderAct.Left, "saddle_walk_left"), InlineData(HorseGait.Trot, RiderAct.Right, "saddle_trot_right"), InlineData(HorseGait.Canter, RiderAct.Right, "saddle_canter_right")]
    [InlineData(HorseGait.Gallop, RiderAct.Left, "saddle_gallop_left"), InlineData(HorseGait.Canter, RiderAct.OffLead, "saddle_canter_off"), InlineData(HorseGait.Backing, RiderAct.Left, "saddle_walk")]
    internal void EachWayRoundHasItsPose(HorseGait gait, RiderAct act, string pose)
    {
        Assert.Equal(pose, RiderPose.For(gait, act, _ => true));
        if (act == RiderAct.Right && gait == HorseGait.Canter) Assert.Equal("saddle_canter_off", RiderPose.For(gait, act, p => !p.EndsWith("_right", StringComparison.Ordinal)));
    }

    /// <summary>The numbers of the code are those of the clips.</summary>
    [Fact]
    public void RiderAndHorseLeanAlike()
    {
        var clips = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "warhorse.measurements.json")))!;
        foreach (var (name, state, speed) in ((string, Legs, double)[])[("walk", Legs.Walk, 2.4), ("trot_slow", Legs.Trot, 2.8), ("trot_fast", Legs.Trot, 6), ("canter_slow", Legs.Canter, 5.4),
            ("canter_fast", Legs.Canter, 9), ("canter_off_slow", Legs.CanterOff, 5.4), ("gallop_slow", Legs.Gallop, 7.8), ("gallop", Legs.Gallop, 12), ("gallop_off", Legs.GallopOff, 12)])
            foreach (var (side, bend) in ((string, double)[])[("left", -1), ("right", 1)])
            {
                double[] Seat(string clip) => [.. ((JsonArray)clips[clip]!["seatMean"]!).Select(v => v!.GetValue<double>())];
                var (straight, turning) = (Seat(name), Seat($"{name}_{side}"));
                var seat = Mounts.Default.Lean.Of(new(new Vector3((float)straight[0], (float)straight[1], (float)straight[2]), Quaternion.Identity), bend, Mounts.Default.Lean.SpeedOf(HorseClips.IdOf(state), speed)).Position;
                Assert.True(Vector3.Distance(seat, new((float)turning[0], (float)turning[1], (float)turning[2])) < 0.03, $"{name}_{side}: the rider sits at {seat}, the saddle is at {string.Join(" ", turning)}");
            }
    }

    [Fact]
    public void ARiderWhoLeansIsKnownFromOneWhoGetsOn()
    {
        for (var bend = -1.0; bend <= 1; bend += 0.25)
            foreach (var speed in (double[])[0, 2.4, 6, 12])
                Assert.True(RiderLeans.InTheSaddle(Mounts.Default.Lean.Of(SaddlePolicy.SaddleOffset, bend, speed), Mounts.Default), $"{bend} at {speed}");
        var seat = SaddlePolicy.SaddleOffset;
        Assert.False(RiderLeans.InTheSaddle(new(seat.Position + new Vector3(-0.1f, 0, 0), seat.Orientation), Mounts.Default));
        // On a bare back they sit lower and farther ahead, and between the two for a moment: whoever sees them reads that off their place.
        var pegasus = Mounts.Of("pegasus");
        foreach (var bare in new[] { 0, 0.3, 0.8, 1 })
        {
            var sits = pegasus.Times.SeatOn(bare);
            Assert.Equal(sits.Position.Y, pegasus.Times.SeatAt(sits.Position.Z).Position.Y, 4);
            Assert.True(RiderLeans.InTheSaddle(pegasus.Lean.Of(sits, 0.7, 9), pegasus), $"{bare}");
            Assert.False(RiderLeans.InTheSaddle(new(sits.Position + new Vector3(0, 0.03f, 0), sits.Orientation), pegasus), $"{bare}");
        }
        Assert.False(RiderLeans.InTheSaddle(pegasus.Times.SeatOn(1), Mounts.Default));
        Assert.False(RiderLeans.InTheSaddle(new(seat.Position + new Vector3(0, -0.2f, 0), seat.Orientation), Mounts.Default));
        Assert.False(RiderLeans.InTheSaddle(new(seat.Position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.2f)), Mounts.Default));
    }

    [Fact]
    public void OurNumberGoesIntoTheFirstFreePlaceOfTheGraph()
    {
        Assert.Equal(144, Unsafe.SizeOf<GraphNumbers>());
        GraphNumbers numbers = default;
        for (uint i = 0; i < 12; i++) Assert.True(numbers.Set(100 + i, i));
        Assert.True(numbers.Set(HorseTurns.Turn, 0.5f));
        Assert.True(numbers.Set(HorseTurns.Turn, -0.5f));
        Assert.Equal((HorseTurns.Turn, -0.5f), (numbers.Numbers[12].Name, numbers.Numbers[12].Value));
        Assert.Equal(-0.5f, numbers.Get(HorseTurns.Turn));
        Assert.Equal(0u, numbers.Numbers[13].Name);
        for (uint i = 0; i < 3; i++) Assert.True(numbers.Set(200 + i, i));
        Assert.False(numbers.Set(300, 1));
    }

    /// <summary>The lean comes with the turn or a moment before it, builds up without a jump, and is gone when the turn is.</summary>
    [Fact]
    public void ItLeansNoLaterThanItTurns()
    {
        var handling = new Handling(Mounts.Default.Reins);
        handling.Take(0, 12, 0);
        double turned = 0, bent = 0, last = 0, yaw = 0;
        ulong step = 0;
        for (var t = 0.0; t < 3; t += 1 / 30.0)
        {
            var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump, ++step, step,
                Vector2.Normalize(new Vector2(t < 1.5 ? 1 : 0, 1)), Vector3.UnitZ, PlayerInputButtons.Sprint, 0, 0);
            handling.Step(new HandlingStep(1 / 30.0, keys, RiderStance.None, 12, yaw, false, false));
            yaw = handling.Heading;
            var share = handling.Turn / Reins.TurnRate(handling.Pace);
            if (turned == 0 && share > 0.5) turned = t;
            if (bent == 0 && handling.Bend > 0.5) bent = t;
            Assert.True(Math.Abs(handling.Bend - last) < 0.2, $"{last:0.00} -> {handling.Bend:0.00} at {t:0.00}");
            last = handling.Bend;
        }
        Assert.True(bent <= turned, $"it turns at {turned:0.00} s and leans at {bent:0.00} s");
        Assert.Equal(0, handling.Bend, 0.02);
    }
}
