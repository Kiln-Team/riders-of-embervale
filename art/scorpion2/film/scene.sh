#!/usr/bin/env bash
# scene.sh: my own copy of the director's l4_sand (it holds the new scorpion's four changes since Dec 23, 9 PM) with my model beside it, the sun's light in the thin edges and near views -> state/scenes/l4_sting.py
S=out/mounts/scorpion2/state/scenes
python3 - $S <<'P'
import sys
S = sys.argv[1]; s = open(S + '/l4_sand.py').read()
def r(a, b):
    global s
    assert s.count(a) == 1, (s.count(a), a)
    s = s.replace(a, b)
r("CLIP = L.cast('scorpion', 'SCORPION')", "CLIP = os.path.dirname(os.path.abspath(__file__)) + '/scorpion_new.npz'")
r("beasts.scorpion(build.beast, beast, CLIP, float(os.environ.get('FURROWS', '1')))", "beasts.scorpion(build.beast, beast, CLIP, float(os.environ.get('FURROWS', '1')), 1.)")
r("    eye, to, mm = camera(t)\n", '''    eye, to, mm = camera(t)
    q = os.environ.get('NEAR', '').split(',')          # pictures 144, 145, ...: the film's own place, but a longer lens on one part each: joint@fraction@mm
    k = int(round(t * 60)) - 144
    w = os.environ.get('EDGES', '').split(',')          # and how much sun comes through the edges, picture by picture
    if 0 <= k < len(w) and w[k]:
        stage.bpy.data.materials['scorpion.horn'].node_tree.nodes['edge'].outputs[0].default_value = .72 * float(w[k])
    if 0 <= k < len(q) and '@' in q[k]:
        j, f, mm = q[k].split('@')
        b, f, mm = beast, float(f), float(mm)
        i, n = min(int(round(t * b.fps)) + b.before, len(b.B) - 1), b.names.index(j)
        tip = np.load(CLIP)['tip'].astype(float)[n]
        to = b.M @ (b.B[i, n, :, :3] @ (b.head[n] * (1 - f) + tip * f) + b.B[i, n, :, 3]) + b.at
''')
open(S + '/l4_sting.py', 'w').write(s)
P
