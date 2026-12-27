# SPDX-License-Identifier: MIT
"""The film's ending: end.py <out folder> [first second] [last second]. One performance in the seconds of the gap (0 = 70.4 of the film): she circles, rolls over, falls with fire, strikes the queen at 9.0, eats, opens her wings, sinks back, sees the hunter, burns.
Stage: metres, 0 = the ground under the queen's middle before the strike, z = the way she flies in, x to her left, y up. The same parts (strike, bite, stroke from the ground, turn of the head) are meant to become clips."""
import json, os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import flight, show, film, queen
from film import Way, burn
from flight import Flight, HZ, FPS, G, sm, spring, late, HOLD, Skin, late_at
from ground import path, table, chain, fk, stretch, blend, planted, claw, SHRUG, off_floor, un, rad, deg
from rig import A, nose_up, to_left, lean_left, turn, unit, reach
from stances import S as MIRROR, UP, ang, blink, turned
from shape import NECK, TAIL, SPINE
from show import PIVOT, SLOW, HARD

HIT, END, PRE = 9.0, 21.6, 16.; HUNTER = A((3.57, .52, 19.6)); BACK = 5.1                       # seconds; what it looks at in the end, the camera behind the hunter's shoulder (they stand at 1.5, 0, 18); how high the queen's back is where the feet come down
n = int(round((PRE + END) * HZ)) + 1; T = np.arange(n) / HZ - PRE; c = show.dragon(); r, q, Z = c.rig, c.q, c.size; at = lambda x, t: np.interp(t, T, x); k_ = lambda s: int(round((s + PRE) * HZ))

# Two blows are played faster than they are worked out, and stand almost still for three pictures when they land: (second of the film, second of the performance). Everything below counts in seconds of the performance; what the film gets counts in the film's
BEAT = [(8.30, 8.30), (8.33, 8.33), (8.36, 8.36), (8.60, 8.655), (8.86, 9.0), (9.02, 9.262), (9.075, 9.280), (9.22, 9.40), (9.50, 9.65), (9.90, 9.94), (10.10, 10.10), (10.49, 10.49), (10.535, 10.535), (10.64, 10.712), (10.70, 10.728), (10.84, 10.85), (10.98, 10.98), (11.01, 11.01), (11.04, 11.04)]
played = lambda t: np.interp(t, BG, BP)
BG = np.arange(-4 * HZ, 23 * HZ) / HZ; BP = np.where((BG < 8.36) | (BG > 11.), BG, path(BG, BEAT, .004)); in_film = lambda s: float(np.interp(s, BP, BG))

# ---------------------------------------------------------------------------------------------- through the air, as in the first film: over, and down
O = 2.0; o = film.over(O); way = Way(speed=[(O - .5, 25), (O + 1.3, 22.5), (O + 3.1, 31), (O + 5.4, 54), (8.3, 55), (9.3, 20)], pull=[(O, 0), (O + .7, -.62), (O + 1.8, -.62), (O + 2.6, 0)], round_=[(O - .3, .28), (O + .6, .70), (O + 1.7, .64), (O + 4.0, 0)], nose=[(O - .3, 4), (O + 1.6, 1)], end=END); way.soft = lambda t: 1 - .75 * sm((t - O - .5) / 1.2)
h0 = way.heading[k_(HIT)]; turned_ = lambda v: v @ A(((np.cos(h0), 0, -np.sin(h0)), (0, 1, 0), (np.sin(h0), 0, np.cos(h0)))) if v.ndim == 2 else np.einsum('ab,tbc->tac', A(((np.cos(h0), 0, -np.sin(h0)), (0, 1, 0), (np.sin(h0), 0, np.cos(h0)))).T, v)
v_air, p_air, R_air = turned_(way.v), turned_(way.p), turned_(way.R)

# ---------------------------------------------------------------------------------------------- what she does on the ground: commands over the gap's seconds
SLAM = 17.5                                                                                 # her left hand comes down on the queen
CUT, NEARER = 13.3, 2.5; nearer = NEARER * (T >= CUT - 1e-6)                                # from the cut to the hunter's view on the film lays the queen this many metres nearer to us (FLIGHT moves her, after queen.py); her tables count from her own zero, so what the dragon does to her is told that much further back
tau = np.maximum(T - HIT, 0)
rate = np.zeros(n)                                                                       # from 9.7 on the wings are her arms: no beat
# legs_high: how high PIVOT stands over her soles. After the strike she never sits up again: breast low, the weight on her hands
legs_high = path(T, [(8, 4.4), (9.0, 4.1), (9.25, 2.75), (9.45, 2.7), (9.66, 2.65), (9.85, 2.85), (10.12, 3.5), (10.26, 3.7), (10.42, 3.6), (10.52, 3.55), (10.68, 2.8), (10.80, 2.3), (10.95, 2.4), (11.08, 2.45), (11.22, 2.3), (11.40, 2.45), (11.58, 2.0), (11.90, 2.05), (12.08, 2.7), (12.30, 2.95), (12.62, 2.7), (12.78, 2.85), (13.0, 2.4), (13.3, 1.83), (13.7, 1.58), (14.2, 1.73), (14.7, 1.93), (15.3, 1.83), (15.62, 1.58), (15.95, 1.78), (16.3, 1.93), (16.8, 1.88), (17.2, 2.35), (17.42, 2.2), (17.56, 1.7), (17.75, 1.7), (17.95, 1.85), (18.12, 2.15), (18.35, 2.05), (18.86, 1.9), (19.36, 1.9), (20.05, 1.95), (20.15, 1.95), (20.5, 2.3), (20.75, 2.0), (21.6, 2.05)])
pitch_to = path(T, [(7.88, -65), (8.18, -50), (8.45, -30), (8.7, -10), (8.99, 14), (9.16, 10), (9.30, -8), (9.45, -3), (9.64, -4), (9.84, 2), (10.02, 13), (10.17, 22), (10.30, 21), (10.45, 24), (10.52, 22), (10.68, -4), (10.80, -13), (10.95, -7), (11.22, -10), (11.40, -5), (11.58, -13), (11.90, -4), (12.08, 11), (12.26, 14), (12.5, 8), (12.62, 12), (12.75, 6), (12.88, 9), (13.05, 2), (13.3, -4), (13.7, -13), (14.3, -9), (14.7, -1), (15.3, -3), (15.62, -13), (15.95, -6), (16.3, 0), (16.8, 0), (17.2, 6), (17.42, 3), (17.58, -12), (17.8, -13), (17.95, -8), (18.12, 1), (18.4, -2), (18.88, -9), (19.39, -9), (20.05, -9), (20.15, -9), (20.5, 1), (20.78, -8), (21.6, -7)])
lean_z = path(T, [(9, 0), (9.6, 0), (9.85, -.4), (10.12, -1.5), (10.42, -2.1), (10.52, -2.0), (10.70, -1.0), (10.82, -.9), (11.0, -1.2), (11.4, -1.3), (11.60, -1.0), (11.94, -2.2), (12.10, -2.4), (12.30, -1.8), (12.7, -1.1), (13.3, .1), (13.7, .6), (14.3, .25), (14.7, -.3), (15.3, .1), (15.62, .6), (15.95, 0), (16.3, .95), (16.6, 1.6), (16.85, 1.6), (17.2, 1.35), (17.55, 1.95), (17.8, 1.9), (18.1, 1.1), (18.4, 1.4), (18.86, 2.25), (19.38, 2.25), (20.02, 3.6), (20.12, 3.6), (20.45, 3.0), (20.66, 3.65), (21.6, 3.6)])
roll_to = path(T, [(8.4, 0), (8.95, -4), (9.3, 3), (9.7, -4), (9.95, 3), (10.4, -2), (10.75, 1), (11.58, 2), (11.95, -2), (12.1, -6), (12.4, 0), (12.7, 3), (12.95, 5), (13.15, -3), (13.35, -4), (13.55, 0), (13.8, -3), (14.2, 3), (14.7, 0), (15.6, 3), (15.95, -2), (16.3, -6), (16.62, 1), (16.8, 5), (17.2, 10), (17.34, 9), (17.52, -4), (17.8, -5), (18.1, 1), (18.4, 4), (18.7, 0), (18.95, 0), (21.6, 0)]); yaw_to = path(T, [(8.4, 0), (9.3, 3), (9.9, -4), (10.45, -3), (10.75, 0), (11.58, -2), (12.05, 5), (12.7, 3), (13.7, 8), (14.6, 3), (15.6, -7), (16.4, -4), (17.2, -7), (17.6, 4), (18.1, 2), (18.9, 0), (21.6, 0)]); side = path(T, [(9, 0), (9.75, .25), (10.05, -.2), (10.45, .15), (10.8, 0), (11.6, -.1), (12.05, .35), (12.4, 0), (12.65, -.35), (12.95, -.4), (13.25, .35), (13.55, .15), (13.7, .3), (14.12, -.3), (14.6, 0), (15.6, -.3), (15.95, .2), (16.35, .5), (16.65, -.2), (17.1, -.55), (17.55, .35), (18.0, .15), (18.4, -.2), (18.8, .4), (19.36, .4), (20.0, .45), (21.6, .45)])

# ---- the strike: the soles go through her until there is nothing left to press; the body comes down on its legs, on her and on its own breast
QUICK = path(T, [(9.55, 0), (9.95, .5), (10.4, 1), (12.4, 1), (13.0, 0)], .02); FLOOR = 1.05; sole = FLOOR + (BACK - FLOOR) * np.exp(-11. * tau) + .24 * np.exp(-3.4 * tau) * np.sin(2 * np.pi * 1.7 * (tau - .2)) * sm((tau - .2) / .2); shove = 2.6 * (1 - np.exp(-7. * tau)) * sm(tau / .05 * .5 + .5) * (tau > 0); i0 = k_(HIT); vz0 = v_air[i0, 2]; vy0 = v_air[i0, 1]
y = np.zeros(n); z = np.zeros(n); vy, vz = vy0, vz0; y[:i0 + 1] = 0; Y0 = BACK + 4.10; y[i0] = Y0; z[i0] = -1.55; ZF = -2.35; F_up = np.zeros(n); d = 1 / HZ;  pr = np.zeros(n)
for i in range(i0 + 1, n):
    L = y[i-1] - sole[i]; vs = (sole[i] - sole[i-1]) * HZ; w = 6.2 + 1.2 * sm((T[i] - 10.) / .6) + 7.5 * QUICK[i] + 3.4 * sm((T[i] - 16.8) / .4); bed = 2.4 - 1.0 * sm((T[i] - 9.7) / .8); hard = 1 + 5. * (T[i] < 9.7); f = w * w * (legs_high[i] - L) - 2 * .62 * w * (vy - vs) + 0.; f = max(f, -9.81) if L > legs_high[i] else f; dip = max(0., bed - L); f += 150 * hard * dip - (14 + 16 * (hard > 1)) * min(vy - vs, 0) * min(dip * 6, 1.); f = min(f, 150. if hard == 1 else 620.)
    pr[i] = f + 9.81; vy += d * f; y[i] = y[i-1] + d * vy; zt = ZF + shove[i] + 2.95 + lean_z[i]; wz = 5.4 * sm(tau[i] / .5) + .6 + 8. * QUICK[i]; az = wz * wz * (zt - z[i-1]) - 2 * .72 * wz * (vz - (shove[i] - shove[i-1]) * HZ) - 5.5 * vz * np.exp(-tau[i] / .16); vz += d * az; z[i] = z[i-1] + d * vz; F_up[i] = az
y = y + path(T, [(9.28, 0), (9.44, .50), (9.64, .02), (9.76, -.12), (9.92, 0)], .015)      # thrown up once by what lies under her
# two jerks to tear at her, one to each side: they begin in the shoulders (metres to her left, turn to the left, lean to the right), the head is dragged behind and overtakes them
JERK = path(T, [(10.78, 0, 0, 0), (10.86, -.22, -3, 3), (11.03, 1.36, 18, -17), (11.12, 1.14, 13, -12), (11.17, .74, 8, -7), (11.35, -1.38, -18, 16), (11.45, -1.12, -13, 12), (11.62, -.15, -2, 1), (11.8, 0, 0, 0)], .016)
off = A((0., y[i0], z[i0])) - p_air[i0]; p = p_air + off; p[i0:, 1] = y[i0:]; p[i0:, 2] = z[i0:]; p[i0:, 0] = (spring(side, 5., .8) + JERK[:, 0])[i0:]; p[:i0, 0] = (p_air + off)[:i0, 0]

# her hands: (leaves, stands, out to the side, ahead, how high it stands, how high it goes on the way). A hand that stands does not move
HANDS = {1: [(9.255, 9.405, 5.5, 4.9, 0., .1), (12.70, 13.08, 4.9, 6.0, 0., .8), (16.68, SLAM, 1.75, 7.35, 1.15, 2.1), (18.24, 18.66, 5.2, 7.2, 0., .9)], -1: [(9.265, 9.435, 5.4, 5.4, 0., .1), (11.46, 11.70, 5.4, 6.3, 0., .6), (13.16, 13.52, 4.7, 6.2, 0., .7), (16.12, 16.62, 4.6, 8.2, 0., 1.2), (19.46, 19.94, 4.6, 9.4, 0., .5)]}; BLOW = {9.405: 1.6, 9.435: 1.6, 11.70: .9, SLAM: 1.7, 18.66: .4, 16.62: .9, 19.94: .25}


def sinks(t0, how=1., wait=.03, soft=.10): u_ = np.maximum(T - t0 - wait, 0) / soft; return how * u_ * np.exp(1 - u_)


sink = {sd: sum(sinks(h[1], BLOW.get(h[1], .55)) for h in HANDS[sd]) for sd in (1, -1)}; p[:, 1] -= .10 * (sink[1] + sink[-1]); roll_to = roll_to + 3.2 * (sink[-1] - sink[1])
pitch = spring(pitch_to, 17., .8); late_ = .07; pitch = np.interp(T + late_, T, pitch); roll = spring(roll_to, 7., .7) + JERK[:, 2]; yaw = spring(yaw_to, 6., .8) + JERK[:, 1]; breathe = path(T, [(9, 0), (9.9, 1), (12, .7), (12.3, 1.), (12.9, 1.8), (13.3, .6), (14, .5), (18.6, .8), (19.05, .10), (20.1, .12), (20.3, 0), (21.6, 0)]); hb = np.sin(2 * np.pi * np.cumsum(path(T, [(9, .75), (11, .6), (14, .45), (21.6, .5)])) / HZ); pitch = pitch + .7 * breathe * hb * (T > HIT)
R2 = np.einsum('tab,tbc->tac', np.stack([to_left(a) for a in yaw]), np.stack([nose_up(a) @ lean_left(-b) for a, b in zip(pitch, roll)])); go = sm((T - 7.55) / .33); air_pitch = deg(np.arcsin(R_air[:, 1, 2])); R = np.stack([blend(a, b, w) if 0 < w < 1 else (b if w >= 1 else a) for a, b, w in zip(R_air, R2, go)])
ordered = pitch; pitch = np.where(T > HIT - .3, ordered, deg(np.arcsin(R[:, 1, 2]))); v_all = np.gradient(p, 1 / HZ, axis=0); acc = np.gradient(v_all, 1 / HZ, axis=0); acc = np.stack([spring(np.clip(acc[:, j], -160, 160), 60., 1.) for j in range(3)], 1); gee = 1 + acc[:, 1] / G

# ---- wings: thrown forward to brake far too late, slammed down by the blow, drawn in, set down on their wrists; up again for the stroke
arms = spring(np.clip(-(acc[:, 1]) * .10, -20, 8) * (T > 8.9), 13., .55) * (1 - .8 * np.exp(-((T - 9.36) / .13) ** 2))                     # they are heavy: when the body stops they go on
CMD = dict(tuck=[*o['tuck'], (4.9, 1.), (5.5, 1.80), (7.0, 1.92), (7.74, 1.90), (7.98, -.05), (8.86, -.10), (9.35, 0.), (9.62, .35), (10.1, 1.75), (21.6, 1.75)],
           lift=[*o['lift'], (7.88, 0), (8.2, 13), (8.92, 20), (9.06, 22), (9.24, 26), (9.42, 14), (9.70, 0), (10.2, 0), (21.6, 0)],
           sweep=[(7.86, 0), (8.25, 17), (8.88, 27), (9.24, 31), (9.6, 14), (10.1, 0), (21.6, 0)], close=[(4.95, 0), (5.6, 21), (6.4, 23), (7.68, 23), (7.90, 0)], ahead=[(7.3, 0), (7.5, .20), (8.3, .20), (8.9, 0)], twist=[(7.9, 0), (8.3, -.20), (8.85, -.20), (9.2, .05), (9.8, 0)], splay=[(8.4, 0), (8.9, 4), (9.4, 0), (21.6, 0)],
           force=0., jaw=[(5.3, 2), (5.6, 11), (5.86, 11), (6.14, 37), (8.3, 35), (8.75, 22), (9.02, 26), (9.24, 36), (9.36, 9), (9.48, 20), (9.66, 11), (9.95, 5), (10.2, 4), (10.31, 14), (10.42, 50), (10.50, 58), (10.69, 60), (10.725, 42), (10.80, 27), (10.92, 31), (11.0, 23), (11.14, 30), (11.24, 22), (11.40, 32), (11.55, 21), (11.80, 24), (11.96, 14), (12.05, 21), (12.22, 15), (12.32, 23), (12.42, 14), (12.50, 22), (12.57, 38), (12.65, 8), (12.75, 27), (12.83, 6), (12.98, 15), (13.1, 7), (13.2, 5), (13.38, 26), (13.56, 40), (13.68, 10), (13.95, 18), (14.1, 9), (14.6, 26), (14.75, 8), (14.95, 20), (15.1, 7), (15.36, 6), (15.52, 40), (15.62, 12), (16.0, 11), (16.35, 17), (16.5, 9), (17.3, 12), (17.54, 42), (17.64, 12), (17.8, 21), (17.92, 11), (18.06, 13), (18.22, 21), (18.4, 16), (18.9, 16), (19.45, 16), (20.0, 18), (20.2, 18), (20.36, 9), (20.50, 9), (20.62, 44), (21.6, 40)],
           throat=[(5.2, 0), (5.75, 1), (6.2, .7), (8.2, .6), (8.8, 0), (10.1, 0), (10.42, .8), (10.7, 0), (12.54, 0), (12.66, 1.35), (12.76, .4), (12.86, 1.3), (13.05, 0), (14.78, 0), (14.95, 1.), (15.2, 0), (20.05, 0), (20.48, 1.3), (20.8, .7), (21.6, .7)], heat=[(5.2, 0), (5.6, 5), (5.88, 7), (6.1, 15), (8.2, 14), (8.9, 2), (9.6, .6), (10.6, 0), (20.0, 0), (20.5, 7), (20.66, 16), (21.6, 16)], lids=[(8.9, 0), (9.05, 1), (9.35, 1), (9.6, 0), (10.62, 0), (10.70, 1.), (10.95, .55), (11.05, .9), (11.2, .5), (11.38, .9), (11.6, .6), (11.96, 1.), (12.12, .2), (12.3, 0), (12.56, 0), (12.7, .7), (12.95, 0), (13.55, 0), (13.65, .8), (13.9, 0), (17.54, 0), (17.64, .8), (17.95, .5), (18.1, 0), (18.6, 0), (18.75, .25), (19.02, 0), (21.6, 0)],
           hold=[(0, 'glide'), (O + .4, 'down', 1.3), (O + 2.8, 'dive', 1.9), (6.05, 'aim', 1.0), (8.4, 'aim')], legs=[(0, 'trail'), (O + 2.3, 'tuck', 1.8), (8.52, (-6, -36, -10, 13, 4), .62), (8.97, 'reach', .50)], beat=0.)
sc = dict(CMD); alive = path(T, [(5.4, 0), (5.9, 1), (7.6, 1), (7.8, 0)]) * flight.wander(T, 7.8, 77, (3, 5, 8)); sc['broken'] = lambda t: .09 * at(alive, t)      # folded, each wing corrects a little on its own
lift_cmd = path(T, CMD['lift'], 0.) + arms; sc['lift'] = lambda t: at(lift_cmd, t); sc['rate'] = lambda t: at(rate, t); bank_ = deg(way.bank) * (1 - go); sc['bank'] = lambda t: at(bank_, t); sc['turn'] = lambda t: 1.15 * np.tanh(at(bank_, t) / 50.) * way.soft(t)
g_air = np.where(T < 8.3, way.g, 1.); load = np.where(T < HIT, 1 + 4.2 * np.tanh((np.where(T < 7.9, way.g, 1 + 4.2 * sm((T - 7.92) / .30)) - 1) / 4.2), 1 + 3.2 * np.tanh((gee - 1) / 5.) * np.exp(-tau / .8)); load = spring(load, 30., 1.); sc['g'] = lambda t: at(load, t); spd = np.where(T < HIT, np.linalg.norm(v_all, axis=1), 6.); spd = spring(spd, 12., 1.); sc['speed'] = lambda t: at(spd, t); sc['quiet'] = lambda t: path(t, [(8, 1), (9.5, .8), (18.6, .8), (19.0, .22), (19.12, .04), (19.42, .04), (19.8, .2), (20.1, .2), (20.5, .8), (21.6, .8)]); sc['steady'] = lambda t: .8 * (1 - sm((t - 8.) / .5))
o1, o2 = flight.keys, flight.mixed; flight.keys = lambda t, k: k(t - PRE) if callable(k) else o1(t - PRE, k); flight.mixed = lambda t, k, tab: o2(t - PRE, k, tab); f = Flight(c, PRE + END, sc); flight.keys, flight.mixed = o1, o2; air = 1 - sm((T - 8.45) / .5)
# shut wings at 55 m/s: the air makes fingers and skin tremble, six to nine times a second. It grows with her speed, runs from the shoulder out to the tips and down the tail, and left and right don't agree. Breast, neck and head stay dead calm: she looks at her prey
buffet = path(T, [(5.4, 0), (5.9, .10), (6.5, .28), (7.1, .58), (7.55, .92), (7.72, 1), (7.90, 0)], .02); shake = lambda seed: buffet * flight.wander(T, 7.8, seed, (47, 56, 63, 70)); steer = path(T, [(5.3, 0), (6.0, .5), (7.7, 1), (8.2, 0)]) * flight.wander(T, 7.8, 91, (6, 9, 13))
for sd in (1, -1):
    q_ = f.W[sd]; whole = shake(100 + 31 * sd); q_['ea'] = q_['ea'] + .28 * whole; q_['ef'] = q_['ef'] + .42 * late(whole, .025)
    for k in range(4): own = .5 * whole + .7 * shake(210 + 7 * k + 40 * sd); q_['bend'][:, k] += np.stack([(.46 + .19 * j) * late(own, .045 + .020 * j) for j in range(4)], 1)
    for u in q_['fill']: q_['fill'][u] = q_['fill'][u] + .030 * u * np.stack([late(shake(340 + 5 * k + 40 * sd), .05 + .05 * u) for k in range(4)], 1)
fine = shake(77)
for i in range(16): f.tail_yaw[:, i] += (.7 + .20 * i) * late(steer, .028 * i) + .11 * i * late(fine, .018 * i); f.tail[:, i] += .07 * i * late(shake(78), .018 * i)
place = lambda P: p + np.einsum('tab,b->ta', R, A(P, float) - PIVOT)                     # where a point of the unbent body is

# ---------------------------------------------------------------------------------------------- neck
Ln = A([np.linalg.norm(r.tip[r.i(k)] - r.head[r.i(k)]) for k in NECK]) * Z; Lt = A([np.linalg.norm(r.tip[r.i(k)] - r.head[r.i(k)]) for k in TAIL]) * Z; root_n, root_t = place(r.at('neck_001') * Z), place(r.at('tail_001') * Z)
WAYS_N = dict(flare=[52, 62, 62, 50, 30, 6, -14, -26, -28, -22, -14, -8], late=[10, 4, -8, -22, -34, -42, -44, -40, -32, -24, -16, -10], stand=[14, 28, 40, 42, 34, 18, 2, -10, -18, -22, -20, -16], over=[52, 64, 66, 54, 32, 4, -24, -46, -60, -66, -64, -58], drag=[62, 78, 82, 72, 48, 18, -12, -34, -48, -54, -54, -52], up=[54, 66, 72, 70, 64, 56, 50, 46, 44, 42, 40, 38], watch=[40, 56, 64, 60, 46, 26, 6, -8, -16, -18, -15, -11], still=[50, 66, 74, 68, 50, 26, 2, -14, -22, -23, -19, -14], drawn=[78, 98, 106, 96, 70, 34, -4, -32, -46, -48, -40, -28], creep=[8, -2, -12, -19, -23, -24, -21, -16, -11, -7, -5, -5], coil=[30, 30, 22, 8, -10, -26, -34, -34, -28, -20, -12, -8], low=[40, 38, 24, 4, -20, -42, -52, -46, -30, -12, 0, 4], held=[54, 58, 44, 18, -14, -44, -60, -58, -42, -20, -4, 2], jet=[14, 8, -2, -11, -18, -20, -18, -14, -10, -8, -6, -5], rear=[60, 78, 97, 113, 121, 118, 102, 75, 40, 4, -28, -50], lunge=[50, 56, 52, 38, 16, -8, -30, -46, -56, -60, -60, -56], spit=[26, 34, 36, 30, 18, 6, -4, -10, -12, -12, -11, -10])
TN = table(T, [(8.4, 'flare'), (9.10, 'flare'), (9.24, 'coil'), (9.42, 'coil'), (9.60, 'watch'), (9.84, 'watch'), (10.10, 'rear'), (10.50, 'rear'), (10.62, 'lunge'), (10.74, 'over'), (11.55, 'over'), (11.95, 'drag'), (12.12, 'up'), (12.50, 'up'), (12.66, 'rear'), (12.78, 'up'), (12.90, 'rear'), (13.12, 'watch'), (13.36, 'stand'), (13.6, 'over'), (14.0, 'over'), (14.45, 'watch'), (14.9, 'watch'), (15.3, 'stand'), (15.6, 'over'), (15.9, 'drag'), (16.4, 'watch'), (16.95, 'drawn'), (17.35, 'drawn'), (17.62, 'over'), (17.9, 'over'), (18.08, 'drag'), (18.45, 'held'), (19.40, 'held'), (20.02, 'low'), (20.15, 'low'), (20.50, 'coil'), (20.74, 'jet'), (21.6, 'jet')], WAYS_N)
wN = sm((T - 8.45) / .45)[:, None]; on_way = np.where(T < 7.5, pitch, air_pitch); want = (f.neck + on_way[:, None]) * (1 - wN) + TN * wN; a0 = k_(7.5);        # when the breast comes up, neck and tail stay on the way she flies: the fire keeps its aim
quick = path(T, [(8, 6.5), (9.6, 6.5), (10.6, 14), (21.6, 14)], 0.); push = np.stack([acc[:, 1], acc[:, 2]], 1) * np.where((T > 8.9) & (T < 10.0), 1., .25)[:, None]
NA = f.neck + on_way[:, None]; sim, hN = chain(want[a0:], Ln, root_n[a0:], push[a0:], 9., .62, np.interp(np.arange(12), (0, 5, 11), (.10, .20, .26)), floor=lambda X, Zc: np.interp(Zc, (-2, 2, 3, 4, 5, 6, 7, 8, 8.8), (1., 1.3, 1.7, 1.9, 2., 1.95, 1.6, .9, .35)), thick=np.interp(np.arange(12), (0, 11), (.75, .85)), start=want[a0]); NA[a0:] = sim
# the head: the skull's joint in the world, how it looks: up, left, tilted (right ear down)
HOME = A((0., 2.74, 4.70)); BITE = [A((.35, 0, 0)), A((.9, 0, 0)), A((-1.2, 0, 0))]
def skull(pt, up, left, mouth=1.95): e, w = rad(up), rad(left); return A(pt, float) - mouth * A((np.sin(w) * np.cos(e), np.sin(e), np.cos(w) * np.cos(e)))        # where the skull is when the mouth is at pt
B1, B2, B3 = A((-.55, 2.52, HOME[2] + 2.40)), A((1.25, 2.62, HOME[2] + 2.3)), A((-.75, 2.62, HOME[2] + 2.4)); hu = lambda P: (deg(np.arctan2(*(HUNTER - P)[[1, 2]][:1], np.hypot(*(HUNTER - P)[[0, 2]]))), deg(np.arctan2((HUNTER - P)[0], (HUNTER - P)[2])))
B4 = A((.05, 1.95, HOME[2] + 3.15)); STILL = A((.55, 2.55, 10.9)); ups, lefts = hu(STILL); NEAR = A((.60, 1.60, 13.3)); MID = STILL + (NEAR - STILL) * A((.60, .70, .68)); um, lm = hu(MID); un, ln = hu(NEAR); DRAWN = NEAR + (-.10, .55, -1.0); SPIT = NEAR + (.05, .22, -.15); u2, l2 = hu(SPIT); JET = 19.                       # the fire leaves the mouth this much lower than the skull points
BM = B1 + (-.35, -.74, -.2); H = [(9.20, .05, 5.2, 6.2, -12, 0, 0), (9.29, .05, 4.0, 7.1, -22, 0, 0), (9.385, .05, 3.3, 7.4, -33, -2, 5), (9.52, .0, 4.15, 7.0, -30, -4, 6), (9.66, -.1, 4.05, 6.7, -40, -6, 4), (9.84, -.15, 5.0, 6.05, -46, -7, 6), (9.98, .0, 6.7, 5.35, -42, -5, 2), (10.10, .15, 8.2, 4.75, -34, -4, -3), (10.20, .3, 8.68, 4.5, -31, -4, -7), (10.32, .36, 8.44, 4.15, -35, -7, -9), (10.44, .38, 8.32, 3.92, -38, -9, -10), (10.525, .38, 8.35, 3.8, -39, -10, -10),
     (10.585, .25, 7.95, 4.7, -42, -12, -9), (10.65, -.2, 5.6, 5.45, -44, -10, -9), (10.712, *skull(BM + (0, .10, 0), -44, -6), -44, -6, -10), (10.76, *skull(BM, -47, -4), -47, -4, -8), (10.86, *skull(BM + (-.2, -.05, 0), -47, 4), -47, 4, 6),
     (10.96, *skull(BM + (.5, .12, -.1), -44, -30), -44, -30, -24), (11.05, *skull(BM + (2.4, .52, -.2), -38, -12), -38, -12, -34), (11.11, *skull(BM + (2.65, .44, -.2), -41, 16), -41, 16, -19), (11.19, *skull(BM + (1.8, .12, -.1), -46, 28), -46, 28, 4), (11.27, *skull(BM + (.1, .3, -.2), -43, 42), -43, 42, 29), (11.37, *skull(BM + (-2.25, .58, -.3), -36, 16), -36, 16, 37), (11.44, *skull(BM + (-2.5, .42, -.3), -40, -18), -40, -18, 21), (11.56, *skull(BM + (-1.3, .0, .0), -49, -20), -49, -20, 2),
     (11.68, *skull(BM + (-.6, .12, -.1), -49, -8), -49, -8, -10), (11.80, *skull(BM + (-.4, .95, -.45), -38, -4), -38, -4, -14), (11.86, *skull(BM + (-.4, 1.05, -.5), -37, -2), -37, -2, -12), (11.95, *skull(BM + (-.25, 1.95, -.9), -25, 4), -25, 4, -4), (12.06, .15, 6.7, 5.8, 4, 8, 7), (12.17, .5, 8.6, 4.4, 34, 12, 14), (12.24, .3, 8.9, 4.1, 38, 0, 2), (12.32, -.75, 8.6, 4.4, 24, -26, 22), (12.415, 1.05, 8.5, 4.5, 22, 30, -24), (12.50, .3, 8.35, 4.6, 16, 8, -4), (12.58, .15, 8.85, 4.0, 48, 0, 2), (12.70, .15, 7.75, 3.9, 24, 1, 4), (12.80, .1, 8.55, 4.1, 42, 0, 1), (12.92, .1, 7.6, 4.2, 14, 2, 5), (13.06, .15, 7.55, 4.7, -6, 5, 4), (13.20, .3, 7.0, 5.4, -24, 10, -1), (13.33, .5, 6.1, 6.4, -34, 17, -3), (13.46, *(HOME + (.65, 2.6, 2.6)), -38, 22, 4),
     (13.62, *skull(B2, -60, 26), -60, 26, 12), (13.82, *skull(B2 + (-.15, -.1, -.05), -57, 12), -57, 12, -14), (14.12, *skull(B2 + (.75, .50, -.25), -40, 48), -40, 48, 30), (14.30, *(HOME + (1.75, 2.0, 1.9)), -8, 62, 24), (14.65, *(HOME + (.6, 2.6, 2.5)), 12, 20, -4), (14.95, *(HOME + (.1, 2.5, 2.7)), 14, 0, 4), (15.25, *(HOME + (-.3, 1.7, 3.0)), -24, -16, 4),
     (15.58, *skull(B3, -60, -20), -60, -20, -10), (15.74, *skull(B3 + (.1, -.1, 0), -58, -8), -58, -8, 10), (15.90, *skull(B3 + (-.1, .6, -.7), -48, -24), -48, -24, -14), (16.05, *(HOME + (-1.0, 2.4, 1.9)), -4, -34, -16), (16.42, *(HOME + (-1.3, 2.4, 2.4)), 4, -40, -4), (16.95, *(HOME + (-.4, 2.3, 2.9)), -22, -10, -6), (17.30, *(HOME + (.1, 2.7, 2.7)), -32, 6, -3), (17.48, *(HOME + (.1, 1.9, 3.3)), -46, 8, 2), (17.62, *skull(B4, -58, 10), -58, 10, 8), (17.72, *skull(B4 + (.04, -.12, 0), -60, 6), -60, 6, 10), (17.88, *skull(B4 + (-.12, .12, -.35), -54, 16), -54, 16, -14), (18.05, *skull(B4 + (-.35, 1.3, -1.1), -34, -8), -34, -8, -16), (18.22, *(HOME + (-.7, 2.2, 3.2)), -4, -30, -8), (18.50, -.85, 3.5, 9.6, -2, -44, -3), (18.97, -.95, 2.85, 10.0, -5, -50, 0), (19.10, *STILL, ups, lefts - 4, 2), (19.40, *STILL, ups, lefts - 4, 2), (19.78, *MID, um, lm - 5, 6), (20.10, *NEAR, un + 1, ln - 5, 10), (20.14, *NEAR, un + 1, ln - 5, 10), (20.32, *(NEAR + (DRAWN - NEAR) * .5), un + 4, ln - 5, 10), (20.50, *DRAWN, un + 13, ln - 2, 8), (20.72, *SPIT, u2 + JET, l2, 0), (21.6, *(SPIT + (.05, .05, .1)), u2 + JET - 1, l2, 0)]
HT = path(T, H, .028); wob = .5 * np.exp(-np.maximum(T - 19.1, 0) / .07) * (T > 19.06) * np.sin(2 * np.pi * 5.2 * (T - 19.1)); HT[:, 4] += 3.2 * wob; HT[:, 5] += 2.2 * wob; still = path(T, [(9, 1), (18.4, 1), (19.02, .0), (20.2, 0), (20.5, .6), (21.6, 1)]); HT[:, 3] += .8 * flight.wander(T, 7.8, 5) * still; HT[:, 1] += .05 * hb * breathe * still
dn = HT[:, :3] - root_n; ln_ = np.linalg.norm(dn, axis=1); m_ = .90 * Ln.sum(); e_ = .07 * Ln.sum(); HT[:, :3] = np.where(((T > 18.5) | ((T > 9.9) & (T < 13.4)))[:, None], root_n + dn / ln_[:, None] * np.where(ln_ < m_, ln_, m_ + e_ * np.tanh(np.maximum(ln_ - m_, 0) / e_))[:, None], HT[:, :3])      # never quite straight
fire_on = path(T, [(6.0, 0), (6.2, 1), (8.15, 1), (8.35, 0), (20.55, 0), (20.72, 1), (21.6, 1)], 0.); HT[:, 3] += .9 * fire_on * (T > 20) * np.sin(2 * np.pi * 9 * T) * .5; HT[:, 1] += .02 * fire_on * (T > 20) * np.sin(2 * np.pi * 11 * T)
gN = sm((T - 9.21) / .15); yawN = HT[:, 4][:, None] * sm((np.arange(12) + 1.5) / 12.5)[None] ** .8 * gN[:, None] + yaw[:, None] * (1 - np.arange(12) / 11.)[None] * .5; follow = np.stack([late(yawN[:, i], .10 * (1 - i / 11.)) for i in range(12)], 1); a1 = k_(8.4); NY = np.zeros((n, 12)); NA2 = NA.copy(); NA2[a1:], NY[a1:], miss = stretch(root_n[a1:], NA[a1:], follow[a1:], Ln, HT[a1:, :3], gN[a1:])
if __name__ == '__main__': print('MISS head', round(float(miss[k_(10.) - a1:].max()), 3), 'm at', round(float(T[k_(10.) + miss[k_(10.) - a1:].argmax()]), 2), flush=True)
free_head = spring(NA[:, 11] * .85 - 4, 9., .6); air_head = f.head + on_way; HU = np.where(T < 8.4, air_head, air_head * (1 - wN[:, 0]) + free_head * wN[:, 0]) * (1 - gN) + HT[:, 3] * gN; HL = HT[:, 4] * gN; HR = HT[:, 5] * gN; swell = path(T, [(12.58, 13.5), (12.74, 10.), (12.85, 7.), (13.22, -2.), (14.80, 13.5), (15.55, -2.), (20.0, -2.), (20.10, -1.), (20.50, 11.), (20.75, 13.), (21.6, 13.)], 0.); inhale = path(T, [(20.04, 0), (20.48, 1), (20.62, .85), (21.2, .1)]); swell_on = path(T, [(12.56, 0), (12.66, 2.7), (12.90, 2.4), (13.06, 1.4), (13.26, 0), (14.75, 0), (14.9, .8), (15.35, .7), (15.55, 0), (20.05, 0), (20.22, 1.2), (20.50, 1.5), (20.62, .8), (20.85, 0)], 0.)

# the queen hangs on the jaws from the bite to the tear: her heavy body is dragged along a moment later (metres), swings over, and lies again where the hunter will see her
GRIP = path(T, [(10.72, 0), (10.80, 1), (11.95, 1), (12.02, 0)], .004); mouth_x = HT[:, 0] + 1.95 * np.sin(rad(HT[:, 4])) * np.cos(rad(HT[:, 3])); m0, z0 = k_(10.74), HT[:, 2]; drag = np.zeros((n, 2)); dv = np.zeros(2)
for i in range(m0, n): dg = drag[i-1]; at_x = A((mouth_x[i] - mouth_x[m0], .8 * (HT[i, 2] - z0[m0]))); aa = GRIP[i] * 330. * (.60 * at_x - dg) - (9. + 13. * (1 - GRIP[i])) * dv; dv = dv + aa / HZ; drag[i] = dg + dv / HZ
drag = drag * (1 - sm((T - 12.3) / .9))[:, None] * (T < CUT)[:, None]

# ---------------------------------------------------------------------------------------------- tail
WAYS_T = dict(flare=[-14, -18, -20, -20, -18, -14, -9, -4, 1, 5, 8, 9, 9, 8, 7, 6], down=[-22, -24, -22, -16, -9, -3, 1, 3, 3, 2, 1, 0, 0, 0, 0, 0], prop=[-32, -32, -26, -16, -7, -2, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0], high=[-6, -4, 0, 4, 7, 9, 10, 9, 7, 4, 1, -2, -4, -5, -5, -4])
TT = table(T, [(8.4, 'flare'), (9.0, 'flare'), (9.35, 'high'), (9.65, 'down'), (10.3, 'prop'), (10.5, 'prop'), (10.75, 'high'), (11.6, 'high'), (12.1, 'prop'), (12.8, 'down'), (13.6, 'high'), (14.3, 'down'), (15.6, 'high'), (16.0, 'down'), (17.25, 'high'), (17.9, 'down'), (18.8, 'high'), (20.45, 'high'), (20.75, 'down'), (21.6, 'high')], WAYS_T)
air_t = -on_way[:, None] + f.tail; wT = sm((T - 8.62) / .45)[:, None]; wantT = air_t * (1 - wT) + TT * wT; sway = path(T, [(8.5, 0), (9.3, -1.2), (9.9, 1.2), (10.45, -.8), (10.85, .4), (11.08, -3.2), (11.42, 3.4), (11.85, -1.6), (12.2, -2.4), (12.9, .6), (13.7, 2.), (14.4, -1.4), (15.2, .8), (15.7, -2.), (16.5, 1.2), (17.4, -.6), (18.4, 1.2), (19.0, 1.35), (20.2, 1.35), (20.6, -.8), (21.6, .8)]); SY = np.empty((n, 16)); was = f.tail_yaw[:, 0] * (1 - wT[:, 0]) + yaw * wT[:, 0]; run = 0
for i in range(16): run = run + late(sway, .045 * i) * (.35 + .09 * i); SY[:, i] = spring(f.tail_yaw[:, i] * (1 - wT[:, 0]) + (yaw + run) * wT[:, 0], 9., .7)
hill = lambda X, Zc: 1.0 * sm((Zc + 4.3) / 2.4) * (np.abs(X) < 5); simT, hT = chain(wantT[a0:], Lt, root_t[a0:], np.stack([acc[:, 1], acc[:, 2]], 1)[a0:] * 1., 8.2, .60, np.interp(np.arange(16), (0, 6, 15), (.05, .13, .20)), floor=hill, thick=np.interp(np.arange(16), (0, 5, 15), (.62, .42, .14)), start=wantT[a0], pitch='tail', yaw=SY[a0:]); TA = air_t.copy(); TA[a0:] = simT

# ---------------------------------------------------------------------------------------------- feet and wrists
Lleg = sum(q['leg']) * Z
def steps(K):
    """A foot over time: (second it leaves, second it stands, where: x, z beside the shove, height over the sole's floor, how high it is lifted)."""
    P = np.tile(A((*K[0][2:5],), float), (n, 1)); hi = np.zeros(n); was = A(K[0][2:5], float)
    for s, e, x, zz, h, up in K[1:]: g = (T - s) / (e - s); m = g > 0; P[m] = was + (A((x, zz, h)) - was) * sm(g[m])[:, None]; m = (g > 0) & (g < 1); hi[m] = up * np.clip(np.sin(np.pi * sm(g[m])), 0, 1); was = A((x, zz, h))
    return P, hi

STRANDS = (11.86, 11.98, 12.03, 12.08, 12.12, 12.17, 12.23, 12.31, 12.44)                      # seconds in which a string of slime between jaws and queen gives way
mark = {}; stare = path(T, [(18.90, 0), (19.03, 36), (21.6, 36)], .015)                          # degrees each eye turns forward: they are there before the head is


def hand(sd):
    """Where a wrist is: out to the side, ahead, over the ground. It rises softly and comes down faster and faster: a hand that is put down with all her weight behind it."""
    K = HANDS[sd]; at_ = np.tile(A((7.3, 3.7), float), (n, 1)); up = np.full(n, 6.4); was, h0 = A((7.3, 3.7)), 6.4
    for s_, e_, x_, z_, h, high in K:
        g = np.clip((T - s_) / (e_ - s_), 0, 1); m = T >= s_; at_[m] = (was + (A((x_, z_)) - was) * sm(np.clip(g / .84, 0, 1))[:, None])[m]; peak = .62 if e_ == SLAM else .50 if h0 < 3 else .06; top = max(h0, h) + high; rise = h0 + (top - h0) * sm(g / peak); fall = h + (top - h) * (1 - np.clip((g - peak) / (1 - peak), 0, 1) ** 2.1); up[m] = np.where(g < peak, rise, fall)[m]; was, h0 = A((x_, z_)), h
    return at_, up


W_AT, W_UP = {}, {}
for sd in (1, -1): W_AT[sd], W_UP[sd] = hand(sd)
W_ON = {1: path(T, [(9.225, 0), (9.35, 1), (21.6, 1)], .015), -1: path(T, [(9.235, 0), (9.375, 1), (21.6, 1)], .015)}

W_ELBOW = {1: path(T, [(9.2, .8, .9, -.8), (9.42, .6, 2.2, -.35), (16.6, .6, 2.2, -.35), (17.0, .7, 2., -.6), (17.4, .7, 2., -.6), (17.8, .8, 2., -.4), (18.8, .7, 2.2, -.25), (21.6, .7, 2.2, -.25)]), -1: path(T, [(9.23, .8, .9, -.8), (9.45, .6, 2.2, -.35), (16., .6, 2.2, -.35), (18.8, .7, 2.3, -.35), (21.6, .7, 2.3, -.35)])}      # which way each elbow points: out, up, ahead
AIR = (58, 46, 34, 22); rock = lambda t0, how: how * np.exp(-5.5 * np.maximum(T - t0, 0)) * np.sin(2 * np.pi * 2.6 * np.maximum(T - t0, 0)); W_FAN = {sd: path(T, [(9.25, -16, 1.45), (9.42, -15, 1.42), (9.56, -8, 1.3), (9.78, 3, 1.2), (10.0, 5, 1.15), (10.42, -5, 1.05), (10.56, -6, 1.05), (10.80, 13, 1.30), (11.1, 4, 1.22), (11.6, 7, 1.2), (12.0, 0, 1.2), (12.2, 9, 1.28), (12.6, 5, 1.22), (18.1, 5, 1.22), (18.85, 12 if sd > 0 else 14, 1.7 if sd > 0 else 1.8), (21.6, 13, 1.75)]) - np.stack([sum(rock(h[1], 7. * BLOW.get(h[1], .55)) for h in HANDS[sd]), 0 * T], 1) + np.stack([sd * 7. * spring(JERK[:, 1] / 13., 11., .35), 0 * T], 1) for sd in (1, -1)}      # how high and how wide the fan behind each hand is held; it swings on when the hand stands

DOWN = {sd: HANDS[sd][0][1] for sd in (1, -1)}; LAID = {}; W_LAY = {sd: path(T, [(DOWN[sd] - .165, 0), (DOWN[sd], 1), (21.6, 1)], .012) for sd in (1, -1)}      # when each hand first stands, how its fan lies then (in the world), and how far the fan is on its way there


def spread(D, t, x):
    """The turns of hand and fingers against the forearm D -> the same turns in the body's frame."""
    h = 'wing_hand_' + x; W = {h: D @ t[h]}
    for k in (1, 2, 3, 4):
        g = W[h]
        for j in (1, 2, 3, 4): n = f'wing_finger{k}_{j}_{x}'; g = W[n] = g @ t[n]
    return W


def lay_over(n, P, Q, w):
    """From one lie of a finger to another: where it points and which side is up each go the short way (as one turn the two would throw the tip high up)."""
    if w <= 0: return P
    a = r.dir(n); u = unit(UP - a * (a @ UP)); e = np.stack([a, u, np.cross(a, u)], 1); F, G_ = P @ e, Q @ e
    def way(b, c): an = np.arccos(np.clip(b @ c, -1, 1)); return c if an < 1e-5 else (np.sin((1 - w) * an) * b + np.sin(w * an) * c) / np.sin(an)
    d = unit(way(F[:, 0], G_[:, 0])); m = way(F[:, 1], G_[:, 1]); m = unit(m - d * (d @ m)); return np.stack([d, m, np.cross(d, m)], 1) @ e.T


def gather(D, W, x):
    """And back: turns in the body's frame -> each against the bone it hangs on."""
    h = 'wing_hand_' + x; t = {h: D.T @ W[h]}
    for k in (1, 2, 3, 4):
        g = W[h]
        for j in (1, 2, 3, 4): n = f'wing_finger{k}_{j}_{x}'; t[n] = g.T @ W[n]; g = W[n]
    return t


def pose(i, feet):
    """The Flight's pose with the ground in it. feet: where each sole goes (from the first pass), or None in the air. -> joints in the body's frame, rig units"""
    a = f.arch[i] * .35 * air[i]; w = air[i]; t = {'pelvis': lean_left(f.rock[i] * .5 * w) @ nose_up((2 + f.nod[i]) * w)}; bow_ = np.clip(acc[i, 1] * .05, -4, 6) * (1 - w); t.update({k: nose_up(a * v + bow_ * v * .8) for k, v in zip(SPINE, (-.6, -.2, .3, .6, .6))}); aims = {}; Rt = R[i].T
    g = float(sm((T[i] - 7.5) / .33))
    if g < 1:                                                                               # as the air had it: counted from her body
        Y = np.cumsum(f.neck_yaw[i]); rl = f.head_roll[i]; aims.update({k: to_left(w_) @ lean_left(-rl * (j / 11.) ** 1.5 * .55) @ nose_up(b - e) for j, (k, w_, b, e) in enumerate(zip(NECK, Y, f.neck[i], q['neck_up']))}); aims['head'] = to_left(Y[-1] + f.neck_yaw[i, -1] * 1.5) @ lean_left(-rl) @ nose_up(f.head[i] - q['pitch']); aims.update({k: to_left(w_) @ nose_up(e - b) for k, w_, b, e in zip(TAIL, f.tail_yaw[i], f.tail[i], q['tail_up'])})
    if g > 0:                                                                               # against the ground
        W_ = {k: Rt @ to_left(y1) @ lean_left(-HR[i] * (j / 11.) ** 1.5 * .55) @ nose_up(b - e) for j, (k, y1, b, e) in enumerate(zip(NECK, NY[i], NA2[i], q['neck_up']))}; W_['head'] = Rt @ to_left(HL[i]) @ lean_left(-HR[i]) @ nose_up(HU[i] - q['pitch']); W_.update({k: Rt @ to_left(y1) @ nose_up(e - b) for k, y1, b, e in zip(TAIL, SY[i], TA[i], q['tail_up'])}); aims = {k: blend(aims[k], v, g) for k, v in W_.items()} if g < 1 else W_
    jw = f.jaw[i]; t['jaw'] = nose_up(q['jaw'] - jw); up = np.tanh(jw / 2.2) * (1 - 1.6 * sm(jw / 44.)); t.update(tongue_1=nose_up(8 * up), tongue_2=nose_up(-5 * up), tongue_3=nose_up(-3 * up))
    if stare[i] > .01: e_ = nose_up(-stare[i] * .22); t.update(eye_L=e_ @ to_left(-stare[i]), eye_R=e_ @ to_left(stare[i]))
    if f.C['lids'][i] > .001: t.update(blink(r, f.C['lids'][i]))
    b = f.breath[i] * air[i] + (.5 + .5 * hb[i]) * 1.8 * breathe[i] + 3.8 * inhale[i]; th = f.C['throat'][i]; mv = {'pelvis': (f.sway[i] * w, f.y[i] * w, f.z[i] * w), 'ribs_L': (.045 * b, 0, 0), 'ribs_R': (-.045 * b, 0, 0), 'belly': (0, -.03 * b, 0), 'throat_1': (0, -.05 * th, 0), 'throat_2': (0, -.13 * th, 0), 'throat_3': (0, -.12 * late_at(f.C['throat'], i, .12), 0)}
    t.update({'wing_root_' + x: turn((0, 0, 1), sd * SHRUG * W_ON[sd][i]) for sd, x in ((1, 'L'), (-1, 'R')) if W_ON[sd][i] > .001})
    body = r.pose(t, moves=mv)
    for sd, x in ((1, 'L'), (-1, 'R')):
        M3 = np.diag((sd, 1, 1.)); X = A((sd, 1, 1.)); th_, sh_, ft_, sp, cu = f.legs[sd][i]; dr = lambda a_, o_: M3 @ A((np.sin(rad(o_)), -np.cos(rad(a_)) * np.cos(rad(o_)), np.sin(rad(a_)) * np.cos(rad(o_)))); L3 = (dr(th_, sp), dr(sh_, sp * .25), dr(ft_, sp * .1))
        if feet is not None:
            j = r.i('thigh_' + x); hip = body[j, :3, :3] @ r.head[j] + body[j, :3, 3]; ball = (Rt @ (feet[sd][0] - p[i]) + PIVOT) / Z; fdir = Rt @ feet[sd][1]; ank = ball - fdir * q['leg'][2]; d0 = ank - hip; l = np.linalg.norm(d0); m_ = .965 * (q['leg'][0] + q['leg'][1]); l2_ = l if l < .8 * m_ else .8 * m_ + .2 * m_ * np.tanh((l - .8 * m_) / (.2 * m_)); ank2 = hip + d0 / l * l2_; u_, v_, _ = reach(hip, ank2, q['leg'][0], q['leg'][1], A((.34, .15, 1.)) * X); k = feet[sd][2]; L3 = tuple(unit(a_ * (1 - k) + b_ * k) for a_, b_ in zip(L3, (u_, v_, fdir))); cu = cu * (1 - k) + feet[sd][3] * k
        aims['thigh_' + x], aims['lower_leg_' + x], aims['hind_foot_' + x] = L3
        for k in (1, 2, 3, 4):
            for j in (1, 2, 3): t[f'toe{k}_{j}_{x}'] = nose_up((-cu if k < 4 else cu * .8) * (.8 + .25 * j) * .6)
        w_ = {k: v[i] for k, v in f.W[sd].items() if k not in ('fill',)}
        def bone(nm, e, b_, tl): e, b_ = rad(e), rad(b_); return M3 @ turned(r.dir(nm), A((np.cos(e) * np.cos(b_), np.sin(e), -np.cos(e) * np.sin(b_))), A((-np.sin(e), np.cos(e), tl))) @ M3
        Da, Df, g = bone('wing_arm_L', w_['ea'], w_['wa'], w_['ta']), bone('wing_forearm_L', w_['ef'], w_['wf'], w_['tf']), W_ON[sd][i]; fa = ang(r.dir('wing_forearm_L')); fin = {'wing_hand_' + x: M3 @ to_left(-w_['hand']) @ M3}
        for k in range(4):
            was = w_['hand']
            for j in range(4): nm = f'wing_finger{k+1}_{j+1}_L'; rd = r.dir(nm); gg = fa + w_['want'][k, j] - ang(rd); fin[nm[:-1] + x] = M3 @ to_left(-(gg - was)) @ turn(unit(np.cross(rd, UP)), w_['bend'][k, j] * (1 - .6 * g)) @ M3; was = gg
        if g > .001:
            j = r.i('wing_arm_' + x); shd = body[j, :3, :3] @ r.head[j] + body[j, :3, 3]; wr = A((sd * W_AT[sd][i][0], .30 + W_UP[sd][i], W_AT[sd][i][1])); wr = (Rt @ (wr - p[i]) + PIVOT) / Z; br = 2.2 * f.W[sd]['L'][i, 1]; Pa, Pf, Pt = planted(r, q, shd, wr, x, W_ELBOW[sd][i], (None, (1, .14, .32)), -34, fans=(W_FAN[sd][i, 0] + 2.5 * hb[i] * breathe[i], W_FAN[sd][i, 1], AIR)); Wa, Wp = spread(Df, fin, x), spread(Pf, Pt, x); Da, Df = blend(Da, Pa, g), blend(Df, Pf, g); fin = Pt
            if i <= k_(DOWN[sd]):                                                      # while the arm still falls the fan is already on its way to where it will lie when the hand stands, not to where the falling forearm points
                if i == k_(DOWN[sd]): LAID[sd] = {k: R[i] @ v for k, v in Wp.items()}
                elif sd not in LAID: pose(k_(DOWN[sd]), None)
                fin = gather(Df, {k: lay_over(k, Wa[k], Rt @ LAID[sd][k], W_LAY[sd][i] if i < k_(DOWN[sd]) else 1.) for k in Wa}, x)
        aims['wing_arm_' + x], aims['wing_forearm_' + x] = Da, Df; t.update(fin)
    M = r.pose(t, aims, moves=mv)
    for sd, x in ((1, 'L'), (-1, 'R')): h_ = float(sm((W_UP[sd][i] - (1.15 if SLAM - .1 < T[i] < HANDS[1][3][0] + .1 and sd > 0 else 0.)) / .7)); claw(r, M, x, Rt @ A(((.30 + .36 * h_) * sd, -.12 + .34 * h_, .94 - .16 * h_)), W_ON[sd][i])      # thumb claws lie ahead of a hand that stands
    for sd, x in ((1, 'L'), (-1, 'R')) if feet is not None else ():                       # the toes lie on what is under them
        for k in (1, 2, 3, 4):
            m = r.i(f'toe{k}_1_{x}'); D = M[m, :3, :3].copy(); a_ = D @ r.head[m] + M[m, :3, 3]; mv4 = np.eye(4); mv4[:3, :3] = blend(D, Rt @ to_left(sd * 9) @ nose_up(-feet[sd][4]) @ t[f'toe{k}_1_{x}'], feet[sd][2]) @ D.T; mv4[:3, 3] = a_ - mv4[:3, :3] @ a_
            for j in (1, 2, 3): m = r.i(f'toe{k}_{j}_{x}'); M[m] = mv4 @ M[m]
    if swell_on[i] > .01:
        for j, k in enumerate(NECK):
            e = .16 * swell_on[i] * np.exp(-((j - swell[i]) / (1.15 if T[i] < 18 else 2.3)) ** 2)
            if e > .002: m = r.i(k); D = M[m, :3, :3].copy(); h = D @ r.head[m] + M[m, :3, 3]; ax = r.dir(k); Q = np.eye(3) * (1 + e) - e * np.outer(ax, ax); M[m, :3, :3] = D @ Q; M[m, :3, 3] = h - D @ Q @ r.head[m]
    return M


def sole_world(M, i, sd): j = r.i('hind_foot_' + ('L' if sd > 0 else 'R')); P = (M[j, :3, :3] @ r.tip[j] + M[j, :3, 3]) * Z; e = M[j, :3, :3] @ r.dir('hind_foot_' + ('L' if sd > 0 else 'R')); return p[i] + R[i] @ (P - PIVOT), R[i] @ e


def calm(M, wide=2.2):
    """Where an arm is bent sharply the slack skin behind it can fold over from one picture to the next. Against the bone it hangs on it gives way over a few pictures instead."""
    n = int(3 * wide); g = np.exp(-.5 * (np.arange(-n, n + 1) / wide) ** 2); g /= g.sum(); M = M.copy()
    for i, k in enumerate(r.names):
        if k.startswith(('wing_skin4', 'wing_skin5')): L = np.linalg.inv(M[:, r.parent[i]]) @ M[:, i]; L = np.stack([np.convolve(np.pad(v, n, 'edge'), g, 'valid') for v in L.reshape(len(L), 16).T], 1).reshape(-1, 4, 4); M[:, i] = M[:, r.parent[i]] @ L
    return M


def perform(a, b, fps=FPS):
    """-> joints in the world of the stage, metres (pictures, joints, 3, 4)"""
    x = (played(a + np.arange(int(round((b - a) * fps))) / fps) + PRE) * HZ; lo = np.floor(x + 1e-4).astype(int); w = np.clip(x - lo, 0, 1)[:, None, None, None]; B, ST = act(lo)
    if (w > 1e-3).any():                                                                    # where the clock of the film runs slower or faster a picture falls between two steps: taken from the nearer one, everything fast would stutter
        C = act(lo + 1)[0]; M = (1 - w) * B + w * C; u, _, v = np.linalg.svd(M[..., :3]); M[..., :3] = u @ v; B = np.where(w > 1e-3, M, B)
    return B, np.round(x).astype(int), ST


def act(I):
    """The performance at these steps."""
    M0 = pose(k_(HIT), None); hit = {sd: sole_world(M0, k_(HIT), sd) for sd in (1, -1)}; mark['soles at the strike'] = {sd: hit[sd][0].round(2).tolist() for sd in hit}; dy = {sd: hit[sd][0][1] - sole[k_(HIT)] for sd in hit}
    ST = {}
    for sd in (1, -1):
        P0 = hit[sd][0]; X0 = P0[0]; Z0 = P0[2]
        if sd > 0: K = [(0, 0, X0, Z0, 0.), (9.62, 9.94, 1.55, ZF - .1, 0., .4), (15.96, 16.44, 1.65, ZF + 1.3, 0., .35), (18.30, 18.86, 1.75, ZF + 3.3, 0., .35)]
        else: K = [(0, 0, X0, Z0, 0.), (9.98, 10.28, -1.45, ZF + .1, 0., .35), (11.74, 11.98, -1.4, ZF + .45, 0., .3), (14.05, 14.4, -1.5, ZF + .9, 0., .3), (17.66, 18.16, -1.4, ZF + 2.4, 0., .35)]
        P, hi = steps(K); P[:, 2] -= (FLOOR - .14) * (T >= CUT - 1e-6) * (NEARER > 1.2) * (1 - sm((T - K[-1][0]) / (K[-1][1] - K[-1][0])))        # where she lies nearer, the hind feet stand on the ground behind her until they step onto her
        ST[sd] = np.stack([P[:, 0], sole + P[:, 2] + hi + dy[sd] * np.exp(-tau / .08), P[:, 1] + shove], 1) + np.c_[drag[:, 0], 0 * T, drag[:, 1]] * .8 * (hi < .02)[:, None] * 1.; ST[(sd, 'up')] = hi; ST[(sd, 'flat')] = np.clip(-P[:, 2] / (FLOOR - .14), 0, 1)
    out = np.empty((len(I), len(r.names), 4, 4)); feetT = path(T, [(9, 0), (9.12, 16), (10, 17), (21.6, 17)]); rest_dir = r.dir('hind_foot_L')
    for m, i in enumerate(I):
        feet = None
        if T[i] >= HIT - 1e-9:
            feet = {}
            for sd in (1, -1): k = float(sm(tau[i] / .10)); e0 = hit[sd][1]; e1 = unit(rest_dir * A((sd, 1, 1.)) + A((0, 0, .12 * (pitch[i] / 20.)))); u_ = float(sm(tau[i] / .30)); feet[sd] = (ST[sd][i], unit(e0 * (1 - u_) + e1 * u_), k, float(feetT[i]) * (1 - .8 * np.tanh(ST[(sd, 'up')][i] / .35)) * (1 - ST[(sd, 'flat')][i]), 5. * (1 - ST[(sd, 'flat')][i]) - 30 * np.tanh(ST[(sd, 'up')][i] / .35))
        out[m] = pose(i, feet)
    U = np.einsum('tba,b->ta', R[I], UP); high = lambda P: ((P * Z - PIVOT) * U).sum(1) / Z + p[I, 1] / Z; [off_floor(r, out, high, U, sd, sm((T[I] - 8.7) / .2)) for sd in (1, -1)] if T[I[-1]] > 8.8 else None
    out = f.skin.follow(out, {k: {u: v[I] for u, v in f.W[k]['fill'].items()} for k in (1, -1)}, {k: f.W[k]['press'][I] for k in (1, -1)}); out = calm(out) if len(out) > 12 else out; B = out[:, :, :3].copy(); B[..., 3] *= Z; B[..., 3] -= PIVOT; B = np.einsum('tab,tjbc->tjac', R[I], B); B[..., 3] += p[I][:, None]; return B, ST


def jaws(B):
    """Where the front of the mouth is, between the jaws."""
    j, k = r.i('head'), r.i('jaw'); u_, l_ = A((0, 5.42, 9.1)), A((0, 5.12, 9.05)); return .5 * (np.einsum('tab,b->ta', B[:, j, :, :3], u_) + B[:, j, :, 3] + np.einsum('tab,b->ta', B[:, k, :, :3], l_) + B[:, k, :, 3])


def tip_of(B, name): return np.einsum('tab,b->ta', B[:, r.i(name), :, :3], r.tip[r.i(name)] * Z) + B[:, r.i(name), :, 3]


def her(B, I, ST, when, fps=FPS):
    """The queen's tables, for queen.py: at every picture. when: its second in the film (the clock of the performance stands still while a hit is held)."""
    LIE = (('spine_003', 1.95, 1.7), ('spine_005', 2.6, 2.1), ('neck_002', 1.9, 1.7), ('neck_004', 1.55, 1.4), ('neck_006', 1.35, 1.25), ('neck_008', 1.2, 1.1), ('neck_010', .83, .95), ('neck_012', .74, .9)); at_j = lambda k: np.einsum('tab,b->ta', B[:, r.i(k), :, :3], r.head[r.i(k)] * Z) + B[:, r.i(k), :, 3]
    on = np.stack([np.c_[P[:, 0], P[:, 1] - d, P[:, 2], np.full(len(I), w)] for k, d, w in LIE for P in (at_j(k),)], 1); chin = (T[I] > 8.9) & (T[I] < 9.9); on[~chin, -1, 1] += 3.; t = T[I]; hold = (t > SLAM - .02) & (t < HANDS[1][3][0] + .1); w_ = tip_of(B, 'wing_forearm_L'); on = np.concatenate([on, np.where(hold[:, None], np.c_[w_[:, 0], w_[:, 1] - .30, w_[:, 2], np.full(len(I), .95)], (0, 9., 0, .95))[:, None]], 1); J = jaws(B); sh = nearer[I]; on[..., 2] -= sh[:, None]; own = J - np.outer(sh, (0, 0, 1)); flat = np.clip((BACK - sole[I]) / (BACK - FLOOR), 0, 1.2) * (t > HIT); feet = np.stack([np.c_[ST[sd][I] - np.outer(sh, (0, 0, 1)), (t > HIT) * (1 - np.minimum(ST[(sd, 'up')][I] / .25, 1)) * np.where(ST[sd][I][:, 1] < FLOOR - .5, 0, 1)] for sd in (1, -1)], 1); at_, pull, hole = [], [], []
    for s, e in ((10.725, 11.96), (13.66, 14.16), (15.64, 15.94), (17.66, 18.06)):
        i, j = np.searchsorted(t, s), np.searchsorted(t, e); a_ = own[min(i, len(J) - 1)]; P = np.zeros((len(t), 3)); P[i:j] = own[i:j] - a_ - (np.c_[drag[I], 0 * t][:, [0, 2, 1]][i:j] if s < 11 else 0); m = np.arange(len(t)) - j; back = m >= 0; u_ = m[back] / fps; P[back] = (own[min(j, len(J) - 1)] - a_) * (np.exp(-9 * u_) * np.cos(2 * np.pi * 4.2 * u_))[:, None] * .55; at_.append(a_); pull.append(P); hole.append(sm((t - e) / .12))
    kicks = A([(in_film(s_), *w_, how, wide) for s_, w_, how, wide in ((9.265, (0., 2.6, 2.6), 1., 2.6), (10.715, tuple(own[min(np.searchsorted(t, 10.72), len(t) - 1)]), 1., .95), (13.62, tuple(own[min(np.searchsorted(t, 13.64), len(t) - 1)]), .5, .8))]); return dict(t=t, flat=flat, shove=shove[I] * 1.26, stand=A((0, 0, -.6)), feet=feet, on=on, strike=A(in_film(HIT)), kicks=kicks, grip=GRIP[I] * sm((T[I] - 10.74) / .14), mouth=np.stack([np.einsum('tab,b->ta', B[:, r.i('head'), :, :3], A(v)) + B[:, r.i('head'), :, 3] for v in ((0, 5.72, 7.9), (0, 5.45, 9.4), (.26, 5.45, 9.4))], 1), hold=sm((when - 10.635) / .05) * (1 - sm((when - 11.955) / .05)), low=(T[I] < CUT) * sm((T[I] - 9.1) / .15), splat=path(T, [(9.02, 0), (9.27, 1), (9.31, 1), (9.62, .10), (9.8, .16), (10.1, 0)], .008)[I], drag=drag[I], **{'bite.at': A(at_), 'bite.pull': np.stack(pull, 1), 'bite.hole': np.stack(hole, 1)}), J


def moments(B, t):
    """When something happens that is heard or splashes: name, second of the gap, and where on the stage (metres)."""
    at_ = lambda k, s, tip=True: (B[k, r.i(s), :, :3] @ ((r.tip if tip else r.head)[r.i(s)] * Z) + B[k, r.i(s), :, 3]); J = jaws(B); out = []; t = played(t); k = lambda s: min(int(np.searchsorted(t, s - 1e-6)), len(t) - 1)
    def add(n, s, where): out.append(dict(name=n, t=round(in_film(s), 3), at=[round(float(x), 2) for x in where]))
    add('rolls over', O + .4, at_(k(O + .4), 'spine_004')); add('wings half folded', 4.6, at_(k(4.6), 'spine_004')); add('wings folded', 5.6, at_(k(5.6), 'spine_004')); add('throat glows', 5.4, J[k(5.4)]); add('fire on', 6.0, J[k(6.0)]); add('fire off', 8.35, J[k(8.35)]); add('wings thrown open', 7.92, at_(k(7.92), 'spine_004')); add('wings full', 8.25, at_(k(8.25), 'spine_004')); add('feet strike', HIT, .5 * (at_(k(HIT), 'hind_foot_L') + at_(k(HIT), 'hind_foot_R')))
    y_ = B[:, r.i('head'), 1, :3] @ (r.head[r.i('head')] * Z) + B[:, r.i('head'), 1, 3]; m = np.where((t > 9.2) & (t < 9.6))[0]; q_ = m[y_[m].argmin()]; add('breast and neck strike', t[q_], J[q_])
    for sd, x in (('left', 'L'), ('right', 'R')): w = np.einsum('b,tb->t', r.tip[r.i('wing_finger2_4_' + x)] * Z, B[:, r.i('wing_finger2_4_' + x), 1, :3]) + B[:, r.i('wing_finger2_4_' + x), 1, 3]; m = np.where((t > 9.2) & (t < 9.9))[0]; m = m[w[m].argmin()]; add(f'{sd} wing slaps the ground', t[m], at_(m, 'wing_finger2_4_' + x))
    for sd, x, side_ in ((1, 'L', 'left'), (-1, 'R', 'right')):
        for m_, h in enumerate(HANDS[sd]): add(f'{side_} hand strikes the queen' if h[1] == SLAM else f'{side_} wrist stands', h[1], at_(k(h[1]), 'wing_forearm_' + x)); add(f'{side_} wrist leaves', h[0], at_(k(h[0]), 'wing_forearm_' + x)) if m_ else None
    for n_, s in (('body strikes', 9.265), ('head highest', 10.45), ('head shoots down', 10.535), ('jaws strike', 10.715), ('jerk 1', 10.93), ('jerk 1 stops', 11.09), ('jerk 2', 11.20), ('jerk 2 stops', 11.42), ('pulls', 11.64), *[(f'strand {i + 1} snaps', x) for i, x in enumerate(STRANDS)], ('head up with the piece', 12.22), ('shakes it', 12.32), ('shakes it back', 12.415), ('throws it back', 12.56), ('gulps', 12.66), ('gulps again', 12.86)): add(n_, s, J[k(s)])
    for n_, s, x in (('left foot stands', 9.90, 'L'), ('right foot stands', 10.24, 'R'), ('right foot stands', 11.94, 'R'), ('right foot stands', 14.36, 'R'), ('left foot stands', 16.42, 'L'), ('right foot stands', 18.12, 'R'), ('left foot stands', 18.82, 'L')): add(n_, s, at_(k(s), 'hind_foot_' + x))
    for i_, (a_, b_, c_) in enumerate(((10.715, 11.97, 12.62), (13.62, 14.16, 14.95), (15.58, 15.94, None), (17.62, 18.06, None)), 1): add(f'bite {i_}', a_, J[k(a_)]); add(f'tears off {i_}', b_, J[k(b_)]); add(f'swallows {i_}', c_, at_(k(c_), 'neck_010')) if c_ else None
    add('head snaps', 18.97, J[k(18.97)]); add('head stands still', 19.10, J[k(19.10)]); add('neck comes out', 19.42, J[k(19.42)]); add('breath in', 20.1, J[k(20.1)]); add('jaws open', 20.52, J[k(20.52)]); add('fire on', 20.6, J[k(20.6)]); return sorted(out, key=lambda e: e['t'])


if __name__ == '__main__':
    t0 = time.time(); out = sys.argv[1]; a, b = [float(x) for x in sys.argv[2:4]] + [0., END][len(sys.argv[2:4]):]; os.makedirs(out, exist_ok=True); print('WAY at', *(f"{s}: {np.round(p[k_(s)], 1).tolist()} {np.linalg.norm(v_all[k_(s)]):.0f} m/s nose {pitch[k_(s)] if s > 8 else air_pitch[k_(s)]:.0f}" for s in (0, 2.4, 4, 6, 7.5, 8.4, 9.0, 9.2, 9.5, 10, 10.7, 12, 15, 17, 18, 19.6)), sep='\n  '); print('STRIKE lowest', y[i0:k_(10.)].min().round(2), 'at', T[i0 + y[i0:k_(10.)].argmin()].round(2), 'then up to', y[k_(9.4):k_(10.3)].max().round(2), 'hardest', round(pr.max() / G, 1), 'g; neck root', HOME.round(2), 'hunter', round(float(ups), 1), round(float(lefts), 1), '; floor hits: neck', [(round(float(T[a0 + i]), 2), round(v, 1)) for i, v in hN][:4], 'tail', [(round(float(T[a0 + i]), 2), round(v, 1)) for i, v in hT][:8], round(time.time() - t0, 1), 's', flush=True)
    B, I, ST = perform(a, b); t_ = a + np.arange(len(B)) / FPS; Q, J = her(B, I, ST, t_); Q['t'] = t_; np.savez(f'{out}/queen_.npz', **Q); np.savez(f'{out}/raw_.npz', B=B.astype('f4'), t=t_, heat=f.heat[I], fire=fire_on[I], jaws=J); [os.replace(f'{out}/{k}_.npz', f'{out}/{k}.npz') for k in ('queen', 'raw')]; json.dump(moments(B, t_), open(f'{out}/events.json', 'w'), indent=1) if a == 0 and b == END else None; print('DONE', len(B), 'pictures', mark, round(time.time() - t0, 1), 's')
