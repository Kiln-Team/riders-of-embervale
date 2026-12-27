"""What the model and the painter of tier 1 both have to know: where the bare patches are sewn in, and the names of the tufts. No Blender in here."""
import numpy as np

STRIP = (.10, .30)                                          # a tuft in the picture, metres
DARK, MID, PALE, LONG = ('fd0', 'fd1', 'fd2'), ('fm0', 'fm1', 'fm2', 'fm3'), ('fp0', 'fp1'), ('fl0', 'fl1')
#        sheet: (middle along the horse, middle down from the spine, half length, half height, wobble seed, what), metres on the sheet
PATCH = {'rump1': [(.37, .42, .250, .205, 1, 'pale')], 'rump-1': [(.50, .33, .185, .165, 2, 'dark'), (.19, .60, .130, .125, 5, 'quilt')], 'cape1': [(.61, .52, .125, .150, 3, 'dark')], 'cape-1': [(.50, .60, .135, .130, 4, 'pale')]}


def edge(seed):
    """A patch cut by hand: how far its rim is, by angle, 1 on the average."""
    r = np.random.default_rng(seed); a, p = r.uniform(.03, .09, 4), r.uniform(0, 6.28, 4); return lambda t: 1 + sum(a[k] * np.sin((k + 2) * t + p[k]) for k in range(4)) + .10 * np.abs(np.cos(2 * t + .3)) - .05


def patch(name, x, y):
    """(share of the way to the rim: under 1 = inside, which patch) for places x, y on a sheet."""
    best, which = np.full(np.shape(x), 9.), np.full(np.shape(x), -1)
    for i, (cx, cy, rx, ry, seed, what) in enumerate(PATCH.get(name, [])):
        dx, dy = (x - cx) / rx, (y - cy) / ry; d = np.hypot(dx, dy) / edge(seed)(np.arctan2(dy, dx)); which = np.where(d < best, i, which); best = np.minimum(best, d)
    return best, which


def rim(name, i, n):
    """n places round a patch."""
    cx, cy, rx, ry, seed, _ = PATCH[name][i]; t = np.linspace(0, 2 * np.pi, n, endpoint=False); d = edge(seed)(t); return cx + rx * d * np.cos(t), cy + ry * d * np.sin(t)
