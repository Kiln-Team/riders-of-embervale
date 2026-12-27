# SPDX-License-Identifier: MIT
"""Where the player's own place is while they climb on her: src/Dragon/Ride/ClimbsOnWay.cs once more, over level ground, from the last step beside her into the seat. riding.py lays its two clips on it, climbshow.py plays them on it.
And while they climb down again: src/Dragon/Ride/ClimbsOffWay.cs, from the seat to where they stand beside her.

Level, as riding.py climb(): right, up, ahead of the point on the ground under the seat, ahead = along her neck, metres of the game, degrees to the right. `python3 climbway.py` writes tests/WarHorse.Tests/dragon-climb.json and dragon-climb-off.json, with which the C# is compared."""
import json
from pathlib import Path
import numpy as np

STANDS = {-1: (-1.03, .30, 86.), 1: (1.06, .18, -86.)}                                      # on her left, on her right: where the last step ends, and which way they look there
SEAT = np.array(((1., .030, 0.), (-.028, .926, -.378), (-.011, .378, .926))); HIGH = 1.618; UNDER = .502, .001      # the seat's own axes (columns: right, up, ahead) and height while she lies; the player's place so far under it and behind it (seat.py ORIGIN)
OFF = {-1: (-1.09, .20, 72.), 1: (1.09, .20, -72.)}                                         # and where they stand once they are down again
DROP, ASIDE, ROUND = (.50, 1.60), (.40, 1.60), (.40, 1.60)                                 # seconds of the climb down: when their place goes down, over to there, and turns. At 1.60 both feet stand
LAND, SOFT = (.92, 1.60), .15                                                              # the hands begin to slide at .92: from there on it goes on to the ground as it really is, higher or lower than she lies
OUT = .15                                                                                  # and so far off to the side on the way for every metre it is lower: they go by the thick of her neck then while they still lean on it
SITS, RISE, CROSS, TURN, RAMP = 1.76, (.06, 1.66), (.04, 1.68), (.40, 1.68), .30            # seconds after the last step: the hips are down; when their place goes up, over to the seat, and turns


def run(t, a, b, up, down):
    """MountTimes.Run: 0 to 1 between a and b at an even pace, with soft ends."""
    n, t = b - a, np.clip(t - a, 0, b - a); most = min(1., n / (up + down)); up, down = up * most, down * most; v = 1 / (n - (up + down) / 2)
    return np.where(t < up, v * t * t / (2 * up), np.where(t <= n - down, v * (t - up / 2), 1 - v * (n - t) ** 2 / (2 * down)))


def quat(M):
    w = np.sqrt(max(0, 1 + M[0, 0] + M[1, 1] + M[2, 2])) / 2; return np.array((M[2, 1] - M[1, 2], M[0, 2] - M[2, 0], M[1, 0] - M[0, 1], 4 * w * w)) / (4 * w)


def mat(q):
    x, y, z, w = q; return np.array(((1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)), (2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)), (2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y))))


def yaw(d): a = np.radians(d); return np.array(((np.cos(a), 0, np.sin(a)), (0, 1, 0), (-np.sin(a), 0, np.cos(a))))


def slerp(a, b, w):
    b = b if a @ b > 0 else -b; o = np.arccos(np.clip(a @ b, -1, 1)); return a if o < 1e-6 else (np.sin((1 - w) * o) * a + np.sin(w * o) * b) / np.sin(o)


SEAT = np.linalg.qr(SEAT)[0] * np.sign(np.diag(np.linalg.qr(SEAT)[1])); PLACE = np.array((0, HIGH, 0)) + SEAT @ np.array((0, -UNDER[0], -UNDER[1]))


def place(side, t):
    """-> [4, 4]: their place t seconds after the last step."""
    x, z, y = STANDS[side]; up, over, turn = (float(run(t, *k, RAMP, RAMP)) for k in (RISE, CROSS, TURN)); G = np.eye(4); G[:3, :3] = mat(slerp(quat(yaw(y)), quat(SEAT), turn)); G[:3, 3] = x + (PLACE[0] - x) * over, PLACE[1] * up, z + (PLACE[2] - z) * over; return G


def place_off(side, t, higher=0.):
    """The same t seconds after they begin to climb down, where the ground beside her is so much higher than under her."""
    x, z, y = OFF[side]; down, over, turn = (float(run(t, *k, RAMP, RAMP)) for k in (DROP, ASIDE, ROUND)); G = np.eye(4); G[:3, :3] = mat(slerp(quat(SEAT), quat(yaw(y)), turn))
    land = float(run(t, *LAND, SOFT, SOFT)); out = OUT * max(0., -higher) * 4 * land * (1 - land)
    G[:3, 3] = PLACE[0] + (x - PLACE[0]) * over + side * out, PLACE[1] * (1 - down) + higher * land, PLACE[2] + (z - PLACE[2]) * over; return G


def seat():
    G = np.eye(4); G[:3, :3] = SEAT; G[:3, 3] = 0, HIGH, 0; return G


def laid(W, side, fps=60, on=place):
    """A climb solved against the place in the seat (riding.py) -> against the place on its way there, or from there (on=place_off). Joint 0 is that place itself, in every clip."""
    S = np.eye(4); S[:3, :3], S[:3, 3] = SEAT, PLACE; W = np.asarray(W, float); L = np.stack([np.linalg.inv(on(side, i / fps)) @ S @ w for i, w in enumerate(W)]); L[:, 0] = W[:, 0]; return L


if __name__ == '__main__':
    q = lambda G: [round(float(v), 5) for v in (*G[:3, 3], *quat(G[:3, :3]))]
    lower = lambda s, t: place_off(s, t, -.8)
    for name, on, last, more in (('dragon-climb', place, SITS, {}), ('dragon-climb-off', place_off, DROP[1], dict(lower=lower))):      # lower: where the ground there is .8 m lower
        out = Path(__file__).resolve().parents[2] / f'tests/WarHorse.Tests/{name}.json'
        out.write_text(json.dumps({' '.join((*k, 'left' if s < 0 else 'right')): [[round(t, 2), *q(f(s, t))] for t in np.arange(0, last + .061, .06)] for k, f in (((), on), *(((k,), f) for k, f in more.items())) for s in (-1, 1)}, separators=(',', ':')) + '\n'); print(out, out.stat().st_size)
