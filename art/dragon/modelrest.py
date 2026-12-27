# SPDX-License-Identifier: MIT
"""modelrest.py <clips, npz on the legs of LEGSHAPE> <models/dragon.glb> <out> [clip ...]: the same movement, counted from the model's own rest.
The rig here lays every bone along its joints, so on new legs its toes lie another way at rest than the model's, which keep the turns they always had. What she does stays the same point for point: only the turns of the joints whose bone lies otherwise, and of what hangs on them, are written another way.
Says how far the joints of both lie apart (they must be the same places) and, of every clip, how far a joint is off after it is written (nothing)."""
import json, os, struct, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import legshape, show


def of_model(p, names):
    """Every joint of the model at rest: its turn and its place, in her model's metres."""
    f = open(p, 'rb'); f.read(12); n, _ = struct.unpack('<II', f.read(8)); N = json.loads(f.read(n))['nodes']; at = {x.get('name'): i for i, x in enumerate(N)}; up = {c: i for i, x in enumerate(N) for c in x.get('children', ())}
    def turn(q): x, y, z, w = np.asarray(q, float) / np.linalg.norm(q); return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    def world(i):
        R, t = turn(N[i].get('rotation', (0, 0, 0, 1))), np.array(N[i].get('translation', (0, 0, 0)), float)
        if i not in up: return R, t
        P, q = world(up[i]); return P @ R, P @ t + q
    W = [world(at[n]) for n in names]; return np.stack([w[0] for w in W]), np.stack([w[1] for w in W])


def mul(a, b): x, w, y, u = a[..., :3], a[..., 3:], b[..., :3], b[..., 3:]; return np.concatenate([w * y + u * x + np.cross(x, y), w * u - (x * y).sum(-1, keepdims=True)], -1)
def mats(q): x, y, z, w = np.moveaxis(q, -1, 0); return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(*q.shape[:-1], 3, 3)
def quat(R): K = np.array([[R[0, 0] - R[1, 1] - R[2, 2], 0, 0, 0], [R[0, 1] + R[1, 0], R[1, 1] - R[0, 0] - R[2, 2], 0, 0], [R[0, 2] + R[2, 0], R[1, 2] + R[2, 1], R[2, 2] - R[0, 0] - R[1, 1], 0], [R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1], np.trace(R)]]) / 3; v = np.linalg.eigh(K)[1][:, -1]; return v * np.sign(v[3] or 1)


def main(W, model, out, *names):
    c = show.dragon(); r = c.rig; par = r.parent; n = len(par); G1 = r.rest()[:, :3, :3]; at = np.asarray(r.head) * c.size; Gm, there = of_model(model, r.names); apart = np.linalg.norm(at - there, axis=1); B = G1.transpose(0, 2, 1) @ Gm
    print(f'joints apart {apart.max():.5f} m at {r.names[int(apart.argmax())]}; lie another way at rest:', ' '.join(f'{x} {a:.0f}' for x, a in zip(r.names, np.degrees(np.arccos(np.clip((np.trace(B, axis1=1, axis2=2) - 1) / 2, -1, 1)))) if a > .5)); assert apart.max() < 2e-3
    b = np.stack([quat(R) for R in B]); inv = b * (-1, -1, -1, 1); first = np.stack([inv[p] if p >= 0 else (0, 0, 0, 1.) for p in par]); os.makedirs(out, exist_ok=True); worst = 0., ''
    o = np.stack([(there[i] - there[p]) - (at[i] - at[p]) if p >= 0 else 0 * at[i] for i, p in enumerate(par)])
    for f in names or sorted(x[:-4] for x in os.listdir(W) if x.endswith('.npz') and not x.endswith('.legs.npz')):
        z = np.load(f'{W}/{f}.npz'); Q, X = z['Q'].astype(float), z['X'].astype(float); Q2 = mul(mul(np.broadcast_to(first, Q.shape), Q), np.broadcast_to(b, Q.shape)); X2 = np.stack([X[:, i] if par[i] < 0 else (X[:, i] + G1[par[i]].T @ o[i]) @ B[par[i]] for i in range(n)], 1)
        s = np.linspace(0, len(Q) - 1, 7).astype(int); L, K = mats(Q[s]), mats(Q2[s]); A_, C = np.zeros_like(L), np.zeros_like(K); a, d = np.zeros((len(s), n, 3)), np.zeros((len(s), n, 3)); off = 0.
        for i, p in enumerate(par):
            A_[:, i] = L[:, i] if p < 0 else A_[:, p] @ L[:, i]; C[:, i] = K[:, i] if p < 0 else C[:, p] @ K[:, i]; a[:, i] = X[s, i] if p < 0 else a[:, p] + np.einsum('tab,tb->ta', A_[:, p], X[s, i]); d[:, i] = X2[s, i] if p < 0 else d[:, p] + np.einsum('tab,tb->ta', C[:, p], X2[s, i])
            for e in np.eye(3) * .5: u = np.einsum('tab,b->ta', A_[:, i] @ G1[i].T, e) + a[:, i] - np.einsum('tab,b->ta', C[:, i] @ Gm[i].T, e) - d[:, i]; off = max(off, float(np.abs(u).max()))      # a point half a metre beside the joint, moved by both
        worst = max(worst, (off, f)); np.savez(f'{out}/{f}.npz', **{**{k: z[k] for k in z.files}, 'Q': Q2.astype('f4'), 'X': X2.astype('f4')})
    print(f'a point beside a joint is off by {worst[0] * 1000:.2f} mm at most ({worst[1]})')


if __name__ == '__main__': main(*sys.argv[1:])
