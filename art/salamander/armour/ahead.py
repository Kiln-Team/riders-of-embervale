# SPDX-License-Identifier: MIT
"""What an armor hides of the way ahead: python3 -B -m salamander.armour.ahead KEY... (from art/). The mod's own saddle camera (9.67 m from the middle of the salamander's room, 12 degrees down, 60 degrees from top to bottom, the
shape of a 1080p picture): how much of the middle third of the picture (its width) the animal and its rider cover, bare and in the armor, on average over a clip; and of the middle ninth. At most 5 points more."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "kit/model")]
from kit import clips, glb, make  # noqa: E402
from kit.film import ridden  # noqa: E402

EYE, AT, W, H = np.array([0, 3.361, -10.288]), np.array([0, 1.35, -.825]), 640, 360
MODELS = ART.parent / "packs/heights" / "models/mounts/salamander"


def load(path):
    doc, blob = glb.read(path)
    out = []
    for p in doc["meshes"][0]["primitives"]:
        a = {k: glb.numbers(doc, blob, i, k == "WEIGHTS_0") for k, i in p["attributes"].items()}
        out.append((a["POSITION"].astype(float), glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int), a["JOINTS_0"].astype(int), a["WEIGHTS_0"].astype(float)))
    return [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]], out


def seen(model, M, limbs):
    z = EYE - AT
    z = z / np.linalg.norm(z)
    x = np.cross([0, 1, 0], z)
    x /= np.linalg.norm(x)
    y, k = np.cross(z, x), H / 2 / np.tan(np.radians(30))
    im = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(im)

    def flat(P):
        q = P - EYE
        return np.stack([W / 2 + q @ x * k / -(q @ z), H / 2 - q @ y * k / -(q @ z)], 1), k / -(q @ z)
    for P, F, j, w in model[1]:
        X = np.einsum("nk,nkab->nab", w, M[j])
        s = flat(np.einsum("nab,nb->na", X[:, :, :3], P) + X[:, :, 3])[0]
        for t in s[F]:
            d.polygon([tuple(p) for p in t], fill=255)
    for a, b, r0, r1, *_ in ridden.PARTS:
        t = np.linspace(0, 1, 12)[:, None]
        s, f = flat(limbs[a] + (limbs[b] - limbs[a]) * t)
        for (u, v), r in zip(s, (r0 + (r1 - r0) * t[:, 0]) * f):
            d.ellipse([u - r, v - r, u + r, v + r], fill=255)
    m = (np.asarray(im) > 127)[:, W // 3:2 * W // 3]
    return 100 * m.mean(), 100 * m[H // 3:2 * H // 3].mean()


rig = make.rig_of("salamander", pack=make.ROOT / "packs/heights")
bare = load(MODELS / "salamander_lod1.glb")
arms = {k: load(MODELS / f"armour/{k}_lod1.glb") for k in sys.argv[1:]}
for clip in ("walk", "trot", "gallop"):
    c, limbs = clips.of(rig)[clip](), ridden.places("saddle_" + clip, "salamander")[0]
    got = {}
    for i in np.linspace(0, len(c.frames) - 1, 8, endpoint=False).astype(int):
        moves = c.frames[i]
        root = moves.get(rig.animal["skeleton"]["root"], np.eye(4))
        for name, model in {"bare": bare, **arms}.items():
            M = np.array([moves.get(j, root) for j in model[0]])[:, :3]
            got.setdefault(name, []).append(seen(model, M, limbs[i % max(len(limbs) - 1, 1)]))
    g = {k: np.mean(v, 0) for k, v in got.items()}
    print(f"{clip:12} bare {g['bare'][0]:.1f} % of the middle third, {g['bare'][1]:.1f} % of the middle ninth;", "; ".join(f"{k} +{g[k][0] - g['bare'][0]:.1f} and +{g[k][1] - g['bare'][1]:.1f} points" for k in arms))
