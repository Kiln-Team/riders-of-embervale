# SPDX-License-Identifier: MIT
"""need.py <clips.glb> [clip ...]: how much rope it takes from the ground on one side over her to the ground on the other, at several places along her, the most in each clip. Under the net it should never be more than 21.5 m."""
import sys
import numpy as np
import fall
import her

PIN, AT, HALF = 7.2, (2, 4, 6, 8, 10, 11.5), .45          # the ropes' ends to her sides; slices along her: she stands at z 9.9 and looks along +z; and how thick a slice is


def over(x, y):
    """The shortest rope over these places, from pin to pin."""
    h = []
    for q in sorted([(-PIN, 0.), (PIN, 0.)] + [(a, b) for a, b in zip(x, y) if abs(a) <= PIN]):
        while len(h) > 1 and (h[-1][0] - h[-2][0]) * (q[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (q[0] - h[-2][0]) >= 0: h.pop()
        h.append(q)
    return np.linalg.norm(np.diff(np.array(h), axis=0), axis=1).sum()


if __name__ == '__main__':
    H = her.Her(fall.MODELS + 'dragon_lod2.glb', fall.HER); C = her.Clips(H, [sys.argv[1]])
    for clip in sys.argv[2:] or sorted(C.long):
        T = np.arange(0, C.long[clip], .05); r = []
        for t in T: V = H.skin(H.bones(C.at(clip, t))); r.append([over(*V[np.abs(V[:, 2] - z) < HALF][:, :2].T) for z in AT])
        r = np.array(r); print(f'{clip:20} most rope {r.max():5.1f} m at {T[r.max(1).argmax()]:.2f} s;', ', '.join(f'z {z}: {m:.1f}' for z, m in zip(AT, r.max(0))))
