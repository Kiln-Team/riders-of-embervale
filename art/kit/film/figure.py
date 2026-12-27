# SPDX-License-Identifier: MIT
"""A rider to look at: a plain figure of our own, made of rounded limbs, sitting as the horse's rider sits (mounts/horse.json, "seat"). For films in clay that are drawn on other machines: nothing in it
comes from the game. Its place is the horse's: the back under the saddle at y 2.00, z .27, x to the left, metres."""
import numpy as np

HEAD = 2.68                                                        # above this it is the head, which the rider's own eyes don't see


def limb(a, b, ra, rb, wide=1.0, n=18, caps=5):
    """A limb from a to b, as thick as ra and rb, `wide` times as wide sideways (x) -> (points, triangles)."""
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    long = np.linalg.norm(d)
    z = d / long
    x = np.cross(z, [0, 0, 1.0] if abs(z[2]) < .9 else [1.0, 0, 0])
    x /= np.linalg.norm(x)
    y = np.cross(z, x)
    rows = [(-np.cos(t) * ra, np.sin(t) * ra) for t in np.linspace(0, np.pi / 2, caps + 1)[1:]] + [(long * u, ra + (rb - ra) * u) for u in (.25, .5, .75)] + [(long + np.sin(t) * rb, np.cos(t) * rb) for t in np.linspace(0, np.pi / 2, caps + 1)[:-1]]
    t = np.linspace(0, 2 * np.pi, n, endpoint=False)
    ring = np.cos(t)[:, None] * x + np.sin(t)[:, None] * y
    P = np.vstack([a + z * h + ring * r for h, r in rows] + [a - z * ra, b + z * rb])
    F = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n) for i in range(len(rows) - 1) for j in range(n)] + [(i * n + j, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(len(rows) - 1) for j in range(n)]
    k, m = len(rows) * n, (len(rows) - 1) * n
    F += [(k, (j + 1) % n, j) for j in range(n)] + [(k + 1, m + j, m + (j + 1) % n) for j in range(n)]
    mid = (a + b) / 2
    P[:, 0] = mid[0] + (P[:, 0] - mid[0]) * wide
    return P, np.array(F)


def rider():
    """(points, triangles), as saddle and rider lie in the scenes."""
    parts = [limb((0, 2.17, .20), (0, 2.36, .19), .125, .115, 1.35), limb((0, 2.36, .19), (0, 2.56, .215), .115, .125, 1.45), limb((-.13, 2.60, .21), (.13, 2.60, .21), .075, .075),
             limb((0, 2.62, .215), (0, 2.78, .25), .058, .052), limb((0, 2.85, .265), (0, 2.925, .275), .092, .100)]
    for s in (-1, 1):
        parts += [limb((s * .10, 2.15, .23), (s * .41, 2.02, .53), .098, .068), limb((s * .41, 2.02, .53), (s * .54, 1.56, .36), .064, .046), limb((s * .54, 1.515, .32), (s * .57, 1.49, .55), .046, .036),
                  limb((s * .205, 2.59, .205), (s * .31, 2.33, .22), .056, .043), limb((s * .31, 2.33, .22), (s * .11, 2.41, .45), .042, .032), limb((s * .11, 2.41, .45), (s * .085, 2.425, .52), .040, .034)]
    P, F, n = [], [], 0
    for p, f in parts:
        P.append(p)
        F.append(f + n)
        n += len(p)
    return np.vstack(P).astype("f4"), np.vstack(F).astype("i4")


# ------------------------------------------------------------------------------------------------- the same rider on a seat of another shape
THIGH, SHIN, ARM, FOREARM = .455, .475, .275, .275


def hip(seat):
    """Where the rider bends, x to the left."""
    x, y, z = seat["dip"]
    return -x, y + .018, z - .07


def joint(a, b, first, second, way):
    """The knee or elbow between a and b, on the side of `way`; if the other end is too far, the limb is stretched."""
    d = b - a
    long = min(np.linalg.norm(d), (first + second) * .995)
    e = d / np.linalg.norm(d)
    x = (first ** 2 - second ** 2 + long ** 2) / (2 * long)
    n = np.asarray(way, float) - e * np.dot(way, e)
    return a + e * x + n / np.linalg.norm(n) * np.sqrt(max(first ** 2 - x * x, 0))


def sitting(seat):
    """(points, triangles) of the rider in the animal's own space at rest: the dip, the feet and the hands are the seat's."""
    d = np.array(hip(seat)) + [0, .072, 0]
    up = lambda x, y, z: d + [x, y, z]                                                             # the back is that of rider(): there the hips are at y 2.152, z .20
    parts = [limb(up(0, .018, 0), up(0, .208, -.01), .125, .115, 1.35), limb(up(0, .208, -.01), up(0, .408, .015), .115, .125, 1.45), limb(up(-.13, .448, .01), up(.13, .448, .01), .075, .075),
             limb(up(0, .468, .015), up(0, .628, .05), .058, .052), limb(up(0, .698, .065), up(0, .773, .075), .092, .100)]
    for s in (-1, 1):
        side = np.array([s, 1, 1.0])
        foot, hand = np.array(seat["foot"]) * side, np.array(seat["hand"]) * side
        root, ankle = up(s * .10, -.002, .03), foot + [-s * .02, .075, -.12]
        knee = joint(root, ankle, THIGH, SHIN, [s * .55, .75, .8])
        shoulder = up(s * .205, .438, .005)
        elbow = joint(shoulder, hand, ARM, FOREARM, [s * .5, -.6, -.7])
        parts += [limb(root, knee, .098, .068), limb(knee, ankle, .064, .046), limb(ankle - [0, .045, .04], foot + [0, .03, .12], .046, .036), limb(shoulder, elbow, .056, .043), limb(elbow, hand, .042, .034)]
    return joined(parts)


def pad(seat):
    """A plain saddle to look at: a pad under the dip, a strap to each side, and a rest for each foot."""
    x, y, z = seat["dip"]
    t = seat.get("thick", .1)
    parts = [limb((-.06, y - t / 2, z - .26), (-.06, y - t / 2, z + .24), t * .62, t * .55, 2.4)]
    for s in (-1, 1):
        f = np.array(seat["foot"]) * [s, 1, 1]
        parts += [limb((s * .24, y - t * .6, f[2] - .06), (f[0] - s * .10, f[1] + .02, f[2] - .04), .022, .022), limb(f + [-s * .10, -.02, -.02], f + [s * .07, -.02, -.02], .024, .024)]
    return joined(parts)


def joined(parts):
    P, F, n = [], [], 0
    for p, f in parts:
        P.append(p)
        F.append(f + n)
        n += len(p)
    return np.vstack(P).astype("f4"), np.vstack(F).astype("i4")
