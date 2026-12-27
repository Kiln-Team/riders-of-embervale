#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes models/warhorse.measurements.json: sizes of the model, and for every clip of models/warhorse-clips.glb what a file check can see (lengths, seams, foot slide,
lowest and furthest point of the skinned mesh). The tests and the other lanes read it.

  python3 art/anim/measurements.py            (after write_clips.py; about half a minute)"""
import json
import math
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

import glb
import measure
import rig as R

ROOT = Path(__file__).resolve().parents[2]
MODEL, CLIPS = ROOT / "models" / "warhorse.glb", ROOT / "models" / "warhorse-clips.glb"
KIND = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def mesh(path):
    """Points, joints (by name order of the rig), weights, material name per point, triangles."""
    doc, blob = glb.read(path)

    def acc(i):
        a = doc["accessors"][i]
        v = doc["bufferViews"][a["bufferView"]]
        t, n = np.dtype(KIND[a["componentType"]]), WIDE[a["type"]]
        start, step = v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride") or t.itemsize * n
        x = np.lib.stride_tricks.as_strided(np.frombuffer(blob, np.uint8, offset=start)[:], (a["count"], t.itemsize * n), (step, 1)) if step != t.itemsize * n else np.frombuffer(blob, np.uint8, a["count"] * step, start)
        x = np.ascontiguousarray(x).view(t).reshape(-1, n)
        return x / np.iinfo(t).max if a.get("normalized") else x
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    V, J, W, M, F, n = [], [], [], [], [], 0
    for m in doc["meshes"]:
        for p in m["primitives"]:
            a = p["attributes"]
            v = acc(a["POSITION"]).astype(float)
            w = acc(a["WEIGHTS_0"]).astype(float)
            V.append(v)
            J.append(acc(a["JOINTS_0"]).astype(int))
            W.append(w / w.sum(1, keepdims=True))
            M += [doc["materials"][p["material"]]["name"]] * len(v)
            F.append(acc(p["indices"]).reshape(-1, 3).astype(int) + n)
            n += len(v)
    return np.concatenate(V), np.concatenate(J), np.concatenate(W), np.array(M), np.concatenate(F), names


def top(V, F, x, z):
    """The highest surface over the point (x, z) of the rest model."""
    a, b, c = (V[F[:, i]] for i in range(3))
    d = (b[:, 2] - c[:, 2]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 2] - c[:, 2])
    with np.errstate(divide="ignore", invalid="ignore"):
        u = ((b[:, 2] - c[:, 2]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (z - c[:, 2])) / d
        v = ((c[:, 2] - a[:, 2]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (z - c[:, 2])) / d
        ok = (u >= 0) & (v >= 0) & (u + v <= 1)
        return float((u * a[:, 1] + v * b[:, 1] + (1 - u - v) * c[:, 1])[ok].max())


def sizes():
    V, J, W, M, F, names = mesh(MODEL)
    solid = np.array(["Hair" not in m for m in M])
    seat = [(top(V, F[solid[F[:, 0]]], .0005, z), z) for z in np.arange(.10, .40, .005)]
    y, z = min(seat)
    rig = R.Rig(str(MODEL))
    return {"modelScale": 1.27, "dimensionsMeters": {
        "withersHeight": round(top(V, F[(M == "WH_Coat")[F[:, 0]]], .0005, .72), 4), "saddleSeatDipY": round(top(V, F[solid[F[:, 0]]], .0005, .2308), 4), "saddleSeatDipZ": 0.2308,
        "saddleSeatLowestY": round(y, 4), "saddleSeatLowestZ": round(float(z), 3), "seatJointY": round(float(rig.p["seat"][1]), 4), "seatJointZ": round(float(rig.p["seat"][2]), 4),
        "restBboxMin": [round(float(q), 4) for q in V.min(0)], "restBboxMax": [round(float(q), 4) for q in V.max(0)]}}


def one(name):
    f = measure.File(str(CLIPS))
    foot = json.loads((ROOT / "models" / "footfalls.json").read_text())["clips"][name]
    V, J, W, M, F, names = mesh(MODEL)
    A = f.worlds(name, names)
    rest = f.rig.rest | {sole: f.rig.rest[hoof] for hoof, sole in R.SOLES.items()}
    D = np.array([A[n] @ np.linalg.inv(rest[n]) for n in names])              # joint, frame, 4, 4
    n = D.shape[1] - 1
    lo, hi = np.full(3, np.inf), np.full(3, -np.inf)
    X = np.concatenate([V, np.ones((len(V), 1))], 1)
    solid = np.array(["Hair" not in m for m in M])
    low = np.inf
    for i in range(0, n + 1, 2):
        P = np.zeros((len(V), 3))
        for k in range(4):
            P += W[:, k:k + 1] * np.einsum("vab,vb->va", D[J[:, k], i, :3], X)
        lo, hi, low = np.minimum(lo, P.min(0)), np.maximum(hi, P.max(0)), min(low, P[solid, 1].min())
    out = {"frames": n, "durationSeconds": round(n / 60, 4), "loop": foot["loop"]}
    if foot.get("groundSpeed") and foot["loop"]:
        g = out["groundSpeed"] = foot["groundSpeed"]
        if not name.endswith(("_up", "_down")):                                  # those stand on a slope, and only once the game's foot solver has set their hooves on it
            s = measure.slide(f, name, g.get("forward", 0.0), 1.0, -g.get("right", 0.0), g.get("turnLeftDegrees", 0.0))
            out["footSlideCm"] = {k: round(float(v[0]), 2) for k, v in s.items()}
    P = np.array([A[j][:, :3, 3] for j in names])
    if foot["loop"]:
        out["loopSeamMm"] = round(float(np.linalg.norm(P[:, 0] - P[:, -1], axis=1).max() * 1000), 3)
        out["loopSeamDeg"] = round(max(math.degrees(2 * math.asin(min(1, np.linalg.norm(A[j][0, :3, :3] - A[j][-1, :3, :3]) / math.sqrt(8)))) for j in names), 3)
    seat = np.einsum("fab,b->fa", D[names.index("seat")], [0, 2.062, .231, 1])[:, :3]
    out["seatMean"] = [round(float(q), 4) for q in seat[:-1].mean(0) * [-1, 1, 1]]                  # the game's axes: x to the horse's right
    out["seatTravelMm"] = [round(float(np.ptp(seat[:, a]) * 1000), 1) for a in range(3)]
    hair = f.rig.p["tail_005"] * 2 - f.rig.p["tail_004"]                         # about the tip of the tail
    tip = np.einsum("fab,b->fa", D[names.index("tail_005")], [*hair, 1])[:, :3]
    out["tailTipTravelMm"] = [round(float(np.ptp(tip[:, a]) * 1000)) for a in range(3)]
    out["tailTipFastest"] = round(float(np.linalg.norm(np.diff(tip, axis=0), axis=1).max() * 60), 1)       # m/s, against the horse's root
    turn = np.array([D[names.index(f"tail_00{k}")][:, :3, :3] for k in range(1, 6)])                 # how far each joint of the tail is turned
    bend = np.einsum("kfab,kfac->kfbc", turn[:-1], turn[1:])
    out["tailWaveDegrees"] = round(float(np.ptp(np.degrees(np.unwrap([math.atan2(m[2, 1], m[1, 1]) for m in np.einsum("fab,fac->fbc", turn[1], turn[4])])))), 1)
    out["tailSharpestBendDegrees"] = round(float(np.degrees(np.arccos(np.clip((np.einsum("kfaa->kf", bend) - 1) / 2, -1, 1))).max()), 1)
    out["minMeshY"] = round(float(low), 4)
    # the game's axes: x to the horse's right
    out["reachMin"], out["reachMax"] = [round(float(q), 2) for q in (-hi[0], lo[1], lo[2])], [round(float(q), 2) for q in (-lo[0], hi[1], hi[2])]
    return name, out


def main():
    names = measure.File(str(CLIPS)).names
    doc = sizes()
    doc["comment"] = "Made by art/anim/measurements.py from the files in models/. Metres; reach: the furthest points of the moving mesh, hair and tail too, in the game's axes (x to the horse's right)."
    with ProcessPoolExecutor(3) as ex:
        doc.update(dict(ex.map(one, names)))
    (ROOT / "models" / "warhorse.measurements.json").write_text(json.dumps(doc, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(doc["dimensionsMeters"]))
    for n in names:
        c = doc[n]
        print(f"{n:13} {c['durationSeconds']:7.3f} s slide {c.get('footSlideCm', '')} seam {c.get('loopSeamMm', '')} low {c['minMeshY']} reach {c['reachMin']} {c['reachMax']}")


if __name__ == "__main__":
    main()
