# SPDX-License-Identifier: MIT
"""The finished model with its pictures, for look.py: python3 art/gryphon/show.py OUT.npz [MODEL.glb] [--pose POSE.npz] [--materials gryphon.%s.gold]
A model with an armor on (models/mounts/gryphon/armour/KEY.glb) finds that armor's materials in art/armour/mounts/gryphon-KEY.json.
POSE.npz: `names` and `M` [joints, 4, 4], moves from rest."""
import json
import os
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art"))
from kit import glb  # noqa: E402

a = sys.argv[1:]
opt = {}
for k in ("--pose", "--materials"):
    if k in a:
        i = a.index(k)
        opt[k] = a[i + 1]
        del a[i:i + 2]
out, src = a[0], Path(a[1]) if len(a) > 1 else ROOT / "packs/heights" / "models/mounts/gryphon/gryphon.glb"
book = json.loads((ROOT / "packs/heights" / "blocks/gryphon.materials.json").read_text())["materials"]
worn = ROOT / "packs/heights" / f"art/armour/mounts/gryphon-{src.stem.partition('_')[0].partition('-')[0]}.json"
worn = json.loads(worn.read_text(encoding="utf-8")) if src.parent.name == "armour" and worn.exists() else {"materials": {}, "wears": {}}
book |= worn["materials"]
form = opt.get("--materials", "gryphon.%s.gold")
doc, blob = glb.read(src)
names = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]
z = {}
if "--pose" in opt:
    p = np.load(opt["--pose"], allow_pickle=True)
    M = np.tile(np.eye(4), (len(names), 1, 1))
    for n, m in zip(p["names"], p["M"]):
        if str(n) in names:
            M[names.index(str(n))] = m
    z["M"] = M
for p in doc["meshes"][0]["primitives"]:
    k = doc["materials"][p["material"]]["name"]
    q = {n: glb.numbers(doc, blob, i, n in ("WEIGHTS_0", "COLOR_0")) for n, i in p["attributes"].items()}
    z |= {k + ".P": q["POSITION"], k + ".F": glb.numbers(doc, blob, p["indices"]).reshape(-1, 3), k + ".UV": q["TEXCOORD_0"], k + ".J": q["JOINTS_0"], k + ".W": q["WEIGHTS_0"]}
    if "COLOR_0" in q:
        z[k + ".rgb"] = q["COLOR_0"][:, :3]
    b = book.get(worn["wears"].get(k)) or book.get(form % k) or book.get("gryphon." + k)
    if b is None:
        print("no material for", k)
        continue
    for what, key in (("albedo", "albedo"), ("normal", "normal"), ("orm", "metallicRoughness")):
        if key in b:
            f = ROOT / "packs/heights" / b[key]
            if not f.exists():                                           # a sparse checkout: the main mod's own pictures, put aside
                f = Path(os.environ.get("MAIN_TEXTURES", ".")) / f.name
            z[f"{k}.{what}"] = np.array(str(f))
    if isinstance(b.get("emissive"), dict) and "map" in b["emissive"]:
        f = ROOT / "packs/heights" / b["emissive"]["map"]
        z[k + ".glow"], z[k + ".bright"] = np.array(str(f if f.exists() else Path(os.environ.get("MAIN_TEXTURES", ".")) / f.name)), np.array(float(b["emissive"].get("strength", 1)))
    if "tint" in b:
        c = np.array([int(b["tint"][i:i + 2], 16) / 255 for i in (1, 3, 5)]) ** 2.2
        z[k + ".rgb"] = np.tile(c, (len(z[k + ".P"]), 1)) * z.get(k + ".rgb", 1.)
    if "roughness" in b:
        z[k + ".rough"] = np.array(b["roughness"])
    if b.get("kind") == "dithered":
        z[k + ".cut"] = np.array(1)
np.savez(out, **z)
