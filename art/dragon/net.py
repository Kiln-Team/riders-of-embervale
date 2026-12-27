# SPDX-License-Identifier: MIT
"""What every corner of the net belongs to: part, bone, weights, chart. One side; the other is its mirror image."""
import json
import numpy as np
from rig import A, unit
from skull import unwarp
from shape import NECK, TAIL, SPINE

TRUNK, NECK_, TAIL_, LEG, FOOT, ARM, HAND, HEAD, JAW, MOUTH = range(1, 11)
load, save = lambda p: np.load(p, allow_pickle=False), lambda p, x, t='f4': np.save(p, np.ascontiguousarray(x, t))


def neighbours(F, n):
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); return np.vstack([e, e[:, ::-1]])


def on_line(P, H):
    """Nearest place of every point on a line through H: (bone, share, distance)."""
    a, b = H[:-1], H[1:]; d = b - a; q = P[:, None] - a[None]; t = np.clip(np.einsum('pjk,jk->pj', q, d) / np.maximum(np.einsum('jk,jk->j', d, d), 1e-12), 0, 1); D = np.linalg.norm(q - t[..., None] * d[None], axis=2); i = D.argmin(1); k = np.arange(len(P)); return i, t[k, i], D[k, i]


class Net:
    def __init__(s, P, F, N, rig, lab, q):
        """lab: distance to the clay strokes of each label (shape.py): 1 trunk 2 neck 3 tail 4 leg 5 foot 6 arm 7 fingers 8 head 9 lids 10 mouth 11 jaw"""
        s.P, s.F, s.N, s.r, s.q = P, F, N, rig, q; D = lab.copy(); D[:, 0] = 9; best = D[:, [1, 2, 3, 4, 5, 6, 7, 8, 9, 11]].argmin(1); part = A([TRUNK, NECK_, TAIL_, LEG, FOOT, ARM, HAND, HEAD, HEAD, JAW])[best]
        h0, R = rig.h0, rig.R; s.loc = loc = unwarp((P - h0) @ R / (q['head_l'] / 1.9)); s.front = P[:, 2] > h0[2] - .5                                              # the head's own measure
        ang = np.degrees(np.arctan2(loc[:, 1] + .08, loc[:, 2] - .10)); s.low = ang < -q['jaw'] * .5; mouth = s.front & (lab[:, 10] < .004) & (loc[:, 2] > .22) & (np.abs(lab[:, 10]) < np.abs(np.minimum(lab[:, 8], lab[:, 11])) + .004); part[mouth & (part >= HEAD)] = MOUTH
        n = N @ R; back = s.front & (part != MOUTH) & (part >= HEAD) & (np.abs(loc[:, 0]) < .235) & (loc[:, 2] > -.05) & (loc[:, 2] < .64) & (loc[:, 1] < .0) & (loc[:, 1] > -.55) & ((n[:, 1] > .15) | (n[:, 2] > .45)); part[back] = MOUTH; print('MOUTH', int((part == MOUTH).sum()), 'corners,', int(back.sum()), 'of them behind the tongue'); s.part = part

    def bones(s):
        r, P, part = s.r, s.P, s.part; n = len(r.names); W = np.zeros((len(P), n)); at = r.at; tip = lambda k: r.tip[r.i(k)]
        def chain(mask, names, soft=.5):
            k = np.where(mask)[0]
            if not len(k): return
            H = A([at(j) for j in names] + [tip(names[-1])]); i, t, _ = on_line(P[k], H); J = A([r.i(j) for j in names]); m = len(names)
            for a, j, u in zip(k, i, t):
                if u < .5: W[a, J[j]] += .5 + u if j else 1; W[a, J[j - 1]] += (.5 - u) if j else 0
                else: W[a, J[j]] += 1.5 - u if j < m - 1 else 1; W[a, J[min(m - 1, j + 1)]] += (u - .5) if j < m - 1 else 0
        def nearest(mask, chains):
            k = np.where(mask)[0]
            if not len(k): return A([]), k
            d = np.stack([on_line(P[k], A([at(j) for j in c] + [tip(c[-1])]))[2] for c in chains], 1); return d.argmin(1), k
        chain(part == TRUNK, SPINE); chain(part == NECK_, NECK); chain(part == TAIL_, TAIL); chain(part == LEG, ['thigh_L', 'lower_leg_L', 'hind_foot_L'])
        toes = [[f'toe{k}_{j}_L' for j in (1, 2, 3)] for k in (1, 2, 3, 4)]; w, k = nearest(part == FOOT, [['hind_foot_L']] + toes)
        for c in range(5): m = np.zeros(len(P), bool); m[k[w == c]] = True; chain(m, ['hind_foot_L'] if c == 0 else ['hind_foot_L'] + toes[c - 1])
        chain(part == ARM, ['wing_arm_L', 'wing_forearm_L', 'wing_hand_L']); d = np.linalg.norm(P - r.thumb, axis=1); th = (part == ARM) & (on_line(P, A([r.thumb, tip('wing_thumb_2_L')]))[2] < .12 * s.q['arm_r']) & (P[:, 2] > r.thumb[2] + .03); W[th] = 0; chain(th, ['wing_thumb_1_L', 'wing_thumb_2_L'])
        fing = [[f'wing_finger{k}_{j}_L' for j in (1, 2, 3, 4)] for k in (1, 2, 3, 4)]; w, k = nearest(part == HAND, fing); s.finger = np.full(len(P), -1); s.toe = np.full(len(P), -1)
        for c in range(4): m = np.zeros(len(P), bool); m[k[w == c]] = True; chain(m, ['wing_hand_L'] + fing[c]); s.finger[m] = c
        w, k = nearest(part == FOOT, [['hind_foot_L']] + toes); s.toe[k] = w - 1
        up = (part == HEAD) | ((part == MOUTH) & ~s.low); W[up] = 0; W[up, r.i('head')] = 1; lo = (part == JAW) | ((part == MOUTH) & s.low); W[lo] = 0; W[lo, r.i('jaw')] = 1
        z = np.zeros(len(P), bool) | (W.sum(1) < 1e-6); W[z, r.i('spine_003')] = 1; s.W0 = W / W.sum(1, keepdims=True); return s.W0

    def reach(s):
        """How far joints blend, in metres: wide at the shoulder and the hip, narrow at the toes and the lips."""
        r = s.r; P = s.P; t = np.select([s.part == k for k in (TRUNK, NECK_, TAIL_, LEG, FOOT, ARM, HAND, HEAD, JAW, MOUTH)], [.20, .12, .10, .10, .035, .11, .05, .035, .035, .02], .1)
        for n, w, rad in (('wing_arm_L', .34, .9), ('thigh_L', .34, .9), ('lower_leg_L', .16, .4), ('wing_forearm_L', .17, .45), ('hind_foot_L', .10, .3), ('wing_hand_L', .10, .3)): d = np.linalg.norm(P - r.at(n), axis=1); t = np.maximum(t, w * np.clip(1.5 - d / rad, 0, 1))
        d = np.linalg.norm(s.loc - A((.26, -.10, .16)), axis=1); t = np.where(s.front, np.maximum(t, .10 * np.clip(1.6 - d / .22, 0, 1)), t); d = np.linalg.norm(s.loc, axis=1); return np.where(s.front | (s.part == NECK_), np.maximum(t, .12 * np.clip(1.4 - d / .45, 0, 1)), t)

    def charts(s):
        """A number per triangle: pieces that are cut out and laid flat one by one."""
        p, F, P, r = s.part, s.F, s.P, s.r; c = np.zeros(len(P), int); a, b = r.at('wing_arm_L'), r.at('wing_forearm_L'); u = (P - a) @ unit(b - a); wr = r.at('wing_hand_L'); fo = (P - b) @ unit(wr - b) / np.linalg.norm(wr - b); hp, kn = r.at('thigh_L'), r.at('lower_leg_L'); v = (P - hp) @ unit(kn - hp)
        c[p == TRUNK] = 1; c[p == NECK_] = 2; c[p == TAIL_] = 3; c[p == HEAD] = 4; c[p == JAW] = 5; up = p == MOUTH; c[up & ~s.low] = 6; c[up & s.low] = 7; arm = ((p == ARM) | (p == TRUNK)) & (u > .42) & (P[:, 0] > 1.0); c[arm] = 8; c[(p == ARM) & ~arm] = 1; c[arm & (fo > 1.0)] = 9; leg = ((p == LEG) | (p == TRUNK)) & (v > .25) & (np.linalg.norm(P - (hp + kn) / 2, axis=1) < 1.3); c[leg | ((p == LEG) & (P[:, 1] < kn[1] + .5))] = 10; c[(p == LEG) & (c == 0)] = 1; c[p == FOOT] = 11
        t = p == FOOT; c[t & (s.toe >= 0) & (np.linalg.norm(P - r.tip[r.i('hind_foot_L')], axis=1) > .30)] = 12; c[c == 12] += s.toe[c == 12]; f = p == HAND; d = np.linalg.norm(P - wr, axis=1); ln = A([np.linalg.norm(r.tip[r.i(f'wing_finger{k + 1}_4_L')] - wr) for k in range(4)])[np.maximum(s.finger, 0)]; c[f] = np.where(d[f] > .50 * ln[f], 20 + s.finger[f], np.where(d[f] > .42, 16 + s.finger[f], 9)); nk = (p == NECK_) | (p == HEAD); c[nk & (s.loc[:, 2] < -.12)] = 2; c[nk & (s.loc[:, 2] >= -.12)] = 4; x = F.shape[0]; t = np.sort(c[F], 1); fc = t[:, 1].copy(); fc[fc == 0] = 1
        e = np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); key = e[:, 0].astype(np.int64) * len(P) + e[:, 1]; o = np.argsort(key, kind='stable'); f = np.tile(np.arange(x), 3)[o]; k = key[o]; same = k[1:] == k[:-1]; A_, B_ = f[:-1][same], f[1:][same]
        for _ in range(12):                                                              # smooth the borders by majority
            n = fc.max() + 1; v = np.zeros((x, n), 'i4'); np.add.at(v, (A_, fc[B_]), 1); np.add.at(v, (B_, fc[A_]), 1); v[np.arange(x), fc] += 1; fc = v.argmax(1)
        s.pairs = np.c_[A_, B_]
        for c0 in range(1, fc.max() + 1):                                                # each chart in one piece: small islands go to their neighbours
            for _ in range(3):
                idx = np.where(fc == c0)[0]
                if not len(idx): break
                lab = np.arange(x); m = (fc[A_] == c0) & (fc[B_] == c0); a, b = A_[m], B_[m]
                while True:
                    l = np.minimum(lab[a], lab[b]); n2 = lab.copy(); np.minimum.at(n2, a, l); np.minimum.at(n2, b, l); n2 = n2[n2]
                    if (n2 == lab).all(): break
                    lab = n2
                u, ct = np.unique(lab[idx], return_counts=True); big = u[ct.argmax()]; bad = idx[lab[idx] != big]
                if not len(bad): break
                isb = np.zeros(x, bool); isb[bad] = True; best = np.full(x, -1); m1 = isb[A_] & (fc[B_] != c0); best[A_[m1]] = fc[B_[m1]]; m1 = isb[B_] & (fc[A_] != c0); best[B_[m1]] = fc[A_[m1]]; g = {}
                for i in bad: g.setdefault(lab[i], []).append(best[i])
                rep = {k: max(set(w), key=w.count) if (w := [z for z in v if z >= 0]) else c0 for k, v in g.items()}; fc[bad] = [rep[lab[i]] for i in bad]
        s.fc = fc; return fc


CHART = {1: 'trunk', 2: 'neck', 3: 'tail', 4: 'head', 5: 'jaw', 6: 'palate', 7: 'mouth floor', 8: 'arm', 9: 'hand', 10: 'leg', 11: 'foot', 12: 'toe1', 13: 'toe2', 14: 'toe3', 15: 'toe4', 16: 'finger1', 17: 'finger2', 18: 'finger3', 19: 'finger4', 20: 'finger1 end', 21: 'finger2 end', 22: 'finger3 end', 23: 'finger4 end'}
