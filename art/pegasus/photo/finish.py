# SPDX-License-Identifier: MIT
"""python3 finish.py <raw.png> <out.png> : a little glow around the brightest places, darker corners, grain against banding; as the horse's gallery."""
import subprocess
import sys

import numpy as np
from PIL import Image


def load(p):
    w, h = map(int, subprocess.check_output(['magick', 'identify', '-format', '%w %h', p]).split())
    return np.frombuffer(subprocess.check_output(['magick', p, '-alpha', 'off', '-depth', '16', '-endian', 'LSB', 'rgb:-']), '<u2').reshape(h, w, 3).astype('f4') / 65535


def blur(a, s):
    """A wide soft blur: shrink, box three times, grow."""
    h, w = a.shape[:2]; k = max(1, int(s / 2)); out = []
    for i in range(3):
        c = np.asarray(Image.fromarray(a[..., i]).resize((max(2, w // k), max(2, h // k)), Image.BOX))
        for _ in range(3):
            c = np.pad(c, 1, mode='edge'); c = (c[:-2] + c[1:-1] + c[2:])[:, 1:-1] / 3; c = np.pad(c, 1, mode='edge'); c = (c[:, :-2] + c[:, 1:-1] + c[:, 2:])[1:-1] / 3
        out.append(np.asarray(Image.fromarray(c).resize((w, h), Image.BICUBIC)))
    return np.stack(out, -1)


def grade(a, bloom=.30, vig=.35, con=1.06, sat=1.05):
    l = a.max(-1); hot = a * np.clip((l - .72) / .28, 0, 1)[..., None] ** 1.5; warm = np.clip(a[..., 0] - a[..., 2], 0, 1)[..., None]; hot = hot * (.35 + .9 * warm); a = 1 - (1 - a) * (1 - np.clip(bloom * (.45 * blur(hot, 14) + .40 * blur(hot, 50) + .35 * blur(hot, 150)), 0, 1))
    m = a.mean(-1, keepdims=True); a = np.clip(m + (a - m) * sat, 0, 1); a = np.clip((a - .40) * con + .40, 0, 1)
    h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w]; r = np.hypot((x / w - .5) * 1.15, (y / h - .5) * 1.05) / .72; return np.clip(a * (1 - vig * np.clip(r - .35, 0, 1)[..., None] ** 1.6), 0, 1)


if __name__ == '__main__':
    a = grade(load(sys.argv[1])); g = np.random.default_rng(1); a = a + g.normal(0, 1, a.shape[:2]).astype('f4')[..., None] * .0045 + (g.random(a.shape, 'f4') - .5) / 255
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype('u1')).save(sys.argv[2], optimize=True); print(sys.argv[2])
