# SPDX-License-Identifier: MIT
"""Where every painted piece lies in an armor's picture, in the shape the horse's painters read (forge's atlas): {px, density, rect: {name: [x, y, wide, high(, 1 = turned)]}, size: {name: [w, h, {kind}]}}."""

PX, DENSITY = 2048, 1692.5


def pack(pieces, px=PX, density=DENSITY, pad=6):
    """pieces: {name: (w, h, kind)} in metres of the painter -> atlas. Rows from the highest piece to the lowest; one that is as wide as the picture runs round without a seam."""
    A = {"px": px, "density": density, "rect": {}, "size": {n: [w, h, {"kind": k, **({"band": True} if w >= px / density * .99 or k == "band" else {})}] for n, (w, h, k) in pieces.items()}}
    todo = []
    y = 0
    for n, (w, h, k) in pieces.items():
        if A["size"][n][2].get("band"):
            q = round(h * density)
            A["rect"][n] = [0, y + pad, px, q]
            y += q + 2 * pad
        else:
            a, b = round(w * density), round(h * density)
            turn = b > a
            todo.append((min(a, b), max(a, b), n, turn))
    rows = []                                                                               # y, height, how far it is filled
    for h, w, n, turn in sorted(todo, reverse=True):
        for r in rows:
            if r[1] >= h and r[2] + w + 2 * pad <= px:
                break
        else:
            r = [y, h, 0]
            rows.append(r)
            y += h + 2 * pad
            if y > px:
                raise ValueError(f"{n} doesn't fit any more: {y} of {px}")
        A["rect"][n] = [r[2] + pad, r[0] + pad, w, h] + ([1] if turn else [])
        r[2] += w + 2 * pad
    A["used"] = y / px
    return A


def tight(pieces, px=PX, density=DENSITY, pad=6):
    """As pack, for many pieces of very different sizes: each goes to the lowest place where it fits, upright or turned."""
    import numpy as np
    A = {"px": px, "density": density, "rect": {}, "size": {n: [w, h, {"kind": k, **({"band": True} if w >= px / density * .99 else {})}] for n, (w, h, k) in pieces.items()}}
    top, todo = np.zeros(px, int), []
    for n, (w, h, k) in pieces.items():
        if A["size"][n][2].get("band"):
            q = round(h * density)
            A["rect"][n] = [0, int(top[0]) + pad, px, q]
            top += q + 2 * pad
        else:
            todo.append((round(w * density), round(h * density), n))
    for a, b, n in sorted(todo, key=lambda q: -max(q[0], q[1]) * min(q[0], q[1]) ** .5):
        best = None
        for w, h, turn in ((a, b, 0), (b, a, 1)):
            for x in np.r_[0, np.flatnonzero(np.diff(top)) + 1]:
                if x + w + 2 * pad <= px:
                    y = int(top[x:x + w + 2 * pad].max())
                    waste = int((y - top[x:x + w + 2 * pad]).sum())
                    q = (y + h, waste, int(x), y, w, h, turn)
                    best = q if best is None or q < best else best
        end, _, x, y, w, h, turn = best
        if end + 2 * pad > px:
            raise ValueError(f"{n} doesn't fit any more: {end + 2 * pad} of {px}")
        A["rect"][n] = [x + pad, y + pad, w, h] + ([1] if turn else [])
        top[x:x + w + 2 * pad] = y + h + 2 * pad
    A["used"] = float(sum(r[2] * r[3] for r in A["rect"].values())) / px ** 2
    return A


def place(A, name, uv):
    """0 to 1 in a piece -> 0 to 1 in the picture (down from the top, as in a glb)."""
    import numpy as np
    x, y, w, h, *turn = A["rect"][name]
    u, v = np.clip(uv[:, 0], 0, 1), np.clip(uv[:, 1], 0, 1)
    if turn:
        u, v = v, u
    if A["size"][name][2].get("band"):
        return np.column_stack([uv[:, 0], (y + .5 + v * (h - 1)) / A["px"]])
    return np.column_stack([(x + .5 + u * (w - 1)) / A["px"], (y + .5 + v * (h - 1)) / A["px"]])


def plain(A, path, rest):
    """What no piece uses becomes one flat color: such a picture packs a third smaller."""
    import numpy as np
    from PIL import Image
    im = np.array(Image.open(path))
    k, on = A["px"] / im.shape[0], np.zeros(im.shape[:2], bool)
    for x, y, w, h, *_ in A["rect"].values():
        on[max(0, int((y - 6) / k)):int((y + h + 6) / k) + 1, max(0, int((x - 6) / k)):int((x + w + 6) / k) + 1] = True
    im[~on] = rest
    Image.fromarray(im).save(path, optimize=True)
