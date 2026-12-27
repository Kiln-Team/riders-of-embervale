"""The colossus on the wing: bronze bands one over the other like those down its neck, red horsehair under them like the brush of its helmet, and its face once more, small, on the wrist."""
import numpy as np

import forge as f
from armours import peg_lib as g, t3_forms as form
from armours.t3_helpers import studs
from forge import R, lerp, ss

SMALL = .0098          # the face on the wrist: metres for one centimetre of the great one's drawing (there about .03)


def build_wings(T, K, S, W):
    for joint, count, a in (('arm', 3, (-.30, .38)), ('forearm', 6, (-.38, .62)), ('hand', 3, (-.50, .64))):
        u0, u1 = g.bone(W, joint); d = (u1 - u0) / count; w = W.on(joint)
        # hair: one sheet that lies back over the feathers, its ends a second one
        if joint != 'arm':
            L, n = (.215, R(20, 4)) if joint == 'forearm' else (.150, R(10, 3)); us = np.linspace(u0 + .01, u1, n + 1); rows = [g.back(W, joint, u, .42, L * (1 + .05 * np.sin(i * 2.3)), out=.18, n=6, lift=.016, rise=.022)[0] for i, u in enumerate(us)]; P = np.array(rows); x = np.linspace(0, u1 - u0, n + 1)
            k = np.array([0, 2, 5]); p = f.Part('wing_hair_' + joint, 'AR_Soft', w, mirror=True); p.hard = False; G = P[:, k]; uv = np.stack(np.meshgrid(x + (.1 if joint == 'forearm' else 1.1), np.array([.02, .10, .225]), indexing='ij'), -1); up = np.broadcast_to(W.at(joint)[2], G.shape); p.grid(G, 'hr_side', flip=p._flip(G, up), uv=uv, size=(1.733, .234))
            if not g.far():
                e = P[:, 5] - P[:, 3]; G = np.stack([P[:, 4], P[:, 5] + e * .10, P[:, 5] + e * .62], 1) + W.at(joint)[2] * .004; uv = np.stack(np.meshgrid(x + .3, np.array([.002, .040, .088]), indexing='ij'), -1); q = f.Part('wing_hair_ends_' + joint, 'AR_Soft', w, mirror=True); q.hard = False; q.grid(G, 'hr_tip', flip=q._flip(G, up), uv=uv, size=(1.911, .090))
        # bands from the tip inwards: each lies over the one nearer to the shoulder, as a closed wing sheds the rain
        for k in range(count):
            s, p = g.lies(f'wing_band_{joint}{k}', W, joint, 'br_band', u=(u0 + d * k - .012 * (k > 0), u0 + d * (k + 1) + .016), a=a, off=.023 if joint == 'hand' else .017, relief=lambda x, y: .017 * x + .007 * np.sin(np.pi * np.clip(x, 0, 1)), hi=lambda U: 1 - .10 * (2 * U - 1) ** 2, n=(3, 7), thick=.008, edges='UV')
            if f.LOD[0] > .4 and joint != 'arm':          # the upper arm lies inside when the wing is folded
                y = np.linspace(.03, .94, R(9, 4)); r = f.Part(f'wing_roll_{joint}{k}', 'AR_Main', w, mirror=True); P, N = s.at(0 * y + .985, y) + s.normal(0 * y + .985, y) * .017, s.normal(0 * y + .985, y); b = np.linspace(-.4, np.pi + .4, 4); r.sweep(P, np.stack([np.cos(b), np.sin(b)], 1) * .0078, 'br_roll', up=N)
                q = s.at(np.array([.55]), np.array([.66])); m = s.normal(np.array([.55]), np.array([.66])); studs(f'wing_stud_{joint}{k}', q + m * .014, m, .013, w, seg=7).rooted = True
    g.cap('wing_dome', W, 'elbow', [(.074, -.016), (.074, .006), (.060, .028), (.034, .044), (0, .050)], 'br_stud', off=.030, a=.20, uvscale=.018)
    # the face: the great one's own relief
    s = W.surf(W.WRIST - .02, W.WRIST + .02, .10, .24, off=.0, n=(5, 5)); c, n = s.at(.5, .5), s.normal(.5, .5); up = W.at('wrist')[3]; up = g.unit(up - n * (up @ n)); side = np.cross(up, n); c = c + n * .040 - up * .020
    nt, nr = R(42, 12), R(16, 5); th = np.linspace(-np.pi, np.pi, nt + 1); r = np.linspace(0, 1, nr)[None] * form.edge(th)[:, None]; x, y = r * np.sin(th)[:, None], -r * np.cos(th)[:, None]; v = form.CY + np.where(y > 0, y * .62, y * .98); hgt = form.face(x, v); big = form.FACE; P = c + side * (x * SMALL)[..., None] + up * ((v - form.CY) * SMALL)[..., None] + n * (hgt * SMALL * 1.15)[..., None]
    p = f.Part('wing_face', 'AR_Main', W.on('wrist'), mirror=True); p.sharp = 80; p.rooted = True; p.grid(P, 'br_face', flip=p._flip(P, np.broadcast_to(n, P.shape)), uv=np.stack([x * big + .42, .17 - v * big], -1), size=(.84, .585))
    if f.LOD[0] > .15:
        e = P[:, -1]; G = np.stack([e, e - n * .040], 1); q = np.r_[0, np.cumsum(np.linalg.norm(np.diff(e, axis=0), axis=1))]; uv = np.zeros(G.shape[:2] + (2,)); uv[..., 0] = q[:, None]; uv[..., 1] = [0, .030]; p.grid(G, 'br_side', flip=np.repeat(c[None], nt + 1, 0) - n * .02, uv=uv, size=(1., .042), band=True)
