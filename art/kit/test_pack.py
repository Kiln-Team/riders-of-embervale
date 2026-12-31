#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Run with python3 art/kit/test_pack.py. No game files or external SDK required."""
import json
from pathlib import Path
import struct
import tempfile
import unittest
import uuid
import zipfile

import blocks
import game
import pack


class PackFolder(unittest.TestCase):
    def write(self, path, data):
        file = self.root / path
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_bytes(data if isinstance(data, bytes) else json.dumps(data).encode())

    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.root = Path(work.name)
        self.write("kiln.mod.json", {"name": "Dusk", "id": "example", "version": "1.0.0", "apiVersion": "0.2.85",
                                    "side": "both", "clients": "mod", "dependencies": {pack.BASE: ">=1.0.0-beta.8"}})
        self.write("riders.json", {"pack": 1, "mounts": ["dusk"], "effects": ["track"]})
        self.write("mounts/dusk.json", {"key": "dusk", "coats": [{"key": "dusk-red", "model": "body"}],
                                       "names": {"body": "dusk-body", "graph": "dusk-moves"},
                                       "creature": {"tame": "tame-dusk"}, "rider": {"clips": "dusk"}})
        self.write("blocks/dusk.json", {"bodies": {"dusk-body": {}}, "creatures": {"tame-dusk": {}},
                                      "vfx": {"track": {"particles": [{"texture": "vfx/track.png", "shader": {"file": "shaders/build/dusk.spv"}}]}},
                                      "animations": {"dusk-moves": {"states": {"kiln-warhorse:rest": "sit"}}}})
        for lang in ("en", "de", "fr"):
            self.write(f"i18n/{lang}.json", json.loads(game.pack_words("{}", {"dusk-red": {"en": "Red", "de": "Rot", "fr": "Roux"}}, [], lang)))
        steps = [{"tool": "animcook", "op": "skeleton", "name": "dusk", "gltf": "../models/body.glb"},
                 {"tool": "animcook", "op": "clips", "skeleton": "dusk", "gltf": "../models/body-clips.glb", "clips": {"sit": {}}},
                 {"tool": "animcook", "op": "clips", "skeleton": "@player_skeleton", "gltf": "../models/seat.glb", "clips": {"dusk.rider_sit": {}}},
                 {"tool": "modelcook", "op": "model", "name": "body", "skeleton": "dusk", "gltf": "../models/body.glb"}]
        doc = {"mod": "example", "tool": "modelcook", "inputs": {"player_skeleton": {}}, "steps": []}
        self.write("assets/cook.json", game.recipe(doc, {"dusk": steps}))
        for name in ("mod-icon.png", "vfx/track.png", "shaders/build/dusk.spv", "models/body.glb", "models/body-clips.glb", "models/seat.glb"):
            self.write(name, b"fixture")
        for group in ("portraits", "hud"):
            for suffix in ("", "-small"):
                self.write(f"icons/{group}/dusk-red{suffix}.png", b"fixture")

    def test_armour_needs_local_materials_even_on_the_last_level(self):
        def mesh(slot):
            doc = {"materials": [{"name": slot}], "meshes": [{"primitives": [{"material": 0}]}]}
            text = json.dumps(doc).encode()
            return struct.pack("<4sIII4s", b"glTF", 2, 20 + len(text), len(text), b"JSON") + text

        self.write("models/look.glb", mesh("hide"))
        self.write("models/far.glb", mesh("fur"))
        self.write("blocks/looks.json", {"materials": {"coat": {}, "trim": {}}})
        recipe = pack.read(self.root / "assets/cook.json")
        mapping = {"hide": "coat", "fur": "838053b0-698b-59ab-a09f-efd6713feb23"}
        recipe["steps"].append({"op": "model", "name": "models/looks/dusk-red-t1", "gltf": "../models/look.glb",
                                "lods": ["../models/far.glb"], "pixelSizes": [0, 0.1], "materialMap": mapping})
        self.write("assets/cook.json", recipe)
        with self.assertRaisesRegex(ValueError, "fur needs a local material"):
            pack.checked(self.root)
        del mapping["fur"]
        self.write("assets/cook.json", recipe)
        with self.assertRaisesRegex(ValueError, "far.glb has no mapping for fur"):
            pack.checked(self.root)
        mapping["fur"] = "trim"
        self.write("assets/cook.json", recipe)
        pack.checked(self.root)

    def test_only_runtime_files_at_the_zip_root(self):
        for path in ("mounts/drafts/dusk.glb", "models/unused.glb", "art/full/spare.png", "assets/cooked/report.json"):
            self.write(path, b"omit")
        out = self.root / "dusk.kiln"
        pack.package(self.root, pack.checked(self.root), out)
        with zipfile.ZipFile(out) as archive:
            self.assertEqual(set(archive.namelist()), {"kiln.mod.json", "mod-icon.png", "riders.json", "assets/cook.json", "blocks/dusk.json", "vfx/track.png", "shaders/build/dusk.spv",
                                                      "mounts/dusk.json", "models/body.glb", "models/body-clips.glb", "models/seat.glb",
                                                      "i18n/en.json", "i18n/de.json", "i18n/fr.json",
                                                      *(f"icons/{d}/dusk-red{s}.png" for d in ("hud", "portraits") for s in ("", "-small"))})

    def test_the_generated_asset_list_travels_and_the_cooked_files_stay_behind(self):
        def cook(stage):
            (stage / "assets/assets.json").write_text('{"resources":[]}')
            (stage / "assets/cooked").mkdir()
            (stage / "assets/cooked/local.bin").write_bytes(b"local")
        stage = self.root / "staged"
        files = pack.prepare(self.root, stage, cook)
        self.assertFalse((self.root / "assets/assets.json").exists())
        self.assertIn("assets/assets.json", files)
        self.assertNotIn("assets/cooked/local.bin", files)

    def test_each_climbing_body_needs_flight_and_its_own_graph_roles(self):
        mount = pack.read(self.root / "mounts/dusk.json")
        mount["parts"] = {"clings": {"speed": 1.8}}
        mount["creature"]["wild"] = "wild-dusk"
        mount["coats"].append({"key": "dusk-blue", "model": "body", "portrait": "dusk-red"})
        self.write("mounts/dusk.json", mount)
        for lang in ("en", "de", "fr"):
            path = f"i18n/{lang}.json"
            self.write(path, json.loads(game.pack_words((self.root / path).read_text(), {
                "dusk-blue": {"en": "Blue", "de": "Blau", "fr": "Bleu"}}, [], lang)))
        path = "blocks/dusk.json"
        doc = pack.read(self.root / path)
        for kind, graph in (("tame", "dusk-moves"), ("wild", "dusk-bare")):
            doc["animations"].setdefault(graph, {})["flightRoles"] = {"grounded": "Idle", "looks": "mod"}
            for end in ("", "-dusk-blue"):
                doc["creatures"][kind + "-dusk" + end] = {"animation": graph, "ai": {"flight": dict(blocks.FLIGHT)}}
        self.write(path, doc)
        pack.checked(self.root)
        for name, creature in doc["creatures"].items():
            with self.subTest(name=name):
                flight = creature["ai"].pop("flight")
                self.write(path, doc)
                with self.assertRaisesRegex(ValueError, name + ": expected ai.flight"):
                    pack.checked(self.root)
                creature["ai"]["flight"] = flight
                graph = doc["animations"][creature["animation"]]
                roles = graph.pop("flightRoles")
                self.write(path, doc)
                with self.assertRaisesRegex(ValueError, name + ": expected flightRoles"):
                    pack.checked(self.root)
                graph["flightRoles"] = roles

    def test_effect_prop_needs_its_template_and_its_own_static_model(self):
        block = pack.read(self.root / "blocks/dusk.json")
        block["vfx"]["track"]["particles"][0]["model"] = "prop:example.nest"
        self.write("blocks/dusk.json", block)
        with self.assertRaisesRegex(ValueError, "missing effect prop example.nest"):
            pack.checked(self.root)
        name = "models/mounts/dusk/nest"
        guid = str(uuid.uuid5(uuid.UUID("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77"), f"example:model:{name}"))
        self.write("content/nest.json", {"templates": {"add": [{"name": "example.nest", "fields": {"ModelResource.model": guid}}]}})
        with self.assertRaisesRegex(ValueError, "missing model for effect prop"):
            pack.checked(self.root)
        recipe = pack.read(self.root / "assets/cook.json")
        recipe["steps"].append({"op": "model", "name": name, "gltf": f"../{name}.glb", "lods": [f"../{name}_lod1.glb"]})
        self.write("assets/cook.json", recipe)
        for end in (".glb", "_lod1.glb"):
            self.write(name + end, b"fixture")
        files = pack.checked(self.root)
        self.assertIn("content/nest.json", files)
        self.assertIn(name + "_lod1.glb", files)
        import leg_order
        self.assertEqual([], leg_order.files_for("dusk", self.root))

    def test_each_file_matters(self):
        for path in pack.checked(self.root):
            with self.subTest(path=path):
                file = self.root / path
                saved = file.read_bytes()
                file.unlink()
                with self.assertRaisesRegex(ValueError, "missing"):
                    pack.checked(self.root)
                file.write_bytes(saved)

    def test_legs_come_from_the_pack_draft_and_leave_the_rider_alone(self):
        import leg_order

        leg = {"key": "left", "joints": [["arm_L"], ["foot_L", "toe_L"]], "sole": "sole_L"}
        self.write("mounts/drafts/dusk.json", {"skeleton": {"legs": [leg, {"key": "right", "like": "left"}]}})
        for suffix in ("", "_bare_lod3", "-clips", "-rider"):
            self.write(f"models/mounts/dusk/dusk{suffix}.glb", b"fixture")
        chains, along, soles = leg_order.mount_legs("dusk", self.root)
        self.assertEqual(chains, [("arm_L", "foot_L"), ("arm_R", "foot_R")])
        self.assertEqual(along, {"toe_L": "foot_L", "toe_R": "foot_R"})
        self.assertEqual(list(soles), ["sole_L", "sole_R"])
        self.assertEqual({p.name for p in leg_order.files_for("dusk", self.root)}, {"dusk.glb", "dusk_bare_lod3.glb", "dusk-clips.glb"})

    def test_gaps_like_reuses_the_requested_base_creature_only_for_the_same_walker(self):
        self.write("mounts/horse.json", {"creature": {"tame": "war-horse"}})
        profile = {"creature": "kiln-warhorse:war-horse", "body": {"walkerRadius": 1}}
        self.write("pets/clearance.json", {"profiles": [profile]})
        self.assertEqual(blocks.base_clearance(self.root, "kiln-warhorse", "horse", profile["body"]), profile)
        self.assertIsNone(blocks.base_clearance(self.root, "kiln-warhorse", "horse", {"walkerRadius": 2}))
        self.assertIsNone(blocks.base_clearance(self.root, "kiln-warhorse", "unknown", profile["body"]))

    def test_sound_drafts_replace_old_takes_and_must_belong_to_this_pack(self):
        index = {**pack.read(self.root / "riders.json"), "sounds": ["dusk-call"]}
        self.write("riders.json", index)
        recipe = {**pack.read(self.root / "assets/cook.json"), "guidNamespace": "own"}
        recipe["steps"].append({"tool": "soundcook", "op": "sound", "name": "old", "src": "../audio/old.wav"})
        draft = {"guidNamespace": "own", "steps": [
            {"tool": "soundcook", "op": "sound", "name": "take", "src": "../audio/call.wav"},
            {"tool": "soundcook", "op": "cue", "name": "dusk-call", "sounds": ["take"]}]}
        self.write("mounts/drafts/dusk.audio.json", draft)
        fresh = pack.with_audio(self.root, recipe, index)
        self.assertEqual(fresh["steps"], recipe["steps"][:-1] + draft["steps"])
        self.assertEqual(fresh, pack.with_audio(self.root, fresh, index))
        self.write("assets/cook.json", fresh)
        with self.assertRaisesRegex(ValueError, "call.wav"):
            pack.checked(self.root)
        self.write("audio/call.wav", b"recording")
        self.write("audio/discard.wav", b"unused")
        self.assertEqual(["audio/call.wav"], [p for p in pack.checked(self.root) if p.endswith(".wav")])
        self.write("riders.json", {**index, "sounds": ["other"]})
        with self.assertRaisesRegex(ValueError, "riders.json sounds"):
            pack.checked(self.root)
        with self.assertRaisesRegex(ValueError, "guidNamespace"):
            pack.with_audio(self.root, {**recipe, "guidNamespace": "elsewhere"}, index)

    def test_a_resting_state_still_needs_its_clips_and_graph_entry(self):
        path = "blocks/dusk.json"
        blocks = pack.read(self.root / path)
        graph = blocks["animations"]["dusk-moves"]
        graph.update(fall="fall", feet={"off": ["Fall", "kiln-warhorse:rest"]})
        self.write(path, blocks)
        pack.checked(self.root)
        graph["feet"]["off"].append("bed_down")
        self.write(path, blocks)
        with self.assertRaisesRegex(ValueError, "feet.off state bed_down"):
            pack.checked(self.root)

    def test_custom_state_names_do_not_change_animation_or_engine_names(self):
        graph = {"states": {"turn": {"clip": "turn", "then": "jump"}, "jump": {"blend": {"input": "gait"}}},
                 "walk": {"blend": {"input": "moveDirection"}}, "gaits": [{"state": "turn"}, {"state": "Run"}],
                 "layers": [{"name": "face", "states": {"jump": {"clip": "jump"}}}], "feet": {"off": ["jump", "dead"]}}
        fixed = game.pack_graph(graph)
        self.assertEqual(fixed["states"]["kiln-warhorse:turn"], {"clip": "turn", "then": "kiln-warhorse:jump"})
        self.assertEqual(fixed["states"]["kiln-warhorse:jump"]["blend"]["input"], "kiln-warhorse:gait")
        self.assertEqual(fixed["walk"], graph["walk"])
        self.assertEqual(fixed["gaits"], [{"state": "kiln-warhorse:turn"}, {"state": "Run"}])
        self.assertIn("kiln-warhorse:jump", fixed["layers"][0]["states"])
        self.assertEqual(fixed["feet"]["off"], ["kiln-warhorse:jump", "dead"])      # Kiln refuses a graph whose feet name a state it hasn't


class RiderLists(unittest.TestCase):
    """A state of the player's graph holds the poses of several animals. One without a clip in it, and Kiln refuses them all."""
    ASKS = {"short": "7", "own": ["air_perch_in", "air_perch"], "through": {"perch_in": "air_perch_in", "perch": "air_perch", "perch_look": "air_perch"}, "bare": ["sit", "climb"], "holds": ["sit", "climb"],
            "without": ["saddle_air_crash", "saddle_air_glide"], "bare_air": {"also": ["glide", "takeoff", "perch"], "through": {"brake": "glide", "perch_look": "perch", "perch_in": "perch"}}}

    def setUp(self):
        self.one = one = game.Animal.__new__(game.Animal)
        one.key, one.code, one.has, one.states, one.notes, one.in_step = "dusk", {"rider": self.ASKS}, {"walk"}, set(), [], lambda: False

    def lists(self, *clips):
        self.one.notes.clear()
        made = self.one.seats({"missing": {}}, list(clips))
        self.without = made.pop("without")
        return made, " ".join(self.one.notes)

    def test_empty_lists_override_the_draft_in_the_finished_description(self):
        # No perch poses yet, and both previously missing saddle clips now exist.
        rider = self.ASKS | self.one.seats({"missing": game.LEGS}, ["saddle_air_crash", "saddle_air_glide"])
        self.assertEqual(rider["own"], [])
        self.assertEqual(rider["without"], [])
        self.assertEqual(rider["through"], {})

    def test_what_is_made_goes_as_the_draft_has_it(self):
        made, notes = self.lists("saddle_walk", "saddle_air_perch_in", "saddle_air_perch", "bare_sit", "bare_climb", "bare_air_glide", "bare_air_takeoff", "bare_air_perch", "saddle_air_glide")
        self.assertIn("saddle_air_crash", self.without)
        self.assertNotIn("saddle_air_glide", self.without)
        self.assertEqual(made, {**{k: v for k, v in self.ASKS.items() if k not in ("short", "without")}, "own": ["air_perch", "air_perch_in"]})
        self.assertNotIn("made yet", notes)

    def test_what_has_no_clip_yet_is_left_out_and_said(self):
        made, notes = self.lists("saddle_walk", "saddle_air_perch", "bare_sit", "bare_air_takeoff", "bare_air_perch")
        self.assertEqual(made, {"own": ["air_perch"], "through": {"perch": "air_perch", "perch_look": "air_perch"}, "bare": ["sit"], "holds": ["sit"],
                                "bare_air": {"also": ["takeoff", "perch"], "through": {"perch_look": "perch"}}})
        for clip in ("saddle_air_perch_in", "bare_climb", "bare_air_glide"):
            self.assertIn(clip, notes)
        self.assertEqual(self.lists("saddle_walk", "bare_air_perch")[0], {"own": [], "through": {}, "bare": [], "holds": [], "bare_air": False})


class Heights(unittest.TestCase):
    def test_finished_pack_contains_both_mounts_and_their_own_art(self):
        repo = Path(__file__).resolve().parents[2]
        root = repo / "packs/heights"
        files = set(pack.checked(root))
        self.assertEqual(pack.read(root / "riders.json")["mounts"], ["salamander", "gryphon"])
        self.assertIn("content/gryphon-nest.json", files)
        self.assertIn("models/textures/gryphon/armour_l2_soft_glow.png", files)
        self.assertFalse(any(p.startswith(("art/", "mounts/drafts/", "models/textures/armour/")) for p in files))
        for lang in ("en", "de", "fr"):
            table = f"i18n/{lang}.json"
            self.assertFalse(pack.read(root / table).keys() & pack.read(repo / table).keys())
        steps = pack.read(root / "assets/cook.json")["steps"]
        looks = {s["name"]: s for s in steps if s["op"] == "model" and s["name"].startswith("models/looks/")}
        self.assertEqual(len(looks), 12)
        for look in looks.values():
            self.assertEqual(len(look["lods"]), 3)
        for coat in ("gryphon-gold", "gryphon-storm", "salamander-ember", "salamander-ash"):
            for item in ("t1", "t4"):
                self.assertEqual(looks[f"models/looks/{coat}-{item}"]["materialMap"]["armour_soft"],
                                 f"salamander.armour.{item}.soft")
        for coat, suffix in (("gold", ""), ("storm", "-storm")):
            for item in ("t1", "t4", "l2"):
                look = looks[f"models/looks/gryphon-{coat}-{item}"]
                levels = [f"../models/mounts/gryphon/armour/{item}{suffix}{lod}.glb" for lod in ("", "_lod1", "_lod2", "_lod3")]
                self.assertEqual([look["gltf"], *look["lods"]], levels)


if __name__ == "__main__":
    unittest.main()
