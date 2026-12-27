# SPDX-License-Identifier: MIT
"""Eyelids: how far they are shut, in a clip. An animal has them when its skeleton has the chains lid_l, lid_half_l, lid_low_l, lid_low_half_l and the same with _r (the half ones: the skin between lid
and brow goes half the way).

An animal's own clips.py may say when it blinks: LIDS, a Lids, and BLINKS, {clip: ((second, how far, side or None), ...)}; kit/clips.py puts them on top of the finished clip, so nothing else in it changes."""
import math

import numpy as np

from .body import pose_trunk
from .gait import FPS
from .space import bump, euler


class Lids:
    def __init__(self, line, up, low, pace=(.07, .05, .16), sinks=0.0):
        """line: of the left eye from corner to corner, in the standing animal's space; up, low: degrees about it from open to shut. pace: seconds a blink takes to shut, stays shut and takes to open;
        sinks: metres the ball goes in while it is shut, so that nothing of it shines between the lids."""
        self.pace, self.sinks = pace, sinks
        x, y, z = np.array(line, float) / np.linalg.norm(line)
        self.K, self.much = np.array([(0, -z, y), (z, 0, -x), (-y, x, 0)]), {"lid": up, "lid_low": low}

    def turn(self, degrees, side):
        a, M = math.radians(degrees), np.diag((side, 1.0, 1.0))
        R = M @ (np.eye(3) + math.sin(a) * self.K + (1 - math.cos(a)) * self.K @ self.K) @ M
        return -math.degrees(math.asin(max(-1.0, min(1.0, -R[1, 2])))), math.degrees(math.atan2(R[0, 2], R[2, 2])), math.degrees(math.atan2(R[1, 0], R[1, 1]))          # as euler() wants them

    def shut(self, b, left, right=None):
        """Into the settings of an instant: 0 open, 1 shut, a little below 0 wide open."""
        for s, k, x in (("l", 1, left), ("r", -1, left if right is None else right)):
            for lid, d in self.much.items():
                for half, share in (("", 1.0), ("_half", .5)):
                    f = f"{lid}{half}_{s}"
                    for end, v in zip(("", "_yaw", "_roll"), self.turn(d * share * x, k)):
                        setattr(b, f + end, getattr(b, f + end) + v)

    def moves(self, rig, x):
        """{joint: how it moves on its own} with the eyes shut by x = (left, right)."""
        b = rig.Trunk()
        still = pose_trunk(rig, b)[0]
        self.shut(b, *x)
        out = {j: np.linalg.inv(still[j]) @ M for j, M in pose_trunk(rig, b)[0].items() if np.abs(M - still[j]).max() > 1e-9}
        for s, k, y in (("L", 1, x[0]), ("R", -1, x[1])):
            if self.sinks and y > 0:
                out[f"eye_{s}"] = np.eye(4)
                out[f"eye_{s}"][:3, 3] = -k * self.sinks * y, -.5 * self.sinks * y, 0
        return out


def blinking(rig, make, lids, times):
    """The clip with its blinks. times: (second at which the lids meet, how far 0 to 1[, "l" or "r": this eye a moment before the other])."""
    clip, (shuts, stays, opens), have = make(), lids.pace, {}
    for i, f in enumerate(clip.frames):
        x = [max(q[1] * bump(i / FPS, t - shuts, t, t + stays, t + stays + opens) for q in times for t in [q[0] + (.03 if len(q) > 2 and q[2] != s else 0)]) for s in "lr"]
        x = tuple(round(v, 3) for v in x)
        if any(x):
            if x not in have:
                have[x] = lids.moves(rig, x)
            for j, M in have[x].items():
                f[j] = f[j] @ M
    return clip


def check():
    q = Lids([-.44, -.16, .885], -10, 38)
    for d in (-50, 5, 38):
        for k in (1, -1):
            a, M = math.radians(d), np.diag((k, 1.0, 1.0))
            assert np.allclose(euler(*q.turn(d, k)), M @ (np.eye(3) + math.sin(a) * q.K + (1 - math.cos(a)) * q.K @ q.K) @ M)


if __name__ == "__main__":
    check()
