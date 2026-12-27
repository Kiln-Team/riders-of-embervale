// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The lines behind the tips of a pegasus's wings: <see cref="AirMarks.Streaks"/>, <see cref="TrailWord"/>, <see cref="DrawnEye"/>, <see cref="AirTrails"/>.</summary>
public sealed class AirTrailsTests
{
    private static readonly AirMarks Marks = Mounts.Find("pegasus")!.Air!.Marks;
    private static readonly EntityId Pegasus = new(77);
    private static readonly WorldPosition Eye = new(5120.25, 640.5, -3072.75);

    private sealed class Player : ITrailPlayer
    {
        internal readonly Dictionary<uint, (Slot Tip, TrailWord Word)> Lines = [];
        internal string Look = Marks.Streak!.Look;
        internal int Asked;
        internal bool Mute;
        private uint _next;

        public VfxHandle Begin(string look, EntityId pegasus, Slot tip, TrailWord word)
        {
            Assert.Equal((Look, Pegasus), (look, pegasus));
            Asked++;
            if (Mute) return VfxHandle.None;
            Lines[++_next] = (tip, word);
            return new(_next);
        }
        public bool Plays(VfxHandle line) => Lines.ContainsKey(line.Value);
        public void Tell(VfxHandle line, TrailWord word) { if (Lines.TryGetValue(line.Value, out var it)) Lines[line.Value] = (it.Tip, word); }
        public void End(VfxHandle line) => Lines.Remove(line.Value);
    }

    private static TrailWord Word(double strong) => TrailWord.Of(Eye, Vector3.UnitZ, strong);

    [Fact]
    public void WingsAloneLeaveAFaintLineAndADiveAStrongOne()
    {
        double At(double speed) => Marks.Streaks(AirLook.Glide, speed, speed, EffectsAmount.Full);
        Assert.Equal(0, At(14));
        Assert.Equal(0, At(19));
        Assert.InRange(At(24), 0.2, 0.5);            // as fast as it gets by its wings
        Assert.Equal(1, Marks.Streaks(AirLook.Stoop, 40, 40, EffectsAmount.Full));
        Assert.Equal(0, Marks.Streaks(null, 40, 40, EffectsAmount.Full));
    }

    [Fact]
    public void ARollLeavesItsScrewAtAnySpeedAndABeatDoesNot()
    {
        Assert.Equal(1, Marks.Streaks(AirLook.RollLeft, 16, 33, EffectsAmount.Full));
        Assert.Equal(1, Marks.Streaks(AirLook.RollRight, 16, 33, EffectsAmount.Full));
        Assert.Equal(0, Marks.Streaks(AirLook.RollRight, 16, 16, EffectsAmount.Full));   // it begins and ends softly
        Assert.Equal(0, Marks.Streaks(AirLook.Flap, 10, 27, EffectsAmount.Full));
    }

    [Fact]
    public void TheServersAmountOfEffectsCounts()
    {
        Assert.Equal(0, Marks.Streaks(AirLook.Stoop, 45, 45, EffectsAmount.Off));
        Assert.Equal(0.5, Marks.Streaks(AirLook.Stoop, 45, 45, EffectsAmount.Reduced));
    }

    /// <summary>Taken apart as shaders/trail.hlsl does it, behind what Kiln does to the numbers on their way.</summary>
    [Fact]
    public void TheShaderGetsTheCameraBackAsItWas()
    {
        static double Light(byte b) => b / 255.0 is var c && c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        foreach (var (at, way) in new[] { (Eye, new Vector3(0.3f, -0.5f, 0.8f)), (new WorldPosition(-8000.3, -200, 8191), -Vector3.UnitX), (new WorldPosition(16000.7, 1500.2, 3.3), Vector3.UnitY) })
        {
            var ahead = Vector3.Normalize(way);
            var word = TrailWord.Of(at, ahead, 0.4);
            Assert.All(new[] { word.X, word.Y, word.Z }, v => Assert.InRange(v, 0f, 16f));
            Assert.InRange(at.DistanceTo(new((word.X - 4.0) * 2048, (word.Y - 4.0) * 2048, (word.Z - 4.0) * 2048)), 0, 0.004);
            var back = Vector3.Normalize(new((float)(Light(word.Look.R) * 2 - 1), (float)(Light(word.Look.G) * 2 - 1), (float)(Light(word.Look.B) * 2 - 1)));
            Assert.InRange(Vector3.Dot(back, ahead), 0.9999f, 1.0001f);        // within 0.8 degrees
            Assert.Equal(102, word.Look.A);
        }
    }

    [Fact]
    public void TheCameraIsTakenOnePictureAhead()
    {
        var eye = new DrawnEye();
        Assert.Equal(Eye, eye.Next(10, Eye));
        var moved = new WorldPosition(Eye.X, Eye.Y, Eye.Z + 1.5);
        Assert.Equal(Eye.Z + 2.25, eye.Next(12, moved).Z, 6);                    // two pictures for 1.5 m
        Assert.Equal(Eye.Z + 2.25, eye.Next(12, moved).Z, 6);                    // the other pegasus asks in the same one
        var cut = new WorldPosition(Eye.X + 300, Eye.Y, Eye.Z);
        Assert.Equal(cut, eye.Next(13, cut));                                    // a jump is no speed
        Assert.Equal(Eye, eye.Next(2, Eye));                                     // another world counts from the beginning
    }

    [Fact]
    public void BothTipsBeginTogetherAreToldAndEndWhenItHasBeenSlow()
    {
        var (player, now) = (new Player(), 100.0);
        var lines = new AirTrails(player, Pegasus, Marks.Streak!.Look, Marks.Tips);
        lines.Step(now, Word(0));
        lines.Step(now, null);
        Assert.Equal(0, player.Asked);
        lines.Step(now += 0.03, Word(0.3));
        Assert.True(lines.Runs);
        Assert.Equal([Slot.Generic04, Slot.Generic05], player.Lines.Values.Select(l => l.Tip).Order());
        lines.Tell(Word(0.9));
        Assert.All(player.Lines.Values, l => Assert.Equal(Word(0.9), l.Word));
        // It leaves the picture: nobody draws it, nobody tells them, and the step says nothing is laid.
        lines.Step(now += 0.03, Word(0));
        Assert.All(player.Lines.Values, l => Assert.Equal(0, l.Word.Look.A));
        lines.Step(now += 1, Word(0));
        Assert.True(lines.Runs);
        lines.Step(now += 1, Word(0));
        Assert.False(lines.Runs);
        Assert.Empty(player.Lines);
        lines.Tell(Word(1));                                                     // too late: nothing to tell
        Assert.Empty(player.Lines);
    }

    [Fact]
    public void WhatTheGameTookAwayOrRefusedIsTriedAgainAndNotAtEveryStep()
    {
        var (player, now) = (new Player { Mute = true }, 100.0);
        var lines = new AirTrails(player, Pegasus, Marks.Streak!.Look, Marks.Tips);
        for (var i = 0; i < 30; i++) lines.Step(now += 0.03, Word(1));
        Assert.Equal(2, player.Asked);
        player.Mute = false;
        for (var i = 0; i < 60; i++) lines.Step(now += 0.03, Word(1));
        Assert.Equal(4, player.Asked);
        player.Lines.Remove(player.Lines.Keys.First());
        for (var i = 0; i < 80; i++) lines.Step(now += 0.03, Word(1));
        Assert.Equal(2, player.Lines.Count);                                     // the one that was left was ended, and both begun anew
        lines.End();
        Assert.Empty(player.Lines);
    }

    [Fact]
    public void WhatRushesPastHangsOnTheBodyAndEndsLikeTheLines()
    {
        var player = new Player { Look = Marks.Rush!.Look };
        var rush = new AirTrails(player, Pegasus, Marks.Rush!.Look, Slot.Root);
        rush.Step(1, Word(0));
        Assert.False(rush.Runs);
        rush.Step(2, Word(.5));
        Assert.Equal(Slot.Root, Assert.Single(player.Lines.Values).Tip);
        rush.Tell(Word(1));
        Assert.Equal(255, Assert.Single(player.Lines.Values).Word.Look.A);
        rush.Step(2.1, Word(0));
        Assert.Equal(0, Assert.Single(player.Lines.Values).Word.Look.A);
        rush.Step(2 + AirTrails.Lingers + .1, Word(0));
        Assert.False(rush.Runs);
        Assert.Empty(player.Lines);
    }
}
