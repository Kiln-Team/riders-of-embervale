"""Joints that move by themselves, for what turns or floats on an armour: one set for all armours, on horse and pegasus alike. A piece hangs on one of them with K.one(V, turn_head=1).
Today the pictures and the check move them (this file works out how); in the game they move only after the one step that writes them into skeleton and clips (CONTRACT-LEGEND.md, chapter 3). Until then, and with FLOAT=0, every one of them is simply its parent: the piece stands still.

  turn_head   round the neck close behind the ears, leaning back by 23 degrees: a sun ring, a halo. The neck goes through its middle, so it is open there: from 36 cm outwards
  turn_neck   on the neck; axis along the neck: a ring round it, from 42 cm outwards
  turn_croup  behind the saddle; axis along the back: a ring round the barrel, in front of the thighs, from 55 cm outwards. On the pegasus the folded wing lies there: p.wings = True
        A ring has to look the same after every STEP degrees (30: twelve like teeth, or 6, 4, 3 pairs of six ...  a number that divides by twelve): it goes on by whole steps with every round of a clip, so the end of
        the clip looks like its beginning. Standing it turns by about 8 degrees a second, at a walk 25, at a gallop 55. One that isn't alike all round would jump back again and again.
  float_fl fr rl rr   beside shoulders and flanks, half a metre out: they lag behind the body, swing past when it stops and hover up and down while it stands
  float_top   over the croup, for what floats above the horse
  page        turns over from the horse's right to its left once in a round of the clip (in clips under two seconds it lies still), about the book's back (the line along the horse through this place)
Wishes of the seven, for any armour that has a use for them:
  hang_tusk   half a metre left of the breast, at shoulder height: something small on a string (T1's carved horse on the left tusk). Hangs down whatever the body does, swings with every stride
  hang_throat in front of the foot of the neck: a bell, a lantern, a censer (T2, l4). Hangs down also when the horse grazes; swings freely ahead, but at most 5 degrees back towards the breast or sideways towards the forelegs
  stream      behind the saddle on the right, head height of the rider: a pennon's pole end (T2's crook). The cloth behind it beats like in the wind, slowly standing, fast at a gallop
  rear_poll   above the poll, halfway between skull and neck: what rears up there (T6's serpent) stays in one piece when the horse puts its head down
Wishes of the legendary four:
  hang_neck   left of the neck, halfway up: what hangs there on a cord (l3's crown in its cloth). Hangs down also when the horse grazes, and hardly swings towards the neck
  hang_hip    left behind the saddle, on the loot: a small lantern (l3). At most 35 degrees away from how it hangs on the standing horse, and hardly inwards, so it stays clear of stirrup and leather
  breath_L R  hinges under the withers, left and right, for ribs that lie round the breast (l4): they open outwards and ahead like fingers with every breath of the horse, 2 cm at their tips at rest, 3 cm at a
        gallop, and stay still, half open, in a dive. Breathed out is how they are built: they never go further in. The horse's own breath is in most clips (its nostrils: art/anim/rig.py, flesh); they go with that
  hang_breast where hang_throat is, with the same limits, but on the breast instead of the neck: a lantern inside those ribs (l4). What holds it takes the breast plate's weights, so hand, ribs and lantern stay
        together. While the horse grazes, the neck comes down over it; hang_throat goes along with the neck and stays free there"""
import math

import numpy as np

STEP = 30.
SLOW, FAST, LIVELY = 8., 55., .9          # degrees a second at rest and at a gallop; metres a second that the chest goes up, down and about there
#   name: (parent, place in the model's axes x left, y up, z forward, kind, axis or phase)
_n = np.array([0, .454, .416]) / np.hypot(.454, .416)
JOINTS = dict(turn_head=('neck_004', (0, 2.42, 1.36), 'turn', (0, .39, .92)), turn_neck=('neck_002', (0, 2.087, 1.127), 'turn', tuple(_n)), turn_croup=('spine_003', (0, 1.62, -.30), 'turn', (0, 0, 1)),
              float_fl=('spine_006', (.55, 1.85, .85), 'float', 0.), float_fr=('spine_006', (-.55, 1.85, .85), 'float', .5), float_rl=('spine_002', (.55, 1.80, -.62), 'float', .25), float_rr=('spine_002', (-.55, 1.80, -.62), 'float', .75), float_top=('spine_002', (0, 2.35, -.55), 'float', .6),
              page=('spine_006', (-.42, 2.20, .62), 'page', (0, 0, 1)),
              hang_tusk=('spine_006', (.568, 1.965, 1.471), 'hang', .13), hang_throat=('neck_001', (0, 1.782, 1.436), 'hang', (.25, 170., 5., 'spine_006')), stream=('spine_002', (-.345, 2.52, -.687), 'stream', (4., 10.)), rear_poll=('neck_004', (0, 2.72, 1.42), 'between', 'skull'),
              hang_neck=('neck_002', (.15, 2.50, 1.00), 'hang', (.30, 170., 5.)), hang_hip=('spine_003', (.468, 1.36, -.16), 'hang', (.15, 35., 5.)), breath_L=('spine_006', (.36, 1.90, .56), 'breath', 1.), breath_R=('spine_006', (-.36, 1.90, .56), 'breath', -1.),
              hang_breast=('spine_006', (0, 1.782, 1.436), 'hang', (.25, 170., 5.)))
NEED = 'spine_006', 'skull', 'nose_L'          # what moves() reads besides the parents: how lively the horse is, and its breath
SOFT, DAMP, FAR = 7., .45, .09          # how quickly a floating thing follows (1/s), how soon it rests, how far it may lag behind (m)
LEAF = 2.          # in clips shorter than this (seconds) no page turns: landing, hovering, strikes would whip it over
HOVER = .022          # metres up and down while the horse stands
WIND, TIP, SWING, REST, GIVE = 3.5, 65., 60., 4., .3          # how hard the air pushes back what hangs, at a gallop (m/s2); how far it may be from how it hangs on the standing horse, and from straight down (degrees); how soon it comes to rest (1/s); how much of the body's jolts it takes (all of them would throw it over its own string)
BREATH, OPEN, REACH = .0035, (.02, .03), .737          # how far the left nostril goes out with a breath (m); how far the ribs' tips go, at rest and at a gallop (m); how far a tip goes for one radian: (.26, .69) from the hinge, seen from above


def turn(axis, deg):
    x, y, z = np.asarray(axis, float) / np.linalg.norm(axis); c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg)); k = 1 - c
    return np.array([[c + x * x * k, x * y * k - z * s, x * z * k + y * s], [y * x * k + z * s, c + y * y * k, y * z * k - x * s], [z * x * k - y * s, z * y * k + x * s, c + z * z * k]])


def about(p, R, d=(0, 0, 0)):
    M = np.eye(4); M[:3, :3] = R; M[:3, 3] = np.asarray(p) - R @ p + d; return M


def moves(names, M, seconds, loop=None, clip=''):
    """How far each of these joints has moved from the bind pose, for every frame: M (frames, joints, 4, 4) as in the kit's clips, model axes. -> (names, M) with the new ones at the end. loop: found out from the chest when not said. clip: its name; a dive can't be told from the joints (the game tilts the body), and in a dive nothing breathes."""
    if 'turn_head' in map(str, names):
        return [*map(str, names)], M
    n = len(M); at = {str(k): i for i, k in enumerate(names)}; t = np.linspace(0, seconds, n); out = []; body = M[:, at['spine_006'], :3, 3].astype(float); busy = min(1., np.linalg.norm(np.diff(body, axis=0), axis=1).sum() / max(seconds, 1e-6) / LIVELY); loop = bool(np.abs(M[0, at['spine_006']] - M[-1, at['spine_006']]).max() < .02) if loop is None else loop
    air = breath(M, at, t, seconds, busy, loop and n > 2, clip)
    for name, (parent, p, kind, how) in JOINTS.items():
        P = M[:, at[parent]].astype(float); p = np.array(p, float)
        if kind == 'hang':
            out.append(hang(P, p, *(how[:3] if isinstance(how, tuple) else (how, TIP, None)), t, loop and n > 2, WIND * busy, body=M[:, at[how[3]]].astype(float) if isinstance(how, tuple) and len(how) > 3 else None)); continue
        if kind == 'between':
            Q = M[:, at[how]].astype(float); out.append(np.stack([between(a, b, p) for a, b in zip(P, Q)])); continue
        if kind == 'turn':
            steps = max(1, round((SLOW + (FAST - SLOW) * busy) * seconds / STEP)); L = [about(p, turn(how, steps * STEP * x / max(seconds, 1e-6))) for x in t]
        elif kind == 'stream':
            k = max(1, round((.35 + 1.9 * busy) * seconds)); w = 2 * math.pi * k * t / max(seconds, 1e-6); a = how[0] + (how[1] - how[0]) * busy; L = [about(p, turn((0, 1, 0), a * math.sin(x)) @ turn((1, 0, 0), .4 * a * math.sin(2 * x + 1))) for x in w]
        elif kind == 'breath':
            L = [about(p, turn((0, 1, 0), how * x)) for x in air]
        elif kind == 'page':
            s = np.clip((t / max(seconds, 1e-6) - .25) / .5, 0, 1) * (seconds >= LEAF); L = [about(p, turn(how, 180 * x)) for x in s * s * (3 - 2 * s)]
        else:
            X = np.einsum('fij,j->fi', P, np.append(p, 1))[:, :3]; lag = follow(X, t, loop and n > 2); slow = min(1., seconds / 3) if loop else 0.; k = max(1, round(seconds / 4)); hover = HOVER * slow * np.sin(2 * math.pi * (k * t / max(seconds, 1e-6) + how)); L = []
            for f in range(n):
                back = P[f, :3, :3].T @ lag[f]; back[1] += hover[f]; tip = np.degrees(np.array([back[2], 0, -back[0]])) * 1.2; a = np.linalg.norm(tip); L.append(about(p, turn(tip, a) if a > .01 else np.eye(3), back))
        out.append(np.einsum('fij,fjk->fik', P, np.array(L)))
    return [*map(str, names), *JOINTS], np.concatenate([M, np.stack(out, 1).astype(M.dtype)], 1)


def breath(M, at, t, seconds, busy, loop, clip):
    """How far the ribs stand open in every frame, in degrees. With the horse's own breath where the clip has one, else with one of its own in whole breaths; half open where nothing breathes: in a dive, in a strike or a jump."""
    s, tip = np.zeros(len(t)), OPEN[0]
    if not dive(clip):
        s = (np.linalg.inv(M[:, at['skull']].astype(float)) @ M[:, at['nose_L']].astype(float))[:, 0, 3] / BREATH; most = np.abs(s).max()
        if most > .3:
            tip = OPEN[0] + (OPEN[1] - OPEN[0]) * min(1., max(0., (most - 1) / .3)); s = s / most
        elif loop and seconds > .5:
            tip = OPEN[0] + (OPEN[1] - OPEN[0]) * busy; s = np.sin(2 * math.pi * max(1, round((.25 + 1.6 * busy) * seconds)) * t / seconds)
        else:
            s = np.zeros(len(t))
    return np.degrees(tip * (1 + s) / 2 / REACH)


def dive(clip):
    return 'dive' in clip.split('_') or clip.startswith('stoop')


def hang(P, p, length, tip, inwards, t, loop, wind, sub=8, body=None):
    """A thing on a string of this length at the place p of the parent, at most tip degrees from how it hangs on the standing horse, and inwards degrees towards the horse (None: no matter), seen from the parent or from another joint (body): its matrices. It hangs down by its weight, not by the parent's turn, and swings with what the parent does."""
    n = len(P); H = np.einsum('fij,j->fi', P, np.append(p, 1))[:, :3]; dt = (t[-1] - t[0]) / max(n - 1, 1) / sub; R = P[:, :3, :3]; down = np.array([0, -1., 0]); x = H[0] + down * length; v = np.zeros(3); D = np.tile(down, (n, 1)); g = np.array([0, -9.81, -wind]); keep = math.exp(-REST * dt) if dt > 0 else 0
    H = H - (H[-1] - H[0]) * np.linspace(0, 1, n)[:, None] if loop else H; H = H.mean(0) + GIVE * (H - H.mean(0)); x = H[0] + down * length
    for _ in range(max(3, math.ceil(4 / max(t[-1] - t[0], .1))) if loop else 1):
        for f in range(n if dt > 0 else 0):
            D[f] = (x - H[f]) / length
            for s in range(sub if f < n - 1 else 0):
                h = H[f] + (H[f + 1] - H[f]) * (s + 1) / sub; v = (v + g * dt) * keep; y = x + v * dt; d = y - h; y = h + d / max(np.linalg.norm(d), 1e-9) * length; v = (y - x) / dt; x = y
    if loop:
        D = D + (D[0] - D[-1]) * np.linspace(0, 1, n)[:, None]
    out = []
    for f in range(n):
        d = D[f] / np.linalg.norm(D[f]); c = np.cross(down, d); w = math.degrees(math.atan2(np.linalg.norm(c), down @ d)); d = turn(c, SWING * math.tanh(w / SWING)) @ down if w > .01 else d; d = d if inwards is None else outside(R[f] if body is None else body[f, :3, :3], d, np.sign(p[0]), math.sin(math.radians(inwards))); a = R[f] @ down; c = np.cross(a, d); s = np.linalg.norm(c); w = math.degrees(math.atan2(s, a @ d)); w = tip * math.tanh(w / tip); G = np.eye(4); G[:3, :3] = (turn(c, w) if s > 1e-6 else np.eye(3)) @ R[f]; G[:3, 3] = P[f, :3, :3] @ p + P[f, :3, 3] - G[:3, :3] @ p; out.append(G)
    return np.stack(out)


def outside(R, d, side, most):
    """The direction d, turned so that it doesn't go into the horse: what is too much towards its middle goes down along the parent instead. So a thing stays beside the neck when the horse lies on its other side.
    A thing in the middle (side 0) hangs in front of the breast: it goes neither back into the breast nor sideways into the forelegs."""
    e = R.T @ d; into = False
    for u in ((-side, 0, 0),) if side else ((0, 0, -1), (1, 0, 0), (-1, 0, 0)):
        c = e @ u
        if c > 0:
            k = most * math.tanh(c / most); e = e - (c - k) * np.array(u) - (0, c - k, 0); into = True
    return R @ (e / np.linalg.norm(e)) if into else d


def between(A, B, p):
    """Halfway between two joints, in place and turn."""
    q = quat(A[:3, :3]); r = quat(B[:3, :3]); q = q + (r if q @ r >= 0 else -r); G = np.eye(4); G[:3, :3] = unquat(q / np.linalg.norm(q)); G[:3, 3] = ((A + B) @ np.append(p, 1))[:3] / 2 - G[:3, :3] @ p; return G


def quat(m):
    """x y z w of a turn."""
    t = np.array([1 + m[0, 0] - m[1, 1] - m[2, 2], 1 - m[0, 0] + m[1, 1] - m[2, 2], 1 - m[0, 0] - m[1, 1] + m[2, 2], 1 + m[0, 0] + m[1, 1] + m[2, 2]]); i = int(np.argmax(t)); s = m + m.T; k = [m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1]]
    q = np.array([[t[0], s[0, 1], s[0, 2], k[0]], [s[0, 1], t[1], s[1, 2], k[1]], [s[0, 2], s[1, 2], t[2], k[2]], [*k, t[3]]][i], float); return q / np.linalg.norm(q)


def unquat(q):
    x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def follow(X, t, loop, sub=8):
    """A thing on a soft spring that follows the points X: how far it is from them. A loop is run round until it repeats."""
    n = len(X); dt = (t[-1] - t[0]) / max(n - 1, 1) / sub
    if n < 3 or dt <= 0:
        return np.zeros((n, 3))
    Y = X.copy()
    if loop:
        drift = X[-1] - X[0]; Y = X - drift * np.linspace(0, 1, n)[:, None]
    x, v = Y[0].copy(), np.zeros(3); out = np.zeros((n, 3))
    for _ in range(max(2, math.ceil(3 / max(t[-1] - t[0], .1))) if loop else 1):
        for f in range(n):
            out[f] = x - Y[f]
            for s in range(sub if f < n - 1 else 0):
                g = Y[f] + (Y[f + 1] - Y[f]) * (s + 1) / sub; v = (v + dt * SOFT ** 2 * (g - x)) / (1 + 2 * DAMP * SOFT * dt + (SOFT * dt) ** 2); x = x + dt * v
    d = np.linalg.norm(out, axis=1, keepdims=True); out *= FAR * np.tanh(d / FAR) / np.maximum(d, 1e-9)
    if loop:
        out += (out[0] - out[-1]) * np.linspace(0, 1, n)[:, None]          # what is left of the seam
    return out


def bones(arm):
    """The same joints as bones of the Blender rig."""
    import bpy
    from mathutils import Vector
    if 'turn_head' in arm.data.bones:
        return
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    hid = arm.hide_get(); arm.hide_set(False); arm.hide_viewport = False; arm.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); e = arm.data.edit_bones; inv = arm.matrix_world.inverted()
    for n, (parent, p, _, _) in JOINTS.items():
        b = e.new(n); p = Vector((p[0], -p[2], p[1])); b.head = inv @ p; b.tail = inv @ (p + Vector((0, 0, .05))); b.parent = e[parent]
    bpy.ops.object.mode_set(mode='OBJECT'); arm.hide_set(hid)


def skeleton(path, out):
    """A glb with these joints added to its skeleton, all on `root` like the horse's own; mesh and clips stay as they are. (In the clips: art/anim/armour_joints.py)"""
    import json
    import struct
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + n]); B = bytearray(b[28 + n:]); sk = J['skins'][0]; a = J['accessors'][sk['inverseBindMatrices']]; v = J['bufferViews'][a['bufferView']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
    I = np.frombuffer(bytes(B[o:o + 64 * a['count']]), '<f4').reshape(-1, 4, 4).transpose(0, 2, 1).astype(float); at = {J['nodes'][q]['name']: i for i, q in enumerate(sk['joints'])}; rows = [*I]
    for k, (parent, p, _, _) in JOINTS.items():
        if k in at:
            continue
        L = I[at['root']] @ about(np.zeros(3), np.eye(3), p); node = J['nodes'][sk['joints'][at['root']]]; node.setdefault('children', []).append(len(J['nodes'])); sk['joints'].append(len(J['nodes'])); J['nodes'].append(dict(name=k, translation=[round(float(x), 7) for x in L[:3, 3]], rotation=[round(float(x), 7) for x in quat(L[:3, :3])])); G = np.eye(4); G[:3, 3] = -np.array(p, float); rows.append(G)
    B += b'\0' * (-len(B) % 4); J['bufferViews'].append(dict(buffer=0, byteOffset=len(B), byteLength=64 * len(rows))); J['accessors'].append(dict(bufferView=len(J['bufferViews']) - 1, componentType=5126, count=len(rows), type='MAT4')); sk['inverseBindMatrices'] = len(J['accessors']) - 1; B += np.array(rows).transpose(0, 2, 1).astype('<f4').tobytes(); J['buffers'][0]['byteLength'] = len(B)
    j = json.dumps(J, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); open(out, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(j) + len(B)) + struct.pack('<II', len(j), 0x4E4F534A) + j + struct.pack('<II', len(B), 0x004E4942) + bytes(B)); return out
