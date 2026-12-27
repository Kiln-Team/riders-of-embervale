#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Legs that have no end: grows the root of each leg into the trunk, in the finished files.

  python3 art/kit/model/roots.py croc models/mounts/croc/croc.glb [_lod1 ...] [--out DIR]

A modelled leg is a piece of its own that goes on inside the trunk. Turned far, its end came out of the flank: the skin of the leg went with the thigh and the flank under it stayed. So
  weights   the trunk's skin round a leg goes with the leg's bones as much as the leg does where the two meet, and less and less over `reach` metres (its own bones stay what they were): one skin, whatever is inside stays inside. Not under what lies on it
            (saddle, stumps), not at the seam to the head's skin, and not in the middle, where both sides would pull at it: there the trunk stays as it is
            What of the leg is hidden goes with the trunk's skin over it (from `hold` metres deep all of it): so no pose brings it out
  shape     the leg gets wider towards the trunk (`flare`, metres, over the last `over` metres), more towards the flank and the tail (`ahead`, `behind`: shares): the muscle runs out into the body
  normals   where they meet both have the same, so that no line is seen
An animal whose legs and trunk are one skin under a shell (`shell` in its numbers) needs one thing only: the skin near the shell goes with the shell for the most part. The leg's bones have at most `least` of it where it touches the shell, and more with the way from it
(`near`: metres from the shell where that begins and where nothing is taken any more; only of the bones in `joints`). A leg that swings then draws its skin out from under the edge, instead of lifting it through the rim; with nothing at all left to the leg the skin would lie in folds there.
`fill`: [x, y, z, radius, over how many metres], left and right alike: dents in the skin evened out, which a bending leg would close to slits. Points go in and out only, not along the skin: the scales stay as they are painted.
Points, triangles and the places on the pictures stay the same ones. Which numbers: art/<key>/roots.json. Running it twice would do it twice: it starts from the files as they were built and says so in
their `extras`."""
import argparse
import json
import struct
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
TYPE, WIDE = {5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}, {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def ease(x, a, b):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


class Glb:
    def __init__(self, path):
        raw = path.read_bytes()
        n = struct.unpack("<I", raw[12:16])[0]
        self.doc, self.blob = json.loads(raw[20:20 + n]), bytearray(raw[28 + n:])
        skin = self.doc["skins"][0]
        self.joints = [self.doc["nodes"][i]["name"] for i in skin["joints"]]
        bind = self.read(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
        self.at = {n: np.linalg.inv(m)[:3, 3] for n, m in zip(self.joints, bind)}
        self.prims = {self.doc["materials"][p["material"]]["name"]: p for m in self.doc["meshes"] for p in m["primitives"]}

    def place(self, i):
        a = self.doc["accessors"][i]
        v, t, k = self.doc["bufferViews"][a["bufferView"]], np.dtype(TYPE[a["componentType"]]), WIDE[a["type"]]
        if v.get("byteStride", k * t.itemsize) != k * t.itemsize:
            raise SystemExit("corners that lie woven into each other aren't read here")
        return v.get("byteOffset", 0) + a.get("byteOffset", 0), t, (a["count"], k)

    def read(self, i):
        o, t, shape = self.place(i)
        return np.frombuffer(bytes(self.blob[o:o + shape[0] * shape[1] * t.itemsize]), t).reshape(shape)

    def put(self, i, x):
        o, t, shape = self.place(i)
        x = np.asarray(x).astype(t).reshape(shape)
        self.blob[o:o + x.nbytes] = x.tobytes()
        a = self.doc["accessors"][i]
        if "min" in a:
            a["min"], a["max"] = [float(v) for v in x.min(0)], [float(v) for v in x.max(0)]

    def write(self, path):
        head = json.dumps(self.doc, separators=(",", ":")).encode()
        head += b" " * (-len(head) % 4)
        path.write_bytes(struct.pack("<4sIIII", b"glTF", 2, 28 + len(head) + len(self.blob), len(head), 0x4E4F534A) + head + struct.pack("<II", len(self.blob), 0x004E4942) + bytes(self.blob))


class Mesh:
    """One material's corners as one skin: corners that differ only on the picture are one point (`of`)."""

    def __init__(self, g, name):
        self.p = p = g.prims[name]
        a = p["attributes"]
        P = g.read(a["POSITION"]).astype(float)
        _, first, of = np.unique(np.round(P, 5), axis=0, return_index=True, return_inverse=True)
        self.of, self.first = of.ravel(), first
        self.P, self.F = P[first], self.of[g.read(p["indices"]).astype(int).reshape(-1, 3)]
        self.N = g.read(a["NORMAL"]).astype(float)[first]
        J, W = g.read(a["JOINTS_0"]).astype(int)[first], g.read(a["WEIGHTS_0"]).astype(float)[first]
        self.W = np.zeros((len(first), len(g.joints)))
        np.add.at(self.W, (np.arange(len(first))[:, None], J), W / W.sum(1, keepdims=True))
        e = np.sort(np.concatenate([self.F[:, [0, 1]], self.F[:, [1, 2]], self.F[:, [2, 0]]]), 1)
        self.E = np.unique(e[e[:, 0] != e[:, 1]], axis=0)
        lab = np.arange(len(first))
        while True:
            new = lab.copy()
            np.minimum.at(new, self.E[:, 0], lab[self.E[:, 1]])
            np.minimum.at(new, self.E[:, 1], lab[self.E[:, 0]])
            new = new[new]
            if (new == lab).all():
                break
            lab = new
        self.piece = lab

    def even(self, x, on, times, much=.5):
        """x between neighbours evened out, on the points `on` only."""
        a, b = self.E.T
        many = np.bincount(self.E.ravel(), minlength=len(self.P)).astype(float)[:, None]
        for _ in range(times):
            s = np.zeros_like(x)
            np.add.at(s, a, x[b])
            np.add.at(s, b, x[a])
            x = np.where(on[:, None] & (many > 0), x + much * (s / np.maximum(many, 1) - x), x)
        return x

    def normals(self, P):
        n = np.zeros_like(P)
        f = np.cross(P[self.F[:, 1]] - P[self.F[:, 0]], P[self.F[:, 2]] - P[self.F[:, 0]])
        for i in range(3):
            np.add.at(n, self.F[:, i], f)
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)

    def save(self, g, P, N, W, lit):
        """Only what is new is written: a corner whose place, light and bones are as they were keeps its own numbers. N: the light of each corner, `lit`: of which."""
        a = self.p["attributes"]
        g.put(a["POSITION"], np.where((np.abs(P - self.P).max(1) > 1e-6)[self.of, None], P[self.of], g.read(a["POSITION"])))
        g.put(a["NORMAL"], np.where(lit[:, None], N, g.read(a["NORMAL"])))
        new = (np.abs(W - self.W).max(1) > 1e-4)[self.of, None]
        J = np.argsort(-W, axis=1, kind="stable")[:, :4]
        w = np.take_along_axis(W, J, 1)
        w /= w.sum(1, keepdims=True)
        o, t, shape = g.place(a["WEIGHTS_0"])
        if t.kind == "u":
            top = np.iinfo(t).max
            w = np.floor(w * top + .5).astype(int)
            w[:, 0] += top - w.sum(1)
        g.put(a["JOINTS_0"], np.where(new, np.where(w > 0, J, 0)[self.of], g.read(a["JOINTS_0"])))
        g.put(a["WEIGHTS_0"], np.where(new, w[self.of], g.read(a["WEIGHTS_0"])))


def near(p, Q, chunk=1500):
    """(distance to the nearest of Q, which) for each of p."""
    d, k = np.empty(len(p)), np.empty(len(p), int)
    for i in range(0, len(p), chunk):
        x = ((p[i:i + chunk, None] - Q[None]) ** 2).sum(2)
        k[i:i + chunk] = x.argmin(1)
        d[i:i + chunk] = np.sqrt(x.min(1))
    return d, k


def blend(p, Q, X, wide):
    """X of the points Q round each of p, the near ones most."""
    out = np.empty((len(p), X.shape[1]))
    for i in range(0, len(p), 1500):
        x = ((p[i:i + 1500, None] - Q[None]) ** 2).sum(2)
        w = np.exp(-(x - x.min(1, keepdims=True)) / (2 * wide ** 2))
        out[i:i + 1500] = w @ X / w.sum(1, keepdims=True)
    return out


def outside(P, N, on):
    """Which of the trunk's points are its outer skin (a modelled trunk can have a second wall inside, that nobody sees until it turns), and for each point the place on the outer skin over it."""
    k = np.flatnonzero(on)
    z = P[k, 2]
    slab = np.floor((z - z.min()) / .05).astype(int)
    lo, hi = np.full(slab.max() + 1, 9.0), np.full(slab.max() + 1, -9.0)
    np.minimum.at(lo, slab, P[k, 1])
    np.maximum.at(hi, slab, P[k, 1])
    mid = np.interp(z, z.min() + (np.arange(len(lo)) + .5) * .05, np.where(hi > lo, (lo + hi) / 2, .8))
    x, y = P[k, 0], P[k, 1] - mid
    far, turn = np.hypot(x, y), np.floor((np.degrees(np.arctan2(y, x)) % 360) / 12).astype(int)
    most = np.zeros((slab.max() + 3, 30))
    np.maximum.at(most, (slab + 1, turn), far)
    over = np.max([np.roll(most, r, 1) for r in (-1, 0, 1)], 0)
    over = np.max([over[:-2], over[1:-1], over[2:]], 0)[slab, turn]
    way = np.c_[x, y] / np.maximum(far, 1e-6)[:, None]
    inner = (far < over - .10) | (far < over - .02) & ((N[k][:, :2] * way).sum(1) < 0)
    out, above = np.zeros(len(P), bool), P.copy()
    out[k] = ~inner
    above[k, 0], above[k, 1] = way[:, 0] * over, mid + way[:, 1] * over
    return out, above


def shelter(g, says, say=print):
    """Skin of one piece under a shell: see above."""
    m, s = Mesh(g, says["skin"]), Mesh(g, says["shell"])
    inside = np.array([(i / 2, j / 2, 1 - (i + j) / 2) for i in range(3) for j in range(3 - i)])         # corners, and the middles of the edges: the plates' triangles are large
    d, _ = near(m.P, np.unique(np.round(np.einsum("kb,fbx->fkx", inside, s.P[s.F]).reshape(-1, 3), 2), axis=0))
    W, home = m.W.copy(), g.joints.index(says["bone"])
    for leg in says["legs"]:
        own = [i for i, j in enumerate(g.joints) if any(j == f"{n}_{side}" for n in leg["joints"] for side in "LR")]
        most = leg["least"] + (1 - leg["least"]) * ease(d, *leg["near"])
        left = W[:, own] * (1 - np.minimum(1, most / np.maximum(W[:, own].sum(1), 1e-9)))[:, None]
        W[:, own] -= left
        W[:, home] += left.sum(1)
        say(f"  {leg['joints'][0]}: {int((left.sum(1) > .02).sum())} points go with the {says['bone']} more than before, most {left.sum(1).max():.2f}")
    new = np.abs(W - m.W).max(1) > 1e-6
    W = m.even(W, new, says["smooth"])
    few = np.argsort(-W, axis=1)[:, 4:]
    np.put_along_axis(W, few, 0, 1)
    P = m.P.copy()
    for x, y, z, r, wide in says.get("fill", []):
        for side in (1, -1):
            by = m.E[(np.linalg.norm(m.P[m.E] - [side * x, y, z], axis=2) < r).all(1)]
            turns = wide ** 2 / np.mean(np.sum((m.P[by[:, 0]] - m.P[by[:, 1]]) ** 2, 1))              # as many as it takes on this level's edges
            much = np.minimum(1, 1.2 * (1 - ease(np.linalg.norm(m.P - [side * x, y, z], axis=1), .3 * r, r)))[:, None]
            Q = P.copy()
            much *= min(1, turns)
            for _ in range(int(np.ceil(turns))):
                Q += much * (m.even(Q, much[:, 0] > 0, 1, 1.0) - Q)
            out = m.normals(Q)
            P += out * ((Q - P) * out).sum(1, keepdims=True)
    far = np.linalg.norm(P - m.P, axis=1)
    say(f"  {int((far > .001).sum())} points moved, {100 * far.max():.1f} cm at most")
    light, c = g.read(m.p["attributes"]["NORMAL"]).astype(float), np.flatnonzero((far > 1e-4)[m.of])
    fresh, k = m.normals(P)[m.of[c]], ease(far[m.of[c]], 0, .01)[:, None]                     # light of what was moved; where it hardly was, the old one
    both = light[c] * (1 - k) + fresh * np.where((fresh * light[c]).sum(1) < 0, -1, 1)[:, None] * k
    light[c] = both / np.maximum(np.linalg.norm(both, axis=1, keepdims=True), 1e-9)
    m.save(g, P, light, W / W.sum(1, keepdims=True), np.isin(np.arange(len(m.of)), c))


def grow(g, says, say=print):
    if "shell" in says:
        return shelter(g, says, say)
    m = Mesh(g, says["skin"])
    P, W = m.P.copy(), m.W.copy()
    name, many = np.unique(m.piece, return_counts=True)
    trunk = m.piece == name[many.argmax()]
    skin, above = outside(m.P, m.N, trunk)
    on_it = [Mesh(g, n).P for n in says["lies_on_it"] if n in g.prims]
    on_it = np.concatenate(on_it) if on_it else np.zeros((0, 3))
    limbs = {}
    for leg in says["legs"]:
        for side in "LR":
            a, b = (g.at[f"{leg[k]}_{side}"] for k in ("from", "to"))
            own = [i for i, j in enumerate(g.joints) if any(j == f"{n}_{side}" for n in leg["joints"])]
            share = [m.W[m.piece == n][:, own].sum() if n != name[many.argmax()] else 0 for n in name]
            limb = m.piece == name[int(np.argmax(share))]
            axis = (b - a) / np.linalg.norm(b - a)
            t = np.flatnonzero(skin & (np.linalg.norm(m.P - a, axis=1) < leg["reach"] + .9))
            limbs[leg["from"], side] = l = np.flatnonzero(limb)
            # how far each point of the leg is outside the trunk
            d, k = near(m.P[l], m.P[t])
            out = ((m.P[l] - m.P[t][k]) * m.N[t][k]).sum(1)
            # the shape: wider towards the trunk
            s = (m.P[l] - a) @ axis
            away = m.P[l] - a - s[:, None] * axis
            way = away / np.maximum(np.linalg.norm(away, axis=1, keepdims=True), 1e-9)
            lean = way[:, 2]
            much = leg["flare"] * (1 - ease(out, 0, leg["over"])) * np.where(lean > 0, 1 + (leg["ahead"] - 1) * lean ** 2, 1 + (leg["behind"] - 1) * lean ** 2) * (1 - (1 - leg.get("up", 1)) * np.maximum(way[:, 1], 0) ** 2)
            step = np.zeros_like(P)
            step[l] = way * much[:, None]
            step = m.even(step, limb, 6)
            new = m.P[l] + step[l]
            d, k = near(new, m.P[t])
            now = ((new - m.P[t][k]) * m.N[t][k]).sum(1)
            deep = np.minimum(out, 0) * (1 - ease(-out, 0, .03)) - ease(-out, 0, .03) * np.minimum(-out, leg["deep"])         # what was inside stays inside
            new -= m.N[t][k] * np.where(out < 0, np.maximum(now - deep, 0), np.maximum(now - out, 0) * (1 - ease(out, 0, leg["over"])))[:, None]      # what runs out over the trunk lies on it
            P[l] = new
            # the weights: the leg's own, evened out, and the same on the trunk where they meet
            Wl = m.even(W, limb & (np.isin(np.arange(len(P)), l[(s < leg["soft"])])), leg["evened"])
            W[l] = Wl[l]
            theirs = np.zeros(W.shape[1])
            theirs[own] = 1
            body = blend(P[l], m.P[t], m.W[t], .03) * (1 - theirs) + 1e-9 * (m.W[t].sum(0) > 0)
            body *= (W[l] * (1 - theirs)).sum(1, keepdims=True) / body.sum(1, keepdims=True)          # what isn't the leg's own at its root is what the trunk has there: tail stays tail
            by = (1 - ease(out, 0, leg["over"]))[:, None]
            W[l] = W[l] * theirs + (1 - by) * W[l] * (1 - theirs) + by * body
            if "share" in leg:                                          # the leg's turn is shared out: this much of it at the hip, all of it further down. The trunk's skin then has less to follow, and its scales aren't pulled long
                least, near_, far_ = leg["share"]
                k = (least + (1 - least) * ease(s, near_, far_))[:, None]
                first = np.zeros(W.shape[1])
                first[g.joints.index(f"{leg['from']}_{side}")] = 1         # only the first bone's: the shin hangs down beside the thigh and goes all the way
                left = W[l] * first * (1 - k)
                W[l] = W[l] * (1 - first * (1 - k)) + left.sum(1, keepdims=True) * body / np.maximum(body.sum(1, keepdims=True), 1e-9)
            show = l[(out > -.10)]
            d, k = near(m.P[t], P[show])
            inside = ((m.P[t] - P[show][k]) * m.normals(P)[show][k]).sum(1) < 0
            clear = ease(near(m.P[t], on_it)[0], leg["clear"][0], leg["clear"][1]) if len(on_it) else 1.0
            lead = (m.P[t] - P[show][k])[:, 2] / np.maximum(d, 1e-9)
            reach = leg["reach"] * (1 + (leg.get("reach_ahead", 1) - 1) * np.maximum(lead, 0) ** 2)
            r0 = leg.get("round")                                       # the leg as thick as this: what a turning leg pulls grows with the way to its middle, so the pull is even when it falls like a logarithm
            f = np.where(inside, 1.0, 1 - (np.clip(np.log1p(d / r0) / np.log1p(reach / r0), 0, 1) if r0 else ease(d, .0, reach)))
            # how much of the leg's bones, from the ring where it leaves the trunk; evened out over the skin, and only then kept off what lies on it, or the leg would be carried in under the girth
            ring = l[(out > -.06) & (out < .05)]
            field = np.zeros((len(P), len(own)))
            field[t] = f[:, None] * blend(m.P[t], P[ring], W[ring][:, own], .05)
            leg_s = np.zeros((len(t), W.shape[1]))
            leg_s[:, own] = m.even(field, skin, leg["smooth"])[t] * (clear * ease(m.P[t][:, 0] * (1 if side == "L" else -1), *leg["middle"]))[:, None]
            f = leg_s.sum(1)
            mixed = W[t] * (1 - f[:, None]) + leg_s
            few = np.argsort(-mixed, axis=1)[:, 4:]                    # a corner has four bones: what falls off is taken off here, softly, and not at the end with an edge
            np.put_along_axis(mixed, few, 0, 1)
            W[t] = mixed / mixed.sum(1, keepdims=True)
            # the wall inside goes with the skin over it
            wall = np.flatnonzero(trunk & ~skin & (np.linalg.norm(m.P - a, axis=1) < leg["reach"] + .8))
            if len(wall):
                W[wall] = blend(above[wall], m.P[t], W[t], .03)
            # what is hidden in the trunk goes with the skin over it, so that it can't come out of it
            d, k = near(P[l], m.P[t])
            now, h = ((P[l] - m.P[t][k]) * m.N[t][k]).sum(1), leg["hold"]
            under = (ease(-now, 0, h) if np.isscalar(h) else 1 - ease(now, *h))[:, None]      # [from, to]: metres outside the trunk; the line where they meet then lies on the trunk's skin in every pose
            W[l] = (1 - under) * W[l] + under * blend(P[l], m.P[t], W[t], .03)
            say(f"  {leg['from']}_{side}: leg {len(l)} points, {int((f > .02).sum())} of the trunk go with it, {len(wall)} of a wall inside, most {W[t][:, own].sum(1).max():.2f}; wider by {100 * np.linalg.norm(step[l], axis=1).max():.0f} cm at most")
    # the same light on both where they meet; the trunk hasn't moved and keeps its own. By corners: the two sides of a thin fold share their places, but not their light
    light, fresh, lit = g.read(m.p["attributes"]["NORMAL"]).astype(float), m.normals(P), np.zeros(len(m.of), bool)
    moved = np.linalg.norm(P - m.P, axis=1) > 1e-4
    for leg in says["legs"]:
        for side in "LR":
            a, l = g.at[f"{leg['from']}_{side}"], limbs[leg["from"], side]
            t = np.flatnonzero(skin & (np.linalg.norm(P - a, axis=1) < 1.0))
            d, k = near(P[l], P[t])
            w, to = np.zeros((len(P), 1)), np.zeros_like(P)
            w[l, 0] = 1 - ease(((P[l] - P[t][k]) * m.N[t][k]).sum(1), 0, leg["light"])
            to[l] = blend(P[l], P[t], m.N[t], .03)
            c = np.flatnonzero(np.isin(m.of, l) & (moved[m.of] | (w[m.of, 0] > 0)))
            q = m.of[c]
            side_on = np.where((fresh[q] * light[c]).sum(1) < 0, -1.0, 1.0)[:, None]
            both = np.where(moved[q, None], fresh[q] * side_on, light[c]) * (1 - w[q]) + to[q] * w[q]
            light[c], lit[c] = both / np.maximum(np.linalg.norm(both, axis=1, keepdims=True), 1e-9), True
    m.save(g, P, light, W, lit)


def main():
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument("key")
    ask.add_argument("files", nargs="+", type=Path)
    ask.add_argument("--out", type=Path)
    o = ask.parse_args()
    says = json.loads((ART / o.key / "roots.json").read_text())
    for f in o.files:
        g = Glb(f)
        if g.doc.get("extras", {}).get("roots"):
            sys.exit(f"{f}: its legs have their roots already; start from the file as it was built")
        print(f.name)
        grow(g, says)
        g.doc.setdefault("extras", {})["roots"] = True
        (o.out or f.parent).mkdir(parents=True, exist_ok=True)
        g.write((o.out or f.parent) / f.name)


if __name__ == "__main__":
    main()
