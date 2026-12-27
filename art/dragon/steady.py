"""steady.py GROUND.glb IN.npz OUT.npz: sweep_fire without its three jerks. Only the wings' fingers, their skin and the thumb claw change; arms, hands, body, neck, jaws stay number for number.
The fingers' directions in the world are averaged over a few pictures around the three moments, so that a wrist that stops on the ground doesn't stop thirty metres of wing with it; in between only the hard corners go.
Run it on sweep_fire and sweep_fire_back whenever standing.py has made them anew (out/dragon/keep/clips2 holds them as they are after it), then either clips.py ... write or, for these two alone, oneclip.py."""
import sys, numpy as np
from oneclip import *
FPS = 60
SOFT = [(.0, 0), (.36, 0), (.58, 4.5), (.92, 4.5), (1.12, 1.5), (1.62, 1.5), (1.86, 5.5), (2.62, 5.5), (2.86, 1.5), (4.75, 1.5), (5.02, 1.5), (5.28, 4.5), (5.58, 4.5), (5.84, 0), (9, 0)]            # second, how many pictures wide (sigma)
THUMB = [(.0, 0), (.2, 2.), (.75, 2.), (.9, 0), (4.95, 0), (5.05, 2.), (5.5, 2.), (5.65, 0), (9, 0)]
def widths(n, K):
    t = np.arange(n) / FPS; a = np.array(K, float); i = np.clip(np.searchsorted(a[:, 0], t, 'right') - 1, 0, len(a) - 2); u = np.clip((t - a[i, 0]) / (a[i + 1, 0] - a[i, 0]), 0, 1); u = u * u * (3 - 2 * u); return a[i, 1] * (1 - u) + a[i + 1, 1] * u
def average(v, s, turns):
    n = len(v); k = np.arange(n); W = np.exp(-.5 * ((k[None] - k[:, None]) / np.maximum(s, 1e-3)[:, None]) ** 2); W[s < .05] = np.eye(n)[s < .05]; W /= W.sum(1, keepdims=True)
    if turns: v = v * np.cumprod(np.r_[1, np.where((v[1:] * v[:-1]).sum(1) < 0, -1, 1)])[:, None]
    o = W @ v; return o / np.linalg.norm(o, axis=1, keepdims=True) if turns else o
def calmed(Q, X, names, par, soft=SOFT, thumb=THUMB):
    n = len(Q); Q, X = Q.astype(float).copy(), X.astype(float).copy(); Q /= np.linalg.norm(Q, axis=-1, keepdims=True); Q0 = Q.copy(); R, P = world(Q, X, par); s, st = widths(n, soft), widths(n, thumb); inv = lambda q: q * (-1, -1, -1, 1); R1 = R.copy()
    done = []
    for i in range(len(par)):                                                                # parents come first in the file's order
        k = names[i]; p = par[i]
        if k.startswith('wing_finger'): R1[:, i] = average(R[:, i], s, True); Q[:, i] = mul(inv(R1[:, p]), R1[:, i]); done.append(i)
        elif k.startswith('wing_skin'): Q[:, i] = average(Q0[:, i], s, True); X[:, i] = average(X[:, i], s, False); done.append(i)
        elif k.startswith('wing_thumb'): Q[:, i] = average(Q0[:, i], st, True); done.append(i)
        if i in done and p >= 0: R1[:, i] = mul(R1[:, p], Q[:, i])
    sg = np.sign((Q * Q0).sum(-1, keepdims=True)); Q *= np.where(sg == 0, 1, sg); same = (s < .05) & (st < .05); Q[same], X[same] = Q0[same], X[same]
    return Q, X, done
if __name__ == '__main__':
    names, par = skeleton(sys.argv[1]); z = dict(np.load(sys.argv[2])); Q, X, done = calmed(z['Q'], z['X'], names, par); assert all(par[i] < i for i in range(len(par)))
    same = [i for i in range(len(par)) if i not in done]; Qn, Xn = z['Q'].copy(), z['X'].copy(); Qn[:, done], Xn[:, done] = Q[:, done], X[:, done]; np.savez(sys.argv[3], **{**z, 'Q': Qn, 'X': Xn}); print('CALM', sys.argv[3], len(done), 'joints changed,', len(same), 'as they were')
    R0, P0 = world(z['Q'], z['X'], par); R1, P1 = world(Qn, Xn, par); d = np.linalg.norm(P1 - P0, axis=-1) * 100; i = np.unravel_index(d.argmax(), d.shape); print(f'  farthest from before {d.max():.0f} cm at {names[i[1]]}, {i[0] / 60:.2f} s; at 0, 1.4, 3.3 s and the end:', d[[0, 84, 198, 360]].max(1).round(1), 'cm')
    par_ = sorted({names[par[i]].rstrip('0123456789') for i in done if names[i].startswith('wing_skin')}); print('  skin hangs on', par_[:14])
    for lab, P in (('before', P0), ('after', P1)):
        st = np.linalg.norm(np.diff(P, axis=0), axis=-1) * 100; a = np.linalg.norm(np.diff(P, 2, axis=0), axis=-1) * 100
        print('  ' + lab + ': change of a step, cm, worst joint: ' + '; '.join(f'{m:.2f} s ' + ' '.join(f'{a[max(0, round((m - w) * 60)):round((m + w) * 60)].max():.0f}' for w in (.12,)) + f' (step {st[round((m - .12) * 60):round((m + .12) * 60)].max():.0f})' for m in (.30, .70, 1.3, 1.9, 2.05, 2.15, 2.4, 2.5, 3.3, 4.15, 5.15, 5.5)))
        F = [i for i in range(len(par)) if names[i].startswith(('wing_finger', 'wing_thumb'))]; print('   lowest of fingers and thumb', round(float(P[:, F, 1].min()), 3), 'm at', names[F[int(P[:, F, 1].min(0).argmin())]])
