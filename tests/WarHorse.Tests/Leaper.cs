// SPDX-License-Identifier: MIT
namespace WarHorse.Tests;

/// <summary>An animal made up for the leap: like the horse in all else, so that what differs is the leap's doing.</summary>
internal static class Leaper
{
    internal const string Key = "leaper", Coat = "dune";

    internal const string Leaps = """
        {"tap": 0.2, "full": 1.2, "height": [2, 10], "ahead": 9, "again": 2, "stamina": 0.25, "gathers_at": 0.6, "unhurt": "any", "hard_from": 6,
         "clips": {"gathers": "gather", "springs": "spring", "flies": "fly", "lands_soft": "soft", "lands_hard": "hard"}}
        """;

    /// <summary>The same leap with landings of their own for one that stands, one that brakes and one that runs on.</summary>
    internal static readonly string Lands = Leaps.Replace("\"lands_hard\": \"hard\"}", """
        "lands_hard": "hard", "lands_running": "run"},
         "lands": {"goes_on": 0.6, "brakes": {"state": "brake", "clips": ["brake_slow", "brake_fast"], "speeds": [4, 10], "from": 3, "stops": [0.1, 0.7]}}
        """);

    /// <summary>And one that gathers itself in every gait but the walk and springs out of its stride, with two clips for a canter and a gallop.</summary>
    internal static readonly string Running = Leaps.Replace("\"gathers_at\": 0.6", """
        "gathers_at": 0.8,
         "running": {"looks": {"trot": {"stays": "low_trot", "begins": "low_to_trot", "out": "trot_on"}, "canter": {"stays": "low_canter", "begins": "low_to_canter", "out": "canter_on"}, "gallop": {"stays": "low_gallop", "begins": "low_to_gallop", "out": "gallop_on"}},
          "springs": ["spring_1", "spring_2"]}
        """);

    /// <summary>The same on an animal whose gaits lie in one state: they are there gathered as well, and a number says so.</summary>
    internal static readonly string RunsLow = """
        {"format": 1, "key": "leaper", "like": "horse", "order": 60, "words": "any", "coats": [{"key": "dune", "model": "models/leaper"}],
         "gaits": {"canter": {"other_lead": false}, "gallop": {"other_lead": false}}, "parts": {"armour": false, "herds": false, "leaps": LEAPS},
         "made": {"seconds": {"gather": 1.2, "spring": 0.3, "fly": 1, "soft": 0.5, "hard": 1, "spring_1": 0.5, "spring_2": 0.7}STEPSPRINGS}}
        """.Replace("LEAPS", Leaps.Replace("\"gathers_at\": 0.6", "\"gathers_at\": 0.8, \"running\": {\"springs\": [\"spring_1\", \"spring_2\"]}"));
    internal static string InStep(bool step = true) => RunsLow.Replace("STEP", step ? ", \"in_step\": {\"strides\": 4}" : "").Replace("SPRINGS", Springs);

    /// <summary>A blow that comes with the leap, for the tests that give it one.</summary>
    internal const string Pounce = """
        [{"name": "pounce", "after": "leap", "falls": {"per_metre": 0.1, "most": 1.8}, "clip": "pounce", "hits_at": 0.1, "ahead": 1.5, "radius": 2.5, "height": 2, "strength": 1, "reaction": "Heavy", "push": 50, "again": 3, "stamina": 0.2, "speed": 3}]
        """;

    /// <summary>What its maker says of the two springs; only with the leap that shows them, for a file says nothing that nobody reads.</summary>
    private const string Springs = """
        , "springs": {"spring_1": {"takeoff": 0.067, "begins": {"canter": 0.5, "gallop": 0.5}}, "spring_2": {"takeoff": 0.2, "begins": {"canter": 0.95, "gallop": 0.95}}}
        """;

    internal static string Text(string leaps = Leaps, string? moves = null, string? rider = null) => """
        {"format": 1, "key": "leaper", "like": "horse", "order": 60, "words": "any", "coats": [{"key": "dune", "model": "models/leaper"}],
         RIDER"parts": {"armour": false, "herds": false, "leaps": LEAPSMOVES},
         "made": {"seconds": {"gather": 1.2, "spring": 0.3, "fly": 1, "soft": 0.5, "hard": 1, "land_run": 0.6667, "run": 0.6667, "brake_slow": 1.4, "brake_fast": 1.4, "spring_1": 0.5, "spring_2": 0.7CLIPS}SPRINGS}}
        """.Replace("SPRINGS", leaps.Contains("\"running\"", StringComparison.Ordinal) ? Springs : "").Replace("RIDER", rider is null ? "" : $"\"rider\": {rider}, ").Replace("MOVES", moves is null ? "" : $", \"moves\": {moves}").Replace("CLIPS", moves is null ? "" : ", \"pounce\": 0.8").Replace("LEAPS", leaps);

    /// <summary>It is one of the mod's animals until the answer is disposed of.</summary>
    internal static IDisposable Lives(string leaps = Leaps, string? moves = null, string? rider = null) => Mounts.With(Key, Text(leaps, moves, rider));

    internal static Leaps Numbers => Mounts.Find(Key)?.Leaps ?? throw new InvalidOperationException($"no leaper: {string.Join("; ", Mounts.Faults)}");
}
