// SPDX-License-Identifier: MIT
// What a player sees as a dragon brings a tree down: what comes over the line, when it is shown, and how much of it.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class TreesSeenTests
{
    private sealed class Screen : IFireScreen
    {
        internal readonly List<(string Look, WorldPosition At, Quaternion Turn, float Size, float Share)> Shown = [];
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => Once(look, at, turn, size, 1);
        public void Once(string look, WorldPosition at, Quaternion turn, float size, float share) => Shown.Add((look, at, turn, size, share));
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
        {
            (mouth, way) = (default, default);
            return JawsSeen.Nowhere;
        }
        public WorldPosition? Throat(EntityId body) => null;
        public void Burns(WorldPosition at, double seconds, float metres) { }
        public VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told) => VfxHandle.None;
        public void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told) { }
        public VfxHandle Fire(WorldPosition mouth, WorldPosition to, float metres, bool splashes) => VfxHandle.None;
        public void Aim(VfxHandle fire, WorldPosition mouth, WorldPosition to, float metres, bool splashes) { }
        public void End(VfxHandle look, bool atOnce) { }
        public void Thins(VfxHandle look, float share) { }
        public void Fades(VfxHandle look, float left) { }
    }

    private static readonly WorldPosition s_at = new(10, 105, 20);
    private static DragonFellsWord Crash(float after = 0) => new(s_at, Vector3.UnitZ, 1, after);

    [Fact]
    public void SplintersFlyOnAsSheIsThereAndFlamesStandUp()
    {
        var screen = new Screen();
        var trees = new TreesSeen(new FireRoom(screen));
        Assert.False(trees.Any);
        trees.Hear(Crash(0.2f));
        trees.Hear(new(s_at, Vector3.Zero, 1.4f, 0));
        trees.Step(100);
        var (look, at, turn, size, share) = Assert.Single(screen.Shown);
        Assert.Equal((DragonKinds.Torch, s_at, Quaternion.Identity, 1.4f, 1f), (look, at, turn, size, share));
        trees.Step(100.1);
        Assert.Single(screen.Shown);
        trees.Step(100.25);
        Assert.Equal(DragonKinds.Fells, screen.Shown[^1].Look);
        var up = Vector3.Transform(Vector3.UnitY, screen.Shown[^1].Turn);
        Assert.True(up.Z > 0.85f && up.Y is > 0.2f and < 0.6f, $"{up}");
        Assert.False(trees.Any);
        trees.Hear(Crash());
        trees.End();
        Assert.False(trees.Any);
    }

    /// <summary>A wood falls as fast as the server lets it, for ten seconds: there are never more pieces than one screen may have, and each tree still has some.</summary>
    [Fact]
    public void AWholeWoodStaysUnderTheCeilingAndEachTreeIsSeen()
    {
        var screen = new Screen();
        var room = new FireRoom(screen);
        var trees = new TreesSeen(room);
        var fallen = 0;
        for (var i = 0; i < 600; i++)
        {
            var now = i / 60.0;
            room.Begins(now, s_at, false);
            for (; fallen < now * 2 * OwnNumbers.TreesASecond; fallen++) trees.Hear(fallen % 2 == 0 ? Crash() : new(s_at, Vector3.Zero, 1, 0));
            trees.Step(now);
            room.Fits();
            Assert.InRange(room.Pieces(now), 0, FireRoom.Most);
        }
        Assert.Equal(fallen, screen.Shown.Count);
        Assert.All(screen.Shown, s => Assert.InRange(s.Share, FireRoom.Least, 1));
    }

    [Fact]
    public void WhatCantBeDrawnIsLeftOut()
    {
        Assert.True(Crash().Sound);
        Assert.True(new DragonFellsWord(s_at, Vector3.Zero, 1, 0) is { Sound: true, Burns: true });
        Assert.All(new DragonFellsWord[]
        {
            Crash(-1), Crash(5), Crash(float.NaN), Crash() with { At = new(double.NaN, 0, 0) }, Crash() with { Way = new(0, 0, 3) }, Crash() with { Way = new(float.NaN, 0, 1) }, Crash() with { Size = 0 },
            Crash() with { Size = 50 },
        }, word => Assert.False(word.Sound, $"{word}"));
        var trees = new TreesSeen(new Screen());
        trees.Hear(Crash(5));
        Assert.False(trees.Any);
        for (var i = 0; i < 500; i++) trees.Hear(Crash(1));
        trees.Step(0);
        for (var i = 0; i < 500; i++) trees.Hear(Crash(1));
        var screen = new Screen();
        trees = new TreesSeen(screen);
        for (var i = 0; i < 500; i++) trees.Hear(Crash());
        trees.Step(0);
        Assert.Equal(TreesSeen.Most, screen.Shown.Count);
    }
}
