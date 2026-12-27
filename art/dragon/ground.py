# SPDX-License-Identifier: MIT
"""She stands on something. What flight.py does for the air, this does for the ground: the body rests on springy legs, a neck reaches a point in the world and stays there however the body moves, a chain (neck, tail) has weight, is dragged by its root and can't fall through the floor, folded wings stand on their wrists.
World: metres, x to her left, y up, z where her nose points. A place on her body is counted from PIVOT, the point she turns about. Inside the rig 1.16 metres are one."""
import numpy as np
from flight import HZ, spring, sm
from rig import A, nose_up, to_left, lean_left, turn, unit, reach
from stances import S, UP, turned, fan, lay, over
from shape import NECK, TAIL
from show import PIVOT

rad, deg = np.radians, np.degrees
un = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def path(t, K, soft=.035):
    """A command through (second, value ...): it flows through its keys and comes to rest only where it turns round. soft: seconds over which its corners are rounded."""
    K = sorted(K, key=lambda k: k[0]); x = A([k[0] for k in K], float); y = A([k[1:] for k in K], float); d = np.diff(y, axis=0) / np.diff(x)[:, None]; m = np.zeros_like(y); h = np.diff(x)[:, None]
    if len(K) > 2: w1, w2 = 2 * h[1:] + h[:-1], h[1:] + 2 * h[:-1]; same = d[1:] * d[:-1] > 0; m[1:-1] = np.where(same, (w1 + w2) / (w1 / np.where(same, d[:-1], 1) + w2 / np.where(same, d[1:], 1)), 0)      # no value beyond its two keys
    u = np.clip(t, x[0], x[-1]); i = np.clip(np.searchsorted(x, u, 'right') - 1, 0, len(x) - 2); l = (x[i + 1] - x[i])[:, None]; f = (u - x[i])[:, None] / l; v = y[i] * (1 + 2 * f) * (1 - f) ** 2 + m[i] * l * f * (1 - f) ** 2 + y[i + 1] * f * f * (3 - 2 * f) + m[i + 1] * l * f * f * (f - 1)
    if soft: n = int(3 * soft * HZ); g = np.exp(-.5 * (np.arange(-n, n + 1) / (soft * HZ)) ** 2); g /= g.sum(); v = np.stack([np.convolve(np.pad(c, n, 'edge'), g, 'valid') for c in v.T], 1)
    return v[:, 0] if v.shape[1] == 1 else v


def table(t, K, names):
    """Ways of holding a neck or a tail over time, by name: (second, name), flowing from one into the next."""
    return path(t, [(k[0], *(names[k[1]] if isinstance(k[1], str) else k[1])) for k in K], .05)


def chain(want, L, base, acc, w, z, heavy, floor=None, thick=None, start=None, pitch=None, yaw=None):
    """A neck or a tail as bones one behind the other, each with its own angle to the ground (degrees, up positive; `want`: (time, bones), what her muscles want). They are heavy: when the root is thrown about (acc: its push, m/s2, up and ahead) they lag behind, heavy says how much; the floor stops them.
    base: where the root is (time, 3); yaw: how far each bone looks to the left; ahead is -1 for a tail. floor(x, z) -> height; thick: half of the chain's thickness at each bone's end."""
    n, k = want.shape; ahead = -1. if floor is not None and thick is not None and pitch == 'tail' else 1.; T = rad(want); a = T[0].copy() if start is None else rad(start); v = (T[1] - T[0]) * HZ; out = np.empty((n, k)); sub = 4; d = 1 / (HZ * sub); w = np.broadcast_to(A(w, float), (k,)); heavy = np.broadcast_to(A(heavy, float), (k,)); Y = np.zeros((n, k)) if yaw is None else rad(yaw); vb = np.gradient(base, 1 / HZ, axis=0); hits = []
    for i in range(n):
        T1 = T[i]; vT = (T[min(i + 1, n - 1)] - T[max(i - 1, 0)]) * HZ / 2
        for _ in range(sub):
            c, s = np.cos(a), np.sin(a); f = w * w * (T1 - a) + 2 * z * w * (vT - v) - heavy * (acc[i, 0] * c - acc[i, 1] * s * ahead)
            if floor is not None:
                y = base[i, 1] + np.cumsum(L * s); g = np.cumsum(L * c); X, Z = base[i, 0] + np.cumsum(L * c * np.sin(Y[i])) * ahead, base[i, 2] + np.cumsum(L * c * np.cos(Y[i])) * ahead; dip = floor(X, Z) + thick - y; vy = vb[i, 1] + np.cumsum(L * c * v); F = np.where(dip > 0, np.minimum(dip, .5) * 2600 - 34 * vy, 0); F = np.maximum(F, 0); f = f + np.cumsum(F[::-1])[::-1] * c * L / (6. + 1.2 * np.arange(k, 0, -1))
                if (dip > .02).any() and not (len(hits) and i - hits[-1][0] < HZ / 4): hits.append((i, float(-vy[dip > .02].min())))
            v = v + d * f; a = a + d * v
        out[i] = a
    return deg(out), hits


def fk(base, a, y, L):
    """Where a neck's joints are: (time, bones + 1, 3); a, y: up and to the left, radians."""
    d = np.stack([np.sin(y) * np.cos(a), np.sin(a), np.cos(y) * np.cos(a)], -1) * L[:, None]; return np.concatenate([base[:, None], base[:, None] + np.cumsum(d, 1)], 1)


def stretch(base, a, y, L, goal, g, rounds=8, loose=None):
    """The neck reaches `goal` with its end: the whole neck gives a little, no joint alone. g: how much of that counts (0: only what a and y say). loose: how much each joint may give (1 all, 0 it keeps its angle)."""
    a, y = rad(a), rad(y); a0, y0 = a.copy(), y.copy(); k = len(L); i = np.arange(k); K1 = np.exp(-.5 * ((i[:, None] - i) / 2.6) ** 2); K2 = K1 * np.minimum.outer(i + 1, i + 1) / k; K = np.zeros((2 * k, 2 * k)); K[:k, :k], K[k:, k:] = K1, K2; go = g > 1e-4
    for _ in range(rounds):
        e = goal - fk(base, a, y, L)[:, -1]; l = np.linalg.norm(e, axis=1, keepdims=True); e = e * np.minimum(1, .8 / np.maximum(l, 1e-9)); J = np.concatenate([np.stack([-np.sin(y) * np.sin(a), np.cos(a), -np.cos(y) * np.sin(a)], 1) * L, np.stack([np.cos(y) * np.cos(a), 0 * a, -np.sin(y) * np.cos(a)], 1) * L], 2); KJ = np.einsum('ab,tcb->tac', K, J) if loose is None else (lambda w: w[:, :, None] * np.einsum('ab,tcb->tac', K, J * w[:, None]))(np.concatenate([loose, loose], 1)); Q = np.einsum('tca,tab->tcb', J, KJ) + 2e-2 * np.eye(3); D = np.einsum('tac,tc->ta', KJ, np.linalg.solve(Q, e[..., None])[..., 0]); a, y = a + D[:, :k], y + D[:, k:]
    g = g[:, None]; a, y = np.where(go[:, None], a0 + g * (a - a0), a0), np.where(go[:, None], y0 + g * (y - y0), y0); return deg(a), deg(y), np.linalg.norm(goal - fk(base, a, y, L)[:, -1], axis=1)


def blend(P, Q, w):
    """From one turn to another, the short way round."""
    if w <= 0: return P
    if w >= 1: return Q
    D = P.T @ Q; c = np.clip((np.trace(D) - 1) / 2, -1, 1); an = np.arccos(c)
    if an < 1e-6: return Q
    x = A((D[2, 1] - D[1, 2], D[0, 2] - D[2, 0], D[1, 0] - D[0, 1])); return P @ turn(x, deg(an) * w) if np.linalg.norm(x) > 1e-6 else Q


def planted(r, q, shoulder, wrist, side, elbow, tops, hand, fans=None, folded=None):
    """A wing that stands on its wrist: turns of arm and forearm (in the body's frame), and of hand and fingers against the forearm."""
    X = A((1 if side == 'L' else -1, 1, 1.)); Z = np.diag(X); d = A(wrist, float) - shoulder; l = np.linalg.norm(d); m = sum(q['arm']); wrist = shoulder + d / l * (l if l < .84 * m else .84 * m + .13 * m * np.tanh((l - .84 * m) / (.13 * m)))      # never quite straight: before that it lets go of the ground
    u, v, _ = reach(shoulder, wrist, *q['arm'], A(elbow, float) * X); D = turned(r.dir('wing_forearm_L'), v * X, tops[1]); t = lay(r, hand, *folded) if folded else fan(r, D, hand, *fans)
    return Z @ turned(r.dir('wing_arm_L'), u * X, over(u * X, v * X, tops[1]) if tops[0] is None else tops[0]) @ Z, Z @ D @ Z, t if side == 'L' else {k[:-1] + 'R': S @ m @ S for k, m in t.items()}


def claw(r, M, side, want, g=1.):
    """The thumb of a hand that stands: turned at its root until its claw lies ahead of the hand, flat on the ground. want: which way (in M's frame), g: how much of that."""
    if g < .01: return
    a, b = r.i('wing_thumb_1_' + side), r.i('wing_thumb_2_' + side); o = M[a, :3, :3] @ r.head[a] + M[a, :3, 3]; now = unit(M[b, :3, :3] @ r.tip[b] + M[b, :3, 3] - o); w = unit(want); x = np.cross(now, w); E = turn(x, g * np.degrees(np.arctan2(np.linalg.norm(x), now @ w))) if np.linalg.norm(x) > 1e-6 else np.eye(3); T = np.eye(4); T[:3, :3] = E; T[:3, 3] = o - E @ o
    for j in (a, b): M[j] = T @ M[j]


SHRUG = 22.                                                                               # degrees: how far a shoulder goes up with an arm that stands far out


def turns(w):
    """Turns out of (time, 3): axis times angle, radians."""
    a = np.linalg.norm(w, axis=1); x = w / np.maximum(a, 1e-12)[:, None]; K = np.zeros((len(w), 3, 3)); K[:, 0, 1], K[:, 0, 2], K[:, 1, 0], K[:, 1, 2], K[:, 2, 0], K[:, 2, 1] = -x[:, 2], x[:, 1], x[:, 2], -x[:, 0], -x[:, 1], x[:, 0]
    return np.eye(3) + np.sin(a)[:, None, None] * K + (1 - np.cos(a))[:, None, None] * K @ K


def off_floor(r, M, height, up, side, on=1., over=.10, soft=1.7):
    """No finger goes into the ground, over a whole performance M (pictures, joints, 4, 4): each bone that would is turned up at its joint, away from the body where it stands steep, and carries what hangs on it. height(points) of (pictures, 3) and up (pictures, 3) in the space of M. The turn is spread over a few pictures: a finger gives before it touches and nothing stops dead."""
    x = 'L' if side > 0 else 'R'; n = int(4 * soft) + 1; g = np.exp(-.5 * (np.arange(-n, n + 1) / soft) ** 2); g /= g.sum(); at = lambda i, P: np.einsum('tab,b->ta', M[:, i, :3, :3], P) + M[:, i, :3, 3]; dot = lambda a, b: (a * b).sum(1, keepdims=True)
    for k in (1, 2, 3, 4):
        for j in (1, 2, 3, 4):
            i = r.i(f'wing_finger{k}_{j}_{x}'); a, b = at(i, r.head[i]), at(i, r.tip[i]); f = at(r.i(f'wing_finger{k}_4_{x}'), r.tip[r.i(f'wing_finger{k}_4_{x}')]) - a; lack = (over - height(b))[:, None]; lack = .25 * np.logaddexp(0, lack / .25); d = b - a; l = np.linalg.norm(d, axis=1, keepdims=True); d = d / l; s0 = dot(d, up); s1 = np.minimum(s0 + lack / l, .97); more = np.maximum(s1 - s0, 0)
            f = f - dot(f, up) * up; out = A((side, 0, 0.)) - up * up[:, :1] * side; f = un(f + .4 * out); h = un(d - s0 * up + np.minimum(more, 1) * .5 * f); new = h * np.sqrt(np.clip(1 - s1 * s1, 0, 1)) + s1 * up; c = np.cross(d, new); sn = np.linalg.norm(c, axis=1); w = c / np.maximum(sn, 1e-9)[:, None] * np.arctan2(sn, dot(d, new)[:, 0])[:, None] * (more[:, 0] > 1e-5)[:, None]
            w = w * on if np.isscalar(on) else w * on[:, None]; w = np.stack([np.convolve(np.pad(v, n, 'edge'), g, 'valid') for v in w.T], 1); Q = turns(w); mv = np.tile(np.eye(4), (len(M), 1, 1)); mv[:, :3, :3] = Q; mv[:, :3, 3] = a - np.einsum('tab,tb->ta', Q, a)
            for m in range(j, 5): q = r.i(f'wing_finger{k}_{m}_{x}'); M[:, q] = mv @ M[:, q]
    return M
