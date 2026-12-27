# SPDX-License-Identifier: MIT
"""Looks at movements in clay, quickly, on the processor alone: one stride as a sheet, or any row of pictures.

  python3 art/leopard/see.py sheet walk [--view side front back top near] [--n 12] [--who leopard horse] [--out FILE.jpg]

As a module: Cast (a body with its parts), draw (bones and cameras -> pictures)."""
import argparse
import os
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art"))
from kit import animal, body, clipfile, clips, glb  # noqa: E402
from kit.film import cpu  # noqa: E402
from kit.space import Ry, unit  # noqa: E402

OUT = Path(os.environ.get("LEOPARD_OUT", "out/mounts/leopard"))
CLAY = OUT / "clay/fine.npz"
QUICK = OUT / "clay/quick.npz"                                                       # both from skin.py


class Cast:
    """A body of flesh: parts (points at rest, triangles, joints, weights, colour) on named joints."""

    def __init__(self, names):
        self.names, self.parts = list(names), []

    def add(self, P, F, J, W, colour):
        J, W = np.asarray(J, int), np.asarray(W, float)
        if J.shape[1] < 4:
            J, W = (np.pad(x, ((0, 0), (0, 4 - x.shape[1]))) for x in (J, W))
        self.parts.append((np.asarray(P, float), np.asarray(F, int), J, W, colour))
        return self

    def bones(self, frames):
        """frames: [{joint: move}] -> [picture, joint, 4, 4]; a joint nobody moved stands still."""
        return np.array([[f.get(n, np.eye(4)) for n in self.names] for f in frames])


def clay(path=QUICK):
    z = np.load(path)
    c = Cast(str(n) for n in z["names"])
    for k in sorted({k[:-2] for k in z.files if k.endswith(".J")}):
        c.add(z[k + ".P"], z[k + ".F"], z[k + ".J"], z[k + ".W"], tuple(z[k + ".colour"]))
    return c


COLOUR = {"WH_Coat": (.27, .26, .245), "WH_Hair": (.13, .12, .11), "WH_Hoof": (.08, .07, .065), "WH_Eye": (.02, .02, .02), "WH_Leather": (.17, .10, .06), "WH_Cloth": (.20, .14, .12), "WH_Steel": (.30, .31, .32), "WH_Brass": (.34, .27, .14), "WH_Mouth": (.12, .08, .07)}


def horse(model="models/warhorse.glb"):
    doc, blob = glb.read(ROOT / model)
    c = Cast(doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"])
    for m in doc["meshes"]:
        for p in m["primitives"]:
            a = p["attributes"]
            P, J, W, F = (glb.numbers(doc, blob, i, real=r) for i, r in ((a["POSITION"], False), (a["JOINTS_0"], False), (a["WEIGHTS_0"], True), (p["indices"], False)))
            c.add(P, F.reshape(-1, 3), J, W, COLOUR.get(doc["materials"][p["material"]]["name"], (.25, .25, .25)))
    return c


def horse_clip(name):
    """[{joint: move}] of one of the shipped clips, and how fast it goes."""
    a = animal.load("horse")
    rig = body.Rig(str(ROOT / a["model"]["file"]), a)
    names = [n for n in rig.names]
    doc, blob = glb.read(ROOT / a["model"]["file"])
    s = doc["skins"][0]
    inv = glb.numbers(doc, blob, s["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
    inv = {doc["nodes"][j]["name"]: m for j, m in zip(s["joints"], inv)}
    w = clipfile.File(ROOT / a["model"]["clips"], rig).worlds(name, names)
    n = len(w[names[0]])
    return [{j: w[j][i] @ inv[j] for j in names if j in inv} for i in range(n)], rig


def tool():
    d = OUT / "tool"
    d.mkdir(parents=True, exist_ok=True)
    exe, src = d / "draw", ROOT / "art/kit/film/draw.cpp"
    if not exe.exists() or exe.stat().st_mtime < src.stat().st_mtime:
        subprocess.run(["g++", "-O3", "-march=native", "-ffast-math", "-std=c++17", "-pthread", "-o", str(exe), str(src)], check=True)
    return exe


def draw(cast, bones, cams, size=(480, 300), rays=2, stones=None, to=None, every=1):
    """bones [picture, joint, 4, 4], cams [picture, 8] (eye, at, degrees across, roll) -> pictures. to: a folder that keeps them as they are (side-00000.ppm)."""
    with tempfile.TemporaryDirectory(dir="/dev/shm") as t:
        t = Path(to or t)
        t.mkdir(parents=True, exist_ok=True)
        put = lambda name, x, kind: np.ascontiguousarray(x).astype(kind).tofile(t / name)
        at = np.cumsum([0] + [len(p[0]) for p in cast.parts])
        put("P", np.vstack([p[0] for p in cast.parts]), "<f4"), put("J", np.vstack([p[2] for p in cast.parts]), "<i4"), put("W", np.vstack([p[3] for p in cast.parts]), "<f4")
        put("F", np.vstack([p[1] + a for p, a in zip(cast.parts, at)]), "<i4"), put("C", np.vstack([np.tile(p[4], (len(p[1]), 1)) for p in cast.parts]), "<f4")
        put("hide.side", np.zeros(sum(len(p[1]) for p in cast.parts)), "u1"), put("bones", np.asarray(bones)[:, :, :3], "<f4"), put("cam.side", cams, "<f4")
        P, F = stones or (np.array([[0, -5, 0], [1, -5, 0], [0, -5, 1.0]]), np.array([[0, 1, 2]]))
        put("SP", P, "<f4"), put("SF", F, "<i4"), put("SC", np.tile((.30, .29, .27), (len(F), 1)), "<f4")
        d = np.asarray(cams)[:, :3] - np.asarray(cams)[:, 3:6]
        d[:, 1] = 0                                                              # the light always comes over the camera's right shoulder
        d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
        r = np.stack([d[:, 2], 0 * d[:, 0], -d[:, 0]], 1)
        put("sun", np.array([unit(np.array([0, .95, 0]) + .55 * a + .45 * b) for a, b in zip(d, r)]), "<f4")
        subprocess.run([str(tool()), str(t), "side", *map(str, size), str(rays), "0", str(len(cams)), str(every)], check=True)
        if to:
            return None
        return [Image.open(t / f"side-{i:05d}.ppm").copy() for i in range(0, len(cams), every)]


VIEWS = {"side": ((9.2, 1.45, 0), (0, 1.12, -.35), 38), "front": ((1.6, 1.7, 8.5), (0, 1.05, 0), 24), "back": ((-1.2, 2.2, -9.5), (0, 1.05, 0), 24), "top": ((.01, 11, -.3), (0, 1, -.35), 34),
         "near": ((5.2, 1.5, 5.8), (0, 1.1, -.1), 42), "feet": ((5.5, .55, .0), (0, .55, -.1), 38), "fore": ((3.6, 1.35, 1.6), (0, 1.1, .85), 38), "hind": ((3.8, 1.1, -1.6), (0, .85, -.95), 38)}


def stand(cam, x=0.0, z=0.0, turn=0.0):
    """A camera of VIEWS beside an animal that stands at x, z and looks round by `turn`."""
    (eye, at, angle), R = cam, Ry(turn)
    return [*(R @ np.array(eye, float) + [x, 0, z]), *(R @ np.array(at, float) + [x, 0, z]), angle, 0]


def sheet(pictures, across, labels=None):
    w, h = pictures[0].size
    rows = -(-len(pictures) // across)
    S = Image.new("RGB", (across * w, rows * h))
    d = ImageDraw.Draw(S)
    for i, p in enumerate(pictures):
        S.paste(p, (i % across * w, i // across * h))
        if labels:
            d.text((i % across * w + 5, i // across * h + 3), str(labels[i]), fill=(255, 230, 60))
    return S


def stride(who, name, n):
    """n poses spread over one stride, moved along the ground as they go -> (cast, bones, how far along each is)."""
    if who == "horse":
        frames, rig = horse_clip(name)
        q = next(g for g in rig.animal["gaits"].values() if name.startswith(g["clip"]))
        cast, m, v = horse(), q["frames"], q["speed"] if name == q["clip"] else q["also"][name.rsplit("_", 1)[1]]["speed"]
    else:
        a = animal.load(who)
        rig = body.Rig(str(ROOT / a["model"]["file"]), a)
        c = clips.of(rig)[name]()
        frames, cast, v, m = c.frames, clay(), c.speed[1], round((c.stride or c.seconds) * 60)
    some = [round(i * m / n) for i in range(n)]
    B = cast.bones([frames[i] for i in some])
    z = np.array([i / 60 * v for i in some])
    B[:, :, 2, 3] += z[:, None]
    return cast, B, z


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("what", choices=["sheet"])
    ap.add_argument("names", nargs="+")
    ap.add_argument("--view", nargs="+", default=["side"])
    ap.add_argument("--n", type=int, default=12)
    ap.add_argument("--across", type=int, default=4)
    ap.add_argument("--who", nargs="+", default=["leopard"])
    ap.add_argument("--size", type=int, nargs=2, default=[480, 300])
    ap.add_argument("--out", type=Path)
    a = ap.parse_args()
    for name in a.names:
        for who in a.who:
            cast, B, z = stride(who, name, a.n)
            for v in a.view:
                pics = draw(cast, B, [stand(VIEWS[v], z=q) for q in z], a.size)
                to = a.out or OUT / "try" / f"{who}-{name}-{v}.jpg"
                to.parent.mkdir(parents=True, exist_ok=True)
                sheet(pics, a.across, [f"{i / a.n:.2f}" for i in range(a.n)]).save(to, quality=88)
                print(to, flush=True)


if __name__ == "__main__":
    main()
