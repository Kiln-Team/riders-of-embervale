// SPDX-License-Identifier: MIT
// Where a tamed dragon's head points her fire: what one sees of it, what burns, and where the fire leaves her mouth are one thing.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnHeadTests
{
    private static readonly DragonFireTable s_aim = DragonTables.RideAim;

    [Fact]
    public void TheAnimatorsNumbersAreOurs()
    {
        Assert.Equal((OwnNumbers.HeldAt + OwnNumbers.DrawsFor, OwnNumbers.NeckSide), (s_aim.First, s_aim.SideAt1), (x, y) => Math.Abs(x.Item1 - y.Item1) < 1e-6 && x.Item2 == y.Item2);
        Assert.Equal((-OwnNumbers.NeckSide, OwnNumbers.NeckSide), (s_aim.Sides[0], s_aim.Sides[^1]));
        // Straight and level and standing in the air there is a pose for all her neck may do.
        foreach (var nose in new[] { 0, OwnNumbers.StandsNose })
        {
            var (least, most) = OwnAiming.Limits(nose);
            Assert.InRange(least - nose, s_aim.Heights[0], s_aim.Heights[^1]);
            Assert.InRange(most - nose, s_aim.Heights[0], s_aim.Heights[^1]);
        }
        Assert.Equal((0, 0), OwnHead.Numbers(0, OwnHead.Rests));
        var ((left, low), (right, high)) = (OwnHead.Numbers(s_aim.Sides[0], s_aim.Heights[0]), OwnHead.Numbers(s_aim.Sides[^1], s_aim.Heights[^1]));
        Assert.Equal((-1, 1), (left, right));
        Assert.InRange(low, -1.9, -1.88);
        Assert.InRange(high, 1.11, 1.12);
    }

    [Fact]
    public void AWayAndItsAnglesAreOneThing()
    {
        for (var side = -70; side <= 70; side += 10)
            for (var height = -105; height <= 30; height += 15)
            {
                var way = OwnHead.Way(side, height);
                Assert.Equal(1, way.Length(), 0.0001);
                var (s, h) = OwnHead.Of(way);
                Assert.True(Math.Abs(s - side) < 0.01 && Math.Abs(h - height) < 0.01, $"{side} {height}: {s} {h}");
            }
        Assert.True((OwnHead.Way(0, -90) + Vector3.UnitY).Length() < 0.0001f && OwnHead.Way(30, 0).X > 0.49f);
    }

    [Fact]
    public void HerMouthIsWhereThePosesHaveIt()
    {
        foreach (var look in OwnClipSet.Burning)
        {
            var clip = OwnClipSet.Made.Fire(look).Clip.Name;
            Assert.True((OwnHead.Mouth(clip, 0, 0, OwnHead.Rests) + DragonNumbers.Turns - s_aim.Home[clip]).Length() < 0.001f, clip);
            Assert.True((OwnHead.Mouth(clip, 1, 0, OwnHead.Rests) + DragonNumbers.Turns - s_aim.Home[clip + "_right"]).Length() < 0.001f, clip);
            Assert.True((OwnHead.Mouth(clip, -1, 0, OwnHead.Rests) + DragonNumbers.Turns - s_aim.Home[clip + "_left"]).Length() < 0.001f, clip);
        }
        Vector3 Reaches(double side, double height) => OwnHead.Mouth("burn_glide", 0, side, height) - OwnHead.Mouth("burn_glide", 0, 0, OwnHead.Rests);
        for (var i = 0; i < s_aim.Sides.Length; i++)
            for (var j = 0; j < s_aim.Heights.Length; j++)
                Assert.True((Reaches(s_aim.Sides[i], s_aim.Heights[j]) - s_aim.Reach[i][j]).Length() < 0.001f, $"{s_aim.Sides[i]} {s_aim.Heights[j]}");
        // Down her mouth goes down and back, to the side it goes there; and nowhere it jumps.
        var down = Reaches(0, -65);
        Assert.True(down.Y < -0.9f && down.Z < -0.5f && Math.Abs(down.X) < 0.05f, $"{down}");
        Assert.InRange(Reaches(70, -20).X, 1.8f, 2.3f);
        for (var at = -105.0; at < 30; at += 1)
            Assert.True((Reaches(at / 1.5, at) - Reaches((at + 1) / 1.5, at + 1)).Length() < 0.08f, $"{at}");
    }

    /// <summary>What the graph is told in a step, back as a way: what everybody sees of her head.</summary>
    private static Vector3 Seen(FakeOwn.Body her) =>
        Vector3.Transform(OwnHead.Way((her.Step.Jerks - 3) * s_aim.SideAt1, her.Step.Climb * s_aim.HeightAt1 + s_aim.HeightAt0), her.Told!.Value.Attitude);   // the pose, the way of the fire and how she lies are of one order

    /// <summary>However they fly and throw the mouse about: while the fire comes out, her head points where it goes. And no number jumps when it begins to mean something else, or ends to.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void WhatOneSeesIsWhatBurns(int seed)
    {
        var random = new Random(seed);
        var game = FakeOwn.Flying();
        var (burnt, worst) = (0, 0.0);
        // The second number goes home from the farthest aim down to the steepest climb in the time that numbers have for it, and in the middle of that fastest.
        var home = 3 * (Wings.Smooth(0.5 + game.Step / OwnNumbers.ScalesIn / 2) - Wings.Smooth(0.5 - game.Step / OwnNumbers.ScalesIn / 2));
        (double Head, double Climb)? was = null;
        var clip = "";
        for (var i = 0; i < 90; i++)
        {
            (game.Yaw, game.Pitch) = (game.Yaw + random.NextDouble() * 160 - 80, random.NextDouble() * 110 - 75);
            game.Hold(random.Next(-1, 2), random.Next(-1, 2), (random.Next(3) == 0 ? PlayerInputButtons.Sprint : 0) | (random.Next(6) == 0 ? PlayerInputButtons.Jump : 0)).Aims(random.Next(4) > 0);
            if (random.Next(2) == 0) game.Shoots(keeps: random.Next(3) > 0);
            for (var n = random.Next(4, 40); n > 0; n--)
            {
                game.Run(game.Step);
                var her = game.Dragon;
                (double Head, double Climb) now = (her.Step.Jerks, her.Step.Climb);
                // What she does by herself is shown with other clips, and those count the numbers in their own way.
                if (was is { } before && Ridden(clip) && Ridden(her.Step.Clip.Name))
                    Assert.True(Math.Abs(now.Head - before.Head) < 0.35 && (Math.Abs(now.Climb - before.Climb) < home || Level(her.Step.Clip.Name)) || Goes(before, now, clip, her.Step.Clip.Name), $"{game.Clock:0.00}: {before} {now}, {clip} {her.Step.Clip.Shown}");
                (was, clip) = (now, her.Step.Clip.Shown);
                if (her.Breath is not { Burns: true } breath) continue;
                Assert.StartsWith("burn_", her.Step.Clip.Name, StringComparison.Ordinal);
                burnt++;
                worst = Math.Max(worst, Math.Acos(Math.Clamp(Vector3.Dot(Seen(her), breath.Way), -1, 1)) * 180 / Math.PI);
            }
        }
        Assert.True(burnt > 200 && worst < 0.5, $"{burnt} steps with fire, at worst her head was {worst:0.0} degrees beside it");

        // Far to one side a small way is many degrees of the pose's height. What one sees is the way itself, and against her body that goes as quickly as her neck turns and her body rolls under it.
        bool Goes((double Head, double Climb) from, (double Head, double Climb) to, string before, string now) => before.StartsWith("burn_", StringComparison.Ordinal) && now.StartsWith("burn_", StringComparison.Ordinal)
            && Math.Acos(Math.Clamp(Vector3.Dot(Points(from), Points(to)), -1, 1)) * 180 / Math.PI < (OwnNumbers.NeckFastest + OwnNumbers.RollsMost) * game.Step;
        static Vector3 Points((double Head, double Climb) at) => OwnHead.Way((at.Head - 3) * s_aim.SideAt1, at.Climb * s_aim.HeightAt1 + s_aim.HeightAt0);
        // These clips don't know the second number (blocks/dragon.animations.json): on her way out of the fire, or up from the ground, it may go as fast as it likes.
        static bool Level(string clip) => clip is "ride_unfold" or "ride_rise_up" or "ride_take_off";
        static bool Ridden(string clip) => clip.StartsWith("ride_", StringComparison.Ordinal) || clip.StartsWith("burn_", StringComparison.Ordinal);
    }
}
