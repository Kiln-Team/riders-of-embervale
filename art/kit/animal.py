# SPDX-License-Identifier: MIT
"""Reads what an animal is: mounts/<key>.json. Nothing else in the kit knows a joint, a speed or a measure by itself.

    horse = animal.load("horse");  horse["gaits"]["walk"]["speed"]

Two things save writing, both spelled "like":
  a leg   {"key": "rf", "like": "lf"}: the leg of the other side. Every joint's _L becomes _R; what stands beside it counts for this leg alone.
  a file  {"key": "pegasus", "like": "horse", ...}: everything of that animal, with what stands here laid over it. Tables join, anything else is replaced.
What stands in "between" and "breath" for a joint of the left side counts for the right one too, unless that one is written as well.

An animal made with this kit is written in mounts/drafts/<key>.json: the kit reads that one, the mod doesn't see it. art/kit/game.py makes mounts/<key>.json for the mod out of it.

Lengths in metres, angles in degrees, times in seconds or in shares of a stride. Places are in the game's axes: x to the animal's right, y up, z ahead."""
import copy
import functools
import hashlib
import json
from pathlib import Path

MOUNTS = Path(__file__).resolve().parents[2] / "mounts"


def needs_flight(parts):
    """Kiln steers the body in three dimensions on walls and under water too."""
    return any(value not in (None, False) for value in (
        parts.get("flies"), parts.get("clings"), (parts.get("swims") or {}).get("dive")))


def over(base, more):
    """`more` laid over `base`."""
    if not (isinstance(base, dict) and isinstance(more, dict)):
        return copy.deepcopy(more)
    out = copy.deepcopy(base)
    for k, v in more.items():
        out[k] = over(out[k], v) if k in out else copy.deepcopy(v)
    return out


def right(x):
    """The names of the left side as the right side has them."""
    if isinstance(x, str):
        return x[:-2] + "_R" if x.endswith("_L") else x.replace("_L_", "_R_")
    return [right(v) for v in x] if isinstance(x, list) else {right(k): right(v) for k, v in x.items()} if isinstance(x, dict) else x


def legs(rows):
    """The legs of a skeleton, each with all it needs."""
    done = {}
    for leg in rows:
        if "like" in leg:
            leg = {**right(done[leg["like"]]), **leg}
            del leg["like"]
        done[leg["key"]] = leg
    return list(done.values())


def both(table):
    """Entries for the left side stand for the right one too. A place's x changes its side with it."""
    out = {}
    for k, v in table.items():
        out[k] = v
        r = right(k)
        if r != k and r not in table:
            out[r] = [-v[0], *v[1:]] if isinstance(v, list) and isinstance(v[0], (int, float)) else right(v)
    return out


@functools.cache
def load(key):
    d = json.loads(where(key).read_text(encoding="utf-8"))
    assert d["key"] == key, f"mounts/{key}.json calls itself {d['key']}"
    if "like" in d:
        return over(load(d["like"]), {k: v for k, v in d.items() if k != "like"})
    s = d["skeleton"]
    s["legs"] = legs(s["legs"])
    for k in ("between", "breath"):
        s[k] = both(s.get(k, {}))
    return d


# the sections the tools of art/ read: when one of them changes, the clips have to be made anew
BOUND = "model", "skeleton", "seat", "room", "step", "gaits", "paces", "turns", "hills", "water", "stand", "poses", "stop", "leap", "mounting", "clips", "missing", "places", "loose", "moments", "wanders"


def use(pack):
    """Select the working mod for a tool invocation, keeping the built-ins available for 'like'."""
    global MOUNTS
    MOUNTS = (pack.resolve() if pack else Path(__file__).resolve().parents[2]) / "mounts"
    load.cache_clear()


def root(key):
    path = where(key).parent
    return (path.parent if path.name == "drafts" else path).parent


def where(key):
    """The description somebody writes: the draft where there is one. mounts/<key>.json beside it is then made out of it for the mod (game.py), and the kit can't read that one."""
    for folder in (MOUNTS, Path(__file__).resolve().parents[2] / "mounts"):
        for path in (folder / "drafts" / f"{key}.json", folder / f"{key}.json"):
            if path.exists():
                return path
    raise FileNotFoundError(f"{MOUNTS}: no description for {key}")


def fingerprint(key):
    """Of what the clips are made from. One line for every value of these sections, in the order of the file: its path, "=", and what stands there: a number as it is written, a string without its
    quotes, true, false, null, [] and {} when empty. The lines are joined by a line feed; SHA-256 of that in UTF-8, the first 16 hex digits. An animal that is `like` another begins with like=<its fingerprint>."""
    d = json.loads(where(key).read_text(encoding="utf-8"), parse_float=str, parse_int=str)
    lines = [f"like={fingerprint(d['like'])}"] if "like" in d else []

    def walk(x, path):
        if isinstance(x, (dict, list)) and x:
            for k, v in (x.items() if isinstance(x, dict) else enumerate(x)):
                walk(v, f"{path}/{k}")
        else:
            lines.append(f"{path}=" + ({True: "true", False: "false", None: "null"}[x] if x is None or isinstance(x, bool) else x if isinstance(x, str) else "{}" if isinstance(x, dict) else "[]"))
    for k in d:
        if k in BOUND:
            walk(d[k], k)
    return hashlib.sha256("\n".join(lines).encode()).hexdigest()[:16]
