// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The cloud of fire that rolls out from under her: where it hurts (<see cref="FireCloud"/>), that it is where it is seen, and how the players' games hear of it.</summary>
public sealed class FireCloudTests
{
    private static readonly EntityId She = new(500);
    private static readonly WorldPosition Feet = new(1000, 100, 2000);

    // ---------------------------------------------------------------------------------------------------------- the picture

    private static readonly string Shader = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "shaders", "cloud.hlsl"));

    private static float InShader(string name) => float.Parse(Regex.Match(Shader, $@"static const float [^;]*\b{name} = ([0-9.]+)f").Groups[1].Value, CultureInfo.InvariantCulture);

    [Fact]
    public void WhatBurnsIsWhatHurts()
    {
        (string, float)[] here = [("Middle", FireCloud.Middle), ("Walks", FireCloud.Walks), ("Full", FireCloud.Full), ("Opens", FireCloud.Opens), ("Grows", FireCloud.Grows), ("Eases", FireCloud.Eases),
            ("High", FireCloud.High), ("Falls", FireCloud.Falls), ("Presses", FireCloud.Presses), ("Lies", FireCloud.Lies), ("Bearings", FireCloud.Bearings), ("Cools", FireCloud.Cools)];
        Assert.Equal(here, here.Select(n => (n.Item1, InShader(n.Item1))));
        var patches = Regex.Matches(Shader[Shader.IndexOf("Patches[6]", StringComparison.Ordinal)..Shader.IndexOf("};", StringComparison.Ordinal)], @"float3\(([-0-9.]+)f, ([-0-9.]+)f, ([-0-9.]+)f\)");
        Assert.Equal(FireCloud.Patches, patches.Select(m => new Vector3(Value(m, 1), Value(m, 2), Value(m, 3))));

        static float Value(Match m, int i) => float.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------------------------------------------------------------------ the harm

    private static Vector3 Ahead(float metres, float up = 0) => new(0, up, metres);
    private static double Most(FireCloud cloud, Vector3 at) => Enumerable.Range(0, 300).Max(i => cloud.Harm(at, 0.9 + i * 0.01));

    [Fact]
    public void ItHurtsFromTheBreathOnUntilItIsBurntOut()
    {
        var cloud = FireCloud.Level();
        // Right under the jet: before the breath nothing, then at once, at the end half as much, and then nothing.
        Assert.Equal([0, 0, 1, 1, 0.5, 0.5, 0, 0], new[] { 0.5, 1.10, 1.15, 2.89, 2.91, 3.09, 3.10, 5 }.Select(at => cloud.Harm(Ahead(4, 0.1f), at)));
        // The rim is reached last, hurts half as much and goes out first.
        Assert.Equal([0, 0.5, 0.25, 0], new[] { 1.5, 2.6, 2.93, 2.96 }.Select(at => cloud.Harm(new(9.5f, 0, 1), at)));
        // 12 m ahead of her, 11 to each side and 10 behind she is out of it all the time.
        Assert.All([Ahead(12), Ahead(-10), new(11, 0, 1), new(-11, 0, 1)], at => Assert.Equal(0, Most(cloud, at)));
        Assert.All([Ahead(8.9f), Ahead(-6.9f), new(8, 0, 1), new Vector3(-8, 0, 1)], at => Assert.Equal(1, Most(cloud, at)));
        // It lies low: over it is out of it, more so at its rim.
        Assert.Equal((1.0, 0.0), (cloud.Harm(Ahead(1, 2.5f), 2), cloud.Harm(Ahead(1, 3.2f), 2)));
        Assert.Equal((0.5, 0.0), (cloud.Harm(new(9.5f, 0.5f, 1), 2.6), cloud.Harm(new(9.5f, 1.2f, 1), 2.6)));
    }

    [Fact]
    public void ItRollsOutwardsAndNeverComesBack()
    {
        var cloud = FireCloud.Level();
        double before = 0;
        foreach (var metres in new[] { 1f, 3, 5, 7, 9, 10 })
        {
            var comes = Enumerable.Range(0, 200).Select(i => 1.10 + i * 0.01).First(at => cloud.Harm(new(-metres, 0, 1), at) > 0);
            Assert.True(comes > before, $"{metres} m at {comes:0.00}");
            before = comes;
        }
        Assert.InRange(before, 1.8, 2.5);
    }

    [Fact]
    public void ASmallerOneHasASmallerCloudAndItTurnsWithHer()
    {
        var small = FireCloud.Level(new(3, 1, -2), 90, DragonNumbers.MadeAt / 2);
        // Her nose points along X, so what lies along -Z is to her left... and her right is -Z.
        Assert.True(Vector3.Distance(new(0, 0, 5), small.In(new(8, 1, -2))) < 0.001, $"{small.In(new(8, 1, -2))}");
        Assert.True(Vector3.Distance(new(4, 0.5f, 0), small.In(new(3, 1.5f, -6))) < 0.001, $"{small.In(new(3, 1.5f, -6))}");
        Assert.Equal((1.0, 0.0), (Most(small, Ahead(4)), Most(small, Ahead(6))));
    }

    [Fact]
    public void WhoStrikesHerOutOfItIsRidOfIt()
    {
        var cloud = FireCloud.Level();
        cloud.BreaksOff(2);
        Assert.Equal((1.0, 0.0, false), (cloud.Harm(Ahead(2), 1.99), cloud.Harm(Ahead(2), 2), cloud.Burns(new(0.6f, 0, 2.6f), 4)));
    }

    // ---------------------------------------------------------------------------------------------------------- the ground

    /// <summary>What stands there, seen from above: true on the way between two places if the line is lower than <paramref name="high"/> there.</summary>
    private static Func<Vector3, Vector3, bool?> Stands(Func<Vector3, bool> thing, float high, Action? counts = null) => (from, to) =>
    {
        counts?.Invoke();
        return !Enumerable.Range(0, 401).Select(i => Vector3.Lerp(from, to, i / 400f)).Any(at => at.Y < high && thing(at));
    };

    [Fact]
    public void BehindAWallOneIsSafeAndBeforeItNot()
    {
        var cloud = FireCloud.Begins(default, 0, _ => 0, Stands(at => at.Z is > 7 and < 7.6f, 4));
        Assert.Equal(1, Most(cloud, Ahead(5)));
        Assert.True(Most(cloud, Ahead(6.4f)) > 0);
        Assert.All([-4f, -2, 0, 2, 4], x => Assert.Equal(0, Most(cloud, new(x, 0, 7.7f))));
        // To the other sides it goes as far as ever; a patch behind the wall doesn't burn.
        Assert.All([Ahead(-6.9f), new(8, 0, 1), new Vector3(-8, 0, 1)], at => Assert.Equal(1, Most(cloud, at)));
        // Close before her: her fire doesn't begin on the other side of it.
        var near = FireCloud.Begins(default, 0, _ => 0, Stands(at => at.Z is > 3.4f and < 3.8f, 4));
        Assert.Equal(0, Most(near, Ahead(4.2f)));
        Assert.False(near.Burns(new(-2.9f, 0, 4.4f), 4));
        Assert.True(near.Burns(new(4.3f, 0, 0.7f), 4));
    }

    [Fact]
    public void ATreeDoesNotStopItNorTwoNorAStoneNorAnythingLow()
    {
        Vector3[] trees = [Ahead(7), new(6 * MathF.Sin(MathF.Tau / 14), 0, 1 + 6 * MathF.Cos(MathF.Tau / 14)), new(3 * MathF.Sin(MathF.Tau * 9 / 14), 0, 1 + 3 * MathF.Cos(MathF.Tau * 9 / 14))];
        var one = FireCloud.Begins(default, 0, _ => 0, Stands(at => Vector2.Distance(new(at.X, at.Z), new(0, 7)) < 0.3f, 9));
        Assert.Equal(FireCloud.Level().Words, one.Words);
        var low = FireCloud.Begins(default, 0, _ => 0, Stands(at => at.Z is > 7 and < 7.6f, 0.8f));
        Assert.Equal(FireCloud.Level().Words, low.Words);
        // Two next to one another, and one alone.
        var three = FireCloud.Begins(default, 0, _ => 0, Stands(at => trees.Select((t, i) => Vector2.Distance(new(at.X, at.Z), new(t.X, t.Z)) < (i == 1 ? 0.3f : 0.25f)).Any(b => b), 9));
        Assert.Equal(1, Most(three, Ahead(8.5f)));
        // A tree before a wall: up to the wall.
        var both = FireCloud.Begins(default, 0, _ => 0, Stands(at => Vector2.Distance(new(at.X, at.Z), new(0, 4)) < 0.3f || at.Z is > 9 and < 9.5f && Math.Abs(at.X) < 2, 9));
        Assert.True(Most(both, Ahead(7)) > 0);
        Assert.Equal(0, Most(both, Ahead(9.6f)));
    }

    [Fact]
    public void UphillItGetsLessFarThanDownhill()
    {
        var cloud = FireCloud.Begins(new(0, 5, 0), 0, at => 5 + 0.25f * at.Z, (_, _) => null);
        double Reaches(int way) => Enumerable.Range(1, 160).Select(i => i * 0.1f).Last(m => Most(cloud, new(0, 0.25f * m * way, m * way)) > 0);
        Assert.InRange(Reaches(1), 8.5, 10.5);
        Assert.InRange(Reaches(-1), 10.4, 12);
        // It lies on the slope: down in the hollow it is over the ground there and not at the height of her feet.
        Assert.Equal(0, Most(cloud, Ahead(-8, 1.2f)));
    }

    [Fact]
    public void ItDoesNotClimbOntoAHouse()
    {
        // Its front wall 8 m ahead of the middle; what looks for the ground finds the roof.
        var cloud = FireCloud.Begins(default, 0, at => at.Z > 7 && Math.Abs(at.X) < 9 ? 3 : 0, Stands(at => at.Z is > 7 and < 20 && Math.Abs(at.X) < 9, 3));
        Assert.Equal(1, Most(cloud, Ahead(5)));
        Assert.Equal(0, Most(cloud, Ahead(8, 3)));
        Assert.Equal(0, Most(cloud, Ahead(8)));
    }

    [Theory]
    [InlineData(2.5f), InlineData(5), InlineData(9)]
    public void WallsAllRoundCostNoMoreLooksThanThereAre(float round)
    {
        var looks = 0;
        var cloud = FireCloud.Begins(default, 0, at => { looks++; return 0.2f * at.X; }, Stands(at => new Vector2(at.X, at.Z - 1).Length() > round, 99, () => looks++));
        Assert.InRange(looks, 42, FireCloud.Looks);
        Assert.All(Enumerable.Range(0, 28), i => Assert.Equal(0, Most(cloud, new(MathF.Sin(i * MathF.Tau / 28) * (round + 0.1f), 0.2f * MathF.Sin(i * MathF.Tau / 28) * round, 1 + MathF.Cos(i * MathF.Tau / 28) * (round + 0.1f)))));
        var open = 0;
        FireCloud.Begins(default, 0, _ => { open++; return null; }, (_, _) => { open++; return null; });
        Assert.Equal(2 * FireCloud.Bearings, open);
    }

    [Fact]
    public void ThePatchesBurnOnWhereTheyAreSeen()
    {
        var cloud = FireCloud.Level();
        foreach (var patch in FireCloud.Patches)
        {
            var inside = new Vector3(patch.X, 0, patch.Y);
            Assert.Equal([false, true, true, false], new[] { 2.8, 2.9, 6.9, 7.0 }.Select(at => cloud.Burns(inside, at)));
            Assert.Equal(FireCloud.From + FireCloud.Cools, FireCloud.Cooled, 3);
            Assert.False(cloud.Burns(inside with { Y = 2 }, 5));
        }
        Assert.All([Ahead(-1.5f), Ahead(8), new(8, 0, 0), new Vector3(-8, 0, 0)], at => Assert.False(cloud.Burns(at, 5)));
    }

    // --------------------------------------------------------------------------------------------------------- the message

    private sealed class Server : IDragonShowHost
    {
        internal readonly List<DragonCloudWord> Said = [];
        public EffectsAmount Amount { get; set; }
        public double? Ground(WorldPosition from, double down) => null;
        public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => (Feet, Quaternion.Identity);
        public float Size(EntityId body) => 1;
        public void Tell(DragonBreathWord word) { }
        public void Tell(DragonFeltWord word) { }
        public void Tell(DragonStruckWord word) { }
        public void Tell(DragonCloudWord word) => Said.Add(word);
        public void Tell(EntityId on, DragonLandedWord word) { }
        public void Jolts(WorldPosition at, in FeltShake shake, double hard) { }
        public void Jolts(EntityId rider, double metres) { }
        public void Tell(DragonBurnsWord word) { }
    }

    private sealed class Screen : ICloudScreen
    {
        internal readonly List<(WorldPosition At, Quaternion Turn, float Size, IReadOnlyList<float> Ground, bool Less)> Played = [];
        internal readonly List<VfxHandle> Broken = [], Ended = [];
        public VfxHandle Cloud(WorldPosition at, Quaternion turn, float size, IReadOnlyList<float> ground, bool less)
        {
            Played.Add((at, turn, size, ground, less));
            return new((uint)Played.Count);
        }
        public void BreaksOff(VfxHandle cloud) => Broken.Add(cloud);
        public void End(VfxHandle look, bool atOnce) => Ended.Add(look);
    }

    private static DragonCloudWord Sent(DragonCloudWord word)
    {
        var w = new NetWriter();
        word.Encode(w);
        var reader = new NetReader(w.ToArray());
        var read = DragonCloudWord.Decode(ref reader);
        Assert.Equal((0, true), (reader.Remaining, read.Sound));
        return read;
    }

    [Fact]
    public void EveryGameDrawsTheSameCloudFromOneWord()
    {
        var (server, screen) = (new Server(), new Screen());
        var (show, clouds) = (new DragonShow(server), new DragonClouds(screen));
        var fire = FireCloud.Begins(default, 90, at => 0.1f * at.X, Stands(at => at.Z > 6, 4));
        show.Cloud(new(She, Feet, fire));
        for (var i = 0; i < 200; i++) show.Step(0.05);
        show.CloudEnds(She);                                        // burnt out long ago
        clouds.Hear(Sent(Assert.Single(server.Said)));
        Assert.True(clouds.Any);
        clouds.Step(10);
        var seen = Assert.Single(screen.Played);
        Assert.False(clouds.Any);
        Assert.Equal((Feet, 1f, false), (seen.At, seen.Size, seen.Less));
        Assert.Equal(fire.Words, seen.Ground);
        Assert.True(Vector3.Distance(Vector3.UnitX, Vector3.Transform(Vector3.UnitZ, seen.Turn)) < 0.001);
    }

    [Theory]
    [InlineData(0), InlineData(1), InlineData(2)]
    public void WhenSheIsStruckOutOfItOrGoneItIsGoneToo(int how)
    {
        var (server, screen) = (new Server { Amount = EffectsAmount.Off }, new Screen());
        var (show, clouds) = (new DragonShow(server), new DragonClouds(screen));
        show.Cloud(new(She, Feet, FireCloud.Level()));
        show.Step(0.8);
        if (how == 0) show.CloudEnds(She);
        else if (how == 1) show.Gone(She);
        else show.Stop();
        show.CloudEnds(She);
        Assert.Equal([false, true], server.Said.Select(w => w.Ends));
        foreach (var word in server.Said) clouds.Hear(Sent(word));
        clouds.Step(10);
        Assert.Single(screen.Broken);
        Assert.True(Assert.Single(screen.Played).Less);             // what hurts is seen, on every server
        clouds.End();
        Assert.Empty(screen.Ended);
    }

    [Fact]
    public void AWordThatCannotBeDrawnIsNotDrawn()
    {
        var word = new DragonCloudWord(She, Feet, 0, 0.75f, FireCloud.Level().Words);
        Assert.True(word.Sound);
        Assert.False((word with { Yaw = float.NaN }).Sound || (word with { Size = 40 }).Sound || (word with { Ground = [1, 2] }).Sound || (word with { Ground = [0, 0, 0, 0, 0, 0, -1] }).Sound || (word with { Body = EntityId.None }).Sound
            || (word with { At = Feet with { Y = double.NaN } }).Sound);
    }
}
