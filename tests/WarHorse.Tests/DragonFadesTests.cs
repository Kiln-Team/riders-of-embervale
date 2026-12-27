// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// How fast each of her states fades in. Kiln's cook puts them into groups of 34, in the order they stand in the block. Within its group a state fades in as its `blendIn` says; all groups together have only 34 ways in, and where
/// there are more the two nearest times share the longer one. So one new state in the middle changes fades that have nothing to do with it: the four of the new rage would have moved 22, some of them of the flight that is accepted.
/// art/dragon/game.py (`placed`) keeps the order in which none does.
/// </summary>
public sealed class DragonFadesTests
{
    private const int Most = 34;
    private static readonly string[] s_curves = ["Linear", "SmoothStep"];
    /// <summary>Those that made room for new ones. They fade in half a second wherever they stand, and nothing of what now stands in another group comes after them.</summary>
    private static readonly string[] s_moved = ["plunge_fire_in", "plunge_fire_out", "plunge_in_right"];

    private sealed record State(string Name, double In, string Curve, bool Sync);
    private readonly record struct Fade(int Group, double Own, double Other)
    {
        /// <summary>Seconds this one takes to fade in out of that one.</summary>
        internal double After(Fade from) => from.Group == Group ? Own : Other;
    }

    private static JsonElement Read(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path]))).RootElement;
    private static JsonElement Hers => Read("blocks", "dragon.animations.json").GetProperty("animations").GetProperty("dragon-moves");

    /// <summary>Her states in the cook's order: the three the engine asks for, the block's own, and those of the engine the block doesn't name, which show the first.</summary>
    private static List<State> States(JsonElement hers)
    {
        static State Of(string name, JsonElement row) => new(name, row.GetProperty("blendIn").GetDouble(), row.TryGetProperty("blendCurve", out var curve) ? curve.GetString()! : "Linear", row.TryGetProperty("sync", out var sync) && sync.GetBoolean());
        return [Of("Idle", hers.GetProperty("idle")), Of("Walk", hers.GetProperty("walk")), Of("Run", hers.GetProperty("run")), .. hers.GetProperty("states").EnumerateObject().Select(static s => Of(s.Name, s.Value)),
            .. ((string[])["IdleCombat", "Fall", "Stagger", "Stun", "Dead"]).Select(name => Of(name, hers.GetProperty("idle")))];
    }

    /// <summary>Kiln's rule (anicook/graphgen.py, ways_into).</summary>
    private static Dictionary<string, Fade> Fades(IReadOnlyList<State> states)
    {
        List<SortedDictionary<(double In, int Curve), List<State>>> groups = [];
        foreach (var part in (State[][])[[.. states.Where(static s => !s.Sync)], [.. states.Where(static s => s.Sync)]])
            foreach (var chunk in part.Chunk(Most))
            {
                SortedDictionary<(double, int), List<State>> ways = [];
                foreach (var state in chunk)
                {
                    var key = (state.In, Array.IndexOf(s_curves, state.Curve));
                    if (!ways.TryGetValue(key, out var those)) ways[key] = those = [];
                    those.Add(state);
                }
                groups.Add(ways);
            }
        while (groups.Sum(static g => g.Count) > Most)
        {
            var (_, _, at, from, to) = groups.SelectMany((ways, i) =>
            {
                var keys = ways.Keys.ToArray();
                return keys.SelectMany((a, n) => keys.Skip(n + 1).Select(b => (Costs: b.In - ways[a].Min(static s => s.In), Bends: a.Curve != b.Curve, Group: i, From: a, To: b)));
            }).Min();
            groups[at][to].InsertRange(0, groups[at][from]);
            groups[at].Remove(from);
        }
        return groups.SelectMany(static (ways, i) => ways.SelectMany(way => way.Value.Select(s => (s.Name, Fade: new Fade(i, s.In, way.Key.In))))).ToDictionary(static x => x.Name, static x => x.Fade);
    }

    /// <summary>What the last cook wrote about her states that fade in more slowly out of another group: the rule here says the same of every one of them, so it is Kiln's.</summary>
    [Fact]
    public void TheRuleIsTheOneOfKilnsCook()
    {
        var graph = Read("assets", "cooked", "dragon-moves.graph.json");
        var known = States(Hers).ToDictionary(static s => s.Name);
        var cooked = graph.GetProperty("states").EnumerateObject().Select(static s => s.Name).ToArray();
        Assert.All(cooked, name => Assert.True(known.ContainsKey(name), name));
        Dictionary<string, (double, double)> said = [];
        foreach (var note in graph.GetProperty("warnings").EnumerateArray().Select(static w => w.GetString()!).Where(static w => w.Contains(": from another group of states it fades in over ", StringComparison.Ordinal)))
        {
            var (names, times) = (note[6..note.IndexOf(": from", StringComparison.Ordinal)], note[note.IndexOf(" over ", StringComparison.Ordinal)..].Split(' ', StringSplitOptions.RemoveEmptyEntries));
            var not = Array.IndexOf(times, "not");
            foreach (var name in names.Split(", ")) said[name] = (double.Parse(times[not + 1], CultureInfo.InvariantCulture), double.Parse(times[1], CultureInfo.InvariantCulture));
        }
        Assert.True(said.Count > 150, $"{said.Count}");
        var ours = Fades([.. cooked.Select(name => known[name])]).Where(static f => f.Value.Own != f.Value.Other).ToDictionary(static f => f.Key, static f => (f.Value.Own, f.Value.Other));
        Assert.Equal(said.OrderBy(static s => s.Key, StringComparer.Ordinal), ours.OrderBy(static s => s.Key, StringComparer.Ordinal));
    }

    /// <summary>Out of every state into every other one she fades as long as on 12-27, before the new legs (DragonFades.txt): of all that was there not a single one is another.</summary>
    [Fact]
    public void NoFadeThatWasThereIsAnotherNow()
    {
        var was = File.ReadLines(Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "DragonFades.txt")).Where(static l => l.Length > 0 && l[0] != '#').Select(static l => l.Split(' '))
            .ToDictionary(static l => l[0], static l => new Fade(int.Parse(l[1], CultureInfo.InvariantCulture), double.Parse(l[2], CultureInfo.InvariantCulture), double.Parse(l[3], CultureInfo.InvariantCulture)));
        Assert.Equal(347, was.Count);
        var now = Fades(States(Hers));
        Assert.All(was.Keys, name => Assert.True(now.ContainsKey(name), $"{name} is gone"));
        var goes = Joins();
        Assert.True(goes.Count > 250, $"{goes.Count}");
        List<string> others = [];
        foreach (var (from, a) in was)
            foreach (var (to, b) in was)
                if (from != to && b.After(a) != now[to].After(now[from]) && (!s_moved.Contains(from) || goes.Contains((from, to)))) others.Add($"{from} to {to}: {b.After(a)} s, now {now[to].After(now[from])}");
        Assert.True(others.Count == 0, $"{others.Count}: {string.Join("; ", others.Take(12))}");
    }

    /// <summary>`rage_land` ends as her foot strikes the ground, and `rage_charge_land` begins there: one movement in two clips. A longer fade would smear the blow.</summary>
    [Fact]
    public void TheChargeGoesOnWhereHerFootStrikes()
    {
        var now = Fades(States(Hers));
        Assert.Equal(now.ContainsKey("rage_land"), now.ContainsKey("rage_charge_land"));
        if (now.TryGetValue("rage_land", out var lands)) Assert.InRange(now["rage_charge_land"].After(lands), 0, 0.05);
    }

    /// <summary>What comes after what, as the table of her clips says it.</summary>
    private static HashSet<(string From, string To)> Joins()
    {
        static IEnumerable<string> Names(JsonElement row, string key) => !row.TryGetProperty(key, out var of) ? [] : of.ValueKind == JsonValueKind.Array ? of.EnumerateArray().Select(static n => n.GetString()!) : [of.GetString()!];
        var table = Read("models", "dragon-flight.json");
        return [.. ((string[])["states", "links"]).SelectMany(section => table.GetProperty(section).EnumerateObject()).SelectMany(static row =>
            Names(row.Value, "from").Select(from => (from, row.Name)).Concat(Names(row.Value, "to").Select(to => (row.Name, to))))];
    }
}
