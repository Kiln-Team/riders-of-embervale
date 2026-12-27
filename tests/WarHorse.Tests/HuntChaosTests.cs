// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her second time in the air, with her dive, among rocks that stand anywhere, and with hunters who die, leave, go home or come back, blows that are too much for her, and a server that stands still: every flight ends.</summary>
public sealed class HuntChaosTests
{
    /// <summary>How many flights. By hand, for a table of numbers: 480 (out/dragon/dive2/NOTES.md).</summary>
    private const int Flights = 120;

    private sealed record Flight(int Number, int Kind, double Lasts, string Ends, bool Dived, Dictionary<string, int> Through, string Told);

    [Fact]
    public void EveryFlightEndsWhateverStandsThereAndWhoeverLeaves()
    {
        ConcurrentBag<Flight> all = [];
        Parallel.For(0, Flights, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n => all.Add(Flies(n)));
        string Of(Func<Flight, bool> which) => $"{all.Count(which)}";
        var through = all.SelectMany(f => f.Through).GroupBy(t => t.Key).Select(g => $"{g.Key} {g.Count()} flights, {g.Sum(t => t.Value)} steps");
        var told = $"{all.Count} flights: {Of(f => f.Dived)} with a dive, the longest {all.Max(f => f.Lasts):0} s, {Of(f => f.Through.Count > 0)} through a rock ({string.Join("; ", through)})\n"
            + string.Join('\n', all.Where(f => f.Ends != "" || f.Through.Keys.Any(k => k is nameof(HuntUp.Soars) or nameof(HuntUp.Dives))).OrderBy(f => f.Number).Select(f => $"{f.Number} kind {f.Kind}, {f.Lasts:0} s: {f.Ends} {string.Join(' ', f.Through)} {f.Told}"));
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(all.All(f => f.Ends == ""), told);
        // Where she goes up for her dive, and where she comes down, nothing stands.
        Assert.True(all.Count(f => f.Through.Keys.Any(k => k is nameof(HuntUp.Soars) or nameof(HuntUp.Dives))) <= Flights / 60, told);
    }

    private static Flight Flies(int n)
    {
        var dice = new Random(1000 + n);
        var (step, kind) = (n % 5 == 4 ? 0.1 : 1 / 30.0, n % 12);
        var stand = new List<HuntSolid>();
        for (var i = dice.Next(0, 13); i > 0; i--)
        {
            var (far, yaw) = (14 + 56 * dice.NextDouble(), dice.NextDouble() * Math.Tau);
            var (x, z, w, d, high) = (far * Math.Sin(yaw), far * Math.Cos(yaw), 0.5 + 5 * dice.NextDouble(), 0.5 + 5 * dice.NextDouble(), dice.Next(3) == 0 ? 60 : 8 + 40 * dice.NextDouble());
            stand.Add(new("rock", new(FakeHunt.Bait.X + x - w, FakeHunt.Bait.Y - 1, FakeHunt.Bait.Z + z - d), new(FakeHunt.Bait.X + x + w, FakeHunt.Bait.Y + high, FakeHunt.Bait.Z + z + d)));
        }
        Dictionary<string, int> through = [];
        FakeHunt hunt;
        try { hunt = HuntAirTests.Up((ulong)(n + 1), 2, step, new() { Stands = [.. stand] }).Hunt; }
        catch (Exception e) { return new(n, kind, 0, "never went up: " + e.Message.Split('\n')[0], false, through, ""); }
        var (began, happens, happened, back) = (hunt.Clock, kind == 0 ? 1e9 : dice.NextDouble() * 60, false, 1e9);
        var was = hunt.Hunters.ToDictionary(h => h.Key, h => h.Value);
        try
        {
            while (!hunt.Mind.Over && hunt.Mind.Stage == HuntStage.Up && hunt.Clock - began < 200)
            {
                if (!happened && hunt.Clock - began >= happens)
                {
                    happened = true;
                    foreach (var (who, v) in hunt.Hunters.ToList())
                        hunt.Hunters[who] = kind switch
                        {
                            1 or 4 => v with { Up = false },
                            2 => v with { At = new(150, 0, 150) },
                            3 => v with { AtBase = true },
                            5 => v with { At = Vector3.Normalize(v.At with { Y = 0 } + new Vector3(0.1f, 0, 0)) * dice.Next(60, 95) },
                            8 => v with { Flies = true, At = v.At + Vector3.UnitY * 20 },
                            10 => v with { Open = 0 },
                            _ => v,
                        };
                    if (kind == 4) back = hunt.Clock + 8;
                    if (kind == 6) hunt.Hangs(4);
                    if (kind == 7) hunt.Hit(FakeHunt.Ada, 1);
                    if (kind == 9) hunt.Hit(FakeHunt.Ada, 0.035);
                    if (kind == 11) hunt.Hunters.Clear();
                }
                if (hunt.Clock >= back)
                {
                    back = 1e9;
                    foreach (var (who, v) in was) hunt.Hunters[who] = v;
                }
                hunt.Step();
                // Down, or out of there: she stands on her feet or falls.
                if (hunt.Mind.InTheAir is HuntUp.Lands or HuntUp.Falls or HuntUp.None or HuntUp.Stuck or HuntUp.BreaksOut) continue;
                var body = hunt.Feet + Vector3.UnitY * DragonNumbers.Turns.Y;
                foreach (var s in stand)
                {
                    if (s.Max.Y - FakeHunt.Bait.Y < body.Y - 1.5) continue;
                    var (x, z) = (FakeHunt.Bait.X + body.X, FakeHunt.Bait.Z + body.Z);
                    if (Math.Pow(Math.Max(Math.Max(s.Min.X - x, x - s.Max.X), 0), 2) + Math.Pow(Math.Max(Math.Max(s.Min.Z - z, z - s.Max.Z), 0), 2) < 1)
                        through[$"{hunt.Mind.InTheAir}"] = through.GetValueOrDefault($"{hunt.Mind.InTheAir}") + 1;
                }
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return new(n, kind, hunt.Clock - began, $"{e.GetType().Name} {e.Message.Split('\n')[0]}", false, through, ""); }
        var ends = hunt.Mind.Over || hunt.Mind.Stage != HuntStage.Up ? "" : $"still {hunt.Mind.InTheAir} after {hunt.Clock - began:0} s";
        // Whatever happens to her on the way: she never goes on fighting without having charged herself up.
        if (hunt.Mind.Stage == HuntStage.Loose && hunt.Signs.Count(s => s.Sign is { What: DragonDoes.Charges, Phase: DragonPhase.Now }) != 1) ends = "never charged herself up";
        return new(n, kind, hunt.Clock - began, ends, hunt.Signs.Any(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now }), through, ends == "" ? "" : string.Join(" | ", hunt.Log.TakeLast(3).Select(l => l.Line)));
    }
}
