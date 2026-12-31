#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Check, cook in a temporary folder, or write a separate data-only Riders pack."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import uuid
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import join_armours as armour  # noqa: E402

BASE = "kiln-warhorse"


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def with_audio(root, recipe, index):
    """A pack's sound tables are regenerated together, including when a take goes away."""
    audio = []
    for key in index["mounts"]:
        path = root / "mounts" / "drafts" / f"{key}.audio.json"
        if not path.exists():
            continue
        draft = read(path)
        if not draft.get("guidNamespace") or draft["guidNamespace"] != recipe.get("guidNamespace"):
            raise ValueError(f"{path}: guidNamespace must match the pack's cook.json")
        if any(s.get("tool") != "soundcook" for s in draft["steps"]):
            raise ValueError(f"{path}: expected soundcook steps")
        audio.extend(draft["steps"])
    other = [s for s in recipe["steps"] if s.get("tool") != "soundcook"]
    if sorted(s["name"] for s in audio if s["op"] == "cue") != sorted(index.get("sounds", [])):
        raise ValueError("riders.json sounds must match the audio drafts")
    return {**recipe, "steps": other + audio}


def strings(data):
    if isinstance(data, str):
        yield data
    elif isinstance(data, (list, dict)):
        for value in data.values() if isinstance(data, dict) else data:
            yield from strings(value)


def block_files(doc):
    """A block may also refer to assets by id, including ones from another mod."""
    return {s for s in strings(doc) if ":" not in s and s.endswith((".png", ".wav", ".ogg", ".flac", ".spv"))}


def checked(folder):
    """Only referenced runtime files, never drafts, working models, test placeholders or a previous cook."""
    root = folder.resolve()
    files = set()
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    def add(name):
        path = root / name
        if path.is_symlink():
            raise ValueError(f"pack file must not be a symlink: {name}")
        path = path.resolve()
        if not path.is_relative_to(root) or not path.is_file() or not path.stat().st_size:
            errors.append(f"missing or empty file {name}")
            return False
        relative = path.relative_to(root).as_posix()
        if relative.startswith(("art/", "mounts/drafts/", "assets/cooked/")) or path.suffix.lower() in {".dll", ".exe"}:
            errors.append(f"not a runtime file {name}")
            return False
        files.add(relative)
        return True

    def data(name):
        return read(root / name) if add(name) else {}

    mod, index, recipe = map(data, ("kiln.mod.json", "riders.json", "assets/cook.json"))
    add("mod-icon.png")                                                # a pack's own picture in the launcher and in Kiln's menu
    if (root / "assets/assets.json").exists():
        add("assets/assets.json")
    require(mod.get("side") == "both" and mod.get("clients") == "mod" and not mod.get("entryAssembly"),
            "expected data only, side both and clients mod")
    require(mod.get("id") and mod.get("id") != BASE and mod.get("name") and mod.get("version"), "missing pack identity")
    require(mod.get("dependencies", {}).get(BASE) and mod.get("apiVersion"), "missing Riders dependency or API version")
    require(recipe.get("mod") == mod.get("id"), "cook's mod must match the manifest")
    require(index.get("pack") == 1, "expected riders.json pack 1")
    keys = index.get("mounts", [])
    require(keys and len(keys) == len(set(keys)), "expected distinct mount keys")
    tables = {lang: data(f"i18n/{lang}.json") for lang in ("en", "de", "fr")}
    for lang, entries in tables.items():
        if lang != "en":
            for key, text in tables["en"].items():
                line = entries.get(key, {})
                require(line.get("en") == text and line.get("text"), f"{lang}: untranslated or stale {key}")
    sections = {}
    for path in sorted((root / "blocks").glob("*.json")):
        doc = data(path.relative_to(root))
        for kind, rows in doc.items():
            if isinstance(rows, dict):
                sections.setdefault(kind, {}).update(rows)
        for name in sorted(block_files(doc)):
            add(name)
    require(set(index.get("effects", [])) == set(sections.get("vfx", {})), "riders.json effects must match blocks")
    for path in (root / "pets").glob("*.json"):
        add(path.relative_to(root))
    steps = recipe.get("steps", [])
    cues = [s["name"] for s in steps if s.get("tool") == "soundcook" and s["op"] == "cue"]
    require(sorted(index.get("sounds", [])) == sorted(cues), "riders.json sounds must match the cook's cues")
    models = {s["name"] for s in steps if s.get("op") == "model"}
    skeletons = {s["name"] for s in steps if s.get("op") == "skeleton"}
    # Effects can draw a prop from this pack. Ship its template along with the model
    # and catch a missing or stale ModelResource before a player sees an empty nest.
    props = {ref[5:] for ref in strings(sections.get("vfx", {})) if ref.startswith(f"prop:{mod.get('id')}.")}
    if props:
        model_ids = {s.get("guid") or str(uuid.uuid5(uuid.UUID("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77"),
                     f"{recipe['mod']}:model:{s.get('guidName') or s['name']}")) for s in steps if s.get("op") == "model"}
        for path in sorted((root / "content").glob("*.json")):
            for thing in read(path).get("templates", {}).get("add", []):
                if thing.get("name") in props:
                    add(path.relative_to(root))
                    props.remove(thing["name"])
                    require(thing.get("fields", {}).get("ModelResource.model") in model_ids,
                            f"{thing['name']}: missing model for effect prop")
        for name in sorted(props):
            require(False, f"missing effect prop {name}")
    for step in steps:
        if step.get("tool") == "soundcook" and step["op"] == "sound":
            add("assets/" + step["src"])
        look = step.get("op") == "model" and step["name"].startswith(armour.LOOKS)
        mapping = step.get("materialMap", {})
        levels = [step.get("gltf"), *step.get("lods", [])]
        if look:
            require(all(levels) and len(levels) == len(step.get("pixelSizes", [])),
                    f"{step['name']}: missing armour level")
        for src in levels:
            if not src or not add("assets/" + src) or not look:
                continue
            try:
                drawn = armour.Model(root / "assets" / src).materials
            except armour.Stop as exc:
                raise ValueError(str(exc)) from exc
            for slot in drawn:
                require(slot in mapping, f"{step['name']}: {src} has no mapping for {slot}")
        for slot, name in mapping.items():
            if look:
                # A separate client cook cannot use a material GUID generated by a dependency.
                require(isinstance(name, str) and isinstance(sections.get("materials", {}).get(name), dict),
                        f"{step['name']}: {slot} needs a local material block, got {name}")
            elif isinstance(name, str) and not name.startswith("@"):
                require(name in sections.get("materials", {}) or len(name) == 36, f"missing material {name}")
    for key in keys:
        mount = data(f"mounts/{key}.json")
        if not mount:
            continue
        require(mount.get("key") == key, f"wrong mount key in {key}")
        require(key in skeletons, f"{key}: missing skeleton step")
        require(any(s.get("skeleton") == key and s.get("clips") for s in steps), f"{key}: missing animal clips")
        names = mount["names"]
        require(names["body"] in sections.get("bodies", {}), f"{key}: missing body")
        graph = sections.get("animations", {}).get(names["graph"], {})
        require(graph and all(name.startswith(BASE + ":") for name in graph.get("states", {})), f"{key}: missing or unqualified animation graph")
        for name in graph.get("feet", {}).get("off", []):
            require(name in graph.get("states", {}) or name.lower() in {field.lower() for field in graph},
                    f"{key}: missing feet.off state {name}")
        require(mount["coats"], f"{key}: no coats")
        # Check the finished description independently of the generators. Wild bodies
        # may use a different graph, and some use Kiln's flight only during taming.
        parts = mount.get("parts", {})
        herd = parts.get("herds") or {}
        flies = any(part not in (None, False) for part in (
            parts.get("flies"), parts.get("clings"), (parts.get("swims") or {}).get("dive")))
        wild_flight = any(herd.get(game) not in (None, False) for game in ("hunts", "steals", "baits"))
        for i, coat in enumerate(mount["coats"]):
            name = coat["key"]
            for which in ("tame", "wild"):
                if prefix := mount["creature"].get(which):
                    creature = prefix if i == 0 else f"{prefix}-{name}"
                    require(creature in sections.get("creatures", {}), f"{key}: missing creature {creature}")
                    if flies or (which == "wild" and wild_flight):
                        block = sections.get("creatures", {}).get(creature, {})
                        flight = block.get("ai", {}).get("flight") or {}
                        require(flight.get("startsFlying") is False and flight.get("fallsWhenHit") is False,
                                f"{creature}: expected ai.flight with startsFlying and fallsWhenHit false")
                        animation = sections.get("animations", {}).get(block.get("animation"), {})
                        roles = animation.get("flightRoles") or {}
                        require(roles.get("grounded") == "Idle" and roles.get("looks") == "mod",
                                f"{creature}: expected flightRoles on its animation graph")
            for section in ("coat", "livery"):
                require(tables["en"].get(f"{section}/{name}"), f"no {section} name for {name}")
            for field in ("model", "bare"):
                if field == "model" or coat.get(field):
                    require(coat.get(field) in models, f"{name}: missing {field} model")
            for group in ("portraits", "hud"):
                for end in ("", "-small"):
                    add(f"icons/{group}/{coat.get('portrait', name)}{end}.png")
            for armor in (mount.get("parts", {}).get("armour") or {}).get("made", []):
                require(f"models/looks/{name}-{armor}" in models, f"{name}: missing armour {armor}")
        if mount.get("rider", {}).get("clips"):
            require("player_skeleton" in recipe.get("inputs", {}), f"{key}: no player skeleton input")
            require(any(s.get("skeleton") == "@player_skeleton" and any(n.startswith(f"{key}.") for n in s.get("clips", {})) for s in steps),
                    f"{key}: missing rider clips")
    if errors:
        raise ValueError("\n".join(dict.fromkeys(errors)))
    return sorted(files)


def package(root, files, destination):
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=destination.parent) as tmp:
        made = Path(tmp) / "pack.kiln"
        with zipfile.ZipFile(made, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
            for name in files:
                archive.write(root / name, name)
        with zipfile.ZipFile(made) as archive:
            if bad := archive.testzip():
                raise ValueError(f"bad archive entry {bad}")
        os.replace(made, destination)


def prepare(root, stage, cook):
    """Cook the selected inputs alone. Kiln's generated asset list must travel in the read-only archive."""
    for name in checked(root):
        target = stage / name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(root / name, target)
    cook(stage)
    if not (stage / "assets/assets.json").is_file():
        raise ValueError("cook did not write assets/assets.json")
    return checked(stage)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pack", type=Path)
    parser.add_argument("--check", action="store_true", help="check only (default)")
    parser.add_argument("--out", type=Path, help="the .kiln file to write")
    parser.add_argument("--cook", type=Path, metavar="ARCHIVE_DIR", help="trial cook against a separate server archive")
    parser.add_argument("--kiln", default="kiln", help="path to the Kiln CLI")
    args = parser.parse_args()
    root = args.pack.resolve()
    if args.check and (args.out or args.cook):
        parser.error("use --check alone")
    if args.out and args.out.suffix != ".kiln":
        parser.error("--out must name a .kiln file")
    try:
        with tempfile.TemporaryDirectory(prefix="riders-cook-") as tmp:
            if args.cook:
                def cook(stage):
                    env = dict(os.environ, KILN_DATA_DIR=str(Path(tmp) / "kiln-data"))
                    subprocess.run([args.kiln, "cook", stage, "--game", args.cook.resolve(), "--force"], check=True, env=env)
                stage = Path(tmp) / "pack"
                files = prepare(root, stage, cook)
                root = stage
            else:
                files = checked(root)
            if args.out:
                if "assets/assets.json" not in files:
                    raise ValueError("missing assets/assets.json: use --cook to generate it")
                package(root, files, args.out)
                print(f"{args.out}: {args.out.stat().st_size:,} bytes")
            print(f"{len(files)} files, {sum((root / f).stat().st_size for f in files):,} bytes before compression")
    except (KeyError, OSError, ValueError, subprocess.CalledProcessError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
