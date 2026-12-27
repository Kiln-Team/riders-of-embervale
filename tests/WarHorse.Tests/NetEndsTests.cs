// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The net and the fight under it together (<see cref="TrapPlay"/>, <see cref="HuntMind"/>): however it ends, in whichever moment, and whatever of it fails, there is always a net to be seen and never one too many, and she gets
/// her own look back.</summary>
public sealed class NetEndsTests
{
    /// <summary>A hunt whose trap is played as in the running game: first what moves of it, then she.</summary>
    private sealed class Scene
    {
        internal readonly FakeHunt Hunt;
        internal readonly TrapPlayTests.Stage Stage = new() { There = true };
        internal readonly TrapPlay Play;
        private readonly double _step;
        private int _heard, _seen;
        /// <summary>The still net and the still posts, as the pieces in the world have them.</summary>
        private bool _net = true, _posts = true;
        private string _moving = "trap_waits";
        internal readonly List<NetWorn> Wore = [NetWorn.None];

        internal Scene(ulong seed, double step)
        {
            (Hunt, Play, _step) = (new FakeHunt(seed: seed, step: step), new(Stage), step);
            Hunt.Put(FakeHunt.Ada, Hunt.At(34, 5));
            while (Hunt.Mind.Stage != HuntStage.Eats) Steps();
        }

        internal void Steps()
        {
            Stage.Now += _step;
            Play.Comes();
            Play.Step(_step);
            Follows();
            Hunt.Step();
            Hears();
        }

        /// <summary>What she says of the net, and what an admin's word makes of it at once.</summary>
        internal void Hears()
        {
            for (; _heard < Hunt.Nets.Count; _heard++)
                if (!Play.Does(Hunt.Nets[_heard])) _net = true;
            Follows();
            if (Hunt.Mind.Stage < HuntStage.Eats) return;
            // Never a moment in which there is no net, nor one without its posts.
            var moves = !Stage.Broke && _moving != "trap_waits";
            Assert.True(_net || moves || Stage.Worn != NetWorn.None, $"no net at {Told}");
            Assert.True(_posts || !Stage.Broke, $"no posts at {Told}");
        }

        internal string Told => $"{Hunt.Clock:0.00} s, {Hunt.Mind.Stage} {Hunt.Mind.End}, {string.Join(' ', Hunt.Nets)}: {string.Join(", ", Stage.Seen.TakeLast(12).Select(s => $"{s.At:0.00} {s.What}"))}";

        private void Follows()
        {
            for (; _seen < Stage.Seen.Count; _seen++)
                switch (Stage.Seen[_seen].What)
                {
                    case "net gone": _net &= Stage.Broke; break;
                    case "posts gone": _posts &= Stage.Broke; break;
                    case "stays OnHer": _posts = true; break;
                    case "net lies" or "stays Hangs" or "stays OnTheGround" or "stays Burst": (_net, _posts) = (true, true); break;
                    case var state when state.StartsWith("trap_", StringComparison.Ordinal): _moving = state; break;
                    case "wears None" or "wears Whole" or "wears Half": Wore.Add(Stage.Worn); break;
                }
        }
    }

    private static readonly double[] Steps = [1 / 60.0, 1 / 30.0, 1 / 20.0, 0.1, 0.25];
    private enum Ends { Itself, Beaten, Next, NextTwice, TheyLeave, TheyDie, Stopped, HerBodyIsGone, Asleep }

    /// <summary>300 fights: another moment, another length of the server's steps, other hunters, and in every third of them what moves of the net fails on the way.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5)]
    public void HoweverItEndsSheHasHerOwnLookAndThereIsOneNet(int part)
    {
        for (var i = part; i < 300; i += 6)
        {
            var dice = new Random(i);
            var how = (Ends)(i / 6 % Enum.GetValues<Ends>().Length);
            var step = Steps[dice.Next(Steps.Length)];
            var scene = new Scene((ulong)i, step);
            var hunt = scene.Hunt;
            for (var k = 1; k < dice.Next(1, 4); k++) hunt.Put(new EntityId(11u + (uint)k), hunt.Beside(dice.Next(-14, 15), dice.Next(-14, 15)));
            // Everything from the core's breaking to the last rag on the ground.
            var (ends, breaks) = (dice.NextDouble() * 34, i % 3 == 0 ? dice.NextDouble() * 34 - 4 : double.MaxValue);
            scene.Stage.Broke = breaks < 0;
            scene.Steps();
            hunt.Mind.KnotHit(FakeHunt.Ada);
            scene.Hears();
            var fell = hunt.Clock;
            var told = $"{i}: {how} at {ends:0.00} s, steps of {step:0.000} s, fails at {breaks:0.00} s";
            bool done = false, over = false;
            // Where nobody is near she waits for them for as long as she would anywhere else, and wears it all the while.
            while (hunt.Clock < fell + (how == Ends.Asleep ? HuntNumbers.AloneFor + 40 : 60) && !(over = hunt.Mind.Over))
            {
                var now = hunt.Clock - fell;
                scene.Stage.Broke |= now >= breaks;
                if (now >= ends && !done)
                {
                    done = true;
                    switch (how)
                    {
                        case Ends.Beaten: hunt.Hit(FakeHunt.Ada, 1); break;
                        case Ends.Next: hunt.Mind.Next(FakeHunt.Ada); break;
                        case Ends.NextTwice:
                            hunt.Mind.Next(FakeHunt.Ada);
                            scene.Steps();
                            hunt.Mind.Next(FakeHunt.Ada);
                            break;
                        case Ends.TheyLeave: hunt.Hunters.Clear(); break;
                        case Ends.TheyDie: foreach (var who in hunt.Hunters.Keys.ToArray()) hunt.Hunters[who] = hunt.Hunters[who] with { Up = false }; break;
                        case Ends.Stopped: hunt.Mind.Stop(); break;
                        case Ends.HerBodyIsGone: hunt.GiveBack(); break;
                        case Ends.Asleep:
                            hunt.Asleep = true;
                            hunt.Hunters.Clear();
                            break;
                    }
                    scene.Hears();
                }
                scene.Steps();
            }
            // What is left of it lies there for a while yet, and she goes her way without it.
            for (var k = 0; k * step < 1; k++) scene.Steps();
            Assert.True(!hunt.Nets.Contains(HuntNet.Falls) || hunt.Nets[^1] is HuntNet.Burst or HuntNet.Slips || !over && !done, $"{told}\n{scene.Told}");
            Assert.True(scene.Stage.Worn == NetWorn.None, $"{told}\n{scene.Told}");
            // On her it is whole first, then half, then none; and it never comes back.
            Assert.Equal(scene.Wore.Order(Comparer<NetWorn>.Create((a, b) => Rank(a) - Rank(b))).Distinct().Where(w => w != NetWorn.None), scene.Wore.Distinct().Where(w => w != NetWorn.None));
            Assert.True(scene.Wore.Count(w => w != NetWorn.None) <= 2, $"{told}\n{scene.Told}");
            // Each thing it throws up, once.
            if (!scene.Stage.Broke) Assert.All(NetLooks.Effects, look => Assert.True(scene.Stage.Seen.Count(s => s.What.StartsWith($"flings {look} ", StringComparison.Ordinal)) <= (look == NetLooks.Tears ? 2 : 1), $"{told}\n{scene.Told}"));
            scene.Play.Ends();
            scene.Play.Step(step);
            Assert.True(scene.Play.Rests, told);
        }

        static int Rank(NetWorn worn) => worn switch { NetWorn.Whole => 0, NetWorn.Half => 1, _ => 2 };
    }

    /// <summary>What bursts as she tears loose is a net without its left side: that has to have gone before, also when an admin can't wait, or she never came to stand while the net lost its hold.</summary>
    [Theory]
    [InlineData(0.5), InlineData(4.0), InlineData(8.3), InlineData(10.0), InlineData(12.0)]
    public void ItsLeftSideGoesBeforeSheTearsLoose(double after)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = new FakeHunt(seed: seed);
            hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
            hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
            hunt.Hunters.Clear();
            hunt.Put(FakeHunt.Ada, hunt.Beside(0, 7));
            hunt.For(after);
            Assert.Equal(HuntNext.NetBursts, hunt.Mind.Next(FakeHunt.Ada));
            var asked = hunt.Clock;
            hunt.Until(HuntStage.Tears, 12);
            Assert.Equal([HuntNet.Falls, HuntNet.OnHer, HuntNet.Half, HuntNet.Tears], hunt.Nets);
            var gave = hunt.Played.FindLastIndex(p => p.Clip == HuntClips.RopeGives.Left);
            Assert.Equal("net_stand", hunt.Played[gave - 1].Clip.Shown);
            // She strikes no more once it has lost its hold: what was under way comes to its end, and that is all.
            Assert.DoesNotContain(hunt.Played.Where(p => p.At > Math.Max(asked, hunt.Stages.First(s => s.Stage == HuntStage.Fights).At) + 0.1), p => p.Clip.Shown.StartsWith("net_", StringComparison.Ordinal) && p.Clip.Shown != "net_stand");
        }
    }

    /// <summary>However hard they hit her, she comes to stand, the rope gives and she tears loose.</summary>
    [Fact]
    public void SheNeverHangsInItForever()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var hunt = new FakeHunt(seed: seed, step: seed % 2 == 0 ? 1 / 30.0 : 0.1);
            hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
            hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
            hunt.Put(FakeHunt.Ada, hunt.Beside(0, 7));
            hunt.Until(HuntStage.Fights, 9);
            hunt.Mind.Next(FakeHunt.Ada);
            var asked = hunt.Clock;
            while (hunt.Mind.Stage == HuntStage.Fights)
            {
                // As much as makes her reel, as often as it can.
                hunt.Hit(FakeHunt.Ada, 0.004);
                hunt.Health = 1;
                hunt.Step();
                Assert.True(hunt.Clock < asked + 6, $"seed {seed}: still under it after {hunt.Clock - asked:0.0} s, {string.Join(' ', hunt.Played.TakeLast(6).Select(p => p.Clip.Shown))}");
            }
            Assert.Equal(HuntStage.Tears, hunt.Mind.Stage);
        }
    }

    /// <summary>Whoever goes on hitting her under the net, from wherever, on foot, in the air or on a mount, and however slowly the server steps: she doesn't turn, does nothing that has no clip of its own for the net, and each blow is to be
    /// seen for as long as it was made for before it hurts anybody.</summary>
    [Theory]
    [InlineData(1 / 60.0), InlineData(1 / 30.0), InlineData(1 / 15.0), InlineData(0.1), InlineData(0.2)]
    public void UnderTheNetEveryBlowHasItsSignAndOnlyWhatIsFreeStrikes(double step)
    {
        HashSet<HuntBlow> did = [];
        for (var i = 0; i < 40; i++)
        {
            var dice = new Random(i);
            var hunt = new FakeHunt(seed: (ulong)i, step: step, clearing: i % 2 == 0);
            hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
            hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
            var ways = Enumerable.Range(0, 4).Select(k => (Who: new EntityId(11u + (uint)k), Off: new Vector2(dice.Next(-16, 17), dice.Next(-16, 17)), Goes: new Vector2(dice.NextSingle() - 0.5f, dice.NextSingle() - 0.5f) * 8, Up: k == 3 && i % 3 == 0 ? 6f : 0)).ToArray();
            hunt.Until(HuntStage.Fights, 10);
            var (yaw, played, harmed, first) = (hunt.Mind.Way!.Yaw, hunt.Played.Count, hunt.Harmed.Count, hunt.Clock);
            Dictionary<HuntBlow, double> began = [];
            var blow = HuntBlow.None;
            while (hunt.Mind.Stage == HuntStage.Fights)
            {
                for (var k = 0; k < ways.Length; k++)
                {
                    var (who, off, goes, up) = ways[k];
                    if (off.Length() > 18) goes = -off / 4;
                    if (dice.NextDouble() < step) goes = new Vector2(dice.NextSingle() - 0.5f, dice.NextSingle() - 0.5f) * 12;
                    ways[k] = (who, off += goes * (float)step, goes, up);
                    hunt.Put(who, hunt.Beside(off.X, off.Y) + Vector3.UnitY * up);
                    hunt.Hunters[who] = hunt.Hunters[who] with { Flies = up > 0 };
                    if (dice.NextDouble() < step) hunt.Hit(who, dice.NextDouble() * 0.02);
                }
                hunt.Health = Math.Max(hunt.Health, 0.6);
                var known = hunt.Harmed.Count;
                hunt.Step();
                Assert.Equal(yaw, hunt.Mind.Way.Yaw);
                if (hunt.Mind.Blow != blow && (blow = hunt.Mind.Blow) != HuntBlow.None) began[blow] = hunt.Clock;
                did.Add(blow);
                foreach (var (at, harm) in hunt.Harmed.Skip(known))
                {
                    if (harm.Blow == HuntBlow.Treads)
                    {
                        Assert.True(harm is { Throws: HuntThrow.Shoves or HuntThrow.Nudges, Share: <= HuntNumbers.HeaveTakes }, $"{harm}");
                        continue;
                    }
                    if (harm.Lingers) continue;
                    Assert.True(at - began[harm.Blow] >= HuntStroke.Of(harm.Blow).Sign - 2 * step, $"{i}: {harm.Blow} hurt after {at - began[harm.Blow]:0.00} s, its sign takes {HuntStroke.Of(harm.Blow).Sign:0.00} s");
                }
            }
            Assert.All(hunt.Played.Skip(played).Where(p => p.Clip != HuntClips.Tears && p.At < hunt.Clock), p => Assert.Matches("^(net_|rope_gives_)", p.Clip.Shown));
            Assert.InRange(hunt.Clock - first, 9, HuntNumbers.NetHolds + 5);
        }
        did.Remove(HuntBlow.None);
        Assert.Subset(new HashSet<HuntBlow>([HuntBlow.Bite, HuntBlow.BiteLeft, HuntBlow.BiteRight, HuntBlow.Snaps, HuntBlow.ClawRight, HuntBlow.Drops, HuntBlow.KickLeft, HuntBlow.KickRight, HuntBlow.Fire, HuntBlow.FireBack, HuntBlow.TailSlap]), did);
        Assert.True(did.Count >= 9, string.Join(' ', did));
    }

    /// <summary>What moves of it fails: whatever of the still things had made way is there again in the same step, and nothing that was still to come takes it away once more.</summary>
    [Theory]
    [InlineData("Hangs", 0.2, "stays Hangs"), InlineData("Hangs", 3.0, "stays Hangs"), InlineData("Falls", 0.03, "stays OnHer"), InlineData("Falls", 1.0, "stays OnHer"), InlineData("Half", 1.0, "stays OnHer")]
    [InlineData("Tears", 1.0, "stays OnHer"), InlineData("Tears", 2.5, "stays Burst"), InlineData("Slips", 0.5, "stays Burst"), InlineData("OnTheGround", 1.0, "stays OnTheGround")]
    public void WhatFailsOnTheWayIsShownByTheStillThings(string when, double after, string then)
    {
        var at = Enum.Parse<HuntNet>(when);
        var stage = new TrapPlayTests.Stage { There = true };
        var play = new TrapPlay(stage);
        void For(double seconds)
        {
            for (var end = stage.Now + seconds; stage.Now < end - 0.01;)
            {
                stage.Now += 1 / 30.0;
                play.Step(1 / 30.0);
            }
        }
        play.Comes();
        if (at != HuntNet.Hangs) For(2);
        if (at == HuntNet.OnTheGround) play.Does(at);
        else
            foreach (var net in (HuntNet[])[HuntNet.Falls, HuntNet.Half, HuntNet.Tears])
            {
                if (at == HuntNet.Hangs || at == HuntNet.Slips && net == HuntNet.Half) break;
                Assert.True(play.Does(net));
                if (net == at) break;
                For(5);
            }
        if (at == HuntNet.Slips) Assert.True(play.Does(at));
        For(after);
        (stage.Broke, var broke) = (true, stage.Seen.Count);
        For(1 / 30.0);
        Assert.Equal(then, stage.Seen[broke].What);
        For(4);
        Assert.Single(stage.Seen, s => s.What.StartsWith("stays", StringComparison.Ordinal));
        if (then == "stays OnHer")
        {
            // She wears it all the same, and loses it with the still pieces.
            Assert.Equal(at is HuntNet.Falls ? NetWorn.Whole : NetWorn.Half, stage.Worn);
            if (at != HuntNet.Tears) Assert.True(play.Does(HuntNet.OnHer) && play.Does(HuntNet.Half) && play.Does(HuntNet.Tears));
            For(3);
            Assert.Equal(NetWorn.Half, stage.Worn);
            Assert.False(play.Does(HuntNet.Burst));
        }
        For(1);
        Assert.Equal(NetWorn.None, stage.Worn);
        Assert.True(play.Rests);
    }
}
