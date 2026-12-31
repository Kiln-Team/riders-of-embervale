# SPDX-License-Identifier: MIT
"""The salamander's model for the game: which skin goes on which picture, where it is cut open, how many triangles each level gets. art/kit/model/build.py asks. It bakes only how the clay bends and what
shadow lies in it; the paint itself is art/salamander/paint.py, in numbers on the finished pictures, so that every coat and the glow come out of the same places."""
import sys
from pathlib import Path

import numpy as np

_paths = list(sys.path)
sys.path[:0] = [str(Path(__file__).resolve().parent), str(Path(__file__).resolve().parents[1] / "dragon"), str(Path(__file__).resolve().parents[1] / "kit/film")]
import shape  # noqa: E402

sys.path[:] = _paths                                                 # the dragon's modules have names others use too (rig, clips): whoever comes after finds their own
for _n in ("rig", "clips", "rider"):
    if "dragon" in (getattr(sys.modules.get(_n), "__file__", None) or ""):
        del sys.modules[_n]

GROUPS = {"head": 4096, "hide": 4096}                                # as painted
SIZES = {"head": 2048, "hide": 2048}                                 # in the package
LEVELS = [("lod0", 1, {}), ("lod1", .42, {"lid": .4, "eye": .5, "rim": .4}), ("lod2", .0945, {"lid": .15, "eye": .25, "rim": 0}), ("lod3", .0325, {"lid": 0, "rim": 0, "eye": .10})]
HEAD, TAIL, TIP = 1.27, -1.50, -2.75                                 # where the skin is cut across: behind the glands of the neck, behind the hips, half-way down the tail
HULL = np.array(shape.HULL)
LINE = shape.mouth_line()


def middle(z):
    return np.interp(-z, -HULL[:, 0], HULL[:, 1])


def lips(z):
    """How high the mouth's line stands; behind its corner it goes on level."""
    o = np.argsort(LINE[:, 2])
    return np.interp(z, LINE[o, 2], LINE[o, 1])


def inside(c):
    """How far a place is inside the line of the mouth, seen from above, metres."""
    L = np.vstack([LINE, [[0, 0, 1.60]]])[:, [0, 2]]
    X = np.c_[np.abs(c[:, 0]), c[:, 2]]
    d = np.full(len(X), 9.0)
    for a, b in zip(LINE[:-1, [0, 2]], LINE[1:, [0, 2]]):
        t = np.clip((X - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
        d = np.minimum(d, np.linalg.norm(X - a - t[:, None] * (b - a), axis=1))
    in_ = np.zeros(len(X), bool)
    for a, b in zip(L, np.roll(L, -1, 0)):
        cross = (a[1] > X[:, 1]) != (b[1] > X[:, 1])
        in_ ^= cross & (X[:, 0] < (b[0] - a[0]) * (X[:, 1] - a[1]) / (b[1] - a[1] if b[1] != a[1] else 1e-9) + a[0])
    return np.where(in_, d, -d)


def mouth(c, N):
    """The inside of the mouth: 1 the palate, 2 the floor, else 0."""
    y = c[:, 1] - lips(c[:, 2])
    m = (inside(c) > .040) & (np.abs(y) < .075) & (c[:, 2] > 1.60)
    return np.where(m & (N[:, 1] < -.25), 1, np.where(m & (N[:, 1] > .25), 2, 0))


def gullet(c, N):
    """What is left between palate and floor: the folds at the mouth's back, which nobody shall read as skin."""
    return (mouth(c, N) == 0) & (inside(c) > .060) & (np.abs(c[:, 1] - lips(c[:, 2])) < .085) & (c[:, 2] > 1.50) & (c[:, 2] < 1.88)


def cheek(c, N):
    """0 to 1: how much a place near the mouth's line looks out to the side. At the corners the cheek stands over the line, and it is skin."""
    out = np.clip((N[:, 0] * np.sign(c[:, 0]) - .10) / .25, 0, 1)
    return np.where(inside(c) < .09, out, 0)


def back(c, N):
    """The strip at the mouth's back and in its corners, where palate and floor meet."""
    return (inside(c) > .012) & (np.abs(c[:, 1] - lips(c[:, 2])) < .045) & (c[:, 2] > 1.60) & (c[:, 2] < 1.83) & (cheek(c, N) < .3)


def region(c, at):
    """0 the head, 1 trunk, 2 and 3 the tail, 5 and 6 inside the mouth, from 10 on each leg: its front, its back, the hand's top, its sole."""
    N, leg, foot = at("N"), at("leg"), at("foot")
    out = np.where(c[:, 2] > HEAD, 0, np.where(c[:, 2] > TAIL, 1, np.where(c[:, 2] > TIP, 2, 3)))
    m = mouth(c, N)
    out = np.where(m > 0, 4 + m, out)
    n = 10 + 4 * ((c[:, 0] < 0) + 2 * (c[:, 2] < 0))
    part = np.where((foot > .5) & (c[:, 1] < .155), np.where(N[:, 1] > -.05, 2, 3), np.where(N[:, 2] > 0, 0, 1))
    return np.where((leg > .5) & (c[:, 2] < HEAD), n + part, out)


def side(c, at):
    """Trunk and tail are opened along the belly; the head level with the mouth's corners, and its lower half under the chin."""
    leg = at("leg") > .5
    head = c[:, 2] > HEAD
    up = c[:, 1] > lips(c[:, 2])
    low = ~leg & (c[:, 1] < middle(c[:, 2]) - .05) & ~head
    return np.where(head, np.where(up, 1, -1), np.where(low, np.sign(c[:, 0]), 0)).astype(int)


def pieces(q):
    every = lambda p: np.ones(len(q[p + ".F"]), bool)
    return {"skin": dict(part="clay", faces=every("clay"), n=92000, how="halves", group="hide", density=lambda c: np.where(c[:, 1] < .15, 1.35, 1.0) * np.where(c[:, 2] < -3.2, .85, 1), region=region, side=side, also={0: "head"}, less={5: .55, 6: .55}, cage=.010, far=.03),
            "eye": dict(part="eye", faces=every("eye"), n=1500, how="smart", group="head", density=1.9, cage=.002, far=.008),
            "lid": dict(part="lid", faces=every("lid"), n=3200, how="smart", group="head", density=.9, cage=.002, far=.008), "rim": dict(part="rim", faces=every("rim"), n=900, how="smart", group="head", density=.9, cage=.0015, far=.006)}


def paint(o, clip, path):
    """No paint: how the clay bends (red: near, green: over a hand's breadth), for paint.py."""
    import bpy
    q = np.load(path)
    bend = np.zeros((len(clip.P), 3), "f4")
    n = clip.many[clip.parts.index("clay")]
    a = sum(clip.many[:clip.parts.index("clay")])
    bend[a:a + n, 0], bend[a:a + n, 1] = .5 + .5 * np.tanh(q["clay.bend"] / 40), .5 + .5 * np.tanh(q["clay.wide"] / 14)
    at = o.data.attributes.new("bends", "FLOAT_VECTOR", "POINT")
    at.data.foreach_set("vector", bend.ravel())
    m = bpy.data.materials.new("clay")
    m.use_nodes = True
    t = m.node_tree
    b, k = next(x for x in t.nodes if x.type == "BSDF_PRINCIPLED"), t.nodes.new("ShaderNodeAttribute")
    k.attribute_name = "bends"
    t.links.new(k.outputs["Vector"], b.inputs["Base Color"])
    o.data.materials.append(m)
