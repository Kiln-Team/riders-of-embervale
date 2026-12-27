"""The left wing as something to build armour on: what armour_legend.py hands to build_wings(T, K, S, W). Blender's axes (x = the horse's left, -y = forward, z up), metres.
The wing is modelled spread out as in a glide; every piece is made on the left one, mirror=True makes the other.

u    metres along the arm: 0 the shoulder joint, W.ELBOW .88, W.WRIST 1.96, W.END 2.51 the end of the hand
a    round the arm: 0 the leading edge, up to 1 over the top to the trailing side, down to -1 along the underside (keep to -.6 ... .6: behind that the flight feathers begin)

  W.surf(u0, u1, a0, a1, off=.02)   a surface over the feathers of the arm, for p.plate(...), W.surf(...).at(u, v): u and v from 0 to 1. Metal on the leading edge: a0=-.35, a1=.45
  W.edge(us, off)                   points along the leading edge and which way is out there, for tubes, rows of studs, spikes
  W.at('wrist')                     a joint: place, out along the bone, up out of the wing, forward: for a disc or a boss (p.lathe)
  W.feather(1 ... 10)               a primary, 1 at the wrist, 10 the outermost: root, along, up, forward, length, joints (with a tip joint from 5 on): for a short blade near its root. Straight: the feather is not
  W.shaft(i, s, off)                points on its shaft, s from 0 the root to 1 the tip, for what reaches far out on it. With W.with_shaft(i) as its weights, or it stands off when the feather bends
Weights:  W.on('forearm')  one joint, a stiff plate; W.follow  as the arm's skin does (cloth, leather, chain; a hard plate over a joint would bend: the check says so)
  one plate for each bone and a cap on each joint folds well. Joints: arm, elbow, forearm, wrist, hand, thumb, primary01 ... primary10 (05 to 10 also _tip), covert1..3, shoulder1..4; the shoulder blade is root."""
import os
import sys

import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)); PEG = os.path.join(HERE, '..', 'pegasus')
for p in (os.path.join(PEG, 'look'), PEG):
    if p not in sys.path:
        sys.path.append(p)
import forge as f
import feathers as F
import glbz
import wing as G

B = lambda P: np.stack([P[..., 0], -P[..., 2], P[..., 1]], -1)          # model space of the glb -> Blender's


def bones(arm):
    """The wing's joints as bones of the rig, where the pegasus's skeleton has them."""
    import bpy
    if 'wing_arm_L' in arm.data.bones:
        return
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    hid = arm.hide_get(); arm.hide_set(False); arm.hide_viewport = False; arm.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); e = arm.data.edit_bones; at = G.rest(); inv = arm.matrix_world.inverted()
    for n in G.JOINTS:
        b = e.new(n); p, d = B(at[n][:3, 3]), B(at[n][:3, 0]); b.head = inv @ Vector(p); b.tail = inv @ Vector(p + d * .05); b.parent = e[G.PARENT[n]]
    bpy.ops.object.mode_set(mode='OBJECT'); arm.hide_set(hid)


class Wing:
    ELBOW, WRIST, END = F.UE, F.UW, F.UH

    def __init__(self, glb):
        q = next(x for x in glbz.mesh(glb)[0] if x['mat'] == 'WH_Feather'); P = B(q['P'].astype(float)); t = q['I'][(P[q['I']][:, :, 0] > 0).all(1)]; self.T = f.Target(P, t); self.J = {k: v for k, v in G.rest().items()}

    def skin_at(self, u, a):
        """The bare arm under the feathers, and which way is out."""
        u, a = np.broadcast_arrays(np.asarray(u, float), np.asarray(a, float)); sh = u.shape; u, a = u.ravel(), a.ravel()

        def P(u, a):
            q = np.abs(a); s = np.where(a >= 0, 1., -1.); h = np.where(s > 0, F.up_(u), F.down(u)); return F.place(u, F.front(u) - q * (F.front(u) + F.back(u)), s * h * F.profile(q) * np.interp(u, [0, .35], [1, .78]))
        c = F.place(u, F.front(u) - .45 * (F.front(u) + F.back(u)), 0 * u); p = P(u, a); e = np.clip(np.abs(a), .03, 1) * np.where(a >= 0, 1, -1); n = np.cross(P(u + .01, e) - P(u - .01, e), P(u, e + .02) - P(u, e - .02)); n = np.where(np.abs(a)[:, None] < .03, F.frames(u)[1][:, :, 2], n); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); n *= np.where((n * (p - c)).sum(1) < 0, -1, 1)[:, None]
        return B(p).reshape(*sh, 3), B(n).reshape(*sh, 3)

    def surf(self, u0, u1, a0, a1, off=.02, n=(41, 21), smooth=4):
        U, A = np.meshgrid(np.linspace(u0, u1, n[0]), np.linspace(a0, a1, n[1]), indexing='ij'); P, N = self.skin_at(U, A); D = np.zeros(U.shape)
        for i in range(n[0]):
            for j in range(n[1]):
                d = self.T.far(P[i, j] - N[i, j] * .01, N[i, j], .09); D[i, j] = 0 if d is None or not np.isfinite(d) else d - .01
        D = np.maximum(f.blur(np.clip(D, 0, .07), smooth), 0); return f.Surf(P + N * (D + off)[..., None], out=N)

    def edge(self, us, off=.02):
        P, N = self.skin_at(np.asarray(us, float), 0 * np.asarray(us, float)); return P + N * off, N

    def at(self, joint):
        M = self.J[f'wing_{joint}_L']; return B(M[:3, 3]), B(M[:3, 0]), B(M[:3, 1]), B(M[:3, 2])

    def feather(self, i):
        q = [x for x in G.flights() if x['kind'] == 'P'][i - 1]; n = f'wing_primary{i:02d}'; return dict(root=B(q['base']), along=B(q['F'][:, 0]), up=B(q['F'][:, 1]), forward=B(q['F'][:, 2]), length=q['L'], joints=[n + '_L'] + ([n + '_tip_L'] if n + '_tip_L' in self.J else []))

    def shaft(self, i, s, off=0.):
        q = self.feather(i); s = np.asarray(s, float); up, ahead = F.shaft(i, s)[:2]; return q['root'] + q['along'] * (s * q['length'])[:, None] + q['up'] * (up + off)[:, None] + q['forward'] * ahead[:, None]

    def with_shaft(self, i):
        def weights(K, V):
            q = self.feather(i); t = F.shaft(i, (np.asarray(V, float) - q['root']) @ q['along'] / q['length'])[4]; out = np.zeros((len(V), len(K.names))); out[:, K.ix[q['joints'][0]]] = 1 - t
            if len(q['joints']) > 1:
                out[:, K.ix[q['joints'][1]]] = t
            return out
        return weights

    def on(self, joint):
        return lambda K, V: K.one(V, **{f'wing_{joint}_L': 1})

    def follow(self, K, V):
        us = np.linspace(-.1, F.UH, 200); L = B(F.place(us, 0 * us, 0 * us)); V = np.asarray(V, float); u = us[((V[:, None] - L[None]) ** 2).sum(-1).argmin(1)]; out = np.zeros((len(V), len(K.names)))
        for j, w in F.arm_weights(u).items():
            out[:, K.ix[G.NAME(j, 'L')]] += w
        return out / out.sum(1, keepdims=True)
