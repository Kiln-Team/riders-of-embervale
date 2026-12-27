// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How a turn runs through the ridden dragon, and that it runs smoothly on every screen.</summary>
public class OwnLeanTests(ITestOutputHelper output)
{
    private const double Step = 1 / 30.0;

    /// <summary>Her rider looks to the right by so many degrees after a second of straight flight.</summary>
    private static List<(double At, double Bank, double Asked, double Turn, double Head, double Tail, double Looks, double Heads)> Turns(double yaw, double seconds = 4, double speed = 35)
    {
        var (way, looks, lean) = (new OwnWay(new(0, 0, (float)speed), Quaternion.Identity), new OwnLooks(), new OwnLean());
        var all = new List<(double, double, double, double, double, double, double, double)>();
        for (var at = -1.0; at < seconds; at += Step)
        {
            var order = way.Step(Step, OwnWayTests.Keys(0, yaw: at < 0 ? 0 : yaw), true, null, out _);
            _ = looks.Step(Step, way, null, false);
            lean.Step(Step, way.LeanAsked, order.Bank, way.LeanRolls, null, looks.Whipping);
            all.Add((at, order.Bank, way.LeanAsked, lean.Turn, lean.Head, lean.Tail, lean.Looks, way.Heading));
        }
        return all;
    }

    /// <summary>A lean that was there after .7 s and went from one side to the other in .8 s was too quick for something so big; the first version, .9 and 1.4 s,
    /// was too heavy. So her body begins slowly and swings out; her way turns as tightly as before.</summary>
    [Theory]
    [InlineData(26)]
    [InlineData(35)]
    [InlineData(56)]
    public void HerWeightComesRoundSlowly(double speed)
    {
        OwnWay way = new(new(0, 0, (float)speed), Quaternion.Identity);
        for (var i = 0; i < 180; i++) way.Step(Step, OwnWayTests.Keys(0), true, null, out _);
        double Until(double side, float bank, out float fastest)
        {
            fastest = 0;
            for (var at = Step; at < 5; at += Step)
            {
                var was = way.LeanRolls;
                var now = way.Step(Step, OwnWayTests.Keys(0, side), true, null, out _).Bank;
                fastest = MathF.Max(fastest, (float)Math.Abs(way.LeanRolls));
                Assert.True(Math.Abs(way.LeanRolls - was) <= OwnNumbers.RollGathers * Step * 1.01, $"{was} {way.LeanRolls}");
                if (now * Math.Sign(side) >= bank) return at;
            }
            return 5;
        }

        var begins = Until(1, 6, out _);
        var there = begins + Until(1, 54, out var into);
        for (var i = 0; i < 240; i++) way.Step(Step, OwnWayTests.Keys(0, 1), true, null, out _);
        var over = Until(-1, 48, out var across);
        output.WriteLine($"{begins:0.00} {there:0.00} {over:0.00} s, {into:0} {across:0} degrees a second");
        Assert.InRange(begins, 0.15, 0.25);
        Assert.InRange(there, 0.85, 1.05);
        Assert.InRange(over, 1.15, 1.45);
        Assert.InRange(across, 80, 105);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(60)]
    [InlineData(150)]
    [InlineData(-60)]
    public void WingsFirstThenHerBodyAndHerHeadCalmly(double yaw)
    {
        var (all, side) = (Turns(yaw), Math.Sign(yaw));
        double Reaches(Func<(double At, double Bank, double Asked, double Turn, double Head, double Tail, double Looks, double Heads), double> of, double much)
        {
            var i = all.FindIndex(s => s.At >= 0 && of(s) * side >= much);
            var (was, now) = (of(all[i - 1]) * side, of(all[i]) * side);
            return all[i].At - Step * (now - much) / (now - was);
        }
        double Half(Func<(double At, double Bank, double Asked, double Turn, double Head, double Tail, double Looks, double Heads), double> of) => Reaches(of, all.Max(s => of(s) * side) / 2);
        // Each counted by its own whole; and wings and neck are ahead of what her lean alone would show. Her head was first until 24 December, when it turned too quickly after the mouse.
        var (head, turn, body, tail) = (Half(s => s.Looks), Half(s => s.Turn), Half(s => s.Bank), Half(s => -s.Tail));
        // Into the hardest turn it goes farthest, and as calmly: there it is there a moment after her tail.
        output.WriteLine($"wings {turn:0.00}, head {head:0.00}, body {body:0.00}, tail {tail:0.00} s");
        Assert.True(turn < body && body < tail && turn < head && head < tail + 0.1, $"{turn:0.00} {head:0.00} {body:0.00} {tail:0.00}");
        // It sets off and comes back without a jerk, and is never quicker than a heavy head.
        double Seen((double At, double Bank, double Asked, double Turn, double Head, double Tail, double Looks, double Heads) s) => s.Head * OwnHead.SideMost + s.Turn * OwnNumbers.ClipsBend;
        var fast = all.Zip(all.Skip(1), (a, b) => (Seen(b) - Seen(a)) / Step).ToList();
        // What one sees of it is what was meant: its own number reaches far enough to take off what the clips do.
        Assert.All(all, s => Assert.Equal(s.Looks, Seen(s), 3));
        output.WriteLine($"her head: {fast.Max(Math.Abs):0} degrees a second at most, {fast.Zip(fast.Skip(1), (a, b) => Math.Abs(b - a) / Step).Max():0} more in a second");
        Assert.All(fast, f => Assert.InRange(f, -35, 35));
        Assert.All(fast.Zip(fast.Skip(1)), p => Assert.InRange(Math.Abs(p.Second - p.First) / Step, 0, 120));
        // It is never far ahead of her, and never on the other side of the turn.
        Assert.All(all, s => Assert.InRange(s.Looks * side, -1, OwnNumbers.HeadInto + 1));
        Assert.All(new[] { (0.2, 0.004), (0.4, 0.015), (0.6, 0.03) }, p => Assert.InRange(Reaches(s => OwnLean.Shape(s.Bank), p.Item1) - Reaches(s => s.Turn, p.Item1), p.Item2, 0.25));
        // Level again at the end; and nothing jumps from one step to the next.
        Assert.All(all.Zip(all.Skip(1)), p => Assert.True(Math.Abs(p.First.Turn - p.Second.Turn) < 0.2 && Math.Abs(p.First.Head - p.Second.Head) < 0.2 && Math.Abs(p.First.Tail - p.Second.Tail) < 0.2, $"{p.First} {p.Second}"));
    }

    [Fact]
    public void AGentleTurnShowsAndATrembleOfTheHandDoesNot()
    {
        Assert.InRange(OwnLean.Shape(15), 0.4, 0.5);
        Assert.InRange(OwnLean.Shape(0.3), 0.001, 0.03);
        Assert.Equal(1, OwnLean.Shape(60), 6);
        Assert.Equal(-OwnLean.Shape(25), OwnLean.Shape(-25), 6);
        // Without a corner where the straight part ends.
        Assert.Equal(OwnLean.Shape(2.999), OwnLean.Shape(3.001), 3);
    }

    [Fact]
    public void StraightOnEverythingIsInTheMiddleAndItsPlaceIsKept()
    {
        var lean = new OwnLean();
        lean.Step(Step, 0, 0, 0);
        Assert.Equal((0, 0, 0), (lean.Turn, lean.Head, lean.Tail));
        for (var i = 0; i < 300; i++)
        {
            lean.Step(Step, 90, i / 5.0, i < 299 ? 6 : 0);
            Assert.InRange(lean.Turn, 0, 1);
            Assert.InRange(lean.Head, -0.9, 0.9);
            Assert.InRange(lean.Tail, -0.9, 0.9);
        }
        Assert.InRange(lean.Turn, 0.98, 1);
    }

    [Fact]
    public void TheTailSwingsPastOnceAndRests()
    {
        var lean = new OwnLean();
        List<double> tail = [];
        for (var i = 0; i < 180; i++)
        {
            // She rolls to 40 degrees in half a second and stays there.
            var has = Math.Min(40, i * Step * 80);
            lean.Step(Step, 40, has, has < 40 ? 80 : 0);
            tail.Add(lean.Tail);
        }
        var rests = tail[^1];
        Assert.InRange(rests, -0.38, -0.32);
        // Heavy: it is out furthest more than a third of a second after she has stopped rolling, not together with her.
        Assert.True(tail.Min() < rests - 0.1, $"{tail.Min()} {rests}");
        Assert.InRange(tail.IndexOf(tail.Min()) * Step, 0.75, 1.1);
        Assert.All(tail.Skip(90), t => Assert.InRange(t, rests - 0.03, rests + 0.03));
    }

    [Fact]
    public void AHardTurnStaysShownUntilSheIsInIt()
    {
        var (kept, let) = (new OwnLean(), new OwnLean());
        for (var i = 0; i < 18; i++)
        {
            // Two pictures of a quick hand, and nothing after it.
            var asked = i < 2 ? 60 : 0;
            kept.Step(Step, asked, i * 2, 60, null, true);
            let.Step(Step, asked, i * 2, 60);
        }
        Assert.InRange(kept.Turn, 0.9, 1);
        Assert.InRange(let.Turn, -0.1, 0.3);
        for (var i = 0; i < 40; i++) kept.Step(Step, 0, 0, 0);
        Assert.InRange(kept.Turn, -0.02, 0.02);
    }

    [Fact]
    public void WhileTheyAimHerHeadIsOnTheMarkAndComesBackSmoothly()
    {
        var lean = new OwnLean();
        for (var i = 0; i < 60; i++) lean.Step(Step, 30, 30, 0);
        lean.Step(Step, 30, 30, 0, -1);
        Assert.Equal(-1, lean.Head);
        var was = lean.Head;
        for (var i = 0; i < 60; i++)
        {
            lean.Step(Step, 30, 30, 0);
            Assert.True(Math.Abs(lean.Head - was) < 0.25, $"{i}: {was} {lean.Head}");
            was = lean.Head;
        }
        Assert.InRange(lean.Looks, OwnNumbers.HeadInto * OwnLean.Shape(30) - 1, OwnNumbers.HeadInto * OwnLean.Shape(30) + 1);
    }

    // ---- on the screens

    private static readonly uint[] s_ids = [11, 12, 13, 14];

    private static GraphNumbers Says(double turn, double climb, double look, double ridden)
    {
        var numbers = new GraphNumbers();
        Tell(ref numbers, turn, climb, look, ridden);
        return numbers;
    }

    private static void Tell(ref GraphNumbers numbers, double turn, double climb, double look, double ridden)
    {
        double[] all = [turn, climb, look, ridden];
        for (var i = 0; i < all.Length; i++) numbers.Set(s_ids[i], (float)all[i]);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(37)]
    public void AScreenDrawsThirtyStepsASecondAsOneSmoothMove(int pictures)
    {
        var clock = 0.0;
        var screen = new DragonPictures(() => clock);
        var numbers = Says(0, 0, 4, 4);
        static double Real(double at) => Math.Sin(at * 2.5);
        double told = -1, was = 0, wasFast = 0;
        for (var i = 0; clock < 4; i++, clock = i / (double)pictures)
        {
            var tick = Math.Floor(clock * 30 + 1e-9) / 30;
            // The server says each new value once; until then our own stays.
            if (tick != told) Tell(ref numbers, Real(told = tick), 0, 4, 4);
            screen.Goes(new(5), ref numbers, s_ids);
            double at = numbers.Get(s_ids[0])!.Value, fast = (at - was) * pictures;
            if (clock > 0.5)
            {
                Assert.InRange(at - Real(clock - DragonPictures.Late), -0.07, 0.07);
                // Its speed never leaps, as it would with steps: those stand still in one picture and go twice as fast in the next.
                Assert.True(Math.Abs(fast - wasFast) < 45.0 / pictures + 0.1, $"{clock:0.000}: {wasFast:0.00} {fast:0.00}");
            }
            (was, wasFast) = (at, fast);
        }
        Assert.Equal(4, numbers.Get(s_ids[2])!.Value, 4);
        Assert.Equal(4, numbers.Get(s_ids[3])!.Value, 4);
    }

    [Fact]
    public void WhatMeansSomethingElseIsTakenAtOnceAndSoIsADragonJustSeen()
    {
        var clock = 0.0;
        var screen = new DragonPictures(() => clock);
        var numbers = Says(0.5, 0, 0, 3);
        screen.Goes(new(5), ref numbers, s_ids);
        Assert.Equal(0.5f, numbers.Get(s_ids[0]));
        clock += 0.016;
        Tell(ref numbers, 0.6, 0, 4, 4);
        screen.Goes(new(5), ref numbers, s_ids);
        Assert.Equal(4f, numbers.Get(s_ids[2]));                                          // the tail's layer has begun: nothing between shows
        Assert.InRange(numbers.Get(s_ids[0])!.Value, 0.5f, 0.55f);
        Assert.InRange(numbers.Get(s_ids[3])!.Value, 3f, 3.5f);
        clock += 2;                                                                      // she was out of sight
        Tell(ref numbers, -0.4, 0, 4, 4);
        screen.Goes(new(5), ref numbers, s_ids);
        Assert.Equal(-0.4f, numbers.Get(s_ids[0]));
    }

    [Fact]
    public void WhenTheServerSaysNoMoreItComesToRestThere()
    {
        var clock = 0.0;
        var screen = new DragonPictures(() => clock);
        var numbers = Says(0, 0, 4, 4);
        screen.Goes(new(5), ref numbers, s_ids);
        Tell(ref numbers, 0.8, 0, 4, 4);
        for (var i = 0; i < 60; i++, clock += 1 / 60.0) screen.Goes(new(5), ref numbers, s_ids);
        Assert.Equal(0.8, numbers.Get(s_ids[0])!.Value, 3);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(1.9, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    public void OnlyADragonWithSomebodyOnHerIsDrawnThatWay(double ridden, bool ours) => Assert.Equal(ours, DragonPictures.Carries(Says(0, 0, 0, ridden), s_ids));
}
