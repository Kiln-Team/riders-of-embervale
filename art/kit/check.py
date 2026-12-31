# SPDX-License-Identifier: MIT
"""Is an animal ready for the mod? Names what is missing in its description and its clips, and what is wrong with its feet.

  python3 art/kit/check.py leopard [--out DIR] [--feet]

- The description: every section and every joint is there, nothing is null, every leg has a sole.
- The clips: for each one the horse has, this animal has its own, or "missing" says which of its clips stands in: {"canter_off": "canter"}. An entry counts for the name and for all that begin with
  it and "_"; the longest one wins. Of the clip that stands in the one with the same ending is taken, if there is one: trot_left becomes walk_left.
- made.json was made from the description as it is now.
- `--feet`: every gait, turn, slope and pace on the ground (ground.py): how far feet slide and sink, how much a leg is stretched, and whether legs go through each other. That takes a minute."""
import argparse
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import animal, glb  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
MODEL_OF_ALL = "horse"                                             # whose clips the mod asks for
SECTIONS = "names", "model", "skeleton", "seat", "room", "step", "gaits", "paces", "turns", "hills", "water", "stand", "stop", "mounting", "places"
SLIDES, SINKS, STRETCH, APART = .006, .004, 1.0005, 0.0            # metres, metres, of its length, metres between the flesh of two legs


def nulls(x, path=""):
    if x is None:
        return [path]
    return [p for k, v in (x.items() if isinstance(x, dict) else enumerate(x) if isinstance(x, list) else ()) for p in nulls(v, f"{path}/{k}")]


def joints(s):
    """Every joint a skeleton speaks of."""
    out = [s["root"], *s.get("still", [])]
    for c in s["chains"].values():
        for b in c["bends"]:
            out += [b["at"], *b.get("moves", [])]
    for leg in s["legs"]:
        out += [j for part in leg["joints"] for j in part] + [leg[k] for k in ("shoulder", "sole") if leg.get(k)]
    return out


def stand_in(missing, name, has):
    """What stands in for a clip, or None: of the clip that stands in the one with the same ending, if there is one (trot_left: walk_left)."""
    fits = [k for k in missing if name == k or name.startswith(k + "_")]
    if not fits:
        return None
    k = max(fits, key=len)
    return next((n for n in (missing[k] + name[len(k):], missing[k] + "_" + name.rsplit("_", 1)[-1]) if n in has), missing[k])


def description(a):
    """What is wrong with it, line by line."""
    out = [f'no "{k}"' for k in SECTIONS if k not in a]
    out += [f"null: {p[1:]}" for p in nulls(a)]
    model = animal.root(a["key"]) / a["model"]["file"]
    there = {n.get("name") for n in glb.read(model)[0]["nodes"]}
    out += [f"no joint {j} in {a['model']['file']}" for j in dict.fromkeys(joints(a["skeleton"])) if j not in there]
    out += [f"leg {leg['key']} has no sole" for leg in a["skeleton"]["legs"] if not leg.get("sole")]
    return out


def clips_of(a, has):
    """(names nobody made and nothing stands in for, {name: what stands in}, stand-ins that aren't there themselves)"""
    asked = json.loads((ROOT / animal.load(MODEL_OF_ALL)["model"]["footfalls"]).read_text(encoding="utf-8"))["clips"]
    gone, instead = [], {}
    for n in asked:
        if n not in has:
            s = stand_in(a.get("missing", {}), n, has)
            if s is None:
                gone.append(n)
            else:
                instead[n] = s
    return gone, instead, sorted({s for s in a.get("missing", {}).values() if s not in has})


def feet(rig):
    from kit import ground
    bad, worst = [], {}
    for name in [*rig.animal["gaits"], *rig.animal.get("paces", {})]:
        for clip, g in ground.ways(rig, name).items():
            X, stretch, _ = ground.feet(g, 1)
            r = [ground.slide(x, 1 / ground.FPS / 2, g.v, g.vx, g.turn) for x in X.values()]
            near, who, when = ground.crossing(g)
            got = dict(slides=max(q[0] for q in r), sinks=-min(q[1] for q in r), stretch=stretch, apart=near)
            for k, x in got.items():
                w = worst.get(k)
                if w is None or (x < w[0] if k == "apart" else x > w[0]):
                    worst[k] = x, clip
            if got["slides"] > SLIDES or got["sinks"] > SINKS or stretch > STRETCH or near < APART:
                bad.append(f"{clip}: slides {got['slides'] * 1000:.1f} mm, sinks {max(got['sinks'], 0) * 1000:.1f} mm, stretch {stretch:.3f}, legs {near * 100:.0f} cm apart ({who} at {when:.2f})")
    return bad, worst


def report(rig, files, with_feet=False):
    """Prints it; True if the animal is ready."""
    a = rig.animal
    wrong = description(a)
    made = json.loads(files["made"].read_text(encoding="utf-8")) if files["made"].exists() else None
    if made is None:
        wrong.append(f"no {files['made'].name}: run make.py")
        has = {}
    else:
        has = made["seconds"]
        if made["of"] != animal.fingerprint(a["key"]):
            wrong.append(f"{files['made'].name} was made from another description: run make.py")
    gone, instead, nowhere = clips_of(a, has)
    if gone:
        wrong.append(f"{len(gone)} clips nobody made and nothing stands in for: {' '.join(gone)}")
    wrong += [f'"missing" names {n}, which isn\'t there either' for n in nowhere]
    print(f"{a['key']}: {len(has)} clips of its own, {len(instead)} names with a stand-in")
    if with_feet:
        bad, worst = feet(rig)
        wrong += bad
        print("  on the ground, at worst: " + ", ".join(f"{k} {x * (1 if k == 'stretch' else 1000):.{3 if k == 'stretch' else 1}f}{'' if k == 'stretch' else ' mm'} ({n})" for k, (x, n) in worst.items()))
    for w in wrong:
        print("  - " + w)
    print("  ready" if not wrong else f"  not ready: {len(wrong)} things")
    return not wrong


def main():
    from kit import make
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("animals", nargs="+")
    ap.add_argument("--out", type=Path)
    ap.add_argument("--feet", action="store_true")
    ap.add_argument("--pack", type=Path)
    o = ap.parse_args()
    animal.use(o.pack)
    good = True
    for k in o.animals:
        rig = make.rig_of(k)
        good &= report(rig, make.paths(rig.animal, o.out), o.feet)
    sys.exit(0 if good else 1)


if __name__ == "__main__":
    main()
