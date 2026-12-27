#!/usr/bin/env python3
"""Puts the dragon's own armor, the Stolen Night, into the mod: python3 art/dragon/armour/join.py [MOD] [--check]   (needs numpy, for art/dragon/size.py)

art/tools/join_mount_armours.py can't: it knows one model for an animal's coats and the horse's item names, and she has two bodies, a name of her own for it, a size of her own, and her own skin changes with it.
All that is said in night.json beside this script. Written, the same each time however often it runs:

  models/sized/dragon_night*.glb           her armored models in the size the game has her in (art/dragon/size.py)
  blocks/dragon-armour.materials.json      the metal, and her skin painted into the night
  assets/cook.json                         two model steps, "models/looks/dragon-a-night" (dark) and "models/looks/dragon-b-night" (copper), behind her own two

One that contradicts itself or the mod stops everything, and then nothing is written. Run it after art/tools/round_looks.py, for the sized models are made of the rounded ones. Then cook. What the code still has to do: HANDOVER.md."""
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "tools"))
import join_armours as J  # noqa: E402

MADE_BY = "Made by art/dragon/armour/join.py from art/dragon/armour/night.json: change it there."
BLOCKS = "blocks/dragon-armour.materials.json"
OWN = {"a": "models/dragon", "b": "models/dragon_b"}
SIZE = "art/dragon/size.py"


def pictures(block):
    for value in block.values():
        value = value.get("map") if isinstance(value, dict) else value
        if isinstance(value, str) and value.endswith(".png"):
            yield value


def steps(mod, doc, cook):
    own, made = {s["name"]: s for s in cook["steps"] if s.get("op") == "model"}, []
    known = {**doc["materials"], **{name: 0 for file in (mod / "blocks").glob("*.json") if file.name != Path(BLOCKS).name for name in J.read_json(file, comments=True).get("materials", {})}}
    twice = [name for file in (mod / "blocks").glob("*.json") if file.name != Path(BLOCKS).name for name in J.read_json(file, comments=True).get("materials", {}) if name in doc["materials"]]
    files = [f for m in doc["models"].values() for f in (m["gltf"], *m["lods"])]
    gone = [f for f in dict.fromkeys([*files, *(p for b in doc["materials"].values() for p in pictures(b))]) if not (mod / f).is_file()]
    if gone or twice or set(doc["models"]) != set(OWN):
        raise J.Stop(f"not there: {gone}; in another file already: {twice}; for {sorted(doc['models'])}, she has {sorted(OWN)}")
    used = set()
    for coat, name in OWN.items():
        hers, model = own[name], doc["models"][coat]
        joints = J.Model.of(mod / "assets" / hers["gltf"]).joints
        for f in (model["gltf"], *model["lods"]):
            J.same_bones(f"{coat}-{doc['armour']}", mod / f, joints)
        drawn = sorted({m for f in (model["gltf"], *model["lods"]) for m in J.Model.of(mod / f).materials})
        nameless = [m for m in drawn if doc["wears"].get(m) not in known]
        if nameless or len(drawn) > J.MOST_MATERIALS:
            raise J.Stop(f"{model['gltf']}: {len(drawn)} materials (at most {J.MOST_MATERIALS}), and nothing says what {nameless} is")
        used.update(drawn)
        sized = [f"../models/sized/dragon_{Path(f).name}" for f in (model["gltf"], *model["lods"])]
        look = f"{J.LOOKS}dragon-{coat}-{doc['armour']}"
        made.append({"tool": "modelcook", "op": "model", "gltf": sized[0], "lods": sized[1:], "pixelSizes": model["pixelSizes"], "skeleton": hers["skeleton"], "materialMap": {m: doc["wears"][m] for m in drawn},
                     "bounds": hers["bounds"], "name": look, "stem": look.replace("/", "_"), "mode": "new", "comment": MADE_BY})
    if idle := set(doc["wears"]) - used | set(doc["materials"]) - set(doc["wears"].values()):
        raise J.Stop(f"nothing is drawn with {sorted(idle)}")
    return made


def main():
    check, args = "--check" in sys.argv, [a for a in sys.argv[1:] if a != "--check"]
    mod = Path(args[0]).resolve() if args else HERE.parents[2]
    try:
        doc, cook = J.read_json(HERE / "night.json"), J.read_json(mod / "assets/cook.json")
        made = steps(mod, doc, cook)
    except J.Stop as e:
        sys.exit(f"STOPPED, nothing is written: {e}")
    kept = [s for s in cook["steps"] if s.get("comment") != MADE_BY]
    at = max(i for i, s in enumerate(kept) if s.get("name") in OWN.values()) + 1
    old = []
    for name, text in {BLOCKS: J.as_json({"format": 1, "comment": MADE_BY, "materials": doc["materials"]}), "assets/cook.json": J.as_json({**cook, "steps": kept[:at] + made + kept[at:]})}.items():
        if not (mod / name).is_file() or (mod / name).read_text(encoding="utf-8") != text:
            old.append(name)
            check or (mod / name).write_bytes(text.encode("utf-8"))
    size = subprocess.run([sys.executable, "-B", str(mod / SIZE), str(mod), *(["--check"] if check else [])])
    for s in made:
        print(s["name"], J.id_of("model", s["name"]), s["gltf"])
    print("would write:" if check else "written:", ", ".join(old) or "nothing, all of it was there already")
    sys.exit(size.returncode or bool(check and old))


if __name__ == "__main__":
    main()
