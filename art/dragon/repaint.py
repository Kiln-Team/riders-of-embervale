# SPDX-License-Identifier: MIT
"""Relief and paint for the parts that got a new shape (hips, thighs, feet, wing roots). Every place of the net kept its place in the pictures, so her own fine scales stay on her; laid over them are the folds and plates of the new sculpt, and the old shadows give way to new ones.
repaint.py net <old lod0> <new lod0> <wrapped lod0-body.npz> <work>        the net for the forge's steps `open` and `relief`
repaint.py mix <work> <old pictures> <new pictures> [size]                 the pictures (both colours)"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

A = np.asarray; SHEETS = ('dragon_body', 'dragon_head', 'dragon_wing')


def sm(x): x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)


def net(old, new, laid, out):
    import mesh, skinroot
    z0, z, w = (dict(np.load(f, allow_pickle=True)) for f in (old, new, laid)); I = w['i']; nb = len(z0['dragon_body.P']); fr, V = w['free'] & w['body'], w['V'].astype(float); F = w['F']
    # how far a place lies inside what was laid anew: 0 at its rim
    e = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); l = np.linalg.norm(V[e[:, 0]] - V[e[:, 1]], axis=1); d = np.where(fr, .4, 0.)
    for _ in range(60): x = d.copy(); np.minimum.at(x, e[:, 0], d[e[:, 1]] + l); np.minimum.at(x, e[:, 1], d[e[:, 0]] + l); d = x
    g = sm(d / .15); g[~w['body']] = 0
    B, C, on = skinroot.lines(); line = C[26:]; k = np.linspace(0, 1, len(line)); Pw = z['dragon_wing.P'].astype(float); W_ = Pw[skinroot.FIRST:skinroot.FIRST + skinroot.NU * skinroot.NV].reshape(skinroot.NU, skinroot.NV, 3)[26:, 12:]; W_ = np.concatenate([W_[:-1] * (1 - t) + W_[1:] * t for t in (0, .33, .67)]); W_ = np.concatenate([W_[:, :-1] * (1 - t) + W_[:, 1:] * t for t in (0, .25, .5, .75)], 1).reshape(-1, 3); bodyP = z['dragon_body.P'].astype(float); bodyP = bodyP[(np.abs(bodyP[:, 0]) > .3) & (bodyP[:, 1] > 3) & (np.abs(bodyP[:, 2] + .6) < 2.4)] * (1, 1, 1); bodyP[:, 0] = np.abs(bodyP[:, 0])          # where the skin enters the body
    wingrow = np.zeros(len(Pw), bool); [wingrow.__setitem__(slice(q_, q_ + skinroot.NU * skinroot.NV), np.outer(np.arange(skinroot.NU) >= 24, np.arange(skinroot.NV) >= 10).ravel()) for q_ in (skinroot.FIRST, skinroot.FIRST + skinroot.SIDE)]; full = []; k = np.linspace(0, 1, len(line)); P, N, T, uv, Fs, sheet, E, o, old_, P0, N0 = [], [], [], [], [], [], [], 0, [], [], []
    for s, p in enumerate(SHEETS):
        ids = I[:nb][z['from.body']] if s == 0 else I[nb:] if s == 1 else None; Pp = z[p + '.P'].astype(float); X = np.abs(Pp * (1, 0, 0)) + Pp * (0, 1, 1); dist, along = np.full(len(X), 9.), np.zeros(len(X)); near = np.flatnonzero((X > line.min(0) - .8).all(1) & (X < line.max(0) + .8).all(1))
        for c in np.array_split(near, max(1, len(near) // 500)): q = ((X[c][:, None] - line[None]) ** 2).sum(2); along[c] = k[q.argmin(1)]; dist[c] = np.sqrt(((X[c][:, None] - (W_ if s < 2 else bodyP)[None]) ** 2).sum(2).min(1))
        gg = g[ids] if s < 2 else np.zeros(len(X)); full.append(gg); gg = gg * (1 - sm((np.linalg.norm(Pp - V[ids], axis=1) - .012) / .05)) if s < 2 else gg; dist = np.where(wingrow, dist, 9.) if s == 2 else dist; E.append(np.c_[gg, gg * 0 + 1, gg * 0 + 1, dist, along]); m = z['from.body'] if s == 0 else slice(None); P0.append(z0[p + '.P'][m]); N0.append(z0[p + '.N'][m]); P.append(Pp), N.append(z[p + '.N']), T.append(z[p + '.T']); f = z[p + '.F']; uv.append(z[p + '.uv'][f].reshape(-1, 6)); Fs.append(f + o); sheet.append(np.full(len(f), s)); o += len(Pp)
    put = lambda n, x, t: np.save(f'{out}.{n}.npy', np.ascontiguousarray(np.concatenate(x)).astype(t)); put('P', P, 'f4'), put('N', N, 'f4'), put('T', T, 'f4'), put('uv', uv, 'f4'), put('F', Fs, 'i4'), put('sheet', sheet, 'i4'), put('E', E, 'f4'), put('P0', P0, 'f4'), put('N0', N0, 'f4'); E = np.concatenate(E); np.save(out + '.on.npy', np.concatenate(full).astype('f4')); print('NET', len(E), 'corners,', int((E[:, 0] > .5).sum()), 'on new skin,', int((E[:, 3] < .5).sum()), 'at the wing roots')


def sky(out):
    """What the two steps `open` found goes into the net"""
    E = np.load(out + '.E.npy'); E[:, 1], E[:, 2] = np.load(out + '.open0.npy'), np.load(out + '.open1.npy'); np.save(out + '.E.npy', E)


def soft(x, s):
    from scipy.ndimage import gaussian_filter
    return np.stack([gaussian_filter(x[..., k], s, mode='nearest') for k in range(x.shape[2])], -1) if x.ndim == 3 else gaussian_filter(x, s, mode='nearest')


def noise(p, f, seed=0):
    """Soft unevenness in space"""
    g = np.random.default_rng(seed); out = np.zeros(p.shape[:-1], 'f4')
    for k in range(5): d = g.normal(size=3); d /= np.linalg.norm(d); out += np.sin(p @ (d * f * (1 + .35 * k)).astype('f4') + g.uniform(0, 6.28) + 1.3 * np.sin(p @ (g.normal(size=3) * f * .6).astype('f4')))
    return out / 5


def mix(work, src, dst, R=4096):
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = None; R = int(R); os.makedirs(dst, exist_ok=True); lin = lambda a: np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4).astype('f4'); srgb = lambda a: np.where(a <= .0031308, a * 12.92, 1.055 * np.maximum(a, 1e-9) ** (1 / 2.4) - .055)
    def load(n): i = Image.open(f'{src}/{n}.png'); i = i if i.size[0] == R else i.resize((R, R), Image.BOX); return np.asarray(i, 'f4') / 255
    def save(n, x): Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype('u1')).save(f'{dst}/{n}.png', compress_level=int(os.environ.get('PNG', 6)))
    G = {s: np.load(f'{work}.{s}.geo.npy') for s in ('body', 'head', 'wing')}; H = {s: np.load(f'{work}.{s}.have.npy') > 0 for s in G}; names = {'body': ('body_albedo', 'body_albedo2'), 'wing': ('wing_albedo', 'wing_albedo2'), 'head': ('head_albedo', 'head_albedo2')}
    # the colour in which skin and scales meet, along the fold's edge: half of what lies on either side
    bins = np.linspace(0, 1, 13); meet = {}
    def along(s, x, lo, hi, cond=None):
        g = G[s]; m = H[s] & (g[..., 12] > lo) & (g[..., 12] < hi); m = m & cond if cond is not None else m; a = g[..., 13][m]; v = x[m]; i = np.clip((a * 12).astype(int), 0, 11); n = np.bincount(i, minlength=12); r = np.stack([np.bincount(i, v[:, c], 12) for c in range(3)], 1) / np.maximum(n, 1)[:, None]; ok = n > 50; return np.stack([np.interp(np.arange(12), np.flatnonzero(ok), r[ok, c]) for c in range(3)], 1) if ok.any() else r + v.mean(0)
    for t in (0, 1): b, w = lin(load(names['body'][t])), lin(load(names['wing'][t])[..., :3]); meet[t] = along('wing', w, .10, .40) * .62 + along('body', b, .30, .60, G['body'][..., 4] > .2) * .38
    r = along('wing', load('wing_orm'), .10, .40) * .6 + along('body', load('body_orm'), .30, .60, G['body'][..., 4] > .2) * .4; meet['orm'] = r
    at = lambda T, a: np.stack([np.interp(a, (np.arange(12) + .5) / 12, T[:, c]) for c in range(3)], -1).astype('f4')
    def sheet(s):
        g = G[s]; has = H[s]; on = (g[..., 9] > .001) | (g[..., 12] < .62) | (np.abs(g[..., 11] - g[..., 10]) > .02) if s != 'wing' else g[..., 12] < .46; on &= has          # not a pixel outside of it changes
        if not on.any(): print('KEPT', s); return
        y, x = np.nonzero(on); q = g[on]; p, up, s2, dh, new, o0, o1, far, al = q[:, :3], q[:, 4], q[:, 6:8], q[:, 8], q[:, 9:10], q[:, 10], q[:, 11], q[:, 12], q[:, 13]; wob = 1 + .22 * noise(p, 9.) + .10 * noise(p, 31., 1); reach = .46 if s != 'wing' else .34; root = sm(1 - far * wob / reach)[:, None]; plate, low = sm((dh - .0025) / .006)[:, None], sm((-dh - .002) / .013)[:, None]
        # relief
        n = load(f'{s}_normal') * 2 - 1; sl = n[..., :2] / np.maximum(n[..., 2:], .2); base = soft(sl, 22 * R / 4096); keep = 1 - .55 * plate - .25 * low; keep = keep * (1 - .72 * root) if s != 'wing' else 1 - .35 * root; fine = (sl - base)[on] * keep; v = fine + (s2 if s != 'wing' else base[on]); v = sl[on] * (1 - new) + v * new if s != 'wing' else v; l = 1 / np.sqrt((v ** 2).sum(1, keepdims=True) + 1); n[on] = np.c_[v * l, l]; save(f'{s}_normal', n * .5 + .5); del n, sl
        ratio = np.clip((o1 + .03) / (o0 + .03), .55, 1.9)[:, None]; ratio = 1 + (ratio - 1) * sm(np.abs(ratio - 1) / .06)
        orm = load(f'{s}_orm'); m = orm[on]; m[:, :1] = np.clip(m[:, :1] * ratio * (1 - .45 * low * new), .05, 1); m[:, 1:2] = np.clip(m[:, 1:2] + (.05 * low - .05 * plate) * new, .2, 1); w = root * .85; to = at(meet['orm'], al); m = m * (1 - w) + (to * (m / np.maximum(m.mean(0), .05)) ** .3) * w if s != 'wing' else m * (1 - w) + to * w; orm[on] = m; save(f'{s}_orm', orm); del orm
        for t in (0, 1):
            im = load(names[s][t]); c = lin(im[..., :3]); mean = soft(c, 14 * R / 4096)[on]; c = c[on]; gr = (c.mean(1, keepdims=True) + .004) / (mean.mean(1, keepdims=True) + .004)                                   # the grain of the scales without their colour
            if s != 'wing': c = c * ratio ** .40 * (1 - .42 * low * new) * (1 + .10 * plate * new)
            to = at(meet[t], al) * (1 + .13 * noise(p, 6., 2)[:, None]) * gr ** (.55 if s != 'wing' else .8) * (1 - (.42 * low * new if s != 'wing' else 0)); c = c * (1 - root) + to * root; im = im.copy(); im[..., :3][on] = srgb(np.clip(c, 0, 1)); save(names[s][t], im)
        print('PAINTED', s, f'{on.mean() * 100:.1f} % of the picture', flush=True)
    kids = []
    for s in ('body', 'head', 'wing'):          # one process for each
        k = os.fork()
        if not k:
            try: sheet(s); sys.stdout.flush(); os._exit(0)
            except BaseException: import traceback; traceback.print_exc(); os._exit(1)
        kids.append(k)
    if any([os.waitpid(k, 0)[1] for k in kids]): sys.exit('a sheet failed')


if __name__ == '__main__': dict(net=net, sky=sky, mix=mix)[sys.argv[1]](*sys.argv[2:])
