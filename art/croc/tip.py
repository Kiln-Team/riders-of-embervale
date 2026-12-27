#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The end of the crocodile's tail drawn out to a tip: python3 art/croc/tip.py (from the repository's root), after close_skin.py.

The tail ended blunt: a blade still 10 cm high where it stopped, right before the rider's camera. That camera looks down along the tail as steeply as the tail's underside rose to its end, so the last 40 cm of the underside lay across the picture
like a cut. Over these 40 cm the back now comes down to the underside and the underside runs on nearly straight: the tip is 2 to 3 cm high and lies low. Its length, its thickness, its joints and its picture stay, and every corner and triangle
keeps its number; from 40 cm before the end on to the head not one corner moves. The armors go through the same function (armour/write.py), so that what lies on the tail follows it.
It works on the models in full quality (art/full) and rounds them for the package as art/tools/round_looks.py does. A model that has its tip already is left alone."""
import json
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art/tools")]
FULL, OUT = ROOT / "art/full/models/mounts/croc", ROOT / "models/mounts/croc"
END, LONG = -4.411, .40                                                                        # where the tail ends, how much of it is drawn out
UNDER, BACK = (.450, -.42, -.095), (.550, .43, -.172)                                           # the underside and the back (without the crest): height at the end, how they climb from there, how far they go down at the end


def lines(z):
    """The underside and the back there, and how far each goes down."""
    far, d = np.maximum(z - END, 0), (1 - np.clip((z - END) / LONG, 0, 1)) ** 1.6
    return UNDER[0] + UNDER[1] * far, BACK[0] + BACK[1] * far, UNDER[2] * d, BACK[2] * d


def back(z):
    return lines(z)[1]


def down(y, z):
    """What is between the two lines is drawn together, what stands above the back (the crest) keeps its height."""
    low, top, a, b = lines(z)
    return np.where(y > top, y + b, y + a + (y - low) / (top - low) * (b - a))


def taper(P, N=None):
    """Corners (and their light) of the blunt tail -> of the pointed one."""
    y, z = P[:, 1], P[:, 2]
    Q, on = P.copy(), z < END + LONG
    Q[on, 1] = down(y, z)[on]
    if N is None:
        return Q
    h = 1e-4
    M = N.copy()
    M[:, 1] = N[:, 1] * 2 * h / (down(y + h, z) - down(y - h, z))
    M[:, 2] = N[:, 2] - (down(y, z + h) - down(y, z - h)) / (2 * h) * M[:, 1]
    M /= np.linalg.norm(M, axis=1, keepdims=True)
    M[~on] = N[~on]
    return Q, M


def blunt(Q):
    """The way back: where a corner of the pointed tail was."""
    y, z = Q[:, 1], Q[:, 2]
    low, top, a, b = lines(z)
    k = (b - a) / (top - low)
    P, on = Q.copy(), z < END + LONG
    P[on, 1] = np.where(y > top + b, y - b, (y - a + low * k) / (1 + k))[on]
    return P


def point(data):
    """The bytes of a model -> the bytes with the pointed tail, or None if it has it."""
    size, = struct.unpack_from("<I", data, 12)
    doc, blob = json.loads(data[20:20 + size]), bytearray(data[28 + size:])
    p, = [p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] == "hide"]
    P, N = (np.frombuffer(blob, "<f4", 3 * doc["accessors"][i]["count"], doc["bufferViews"][doc["accessors"][i]["bufferView"]]["byteOffset"]).reshape(-1, 3) for i in (p["attributes"]["POSITION"], p["attributes"]["NORMAL"]))
    assert abs(P[:, 2].min() - END) < .003
    if np.ptp(P[P[:, 2] < END + .02, 1]) < .06:
        return None
    Q, M = taper(P.astype(float), N.astype(float))
    print(f"  {int((Q != P).any(1).sum())} of {len(P)} corners moved, at most {np.abs(Q - P).max() * 100:.1f} cm; height at the end {np.ptp(P[P[:, 2] < END + .02, 1]) * 100:.1f} -> {np.ptp(Q[P[:, 2] < END + .02, 1]) * 100:.1f} cm")
    for i, x in ((p["attributes"]["POSITION"], Q), (p["attributes"]["NORMAL"], M)):
        x, a = x.astype("<f4"), doc["accessors"][i]
        at = doc["bufferViews"][a["bufferView"]]["byteOffset"]
        blob[at:at + x.nbytes] = x.tobytes()
        if "min" in a:
            a["min"], a["max"] = x.min(0).tolist(), x.max(0).tolist()
    text = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode()
    text += b" " * (-len(text) % 4)
    return struct.pack("<4sIIII", b"glTF", 2, 28 + len(text) + len(blob), len(text), 0x4E4F534A) + text + struct.pack("<I4s", len(blob), b"BIN\0") + bytes(blob)


if __name__ == "__main__":
    from round_looks import model
    full, out = (Path(x) for x in sys.argv[1:3]) if len(sys.argv) > 2 else (FULL, OUT)     # another place to try it
    for level in ("", "_lod1", "_lod2", "_lod3"):
        f = full / f"croc{level}.glb"
        data = point(f.read_bytes())
        if data is None:
            print(f"  {f.name}: has its tip already")
            continue
        f.write_bytes(data)
        (out / f.name).write_bytes(model(data))
        print(f"  {f.name}: {f.stat().st_size} bytes")
