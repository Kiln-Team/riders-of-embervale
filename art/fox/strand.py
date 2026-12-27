# SPDX-License-Identifier: MIT
"""One red strand in the middle of the white breast: when the fox gathers in the gallop it hangs under the breast with air round it and looks like a loose tuft. It takes the spot in the picture, and so
the colour, of the nearest white strip. No corner moves, both coats and all levels alike.

  python3 art/fox/strand.py MODEL.glb [MODEL.glb ...]          after tufts.py; writes them in place, a second time finds nothing"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from tufts import Hair  # noqa: E402
from kit import glb  # noqa: E402

PLACE, ROUND = np.array([.04, .93, .54]), .06                                                    # the middle of the strand at rest, and how far another level may have it from there


def main(path):
    h = Hair(path)
    names = [h.doc["nodes"][i]["name"] for i in h.doc["skins"][0]["joints"]]
    J, W = (glb.numbers(h.doc, h.blob, h.prim["attributes"][k], k[0] == "W").astype(float) for k in ("JOINTS_0", "WEIGHTS_0"))
    white, red = (h.pale > .42) & (h.colour.mean(1) > .16), (h.pale < .25) & (h.colour[:, 0] > .10)
    size, far = np.bincount(h.own), np.linalg.norm(h.mid - PLACE, axis=1)
    UV, done = h.UV.copy(), []
    for a in np.flatnonzero(red & (far < ROUND)):
        own = np.flatnonzero(h.own == a)
        if not names[int(J[own[0]][np.argmax(W[own[0]])])].startswith("spine"):                  # the legs' own red hair beside it stays
            continue
        like = np.flatnonzero(white & (size == size[a]))
        r = like[np.argmin(np.linalg.norm(h.mid[like] - h.mid[a], axis=1))]
        UV[own] = h.UV[h.own == r]
        done.append((int(a), h.mid[a].round(2).tolist(), "like", int(r), h.mid[r].round(2).tolist()))
    print(Path(path).name, "strips", h.n, "red ones near", int((red & (far < ROUND)).sum()), "changed", done)
    if done:
        acc = h.doc["accessors"][h.prim["attributes"]["TEXCOORD_0"]]
        view = h.doc["bufferViews"][acc["bufferView"]]
        at, blob, new = view.get("byteOffset", 0) + acc.get("byteOffset", 0), bytearray(h.blob), UV.astype("<f4").tobytes()
        assert acc["componentType"] == 5126 and view.get("byteStride", 8) == 8 and len(new) == 8 * acc["count"]
        blob[at:at + len(new)] = new
        glb.write(path, h.doc, bytes(blob))


if __name__ == "__main__":
    for p in sys.argv[1:]:
        main(p)
