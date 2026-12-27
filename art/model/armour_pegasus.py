"""One of the seven craftable armours (t1 ... t7) on the pegasus: blender -b warhorse_base.blend --python armour_pegasus.py -- <armour> <level 0..3> <out.glb> <blend|-> pegasus <pegasus.glb of that level> [mane right|left]

The builder is armour_legend.py's, the one of the four legendary armours: the pegasus's shoulder, its feathers, flat sheets cut open round the wing's root. What is different here:
- The armour of the horse, armours/t3.py, is finished and stays as it is. It is read with NOWINGS=1, which is its own word for a pegasus.
- What only the pegasus has stands beside it in armours/t3_wings.py. All of it may be missing:

    LEAVE = ['shaft1', 'hang*']       pieces of the horse's armour that stay at home (names as in pieces.txt; * for any letters)
    CUT = ['rump*']                   flat sheets that the horse's file didn't mark, to be opened round the wing's root
    KEEP = ['band0']                  pieces marked wings = True that a pegasus wears all the same
    def body(T, K, S)                 pieces on the body for the pegasus alone, made as in armour.py
    def build_wings(T, K, S, W)       pieces on the wing. The left one, mirror=True makes the other. W: armour_wings.py

- **The pictures are the horse's.** Where each piece lies in them stands in armours/t3.atlas.json, written once from the horse as it was painted (pegasus_layout.py), and nothing is laid out anew. So a piece of your own takes
  its paint from an island that is there: p.plate(..., 'lame', ...) wears the paint of 'lame', stretched to fit. out/armour/PEGASUS/PLACES/t3_main.jpg shows them all with their names. Two words for it, to be set on the piece:
    p.window = (u0, v0, u1, v1)       only this part of the island, 0 to 1 along its width and its height, so that an ornament keeps its shape
    p.turn = True                     the piece's length runs along the island's height
  Bands ('rim', a cord, a strap: they repeat along their length) keep their own measure and need neither."""
import fnmatch
import importlib
import json
import os
import sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
os.environ['NOWINGS'] = '1'                       # before the armour's file is read
import armour_legend as al
import build
import forge as f

HANDED = 'FULL', 'MANE', 'COLOURS', 'PX', 'LIGHTS', 'finish'
FITS = build.fit


class Set:
    """The horse's file and the pegasus's beside it, as one."""

    def __init__(s, name):
        s.name = name; s.horse = importlib.import_module('armours.' + name); s.own = importlib.import_module(f'armours.{name}_wings') if os.path.exists(f'{HERE}/armours/{name}_wings.py') else None
        for k in HANDED:
            if hasattr(s.horse, k):
                setattr(s, k, getattr(s.horse, k))
        if hasattr(s.own, 'build_wings'):
            s.build_wings = s.own.build_wings

    def build(s, T, K, S):
        s.horse.build(T, K, S); word = lambda k: getattr(s.own, k, ()); hit = lambda q, k: any(fnmatch.fnmatch(q.name, x) for x in word(k)); names = [q.name for q in f.PARTS]
        for k in ('LEAVE', 'CUT', 'KEEP'):
            idle = [x for x in word(k) if not fnmatch.filter(names, x)]
            if idle and f.LOD[0] == 1:
                raise ValueError(f'{s.name}_wings.py, {k}: no piece is called {idle}. There are {sorted(set(names))}')
        for q in f.PARTS:
            q.wings = True if hit(q, 'LEAVE') else 'cut' if hit(q, 'CUT') else '' if hit(q, 'KEEP') else getattr(q, 'wings', '')
        if hasattr(s.own, 'body'):
            s.own.body(T, K, S)


def paint(name):
    """Where the horse's pieces lie in its pictures, for all levels and for the pegasus."""
    own = json.load(open(f'{HERE}/armours/{name}.atlas.json')); return own, {(a, k): v for a, x in own.items() for k, v in x['size'].items()}


def fit(parts, size):
    """build.fit, and the two words of the head of this file."""
    lost = sorted({(q.name, i) for q in parts for i in q.I if (f.ATLAS[q.mat], i) not in size})
    if lost:
        raise ValueError(f"no such place in the horse's pictures: {lost}. There are {sorted(k for k in size)}")
    FITS([q for q in parts if not hasattr(q, 'window') and not getattr(q, 'turn', False)], size)
    for q in parts:
        if not hasattr(q, 'window') and not getattr(q, 'turn', False):
            continue
        u0, v0, u1, v1 = getattr(q, 'window', (0, 0, 1, 1)); loose = [not (size[(f.ATLAS[q.mat], i)][2].get('band')) for i in q.I]
        T = [[(t[1], t[0]) if getattr(q, 'turn', False) and o else t for t in c] for c, o in zip(q.T, loose)]; ext = {}
        for c, i in zip(T, q.I):
            e = ext.setdefault(i, [1e-9, 1e-9]); e[0] = max(e[0], max(t[0] for t in c)); e[1] = max(e[1], max(t[1] for t in c))
        for k, (c, i, o) in enumerate(zip(T, q.I, loose)):
            if o:
                w, h, _ = size[(f.ATLAS[q.mat], i)]; q.T[k] = [((u0 + (u1 - u0) * t[0] / ext[i][0]) * w, (v0 + (v1 - v0) * t[1] / ext[i][1]) * h) for t in c]


def pieces(parts, path):
    """pieces.txt: every piece, what it says about wings, and where it is (metres: left, back, up)."""
    import numpy as np
    rows = []
    for q in parts:
        if q.V:
            P = np.concatenate(q.V); n = sum(len(x) - 2 for x in q.F) * (2 if q.mirror else 1); rows.append(f"{q.name:18s} {q.mat:8s} {({True: 'left off', 'on': 'on the wing', 'cut': 'cut open', 'only': 'pegasus only'}.get(q.wings, '-') if q.wings else '-'):12s} {n:6d}  " + ' '.join(f'{a:+.2f}..{b:+.2f}' for a, b in zip(P.min(0), P.max(0))) + ('  both sides' if q.mirror else '') + '  ' + ' '.join(sorted(set(q.I)))[:110])
    open(path, 'w').write('piece              material wings        triangles  x, y, z from..to   places in the picture\n' + '\n'.join(rows) + '\n')


def near(self, V, k=6, allow=None):
    """horse.Skin.near for a horse with wings. There, a point of the armour asks its k nearest points of the coat for certain joints (the ribs'), and if none has them, five times as many, and so on: beside a wing's root that ends with 1500, one point after the other, minutes for t1. The same answer, for all points at once."""
    import numpy as np
    if allow is None or not len(V):
        return NEAR(self, V, k, allow)
    V = np.asarray(V, float); m = np.array([any(n.startswith(a) for a in allow) for n in self.names]); P, W = self.P[self.sel], self.W[self.sel][:, m]; has = W.sum(1) > 1e-6; out = np.zeros((len(V), len(self.names)))
    if not has.any():
        raise ValueError(f'no point of the coat has one of the joints {allow}')
    for i in range(0, len(V), 400):
        D = np.sqrt(((V[i:i + 400, None] - P[None]) ** 2).sum(-1)); rank = (D <= D[:, has].min(1)[:, None]).sum(1); n = np.full(len(D), k)
        while (n < rank).any():
            n = np.where(n < rank, n * 5, n)
        for c in np.unique(n):
            r = np.nonzero(n == c)[0]; c = min(c, len(P)); ix = np.argpartition(D[r], c - 1, 1)[:, :c]; out[np.ix_(i + r, np.nonzero(m)[0])] = np.einsum('pk,pkj->pj', 1 / (np.take_along_axis(D[r], ix, 1) + 1e-3), W[ix])
    return out / out.sum(1, keepdims=True)


def main():
    global NEAR
    import horse
    NEAR = horse.Skin.near; horse.Skin.near = near; a = sys.argv[sys.argv.index('--') + 1:]; name = a[0]; own, room = paint(name); worn = Set(name); sys.modules['armours.' + name] = worn
    al.layout = lambda *_: (own, room); build.fit = fit; al.JOIN['pegasus'] = {k: v for k, v in al.JOIN['pegasus'].items() if k != 'WH_Brass'}          # saddle and bridle keep their two metals: there is room for them
    if a[3] != '-':
        parts = al.parts

        def told(*x):
            parts(*x); pieces(f.PARTS, os.path.splitext(a[3])[0] + '.pieces.txt')
        al.parts = told
    al.main()


if __name__ == '__main__':
    main()
