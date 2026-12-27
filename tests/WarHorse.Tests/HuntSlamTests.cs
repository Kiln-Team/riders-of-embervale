// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What goes on by itself after a blow: the waves of a slam, the fire that comes out from under her; and what stops her fire.</summary>
public sealed class HuntSlamTests
{
    private static string M(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Loose, with so much left of her that this part of the fight is on: she has been up for it already.</summary>
    private static FakeHunt In(int part, ulong seed, params (EntityId Who, float Right, float Ahead)[] hunters)
    {
        var hunt = HuntLooseTests.Loose(seed, null, true, hunters);
        foreach (var at in HuntNumbers.UpAt.Take(part))
        {
            hunt.Health = at - 0.01;
            hunt.Until(HuntStage.Up, 60).Until(HuntStage.Loose);
        }
        Assert.Equal(part, hunt.Mind.Part);
        hunt.Harmed.Clear();
        return hunt;
    }

    /// <summary>Everybody keeps their place at her until she begins this blow.</summary>
    private static FakeHunt Until(FakeHunt hunt, HuntBlow blow, params (EntityId Who, float Right, float Ahead)[] stay)
    {
        for (var most = hunt.Clock + 150; hunt.Mind.Blow != blow; hunt.Step())
        {
            Assert.True(hunt.Clock < most && hunt.Mind.Stage == HuntStage.Loose, $"no {blow} by {M(hunt.Clock)} s, {hunt.Mind.Stage}");
            foreach (var (who, right, ahead) in stay)
                if (hunt.Mind.Way!.Part != HuntPart.Leaps) hunt.Put(who, hunt.Beside(right, ahead));
        }
        hunt.Harmed.Clear();
        return hunt;
    }

    /// <summary>The wave gets there when it is drawn there, takes less far out, and lets through whoever jumps over it, rolls, or stands on something.</summary>
    [Theory]
    [InlineData(9, "stands")]
    [InlineData(18, "stands")]
    [InlineData(24, "stands")]
    [InlineData(12, "jumps")]
    [InlineData(12, "rolls")]
    [InlineData(12, "jumps too soon")]
    public void AWaveRunsOutFromHerHandsAndOneGetsOverIt(float far, string does)
    {
        var hunt = Until(In(0, 5, (FakeHunt.Ada, 0, 8)), HuntBlow.Slam, (FakeHunt.Ada, 0, 8));
        var (began, middle) = (hunt.Clock, hunt.Beside(0, HuntNumbers.SlamAhead));
        var at = middle + Vector3.Transform(Vector3.UnitX * far, HuntWay.Level(hunt.Mind.Way!.Yaw));
        var comes = began + HuntStroke.Of(HuntBlow.Slam).Sign + (far - HuntNumbers.RingFrom) / HuntNumbers.RingSpeed;
        while (hunt.Mind.Blow == HuntBlow.Slam)
        {
            var off = does == "jumps too soon" ? -0.75 : 0;
            var over = does.StartsWith("jumps") && Math.Abs(hunt.Clock - comes - off) < 0.35;
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { At = at + Vector3.UnitY * (over ? 0.8f : 0), Rolls = does == "rolls" && Math.Abs(hunt.Clock - comes) < 0.3 };
            hunt.Step();
        }
        hunt.For(1);
        var hits = hunt.Harmed.Where(h => h.Harm.Blow == HuntBlow.Slam).ToList();
        if (far > HuntNumbers.RingTo || does is "jumps" or "rolls")
        {
            Assert.Empty(hits);
            return;
        }
        var (when, hit) = Assert.Single(hits);
        Assert.InRange(when - comes, 0, 0.25);
        Assert.Equal(far <= HuntNumbers.RingNear ? HuntNumbers.RingTakes : HuntNumbers.RingTakesFar, hit.Share, 3);
        Assert.Equal(HuntThrow.Down, hit.Throws);
        Assert.True(Vector3.Dot(hit.Way, Vector3.Normalize((at - middle) with { Y = 0 })) > 0.98f);
    }

    /// <summary>Under her hands one gets those and not the wave as well.</summary>
    [Fact]
    public void WhoeverIsUnderHerHandsIsHitOnce()
    {
        List<HuntThrow> thrown = [];
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = Until(In(0, seed, (FakeHunt.Ada, 2, 4)), HuntBlow.Slam, (FakeHunt.Ada, 2, 4));
            while (hunt.Mind.Blow == HuntBlow.Slam) hunt.Step();
            // The blow before it may have thrown them: while they lie there it goes past them, and nothing throws them the moment they are up again.
            var hits = hunt.Harmed.Where(h => h.Harm.Blow == HuntBlow.Slam).ToList();
            if (hits.Count == 0) continue;
            var hit = Assert.Single(hits).Harm;
            Assert.Equal((HuntBlow.Slam, HuntStroke.Of(HuntBlow.Slam).Takes, false), (hit.Blow, hit.Share, hit.Blocks));
            thrown.Add(hit.Throws);
        }
        Assert.Contains(HuntThrow.Near, thrown);
        Assert.All(thrown, t => Assert.True(t is HuntThrow.Near or HuntThrow.Shoves));
    }

    /// <summary>Angry she slams three times, each one out of the other, and after the third she is spent: she lies there and does nothing, however near they are. In the other parts it is one.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    [InlineData(2, 1)]
    public void AfterTheThirdSlamSheIsSpent(int part, int slams)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var hunt = Until(In(part, seed, (FakeHunt.Ada, 3, 10)), HuntBlow.Slam, (FakeHunt.Ada, 3, 10));
            var (done, told) = (0, hunt.Said(DragonDoes.Slam).Count(p => p == DragonPhase.Now));
            for (var last = HuntBlow.None; HuntStroke.IsSlam(hunt.Mind.Blow); hunt.Step())
            {
                if (hunt.Mind.Blow != last) done++;
                last = hunt.Mind.Blow;
            }
            Assert.Equal(slams, done);
            Assert.Equal(slams, hunt.Said(DragonDoes.Slam).Count(p => p == DragonPhase.Now) - told);
            if (slams < 3) continue;
            Assert.Equal(HuntClips.Tired, hunt.Played[^1].Clip);
            hunt.Put(FakeHunt.Ada, hunt.Beside(0, 5));
            for (var end = hunt.Clock + HuntClips.Rested - 0.2; hunt.Clock < end; hunt.Step()) Assert.Equal((HuntBlow.None, HuntMove.None, 0f), (hunt.Mind.Blow, hunt.Mind.Moving, hunt.Mind.Way!.Turning));
            hunt.Until(h => h.Mind.Blow != HuntBlow.None, 6);
        }
    }

    /// <summary>Whoever stays under her when the fire comes is dead, whoever runs is burnt, whoever is out of its reach isn't touched, and its patches burn on.</summary>
    [Fact]
    public void TheFireUnderHerFillsTheGroundAroundHer()
    {
        Assert.All((ulong[])[2, 3, 4], seed => Assert.True(Fills(seed)));
    }

    private static bool Fills(ulong seed)
    {
        var hunt = Until(In(1, seed, (FakeHunt.Ada, 0, 0.5f)), HuntBlow.Belly, (FakeHunt.Ada, 0, 0.5f));
        hunt.Put(FakeHunt.Bo, hunt.Beside(3, 1));
        hunt.Put(FakeHunt.Cy, hunt.Beside(14, 1));
        var (began, runs, clouds) = (hunt.Clock, Vector3.Normalize(hunt.Beside(1, 0) - hunt.Feet), hunt.Clouds.Count);
        while (hunt.Clock < began + 7.2)
        {
            // Bo runs as the fire comes, with a quarter of a second to think.
            if (hunt.Clock > began + HuntClips.BellyBurns.From + 0.25) hunt.Put(FakeHunt.Bo, hunt.Hunters[FakeHunt.Bo].At + runs * FightPace.Runs / 30);
            hunt.Put(FakeHunt.Cy, hunt.Hunters[FakeHunt.Cy].At);
            hunt.Step();
        }
        Assert.Equal(clouds + 1, hunt.Clouds.Count);
        Assert.Equal(began + HuntClips.BellyBurns.From, hunt.Clouds[^1].At, 0.1);
        var theirs = hunt.Harmed.Where(h => h.Harm.Blow == HuntBlow.Belly).ToLookup(h => h.Harm.Who, h => h.Harm);
        double Took(EntityId who) => theirs[who].Sum(h => h.Share);
        var told = $"{string.Join(' ', theirs[FakeHunt.Ada].Where(h => !h.Lingers).Select(h => $"{h.Throws} {M(h.Share)}"))} stayed {M(Took(FakeHunt.Ada))}, ran {M(Took(FakeHunt.Bo))}, far {M(Took(FakeHunt.Cy))}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(Took(FakeHunt.Ada) >= 0.95, told);
        Assert.InRange(Took(FakeHunt.Bo), 0.15, 0.7);
        Assert.Equal(0, Took(FakeHunt.Cy));
        Assert.All(theirs[FakeHunt.Bo], h => Assert.True(h.Lingers && h.Burns && h.Throws == HuntThrow.None));
        // Her breath is told as any other: light in her throat, the fire, its end.
        Assert.Equal([DragonPhase.Sign, DragonPhase.Now, DragonPhase.Over], hunt.Signs.Where(s => s.At >= began - 0.1 && s.Sign.What == DragonDoes.Breath).Take(3).Select(s => s.Sign.Phase));
        // Whoever has only just got up from the blow before it is shoved by her weight, not thrown again.
        return theirs[FakeHunt.Ada].Any(h => !h.Lingers && h.Throws is HuntThrow.Down or HuntThrow.Shoves && !h.Burns);
    }

    /// <summary>Struck in the mouth or the throat while there is fire in it she chokes, hangs her head and does nothing; what is hit anywhere else, or later again, doesn't do that.</summary>
    [Theory]
    [InlineData(true, 1.2)]
    [InlineData(true, 2.4)]
    [InlineData(false, 2.4)]
    public void StruckInTheThroatSheChokesOnHerFire(bool throat, double at)
    {
        var hunt = In(0, 3, (FakeHunt.Ada, 0, 14));
        for (var most = hunt.Clock + 150; !HuntStroke.IsFire(hunt.Mind.Blow); hunt.Step())
        {
            Assert.True(hunt.Clock < most);
            if (hunt.Mind.Way!.Part != HuntPart.Leaps) hunt.Put(FakeHunt.Ada, hunt.Beside(0, 14));
        }
        var (blow, began) = (hunt.Mind.Blow, hunt.Clock);
        hunt.For(at);
        Assert.Equal(blow, hunt.Mind.Blow);
        var jaws = HuntStroke.JetAt(blow, at).From;
        Vector3 On(Vector3 off) => hunt.Feet + Vector3.Transform(off, HuntWay.Level(hunt.Mind.Way!.Yaw));
        for (var i = 0; i < 3; i++) hunt.Hit(FakeHunt.Ada, HuntNumbers.ChokesAt * hunt.Mind.AsMuch / 2.5, On(throat ? jaws + new Vector3(0, 0.3f, -0.4f) : new(-1.5f, 1, -2)));
        hunt.Step();
        if (!throat)
        {
            Assert.Equal(blow, hunt.Mind.Blow);
            return;
        }
        Assert.Equal((HuntBlow.None, HuntClips.Chokes), (hunt.Mind.Blow, hunt.Played[^1].Clip));
        Assert.Equal(DragonPhase.Over, hunt.Said(DragonDoes.Breath).Last());
        // Her fire is out without a last flame and without the rush of a flyby: she coughs, and that is in her clip.
        Assert.Equal(DragonMoment.Chokes, hunt.Moments[^1]);
        Assert.DoesNotContain(hunt.Moments.Skip(hunt.Moments.LastIndexOf(DragonMoment.Breathes) + 1), m => m is DragonMoment.StopsBreathing or DragonMoment.BreaksOff);
        hunt.Harmed.Clear();
        for (var end = hunt.Clock + HuntClips.Choked - 0.2; hunt.Clock < end; hunt.Step()) Assert.Equal((HuntBlow.None, HuntMove.None), (hunt.Mind.Blow, hunt.Mind.Moving));
        // What she spat before burns on.
        Assert.DoesNotContain(hunt.Harmed, h => !h.Harm.Lingers);
        hunt.Until(h => h.Mind.Blow != HuntBlow.None, 6);
    }

    /// <summary>A heavy blow and a quick one begin with another sound of hers; the ones whose clip says it with none; and under the red sky she keeps still. The rush of a flyby is heard with none of them.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void OneHearsWhatSheIsAboutToDo(int part)
    {
        Dictionary<HuntBlow, DragonCue?> says = [];
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = In(part, seed, (FakeHunt.Ada, 0, 8));
            var last = hunt.Mind.Blow;
            for (var most = hunt.Clock + 60; hunt.Clock < most && hunt.Mind.Stage == HuntStage.Loose; last = hunt.Mind.Blow)
            {
                var heard = hunt.Heard.Count;
                if (hunt.Mind.Way!.Part != HuntPart.Leaps) hunt.Put(FakeHunt.Ada, hunt.Beside((float)Math.Sin(hunt.Clock) * 9, (float)Math.Cos(hunt.Clock / 3) * 11));
                hunt.Step();
                if (hunt.Mind.Blow == last || hunt.Mind.Blow == HuntBlow.None) continue;
                var cue = hunt.Heard.Skip(heard).Select(h => h.Cue).FirstOrDefault(c => c != DragonKinds.Growl);
                if (says.TryGetValue(hunt.Mind.Blow, out var before)) Assert.Equal(before, cue);
                says[hunt.Mind.Blow] = cue;
            }
        }
        Assert.True(says.Count >= 5, string.Join(", ", says.Keys));
        Assert.DoesNotContain(DragonKinds.Tips, says.Values);
        if (part == HuntNumbers.UpAt.Length) Assert.All(says, s => Assert.Null(s.Value));
        else
        {
            Assert.All(says.Where(s => HuntStroke.IsSwipe(s.Key) || s.Key is HuntBlow.Spit or HuntBlow.Rains or HuntBlow.SwipeBoth), s => Assert.Null(s.Value));
            Assert.All(says.Where(s => HuntStroke.IsSlam(s.Key) || HuntStroke.IsLash(s.Key) || HuntStroke.IsFire(s.Key) || s.Key is HuntBlow.Leap or HuntBlow.Gust), s => Assert.Equal(DragonKinds.DrawsUp, s.Value));
            Assert.Contains(DragonKinds.Snarls, says.Values);
        }
    }

    /// <summary>Struck out of the fire under her, nothing of it is left.</summary>
    [Fact]
    public void TheFireUnderHerGoesOutWhenSheChokes()
    {
        var hunt = Until(In(1, 2, (FakeHunt.Ada, 0, 0.5f)), HuntBlow.Belly, (FakeHunt.Ada, 0, 0.5f));
        hunt.For(1.6);
        Assert.Equal(HuntBlow.Belly, hunt.Mind.Blow);
        hunt.Hit(FakeHunt.Ada, HuntNumbers.ChokesAt * hunt.Mind.AsMuch * 1.1, hunt.Feet + Vector3.Transform(HuntStroke.JetAt(HuntBlow.Belly, 1.6).From, HuntWay.Level(hunt.Mind.Way!.Yaw)));
        hunt.Step();
        Assert.Equal((HuntBlow.None, 1), (hunt.Mind.Blow, hunt.CloudsEnded));
        hunt.Harmed.Clear();
        hunt.For(2.4);
        // What has caught them already burns on for its two seconds.
        Assert.True(hunt.Harmed.Where(h => h.Harm.Blow == HuntBlow.Belly).Sum(h => h.Harm.Share) <= 0.13, string.Join('\n', hunt.Harmed));
    }

    /// <summary>She doesn't stay where she is, and doesn't hop about either: a giant that goes on in heavy strides, with a leap about three times a minute at most. The walk itself and her breath aren't counted.</summary>
    [Fact]
    public void SheGoesOnFromASpotAndIsNoGoat()
    {
        List<double> stays = [];
        var (most, did) = ("", "");
        Dictionary<HuntMove, int> moves = [];
        var (leaps, all) = (0, 0.0);
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 6, 12), (FakeHunt.Bo, -14, 4), (FakeHunt.Cy, 5, 0));
            WildDice dice = new(seed * 77);
            Dictionary<EntityId, Vector3> to = [];
            var (spot, since, blow, move) = (hunt.Feet, 0.0, HuntBlow.None, HuntMove.None);
            for (var end = hunt.Clock + 180; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose; all += 1 / 30.0)
            {
                foreach (var who in hunt.Hunters.Keys.ToArray())
                {
                    if (!to.ContainsKey(who) || dice.Whole(1, 75) == 1) to[who] = hunt.At((float)dice.Between(-22, 22), (float)dice.Between(-24, 18));
                    var way = (to[who] - hunt.Hunters[who].At) with { Y = 0 };
                    if (way.Length() > 1) hunt.Put(who, hunt.Hunters[who].At + Vector3.Normalize(way) * 5 / 30);
                    if (dice.Whole(1, 60) == 1) hunt.Hit(who, 0.0002);
                }
                hunt.Step();
                if (hunt.Mind.Blow != blow && hunt.Mind.Blow == HuntBlow.Leap) leaps++;
                if (hunt.Mind.Moving != move && hunt.Mind.Moving != HuntMove.None) moves[hunt.Mind.Moving] = moves.GetValueOrDefault(hunt.Mind.Moving) + 1;
                if (hunt.Mind.Blow != blow) did += $" {hunt.Mind.Blow}@{M(since)}";
                if (hunt.Mind.Moving != move) did += $" {hunt.Mind.Moving}@{M(since)}";
                // Her place is where she sets off from, not where she came past in the middle of her last leap.
                if (hunt.Mind.Blow != blow && hunt.Mind.Blow == HuntBlow.Leap || move == HuntMove.None && hunt.Mind.Moving is HuntMove.WalksIn or HuntMove.WalksOut) spot = hunt.Feet;
                (blow, move) = (hunt.Mind.Blow, hunt.Mind.Moving);
                if (DragonPrey.Flat(hunt.Feet - spot) > 4)
                {
                    if (since > 0.5) stays.Add(since);
                    if (since >= stays.DefaultIfEmpty(0).Max()) most = $"seed {seed}:{did}";
                    (spot, since, did) = (hunt.Feet, 0, "");
                }
                else if (move is not (HuntMove.WalksIn or HuntMove.Walks or HuntMove.WalksOut) && !HuntStroke.IsFire(blow)) since += 1 / 30.0;
            }
        }
        stays.Sort();
        var told = $"stays: half up to {M(stays[stays.Count / 2])} s, nine of ten {M(stays[stays.Count * 9 / 10])}, at most {M(stays[^1])} ({most}); a leap every {M(all / leaps)} s; {string.Join(' ', moves.Select(m => $"{m.Key} {m.Value}"))}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        // Now and then she walks back to where she was.
        Assert.True(stays[stays.Count * 9 / 10] <= 18 && stays[^1] <= 26, told);
        Assert.True(all / leaps >= 20, told);
    }
}
