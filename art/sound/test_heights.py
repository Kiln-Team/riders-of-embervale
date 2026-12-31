#!/usr/bin/env python3
"""The sounds of the Fire Salamander and the Gryphon (heights.py). The clips are checked with footfalls' files that are here, or in a folder named by HEIGHTS_FOOTFALLS (KEY.footfalls.json)."""
import json
import os
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import animals  # noqa: E402
import cues  # noqa: E402
import heights  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]


def footfalls(key):
    for path in (Path(os.environ.get("HEIGHTS_FOOTFALLS", heights.PACK / "mounts" / "drafts")) / f"{key}.footfalls.json", heights.PACK / "models" / "mounts" / key / f"{key}.footfalls.json"):
        if path.exists():
            doc = json.loads(path.read_text(encoding="utf-8"))
            return doc.get("clips", doc)
    return None


class Heights(unittest.TestCase):
    def test_every_take_is_there_and_used(self):
        used = set()
        for key, table in heights.TABLES.items():
            for name, row in table.ROWS.items():
                self.assertTrue(heights.takes(key, name), name)
                self.assertTrue(0 < row.volume <= 1, name)
                used |= set(heights.takes(key, name))
            self.assertEqual([], [n for n in heights.own(key) if n not in used])
        self.assertEqual([], [n for n in heights.GAME if n not in used])

    def test_nothing_of_it_is_in_the_mod_itself(self):
        mine = {n for t in heights.TABLES.values() for n in t.ROWS}
        self.assertEqual(set(), mine & set(cues.CUES))
        self.assertFalse([t for t in cues.TAKES if t.startswith(("salamander", "gryphon"))])
        main = {n: g for n, g in json.loads((ROOT / "art/sound/game.json").read_text(encoding="utf-8")).items()}
        self.assertEqual([], [n for n, g in heights.GAME.items() if main.get(n, g) != g])

    def test_every_cue_is_played(self):
        for key, t in heights.TABLES.items():
            ruled = {n for m in t.HEARD.values() for names in m.values() for n in names}
            if key == "gryphon":
                ruled |= {n for n in t.ROWS if n.startswith("gryphon-wing-")}
            asked = set(str(heights.says(key)).split("'"))
            for name, row in t.ROWS.items():
                if animals.CLIP in row.who:
                    self.assertIn(name, ruled)
                if animals.CODE in row.who:
                    self.assertTrue(name in asked or name in t.NAMED, name)
            self.assertEqual(set(), {n for n in ruled if animals.CLIP not in t.ROWS[n].who})

    def test_every_clip(self):
        for key, t in heights.TABLES.items():
            clips = footfalls(key)
            if clips is None:
                self.skipTest(f"no footfalls of the {key} here")
            heard = set()
            for clip, c in clips.items():
                events = heights.events(key, clip, c)
                heard |= {e["comment"] for e in events}
                self.assertTrue(all(0 < e["at"] < max(c["seconds"], .02) for e in events), clip)
                name = heights.kin(key, clip)
                missing = [m for m in t.HEARD.get(name, {}) if m[0] != "@" and m.partition(":")[0] not in ("feet", "fore", "hind", "lifts", "stroke") and not any(x["kind"] == m.partition(":")[0] for x in c["moments"])]
                self.assertEqual([], missing, clip)
            silent = {n for n, r in t.ROWS.items() if r.who == animals.CLIP} - heard
            late = {n for clip in ("nest_rest", "nest_shield", "nest_shield_in", "nest_fold", "eat_meat", "dip") if clip not in clips for m in t.HEARD.get(clip, {}).values() for n in m}
            self.assertEqual(set(), silent - late)


if __name__ == "__main__":
    unittest.main()
