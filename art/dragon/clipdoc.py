# SPDX-License-Identifier: MIT
"""clipdoc.py [--check]: renews the tables of CLIPS.md between its marks from models/dragon-flight.json, so that the notes never say something else than the file."""
import json, re, sys
from pathlib import Path
HERE = Path(__file__).resolve().parent; T = json.loads((HERE.parents[1] / 'models/dragon-flight.json').read_text()); DOC = HERE / 'CLIPS.md'
row = lambda c: '| ' + ' | '.join(str(x) for x in c) + ' |\n'; sec = lambda x: f'{x:.2f}'.rstrip('0').rstrip('.')


def table(head, rows): return row(head) + row(['---'] * len(head)) + ''.join(row(r) for r in rows)


def lean(n, every=3):
    w = T['links'][n]['way']; w = [r for k, r in enumerate(w) if k % every == 0 or k == len(w) - 1]; z = lambda v, d=0: f'{v + 0:.{d}f}'.replace('-0.0', '0.0') if d else str(int(round(v)))
    return table(['second', 'nose up °', 'bank to the right °', 'speed m/s', 'path up °', 'turn °/s', 'g', 'height m', 'ahead m', 'to the right m'], [[z(r[0], 1), z(r[1]), z(r[2]), z(r[3], 1), z(r[4]), z(r[5]), z(r[6], 1), z(r[7], 1), z(r[8], 1), z(r[9], 1)] for r in w])


def parts():
    v = lambda e: ' × '.join(k for k in ('turn', 'climb') if len({c.get(k, 0) for c in e['clips'].values()}) > 1) or '-'; push = lambda n: ', '.join(sec(x) for x in T['push'].get(n, [])) or '-'; flame = lambda n: ' to '.join(sec(x) for x in T['flame'][n]) if n in T['flame'] else '-'; first = lambda n, e: n if n in e['clips'] else sorted(e['clips'])[-1]
    yield 'loops', table(['state', 'seconds', 'mixed by', 'fades in', 'leave it every', 'pushes at', 'flame'], [[f'`{n}`', sec(e['seconds']), v(e), sec(e['blendIn']), sec(e['leaveEvery']) if 'leaveEvery' in e else 'any time', push(n), flame(n)] for n, e in T['states'].items()])
    yield 'links', table(['state', 'from', 'to', 'go over at', 'mixed by', 'fades in', 'pushes at', 'flame'], [[f'`{n}`', f"`{e['from']}`", f"`{e['to']}`", f"**{e['goOverAt']:.2f}**", v(e), sec(e['blendIn']), push(first(n, e)), flame(n)] for n, e in T['links'].items()])
    for n in ('dive_in_right', 'pull_out'): yield n, lean(n)


if __name__ == '__main__':
    t = old = DOC.read_text()
    for n, s in parts(): t, k = re.subn(rf'(<!-- {n} -->\n).*?(<!-- end -->)', lambda m: m[1] + s + m[2], t, flags=re.S); assert k == 1, n
    if '--check' in sys.argv: sys.exit('CLIPS.md is older than the table' if t != old else 0)
    DOC.write_text(t); print('CLIPS.md', 'renewed' if t != old else 'as it was')
