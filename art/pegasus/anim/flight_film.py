# SPDX-License-Identifier: MIT
"""python3 flight_film.py <out dir> <camera: ride | beside> <first> <end> [width=854] [step=1] [flight=first]: one flight as a player would steer it (first, second, or tour from the ground and back), 30 frames a second; frames that are there are kept.

The numbers `turn` and `climb` follow the reins softly, the states fade into each other, the rider changes between seats: all as the mod and the game's graph would do it, played by blend.py.
Then: ffmpeg -framerate 30 -i <dir>/%04d.png ..."""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import blend
import fly
import link
import seat
import stand
import steer
import tour
from look import figure, raster, scene

# seconds, state, turn, climb: what the player wants from then on
PLANS = dict(first=((0, 'flap', 0, 0), (4.5, 'glide', 0, 0), (7.5, 'glide', -1, 0), (11.5, 'glide', 1, 0), (15.5, 'glide', 0, 0), (17, 'flap', 0, 1), (21, 'flap', .7, 1), (24, 'flap', 0, .3), (25.5, 'glide', 0, -1), (28.5, 'glide', -.8, -1), (31, 'glide', 0, 1), (33, 'flap', 0, 0), (35, 'flap', -1, 0), (38.5, 'flap', 0, 0), (40, 'flap', 0, 0)),
             second=((0, 'hover', 0, 0), (3, 'hover', 1, 0), (5.5, 'hover', 0, 1), (7.5, 'hover', -.5, -1), (9, 'flap', 0, .3), (11, 'flap_hard', 0, 0), (14.5, 'flap_hard', -1, 0), (17.5, 'flap_hard', .5, 1), (20.5, 'glide', 0, 0), (22.5, 'glide', .4, -1), (25, 'glide', 0, .8), (26.5, 'brake', 0, 0),
                     (28.5, 'brake', .9, 0), (30.5, 'hover', 0, 0), (33, 'hover', -1, 0), (35, 'flap_hard', 0, .5), (37.5, 'brake', 0, 0), (40, 'brake', 0, 0)))
END = 40.


def states(plan):
    return tour.STATES if plan == 'tour' else sorted({q['state'] for q in flight(plan)})


def flight(plan='first'):
    """The whole ride, step by step at 60 a second: which clips at which time, the numbers, speed, height and heading."""
    if plan == 'tour':
        return tour.ride()
    dt = 1 / 60; out = []; v = dict(turn=0., nose=0.); d = dict(v); rein = dict(v); state, t0 = PLANS[plan][0][1], 0.; fades = []; yaw = high = 0.; speed = 0. if state == 'hover' else 13.; path = 0.; x = np.zeros(2); seats = [(state, 0, 0, -9., 0.)]; pick = [0, 0]
    for i in range(int(END * 60) + 1):
        t = i * dt; want = [p for p in PLANS[plan] if p[0] <= t][-1]
        for k, goal in (('turn', want[2]), ('nose', want[3] * fly.PITCH[1 if want[3] > 0 else -1])):
            w = steer.SPRING['turn' if k == 'turn' else 'climb']; rein[k] += dt * steer.REIN * (goal - rein[k]); d[k] += dt * (w * w * (rein[k] - v[k]) - 2 * w * d[k]); v[k] += dt * d[k]
        v['climb'] = steer.climb_of(v['nose'])
        beat = steer.beat(t - t0, state) if state in steer.BEATS else 1.
        goal = link.step(state, want[1])
        if goal != state and (t - t0 >= link.leave(state, goal) - 1e-6 if state in link.LINKS else 'brake' in (state, goal) or state == 'glide' or steer.LEAVE[0] <= beat <= steer.LEAVE[1]):
            fades.append((state, t0, t)); state, t0 = goal, t
        fades = [f for f in fades if t - f[2] < steer.FADE[state]]
        for j, k in enumerate(('turn', 'climb')):                 # no seat of its own for a place the state doesn't have
            pick[j] = int(np.sign(v[k])) if abs(v[k]) > (.32 if pick[j] else .45) and len(link.grid(state)[j]) > 1 else 0
        if seats[-1][:3] != (state, *pick):
            seats.append((state, *pick, t, t0))
        bank = math.radians(steer.BANK[state] * v['turn']); goal = dict(flap=13, glide=14.5, flap_hard=19, brake=2.5, hover=0)[link.LINKS[state]['b'] if state in link.LINKS else state] + (state not in ('hover', 'brake')) * (9 * max(-v['climb'], 0) - 2.5 * max(v['climb'], 0)); speed += (goal - speed) * dt * .8; up = (12 if state == 'glide' else 24) * max(v['climb'], 0) - 34 * max(-v['climb'], 0) - (2.5 if state == 'glide' else 0); path += (up - path) * dt * 3
        yaw += dt * (math.radians(steer.HOVER['turnRateAtTurn1']) * v['turn'] if state == 'hover' else 9.81 * math.tan(bank) / max(speed, 5)); lift = steer.HOVER['riseAtClimb1' if v['climb'] > 0 else 'sinkAtClimbMinus1'] * v['climb'] if state == 'hover' else 0.; x = x + dt * speed * math.cos(math.radians(path)) * np.array([-math.sin(yaw), math.cos(yaw)]); high += dt * (speed * math.sin(math.radians(path)) + lift)
        out.append(dict(t=t, state=state, t0=t0, fades=list(fades), turn=v['turn'], climb=v['climb'], yaw=yaw, path=path, x=x.copy(), high=high, seats=seats[-3:], speed=speed))
    return out


def follow(F):
    """The camera swings after the animal, a little late, and lets it rise and sink a little before it goes along."""
    cam = [0., 0., F[0]['high'], 0.]; dt = 1 / 60
    for q in F:
        cam[0] += (q['yaw'] - cam[0]) * dt * 3.2; cam[1] += (q['path'] * .62 - cam[1]) * dt * 3.0; cam[3] += dt * (36 * (q['high'] - cam[2]) - 12 * cam[3]); cam[2] += dt * cam[3]; q['cam'] = tuple(cam[:3])
    return F


class Rider:
    def __init__(self, states):
        b = seat.body(); self.par = b.par; self.clips = {n: self.local(W) for n, W in seat.ready([n for s in states for n in (link.grid(s)[2].values() if s in fly.STATES or s in link.LINKS else [s])]).items()}

    def local(self, W):
        p = np.array(self.par); U = np.where((p >= 0)[None, :, None, None], W[:, np.maximum(p, 0)], np.eye(4)); L = np.linalg.inv(U) @ W; return L[..., :3, 3], blend.quats(L[..., :3, :3])

    def at(self, s, x, y, t):
        T, Q = self.clips[link.grid(s)[2][x, y] if s in fly.STATES or s in link.LINKS else s]; n = len(T) - 1; f = min(t * fly.FPS, n - 1e-6) if s in stand.MOVES or s in link.LINKS else (t * fly.FPS) % n; i = int(f); return blend.fade((T[i], Q[i]), (T[i + 1], Q[i + 1]), f - i)

    def pose(self, q):
        t = q['t']; P = None
        for s, x, y, since, start in q['seats']:
            a = self.at(s, x, y, t - start); w = steer.CURVES[steer.CURVE](min(max((t - since) / steer.SEAT, 0.), 1.)); P = a if P is None else blend.fade(P, a, w)
        L = np.zeros((len(self.par), 4, 4)); L[:, :3, :3] = blend.mats(P[1]); L[:, :3, 3] = P[0]; L[:, 3, 3] = 1; W = np.empty_like(L)
        for j, p in enumerate(self.par):
            W[j] = L[j] if p < 0 else W[p] @ L[j]
        return W


airy = lambda q: 1.1 if 'up' not in q else .25 + .85 * min(math.hypot(q['speed'], q['up']) / 7, 1.)      # how much wind the cloak feels
smooth = lambda x: (lambda s: s * s * (3 - 2 * s))(min(max(x, 0.), 1.))


def country(n=1024, seed=5):
    """A tile of land: woods, meadows, a few pale fields and paths, by noise."""
    g = np.random.default_rng(seed); k = np.hypot(*np.meshgrid(np.fft.fftfreq(n) * n, np.fft.fftfreq(n) * n)); no = lambda a, b: (lambda f: (f - f.mean()) / f.std())(np.fft.ifft2(np.fft.fft2(g.normal(size=(n, n))) * (k > 0) * np.maximum(k, 1) ** -a * np.exp(-(k / b) ** 2)).real); wood, tone, fine = no(1.5, 120), no(1.7, 60), no(.5, 400); s = lambda v, a, b: np.clip((v - a) / (b - a), 0, 1)[..., None]
    c = np.array([.105, .135, .045]) * (1 + .22 * tone[..., None]) + np.array([.05, .035, .0]) * s(tone, .4, 1.6); w = s(wood, .1, .35); c = c * (1 - w) + np.array([.022, .040, .018]) * (1 + .35 * fine[..., None]) * w; r = 1 - s(np.abs(no(1.9, 26)), .015, .035); return np.clip(c * (1 - r) + np.array([.20, .17, .11]) * r, 0, 1).astype('f4')


def meadow(n=1024, seed=9):
    """A tile of grass for close by: how much lighter or darker, tufts and blades."""
    g = np.random.default_rng(seed); k = np.hypot(*np.meshgrid(np.fft.fftfreq(n) * n, np.fft.fftfreq(n) * n)); no = lambda a, b: (lambda f: (f - f.mean()) / f.std())(np.fft.ifft2(np.fft.fft2(g.normal(size=(n, n))) * (k > 0) * np.maximum(k, 1) ** -a * np.exp(-(k / b) ** 2)).real)
    f = .30 * no(.9, 300) + .22 * no(1.4, 40) + .16 * np.maximum(no(.3, 200) - 1.1, 0); f -= f.mean(); return np.stack([1 + f, 1 + .9 * f, 1 + .7 * f], -1).clip(.25, 2.2).astype('f4')


class Show:
    def __init__(self, plan='first'):
        used = states(plan); self.g = blend.Graph(used); self.r = Rider(used); self.f = figure.Figure(); self.F = follow(flight(plan)); self.land = country(); self.mean = self.land.mean((0, 1)); self.deep = 0. if plan == 'tour' else 70.; self.grass = meadow() if plan == 'tour' else None

    def animal(self, q):
        p = None
        for s, a, _ in q['fades'][:1]:
            p = self.g.pose(s, q['t'] - a, q['turn'], q['climb'])
        n = self.g.pose(q['state'], q['t'] - q['t0'], q['turn'], q['climb']); p = n if p is None else blend.fade(p, n, steer.weight(q['t'] - q['t0'], q['state'])); return self.g.moves(p)

    def draw(self, i, camera, w):
        q = self.F[i]; m = self.animal(q); T = m['root']; prims = scene.horse(m, lod=0 if w > 700 else 1) + self.f.draw(self.r.pose(q), T, q['t'], airy(q), -9 * q['turn']); yaw, path, eye_high = q['cam']; off = yaw - q['yaw']; R = blend.R
        turn = R.Ry(-math.degrees(off)); go = turn @ R.Rx(-path)      # x is the left: heading + turns right, Ry(+) left
        if camera == 'ride':
            eye = np.array([0, 2.25, .4]) + go @ np.array([.55, 1.45, -8.3]); to = np.array([0, 2.1, .4]) + go @ np.array([0, .0, 3.]); lens = 25
        else:                                                      # from beside, slowly round it
            a = math.radians(68 + 40 * math.sin(q['t'] * .21)); eye = np.array([0, 2.2, 0]) + turn @ np.array([math.sin(a) * 11.5, .9 + 1.6 * math.sin(q['t'] * .33 + 1), math.cos(a) * 11.5]); to = np.array([0, 2.35, 0]); lens = 33
        lag = np.array([0, float(np.clip(eye_high - q['high'], -1.6, 1.6)), 0]) * (self.deep == 0); eye, to = eye + lag, to + lag; eye[1] = max(eye[1], .5 - q['high'] - self.deep); c, s = math.cos(q['yaw']), math.sin(q['yaw']); sun = np.array([.62, .62, .48]); sun = np.array([c * sun[0] + s * sun[2], sun[1], -s * sun[0] + c * sun[2]])

        def land(P, far):                                          # model x is the left: the world's right is -x
            r, f = -P[:, 0], P[:, 1]; X = q['x'][0] * -1 + c * r + s * f, q['x'][1] + -s * r + c * f; X = np.stack(X, 1); k1, k2 = np.exp(-far / 520)[:, None], np.exp(-far / 1900)[:, None]; big = raster.sample(self.land, X / 1500)[:, :3]; small = raster.sample(self.land, X / 170 + .37)[:, :3]; col = big * (k2 + .25 * (1 - k2)) * (1 + (small / self.mean - 1) * .75 * k1) + self.mean * .75 * (1 - k2)
            if self.grass is not None:
                for size, reach in ((4.7, 26.), (31., 110.)):
                    col = col * (1 + (raster.sample(self.grass, X / size)[:, :3] - 1) * np.exp(-far / reach)[:, None])
            return col
        flat = -self.deep - q['high']; near = flat > -14; return raster.picture(prims, eye, to, lens, (w, w * 9 // 16 // 2 * 2), aa=2 if w > 500 else 1, ground=near, level=flat, floor=land, sun=sun, sunk=3.0, amb=.95, reach=6, shadow=1300, bias=.05, land=(flat, land, 1500.))


if __name__ == '__main__':
    out, camera, a, b = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); w = int(sys.argv[5]) if len(sys.argv) > 5 else 854; step = int(sys.argv[6]) if len(sys.argv) > 6 else 1; plan = sys.argv[7] if len(sys.argv) > 7 else 'first'; os.makedirs(out, exist_ok=True); show = None
    for f in range(a, min(b, len(flight(plan)) // 2), step):
        p = f'{out}/{f:04d}.png'
        if not os.path.exists(p):
            show = show or Show(plan); show.draw(f * 2, camera, w).save(p + '.tmp', 'PNG'); os.replace(p + '.tmp', p)
    print('FRAMES', camera, a, b)
