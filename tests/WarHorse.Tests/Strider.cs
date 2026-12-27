// SPDX-License-Identifier: MIT
namespace WarHorse.Tests;

/// <summary>
/// An animal that doesn't exist, as unlike a horse as the mod allows: whatever still takes a horse for granted shows with it. It has no gallop and no other lead, stops in one
/// way only, turns slowly and floats where a horse's knees are wet. It is low and broad and has six legs, and nobody gets off over its back end. It strikes with claws and has nothing
/// to kick with, digs in place of grazing, clicks and hisses, and its rider sits in a way of their own. In the wild there are one or two of them in marshes; they never shy, and throw nobody off.
/// </summary>
internal static class Strider
{
    internal const string Key = "strider", Coat = "reed";

    internal const string Text = """
        {
         "format": 1,
         "key": "strider",
         "like": "horse",
         "order": 50,
         "words": "any",
         "coats": [{"key": "reed", "model": "models/strider"}, {"key": "dusk", "model": "models/strider_dusk"}],
         "names": {"graph": "strider-moves"},
         "creature": {"title": "Strider", "tame": "strider", "wild": "wild-strider", "pet": "strider-", "follows": 3, "runs": 8},
         "gifts": {"speed": [0.9, 1.1], "health": [0.5, 2]},
         "parts": {
          "armour": false,
          "herds": {
           "map": "strider",
           "size": [1, 2],
           "chance": 0.5,
           "likes": {"Grassland": false, "Steppes": false, "Deepforest": false, "AncientLand": false, "ColdHeights": false, "Wetland": 1, "Desert": 0.5},
           "avoids": ["village", "dungeon"],
           "ground": [4095370049],
           "room": {"needs": 1.2, "reaches": 1.7, "apart": 3.5, "clear": 2.4, "clear_running": 2.2},
           "browses": 0.6,
           "turns": 60,
           "nerves": {"notices": 25, "falls": 0.1},
           "flees": [20, 30],
           "tamed": {"food": [[77, 1], [78, 2]], "comes_to": 2.3, "offers_within": 3, "offers_at": [0.2, 1, 1.4], "meals": [1, 1, 2, 2, 3], "nervous": [0.8, 0.8, 0.9, 0.9, 1]},
           "bucks": false,
           "acts": {"graze": ["idle_dig"], "browse": false, "look": "idle_yawn", "winded": false, "uneasy": "raises_claws", "aside": false, "startle": false, "shake": false, "eat": {"clip": "takes_meal", "takes": 0.7}}
          }
         },
         "gaits": {
          "walk": {"speed": 1.8},
          "trot": {"speed": 3.4, "from": 2.9, "until": 2.3, "also": {"slow": {"speed": 2.3}, "fast": {"speed": 4.2}}},
          "canter": {"speed": 5.2, "from": 4.3, "until": 3.8, "other_lead": false, "also": {"slow": {"speed": 3.8}, "fast": {"speed": 6}}},
          "gallop": false
         },
         "missing": {"gallop": "canter", "stop": "stop_short"},
         "turns": {"rate": [[0, 75], [1.8, 55], [5.2, 45]], "lean": [[0, 0], [5.2, 6]], "sink": [[0, 0], [5.2, 0.03]]},
         "water": {"floats": 0.9, "speed": 4.5, "rate": 60},
         "skeleton": {"legs": [{"key": "l1"}, {"key": "r1"}, {"key": "l2"}, {"key": "r2"}, {"key": "l3"}, {"key": "r3"}]},
         "seat": {"place": [0, 0.9, -0.1]},
         "mounting": {
          "outline": [[0.5, 1.5], [1.1, 0.8], [1.1, -0.9], [0.5, -1.4], [-0.5, -1.4], [-1.1, -0.9], [-1.1, 0.8], [-0.5, 1.5]],
          "walk": {"ups": [{"name": "0", "metres": 0, "seconds": 0.28, "steps": [0.13, 0.26]}, {"name": "3", "metres": 1.8, "seconds": 0.68, "steps": [0.32, 0.64]}, {"name": "5", "metres": 3.8, "seconds": 1.12, "steps": [0.3, 0.7, 1.08]}]},
          "up": {"stand": [-1.3, -0.1], "yaw": 80, "stirrup": 0.3, "seated": 0.9, "rise": [0.2, 0.8], "cross": [0.2, 0.85], "turn": [0.2, 0.8]},
          "down": {"drop": [0.1, 0.6], "aside": [0.1, 0.7], "feet_down": 0.7, "land": [-1.3, -0.1], "yaw": 70, "back": [0.75, 1.0], "back_metres": 0.35, "clear": 1.5, "stands": 1.05},
          "behind": false,
          "fall": {"way": [[0, 0, 0.9, -0.1, 0], [0.4, 0.8, 0.6, 0, 0], [0.7, 1.4, 0, 0.1, 0], [1.6, 1.6, 0, 0.1, 60]], "lands": 0.7, "stands": 1.9}
         },
         "handling": {
          "back": 1.2,
          "footing": {"shares": [1, 0.6], "legs_take": 2, "sinks": 0.05, "folds": 0.08, "off_the_ground": 0.1},
          "rate_ease": [0.2, 0.2, 0.25],
          "hard_stop_from": 4,
          "long_stop_from": 5,
          "leap_from": 2.5,
          "water": {"wet_from": 0.3, "wades_from": 0.6, "wades_until": 0.5, "swims_until": 0.8}
         },
         "fights": {
          "front": {"clip": "nips", "hits_at": 0.6, "ahead": 1.9, "radius": 1.2, "again": 3, "strength": 1.1, "reaction": "medium", "push": 30, "top_speed": 6},
          "behind": false,
          "trample": {"ahead": 1, "radius": 1.1, "full_at": 5.2}
         },
         "idles": [{"clip": "idle_dig", "water": 0.1}, {"clip": "idle_yawn"}],
         "rider": {"clips": "strider", "short": "7"},
         "sounds": {
          "answers": {"cue": "strider-click", "seconds": 1.2},
          "greets": false,
          "trusts": {"cue": "strider-click", "seconds": 1.2},
          "flees": false,
          "blows": {"cue": "strider-hiss", "seconds": 0.8},
          "snorts": false,
          "lands": "strider-land",
          "hits": "strider-claws",
          "stirrup": false,
          "on_clips": {"steps": {"strider-walk": "walk", "strider-run": "canter"}}
         },
         "made": {
          "room": {"view_from": [-1.1, -0.1, -1.6], "view_to": [1.1, 2.7, 1.6], "headroom": 2.6},
          "seconds": {"nips": 1.3, "idle_dig": 5, "idle_yawn": 3, "rise": 1.9, "raises_claws": 4, "takes_meal": 2}
         }
        }
        """;

    /// <summary>It is one of the mod's animals until the answer is disposed of.</summary>
    internal static IDisposable Lives() => Mounts.With(Key, Text);

    internal static Mount Mount => Mounts.Find(Key) ?? throw new InvalidOperationException($"no strider: {string.Join("; ", Mounts.Faults)}");
}
