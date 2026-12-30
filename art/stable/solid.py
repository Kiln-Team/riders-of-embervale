# SPDX-License-Identifier: MIT
"""Things as solids: how far each place in space is from the skin of a thing (under 0: inside), so that worn edges, chips, cracks and gouges are sums and the skin comes out by itself. Metres; z is up, as in Blender."""
import numpy as np
from scipy import ndimage as nd
from skimage import measure

_r = np.random.default_rng(7); CELLS = 80
VOL = nd.gaussian_filter(_r.normal(size=(CELLS,) * 3), 2., mode='wrap').astype(np.float32); VOL /= VOL.std() * 2.2          # -1 to 1, one hill is about 6 cells wide


def noise(p, f, seed=0, octaves=1):
    """f: hills in a metre, or three numbers."""
    f = np.broadcast_to(np.asarray(f, float), 3); out = 0.; k = 1.
    for o in range(octaves):
        s = np.random.default_rng(seed * 101 + o).uniform(0, CELLS, 3); q = [p[..., i] * float(f[i]) * 6 * 2 ** o + s[i] for i in range(3)]; out = out + k * nd.map_coordinates(VOL, q, order=1, mode='grid-wrap'); k *= .5
    return out


def smax(a, b, k): h = np.clip(.5 + .5 * (a - b) / k, 0, 1); return b + (a - b) * h + k * h * (1 - h)
def smin(a, b, k): return -smax(-a, -b, k)
def cut(a, b, k=.006): return smax(a, -b, k)          # a without b


def box(p, half, r=.01):
    q = np.abs(p) - (np.asarray(half) - np.asarray(r)[..., None]); return np.sqrt((np.maximum(q, 0) ** 2).sum(-1)) + np.minimum(q.max(-1), 0) - r


def round_(p, radius, half, axis=0, r=.01):
    """A round thing along an axis."""
    o = [i for i in range(3) if i != axis]; a = np.hypot(p[..., o[0]], p[..., o[1]]) - radius + r; b = np.abs(p[..., axis]) - half + r; return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r


def ball(p, at, r): return np.sqrt(((p - np.asarray(at)) ** 2).sum(-1)) - r


def skin(f, lo, hi, step):
    """The skin of f as corners and triangles, and how bent it is there (over 0: an edge that sticks out, under 0: a groove)."""
    lo, hi = np.asarray(lo, float) - 3 * step, np.asarray(hi, float) + 3 * step; n = np.ceil((hi - lo) / step).astype(int) + 1
    p = np.stack(np.meshgrid(*[lo[i] + np.arange(n[i], dtype=np.float32) * step for i in range(3)], indexing='ij'), -1).astype(np.float32); d = np.asarray(f(p), np.float32); del p
    v, t, _, _ = measure.marching_cubes(d, 0.); bent = []
    for wide in (.010, .030):          # a narrow look and a broad one
        s = max(1.2, wide / step); q = nd.gaussian_filter(np.clip(d, -4 * wide, 4 * wide), s); bent.append(np.clip(nd.map_coordinates(q, v.T, order=1) / (.35 * wide), -1, 1))
    t = t[:, ::-1] if _inside_out(v, t) else t
    lab = _pieces(len(v), t); big = np.bincount(lab); keep = big[lab] > max(60, .02 * big.max()); new = np.cumsum(keep) - 1; t = new[t[keep[t[:, 0]]]]          # no loose crumbs
    return (v * step + lo)[keep].astype(np.float32), t.astype(np.int32), np.stack(bent, 1)[keep].astype(np.float32)


def _inside_out(v, t): return np.einsum('ij,ij->', v[t[:, 0]], np.cross(v[t[:, 1]], v[t[:, 2]])) < 0


def _pieces(n, t):
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    a, b = np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]]; return connected_components(coo_matrix((np.ones(len(a), bool), (a, b)), (n, n)), directed=False)[1]


def timber(half, seed, axis=2, worn=1., cracks=3, bow=.006, adze=.0035):
    """A hewn beam: never quite straight or square, its edges knocked off, cracks that run in from its ends. half: half its size on the three axes; axis: the way it was grown."""
    half = np.asarray(half, float); o = [i for i in range(3) if i != axis]; rnd = np.random.default_rng(seed); long = half[axis]; thin = min(half[o[0]], half[o[1]]); fine = np.ones(3) * 26.; fine[axis] = 1.6; coarse = np.ones(3) * 5.; coarse[axis] = 3.2
    lines = [(rnd.integers(2), rnd.choice([-1, 1]), rnd.uniform(-.6, .6), rnd.choice([-1, 1]), rnd.uniform(.25, .95), rnd.uniform(.0025, .0055)) for _ in range(cracks)]
    def f(p):
        q = p.copy(); z = p[..., axis]; w = np.zeros(p.shape, np.float32); w[..., axis] = z
        for k, i in enumerate(o): q[..., i] += bow * noise(w, .9 / max(long, .3), seed + 20 + k) + .35 * bow * noise(w, 3., seed + 30 + k)
        r = np.clip(thin * (.16 + .16 * noise(p, 3.4, seed + 1)) * worn, .003, thin * .7); d = box(q, half, r) + adze * noise(p, coarse, seed + 2) * 1.2 + .0016 * noise(p, fine, seed + 3, 2)
        chip = np.maximum(0, noise(p, 7., seed + 4) - .55) * thin * .30 * worn; d = d + chip * np.clip(1 + d / (thin * .5), 0, 1)
        for side, sign, at, end, far, wide in lines:          # a crack: a wedge from one face inwards, widest at its end of the beam
            a, b = o[side], o[1 - side]; run = np.clip(1 - (long - z * end) / (2 * long * far), 0, 1); line = np.abs(q[..., b] - at * half[b] - .012 * noise(w, 4., seed + 40)) - wide * run; deep = (half[a] - q[..., a] * sign) - half[a] * .9 * run; d = np.where(run > 0, smax(d, -np.maximum(line, deep), .003), d)
        return d
    return f


def rock(seed, half, faces=14, rough=1., cracks=2, near=.72, soft=.07):
    """A broken stone: flat faces with worn edges, pitted, a crack or two. near: how deep its faces may cut, soft: how round its edges are. half: about half its size on the three axes."""
    r = np.random.default_rng(seed); half = np.asarray(half, np.float32); small = float(half.min()); N = r.normal(size=(faces, 3)); N /= np.linalg.norm(N, axis=1, keepdims=True); far = r.uniform(near, 1., faces); c = r.normal(size=(2, 3)); c /= np.linalg.norm(c, axis=1, keepdims=True)
    def f(p):
        q = p / half; d = np.sqrt((q ** 2).sum(-1)) - 1.06
        for n, a in zip(N, far): d = smax(d, (q @ n.astype(np.float32)) - a, soft)
        d = d * small + rough * (.050 * small * noise(p, .9 / small, seed + 1, 2) + .022 * small * noise(p, 4. / small, seed + 2, 2))
        for k, n in enumerate(c[:cracks]): line = np.abs(p @ n.astype(np.float32) - .12 * small * noise(p, 1.4 / small, seed + 3 + k)) - .022 * small; d = smax(d, -np.maximum(line, -d - .16 * small), .02 * small)
        return d
    return f


def turned(p, m):
    """Places of the world in a thing's own axes: m is (3x3 turn, where it stands)."""
    R, at = m; return ((p - np.asarray(at, np.float32)) @ np.asarray(R, np.float32)).astype(np.float32)


def turn(x=0., y=0., z=0.):
    a, b, c = np.radians([x, y, z]); X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]]); Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]]); Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]); return Z @ Y @ X
