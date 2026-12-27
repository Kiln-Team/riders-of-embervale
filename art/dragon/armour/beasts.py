# SPDX-License-Identifier: MIT
"""The animals one can ride, as figures in the stars: python3 beasts.py IN OUT.npz (IN: NAME.glb and NAME-c.glb, one clip). Every figure is the animal itself, seen from the side in the clip's best moment: its outline and folds as a star chart draws them,
and the stars at its joints. For NAME: `draw` (lines 0-255, inside 0-255), `box` (how wide and high, 1 = as wide as it is), `star` (u right = the way it looks, v up; 0 = the middle; and how bright), `line` (pairs of stars)."""
import json
import struct
import sys
from multiprocessing import Pool
from pathlib import Path

import numpy as np

KIND, WIDE = {5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}, {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
PX = 1400

# name: (the moment, turned towards us by degrees, chains of stars); "nose" and "tip" are the ends of the mesh
RUN = [["nose", "head", "neck_003", "spine_005", "spine_002", "pelvis", "tail_003", "tail_007", "tip"], ["spine_005", "forearm_L", "f_toe_L"], ["spine_005", "forefoot_R"], ["pelvis", "lower_leg_L", "hind_foot_L", "r_toe_L"], ["pelvis", "hind_foot_R"]]
HORSE = [["nose", "skull", "neck_002", "spine_005", "spine_002", "pelvis_L", "tail_002", "tip"], ["skull", "ear_L_001"], ["spine_005", "forearm_L", "f_toe_L"], ["spine_005", "forearm_R", "f_toe_R"], ["pelvis_L", "lower_leg_L", "hind_foot_L", "r_toe_L"], ["pelvis_L", "hind_foot_R", "r_toe_R"]]
BEASTS = dict(
    pegasus=("high", 12, HORSE[:1] + [["spine_005", "forearm_L", "f_toe_L"], ["spine_005", "forearm_R", "f_toe_R"], ["pelvis_L", "lower_leg_L", "r_toe_L"], ["pelvis_L", "hind_foot_R"], ["spine_005", "wing_elbow_L", "wing_wrist_L", "wing_primary10_tip_L"], ["wing_wrist_L", "wing_primary05_tip_L"], ["wing_elbow_L", "wing_secondary1_tip_L"]]),
    horse=("long", 0, HORSE),
    fox=("long", 0, RUN[:1] + [["head", "ear_L"]] + RUN[1:]),
    leopard=("long", 0, RUN),
    turtle=("long", 0, [["nose", "head", "neck_002", "spine_006", "spine_004", "spine_002", "pelvis", "tail_006", "tip"], ["spine_006", "forearm_L", "f_toe_L"], ["pelvis", "lower_leg_L", "r_toe_L"], ["forearm_L", "lower_leg_L"]]),
    croc=("long", 0, [["nose", "head", "neck_002", "spine_005", "spine_002", "pelvis", "tail_004", "tail_009", "tip"], ["neck_002", "eye_L"], ["spine_005", "forearm_L", "f_toe_L"], ["pelvis", "lower_leg_L", "r_toe_L"]]),
    scorpion=("high", 24, [["head", "spine_004", "spine_002", "pelvis", "tail_002", "tail_004", "tail_006", "sting"], ["head", "claw_1_L", "claw_2_L", "claw_finger_L"], ["head", "claw_2_R", "claw_finger_R"], ["spine_004", "leg2_2_L", "leg2_sole_L"], ["spine_002", "leg3_2_L", "leg3_sole_L"]]),
    dragon=("high", 14, [["nose", "head", "neck_008", "neck_003", "spine_003", "pelvis", "tail_005", "tail_010", "tail_016"], ["spine_003", "wing_forearm_L", "wing_hand_L", "wing_finger1_4_L"], ["wing_hand_L", "wing_finger2_4_L"], ["wing_hand_L", "wing_finger4_4_L"], ["pelvis", "lower_leg_L", "hind_foot_L"]]))


def read(path):
    b = Path(path).read_bytes()
    n = struct.unpack_from("<I", b, 12)[0]
    d, blob = json.loads(b[20:20 + n]), b[28 + n:]

    def get(i):
        a = d["accessors"][i]
        v, k, w = d["bufferViews"][a["bufferView"]], np.dtype(KIND[a["componentType"]]), WIDE[a["type"]]
        x = np.frombuffer(blob, k, a["count"] * w, v["byteOffset"]).reshape(-1, w)
        return x / np.iinfo(k).max if a.get("normalized") else x
    return d, get


def turn(q):
    x, y, z, w = (q / np.linalg.norm(q, axis=-1, keepdims=True)).T
    return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(-1, 3, 3)


def moving(d, get, frames=24):
    """Every joint of the clip at `frames` moments: {name: (frames, 4, 4)}"""
    N, an = d["nodes"], d["animations"][0]
    t1 = max(float(get(s["input"]).max()) for s in an["samplers"])
    T = np.linspace(0, t1, frames, endpoint=False)
    ch = {(c["target"]["node"], c["target"]["path"]): an["samplers"][c["sampler"]] for c in an["channels"]}
    up = {c: i for i, n in enumerate(N) for c in n.get("children", [])}

    def track(i, k, rest):
        s = ch.get((i, k))
        if s is None:
            return np.repeat(np.array(N[i].get({"translation": "translation", "rotation": "rotation", "scale": "scale"}[k], rest), float)[None], frames, 0)
        t, x = get(s["input"])[:, 0], get(s["output"]).astype(float)
        return x[np.clip(np.searchsorted(t, T), 0, len(t) - 1)]
    W = {}

    def world(i):
        if i not in W:
            M = np.repeat(np.eye(4)[None], frames, 0)
            if "matrix" in N[i]:
                M[:] = np.array(N[i]["matrix"], float).reshape(4, 4).T
            else:
                M[:, :3, :3] = turn(track(i, "rotation", (0, 0, 0, 1))) * track(i, "scale", (1, 1, 1))[:, None]
                M[:, :3, 3] = track(i, "translation", (0, 0, 0))
            W[i] = world(up[i]) @ M if i in up else M
        return W[i]
    return {n.get("name", str(i)): world(i) for i, n in enumerate(N)}


def skinned(d, get, W):
    """Points (frames, n, 3) and triangles"""
    sk, P, F, at = d["skins"][0], [], [], 0
    names = [d["nodes"][i]["name"] for i in sk["joints"]]
    inv = get(sk["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
    own = np.linalg.inv(inv)
    some = next(iter(W.values()))
    M = np.stack([W[n] @ inv[i] if n in W else np.repeat(np.eye(4)[None], len(some), 0) for i, n in enumerate(names)], 1)
    for k, n in enumerate(names):                                                          # a joint the clip doesn't know stands still in its parent
        if n not in W:
            up = next((j for j, o in enumerate(d["nodes"]) if sk["joints"][k] in o.get("children", [])), None)
            q = d["nodes"][up].get("name") if up is not None else None
            M[:, k] = M[:, names.index(q)] if q in names else M[:, 0]
            W[n] = M[:, k] @ own[k]
    for m in d["meshes"]:
        for p in m["primitives"]:
            a = p["attributes"]
            X, J, w = get(a["POSITION"]).astype(float), get(a["JOINTS_0"]).astype(int), get(a["WEIGHTS_0"]).astype(float)
            w = w / w.sum(1, keepdims=True)
            q = np.zeros((len(M), len(X), 3))
            for c in range(4):
                q += (np.einsum("fnab,nb->fna", M[:, J[:, c], :3, :3], X) + M[..., 3][:, J[:, c], :3]) * w[:, c][None, :, None]
            P.append(q)
            F.append(get(p["indices"]).reshape(-1, 3).astype(int) + at)
            at += len(X)
    return np.concatenate(P, 1), np.concatenate(F)


def depth(p, z, F, w, h):
    """How near and which way it faces, for every point of the picture"""
    D, N = np.full((h, w), -1e9), np.zeros((h, w, 3))
    q = np.c_[p, z * w / 2]
    n = np.cross(q[F[:, 1]] - q[F[:, 0]], q[F[:, 2]] - q[F[:, 0]])
    vn = np.zeros((len(p), 3))
    [np.add.at(vn, F[:, k], n) for k in range(3)]
    vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
    for (a, b, c) in F:
        A, B, C = p[a], p[b], p[c]
        x0, y0 = np.maximum(np.floor(np.minimum(np.minimum(A, B), C)), 0).astype(int)
        x1, y1 = np.ceil(np.maximum(np.maximum(A, B), C)).astype(int) + 1
        x1, y1 = min(x1, w), min(y1, h)
        e = (B[0] - A[0]) * (C[1] - A[1]) - (B[1] - A[1]) * (C[0] - A[0])
        if x1 <= x0 or y1 <= y0 or abs(e) < 1e-9:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        u = ((X - A[0]) * (C[1] - A[1]) - (Y - A[1]) * (C[0] - A[0])) / e
        v = ((B[0] - A[0]) * (Y - A[1]) - (B[1] - A[1]) * (X - A[0])) / e
        zz = z[a] + u * (z[b] - z[a]) + v * (z[c] - z[a])
        on = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (zz > D[y0:y1, x0:x1])
        D[y0:y1, x0:x1][on] = zz[on]
        N[y0:y1, x0:x1][on] = (vn[a] + u[..., None] * (vn[b] - vn[a]) + v[..., None] * (vn[c] - vn[a]))[on]
    return D, N


def soft(a, k):
    for ax in (0, 1):
        for _ in range(2):
            c = np.cumsum(np.pad(a, [(k + 1, k) if q == ax else (0, 0) for q in (0, 1)], "edge"), ax, dtype="f8")
            a = (np.take(c, range(2 * k + 1, c.shape[ax]), ax) - np.take(c, range(0, c.shape[ax] - 2 * k - 1), ax)) / (2 * k + 1)
    return a


def figure(job):
    src, name = job
    how, yaw, chains = BEASTS[name]
    W = moving(*read(f"{src}/{name}-c.glb"))
    d, get = read(f"{src}/{name}.glb")
    P, F = skinned(d, get, W)
    s, c = np.sin(np.radians(yaw)), np.cos(np.radians(yaw))
    look = lambda X: np.stack([X[..., 2] * c + X[..., 0] * -s, X[..., 1], X[..., 0] * c + X[..., 2] * s], -1)      # u = the way it looks, v = up, towards us = its left
    Q = look(P)
    k = int(np.argmax(sum(W["f_toe_" + e][:, 2, 3] - W["r_toe_" + e][:, 2, 3] for e in "LR") if how == "long" else np.ptp(Q[..., 1], axis=1)))
    Q = Q[k]
    lo, hi = Q[:, :2].min(0), Q[:, :2].max(0)
    L = hi[0] - lo[0]
    mid = (lo + hi) / 2
    w, h = PX, int(np.ceil(PX * (hi[1] - lo[1]) / L)) + 40
    p = np.c_[(Q[:, 0] - mid[0]) / L * (PX - 40) + w / 2, h / 2 - (Q[:, 1] - mid[1]) / L * (PX - 40)]
    D, N = depth(p, Q[:, 2] / L * 2, F, w, h)
    on = D > -1e8
    D = np.where(on, D, D[on].min() - .3)
    N[~on] = 0
    line = np.zeros((h, w))
    for ax in (0, 1):
        for sh in (1, 2):
            q = np.roll(D, sh, ax)
            line = np.maximum(line, np.clip((np.abs(D - q) - .022 * sh) / .03, 0, 1))
            line = np.maximum(line, .55 * np.clip(((1 - (N * np.roll(N, sh, ax)).sum(-1)) * on * np.roll(on, sh, ax) - .10) / .30, 0, 1))
    line = np.clip(soft(line, 1) * 1.5, 0, 1)
    star, num = [], {}
    for ch in chains:
        for n in ch:
            if n in num:
                continue
            if n in ("nose", "tip"):                                                       # the ends of the animal itself
                own = "skull" if "skull" in W else "head"
                at_ = look(W[own if n == "nose" else ch[-2]][k][:3, 3])[:2]
                if n == "nose":
                    on_ = (np.linalg.norm(Q[:, :2] - at_, axis=1) < .20 * L) & (Q[:, 1] > at_[1] - (.08 if name == "leopard" else .20) * L)      # not its forepaw
                else:
                    on_ = Q[:, 1] < at_[1] + .06 * L if name in ("pegasus", "turtle") else Q[:, 1] > mid[1] - .1 * L                             # not a feather, not a hind foot
                x = Q[on_][np.argsort(Q[on_][:, 0] * (-1 if n == "nose" else 1))[:12]].mean(0)
            else:
                x = look(W[n][k][:3, 3])
            num[n] = len(star)
            star.append([(x[0] - mid[0]) / L, (x[1] - mid[1]) / L])
    pairs = [[num[a], num[b]] for ch in chains for a, b in zip(ch, ch[1:])]
    print(name, "moment", k, "wide", round(L, 2), "high", round(hi[1] - lo[1], 2), len(star), "stars", len(pairs), "lines", flush=True)
    return name, np.stack([line * 255, soft(on.astype(float), 2) * 255], -1).astype("u1"), np.array([w / (PX - 40), h / (PX - 40)]), np.array(star), np.array(pairs)


if __name__ == "__main__":
    src, out = sys.argv[1:]
    with Pool(8) as pool:
        R = pool.map(figure, [(src, n) for n in BEASTS], 1)
    np.savez_compressed(out, **{f"{n}.{k}": v for n, *q in R for k, v in zip(("draw", "box", "star", "line"), q)})
    try:
        from PIL import Image, ImageDraw
    except ImportError:
        sys.exit()
    S = Image.new("RGB", (2 * 1400, 4 * 900), (10, 16, 40))
    for i, (n, draw, box, star, line) in enumerate(R):
        im = Image.fromarray(np.stack([draw[..., 0] * .7 + 10, draw[..., 0] * .8 + draw[..., 1] * .06 + 16, draw[..., 0] * .9 + draw[..., 1] * .12 + 40], -1).clip(0, 255).astype("u1"))
        g = ImageDraw.Draw(im)
        q = np.c_[star[:, 0] * (PX - 40) + im.width / 2, im.height / 2 - star[:, 1] * (PX - 40)]
        [g.line([*q[a], *q[b]], (230, 180, 80), 5) for a, b in line]
        [g.ellipse([x - 12, y - 12, x + 12, y + 12], (255, 240, 200)) for x, y in q]
        k = min(1, 890 / im.height)
        im = im.resize((int(im.width * k), int(im.height * k)))
        S.paste(im, ((i % 2) * 1400, (i // 2) * 900))
    S.resize((1400, 1800)).save(Path(out).with_suffix(".jpg"), quality=88)
