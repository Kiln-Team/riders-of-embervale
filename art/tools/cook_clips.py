#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Kiln's clip cook with the clips made side by side: python3 art/tools/cook_clips.py --kiln KILN/tools --exe ENSHROUDED.EXE [--parts N] [MOD]   (Linux, mac)

Leaves the same files as Kiln's own
    animcook.py --exe EXE recipe assets/cook.json --no-dispatch --update-manifest
byte for byte: that is what runs here in the end. Only that it finds its clips finished, for turning the frames of an animation into a clip of the game (cook_clip) takes
nearly all of its time and depends on nothing but the animation, the skeleton and the step's own words. A clip that is not among the finished ones it makes itself, as always.
Models and sounds are other tools' steps: art/tools/cook_looks.py, Kiln's soundcook. Afterwards, as after every cook: art/anim/turn_graph.py, art/tools/clean_reports.py."""
import argparse
import json
import multiprocessing
import os
import sys
import time
from pathlib import Path


def words(anim, skel, loop, tolerance, root_motion):
    return json.dumps([anim, skel.guid, loop, tolerance, root_motion], sort_keys=True)


def main():
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument('mod', nargs='?', default=Path(__file__).resolve().parents[2], type=Path)
    ask.add_argument('--kiln', required=True, type=Path, help='the tools folder of a Kiln checkout')
    ask.add_argument('--exe', required=True, type=Path)
    share = os.environ.get('KILN_CHECK_JOBS', '')
    ask.add_argument('--parts', type=int, default=int(share) if share.isdigit() and int(share) else max(1, (os.cpu_count() or 2) - round(os.getloadavg()[0])))
    a = ask.parse_args(); began = time.time(); sys.path.insert(0, str(a.kiln.resolve() / 'animcook'))
    import animcook
    R, C = animcook.recipe, animcook.C
    path = a.mod.resolve() / 'assets' / 'cook.json'; run = R.Run(path, animcook.TypeDb.load(animcook.TYPES_FILE)); own, todo, docs = C.cook_clip, [], {}
    for step in run.doc['steps']:
        if R.tool_of(run.doc, step) != 'animcook':
            continue
        if step['op'] == 'skeleton':
            run.skeleton_step(step)
        elif step['op'] == 'clips' and step.get('gltf') and not step.get('retarget') and step['skeleton'] in run.skeletons:
            for name, c in step['clips'].items():
                if 'from' not in c:
                    todo.append((step['gltf'], c.get('animation', name), run.skeletons[step['skeleton']], dict(loop=c.get('loop'), tolerance=dict(step.get('tolerance') or {}, **(c.get('tolerance') or {})), root_motion={} if c.get('rootMotion') is True else c.get('rootMotion'))))
    for gltf in dict.fromkeys(t[0] for t in todo):
        docs[gltf] = R.Doc(path.parent / gltf)
    global one

    def one(i):                                                  # the parts have the files and skeletons already: fork
        gltf, anim, skel, how = todo[i]; return i, own(docs[gltf], anim, skel, **how)
    made = {}; parts = max(1, min(a.parts, len(todo))); print(len(todo), 'clips,', parts, 'side by side', flush=True)
    with multiprocessing.get_context('fork').Pool(parts) as pool:
        for i, clip in pool.imap_unordered(one, range(len(todo))):
            gltf, anim, skel, how = todo[i]; made[(path.parent / gltf).resolve(), words(anim, skel, **how)] = clip
    left = []

    def cook_clip(doc, anim, skel, loop=None, tolerance=None, root_motion=None):
        clip = made.get((doc.path.resolve(), words(anim, skel, loop, tolerance, root_motion)))
        if clip is None:
            left.append(anim); clip = own(doc, anim, skel, loop=loop, tolerance=tolerance, root_motion=root_motion)
        return clip
    C.cook_clip = cook_clip
    back = animcook.main(['--exe', str(a.exe), 'recipe', str(path), '--no-dispatch', '--update-manifest'])
    print(f'{len(made)} clips made side by side, {len(left)} by the cook itself{": " + ", ".join(left[:8]) if left else ""}; {time.time() - began:.0f} s'); return back


if __name__ == '__main__':
    sys.exit(main())
