# SPDX-License-Identifier: MIT
"""The full fox with all its hair, stood as an animal stands: no two legs in line, the head turned to whoever looks. Between whole.py and draw.py.

  python3 art/fox/stand.py WORK CLAY.npz [--views head34,whole,other,icon] [--head DEGREES]
  python3 art/fox/stand.py --fade red-icon.png fox.portrait.png

WORK/whole.npz becomes WORK/stood.npz (a strand goes with the skin at its root) and WORK/shots.json asks for three pictures of it in a studio."""
import argparse
import json
import shutil
import sys
from pathlib import Path

import numpy as np

sys.path[:0] = [str(Path(__file__).resolve().parent), str(Path(__file__).resolve().parents[1])]
import game  # noqa: E402  before the clips: those look for modules of their own first
from posture import pose  # noqa: E402
from kit import animal, body, glb  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
HEAD = ("eye", "iris", "pupil", "spark", "nose", "liner", "tooth", "gum", "tongue")


def combed(X, rest):
    """Behind the cheeks the collar runs over the neck's hair, and with the head turned a bundle of it comes to lie across the rest. What crosses its surroundings (17 cm) is cut short, so it ends underneath."""
    from scipy.ndimage import uniform_filter
    r0 = rest[:, 0]
    here = np.flatnonzero((r0[:, 2] > .75) & (r0[:, 2] < 1.62) & (r0[:, 1] > 1.25) & (r0[:, 1] < 2.07))
    x = X[here].astype("f8")
    d = np.diff(x, axis=1)
    long = np.linalg.norm(d, axis=2)
    d, mid = d / np.maximum(long, 1e-9)[..., None], (x[:, 1:] + x[:, :-1]) / 2
    low, cell = mid.min((0, 1)), .025
    g = ((mid - low) / cell).astype(int)
    size = g.max((0, 1)) + 1
    at = np.ravel_multi_index(g.reshape(-1, 3).T, size).reshape(g.shape[:2])
    V = np.stack([uniform_filter(np.bincount(at.ravel(), (d[..., k] * long).ravel(), size.prod()).reshape(size), 7, mode="constant").ravel() for k in range(3)], 1)
    V /= np.maximum(np.linalg.norm(V, axis=1), 1e-9)[:, None]
    along = (V[at] * d).sum(2)[:, 1:].min(1)
    keep = .30 + .70 * np.clip((along - .50) / .32, 0, 1)
    keep = np.where(long.sum(1) > .06, keep, 1)
    n = x.shape[1]
    t = keep[:, None] * np.arange(n)
    i = np.minimum(t.astype(int), n - 2)
    f, row = (t - i)[..., None], np.arange(len(x))[:, None]
    X[here] = x[row, i] * (1 - f) + x[row, i + 1] * f
    print("cut short behind the cheeks:", int((keep < .8).sum()), "of", len(here))


def fade(a, b):
    """The head's portrait on nothing: the neck goes out softly, behind and below."""
    from PIL import Image
    im = np.array(Image.open(a).convert("RGBA")).astype(float)
    h, w = im.shape[:2]
    y, x = np.mgrid[0:h, 0:w] / np.array([h, w]).reshape(2, 1, 1)
    k = np.clip((1 - np.hypot(np.maximum(x - .50, 0) / .47, np.maximum(y - .50, 0) / .47)) / .35, 0, 1)
    im[..., 3] *= k * k * (3 - 2 * k)
    Image.fromarray(im.round().astype("u1"), "RGBA").save(b, optimize=True)


def main():
    if sys.argv[1] == "--fade":
        return fade(*sys.argv[2:4])
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("work", type=Path)
    ap.add_argument("clay", type=Path)
    ap.add_argument("--views", default="head34,whole,other")
    ap.add_argument("--head", type=float, default=22)
    ap.add_argument("--wide", type=int, default=2560)
    o = ap.parse_args()
    a = animal.load("fox")
    rig = body.Rig(str(ROOT / a["model"]["file"]), a)
    doc, _ = glb.read(ROOT / "mounts/drafts/fox.glb")
    order = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]
    w8, x = game.Weights(o.clay, order), pose(rig, o.head)
    B = np.stack([x.get(n, np.eye(4)) for n in order]).astype("f4")
    z = dict(np.load(o.work / "whole.npz"))

    def moved(P, at, N=None):
        """P [n, 3] or [n, k, 3] with the skin at `at`."""
        out = np.empty_like(P)
        for i in range(0, len(P), 200000):
            s = slice(i, i + 200000)
            M = np.tensordot(w8.near(at[s].astype(float), None if N is None else N[s]).astype("f4"), B, 1)
            q = P[s] if P.ndim == 3 else P[s][:, None]
            q = np.einsum("nij,nkj->nki", M[:, :3, :3], q) + M[:, None, :3, 3]
            out[s] = q if P.ndim == 3 else q[:, 0]
        return out
    for k in [k[:-2] for k in z if k.endswith(".P")]:
        if k in HEAD:
            M = B[order.index("head")]
            z[k + ".P"] = z[k + ".P"] @ M[:3, :3].T + M[:3, 3]
        else:
            z[k + ".P"] = moved(z[k + ".P"], z[k + ".P"], game.normals(z[k + ".P"].astype(float), z[k + ".F"]) if k == "foxskin" else None)
    rest = z["hair.X"]
    z["hair.X"] = moved(rest, rest[:, 0])
    combed(z["hair.X"], rest)
    np.savez(o.work / "stood.npz", **{k: v.astype("f4") if v.dtype == float else v for k, v in z.items()})
    coats = sorted(f.name.split(".")[1] for f in o.work.glob("whole.*.npz"))
    for c in coats:
        shutil.copy(o.work / f"whole.{c}.npz", o.work / f"stood.{c}.npz")
    F = B[order.index("head")][:3, :3] @ np.array([0, 0, 1.0])
    print("the head looks", F.round(2), "lowest strand", z["hair.X"][..., 1].min().round(3))
    W, size = o.wide, lambda r: [o.wide, round(o.wide / r)]          # noqa: E731
    way = np.array([F[0], 0, F[2]]) / np.hypot(F[0], F[2])
    side = np.array([way[2], 0, -way[0]])
    three = lambda s, t: list((way * np.cos(np.radians(t)) + side * s * np.sin(np.radians(t))) * 6 + np.array([0, .38, 0]))          # noqa: E731
    all_ = {"head34": dict(at="head", look=[0, .02, -.18], eye=three(1, 29), width=2.35, size=size(1.5), studio=1), "front": dict(at="head", look=[0, .06, -.15], eye=three(1, 4), width=2.2, size=size(1.5), studio=1),
            "other": dict(at="head", look=[0, .02, -.18], eye=three(-1, 32), width=2.45, size=size(1.5), studio=-1),
            "icon": dict(at="head", look=[0, .035, -.30], eye=three(1, 57), width=1.95, size=[1024, 1024], studio=1, alone=1, sun=[.42, .80, .62]),          # for the mod's window; then: stand.py --fade
            "whole": dict(look=[0, 1.24, -.30], eye=[15, 2.4, 8.2], width=5.6, size=size(16 / 9), studio=1), "side": dict(look=[0, 1.27, -.38], eye=[30, 2.4, 2], width=6.0, size=size(16 / 9), studio=1)}
    shots = [dict(all_[v], name=f"{c}-{v}", scene="stood", coat=c, horse=None) for c in coats for v in o.views.split(",")]
    for s in shots:
        if s.get("at") != "head":
            s["eye"] = [p + q for p, q in zip(s["look"], s["eye"])]
        s["look"], s["eye"] = [float(v) for v in s["look"]], [float(v) for v in s["eye"]]
    (o.work / "shots.json").write_text(json.dumps(shots))


if __name__ == "__main__":
    main()
