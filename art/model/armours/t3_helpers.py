"""Shapes this armour needs and forge.py doesn't have."""
import math

import numpy as np

import forge as f
import tack
from forge import R, lerp, ss
from armours.t3_forms import closed, inside

X, Y, Z = np.eye(3)


class Rump:
    """The croup as a smooth surface with two measures: y, and s metres over the back, + to the left."""

    def __init__(self, T, y0=.14, y1=.92, lift=.0):
        y = np.linspace(y0, y1, 45); el = np.radians(np.linspace(-14, 194, 105)); O = np.zeros((45, 105, 3)); O[..., 1] = y[:, None]; O[..., 2] = 1.70; O[..., 0] = .0015
        D = np.zeros_like(O); D[..., 0] = np.cos(el); D[..., 2] = np.sin(el); P = f.raysurf(T, O, D, lift, 10, hold=.004); P = (P + P[:, ::-1] * [-1, 1, 1]) / 2; self.S = f.Surf(P, out=lambda q: q - np.array([0, 0, 1.70]) * [0, 0, 1] - q * [0, 1, 0])
        a = np.linalg.norm(np.diff(P, axis=1), axis=-1).mean(0); c = np.r_[0, np.cumsum(a)]; self.c = c - c[52]; self.y0, self.y1 = y0, y1

    def at(self, y, s, d=0.):
        v = np.interp(np.asarray(s), -self.c[::-1], np.linspace(1, 0, 105)); u = (np.asarray(y) - self.y0) / (self.y1 - self.y0); return self.S.at(u, v) + self.S.normal(u, v) * np.asarray(d)[..., None]


class Chest:
    """The breast as a surface with two measures: a metres round it, + to the left, and the height z."""

    def __init__(self, T):
        n, m = 49, 41; phi = np.radians(np.linspace(0, 104, n)); z = np.linspace(1.98, 1.34, m); O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = z[None]; D = np.repeat(np.stack([np.sin(phi), -np.cos(phi), 0 * phi], -1)[:, None], m, 1)
        P = f.raysurf(T, O, D, 0, 16, hold=.008, convex=True); r = np.linalg.norm((P - O)[..., :2], axis=-1); j0 = int(np.argmin(np.abs(z - 1.56)))
        for j in range(j0, m):
            r[:, j] = np.maximum(r[:, j], r[:, j - 1] - .0012)
        self.r, self.phi, self.z = f.blur(r, 3), phi, z; q = np.stack([r[:, j0] * np.sin(phi), -r[:, j0] * np.cos(phi)], 1); self.a = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]

    def at(self, a, z, d=0.):
        a, z = np.broadcast_arrays(np.asarray(a, float), np.asarray(z, float)); p = np.interp(np.abs(a), self.a, self.phi); u = p / self.phi[-1] * (len(self.phi) - 1); v = np.clip((self.z[0] - z) / (self.z[0] - self.z[-1]), 0, 1) * (len(self.z) - 1); i, j = np.minimum(u.astype(int), len(self.phi) - 2), np.minimum(v.astype(int), len(self.z) - 2); b, c = u - i, v - j
        r = self.r[i, j] * (1 - b) * (1 - c) + self.r[i + 1, j] * b * (1 - c) + self.r[i, j + 1] * (1 - b) * c + self.r[i + 1, j + 1] * b * c + d; s = np.sign(a); return np.stack([s * r * np.sin(p), tack.CF - r * np.cos(p), z], -1)


def faces(p, P, uv, island, size, drop=None, flip=False, **o):
    """Quads over P[n, m] with some left out."""
    n, m = P.shape[:2]; p.island(island, *size, **o); F, T = [], []
    for i in range(n - 1):
        for j in range(m - 1):
            if drop is not None and drop(i, j):
                continue
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; q = q[::-1] if flip else q; k = [a for a in range(4) if np.linalg.norm(P[q[a]] - P[q[(a + 1) % 4]]) > 1e-6]
            if len(k) > 2:
                F.append([q[a][0] * m + q[a][1] for a in k]); T.append([uv[q[a]] for a in k])
    p.add(P.reshape(-1, 3), F, T, island)


def links(name, path, skin, r=.011, L=.10, W=.062, mirror=False, island='chain', turn=0):
    """A chain of cast links along a path; each link is stiff: it takes the weights at its own middle."""
    path = np.asarray(path, float); D = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    if f.LOD[0] < .15:                                      # so far away a chain is a dark line
        p = f.Part(name, 'AR_Main', skin, mirror=mirror); p.hard = False; p.tube(f.resample(path, max(4, round(D[-1] / .21))), W * .30, 3, island); return p
    pitch = L - 2.3 * r; n = max(1, int(D[-1] / pitch)); at = lambda s: np.array([np.interp(s, D, path[:, k]) for k in range(3)]); mids = []; p = f.Part(name, 'AR_Main', None, mirror=mirror); p.hard = False; per = None
    for i in range(n):
        c = at((i + .5) * pitch); t = at(min(D[-1], (i + 1) * pitch)) - at(i * pitch); t /= np.linalg.norm(t) + 1e-9; out = np.array([c[0], 0, .15]) if abs(c[0]) > .15 else np.array([0, np.sign(c[1]), 0.]); out = out - t * (out @ t); out /= np.linalg.norm(out); side = np.cross(t, out); g = math.radians(45 + 90 * (i % 2) + turn); w = side * math.cos(g) + out * math.sin(g)
        a = np.linspace(0, 2 * np.pi, R(12, 4) + 1)[:-1]; e = lambda x: np.sign(x) * np.abs(x) ** .8; Q = c + t * (e(np.sin(a)) * (L / 2 - r))[:, None] + w * (e(np.cos(a)) * (W / 2 - r))[:, None]; k = p.n; p.tube(Q, r, 6, island, closed=True, up=np.broadcast_to(np.cross(t, w), Q.shape)); per = p.n - k; mids.append(c)
    mids = np.array(mids); p.skin = lambda K, V: np.repeat(skin(K, mids[: len(V) // per]), per, 0); return p


def crest_line(T):
    """Where the crest stands: from between the brows over the poll down to the withers. Points on the skin, directions, metres along it and which part is the head's."""
    P, U = [], []
    for l in np.linspace(.155, .0, 9):
        q, v = tack.head_at(T, l, 0.); q[0] = 0; P.append(q); U.append(v)
    ax, tan, up = tack.neck_axis(T); n = len(P)
    for i in np.linspace(58, 7, 34):
        g = lambda A: np.array([np.interp(i, np.arange(len(ax)), A[:, c]) for c in range(3)]); C, u = g(ax), g(up); r = np.nanmax([T.far(C + X * dx, u, .5) for dx in (-.008, .008)]); P.append(C + u * r); U.append(u)
    P, U = np.array(P), np.array(U); G = f.resample(np.concatenate([P, U * .2], 1), 90); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(G[:, :3], axis=0), axis=1))]
    P, U = f.blur(G[:, None, :3], 14)[:, 0], f.blur(G[:, None, 3:], 40)[:, 0]; P[:, 0] = U[:, 0] = 0; return P, U / np.linalg.norm(U, axis=1, keepdims=True), L


# ---------------------------------------------------------------- sheets with an outline of any shape
def cut(p, pos, field, us, vs, island, thick=.007, seam=None, **o):
    """A sheet over the measures us x vs, cut along field = 0: the corners at the edge are pulled onto it, so holes and broken rims are clean lines. pos(u, v) -> points. -> the edge as lines of (points, normals)."""
    U, V = [q.copy() for q in np.meshgrid(us, vs, indexing='ij')]; s = field(U, V); on = s > 0; near = np.zeros_like(on); st = min(np.diff(us).mean(), np.diff(vs).mean()); q = np.pad(on, 1)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            near |= q[1 + a:q.shape[0] - 1 + a, 1 + b:q.shape[1] - 1 + b]
    mv = (near & ~on) | (on & (s < .30 * st)); lock = np.zeros_like(on) if seam is None else np.abs(V - seam) < 1e-9
    for _ in range(4):
        e = 1e-4; c = field(U, V); gu = (field(U + e, V) - c) / e; gv = np.where(lock, 0, (field(U, V + e) - c) / e); g2 = np.maximum(gu ** 2 + gv ** 2, .05); k = np.where(mv, np.clip(c / g2, -st * 1.4, st * 1.4), 0); U -= k * gu; V -= k * gv
    P = pos(U, V); keep = on[:-1, :-1] | on[1:, :-1] | on[1:, 1:] | on[:-1, 1:]; n, m = P.shape[:2]; N = f.Surf(P).normals(); u0, v0 = us[0], vs[0]
    F, T, E = [], [], {}
    c = P.reshape(-1, 3).mean(0); flip = o.pop('flip', False)
    for i in range(n - 1):
        for j in range(m - 1):
            if keep[i, j]:
                q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; q = q[::-1] if flip else q; k = [a for a in range(4) if np.linalg.norm(P[q[a]] - P[q[(a + 1) % 4]]) > 1e-5]
                if len(k) < 3:
                    continue
                g = [q[a] for a in k]; F.append([a * m + b for a, b in g]); T.append([(U[a] - u0, V[a] - v0) for a in g])
                for a, b in zip(g, g[1:] + g[:1]):
                    E[(a, b)] = 1
    p.island(island, us[-1] - us[0], vs[-1] - vs[0], **o); p.add(P.reshape(-1, 3), F, T, island); nx = {}
    for a, b in E:
        if (b, a) not in E and not (seam is not None and lock[a] and lock[b]):
            nx.setdefault(a, []).append(b)
    out, st_ = [], set(b for a in nx.values() for b in a); starts = [a for a in nx if a not in st_] + list(nx); sg = -1. if flip else 1.
    for a in starts:
        line = [a]
        while nx.get(line[-1]):
            line.append(nx[line[-1]].pop())
        if len(line) > 5:
            i = tuple(np.array(line).T); ring = line[0] == line[-1]; q = P[i]; w = N[i] * sg
            for _ in range(2):
                q[1:-1] = (q[:-2] + 2 * q[1:-1] + q[2:]) / 4
            out.append((q[:-1] if ring else q, w[:-1] if ring else w, ring))
    if thick and f.LOD[0] > .15:                            # real thickness: the edge turns inwards
        for q, w, ring in out:
            q_, w_ = (np.r_[q, q[:1]], np.r_[w, w[:1]]) if ring else (q, w); G = np.stack([q_, q_ - w_ * thick, q_ - w_ * thick * 1.2], 1); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q_, axis=0), axis=1))]; uv = np.zeros(G.shape[:2] + (2,)); uv[..., 0] = L[:, None]; uv[..., 1] = [.002, .002 + thick, .004 + thick * 1.2]; p.grid(G, 'br_rim', uv=uv, size=(1., .03), band=True)
    return out


def roll(name, edges, r, skin, island='br_roll', lift=0., mirror=True, **k):
    """The thick rolled rim of cast bronze along the lines cut() gives back."""
    p = f.Part(name, 'AR_Main', skin, mirror=mirror)
    for q, w, ring in edges:
        n = R(max(6, int(np.linalg.norm(np.diff(q, axis=0), axis=1).sum() / .027)), 5); q = f.resample(np.concatenate([q + w * lift, w], 1), n, closed=ring); p.tube(q[:, :3], r, 6, island, closed=ring, up=q[:, 3:])
    return p


def studs(name, pts, nrm, r, skin, mirror=True, h=.62, seg=9, mat='AR_Main', island='br_stud'):
    """Big round domed studs."""
    p = f.Part(name, mat, skin, mirror=mirror)
    if f.LOD[0] > .4:
        for a, n in zip(pts, nrm):
            p.lathe(a - n * .002, np.array(n, float), [(r, 0), (r * .92, r * h * .42), (r * .62, r * h * .82), (0, r * h)], seg, island)
    return p


def sided(fn):
    """Weights made for the left side, also for a part that is not mirrored."""
    import build
    def w(K, V):
        A = fn(K, V * [0, 1, 1] + np.abs(V) * [1, 0, 0]); perm = np.array([K.ix[build.swap(n)] for n in K.names]); m = V[:, 0] < 0; A = A.copy(); A[m] = A[m][:, perm]; return A
    return w
