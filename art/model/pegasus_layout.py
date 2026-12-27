#!/usr/bin/env python3
"""Where the pieces of the seven craftable armours lie in their pictures: pegasus_layout.py <the horse's t3.atlas.json as it was painted> <the finished t3.glb in full quality> <armours/t3.atlas.json to write>
Only written if the finished horse reaches the far edges of every place of the layout (within a tenth of a pixel; build.fit stretches every piece to them): then it is the layout the pictures were painted by. Used by armour_pegasus.py; to be run again only when a horse's armour is painted anew."""
import json
import struct
import sys

import numpy as np

KIND = {'AR_Main': 'armour', 'AR_Soft': 'soft', 'AR_Fine': 'fine'}


def triangles(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; J, B = json.loads(b[20:20 + n]), b[28 + n:]

    def acc(i):
        a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]; k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]; return np.frombuffer(B, {5123: '<u2', 5125: '<u4', 5126: '<f4'}[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
    return {J['materials'][q['material']]['name']: acc(q['attributes']['TEXCOORD_0']).astype(float)[acc(q['indices']).reshape(-1, 3)] for m in J['meshes'] for q in m['primitives'] if J['materials'][q['material']]['name'] in KIND}


def main():
    old, glb, out = sys.argv[1:]; L = json.load(open(old)); T = triangles(glb); own, worst, empty, full = {}, (0, ''), [], 0
    for m, a in KIND.items():
        if (m in T) != (a in L):
            sys.exit(f'{m} is in one of the two only')
        if a not in L:
            continue
        x = own[a] = L[a]; uv = T[m] * x['px']; c = uv.mean(1)
        for k, r in x['rect'].items():
            w, h, o = x['size'][k]
            if o.get('band'):
                continue
            at = (c[:, 0] > r[0] - 2) & (c[:, 0] < r[0] + r[2] + 2) & (c[:, 1] > r[1] - 2) & (c[:, 1] < r[1] + r[3] + 2)
            if not at.any():
                empty.append(k); continue
            if o.get('disc') or o.get('fixed') or k == 'cloth':
                continue                                    # these keep their own measure
            far = r[:2] + np.array([w, h])[::-1 if len(r) == 5 else 1] * x['density']; worst = max(worst, (float(np.abs(uv[at].reshape(-1, 2).max(0) - far).max()), k)); full += 1
    print(f"{out.split('/')[-1]}: {sum(len(x['rect']) for x in own.values())} places, {full} filled to the edge, off by {worst[0]:.2f} pixels at most ({worst[1]})" + (f', not worn on the finest horse: {empty}' if empty else ''))
    if worst[0] > .1:
        sys.exit('that is not the layout of these pictures; nothing written')
    json.dump(own, open(out, 'w'), separators=(',', ':'))


if __name__ == '__main__':
    main()
