# SPDX-License-Identifier: MIT
"""Strokes of clay hung on joints, stiff parts (horns, claws, teeth) made by turning a ring along a line, and the files forge/ reads."""
import numpy as np
from rig import A, unit, curve


def frames(P, up):
    """Side, up and forward along a line. Where the line runs along `up`, the last good direction is carried on."""
    P = A(P, float); T = np.gradient(P, axis=0) if len(P) > 1 else np.array([[0, 0, 1.]]); T = T / np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9); up = np.broadcast_to(A(up, float), P.shape); U = np.zeros_like(P); w = up - T * np.einsum("ij,ij->i", up, T)[:, None]; l = np.linalg.norm(w, axis=1); k0 = int(l.argmax())
    if l[k0] < .15: a = np.eye(3)[np.abs(T[k0]).argmin()]; U[k0] = unit(a - T[k0] * (a @ T[k0]))
    else: U[k0] = w[k0] / l[k0]
    for rng, d in ((range(k0 + 1, len(P)), -1), (range(k0 - 1, -1, -1), 1)):
        for i in rng:
            u = U[i + d] - T[i] * (U[i + d] @ T[i]); u = u / max(np.linalg.norm(u), 1e-9); g = min(1, max(0, (l[i] - .15) / .35)); v = w[i] / max(l[i], 1e-9); v = v if v @ u > 0 else -v; u = u * (1 - g) + v * g; U[i] = u / max(np.linalg.norm(u), 1e-9)
    return np.cross(U, T), U, T


def along(t, table):
    """table: rows (t, a, b, ...); the columns at t, smoothly."""
    T = A(table, float); s = A(t, float); x, Y = T[:, 0], T[:, 1:]; m = np.zeros_like(Y)
    if len(x) > 1:
        d = np.diff(Y, axis=0) / np.diff(x)[:, None]; m[0], m[-1] = d[0], d[-1]
        if len(x) > 2: a, b = d[:-1], d[1:]; m[1:-1] = np.where(a * b > 0, 2 * a * b / np.where(a + b == 0, 1, a + b), 0)
    i = np.clip(np.searchsorted(x, s) - 1, 0, len(x) - 2); h = x[i + 1] - x[i]; u = np.clip((s - x[i]) / h, 0, 1)[..., None]; h = h[..., None]
    return (2*u**3-3*u**2+1)*Y[i] + (u**3-2*u**2+u)*h*m[i] + (-2*u**3+3*u**2)*Y[i+1] + (u**3-u**2)*h*m[i+1]


class Clay:
    fine = None                                                                           # (rings, sides) as parts of the full number, for the coarser levels

    def __init__(s, rig, size=1.): s.rig, s.size, s.s, s.parts, s.sheets = rig, size, [], [], []      # size: the whole animal, taken in when files are written

    def hang(s, P, on):
        """Weights of places on a joint, or on a row of joints (each place between the two whose bones are nearest)."""
        n = len(s.rig.names); P = A(P, float); W = np.zeros((len(P), n))
        if isinstance(on, str): W[:, s.rig.i(on)] = 1; return W
        J = [s.rig.i(k) for k in on]; H = np.array([s.rig.head[j] for j in J] + [s.rig.tip[J[-1]]]); a, b = H[:-1], H[1:]; d = b - a; q = P[:, None] - a[None]; t = np.clip(np.einsum('pjk,jk->pj', q, d) / np.maximum(np.einsum('jk,jk->j', d, d), 1e-9), 0, 1); D = np.linalg.norm(q - t[..., None] * d[None], axis=2); i = D.argmin(1); f = t[np.arange(len(P)), i]
        for k in range(len(P)):
            j, u = i[k], f[k]
            if u < .5: W[k, J[j]] += .5 + u; W[k, J[max(0, j - 1)]] += .5 - u
            else: W[k, J[j]] += 1.5 - u; W[k, J[min(len(J) - 1, j + 1)]] += u - .5
        return W

    def add(s, P, rs, ru=None, rd=None, on='root', k=.1, e=2, up=(0, 1, 0), label=0, op='U', amp=0, n=0):
        P = np.atleast_2d(A(P, float)); m = len(P); R = [np.broadcast_to(A(r, float), m) for r in (rs, rs if ru is None else ru, (rs if ru is None else ru) if rd is None else rd, e)]
        if n and m > 1: Z = curve(np.c_[P, np.stack(R, 1)], n) if m > 2 else np.linspace(np.r_[P[0], [r[0] for r in R]], np.r_[P[1], [r[1] for r in R]], n); P, R = Z[:, :3], [np.maximum(Z[:, 3 + i], 1e-4) for i in range(4)]
        S, U, _ = frames(P, up); s.s.append(dict(op=op, k=min(k, .085), amp=amp, label=label, P=P, S=S, U=U, R=np.stack(R, 1), W=s.hang(P, on))); return s

    def tube(s, P, table, **kw):
        """Along a line; table rows (t from 0 to 1, side, up, down)."""
        n = kw.pop('n', 0) or max(6, 3 * len(table)); Q = curve(P, n); R = along(np.linspace(0, 1, n), table); return s.add(Q, R[:, 0], R[:, 1], R[:, 2] if R.shape[1] > 2 else R[:, 1], **kw)

    def cut(s, *a, **kw): return s.add(*a, op='S', **kw)
    def swell(s, P, r, amp, **kw): return s.add(P, r, op='B', amp=amp, k=0, **kw)
    def crease(s, P, r, amp, **kw): return s.add(P, r, op='C', amp=-amp, k=0, **kw)
    def open(s, k): s.s.append(dict(op='(', k=k)); return s
    def close(s): s.s.append(dict(op=')', k=0)); return s

    def part(s, name, P, F, on, kind='horn', side=False, grid=None, count=0, broken=False): s.parts.append(dict(name=name, grid=grid, on=on, count=count, broken=broken, P=A(P, float), F=A(F, int), W=s.hang(P, on), kind=kind, side=side)); return s

    def horn(s, name, path, radius, on, rings=24, sides=14, ridge=0., count=0, flat=1., up=(0, 1, 0), kind='horn', side=True, curl=0, tip=.04, broken=0, twist=0):
        """A tapering horn, claw, spike or tooth. radius: number or table (t, r); ridge: height of the growth rings as a part of the radius."""
        if s.fine: rings, sides, ridge = max(3, round(rings * s.fine[0])), max(3, round(sides * s.fine[1])), ridge if ridge > .12 and s.fine[0] > .5 else 0; count = count // 2       # on the finest level the great horns keep every second ring as real shape
        if broken: rings = max(4, round(rings * broken))
        P = curve(path, 240); t = np.linspace(0, broken or 1, rings); P = np.stack([np.interp(t * 239, np.arange(240), P[:, k]) for k in range(3)], 1); r = along(t, radius)[:, 0] if np.ndim(radius) else radius * np.maximum(tip, (1 - t ** 1.35)) ; S, U, T = frames(P, up); w = np.radians(twist) * t[:, None]; S, U = S * np.cos(w) + U * np.sin(w), U * np.cos(w) - S * np.sin(w); a = np.arange(sides) / sides * 2 * np.pi
        if ridge: r = r * (1 + ridge * (1 - t) * (np.abs(np.sin(t * count * np.pi)) - .5))
        V = P[:, None] + r[:, None, None] * (np.cos(a)[None, :, None] * S[:, None] * flat + np.sin(a)[None, :, None] * U[:, None]); end = r[-1]
        if broken:                                                                        # snapped off: a slanting, splintered face, higher on one side, with long splinters at the rim
            jag = lambda k: (.24 * np.sin(5 * a + 1 + 1.9 * k) + .20 * np.sin(8 * a + 2.2 + 2.7 * k) + .15 * np.sin(13 * a + .4 + k))[:, None]; q = P[-1], r[-1], T[-1]; o = V[-1] - q[0]; slope = .62 * np.sin(a[:, None] + .7)
            V[-1] += q[2] * q[1] * (slope + 1.1 * np.abs(jag(0)) - .05); V = np.concatenate([V, [q[0] + o * f + q[2] * q[1] * (slope * f + jag(k + 1) * h - .16) for k, (f, h) in enumerate(((.80, .8), (.52, 1.1), (.24, .8)))]]); end = -.05 * r[-1]; rings += 3
        V = np.vstack([V.reshape(-1, 3), P[-1:] + T[-1:] * end]); F = []
        for i in range(rings - 1):
            for j in range(sides): q, w = i * sides + j, i * sides + (j + 1) % sides; F += [(q, w, w + sides), (q, w + sides, q + sides)]
        F += [((rings - 1) * sides + j, (rings - 1) * sides + (j + 1) % sides, rings * sides) for j in range(sides)]; return s.part(name, V, F, on, kind, side, (rings, sides), round(count * (broken or 1)), bool(broken))

    # ---- files
    def moved(s, W, M, P, vec=()):
        if M is None: return (P, *vec)
        Q = np.einsum('pj,jab->pab', W, M); return (np.einsum('pab,pb->pa', Q[:, :3, :3], P) + Q[:, :3, 3], *[np.einsum('pab,pb->pa', Q[:, :3, :3], v) for v in vec])

    def right(s, W): n = s.rig.names; idx = [n.index(k[:-2] + '_R') if k.endswith('_L') and k[:-2] + '_R' in n else i for i, k in enumerate(n)]; R = np.zeros_like(W); np.add.at(R.T, idx, W.T); return R

    def write(s, path, M=None):
        """M given: the clay in that pose, both sides written out. Without: at rest, one side, the tool mirrors it."""
        X = A((-1, 1, 1.)); out = []; z = s.size
        def row(q, P, S, U, one): out.append(f"{q['op']}{'1' if one else ''} {q["k"]*z:.5g} {q["amp"]*z:.5g} {q["label"]} {len(P)}"); out.extend(' '.join('%.5g' % v for v in np.r_[P[i] * z, S[i], U[i], q["R"][i] * (z, z, z, 1)]) for i in range(len(P)))
        for q in s.s:
            if 'P' not in q: out.append(f"{q["op"]} {q["k"]*z:.5g} 0 0 0"); continue
            P, S, U = s.moved(q['W'], M, q['P'], (q['S'], q['U'])); row(q, P, S, U, M is not None)
            if M is not None and np.abs(q['P'][:, 0]).max() > 1e-6: P, S, U = s.moved(s.right(q['W']), M, q['P'] * X, (q['S'] * X, q['U'] * X)); row(q, P, S, U, True)
        open(path, 'w').write('\n'.join(out) + '\n')

    def stiff(s, M=None):
        """All parts, both sides: kind -> (P, F)."""
        g = {}; X = A((-1, 1, 1.))
        for q in s.parts:
            for r in {True: (0, 1), "R": (1,)}.get(q["side"], (0,)): P = s.moved(s.right(q["W"]) if r else q["W"], M, q["P"] * X if r else q["P"])[0] * s.size; g.setdefault(q['kind'], []).append((P, q['F'][:, ::-1] if r else q['F']))
        out = {}
        for k, L in g.items(): o = np.cumsum([0] + [len(p) for p, _ in L]); out[k] = (np.vstack([p for p, _ in L]), np.vstack([f + a for (_, f), a in zip(L, o)]))
        return out
