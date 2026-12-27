# SPDX-License-Identifier: MIT
"""python3 link.py [clip ...]: from one way of beating into another, as clips of their own. Kiln fades every change of state in a straight line, over loops whose beats differ in length: from hovering into flapping that throws the head with 13 g.
A link starts like the state it comes from, goes over beat by beat and softly, and ends like the state it leads to. So both changes around it are between two pictures that are nearly the same, and any fade will do.
Neither of the two states is touched. A clip runs on for one beat after `next`, so that a late mod or a slow server shows nothing."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE]
import fly

S = fly.R.smooth; D = dict; START = .90                            # the part of a beat a link begins with: steer.LEAVE lets the wings go between .80 and .98
LINKS = D(hover_off=D(a='hover', b='flap', over=1.40, beats=3),    # setting off: the nose comes down, the legs go back, the strokes get longer
          harder=D(a='flap', b='flap_hard', over=1.05, beats=2),
          easier=D(a='flap_hard', b='flap', over=1.05, beats=2),
          rein_in=D(a='glide', b='brake', over=.95, wait=.16, beats=2),      # out of the glide, which has no beat to wait for: begins at once
          tuck=D(a='glide', b='stoop', over=.80, wait=.10, next=1.0, own='tuck'),       # into the fast dive and out of it: no beats at all, and moves of their own (swoop.py)
          unfurl=D(a='stoop', b='glide', over=.80, wait=.06, next=1.25, own='unfurl'),
          surge_up=D(a='flap', b='flap', over=.84, next=.86, own='surge_up', asked=True),      # one strong beat because a key asks for it: out of any look in the air, so no look leads into it by itself
          leap_fly=D(a='takeoff_run', b='flap', over=.70, next=.88, own='leap_fly', asked=True),   # out of the horse's own leap; like takeoff_run it begins without a lean
          hit_air=D(a='flap', b='flap', over=.90, next=1.00, own='hit_air', asked=True),        # a blow taken in the air, out of any look with open wings; the wings beat on
          water_off=D(a='takeoff_run', b='flap', over=.70, next=.91, own='water_off', asked=True))   # out of deep water (water.py); it begins without a lean, as the swimming has none
AFTER = .75                                                        # seconds such a clip runs on after `next`
under = lambda s, x, y: (x, y if s not in fly.STATES or y in fly.STATES[s][3] else 0)     # the brake knows no climb, the fast dive nothing above level
long = lambda s: fly.STATES[s][1] / fly.BEATS[s]                  # seconds of a beat
CLIPS = {s + {-1: '_dive', 0: '', 1: '_climb'}[y] + fly.SIDE[x]: (s, x, y) for s in LINKS for x in (-1, 0, 1) for y in (-1, 0, 1)}


def names(state):
    return {(x, y): n for n, (s, x, y) in CLIPS.items() if s == state}


def grid(state):
    """Of a beating or gliding state or of a link: (places on `turn`, places on `climb`, {(turn, climb): clip})"""
    return ((-1, 0, 1), (-1, 0, 1), names(state)) if state in LINKS else (*fly.STATES[state][2:], fly.names(state))


def step(state, goal):
    """The look to show next on the way from one to the other. Out of a link it goes on once the link is over."""
    now = LINKS[state]['b'] if state in LINKS else state
    if goal == 'flap_hard' and now == 'hover':
        return 'hover_off'
    return next((s for s, q in LINKS.items() if (q['a'], q['b']) == (now, goal) and 'asked' not in q), goal)


def leave(state, into):
    """Seconds after a link began at which the next look may begin: another link joins in a little before the beat, like after any flapping."""
    if 'next' in LINKS[state]:
        return LINKS[state]['next']
    t, p, _, _ = course(state); return float(np.interp(LINKS[state]['beats'] - (1 - START) * (into in LINKS), p, t))


def course(state):
    """(seconds, beats since the first one began, how much of the new state) for each frame, and the moment in which the new state may take over: its beat begins there."""
    q = LINKS[state]
    if 'next' in q:
        t = np.arange(round((q['next'] + AFTER) * fly.FPS) + 1) / fly.FPS; return t, t / q['next'], np.array([S(x, q.get('wait', 0.), q['over']) for x in t]), q['next']
    tb = long(q['b']); ta = long(q['a']) if q['a'] in fly.BEATS else tb; t = [0.]; p = [START if q['a'] in fly.BEATS else 0.]
    while p[-1] < q['beats'] + 1:
        w = S(t[-1] + .5 / fly.FPS, q.get('wait', 0.), q['over']); p.append(p[-1] + ((1 - w) / ta + w / tb) / fly.FPS); t.append(t[-1] + 1 / fly.FPS)
    t, p = np.array(t), np.array(p); return t, p, np.array([S(x, q.get('wait', 0.), q['over']) for x in t]), float(np.interp(q['beats'], p, t))


def times(state):
    """Where the two loops stand in each frame. They count from the beat they join in, so that the new state goes on where the link leaves it."""
    q = LINKS[state]; t, p, w, _ = course(state); return (p + 1) * long(q['a']) if q['a'] in fly.BEATS else t, (p - q['beats']) * long(q['b']), w


def key(clip):
    """Changes with what this clip is made of; a new link leaves the clips of the others as they are."""
    import hashlib
    import inspect
    import ground
    import swoop
    import water
    s, x, y = CLIPS[clip]; q = LINKS[s]; f = [course, _own, swoop.over, swoop.build, getattr(swoop, q['own'], None) or getattr(water, q['own'])] if 'own' in q else [course, times, _make]
    return hashlib.sha256(repr((q, START, AFTER if 'own' in q else 0, [fly.key(fly.names(q[k])[under(q[k], x, y)]) if q[k] in fly.STATES else ground.key() for k in 'ab'], [inspect.getsource(k) for k in f] + ([inspect.getsource(water.joined), inspect.getsource(swoop.surge_up), water.LATE, water.DANGLE, ground.AFLOAT, ground.key(True)] if s == 'water_off' else []))).encode()).hexdigest()[:12]


def _own(clip):
    import swoop
    s, x, y = CLIPS[clip]; q = LINKS[s]; rig = fly.rig(); at = lambda e: (lambda t: fly.STATES[q[e]][0](t % fly.STATES[q[e]][1], fly.STATES[q[e]][1], *(float(v) for v in under(q[e], x, y))))
    if s == 'leap_fly':
        f, tilt = swoop.leap_fly(rig, x, y, at('b'), lambda t: S(t, 0., q['over']), q['next'] + AFTER); return rig.names, np.array([[g[j] for j in rig.names] for g in f]), np.array(tilt)
    if s == 'water_off':
        import water
        f, tilt = water.water_off(rig, x, y, at('b'), lambda t: S(t, 0., q['over']), q['next'] + AFTER); return rig.names, np.array([[g[j] for j in rig.names] for g in f]), np.array(tilt)
    f, tilt, _ = swoop.build(rig, lambda t: getattr(swoop, q['own'])(t, x, y, at('a'), at('b'), q['next']), q['next'] + AFTER)
    return rig.names, np.array([[g[j] for j in rig.names] for g in f]), np.array(tilt)


def _make(clip):
    import blend
    if 'own' in LINKS[CLIPS[clip][0]]:
        J, M, tilt = _own(clip); f = os.path.join(fly.KEEP, f'{clip}.npz'); np.savez(f + f'.{os.getpid()}.part.npz', key=key(clip), names=J, M=M, tilt=tilt); os.replace(f + f'.{os.getpid()}.part.npz', f); return clip
    s, x, y = CLIPS[clip]; q = LINKS[s]; g = blend.Graph((q['a'], q['b'])); n = [fly.names(q[k])[under(q[k], x, y)] for k in 'ab']; M = []
    for ta, tb, w in zip(*times(s)):
        m = g.moves(blend.fade(g.at(n[0], ta), g.at(n[1], tb), w)); M.append([m[j] for j in g.names])
    M = np.array(M); f = os.path.join(fly.KEEP, f'{clip}.npz'); np.savez(f + f'.{os.getpid()}.part.npz', key=key(clip), names=g.names, M=M, tilt=M[:, g.names.index('root')]); os.replace(f + f'.{os.getpid()}.part.npz', f); return clip


def ready(want=tuple(CLIPS)):
    """{clip: (joint names, moves, tilt)}"""
    f = lambda n: os.path.join(fly.KEEP, f'{n}.npz'); fly.each(_make, [n for n in want if not os.path.exists(f(n)) or str(np.load(f(n))['key']) != key(n)]); return {n: (lambda z: ([str(x) for x in z['names']], z['M'], z['tilt']))(np.load(f(n))) for n in want}


if __name__ == '__main__':
    print(len(ready(sys.argv[1:] or list(CLIPS))), 'clips', {s: (round(course(s)[3], 3), round(float(course(s)[0][-1]), 3)) for s in LINKS})
