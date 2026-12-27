# SPDX-License-Identifier: MIT
"""python3 hind_film.py <out dir> <camera: player | behind | side | croup> <first> <end> [width=854] [step=1] [legs: new | old]: one flight that has everything the hind legs do in it, 30 frames a second. Frames that are there are kept.

Played from the finished files alone, models/pegasus-air-clips.glb and models/pegasus-hind-clips.glb, as the graph plays them: the looks with their fades and their blends by turn and climb, the hind legs over them with the same states and fades but the numbers of their own that come late (Late),
and the lean as the mod orders it, from models/flight.json. The rider's poses come from the scratch folder."""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import blend
import flight_film as film
import fly
import hind
import link
import steer
import swoop
from look import figure, glbz, raster, scene

R, MODELS, DT = fly.R, fly.horsekit.MODELS, 1 / 60
# seconds, look, turn, climb. A look with a + is shown at once, whatever the wings do, and then goes over into the next line's.
PLAN = ((0, 'glide', 0, 0), (4.2, 'flap', 0, 0), (7.6, 'flap_hard', 0, 0), (11.6, 'flap', 0, 1), (16.0, 'flap', 0, .2), (17.0, 'glide', 0, 0), (18.6, 'glide', -1, 0), (21.6, 'glide', 1, 0), (24.4, 'glide', -.9, 0), (26.4, 'glide', 0, 0), (27.6, 'glide', 0, -.9), (28.8, 'stoop', 0, -1), (31.8, 'glide', 0, .15),
        (35.0, '+surge_up', 0, .5), (35.85, 'flap', 0, .4), (38.0, 'glide', 0, 0), (39.6, '+roll_right', 0, 0), (40.4, 'glide', 0, 0), (43.0, 'brake', 0, 0), (44.6, 'hover', 0, 0), (49.0, 'hover', .8, 0), (51.0, 'hover', 0, 0))
END = 52.5
TWICE = hind.TWICE


class Late:
    """The numbers for the hind legs, as src/HindLegs.cs steps them: what `turn` and `climb` are, but a moment later, and swinging a little past them, as something heavy does that hangs from the croup. The faster the body goes over, the further the legs stay behind at first."""
    def __init__(self, up=hind.UP):
        self.up = up; self.x, self.v, self.was = dict(turn=0., climb=0.), dict(turn=0., climb=0.), None

    def step(self, turn, climb, dt):
        now = dict(turn=turn, climb=climb); was = self.was or now; self.was = now
        for k, q in hind.LATE.items():
            w, z, behind = q.values(); goal = now[k] - behind * (now[k] - was[k]) / dt
            for _ in range(4):
                if k == 'climb' and self.up:                        # out of a dive
                    x = self.x[k]; m = min(max(-x / self.up['over'], 0.), 1.) if goal > x else 0.; w, z = (q[c] + (self.up[c] - q[c]) * m for c in ('spring', 'damping'))
                h = dt / 4; self.v[k] = (self.v[k] + h * w * w * (goal - self.x[k])) / (1 + 2 * z * w * h + w * w * h * h); self.x[k] += h * self.v[k]
            self.x[k] = min(max(self.x[k], -hind.FAR), hind.FAR)
        return self.x['turn'], self.x['climb']


class Player:
    """The two files of clips as the graph plays them."""

    def __init__(self, looks, legs=None):
        self.rig = fly.rig(); self.names = self.rig.names; self.k = {n: i for i, n in enumerate(self.names)}; self.inv = np.linalg.inv(np.stack([self.rig.rest[n] for n in self.names])); doc = json.load(open(os.path.join(MODELS, 'flight.json'), encoding='utf-8')); self.doc = doc
        a = glbz.Clips(os.path.join(MODELS, 'pegasus-air-clips.glb')); nodes = [n.get('name') for n in a.J['nodes']]; self.par = [self.k.get(nodes[a.par[nodes.index(n)]], -1) if a.par[nodes.index(n)] >= 0 else -1 for n in self.names]; self.order, todo = [], list(range(len(self.names)))
        while todo:
            now = [j for j in todo if self.par[j] < 0 or self.par[j] in self.order]; self.order += now; todo = [j for j in todo if j not in now]
        self.base, self.legs = {}, {}; self.LK = [self.k[j] for j in hind.JOINTS]; need = {c for s in looks for c in self.places(s).values()}
        for n in need:
            self.base[n] = self.read(a, n, self.names)
        if legs is not False:
            b = glbz.Clips(legs or os.path.join(MODELS, 'pegasus-hind-clips.glb'))
            for n in need:
                if hind.NAME + n in b.an:
                    self.legs[n] = self.read(b, hind.NAME + n, hind.JOINTS)

    def read(self, f, clip, joints):
        nodes = {n.get('name'): i for i, n in enumerate(f.J['nodes'])}; X = [f.track(clip, nodes[j]) for j in joints]; T, Q = (np.stack([x[k] for x in X], 1) for k in (0, 1)); return T, Q

    @staticmethod
    def places(state):
        s = TWICE.get(state, state)
        return link.grid(s)[2] if s in fly.STATES or s in link.LINKS else {(0, 0): s}

    @staticmethod
    def frame(c, t, loop):
        T, Q = c; n = len(T) - 1; f = (t * fly.FPS) % n if loop else min(max(t * fly.FPS, 0.), n - 1e-6); i = int(f); return blend.fade((T[i], Q[i]), (T[i + 1], Q[i + 1]), f - i)

    def mixed(self, clips, state, t, turn, climb, far=1.):
        """A blend by the turn over blends by the climb, its outer places at `far`."""
        P = self.places(state); loop = state in fly.STATES; X, Y = (sorted({p[i] for p in P}) for i in (0, 1)); N = lambda x, y: self.frame(clips[P[x, y]], t, loop)

        def two(row, v):
            v = min(max(v / far, row[0]), row[-1])
            if len(row) < 2:
                return row[0], row[0], 0.
            i = min(int(np.searchsorted(row, v, 'right')) - 1, len(row) - 2); return row[i], row[i + 1], (v - row[i]) / (row[i + 1] - row[i])
        a, b, w = two(X, turn); c, d, u = two(Y, climb); side = lambda x: blend.fade(N(x, c), N(x, d), u) if u > 0 else N(x, c); return blend.fade(side(a), side(b), w) if w > 0 else side(a)

    def lean(self, state, t, turn, climb):
        """Nose up and roll to the right that the mod orders in this look."""
        s = TWICE.get(state, state)
        if s in fly.STATES:
            c = self.doc['states'][s]['clips']; at = lambda x, y: next(q for q in c.values() if (q['turn'], q['climb']) == (x, y)); up = [at(0, y)['noseUp'] if any((q['turn'], q['climb']) == (0, y) for q in c.values()) else at(0, 0)['noseUp'] for y in (-1, 0, 1)]
            return float(np.interp(climb, (-1, 0, 1), up)), min(max(turn, -1), 1) * self.doc['states'][s]['bankAtTurn1']
        if s in link.LINKS:
            q = self.doc['links'][s]; a, b = self.lean(q['from'], t, turn, climb), self.lean(q['into'], t, turn, climb); w = float(np.interp(t, *zip(*q['leanAt']))); return a[0] + (b[0] - a[0]) * w, a[1] + (b[1] - a[1]) * w
        g = self.lean('glide', t, turn, climb); return g if s in swoop.ROLLS else (0., 0.)

    def pose(self, q, legs=True):
        """{joint: move from the bind pose}, the lean of the whole animal in `root`."""
        P = nose = L = None
        for state, t, w in q['shown']:                             # what is still fading, the oldest first, and the look itself
            p = self.mixed(self.base, state, t, q['turn'], q['climb']); n = self.lean(state, t, q['turn'], q['climb']); P = p if P is None else blend.fade(P, p, w); nose = n if nose is None else tuple(a + (b - a) * w for a, b in zip(nose, n))
        if legs and self.legs:
            P = (P[0].copy(), P[1].copy())
            for state, t, w in q['legs_shown']:
                p = self.mixed(self.legs, state, t, *q['legs'], far=hind.FAR); L = p if L is None else blend.fade(L, p, w)
            P[0][self.LK], P[1][self.LK] = L
        M = np.zeros((len(self.par), 4, 4)); M[:, :3, :3] = blend.mats(P[1]); M[:, :3, 3] = P[0]; M[:, 3, 3] = 1; W = np.empty_like(M)
        for j in self.order:
            W[j] = M[j] if self.par[j] < 0 else W[self.par[j]] @ M[j]
        T = R.about(R.PIVOT, R.euler(nose[0], 0., nose[1] + q['rolled'])); T[1, 3] += 0.; return dict(zip(self.names, T @ (W @ self.inv))), T


def flight(up=hind.UP, slow=hind.FADE):
    """Step by step at 60 a second: which looks at which time, the numbers, speed, height, heading. up, slow: how the legs come out of a dive, and the looks they take longer into than the body."""
    out, v, d, rein = [], dict(turn=0., nose=0.), dict(turn=0., nose=0.), dict(turn=0., nose=0.); state, t0 = PLAN[0][1], 0.; past, behind = [], []; yaw = high = path = 0.; speed = 14.; late = Late(up); asked = -1
    for i in range(round(END * 60) + 1):
        t = i * DT; k = max(j for j, p in enumerate(PLAN) if p[0] <= t + 1e-9); want = PLAN[k]
        for c, goal in (('turn', want[2]), ('nose', want[3] * fly.PITCH[1 if want[3] > 0 else -1])):
            w = steer.SPRING['turn' if c == 'turn' else 'climb']; rein[c] += DT * steer.REIN * (goal - rein[c]); d[c] += DT * (w * w * (rein[c] - v[c]) - 2 * w * d[c]); v[c] += DT * d[c]
        climb = steer.climb_of(v['nose']); since = t - t0; go = None
        if want[1][0] == '+':
            if asked != k:
                asked, go = k, want[1][1:]
        elif state in TWICE or state in link.LINKS or state in swoop.ROLLS:
            goal = link.step(TWICE.get(state, state), want[1]) if state not in swoop.ROLLS else want[1]
            if since >= (swoop.ROUND if state in swoop.ROLLS else link.leave(TWICE.get(state, state), goal)) - 1e-6:
                go = goal
        else:
            goal = link.step(state, want[1])
            if goal != state and ('brake' in (state, goal) or state in ('glide', 'stoop') or steer.LEAVE[0] <= steer.beat(since, state) <= steer.LEAVE[1]):
                go = goal
        if go:
            past.append((state, t0, t)); behind.append((state, t0, t)); state, t0 = go, t
        fade = steer.FADE[TWICE.get(state, state)]; w = min((t - t0) / fade, 1.) if past else 1.; shown = [(state, t - t0, w)]; past = past[-1:] if w < 1 else []
        shown = [(s, t - a, 1.) for s, a, _ in past] + shown; turned = 0.
        w = min((t - t0) / slow.get(state, fade), 1.) if behind else 1.; behind = behind[-1:] if w < 1 else []; legs_shown = [(s, t - a, 1.) for s, a, _ in behind] + [(state, t - t0, w)]
        if state in swoop.ROLLS:
            p = min((t - t0) / swoop.ROUND, 1.); turned = swoop.ROLLS[state] * 360. * p**3 * (p * (6 * p - 15) + 10)
        bank = math.radians(steer.BANK.get(TWICE.get(state, state), 44.) * v['turn']); at = link.LINKS[TWICE.get(state, state)]['b'] if TWICE.get(state, state) in link.LINKS else state; goal = dict(flap=22., glide=15., flap_hard=31., brake=2.5, hover=0., stoop=42.).get(at, 15.) + (at not in ('hover', 'brake')) * (5 * max(-climb, 0) - 2.5 * max(climb, 0))
        speed += (goal - speed) * DT * .8; up = (24 if at != 'glide' else 12) * max(climb, 0) - 34 * max(-climb, 0) - (2.5 if at == 'glide' else 0); path += (up - path) * DT * 3; yaw += DT * (math.radians(90.) * v['turn'] if at == 'hover' else 9.81 * math.tan(bank) / max(speed, 5)); high += DT * speed * math.sin(math.radians(path))
        out.append(dict(t=t, state=state, t0=t0, shown=shown, legs_shown=legs_shown, turn=v['turn'], climb=climb, legs=late.step(v['turn'], climb, DT), yaw=yaw, path=path, x=np.zeros(2) if not out else out[-1]['x'] + DT * speed * math.cos(math.radians(path)) * np.array([-math.sin(yaw), math.cos(yaw)]), high=high, speed=speed, rolled=turned))
    return seen(film.follow(out))


def seen(F):
    """Where the player's own camera stands, Flight Feel Full, out of src/SaddlePolicy.cs (CameraBounds, 55 degrees), src/AirCamera.cs and the game's 65 degrees from top to bottom: 7.8 m from a point over the horse's feet that runs
    ahead of it with the speed. It looks where one flies, six degrees down when level (Wings.LevelLook). Left out: the short pushes with a beat, and the tremble in the dive."""
    rows = np.array(((0, -1, 0), (8, -.4, 0), (14, 0, 0), (17, 0, 0), (24, .9, 6), (29, 1.7, 9.6), (31, 2, 11), (38, 3, 14.5), (45, 3.6, 17))); now = None
    for a, b in zip(F, F[1:] + F[-1:]):
        c, s, p = math.cos(a['yaw']), math.sin(a['yaw']), math.radians(a['path']); L = min(.15 * a['speed'], 4.8)
        want = np.array([-s * math.cos(p) * L, math.sin(p) * L, c * math.cos(p) * L, *(np.interp(a['speed'], rows[:, 0], rows[:, i]) for i in (1, 2)), max(-8., min(8., 6.5 / 90 * math.degrees(b['yaw'] - a['yaw']) / DT))])
        if now is None:
            now, way = want.copy(), np.zeros(6)
        w = 4.7 / np.array([.8, .8, .8, .8, .8, .35]); way += DT * (w * w * (want - now) - 2 * w * way); now = now + DT * way; a['seen'] = (now[0] * c + now[2] * s, now[1], -now[0] * s + now[2] * c, *now[3:])
    return F


class Rider(film.Rider):
    """Sits as the clip that weighs most; the poses are only looked at here."""

    def __init__(self):
        import seat
        self.par = seat.body().par; self.clips = {}; z = os.path.join(fly.KEEP, '%s.rider.npz'); self.file = lambda n: z % n

    def of(self, state, turn, climb):
        P = Player.places(state); X, Y = (sorted({p[i] for p in P}) for i in (0, 1)); near = lambda row, v: min(row, key=lambda x: abs(x - v)); a, b = near(X, turn), near(Y, climb)
        for n in (P[a, b], P[a, 0], P[0, 0], 'glide'):
            if os.path.exists(self.file(n)):
                return n

    def pose(self, q):
        P = None
        for state, t, w in q['shown']:
            n = self.of(state, q['turn'], q['climb']); c = self.clips.get(n) or self.clips.setdefault(n, self.local(np.load(self.file(n))['W'].astype(float))); p = Player.frame(c, t, state in fly.STATES); P = p if P is None else blend.fade(P, p, w)
        L = np.zeros((len(self.par), 4, 4)); L[:, :3, :3] = blend.mats(P[1]); L[:, :3, 3] = P[0]; L[:, 3, 3] = 1; W = np.empty_like(L)
        for j, p in enumerate(self.par):
            W[j] = L[j] if p < 0 else W[p] @ L[j]
        return W


class Show(film.Show):
    def __init__(self, legs=None, F=None):
        self.F = F or flight(); self.p = Player({s for q in self.F for s, _, _ in q['shown']}, legs); self.r = Rider(); self.f = figure.Figure(); self.land = film.country(); self.mean = self.land.mean((0, 1)); self.deep, self.grass = 95., None

    def draw(self, i, camera, w, rider=True):
        q = self.F[i]; m, T = self.p.pose(q); prims = scene.horse(m, lod=0 if w > 700 else 1) + (self.f.draw(self.r.pose(q), T, q['t'], film.airy(q), -9 * q['turn']) if rider else []); yaw, path, _ = q['cam']; off = yaw - q['yaw']; B = blend.R; turn = B.Ry(-math.degrees(off)); go = turn @ B.Rx(-path)
        h, up = w * 9 // 16 // 2 * 2, (0, 1, 0)
        if camera == 'player':                                     # the player's own
            x, y, z, back, opens, tilt = q['seen']; to = np.array([x, 1.65 + y, z]); go = turn @ B.Rx(6. - path / .62); eye = to - go @ np.array([0, 0, 7.8 + back]); lens = 36 * h / 2 / w / math.tan(math.radians((65 + opens) / 2)); up = turn @ np.array([-math.sin(math.radians(tilt)), math.cos(math.radians(tilt)), 0])
        elif camera == 'behind':                                   # higher and a little beside it
            eye, to, lens = np.array([0, 2.25, .4]) + go @ np.array([.55, 1.45, -8.3]), np.array([0, 2.1, .4]) + go @ np.array([0, .0, 3.]), 25
        elif camera == 'side':                                     # goes along beside it, and a little round it
            a = math.radians(90 + 22 * math.sin(q['t'] * .23)); eye, to, lens = np.array([0, 2.1, -.3]) + turn @ np.array([math.sin(a) * 11., .3 + .7 * math.sin(q['t'] * .31 + 1), math.cos(a) * 11.]), np.array([0, 1.95, -.3]), 36
        else:                                                      # close to the croup, from behind and below
            eye, to, lens = np.array([0, 1.6, -.6]) + turn @ np.array([1.5, -.1, -5.2]), np.array([0, 1.45, -.7]), 34
        c, s = math.cos(q['yaw']), math.sin(q['yaw']); sun = np.array([.62, .62, .48]); sun = np.array([c * sun[0] + s * sun[2], sun[1], -s * sun[0] + c * sun[2]])

        def land(P, far):
            r, f = -P[:, 0], P[:, 1]; X = np.stack([-q['x'][0] + c * r + s * f, q['x'][1] - s * r + c * f], 1); k1, k2 = np.exp(-far / 520)[:, None], np.exp(-far / 1900)[:, None]; big = raster.sample(self.land, X / 1500)[:, :3]; small = raster.sample(self.land, X / 170 + .37)[:, :3]
            return big * (k2 + .25 * (1 - k2)) * (1 + (small / self.mean - 1) * .75 * k1) + self.mean * .75 * (1 - k2)
        flat = -self.deep - q['high']; return raster.picture(prims, eye, to, lens, (w, h), up=up, aa=2 if w > 500 else 1, ground=False, level=flat, floor=land, sun=sun, sunk=3.0, amb=.95, reach=6, shadow=1300, bias=.05, land=(flat, land, 1500.))


if __name__ == '__main__':
    out, camera, a, b = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); w = int(sys.argv[5]) if len(sys.argv) > 5 else 854; step = int(sys.argv[6]) if len(sys.argv) > 6 else 1; legs = False if len(sys.argv) > 7 and sys.argv[7] == 'old' else None; os.makedirs(out, exist_ok=True); show = None
    for f in range(a, min(b, round(END * 30)), step):
        p = f'{out}/{f:04d}.png'
        if not os.path.exists(p):
            show = show or Show(legs); show.draw(f * 2, camera, w).save(p + '.tmp', 'PNG'); os.replace(p + '.tmp', p)
    print('FRAMES', camera, a, b)
