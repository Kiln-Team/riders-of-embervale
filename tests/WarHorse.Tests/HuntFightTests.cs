// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The second version of the fight, after December 24, when one could stand under her wing or by her thigh and hit her until she died. No place is safe, everybody gets their answer, and it hurts.</summary>
public sealed class HuntFightTests
{
    /// <summary>The places where one used to be safe: metres to her right and ahead of her feet, in the size she has in the game.</summary>
    public static readonly TheoryData<string, float, float> Places = new()
    {
        { "under the left wing", -5, 0.5f }, { "under the right wing", 5, 0.5f }, { "far under the wing", 9, -1 },
        { "at the left thigh", -1.8f, -1.6f }, { "at the right thigh", 1.8f, -1.6f }, { "under the belly", 0, 0.5f }, { "between her hands", 0.8f, 2.2f },
        { "behind the hip", -2.2f, -3.4f }, { "between hind leg and tail", 1.1f, -4.2f }, { "at the tail", 1, -8 },
        { "beside her neck", 3, 3.4f }, { "before her", 0, 6.4f },
    };

    private static string M(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>What gets somebody there: as she stands, or once she has turned so many degrees after them.</summary>
    private static List<HuntBlow> Gets(Vector3 off, float turns = 0)
    {
        var side = Math.Clamp(HuntStroke.Side(off), -turns, turns);
        return [.. HuntMind.All.Where(b => Can(b, off) || Can(b, HuntStroke.Turned(off, side)))];
        static bool Can(HuntBlow blow, Vector3 off) => blow == HuntBlow.Leap
            // A leap turns by itself; whoever she springs away from is thrown over as well.
            ? DragonPrey.Flat(off) is var far && (far <= HuntNumbers.SpringsOff || far >= HuntNumbers.LeapLeast + HuntNumbers.LeapBefore && far <= HuntNumbers.LeapMost + HuntNumbers.LeapBefore)
            : HuntStroke.Gets(blow, off);
    }

    /// <summary>Every place within 30 m, on a grid of half a metre and on every side of her: something gets there within two seconds, near to her two different blows after a second of turning, and three once she has turned as she likes.</summary>
    [Fact]
    public void ThereIsNoPlaceWhereOneIsSafe()
    {
        // In a second she has turned so far, in one and a half so far: with her first quarter of a second to get going.
        const float second = HuntNumbers.TurnsFree * 0.87f, more = HuntNumbers.TurnsFree * 1.37f;
        List<string> bad = [];
        var (places, least) = (0, 99);
        for (var x = -30f; x <= 30; x += 0.5f)
            for (var z = -30f; z <= 30; z += 0.5f)
            {
                Vector3 off = new(x, 0, z);
                if (DragonPrey.Flat(off) > 30) continue;
                places++;
                var (now, near, turned) = (Gets(off), Gets(off, second), Gets(off, 180));
                least = Math.Min(least, turned.Count);
                if (Gets(off, more).Count == 0 || turned.Count < 3 || DragonPrey.Flat(off) <= HuntNumbers.BesideWithin && near.Count < 2) bad.Add($"{M(x)} {M(z)} ({M(DragonPrey.Flat(off))} m, {M(HuntStroke.Side(off))} degrees): now {string.Join(' ', now)}; soon {string.Join(' ', near)}; turned {string.Join(' ', turned)}");
            }
        TestContext.Current.TestOutputHelper?.WriteLine($"{places} places, at least {least} blows for each");
        Assert.True(bad.Count == 0, $"{bad.Count} of {places} places:\n" + string.Join('\n', bad.Where((_, i) => i % Math.Max(bad.Count / 40, 1) == 0)));
    }

    /// <summary>At each of the places that were safe one blow at least is ready as she stands, without a step, and the wing or the tail or a leg is among them.</summary>
    [Theory, MemberData(nameof(Places))]
    public void WhereTheyStoodSafelySomethingComesAtOnce(string place, float right, float ahead)
    {
        var now = Gets(new(right, 0, ahead));
        // Ahead of her wings she only has to turn a little for the rest.
        Assert.True(now.Count >= (Math.Abs(HuntStroke.Side(new(right, 0, ahead))) > 45 ? 2 : 1), $"{place}: {string.Join(' ', now)}");
        if (Math.Abs(HuntStroke.Side(new(right, 0, ahead))) > 60) Assert.Contains(now, b => HuntStroke.IsSwipe(b) || HuntStroke.IsLash(b) || b is HuntBlow.KickLeft or HuntBlow.KickRight);
    }

    /// <summary>One player who runs back to the same place each time and hits her from there, alone and for a minute: again and again they are hit, within a few seconds of standing there, and most times it throws them.</summary>
    [Theory, MemberData(nameof(Places))]
    public void WhoeverStandsThereAndHitsHerIsHitAndThrownEachTime(string place, float right, float ahead)
    {
        List<(double Waited, string Did)> waits = [];
        var (thrown, all, flames) = (0, 0.0, 0);
        Dictionary<HuntBlow, int> by = [];
        // Of only a few minutes the slowest tenth would be a handful of waits, and luck.
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, right, ahead));
            var (began, stands, there, swing, last, move) = (hunt.Clock, 0.0, 0.0, 0.0, HuntBlow.None, HuntMove.None);
            List<string> did = [];
            var (burnt, played) = (-9.0, hunt.Played.Count);
            while (hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose)
            {
                var seen = hunt.Harmed.Count;
                if (hunt.Clock >= stands)
                {
                    // As fast as one can run: nobody keeps up with a leap, and not with her tail end as she turns.
                    var way = (hunt.Beside(right, ahead) - hunt.Hunters[FakeHunt.Ada].At) with { Y = 0 };
                    var far = way.Length();
                    hunt.Put(FakeHunt.Ada, (hunt.Hunters[FakeHunt.Ada].At + (far > 6.5f / 30 ? way * (6.5f / 30 / far) : way)) with { Y = 0 });
                    if (far < 1.5f)
                    {
                        there += 1 / 30.0;
                        if ((swing += 1 / 30.0) >= 0.6)
                        {
                            hunt.Hit(FakeHunt.Ada, 0.0005);
                            swing = 0;
                        }
                    }
                }
                hunt.Step();
                all += 1 / 30.0;
                if (hunt.Mind.Blow != last && hunt.Mind.Blow != HuntBlow.None) did.Add($"{hunt.Mind.Blow}@{M(there)}");
                if (hunt.Mind.Blow != last && hunt.Mind.Blow is HuntBlow.Fire or HuntBlow.FireBack) flames++;
                if (hunt.Played.Count != played) did.Add($"{hunt.Played[^1].Clip.Name}@{M(there)}/{M(hunt.Clock % 100)}");
                played = hunt.Played.Count;
                (last, move) = (hunt.Mind.Blow, hunt.Mind.Moving);
                foreach (var (_, hit) in hunt.Harmed.Skip(seen).Where(h => !h.Harm.Lingers || h.Harm.Blow == HuntBlow.Belly).ToArray())
                {
                    if (hit.Lingers)
                    {
                        // In the fire from under her one is anything but safe; it counts once.
                        var still = hunt.Clock - burnt < 2;
                        burnt = hunt.Clock;
                        if (still)
                        {
                            there = 0;
                            continue;
                        }
                    }
                    by[hit.Blow] = by.GetValueOrDefault(hit.Blow) + 1;
                    waits.Add((there, string.Join(' ', did)));
                    did.Clear();
                    there = 0;
                    stands = Math.Max(stands, hunt.Clock + HuntThrows.Up(hit.Throws));
                    if (hit.Throws >= HuntThrow.Down) thrown++;
                    var far = hit.Throws switch { HuntThrow.Far => HuntThrows.Far, HuntThrow.Near => HuntThrows.Near, _ => 0 };
                    if (far > 0) hunt.Put(FakeHunt.Ada, hunt.Hunters[FakeHunt.Ada].At + hit.Way * far);
                }
            }
        }
        waits.Sort((a, b) => a.Waited.CompareTo(b.Waited));
        double At(double share) => waits.Count == 0 ? 99 : waits[(int)Math.Min(waits.Count * share, waits.Count - 1)].Waited;
        var told = $"{place}: hit {M(waits.Count / all * 60)} times a minute, thrown or down {(waits.Count == 0 ? 0 : thrown / (double)waits.Count):P0}, half within {M(At(0.5))} s of standing there, nine of ten within {M(At(0.9))}, at most {M(At(1))} ({(waits.Count == 0 ? "" : waits[^1].Did)}); {string.Join(' ', by.OrderByDescending(b => b.Value).Select(b => $"{b.Key} {b.Value}"))}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        // They go over whoever is right at her, and whoever she has thrown is back there before they come.
        Assert.True(flames == 0 || new Vector2(right, ahead).Length() > HuntStroke.FanFrom, $"{flames} times flames, {told}");
        Assert.True(waits.Count / all * 60 >= 6, told);
        // Now and then one stands under her flames or has just outrun her leap: that is luck, not a place.
        Assert.True(At(0.9) <= 6.5 && At(0.97) <= 9 && At(1) <= 12, $"{M(At(0.97))}; {told}");
        // Before her her jaws come most of the time: quick ones that only drive them back. And whoever she springs away from is only struck.
        Assert.True(thrown >= waits.Count * (ahead > 3 ? 0.15 : 0.45), told);
    }

    /// <summary>She isn't still for long, whoever is there and wherever: from the end of one blow to the sign of the next.</summary>
    [Fact]
    public void SheIsNeverIdleWhileSomebodyIsThere()
    {
        Dictionary<HuntBlow, int> blows = [];
        var (longest, strode, all, at) = (0.0, 0.0, 0.0, "");
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 2, 9), (FakeHunt.Bo, -14, 4), (FakeHunt.Cy, 4, -18));
            WildDice dice = new(seed * 31);
            var (last, move, moved) = (HuntBlow.None, HuntMove.None, "");
            var (began, free, walks) = (hunt.Clock, hunt.Clock, 0.0);
            Dictionary<EntityId, Vector3> to = [];
            while (hunt.Clock < began + 120 && hunt.Mind.Stage == HuntStage.Loose)
            {
                foreach (var who in hunt.Hunters.Keys.ToArray())
                {
                    if (!to.ContainsKey(who) || dice.Whole(1, 90) == 1) to[who] = hunt.Feet + Vector3.Transform(Vector3.UnitZ * (float)dice.Between(3, 24), HuntWay.Level((float)dice.Between(0, 360)));
                    var way = (to[who] - hunt.Hunters[who].At) with { Y = 0 };
                    if (way.Length() > 1) hunt.Put(who, (hunt.Hunters[who].At + Vector3.Normalize(way) * 5 / 30) with { Y = 0 });
                    if (dice.Whole(1, 60) == 1) hunt.Hit(who, 0.0003);
                }
                hunt.Step();
                all += 1 / 30.0;
                // Striding after somebody she isn't idle.
                if (hunt.Mind.Moving is HuntMove.WalksIn or HuntMove.Walks) (free, walks) = (free + 1 / 30.0, walks + 1 / 30.0);
                strode = Math.Max(strode, walks);
                if (hunt.Mind.Moving != move) moved += $" {hunt.Mind.Moving}@{M(hunt.Clock - free)}";
                move = hunt.Mind.Moving;
                if (hunt.Mind.Blow == last) continue;
                if (hunt.Mind.Blow == HuntBlow.None) moved = "";
                if (hunt.Mind.Blow == HuntBlow.None) (free, walks) = (hunt.Clock, 0);
                else
                {
                    blows[hunt.Mind.Blow] = blows.GetValueOrDefault(hunt.Mind.Blow) + 1;
                    if (last == HuntBlow.None && hunt.Clock - free > longest) (longest, at) = (hunt.Clock - free, $"seed {seed} at {M(hunt.Clock - began)} s before {hunt.Mind.Blow}:{moved}");
                }
                last = hunt.Mind.Blow;
            }
        }
        var told = $"{M(blows.Values.Sum() / all * 60)} blows a minute, at most {M(longest)} s between two ({at}), up to {M(strode)} s in strides: {string.Join(' ', blows.OrderByDescending(b => b.Value).Select(b => $"{b.Key} {b.Value}"))}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(longest <= 4 && strode <= 8, told);
        Assert.True(blows.Values.Sum() / all * 60 >= 17, told);
        Assert.True(blows.Count >= 12, told);
    }

    /// <summary>All of her weighs tons: on her feet she never turns faster than 60 degrees a second, and between two blows only as fast as her steps go.</summary>
    [Fact]
    public void SheTurnsLikeSomethingHeavy()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 5, 0));
            var (yaw, began) = (hunt.Mind.Way!.Yaw, hunt.Clock);
            while (hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose)
            {
                // Round and round her, as fast as one can run.
                var off = hunt.Hunters[FakeHunt.Ada].At - hunt.Feet;
                hunt.Put(FakeHunt.Ada, (hunt.Feet + Vector3.Transform(Vector3.Normalize(off with { Y = 0 }) * 5, HuntWay.Level(60 / 30f))) with { Y = 0 });
                hunt.Step();
                var way = hunt.Mind.Way!;
                var fast = Math.Abs(HuntWay.Off(yaw, way.Yaw)) * 30;
                yaw = way.Yaw;
                if (way.Part == HuntPart.Leaps || way.In < 0.1 && fast > 60) continue;
                // In the swipe her feet carry her round as the animator made it: 30 degrees in all, 65 a second at its fastest moment.
                Assert.True(fast <= (hunt.Mind.Moving is HuntMove.WheelsLeft or HuntMove.WheelsRight ? 63 : hunt.Mind.Blow == HuntBlow.None ? HuntNumbers.TurnsFree : way.Part == HuntPart.Goes ? 66 : HuntNumbers.TurnsInto) + 0.5, $"seed {seed}: {M(fast)} degrees a second in {hunt.Mind.Blow} {way.Part}");
            }
        }
    }

    // ------------------------------------------------------------------------------------------------------------ how it lands

    /// <summary>What the labs and a fight in the game measured: the game takes the points off, and leaves a fifth at least. What is asked for is what is gone.</summary>
    [Theory]
    [InlineData(363, 340, 73)]
    [InlineData(561, 340, 221)]
    [InlineData(495, 340, 155)]
    [InlineData(406, 148, 258)]
    [InlineData(127, 84, 43)]
    [InlineData(119, 97, 24)]
    public void TheGameTakesTheArmorsPointsOffABlow(int raw, double points, int landed) => Assert.Equal(landed, Lands(raw, points), 1.0);

    private static double Lands(int raw, double points) => Math.Max(raw - points, raw * HuntHarm.Leaves);

    [Theory]
    [InlineData(0)]
    [InlineData(97)]
    [InlineData(238)]
    [InlineData(340)]
    [InlineData(629)]
    public void WhateverTheyWearSoMuchIsGoneAsItShallBe(double points)
    {
        foreach (var share in (double[])[0.07, 0.22, 0.45, 0.9])
            foreach (var health in (int[])[300, 1649, 2400])
                Assert.InRange(Lands(HuntHarm.Raw(health * share, points), points), health * share - 3, health * share + 3);
    }

    /// <summary>Better armor is worth it: a heavy blow in none at all, in the 340 points the owner had, in the best there is, and in better than that. What a guard, a talent or a meal takes off comes on top.</summary>
    [Theory]
    [InlineData(0, 0.9)]
    [InlineData(340, 0.68)]
    [InlineData(629, 0.45)]
    [InlineData(1000, 0.3)]
    [InlineData(5000, 0.3)]
    public void BetterArmorIsWorthIt(double points, double gone)
    {
        var share = HuntStroke.Of(HuntBlow.SwipeLeft).Takes;
        Assert.Equal(0.45, share);
        Assert.Equal(gone, HuntHarm.Takes(share, points, false, 1), 0.01);
        Assert.Equal(gone, Lands(HuntHarm.Raw(1649 * HuntHarm.Takes(share, points, false, 1), points), points) / 1649, 0.01);
        // Nobody who was whole dies of one that isn't meant to kill; of one that is, everybody does who has no better armor than the best.
        Assert.True(HuntHarm.Takes(0.5, points, true, 1.4) <= 0.9);
        Assert.True(points > 629 || HuntHarm.Takes(0.95, points, false, 1.06) >= 1);
    }

    /// <summary>In the air and on their back nothing but fire hurts them, and once they stand nothing throws them for a while: with a dragon that has three others to think of as well, too.</summary>
    [Fact]
    public void NobodyIsThrownAgainBeforeTheyCouldGetAway()
    {
        var thrown = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 4, -2), (FakeHunt.Bo, -4, -2), (FakeHunt.Cy, 1, -5));
            for (var began = hunt.Clock; hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose; hunt.Step())
                foreach (var (who, right, ahead) in new[] { (FakeHunt.Ada, 4f, -2f), (FakeHunt.Bo, -4f, -2f), (FakeHunt.Cy, 1f, -5f) })
                    if (hunt.Mind.Way!.Part != HuntPart.Leaps) hunt.Put(who, hunt.Beside(right, ahead));
            foreach (var theirs in hunt.Harmed.GroupBy(h => h.Harm.Who))
            {
                var (stands, down) = (double.MinValue, false);
                foreach (var (at, harm) in theirs)
                {
                    Assert.True(at >= stands - 0.001 || harm.Lingers, $"{harm} while they are down");
                    if (HuntThrows.Up(harm.Throws) <= 0) continue;
                    Assert.True(!down || at >= stands + HuntThrows.Free - 0.001, $"{harm} {at - stands:0.00} s after they stood up");
                    (stands, down) = (at + HuntThrows.Up(harm.Throws), true);
                    thrown++;
                }
            }
        }
        Assert.True(thrown >= 60, $"{thrown}");
    }

    /// <summary>One hunter in reach of her wings, tail and legs for two minutes, and what the game makes of each blow. The seconds from a blow that should have thrown them to the next one.</summary>
    private static (List<double> Gaps, List<HuntHit> Hits) Beside(Func<HuntHit, HuntThrow> becomes, EntityId horse = default)
    {
        List<double> gaps = [];
        List<HuntHit> hits = [];
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 4, -2));
            hunt.Becomes = becomes;
            for (var began = hunt.Clock; hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose; hunt.Step())
                if (hunt.Mind.Way!.Part != HuntPart.Leaps) hunt.Hunters[FakeHunt.Ada] = new(FakeHunt.Ada, "", hunt.Beside(4, -2)) { Horse = horse };
            var real = hunt.Harmed.Where(h => !h.Harm.Lingers).ToArray();
            hits.AddRange(real.Select(r => r.Harm));
            gaps.AddRange(real.Zip(real.Skip(1)).Where(two => HuntThrows.Up(two.First.Harm.Throws) > 0).Select(two => two.Second.At - two.First.At - HuntThrows.Up(two.First.Harm.Throws)));
        }
        return (gaps, hits);
    }

    /// <summary>Nobody is thrown out of a saddle, and a guard may hold. Then nobody lies there, and nothing spares them: sitting beside her was the last safe place, for after each blow she let go of a rider for three seconds.</summary>
    [Fact]
    public void OnlyWhoeverReallyLiesThereIsSpared()
    {
        var (thrown, _) = Beside(static hit => hit.Throws);
        Assert.All(thrown, gap => Assert.True(gap >= -0.001, M(gap)));
        var (rides, _) = Beside(static _ => HuntThrow.None, new EntityId(77));
        Assert.True(rides.Count(gap => gap < -0.2) >= 5, string.Join(' ', rides.Select(M)));
        var (guards, hits) = Beside(static hit => hit.Guarded.Throws);
        Assert.Contains(guards, gap => gap < -0.2);
        // What throws somebody far throws them near behind a guard, and all else only pushes them; and that nearer place has been looked at too.
        Assert.All(hits, hit => Assert.True(hit.Guarded.Throws <= HuntHarm.Behind(hit.Throws) && hit.Guarded.Throws != HuntThrow.Down, $"{hit}"));
        Assert.Contains(hits, hit => hit is { Throws: HuntThrow.Far, Guarded.Throws: HuntThrow.Near });
        Assert.All(hits, hit => Assert.Equal(1, hit.Guarded.Way.Length(), 0.001));
    }

    /// <summary>With half of her health gone she rages, and glows from then on: said once, however she got there and long before the time makes her angry.</summary>
    [Fact]
    public void HerLastPartBeginsWithHerRage()
    {
        var hunt = HuntLooseTests.Loose(5, null, true, (FakeHunt.Ada, 8, 14));
        hunt.For(1).Mind.Next(FakeHunt.Ada);
        hunt.Until(HuntStage.Up, 12).Until(HuntStage.Loose, 120).For(3);
        Assert.Empty(hunt.Said(DragonDoes.Enrages));
        hunt.Mind.Next(FakeHunt.Ada);
        hunt.Until(HuntStage.Up, 12).Until(HuntStage.Loose, 170).For(10);
        Assert.Equal(1, Assert.Single(hunt.Signs, s => s.Sign.What == DragonDoes.Enrages).Sign.Hard);
    }

    /// <summary>An archer farther away than she looks for anybody used to shoot her dead while she stood there. Whoever only watches from there is left alone.</summary>
    [Theory]
    [InlineData(66)]
    [InlineData(80)]
    public void NobodyShootsHerFromWhereSheDoesNotGetAtThem(float away)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 0, 0), (FakeHunt.Bo, 0, 0));
            hunt.Put(FakeHunt.Ada, hunt.Floor!.Middle + new Vector3(away, 0, 0));
            hunt.Put(FakeHunt.Bo, hunt.Floor.Middle - new Vector3(80, 0, 0));
            hunt.For(6);
            Assert.Empty(hunt.Harmed);
            for (var shots = 0; shots < 30; shots++) hunt.For(2).Hit(FakeHunt.Ada, 0.0005);
            Assert.True(hunt.Harmed.Count(h => h.Harm.Who == FakeHunt.Ada && !h.Harm.Lingers) >= 3, $"seed {seed}: {string.Join(' ', hunt.Signs.Select(s => $"{s.Sign.What} {s.Sign.Phase}"))}");
            Assert.DoesNotContain(hunt.Harmed, h => h.Harm.Who == FakeHunt.Bo);
        }
    }

    /// <summary>Nothing of hers reaches into a base: so nothing out of one reaches her, and a flame altar put up in the middle of the fight is no way to win it.</summary>
    [Fact]
    public void NobodyBeatsHerOutOfTheirBase()
    {
        var hunt = HuntLooseTests.Loose(2, null, true, (FakeHunt.Ada, 4, 8));
        hunt.For(1);
        Assert.True(hunt.Hit(FakeHunt.Ada, 0.001) > 0);
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { AtBase = true };
        hunt.For(0.1);
        Assert.Equal(0, hunt.Hit(FakeHunt.Ada, 0.001));
        var health = hunt.Health;
        // And then nobody hurts her, and in the end she has had enough of it.
        while (!hunt.Mind.Over && hunt.Clock < 600) hunt.For(5).Hit(FakeHunt.Ada, 0.01);
        Assert.Equal((HuntEnd.TorLoose, health), (hunt.Mind.End, hunt.Health));
        // An admin who stands there still sees the next part of the fight.
        var shows = HuntLooseTests.Loose(2, null, true, (FakeHunt.Ada, 4, 8));
        shows.Hunters[FakeHunt.Ada] = shows.Hunters[FakeHunt.Ada] with { AtBase = true };
        shows.For(1).Health = 0.4;
        Assert.Equal(HuntNext.Beaten, shows.Mind.Next(FakeHunt.Ada));
        shows.Until(HuntStage.Dazed, 12);
        Assert.Equal(0.4 - HuntNumbers.WeakAt, shows.Mind.Hurt[FakeHunt.Ada], 6);
    }

    /// <summary>Her health is made as she is called, for those who are near then. Whoever has gone aside until she has landed was counted, and she isn't three times too tough for the one who is left at the trap.</summary>
    [Theory]
    [InlineData(4, 1, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(1, 3, 0.3 / 1.08)]
    [InlineData(0, 1, 1)]
    public void HerHealthAndWhatHurtsHerGoByTheSameCount(int made, int there, double counts)
    {
        var hunt = new FakeHunt(clearing: true) { MadeFor = made };
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats);
        for (var i = 1; i < there; i++) hunt.Put(new EntityId((uint)(20 + i)), hunt.At(30, 5 * i));
        hunt.Mind.KnotHit(FakeHunt.Ada);
        hunt.For(2);
        Assert.Equal(0.01 * counts, hunt.Hit(FakeHunt.Ada, 0.01), 6);
    }

    /// <summary>Whoever stays on a rock three metres high, wherever she goes, and whoever keeps at her side where neither a leap nor a step is possible: she still gets at them.</summary>
    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    [InlineData(false, 3)]
    public void NoRockAndNoWoodMakesAPlaceSafe(bool clearing, float up)
    {
        foreach (var (right, ahead) in ((float, float)[])[(5, 0.5f), (-1.8f, -1.6f), (0, 0.5f), (1, -8), (3, 3.4f), (0, 6.4f), (-9, -5)])
        {
            var (hits, waits, all, did, longest) = (0, 0.0, 0.0, new List<string>(), "");
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var hunt = HuntLooseTests.Loose(seed, null, clearing, (FakeHunt.Ada, right, ahead));
                var (began, last, rock) = (hunt.Clock, hunt.Clock, hunt.Beside(right, ahead) + Vector3.UnitY * up);
                while (hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose)
                {
                    if (hunt.Mind.Way!.Part != HuntPart.Leaps) hunt.Put(FakeHunt.Ada, up > 0 ? rock : hunt.Beside(right, ahead));
                    if ((int)(hunt.Clock * 30) % 18 == 0) hunt.Hit(FakeHunt.Ada, 0.0003);
                    var (seen, blow) = (hunt.Harmed.Count, hunt.Mind.Blow);
                    hunt.Step();
                    if (hunt.Mind.Blow != blow) did.Add($"{hunt.Mind.Blow}@{M(hunt.Clock - last)}");
                    if (hunt.Harmed.Skip(seen).All(h => h.Harm.Lingers)) continue;
                    hits++;
                    if (hunt.Clock - last > waits) (waits, longest) = (hunt.Clock - last, string.Join(' ', did));
                    did.Clear();
                    last = hunt.Clock;
                }
                all += hunt.Clock - began;
            }
            var told = $"{M(right)} {M(ahead)}, {M(up)} m up: hit {M(hits / all * 60)} times a minute, at most {M(waits)} s between two ({longest})";
            TestContext.Current.TestOutputHelper?.WriteLine(told);
            Assert.True(hits / all * 60 >= 6 && waits <= 17, told);
        }
    }

    /// <summary>Somebody who stays at one of the places where the owner stood, alone with her, goes along as she turns and hits her all the while: from getting there to being hit it is seconds. Beside her neck, between the
    /// reach of her jaws and that of her wings, they are hit at all only because she strikes at where they run to; what is made for that place, a bite to the side and her claws, has yet to come.</summary>
    [Theory]
    [InlineData(0, 7, 6)]
    [InlineData(1, 7, 6)]
    [InlineData(2, 7, 6)]
    [InlineData(3, 60, 1)]
    public void WhoeverGoesAlongWithHerIsHitAllTheSame(int place, double most, double least)
    {
        var (told, stood, hits) = Stands(place);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(stood <= most && hits >= least, told);
    }

    private static readonly (string Name, float Right, float Ahead)[] s_waits = [("under the wing", 5, 0.5f), ("at the thigh", -1.8f, -1.6f), ("behind her", 0.5f, -6), ("beside her neck", 4, 5)];

    /// <summary>Three minutes at each of the places where the owner stood, alone and with one at each of them: they hit her, are thrown, lie there, run back, and see where she has turned to 0.4 s later, as people do. How long it takes from one blow that lands on them to the next.</summary>
    private static (string Told, double Stood, double Hits) Stands(int only)
    {
        List<double>[] between = [[], [], [], []];
        var (stood, all, blows, did, why) = (new double[4], 0.0, 0, new List<string>(), "");
        for (ulong seed = 1; seed <= 3; seed++)
        {
            EntityId[] who = [new(31), new(32), new(33), new(34)];
            var there = Enumerable.Range(0, 4).Where(i => only < 0 || only == i).ToArray();
            var hunt = HuntLooseTests.Loose(seed, null, true, [.. there.Select(i => (who[i], s_waits[i].Right, s_waits[i].Ahead))]);
            var (began, last) = (hunt.Clock, HuntBlow.None);
            var (hit, lies, stands) = (new double[4], new double[4], new double[4]);
            Array.Fill(hit, hunt.Clock);
            Queue<Vector3[]> seenOf = [];
            while (hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose)
            {
                var leaps = hunt.Mind.Way!.Part == HuntPart.Leaps;
                seenOf.Enqueue([.. s_waits.Select(w => hunt.Beside(w.Right, w.Ahead))]);
                var spots = seenOf.Count > 12 ? seenOf.Dequeue() : seenOf.Peek();
                foreach (var i in there)
                {
                    if (hunt.Clock < lies[i]) continue;
                    var way = (spots[i] - hunt.Hunters[who[i]].At) with { Y = 0 };
                    var far = way.Length();
                    if (far > 1) hunt.Put(who[i], (hunt.Hunters[who[i]].At + way * (6.5f / 30 / far)) with { Y = 0 });
                    if (far > 2 || leaps) continue;
                    if ((stands[i] += 1 / 30.0) > stood[i]) (stood[i], why) = (stands[i], string.Join(' ', did.TakeLast(8)));
                    if ((int)(hunt.Clock * 30) % 18 == 0) hunt.Hit(who[i], 0.0002);
                }
                var seen = hunt.Harmed.Count;
                hunt.Step();
                all += 1 / 30.0;
                if (hunt.Mind.Blow != last && hunt.Mind.Blow != HuntBlow.None) blows++;
                if (hunt.Mind.Blow != last) did.Add($"{hunt.Mind.Blow}@{M(hunt.Clock - began)}{(hunt.Mind.Blow == HuntBlow.None ? hunt.Mind.Moving.ToString() : "")}");
                last = hunt.Mind.Blow;
                // Whoever burns doesn't stand there unharmed.
                foreach (var burns in hunt.Harmed.Skip(seen)) stands[Array.IndexOf(who, burns.Harm.Who)] = 0;
                foreach (var (_, harm) in hunt.Harmed.Skip(seen).Where(h => !h.Harm.Lingers).ToArray())
                {
                    var i = Array.IndexOf(who, harm.Who);
                    between[i].Add(hunt.Clock - hit[i]);
                    (hit[i], stands[i], lies[i]) = (hunt.Clock, 0, hunt.Clock + HuntThrows.Up(harm.Throws));
                    var flies = harm.Throws switch { HuntThrow.Far => HuntThrows.Far, HuntThrow.Near => HuntThrows.Near, _ => 0 };
                    if (flies > 0) hunt.Put(who[i], hunt.Hunters[who[i]].At + harm.Way * flies);
                }
            }
            foreach (var i in there) between[i].Add(hunt.Clock - hit[i]);
        }
        var told = string.Join("; ", Enumerable.Range(0, 4).Where(i => between[i].Count > 0).Select(i =>
        {
            between[i].Sort();
            return $"{s_waits[i].Name} {between[i].Count}: usual {M(between[i][between[i].Count / 2])}, nine of ten {M(between[i][between[i].Count * 9 / 10])}, longest {M(between[i][^1])}, stood {M(stood[i])}";
        }));
        return ($"{(only < 0 ? "all four" : "alone")}, {M(blows / all * 60)} blows a minute: {told} ({why})", stood.Max(), between.Sum(b => Math.Max(b.Count - 3, 0)) / all * 60);
    }

    /// <summary>Five of them who come, die, wake, ride, go into their base and leave the game at any moment, and an admin who asks for the next part whenever they like: she always goes on, spares whom she has to, and it always ends.</summary>
    [Fact]
    public void WhateverTheyDoItGoesOnAndEnds()
    {
        EntityId[] all = [FakeHunt.Ada, FakeHunt.Bo, FakeHunt.Cy, new(14), new(15)];
        Dictionary<HuntEnd, int> ends = [];
        var (blows, longest) = (0, 0.0);
        for (ulong seed = 1; seed <= 40; seed++)
        {
            WildDice dice = new(seed * 101);
            var hunt = new FakeHunt(seed: seed, step: seed % 4 == 0 ? 1 / 12.0 : 1 / 30.0, clearing: seed % 5 != 0);
            foreach (var who in all) hunt.Put(who, hunt.At(34, 5 + who.Value % 5));
            hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
            var (began, idle, last, gasps, seen) = (hunt.Clock, 0.0, hunt.Clock, 0.0, hunt.Signs.Count);
            while (!hunt.Mind.Over && hunt.Clock < began + 420)
            {
                var who = all[dice.Whole(0, 4)];
                var what = dice.Whole(1, 700);
                if (!hunt.Hunters.TryGetValue(who, out var one)) one = new(who, "", hunt.At((float)dice.Between(-30, 30), (float)dice.Between(-30, 30)));
                if (what <= 3) hunt.Hunters.Remove(who);
                else if (what <= 6) hunt.Hunters[who] = one with { Up = false };
                else if (what <= 14) hunt.Hunters[who] = one with { Up = true, AtBase = false, At = hunt.At((float)dice.Between(-60, 60), (float)dice.Between(-60, 60)) };
                else if (what <= 16) hunt.Hunters[who] = one with { AtBase = true };
                else if (what <= 20) hunt.Hunters[who] = one with { Horse = one.Horse.IsNone ? new EntityId(77) : EntityId.None };
                else if (what <= 21) hunt.Mind.Next(who);
                else if (what <= 60 && hunt.Mind.Way is not null) hunt.Hunters[who] = one with { At = hunt.Beside((float)dice.Between(-9, 9), (float)dice.Between(-12, 12)) };
                else if (what <= 90) hunt.Hit(who, dice.Between(0, 0.004));
                var harmed = hunt.Harmed.Count;
                var (stage, spared) = (hunt.Mind.Stage, hunt.Hunters.Values.Where(h => !h.Up || h.AtBase).Select(h => h.Entity).ToHashSet());
                hunt.Step();
                Assert.All(hunt.Harmed.Skip(harmed), h => Assert.True(!spared.Contains(h.Harm.Who) && hunt.Hunters.ContainsKey(h.Harm.Who) && h.Harm.Share is > 0 and < 1.5, $"seed {seed}: {h.Harm}"));
                // Whoever is right beside her and may be hurt never waits long, though they are suddenly somewhere else at any moment, make her reel, and others are there. Only one that was shot out of the air lies there and gasps first: that is what they get for it.
                if (hunt.Signs.Count > seen && hunt.Signs.Skip(seen).Any(s => s.Sign.What == DragonDoes.Crashes)) gasps = hunt.Clock + HuntNumbers.Gasps;
                seen = hunt.Signs.Count;
                var near = hunt.Mind.Stage == HuntStage.Loose && stage == HuntStage.Loose && hunt.Clock > gasps && hunt.Hunters.Values.Any(h => h.Up && !h.AtBase && DragonPrey.Flat(h.At - hunt.Feet) < 12);
                // To stalk somebody is something, and so is the roar her rage begins with.
                var roars = hunt.Mind.Rages && hunt.Mind.IsReeling && hunt.Played[^1].Clip is var roar && (roar == HuntClips.RoarsThere || roar == HuntClips.RoarsHard);
                idle = near && !roars && hunt.Mind.Blow == HuntBlow.None && hunt.Mind.Prey.IsNone && hunt.Mind.Way!.Part != HuntPart.Leaps ? idle + hunt.Clock - last : 0;
                last = hunt.Clock;
                longest = Math.Max(longest, idle);
                Assert.True(idle < 7.5, $"seed {seed}: nothing for {M(idle)} s at {M(hunt.Clock)}, {hunt.Mind.Moving}");
            }
            // And then they all go.
            hunt.Hunters.Clear();
            hunt.Until(h => h.Mind.Over, HuntNumbers.AloneFor + 120);
            Assert.True(hunt.GivenBack == 1, $"seed {seed}: {hunt.Mind.End}");
            foreach (var phases in hunt.Signs.Where(s => s.Sign.What is not (DragonDoes.Spit or DragonDoes.Leap or DragonDoes.Cracks)).GroupBy(s => s.Sign.What))
                Assert.NotEqual(DragonPhase.Sign, phases.Last().Sign.Phase);
            ends[hunt.Mind.End] = ends.GetValueOrDefault(hunt.Mind.End) + 1;
            blows += hunt.Harmed.Count;
        }
        TestContext.Current.TestOutputHelper?.WriteLine($"{blows} hits, at most {M(longest)} s between two blows; {string.Join(' ', ends.Select(e => $"{e.Key} {e.Value}"))}");
        Assert.True(blows > 500, $"{blows}");
    }

    /// <summary>Beside a cliff nobody is thrown over it, for the game would hurt them for the fall as well: they fly another way, less far, or go down where they are.</summary>
    [Fact]
    public void NobodyFallsFartherThanTheGameLetsThem()
    {
        Assert.True(HuntThrows.FarUp <= HuntThrows.FallsFree && HuntThrows.NearUp <= HuntThrows.FallsFree);
        var hunt = HuntLooseTests.Loose(3, null, true, (FakeHunt.Ada, 5, -1));
        var far = 0;
        foreach (var how in new[] { HuntThrow.Near, HuntThrow.Far })
            for (var turn = 0; turn < 360; turn += 15)
            {
                var at = hunt.Beside(5, -1);
                var (goes, way) = hunt.Mind.Flies(at, how, Vector3.Transform(Vector3.UnitZ, HuntWay.Level(turn)));
                if (goes <= HuntThrow.Down) continue;
                far++;
                var (metres, high) = goes == HuntThrow.Far ? (HuntThrows.Far, HuntThrows.FarUp) : (HuntThrows.Near, HuntThrows.NearUp);
                foreach (var more in new[] { 0f, 2.5f })
                    Assert.True(hunt.Floor!.Lives(at + way * (metres + more)) is { } ground && at.Y + high - ground <= HuntThrows.FallsFree, $"{how} {turn}");
            }
        Assert.True(far > 20, $"{far}");
    }

    private sealed class Ledge(Func<double, double, double> high, Func<WorldPosition, bool>? deadly = null) : IHuntPlace
    {
        public double? Ground(WorldPosition place) => FakeHunt.Bait.Y + high(place.X - FakeHunt.Bait.X, place.Z - FakeHunt.Bait.Z);
        public bool? Clear(WorldPosition from, WorldPosition to) => true;
        public bool? Deadly(WorldPosition feet) => deadly?.Invoke(feet) ?? false;
        public bool NearBase(WorldPosition place) => false;
        public IHuntLook Around(WorldPosition min, WorldPosition max) => new Empty();
        public void Blocks(in HuntSolid by) { }
        private sealed class Empty : IHuntLook { public IReadOnlyList<HuntSolid>? Next() => []; }
    }

    /// <summary>A Far throw along a ledge with a drop or deadly Shroud four metres to the right and a player facing 20 degrees right must only play a sequence whose actual path, landing and slide are checked.</summary>
    [Fact]
    public void TheSequenceThatPlaysStaysOnTheLedge()
    {
        var hunt = new FakeHunt(clearing: true, land: new Ledge((x, _) => x > 4 ? -20 : 0));
        while (!hunt.Floor!.Known) hunt.Floor.Look();
        var at = new Vector3(0, 0, hunt.Floor.Middle.Z - 5);
        const float looks = 20;

        // Direct check: +20 deg goes 5.13 m right (off the 4 m drop), so Far deflects to the next playable slot (-25 deg) with zero rounding drift.
        var (goes, way) = hunt.Mind.Flies(at, HuntThrow.Far, Vector3.UnitZ, looks);
        Assert.Equal(HuntThrow.Far, goes);
        var actualYaw = HuntThrows.Goes(looks, HuntWay.YawOf(way));
        Assert.Equal(0, MathF.Abs(HuntWay.Off(actualYaw, HuntWay.YawOf(way))), 2);
        Assert.NotEqual(HuntThrows.Of(HuntThrow.Far, looks, looks), HuntThrows.Of(goes, looks, HuntWay.YawOf(way)));
        var actual = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(actualYaw));
        foreach (var more in new[] { 0f, 2.5f })
            Assert.True(hunt.Floor.Lives(at + actual * (HuntThrows.Far + more)) is { } ground && at.Y + HuntThrows.FarUp - ground <= HuntThrows.FallsFree, $"actual {actualYaw} deg at {at + actual * (HuntThrows.Far + more)}");

        // Through Lands: uses the player's body yaw for both unblocked and guarded throws, and re-checks at launch if they turn before the sequence starts.
        hunt.Put(FakeHunt.Ada, hunt.At(-34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Fights);
        hunt.Harmed.Clear();
        hunt.Hunters[FakeHunt.Ada] = new(FakeHunt.Ada, "", at) { Yaw = looks };
        hunt.Step();
        hunt.Harmed.Clear();
        hunt.Mind.Lands(new(FakeHunt.Ada, HuntBlow.SwipeRight, 0.3) { Throws = HuntThrow.Far, Way = Vector3.UnitZ, Blocks = true });
        var hit = Assert.Single(hunt.Harmed).Harm;
        Assert.Equal(HuntThrow.Far, hit.Throws);
        Assert.Equal(0, MathF.Abs(HuntWay.Off(HuntThrows.Goes(looks, HuntWay.YawOf(hit.Way)), HuntWay.YawOf(hit.Way))), 2);
        Assert.Equal(HuntThrow.Near, hit.Guarded.Throws);
        Assert.Equal(0, MathF.Abs(HuntWay.Off(HuntThrows.Goes(looks, HuntWay.YawOf(hit.Guarded.Way)), HuntWay.YawOf(hit.Guarded.Way))), 2);
        foreach (var more in new[] { 0f, 2.5f })
            Assert.True(hunt.Floor.Lives(at + hit.Way * (HuntThrows.Far + more)) is { } g && at.Y + HuntThrows.FarUp - g <= HuntThrows.FallsFree);

        // Player faced 0 deg when hit, then turned 20 deg right before the sequence could launch: Pick re-checks with live stance and avoids the drop.
        hunt.Hunters.Clear();
        hunt.For(HuntThrows.Up(HuntThrow.Far) + HuntThrows.Free + 0.1);
        hunt.Hunters[FakeHunt.Ada] = new(FakeHunt.Ada, "", at) { Yaw = 0 };
        hunt.Step();
        hunt.Harmed.Clear();
        hunt.Mind.Lands(new(FakeHunt.Ada, HuntBlow.SwipeRight, 0.3) { Throws = HuntThrow.Far, Way = Vector3.UnitZ, Blocks = true });
        var calm = Assert.Single(hunt.Harmed).Harm;
        Assert.Equal((HuntThrow.Far, 0), (calm.Throws, HuntThrows.Way(0, HuntWay.YawOf(calm.Way))));
        Assert.NotNull(hunt.LastFlies);
        var turned = HuntThrows.Pick(calm.Throws, calm.Way, looks, blocked: false, swims: false, grounded: true, how => hunt.LastFlies!(at, how, looks));
        Assert.NotNull(turned);
        Assert.Equal(HuntThrow.Far, turned.Value.How);
        Assert.NotEqual(HuntThrows.Of(HuntThrow.Far, looks, looks), turned.Value.Sequence);
        Assert.Equal(HuntThrows.Of(HuntThrow.Far, looks, -25), turned.Value.Sequence);

        // Blocked path on the quantized +20 deg ray while the intended 0 deg ray is clear: rejects +20 deg and picks a clear playable ray.
        var walled = new FakeHunt(clearing: true, land: new Ledge((_, _) => 0)) { Clears = (_, to) => to.X <= 4 };
        while (!walled.Floor!.Known) walled.Floor.Look();
        var (wHow, wWay) = walled.Mind.Flies(at, HuntThrow.Far, Vector3.UnitZ, looks);
        Assert.Equal(HuntThrow.Far, wHow);
        Assert.True((at + wWay * HuntThrows.Far).X <= 4, $"{at + wWay * HuntThrows.Far}");
        Assert.Equal(0, MathF.Abs(HuntWay.Off(HuntThrows.Goes(looks, HuntWay.YawOf(wWay)), HuntWay.YawOf(wWay))), 2);

        // Safe landing at 15 m, drop only on the 17.5 m slide along the played ray: rejects straight ahead and deflects onto safe ground.
        var slideEdge = new FakeHunt(clearing: true, land: new Ledge((_, z) => z > hunt.Floor.Middle.Z + 12.5 ? -20 : 0));
        while (!slideEdge.Floor!.Known) slideEdge.Floor.Look();
        var slideAt = new Vector3(0, 0, slideEdge.Floor.Middle.Z - 3);
        Assert.Equal(0f, slideEdge.Floor.Lives(slideAt + Vector3.UnitZ * HuntThrows.Far)!.Value, 2);
        var (slHow, slWay) = slideEdge.Mind.Flies(slideAt, HuntThrow.Far, Vector3.UnitZ, 0);
        Assert.Equal(HuntThrow.Far, slHow);
        Assert.NotEqual(0, HuntThrows.Way(0, HuntWay.YawOf(slWay)));
        foreach (var more in new[] { 0f, 2.5f })
            Assert.True(slideEdge.Floor.Lives(slideAt + slWay * (HuntThrows.Far + more)) is { } sg && slideAt.Y + HuntThrows.FarUp - sg <= HuntThrows.FallsFree);

        // Deadly Shroud to the right: neither landing, slide nor path enters deadly Shroud.
        var shrouded = new FakeHunt(clearing: true, land: new Ledge((_, _) => 0, feet => feet.X - FakeHunt.Bait.X > 1));
        while (!shrouded.Floor!.Known) shrouded.Floor.Look();
        var byShroud = new Vector3(-3, 0, shrouded.Floor.Middle.Z - 5);
        Assert.False(shrouded.Floor.IsDeadly(byShroud));
        Assert.NotNull(shrouded.Floor.Lives(byShroud + Vector3.UnitZ * HuntThrows.Far));
        var (sHow, sWay) = shrouded.Mind.Flies(byShroud, HuntThrow.Far, Vector3.UnitZ, looks);
        Assert.True(sHow >= HuntThrow.Near);
        var sFar = sHow == HuntThrow.Far ? HuntThrows.Far : HuntThrows.Near;
        Assert.Equal(0, MathF.Abs(HuntWay.Off(HuntThrows.Goes(looks, HuntWay.YawOf(sWay)), HuntWay.YawOf(sWay))), 2);
        foreach (var more in new[] { 0f, 2.5f }) Assert.NotNull(shrouded.Floor.Lives(byShroud + sWay * (sFar + more)));

        // Narrow ledge (drop 4 m on both sides): Far cannot fit in any playable slot, downgrades to Near along +20 deg (2.39 m landing, 3.25 m slide).
        var narrow = new FakeHunt(clearing: true, land: new Ledge((x, _) => Math.Abs(x) > 4 ? -20 : 0));
        while (!narrow.Floor!.Known) narrow.Floor.Look();
        var (nHow, nWay) = narrow.Mind.Flies(at, HuntThrow.Far, Vector3.UnitZ, looks);
        Assert.Equal(HuntThrow.Near, nHow);
        Assert.Equal(0, MathF.Abs(HuntWay.Off(HuntThrows.Goes(looks, HuntWay.YawOf(nWay)), HuntWay.YawOf(nWay))), 2);
        foreach (var more in new[] { 0f, 2.5f }) Assert.True(Math.Abs((at + nWay * (HuntThrows.Near + more)).X) <= 4);

        // Very narrow ledge (drop 2 m on both sides): neither Far nor Near fits; Pick plays Down when grounded unblocked, nothing when airborne or blocked, and InWater when swimming.
        var thin = new FakeHunt(clearing: true, land: new Ledge((x, _) => Math.Abs(x) > 2 ? -20 : 0));
        while (!thin.Floor!.Known) thin.Floor.Look();
        Assert.Equal(HuntThrow.Down, thin.Mind.Flies(at, HuntThrow.Far, Vector3.UnitZ, looks).How);
        var onGround = HuntThrows.Pick(HuntThrow.Far, Vector3.UnitZ, looks, blocked: false, swims: false, grounded: true, how => thin.Mind.Flies(at, how, Vector3.UnitZ, looks));
        Assert.Equal((HuntThrow.Down, HuntThrows.Of(HuntThrow.Down, looks, 0)), onGround);
        Assert.Null(HuntThrows.Pick(HuntThrow.Far, Vector3.UnitZ, looks, blocked: false, swims: false, grounded: false, how => thin.Mind.Flies(at, how, Vector3.UnitZ, looks)));
        Assert.Null(HuntThrows.Pick(HuntThrow.Near, Vector3.UnitZ, looks, blocked: true, swims: false, grounded: true, how => thin.Mind.Flies(at, how, Vector3.UnitZ, looks)));
        Assert.Equal((HuntThrow.Far, HuntThrows.InWater), HuntThrows.Pick(HuntThrow.Far, Vector3.UnitZ, looks, blocked: false, swims: true, grounded: false, how => thin.Mind.Flies(at, how, Vector3.UnitZ, looks)));

        // Every combination of facing and throw direction on a ledge lands and slides safely with zero rounding drift and never throws backward.
        foreach (var how in new[] { HuntThrow.Near, HuntThrow.Far })
            for (var yaw = -180; yaw < 180; yaw += 20)
                for (var turn = -180; turn < 180; turn += 15)
                {
                    var (did, to) = hunt.Mind.Flies(at, how, Vector3.Transform(Vector3.UnitZ, HuntWay.Level(turn)), yaw);
                    if (did <= HuntThrow.Down) continue;
                    var playsYaw = HuntThrows.Goes(yaw, HuntWay.YawOf(to));
                    Assert.Equal(0, MathF.Abs(HuntWay.Off(playsYaw, HuntWay.YawOf(to))), 2);
                    Assert.True(MathF.Abs(HuntWay.Off(turn, playsYaw)) <= 70.05f, $"yaw {yaw} turn {turn} -> {playsYaw}");
                    var (metres, high) = did == HuntThrow.Far ? (HuntThrows.Far, HuntThrows.FarUp) : (HuntThrows.Near, HuntThrows.NearUp);
                    var dir = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(playsYaw));
                    foreach (var more in new[] { 0f, 2.5f })
                        Assert.True(hunt.Floor.Lives(at + dir * (metres + more)) is { } g && at.Y + high - g <= HuntThrows.FallsFree, $"how {how} yaw {yaw} turn {turn} -> {playsYaw}");
                }
    }

    /// <summary>In the best armor there is, on "Normal": a quick one a fifth, a heavy one a third to a half, and it takes them off their feet.</summary>
    [Fact]
    public void HerBlowsAreMadeForTheBestArmor()
    {
        List<string> heavy = [];
        foreach (var blow in Enum.GetValues<HuntBlow>().Where(HuntStroke.IsGiven))
        {
            var stroke = HuntStroke.Of(blow);
            // What one hardly sees coming is light. The one she stalks somebody for is made to kill, no shield holds it up, and the stalk is its warning.
            var (quick, rage) = (HuntStroke.IsLight(blow), HuntStroke.IsRage(blow));
            if (!quick && !rage && stroke.Warns + Math.Max(stroke.Sign, stroke.Comes) + stroke.Under < HuntNumbers.LightUnder - 0.1) heavy.Add($"{blow} {stroke.Sign:0.00}/{stroke.Comes:0.00} {stroke.Takes} {stroke.Throws}");
            if (rage) Assert.True(stroke.Takes is >= HuntHarm.Deadly and <= 1 && !stroke.Blocks && stroke.Warns == 0);
            else Assert.InRange(stroke.Takes, quick ? 0.18 : 0.3, quick ? 0.2 : 0.5);
            // Under the net her tail shoves them a step besides.
            Assert.True(quick ? stroke.Throws == (blow == HuntBlow.TailSlap ? HuntThrow.Shoves : HuntThrow.Nudges) : HuntStroke.IsFire(blow) || stroke.Throws >= HuntThrow.Down, blow.ToString());
            Assert.InRange(stroke.Sign, 0.4, 3.5);
        }
        Assert.True(heavy.Count == 0, string.Join('\n', heavy));
    }

    /// <summary>The sixteen copies of the game's own thrown sequence: the one that is played for somebody who looks this way flies that way, as far as the labs measured it: at twice the angle of its vector, and half as far.</summary>
    [Fact]
    public void WhoeverIsThrownFliesTheWayTheBlowGoes()
    {
        Dictionary<Guid, Vector3> pushes = [];
        Dictionary<Guid, double> highest = [];
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "content", "dragon-throws.json")));
        foreach (var one in file.RootElement.GetProperty("sequences").GetProperty("add").EnumerateArray().Where(one => one.GetProperty("fields").TryGetProperty("events[ImpulseEvent#0].uprightImpulse.x", out _)))
        {
            var fields = one.GetProperty("fields");
            float N(string axis) => fields.GetProperty($"events[ImpulseEvent#0].uprightImpulse.{axis}").GetSingle();
            Assert.Equal(0, N("y"));                             // as long as that lasts, the ground doesn't count
            // The kick, gravity, and what presses them down: half of it in metres, slow at first and at the end. The labs measured somewhat less, 1.8 and 2 m.
            double kick = fields.GetProperty("events[ApplyImpulseEvent#0].uprightImpulse.y").GetDouble(), press = fields.GetProperty("events[ImpulseEvent#1].uprightImpulse.y").GetDouble(), lasts = fields.GetProperty("events[ImpulseEvent#1].duration").GetDouble();
            Assert.True(press < 0);
            highest[one.GetProperty("guid").GetGuid()] = Enumerable.Range(0, 60).Select(i => i / 60.0).Max(t => kick * t - 27 * t * t / 2 + press / 2 * Math.Pow(Math.Min(t / lasts, 1), 2) * (3 - 2 * Math.Min(t / lasts, 1)));
            pushes[one.GetProperty("guid").GetGuid()] = new(N("x"), fields.GetProperty("events[ApplyImpulseEvent#0].uprightImpulse.y").GetSingle(), N("z"));
        }
        Assert.Equal(2 * HuntThrows.Ways, pushes.Count);
        foreach (var how in new[] { HuntThrow.Near, HuntThrow.Far })
            for (var looks = -180; looks < 180; looks += 20)
                for (var flies = -180; flies < 180; flies += 15)
                {
                    var push = pushes[HuntThrows.Of(how, looks, flies)];
                    var goes = looks + 2 * MathF.Atan2(push.X, push.Z) * 180 / MathF.PI;
                    Assert.True(Math.Abs(HuntWay.Off(goes, flies)) <= 180f / HuntThrows.Ways + 0.1, $"{how}, looks {looks}, flies {flies}: {goes}");
                    Assert.Equal(how == HuntThrow.Far ? HuntThrows.Far : HuntThrows.Near, new Vector2(push.X, push.Z).Length() / 2, 0.05);
                    // Nobody dies of coming down from there: the game hurts from 8 m on.
                    Assert.InRange(highest[HuntThrows.Of(how, looks, flies)], 1.5, HuntThrows.NearUp);
                }
    }

    /// <summary>The falls: each sequence shows what belongs to its way, and nobody lies there longer than they were helpless when they still flew standing.</summary>
    [Fact]
    public void WhoeverIsThrownFallsAndGetsUpInTime()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "content", "dragon-throws.json")));
        using var cook = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json")));
        var clips = cook.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "clips").SelectMany(s => s.GetProperty("clips").EnumerateObject())
            .Where(c => c.Name.StartsWith("thrown.", StringComparison.Ordinal)).Select(c => c.Value.GetProperty("guid").GetString()).ToHashSet();
        var states = HuntFalls.States.ToDictionary(s => PlayerAnimStates.GuidOf(SaddlePolicy.ModId, s.Name));
        Assert.Equal(clips.Count, states.Count);
        Assert.All(states.Values, s => Assert.Contains(s.Clip, clips));
        var sequences = file.RootElement.GetProperty("sequences");
        var all = sequences.GetProperty("add").EnumerateArray().ToDictionary(one => one.GetProperty("guid").GetGuid());
        string Shows(Guid sequence, int which) => states[all[sequence].GetProperty("fields").GetProperty($"events[SetAnimationEvent#{which}].animationName").GetGuid()].Name;
        double N(Guid sequence, string field) => all[sequence].GetProperty("fields").GetProperty(field).GetDouble();

        for (var way = 0; way < HuntThrows.Ways; way++)
            foreach (var (how, flies, lands) in new[] { (HuntThrow.Near, 0.88, HuntFalls.LandsNear), (HuntThrow.Far, 0.92, HuntFalls.LandsFar) })               // seconds until the ground comes, from the labs
            {
                var plays = HuntThrows.Of(how, 30, 30 + way * 45);
                Assert.Equal((HuntFalls.Flies + way, lands + way), (Shows(plays, 0), Shows(plays, 2)));
                double wait = N(plays, "events[LoopEvent#0].time"), ground = N(plays, "events[SetAnimationEvent#2].time"), dodges = N(plays, "events[EnableAbilityEvent#0].time"), acts = N(plays, "events[EnableAbilityEvent#1].time"),
                    runs = N(plays, "events[EnableAbilityEvent#2].time"), ends = N(plays, "length");
                Assert.Equal((HuntFalls.Lifted, HuntFalls.Pushed, HuntFalls.Pushed), (wait, N(plays, "events[ImpulseEvent#0].time"), N(plays, "events[ApplyImpulseEvent#0].time")));
                Assert.Equal(ground, wait + N(plays, "events[LoopEvent#0].duration"), 6);
                // In the air nothing breaks it off. On the ground a dodge does at once, a blow, a spell or a guard a moment later, and then running.
                Assert.Equal((ground, true, true), (dodges, dodges < acts, acts < runs && runs < ends));
                // On level ground they are up before anything of hers can take them off their feet again, with a little to spare.
                Assert.InRange(flies + ends - ground, 1.5, HuntThrows.Up(how) - 0.02);
                // The half of it for whoever is in the air already never comes: it is the attack it was made of.
                Assert.Equal(["Jumping", "Falling"], sequences.GetProperty(all[plays].GetProperty("name").GetString() + "#1").GetProperty("triggerRequirements.forbiddenActorStates").EnumerateArray().Select(s => s.GetString()!));
            }
        // Knocked over: from behind onto the hands, and else onto the seat.
        Assert.All((int[])[0, 40, -45, 60], turn => Assert.Equal(HuntFalls.DownFront, Shows(HuntThrows.Of(HuntThrow.Down, 100, 100 + turn), 1)));
        Assert.All((int[])[75, 90, 140, 180, -170, -90], turn => Assert.Equal(HuntFalls.DownBack, Shows(HuntThrows.Of(HuntThrow.Down, 100, 100 + turn), 1)));
        Assert.InRange(N(HuntThrows.Falls, "length"), 0.01, 0.1);
        // So does its half for whoever is in water.
        Assert.InRange(sequences.GetProperty(all[HuntThrows.Falls].GetProperty("name").GetString() + "#1").GetProperty("length").GetDouble(), 0.01, 0.1);
        Assert.Equal(2 * HuntThrows.Ways + 3, all.Count);
    }

    /// <summary>Over an edge, or into water, nobody lies on their back for long.</summary>
    [Fact]
    public void WhoeverFindsNoGroundFallsAsTheGameLetsThem()
    {
        // They still stand where the blow meets them; that is no landing.
        Assert.Equal(HuntFlight.Flies, HuntFalls.Goes(0.05, grounded: true, wet: false));
        Assert.Equal(HuntFlight.Flies, HuntFalls.Goes(0.6, grounded: false, wet: false));
        Assert.Equal(HuntFlight.Lands, HuntFalls.Goes(0.95, grounded: true, wet: false));
        Assert.Equal(HuntFlight.Breaks, HuntFalls.Goes(0.7, grounded: false, wet: true));
        Assert.Equal(HuntFlight.Breaks, HuntFalls.Goes(0.7, grounded: true, wet: true));
        Assert.Equal(HuntFlight.Flies, HuntFalls.Goes(HuntFalls.Pushed + 1.19, grounded: false, wet: false));
        Assert.Equal(HuntFlight.Breaks, HuntFalls.Goes(HuntFalls.Pushed + 1.21, grounded: false, wet: false));
        // Down on a brim and over it: a step down is part of the landing, more than that a fall.
        Assert.Equal(HuntFlight.Lands, HuntFalls.Goes(1.5, grounded: true, wet: false, stood: 1.48));
        Assert.Equal(HuntFlight.Lands, HuntFalls.Goes(1.9, grounded: false, wet: false, stood: 1.5));
        Assert.Equal(HuntFlight.Breaks, HuntFalls.Goes(1.96, grounded: false, wet: false, stood: 1.5));
        Assert.Equal(HuntFlight.Breaks, HuntFalls.Goes(1.1, grounded: true, wet: true, stood: 1.08));
    }

    /// <summary>What the game does with a throw of hers, as the labs saw it: from the landing on it passes over for a moment whatever else it is given, without a word.</summary>
    private sealed class Flown(double steps, Func<double, bool> grounded, Func<double, bool>? wet = null)
    {
        private readonly HuntAirborne _flight = new();
        private double _throws = 0, _lands = double.PositiveInfinity;
        private long? _began;
        internal double Clock { get; private set; }
        internal List<double> Taken { get; } = [];
        internal int Asked { get; private set; }
        internal HuntAirborne Flight => _flight;
        internal bool Runs => _began is not null;

        internal void Throw()
        {
            _flight.Again();
            _throws = Clock;
        }

        /// <summary>Until nobody watches any more, or so long.</summary>
        internal double Until(double most)
        {
            while (Clock < most)
            {
                var locked = Clock >= _lands && Clock < _lands + 0.4;
                if (!double.IsNaN(_throws) && !locked)
                {
                    (_began, _lands) = ((long)(Clock * 1e9) + 1, double.PositiveInfinity);
                    Taken.Add(Clock);
                }
                _throws = double.NaN;
                Clock += steps;
                var (stands, swims) = (grounded(Clock), wet?.Invoke(Clock) == true);
                if (_began is { } began && Clock - began / 1e9 > 0.6 && (stands || swims)) _lands = Math.Min(_lands, Clock);
                if (_lands + 1.5 < Clock) _began = null;
                switch (_flight.Step(steps, _began, stands, swims))
                {
                    case HuntFlight.Breaks:
                        Asked++;
                        if (Clock < _lands || Clock >= _lands + 0.4) _began = null;
                        break;
                    case HuntFlight.Over: return Clock;
                }
            }
            return Clock;
        }
    }

    /// <summary>Down in water that is too shallow at first and then deep enough to float in: the game passes over what shall end it, and they lay in the water until they would have stood up.</summary>
    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(0.04)]
    public void WhoeverLandsInShallowWaterDoesntLieInIt(double steps)
    {
        Flown one = new(steps, t => t is < 0.1 or > 0.7 and < 0.9, t => t >= 0.9);
        Assert.InRange(one.Until(5), 1.1, 1.1 + 4 * steps);
        Assert.True(one.Asked > 1);
        Assert.False(one.Runs);
        Assert.True(one.Flight.Breaks is { Wet: true, Stood: true, Since: > 0.85 and < 0.97 });
    }

    /// <summary>Thrown once more: the new flight counts from its own blow, and where the game passes over it the first one is watched to its end.</summary>
    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(0.04)]
    public void WhoeverIsThrownTwiceIsWatchedToTheEnd(double steps)
    {
        // In the air, out over an edge: 1.2 s from the second push on.
        Flown again = new(steps, t => t < 0.1);
        again.Until(0.6);
        again.Throw();
        Assert.InRange(again.Until(9), 1.9, 1.9 + 4 * steps);
        Assert.Equal(2, again.Taken.Count);
        Assert.True(again.Flight.Breaks is { Wet: false, Stood: false });

        // On a brim, just landed, and then off it: the second one never came, so nothing begins anew.
        Flown brim = new(steps, t => t is < 0.1 or > 0.7 and < 1);
        brim.Until(0.9);
        brim.Throw();
        Assert.InRange(brim.Until(9), 1 + HuntFalls.Slips - steps, 1 + HuntFalls.Slips + 3 * steps);
        Assert.Single(brim.Taken);
        Assert.True(brim.Flight.Breaks is { Wet: false, Stood: true });

        // Getting up, and thrown again: that is a whole throw.
        Flown late = new(steps, t => t is < 0.1 or > 0.7 and < 1.4 or > 2.1);
        late.Until(1.3);
        late.Throw();
        Assert.InRange(late.Until(9), 3.6, 3.6 + 4 * steps);
        Assert.Equal((2, 0), (late.Taken.Count, late.Asked));
        Assert.Null(late.Flight.Breaks);
    }

    /// <summary>A throw the game doesn't take, for somebody who hangs on a wall, say, is watched by nobody for long; and one that has come to its end is over at once.</summary>
    [Fact]
    public void AThrowThatNeverBeginsIsOver()
    {
        HuntAirborne never = new();
        Assert.All(Enumerable.Range(0, 5), _ => Assert.Equal(HuntFlight.Flies, never.Step(0.04, null, grounded: false, wet: false)));
        Assert.Contains(HuntFlight.Over, Enumerable.Range(0, 10).Select(_ => never.Step(0.04, null, grounded: false, wet: false)));
        Assert.Null(never.Breaks);

        Flown level = new(0.04, t => t is < 0.1 or > 0.9);
        Assert.InRange(level.Until(9), 2.3, 2.6);
        Assert.Equal(0, level.Asked);

        // All of hers through the air are known by what the game calls them, and nothing else is.
        Assert.All(new[] { HuntThrow.Near, HuntThrow.Far }, how => Assert.All(Enumerable.Range(0, HuntThrows.Ways), way => Assert.True(HuntThrows.IsFlight(Abilities.IdOf(HuntThrows.Of(how, 0, way * 45))))));
        Assert.All(new[] { HuntThrows.Falls, HuntThrows.Of(HuntThrow.Down, 0, 0), HuntThrows.Of(HuntThrow.Down, 0, 180) }, other => Assert.False(HuntThrows.IsFlight(Abilities.IdOf(other))));
        Assert.False(HuntThrows.IsFlight(0));
    }
}
