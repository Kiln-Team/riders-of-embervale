# SPDX-License-Identifier: MIT
"""The tail when its tip has a place to be: stuck in the ground while the body pulls, or stabbing at a spot. The pose the clip gives it stays as it is as far as that goes; what is missing is
shared out over all seven joints, most of it in the plane the tail bends in, little to the side, hardly any twist."""
import numpy as np

from kit.space import mix, unit

TIP = np.array([0, 2.71, -.446])                                                      # the needle's end, in the rest pose


def spin(r):
    """A turn about the vector r, radians."""
    a = np.linalg.norm(r)
    if a < 1e-9:
        return np.eye(3)
    x, y, z = r / a
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def turned(R):
    """The vector whose turn R is."""
    c = np.clip((np.trace(R) - 1) / 2, -1, 1)
    a = np.arccos(c)
    v = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]]) / 2
    return v * (a / max(np.sin(a), 1e-9) if a > 1e-6 else 1)


def joints(rig):
    return [b[0] for c in rig.chains if c.name == "tail" for b in c.bends], next(c.bends[-1][0] for c in rig.chains if c.name == "rump")


def tip(rig, f):
    M = f[joints(rig)[0][-1]]
    return M[:3, :3] @ TIP + M[:3, 3]


def points(rig, f):
    j = joints(rig)[0][-1]
    return unit(f[j][:3, :3] @ (TIP - rig.p[j]))


def bends(rig, f):
    """How each joint stands to the one before it."""
    J, on = joints(rig)
    return [np.linalg.inv(f[a]) @ f[b] for a, b in zip([on] + J, J)]


def goes(rig, frames, pose, way):
    """The tail goes over into a pose (bends()): way(t, joint) -> how far, 0 .. 1."""
    J, on = joints(rig)
    for i, f in enumerate(frames):
        now, was = bends(rig, f), f[on]
        for n, j in enumerate(J):
            k = way(i / 60, n)
            f[j] = was = was @ (mix(now[n], pose[n], k, rig.p[j]) if k < 1 else pose[n])


def aims(rig, frames, way, side=1.6, twist=5.0, tries=25, share=lambda t: 1):
    """way(t, frame) -> None, or (where the tip is, where it points or None, {how many joints up: (where that joint is wanted, how much)}). The frames' tail follows.
    share(t): that much of the turns it takes to get there, so it comes in and lets go without a jerk. -> how far off the tip is, at worst, where it is all of them."""
    J, on = joints(rig)
    n, p = len(J), np.array([rig.p[j] for j in J])
    W = np.zeros((3 * n, 3 * n))
    for i in range(n):                                                                # how willingly each joint turns, about which axis
        d = unit((p[i + 1] if i < n - 1 else TIP) - p[i])
        x = np.array([1.0, 0, 0])
        s = np.cross(d, x)
        W[3 * i:3 * i + 3, 3 * i:3 * i + 3] = np.outer(x, x) + np.outer(s, s) / side ** 2 + np.outer(d, d) / twist ** 2
        W[3 * i:3 * i + 3, 3 * i:3 * i + 3] *= (1, 1, 1, 1, 1, .8, .6)[i]
    r, worst = np.zeros(3 * n), 0.0
    for t, f in enumerate(frames):
        want = way(t / 60, f)
        if want is None:
            r[:] = 0
            continue
        place, point, more = want
        was, L = f[on], []
        for j in J:
            L.append(np.linalg.inv(was) @ f[j])
            was = f[j]
        for _ in range(3 * tries if not r.any() else tries):
            M, A, q, w = [], [], [], f[on]
            for i in range(n):
                B = w @ L[i]
                R = np.eye(4)
                R[:3, :3] = spin(r[3 * i:3 * i + 3])
                R[:3, 3] = p[i] - R[:3, :3] @ p[i]
                w = B @ R
                M.append(w), A.append(B[:3, :3]), q.append(B[:3, :3] @ p[i] + B[:3, 3])
            rows, err, soft = [], [], []

            def wish(X, to, last, give):
                rows.append(np.hstack([np.stack([np.cross(A[i][:, k], X - q[i]) for k in range(3)], 1) if i <= last else np.zeros((3, 3)) for i in range(n)]))
                e = to - X
                err.append(e * min(1, .35 / max(np.linalg.norm(e), 1e-9)))
                soft.extend([give] * 3)
            T = M[-1][:3, :3] @ TIP + M[-1][:3, 3]
            wish(T, np.asarray(place, float), n - 1, 1e-5)
            if point is not None:
                d = unit(M[-1][:3, :3] @ (TIP - p[-1]))
                e = np.cross(d, unit(np.asarray(point, float)))
                rows.append(np.hstack([A[i] for i in range(n)])), err.append(np.clip(e, -.4, .4)), soft.extend([.02] * 3)
            for i, (to, much) in (more or {}).items():
                wish(q[i], np.asarray(to, float), i - 1, .004 / max(much, 1e-3))
            Q, e = np.vstack(rows), np.concatenate(err)
            S = np.linalg.inv(Q @ W @ Q.T + np.diag(soft))
            d = W @ Q.T @ (S @ e) + .25 * (W @ Q.T @ (S @ (Q @ r)) - r)               # to the place; and of all the ways to be there, towards the one that turns the joints least
            d *= min(1, .30 / max(np.abs(d).max(), 1e-9))
            if np.abs(d).max() < 2e-5:
                break
            r = np.concatenate([turned(spin(d[3 * i:3 * i + 3]) @ spin(r[3 * i:3 * i + 3])) for i in range(n)])
        if (k := share(t / 60)) < 1:
            w = f[on]
            for i in range(n):
                R = np.eye(4)
                R[:3, :3] = spin(k * r[3 * i:3 * i + 3])
                R[:3, 3] = p[i] - R[:3, :3] @ p[i]
                M[i] = w = w @ L[i] @ R
        else:
            worst = max(worst, float(np.linalg.norm(T - place)))
        for i, j in enumerate(J):
            f[j] = M[i]
    return worst
