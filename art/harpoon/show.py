# SPDX-License-Identifier: MIT
"""blender -b --python show.py -- <work folder> <out folder> <camera> <second,...>: the thrower at its post in the trap's light, with bolt and chain; the seconds are those of its own film (moves.at). Env as in trial.py."""
import math, os, sys
import bpy
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, HERE + '/../trap']
from forge import *
import trial as S_, chain as C, seen, her, thrower as T, moves

W = sys.argv[sys.argv.index('--') + 1:]; WORK, OUT, CAM, WHEN = W; X = A((-1, 1, 1)); FOOT = A((7.975, 0, 3.0)); B = S_.B; HARP = f'{ROOT}/models/textures/harpoon'


class Skinned:
    """A model whose corners go with one or two joints."""
    def __init__(s, path, mat, name): g = her.Glb(path); p = g.j['meshes'][0]['primitives'][0]; a = p['attributes']; s.V = g.read(a['POSITION']).astype(float) * X; s.J = g.read(a['JOINTS_0'])[:, :2].astype(int); s.w = g.read(a['WEIGHTS_0'])[:, :2].astype(float); s.o = S_.mesh_(name, s.V * X, g.read(p['indices']).reshape(-1, 3), g.read(a['TEXCOORD_0']).astype(float), mat)
    def put(s, M, at): V4 = np.c_[s.V, np.ones(len(s.V))]; V = sum((np.einsum('nij,nj->ni', M[s.J[:, k]], V4) * s.w[:, k, None])[:, :3] for k in (0, 1)); V = V * X + at; s.o.data.vertices.foreach_set('co', S_.up(V).astype(np.float32).ravel()); s.o.data.update()


CAMS = {'whole': ((-2.7, 1.75, 2.6), (0, 1.08, .15), 42), 'front': ((-1.5, 1.5, 3.7), (0, 1.1, .3), 42), 'back': ((1.55, 2.05, -2.3), (0, 1.15, .1), 46), 'two': ((-1.75, 1.75, 1.15), (0, 1.2, .35), 48), 'crank': ((-1.15, 1.62, -1.75), (-.2, 1.1, -.7), 46), 'drum': ((-1.25, 1.15, 1.75), (0, .85, .5), 46), 'aim': ((-.35, 1.85, -1.9), (0, 1.95, 8), 58), 'far': ((-4.6, 1.8, 8.6), (.4, 2.6, -1.4), 46)}          # from the foot of the thrower, x to the left as one looks at the posts


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True); S = S_.S = bpy.context.scene; mats = {}; S_.post(mats); paint = S_.paint; paint.meadow(S.collection); paint.bloom(S)
    m = S_.look(f'{HARP}/thrower', f'{HARP}/thrower_glow.png'); m.node_tree.nodes['hot'].inputs[1].default_value = (2.2, 2.2, 2.2); body = Skinned(f'{ROOT}/models/harpoon/thrower.glb', m, 'thrower'); played = seen.Played(); chain = S_.Body(f'{ROOT}/models/harpoon/chain.glb', S_.look(f'{HARP}/chain'), 'chain'); S_.light(S); cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); S.collection.objects.link(co); S.camera = co; cam.clip_start = .02; at, to, deg = CAMS[CAM]; co.location = B(FOOT + at); co.rotation_euler = (B(A(to)) - B(A(at))).to_track_quat('-Z', 'Y').to_euler(); cam.sensor_fit = 'VERTICAL'; cam.angle_y = math.radians(deg)
    for x in WHEN.split(','):
        M, (turn_, tilt, long, slack) = moves.at(float(x)); body.put(M, FOOT); p, R, z = played.pose(turn_, tilt, long, slack, []); chain.put(*played.joints((p, R, z), played.own(None, None, long)), FOOT + (0, 1.30, 0)); chain.o.hide_render = float(x) >= 9; S.render.filepath = f'{OUT}/{CAM}-{x}.jpg'; bpy.ops.render.render(write_still=True); print('drawn', CAM, x, flush=True)


main()
