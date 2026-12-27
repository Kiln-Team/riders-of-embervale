# SPDX-License-Identifier: MIT
"""sheet.py: the grey sheet: every side of the scorpion in the film's pose beside a photograph from that side, and our dragon's head in the same grey.

  python3 sheet.py draw <scorpion.npz> [names ...]     each view into work/sheet/ (only what is older than the model)
  python3 sheet.py join <out.jpg>"""
import os
import sys
import tempfile

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import look
from look import OUT

PH = 'out/mounts/ref/photos/scorpion'
D = f'{OUT}/work/sheet'
ARMS, NEAR = ('claw',), ('claw_1_L', 'claw_2_L', 'claw_3_L', 'claw_finger_L')
W, H = 960, 720
# name: words, view, photograph, its cut (x0 y0 x1 y1 as parts of the picture), what is left out
VIEWS = dict(
    front=('front', '0,1.55,8.4,0,1.45,0,40', 'near_234340246_0', (.2, 0, 1, .92), ()),
    left=('left side', '9.2,1.7,.5,0,1.5,.5,42', '-Pandinus_imperator_7116875_0', (0, .1, .78, .98), ()),
    back=('from behind', '2.6,3.0,-8.6,0,1.75,0,44', 'Androctonus_crassicauda_37931432_0', (.3, .15, 1, 1), ()),
    top=('from above', '.01,10.6,.7,0,0,.7,44', 'Androctonus_crassicauda_307948113_0', (.1, .05, .9, .98), ()),
    face=('face from the front', '0,1.62,4.35,0,1.10,1.2,24', 'near_122099660_1', (.42, .25, .84, .72), ()),
    face34=('face, three quarters (near arm hidden)', '1.75,2.05,3.55,.10,1.10,1.25,26', 'Hadrurus_arizonensis_59745306_2', (.22, .28, .62, .72), NEAR),
    hand=('hand', 'claw_3_R@.45:1.7,.05,2.9,27', 'Heterometrus_174451306_2', (.30, .05, .75, .50), ()),
    leg=('leg: hip, hinge, foot', '5.0,1.55,3.3,1.0,.62,.45,36', 'Hadrurus_arizonensis_59745306_1', (.0, .42, .62, 1.), NEAR),
    foot=('foot in the sand', 'leg4_3_L@.62:1.0,.42,.75,30', 'Androctonus_crassicauda_307948113_0', (.47, .62, .66, .88), ()),
    tail=('tail and sting', '4.6,2.9,2.4,.05,2.55,-.75,37', 'near_23840605_1', (0, .25, .85, .85), ()),
)


def poses(q, hide):
    z = look.poses()
    P, F, C, S = look.gather(q, z['B'][165].astype(float), 'grey')
    if hide:
        names = [str(n) for n in z['names']]
        J = np.concatenate([q[k[:-2] + '.J'][np.arange(len(q[k])), q[k[:-2] + '.W'].argmax(1)] for k in q.files if k.endswith('.J')])
        off = np.isin(J, [names.index(n) for n in hide])
        F = F[~off[F].any(1)]
    return z, P, F, C, S


def place(q, z, v):
    names = [str(n) for n in z['names']]
    if '@' in v:
        j, r = v.split(':')
        j, f = j.split('@')
        k, r = names.index(j), [float(x) for x in r.split(',')]
        p = q['head'][k] * (1 - float(f)) + q['tip'][k] * float(f)
        at = z['B'][165, k, :, :3] @ p + z['B'][165, k, :, 3]
        return at + np.array(r[:3]), at, r[3]
    r = [float(x) for x in v.split(',')]
    return np.array(r[:3]), np.array(r[3:6]), r[6]


def draw(npz, names):
    os.makedirs(D, exist_ok=True)
    q = np.load(npz, allow_pickle=True)
    for n in names or [*VIEWS, 'film', 'dragon1', 'dragon2']:
        f = f'{D}/{n}.png'
        if os.path.exists(f) and os.path.getmtime(f) > max(os.path.getmtime(npz) if 'dragon' not in n else 0, os.path.getmtime(__file__) if names else 0):
            continue
        with tempfile.TemporaryDirectory(dir=f'{OUT}/work') as d:
            if n.startswith('dragon'):
                z = np.load('out/dragon/kit/low/lod0.npz')
                P, F, m = [], [], 0
                for k in ('dragon_head', 'dragon_body', 'dragon_horn', 'dragon_wing'):
                    P.append(z[k + '.P']), F.append(z[k + '.F'] + m)
                    m += len(P[-1])
                P = np.vstack(P)
                look.write(d, P, np.vstack(F), np.tile(look.GREY['clay'], (len(P), 1)), np.full(len(P), .06))
                e = (((9.5, 7.2, 13.2), (0, 4.9, 6.6), 32) if n == 'dragon1' else ((4.6, 6.2, 12.3), (.2, 5.15, 7.9), 26))
                look.draw(d, *map(np.array, e[:2]), e[2], (1440, 900), 2, ground=False).save(f)
            else:
                v, hide = ('film', ()) if n == 'film' else (VIEWS[n][1], VIEWS[n][4])
                z, P, F, C, S = poses(q, hide)
                look.write(d, P, F, C, S, q)
                e = (z['eye'][165], z['to'][165], float(z['deg'])) if n == 'film' else place(q, z, v)
                look.draw(d, *e, (1920, 1080) if n == 'film' else (W, H), 2).save(f)
        print(n, flush=True)


def photo(n, cut, w, h):
    m = Image.open(f'{PH}/{n.lstrip("-")}.jpg').convert('RGB')
    if n[0] == '-':          # turned round, so that it looks the same way as ours
        m = m.transpose(Image.FLIP_LEFT_RIGHT)
    a, b = m.size
    m = m.crop((int(cut[0] * a), int(cut[1] * b), int(cut[2] * a), int(cut[3] * b)))
    k = max(w / m.width, h / m.height)
    m = m.resize((round(m.width * k), round(m.height * k)), Image.LANCZOS)
    x, y = (m.width - w) // 2, (m.height - h) // 2
    return m.crop((x, y, x + w, y + h))


def join(out):
    font = ImageFont.load_default(26)
    rows = -(-len(VIEWS) // 2)
    pw, ph = 720, 540
    S = Image.new('RGB', (2880, 1080 + rows * ph + 900), (20, 20, 20))
    d = ImageDraw.Draw(S)

    def put(m, x, y, words):
        S.paste(m, (x, y))
        d.text((x + 13, y + 9), words, fill=(0, 0, 0), font=font), d.text((x + 12, y + 8), words, fill=(255, 255, 255), font=font)
    put(Image.open(f'{D}/film.png'), 0, 0, "the film's camera at 2.4 s")
    put(photo('near_41020480_0', (.02, .05, .85, 1.), 960, 540), 1920, 0, 'photograph')
    put(photo('near_304999252_0', (0, .1, 1, .75), 960, 540), 1920, 540, 'photograph')
    for k, (n, (words, _, p, cut, _)) in enumerate(VIEWS.items()):
        x, y = k % 2 * 1440, 1080 + k // 2 * ph
        put(Image.open(f'{D}/{n}.png').resize((pw, ph), Image.LANCZOS), x, y, words), put(photo(p, cut, pw, ph), x + pw, y, 'photograph')
    y = 1080 + rows * ph
    put(Image.open(f'{D}/dragon1.png'), 0, y, "our dragon's game mesh, same grey, same light (without its relief picture)")
    g = Image.open('out/dragon/grey.jpg').convert('RGB')
    g = g.crop((8, 880, 1258, 1710))
    put(g.resize((1440, round(g.height * 1440 / g.width)), Image.LANCZOS).crop((0, 0, 1440, 900)), 1440, y, "our dragon's sculpt, from its own grey sheet")
    S.save(out, quality=92)
    print(out, S.size)


if __name__ == '__main__':
    draw(sys.argv[2], sys.argv[3:]) if sys.argv[1] == 'draw' else join(sys.argv[2])
