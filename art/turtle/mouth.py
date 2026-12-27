"""mouth.py FILE.npz: the skin between the jaws at the corners of the turtle's mouth, so that nobody looks through the open mouth to the sea behind it."""
import sys

import numpy as np

SIDE, BACK, FRONT, DIP = .150, 1.84, 2.20, .085          # how far from the middle; where it begins and ends; how much its free edge curves back
ROOF, FLOOR = 1.085, .945          # inside the upper and the lower jaw
Z, Y = 16, 13


def main():
    q = dict(np.load(sys.argv[1]))
    names = [str(n) for n in q["names"]]
    h, j = names.index("head"), names.index("jaw")
    out, start = {k: [] for k in ("P", "J", "W", "N", "bend", "wide", "F")}, len(q["clay.P"])
    for s in (1, -1):
        u, v = np.meshgrid(np.linspace(0, 1, Z), np.linspace(0, 1, Y))          # back to front, below to above
        u, v = u.ravel(), v.ravel()
        end = FRONT - DIP * np.sin(np.pi * v)
        z = BACK + (end - BACK) * u
        P = np.stack([s * (SIDE - .030 * np.sin(np.pi * v) * (.4 + .6 * u) - .10 * (z - BACK)), FLOOR + (ROOF - FLOOR) * v - .16 * (z - BACK), z], 1)
        J, W = np.zeros((len(P), 4), int), np.zeros((len(P), 4))
        J[:, 0], J[:, 1], W[:, 0], W[:, 1] = h, j, v, 1 - v
        i = np.arange(Z * Y).reshape(Y, Z)
        a, b, c, d = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
        F = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])
        n = np.cross(P[F[0, 1]] - P[F[0, 0]], P[F[0, 2]] - P[F[0, 0]])
        F = F if n[0] * s > 0 else F[:, ::-1]
        for k, x in dict(P=P, J=J, W=W, N=np.tile((s, 0., 0.), (len(P), 1)), bend=np.full(len(P), -20.), wide=np.full(len(P), float(np.median(q["clay.wide"]))), F=F + start).items():
            out[k].append(x)
        start += len(P)
    for k, x in out.items():
        o = q["clay." + k]
        x = np.concatenate(x)
        if k in ("J", "W") and o.shape[1] != 4:
            x = x[:, :o.shape[1]] if o.shape[1] < 4 else np.pad(x, ((0, 0), (0, o.shape[1] - 4)))
        q["clay." + k] = np.concatenate([o, x.astype(o.dtype)])
    np.savez_compressed(sys.argv[1], **q)
    print("skin at the corners of the mouth:", sum(len(x) for x in out["P"]), "points")


main()
