// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Runs <see cref="HillsBench"/> across all profiles, four animals and four gaits, and verifies bench sanity invariants.</summary>
public sealed class HillsBenchTests
{
    [Fact]
    public void LevelGroundHasZeroSuspensionDisturbance()
    {
        var level = HillsBench.AllProfiles().Single(p => p.Name == "level");
        foreach (var animal in HillsBench.Animals())
        {
            var (sum, _) = HillsBench.Run(level, animal, HillsBench.BenchGait.Gallop);
            Assert.True(sum.PeakSeatAy < 1e-4, $"{animal.Key} level PeakSeatAy={sum.PeakSeatAy}");
            Assert.True(sum.PeakTiltDeg < 1e-4, $"{animal.Key} level PeakTiltDeg={sum.PeakTiltDeg}");
            Assert.True(sum.MaxHoofOffM < 1e-4, $"{animal.Key} level MaxHoofOffM={sum.MaxHoofOffM}");
            Assert.False(sum.StoppedDead);
        }
    }

    [Fact]
    public void NativeStepMovesTheColliderUpWithoutAcceleratingForward()
    {
        var step = HillsBench.AllProfiles().Single(p => p.Name == "step-0.5m");
        var horse = HillsBench.Animals().First();
        foreach (var gait in Enum.GetValues<HillsBench.BenchGait>())
        {
            var (_, trace) = HillsBench.Run(step, horse, gait);
            var crossing = trace.MaxBy(s => s.Speed3D);
            Assert.True(crossing.Speed3D > crossing.Speed2D + 1);
            Assert.All(trace, s => Assert.True(s.Speed2D <= s.Pace + 0.001));
            Assert.DoesNotContain(trace, s => s.Airborne);
            Assert.True(trace[^1].Z > step.MeasureTo);
        }
    }

    [Fact]
    public void VerifiedLedgeUsesAShortArcAndResumesItsStride()
    {
        var step = HillsBench.AllProfiles().Single(p => p.Name == "step-1.0m");
        foreach (var animal in HillsBench.Animals())
        foreach (var gait in Enum.GetValues<HillsBench.BenchGait>())
        {
            var (sum, trace) = HillsBench.Run(step, animal, gait);
            if (animal.Mount.Path.HopMax < 1)
            {
                Assert.DoesNotContain(trace, s => s.Airborne);
                Assert.True(trace[^1].Z < 24 && trace[^1].Pace < 0.1 && !sum.StoppedDead, sum.ToString());
                continue;
            }
            Assert.True(trace[^1].Z > step.MeasureTo, sum.ToString());
            Assert.Contains(trace, s => s.Airborne);
            Assert.InRange(trace.Max(s => s.ServerY), 1.20, 1.30);
            Assert.InRange(trace.Max(s => s.DrawnY), 1.15, 1.30);
            Assert.Equal(0, sum.LandedEvents);
            Assert.True(sum.PeakSeatAy < 100 && sum.PeakCamAy < 120, sum.ToString());
            if (gait == HillsBench.BenchGait.Gallop)
            {
                var repeated = HillsBench.Run(step, animal, gait, new() { ServerEveryFrames = 2 }).Summary;
                Assert.True(repeated.PeakSeatAy < 140 && repeated.PeakCamAy < 140, repeated.ToString());
            }
        }
    }

    [Fact]
    public void FullBenchReport()
    {
        var profiles = HillsBench.AllProfiles();
        var animals = HillsBench.Animals();
        List<HillsBench.BenchSummary> all = [];
        foreach (var profile in profiles)
            foreach (var animal in animals)
                foreach (var gait in Enum.GetValues<HillsBench.BenchGait>())
                    all.Add(HillsBench.Run(profile, animal, gait).Summary);

        // Primary table: horse at gallop across every profile, plus leopard/scorpion/turtle on key profiles.
        var headline = all.Where(r =>
            r.Animal == "horse" && r.Gait == HillsBench.BenchGait.Gallop
            || r.Profile is "up-20" or "down-20" or "sharp-crest" or "bumps-short" or "step-1.0m" && r.Gait == HillsBench.BenchGait.Gallop
            || r.Profile.StartsWith("dune-kw-", StringComparison.Ordinal) && r.Gait == HillsBench.BenchGait.Gallop);

        var sb = new StringBuilder();
        sb.AppendLine("=== HILLS BENCH (HEADLINE) ===");
        sb.Append(HillsBench.FormatTable(headline));

        // Replication modes (30 Hz repeated, 30 Hz interpolated), 100 ms catch-up gap, and no-cells fallback
        sb.AppendLine("=== REPLICATION, 100MS GAP & NO-CELLS (GALLOP) ===");
        List<HillsBench.BenchSummary> modes = [];
        (string Tag, HillsBench.ServerMoverConfig Cfg)[] cfgs =
        [
            ("30hz-rep", new() { ServerEveryFrames = 2, InterpolateReplication = false }),
            ("30hz-interp", new() { ServerEveryFrames = 2, InterpolateReplication = true }),
            ("gap-100ms", new() { GapAtZ = 33.0, GapDurationSeconds = 0.10 }),
            ("no-cells", new() { ClientCellsAvailable = false }),
        ];
        foreach (var pname in (string[])["bumps-short", "sharp-crest"])
        {
            var p = profiles.Single(x => x.Name == pname);
            foreach (var (tag, cfg) in cfgs)
                foreach (var a in animals.Where(x => x.Key is "horse" or "leopard"))
                    modes.Add(HillsBench.Run(p, a, HillsBench.BenchGait.Gallop, cfg).Summary with { Profile = $"{pname}[{tag}]" });
        }
        sb.Append(HillsBench.FormatTable(modes));

        // Gait breakdown for horse + alias check for scorpion/turtle
        sb.AppendLine("=== GAITS & ALIASES ===");
        sb.Append(HillsBench.FormatTable(all.Where(r =>
            r.Animal == "horse" && r.Profile is "level" or "up-20" or "down-20" or "hump-2m" or "sharp-crest" or "bumps-short" or "step-0.5m" or "step-1.0m"
            || r.Animal is "scorpion" or "turtle" && r.Profile is "level" or "bumps-short")));

        sb.AppendLine("=== STEP CROSSINGS (MAX OVER THE RUN) ===");
        sb.AppendLine("| Profile | Animal | Gait | Pace | Horizontal | 3D | Server Y | Drawn Y |");
        sb.AppendLine("|---|---|---|---:|---:|---:|---:|---:|");
        foreach (var p in profiles.Where(p => p.Name.StartsWith("step-", StringComparison.Ordinal)))
        foreach (var a in animals)
        foreach (var gait in Enum.GetValues<HillsBench.BenchGait>())
        {
            var (_, run) = HillsBench.Run(p, a, gait);
            sb.AppendLine(CultureInfo.InvariantCulture, $"| {p.Name} | {a.Key} | {gait} | {run.Max(s => s.Pace):F2} | {run.Max(s => s.Speed2D):F2} | {run.Max(s => s.Speed3D):F2} | {run.Max(s => s.ServerY):F2} | {run.Max(s => s.DrawnY):F2} |");
        }

        sb.AppendLine("=== RIGID FEET ON SHORT BUMPS (GALLOP) ===");
        sb.AppendLine("| Animal | Any gap or clip over 5 cm | Either unavoidable at sampled contacts |");
        sb.AppendLine("|---|---:|---:|");
        foreach (var a in animals.Where(a => !a.HasSolver))
        {
            var bumps = profiles.Single(p => p.Name == "bumps-short");
            var (_, run) = HillsBench.Run(bumps, a, HillsBench.BenchGait.Gallop);
            var frames = run.Where(s => s.Z >= bumps.MeasureFrom && s.Z <= bumps.MeasureTo).ToArray();
            var missed = frames.Count(s => Math.Max(s.MaxHoofClipM, s.MaxHoofOffM) > 0.05);
            var rows = a.Feet.Select(p => p.Ahead).Distinct().Order().ToArray();
            var impossible = frames.Count(s =>
            {
                // A middle contact on a straight line interpolates its two neighbors.
                // If all three fit within 5 cm the two heights can differ by at most 10 cm.
                var heights = rows.Select(z => bumps.HeightAt(s.Z + z * Math.Cos(s.TiltDeg * Math.PI / 180))).ToArray();
                for (var i = 0; i < rows.Length; i++)
                for (var j = i + 1; j < rows.Length; j++)
                for (var k = j + 1; k < rows.Length; k++)
                {
                    var u = (rows[j] - rows[i]) / (rows[k] - rows[i]);
                    if (Math.Abs(heights[j] - ((1 - u) * heights[i] + u * heights[k])) > 0.10) return true;
                }
                return false;
            });
            sb.AppendLine(CultureInfo.InvariantCulture, $"| {a.Key} | {100d * missed / frames.Length:F1}% | {100d * impossible / frames.Length:F1}% |");
        }

        // 2D auto-pathing and straight-line follower surrogate scenarios
        sb.AppendLine("=== 2D AUTO-PATHING & STRAIGHT-LINE FOLLOWER SURROGATE ===");
        List<HillsBench.PathSummary> paths = [];
        foreach (var sc in HillsBench.PathScenarios())
            foreach (var a in animals)
                paths.Add(HillsBench.RunPath(sc, a));
        sb.Append(HillsBench.FormatPathTable(paths));

        var report = sb.ToString();
        TestContext.Current.TestOutputHelper?.WriteLine(report);
        foreach (var line in report.Split('\n'))
            if (line.Length > 0) Console.Error.WriteLine("part bench " + line.TrimEnd('\r'));

        if (Environment.GetEnvironmentVariable("HILLS_BENCH_OUT") is { Length: > 0 } outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            var full = new StringBuilder(report);
            full.AppendLine("=== ALL COMBINATIONS ===");
            full.Append(HillsBench.FormatTable(all));
            File.WriteAllText(outPath, full.ToString());
        }

        Assert.NotEmpty(all);
    }
}
