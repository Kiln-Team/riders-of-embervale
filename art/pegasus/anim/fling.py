# SPDX-License-Identifier: MIT
"""flings: a wild pegasus in the air under its first rider, between two throws: it wants them off. Only the wild graph has it (art/anim/bare_graph.py).

It coils and lets go. The wings snatch at the air with one short beat while the head goes down between the knees and is torn up again, the hind legs are drawn up under the belly; then the wings slam down, hard, and both hind legs
shoot out behind. The neck is shaken all the while, the back snakes under it, croup and tail lash.

The sign of a throw is the body: it leans the other way before a bank, dips before a climb, rises before a drop (src/Wild/Air). So the body does none of that here: no roll at all, and never more than QUIET degrees of nose up or down.
It begins on the strong flapping's beat (beatAtStart), or at any time out of the glide or a strong beat upward that is over, and is on that beat again at OVER, so that the flapping goes on from there, or the glide. The clip flies on for a while after that, as the links do, so that a late change shows nothing.

python3 fling.py builds it into the scratch folder and says what it measures; write_clips.py wild writes it into models/pegasus-wild-clips.glb with the others, and models/pegasus-wild.json, what the graph, the recipe and the sounds have to know."""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE]
import fly
import knees
import swoop

D, S, bump = dict, fly.R.smooth, fly.R.bump
NAME, STATE, OVER, AFTER, QUIET, BLEND = 'flings', 'flap_hard', 1.10, .75, 8., .20
T = fly.STATES[STATE][1]; LONG = T / fly.BEATS[STATE]              # its loop, and one beat of it
START = -.10                                                       # where in a beat it begins: the wings are coming up, a tenth before level (steer.LEAVE)
BEAT = ((-1., START - 1 / LONG), (0., START), (.145, .275), (.235, .50), (.330, .735), (.440, 1.0), (.585, 1.275), (.710, 1.50), (.845, 1.735), (OVER, 2.), (OVER + 1, 2 + 1 / LONG))      # seconds -> where in a beat the wings are: a short one, and a long one
POWER = ((-.10, 1.), (.12, .58), (.34, .58), (.58, 1.18), (.86, 1.18), (OVER, 1.))      # how far they swing, against the strong flapping's
SHAKE = 3.4                                                        # times a second the neck is thrown from side to side
HARDEST = .73                                                      # when the wings press hardest: measured, write_beats.py
EARS, FLAT = 135., 27.                                             # laid back along the neck, as on the ground (art/anim/taming.py)


def look(t):
    p = swoop.track(BEAT, t); q = fly.flap(((p - 0.) * LONG) % T, T, 0., 0., strong=1.); g = float(np.interp(t, *zip(*POWER))) * S(t, -.12, .13); W0 = fly.stroke.STILL      # its first picture lies half way between wings that glide and wings that come up from the last beat: both are near, whichever it follows (as in swoop.surge_up)
    coil, shoot = bump(t, .20, .50, .56, .74), bump(t, .57, .74, .80, 1.12); duck, toss, low = bump(t, -.02, .13, .17, .34), bump(t, .16, .36, .42, .64), bump(t, .50, .70, .78, 1.08)
    for W, s in ((q.L, 1), (q.R, -1)):
        for k in W:
            W[k] = W0.get(k, 0.) + (W[k] - W0.get(k, 0.)) * g
        slam = bump(t, .62, .74, .80, .98); fly.add(W, sweep=-7. * slam + 4. * coil, bend=6. * slam, fan=.05 * slam, thumb=8. * slam + 6. * coil, twist=-3. * slam, hand_up=1.6 * math.sin(2 * math.pi * 9. * t + s) * bump(t, .1, .3, .9, 1.1))
        W['fold'], W['slat'], W['wrist'] = max(W['fold'], 0.), max(W['slat'], 0.), max(W['wrist'], 0.)
    b = q.b; on = bump(t, .08, .26, .84, 1.12); wag = lambda late: math.sin(2 * math.pi * SHAKE * (t - .10 - late)) * on
    b.pitch += -2.5 * duck + 4.0 * toss - 5.0 * shoot; b.loin += 9. * coil - 13. * shoot; b.chest += -1.5 * duck + 3.5 * toss - 2. * shoot; b.y += .030 * toss - .020 * coil + .045 * shoot
    b.neck += -21. * duck + 27. * toss - 27. * low; b.crest += 8. * duck - 4. * toss + 7. * low; b.head += -20. * duck + 13. * toss - 7. * low; b.jaw += 13. * toss + 8. * low
    b.neck_yaw += 19. * wag(0.); b.head_yaw += 15. * wag(.05); b.neck_roll += 9. * wag(.03); b.head_roll += 17. * wag(.07); b.yaw += 3.2 * wag(.02); b.chest_yaw += 3.5 * wag(-.02); b.loin_yaw += -9. * wag(.05)      # from behind, where the player's camera is, this is what they see: the croup lashes
    back = bump(t, -.05, .10, .95, 1.25); b.ear_l += EARS * back; b.ear_r += EARS * back; b.ear_l_yaw += FLAT * back; b.ear_r_yaw += FLAT * back; q.steady = None
    for k, leg in q.legs.items():
        late = D(lf=0., rf=.055, lh=.0, rh=.028)[k]
        if k[1] == 'h':                                            # drawn up under the belly, and out behind
            c, o = bump(t, .12 + late, .43 + late, .51 + late, .70 + late), bump(t, .54 + late, .72 + late, .77 + late, 1.10 + late); leg['fz'] += .92 * c - .50 * o; leg['fy'] += .26 * c + .40 * o; leg['curl'] += 38. * c - 34. * o
        else:                                                      # they strike out as the head goes up, one after the other, and are tucked as the hind legs go
            o, c = bump(t, .16 + late, .34 + late, .38 + late, .58 + late), bump(t, .50 + late, .70, .80, 1.08); leg['fz'] += .30 * o - .14 * c; leg['fy'] += .10 * o + .10 * c; leg['curl'] += -34. * o + 18. * c; leg['blade'] = leg.get('blade', 0.) + 9. * o - 4. * c
    q.tail += -16. * coil + 26. * shoot; q.swish += 26. * math.sin(2 * math.pi * 1.7 * (t - .12)) * on; return q


def made():
    """(joint names, moves without the lean of the strong flapping [frame, joint, 4, 4], that lean, looks): the mod goes on ordering it as before."""
    rig = fly.R.Rig(os.environ['PEGASUS_SKELETON']) if 'PEGASUS_SKELETON' in os.environ else fly.rig(); F, tilt, looks = swoop.build(rig, look, OVER + AFTER); M = np.linalg.inv(np.array(tilt))[:, None] @ np.array([[g[j] for j in rig.names] for g in F]); M[:, rig.names.index('root')] = np.eye(4)
    return list(rig.names), knees.mend(list(rig.names), M, rig), rig


def key():
    import hashlib
    h = hashlib.sha256(fly.key(STATE).encode())
    for f in (__file__, swoop.__file__, knees.__file__):
        h.update(open(f, 'rb').read())
    return h.hexdigest()[:12]


def ready():
    f = os.path.join(fly.KEEP, f'{NAME}.npz'); k = key()
    if not os.path.exists(f) or str(np.load(f)['key']) != k:
        J, M, _ = made(); part = f + f'.{os.getpid()}.part.npz'; np.savez(part, key=k, names=J, M=M, tilt=np.zeros(0)); os.replace(part, f)
    z = np.load(f); return {NAME: ([str(x) for x in z['names']], z['M'])}


def body(M, J):
    """Nose up and roll to the right of the back under the rider, degrees, frame by frame."""
    m = M[:, J.index('seat')]; return np.degrees(np.arcsin(np.clip(m[:, 1, 2], -1, 1))), np.degrees(np.arctan2(m[:, 1, 0], m[:, 1, 1]))


def numbers():
    """What the graph, the recipe, the sounds and the mod have to know (models/pegasus-wild.json)."""
    return D(comment='Written by art/pegasus/anim/write_clips.py wild, from fling.py: what a wild pegasus alone can do in the air. Played once, out of the flapping inside its leaveBetween, out of the glide at any time, out of surge_up from its goOverAt on; its lean is that of flap_hard, which goes on. goOverAt: when the flapping, or the glide, may take over. hardest: when the wings press hardest.',
             states={NAME: D(**{'from': STATE, 'into': STATE}, seconds=round(OVER + AFTER, 4), blendIn=BLEND, goOverAt=OVER, beatAtStart=round(START % 1, 3), hardest=HARDEST, loop=False)},
             footfalls={NAME: D(seconds=round(OVER + AFTER, 4), loop=False, lf=[], rf=[], lh=[], rh=[], moments=[D(kind='snort', at=.28), D(kind='grunt', at=.68)])})


if __name__ == '__main__':
    J, M = ready()[NAME]; a, r = body(M, J); H = fly.ready([STATE])[STATE]; h = body(np.linalg.inv(H[2])[:, None] @ H[1], J)[0]; print(NAME, len(M), 'frames; the back: nose', round(float((a - h.mean()).min()), 1), 'to', round(float((a - h.mean()).max()), 1), 'degrees off the strong flapping (its own', round(float(h.min() - h.mean()), 1), 'to', round(float(h.max() - h.mean()), 1), '), roll at most', round(float(np.abs(r).max()), 2)); print(json.dumps(numbers()['states']))
