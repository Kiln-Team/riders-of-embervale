# SPDX-License-Identifier: MIT
"""How far a foot slides over the floor while it touches it: for each clip and leg the longest way in one go, metres, and when. A foot touches where its lowest skin is within `NEAR` of the floor in both pictures.

  slides(rig, skin, frames) -> {leg: (metres, second it begins, second it ends)}; skin: home.skins(model, rig)"""
import numpy as np

NEAR = .015


def slides(rig, skin, frames, fps=60, near=NEAR):
    out = {}
    for key, leg in rig.legs.items():
        pts, was, way, begun, best, last = [], None, 0.0, 0, (0.0, 0, 0), None
        for n, f in enumerate(frames):
            P, at = [], None
            for i, part in enumerate(leg.parts[-2:]):
                M = f[part[0]]
                q = skin[key][len(leg.parts) - 2 + i]
                j = min(len(leg.parts) - 2 + i, len(leg.v) - 1)
                J = joints(leg, f)
                P.append(J[min(len(leg.parts) - 2 + i, len(J) - 1)] + q @ M[:3, :3].T)
            P = np.concatenate(P)
            down = P[:, 1] < near
            if was is not None and (both := down & was[1]).any():
                step = float(np.median(np.hypot(*(P[both] - was[0][both])[:, [0, 2]].T)))
                way += step if step > 2e-4 else 0.0
                if way > best[0]:
                    best = (way, begun / fps, n / fps)
            else:
                way, begun = 0.0, n
            was = (P, down)
        out[key] = best
    return out


def joints(leg, f):
    M = f[leg.parts[0][0]]
    p = [M[:3, :3] @ leg.S + M[:3, 3]]
    for part, v in zip(leg.parts, leg.v):
        p.append(p[-1] + f[part[0]][:3, :3] @ v)
    return p
