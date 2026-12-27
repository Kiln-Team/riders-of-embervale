# SPDX-License-Identifier: MIT
"""Fur on her upper eyelids. They were black all over: nobody sees them while the eye is open, but shut (a slow blink, a yawn) the eye was a black hole.

  python3 art/leopard/lids.py models/mounts/leopard/leopard_bare.glb models/textures/leopard

Paints into face_albedo.png and face_orm.png, on the upper lids alone and only where the lid lies hidden behind the brow while the eye is open: open, she is point for point what she was. The black line along
the lashes stays. A picture that has it already is left alone; after `game.py bake` it has to run again."""
import importlib.util
import sys
from pathlib import Path

import numpy as np
from PIL import Image, PngImagePlugin

_q = importlib.util.spec_from_file_location("leopard_mouth", Path(__file__).with_name("mouth.py"))
M = importlib.util.module_from_spec(_q)
_q.loader.exec_module(M)
unit, ramp = M.unit, M.ramp
SHUT = {"lid_up": 44, "lid_up_half": 22, "lid_low": -10, "lid_low_half": -5}                     # degrees; tame.py shuts them a little further, for the paint that is all the same
# Drawn with coloured bands, one sees the lid of an open eye up to 22 degrees over the lashes on the inner side, 30 in the middle, and all of it at the outer corner (from far below 10 more). Over that, fur:
RIM = (-60, -20, 0, 15, 30, 45, 60), (23, 24, 28, 32, 41, 58, 95)          # degrees across the ball, + outwards; degrees round the eye from the lashes up
SOFT = 6                                                       # over so many degrees the black turns into fur


def turned(P, D, names, side, eye):
    """The corners with the lids shut."""
    out = P.copy()
    for k, a in SHUT.items():
        w = D[:, names.index(f"{k}_{side}")][:, None]
        c, s = np.cos(np.radians(a)), np.sin(np.radians(a))
        q = P - eye
        out += w * (np.stack([q[:, 0], c * q[:, 1] - s * q[:, 2], s * q[:, 1] + c * q[:, 2]], 1) + eye - P)
    return out


def paint(model, folder):
    folder = Path(folder)
    col, orm = (Image.open(folder / f"face_{k}.png") for k in ("albedo", "orm"))
    if col.info.get("lids"):
        print("face_albedo.png: has it already")
        return
    doc, blob = M.glb.read(model)
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    A = M.part_of(doc, blob, next(p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] == "face"), names)
    P, D, F, UV = A["P"].astype(float), A["D"].astype(float), A["F"], A["T"].astype(float)
    at = {n["name"]: n for n in doc["nodes"] if "name" in n}
    up = {c: i for i, n in enumerate(doc["nodes"]) for c in n.get("children", [])}

    def rests(i):
        p = np.zeros(3)
        while i is not None:
            p, i = p + doc["nodes"][i].get("translation", [0, 0, 0]), up.get(i)
        return p
    C, O = np.asarray(col.convert("RGB"), float) / 255, np.asarray(orm.convert("RGB"), float) / 255
    S = C.shape[0]
    g = np.random.default_rng(5)
    grid = g.normal(size=(2, 64, 512))

    def strands(x, y, k):
        """Noise drawn out along y: x across the hairs, y along them, both 0 to 1."""
        x, y = np.clip(x, 0, .999) * 510, np.clip(y, 0, .999) * 62
        i, j = x.astype(int), y.astype(int)
        a, b = x - i, y - j
        a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
        q = grid[k]
        return (q[j, i] * (1 - a) + q[j, i + 1] * a) * (1 - b) + (q[j + 1, i] * (1 - a) + q[j + 1, i + 1] * a) * b
    fine = np.array([(a, c, 9 - a - c) for a in range(10) for c in range(10 - a)]) / 9
    done = np.zeros((S, S), bool)
    for side, s in (("L", 1), ("R", -1)):
        eye = rests(doc["nodes"].index(at[f"eye_{side}"]))
        share = D[:, names.index(f"lid_up_{side}")] + D[:, names.index(f"lid_up_half_{side}")]
        L = F[(share[F] > .02).any(1)]                                                  # from the brow, where it is fast, down to the lashes
        near = F[np.linalg.norm(P[F].mean(1) - eye, axis=1) < .11]
        Q = turned(P, D, names, side, eye)
        # where on the ball, the lid shut: degrees up from the lashes, and across
        Y = np.einsum("bk,fkc->fbc", fine, Q[L]).reshape(-1, 3)
        ang = lambda q: np.degrees(np.arctan2(q[..., 1] - eye[1], (q[..., 2] - eye[2])))  # noqa: E731
        across = lambda q: np.degrees(np.arctan2((q[..., 0] - eye[0]) * s, np.hypot(q[..., 1] - eye[1], q[..., 2] - eye[2])))  # noqa: E731
        ax, an = across(Y), ang(Y)
        bins = np.linspace(ax.min(), ax.max(), 15)
        low = np.array([an[abs(ax - m) < (bins[1] - bins[0])].min() for m in bins])
        rise = an - np.interp(ax, bins, low)
        print(side, len(L), "triangles of the upper lid, across", ax.min().round(), "to", ax.max().round(), "degrees")
        ring = np.unique(near[(share[near] < .05).all(1)])
        ring = ring[(P[ring, 1] > eye[1] + .02)]
        tones = C[np.clip((UV[ring, 1] * S).astype(int), 0, S - 1), np.clip((UV[ring, 0] * S).astype(int), 0, S - 1)]
        light = tones[tones.mean(1) > .45]
        fur = np.median(light, 0) if len(light) > 20 else np.array([.74, .72, .67])
        print("   fur beside it", fur.round(2).tolist(), "of", len(light), "places")
        for t in range(len(L)):
            uv = UV[L[t]] * S - .5
            lo, hi = np.floor(uv.min(0) - 2).astype(int), np.ceil(uv.max(0) + 2).astype(int)
            y, x = np.mgrid[max(lo[1], 0):min(hi[1], S - 1) + 1, max(lo[0], 0):min(hi[0], S - 1) + 1]
            e1, e2 = uv[1] - uv[0], uv[2] - uv[0]
            det = e1[0] * e2[1] - e1[1] * e2[0]
            if abs(det) < 1e-9:
                continue
            dx, dy = x - uv[0, 0], y - uv[0, 1]
            b1, b2 = (dx * e2[1] - dy * e2[0]) / det, (dy * e1[0] - dx * e1[1]) / det
            m = 1.6 / np.sqrt(abs(det))                          # a little over the edge, so that no seam of the old black stays
            inn = (b1 >= -m) & (b2 >= -m) & (b1 + b2 <= 1 + m)
            if not inn.any():
                continue
            strict = (b1 >= 0) & (b2 >= 0) & (b1 + b2 <= 1)
            inn &= strict | ~done[y, x]
            y, x, b1, b2, strict = y[inn], x[inn], b1[inn], b2[inn], strict[inn]
            p = Q[L[t][0]] + b1[:, None] * (Q[L[t][1]] - Q[L[t][0]]) + b2[:, None] * (Q[L[t][2]] - Q[L[t][0]])
            h, u = ang(p) - np.interp(across(p), bins, low), (across(p) - bins[0]) / (bins[-1] - bins[0])
            n0, n1 = strands(u + .0025 * h, h / 60, 0), strands(u * .5 + .001 * h, h / 25, 1)
            over = h - np.interp(across(p), *RIM)
            w = ramp(over + 1.5 * (n0 - 1) + n1, 0, SOFT)
            # single white hairs had got onto the black below it
            grey = C[y, x].mean(1)
            q = (h > 18) & (over < SOFT) & (grey > .16)
            C[y[q], x[q]] *= (.10 / grey[q])[:, None]
            c = fur * (.90 + .055 * n0 + .05 * n1)[:, None] * (1 - .30 * ramp(h, 34, 52))[:, None]
            C[y, x] = C[y, x] * (1 - w[:, None]) + np.clip(c, 0, 1) * w[:, None]
            O[y, x, 1] = O[y, x, 1] * (1 - w) + .80 * w
            done[y[strict], x[strict]] = True
    info = PngImagePlugin.PngInfo()
    info.add_text("lids", "art/leopard/lids.py")
    for a, k in ((C, "albedo"), (O, "orm")):
        Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(folder / f"face_{k}.png", optimize=True, pnginfo=info)
    print("painted", int(done.sum()), "points of the picture")


if __name__ == "__main__":
    paint(*sys.argv[1:3])
