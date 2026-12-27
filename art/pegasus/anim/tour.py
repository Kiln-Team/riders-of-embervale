# SPDX-License-Identifier: MIT
"""The first flight as one ride: up from a stand, flap, glide, hover, down on the spot; then off at a run and down at a run. Each line of STEPS is what the player or the mod wants, and until when.
The states change where the mod would change them: a beating wing in its rising part, a gait with its stride. Used by flight_film.py, jolts.py and clear.py as the plan `tour`."""
import math

import numpy as np

import fly
import ground
import link
import stand
import steer

S = fly.R.smooth; GRAVITY = 9.81
PACE = dict(idle=0., walk=2.4, trot=4.6, canter=7.5, gallop=12., gallop_slow=7.8, canter_slow=5.4, takeoff_run=12., touchdown_run=8.2, takeoff=0., landing=0.)      # metres a second over the ground
AIR = dict(flap=13., glide=13.5, flap_hard=19., brake=2., hover=0.)

# state, turn, climb, until: seconds in this step, or a question to the ride
STEPS = (('idle', 0, 0, 1.6), ('takeoff', 0, 1, lambda q: q['since'] >= MOVE['takeoff']['next'] - 1e-6), ('flap', 0, 1, 3.3), ('flap', -.7, .5, 2.6), ('flap', 0, 0, 1.0), ('glide', 0, 0, 1.6), ('glide', .8, 0, 3.0), ('glide', 0, -.45, lambda q: q['high'] < 13), ('glide', 0, .35, 1.2), ('brake', 0, 0, lambda q: q['speed'] < 3.2),
         ('hover', 0, 0, 1.6), ('hover', -.8, 0, 2.0), ('hover', 0, 0, .7), ('hover', 0, -.75, lambda q: q['high'] < 4.2), ('hover', 0, -.35, lambda q: q['high'] < MOVE['landing']['path'](0) + .55), ('landing', 0, -.35, lambda q: q['since'] >= stand_length('landing')), ('idle', 0, 0, 1.2),
         ('walk', 0, 0, .9), ('canter', 0, 0, 1.2), ('gallop', 0, 0, 1.5), ('takeoff_run', 0, 0, 1.0), ('flap', 0, .8, 3.0), ('flap', .7, 0, 2.2), ('glide', .7, 0, 2.2), ('glide', 0, -.30, lambda q: q['high'] < 6.5), ('glide', 0, .25, .8), ('brake', 0, 0, lambda q: q['high'] < .9), ('touchdown_run', 0, 0, 1.5), ('gallop_slow', 0, 0, 1.0), ('canter_slow', 0, 0, .9), ('trot', 0, 0, 1.2), ('walk', 0, 0, 1.0), ('idle', 0, 0, 1.6))
STATES = sorted({s[0] for s in STEPS} | {link.step(a[0], b[0]) for a, b in zip(STEPS, STEPS[1:])}); MOVE = {}
_L = {}


def stand_length(n):
    return _L[n]


def stride(state):
    return ground.steps(ground.RUN[state]['clip'] if state in ground.RUN else state).get('stride')


def may_leave(state, since):
    """A moment in which the looks may change: the wings on their way up, the off hind hoof coming down."""
    if state in steer.BEATS and state != 'brake':
        return steer.LEAVE[0] <= steer.beat(since, state) <= steer.LEAVE[1]
    if state == 'takeoff_run':                                     # its wings go over into flap, which begins with the wings on their way up
        return steer.LEAVE[0] <= ground.beat_at(state, since) <= steer.LEAVE[1]
    if state in PACE and state not in stand.MOVES and state != 'idle':
        x = stride(state); return since % x < 1 / 60 - 1e-6 or x - since % x < 1e-6
    return True


def ride():
    """[{t, state, t0, fades, turn, climb, yaw, path, x, high, seats, speed}] at 60 a second."""
    rig = fly.rig()
    for n in stand.MOVES:
        m, MOVE[n] = stand.plan(n, rig); _L[n] = m.seconds
    dt = 1 / 60; out = []; v = dict(turn=0., nose=0.); d = dict(v); rein = dict(v); step = 0; begun = 0.; look = state = STEPS[0][0]; t0 = 0.; fades = []; yaw = high = up = speed = extra = base = 0.; x = np.zeros(2); seats = [(state, 0, 0, -9., 0.)]; pick = [0, 0]; i = 0
    while step < len(STEPS):
        t = i * dt; want = STEPS[step]; assert t - begun < 12, ('this step never ends', step, want, high, speed); q = dict(since=t - t0, high=high, speed=speed); done = want[3](q) if callable(want[3]) else t - begun >= want[3]
        if done and (step + 1 == len(STEPS) or STEPS[step + 1][0] == state or look == state and may_leave(state, t - t0)):
            step += 1; begun = t
            if step == len(STEPS):
                break
            want = STEPS[step]
            if want[0] != state:
                if want[0] == 'landing':
                    extra = high - MOVE['landing']['path'](0.)
                fades.append((look, t0, t)); look, state, t0 = link.step(state, want[0]), want[0], t; base = high
        if look != state and t - t0 >= link.leave(look, state) - 1e-6:                    # the way between is over
            fades.append((look, t0, t)); look, t0 = state, t
        since = t - t0; fades = [f for f in fades if t - f[2] < steer.FADE[look]]
        for k, goal in (('turn', want[1]), ('nose', want[2] * fly.PITCH[1 if want[2] > 0 else -1])):
            w = steer.SPRING['turn' if k == 'turn' else 'climb']; rein[k] += dt * steer.REIN * (goal - rein[k]); d[k] += dt * (w * w * (rein[k] - v[k]) - 2 * w * d[k]); v[k] += dt * d[k]
        c = v['climb'] = steer.climb_of(v['nose'])
        for j, k in enumerate(('turn', 'climb')):
            pick[j] = 0 if state not in fly.STATES else int(np.sign(v[k])) if abs(v[k]) > (.32 if pick[j] else .45) and len(link.grid(look)[j]) > 1 else 0
        if seats[-1][:3] != (look, *pick):
            seats.append((look, *pick, t, t0))
        if state in PACE:                                          # on the ground, or on the way from or to it
            speed += (PACE[state] - speed) * dt * (3.2 if state != 'touchdown_run' else 1.8); was = high
            if state == 'takeoff':
                high = base + MOVE['takeoff']['path'](since + dt)
            elif state == 'landing':
                high = MOVE['landing']['path'](since + dt) + extra * (1 - S(since + dt, 0, .6))
            else:
                up += float(np.clip(-max(1.9 * high, .35 * (high > 0)) - up, -9 * dt, 9 * dt)); high = max(high + dt * up, 0.)
            if state in stand.MOVES:
                up = (high - was) / dt
        else:
            bank = math.radians(steer.BANK[state] * v['turn']); speed += ((8.6 if state == 'brake' and STEPS[step + 1][0] == 'touchdown_run' else AIR[state]) + (state not in ('hover', 'brake')) * (6 * max(-c, 0) - 2 * max(c, 0)) - speed) * dt * (1.0 if state != 'brake' else .95)
            slope = 24 * max(c, 0) - 34 * max(-c, 0) - (2.5 if state == 'glide' else 0); goal = steer.HOVER['riseAtClimb1' if c > 0 else 'sinkAtClimbMinus1'] * c if state == 'hover' else max(speed * math.sin(math.radians(slope)), 4.8 * c) if c > 0 else speed * math.sin(math.radians(slope))
            if state == 'brake':
                goal = -min(1.7, .5 + .45 * high) if STEPS[step + 1][0] == 'touchdown_run' else -.6
            up += (goal - up) * dt * 3; high = max(high + dt * up, 0.); yaw += dt * (math.radians(steer.HOVER['turnRateAtTurn1']) * v['turn'] if state == 'hover' else GRAVITY * math.tan(bank) / max(speed, 5))
        x = x + dt * speed * np.array([-math.sin(yaw), math.cos(yaw)]); path = math.degrees(math.atan2(up, max(speed, 6.)))
        out.append(dict(t=t, state=look, t0=t0, fades=list(fades), turn=v['turn'], climb=c, yaw=yaw, path=path, x=x.copy(), high=high, seats=seats[-3:], speed=speed, up=up)); i += 1
    return out


if __name__ == '__main__':
    F = ride(); print(round(F[-1]['t'], 2), 's')
    for a, b in zip([None, *F], F):
        if a is None or a['state'] != b['state']:
            print(f"{b['t']:6.2f}  {b['state']:14s} high {b['high']:6.2f} speed {b['speed']:5.1f} up {b['up']:5.2f}")
