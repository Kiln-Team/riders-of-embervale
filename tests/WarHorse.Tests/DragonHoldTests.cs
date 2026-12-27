// SPDX-License-Identifier: MIT
// A dragon on her feet that is kept where her clip has her (DragonHold), on games that carry an order out at once, one step later as Kiln does, or two.
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

public sealed class DragonHoldTests(ITestOutputHelper output)
{
    /// <summary>What becomes of the orders: each is carried out so many steps after the one that <see cref="Reads"/> her place before it.</summary>
    private sealed class Game(int late, Vector3 at)
    {
        private readonly Queue<Vector3> _line = new(Enumerable.Repeat(Vector3.Zero, late));
        private Vector3 _sent;
        internal readonly DragonHold Holds = new();
        internal readonly List<Vector3> Was = [];
        internal Vector3 At { get; private set; } = at;
        /// <summary>What the ground does with a place under it.</summary>
        internal Func<Vector3, Vector3> Ground { get; set; } = static at => at;

        internal void Step(Vector3 place, float seconds, float most = 6)
        {
            _sent = Holds.Step(place, At, _sent, seconds, most);
            _line.Enqueue(_sent);
            At = Ground(At + _line.Dequeue() * seconds);
            Was.Add(At);
        }

        /// <summary>How far she still moves from one step to the next, at most, since that step.</summary>
        internal float Moves(int since) => Was.Skip(since).Zip(Was.Skip(since + 1), static (a, b) => (b - a).Length()).Max();
    }

    public static TheoryData<int, float> Games => new(from late in new[] { 0, 1, 2 } from step in new[] { 1 / 60f, 1 / 30f, 0.05f } select (late, step));

    /// <summary>Pushed off her place she comes back to it, and is still.</summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void SheComesToRestHoweverOldHerPlaceIs(int late, float step)
    {
        var place = new Vector3(3, 3.3f, -7);
        Game game = new(late, place + new Vector3(0.2f, 0.1f, -0.3f));
        for (var i = 0; i < 3 / step; i++) game.Step(place, step);
        output.WriteLine($"{late} late, {step * 1000:0} ms: {(game.At - place).Length() * 1000:0.0} mm off after 3 s, moves {game.Moves((int)(1.5f / step)) * 1000:0.000} mm a step after 1.5 s");
        Assert.True((game.At - place).Length() <= 1.5f * DragonHold.Near, $"{game.At - place}");
        Assert.True(game.Moves((int)(1.5f / step)) < 0.001f, $"{game.Moves((int)(1.5f / step))}");
        // Nor does she swing about it on the way there: once is a settling, more is what they saw.
        var sides = game.Was.Select(at => at.X - place.X).Where(x => MathF.Abs(x) > 0.02f).Select(MathF.Sign).ToArray();
        Assert.True(sides.Zip(sides.Skip(1), static (a, b) => a != b).Count(static turned => turned) <= 1);
    }

    /// <summary>The one before, for comparison: all that is missing in one step. It is what the two lab tables of 24 December show, six steps a round.</summary>
    [Fact]
    public void AllAtOnceSwingsForEver()
    {
        const float step = 1 / 60f;
        var (at, sent) = (new Vector3(0.02f, 0, 0), Vector3.Zero);
        List<float> was = [];
        for (var i = 0; i < 600; i++)
        {
            var next = -at / step;
            at += sent * step;
            sent = next;
            was.Add(at.X);
        }
        Assert.True(was.TakeLast(6).Max() > 0.015f);
        Assert.Equal(was[^1], was[^7], 0.001f);
    }

    /// <summary>She walks as her clip does: as fast, evenly, and not behind by more than the orders are late.</summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void SheGoesAsHerClipDoes(int late, float step)
    {
        var goes = new Vector3(0.4f, 0, 1.3f);
        Game game = new(late, Vector3.Zero);
        for (var i = 0; i < 4 / step; i++) game.Step(goes * ((i + 1) * step), step);
        var steps = game.Was.Zip(game.Was.Skip(1), static (a, b) => (b - a).Length()).Skip((int)(2 / step)).ToArray();
        Assert.All(steps, far => Assert.Equal(goes.Length() * step, far, 0.001f));
        Assert.True((game.Was[^1] - goes * (game.Was.Count * step)).Length() < 0.012f + goes.Length() * step * 2, $"{game.Was[^1] - goes * (game.Was.Count * step)}");
    }

    /// <summary>In the game no step is exactly as long as the one before.</summary>
    [Fact]
    public void StepsOfUnevenLengthDontShakeHer()
    {
        var random = new Random(24);
        var goes = new Vector3(0, 0, 1.3f);
        var (at, place, sent, holds) = (Vector3.Zero, Vector3.Zero, Vector3.Zero, new DragonHold());
        for (var i = 0; i < 1200; i++)
        {
            var step = 1 / 60f + (float)(random.NextDouble() - 0.5) * 0.006f;
            place += goes * step;
            var next = holds.Step(place, at, sent, step, 6);
            at += sent * step;
            sent = next;
            if (i < 120) continue;
            Assert.InRange(sent.Z, 0.8f, 1.8f);
            Assert.True((place - at).Length() < 0.05f, $"{place - at}");
        }
    }

    /// <summary>Her place is lower than the ground lets her come. One that stops her, one that gives a little, and one that throws her back: she stands on it, and isn't pressed into it for ever.</summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void OnGroundThatPushesBackSheComesToRestToo(int late, float step)
    {
        foreach (var gives in new[] { 1f, 0.4f, 1.5f })
            foreach (var over in new[] { 0.03f, 0.15f })
            {
                Game game = new(late, new(0, 0.4f, 0)) { Ground = at => at.Y < over ? at with { Y = at.Y + (over - at.Y) * gives } : at };
                for (var i = 0; i < 6 / step; i++) game.Step(Vector3.Zero, step);
                var told = $"{late} late, {step * 1000:0} ms, gives {gives}, {over} m over: at {game.At.Y:0.0000}, moves {game.Moves((int)(4 / step)) * 1000:0.000} mm a step";
                output.WriteLine(told);
                Assert.True(game.Moves((int)(4 / step)) < 0.0005f, told);
                Assert.True(game.At.Y > over - 0.03f && game.At.Y < over + 0.03f, told);
            }
    }

    /// <summary>What held her up is gone, or she has walked on: she comes down to her place again.</summary>
    [Fact]
    public void SheComesDownAgainWhereTheGroundIsLower()
    {
        const float step = 1 / 60f;
        Game game = new(1, new(0, 0.3f, 0)) { Ground = static at => at.Y < 0.15f && at.Z < 2 ? at with { Y = 0.15f } : at };
        for (var i = 0; i < 180; i++) game.Step(Vector3.Zero, step);
        Assert.Equal(0.15f, game.At.Y, 0.01f);
        for (var i = 0; i < 300; i++) game.Step(new(0, 0, 1.3f * (i + 1) * step), step);
        Assert.InRange(game.At.Y, -0.02f, 0.02f);
    }

    /// <summary>The wild one of the hunt, with her orders one step late: she comes down, turns, walks and stops, and each time she stands still after it.</summary>
    [Fact]
    public void TheWildOneStandsStill()
    {
        const float step = 1 / 60f;
        var way = new HuntWay(Vector3.UnitZ, 0, new(0, 0, 26), Quaternion.Identity);
        var (at, sent) = (new Vector3(0, (float)HuntNumbers.Height, -110), new Vector3(0, 0, 26));
        void Step()
        {
            var order = way.Step(step, at, null);
            at += sent * step;
            sent = order.Velocity;
        }

        float Moves(double after)
        {
            for (var i = 0; i < after / step; i++) Step();
            var most = 0f;
            for (var i = 0; i < 60; i++)
            {
                var was = at;
                Step();
                most = MathF.Max(most, (at - was).Length());
            }
            return most;
        }

        for (var pulls = 10f; !way.TryStrike(at, pulls); pulls += 0.5f)
        {
            Assert.True(pulls < 60);
            Step();
        }
        while (way.Part != HuntPart.Stands) Step();
        Assert.InRange(Moves(1), 0, 0.001f);
        way.Wanted = 100;
        Assert.InRange(Moves(6), 0, 0.001f);
        way.Walks(1.3f, 8);
        for (var i = 0; i < 200; i++) Step();
        way.Halts();
        Assert.InRange(Moves(1), 0, 0.001f);
        Assert.True((at - way.Stand).Length() < 0.012f, $"{at - way.Stand}");
    }

    /// <summary>In the air nothing is held: where she comes down again is a new place, and she isn't sent back to the old one.</summary>
    [Fact]
    public void WhatWasBeforeAFlightDoesntCount()
    {
        var holds = new DragonHold();
        holds.Step(new(0, 0, 0), default, default, 1 / 60f, 45);
        holds.Ends();
        Assert.Equal(Vector3.Zero, holds.Step(new(40, 0, 0), new(40, 0, 0), default, 1 / 60f, 45));
    }
}
