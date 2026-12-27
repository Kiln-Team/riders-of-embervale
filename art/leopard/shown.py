# SPDX-License-Identifier: MIT
"""The game's own leopard (glb, pictures, blocks) as a cast for stage.py: the film shows what the game will draw."""
import json
from pathlib import Path

import numpy as np
from PIL import Image

import see
from kit import glb

ROOT = Path(__file__).resolve().parents[2]
Image.MAX_IMAGE_PIXELS = None


def pictures(block, coat="snow"):
    m = json.loads((ROOT / "blocks/leopard.materials.json").read_text())["materials"]
    q = m.get(f"leopard.{block}.{coat}") or m[f"leopard.{block}"]
    load = lambda k, mode: np.asarray(Image.open(ROOT / q[k]).convert(mode)) if k in q else None  # noqa: E731
    hair = q.get("kind") == "dithered"
    a = load("albedo", "RGBA" if hair else "RGB")
    if "tint" in q:
        a = a.copy()
        a[..., :3] = np.clip(a[..., :3] * np.array(q["tint"][:3]), 0, 255)
    return dict(albedo=a, bumps=load("normal", "RGB"), hair=hair)


def cast(level=0):
    doc, blob = glb.read(ROOT / "models/mounts/leopard" / ("leopard.glb" if not level else f"leopard_lod{level}.glb"))
    c = see.Cast(doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"])
    c.painted = []
    for p in doc["meshes"][0]["primitives"]:
        g = lambda k, real=False: glb.numbers(doc, blob, p["attributes"][k], real)  # noqa: E731
        c.painted.append(dict(P=g("POSITION"), N=g("NORMAL"), J=g("JOINTS_0").astype(float), W=g("WEIGHTS_0", True), UV=g("TEXCOORD_0"), F=glb.numbers(doc, blob, p["indices"]).reshape(-1, 3), **pictures(doc["materials"][p["material"]]["name"])))
    return c
