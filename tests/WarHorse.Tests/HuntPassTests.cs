// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her passes over the clearing: how wide she turns between two strips, how far she leans, and how fast she rolls into it.</summary>
public sealed class HuntPassTests
{
    internal readonly record struct Look(double At, HuntUp Up, HuntPart Part, Vector3 Place, Vector3 Goes, float Yaw, float Bank, float Nose, double Away);

    /// <summary>A piece of her way: into the first strip, from the end of one to the beginning of the next, and what comes after the last one.</summary>
    internal sealed record Pass(string What, double From, double To, float Tightest, float Usual, float Leans, float Turns, float Rolls, float Farthest, float Highest, double Before, double After, double[] Near);

    /// <summary>How near to a post somebody with a harpoon may have her.</summary>
    private static readonly double[] s_near = [30, 35, 40, 45];

    internal static readonly string[] Places = ["meadow", "clearing in a wood", "high wood close by", "hillside", "valley", "rocks"];

    /// <summary>What stands and rises round the clearing there.</summary>
    internal static FakeEarth Place(string kind, ulong seed)
    {
        WildDice dice = new(seed * 31 + 7);
        Vector3 Somewhere(double from, double to) => Vector3.Transform(Vector3.UnitZ * MathF.Sqrt((float)dice.Between(from * from, to * to)), HuntWay.Level((float)dice.Between(0, 360)));
        HuntSolid[] Wood(int many, double from, double low, double high) => [.. Enumerable.Range(0, many).Select(_ => Somewhere(from, 130) is var at ? FakeHunt.Tree(at.X, at.Z, (float)dice.Between(low, high)) : default)];
        HuntSolid Rock(int i)
        {
            var at = Vector3.Transform(Vector3.UnitZ * (float)dice.Between(42, 75), HuntWay.Level(i * 51 + (float)dice.Between(0, 25)));
            var (wide, high) = (dice.Between(4, 9), dice.Between(25, 50));
            return new("rock", new(FakeHunt.Bait.X + at.X - wide, FakeHunt.Bait.Y - 1, FakeHunt.Bait.Z + at.Z - wide), new(FakeHunt.Bait.X + at.X + wide, FakeHunt.Bait.Y + high, FakeHunt.Bait.Z + at.Z + wide));
        }
        return kind switch
        {
            "clearing in a wood" => new() { Stands = Wood(900, 30, 15, 25) },
            "high wood close by" => new() { Stands = Wood(700, 28, 22, 29) },
            "hillside" => Rises(static (x, _) => Math.Clamp((x - 34) * 0.35f, -30, 40)),
            "valley" => Rises(static (x, _) => Math.Clamp((MathF.Abs(x) - 36) * 0.6f, 0, 50)),
            "rocks" => new() { Stands = [.. Enumerable.Range(0, 7).Select(Rock)] },
            _ => new(),
        };
        static FakeEarth Rises(Func<float, float, float> land) => new((x, z) => MathF.Abs(x) < 33 ? 0 : land(x, z)) { Beyond = land };
    }

    /// <summary>One time in the air there, looked at in every step; and the longest one step of her mind took, milliseconds.</summary>
    internal static (List<Look> All, FakeHunt Hunt, double Lasts, double Slowest) Flight(string kind, ulong seed, int time, bool sentFar = true, float spread = 1)
    {
        var (hunt, _) = HuntAirTests.Up(seed, time, 1 / 30.0, Place(kind, seed), sentFar, spread, []);
        var (began, all, slowest) = (hunt.Clock, new List<Look>(), 0.0);
        var watch = new Stopwatch();
        for (var i = 0; i < 30 * 220 && hunt.Mind.Stage != HuntStage.Loose && !hunt.Mind.Over; i++)
        {
            watch.Restart();
            hunt.Step();
            slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
            if (hunt.Flown.Count == 0) continue;
            var now = hunt.Flown[^1];
            var (right, ahead) = (Vector3.Transform(Vector3.UnitX, now.Attitude), Vector3.Transform(Vector3.UnitZ, now.Attitude));
            var nose = MathF.Asin(Math.Clamp(ahead.Y, -1, 1));
            all.Add(new(hunt.Clock - began, hunt.Mind.InTheAir, now.Part, now.Feet + Vector3.Transform(DragonNumbers.Turns, now.Attitude), now.Velocity, HuntWay.YawOf(ahead),
                MathF.Asin(Math.Clamp(-right.Y / MathF.Max(MathF.Cos(nose), 0.05f), -1, 1)) * 180 / MathF.PI, nose * 180 / MathF.PI,
                hunt.Hunters.Values.Max(h => DragonPrey.Flat(h.At - now.Feet))));
        }
        Assert.Equal(HuntStage.Loose, hunt.Mind.Stage);
        return (all, hunt, hunt.Clock - began, slowest);
    }

    private static double ToAPost(Vector3 place) => ((float[])[1, -1]).Min(side => (place - new Vector3(side * HuntNumbers.PostsApart / 2, HuntNumbers.PostsHigh / 2, -HuntNumbers.PostsBehind)).Length());

    /// <summary>Her way cut into passes, and what she did on each of them.</summary>
    internal static List<Pass> Passes(IReadOnlyList<Look> all)
    {
        List<Pass> passes = [];
        List<(int From, int To)> burns = [];
        for (var i = 1; i < all.Count; i++)
        {
            if (all[i].Up == HuntUp.Burns && all[i - 1].Up != HuntUp.Burns) burns.Add((i, i));
            if (all[i].Up == HuntUp.Burns) burns[^1] = (burns[^1].From, i);
        }
        for (var k = 0; k < burns.Count; k++)
        {
            var from = k == 0 ? all.ToList().FindLastIndex(burns[0].From - 1, l => l.Up is not (HuntUp.ComesRound or HuntUp.Turns)) + 1 : burns[k - 1].To + 1;
            passes.Add(Of(k == 0 ? "into 1" : $"{k} to {k + 1}", from, burns[k].From, burns[k].To));
        }
        if (burns.Count > 0)
        {
            var from = burns[^1].To + 1;
            var to = all.ToList().FindIndex(from, l => l.Up is not (HuntUp.Turns or HuntUp.Lands or HuntUp.Burns or HuntUp.Nears) || l.Part is HuntPart.Flares or HuntPart.Stands);
            passes.Add(Of("after the last", from, to < 0 ? all.Count - 1 : to, to < 0 ? all.Count - 1 : to));
        }
        return passes;

        // Until: the end of the strip at its end, for how long she is near the posts.
        Pass Of(string what, int from, int to, int until)
        {
            const int apart = 8;
            var (tight, leans, turns, rolls, far, high) = (999f, 0f, 0f, 0f, 0f, 0f);
            List<float> circles = [];
            for (var i = from; i <= to; i++)
            {
                (leans, far, high) = (Math.Max(leans, MathF.Abs(all[i].Bank)), Math.Max(far, (all[i].Place with { Y = 0 }).Length()), Math.Max(high, all[i].Place.Y));
                if (i + apart > to) continue;
                var (a, b) = (all[i], all[i + apart]);
                var seconds = (float)(b.At - a.At);
                rolls = Math.Max(rolls, MathF.Abs(b.Bank - a.Bank) / seconds);
                var speed = ((a.Goes + b.Goes) with { Y = 0 }).Length() / 2;
                if (speed < 8) continue;
                var turned = MathF.Abs(HuntWay.Off(HuntWay.YawOf(a.Goes), HuntWay.YawOf(b.Goes))) / seconds;
                turns = Math.Max(turns, turned);
                if (turned < 6) continue;
                circles.Add(speed / (turned * MathF.PI / 180));
                tight = Math.Min(tight, circles[^1]);
            }
            circles.Sort();
            var (before, after) = (to, from);
            while (before > from && MathF.Abs(all[before - 1].Bank) < 3 && MathF.Abs(all[before - 1].Nose) < 6) before--;
            while (after < to && MathF.Abs(all[after].Bank) < 3) after++;
            var near = new double[s_near.Length];
            for (var i = from; i < until; i++)
                for (var n = 0; n < near.Length; n++)
                    if (ToAPost(all[i].Place) <= s_near[n]) near[n] += all[i + 1].At - all[i].At;
            return new(what, all[from].At, all[to].At, tight, circles.Count == 0 ? 999 : circles[circles.Count / 2], leans, turns, rolls, far, high, all[to].At - all[before].At, all[after].At - all[from].At, near);
        }
    }

    /// <summary>
    /// She turned too abruptly between her passes. Between two strips there is one great circle now, and nothing of it is sudden: at six places, both times
    /// she is up there. Where something is in her way it may be narrower, but that is one pass in eight at most: farther out than somebody can see her she doesn't fly for a wider one.
    /// </summary>
    [Theory, InlineData("meadow"), InlineData("clearing in a wood"), InlineData("high wood close by"), InlineData("hillside"), InlineData("valley"), InlineData("rocks")]
    public void FromStripToStripSheSwingsOutInOneWideCircle(string kind)
    {
        List<string> told = [];
        var (all, narrow, bad, loops) = (0, 0, 0, 0);
        // Between slopes and rocks as high as she flies there is room for a narrower one only.
        var least = kind switch { "valley" => 31.5, "rocks" => 34.5, _ => 44.5 };
        foreach (var time in (int[])[1, 2])
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var (looks, hunt, lasts, _) = Flight(kind, seed, time);
                var strips = Passes(looks).Where(p => p.What != "after the last").ToList();
                told.Add($"{time}/{seed}: {lasts:0.0} s, {strips.Count} strips; {hunt.Log.LastOrDefault(l => l.Line.Contains("she flew circles")).Line}");
                Assert.True(strips.Count == HuntNumbers.Strips[time - 1], $"{kind} {string.Join('\n', told)}\n{string.Join('\n', hunt.Log.Where(l => l.Line.StartsWith("up there")).Select(l => l.Line))}");
                // Out of the place where she hung the first time she lets herself down in front of them, and flies no round for it; only where trees or the posts of the trap stand under her she has to.
                var sinks = looks.Where(l => l.Up == HuntUp.Lands).ToList();
                var flies = sinks.Zip(sinks.Skip(1), (a, b) => ((b.Place - a.Place) with { Y = 0 }).Length()).Sum();
                if (time == 1) told.Add($"   down on a way of {flies:0} m");
                if (time == 1 && flies > 18) loops++;
                var (empty, at) = Empty(looks, hunt, hunt.Clock - lasts);
                told.Add($"   longest without anything to dodge {empty:0.0} s, until {at:0.0}");
                if (empty > HuntNumbers.TossEvery + 0.2) bad++;
                foreach (var pass in strips)
                {
                    all++;
                    told.Add($"   {pass}");
                    if (pass.Tightest < least) narrow++;
                    // In one of the narrow ones she has to lean and roll more.
                    else if (pass.Leans > 40.5f || pass.Turns > (least > 32 ? 25.5f : 28.5f) || pass.Rolls > (least > 40 ? 25.5f : 30)) bad++;
                    // One sees her come, straight and level, and after the strip she doesn't lean at once.
                    if (pass.Before < 0.95 || pass.What != "into 1" && pass.After < 1) bad++;
                }
            }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        Assert.True(bad == 0 && narrow * 8 <= all && loops <= (kind == "high wood close by" ? 2 : 1), $"{kind}: {narrow} of {all} narrower than {least} m, {bad} bad, {loops} rounds to come down\n{string.Join('\n', told)}");
    }

    /// <summary>The longest time from her rise until she hangs there in which nothing is on its way to anybody: no gob from her jaws to the ground, no fire of hers and no storm, each from its sign on.</summary>
    private static (double Longest, double Until) Empty(List<Look> looks, FakeHunt hunt, double began)
    {
        List<(double From, double To)> busy = [.. hunt.Signs.Where(s => s.At >= began && s.Sign is { Phase: DragonPhase.Sign, What: DragonDoes.Spit or DragonDoes.Rock or DragonDoes.Breath or DragonDoes.Storm }).Select(s => (s.At - began, s.At - began + s.Sign.Seconds)),
            .. looks.Where(l => l.Up is HuntUp.Burns or HuntUp.Hangs).Select(l => (l.At, l.At + 0.1))];
        var (longest, when) = (0.0, 0.0);
        // What she does as she springs up is enough for its first moments.
        var until = looks.First(l => l.Up == HuntUp.Rises).At + 3;
        var ends = looks.Last(l => l.Up is HuntUp.Hangs).At;
        foreach (var (from, to) in busy.OrderBy(b => b.From).TakeWhile(b => b.From <= ends))
        {
            if (from - until > longest) (longest, when) = (from - until, from);
            until = Math.Max(until, to);
        }
        return (longest, when);
    }

    /// <summary>
    /// The server sends her to nobody who is 202 m from her along the ground, and where Kiln could not lift that for her, to nobody at 102 m: whoever is farther away would see her vanish in the middle of her swing. So she stays nearer to
    /// each of them than that from her rise until she stands again, wherever they are in the clearing.
    /// </summary>
    [Theory, MemberData(nameof(EveryPlace))]
    public void NobodyLosesSightOfHerInASwing(string kind, float spread)
    {
        List<string> told = [];
        var worst = 0.0;
        foreach (var time in (int[])[1, 2])
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var (looks, hunt, _, _) = Flight(kind, seed, time, spread: spread);
                var far = looks.MaxBy(l => l.Away);
                worst = Math.Max(worst, far.Away);
                told.Add($"{time}/{seed}: {far.Away:0.0} m at {far.At:0.0} s, {far.Up}; {string.Join(", ", hunt.Log.Where(l => l.Line.Contains("nothing goes within")).Select(l => l.Line))}");
            }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        // The way as it is planned, and what she is off it as she flies it.
        Assert.True(worst <= 190, $"{kind}, {spread}: {worst:0.0} m\n{string.Join('\n', told)}");
    }

    /// <summary>
    /// Where the server sends her no farther than any other creature she flies small circles, but never one under 30 m, and still burns every strip. She can't be near enough to everybody all the time then, only nearer than on the great ones,
    /// and she says in the log how far she is.
    /// </summary>
    [Theory, MemberData(nameof(EveryPlace))]
    public void WhereSheIsNotSentFarSheFliesSmallerCirclesAndSaysHowFarSheIs(string kind, float spread)
    {
        List<string> told = [];
        var bad = 0;
        foreach (var time in (int[])[1, 2])
        {
            var (looks, hunt, _, _) = Flight(kind, 1, time, sentFar: false, spread: spread);
            var strips = Passes(looks).Where(p => p.What != "after the last").ToList();
            var far = looks.Max(static l => l.Away);
            told.Add($"{time}: {far:0.0} m, circles of {string.Join(" and ", strips.Select(static p => $"{p.Tightest:0.0}"))} m");
            if (strips.Count != HuntNumbers.Strips[time - 1] || strips.Any(static p => p.Tightest < 29) || far > 160 || far > 104 && !hunt.Log.Any(static l => l.Line.Contains("nothing goes within"))) bad++;
        }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        Assert.True(bad == 0, $"{kind}, {spread}: {bad} bad\n{string.Join('\n', told)}");
    }

    public static TheoryData<string, float> EveryPlace
    {
        get
        {
            TheoryData<string, float> all = [];
            foreach (var kind in Places)
                foreach (var spread in (float[])[1, Apart]) all.Add(kind, spread);
            return all;
        }
    }

    /// <summary>So much farther apart than usual they stand from one edge of the clearing to the other, 55 m.</summary>
    private const float Apart = 1.8f;

    private static string Of(FormattableString text) => FormattableString.Invariant(text);

    /// <summary>For the tables of out/dragon/rage/PASSES.md: how far she is from somebody, how wide she turns and how often, as she is planned for 200 m and for 100 m.</summary>
    [Fact]
    public void HowFarSheIsFromSomebodyIsWrittenDownForTheTables()
    {
        if (Environment.GetEnvironmentVariable("RIDERS_PASSES") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        var table = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(Places.SelectMany(kind => ((int[])[1, 2]).SelectMany(time => Enumerable.Range(1, 6).SelectMany(seed => ((bool[])[true, false]).SelectMany(sent => ((float[])[1, Apart]).Select(spread => (kind, time, seed, sent, spread)))))),
            new() { MaxDegreeOfParallelism = 6 }, one =>
        {
            var (kind, time, seed, sent, spread) = one;
            var name = Of($"{(sent ? "far" : "near")}\t{(spread > 1 ? "apart" : "together")}\t{kind}\t{time}\t{seed}");
            try
            {
                var (all, hunt, lasts, slowest) = Flight(kind, (ulong)seed, time, sent, spread);
                double Beyond(double metres) => all.Zip(all.Skip(1), (a, b) => a.Away > metres ? b.At - a.At : 0).Sum();
                var far = all.MaxBy(l => l.Away);
                table.Add(Of($"away\t{name}\t{far.Away:0.0}\t{far.At:0.0}\t{far.Up}\t{Beyond(94):0.0}\t{Beyond(102):0.0}\t{Beyond(190):0.0}\t{lasts:0.0}\t{slowest:0.0}\t{all.Count(l => l.Up == HuntUp.Burns)}"));
                foreach (var up in all.GroupBy(static l => l.Up)) table.Add(Of($"part\t{name}\t{up.Key}\t{up.Max(static l => l.Away):0.0}"));
                foreach (var p in Passes(all)) table.Add(Of($"pass\t{name}\t{p.What}\t{p.To - p.From:0.00}\t{p.Tightest:0.0}\t{p.Usual:0.0}\t{p.Leans:0.0}\t{p.Turns:0.0}\t{p.Rolls:0.0}\t{p.Farthest:0}\t{p.Highest:0}\t{p.Before:0.00}\t{p.After:0.00}"));
                foreach (var line in hunt.Log.Where(l => l.Line.StartsWith("up there"))) table.Add(Of($"log\t{name}\t{line.At:0.0}\t{line.Line}"));
                if (seed > 1) return;
                File.WriteAllLines(Path.Combine(folder, $"{(sent ? "far" : "near")}-{(spread > 1 ? "apart" : "together")}-{kind.Replace(' ', '-')}-{time}.tsv"),
                    all.Where((_, i) => i % 3 == 0).Select(l => Of($"{l.At:0.00}\t{l.Up}\t{l.Place.X:0.0}\t{l.Place.Y:0.0}\t{l.Place.Z:0.0}\t{l.Bank:0.0}\t{l.Away:0.0}")).Concat(hunt.Hunters.Values.Select(w => Of($"who\t{w.At.X:0.0}\t{w.At.Y:0.0}\t{w.At.Z:0.0}"))));
            }
            catch (Exception e) { table.Add(Of($"failed\t{name}\t{e.GetType().Name} {e.Message.Split('\n')[0]}")); }
        });
        File.WriteAllLines(Path.Combine(folder, "reach.tsv"), table.Order(StringComparer.Ordinal));
    }

    /// <summary>For the picture and the table: all of it goes into a folder, if one is named.</summary>
    [Fact]
    public void HerWaysAreWrittenDownForWhoeverDrawsThem()
    {
        if (Environment.GetEnvironmentVariable("RIDERS_PASSES") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        var table = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(Places.SelectMany(kind => ((int[])[1, 2]).SelectMany(time => Enumerable.Range(1, 6).Select(seed => (kind, time, seed)))), new() { MaxDegreeOfParallelism = 6 }, one =>
        {
            var (kind, time, seed) = one;
            var (all, hunt, lasts, slowest) = Flight(kind, (ulong)seed, time);
            var hangs = all.FirstOrDefault(l => l.Up == HuntUp.Hangs);
            var name = $"{kind}\t{time}\t{seed}";
            table.Add(Of($"flight\t{name}\t{lasts:0.0}\t{all.Count(l => l.Up == HuntUp.Burns)}\t{slowest:0.0}\t{(hangs.At > 0 ? ToAPost(hangs.Place) : -1):0.0}"));
            foreach (var p in Passes(all))
                table.Add(Of($"pass\t{name}\t{p.What}\t{p.To - p.From:0.00}\t{p.Tightest:0.0}\t{p.Usual:0.0}\t{p.Leans:0.0}\t{p.Turns:0.0}\t{p.Rolls:0.0}\t{p.Farthest:0}\t{p.Highest:0}\t{p.Before:0.00}\t{p.After:0.00}\t{string.Join('\t', p.Near.Select(static n => n.ToString("0.00", CultureInfo.InvariantCulture)))}"));
            foreach (var line in hunt.Log.Where(l => l.Line.StartsWith("up there"))) table.Add(Of($"log\t{name}\t{line.At:0.0}\t{line.Line}"));
            if (seed > 2) return;
            var rows = new StringBuilder();
            foreach (var (l, i) in all.Select((l, i) => (l, i)))
                if (i % 3 == 0) rows.AppendLine(Of($"{l.At:0.00}\t{l.Up}\t{l.Place.X:0.0}\t{l.Place.Y:0.0}\t{l.Place.Z:0.0}\t{l.Goes.X:0.0}\t{l.Goes.Y:0.0}\t{l.Goes.Z:0.0}\t{l.Bank:0.0}\t{l.Nose:0.0}"));
            foreach (var (when, sign) in hunt.Signs.Where(s => s.At >= hunt.Clock - lasts && s.Sign is { What: DragonDoes.Spit, Phase: DragonPhase.Sign }))
                rows.AppendLine(Of($"gob\t{when - hunt.Clock + lasts:0.00}\t{sign.Seconds:0.00}\t{sign.At.X:0.0}\t{sign.At.Y:0.0}\t{sign.At.Z:0.0}"));
            foreach (var who in hunt.Hunters.Values) rows.AppendLine(Of($"who\t{who.At.X:0.0}\t{who.At.Y:0.0}\t{who.At.Z:0.0}"));
            File.WriteAllText(Path.Combine(folder, $"{kind.Replace(' ', '-')}-{time}-{seed}.tsv"), rows.ToString());
        });
        File.WriteAllLines(Path.Combine(folder, "table.tsv"), table.Order(StringComparer.Ordinal));
    }
}
