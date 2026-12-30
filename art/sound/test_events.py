#!/usr/bin/env python3
"""python3 -I art/sound/test_events.py: what a clip that is new, longer or renamed sounds like, and that the recipe holds what events.py says."""
import contextlib
import io
import json
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import animals  # noqa: E402
import events  # noqa: E402

CLIPS = json.loads((events.ROOT / "models" / "footfalls.json").read_text(encoding="utf-8"))["clips"]


def clip(seconds=2.0, loop=False, moments=(), **steps):
    return dict(seconds=seconds, loop=loop, moments=[dict(at=t, kind=k) for k, t in moments],
                **{leg: [dict(at=t, until=t + .2) for t in steps.get(leg, ())] for leg in events.FOOT})


def heard(name, c):
    """Every sound as (cue, slot, when it is heard: its strike, not its start), and what was said."""
    said = io.StringIO()
    with contextlib.redirect_stdout(said):
        ev = events.events(name, c)
    return [(e["comment"], e["slot"], round(e["at"] + events.LEAD.get(e["comment"], 0), 3)) for e in ev], said.getvalue()


class Tests(unittest.TestCase):
    def test_every_hoof_that_lands_is_heard_in_every_clip(self):
        for name, c in CLIPS.items():
            sounds, said = heard(name, c)
            self.assertEqual("", said, name)
            for leg, slot in events.FOOT.items():
                for step in c[leg]:
                    near = [s for s in sounds if s[1] == slot or name in ("land", "land_run") and s[0] == "land" or s[0] == "rear-stomp" and leg in events.FORE]
                    self.assertTrue(any(min(abs(t - step["at"]), abs(abs(t - step["at"]) - c["seconds"])) < .08 for _, _, t in near), f"{name}: {leg} at {step['at']}")

    def test_a_new_clip_of_a_gait_sounds_like_the_gait(self):
        for new, old in (("canter_left", "canter"), ("trot_collected_slow", "trot"), ("gallop_low", "gallop"), ("strafe_far_left", "walk"), ("walk_tired", "walk")):
            self.assertEqual(heard(old, CLIPS[old]), heard(new, CLIPS[old]))

    def test_a_longer_landing_is_heard_when_it_lands(self):
        c = clip(1.2, moments=[("landing", .3)], lf=[.3], rf=[.34], lh=[.6], rh=[.65])
        for name in ("land", "land_deep"):
            sounds, _ = heard(name, c)
            self.assertIn(("land", "Chest", .3), sounds)
            self.assertIn(("hoof-gallop", "FootRR", .65), sounds)

    def test_a_running_jump_pushes_off_with_its_own_hind_hooves(self):
        sounds, _ = heard("jump_run", clip(.9, moments=[("takeoff", .22)], lh=[.12], rh=[.18]))
        self.assertEqual([("hoof-gallop", "FootRL", .12), ("hoof-gallop", "FootRR", .18)], [s for s in sounds if s[0].startswith("hoof")])
        self.assertIn(("jump-effort", "Head", .22), sounds)

    def test_a_stop_on_three_legs_is_no_error(self):
        sounds, _ = heard("stop_short", clip(.8, lf=[.1], rf=[.2], lh=[.05]))
        self.assertEqual(3, sum(s[0].startswith("hoof-canter") for s in sounds))

    def test_a_clip_nobody_planned_has_hooves_and_moments_and_is_named(self):
        sounds, said = heard("vault", clip(1.4, moments=[("takeoff", .22), ("landing", 1.05), ("jingle", 1.07), ("snort", 1.2), ("whinny", .5)], lf=[.02, 1.12], rf=[1.05], lh=[.12], rh=[.18]))
        self.assertEqual(5, sum(s[0].startswith("hoof-gallop") for s in sounds))
        for wanted in (("jump-effort", "Head", .22), ("land", "Chest", 1.05), ("snort", "Generic01", 1.2)):
            self.assertIn(wanted, sounds)
        self.assertEqual(1, sum(s[0] == "tack-canter" for s in sounds))   # at the push; the landing has plates of its own
        self.assertIn("vault", said)
        self.assertIn("whinny", said)
        sounds, _ = heard("stretch", clip(moments=[("jingle", .6), ("exhale", 1.4)], lf=[.4]))
        self.assertEqual({"hoof-walk-heavy", "hoof-grass", "tack-canter", "breath"}, {s[0] for s in sounds})

    def test_a_moment_that_is_missing_is_said_by_name(self):
        with self.assertRaises(SystemExit) as error:
            events.events("rear", clip(lf=[1.5]))
        self.assertIn("rear", str(error.exception))
        self.assertIn("whinny", str(error.exception))

    def test_every_foot_of_every_animal_is_heard_where_it_lands(self):
        for key in animals.HEARD:
            for name, c in animals.footfalls(key).items():
                ev = animals.events(key, name, c)
                self.assertTrue(all(0 < e["at"] < c["seconds"] for e in ev), f"{key}, {name}")
                if not ev or animals.kin(name) in ("claws", "claw", "sting", "stab", "idle", "alert", "hit", "death", "land", "dive_in", "stop", "jump", "leap", "leap_spring"):
                    continue
                for leg, slot in zip(animals.EIGHT if "l1" in c else animals.FOUR, animals.FEET):
                    for step in c.get(leg, []):
                        near = [abs(e["at"] + animals.ROWS[e["comment"]].lead - step["at"]) for e in ev if e["slot"] == slot]
                        self.assertTrue(any(min(d, abs(d - c["seconds"])) < .07 for d in near), f"{key}, {name}: {leg} at {step['at']}")

    def test_a_clip_nobody_has_thought_of_ends_it(self):
        with self.assertRaises(SystemExit) as error:
            animals.events("fox", "somersault", clip())
        self.assertIn("somersault", str(error.exception))

    def test_the_dragons_landing_is_her_feet_her_hands_and_her_breast(self):
        lands = animals.dragons()["land"]
        self.assertEqual({"dragon-touch", "dragon-step", "dragon-hand", "dragon-sinks"}, {e["comment"] for e in lands})
        self.assertEqual({"FootL", "FootR", "FootRL", "FootRR", "Pelvis", "Chest"}, {e["slot"] for e in lands})

    def test_each_blow_of_hers_says_what_it_is(self):
        """The wing's rush is loudest while the wing is there, and everything else begins as what makes it happens."""
        hers, moments = animals.dragons(), json.loads((events.ROOT / "models" / "dragon-flight.json").read_text(encoding="utf-8"))["moments"]
        strikes = lambda clip, name: [round(e["at"] + animals.ROWS[name].lead, 3) for e in hers[clip] if e["comment"] == name]  # noqa: E731
        for clip in ("swipe_left", "swipe_right", "swipe_both"):
            begins, ends = moments[clip]["blow"]
            for at in strikes(clip, "dragon-swing"):
                self.assertTrue(begins < at < ends, f"{clip}: {at}")
        for clip in ("slam", "slam_again"):
            self.assertEqual(moments[clip]["rightHandStrikes"], strikes(clip, "dragon-slam"))
        for clip in ("spit", "spit_air", "spit_up"):
            self.assertEqual(moments[clip]["spits"], strikes(clip, "dragon-spits"))
        self.assertEqual(moments["gust"]["wingsBeat"], strikes("gust", "dragon-gust"))
        self.assertLess(strikes("gust", "dragon-gust")[0] + .3, strikes("gust", "dragon-lays")[0])
        for clip in ("chokes", "net_chokes"):
            self.assertEqual(moments[clip]["coughs"][:1], strikes(clip, "dragon-coughs"))
        # Beaten she breathes long and short in turn, and there is silence after each.
        self.assertEqual(moments["dazed_in"]["breathesOut"], strikes("dazed_in", "dragon-breathes"))
        self.assertEqual(moments["dazed"]["breathesOut"][1:], strikes("dazed", "dragon-breathes"))
        self.assertEqual([round(moments["dazed"]["breathesOut"][0] + .3, 3)], strikes("dazed", "dragon-breathes-short"))
        # Her jaws are heard as they shut; under the red sky, where so much else is heard, and in the net they aren't.
        for clip in ("bite", "bite_left", "bite_right", "snap_up", "lunge", "snap"):
            shut = moments[clip].get("jawsSnap") or moments[clip]["bites"]
            self.assertEqual((shut, shut), (strikes(clip, "dragon-jaws"), strikes(clip, "dragon-teeth")), clip)
        self.assertEqual(6, sum(bool(strikes(clip, "dragon-jaws")) for clip in hers))
        self.assertEqual(4, sum(bool(strikes(clip, "dragon-tail")) for clip in hers))
        # Her end has all its sounds itself.
        self.assertNotIn("slain", hers)

    def test_the_roost_is_quiet_and_keeps_time_with_her(self):
        home = json.loads((events.ROOT / "models" / "dragon-care.json").read_text(encoding="utf-8"))
        hers = animals.dragons()

        def strikes(clip, what):
            name = "dragon-roost-" + what
            return [round(e["at"] + animals.ROWS[name].lead, 3) for e in hers[clip] if e["comment"] == name]

        for clip, m in home["moments"].items():
            for e in hers[clip]:
                self.assertTrue(e["comment"].startswith("dragon-roost-"))
                row = animals.ROWS[e["comment"]]
                self.assertEqual((5, 27), (row.near, row.far))
            if "rightHandStrikes" in m:
                self.assertEqual(m["rightHandStrikes"] + m["leftHandStrikes"], strikes(clip, "hand"))
            if "heavesUp" in m:
                self.assertEqual(m["heavesUp"], strikes(clip, "lift"))
            if "swallows" in m:
                self.assertEqual(m["swallows"], strikes(clip, "swallow"))
        self.assertEqual([2.12], strikes("bed_down", "settle"))
        self.assertEqual([.9], strikes("bed_drop", "yawn"))
        self.assertEqual([1.6], strikes("bed_wake", "yawn"))
        self.assertEqual([.4, 6.4], strikes("bed_sleep", "in"))
        self.assertEqual([3.2, 9.2], strikes("bed_sleep", "out"))
        self.assertEqual([1.8, 5, 8.3, 11.5], sorted(strikes("bed_rest", "nose") + strikes("bed_rest", "murmur")))
        self.assertEqual([.75, 5.6], strikes("eat_trough", "bite"))
        for clip in ("drink", "drink_low"):
            self.assertEqual([.2, .82, 1.44, 2.06, 6.4, 7.02, 7.64], strikes(clip, "lap"))

    def test_every_sound_of_a_clip_is_on_a_clip_that_is_cooked_or_the_list_says_it_waits(self):
        steps = json.loads((events.ROOT / "assets" / "cook.json").read_text(encoding="utf-8"))["steps"]
        played = {e.get("comment") for s in steps if s.get("op") == "clips" for c in s["clips"].values() for e in c.get("events", [])}
        silent = [name for name, row in animals.ROWS.items() if row.who == animals.CLIP and name not in played]
        self.assertEqual([], [name for name in silent if name not in animals.ruled()])
        rows = [line.split("|") for line in (events.ROOT / "docs" / "SOUNDS.md").read_text(encoding="utf-8").splitlines() if line.startswith("| `")]
        self.assertEqual(silent, [row[1].strip(" `") for row in rows if row[-2].strip().startswith("nobody yet")])

    def test_the_recipe_is_what_events_py_says(self):
        path = events.ROOT / "assets" / "cook.json"
        recipe = json.loads(path.read_text(encoding="utf-8"))
        events.write(recipe)
        self.assertEqual(json.loads(path.read_text(encoding="utf-8")), recipe)


if __name__ == "__main__":
    unittest.main()
