#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""wire.py [assets.json of a cook]: puts the harpoons into the mod: their steps (art/harpoon/steps.json) into assets/cook.json, the lines a cook made for them into assets/assets.json, and an empty file for each of their models and
clips into the light package (art/pack/light). Run it again after a change; it leaves everything else in those files as it is."""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OURS = re.compile(r'(^|[/_.])(models_)?harpoon[-_./]'); NOT = re.compile(r'(^|/)sound/|clip_rider_|^rider')          # their sounds and the player's poses are somebody else's
ours = lambda name: OURS.search(name) and not NOT.search(name)


def among(file, key, old, new, before):
    """Takes ours out of the list and puts them in again before the first one of the rest for which `before` says so."""
    p = ROOT / file; whole = json.loads(p.read_text()); rest = [x for x in whole[key] if not old(x)]; at = next(i for i in range(len(rest)) if before(rest, i))
    whole[key] = rest[:at] + new + rest[at:]; p.write_text(json.dumps(whole, indent=2, ensure_ascii=False) + '\n'); print(file, len(new), 'of ours at', at, 'of', len(whole[key]))


if __name__ == '__main__':
    steps = json.loads((ROOT / 'art/harpoon/steps.json').read_text())
    among('assets/cook.json', 'steps', lambda s: s['tool'] != 'soundcook' and ours(s.get('name') or s.get('skeleton') or ''), steps, lambda r, i: str(r[i - 1].get('name')) == 'models/finish/spear')
    if len(sys.argv) > 1:
        made = json.loads(Path(sys.argv[1]).read_text())['entries']; strange = [e['file'] for e in made if not ours(e['file'])]; assert not strange, strange[:5]
        among('assets/assets.json', 'entries', lambda e: ours(e['file']), made, lambda r, i: all(e['file'].startswith('graphs/') for e in r[i:]))
    empty = (ROOT / 'art/pack/light/models/pegasus.glb').read_bytes(); asked = {w for b in (ROOT / 'blocks').glob('harpoon*.json') for w in re.findall(r'"(models/harpoon/[^"]+\.glb)"', b.read_text())}
    there = ROOT / 'art/pack/light/models/harpoon'; there.mkdir(parents=True, exist_ok=True)
    for f in there.iterdir():
        if f'models/harpoon/{f.name}' not in asked: f.unlink()
    for a in sorted(asked): (ROOT / 'art/pack/light' / a).write_bytes(empty)
    print('stand-ins', sorted(asked))
