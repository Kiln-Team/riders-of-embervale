# SPDX-License-Identifier: MIT
"""The fox's hair as sculpted masses: flat, pointed locks laid on the finished skin, each along the way the fur grows there.

dress(c, P, F): c is the clay (shapes.body), P and F its skin as meshed at rest. Every lock becomes a stiff part on the joint it grows from, so it moves with the animal."""
import numpy as np

from beast import A, V, S7, unit
import shapes

FRONT = 'shoulder_L', 'upper_arm_L', 'forearm_L', 'forefoot_L'
UP = V(0, 1, 0)


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


class Skin:
    def __init__(self, P, F):
        a, b, d = P[F[:, 0]].astype(float), P[F[:, 1]].astype(float), P[F[:, 2]].astype(float)
        if np.einsum('ij,ij->i', a, np.cross(b, d)).sum() < 0:          # turned inside out: take it the other way round
            b, d = d, b
        n = np.cross(b - a, d - a)
        self.area = np.linalg.norm(n, axis=1) / 2
        self.n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)          # each by its own length
        self.a, self.b, self.d, self.mid = a, b, d, (a + b + d) / 3

    def sow(self, rng, weight, gap, most):
        """Places spread over the part of the skin where weight(places, directions) is above 0, none nearer to another than gap."""
        w = self.area * np.clip(weight(self.mid, self.n), 0, 1)
        if w.sum() <= 0:
            return np.zeros((0, 3)), np.zeros((0, 3))
        i = rng.choice(len(w), size=most * 12, p=w / w.sum())
        u, v = rng.random(len(i)), rng.random(len(i))
        over = u + v > 1
        u[over], v[over] = 1 - u[over], 1 - v[over]
        pts = self.a[i] + (self.b[i] - self.a[i]) * u[:, None] + (self.d[i] - self.a[i]) * v[:, None]
        kept, cell = [], {}
        for k, p in enumerate(pts):
            key = tuple((p // gap).astype(int))
            if any(np.linalg.norm(pts[j] - p) < gap for dx in (-1, 0, 1) for dy in (-1, 0, 1) for dz in (-1, 0, 1) for j in cell.get((key[0] + dx, key[1] + dy, key[2] + dz), ())):
                continue
            cell.setdefault(key, []).append(k)
            kept.append(k)
            if len(kept) >= most:
                break
        return pts[kept], self.n[i[kept]]


def along_line(p, line):
    """For each place [n, 3]: how far from the line, and where on it (0 to 1)."""
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    best, at = np.full(len(p), 1e9), np.zeros(len(p))
    for a, b, l0, l1 in zip(line[:-1], line[1:], L[:-1], L[1:]):
        t = np.clip(((p - a) @ (b - a)) / max((b - a) @ (b - a), 1e-9), 0, 1)
        d = np.linalg.norm(p - a - t[:, None] * (b - a), axis=1)
        m = d < best
        best, at = np.where(m, d, best), np.where(m, (l0 + t * (l1 - l0)) / L[-1], at)
    return best, at


def lock(c, p, n, way, length, width, on, lift=.12, droop=.03, lay=True):
    """One lock: broad at a third, pointed, flat against the skin. way: where it grows to; lay: keep to the skin's plane."""
    t = way - n * (way @ n) if lay else way
    if np.linalg.norm(t) < 1e-3:
        return
    t = unit(t)
    width, lift = width * 1.30, lift * .45
    r = width / 2 / 2.5
    s = unit(np.cross(n, t))                                                            # across the lock
    k = np.sin(p[0] * 173.0 + p[1] * 311.0 + p[2] * 97.0)                               # its own bend, the same every time
    amp = length * .075 * k

    def at(f, side, out=0.0):
        return p + t * length * f + s * side + n * (lift * length * f + r * (.7 * min(f * 2, 1.0)) + out) - UP * droop * length * f * f

    c.horn('lock', [p - n * r * 1.6 - t * length * .10, at(.34, amp), at(.70, -amp * .4), at(1.0, amp * .5)], [(0, r * .55), (.28, r), (.66, r * .66), (1, r * .05)], on, 11, 7, kind='fur', side=False, flat=2.3, up=tuple(n))
    for e, far in ((-1, .80 + .10 * k), (1, .94 - .08 * k)):                            # two finer points beside it: a tuft, not a feather
        c.horn('lock', [at(.06, e * width * .14, -r * .9), at(.40, e * width * .34 + amp, -r * .5), at(far, e * width * (.44 + .14 * k * e) + amp * .2, -r * .3)],
               [(0, r * .32), (.34, r * .58), (1, r * .04)], on, 9, 6, kind='fur', side=False, flat=2.0, up=tuple(n))


def dress(c, P, F, seed=17):
    r, q = c.rig, c.q
    rng = np.random.default_rng(seed)
    skin = Skin(P, F)
    H, L, hy, hz = c.H, c.L, c.hy, c.hz
    head = r.head[r.i('head')]
    at = lambda name: r.head[r.i(name)]
    seat = r.seat
    top, low = r.top, r.low
    X = A(q['trunk'], float)
    neck_line = np.array([at(S7[-1])] + [at(k) for k in r.neck] + [head])
    tail_line = np.array([at(k) for k in r.tail] + [r.tip[r.i(r.tail[-1])]])
    in_head = lambda p: np.stack([p[:, 0] / L, (p - head) @ hy / L, (p - head) @ hz / L], 1)
    near = lambda z: S7[int(np.argmin([abs(at(k)[2] - z) for k in S7]))]
    nearest = lambda names, p: min(names, key=lambda k: float(np.linalg.norm(p - (r.head[r.i(k)] + r.tip[r.i(k)]) / 2)))
    sided = lambda name, p: name if p[0] >= 0 else name[:-2] + '_R'
    saddle = lambda p: (np.abs(p[:, 2] - seat[2]) < .46) & (p[:, 1] > np.interp(p[:, 2], X[:, 0], (X[:, 1] + X[:, 2]) / 2) - .12)
    count = {}

    def grow(name, weight, gap, most, make):
        pts, ns = skin.sow(rng, weight, gap, most)
        for p, n in zip(pts, ns):
            make(p, n)
        count[name] = len(pts)

    jit = lambda s=.12: rng.normal(0, s, 3)

    # ---- the tail: long hair all round, three deep, longest in the middle, a brush at the end
    td = lambda f: unit(np.array([np.interp(min(f + .08, 1) * (len(tail_line) - 1), np.arange(len(tail_line)), tail_line[:, i]) - np.interp(max(f - .06, 0) * (len(tail_line) - 1), np.arange(len(tail_line)), tail_line[:, i]) for i in range(3)]))
    rad = lambda f: np.interp(f, [t for t, *_ in q['tail_r']], [v[0] for _, *v in q['tail_r']])

    def on_tail(p, n):
        d, f = along_line(p, tail_line)
        return ((d < rad(f) * 1.45 + .03) & (p[:, 2] < X[0, 0] - .02)).astype(float)

    def tail_lock(p, n, scale, lift):
        _, f = along_line(p[None], tail_line)
        f = float(f[0])
        ln = float(np.interp(f, [0, .15, .45, .75, .92, 1], [.20, .34, .50, .46, .34, .24])) * scale * rng.uniform(.75, 1.2)
        lock(c, p, n, td(f) + jit(.16), ln, .085 * scale * rng.uniform(.8, 1.2), r.tail[min(int(f * len(r.tail)), len(r.tail) - 1)], lift * rng.uniform(.5, 1.5), .08)

    grow('tail under', on_tail, .085, 250, lambda p, n: tail_lock(p, n, 1.0, .10))
    grow('tail over', on_tail, .110, 140, lambda p, n: tail_lock(p + n * .030, n, .85, .20))
    end = tail_line[-1]
    for _ in range(26):
        d = unit(td(1.0) + jit(.34))
        lock(c, end - td(1.0) * rng.uniform(.05, .22) + jit(.025), unit(np.cross(d, V(1, 0, 0))), d, rng.uniform(.18, .34), .055, r.tail[-1], 0, .10, lay=False)

    # ---- the reed mane: clumps of long narrow blades from the crown to the withers, standing and swept back
    crest = [H(0, .205, .24), H(0, .210, .08)]
    crest += [V(0, p[1], p[2]) for p in neck_line[::-1][1:-1]] + [V(0, top(z_), z_) for z_ in (.82, .66, .54)]
    lift_of = [0, 0] + [float(np.interp(i / max(len(neck_line) - 3, 1), [0, .5, 1], [q['neck_r'][2][1], q['neck_r'][1][1], q['neck_r'][0][1]])) * .78 for i in range(len(neck_line) - 2)] + [-.04] * 3
    line = np.array([p + V(0, h, 0) for p, h in zip(crest, lift_of)])
    joints = ['head', 'head'] + [nearest(r.neck, p) for p in neck_line[::-1][1:-1]] + [near(z_) for z_ in (.82, .66, .54)]
    for k in range(34):
        f = k / 33.0
        i = min(int(f * (len(line) - 1)), len(line) - 2)
        u = f * (len(line) - 1) - i
        o = line[i] * (1 - u) + line[i + 1] * u
        ln = float(np.interp(f, [0, .12, .42, .72, 1.0], [.20, .40, .60, .48, .24]))
        for side in (-1, 0, 1):
            for _ in range(2):
                p = o + V(side * .040 + rng.uniform(-.016, .016), -.05 - abs(side) * .025, rng.uniform(-.035, .035))
                d = unit(V(side * .15 + rng.normal(0, .030), .56 - .10 * abs(side) + rng.normal(0, .050), -.83 + rng.normal(0, .045)))
                l = ln * rng.uniform(.62, 1.15) * (1 - .18 * abs(side))
                c.horn('reed', [p, p + d * l * .48, p + d * l * .80 + V(0, -.04 * l, -.07 * l), p + d * l * .97 + V(0, -.17 * l, -.13 * l)], [(0, .0150), (.35, .0165), (.75, .0095), (1, .0008)], joints[i], 12, 7, kind='fur', side=False, flat=3.0, up=(0, .8, .6))

    # ---- the ruff of the cheeks: locks from below the eye back to the jaw's angle, out and down
    def cheek(p, n):
        h = in_head(p)
        return (ramp(h[:, 2], .02, .10) * ramp(-h[:, 2], -.47, -.40) * ramp(-h[:, 1], -.02, .05) * ramp(np.abs(h[:, 0]), .10, .16) * (np.linalg.norm(p - head, axis=1) < L * .75) * (h[:, 1] > -.34)).astype(float)

    def cheek_lock(p, n):
        h = in_head(p[None])[0]
        way = -hz * .90 + V(np.sign(p[0]) * 1.15, 0, 0) - hy * (.32 + .9 * ramp(-h[1], .02, .20)) + jit(.09)
        lock(c, p, n, way, (.13 + .18 * ramp(.40 - h[2], 0, .28)) * rng.uniform(.75, 1.2), .044 * rng.uniform(.8, 1.2), 'head', .36, .04, lay=False)

    grow('cheeks', cheek, .040, 200, cheek_lock)

    # ---- the neck's ruff and the bib down the breast
    def neck(p, n):
        d, f = along_line(p, neck_line)
        h = in_head(p)
        return ((d < .40) & (p[:, 2] > .86) & (h[:, 2] < .08) & ~saddle(p) & (p[:, 1] > low(1.0) - .1)).astype(float) * ramp(-n[:, 1], -.92, -.55)

    def neck_lock(p, n):
        under = ramp(-n[1], -.2, .6)
        way = V(np.sign(p[0]) * .10, -.62 - .30 * under, -.72 + .25 * under) + jit(.12)
        lock(c, p, n, way, (.15 + .10 * under) * rng.uniform(.75, 1.25), .062 * rng.uniform(.8, 1.2), nearest(list(r.neck) + [S7[-1]], p), .10, .05)

    grow('neck', neck, .086, 220, neck_lock)

    def bib(p, n):
        mid = np.interp(p[:, 2], X[:, 0], (X[:, 1] + X[:, 2]) / 2)
        return ((p[:, 2] > .66) & (p[:, 2] < 1.30) & (np.abs(p[:, 0]) < .21) & (p[:, 1] < mid + .12) & (p[:, 1] > low(.8) - .08)).astype(float) * ramp(n @ unit(V(0, -.45, .9)), .10, .45)

    grow('bib', bib, .074, 100, lambda p, n: lock(c, p, n, V(0, -.90, -.45) + jit(.14), rng.uniform(.14, .30), .060 * rng.uniform(.8, 1.2), near(p[2]), .13, .08))

    # ---- short tufts where the back, the flank and the belly break the line
    back = lambda p, n: (ramp(n[:, 1], .35, .70) * (p[:, 2] > X[0, 0] + .05) * (p[:, 2] < .42) * ~saddle(p) * (p[:, 1] > np.interp(p[:, 2], X[:, 0], X[:, 1]) - .14))
    grow('back', back, .075, 110, lambda p, n: lock(c, p, n, V(0, -.20, -1) + jit(.14), rng.uniform(.07, .13), .046, near(p[2]), .16, .0))
    belly = lambda p, n: ramp(-n[:, 1], .45, .80) * (p[:, 2] > -.55) * (p[:, 2] < .62) * (np.abs(p[:, 0]) < .20) * (p[:, 1] > low(0) - .18)
    grow('belly', belly, .075, 80, lambda p, n: lock(c, p, n, V(0, -.35, -1) + jit(.14), rng.uniform(.09, .16), .042, near(p[2]), .10, .10))

    # ---- short hair lying close: shoulder, flank and thigh
    flank = lambda p, n: ramp(np.abs(n[:, 0]), .45, .75) * (p[:, 2] > -1.0) * (p[:, 2] < 1.0) * ~saddle(p) * (p[:, 1] > np.interp(p[:, 2], X[:, 0], X[:, 2]) - .02)
    grow('flank', flank, .066, 330, lambda p, n: lock(c, p - n * .013, n, V(0, -.42 if p[2] > .3 or p[2] < -.55 else -.18, -1) + jit(.07), rng.uniform(.16, .25), .046, near(p[2]) if abs(p[0]) < .18 else (sided('upper_arm_L', p) if p[2] > 0 else sided('thigh_L', p)), .02, .0))

    # ---- the upper legs: short hair running down, thinning out
    for s in 'LR':
        for nm, a_, b_, reach in (('forearm_', at('forearm_' + s), at('forefoot_' + s), .46), ('lower_leg_', at('lower_leg_' + s), at('hind_foot_' + s), .52)):
            def shank(p, n, a_=a_, b_=b_, reach=reach):
                d, f = along_line(p, np.array([a_, b_]))
                return ((d < .14) & (f < reach)).astype(float) * (1 - .75 * ramp(f, reach * .45, reach))
            grow(nm + s, shank, .040, 70, lambda p, n, nm=nm, s=s, a_=a_, b_=b_: lock(c, p - n * .006, n, unit(b_ - a_) + jit(.05), rng.uniform(.07, .12), .026, nm + s, .04, .0))

    # ---- the paws: short hair forward over the toes
    for s in 'LR':
        x = 1 if s == 'L' else -1
        for ball_, tips, on in ((A(q['fore'][3], float), A(q['fore'][4], float), 'f_toe_'), (A(q['hind'][3], float), A(q['hind'][4], float), 'r_toe_')):
            a_, b_ = ball_ * V(x, 1, 1), tips * V(x, 1, 1)

            def toe(p, n, a_=a_, b_=b_):
                d, f = along_line(p, np.array([a_ + V(0, .09, -.03), a_ + V(0, .02, .02), b_]))
                return ((d < .14) & (f < .90) & ((f < .55) | (p[:, 1] > a_[1] + .052)) & (p[:, 1] > .040) & (p[:, 1] < a_[1] + .11)).astype(float) * ramp(n[:, 1], -.20, .35)
            grow(on + s, toe, .033, 70, lambda p, n, s=s, on=on, a_=a_, b_=b_: lock(c, p - n * .008, n, unit(b_ - a_) + V(0, -.22, 0) + jit(.03), rng.uniform(.045, .070), .020, on + s, .0, .0))

    # ---- a fringe down the back of the lower legs
    for s in 'LR':
        for nm, a_, b_ in (('forearm_', at('forearm_' + s), at('forefoot_' + s)), ('hind_foot_', at('hind_foot_' + s), A(q['hind'][3], float) * V(1 if s == 'L' else -1, 1, 1))):
            def back_of(p, n, a_=a_, b_=b_):
                d, f = along_line(p, np.array([a_, b_]))
                return ((d < .12) & (f > .04) & (f < .93)).astype(float) * ramp(-n[:, 2], .35, .80)
            grow('fringe ' + nm + s, back_of, .034, 34, lambda p, n, nm=nm, s=s, a_=a_, b_=b_: lock(c, p - n * .004, n, unit(b_ - a_) + V(0, 0, -.16) + jit(.05), rng.uniform(.06, .11), .022, nm + s, .10, .0))

    # ---- feathers at the elbows, trousers on the haunches
    for s in 'LR':
        x = 1 if s == 'L' else -1
        e, sh, kn, hip = at('forearm_' + s), at('upper_arm_' + s), at('lower_leg_' + s), at('thigh_' + s)

        def elbow(p, n, e=e, sh=sh):
            d, f = along_line(p, np.array([sh, e, e + V(0, -.12, -.01)]))
            return ((d < .19) & (p[:, 1] < e[1] + .20) & (p[:, 1] > e[1] - .07)).astype(float) * ramp(-n[:, 2], .10, .55)

        grow('elbow ' + s, elbow, .048, 34, lambda p, n, s=s, x=x: lock(c, p, n, V(x * .06, -.70, -.72) + jit(.12), rng.uniform(.11, .21), .040, 'upper_arm_' + s if p[1] > e[1] else 'forearm_' + s, .22, .08))

        def haunch(p, n, hip=hip, kn=kn, x=x):
            d, f = along_line(p, np.array([hip + V(0, .10, -.18), hip + V(0, -.16, -.16), kn + V(0, .02, -.08)]))
            return ((d < .22) & (p[:, 0] * x > .02)).astype(float) * ramp(-n[:, 2], .15, .60)

        grow('haunch ' + s, haunch, .055, 70, lambda p, n, s=s, x=x: lock(c, p, n, V(x * .05, -.80, -.60) + jit(.12), rng.uniform(.13, .26), .042 * rng.uniform(.8, 1.2), 'thigh_' + s, .08, .06))

    # ---- hair in the ears: long pale locks from the inner edge of the foot, out across the cup
    e = q['ear']
    o, t = H(*e['base']), H(*e['tip'])
    o = shapes.ear_low(o, t)
    Xe = unit(t - o)
    face = unit(V(e['out'], 0, 0) + hz * np.sqrt(1 - e['out'] ** 2) + hy * .02)
    Z = unit(face - Xe * (face @ Xe))
    S = unit(np.cross(Xe, Z))
    S = S if S[0] > 0 else -S                                                                       # towards the outer edge of the left ear
    long, wide = np.linalg.norm(t - o), e['wide'] * L
    deep, root, topv, point = e['deep'] * L, e['root'], e['top'], e['point']

    def cup(v, u):                                                              # the inside of the left ear: v from foot to tip, u from edge to edge along S
        w = shapes.ear_width(v, wide, root, topv, point)
        dd = deep * (1 - .65 * v) * min(1, w / wide * 1.3)
        return o + Xe * long * v - Z * deep * .25 * np.sin(v * np.pi) * v + S * u * w - Z * dd * (1 - u * u) + Z * .016

    for x in (1, -1):
        M = V(x, 1, 1)
        for k in range(40):                                                     # long pale strands from the inner edge of the foot, sweeping up and across the cup
            foot = k >= 35
            v0 = rng.uniform(.14, .19) if foot else rng.uniform(.15, .48)
            u0 = rng.uniform(-.7, .5) if foot else -rng.uniform(.82, .98)
            du = rng.uniform(-.15, .25) if foot else rng.uniform(.28, .72)
            dv = rng.uniform(.10, .21) * (1 - .35 * v0)
            path = [cup(v0, u0), cup(v0 + dv * .30, u0 + du * .55) + Z * .018, cup(v0 + dv * .72, min(u0 + du * .88, .8)) + Z * .020, cup(v0 + dv, min(u0 + du, .8)) + Z * .008]
            c.horn('tuft', [p * M for p in path], [(0, .0003), (.28, .0035 if foot else .0055), (.7, .0022 if foot else .0028), (1, .0004)], 'ear_L' if x > 0 else 'ear_R', 12, 6, kind='fur', side=False, flat=2.2, up=tuple(Z * M))
        for k in range(14):                                                     # fur over the lower edge of the foot, so that the ear has no cut line
            v0, u0 = rng.uniform(.06, .22), rng.uniform(.70, 1.0)
            path = [cup(v0 + .07, u0 * .86) - Z * .012, cup(v0, u0 * .99) - Z * .010, cup(max(v0 - .08, 0), u0 * 1.06) - Z * .022]
            c.horn('tuft', [p * M for p in path], [(0, .0004), (.40, .0068), (1, .0003)], 'ear_L' if x > 0 else 'ear_R', 10, 6, kind='fur', side=False, flat=2.4, up=tuple(Z * M))
        for k in range(12):                                                     # fine fur low on the back of the ear, running out of the head's
            v0, u0 = rng.uniform(.05, .17), rng.uniform(-.8, .8)
            path = [cup(v0 + .19 * t, u0 * (1 - .1 * t)) - Z * (.038 + .003 * t) for t in (0, .5, 1.0)]
            c.horn('tuft', [p * M for p in path], [(0, .0004), (.35, .0044), (1, .0003)], 'ear_L' if x > 0 else 'ear_R', 8, 6, kind='fur', side=False, flat=2.8, up=tuple(Z * M))
    return count
