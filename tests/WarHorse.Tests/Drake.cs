// SPDX-License-Identifier: MIT
namespace WarHorse.Tests;

/// <summary>
/// The second animal that flies, in the tests only: one as big as a dragon, 47 m from tip to tip and 19 m long, heavy, slow to turn and fast. Whatever in the flight still takes
/// the pegasus for granted shows with it. It can't stand in the air, has no strong beat for a key, no barrel roll and no start from the water, because the dragon has no clips for
/// those. On the ground it is the horse. "Measured" below means taken from the dragon's own files: models/dragon-flight.json and art/dragon/CLIPS.md of the branch dragon-wild,
/// and its report and crash plan in out/dragon.
/// </summary>
internal static class Drake
{
    internal const string Key = "drake", Coat = "ember";

    internal const string Text = """
        {
         "format": 1,
         "key": "drake",
         "like": "horse",
         "order": 60,
         "words": "any",
         "coats": [{"key": "ember", "model": "models/drake"}],
         "creature": {"title": "Drake", "tame": "drake", "wild": "wild-drake", "pet": "drake-", "follows": 6, "runs": 12},
         "parts": {
          "armour": false,
          "herds": false,
          "flies": {
           "looks": {
            "comment": "Measured: clip names, lengths, fades, when a clip is left (go_over_at), the beat of a loop (beat_seconds), the pushes of the wings, the pivot, and 44 degrees of bank and 30 of nose at turn and climb 1.",
            "lean_comment": "lean_at of tuck and unfurl: worked out from the nose angles the dragon's file has for dive_in_right and pull_out. harder and easier: chosen.",
            "missing_comment": "Left out, no clips: hover, brake, hover_off, rein_in, surge_up, surge_again, leap_fly, roll_left, roll_right, hit_air, hit_air_again, water_off, water_in.",
            "ground_comment": "takeoff, landing, takeoff_run, touchdown_run: the dragon has no clips on the ground yet, but no flyer is without these; names and numbers chosen. crash (flat, crash_low) and crash_down (steep): planned in the crash plan, lengths and the slide from there, not made.",
            "rest_comment": "Chosen: springs, heights and speeds of the ground moments, and from which speeds it shows what (high, for a fast animal).",
            "pivot": [0, 4.4, 0.6],
            "rein": 2.5, "turn_spring": 1.8, "climb_spring": 1.6, "spring_lead": 1.0,
            "nose_up": 30, "nose_down": 62, "beyond": 0.9, "steepest_down": 78, "steepest_up": 40, "lift_nose": 1.0, "lift_nose_most": 8,
            "hover_turn_rate": 20, "hover_rise": 2, "hover_sink": 3,
            "rider_blend_in": 0.7,
            "hooves_leave": 1.8, "take_off_speed": 14, "landing_from": 3.0, "landing_up_to": 4.5,
            "touch_down_speed": 10, "touch_down_below": 2.5, "sink_per_metre": 0.8, "sink_at_least": 0.5,
            "surge_presses_from": 0.55, "surge_presses_at": 1.13, "surge_presses_to": 1.7, "surge_again_after": 1.95, "surge_glides_from": 1.6,
            "leap_presses_later": 0.05, "water_presses_later": 0.1, "boost_presses_in_harder": 1.13, "boost_presses_in_flap_hard": 0.9,
            "hit_caught_at": 1.6, "hit_again_after": 2.4,
            "crash_along": 10, "crash_hits": 0.15, "crash_stands": 3.4, "slide_most": 16, "slide_seconds": 2.2,
            "hover_brakes_over": 10, "brakes_over": 18, "hard_over": 27, "beat_ends_below": 18, "lift_flaps": 0.8, "held_lift_flaps": 0.2, "flaps_below": 18,
            "stoops_at": 36, "stoops_still": 32, "stoops_down": -20, "stoops_down_still": -12, "tucked": 2.0,
            "lead": {"bank": 10, "nose": 6, "view_for_all": 70, "answers": 2.0},
            "roles": {
             "glide": {"clip": "glide", "seconds": 7.8, "loops": true, "blend_in": 0.5, "hold": 3, "bank": 44, "nose": [[-1, -30], [0, 2], [1, 30]]},
             "flap": {"clip": "beat", "seconds": 7.8, "loops": true, "blend_in": 0.3, "hold": 2.6, "bank": 40, "nose": [[-1, -28], [0, 3], [1, 30]], "beat_seconds": 2.6, "leave": [0.9, 1]},
             "flap_hard": {"clip": "launch", "seconds": 7.8, "loops": true, "blend_in": 0.3, "hold": 1.95, "bank": 32, "nose": [[-1, -28], [0, 3], [1, 30]], "beat_seconds": 1.95, "leave": [0.9, 1]},
             "stoop": {"clip": "dive", "seconds": 3.9, "loops": true, "blend_in": 0.3, "hold": 1.5, "bank": 44, "nose": [[-1, -62], [0, 2]]},
             "harder": {"clip": "harder", "seconds": 4.5667, "loops": false, "blend_in": 0.9, "from": "flap", "into": "flap_hard", "go_over_at": 4.0667, "bank": 32, "lean_at": [[0, 0], [1, 0.1], [2, 0.5], [3, 0.9], [4.0667, 1]]},
             "easier": {"clip": "easier", "seconds": 5.5, "loops": false, "blend_in": 0.9, "from": "flap_hard", "into": "flap", "go_over_at": 5.0, "bank": 40, "lean_at": [[0, 0], [1.2, 0.1], [2.5, 0.5], [3.8, 0.9], [5, 1]]},
             "tuck": {"clip": "dive_in_right", "seconds": 5.4, "loops": false, "blend_in": 0.5, "from": "glide", "into": "stoop", "go_over_at": 4.9, "bank": 44, "lean_at": [[0, 0], [0.5, 0], [1, 0.08], [1.5, 0.37], [2, 0.64], [2.5, 0.91], [3, 1], [4.9, 1]]},
             "unfurl": {"clip": "pull_out", "seconds": 7.2667, "loops": false, "blend_in": 0.5, "from": "stoop", "into": "flap_hard", "go_over_at": 6.7667, "bank": 44, "lean_at": [[0, 0], [0.5, 0.03], [1, 0.24], [1.5, 0.46], [2, 0.62], [2.5, 0.78], [3, 0.92], [3.5, 1], [6.7667, 1]]},
             "takeoff": {"clip": "takeoff", "seconds": 4.0, "loops": false, "blend_in": 0.5, "go_over_at": 3.2, "body_up": [[1.7, 0], [2.0, 1], [2.5, 3.5], [3.0, 4]]},
             "landing": {"clip": "landing", "seconds": 4.5, "loops": false, "blend_in": 0.6, "go_over_at": 3.8, "body_up": [[0, -2.5], [1.0, -2.2], [2.0, -1], [2.8, -0.5], [3.2, 0]]},
             "takeoff_run": {"clip": "takeoff_run", "seconds": 3.9, "loops": true, "blend_in": 0.6, "beat_seconds": 1.95, "leave": [0.9, 1]},
             "touchdown_run": {"clip": "touchdown_run", "seconds": 3.9, "loops": true, "blend_in": 0.6, "beat_seconds": 1.95},
             "crash": {"clip": "crash_low", "seconds": 3.4, "loops": false, "blend_in": 0.15, "go_over_at": 3.4},
             "crash_down": {"clip": "crash", "seconds": 3.4, "loops": false, "blend_in": 0.15, "go_over_at": 3.4}
            }
           },
           "wings": {
            "speed": {
             "comment": "Measured: it circles at 26 m/s (dive_in_right), climbs out of a dive at 35 to 40 and dives past 52 (pull_out). The rest chosen.",
             "slowest": 16, "glide": 26, "climbing_out": 36, "fastest": 58,
             "air_takes": 0.08, "gathers": 0.2, "dive_pull": 14, "dive_held": [48, 64], "push_ease": 0.3, "stands_below": 0.25,
             "thrust": 6, "thrust_ease": 2.2, "power_ease": 0.7, "steepest_under_power": 30, "climb_costs": 16
            },
            "up": {
             "comment": "Chosen: it climbs far less steeply. The rates come from the pull-out, about 45 degrees a second at 53 m/s (measured).",
             "steepest": 62,
             "carries": [[0, -10], [16, -8], [26, -3.5], [31, 0], [36, 12], [44, 30], [54, 45]],
             "rates": [[0, 48], [26, 45], [36, 40], [58, 32]],
             "follows": 2.2, "ease": 0.45, "sinks_at_a_stand": 5, "sink_ease": 0.9
            },
            "turn": {
             "comment": "Measured: 21 degrees a second at 44 degrees of bank and 26 m/s, 40 as it tips over (dive_in_right). The rest chosen.",
             "rates": [[0, 34], [26, 24], [36, 20], [58, 13]],
             "held_rates": [[0, 42], [26, 32], [36, 27], [58, 18]],
             "follows": 1.4, "ease": 0.6, "costs": 1.5, "costs_in_full_over": 10
            },
            "boost": {
             "comment": "Chosen; the stroke is waited for longer than a beat of launch lasts (measured: 1.95 s).",
             "speed": 40, "thrust": 9, "ease": 3.5, "climb_costs": 18, "holds": 3, "loses": 0.08, "fades": [46, 52], "downhill": [[-12, 0], [-4, 1]],
             "stroke": 3, "stroke_wait": 5, "pauses": 0.8
            },
            "beat": {"comment": "Chosen.", "metres": 10, "ease": 0.7},
            "brake": {"comment": "Chosen.", "pull": 5, "ease": 1.8, "to_a_stand": 10, "to_a_stand_ease": 3, "comes_down_below": 10},
            "roll": {"comment": "Chosen; it has no roll to show, so none of these is ever used.", "from": 30, "seconds": 2.5, "aside": 10, "wait": 4},
            "ground": {
             "comment": "Chosen: heavy, so it is hurt sooner, needs longer to stop and to get off a wall.",
             "crashes_from": 9, "crashes_into_rock_from": 12, "hurts": [7, 0.015], "grazes_within": 4, "stays_below": 28,
             "runs_off_above": 12, "runs_off_brake": 12, "touches_after": 3,
             "falls_back": 3, "falls_back_for": 0.8, "falls_faster": 10, "caught": [0.8, 1.6], "obeys_after": 2, "caught_speed": 10,
             "upright_in": 0.8, "turns_along": 0.4,
             "slides_off": {"after": 0.5, "aside": 6, "down": 2, "for": 1.2},
             "frees": [4, 2]
            },
            "body": {
             "comment": "From the report: the breast is a capsule of 1.46 m radius and the shoulder stands 4.8 m up. The rest chosen.",
             "flying": {"low": [0, 2.6, 0.2], "high": [0, 5.6, 0.2], "radius": 1.8},
             "under_feet": 1.2, "beside_feet": 3, "seen_within": 3, "treads": 0.8, "hangs_within": 2
            },
            "off": {
             "comment": "Chosen: a longer, flatter climb after the start, and a dearer one.",
             "climbs_for": 3, "climbs_at": 12, "leap_metres": 6, "leaves_with": 2, "left_by": 2.6, "takes": 6, "needs": 0.15, "rider_off_level_in": 0.5
            },
            "water": {
             "comment": "Chosen.",
             "first_up": 1.5, "first_beat_metres": 9, "surfaces_in": 4, "bank_presses": 4, "dips": 2, "bears_up": [5, 4],
             "plunges_over": 8, "plunges": 0.2, "plunges_most": 4, "sinks": [1.5, 4], "dives_for": 3,
             "slows": 2, "takes": 0.3, "takes_at": 25, "softens": 0.7
            },
            "land": {
             "comment": "Chosen: it comes down from higher up, has to be judged sooner and needs more room to call it off.",
             "comes_down": [[3, 1.6], [8, 3], [20, 7], [70, 12]], "unseen": 7,
             "sinks_at_least": 0.4, "sinks_at_least_from": 2, "sink_ease": 0.6, "judged_from": 25, "sets_down_below": 1.8, "spot_speed": 6,
             "breaks_off_for": 2, "breaks_off": [1, 1.6], "gives_up": [1, 2],
             "feet_at": 2.4, "corrects": 2, "corrects_within": [-3, 2], "last_sink": 0.8, "stride": 1.1
            },
            "toll": {
             "comment": "Chosen: dear beats and very deep dives; nothing has searched them.",
             "relaxed": {"power": 0.55, "work": 0, "air": 0, "beat": 2.4, "roll": 2, "hover": 1.5, "metre": 0, "glide": 0.12, "back": 0.1, "faster": 0.3, "fast": 0.8},
             "normal": {"power": 0.2, "work": 0.15, "air": 0.09, "beat": 2.9, "roll": 2, "hover": 1.5, "metre": 0.05, "glide": 0.12, "back": 0.1, "deep": 60, "whole": 90},
             "demanding": {"power": 0.55, "work": 0.24, "air": 0.1, "beat": 5, "roll": 2, "hover": 1.5, "metre": 0.03},
             "dives": [30, 45], "waits": 1.5, "least": 0.25, "longer": 80, "forgets": 20, "low_bar": [0.2, 0.35], "flat": [10, 22], "fast": [30, 36]
            }
           },
           "marks": {
            "comment": "Its own effects and cues, none of them in blocks/vfx.json: it lives in tests only. No feathers, and no breath of a hover. presses_at is measured (a push 1.18 s into a beat of 2.6 s), all else chosen by its size.",
            "tips": ["Generic04", "Generic05"],
            "eye": {"own": 60, "halves": 120, "far": 300},
            "ahead": 0.35, "boost_again": 8, "presses_at": 0.455,
            "press": {"effect": "drake-press", "lasts": 4.0},
            "flash": {"effect": "drake-flash", "lasts": 4.0, "from": 40, "after": 0.9},
            "loose": false,
            "breath": false,
            "rush": {"effect": "drake-rush", "on": "Root", "from": 34, "full": 56, "soon": 0.65},
            "vapour": {"effect": "drake-vapour", "on": "Root", "from": 40, "full": 54},
            "gust": {"effect": "drake-gust", "on": "Root", "seconds": 0.9, "rises": 0.1, "falls": 0.4},
            "streak": {"effect": "drake-streak", "from": 30, "full": 46, "roll_from": 30, "roll_full": 46, "far": 300},
            "wind": {"rush": "drake-wind", "roar": "drake-wind-roar", "rush_from": 8, "roar_from": 30, "full": 58, "of_tips": 0.35, "near": 40, "far": 160},
            "beats": {"stroke": ["drake-wing-hard"], "hushed": ["drake-wing-hard", "drake-wing-beat"], "alone": 0.5},
            "ground": {
             "low": 22, "stirs": 8, "every": 12, "often": 0.2, "seldom": 0.7, "whole": 45, "before": 8, "belly": 3.5,
             "beat_below": 14, "beat_up_to": 16, "lands_under": 5, "touches_under": 1.2,
             "water": {"in": 1.0, "out": 0.3, "wet": 3.0, "drips_every": 0.12, "hardest": 25, "of_speed": 0.35},
             "wash": {"effect": "drake-wash", "lasts": 4.0}, "spray": {"effect": "drake-spray", "lasts": 3.0}, "blast": {"effect": "drake-blast", "lasts": 5.0},
             "crash": {"effect": "drake-crash", "lasts": 6.0}, "turf": {"effect": "drake-turf", "lasts": 3.0}, "splash": {"effect": "drake-splash", "lasts": 3.0}, "drips": {"effect": "drake-drips", "lasts": 2.0}
            },
            "camera": {
             "comment": "Chosen: far back, for a body of 19 m, and slow.",
             "full": {
              "by_speed": [[0, -2, 0, 0], [16, -1, 0, 0], [26, 0, 0, 0], [31, 0, 0, 0], [35, 1.5, 3, 0], [48, 7, 10, 0.02]],
              "boosted": [5, 8, 0.008], "fastest": [11, 15, 0.04],
              "eases": 1.4, "leads": [0.25, 14, 1.4], "tilts": [4, 5, 0.8],
              "beat": [0.25, 0.6, 0.6, 1.2], "boost": [0.1, 1.2, 0.8, 2.0], "takeoff": [0.8, 0, 0.8, 1.4], "hit": [0, -1.0, 0.1, 0.9], "landing": [-0.6, 0, 0.15, 0.8]
             },
             "calm": {"by_speed": [[0, -1, 0, 0], [26, 0, 0, 0], [38, 0, 0, 0], [58, 4, 4, 0]], "eases": 2.0, "leads": [0.1, 6, 1.6], "tilts": false}
            }
           }
          }
         },
         "rider": {"clips": "drake", "short": "8"},
         "made": {"room": {"view_from": [-4, -0.1, -9.5], "view_to": [4, 8, 9.5], "headroom": 8}}
        }
        """;

    /// <summary>It is one of the mod's animals until the answer is disposed of.</summary>
    internal static IDisposable Lives() => Mounts.With(Key, Text);

    internal static Mount Mount => Mounts.Find(Key) ?? throw new InvalidOperationException($"no drake: {string.Join("; ", Mounts.Faults)}");
}
