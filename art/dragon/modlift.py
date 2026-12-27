# SPDX-License-Identifier: MIT
"""How the mod itself lifts her off the ground, out of its own source and table and not out of standing.py: metres of HER model (the mod shows her at MadeAt), for each second of a clip. `modlift.py dump <out.json>` writes the numbers down for a machine without the source."""
import json, os, re, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, '..', '..')


def read():
    if os.path.exists(f'{HERE}/modlift.json') and 'dump' not in sys.argv: return json.load(open(f'{HERE}/modlift.json'))
    src = ''.join(open(f'{ROOT}/src/Dragon/{f}').read() for f in ('DragonNumbers.cs', 'Hunt/HuntNumbers.cs', 'Own/OwnNumbers.cs')); num = lambda n: float(re.search(r'\b' + n + r' = ([\d.]+)f?\b', src).group(1)); t = json.load(open(f'{ROOT}/models/dragon-flight.json'))
    return dict(made=num('MadeAt'), wild=[num(n) for n in ('RisesIn', 'RisesOn', 'RisesHigh', 'RisesAt')], ridden=[num(n) for n in ('RiddenRisesIn', 'RiddenRisesOn', 'RiddenRisesHigh', 'RiddenRisesAt')], crouch=dict(take_off=t['links']['take_off']['goOverAt'], ride_take_off=t['links']['ride_take_off']['goOverAt']), wildCrouches=num('Crouches'), leap={n: t['links'][n]['leap'] for n in ('leap_off', 'pounce_off', 'leap_land')})


N = read()
def curve(t, lasts, on, high, at):
    """HuntCurve: from rest to `on` ahead and `high` up, there `at` ahead and 7 up a second"""
    s = np.clip(np.asarray(t, float) / lasts, 0, 1); a, b = 3 * s ** 2 - 2 * s ** 3, (s ** 3 - s ** 2) * lasts; return np.stack([a * high + b * 7, a * on + b * at], 1)


def lift(clip, t, leap=20.):
    """-> metres of her model up and ahead"""
    t = np.asarray(t, float)
    if clip in ('take_off', 'rise_up'): return curve(t - (N['crouch']['take_off'] if clip == 'take_off' else 0), *N['wild']) / N['made']
    if clip in ('ride_take_off', 'ride_rise_up'): return curve(t - (N['crouch']['ride_take_off'] if clip == 'ride_take_off' else 0), *N['ridden']) / N['made']
    if clip in N['leap']: k = np.array(N['leap'][clip]); return np.stack([np.interp(t, k[:, 0], k[:, 2]), np.interp(t, k[:, 0], k[:, 1]) * leap - (leap if clip == 'leap_land' else 0)], 1)


if __name__ == '__main__':
    json.dump(N, open(sys.argv[2], 'w')); print(N['made'], N['wild'], N['ridden'], N['crouch'], N['wildCrouches'])
