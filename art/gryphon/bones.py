# SPDX-License-Identifier: MIT
"""The gryphon's skeleton as the kit reads it (mounts/drafts/gryphon.glb), out of shape.rig(). Every joint of the body hangs on `root`; the tail hangs in itself, and the wings are a chain on spine_006, joint for joint and with the
names and axes of the pegasus's (art/pegasus/wing.py), so that what is made for its wings fits these.

  python3 art/gryphon/bones.py"""
import json
import struct
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art/gryphon"), str(ROOT / "art")]
import gwing  # noqa: E402
import shape  # noqa: E402
from kit import animal, glb, skeleton  # noqa: E402
from kit.space import quat  # noqa: E402


def with_wings(path, order):
    """Hangs the wings into a skeleton that has none, after its own joints."""
    doc, data = glb.read(path)
    nodes, skin = doc["nodes"], doc["skins"][0]
    acc = doc["accessors"][skin["inverseBindMatrices"]]
    view = doc["bufferViews"][acc["bufferView"]]
    bind = bytes(data[view.get("byteOffset", 0):view.get("byteOffset", 0) + 64 * acc["count"]])
    rest, at = gwing.rest(), {n["name"]: i for i, n in enumerate(nodes)}
    trunk = np.eye(4)
    trunk[:3, 3] = shape.rig().at(gwing.CARRIER)                                       # it stands as the world does at rest
    for n in order:
        up = gwing.PARENT[n]
        L = np.linalg.inv(rest[up] if up in rest else trunk) @ rest[n]
        at[n] = len(nodes)
        nodes.append({"name": n, "translation": [float(v) for v in L[:3, 3]], "rotation": [float(v) for v in quat(L[:3, :3])]})
        nodes[at[up]].setdefault("children", []).append(at[n])
        skin["joints"].append(at[n])
        bind += struct.pack("<16f", *np.linalg.inv(rest[n]).T.flatten())
    acc["count"] = len(skin["joints"])
    doc["bufferViews"], doc["buffers"], acc["bufferView"] = [{"buffer": 0, "byteOffset": 0, "byteLength": len(bind)}], [{"byteLength": len(bind)}], 0
    glb.write(path, doc, bind)


def main():
    animal.use(ROOT / "packs/heights")
    r, a = shape.rig(), animal.load("gryphon")
    joints = {n: (h, t) for n, h, t in zip(r.names, r.head, r.tip) if n != "root" and not n.startswith("wing_")}
    to = ROOT / "packs/heights" / a["model"]["file"]
    skeleton.write(str(to), joints, a["skeleton"], "gryphon")
    with_wings(str(to), gwing.JOINTS)
    print(to, len(joints) + 1 + 4 + len(gwing.JOINTS), "joints with the soles")


if __name__ == "__main__":
    main()
