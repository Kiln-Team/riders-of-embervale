// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>One who fights her in a whole fight: where they want to be, and how they get there.</summary>
internal sealed class HuntPlayer(EntityId who, string name, Func<HuntPlayer, FakeHunt, Vector3> wants, float runs = FightPace.Runs, bool flies = false, float over = 0)
{
    internal EntityId Who => who;
    internal string Name => name;
    internal bool Flies => flies;
    internal float Over => over;
    internal readonly Queue<Vector3> Saw = [];
    internal double Lies, Alone, Meant;
    /// <summary>On the ground: from being free to move, or from her landing, to the next hit.</summary>
    internal readonly List<(double For, string At)> Waited = [];
    /// <summary>On the ground, and while she is in the air: the longest without a hit, and without anything that was for them or came near them.</summary>
    internal readonly (double Most, string At)[] Longest = new (double, string)[2], LongestMeant = new (double, string)[2];
    internal readonly List<(double At, HuntHit Hit, double Lead)> Hits = [];
    internal Vector3 Spot;

    internal void Goes(FakeHunt hunt, FakeEarth earth, double step)
    {
        Saw.Enqueue(wants(this, hunt));
        // They see where she has gone 0.3 s later.
        var to = Saw.Count > 0.3 / step ? Saw.Dequeue() : Saw.Peek();
        if (hunt.Clock < Lies) return;
        var at = hunt.Hunters[who].At;
        var way = (to - at) with { Y = 0 };
        var most = (float)(runs * step);
        if (way.Length() > most) way *= most / way.Length();
        at += way;
        hunt.Hunters[who] = hunt.Hunters[who] with { At = at with { Y = earth.High(at.X, at.Z) + over }, Flies = flies };
    }
}

/// <summary>Whole fights with one and with four: nobody is left alone, nothing comes twice at once, and nothing goes on without an end.</summary>
public sealed class HuntReviewTests
{
    private static string M(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    internal sealed class Fight
    {
        internal FakeHunt Hunt = null!;
        internal FakeEarth Earth = null!;
        internal HuntPlayer[] All = [];
        internal double Began, Step, Worst, Spent, Steps;
        internal readonly Dictionary<HuntBlow, List<(double Lead, HuntHit Hit, string When)>> Leads = [];
        internal readonly Dictionary<HuntBlow, int> Blows = [];
        internal readonly List<(double Ms, string When)> Slow = [];
        /// <summary>Seconds of each part of the fight: before she has been up, between the two times, and after the second.</summary>
        internal readonly double[] Parts = new double[3];
    }

    internal static HuntPlayer Keeps(uint who, float right, float ahead, float over = 0, bool flies = false, string? name = null) => new(new(who), name ?? $"by {M(right)}/{M(ahead)}{(over > 0 ? $" {M(over)} up" : "")}", (_, h) => h.Beside(right, ahead), flies: flies, over: over);
    internal static HuntPlayer Circles(uint who, float far, float over = 0, bool flies = false, float runs = FightPace.Runs) => new(new(who), $"round her at {M(far)}{(over > 0 ? $" {M(over)} up" : "")}", (p, h) =>
    {
        var off = (h.Hunters[p.Who].At - h.Mind.Way!.Feet) with { Y = 0 };
        var angle = MathF.Atan2(off.X, off.Z) + runs * 0.5f / far;
        return h.Mind.Way.Feet + new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle)) * far;
    }, runs, flies, over);
    /// <summary>Stays at a place of the clearing, metres from its middle.</summary>
    internal static HuntPlayer Stays(uint who, float x, float z, float over = 0, bool flies = false) => new(new(who), $"stays at {M(x)}/{M(z)}{(over > 0 ? $" {M(over)} up" : "")}", (_, h) => new(x, 0, z), flies: flies, over: over);
    /// <summary>In the deepest hole near them.</summary>
    internal static HuntPlayer Sits(uint who, FakeEarth earth) => new(new(who), "in a hole", (p, h) =>
    {
        if (((int)(h.Clock * 30)) % 60 != 0 && p.Spot != default) return p.Spot;
        var at = h.Hunters[p.Who].At;
        var (best, deep) = (h.Beside(0, 6), 0.6f);
        for (var x = -20f; x <= 20; x += 1)
            for (var z = -20f; z <= 20; z += 1)
                if (earth.Was(at.X + x, at.Z + z) - earth.High(at.X + x, at.Z + z) is var d && d > deep + 0.02f * new Vector2(x, z).Length()) (best, deep) = (new(at.X + x, 0, at.Z + z), d);
        return p.Spot = best;
    });

    /// <summary>From when the net has burst until she is beaten: her health goes down as in a fight that takes so long.</summary>
    /// <param name="damage">It goes down by what they do to her instead: each of them so much a second while she is on the ground, in each part of the fight (<see cref="HuntPace"/>).</param>
    internal static Fight Fights(ulong seed, double lasts, double step, FakeEarth earth, Func<HuntPlayer[]> who, Func<double, double>? passes = null, bool hits = true, Action<FakeHunt>? each = null, double[]? damage = null)
    {
        var all = who();
        var hunt = new FakeHunt(seed: seed, step: step, clearing: true, land: earth, stand: earth.Stands) { MadeFor = damage is null ? 0 : all.Length };
        var full = HuntNumbers.Strength(all.Length, new()).Vukahs * HuntPace.Vukah;
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        hunt.Hunters.Clear();
        hunt.Harmed.Clear();
        var fight = new Fight { Hunt = hunt, Earth = earth, All = all, Began = hunt.Clock, Step = step };
        foreach (var one in fight.All) hunt.Put(one.Who, hunt.Beside((float)Math.Sin(one.Who.Value) * 10, (float)Math.Cos(one.Who.Value) * 10));
        var (last, begun, loose, aloft) = (HuntBlow.None, hunt.Clock, 0.0, 0);
        List<string> did = [];
        var watch = new Stopwatch();
        while (hunt.Mind.Stage is HuntStage.Loose or HuntStage.Up && hunt.Clock < fight.Began + lasts + 300)
        {
            if (hunt.Mind.Stage == HuntStage.Loose) loose += step;
            if (damage is null) hunt.Health = Math.Min(hunt.Health, 1 - 0.745 * loose / lasts);
            if (damage is null && hunt.Health < 0.256) break;
            fight.Parts[hunt.Mind.Part] += step;
            foreach (var one in fight.All)
            {
                one.Goes(hunt, earth, step);
                if (hits && (int)(hunt.Clock / 0.7) != (int)((hunt.Clock - step) / 0.7) && (damage is null ? hunt.Clock >= one.Lies : hunt.Mind.Stage == HuntStage.Loose || hunt.Mind.InTheAir is HuntUp.Stuck or HuntUp.BreaksOut))
                    hunt.Hit(one.Who, damage is null ? 0.0001 : damage[hunt.Mind.Part] * 0.7 / full);
            }
            var (harmed, signs) = (hunt.Harmed.Count, hunt.Signs.Count);
            watch.Restart();
            hunt.Step();
            var ms = watch.Elapsed.TotalMilliseconds;
            each?.Invoke(hunt);
            fight.Spent += ms;
            fight.Steps++;
            var now = hunt.Clock - fight.Began;
            var state = hunt.Mind.Stage == HuntStage.Up ? $"{hunt.Mind.InTheAir}" : $"{hunt.Mind.Blow}/{hunt.Mind.Moving}";
            if (ms > 4) fight.Slow.Add((ms, $"{M(now)} {state}"));
            if (hunt.Mind.Blow != last && hunt.Mind.Blow != HuntBlow.None)
            {
                begun = hunt.Clock;
                fight.Blows[hunt.Mind.Blow] = fight.Blows.GetValueOrDefault(hunt.Mind.Blow) + 1;
                did.Add($"{M(now)} {hunt.Mind.Blow} for {fight.All.FirstOrDefault(p => p.Who == hunt.Mind.Meant)?.Name}");
            }
            else if (hunt.Mind.Stage == HuntStage.Up && (did.Count == 0 || !did[^1].EndsWith($"{hunt.Mind.InTheAir}"))) did.Add($"{M(now)} {hunt.Mind.InTheAir}");
            last = hunt.Mind.Blow;
            var air = hunt.Mind.Stage == HuntStage.Up ? 1 : 0;
            if (air != aloft)
                foreach (var one in fight.All)
                {
                    Ends(one, aloft, "as she " + (air == 1 ? "rose" : "landed"));
                    (one.Alone, one.Meant) = (0, 0);
                }
            aloft = air;
            foreach (var one in fight.All)
            {
                var at = hunt.Hunters[one.Who].At;
                var free = hunt.Clock >= one.Lies;
                if (free) (one.Alone, one.Meant) = (one.Alone + step, one.Meant + step);
                // Something she did was for the place where they are, or came near it.
                if (hunt.Mind.Blow != HuntBlow.None && hunt.Clock == begun && (HuntStroke.Reaches(hunt.Mind.Blow, Off(hunt, at), 1) || HuntStroke.Gets(hunt.Mind.Blow, Off(hunt, at)))
                    || hunt.Signs.Skip(signs).Any(s => s.Sign.What is DragonDoes.Spit or DragonDoes.Rock or DragonDoes.Meteor or DragonDoes.Erupts or DragonDoes.Bomb or DragonDoes.Storm && s.Sign.Phase == DragonPhase.Sign && DragonPrey.Flat(s.Sign.At - at) <= Math.Max(s.Sign.Reach, 2) + 2 || s.Sign.What == DragonDoes.GroundBurns && DragonPrey.Flat(s.Sign.At - at) <= 7))
                {
                    if (one.Meant > one.LongestMeant[air].Most) one.LongestMeant[air] = (one.Meant, $"until {M(now)} ({string.Join(", ", did.TakeLast(9))})");
                    one.Meant = 0;
                }
            }
            foreach (var (_, hit) in hunt.Harmed.Skip(harmed).ToArray())
            {
                var one = fight.All.First(p => p.Who == hit.Who);
                double from = hit.Blow switch
                {
                    HuntBlow.Spit or HuntBlow.Rains or HuntBlow.Rocks => hunt.Signs.Last(s => s.Sign.What is DragonDoes.Spit or DragonDoes.Rock && s.Sign.Phase == DragonPhase.Sign && s.Sign.At == hit.From).At,
                    HuntBlow.Line when hunt.Signs.Any(s => s.Sign.What == DragonDoes.Erupts && s.Sign.Phase == DragonPhase.Sign && s.Sign.At == hit.From) => hunt.Signs.Last(s => s.Sign.What == DragonDoes.Erupts && s.Sign.Phase == DragonPhase.Sign && s.Sign.At == hit.From).At,
                    HuntBlow.Storm when !hit.Lingers => hunt.Signs.Last(s => s.Sign.What == DragonDoes.Storm && s.Sign.Phase == DragonPhase.Sign).At,
                    HuntBlow.Meteors => hunt.Signs.Last(s => s.Sign.What == DragonDoes.Meteor && s.Sign.Phase == DragonPhase.Sign && s.Sign.At == hit.From).At,
                    // Her hard landing is told as her leap is.
                    HuntBlow.Bombs => hunt.Signs.Last(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign } or { What: DragonDoes.Leap, Phase: DragonPhase.Now }).At,
                    HuntBlow.Climbs => hunt.Signs.Last(s => s.Sign.What == DragonDoes.Climbs && s.Sign.Phase == DragonPhase.Sign).At,
                    HuntBlow.Fire when hunt.Mind.Stage == HuntStage.Up || hit.Lingers => hunt.Clock,
                    HuntBlow.Treads => hunt.Clock,
                    _ => begun,
                };
                one.Hits.Add((hunt.Clock, hit, hunt.Clock - from));
                // Whoever stands in the fire under her is hurt as by any other blow; what only burns on, or on the ground, doesn't count.
                if (hit.Blow == HuntBlow.Belly && hit.Share >= HuntNumbers.CloudTakes / 2)
                {
                    if (air == 0 && one.Alone > 1) one.Waited.Add((one.Alone, $"until {M(now)} ({string.Join(", ", did.TakeLast(9))})"));
                    if (one.Alone > one.Longest[air].Most) one.Longest[air] = (one.Alone, $"until {M(now)} ({string.Join(", ", did.TakeLast(9))})");
                    (one.Alone, one.Meant) = (0, 0);
                }
                if (hit.Lingers) continue;
                if (!fight.Leads.TryGetValue(hit.Blow, out var list)) list = fight.Leads[hit.Blow] = [];
                list.Add((hunt.Clock - from, hit, M(now)));
                if (air == 0) one.Waited.Add((one.Alone, $"until {M(now)} ({string.Join(", ", did.TakeLast(9))})"));
                if (one.Alone > one.Longest[air].Most) one.Longest[air] = (one.Alone, $"until {M(now)} ({string.Join(", ", did.TakeLast(9))})");
                (one.Alone, one.Meant) = (0, 0);
                one.Lies = Math.Max(one.Lies, hunt.Clock + HuntThrows.Up(hit.Throws));
                var far = hit.Throws switch { HuntThrow.Far => HuntThrows.Far, HuntThrow.Near => HuntThrows.Near, _ => 0 };
                if (far > 0 && !one.Flies)
                {
                    var to = hunt.Hunters[one.Who].At + hit.Way * far;
                    hunt.Put(one.Who, to with { Y = earth.High(to.X, to.Z) });
                }
            }
        }
        foreach (var one in fight.All) Ends(one, aloft, "at the end");
        return fight;

        void Ends(HuntPlayer one, int air, string how)
        {
            if (air == 0) one.Waited.Add((one.Alone, how));
            if (one.Alone > one.Longest[air].Most) one.Longest[air] = (one.Alone, how);
            if (one.Meant > one.LongestMeant[air].Most) one.LongestMeant[air] = (one.Meant, how);
        }
    }

    private static Vector3 Off(FakeHunt hunt, Vector3 at) => Vector3.Transform(at - hunt.Mind.Way!.Feet, Quaternion.Conjugate(HuntWay.Level(hunt.Mind.Way.Yaw)));

    private static string Told(Fight fight)
    {
        List<string> lines = [$"  {M(fight.Hunt.Clock - fight.Began)} s, ends {fight.Hunt.Mind.Stage} {fight.Hunt.Mind.InTheAir}, {M(fight.Spent / fight.Steps)} ms a step, slowest {string.Join(", ", fight.Slow.OrderByDescending(s => s.Ms).Take(4).Select(s => $"{M(s.Ms)} at {s.When}"))}"];
        foreach (var one in fight.All)
        {
            var hits = one.Hits.Where(h => !h.Hit.Lingers).ToList();
            // What comes at once: so much of their health in three seconds.
            var worst = (Sum: 0.0, Text: "");
            for (var i = 0; i < one.Hits.Count; i++)
            {
                var some = one.Hits.Skip(i).TakeWhile(h => h.At <= one.Hits[i].At + 3).ToList();
                var sum = some.Sum(h => h.Hit.Share);
                if (sum > worst.Sum) worst = (sum, string.Join(", ", some.GroupBy(h => (h.Hit.Blow, h.Hit.Lingers)).Select(g => $"{g.Key.Blow}{(g.Key.Lingers ? "~" : "")} {g.Count()}x{M(g.Sum(h => h.Hit.Share))}")) + $" at {M(one.Hits[i].At - fight.Began)}");
            }
            var close = hits.Zip(hits.Skip(1)).Where(p => p.Second.At - p.First.At < 1.2).Select(p => $"{p.First.Hit.Blow}+{p.Second.Hit.Blow} {M(p.Second.At - p.First.At)}").ToList();
            lines.Add($"  {one.Name}: {hits.Count} hits, ground: alone {M(one.Longest[0].Most)} {one.Longest[0].At}; nothing for them {M(one.LongestMeant[0].Most)} {one.LongestMeant[0].At}; AIR: alone {M(one.Longest[1].Most)}, nothing for them {M(one.LongestMeant[1].Most)}; most in 3 s {M(worst.Sum)}: {worst.Text}; close {close.Count}: {string.Join(", ", close.Take(6))}");
        }
        return string.Join('\n', lines);
    }

    private static readonly HuntSolid[] s_wood = [.. Enumerable.Range(0, 9).Select(i => FakeHunt.Tree(MathF.Sin(i * 0.7f) * (12 + i * 1.5f), MathF.Cos(i * 0.7f) * (12 + i * 1.5f) - 8))];

    private static readonly HuntUp[] s_aloft = [.. Enum.GetValues<HuntUp>().Where(u => u is not (HuntUp.None or HuntUp.Lands or HuntUp.Falls))];
    private static HuntPlayer[] Four() => [Keeps(11, 0.4f, 7), Circles(12, 6), Keeps(13, 1, -6), Stays(14, 14, 16)];
    private static HuntPlayer[] FarOff() => [Keeps(11, 0.4f, 7), Keeps(12, 12, 8), Keeps(13, 0, 15), Keeps(14, -8, -11)];

    /// <summary>Two seeds of each: level ground with four at her and four farther off, a slope, a wood, and a slow server.</summary>
    private static readonly Lazy<(string Name, Fight Fight)[]> s_fights = new(() =>
    {
        List<(string, Fight)> all = [];
        foreach (var seed in (ulong[])[1, 2])
        {
            void Runs(string name, FakeEarth earth, HuntPlayer[] who, double step = 1 / 30.0) => all.Add(($"{name}, seed {seed}", Fights(seed, 150, step, earth, () => who)));
            Runs("at her", new(), Four());
            Runs("farther off", new(), FarOff());
            Runs("on a slope", new((x, z) => 0.12f * x + 0.8f * MathF.Sin(z / 9)), Four());
            Runs("in a wood", new() { Stands = s_wood }, Four());
            Runs("ten steps a second", new(), Four(), 0.1);
        }
        return [.. all];
    });

    /// <summary>Wherever one of four keeps, something of hers is for them again and again.</summary>
    [Fact]
    public void NobodyOfFourIsLeftAlone()
    {
        // The second time in the air is longer since she swings out so wide between her strips, and in all of her charge, the shot and the fall she spares them: 105 s once, for one 15 m away.
        // Farther off, seed 2: floating-point rounding at the one-meter leap check changes her aim a frame earlier on Linux x64 than on the arm64 Mac.
        // She takes off on different headings. Swapping just those headings swaps the waits on both machines (Linux 111.50 s, Mac 112.17 s).
        foreach (var (name, fight) in s_fights.Value)
            foreach (var one in fight.All)
                Assert.True(one.LongestMeant[0].Most < 26 && one.Longest[1].Most < 114, $"{name}: {one.Name} {one.LongestMeant[0]} {one.Longest[1]}\n{Told(fight)}");
    }

    /// <summary>Whoever keeps right behind her hips or at a thigh in a whole fight, and goes along with her, is hit again soon, alone and among four.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BehindHerHipsAndAtAThighNobodyWaitsLong(bool four)
    {
        List<string> told = [];
        var (bad, late) = (false, 0);
        foreach (var (name, right, ahead) in ((string, float, float)[])[("behind her hips", 0.5f, -4.5f), ("behind her, farther", 1.5f, -8), ("at a thigh", -1.8f, -1.6f), ("beside a thigh", 3.5f, -2.5f)])
        {
            // In five fights a long wait more or less is luck, and among four there are some.
            var fights = new List<(double For, string At)>[four ? 15 : 5];
            Parallel.For(0, fights.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
            {
                var one = Keeps(11, right, ahead);
                Fights((ulong)i + 1, 150, 1 / 30.0, new(), () => four ? [one, Keeps(12, 0.4f, 7), Circles(13, 6), Keeps(14, 6, 10)] : [one]);
                fights[i] = [.. one.Waited];
            });
            List<(double For, string At)> all = [.. fights.SelectMany(f => f)];
            List<double> longest = [.. fights.Select(f => f.Max(w => w.For))];
            all.Sort((a, b) => a.For.CompareTo(b.For));
            longest.Sort();
            told.Add($"{name}: {all.Count} waits, half {M(all[all.Count / 2].For)}, nine of ten {M(all[all.Count * 9 / 10].For)}, the longest of each fight {string.Join(' ', longest.Select(M))} {all[^1].At}");
            // While she stalks one of them, leaps for it and bites, the others have some eleven seconds of peace more.
            bad |= all[all.Count * 9 / 10].For > 12 || all.Any(w => w.For > (w.At.Contains("Rage", StringComparison.Ordinal) ? 30 : 20));
            late += all.Count(w => w.For > 17);
        }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        // Three in twenty whole fights at most: among four it was six to eight in 64.
        Assert.False(bad || late > (four ? 9 : 3), string.Join('\n', told));
    }

    /// <summary>Whatever comes together takes no more than the heaviest of it, and patches of fire over each other are one fire.</summary>
    [Fact]
    public void WhatComesTogetherIsOneBlow()
    {
        var burns = 0;
        foreach (var (name, fight) in s_fights.Value)
            foreach (var one in fight.All)
            {
                var hits = one.Hits.Where(h => !h.Hit.Lingers).ToList();
                for (var i = 0; i < hits.Count; i++)
                {
                    var together = hits.Skip(i).TakeWhile(h => h.At < hits[i].At + HuntNumbers.OneBlow - 1e-6).ToList();
                    Assert.True(together.Sum(h => h.Hit.Share) <= Heaviest + 1e-6, $"{name}: {one.Name} {string.Join(", ", together.Select(h => $"{M(h.At - fight.Began)} {h.Hit.Blow} {M(h.Hit.Share)}"))}");
                }
                // The fire of a strip counts by itself, and so does what burns on themselves after the cloud.
                var ticks = one.Hits.Where(h => h.Hit is { Lingers: true, Blow: HuntBlow.Spit or HuntBlow.Rains }).Select(h => h.At).ToList();
                burns += ticks.Count;
                foreach (var (tick, next) in ticks.Zip(ticks.Skip(1))) Assert.True(next - tick >= HuntNumbers.PoolEvery - 1.5 * fight.Step, $"{name}: {one.Name} {M(tick - fight.Began)} {M(next - fight.Began)}");
            }
        Assert.True(burns > 50, $"{burns}");
    }

    /// <summary>The most any single blow takes, when she rages.</summary>
    private static double Heaviest => s_fights.Value.SelectMany(f => f.Fight.All).SelectMany(p => p.Hits).Max(h => h.Hit.Share);

    /// <summary>High up on a rock or in the air one is no safer than on the ground.</summary>
    [Theory]
    [InlineData(8, false)]
    [InlineData(12, false)]
    [InlineData(12, true)]
    public void HighUpOneIsNotSafe(float over, bool flies)
    {
        var fight = Fights(1, 150, 1 / 30.0, new(), () => [flies ? Circles(11, 14, over, true, 10) : Stays(11, 8, 4, over)]);
        Assert.True(fight.All[0].Hits.Count(h => !h.Hit.Lingers) >= 10 && fight.All[0].LongestMeant[0].Most < 35, Told(fight));
    }

    /// <summary>In the air, at each moment of both times: up to there, and so far into it.</summary>
    private static IEnumerable<(string Name, FakeHunt Hunt, HuntPlayer[] Who, Action Goes)> Moments(params double[] sooner)
    {
        foreach (var time in (int[])[1, 2])
            foreach (var up in s_aloft)
                foreach (var into in sooner)
                {
                    var (hunt, earth) = HuntAirTests.Up((ulong)(3 * time + (int)up), time);
                    var who = Four();
                    void Goes()
                    {
                        foreach (var one in who.Where(w => hunt.Hunters.ContainsKey(w.Who))) one.Goes(hunt, earth, 1 / 30.0);
                        hunt.Step();
                    }
                    for (var end = hunt.Clock + 150; hunt.Mind.InTheAir != up && hunt.Clock < end && hunt.Mind.Stage == HuntStage.Up;) Goes();
                    // Some of it only comes in one of the two.
                    if (hunt.Mind.InTheAir != up) continue;
                    for (var t = 0.0; t < into; t += 1 / 30.0) Goes();
                    yield return ($"{time} {up}+{M(into)}", hunt, who, Goes);
                }
    }

    /// <summary>Beaten in the air or in her crater nothing but her own body hurts anybody any more, and soon she lies there and may be climbed.</summary>
    [Fact]
    public void WhoeverBeatsHerInTheAirIsSafe()
    {
        var count = 0;
        foreach (var (name, hunt, _, goes) in Moments(0.1, 1.2))
        {
            if (hunt.Mind.Stage != HuntStage.Up) continue;
            // The second time nobody beats her until she has struck: her rage comes first (HuntRageCourseTests).
            if (name[0] == '2' && !hunt.Said(DragonDoes.Bomb).Contains(DragonPhase.Now)) continue;
            var (began, harmed) = (hunt.Clock, hunt.Harmed.Count);
            // One blow alone goes no farther than under the next step of her health.
            for (var i = 0; i < 3; i++) hunt.Hit(FakeHunt.Bo, 5);
            while (hunt.Clock < began + 60 && hunt.Mind.Stage != HuntStage.Dazed && !hunt.Mind.Over) goes();
            // Beaten at the top of her dive she has all of the way down before her.
            Assert.True(hunt.Mind.Stage == HuntStage.Dazed && hunt.Clock - began < (name.Contains($"{HuntUp.Dives}", StringComparison.Ordinal) ? 12 : 10.5), $"{name}: {hunt.Mind.Stage} after {M(hunt.Clock - began)}");
            for (var t = 0; t < 150; t++) goes();
            Assert.True(hunt.Mind.MayBeClimbed, name);
            Assert.All(hunt.Harmed.Skip(harmed), h => Assert.True(h.Harm.Blow == HuntBlow.Bombs, $"{name}: {h.Harm.Blow} after {M(h.At - began)}"));
            count++;
        }
        Assert.True(count > 14, $"{count}");
    }

    /// <summary>The whole server stands still for a while: what was on its way comes later than they saw it coming, and hurts nobody.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void WhatWasOnItsWayWhenTheServerStoodStillHurtsNobody(double seconds)
    {
        foreach (var (name, hunt, _, goes) in Moments(0.1, 1.2))
        {
            var harmed = hunt.Harmed.Count;
            hunt.Hangs(seconds);
            var began = hunt.Clock;
            while (hunt.Clock < began + HuntNumbers.StillHarmless - 0.05) goes();
            Assert.All(hunt.Harmed.Skip(harmed), h => Assert.True(h.Harm.Lingers, $"{name}: {h.Harm.Blow} after {M(h.At - began)}"));
        }
    }

    /// <summary>Everybody is gone, dead, at their base or far away while she is up there: she finishes, comes down and leaves, and is given back once.</summary>
    [Theory]
    [InlineData("gone")]
    [InlineData("dead")]
    [InlineData("at their base")]
    [InlineData("far away")]
    public void NobodyIsLeftAndSheLeaves(string how)
    {
        foreach (var (name, hunt, who, goes) in Moments(0.6))
        {
            var away = how == "far away";
            foreach (var one in hunt.Hunters.Keys.ToArray())
                if (how == "gone") hunt.Hunters.Remove(one);
                else hunt.Hunters[one] = hunt.Hunters[one] with { Up = how != "dead", AtBase = how == "at their base", At = away ? new(0, 0, 300) : hunt.Hunters[one].At };
            var began = hunt.Clock;
            while (hunt.Clock < began + 400 && !hunt.Mind.Over)
                if (away) hunt.Step();
                else goes();
            Assert.True(hunt.Mind.Over && hunt.GivenBack == 1, $"{name}: {hunt.Mind.Stage} {hunt.Mind.InTheAir} after {M(hunt.Clock - began)}, given back {hunt.GivenBack}");
        }
    }

    /// <summary>Over a base, over a lake, and where the game refuses to have anything dug: she always comes down and fights on.</summary>
    [Theory]
    [InlineData("base")]
    [InlineData("spared")]
    [InlineData("lake")]
    [InlineData("half a lake")]
    [InlineData("refuses")]
    public void WhateverLiesBelowSheComesDown(string what)
    {
        foreach (var time in (int[])[1, 2])
        {
            var earth = new FakeEarth();
            var (hunt, _) = HuntAirTests.Up(1, time, earth: earth);
            switch (what)
            {
                case "base": earth.Land = _ => OwnLand.Theirs; break;
                case "spared": earth.Land = _ => OwnLand.Spared; break;
                case "lake": earth.Wet = _ => true; break;
                case "half a lake": earth.Wet = at => at.X > 0; break;
                case "refuses": earth.Refuses = true; break;
            }
            var (began, dug, who) = (hunt.Clock, earth.Dug.Count, Four());
            while (hunt.Clock < began + 130 && hunt.Mind.Stage == HuntStage.Up)
            {
                foreach (var one in who) one.Goes(hunt, earth, 1 / 30.0);
                hunt.Step();
            }
            Assert.True(hunt.Mind.Stage == HuntStage.Loose, $"{what}, {time}: {hunt.Mind.Stage} {hunt.Mind.InTheAir}");
            if (what is "base" or "spared") Assert.Equal(dug, earth.Dug.Count);
        }
    }
}
