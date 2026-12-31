# SPDX-License-Identifier: MIT
"""The wings over a clip on the ground: closed on the flanks, let go a little by every step, opened for balance where the pegasus opens them (art/pegasus/anim/ground.py, whose rules these are).
A clip can add to that: clip.wings = seconds -> (left, right), controls as in gwing.py."""
import numpy as np

from kit.gait import FPS
from pegasus import ground, gwing

OWN = {}                                                                # clip -> rows as in ground.OPEN: what the gryphon does with its wings that the pegasus doesn't
ground.OPEN.update(OWN)
# gait -> how far a stride throws the closed wing: the arm off the flank, the wrist up and down over the back, the forearm, the feathers; degrees
THROWN = dict(walk=(1.2, 3.0, .9, 2.2), trot=(2.4, 5.6, 1.8, 4.6), canter=(3.0, 7.0, 2.4, 6.4), gallop=(3.8, 8.6, 3.0, 8.0))


def thrown(name, M, names, loop):
    """What a stride does to the closed wings, [frame] of (left, right): they are heavy. The arm gives first, then the wrist, then the feathers, each a moment after what it hangs on; and none of it goes into the flank."""
    gait = next((g for g in THROWN if name.startswith(g)), None)
    if not gait or not loop:
        return None
    arm, wrist, fore, feather = THROWN[gait]
    pulls = ground.shaken(M[:, names.index("spine_006")], loop)
    a = [ground.hang(p[0] + .5 * p[1], loop, 2.6, .5) for p in pulls]
    a = [x - x[:-1].mean() for x in a]
    b = [ground.hang(x, loop, 2.9, .42) for x in a]
    c = [ground.hang(x, loop, 3.3, .40) for x in b]
    a, b, c = ([x / max(np.abs(y).max() for y in q) for x in q] for q in (a, b, c))
    return [tuple(dict(raise_=arm * (1 - a[s][i]), perk=-wrist * b[s][i], fold=-.006 * arm * (1 - a[s][i]), fore_up=-fore * b[s][i], hand_up=-fore * c[s][i], trail=-feather * c[s][i], bend=-feather * c[s][i])
                  for s in (0, 1)) for i in range(len(M))]


def over(rig, clip):
    names = [n for n in rig.names if not n.startswith("wing_") and n in clip.frames[0]]
    M = np.array([[f[n] for n in names] for f in clip.frames])
    k, T = names.index(gwing.CARRIER), (len(clip.frames) - 1) / FPS
    L, R = ground.layer(clip.name, M, names, clip.loop)
    much, own, stride = .3 if ground.wet(clip.name) else 1.0, getattr(clip, "wings", None), thrown(clip.name, M, names, clip.loop)
    for i, f in enumerate(clip.frames):
        shake = ground.flutter(clip.name, i / FPS, T)
        more = own(i % (len(M) - 1) / FPS if clip.loop else i / FPS) if own else stride[i] if stride else ({}, {})
        l, r = ({x: sum(q.get(x, 0.0) for q in (c, shake, m)) for x in {*c, *shake, *m}} for c, m in zip((L[i], R[i]), more))
        f.update(gwing.pose(gwing.perked(l, much), gwing.perked(r, much), body=M[i, k]))
    clip.wings = None                                                   # a function: not for sending between processes
    return clip
