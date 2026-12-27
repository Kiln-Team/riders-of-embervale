// SPDX-License-Identifier: MIT
namespace WarHorse.Tests;

/// <summary>
/// Two animals that don't exist and are at home in the water: a tub, which floats high and steady and whose rider fights from it, and an eel, which lies low, is faster
/// and tires when it strokes hard. On land both only trot and canter.
/// </summary>
internal static class Paddlers
{
    internal const string Boat = "tub", Diver = "eel";

    private static string Text(string key, int order, string water, string handling, string swims) => $$$$"""
        {
         "format": 1, "key": "{{{{key}}}}", "like": "horse", "order": {{{{order}}}}, "words": "any",
         "coats": [{"key": "{{{{key}}}}-moss", "model": "models/{{{{key}}}}"}],
         "names": {"graph": "{{{{key}}}}-moves"},
         "creature": {"title": "Paddler", "tame": "{{{{key}}}}", "wild": "wild-{{{{key}}}}", "pet": "{{{{key}}}}-"},
         "parts": {"armour": false, "herds": false, "swims": {{{{swims}}}}},
         "gaits": {
          "walk": {"speed": 1.8},
          "trot": {"speed": 3.4, "from": 2.9, "until": 2.3, "also": {"slow": {"speed": 2.3}, "fast": {"speed": 4.2}}},
          "canter": {"speed": 5.2, "from": 4.3, "until": 3.8, "other_lead": false, "also": {"slow": {"speed": 3.8}, "fast": {"speed": 6}}},
          "gallop": false
         },
         "missing": {"gallop": "canter", "stop": "stop_short"},
         "turns": {"rate": [[0, 75], [1.8, 55], [5.2, 45]], "lean": [[0, 0], [5.2, 6]], "sink": [[0, 0], [5.2, 0.03]]},
         "water": {{{{water}}}},
         "handling": {"rate_ease": [0.2, 0.2, 0.25], "hard_stop_from": 4, "long_stop_from": 5, "leap_from": 2.5, "water": {{{{handling}}}}}
        }
        """;

    private static readonly Dictionary<string, string> Files = new()
    {
        [Boat] = Text(Boat, 60, """{"floats": 0.6, "speed": 7}""", """{"wet_from": 0.1, "wades_from": 0.3, "wades_until": 0.2, "swims_until": 0.45, "push": 5, "brakes": [0.8, 0.07]}""",
            """{"sprint": 13, "sprint_push": 8, "turn_costs": 0.1, "breath": [0, 0], "steady": true, "aims": true, "turns": [[0, 80, 0.2], [7, 65, 0.25], [13, 45, 0.3]]}"""),
        [Diver] = Text(Diver, 61, """{"floats": 1.3, "speed": 8}""", """{"wet_from": 0.2, "wades_from": 0.6, "wades_until": 0.5, "swims_until": 1.0, "push": 6, "brakes": [0.8, 0.07]}""",
            """{"sprint": 15, "sprint_push": 9, "turn_costs": 0.14, "breath": [0, 0.5], "splash": {"effect": "air-splash", "lasts": 1.4}, "turns": [[0, 100, 0.18], [8, 80, 0.22], [15, 55, 0.3]], "clips": {"fast": "swim_fast", "dive": "dive"}, "dive": {"speed": 6, "sprint": 9, "climb": 3, "depth": 12, "air": 20, "air_back": 5}}"""),
    };

    /// <summary>Both are among the mod's animals until the answer is disposed of.</summary>
    internal static IDisposable Live() => Mounts.With((Boat, Files[Boat]), (Diver, Files[Diver]));

    internal static Mount Of(string key) => Mounts.Find(key) ?? throw new InvalidOperationException($"no {key}: {string.Join("; ", Mounts.Faults)}");
    internal static string Coat(string key) => $"{key}-moss";
}
