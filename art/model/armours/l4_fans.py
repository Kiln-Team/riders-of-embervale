"""Shelves that lie on the wing like scales. One rule for both: their relief (l4.py, wings) and their colours (l4_paint.py, 'wing')."""
import numpy as np

ROWS = dict(wing_up=(.4545, 3, 5), wing_fore=(.375, 5, 8), wing_hand=(.430, 3, 5))          # where the wing's front edge lies in v, how many shelves in the front row, how many behind them


def fans(name, u, v):
    """The shelf that lies on top at each place: R from its foot 0 to its rim 1 (9: none), the angle round its foot, its number, whether it is of the front row, and the shadow that the shelves above it throw (0 .. 1).
    The front row is large, grows out of the wing's front edge and gets smaller towards the wing's end, each over the one before; the row behind is half as large and lies under it."""
    u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float)); R, A, I, F, S = np.full(u.shape, 9.), np.zeros(u.shape), np.zeros(u.shape), np.zeros(u.shape), np.zeros(u.shape); mid, n0, n1 = ROWS[name]
    for front, n, foot, reach, q in ((0, n1, mid + .27, .34, .95), (1, n0, mid, .46, .85)):
        s = q ** np.arange(n); e = np.r_[0, np.cumsum(s)] / s.sum()
        for i in range(n):
            du = (u - (e[i] + e[i + 1]) / 2) / ((e[i + 1] - e[i]) * .82); dv = (v - foot) / (reach * s[i] ** .5); a = np.arctan2(du, dv); r = np.hypot(du, dv) / (1 + .05 * np.sin(3 * a + 2.1 * i) + .03 * np.sin(7 * a + i + front)); on = r < 1
            S = np.where(on, 0, np.maximum(S, np.exp(-(np.clip(r - 1, 0, 9) / (.17 if front else .13)) ** 2))); R, A, I, F = np.where(on, r, R), np.where(on, a, A), np.where(on, i, I), np.where(on, front, F)
    return R, A, I, F, S


def relief(name, u, v):
    """How far the shelves stand up, in metres: low at the foot, high at the rim."""
    R, _, _, F, _ = fans(name, u, v); return np.where(R > 1, 0, np.where(F > 0, .007 + .015 * np.minimum(R, 1) ** 2.5, .002 + .008 * np.minimum(R, 1) ** 2.5))
