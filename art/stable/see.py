# SPDX-License-Identifier: MIT
"""An animal's mesh in the poses of its clips: skinned here with numpy, to measure what goes through the ground and to look at a pose in a second, without Blender."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
for p in ("art/model", "art", "art/anim"):
    if str(ROOT / p) not in sys.path: sys.path.insert(0, str(ROOT / p))
from kit import glb  # noqa: E402


class Skin:
    """The parts of a model: where each corner is at rest, which joints carry it. only / but: words in the names of its materials."""
    def __init__(s, path, only=(), but=()):
        doc, blob = glb.read(path); num = lambda i, real=False: glb.numbers(doc, blob, i, real); s.names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]; s.bind = num(doc["skins"][0]["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
        V, F, J, W, N, M, k = [], [], [], [], [], [], 0; s.materials = [m.get("name", "") for m in doc.get("materials", [])]
        for m in doc["meshes"]:
            for p in m["primitives"]:
                name = s.materials[p["material"]] if "material" in p else ""
                if only and not any(w in name for w in only) or any(w in name for w in but): continue
                a = p["attributes"]; v = num(a["POSITION"]); w = num(a["WEIGHTS_0"], True).astype(float); w = w / np.maximum(w.sum(1, keepdims=True), 1e-9); V.append(v); J.append(num(a["JOINTS_0"]).astype(int)); W.append(w); N.append(num(a["NORMAL"])); f = num(p["indices"]).reshape(-1, 3).astype(np.int64); F.append(f + k); M.append(np.full(len(f), p.get("material", 0))); k += len(v)
        s.V, s.F, s.J, s.W, s.N, s.M = np.concatenate(V).astype(np.float32), np.concatenate(F), np.concatenate(J), np.concatenate(W).astype(np.float32), np.concatenate(N), np.concatenate(M)

    def at(s, moves):
        """moves: {joint: its rigid move out of the rest pose} -> the corners."""
        A = np.stack([moves.get(n, np.eye(4)) for n in s.names]).astype(np.float32); out = np.zeros_like(s.V); q = np.c_[s.V, np.ones(len(s.V), np.float32)]
        for i in range(s.J.shape[1]): out += (np.einsum('nij,nj->ni', A[s.J[:, i]][:, :3], q)) * s.W[:, i:i + 1]
        return out


def with_armour(frames, seconds, clip, loop):
    """The horse's clips with the joints of the armours, as art/anim/armour_joints.py will put them in."""
    import armour_float as A
    need = sorted({p for p, _, _, _ in A.JOINTS.values()} | {h for _, _, k, h in A.JOINTS.values() if k == "between"} | {*A.NEED}); names, W = A.moves(need, np.stack([[f[n] for n in need] for f in frames]), seconds, None, clip)
    return [{**f, **{n: W[i, k] for k, n in enumerate(names)}} for i, f in enumerate(frames)]


def draw(V, F, tone, yaw, pitch=8., size=460, mid=(0, .7, 0), wide=3.4):
    """The mesh seen from `yaw` degrees round (0: from ahead, 90: from its left), as many dots."""
    a, e = np.radians(yaw), np.radians(pitch); f = np.array([np.sin(a) * np.cos(e), np.sin(e), np.cos(a) * np.cos(e)]); r = np.array([np.cos(a), 0, -np.sin(a)]); u = np.cross(f, r); A, B, C = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]; n = np.cross(B - A, C - A); area = np.linalg.norm(n, axis=1); n /= np.maximum(area, 1e-12)[:, None]; face = n @ f; light = np.clip(n @ (f * .5 + u * .8 - r * .35) / 1.0, 0, 1) * .75 + .25; k = size / wide
    many = np.clip((area * k * k * 1.6).astype(int) + 1, 1, 400); i = np.repeat(np.arange(len(F)), many); g = np.random.default_rng(0); x, y = g.random(len(i)), g.random(len(i)); o = x + y > 1; x[o], y[o] = 1 - x[o], 1 - y[o]; P = A[i] + (B - A)[i] * x[:, None] + (C - A)[i] * y[:, None] - np.array(mid); sx, sy, d = (P @ r * k + size / 2).astype(int), (size / 2 - P @ u * k).astype(int), P @ f; ok = (sx >= 0) & (sx < size) & (sy >= 0) & (sy < size) & (np.abs(face[i]) > .02); i, sx, sy, d = i[ok], sx[ok], sy[ok], d[ok]; o = np.argsort(d); img = np.full((size, size), .16)
    gy = np.arange(size); below = (size / 2 - (np.array([0, 0, 0]) - np.array(mid)) @ u * k); img[gy > below] = .11; under = P[ok][:, 1] + mid[1] < -.004; val = tone[i] * light[i]; col = np.dstack([img] * 3); c = np.repeat(val[:, None], 3, 1); c[under] = c[under] * [1.8, .3, .3]; col[sy[o], sx[o]] = c[o]; return (np.clip(col, 0, 1) ** (1 / 1.8) * 255).astype(np.uint8)


def sheet(rows, path): Image.fromarray(np.concatenate([np.concatenate(r, 1) for r in rows], 0)).save(path)
