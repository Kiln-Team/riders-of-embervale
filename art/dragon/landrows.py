# SPDX-License-Identifier: MIT
"""landrows.py MODELS WAY.json: the rows of the rage's own landings (landings.py) in models/dragon-flight.json, and one foot after the other in the landings that had one moment for both. Everything else in the table stays. WAY.json: how the mod carries her root in rage_land (landings.arrives).
Which state stands beside which one (game.py) is the code's. Running it again changes nothing."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips

HOLDS = 1.6                                                                                  # landings.HOLDS
LONG = dict(rage_land=1.667, rage_charge_land=14., rage_blow=3.3, rage_out=3.)
FADES = dict(rage_land=.10, rage_charge_land=.05, rage_blow=.12, rage_braced=.30, rage_out=.30)      # as Kiln sorts her states, so that no other fade changes
GOES = dict(rage_land=('strike', 'rage_charge_land'), rage_charge_land=('rage_land', 'rage_crouch'), rage_blow=('bomb', 'rage_braced'), rage_out=('rage_braced', 'stand'))
BOTH = dict(strike_land=(1.67, 1.87), leap_land=(.90, 1.08), bomb_land=(.70, .84), land=(3.00, 3.28), land_beat=(3.75, 4.03))      # left foot, right foot
FILE = 'models/dragon-rage-clips.glb'


def main(models, way):
    path = f'{models}/dragon-flight.json'; T = json.load(open(path)); L, S, M = T['links'], T['states'], T['moments']; carried = dict(rage_land=json.load(open(way))['rage_land']['carried'], rage_blow=L['bomb_land']['carried'], rage_out=L['bomb_out']['carried'])
    for n, (a, b) in GOES.items(): L[n] = {'seconds': round(LONG[n] + .5, 3), 'blendIn': FADES[n], 'blendCurve': 'SmoothStep', 'clips': {n: dict(turn=0)}, 'from': a, 'to': b, 'goOverAt': LONG[n], **({'carried': carried[n]} if n in carried else {})}
    S['rage_braced'] = dict(seconds=HOLDS, blendIn=FADES['rage_braced'], blendCurve='SmoothStep', clips=dict(rage_braced=dict(turn=0, climb=0)), leaveEvery=HOLDS)
    own = {k: v for k, v in M['rage_charge'].items() if k != 'handSlips'}; late = lambda k: [t for t in M['rage_charge'][k] if t >= 3.5]
    M['rage_land'] = dict(wingsOpen=[.35]); M['rage_out'] = dict(M['bomb_out'])
    M['rage_charge_land'] = {**own, **dict(breathes=[.83, 1.60], leftFootStrikes=[0., 2.93, *late('leftFootStrikes')], rightFootStrikes=[.24, 2.35, *late('rightFootStrikes')], leftHandStrikes=[1.03, *late('leftHandStrikes')], rightHandStrikes=[1.16, *late('rightHandStrikes')], breastSinks=[1.29, *late('breastSinks')])}
    M['rage_blow'] = dict(wingsOpen=[.2], screams=[[0., .52]], blow=[.53, .65], leftFootStrikes=[.61], rightFootStrikes=[.71], headFalls=[.72, 1.08], wingsStrike=[.75], tailStrikes=[.73], leftHandStrikes=[1.58], rightHandStrikes=[1.92], canLeave=[3.3])
    for n, (u, v) in BOTH.items(): M[n] = {**M[n], **({'feetStrike': [u]} if n in ('strike_land', 'leap_land') else {}), 'leftFootStrikes': [u], 'rightFootStrikes': [v]}      # feetStrike: the blow, which the code asks for by that name, is the first foot's
    T['files'][FILE] = sorted({*T['files'][FILE], *GOES, 'rage_braced'})
    for k in ('states', 'links', 'moments'): T[k] = dict(sorted(T[k].items()))
    clips.tell(T, path); print('rows of', ', '.join((*GOES, 'rage_braced')), 'and the feet of', ', '.join(BOTH))


if __name__ == '__main__': main(*sys.argv[1:])
