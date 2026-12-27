# SPDX-License-Identifier: MIT
"""She has no strength left and weighs four tons: a calculation of how her body falls, strikes and comes to lie. 79 stiff bones with weight, joints that hold them together and give only so far, air that pushes on the skin of the wings, and a ground that stops what comes into it and drags on it.
In small steps, each joint and each touch put right once a step (extended position based dynamics). World: metres, x to her left, y up, z ahead. A bone's turn is counted away from the rest pose, about the world's axes, as everywhere here."""
import numpy as np
import show
from rig import A, turn

G = 9.81; SUB = 20; FPS = 60; TAIL = 6.
rad, deg = np.radians, np.degrees; un = lambda v: v / np.maximum(np.sqrt((v * v).sum(-1, keepdims=True)), 1e-12)


def cr(a, b): return np.stack((a[..., 1] * b[..., 2] - a[..., 2] * b[..., 1], a[..., 2] * b[..., 0] - a[..., 0] * b[..., 2], a[..., 0] * b[..., 1] - a[..., 1] * b[..., 0]), -1)
def dot(a, b): return (a * b).sum(-1, keepdims=True)
def qm(a, b): return np.concatenate((a[..., 3:] * b[..., :3] + b[..., 3:] * a[..., :3] + cr(a[..., :3], b[..., :3]), a[..., 3:] * b[..., 3:] - dot(a[..., :3], b[..., :3])), -1)
def qc(a): return a * (-1., -1., -1., 1.)
def qr(q, v): t = 2 * cr(q[..., :3], v); return v + q[..., 3:] * t + cr(q[..., :3], t)
def qn(q): return q / np.sqrt((q * q).sum(-1, keepdims=True))
def small(q, w): return qn(q + .5 * np.concatenate((q[..., 3:] * w + cr(w, q[..., :3]), -dot(w, q[..., :3])), -1))       # turned on by a small w, about the world's axes
def vec(q): q = np.where(q[..., 3:] < 0, -q, q); s = np.sqrt((q[..., :3] ** 2).sum(-1, keepdims=True)); return q[..., :3] * np.where(s > 1e-7, 2 * np.arctan2(s, q[..., 3:]) / np.maximum(s, 1e-12), 2.)
def mq(R):
    """Turns to quaternions (x y z w)."""
    R = A(R, float); K = np.zeros((*R.shape[:-2], 4, 4)); a = lambda i, j: R[..., i, j]; K[..., 0, 0], K[..., 1, 1], K[..., 2, 2], K[..., 3, 3] = a(0, 0) - a(1, 1) - a(2, 2), a(1, 1) - a(0, 0) - a(2, 2), a(2, 2) - a(0, 0) - a(1, 1), a(0, 0) + a(1, 1) + a(2, 2)
    for (i, j), v in {(1, 0): a(0, 1) + a(1, 0), (2, 0): a(0, 2) + a(2, 0), (2, 1): a(1, 2) + a(2, 1), (3, 0): a(2, 1) - a(1, 2), (3, 1): a(0, 2) - a(2, 0), (3, 2): a(1, 0) - a(0, 1)}.items(): K[..., i, j] = K[..., j, i] = v
    return np.linalg.eigh(K)[1][..., 3]
def qR(q):
    x, y, z, w = np.moveaxis(q, -1, 0); return np.stack((1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)), -1).reshape(*q.shape[:-1], 3, 3)


class Body:
    """Her weight, how thick she is, and how her joints give. All of it my estimate for a beast of 23 m; joints and lengths are the skeleton's."""
    def __init__(s):
        c = show.dragon(); r = c.rig; Z = c.size; T = [f'tail_{i:03d}' for i in range(1, 17)]; N = [f'neck_{i:03d}' for i in range(1, 13)]; S = [f'spine_{i:03d}' for i in range(1, 6)]; W = [f'wing_{k}_{x}' for x in 'LR' for k in ('arm', 'forearm', *(f'finger{a}_{b}' for a in (1, 2, 3, 4) for b in (1, 2, 3, 4)))]; L = [f'{k}_{x}' for x in 'LR' for k in ('thigh', 'lower_leg', 'hind_foot')]
        s.r, s.Z = r, Z; s.n = ['pelvis', *S, *N, 'head', *T, *L, *W]; s.at = {n: i for i, n in enumerate(s.n)}; s.j = np.array([r.i(n) for n in s.n]); n = len(s.n); H, X = A(r.head) * Z, A(r.tip) * Z; s.head, s.tip = H[s.j], X[s.j]; s.tip[s.at['pelvis']] = H[r.i('spine_001')]
        up = []                                                                           # whose joint it hangs on, over the ones that don't move by themselves (shoulder blade, hand)
        for i in s.j[1:]:
            p = r.parent[i]
            while r.names[p] not in s.at: p = r.parent[p]
            up.append(s.at[r.names[p]])
        s.up = np.array([-1, *up]); s.c = (s.head + s.tip) / 2; s.l = np.linalg.norm(s.tip - s.head, axis=1); s.u = un(s.tip - s.head); f = lambda a, b, k, p=1.: list(a + (b - a) * np.linspace(0, 1, k) ** p)
        m = dict(pelvis=430, head=170, **dict(zip(S, (420, 440, 520, 560, 330))), **dict(zip(N, f(105, 34, 12))), **dict(zip(T, f(95, 4, 16, .6)))); t = dict(pelvis=1.05, head=.52, **dict(zip(S, (1.10, 1.14, 1.28, 1.36, 1.16))), **dict(zip(N, (.95, .82, .72, .65, .60, .56, .52, .49, .47, .45, .44, .43))), **dict(zip(T, f(.66, .13, 16, .8))))
        for x in 'LR': m.update({f'thigh_{x}': 130, f'lower_leg_{x}': 55, f'hind_foot_{x}': 32, f'wing_arm_{x}': 90, f'wing_forearm_{x}': 70}); t.update({f'thigh_{x}': .50, f'lower_leg_{x}': .30, f'hind_foot_{x}': .20, f'wing_arm_{x}': .36, f'wing_forearm_{x}': .24}); m.update({f'wing_finger{a}_{b}_{x}': (15, 10, 6, 4)[b - 1] * (1.15, 1, .9, .8)[a - 1] for a in (1, 2, 3, 4) for b in (1, 2, 3, 4)}); t.update({f'wing_finger{a}_{b}_{x}': (.15, .12, .10, .08)[b - 1] for a in (1, 2, 3, 4) for b in (1, 2, 3, 4)})
        s.m = A([m[k] for k in s.n], float); s.t = A([t[k] for k in s.n], float); s.Ip = s.m * (s.l ** 2 / 12 + s.t ** 2 / 4) + 1e-3; s.Ia = np.maximum(s.m * s.t ** 2 / 2, .25 * s.Ip)
        # how a joint gives: w how strongly it goes back (1/s, for all that hangs on it), z how much of a swing it swallows (1/s), and how far, degrees: about the bone itself, about its hinge, about the third
        J = {}; give = lambda ns, *v: J.update({k: v for k in ns})
        give(S, 13, 14, (5, 9, 7)); give(N, 1.8, 22, (4, 7, 12)); give(['head'], 2.2, 14, (16, 24, 18)); give(T[:8], 1.5, 24, (4, 6, 7)); give(T[8:], 1.5, 26, (4, 7, 8)); give(L[::3], 2.6, 9, (20, 45, 26)); give(L[1::3], 2.4, 12, (6, 40, 6)); give(L[2::3], 3., 12, (10, 40, 10))
        for x in 'LR': give([f'wing_arm_{x}'], 1.6, 5, (30, 60, 40)); give([f'wing_forearm_{x}'], 1.8, 7, (12, 35, 40)); give([f'wing_finger{a}_1_{x}' for a in (1, 2, 3, 4)], 2.4, 12, (9, 20, 24)); give([f'wing_finger{a}_{b}_{x}' for a in (1, 2, 3, 4) for b in (2, 3, 4)], 4.5, 18, (4, 14, 6))
        s.w = A([0, *(J[k][0] for k in s.n[1:])], float); s.z = A([0, *(J[k][1] for k in s.n[1:])], float); s.far = rad(A([(0, 0, 0), *(J[k][2] for k in s.n[1:])], float)); s.ax = np.zeros((n, 3, 3)); q = lambda k: s.u[s.at[k]]
        for k, i in s.at.items():
            u = s.u[i]; x = k[-1]; h = np.cross(q(f'thigh_{x}'), q(f'lower_leg_{x}')) if k in L else np.cross(u, (0, 1., 0)) if k.startswith(('wing_finger', 'wing_arm')) else np.cross(q(f'wing_arm_{x}'), q(f'wing_forearm_{x}')) if k.startswith('wing_forearm') else A((1., 0, 0)); h = un(h - u * (h @ u)); s.ax[i] = np.stack((u, h, np.cross(u, h)), 1)
        kids = [[] for _ in range(n)]; [kids[p].append(i) for i, p in enumerate(s.up) if p >= 0]; s.I = np.zeros(n)
        def below(i): return [i, *(k for c in kids[i] for k in below(c))]
        for i in range(1, n): b = below(i); s.I[i] = (s.m[b] * ((s.c[b] - s.head[i]) ** 2).sum(1) + s.Ip[b]).sum()
        for x in 'LR':                                                                    # a spread wing hangs on its shoulder like a boom; limp and half shut it is shorter
            s.I[s.at[f'wing_arm_{x}']] *= .5
        s.kids = kids; used = [set() for _ in range(n)]; col = np.full(n, -1)             # joints in groups that don't touch one another
        for i in range(1, n): k = next(k for k in range(99) if k not in used[i] and k not in used[s.up[i]]); used[i].add(k); used[s.up[i]].add(k); col[i] = k
        s.groups = [np.where(col == k)[0] for k in range(col.max() + 1)]; s.fold = {}
        # the skin: what of it hangs on each finger bone, square metres, and to which neighbour it is stretched
        s.wing = np.array([i for i, k in enumerate(s.n) if k.startswith('wing')]); s.area = np.zeros(n); s.mate = np.arange(n)
        for x in 'LR':
            for a in (1, 2, 3, 4):
                for b in (1, 2, 3, 4): i = s.at[f'wing_finger{a}_{b}_{x}']; k = s.at[f'wing_finger{min(a + 1, 4)}_{b}_{x}'] if a < 4 else s.at[f'wing_finger3_{b}_{x}']; s.mate[i] = k; s.area[i] = s.l[i] * np.linalg.norm(np.cross(s.c[k] - s.c[i], s.u[i])) * (.62 if a < 4 else .9)
            s.area[s.at[f'wing_forearm_{x}']] = 9.; s.area[s.at[f'wing_arm_{x}']] = 6.
        s.gap = np.linalg.norm(s.c[s.mate] - s.c, axis=1)
        s.skin = [np.array([[s.at[f'wing_finger{a}_{b}_{x}'], s.at[f'wing_finger{a + 1}_{b}_{x}']] for x in 'LR' for b in (1, 2, 3, 4) for a in q]) for q in ((1, 3), (2,))]      # finger to finger: it can't be pulled longer, and one doesn't fly off without the other
        s.spots = []                                                                      # where the ground can touch her: at both ends and in the middle of every bone
        for k in (1., .5, 0.): i = np.arange(n) if k == 1 else np.array([i for i, q in enumerate(s.n) if (s.l[i] > 1.2 or q in ('pelvis', 'head')) and (k == .5 or q in ('head', 'pelvis') or 'thigh' in q or 'arm' in q)]); s.spots.append((i, s.head[i] + (s.tip[i] - s.head[i]) * k - s.c[i], s.t[i]))
        s.off = s.head - s.head[np.maximum(s.up, 0)]                                      # where a bone hangs on the other, in that one's frame

    def hang(s, D, H):
        """Shoulder blade and hand stay as they are in this picture; what hangs on them hangs there from now on. D, H: turns and places of all 189 joints."""
        k = np.maximum(s.up, 0); s.off = np.einsum('jba,jb->ja', D[s.j[k]], H[s.j] - H[s.j[k]]); s.off[0] = 0

    def pose(s, D, p):
        """From turns away from rest (189, 3, 3) and where the pelvis' joint is: places of the middles, and turns."""
        q = mq(D[s.j]); return q, s.chain(q, p) + qr(q, s.c - s.head)

    def chain(s, q, p):
        """Where every bone begins, when the first one begins at p."""
        h = np.zeros((*q.shape[:-1], 3)); h[..., 0, :] = p
        for i in range(1, len(s.n)): k = s.up[i]; h[..., i, :] = h[..., k, :] + qr(q[..., k, :], s.off[i])
        return h


def fall(b, q, x, v, w, want, seconds, ground, strong=None, rub=None, air=1.1, calm=None, lets=None, slack=None, props=None, say=False, bears=600., gives=.05):
    """b: Body; q, x, v, w: how it begins (turns, middles, speeds, turning); want(t): turns every bone would like to have towards the one it hangs on (quaternions, away from rest); ground: (point, up). strong(t): how much stronger than limp the joints still are; rub: how the ground drags, for every bone, or a rule that says it for a second. calm(t): from when on everything runs down (1/s). lets: (second, bones, wider): from then on these want nothing any more and stay as they happen to be, but their joints still give only so far, `wider` times their usual; slack(t): what is left then of all that holds them up, 1 to 0: flesh, air, and the calm at the end. props: (bones, degrees, strength 1/s2, from when on): the wings beneath her keep her trunk from rolling over further than so many degrees. bears: the soil gives way under more than so many times a bone's weight (m/s2) and stays pressed in; gives: metres it springs before that.
    -> turns, middles for every picture; the greatest push of the ground on every bone in each of them, kilonewtons"""
    h = 1 / (FPS * SUB); n = len(b.n); im, ip, ia = (1 / b.m)[:, None], (1 / b.Ip)[:, None], (1 / b.Ia)[:, None]; P0, U = A(ground[0], float), un(A(ground[1], float)); rub = np.full(n, .7) if rub is None else rub; outQ, outX, push = [q.copy()], [x.copy()], [np.zeros(n)]; grav = A((0, -G, 0.)); q, x, v, w = q.copy(), x.copy(), v.copy(), w.copy()
    def inv(i, u, a): return a * ip[i] + u * (dot(u, a) * (ia[i] - ip[i]))
    GR = [(i, b.up[i], b.head[i] - b.c[i], b.off[i] + b.head[b.up[i]] - b.c[b.up[i]], b.ax[i], b.far[i], (b.I[i] * b.w[i] ** 2)[:, None], b.z[i][:, None]) for i in b.groups]; W = b.wing; dead = np.array([5. if k.startswith(('neck', 'head')) else TAIL if k.startswith('tail') else 0. for k in b.n]); nrm = np.zeros((n, 3)); nrm[W, 1] = 1.; deep = [np.zeros(len(i)) for i, _, _ in b.spots]
    for f in range(int(round(seconds * FPS))):
        t = f / FPS; Tq = want(t).copy(); s = 1. if strong is None else strong(t); still = 0. if calm is None else calm(t); drag = rub(t) if callable(rub) else rub; soft_ = np.ones(n) if slack is None else np.where(np.isin(np.arange(n), b.wing), slack(t), 1.); calm_ = still * soft_[:, None]; thin = soft_[W][:, None] ** .5; big = np.zeros(n)
        free = np.zeros(n); free[lets[1] if lets is not None and t >= lets[0] else []] = 1; wide = 1 + free * ((lets[2] if lets is not None else 1) - 1)
        for _ in range(SUB):
            # the air on the skin, and on the rest of her
            N = qr(q[W], nrm[W]); d = x[b.mate[W]] - x[W]; open_ = np.clip(np.sqrt((d * d).sum(1)) / np.maximum(b.gap[W], .1), .08, 1.1)[:, None]; open_[b.mate[W] == W] = .7; vn = dot(v[W], N); k = .5 * 1.2 * air * thin * 1.6 * b.area[W][:, None] * open_ * np.abs(vn) * im[W]; acc = np.tile(grav, (n, 1)); acc[W] -= N * vn * k / (1 + h * k)
            if props is not None and t >= props[3]:
                i = props[0]; e3 = np.tile(np.eye(3)[:, None], (1, len(i), 1)); side, high, along = (qr(q[i], e) for e in e3); tip = np.arctan2(side @ U, high @ U); over = tip - np.clip(tip, -rad(props[1]), rad(props[1])); w[i] -= h * along * (props[2] * over + (over != 0) * 6. * (w[i] * along).sum(1))[:, None]
            v = v + h * acc; v *= 1 - h * (.02 + calm_); w *= 1 - h * (.15 + calm_); v[W] *= 1 - h * .5; v[:, 1] *= np.where(v[:, 1] > 0, 1 - h * dead, 1);      # what is thrown up of a dead neck and a dead tail sinks back soon
            x0, q0 = x, q; x = x + h * v; q = small(q, h * w)
            for i, p, ra, rp, ax, far, stiff, _z in GR:
                qi, qp = q[i], q[p]; ui, uu = qr(qi, b.u[i]), qr(qp, b.u[p])
                # the joint gives as far as it can, and wants to go back
                e = vec(qm(qc(qm(qp, Tq[i])), qi)); e = np.einsum('jab,ja->jb', ax, e); fw = far * wide[i][:, None]; over = e - np.clip(e, -fw, fw); e = e * (1 - free[i])[:, None]; X = np.stack([qr(qi, ax[:, :, k]) for k in range(3)], 1); imp = 0
                for k in range(3): c = X[:, k]; m = dot(c, inv(i, ui, c)) + dot(c, inv(p, uu, c)); imp = imp + c * (e[:, k:k + 1] / (m + 1 / (stiff * s * h * h)) + over[:, k:k + 1] / (m * 1.3 + 1 / (stiff * 60 * h * h)))
                qi, qp = small(qi, -inv(i, ui, imp)), small(qp, inv(p, uu, imp))
                # and it holds together
                a, c = qr(qi, ra), qr(qp, rp); d = x[p] + c - x[i] - a; l = np.sqrt(dot(d, d)); u = d / np.maximum(l, 1e-9); ca, cc = cr(a, u), cr(c, u); m = im[i] + im[p] + dot(ca, inv(i, ui, ca)) + dot(cc, inv(p, uu, cc)); g = u * (l / m); x[i] += g * im[i]; x[p] -= g * im[p]; q[i] = small(qi, inv(i, ui, cr(a, g))); q[p] = small(qp, -inv(p, uu, cr(c, g)))
            for (i, r0, th), hole in zip(b.spots, deep):
                hole *= 1 - h * .4 * (still < .01); r = qr(q[i], r0); low = x[i] + r - U * th[:, None]; dip = -((low - P0) @ U) - hole; k = np.where(dip > 0)[0]
                if not len(k): continue
                i = i[k]; dip = dip[k]; r = r[k] - U * th[k, None]; most = .30 * th[k] + .06; new = np.minimum(np.maximum(dip - gives, 0), np.maximum(most - hole[k], 0)); hole[k] += new; dip = dip - new; ui = qr(q[i], b.u[i]); c = cr(r, np.broadcast_to(U, r.shape)); m = im[i] + dot(c, inv(i, ui, c)); r00 = qr(q0[i], qr(qc(q[i]), r)); mv = x[i] + r - x0[i] - r00; up = mv @ U; soft = gives / (bears * b.m[i] * h * h); g = (dip / (m[:, 0] + soft) * np.where(up > 0, .12, 1.))[:, None]; big[i] = np.maximum(big[i], g[:, 0] / (h * h) / 1000)
                mv = mv - U * up[:, None]; l = np.sqrt(dot(mv, mv)); u = mv / np.maximum(l, 1e-12); c = cr(r, u); m = im[i] + dot(c, inv(i, ui, c)); gt = np.minimum(l / m, g * drag[i, None]); imp = U * g - u * gt; x[i] += imp * im[i]; q[i] = small(q[i], inv(i, ui, cr(r, imp)))
            for K in b.skin:
                i, k = K.T; d = x[k] - x[i]; l = np.sqrt(dot(d, d)); long = np.maximum(l - 1.04 * b.gap[i][:, None], 0); g = d / np.maximum(l, 1e-9) * long / (im[i] + im[k]) * .5; x[i] += g * im[i]; x[k] -= g * im[k]
            v = (x - x0) / h; w = vec(qm(q, qc(q0))) / h
            for i, p, *_, z in GR:                                                        # flesh swallows a swing
                ui, uu = qr(q[i], b.u[i]), qr(q[p], b.u[p]); d = w[p] - w[i]; l = np.sqrt(dot(d, d)); u = d / np.maximum(l, 1e-9); g = u * (l * np.minimum(z * soft_[i][:, None] * h, 1) / (dot(u, inv(i, ui, u)) + dot(u, inv(p, uu, u)))) * np.sqrt(s); w[i] += inv(i, ui, g); w[p] -= inv(p, uu, g)
            for K in b.skin: i, k = K.T; g = (v[k] - v[i]) * min(6. * h, 1) / (im[i] + im[k]); v[i] += g * im[i]; v[k] -= g * im[k]
        outQ.append(q.copy()), outX.append(x.copy()), push.append(big)
        if say and f % 12 == 0: print(f'{t:5.2f} s  lowest {((x - P0) @ U - b.t).min():5.2f}  fastest {np.linalg.norm(v, axis=1).max():5.1f} m/s  trunk {np.linalg.norm(v[:6], axis=1).mean():5.2f}  push {big.sum():7.0f} kN', flush=True)
    return A(outQ), A(outX), A(push)
