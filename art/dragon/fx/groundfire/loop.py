"""loop.py FOLDER OUT.png PICTURES COLUMNS ROWS NAME... : fires as endless flipbooks, one after the other in one sheet. The end runs over into the pictures before the beginning, chosen where the two are most alike; frames of 512 x 256, the foot at the lower edge."""
import sys, numpy as np
from PIL import Image
from sheet import load, grade, srgb
FW, FH, BLEND = 512, 256, 14
def frames(folder, name, count):
    C, H, B, cell = load(f'{folder}/{name}.npz'); W = C.shape[2]; high = int(round(W * FH / FW)); n = len(C); foot = C.shape[1] - np.where(C.mean((0, 2)) > .02)[0].max() - 1; bottom = C.shape[1] - max(foot - 2, 0); C, H, B = [a[:, bottom - high:bottom] for a in (C, H, B)]
    small = np.array([np.asarray(Image.fromarray(c).resize((64, 32), Image.BOX)) for c in C]); best = min(range(BLEND, n - count + 1), key=lambda s: sum(np.abs(small[s - BLEND + k] - small[s + count - BLEND + k]).mean() for k in range(BLEND))); out = []
    y = np.linspace(1, 0, high)[:, None]; x = np.abs(np.linspace(-1, 1, W))[None]; fade = np.clip((1 - y) / .10, 0, 1) * np.clip((1 - x) / .05, 0, 1) * np.clip(y / .012, 0, 1)
    for k in range(count):
        c, a = grade(C[best + k], H[best + k], B[best + k]); q = np.dstack([c * a[..., None], a])
        late = k - (count - BLEND)
        if late >= 0: j = best - BLEND + late; c, a = grade(C[j], H[j], B[j]); w = (late + 1) / (BLEND + 1); w = w * w * (3 - 2 * w); q = q * (1 - w) + np.dstack([c * a[..., None], a]) * w
        q = q * fade[..., None]
        if W != FW: q = np.dstack([np.asarray(Image.fromarray(q[..., i].astype(np.float32)).resize((FW, FH), Image.LANCZOS)) for i in range(4)]).clip(0)
        out.append(q)
    return np.stack(out), dict(start=best, foot_rows=int(foot), cell=cell)
def bleed(rgb, a):
    """colour under the clear parts, so that no dark hem comes in when the picture is made smaller"""
    w = a[..., None]; c = rgb * w
    for r in (2, 4, 8, 16):
        im = [np.asarray(Image.fromarray(q.astype(np.float32)).resize((FW // r, FH // r), Image.BOX).resize((FW, FH), Image.BILINEAR)) for q in (c[..., 0], c[..., 1], c[..., 2], w[..., 0])]; s = im[3][..., None]; fill = np.dstack(im[:3]) / np.maximum(s, 1e-6); hole = np.clip(1 - w * 12, 0, 1) * (s > 1e-4); rgb = np.where((w < .02) & (s > 1e-4), fill, rgb); w = np.maximum(w, s * .02); c = rgb * w
    return rgb
def cells(F):
    out = np.zeros((len(F), FH, FW, 4), np.uint8)
    for k, q in enumerate(F):
        a = np.clip(q[..., 3], 0, 1); rgb = q[..., :3] / np.maximum(a, 1e-4)[..., None]; rgb = bleed(np.where(a[..., None] > .004, rgb, np.array([.30, .03, .003], np.float32)), a); out[k] = np.dstack([srgb(rgb) * 255 + .5, a * 255 + .5]).clip(0, 255).astype(np.uint8)
    out[out[..., 3] == 0] = 0; return out
def one(job):
    folder, name, count = job; F, info = frames(folder, name, count); d = np.abs(np.diff(np.concatenate([F, F[:1]]), axis=0)).mean((1, 2, 3)); side = float(max(F[:, :, :6, 3].max(), F[:, :, -6:, 3].max())); X = cells(F)
    return X, f'{name} {len(F)} pictures {info} step mean {d[:-1].mean():.4f} at the seam {d[-1]:.4f} largest {d.max():.4f} covered {(X[..., 3] > 8).mean():.3f} at the sides {side:.2f}'
if __name__ == '__main__':
    from multiprocessing import Pool
    folder, out, count, cols, rows, names = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), sys.argv[6:]
    with Pool(len(names)) as p: got = p.map(one, [(folder, n, count) for n in names])
    S = np.zeros((rows * FH, cols * FW, 4), np.uint8)
    for k, q in enumerate(np.concatenate([g[0] for g in got])): r, c = divmod(k, cols); S[r * FH:(r + 1) * FH, c * FW:(c + 1) * FW] = q
    Image.fromarray(S, 'RGBA').save(out, optimize=True); print('\n'.join(g[1] for g in got)); print(S.shape)
