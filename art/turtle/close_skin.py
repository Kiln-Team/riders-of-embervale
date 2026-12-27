#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The places where one looked into the turtle, closed: python3 art/turtle/close_skin.py (from the repository's root), after far_shell.py.

The turtle is hollow: its skin ends under the shell, and the shell has no ceiling. As long as head and legs are out nobody notices, but when it draws them in, one saw past the neck into the body, through the backs of skin and stone, and out
again on the other side; the same through two holes in the underside of the rim, beside the tail, and between them, where that underside ends before the tail begins. Found by looking at every picture of all clips from 48 sides
(out/mounts/armour/turtle/NOTES.md).

Three things close it. Faces whose inner side can be seen (inside.json) get a second one: the same corners a few millimetres deeper (in the same place the two would fight for the light), at the edge in the skin itself, with the same joints
and picture, looking inwards. They are as many as it takes so that from no side more than a few dots stay open, and round the throat all of them, because there a player stands in front. In the middle of the body lies a core, one plain
closed piece of dark skin that whoever looks past the throat meets from any direction; in no clip does it come nearer than about 6 cm to skin, stone or the drawn-in head. Over the tail a tongue of the same stone lies in the shell, close
above its underside, and dips into the body before the tail.

Nothing that was there moves: every old corner and triangle stays where it was, number for number; the new ones stand at the end. It works on the models in full quality (art/full) and rounds them for the package as art/tools/round_looks.py
does. A model that is closed already is left alone."""
import json
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art/tools")]
FULL, OUT = ROOT / "art/full/models/mounts/turtle", ROOT / "models/mounts/turtle"
INSIDE = Path(__file__).with_name("inside.json")
# the tongue: along its length, how far back and how high it lies; how wide it is on either side; where it begins, from the middle outwards (there is a notch between two stones)
TONGUE = [(-1.87, .985, .50), (-1.74, .985, .50), (-1.61, .982, .50), (-1.49, .945, .50), (-1.41, .845, .37), (-1.35, .730, .30), (-1.31, .610, .27)]
START = [(0, -1.69), (.05, -1.70), (.10, -1.80), (.17, -1.87), (1, -1.87)]
# the core: how far back a ring of it lies, and how far its twelve corners stand from the middle line (x 0, y 1.05), from the animal's left upwards and round
CORE = [(-1.36, (.39, .46, .41, .41, .33, .15, .15, .16, .10, .10, .10, .16)), (-1.15, (.51, .54, .46, .46, .48, .55, .51, .51, .51, .52, .51, .51)), (-.80, (.62, .62, .60, .58, .60, .62, .62, .53, .55, .57, .54, .54)),
        (-.35, (.62,) * 12), (.05, (.61, .62, .60, .58, .58, .62, .62, .61, .62, .60, .62, .62)), (.22, (.58, .62, .56, .54, .55, .62, .60, .61, .62, .59, .61, .62)), (.30, (.31, .46, .51, .50, .52, .47, .32, .25, .25, .29, .22, .22))]
DARK = 1776 / 2048, 1568 / 2048, 80 / 2048                                                      # dark folds in the skin's picture: where, how wide
DEEP = {"": .003, "_lod1": .004, "_lod2": .006, "_lod3": .010}
KIND, WIDE = {5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}, {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def tongue(level, P, F, uv):
    """Its corners, light, picture and triangles. It wears the stone of the underside it lies on, laid to and fro."""
    every = 1 if level in ("", "_lod1") else 2
    row, col = np.array(TONGUE)[::every], np.linspace(-1, 1, 9)[::every]
    X = np.zeros((len(row), len(col), 3))
    for i, (z, y, w) in enumerate(row):
        x = col * w
        X[i] = np.column_stack([x, 0 * x + y, np.maximum(z, np.interp(abs(x), *np.array(START).T)) if i == 0 else 0 * x + z])
    a, b = np.gradient(X, axis=0), np.gradient(X, axis=1)
    N = np.cross(b, a)                                                                        # it looks down and back
    N /= np.linalg.norm(N, axis=2, keepdims=True)
    C, n = P[F].mean(1), np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    under = (n[:, 1] < -.8 * np.linalg.norm(n, axis=1)) & (abs(C[:, 1] - .92) < .04) & (abs(C[:, 0]) < .6) & (abs(C[:, 2] + 1.78) < .18)
    v = np.unique(F[under])
    v = v[(abs(uv[v] - np.median(uv[v], 0)) < .08).all(1)]
    M = np.linalg.lstsq(np.column_stack([P[v][:, [0, 2]], np.ones(len(v))]), uv[v], rcond=None)[0]
    long = np.vstack([np.zeros(len(col)), np.cumsum(np.linalg.norm(np.diff(X, axis=0), axis=2), 0)])
    there = -1.90 + .26 - abs((long + .0) % .52 - .26)
    T = np.dstack([X[:, :, 0] * .9, there, np.ones_like(there)]) @ M
    g = np.arange(X[:, :, 0].size).reshape(X.shape[:2])
    p, q, r, s = (e.ravel() for e in (g[:-1, :-1], g[:-1, 1:], g[1:, 1:], g[1:, :-1]))
    G = np.vstack([np.column_stack([p, q, r]), np.column_stack([p, r, s])])
    X, N, T = X.reshape(-1, 3), N.reshape(-1, 3), T.reshape(-1, 2)
    if (np.cross(X[G[:, 1]] - X[G[:, 0]], X[G[:, 2]] - X[G[:, 0]]) * N[G[:, 0]]).sum() < 0:
        G = G[:, ::-1]
    return X, N, T, G


def core():
    """Its corners, light, picture and triangles: seven rings of twelve corners and a corner in the middle of either end."""
    turn = np.arange(12) * np.pi / 6
    X = np.array([[(r * np.cos(a), 1.05 + r * np.sin(a), z) for r, a in zip(far, turn)] for z, far in CORE])
    n = X[:, :, 0].size
    G = [t for i in range(len(X) - 1) for k in range(12) for a, b, c, d in [(12 * i + k, 12 * i + (k + 1) % 12, 12 * i + 12 + (k + 1) % 12, 12 * i + 12 + k)] for t in ((a, b, c), (a, c, d))]
    G += [(n, (k + 1) % 12, k) for k in range(12)] + [(n + 1, n - 12 + k, n - 12 + (k + 1) % 12) for k in range(12)]
    T = np.array([(abs(k - 6) / 6, i / (len(X) - 1)) for i in range(len(X)) for k in range(12)] + [(.5, .35), (.5, .65)])   # to and fro round it, so that no seam is needed
    X, G = np.vstack([X.reshape(-1, 3), X[0].mean(0), X[-1].mean(0)]), np.array(G)
    way = np.cross(X[G[:, 1]] - X[G[:, 0]], X[G[:, 2]] - X[G[:, 0]])
    assert (way * (X[G].mean(1) - (0, 1.05, -.5))).sum(1).min() > 0
    N = sum(np.column_stack([np.bincount(G[:, k], way[:, c], len(X)) for c in range(3)]) for k in range(3))
    return X, N / np.linalg.norm(N, axis=1, keepdims=True), np.array(DARK[:2]) + T * DARK[2], G


def close(data, level):
    """The bytes of a model -> the bytes with everything closed, or None if it is."""
    size, = struct.unpack_from("<I", data, 12)
    doc, blob = json.loads(data[20:20 + size]), data[28 + size:]

    def numbers(i):
        a, n = doc["accessors"][i], WIDE[doc["accessors"][i]["type"]]
        return np.frombuffer(blob, KIND[a["componentType"]], a["count"] * n, doc["bufferViews"][a["bufferView"]]["byteOffset"]).reshape(-1, n)
    part = {doc["materials"][p["material"]]["name"]: p for p in doc["meshes"][0]["primitives"]}
    grown, say = {}, []
    for name, want in json.loads(INSIDE.read_text())[level].items():
        p = part[name]
        f = numbers(p["indices"])
        F = f.reshape(-1, 3).astype(int)
        if len(F) != want["of"]:
            assert len(F) - want["of"] - len(want["faces"]) in (0, 24, 96, len(core()[3])), (level, name)
            return None
        faces, P, N = np.array(want["faces"], int), *(numbers(p["attributes"][k]).astype(float) for k in ("POSITION", "NORMAL"))
        _, place = np.unique(np.round(P / 2e-5).astype(int), axis=0, return_inverse=True)
        place = place.ravel()
        both, count = np.unique(np.sort(place[F], 1), axis=0, return_inverse=True, return_counts=True)[1:]
        assert (count[both.ravel()[faces]] == 1).all(), (level, name, "has an inner side already")
        v, again = np.unique(F[faces], return_inverse=True)
        n = doc["accessors"][p["attributes"]["POSITION"]]["count"]
        way = np.column_stack([np.bincount(place[v], N[v, k], len(P)) for k in range(3)])[place].astype(float)     # corners at one place go the same way, so that no crack opens between them
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        rest = np.ones(len(F), bool)
        rest[faces] = False
        edge = np.zeros(place.max() + 1, bool)
        edge[place[F[rest]]] = True
        way[edge[place]] = 0                                                                  # at its edge the inner side runs out into the skin: a step of 3 mm is a slit of light, seen from the side
        for k, i in p["attributes"].items():
            q = numbers(i)
            grown[i] = np.vstack([q, -q[v] if k == "NORMAL" else q[v] - DEEP[level] * way[v] if k == "POSITION" else q[v]]).astype(q.dtype)
        f = np.concatenate([f.ravel(), (again.reshape(-1, 3)[:, ::-1] + n).ravel()])
        at = p["attributes"]
        X, N, T, G = tongue(level, numbers(at["POSITION"]).astype(float), F, numbers(at["TEXCOORD_0"]).astype(float)) if name == "shell" else core()
        joints, weights = numbers(at["JOINTS_0"]), numbers(at["WEIGHTS_0"])
        slot = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]].index("shell")          # both hang on the shell, which is one stiff piece
        J, whole = np.zeros((len(X), 4), int), np.zeros((len(X), 4))
        J[:, 0], whole[:, 0] = slot, 65535 if weights.dtype.kind == "u" else 1
        for k, x in dict(POSITION=X, NORMAL=N, TEXCOORD_0=T, JOINTS_0=J, WEIGHTS_0=whole).items():
            grown[at[k]] = np.vstack([grown[at[k]], x]).astype(numbers(at[k]).dtype)
        f = np.concatenate([f, (G + n + len(v)).ravel()])
        say.append(f"and a {'tongue' if name == 'shell' else 'core'} of {len(G)} triangles")
        assert f.max() < 65535
        grown[p["indices"]] = f.astype(numbers(p["indices"]).dtype)
        say.append(f"{name} {len(want['faces'])} triangles ({len(v)} corners)")
    print(f"  turtle{level}: an inner side for " + ", ".join(sorted(say, reverse=True)))
    out = b""
    views = {doc["accessors"][i]["bufferView"]: x for i, x in grown.items()}
    assert len(views) == len(grown)
    for i, v in enumerate(doc["bufferViews"]):
        x = views[i].tobytes() if i in views else blob[v["byteOffset"]:v["byteOffset"] + v["byteLength"]]
        out += b"\0" * (-len(out) % 4)
        v["byteOffset"], v["byteLength"] = len(out), len(x)
        out += x
    for i, x in grown.items():
        a = doc["accessors"][i]
        a["count"] = len(x) if a["type"] != "SCALAR" else x.size
        if "min" in a:
            a["min"], a["max"] = x.min(0, keepdims=x.ndim == 1).tolist(), x.max(0, keepdims=x.ndim == 1).tolist()
    out += b"\0" * (-len(out) % 4)
    doc["buffers"] = [{"byteLength": len(out)}]
    text = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode()
    text += b" " * (-len(text) % 4)
    return struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(out), len(text), 0x4E4F534A) + text + struct.pack("<I4s", len(out), b"BIN\0") + out


if __name__ == "__main__":
    from round_looks import model
    full, out = (Path(x) for x in sys.argv[1:3]) if len(sys.argv) > 2 else (FULL, OUT)     # another place to try it
    for level in ("", "_lod1", "_lod2", "_lod3"):
        f = full / f"turtle{level}.glb"
        data = close(f.read_bytes(), level)
        if data is None:
            print(f"  {f.name}: closed already")
            continue
        f.write_bytes(data)
        (out / f.name).write_bytes(model(data))
        print(f"  {f.name}: {f.stat().st_size} bytes")
