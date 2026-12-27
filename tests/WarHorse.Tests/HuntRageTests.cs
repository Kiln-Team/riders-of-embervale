// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The last part of the fight: one roar, no rest, and the bite she stalks somebody for.</summary>
public sealed class HuntRageTests
{
    private static readonly EntityId s_dee = new(14);
    private static string M(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>She is loose, has half of her health left, has been up for it and has roared.</summary>
    private static FakeHunt Raging(ulong seed, double step = 1 / 30.0, params (EntityId Who, float Right, float Ahead)[] stand) => Raging(seed, step, false, stand);

    /// <param name="anywhere">While she is up there they stand somewhere else with every seed, and so does she when she is down again: with all of them in one place she comes down in one place too, and all seeds are one.</param>
    private static FakeHunt Raging(ulong seed, double step, bool anywhere, (EntityId Who, float Right, float Ahead)[] stand)
    {
        var hunt = HuntLooseTests.Loose(step, seed, null, true, stand);
        var (round, off) = (seed * 2.4f, 3 + 11 * MathF.Sqrt(seed * 0.618f % 1));
        if (anywhere) foreach (var (who, _, _) in stand) hunt.Put(who, hunt.At(off * MathF.Cos(round), off * MathF.Sin(round)));
        HuntRotationTests.IsAt(hunt, 0.38);
        if (anywhere) foreach (var (who, right, ahead) in stand) hunt.Put(who, hunt.Beside(right, ahead) with { Y = 0 });
        hunt.Dry = true;
        return hunt.Until(h => h.Mind.Rages, 20);
    }

    /// <summary>Which people there are: each goes back to a place of theirs at her, thrown or not, and sees where she has turned to a good third of a second later.</summary>
    private sealed class Fighters(FakeHunt hunt, (EntityId Who, float Right, float Ahead)[] stand, double step, ulong seed)
    {
        private readonly Queue<Vector3[]> _seen = [];
        private readonly Dictionary<EntityId, double> _lies = [];
        private WildDice _dice = new(seed * 77);
        internal Dictionary<EntityId, double> There { get; } = stand.ToDictionary(s => s.Who, _ => 0.0);
        /// <summary>Seconds each of them stood at their place until a blow landed on them.</summary>
        internal List<(EntityId Who, double For)> Waited { get; } = [];
        /// <summary>The last of them is in the air, so high.</summary>
        internal float Flies { get; init; }
        internal bool Lies(EntityId who) => _lies.GetValueOrDefault(who) > hunt.Clock;

        internal void Step()
        {
            _seen.Enqueue([.. stand.Select(s => hunt.Beside(s.Right, s.Ahead))]);
            var spots = _seen.Count > 0.4 / step ? _seen.Dequeue() : _seen.Peek();
            for (var i = 0; i < stand.Length; i++)
            {
                var who = stand[i].Who;
                if (Lies(who)) continue;
                var way = (spots[i] - hunt.Hunters[who].At) with { Y = 0 };
                // An archer goes only if she has come too near or is too far away.
                if (stand[i].Ahead > 12 && (hunt.Hunters[who].At - hunt.Mind.Way!.Feet).Length() is > 9 and < 24) way = default;
                if (way.Length() > 1) hunt.Put(who, (hunt.Hunters[who].At + way * (float)Math.Min(FightPace.Runs * step / way.Length(), 1)) with { Y = 0 });
                if (hunt.Mind.Stage != HuntStage.Loose || way.Length() > 2.5f || hunt.Mind.Way!.Part == HuntPart.Leaps) continue;
                There[who] += step;
                if (_dice.Between(0, 0.6) < step) hunt.Hit(who, 0.00002);
            }
            if (Flies > 0) hunt.Hunters[stand[^1].Who] = hunt.Hunters[stand[^1].Who] with { At = hunt.Hunters[stand[^1].Who].At with { Y = Flies }, Flies = true };
            var from = hunt.Harmed.Count;
            hunt.Step();
            foreach (var (_, harm) in hunt.Harmed.Skip(from).Where(h => !h.Harm.Lingers && There.ContainsKey(h.Harm.Who)).ToArray())
            {
                if (hunt.Mind.Rages) Waited.Add((harm.Who, There[harm.Who]));
                (There[harm.Who], _lies[harm.Who]) = (0, hunt.Clock + HuntThrows.Up(harm.Throws));
                var flies = harm.Throws switch { HuntThrow.Far => HuntThrows.Far, HuntThrow.Near => HuntThrows.Near, _ => 0 };
                if (flies > 0) hunt.Put(harm.Who, hunt.Hunters[harm.Who].At + harm.Way * flies);
            }
        }
    }

    private static readonly (EntityId Who, float Right, float Ahead)[] s_four = [(FakeHunt.Ada, 0.5f, 6), (FakeHunt.Bo, -4.5f, 0.5f), (FakeHunt.Cy, 1, -5), (s_dee, 9, 17)];
    private static Vector3 Off(FakeHunt hunt, EntityId who) => Vector3.Transform(hunt.Hunters[who].At - hunt.Mind.Way!.Feet, Quaternion.Conjugate(HuntWay.Level(hunt.Mind.Way.Yaw)));
    private static (EntityId Who, float Right, float Ahead)[] Turned((EntityId Who, float Right, float Ahead)[] stand, ulong seed) => seed % 2 == 0 ? [.. stand.Select(s => (s.Who, -s.Right, s.Ahead))] : stand;

    /// <summary>One roar with a step in it, once she stands again after her second flight; from there on she glows, and only then her light blows come sooner.</summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.12)]
    public void HerRageBeginsWithOneRoar(double step)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var hunt = HuntLooseTests.Loose(step, seed, null, true, Turned(s_four, seed));
            HuntRotationTests.IsAt(hunt, 0.7);
            hunt.For(10);
            hunt.Health = 0.38;
            hunt.Until(HuntStage.Up, 20).Until(HuntStage.Loose, 120);
            var (landed, played, moments) = (hunt.Clock, hunt.Played.Count, hunt.Moments.Count);
            Assert.False(hunt.Mind.Rages);
            Assert.Empty(hunt.Said(DragonDoes.Enrages));
            hunt.Until(h => h.Mind.Rages, 8);
            Assert.True(hunt.Clock - landed < 6, $"seed {seed}: {M(hunt.Clock - landed)} s after she came down");
            var began = hunt.Clock;
            var feet = hunt.Mind.Way!.Feet;
            hunt.For(HuntClips.RoarHardEnds - 0.1 - step);
            Assert.Equal((HuntClips.RoarsHard, HuntBlow.None), (hunt.Played[^1].Clip, hunt.Mind.Blow));
            Assert.InRange((hunt.Mind.Way.Feet - feet).Length(), 0.9f, 1.3f);
            Assert.Single(hunt.Moments.Skip(moments), m => m == DragonMoment.Roars);
            Assert.Equal((began, 1f), Assert.Single(hunt.Signs.Where(s => s.Sign.What == DragonDoes.Enrages).Select(s => (s.At, s.Sign.Hard))));
            for (var end = hunt.Clock + 60; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose;) hunt.Step();
            Assert.Single(hunt.Played, p => p.Clip == HuntClips.RoarsHard);
            var quick = new[] { HuntBlow.Bite, HuntBlow.BiteLeft, HuntBlow.BiteRight, HuntBlow.ClawLeft, HuntBlow.ClawRight, HuntBlow.Snaps };
            Assert.All(hunt.Played, p => Assert.True(!quick.Any(b => p.Clip == HuntClips.Of(b, p.At < began)), $"{p.Clip.Shown} at {M(p.At - began)}"));
        }
    }

    /// <summary>Her jaws and claws come a fifth sooner after their signs, and she crouches a fifth shorter before a leap; whatever else is deadly or wide keeps all of its own.</summary>
    [Fact]
    public void HerLightBlowsAndHerLeapComeSooner()
    {
        foreach (var blow in Enum.GetValues<HuntBlow>().Where(HuntStroke.IsGiven))
        {
            var (before, raging) = (HuntStroke.Of(blow), HuntStroke.Of(blow, true));
            if (blow is HuntBlow.Bite or HuntBlow.BiteLeft or HuntBlow.BiteRight or HuntBlow.ClawLeft or HuntBlow.ClawRight or HuntBlow.Snaps)
            {
                Assert.Equal(0.8, raging.Sign / before.Sign, 0.01);
                Assert.True(raging.Sign >= 0.4 && raging.Comes == raging.Sign && raging.Lasts < before.Lasts, $"{blow}: {raging}");
                Assert.Equal((before.Takes, before.Throws, before.Turns, before.Rests, before.Blocks), (raging.Takes, raging.Throws, raging.Turns, raging.Rests, raging.Blocks));
            }
            else if (blow == HuntBlow.Leap)
            {
                // Before she is off, and nothing else: how long one sees where she comes down is as it was.
                Assert.Equal(before.Sign - raging.Sign, before.Comes - raging.Comes, 0.001);
                Assert.Equal((before.Takes, before.Throws, before.Turns, before.Rests, before.Blocks), (raging.Takes, raging.Throws, raging.Turns, raging.Rests, raging.Blocks));
                Assert.Equal((before.Falls, before.After), (raging.Falls, raging.After));
            }
            else Assert.Same(before, raging);
        }
    }

    private sealed class Watched
    {
        internal double All, Stood, Longest, Rested;
        internal string Where = "";
        internal List<(EntityId Who, double For)> Waited = [];
        internal double Often(Func<EntityId, bool>? who = null) => Waited.Where(w => who?.Invoke(w.Who) ?? true).ToList() is var of ? of[of.Count * 9 / 10].For : 0;
        internal readonly Dictionary<HuntBlow, int> Blows = [];
        internal readonly List<(EntityId Who, bool Fair)> Preys = [];
        internal readonly List<string> Twice = [];
        internal int Bites, Bitten;
    }

    /// <summary>Her rage for so long, with these round her.</summary>
    /// <param name="flies">The last of them is in the air, so high.</param>
    private static Watched Watch((EntityId Who, float Right, float Ahead)[] stand, double step = 1 / 30.0, ulong seeds = 6, double seconds = 90, float flies = 0)
    {
        Watched all = new();
        for (ulong seed = 1; seed <= seeds; seed++)
        {
            var hunt = Raging(seed, step, Turned(stand, seed));
            Fighters people = new(hunt, Turned(stand, seed), step, seed) { Flies = flies };
            var (last, prey, still, free, seen, begun) = (HuntBlow.None, EntityId.None, 0.0, hunt.Clock, hunt.Harmed.Count, 0);
            HashSet<EntityId> struck = [];
            var hidden = false;
            for (var end = hunt.Clock + seconds; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose; all.All += step)
            {
                var fair = stand.ToDictionary(s => s.Who, s => !people.Lies(s.Who));
                people.Step();
                var mind = hunt.Mind;
                if (mind.Prey != prey && !mind.Prey.IsNone) all.Preys.Add((mind.Prey, fair[mind.Prey]));
                prey = mind.Prey;
                // A blow that follows itself has another number of beginnings: her own clock of it says so.
                if (mind.Blow != last && mind.Blow != HuntBlow.None)
                {
                    all.Blows[mind.Blow] = all.Blows.GetValueOrDefault(mind.Blow) + 1;
                    if (HuntStroke.IsRage(mind.Blow)) all.Bites++;
                    struck.Clear();
                    begun++;
                }
                last = mind.Blow;
                for (; seen < hunt.Harmed.Count; seen++)
                {
                    var hit = hunt.Harmed[seen].Harm;
                    if (HuntStroke.IsRage(hit.Blow)) all.Bitten++;
                    if (hit.Lingers || hit.Blow != mind.Blow || HuntStroke.IsSlam(hit.Blow) || hit.Blow is HuntBlow.Leap or HuntBlow.Line or HuntBlow.Belly or HuntBlow.Rains) continue;
                    if (!struck.Add(hit.Who)) all.Twice.Add($"seed {seed}: {hit.Blow} on {hit.Who}");
                }
                // Neither a blow nor a step nor a turn: she stands there.
                hidden = mind.Blow == HuntBlow.None && mind.Moving == HuntMove.None && mind.Prey.IsNone && Math.Abs(mind.Way!.Turning) <= 5 && !mind.IsReeling;
                still = hidden ? still + step : 0;
                if (hidden) all.Stood += step;
                if (still > all.Longest) (all.Longest, all.Where) = (still, $"seed {seed} {M(end - hunt.Clock)} s before the end, after {string.Join(' ', hunt.Played.TakeLast(4).Select(p => p.Clip.Shown))}, {string.Join(' ', stand.Select(s => { var off = Off(hunt, s.Who); return $"({M(off.X)} {M(off.Z)}{(people.Lies(s.Who) ? " lies" : "")})"; }))}");
            }
            all.Waited.AddRange(people.Waited);
        }
        all.Waited = [.. all.Waited.OrderBy(w => w.For)];
        return all;
    }

    private static string Told(Watched w) => $"{M(w.All / 60)} minutes, {M(w.Blows.Values.Sum() / w.All * 60)} blows a minute, stands {w.Stood / w.All:P0}, at most {M(w.Longest)} s ({w.Where}); hit after {M(w.Waited[w.Waited.Count / 2].For)} s, nine of ten {M(w.Often())}, longest {M(w.Waited[^1].For)} ({w.Waited.Count} hits; {string.Join(", ", w.Waited.GroupBy(h => h.Who).Select(h => $"{h.Key} {h.Count()}: {M(h.ElementAt(h.Count() * 9 / 10).For)}"))}); "
        + $"{w.Preys.Count} stalks, {w.Bites} bites, {w.Bitten} land; {string.Join(' ', w.Blows.OrderByDescending(b => b.Value).Select(b => $"{b.Key} {b.Value}"))}";

    /// <summary>Four at her: she never stands there and waits, hardly anybody is spared for long, no blow of hers gets anybody twice, she bites twice a minute and more, and whom she stalks is on their feet and never the same one twice in a row.</summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.1)]
    public void SheGivesNobodyAnyRest(double step)
    {
        var all = Watch(s_four, step, 60);
        var told = Told(all);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        // In an hour and a half: half a second, and once a little more.
        Assert.True(all.Longest <= 0.75 + step, told);
        // Meant were 8 s for nine of ten, and 11 for an archer 19 m away. While she stalks one of them the others have some peace: that leap, the stalk and the bite take her nearly nine.
        Assert.True(all.Often(who => who != s_dee) < 10 && all.Often(who => who == s_dee) < 13.5, $"at her {M(all.Often(who => who != s_dee))}; {told}");
        Assert.True(all.Twice.Count == 0, string.Join('\n', all.Twice.Append(told)));
        TestContext.Current.TestOutputHelper?.WriteLine($"at her {M(all.Often(who => who != s_dee))}");
        // It was one a minute: her leaps, without which hardly anybody at her is where her jaws get them, all went into leaving her spot, and whatever she gives before she has had her rest came before the stalk.
        Assert.True(all.Bites >= all.All / 30, told);
        // And she doesn't bite at nothing: most of it lands.
        Assert.True(all.Bitten * 4 >= all.Bites * 3, told);
        Assert.True(all.Preys.All(p => p.Fair), told);
    }

    /// <summary>Four who don't react to her at all, in whole fights: three walk up to the nearest of her and stand there hitting it, one shoots from where they are. She stalks somebody and bites every half a minute at least, and more than half of her bites get somebody.</summary>
    [Fact]
    public void WhoeverOnlyStandsThereAndHitsHerIsBitten()
    {
        var (rage, bites, got, _) = Bitten((i, seed) => new(new((uint)(11 + i)), $"{i}", (who, hunt) =>
        {
            var (at, way) = (hunt.Hunters[who.Who].At, hunt.Mind.Way!);
            var off = Vector3.Transform(at - way.Feet, Quaternion.Conjugate(HuntWay.Level(way.Yaw))) with { Y = 0 };
            if (i == 3) return off.Length() is > 6 and < 28 ? at : way.Feet + Vector3.Normalize(at - way.Feet + new Vector3(0.01f, 0, 0)) * 19;
            // From her hips to her throat, and as far to each side as one reaches.
            var on = new Vector3(0, 0, Math.Clamp(off.Z, -5, 5));
            return (off - on).Length() <= 4.2f ? at : hunt.Beside(on.X + Vector3.Normalize(off - on).X * 3, on.Z + Vector3.Normalize(off - on).Z * 3);
        }, 5 + (seed * 7 + i * 3) % 10 * 0.15f), 36);
        var told = $"{M(rage / 60)} minutes, {bites} bites, {got} got somebody";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        // Until the first one in a fight it is longer than from one to the next, and since her last part begins at two fifths of her health it holds two of them, no more.
        // In seventy-two fights it was three of five that got somebody.
        Assert.True(rage > 900 && bites >= rage / 40 && got > bites * 0.45, told);
    }

    /// <summary>And nobody has to stand before her jaws for it: at her neck, her wing and her tail, each always back at their place, she still goes after them. It was one bite in four minutes: whoever she leapt for was back at her side before she was down.</summary>
    [Theory]
    [InlineData(4, 5, -5, 0.5f, 1.5f, -8)]
    [InlineData(0.5f, -4.5f, -1.8f, -1.6f, 4, 5)]
    public void NobodyHasToStandBeforeHerJaws(float right, float ahead, float right2, float ahead2, float right3, float ahead3)
    {
        (float Right, float Ahead)[] at = [(right, ahead), (right2, ahead2), (right3, ahead3), (14, 20)];
        var (rage, _, _, gaps) = Bitten((i, seed) => new(new((uint)(11 + i)), $"{i}", (_, hunt) => hunt.Beside(at[i].Right + (seed * 3 + i) % 5 * 0.2f - 0.4f, at[i].Ahead + (seed + i * 2) % 5 * 0.2f - 0.4f), 5.5f + (seed + i) % 5 * 0.2f));
        gaps.Sort();
        var told = $"{M(rage / 60)} minutes, seconds without a bite: {string.Join(' ', gaps.Select(M))}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        // About every minute, though most of these go at nothing: whoever keeps there gets claws, wings and tail the more often. And never does she leap for them again and again without one.
        // One leap for nobody makes it a quarter of a minute more: in sixty fights the longest was 82 s, and nine of ten were 58 at most.
        Assert.True(rage > 300 && gaps.Count >= 10 && gaps.Average() <= 60 && gaps[^1] <= 90, told);
    }

    /// <returns>Seconds of her rage in some whole fights, her bites in it, how many of them got anybody, and the seconds from her roar or a bite to the next one.</returns>
    private static (double Rage, int Bites, int Got, List<double> Gaps) Bitten(Func<int, int, HuntPlayer> who, int seeds = 12)
    {
        var all = new (double Rage, int Bites, int Got)[seeds];
        var gaps = new List<double>[seeds];
        Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = 3 }, seed =>
        {
            gaps[seed] = [];
            var (last, seen, got, from) = (HuntBlow.None, 0, -9.0, -1.0);
            HuntReviewTests.Fights((ulong)(seed + 1), 380, 1 / 30.0, new FakeEarth(), () => [.. Enumerable.Range(0, 4).Select(i => who(i, seed))], each: hunt =>
            {
                if (hunt.Mind.Rages && hunt.Mind.Stage == HuntStage.Loose) all[seed].Rage += 1 / 30.0;
                if (hunt.Mind.Rages && from < 0) from = hunt.Clock;
                if (hunt.Mind.Blow != last && HuntStroke.IsRage(hunt.Mind.Blow))
                {
                    all[seed].Bites++;
                    gaps[seed].Add(hunt.Clock - from);
                    from = hunt.Clock;
                }
                last = hunt.Mind.Blow;
                for (; seen < hunt.Harmed.Count; seen++)
                {
                    if (!HuntStroke.IsRage(hunt.Harmed[seen].Harm.Blow)) continue;
                    // One bite may get several of them.
                    if (hunt.Clock > got + 3) all[seed].Got++;
                    got = hunt.Clock;
                }
            });
        });
        return (all.Sum(a => a.Rage), all.Sum(a => a.Bites), all.Sum(a => a.Got), [.. gaps.SelectMany(g => g)]);
    }

    /// <summary>Alone with her the same holds.</summary>
    [Theory]
    [InlineData(0.5f, 6)]
    [InlineData(-4.5f, 0.5f)]
    [InlineData(1, -5)]
    [InlineData(4, 5)]
    [InlineData(9, 17)]
    public void NorAnybodyWhoIsAloneWithHer(float right, float ahead)
    {
        var all = Watch([(FakeHunt.Ada, right, ahead)], seeds: 4);
        var told = Told(all);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(all.Longest <= 0.5 + 1 / 30.0, told);
        Assert.True(all.Often() < 8, told);
        Assert.True(all.Twice.Count == 0, string.Join('\n', all.Twice.Append(told)));
        // Whoever clings to her flank or her tail is back there before she is down again: they get those of her blows that get there, and more often than anybody else.
        // And whoever keeps beside her neck she can't bite so: that would only be a bite at nothing.
        if (ahead >= 5 && right < 2 || ahead > 9) Assert.True(all.Bites >= 2, told);
        else Assert.True(all.Often() < 6 && all.Bites <= 2, told);
    }

    /// <summary>Whoever stands before her alone is bitten every 40 s, a step to the side as well: her jaws get them there. She looked at them only once as she came down from her leap, and if they were still on their way back just then she had to leap anew; and a step to the side counted as out of her reach. That made it 56 and 77 s.</summary>
    [Theory]
    [InlineData(0.5f)]
    [InlineData(1.2f)]
    public void WhoeverStandsBeforeHerAloneIsBittenAgainAndAgain(float right)
    {
        var all = Watch([(FakeHunt.Ada, right, 6)], 0.05, 12, 150);
        var told = Told(all);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(all.Bites >= all.All / 46 && all.Bitten * 10 >= all.Bites * 9, told);
    }

    /// <summary>Two at her, and the second keeps where no stalk gets them: at her hips, her thigh, her neck, beside her head, or in the air. There was one bite, and then no more for all of her rage.</summary>
    [Theory]
    [InlineData(0.5f, -4.5f, 0)]
    [InlineData(3.5f, -2.5f, 0)]
    [InlineData(3, 5, 0)]
    [InlineData(-6, 8, 0)]
    [InlineData(9, 12, 14)]
    public void WhereTheOtherOneCannotBeStalkedItIsTheSameOneAgain(float right, float ahead, float high)
    {
        var all = Watch([(FakeHunt.Ada, 0.5f, 7), (FakeHunt.Bo, right, ahead)], seeds: 4, seconds: 110, flies: high);
        var told = Told(all);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        // It was one in each of the four fights.
        Assert.True(all.Bites >= 6, told);
    }

    /// <summary>
    /// In three whole fights on real servers not one bite of her rage hit anybody, while nearly all of them did here: there one was always beside her neck, one at her wing and one behind her, and went back
    /// there wherever she leapt and turned. She stalked whoever was coming back to her, and by the time her jaws shut they stood beside her again. Nobody here did that. She knows such people by now, and
    /// stalks those whom she can get.
    /// </summary>
    [Fact]
    public void SheStalksThoseWhomSheCanGetAndNotWhoeverIsBackBesideHerByThen()
    {
        var all = Watch([(FakeHunt.Ada, 4, 5), (FakeHunt.Bo, -5, 0.5f), (FakeHunt.Cy, 1.5f, -8), (s_dee, 0.5f, 6)], 0.05, 12);
        var told = $"{string.Join(' ', all.Preys.GroupBy(p => p.Who).Select(g => $"{g.Key} x{g.Count()}"))}; {Told(all)}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(all.Bites >= 12 && all.Bitten * 4 >= all.Bites * 3, told);
        // At the five metres a second they really run they are away from her longer each time, and now and then she can get one of them: 9 of 35.
        Assert.True(all.Preys.Count(p => p.Who != s_dee) * 3 <= all.Preys.Count, told);
        Assert.True(all.Often() < 11, told);
    }

    /// <summary>Is there nobody else she stalks one of them all the same, now and then: it is a moment to breathe for everybody. The rest of what she has doesn't wait for that, and gets them.</summary>
    [Fact]
    public void WhereEverybodyKeepsBesideHerItIsOnceAMinute()
    {
        // Long ones: in a minute and a half the second bite comes just before the end or just after it, and that alone made it 57 s or 65.
        var all = Watch([(FakeHunt.Ada, 4, 5), (FakeHunt.Bo, -5, 0.5f)], 0.05, 8, 400);
        var told = Told(all);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(all.Bites <= all.All / 40 && all.Bites >= all.All / 65 && all.Often() < 8 && all.Longest <= 0.55, told);
    }

    public enum Leaves { StandsOff, RunsRound }

    /// <summary>
    /// Whoever kept a place beside her for a while and then stands farther off or runs about is somebody she can get. In the lab she went on taking them for one of those beside her, for as long as they
    /// didn't stand still near her at another place, and stalked nobody for most of a minute.
    /// </summary>
    [Theory]
    [InlineData(Leaves.StandsOff)]
    [InlineData(Leaves.RunsRound)]
    public void WhoeverLeavesTheirPlaceBesideHerIsStalkedAgain(Leaves leaves)
    {
        const double step = 0.05;
        List<double> after = [];
        // The middle of twelve would be anything from 17 to 35 s.
        for (ulong seed = 1; seed <= 48; seed++)
        {
            (EntityId Who, float Right, float Ahead)[] both = [(FakeHunt.Ada, 4, 5), (FakeHunt.Bo, -5, 0.5f)];
            var hunt = Raging(seed, step, true, both);
            Fighters people = new(hunt, both, step, seed), bo = new(hunt, both[1..], step, seed);
            for (var end = hunt.Clock + 30; hunt.Clock < end;) people.Step();
            // Not in the midst of a stalk of her: that was before.
            while (!hunt.Mind.Prey.IsNone) people.Step();
            var (left, turns) = (hunt.Clock, seed % 2 == 0 ? 1 : -1);
            while (hunt.Mind.Prey != FakeHunt.Ada && hunt.Clock < left + 60 && hunt.Mind.Stage == HuntStage.Loose)
            {
                var at = hunt.Hunters[FakeHunt.Ada].At with { Y = 0 };
                var off = (at - hunt.Mind.Way!.Feet) with { Y = 0 };
                var outwards = at.Length() < 0.1f ? Vector3.UnitX : at / at.Length();
                var way = leaves == Leaves.RunsRound ? Vector3.Normalize(new Vector3(outwards.Z, 0, -outwards.X) * turns + outwards * Math.Clamp((14 - at.Length()) * 0.3f, -1, 1))
                    // Off from her, but not out of the clearing.
                    : off.Length() is > 0.1f and < 12 ? Vector3.Normalize(off / off.Length() - outwards * Math.Clamp(at.Length() - 14, 0, 2)) : Vector3.Zero;
                hunt.Put(FakeHunt.Ada, at + way * (float)(FightPace.Runs * step));
                hunt.Hit(FakeHunt.Ada, 0.00001);
                bo.Step();
            }
            after.Add(hunt.Clock - left);
        }
        after.Sort();
        var told = $"{leaves}: stalked after {string.Join(' ', after.Select(M))} s";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        // Only Bo is left beside her, so every second stalk is theirs: that is every 28 s, as if they had never been beside her. Taken for one of those it was 45 and 50.
        Assert.True(after[after.Count / 2] <= 32, told);
    }

    /// <summary>Until she has begun a stalk of Ada.</summary>
    private static FakeHunt Stalked(ulong seed, double step)
    {
        (EntityId Who, float Right, float Ahead)[] stand = [(FakeHunt.Ada, 0.5f, 6), (FakeHunt.Bo, -9, 14)];
        var hunt = Raging(seed, step, true, stand);
        for (var end = hunt.Clock + 120; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose;)
        {
            // Bo looks on from far away, and Ada is who hurts her. While she leaps away from Ada, Ada stays.
            if (hunt.Mind.Blow != HuntBlow.Leap)
                foreach (var (who, right, ahead) in stand) hunt.Put(who, hunt.Beside(right, ahead) with { Y = 0 });
            hunt.Hit(FakeHunt.Ada, 0.00001);
            hunt.Step();
            if (hunt.Mind.Prey == FakeHunt.Ada) return hunt;
        }
        throw new InvalidOperationException($"seed {seed}: she never stalked Ada");
    }

    /// <summary>Nor is under her neck a place to stand as she bites: it runs them over, and throws them.</summary>
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1.2f, 5)]
    [InlineData(-1.2f, 7)]
    public void WhoeverStandsUnderHerNeckAsSheBitesIsRunOver(float right, float ahead)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var hunt = Stalked(seed, 1 / 30.0);
            hunt.Until(h => HuntStroke.IsRage(h.Mind.Blow), 9);
            var harmed = hunt.Harmed.Count;
            hunt.Put(FakeHunt.Ada, hunt.Beside(right, ahead) with { Y = 0 });
            hunt.Until(h => !HuntStroke.IsRage(h.Mind.Blow), 9);
            var hit = Assert.Single(hunt.Harmed.Skip(harmed), h => HuntStroke.IsRage(h.Harm.Blow));
            Assert.True(hit.Harm.Share >= 0.4 && hit.Harm.Throws >= HuntThrow.Down, $"{hit}");
        }
    }

    public enum Does { Stands, StepsAside, DodgesAtTheLast, Walks }

    /// <summary>What she stalks somebody for: whoever stands there gets all of it, once; whoever leaps aside at the last moment, when she no longer turns, gets away. All the while the ground glows at their feet, and it is they who are told.</summary>
    [Theory]
    [InlineData(Does.Stands, 0.02)]
    [InlineData(Does.Stands, 0.05)]
    [InlineData(Does.Stands, 0.15)]
    [InlineData(Does.DodgesAtTheLast, 0.02)]
    [InlineData(Does.DodgesAtTheLast, 0.05)]
    [InlineData(Does.DodgesAtTheLast, 0.15)]
    [InlineData(Does.StepsAside, 0.05)]
    [InlineData(Does.Walks, 0.05)]
    public void SheStalksOneOfThemAndBites(Does does, double step)
    {
        List<string> told = [];
        var bitten = 0;
        // Three of four who walk: sixteen of them would say nothing about it.
        var all = does == Does.Walks ? 96 : 16;
        for (ulong seed = 1; seed <= (ulong)all; seed++)
        {
            var hunt = Stalked(seed, step);
            var (began, signs, harmed) = (hunt.Clock, hunt.Signs.Count(s => s.Sign.What == DragonDoes.RageBite), hunt.Harmed.Count);
            Assert.Contains((HuntNews.Hunts, FakeHunt.Ada), hunt.News);
            List<(double At, float Yaw, Vector3 Off)> looks = [];
            var aside = Vector3.Transform(seed % 2 == 0 ? Vector3.UnitX : -Vector3.UnitX, HuntWay.Level(hunt.Mind.Way!.Yaw));
            var (bites, least) = (0.0, 9f);
            while (hunt.Clock < began + 9 && !(bites > 0 && !HuntStroke.IsRage(hunt.Mind.Blow)))
            {
                var speed = does switch
                {
                    // Two metres to a side as she sinks, and there they stand.
                    Does.StepsAside => hunt.Clock - began is > 0.8 and < 1.2 ? 5 : 0,
                    // Slowly and always to the same side: that far she can turn after them.
                    Does.Walks => 0.9,
                    // Her head is back, and in half a second it comes.
                    Does.DodgesAtTheLast => bites > 0 && hunt.Clock - bites >= 0.3 ? FightPace.Runs : 0,
                    _ => 0,
                };
                hunt.Put(FakeHunt.Ada, hunt.Hunters[FakeHunt.Ada].At + aside * (float)(speed * step));
                hunt.Step();
                if (bites == 0 && HuntStroke.IsRage(hunt.Mind.Blow)) bites = hunt.Clock;
                looks.Add((hunt.Clock, hunt.Mind.Way.Yaw, Off(hunt, FakeHunt.Ada)));
                Assert.True(bites > 0 && !HuntStroke.IsRage(hunt.Mind.Blow) || hunt.Played[^1].Clip.Shown is "stalk_in" or "stalk" or "rage_bite_left" or "rage_bite_right", $"seed {seed}, {M(hunt.Clock - began)} s, bite after {M(bites - began)}: {string.Join(' ', hunt.Played.TakeLast(4).Select(p => $"{p.Clip.Shown} {M(p.At - began)}"))}, {hunt.Mind.Blow}");
            }
            Assert.True(bites > 0, $"seed {seed}: no bite");
            var comes = hunt.Signs.Last(s => s.Sign is { What: DragonDoes.RageBite, Phase: DragonPhase.Now });
            var there = looks.Last(l => l.At <= comes.At + 0.001).Off;
            told.Add($"seed {seed}: {M(comes.At - began)} s, {M(there.X)} {M(there.Z)}, {string.Join(' ', hunt.Harmed.Skip(harmed).Where(h => h.Harm.Blow is not (HuntBlow.Rocks or HuntBlow.Rains or HuntBlow.Spit)).Select(h => $"{h.Harm.Blow} {M(h.Harm.Share)}"))}");
            Assert.InRange(comes.At - began, 3.3, 6.1);
            // The clip that shows it began so long before.
            Assert.InRange(comes.At - hunt.Played.Last(p => p.Clip.Name.StartsWith("rage_bite", StringComparison.Ordinal)).At, HuntStroke.Of(HuntBlow.RageLeft).Sign - 0.011, HuntStroke.Of(HuntBlow.RageLeft).Sign + 3 * step + 0.011);
            // She turns no more from 1.2 s before it on.
            var set = looks.Where(l => l.At >= comes.At - HuntRage.SetsBefore + 1.01 * step && l.At <= comes.At).ToList();
            Assert.True(set.Max(l => l.Yaw) - set.Min(l => l.Yaw) < 0.05f, $"seed {seed}: turned {M(set.Max(l => l.Yaw) - set.Min(l => l.Yaw))}");
            // The ground glows until then and no longer: each sign says how long it is until her jaws shut.
            var glows = hunt.Signs.Where(s => s.Sign.What == DragonDoes.RageBite && s.At >= began && s.At <= comes.At + 0.001).ToList();
            var final = glows.Last(s => s.Sign.Phase == DragonPhase.Sign);
            Assert.InRange(final.At + final.Sign.Seconds - comes.At, -2 * step - 0.011, 2 * step + 0.011);
            least = glows.Where(s => s.Sign.Phase == DragonPhase.Sign).Min(s => s.Sign.Seconds);
            Assert.True(least >= FeltLook.LeastTime, $"{least}");
            var hits = hunt.Harmed.Skip(harmed).Where(h => h.Harm.Who == FakeHunt.Ada && h.Harm.Blow is not (HuntBlow.Rocks or HuntBlow.Rains or HuntBlow.Spit or HuntBlow.Treads)).ToList();
            if (hits.Count > 0)
            {
                var hit = Assert.Single(hits).Harm;
                // At the edge of the clearing there may be nowhere to fly to: then they go down where they are.
                Assert.True(hit.Throws is HuntThrow.Near or HuntThrow.Down && !hit.Blocks && HuntStroke.IsRage(hit.Blow), $"{hit}");
                if (hit.Share >= HuntHarm.Deadly) bitten++;
            }
        }
        var text = $"{does}, steps of {M(step)}: {bitten} of {all}\n{string.Join('\n', told)}";
        TestContext.Current.TestOutputHelper?.WriteLine(text);
        if (does == Does.DodgesAtTheLast) Assert.True(bitten == 0 && told.All(t => t.EndsWith(", ", StringComparison.Ordinal)), text);
        // She may come down from a leap so near to one of them that her neck runs them over: that takes less. Of 96 that was so with seven to fifteen, whatever they did.
        // And whoever is under her neck then and walks off to the side as she sinks gets past it: that was so with one to twenty of 96, the longer her steps the fewer.
        else Assert.True((does == Does.Walks ? bitten * 3 >= all * 2 : bitten * 4 >= all * 3) && told.Count(t => !t.Contains("Rage", StringComparison.Ordinal)) <= (does == Does.Walks ? all / 4 : 0), text);
    }

    public enum Goes { Straight, RoundTheClearing, RoundHer }
    public enum Then { WalksOn, LeapsAside, TurnsRound }

    /// <summary>
    /// How she sees somebody go: all steps alike; as it was measured on a server that was slow (mounts-lab, 25 to 99 ms by the clock and never more than 50 in the game, in sixtieths of a second, so that the same bit of way takes now
    /// 40 and now 90 ms); or as somebody comes over the net, some twenty times a second and now sooner, now later.
    /// </summary>
    public enum Comes { Evenly, OnASlowServer, OverTheNet }

    private sealed class Shown(FakeHunt hunt, Comes comes, double step, ulong seed)
    {
        private WildDice _dice = new(seed * 1231 + 7);
        private double _since, _next = 0.05;
        private Vector3? _me;

        /// <summary>Goes on so for one step of the server.</summary>
        internal void Goes(EntityId who, Vector3 way, double speed)
        {
            var me = _me is { } known && DragonPrey.Flat(known - hunt.Hunters[who].At) < 1 ? known : hunt.Hunters[who].At with { Y = 0 };
            var (clock, game) = (step, step);
            if (comes != Comes.Evenly)
            {
                clock = _dice.Between(0, 1) is var often && often < 0.15 ? _dice.Between(0.075, 0.099) : _dice.Between(0.6 * step, 1.4 * step);
                game = Math.Clamp(Math.Round(clock * 60) / 60, 1 / 60.0, DragonNumbers.MovesMost);
                hunt.Steps(clock, game);
            }
            _me = me += way * (float)(speed * (comes == Comes.OnASlowServer ? game : clock));
            // Up and down the slopes at the edge of the clearing, too.
            _me = me = me with { Y = hunt.Floor?.Height(me) ?? 0 };
            _since += clock;
            if (comes == Comes.OverTheNet && _since < _next) return;
            (_since, _next) = (0, _dice.Between(0.03, 0.07));
            hunt.Put(who, me);
        }
    }

    /// <summary>Somebody who goes on evenly all the time, whatever she does, until she has stalked them once.</summary>
    /// <returns>How much of the bite they got, less than 0: she didn't stalk them; and how it went.</returns>
    private static (double Share, string Told) Walks(Goes goes, double speed, Then then, ulong seed, double step, float wide = 14, Comes comes = Comes.Evenly, bool two = false)
    {
        (EntityId Who, float Right, float Ahead)[] beside = [(FakeHunt.Bo, -5, 0.5f)];
        // Each of them begins somewhere else round her: no rocks scatter them any more after her dive, and from one place it would be the same scene over and over.
        var (sin, cos) = MathF.SinCos(seed * 137.5f * MathF.PI / 180);
        var hunt = Raging(seed, step, [(FakeHunt.Ada, sin * 8.6f, cos * 8.6f), .. two ? beside : []]);
        var bo = two ? new Fighters(hunt, beside, step, seed) : null;
        Shown shown = new(hunt, comes, step, seed);
        var turns = seed % 4 < 2 ? 1 : -1;
        var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(45 * seed));
        var (bites, began, harmed, turned, off, leapt, lies) = (0.0, 0.0, 0, 0.0, Vector3.Zero, 0.0, 0.0);
        var prey = EntityId.None;
        for (var end = hunt.Clock + 150; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose && !(bites > 0 && !HuntStroke.IsRage(hunt.Mind.Blow));)
        {
            var at = hunt.Hunters[FakeHunt.Ada].At with { Y = 0 };
            // Half a second before her jaws shut.
            var was = way;
            if (then == Then.WalksOn || bites == 0 || hunt.Clock - bites < HuntStroke.Of(HuntBlow.RageLeft).Sign - 0.5)
                way = goes switch
                {
                    Goes.RoundTheClearing => Round(at, wide),
                    // Always sideways, as one goes with one's eyes on her; from very near a little away from her, from far off a little nearer.
                    Goes.RoundHer => (at - hunt.Mind.Way!.Feet).Length() is var far && Round(at - hunt.Mind.Way.Feet, Math.Clamp(far, 7, 12)) is var round ? round : way,
                    // To and fro over the clearing; but once she is after them on and on.
                    _ => at.Length() > 22 && Vector3.Dot(at, way) > 0 && began == 0 && hunt.Clock > leapt + 0.3 ? Vector3.Transform(-at / at.Length(), HuntWay.Level(20 * turns)) : way,
                };
            else
            {
                way = then == Then.TurnsRound ? -way : Vector3.Transform(Math.Sign(Off(hunt, FakeHunt.Ada).X) * Vector3.UnitX, HuntWay.Level(hunt.Mind.Way!.Yaw));
                (then, goes, speed) = (Then.WalksOn, Goes.Straight, FightPace.Runs);
            }
            if (Vector3.Dot(was, way) < 0.5f) turned = hunt.Clock;
            // Thrown by something else they lie there first.
            shown.Goes(FakeHunt.Ada, way, hunt.Clock >= lies ? speed : 0);
            hunt.Hit(FakeHunt.Ada, 0.00001);
            var hits = hunt.Harmed.Count;
            if (bo is not null) bo.Step();
            else hunt.Step();
            foreach (var (_, hit) in hunt.Harmed.Skip(hits).Where(h => h.Harm.Who == FakeHunt.Ada && h.Harm.Throws != HuntThrow.None)) lies = Math.Max(lies, hunt.Clock + HuntThrows.Up(hit.Throws));
            if (hunt.Mind.Blow == HuntBlow.Leap) leapt = hunt.Clock;
            // Whoever was thrown over or turned back a moment ago didn't walk on evenly: the next one, then.
            if (hunt.Mind.Prey == FakeHunt.Bo) began = 0;
            if (prey != FakeHunt.Ada && hunt.Mind.Prey == FakeHunt.Ada && hunt.Clock - Math.Max(lies, turned) > 3) (began, harmed) = (hunt.Clock, hunt.Harmed.Count);
            prey = hunt.Mind.Prey;
            if (bites == 0 && began > 0 && HuntStroke.IsRage(hunt.Mind.Blow)) bites = hunt.Clock;
            if (bites > 0 && hunt.Clock <= bites + HuntStroke.Of(HuntBlow.RageLeft).Sign + 0.01) off = Off(hunt, FakeHunt.Ada);
        }
        var share = bites == 0 ? -1 : hunt.Harmed.Skip(harmed).Where(h => h.Harm.Who == FakeHunt.Ada && HuntStroke.IsRage(h.Harm.Blow)).Sum(h => h.Harm.Share);
        return (share, bites == 0 ? "none" : share >= HuntHarm.Deadly ? "" : $"{M(share)} {M(bites - began)}s ({M(off.X)} {M(off.Z)}){(turned > 0 && began - turned < 4 ? $" turned {M(began - turned)}" : "")}");

        Vector3 Round(Vector3 from, float far)
        {
            var outwards = from.Length() < 0.1f ? Vector3.UnitX : from / from.Length();
            var side = new Vector3(outwards.Z, 0, -outwards.X) * turns;
            return Vector3.Normalize(side + outwards * Math.Clamp((far - from.Length()) * 0.3f, -1, 1));
        }
    }

    /// <summary>The first eight whom she stalks as they go on evenly; whoever runs straight on at full speed is mostly out of the clearing before that.</summary>
    private static (List<double> Shares, string Told) Eight(Goes goes, double speed, Then then, double step = 0.05, float wide = 14, int most = 8, Comes comes = Comes.Evenly, bool two = false)
    {
        List<(double Share, string Told)> all = [];
        for (ulong seed = 1; seed <= 3 * (ulong)most && all.Count < most; seed++)
            if (Walks(goes, speed, then, seed, step, wide, comes, two) is var one && one.Share >= 0) all.Add(one);
        return ([.. all.Select(a => a.Share)], $"{goes} {M(speed)} {then}: {all.Count(a => a.Share >= HuntHarm.Deadly)} all of it, {all.Count(a => a.Share > 0 && a.Share < HuntHarm.Deadly)} torn, {all.Count(a => a.Share == 0)} away; {string.Join(", ", all.Where(a => a.Share < HuntHarm.Deadly).Select(a => a.Told))}");
    }

    /// <summary>Whoever only goes on as they do doesn't get away from it, sideways round her with their eyes on her, round the clearing or straight on, slowly or at a run: she bites where they will be.</summary>
    [Theory]
    [InlineData(Goes.Straight, 1.2)]
    [InlineData(Goes.Straight, 2)]
    [InlineData(Goes.Straight, 4)]
    [InlineData(Goes.Straight, FightPace.Runs)]
    [InlineData(Goes.RoundTheClearing, 1.2)]
    [InlineData(Goes.RoundTheClearing, 2)]
    [InlineData(Goes.RoundTheClearing, 4)]
    [InlineData(Goes.RoundTheClearing, FightPace.Runs)]
    [InlineData(Goes.RoundHer, 1.2)]
    [InlineData(Goes.RoundHer, 2)]
    [InlineData(Goes.RoundHer, 3)]
    [InlineData(Goes.RoundHer, 4)]
    [InlineData(Goes.RoundHer, FightPace.Runs)]
    public void WhoeverWalksOnEvenlyIsBitten(Goes goes, double speed)
    {
        // Six of eight, but eight would be luck: of forty two in three, for what is right three times in four now and then isn't.
        var (shares, told) = Eight(goes, speed, Then.WalksOn, most: 40);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(shares.Count >= 24 && shares.Count(s => s > 0) * 3 >= shares.Count * 2, told);
    }

    /// <summary>
    /// And that not only where all steps are alike, as they are here and nowhere else. On the lab's server a sprinter's speed looked like anything from four to nine metres a second from one step to the next, and over the net it is
    /// worse: she bit up to four metres beside them, while everybody was bitten here. Of 24 who sprinted round the clearing not one to three were hit so. (At the eight metres a second one really sprints, and over the net, it is
    /// four of nine: whoever has the breath for all of a stalk has a chance.)
    /// </summary>
    [Theory]
    [InlineData(Comes.OnASlowServer, Goes.Straight, FightPace.Runs, 0)]
    [InlineData(Comes.OnASlowServer, Goes.RoundTheClearing, 3, 14)]
    [InlineData(Comes.OnASlowServer, Goes.RoundTheClearing, FightPace.Runs, 11)]
    [InlineData(Comes.OnASlowServer, Goes.RoundTheClearing, FightPace.Sprints, 16)]
    [InlineData(Comes.OnASlowServer, Goes.RoundHer, 3, 0)]
    [InlineData(Comes.OverTheNet, Goes.Straight, FightPace.Runs, 0)]
    [InlineData(Comes.OverTheNet, Goes.RoundTheClearing, 3, 14)]
    [InlineData(Comes.OverTheNet, Goes.RoundTheClearing, FightPace.Runs, 11)]
    [InlineData(Comes.OverTheNet, Goes.RoundTheClearing, FightPace.Runs, 16)]
    [InlineData(Comes.OverTheNet, Goes.RoundHer, 3, 0)]
    public void HoweverTheirWayArrives(Comes comes, Goes goes, double speed, float wide)
    {
        var (shares, told) = Eight(goes, speed, Then.WalksOn, 0.05, wide, 40, comes);
        TestContext.Current.TestOutputHelper?.WriteLine($"{comes}: {told}");
        // Of 160 it is four in five to nine in ten (12-26): seven of eight among sixteen was luck.
        Assert.True(shares.Count >= 24 && shares.Count(s => s > 0) * 3 >= shares.Count * 2, $"{comes}: {told}");
    }

    /// <summary>
    /// Nor if somebody else keeps beside her meanwhile. Then she went after them though she saw them go: of those who went round her at a run hardly one was hit, of the others every second, and she snapped at the air ten and
    /// twenty metres from them. Alone with her they were bitten all the while.
    /// </summary>
    [Theory]
    [InlineData(Comes.Evenly, Goes.RoundHer, 2, 0)]
    [InlineData(Comes.Evenly, Goes.RoundHer, 4.5, 0)]
    [InlineData(Comes.Evenly, Goes.RoundTheClearing, 3, 14)]
    [InlineData(Comes.Evenly, Goes.Straight, FightPace.Runs, 0)]
    [InlineData(Comes.OnASlowServer, Goes.Straight, 4.5, 0)]
    [InlineData(Comes.OnASlowServer, Goes.RoundTheClearing, 4.5, 14)]
    [InlineData(Comes.OverTheNet, Goes.RoundTheClearing, 4.5, 11)]
    [InlineData(Comes.OverTheNet, Goes.RoundTheClearing, FightPace.Runs, 14)]
    public void NorDoesAnybodyBesideHerHelpThem(Comes comes, Goes goes, double speed, float wide)
    {
        var (shares, told) = Eight(goes, speed, Then.WalksOn, 0.05, wide, 40, comes, true);
        TestContext.Current.TestOutputHelper?.WriteLine($"{comes}: {told}");
        // Of 160 it is four in five to nine in ten (12-26): seven of eight among sixteen was luck.
        Assert.True(shares.Count >= 24 && shares.Count(s => s > 0) * 3 >= shares.Count * 2, $"{comes}: {told}");
    }

    /// <summary>What she takes somebody's way for, by how it comes: to a twentieth of their speed, a degree and a half of a turn in a second and two of where they are heading.</summary>
    [Theory]
    [InlineData(FightPace.Runs, 0)]
    [InlineData(FightPace.Sprints, 27)]
    [InlineData(3, -12)]
    [InlineData(1.5, 5)]
    public void HerEyeForAWay(double speed, double turns)
    {
        WildDice dice = new(5);
        HuntTrack track = default;
        var (clock, sent, next, me, seen) = (0.0, 0.0, 0.05, Vector3.Zero, Vector3.Zero);
        List<string> off = [];
        while (clock < 12)
        {
            var step = dice.Between(0.025, 0.09);
            for (var t = 0; t < 10; t++) me += Vector3.Transform(Vector3.UnitZ, HuntWay.Level((float)(turns * (clock + step * (t + 0.5) / 10)))) * (float)(speed * step / 10);
            clock += step;
            var was = seen;
            if (clock >= sent + next) (seen, sent, next) = (me, clock, dice.Between(0.03, 0.07));
            track.Goes(seen - was, step);
            if (clock > 2 && (Math.Abs(track.Fast - speed) > speed / 20 || Math.Abs(track.Rounds - turns) > 1.5 || Math.Abs(HuntWay.Off(track.Yaw, (float)(turns * clock))) > 2))
                off.Add($"{M(clock)}: {M(track.Fast)} m/s, {M(track.Rounds)} degrees a second, {M(HuntWay.Off((float)(turns * clock), track.Yaw))} off");
        }
        Assert.True(off.Count <= 10, $"{off.Count}: {string.Join("; ", off.Take(12))}");
    }

    /// <summary>But whoever leaps aside or turns round half a second before her jaws shut gets away.</summary>
    [Theory]
    [InlineData(Goes.Straight, 1.2)]
    [InlineData(Goes.Straight, 4)]
    [InlineData(Goes.RoundTheClearing, 2)]
    [InlineData(Goes.RoundTheClearing, FightPace.Runs)]
    [InlineData(Goes.RoundHer, 2)]
    [InlineData(Goes.RoundHer, 4)]
    public void WhoeverTurnsOffInTimeGetsAway(Goes goes, double speed)
    {
        foreach (var then in (Then[])[Then.LeapsAside, Then.TurnsRound])
        {
            // Slowly away from her and then back is no way out: that is under her neck.
            if (then == Then.TurnsRound && speed < 2) continue;
            foreach (var comes in (Comes[])[Comes.Evenly, Comes.OverTheNet])
            {
                var (shares, told) = Eight(goes, speed, then, comes: comes);
                TestContext.Current.TestOutputHelper?.WriteLine($"{comes}: {told}");
                Assert.True(shares.Count == 8 && shares.Count(s => s == 0) >= 7, $"{comes}: {told}");
            }
        }
    }

    /// <summary>Whoever sprints round and round her at seven to twelve metres she doesn't stalk, for they are always past her jaws. That is no safe place for it: a wing, her tail, a gust or fire gets them instead, and whoever is at her with them has no more peace for it.</summary>
    [Theory]
    [InlineData(7, FightPace.Runs)]
    [InlineData(9.5, FightPace.Runs)]
    [InlineData(12, FightPace.Runs)]
    [InlineData(7, FightPace.Sprints)]
    [InlineData(9.5, FightPace.Sprints)]
    [InlineData(12, FightPace.Sprints)]
    public void WhoeverSprintsRoundHerIsHitToo(double wide, double speed)
    {
        foreach (var alone in (bool[])[true, false])
        {
            // On a quick server and on slow ones, all of it together: one of them alone tells little.
            var all = ((double[])[1 / 30.0, 0.05, 0.1]).Select(step => Sprints(wide, speed, alone, step)).ToList();
            List<double> waits = [.. all.SelectMany(a => a.Waits).Order()], others = [.. all.SelectMany(a => a.Others).Order()];
            var by = all.SelectMany(a => a.By);
            var told = $"Round {M(wide)} m at {M(speed)} {(alone ? "alone" : "with two more")}: {waits.Count} hits, half of them after {M(waits[waits.Count / 2])} s, nine of ten {M(waits[waits.Count * 9 / 10])}, longest {M(waits[^1])}; {(alone ? "" : $"the others nine of ten {M(others[others.Count * 9 / 10])}; ")}{string.Join(' ', by.GroupBy(b => b).OrderByDescending(b => b.Count()).Select(b => $"{b.Key} {b.Count()}"))}";
            TestContext.Current.TestOutputHelper?.WriteLine(told);
            // Somebody else's stalk takes her nine seconds, and whoever stands at her waits as long.
            // Since her last part begins at two fifths of her health it is shorter, and the wait until the first blow of it counts for more.
            // And between two showers she goes after one of them at once, so the others have one more of those seconds.
            Assert.True(waits[waits.Count * 9 / 10] <= (alone ? 12 : 15.5) && (alone || others[others.Count * 9 / 10] <= 14.5), told);
        }
    }

    /// <returns>The seconds they were on their feet until each blow, and which those were. What burns on the ground doesn't count.</returns>
    private static (List<double> Waits, List<HuntBlow> By, List<double> Others) Sprints(double wide, double speed, bool alone, double step)
    {
        List<double> waits = [], others = [];
        List<HuntBlow> by = [];
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var turns = seed % 2 == 0 ? 1 : -1;
            var hunt = Raging(seed, step, alone ? [(FakeHunt.Ada, (float)wide * turns, 1)] : [(FakeHunt.Ada, (float)wide * turns, 1), (FakeHunt.Bo, 1, 6), (FakeHunt.Cy, 9, 17)]);
            Dictionary<EntityId, double> since = [];
            var stands = hunt.Clock;
            for (var end = hunt.Clock + 90; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose && hunt.Mind.Rages;)
            {
                var off = (hunt.Hunters[FakeHunt.Ada].At - hunt.Mind.Way!.Feet) with { Y = 0 };
                var outwards = off.Length() < 0.1f ? Vector3.UnitX : off / off.Length();
                var way = Vector3.Normalize(new Vector3(outwards.Z, 0, -outwards.X) * turns + outwards * Math.Clamp(((float)wide - off.Length()) * 0.5f, -1.5f, 1.5f));
                if (hunt.Clock >= stands) hunt.Put(FakeHunt.Ada, hunt.Hunters[FakeHunt.Ada].At with { Y = 0 } + way * (float)(speed * step));
                hunt.Hit(FakeHunt.Ada, 0.00001);
                var from = hunt.Harmed.Count;
                hunt.Step();
                foreach (var (_, hit) in hunt.Harmed.Skip(from).Where(h => h.Harm.Who != FakeHunt.Ada && !h.Harm.Lingers))
                {
                    if (since.TryGetValue(hit.Who, out var up) && hunt.Clock >= up) others.Add(hunt.Clock - up);
                    since[hit.Who] = hunt.Clock + HuntThrows.Up(hit.Throws);
                }
                foreach (var (_, hit) in hunt.Harmed.Skip(from).Where(h => h.Harm.Who == FakeHunt.Ada && !h.Harm.Lingers).ToArray())
                {
                    if (hunt.Clock >= stands) waits.Add(hunt.Clock - stands);
                    by.Add(hit.Blow);
                    stands = hunt.Clock + HuntThrows.Up(hit.Throws);
                    var flies = hit.Throws switch { HuntThrow.Far => HuntThrows.Far, HuntThrow.Near => HuntThrows.Near, _ => 0 };
                    if (flies > 0) hunt.Put(FakeHunt.Ada, hunt.Hunters[FakeHunt.Ada].At + hit.Way * flies);
                }
            }
            // Whatever they were still waiting for as it ended.
            waits.Add(Math.Max(hunt.Clock - stands, 0));
        }
        return (waits, by, others);
    }

    /// <summary>One after the other. The same one twice in a row only when two bites could have come meanwhile and nobody else could be stalked.</summary>
    [Fact]
    public void TheSameOneTwiceInARowOnlyIfNobodyElseCouldBeStalkedForLong()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var hunt = Raging(seed, 1 / 30.0, s_four);
            Fighters people = new(hunt, s_four, 1 / 30.0, seed);
            List<(EntityId Who, double At)> bitten = [];
            var last = HuntBlow.None;
            var prey = EntityId.None;
            for (var end = hunt.Clock + 200; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose;)
            {
                people.Step();
                // Ada hurts her more than all of the others together.
                hunt.Hit(FakeHunt.Ada, 0.00001);
                if (!hunt.Mind.Prey.IsNone) prey = hunt.Mind.Prey;
                if (HuntStroke.IsRage(hunt.Mind.Blow) && hunt.Mind.Blow != last) bitten.Add((prey, hunt.Clock));
                last = hunt.Mind.Blow;
            }
            var told = $"seed {seed}: {string.Join(' ', bitten.Select(b => $"{b.Who} {M(b.At - bitten[0].At)}"))}";
            Assert.True(bitten.Count >= 3, told);
            Assert.True(bitten.Zip(bitten.Skip(1)).All(p => p.First.Who != p.Second.Who || p.Second.At - p.First.At >= HuntRage.AgainAfter), told);
            Assert.True(bitten.DistinctBy(b => b.Who).Count() >= 2, told);
            Assert.True(bitten.Count(b => b.Who == FakeHunt.Ada) >= bitten.Count / 3, told);
        }
    }

    /// <summary>In her rage she crouches a fifth shorter before she leaps. Where she comes down is shown for as long as before, and she is as long in the air.</summary>
    [Fact]
    public void SheSpringsOffSoonerInHerRageAndShowsForAsLongWhereSheComesDown()
    {
        Assert.Equal(HuntClips.Leap.LeavesGround * 0.8, HuntClips.Pounce.LeavesGround, 0.02);
        Assert.Equal(HuntClips.Leap.AllOfHer - HuntClips.Leap.LeavesGround, HuntClips.Pounce.AllOfHer - HuntClips.Pounce.LeavesGround, 0.02);
        foreach (var rages in (bool[])[false, true])
        {
            var (seen, spring) = (0, HuntClips.Spring(rages));
            for (ulong seed = 1; seed <= 60 && seen < 6; seed++)
            {
                (EntityId, float, float)[] stand = [(FakeHunt.Ada, 0, 22)];
                var hunt = rages ? Raging(seed, 1 / 30.0, stand) : HuntLooseTests.Loose(1 / 30.0, seed, null, true, stand);
                if (rages) hunt.Put(FakeHunt.Ada, hunt.Beside(0, 22));
                hunt.Until(h => h.Mind.Blow == HuntBlow.Leap || h.Mind.Stage != HuntStage.Loose, 40);
                if (hunt.Mind.Blow != HuntBlow.Leap || hunt.Mind.Rages != rages) continue;
                var (began, played) = (hunt.Clock, hunt.Played.Count);
                Assert.Equal(spring.Off, hunt.Played[^1].Clip);
                hunt.Until(h => h.Mind.Way!.Part == HuntPart.Leaps && h.Mind.Way.In >= h.Mind.Way.Spring.LeavesGround, 3);
                Assert.Equal(spring.LeavesGround, hunt.Clock - began, 0.07);
                hunt.For(0.07);
                var shown = hunt.Signs.Last(s => s.Sign.What == DragonDoes.Leap);
                Assert.Equal(DragonPhase.Now, shown.Sign.Phase);
                Assert.Equal(HuntClips.Leap.AllOfHer - HuntClips.Leap.LeavesGround, shown.Sign.Seconds, 0.05);
                hunt.Until(h => h.Played.Count > played, 3);
                Assert.Equal(HuntClips.LeapLand, hunt.Played[^1].Clip);
                Assert.Equal(spring.Off.Seconds, hunt.Clock - began, 0.07);
                hunt.Until(h => h.Mind.Blow != HuntBlow.Leap, 3);
                Assert.Equal(spring.Over, hunt.Clock - began, 0.1);
                seen++;
            }
            Assert.True(seen >= 3, $"{rages}: {seen}");
        }
    }

    /// <summary>In her rage a line of fire that meets an older trench of hers runs on in it, from there to both ends: each piece glows for as long as those of her new one do before it bursts, and gets whoever stands on it. Before her rage it doesn't.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HerFireRunsIntoAnOlderTrench(bool rages)
    {
        var (lines, crosses, stood, hit) = (0, 0, 0, 0);
        for (ulong seed = 1; seed <= 6; seed++)
        {
            (EntityId, float, float)[] stand = [(FakeHunt.Ada, 8, 10)];
            var hunt = rages ? Raging(seed, 1 / 30.0, stand) : HuntLooseTests.Loose(1 / 30.0, seed, null, true, stand);
            var (leaps, seen, way, bo, blow) = (false, hunt.Signs.Count, Vector3.Zero, (At: Vector3.Zero, Till: 0.0), HuntBlow.None);
            List<(double At, HuntSign Sign)> old = [];
            var (glows, mixed) = (0.0, false);
            for (var end = hunt.Clock + 90; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose && hunt.Mind.Rages == rages; hunt.Step())
            {
                // A line, a leap to somewhere else, a line, and so on: her trenches come to lie across one another. The next one not before all that glows has burst: where she has no room for the leap it would follow right upon the last.
                if (hunt.Mind.Blow == HuntBlow.None && hunt.Clock >= glows)
                {
                    hunt.Put(FakeHunt.Ada, (leaps ? hunt.Beside(18, 6) : hunt.Beside(5, 16)) with { Y = 0 });
                    var did = hunt.Mind.Order(new(leaps ? HuntBlow.Leap : HuntBlow.Line, null), FakeHunt.Ada);
                    if (did is HuntDo.Begins or HuntDo.NoRoom) leaps = !leaps;
                }
                // She breathes some of them of her own accord.
                if (hunt.Mind.Blow == HuntBlow.Line && blow != HuntBlow.Line)
                {
                    (lines, way, mixed) = (lines + 1, Vector3.Zero, hunt.Clock < glows);
                    // While the last one still runs on nobody can tell which piece is whose.
                    if (mixed) old = [];
                }
                blow = hunt.Mind.Blow;
                for (; seen < hunt.Signs.Count; seen++)
                {
                    if (hunt.Signs[seen] is not { Sign: { What: DragonDoes.Erupts, Phase: DragonPhase.Sign } sign } glow) continue;
                    glows = glow.At + sign.Seconds + 0.2;
                    if (mixed) continue;
                    // The first piece of a line is always one of its own.
                    if (way == Vector3.Zero)
                    {
                        Runs(hunt, old);
                        (way, old) = (sign.Way, []);
                    }
                    if (Math.Abs(Vector3.Dot(sign.Way, way)) > 0.88f) continue;
                    old.Add((glow.At, sign));
                    // Some way off from where they cross: there only the old one gets them.
                    if (old.Count != 4 || !rages) continue;
                    hunt.Put(FakeHunt.Bo, sign.At with { Y = 0 });
                    (stood, bo) = (stood + 1, (sign.At, hunt.Clock + sign.Seconds + 0.1));
                }
                if (bo.Till <= 0 || hunt.Clock < bo.Till) continue;
                if (hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Bo && h.Harm.Blow == HuntBlow.Line && DragonPrey.Flat(h.Harm.From - bo.At) < 0.1)) hit++;
                bo = default;
                hunt.Put(FakeHunt.Bo, hunt.Beside(-20, -20));
            }
        }
        Assert.True(lines >= 24, $"{lines}");
        if (!rages) Assert.Equal(0, crosses);
        else Assert.True(crosses >= 6 && stood > 0 && hit * 4 >= stood * 3, $"{lines} lines, {crosses} crosses, {hit} of {stood} hit");

        void Runs(FakeHunt hunt, List<(double At, HuntSign Sign)> old)
        {
            if (old.Count == 0) return;
            crosses++;
            // All of one trench: the strips from the air are a piece shorter.
            Assert.InRange(old.Count, HuntNumbers.Seams - 1, HuntNumbers.Seams);
            foreach (var (at, sign) in old)
            {
                Assert.Equal(1, Math.Abs(Vector3.Dot(sign.Way, old[0].Sign.Way)), 0.001);
                Assert.Equal(HuntNumbers.SeamBursts, sign.Seconds, 0.001);
                var off = (sign.At - old[0].Sign.At) with { Y = 0 };
                Assert.True(Vector3.Cross(off, sign.Way with { Y = 0 }).Length() < 0.1f, $"{sign.At} {old[0].Sign.At}");
                // One after the other, from where they cross.
                Assert.InRange(off.Length() / HuntNumbers.RunsAlong - (at - old[0].At), -0.05, HuntNumbers.SeamEvery / HuntNumbers.RunsAlong + 0.05);
                var bursts = Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Erupts, Phase: DragonPhase.Now } && s.At > at && s.At < at + 2 && s.Sign.At == sign.At);
                Assert.Equal(HuntNumbers.SeamBursts, bursts.At - at, 0.05);
            }
        }
    }

    /// <summary>Beaten while her fire still runs on in an older trench: as she lies there it runs no farther, or the ground would go on glowing at the feet of those who come to climb on her, for nothing.</summary>
    [Fact]
    public void HerFireRunsNoFartherInAnOldTrenchOnceSheLiesDazed()
    {
        var (seen, ran) = (0, 0);
        for (ulong seed = 1; seed <= 12 && seen < 3; seed++)
        {
            var hunt = Raging(seed, 1 / 30.0, (FakeHunt.Ada, 8, 10));
            var (leaps, told, way) = (false, hunt.Signs.Count, Vector3.Zero);
            for (var end = hunt.Clock + 90; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose; hunt.Step())
            {
                if (hunt.Mind.Blow == HuntBlow.None)
                {
                    way = Vector3.Zero;
                    hunt.Put(FakeHunt.Ada, (leaps ? hunt.Beside(18, 6) : hunt.Beside(5, 16)) with { Y = 0 });
                    if (hunt.Mind.Order(new(leaps ? HuntBlow.Leap : HuntBlow.Line, null), FakeHunt.Ada) is HuntDo.Begins or HuntDo.NoRoom) leaps = !leaps;
                }
                var crosses = false;
                for (; told < hunt.Signs.Count; told++)
                {
                    if (hunt.Signs[told].Sign is not { What: DragonDoes.Erupts, Phase: DragonPhase.Sign } sign) continue;
                    if (way == Vector3.Zero) way = sign.Way;
                    crosses |= Math.Abs(Vector3.Dot(sign.Way, way)) < 0.88f;
                }
                if (!crosses) continue;
                // At the first piece of the old one, with up to seven to come.
                for (var i = 0; i < 20; i++) hunt.Hit(FakeHunt.Ada, 0.05);
                hunt.Until(HuntStage.Dazed, 5);
                var lies = hunt.Clock;
                hunt.For(6);
                seen++;
                ran += hunt.Signs.Count(s => s.At > lies && s.Sign is { What: DragonDoes.Erupts, Phase: DragonPhase.Sign });
                break;
            }
        }
        Assert.True(seen == 3 && ran == 0, $"{seen} crosses, {ran} pieces lit after she lay there");
    }

    /// <summary>However angry she is, whoever was whole and wears the best armor there is lives through a bite of hers, with all that comes at the same moment. Half of their health isn't enough for it, nor is armor half as good.</summary>
    [Fact]
    public void HerAngerAddsNothingToHerBite()
    {
        var bites = new int[HuntNumbers.AngerMost + 1];
        for (ulong seed = 1; seed <= 3; seed++)
        {
            (EntityId Who, float Right, float Ahead)[] stand = [(FakeHunt.Ada, 0.5f, 6), (FakeHunt.Bo, -9, 14), (FakeHunt.Cy, 9, 17)];
            var hunt = Raging(seed, 0.05, stand);
            for (var end = hunt.Clock + HuntNumbers.AngerEvery * 4; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose;)
            {
                if (hunt.Mind.Blow != HuntBlow.Leap && hunt.Mind.Prey.IsNone)
                    foreach (var (who, right, ahead) in stand) hunt.Put(who, hunt.Beside(right, ahead) with { Y = 0 });
                hunt.Hit(FakeHunt.Ada, 0.00001);
                var (seen, angry) = (hunt.Harmed.Count, hunt.Mind.Angry);
                hunt.Step();
                if (!hunt.Harmed.Skip(seen).Any(h => h.Harm.Who == FakeHunt.Ada && HuntStroke.IsRage(h.Harm.Blow) && h.Harm.Share >= HuntHarm.Deadly)) continue;
                var at = hunt.Clock;
                hunt.For(HuntNumbers.OneBlow);
                var took = hunt.Harmed.Where(h => h.Harm.Who == FakeHunt.Ada && !h.Harm.Lingers && Math.Abs(h.At - at) < HuntNumbers.OneBlow).Sum(h => h.Harm.Share);
                Lives(took, $"seed {seed}, anger {angry}");
                bites[angry]++;
            }
            // What gets somebody a moment before is raised by her anger, and the bite after it takes only what is left of its own.
            foreach (var before in (HuntHit[])[new(FakeHunt.Bo, HuntBlow.Line, 0.45), new(FakeHunt.Bo, HuntBlow.Treads, HuntNumbers.TreadTakes), new(FakeHunt.Bo, HuntBlow.RageLeft, 0.41)])
            {
                Assert.Equal(HuntNumbers.AngerMost, hunt.Mind.Angry);
                hunt.Put(FakeHunt.Bo, hunt.Beside(0, -60));
                // On their feet, and not from a blow just now: she leaps after them now and then.
                hunt.For(6).Until(h => !h.Harmed.Any(x => x.Harm.Who == FakeHunt.Bo && x.At > h.Clock - 5), 60);
                var from = hunt.Harmed.Count;
                hunt.Mind.Lands(before);
                hunt.For(0.3);
                hunt.Mind.Lands(new(FakeHunt.Bo, HuntBlow.RageRight, HuntStroke.Of(HuntBlow.RageRight).Takes));
                var both = hunt.Harmed.Skip(from).Where(h => h.Harm.Who == FakeHunt.Bo && !h.Harm.Lingers).ToList();
                Assert.Equal(2, both.Count);
                Lives(both.Sum(h => h.Harm.Share), $"{before.Blow} and a bite");
            }
        }
        Assert.True(Array.TrueForAll(bites, b => b > 0), string.Join(' ', bites));

        static void Lives(double took, string when)
        {
            Assert.True(HuntHarm.Takes(took, HuntHarm.BestAgainstBlows, false, 1) is > 0.85 and < 0.95, $"{when}: {M(took)}");
            Assert.True(HuntHarm.Takes(took, HuntHarm.BestAgainstBlows / 2, false, 1) >= 1, $"{when}: {M(took)}");
        }
    }

    /// <summary>Of blows that follow each other each counts with those of the second before it: a rock a second after the first of three, and right after the second one, doesn't come whole on top of that.</summary>
    [Fact]
    public void ARockRightAfterABlowNeverComesOnTopOfIt()
    {
        (EntityId Who, float Right, float Ahead)[] stand = [(FakeHunt.Ada, 0.5f, 6), (FakeHunt.Bo, 0, -60)];
        var hunt = Raging(1, 1 / 30.0, stand);
        hunt.Put(FakeHunt.Bo, hunt.Beside(0, -60));
        hunt.For(6).Until(h => !h.Harmed.Any(x => x.Harm.Who == FakeHunt.Bo && x.At > h.Clock - 5), 60);
        var from = hunt.Harmed.Count;
        hunt.Mind.Lands(new(FakeHunt.Bo, HuntBlow.Line, 0.2));
        hunt.For(0.87);
        hunt.Mind.Lands(new(FakeHunt.Bo, HuntBlow.Line, 0.5));
        hunt.For(0.17);
        hunt.Mind.Lands(new(FakeHunt.Bo, HuntBlow.Meteors, 0.45));
        Assert.Equal([HuntBlow.Line, HuntBlow.Line], hunt.Harmed.Skip(from).Where(h => h.Harm.Who == FakeHunt.Bo && !h.Harm.Lingers).Select(h => h.Harm.Blow));
        hunt.For(0.9);
        hunt.Mind.Lands(new(FakeHunt.Bo, HuntBlow.Meteors, 0.45));
        Assert.Equal((HuntBlow.Meteors, 0.45), hunt.Harmed.Last(h => h.Harm.Who == FakeHunt.Bo && !h.Harm.Lingers) is var last ? (last.Harm.Blow, last.Harm.Share) : default);
    }

    /// <summary>Her anger adds to a blow of hers, but not to a rock: one that comes right after it takes what is left of its own, and both together no more than it does by itself.</summary>
    [Fact]
    public void ARockAfterAnAngryBlowTakesOnlyWhatIsLeftOfIt()
    {
        (EntityId Who, float Right, float Ahead)[] stand = [(FakeHunt.Ada, 0.5f, 6), (FakeHunt.Bo, 0, -60)];
        var hunt = Raging(1, 1 / 30.0, stand);
        for (var end = hunt.Clock + HuntNumbers.AngerEvery * 4; hunt.Mind.Angry == 0 && hunt.Clock < end;)
        {
            hunt.Hit(FakeHunt.Ada, 0.00001);
            hunt.Step();
        }
        Assert.True(hunt.Mind.Angry > 0);
        hunt.Put(FakeHunt.Bo, hunt.Beside(0, -60));
        hunt.For(6).Until(h => !h.Harmed.Any(x => x.Harm.Who == FakeHunt.Bo && x.At > h.Clock - 5), 60);
        var from = hunt.Harmed.Count;
        hunt.Mind.Lands(new(FakeHunt.Bo, HuntBlow.Line, 0.45));
        hunt.For(0.13);
        hunt.Mind.Lands(new(FakeHunt.Bo, HuntBlow.Meteors, 0.9));
        var both = hunt.Harmed.Skip(from).Where(h => h.Harm.Who == FakeHunt.Bo && !h.Harm.Lingers).Select(h => h.Harm.Share).ToList();
        Assert.True(both.Count == 2 && both[0] > 0.45 && Math.Abs(both.Sum() - 0.9) < 1e-6, string.Join(' ', both.Select(M)));
    }

    /// <summary>Struck hard enough while she stalks somebody she reels out of it: the glow at their feet goes out, and she comes back to it later.</summary>
    [Fact]
    public void SheCanBeStruckOutOfAStalk()
    {
        var hunt = Stalked(1, 1 / 30.0);
        hunt.For(1);
        Assert.Equal(FakeHunt.Ada, hunt.Mind.Prey);
        for (var i = 0; i < 40 && !hunt.Mind.Prey.IsNone; i++)
        {
            hunt.Hit(FakeHunt.Bo, 0.004);
            hunt.Step();
        }
        Assert.True(hunt.Mind.Prey.IsNone);
        Assert.Equal(DragonPhase.Over, hunt.Said(DragonDoes.RageBite).Last());
        Assert.Contains(hunt.Played[^1].Clip, new[] { HuntClips.StaggersLeft, HuntClips.StaggersRight });
        Assert.Equal(HuntPart.Stands, hunt.Mind.Way!.Part);
    }
}
