# SPDX-License-Identifier: MIT
"""How far the forelegs fold in the air. The knee is a hinge that knew no end: laid back for speed it folded up to 172 degrees, and the cannon and the hoof lay up to 18 cm deep in the forearm and the breast, so that from the side and from the front the leg looked sawn off at the knee.
From about 145 degrees on the skin goes through itself, and the steel of the armours' leg plates from about 142. So from FROM on the knee gives less and less and it never gets to MOST.

Only what hangs below the knee turns, about the knee, as one piece: cannon, fetlock, pastern and hoof. Elbow, shoulder, everything else and all the timing stay as they are, and a leg that folds less than FROM stays as it is.
write_clips.py asks `mend` for every clip of the air, after everything else. Looks are blended joint by joint; between two mended legs the knee can only be a little further shut than in either of them."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
FROM, MOST = 125., 138.                                            # degrees: 0 is a straight leg, 180 the cannon flat on the forearm
AS_IT_IS = 'takeoff_run', 'touchdown_run'                          # the horse's own gallop with wings: it has to stay the same as on the ground


def soft(v):
    """The fold that is left of a fold v: the same up to FROM, without a corner there, and always less than MOST."""
    w = MOST - FROM; return np.where(v > FROM, MOST - w * np.exp(-np.maximum(v - FROM, 0) / w), v)


def about(axis, degrees, at):
    """Turns about an axis through a place, one per angle."""
    a = np.radians(degrees); K = np.cross(axis, np.eye(3)).T; M = np.zeros((len(a), 4, 4)); M[:, 3, 3] = 1; M[:, :3, :3] = np.eye(3) + np.sin(a)[:, None, None] * K + (1 - np.cos(a))[:, None, None] * (K @ K); M[:, :3, 3] = at - M[:, :3, :3] @ at; return M


def knee(leg, upper, lower):
    """How far a knee folds, frame by frame, from the moves of forearm and cannon."""
    F, C = leg.rest_frames[1], leg.rest_frames[2]; q = F.T @ np.swapaxes(upper[:, :3, :3], 1, 2) @ lower[:, :3, :3] @ C; return (np.degrees(np.arctan2(q[:, 2, 1], q[:, 1, 1])) + 30) % 360 - 30, q


def mend(J, M, rig):
    """The moves of a clip (frames, joints, 4, 4) with its forelegs' knees held open."""
    M = M.copy()
    for leg in rig.legs.values():
        if leg.fore:
            a, b = (J.index(leg.parts[i][0]) for i in (1, 2)); v, _ = knee(leg, M[:, a], M[:, b]); w = soft(v); at = np.where(w < v)[0]
            if len(at):
                T = M[at, a] @ about(leg.rest_frames[1][:, 0], (w - v)[at], leg.anchor[2]) @ np.linalg.inv(M[at, a])
                for j in (j for p in leg.parts[2:] for j in p):
                    M[at, J.index(j)] = T @ M[at, J.index(j)]
    return M
