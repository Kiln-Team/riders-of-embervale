# SPDX-License-Identifier: MIT
"""On which side the joints of the legs bend: the elbow back (or straight out), the knee ahead, the hock back, in every picture of a clip.

  python3 art/kit/elbows.py KEY models/.../<clips>.glb MODEL.glb [clip ...]      a line for each clip and joint that ever bends the other way: seconds, and how far it stood off its line there, share of the leg
  `sides(rig, frames)` does the same for frames that are still in memory."""
import sys
from pathlib import Path

import numpy as np

sys.path[:0] = [str(Path(__file__).resolve().parents[1])]


def sides(rig, frames):
    """{(leg, joint number): row over the pictures: metres the joint stands ahead (+) or behind (-) the line between its neighbors: out, up, ahead, and the angle in the joint}; joint 1 the elbow or knee, 2 the wrist or hock."""
    out = {}
    for key, leg in rig.legs.items():
        rows = {}
        for f in frames:
            at = lambda j: f[j]                                                            # noqa: E731
            S = at(leg.parts[0][0])[:3, :3] @ leg.S + at(leg.parts[0][0])[:3, 3]
            p = [S]
            for part, v in zip(leg.parts, leg.v):
                p.append(p[-1] + at(part[0])[:3, :3] @ v)
            for i in range(1, len(p) - 1):
                a, e, b = p[i - 1], p[i], p[i + 1]
                d = (b - a) / np.linalg.norm(b - a)
                off = (e - a) - d * ((e - a) @ d)
                rows.setdefault(i, []).append([*(off * [leg.side, 1, 1]), np.degrees(np.arccos(np.clip((a - e) @ (b - e) / np.linalg.norm(a - e) / np.linalg.norm(b - e), -1, 1)))])
        out.update({(key, i): np.array(v) for i, v in rows.items()})
    return out
