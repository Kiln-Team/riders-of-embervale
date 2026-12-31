# SPDX-License-Identifier: MIT
"""The gryphon as something to put armor on: its skin and its wings out of the game's own file, as places round the neck, the trunk, the head, the legs, the tail and on the wings. The shapes (scales, blades, swords, cloth, hide) are
the crocodile's (art/croc/armour/shapes.py); what grows on the skin is laid flat under an armor by cover.py."""
import io
from pathlib import Path

import numpy as np

from croc.armour.shapes import Flesh, Long, Roof, Tube, unit
from kit import glb

ROOT = Path(__file__).resolve().parents[3]
FILE = ROOT / "packs/heights" / "models/mounts/gryphon/gryphon.glb"
LIMBS = ("shoulder", "arm", "foot", "toe", "talon", "hip", "thigh", "leg", "sole", "eye", "lid", "seat", "root", "jaw", "ear", "bib", "hackle", "cuff", "breech", "belly", "crest", "wing", "tail", "head")
PARTS = ("coat", "skin")
A, B = np.array([0, 1.08, .52]), np.array([0, 2.36, 1.24])                                     # the line in breast and neck: h along it, phi from its front


def flesh():
    doc, blob = glb.read(FILE)
    got = {"joints": np.array([doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]),
           "rest": np.linalg.inv(glb.numbers(doc, blob, doc["skins"][0]["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float))}
    more = {}
    for p in doc["meshes"][0]["primitives"]:
        k, a = doc["materials"][p["material"]]["name"], p["attributes"]
        q = {"P": glb.numbers(doc, blob, a["POSITION"]), "F": glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int), "J": glb.numbers(doc, blob, a["JOINTS_0"]), "W": glb.numbers(doc, blob, a["WEIGHTS_0"], True)}
        more[k] = q
        if k in PARTS:
            got |= {f"{k}.{c}": v for c, v in q.items()}
    f = io.BytesIO()
    np.savez(f, **got)
    f.seek(0)
    F = Flesh(f, PARTS, LIMBS)
    F.parts = more
    return F


def coat(flesh, level):
    """The skin of one level as it is drawn, its corners welded: places, triangles, weights (a column for each joint)."""
    doc, blob = glb.read(FILE.with_name(f"gryphon{('', '_lod1', '_lod2', '_lod3')[level]}.glb"))
    for p in doc["meshes"][0]["primitives"]:
        if doc["materials"][p["material"]]["name"] == "coat":
            a = p["attributes"]
            P, F = glb.numbers(doc, blob, a["POSITION"]).astype(float), glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int)
            W = np.zeros((len(P), len(flesh.joints)))
            np.add.at(W, (np.arange(len(P))[:, None], glb.numbers(doc, blob, a["JOINTS_0"]).astype(int)), glb.numbers(doc, blob, a["WEIGHTS_0"], True).astype(float))
            _, one, back = np.unique(np.round(P, 4), axis=0, return_index=True, return_inverse=True)
            F = back.reshape(-1)[F]
            F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
            return P[one], F, W[one] / W[one].sum(1, keepdims=True)


class Wing:
    """The upper side of the left wing as it lies spread at rest: a place for each x (along it) and z (to its trailing edge); the right one is its mirror. Weights are those of the feathers nearest."""

    def __init__(s, f):
        P, W = [], []
        for k in ("feather", "plume", "small"):
            q = f.parts[k]
            w = np.zeros((len(q["P"]), len(f.joints)), "f4")
            np.add.at(w, (np.arange(len(w))[:, None], q["J"].astype(int)), q["W"].astype("f4"))
            lead = w.argmax(1)
            m = np.array([f.joints[j].startswith("wing") for j in lead])
            P.append(q["P"][m].astype(float)), W.append(w[m])
        s.P, s.W, s.f = np.vstack(P), np.vstack(W), f
        s.roof = Roof(s.P, x=(-3.6, 3.6), z=(-1.6, .2), step=.02, soft=3, q=.9, drop=.6)
        x = np.arange(.30, 3.3, .05)
        L = s.P[s.P[:, 0] > 0]
        s.lead = np.array([[a, np.percentile(L[np.abs(L[:, 0] - a) < .04][:, 2], 99.5)] for a in x if (np.abs(L[:, 0] - a) < .04).sum() > 10])   # where its leading edge runs

    def edge(s, x):
        return np.interp(np.abs(x), s.lead[:, 0], s.lead[:, 1])

    def on(s, x, z):
        """place, outwards, towards the tip (x), towards the front (z)"""
        return s.roof.on(x, z)

    def at(s, x, z, d=0.):
        return s.roof.at(x, z, d)

    def top(s, x, z, r=.03):
        """How high its feathers really are there: the roof is smoothed and floats over the leading edge."""
        from scipy.spatial import cKDTree

        from .cover import points
        if not hasattr(s, "net"):
            out = []
            for k in ("feather", "plume", "small"):
                q = s.f.parts[k]
                j = np.array([a.startswith("wing") for a in s.f.joints])
                m = (j[q["J"].astype(int)] * q["W"]).sum(1) > .5
                F = q["F"][m[q["F"]].all(1)]
                if len(F):
                    out.append(points(q["P"][F].astype(float), .012)[0])
            s.net = np.vstack(out)
            s.net[:, 0] = np.abs(s.net[:, 0])
            s.flat = cKDTree(s.net[:, [0, 2]])
        i = s.flat.query_ball_point([abs(x), z], r)
        return float(np.percentile(s.net[i, 1], 97)) if len(i) > 3 else None

    def skin(s, C, names=None):
        """The weights of the wing's own feathers at these places."""
        from scipy.spatial import cKDTree
        if not hasattr(s, "tree"):
            arm = np.array([not any(q in s.f.joints[j] for q in ("primary", "secondary", "tertial", "tip")) for j in s.W.argmax(1)])
            s.trees = {k: (cKDTree(s.P[m]), s.W[m]) for k, m in (("arm", arm), ("all", np.ones(len(arm), bool)))}
            s.tree = 1
        t, W = s.trees[names or "all"]
        d, i = t.query(np.asarray(C, float).reshape(-1, 3), k=6)
        k = 1 / (d + .01)
        w = (W[i] * k[..., None]).sum(1).astype(float)
        return w / w.sum(1, keepdims=True)


class Lay:
    """The surfaces an armor lies on."""

    def __init__(s, f):
        s.f, at = f, f.at
        T = [j for j in f.joints if j.startswith(("pelvis", "spine", "belly", "thigh", "pelvis_hip", "breech"))]
        s.trunk = Long(f.of(*T), -1.36, .60, nz=100, q=.90, soft=2)
        N = [j for j in f.joints if j.startswith(("neck", "spine_004", "spine_005", "spine_006", "shoulder", "bib", "hackle", "upper_arm"))]
        s.neck = Tube(f.of(*N, "head"), A, B, [0, -.5, 1], [1, 0, 0], nh=40, nphi=72, q=.9, soft=2, lo=.10, hi=1.45)                 # phi 0: the breast; 180: the nape; positive to its left
        s.head = Long(f.of("head", "ear_L", "ear_R", "crest"), 1.00, 1.66, nz=44, nphi=72, q=.9, soft=1)
        s.tail = Long(f.of(*[j for j in f.joints if j.startswith("tail")], "pelvis"), -3.45, -1.20, nz=90, nphi=24, q=.9, soft=2)
        s.limb = {}
        for k, e in (("L", 1), ("R", -1)):
            for n, b, out, lo, hi in (("upper_arm", "forearm", [e, 0, .2], .0, .40), ("forearm", "forefoot", [e * .3, 0, 1], .02, .72), ("thigh", "lower_leg", [e, 0, .1], .0, .58), ("lower_leg", "hind_foot", [e, 0, -.3], .02, .72), ("hind_foot", "r_toe", [e * .2, 0, 1], .02, .40)):
                s.limb[n, k] = Tube(f.of(f"{n}_{k}"), at[f"{n}_{k}"], at[f"{b}_{k}"], out, [0, 0, 1] if n in ("upper_arm", "thigh", "lower_leg") else [e, 0, 0], nh=14, nphi=24, lo=lo, hi=hi)
        s.wing = Wing(f)

    def near(s, c, names):
        """How far from its skin (of these joints) a place is, and the skin's place nearest to it."""
        P = s.f.of(*names)
        d = np.linalg.norm(P - np.asarray(c, float), axis=1)
        return float(d.min()), P[d.argmin()].copy()
