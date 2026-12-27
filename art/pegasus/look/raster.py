# SPDX-License-Identifier: MIT
"""A small picture maker in plain numpy, one core, no graphics chip: for looking at poses quickly. Draws like a game does: textures with cut-out edges, normal maps, sun with shadows, sky light.

scene(list of dict(P, N, UV, I, tex | color, nrm, orm, rough, metal, two)) in model space (x left, y up, z forward), camera (eye, target, lens)."""
import ctypes
import os
import subprocess

import numpy as np
from PIL import Image

_T = {}; CACHE = os.environ.get('PEGASUS_CACHE')                   # a folder for shrunk textures: quicker starts


def lin(a):
    a = np.asarray(a, 'f4'); return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)


def tex(path, size=1024, srgb=True):
    k = (path, size, srgb)
    keep = os.path.join(CACHE, f"{os.path.basename(path)}-{size}-{int(srgb)}-{int(os.path.getmtime(path))}.npy") if CACHE else None
    if k not in _T and keep and os.path.exists(keep):
        _T[k] = np.load(keep)
    if k not in _T:
        im = Image.open(path); im = im.convert('RGBA' if im.mode in ('RGBA', 'LA', 'P') else 'RGB'); f = max(1, im.width // size)
        if f > 1:
            im = im.resize((im.width // f, im.height // f), Image.BOX)
        a = np.asarray(im, 'f4') / 255; _T[k] = np.concatenate([lin(a[..., :3]), a[..., 3:]], -1).astype('f4') if srgb else a
        if keep:
            np.save(keep, _T[k])
    return _T[k]


def sample(t, uv):
    h, w = t.shape[:2]; x = uv[:, 0] * w - .5; y = uv[:, 1] * h - .5; i, j = np.floor(y).astype(int), np.floor(x).astype(int); a, b = (y - i)[:, None].astype('f4'), (x - j)[:, None].astype('f4'); i0, i1, j0, j1 = i % h, (i + 1) % h, j % w, (j + 1) % w
    return (t[i0, j0] * (1 - b) + t[i0, j1] * b) * (1 - a) + (t[i1, j0] * (1 - b) + t[i1, j1] * b) * a


def camera(eye, target, lens, w, h, up=(0, 1, 0), ortho=None):
    e, t = np.asarray(eye, float), np.asarray(target, float); z = e - t; z /= np.linalg.norm(z); x = np.cross(up, z); x /= np.linalg.norm(x); y = np.cross(z, x); return dict(e=e, R=np.stack([x, y, z]), f=lens / 36 * w, w=w, h=h, ortho=ortho)


def project(c, P):
    q = (P - c['e']) @ c['R'].T; d = -q[:, 2]
    if c['ortho']:
        k = c['w'] / c['ortho']; return np.stack([c['w'] / 2 + q[:, 0] * k, c['h'] / 2 - q[:, 1] * k], 1), d, np.ones(len(d))
    d_ = np.maximum(d, 1e-3); return np.stack([c['w'] / 2 + c['f'] * q[:, 0] / d_, c['h'] / 2 - c['f'] * q[:, 1] / d_], 1), d, 1 / d_


SO = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'raster_loop.lib')


def _fast():
    """The same loop in C, built once beside this file (not committed); without a compiler numpy does it."""
    so = SO; src = SO.replace('raster_loop.lib', 'raster.c')
    try:
        if not os.path.exists(so) or os.path.getmtime(so) < os.path.getmtime(src):
            subprocess.run(['gcc', '-O3', '-march=native', '-shared', '-fPIC', src, '-o', so, '-lm'], check=True)
        return ctypes.CDLL(so).raster
    except (OSError, subprocess.CalledProcessError):
        return None


FAST = _fast()


def raster(c, prims, cut=.45, near=.05):
    """-> depth, triangle's prim, triangle, barycentrics of the nearest surface per pixel."""
    if FAST:
        w, h = c['w'], c['h']; Z = np.full(w * h, 1e9, 'f4'); PR = np.full(w * h, -1, 'i4'); TR = np.zeros(w * h, 'i4'); BC = np.zeros((w * h, 3), 'f4'); ptr = lambda a: a.ctypes.data_as(ctypes.c_void_p); D = ctypes.c_double
        for pi, p in enumerate(prims):
            S, d, iw = project(c, p['P']); S, d, iw = [np.ascontiguousarray(x, 'f8') for x in (S, d, iw)]; I = np.ascontiguousarray(p['I'], 'i4'); al = p.get('tex') is not None and p['tex'].shape[2] == 4 and p.get('mask', False); t = np.ascontiguousarray(p['tex'], 'f4') if al else None; U = np.ascontiguousarray(p['UV'], 'f8') if al else None
            FAST(w, h, len(I), ptr(S), ptr(d), ptr(iw), ptr(I), ptr(U) if al else None, ptr(t) if al else None, t.shape[1] if al else 0, t.shape[0] if al else 0, int(p.get('two', True)), ctypes.c_float(cut), pi, D(near), ptr(Z), ptr(PR), ptr(TR), ptr(BC))
        return Z, PR, TR, BC
    w, h = c['w'], c['h']; Z = np.full(w * h, 1e9, 'f4'); PR = np.full(w * h, -1, 'i4'); TR = np.zeros(w * h, 'i4'); BC = np.zeros((w * h, 3), 'f4')
    for pi, p in enumerate(prims):
        S, d, iw = project(c, p['P']); I = p['I']; A, B, C = S[I[:, 0]], S[I[:, 1]], S[I[:, 2]]; ok = (d[I] > near).all(1); lo = np.minimum(np.minimum(A, B), C); hi = np.maximum(np.maximum(A, B), C); ar = (B[:, 0] - A[:, 0]) * (C[:, 1] - A[:, 1]) - (B[:, 1] - A[:, 1]) * (C[:, 0] - A[:, 0])
        ok &= (hi[:, 0] >= 0) & (hi[:, 1] >= 0) & (lo[:, 0] < w) & (lo[:, 1] < h) & (np.abs(ar) > 1e-9)
        if not p.get('two', True):
            ok &= ar < 0
        lo = np.nan_to_num(np.clip(np.ceil(lo - .5), 0, [w, h])).astype(int); hi = np.nan_to_num(np.clip(np.floor(hi - .5), -1, [w - 1, h - 1])).astype(int) + 1; ok &= (hi > lo).all(1); ext = np.maximum((hi - lo).max(1), 1); al = p.get('tex') is not None and p['tex'].shape[2] == 4 and p.get('mask', False)
        cls = np.ceil(np.log2(ext)).astype(int)
        for k in np.unique(cls[ok]):
            T = np.nonzero(ok & (cls == k))[0]; n = 1 << int(k); step = max(1, 3000000 // (n * n)); oy, ox = np.mgrid[0:n, 0:n]; oy, ox = oy.ravel(), ox.ravel()
            for s in range(0, len(T), step):
                t = T[s:s + step]
                if n > 2048:
                    oy, ox = np.mgrid[0:h, 0:w]; oy, ox = oy.ravel(), ox.ravel(); X = ox[None]; Y = oy[None]
                else:
                    X = lo[t, 0][:, None] + ox; Y = lo[t, 1][:, None] + oy
                m = (X < w) & (Y < h); px, py = X + .5, Y + .5; a, b, cc = A[t], B[t], C[t]; r = ar[t][:, None]
                w0 = ((b[:, 0:1] - px) * (cc[:, 1:2] - py) - (b[:, 1:2] - py) * (cc[:, 0:1] - px)) / r; w1 = ((cc[:, 0:1] - px) * (a[:, 1:2] - py) - (cc[:, 1:2] - py) * (a[:, 0:1] - px)) / r; w2 = 1 - w0 - w1
                m &= (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6); ti, fi = np.nonzero(m)
                if not len(ti):
                    continue
                q = t[ti]; bc = np.stack([w0[ti, fi], w1[ti, fi], w2[ti, fi]], 1); iv = iw[I[q]]; den = (bc * iv).sum(1); bc = bc * iv / den[:, None]; z = (bc * d[I[q]]).sum(1).astype('f4'); idx = (Y[ti, fi] if X.shape[0] > 1 or n <= 2048 else Y[0, fi]) * w + (X[ti, fi] if X.shape[0] > 1 or n <= 2048 else X[0, fi]); g = z < Z[idx]
                if al:
                    g[g] = sample(p['tex'], (bc[g][:, :, None] * p['UV'][I[q[g]]]).sum(1))[:, 3] > cut
                q, bc, z, idx = q[g], bc[g], z[g], idx[g]; o = np.argsort(-z, kind='stable'); q, bc, z, idx = q[o], bc[o], z[o], idx[o]; Z[idx] = z; TR[idx] = q; PR[idx] = pi; BC[idx] = bc
    return Z, PR, TR, BC


def tangents(p):
    if '_T' in p:
        return p['_T']
    P, U, I = p['P'], p['UV'], p['I']; e1, e2 = P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]; u1, u2 = U[I[:, 1]] - U[I[:, 0]], U[I[:, 2]] - U[I[:, 0]]; r = u1[:, 0] * u2[:, 1] - u1[:, 1] * u2[:, 0]; r = np.where(np.abs(r) < 1e-12, 1e-12, r)[:, None]
    t = (e1 * u2[:, 1:2] - e2 * u1[:, 1:2]) / r; b = (e2 * u1[:, 0:1] - e1 * u2[:, 0:1]) / r; T = np.zeros_like(P); B = np.zeros_like(P)
    for k in range(3):
        np.add.at(T, I[:, k], t); np.add.at(B, I[:, k], b)
    n = lambda v: v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-12); p['_T'] = (n(T), n(B)); return p['_T']


SKY = [(-1, (.10, .09, .08)), (-.02, (.22, .21, .20)), (.03, (.62, .66, .72)), (.35, (.36, .47, .66)), (1, (.18, .30, .52))]


def sky(D, sun, k=1.):
    y = D[:, 1]; c = np.stack([np.interp(y, [s[0] for s in SKY], [s[1][i] for s in SKY]) for i in range(3)], 1); return c * k + np.maximum(D @ sun, 0)[:, None] ** 60 * np.array([1.5, 1.2, .8])


def picture(prims, eye, target, lens=50, size=(960, 600), aa=2, sun=(.45, .75, .5), sunk=3.0, amb=.9, ground=True, bg=None, up=(0, 1, 0), shadow=1400, exposure=1., reach=5.5, floor=(.16, .17, .13), fade=None, bias=.02, land=None, level=0.):
    """level: how high the floor lies; floor: its colour, or a function like land's that says how it looks in the sun."""
    w, h = size[0] * aa, size[1] * aa; c = camera(eye, target, lens, w, h, up); sun = np.asarray(sun, float); sun /= np.linalg.norm(sun); prims = [dict(p) for p in prims]
    Z, PR, TR, BC = raster(c, prims)
    if ground:                                                    # the ground is a plane: no triangles needed
        yy, xx = np.divmod(np.arange(w * h), w); D3 = np.stack([(xx + .5 - w / 2) / c['f'], -(yy + .5 - h / 2) / c['f'], -np.ones(w * h)], 1) @ c['R']; tg = np.where(D3[:, 1] < -1e-6, (level - c['e'][1]) / np.minimum(D3[:, 1], -1e-6), 1e9); g = (tg > 0) & (tg < Z) & (tg < (45 if land else 70)); Z = np.where(g, tg, Z).astype('f4'); PR = np.where(g, len(prims), PR); gp = c['e'] + D3 * tg[:, None]
    hit = np.nonzero(PR >= 0)[0]; n = len(hit); pos = np.zeros((n, 3)); nor = np.zeros((n, 3)); alb = np.zeros((n, 3), 'f4'); rgh = np.zeros(n, 'f4'); met = np.zeros(n, 'f4'); occ = np.ones(n, 'f4'); prh = PR[hit]
    if ground:
        m = prh == len(prims); pos[m] = gp[hit[m]]; nor[m] = (0, 1, 0); rgh[m] = .95; alb[m] = 0 if callable(floor) else floor
    for i, p in enumerate(prims):
        m = np.nonzero(prh == i)[0]
        if not len(m):
            continue
        t = p['I'][TR[hit[m]]]; b = BC[hit[m]][:, :, None]; pos[m] = (b * p['P'][t]).sum(1); N = (b * p['N'][t]).sum(1); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); uv = (b * p['UV'][t]).sum(1)
        a = sample(p['tex'], uv)[:, :3] if p.get('tex') is not None else np.tile(np.array(p['color'], 'f4'), (len(m), 1)); alb[m] = a * np.array(p.get('tint', (1, 1, 1)), 'f4'); rgh[m] = p.get('rough', .6); met[m] = p.get('metal', 0)
        if p.get('orm') is not None:
            q = sample(p['orm'], uv); occ[m], rgh[m], met[m] = q[:, 0], q[:, 1], q[:, 2]
        if p.get('nrm') is not None:
            T, B = tangents(p); q = sample(p['nrm'], uv)[:, :3] * 2 - 1; N = N * q[:, 2:3] + (b * T[t]).sum(1) * q[:, 0:1] - (b * B[t]).sum(1) * q[:, 1:2]; N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        nor[m] = N
    V = c['e'] - pos; V /= np.linalg.norm(V, axis=1, keepdims=True); bk = (nor * V).sum(1) < 0; nor[bk] *= -1
    lit = np.ones(n, 'f4')
    if shadow:
        ctr = np.asarray(target, float); L = camera(ctr + sun * 30, ctr, 50, shadow, shadow, ortho=reach * 2); Zs = raster(L, prims)[0].reshape(shadow, shadow); s, d, _ = project(L, pos + nor * .012); k = 0
        for dx, dy in ((0, 0), (1.5, .5), (-1.5, -.5), (.5, -1.5), (-.5, 1.5)):
            x = np.clip(s[:, 0] + dx, 0, shadow - 1).astype(int); y = np.clip(s[:, 1] + dy, 0, shadow - 1).astype(int); k = k + (d < Zs[y, x] + bias)
        lit = (k / 5).astype('f4')
    H = sun + V; H /= np.linalg.norm(H, axis=1, keepdims=True); nl = np.maximum((nor * sun).sum(1), 0); nh = np.maximum((nor * H).sum(1), 0); nv = np.maximum((nor * V).sum(1), .02); a2 = np.maximum(rgh, .08) ** 4; D = a2 / (np.pi * (nh * nh * (a2 - 1) + 1) ** 2); F0 = .04 * (1 - met)[:, None] + alb * met[:, None]; F = F0 + (1 - F0) * ((1 - np.maximum((V * H).sum(1), 0)) ** 5)[:, None]; g = .25 / np.maximum(nv * .6 + .2, .1)
    sunc = np.array([1., .93, .82]) * sunk; col = (alb * (1 - met)[:, None] / np.pi + F * (D * g)[:, None]) * (nl * lit)[:, None] * sunc * np.pi / 2.2
    R = 2 * (nor * V).sum(1)[:, None] * nor - V; hem = sky(nor, sun, 1) * .55 + sky(np.stack([nor[:, 0], nor[:, 1] * .3 + .3, nor[:, 2]], 1), sun, 1) * .35; hem = np.where((nor[:, 1] < 0)[:, None], hem * .8 + .06, hem); FE = F0 + (np.maximum(1 - rgh[:, None], F0) - F0) * ((1 - nv) ** 5)[:, None]; col += (alb * (1 - met)[:, None] * hem + FE * sky(R, sun, 1) * (1 - .5 * rgh)[:, None]) * amb * occ[:, None]
    # a cheap darkening where surfaces lie close under one another
    out = np.zeros((w * h, 3)); dirs = None
    yy, xx = np.divmod(np.arange(w * h), w); d3 = np.stack([(xx + .5 - w / 2) / c['f'], -(yy + .5 - h / 2) / c['f'], -np.ones(w * h)], 1) @ c['R']; d3 /= np.linalg.norm(d3, axis=1, keepdims=True); out[:] = sky(np.stack([d3[:, 0], np.maximum(d3[:, 1], .03) if land else d3[:, 1], d3[:, 2]], 1), sun, .95) if bg is None else np.array(bg)
    if land:                                                       # far below: land(places on the ground from the animal, distance) -> colour, hazy towards the horizon
        m = (PR < 0) & (d3[:, 1] < -.004); far = (land[0] - c['e'][1]) / d3[m, 1]; q = c['e'] + d3[m] * far[:, None]; k = np.exp(-far / land[2])[:, None]; hz = np.array([.62, .66, .72]) * .95 + (np.maximum(d3[m] @ sun, 0) ** 60)[:, None] * np.array([1.4, 1.1, .75]); out[m] = land[1](q[:, [0, 2]], far) * k + hz * (1 - k)
    z2 = np.where(PR >= 0, Z, np.nan).reshape(h, w); ao = np.zeros((h, w), 'f4'); cnt = 0; gr = (PR == len(prims)).reshape(h, w)
    for r in (3 * aa, 8 * aa, 18 * aa):
        for dx, dy in ((r, 0), (-r, 0), (0, r), (0, -r), (int(r * .7), int(r * .7)), (-int(r * .7), int(r * .7)), (int(r * .7), -int(r * .7)), (-int(r * .7), -int(r * .7))):
            q = z2 - np.roll(z2, (dy, dx), (0, 1)); q = np.where(gr & np.roll(gr, (dy, dx), (0, 1)), 0, q); rad = r / c['f'] * np.nan_to_num(z2, nan=9.); ao += np.nan_to_num(np.clip(q / rad - .15, 0, 1) * (q < rad * 3)); cnt += 1
    ao = 1 - np.clip(ao / cnt * 1.5, 0, .75); col *= ao.ravel()[hit][:, None] ** .8
    if ground and fade:                                            # the floor melts into the background
        k = (np.clip((np.hypot(pos[:, 0], pos[:, 2]) - fade[0]) / (fade[1] - fade[0]), 0, 1) * (prh == len(prims)))[:, None]; col = col * (1 - k) + out[hit] * k
    if ground and land:
        m = prh == len(prims); k = np.exp(-np.linalg.norm(pos[m] - c['e'], axis=1) / land[2])[:, None]; col[m] = (floor(pos[m][:, [0, 2]], np.linalg.norm(pos[m] - c['e'], axis=1)) * (.30 + .70 * lit[m])[:, None]) * k + np.array([.62, .66, .72]) * .95 * (1 - k)
    out[hit] = col; out *= exposure
    x = np.maximum(out, 0); x = x * (2.51 * x * .6 + .03) / (x * .6 * (2.43 * x * .6 + .59) + .14) * .6 if False else (x * .72 * (2.51 * x * .72 + .03)) / (x * .72 * (2.43 * x * .72 + .59) + .14); x = np.clip(x, 0, 1); x = np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)
    im = Image.fromarray((x.reshape(h, w, 3) * 255 + .5).astype('u1')); return im.resize(size, Image.LANCZOS) if aa > 1 else im


def sheet(ims, cols, labels=None, gap=6):
    from PIL import ImageDraw
    w, h = ims[0].size; r = -(-len(ims) // cols); S = Image.new('RGB', (cols * w + (cols - 1) * gap, r * h + (r - 1) * gap), (20, 20, 22)); d = ImageDraw.Draw(S)
    for i, im in enumerate(ims):
        x, y = (i % cols) * (w + gap), (i // cols) * (h + gap); S.paste(im, (x, y))
        if labels:
            d.text((x + 8, y + 6), labels[i], fill=(255, 235, 200))
    return S
