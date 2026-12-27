# SPDX-License-Identifier: MIT
"""Her measures, read off the finished net as she was built (joints at rest, wings half open, hanging `sink` over the ground): measure.py <folder with lod0.npz> <measures.json> prints the table for NOTES.md.
Metres; x to her left, y up, z ahead, from `root`. `in` gives the same point from a joint, in that joint's own axes: what moves with her."""
import json, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show
from finish import RIDER
from clips import SEAT

if __name__ == '__main__':
    c = show.dragon(); r = c.rig; Z = c.size; G = r.rest().copy(); G[:, :3, 3] *= Z; z = np.load(sys.argv[1] + '/lod0.npz'); at = lambda n: G[r.i(n), :3, 3]; V = {m: z[f'dragon_{m}.P'].astype(float) for m in ('body', 'head', 'wing', 'horn')}
    skin = np.vstack([V['body'][np.unique(z['dragon_body.F'][(z['dragon_body.F'] < 42800).all(1)])], V['head']]); own = {m: z[f'dragon_{m}.J'][np.arange(len(V[m])), z[f'dragon_{m}.W'].argmax(1)] for m in V}
    def top(q, half=.09): s = skin[(np.abs(skin[:, 2] - q) < half) & (np.abs(skin[:, 0]) < .25)]; return float(s[:, 1].max())
    def wide(q, down=.5, half=.12): s = skin[(np.abs(skin[:, 2] - q) < half) & (skin[:, 1] > top(q) - down) & (np.abs(skin[:, 0]) < 3)]; return float(np.ptp(s[:, 0]))
    def girth(q, half=.12, x=.4): s = skin[(np.abs(skin[:, 2] - q) < half) & (np.abs(skin[:, 0]) < x)]; return float(s[:, 1].min())
    def within(p, j): g = np.linalg.inv(G[r.i(j)]) @ np.r_[p, 1.]; return dict(joint=j, at=[round(float(x), 3) for x in g[:3]])
    out, rows = {}, []
    def point(k, what, p, j): out[k] = dict(root=[round(float(x), 3) for x in p], **{'in': within(p, j)}); rows.append((what, '(' + ', '.join(f'{x:.2f}' for x in p) + ')', f'`{j}` (' + ', '.join(f'{x:.3f}' for x in out[k]['in']['at']) + ')'))
    def length(k, what, v): out[k] = round(float(v), 3); rows.append((what, f'{v:.2f} m', ''))
    point('rider', 'rider: on the skin at the root of the neck, between two spikes', (0, top(RIDER), RIDER), 'neck_005'); out['rider'] = dict(root=[round(float(x), 3) for x in (G[r.i(SEAT['joint'])] @ np.r_[SEAT['at'], 1.])[:3]], **{'in': dict(joint=SEAT['joint'], at=[round(x, 3) for x in SEAT['at']])}, pitch=SEAT['pitch'], origin=[round(x, 3) for x in SEAT['origin']]);      # as the clips have it: in flight that joint is turned a little against the rest
    length('riderWidth', 'the uppermost half metre there is wide', wide(RIDER)); length('riderDeep', 'the neck there is deep', top(RIDER) - girth(RIDER)); length('riderBeforeShoulder', 'the rider sits before the shoulder joint by', RIDER - at('wing_arm_L')[2])
    point('seat', 'joint `seat` (stays, not used for the rider any more)', at('seat'), 'spine_005')
    for q in (1.4, 0., -1.4): point(f'back{q:+.1f}', f'top of the back at z {q:.1f}', (0, top(q), q), 'spine_005' if q > 1 else 'spine_003' if q > -.5 else 'spine_001')
    b = [q for q in np.arange(-.5, 3., .1)]; d = [top(q) - girth(q) for q in b]; q = b[int(np.argmax(d))]; length('breastDeep', f'breast, deepest, at z {q:.1f}', max(d)); point('breast', 'breast, lowest point', min(skin[(np.abs(skin[:, 2] - q) < .2) & (np.abs(skin[:, 0]) < .4)].tolist(), key=lambda s: s[1]), 'spine_004')
    point('shoulder', 'shoulder joint, left', at('wing_arm_L'), 'spine_004'); length('shoulders', 'shoulder joints apart', 2 * at('wing_arm_L')[0]); l = lambda a, b: np.linalg.norm(at(a) - at(b)); length('upperArm', 'upper arm', l('wing_arm_L', 'wing_forearm_L')); length('forearm', 'forearm', l('wing_forearm_L', 'wing_hand_L'))
    w = V['wing'][np.isin(own['wing'], [i for i, n in enumerate(r.names) if n.startswith('wing') and n.endswith('_L')])]; hand = r.i('wing_hand_L'); far = w[np.argmax(((w - at('wing_hand_L')) ** 2).sum(1))]; length('longestFinger', 'wrist to the farthest wing tip', np.linalg.norm(far - at('wing_hand_L')))
    length('thigh', 'thigh', l('thigh_L', 'lower_leg_L')); length('lowerLeg', 'lower leg', l('lower_leg_L', 'hind_foot_L')); length('instep', 'instep, down to the ball of the foot', l('hind_foot_L', 'toe2_1_L'))
    foot = [i for i, n in enumerate(r.names) if n.startswith('toe') and n.endswith('_L')]; s = V['body'][np.isin(own['body'], foot)]; ball = s[np.abs(s[:, 2] - at('toe2_1_L')[2]) < .25]; p = min(ball.tolist(), key=lambda s: s[1]); point('sole', 'sole of the left hind foot, under the ball', p, 'hind_foot_L'); length('hipOverSole', 'hip joint over the sole, as built', at('thigh_L')[1] - p[1]); length('footLong', 'hind foot, claw to claw', np.ptp(np.vstack([s, V['horn'][np.isin(own['horn'], foot)]])[:, 2])); length('hipOverSoleMost', 'hip joint over the sole, leg quite straight', l('thigh_L', 'lower_leg_L') + l('lower_leg_L', 'hind_foot_L') + l('hind_foot_L', 'toe2_1_L') + at('toe2_1_L')[1] - p[1])
    point('mouth', 'mouth, where fire begins (`mouth_fire`, its x axis is the jet)', at('mouth_fire'), 'head'); h = np.vstack([V['head'], V['horn']]); point('nose', 'tip of the nose', h[h[:, 2].argmax()] * (0, 1, 1), 'head'); point('eye', 'left eye', at('eye_L'), 'head')
    t = np.vstack([V[m] for m in V]); i = t[:, 2].argmin(); last = [n for n in r.names if n.startswith('tail_')][-1]; point('tailTip', 'tip of the tail', t[i] * (0, 1, 1), last); length('noseToTail', 'nose to tail, as built', np.ptp(t[:, 2])); length('sink', 'as built she hangs over the ground she would stand on by', r.sink); json.dump(out, open(sys.argv[2], 'w'), indent=1)
    print('| what | from `root`, as built | in a joint\'s own axes |\n|---|---|---|'); print('\n'.join(f'| {a} | {b} | {c_} |' for a, b, c_ in rows))
