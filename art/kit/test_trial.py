#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Exercise the archive comparison without game files or a Kiln installation."""
import contextlib
import io
import json
from pathlib import Path
import tempfile
import unittest
import zipfile

import client_trial
import trial


class Trial(unittest.TestCase):
    def test_effect_texture_pool_includes_small_mips_and_whole_pages(self):
        page = 65536
        self.assertEqual(client_trial.texture_bytes(4, 4), page)
        self.assertEqual(client_trial.texture_bytes(256, 256), 2 * page)
        self.assertEqual(client_trial.texture_bytes(1024, 1024), 22 * page)
        with self.assertRaises(ValueError):
            client_trial.texture_bytes(512, 511)

    def test_qualified_graph_state_and_the_packs_own_voice(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            mod = {"mod": "kiln-warhorse-heights", "guidNamespace": "29f27f96-2232-5f9a-99bf-db56aad135ef"}
            trial.write(root / "assets/cook.json", {**mod, "steps": [
                {"tool": "soundcook", "op": "cue", "name": "salamander-call"}]})
            audio = root / "assets/cooked/audio.json"
            trial.write(audio, {**mod, "cues": {"salamander-call": {"guid": "ee1f5d7f-0f87-5afc-857a-d91a6c5bb6ce"}}})
            trial.write(root / "blocks/test.animations.json", {"animations": {
                "test": {"states": {"kiln-warhorse:trot": {}}}}})
            graph = root / "assets/cooked/test.graph.json"
            trial.write(graph, {"states": {"kiln-warhorse:trot": {"guid": "8b5c78aa-9845-5e1f-a588-7dab727b34fc"}}})
            self.assertEqual(trial.check_ids(root), [])
            trial.write(graph, {"states": {"kiln-warhorse:trot": {"guid": "wrong"}}})
            self.assertEqual(trial.check_ids(root), ["test/kiln-warhorse:trot"])
            trial.write(audio, {**mod, "mod": "kiln-warhorse"})
            with self.assertRaisesRegex(ValueError, "wrong owner"):
                trial.check_ids(root)

    def test_each_animal_and_the_pack_are_held_against_their_own_limits(self):
        stream = io.BytesIO()
        with zipfile.ZipFile(stream, "w") as z:
            z.writestr("models/mounts/gryphon/gryphon.glb", b"g" * 700)
            z.writestr("models/textures/salamander/hide.png", b"s" * 300)
            z.writestr("kiln.mod.json", b"{}")
        with zipfile.ZipFile(stream) as z:
            whole = len(stream.getvalue())
            self.assertEqual({"gryphon": (700, 120_000_000), "salamander": (300, 100_000_000), "the pack": (whole, 220_000_000)},
                             trial.heavy(z, whole, ["salamander", "gryphon"]))
            said = io.StringIO()
            with contextlib.redirect_stdout(said):
                trial.heavy(z, 220_000_001, ["salamander", "gryphon"])
            self.assertIn("the pack: 220.00 of 220 MB, 1 bytes TOO MUCH", said.getvalue())
            self.assertEqual(1, said.getvalue().count("TOO MUCH"))

    def compare(self, old, new):
        def archive(entries):
            stream = io.BytesIO()
            with zipfile.ZipFile(stream, "w") as z:
                for name, data in entries.items():
                    z.writestr(name, data)
            z = zipfile.ZipFile(stream)
            self.addCleanup(z.close)
            return z
        return trial.compare(archive(old), archive(new))

    def test_only_code_metadata_and_additive_settings_can_change(self):
        old = {"kiln.mod.json": "before", "WarHorse.dll": "old", "models/m.glb": "one",
               "audio/call.wav": "voice", "locales/en.json": '{"settings":{"text":"old"}}'}
        newer = {**old, "kiln.mod.json": "after", "WarHorse.dll": "new",
                 "locales/en.json": '{"settings":{"more":"extra","text":"old"}}'}
        self.assertEqual(self.compare(old, newer), {"missing": [], "changed": [], "added": []})
        del newer["audio/call.wav"]
        newer["audio/new.wav"] = "voice"
        newer["models/m.glb"] = "two"
        newer["locales/en.json"] = '{"settings":{"more":"extra"}}'
        self.assertEqual(self.compare(old, newer), {"missing": ["audio/call.wav"],
                                                   "changed": ["locales/en.json", "models/m.glb"], "added": ["audio/new.wav"]})

    def test_an_item_may_say_more_and_nothing_else_of_it_changes(self):
        def item(text, **more):
            return json.dumps({"items": {"armor": {"name": "Steel", "description": text, "texts": {"de": {"description": text}}, "stack": 1, **more}}})
        for same, new in [(True, item("Heavy.")), (True, item("Heavy. Put it on.")), (False, item("Light.")), (False, item("Heavy. Put it on.", stack=2)),
                          (False, item("Heavy. Put it on.", rarity="epic")), (False, item("Heavy.").replace("Steel", "Iron"))]:
            with self.subTest(new):
                name = "blocks/armour.items.json"
                self.assertEqual([] if same else [name], self.compare({name: "// Armor.\n" + item("Heavy.")}, {name: "// Armor.\n" + new})["changed"])

    def test_a_packs_animals_get_room_and_nothing_else_there_changes(self):
        def rows(*creatures, **more):
            return json.dumps({"format": 1, "profiles": [{"creature": c, "scale": 1.0} for c in creatures], **more})
        horse, fox, salamander = "kiln-warhorse:war-horse", "kiln-warhorse:fox", "kiln-warhorse-heights:mount-salamander"
        for same, new in [(True, rows(horse, fox, salamander)), (True, rows(salamander, horse, fox)), (False, rows(horse, salamander)),
                          (False, rows(fox, horse, salamander)), (False, rows(horse, fox, "kiln-warhorse:wolf")), (False, rows(horse, fox, "other:cat")),
                          (False, rows(horse, fox, fox)), (False, rows(horse, fox, salamander, format=2)), (False, rows(horse, fox, salamander).replace("1.0", "1.2", 1))]:
            with self.subTest(new):
                name = "pets/clearance.json"
                self.assertEqual([] if same else [name], self.compare({name: rows(horse, fox)}, {name: new})["changed"])


if __name__ == "__main__":
    unittest.main()
