# SPDX-License-Identifier: MIT
"""The same for her other side. standing.py's `other` does it for a clip's keys; here for a state, and the names a chained clip has: `_left` when the first chain pulls at her left and she lies on her left side."""
import numpy as np
import standing as S
FLIPS = dict(roll=(-1,), yaw=(-1,), curl=(-1,), side=(-1,), sway=(-1,), fling=(-1,), mouth=(-1, 1, 1), look=(1, -1, -1))


def over(k):
    """The word for the other side: hand_l -> hand_r."""
    return k[:-1] + {'l': 'r', 'r': 'l'}[k[-1]] if k.endswith(('_l', '_r')) else k


def turned_over(f):
    """A state as its mirror image: what the left did the right does."""
    def g(u, *P):
        out = {}
        for k, v in f(u, *P).items():
            v = np.asarray(v, float) if not isinstance(v, str) else v
            if k[:4] in ('hand', 'foot') and k != 'hold': v = v * (-1, 1, 1)
            elif k in FLIPS: v = v * (FLIPS[k] if len(FLIPS[k]) > 1 else FLIPS[k][0])
            out[over(k)] = v
        return out
    return g


def moments(m):
    """leftHandStrikes <-> rightHandStrikes."""
    return {k.replace('left', 'RIGHT').replace('right', 'left').replace('RIGHT', 'right'): v for k, v in m.items()}


def lying():
    """`chained_lies` for both sides, as long as chained.py has only the one."""
    import chained
    for n, f in (('chained_lies_left', lambda x: x), ('chained_lies_right', turned_over)):
        if n not in S.STATES: a, P = S.STATES['chained_lies']; S.STATES[n] = (f(a), P); S.PRE[n] = 2
