#!/usr/bin/env python3
"""The sounds of the content pack Heights, the Fire Salamander's and the Gryphon's: a table each (salamander.py, gryphon.py), the game's recordings they name (heights.json), their own in packs/heights/audio/mounts/KEY/.

    python3 -I art/sound/heights.py          writes packs/heights/mounts/drafts/KEY.audio.json (the cues, as steps for a cook.json), KEY.sounds.json (what their descriptions say of them) and docs/SOUNDS-HEIGHTS.md
    python3 -I art/sound/test_heights.py     checks the tables, and every clip of footfalls' files that are here

Nothing of it is in cues.py or in the mod's own assets/cook.json: the sounds of the other animals stay as they are. A cue's id comes from the pack's own namespace, so the steps belong into the pack's cook.json,
with `steps(where)` for the way from there to audio/. animals.py asks `events` here for the clips of these two, so art/kit/game.py writes them into their clips step like anybody's.
"""
import functools
import json
import math
import re
import sys
import uuid
import wave
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import animals  # noqa: E402
import events as pegasus  # noqa: E402
import gryphon  # noqa: E402
import salamander  # noqa: E402

ROOT = HERE.parent.parent
PACK = ROOT / "packs/heights"
NAMESPACE = uuid.UUID("29f27f96-2232-5f9a-99bf-db56aad135ef")      # packs/heights/assets/cook.json, guidNamespace; never change it
GAME = json.loads((HERE / "heights.json").read_text(encoding="utf-8"))
TABLES = {"salamander": salamander, "gryphon": gryphon}
SAME = {"canter": "gallop"}
SLOT = animals.SLOT | {"slap": "FootL", "scrape": animals.MIDDLE, "whoosh": animals.MIDDLE, "open": animals.MIDDLE, "close": animals.MIDDLE, "click": animals.VOICE}


def takes(key, cue):
    """The names of a cue's takes: the game's own, or files of ours (KEY.NAME)."""
    row = TABLES[key].ROWS[cue]
    return [n for n in (GAME if row.kind == animals.GAME else own(key)) if re.match(row.takes, n)]


def own(key):
    return {f"{key}.{f.stem}": f for f in sorted((PACK / "audio" / "mounts" / key).glob("*.wav"))}


def steps(key, where="../audio"):
    """Its sounds and cues as cook.json has them; `where` is the way from that file to audio/."""
    out = [{"tool": "soundcook", "op": "sound", "name": name, "src": f"{where}/mounts/{key}/{f.name}", "channels": "mono"} for name, f in own(key).items()]
    for name, row in TABLES[key].ROWS.items():
        which = takes(key, name)
        step = {"tool": "soundcook", "op": "cue", "name": name}
        if row.kind == animals.GAME:
            step["comment"] = "the game's own: " + ", ".join(which)
        step |= {"sounds": [GAME[t] if row.kind == animals.GAME else t for t in which], "scene": "Sfx"}
        step |= {"positional": {"min": row.near, "max": row.far}} if row.far else {"playScene": "Ambience", "loop": True}
        step |= {"volume": row.volume, "volumeRandomness": round(row.volume * .1, 3) if row.far else 0.0, "pitch": row.pitch, "pitchRandomness": row.vary, "maxCount": row.at_once, "stealingMode": "Furthest"}
        if len(which) >= 3:
            step["avoidRepeatingLastX"] = 3 if len(which) >= 6 else 2 if len(which) >= 5 else 1
        out.append(step)
    return out


def kin(key, clip):
    """What this clip sounds like: the longest name of the table that it is, or begins with. None: nobody hears it."""
    table, clip = TABLES[key], animals.plain(clip)
    known = {**{n: n for n in table.HEARD}, **{n: None for n in table.STILL}, **{a: b for a, b in SAME.items() if b in table.HEARD}}
    if key == "gryphon":
        known |= {n: None for n in (*pegasus.WINGS, *pegasus.STILL, "glide") if n not in known}                 # those have their wings, below
    of = max((n for n in known if clip == n or clip.startswith(n + "_")), key=len, default="")
    if not of:
        raise SystemExit(f"{key}, {clip}: nobody has said how it sounds (HEARD or STILL in art/sound/{key}.py)")
    return known[of]


def cue(key, name, at, slot):
    row = TABLES[key].ROWS[name]
    return {"at": at - row.lead, "sound": str(uuid.uuid5(NAMESPACE, f"cue:{name}")), "slot": TABLES[key].AT.get(name, slot), "volumeHint": "Pet", "comment": name}


def lifts(c, leg, stands):
    """When a foot leaves the ground again: `stands` of a stride after it came down."""
    return [(s["at"] + stands * c["stride"]) % c["seconds"] for s in c.get(leg, [])]


@functools.cache
def flights():
    return pegasus.flights()


def wings(key, clip):
    """Two layers for each beat, and the air along still wings: just what the pegasus has there (events.py), whose clips and beats these are, with this one's own sounds."""
    pre, c = TABLES[key].BEATS, flights().get(clip)
    return [cue(key, pre + e["comment"], e["at"] + pegasus.LEAD.get(e["comment"], 0), animals.MIDDLE) for e in (pegasus.wings(clip, c) if c else [])]


def events(key, clip, c):
    """The sounds of one clip; `c` is what its footfalls' file says of it."""
    table, legs = TABLES[key], animals.FOUR
    name, out = kin(key, clip), []
    some = {"feet": legs, "fore": legs[:2], "hind": legs[2:]}
    slot = dict(zip(legs, animals.FEET))
    for moment, names in (table.HEARD[name] if name else {}).items():
        kind, _, which = moment.partition(":")
        if kind.startswith("@"):
            when = [(float(kind[1:]), animals.MIDDLE if "breath" not in names[0] and "click" not in names[0] and "chirp" not in names[0] else animals.VOICE)]
        elif kind == "lifts":
            when = [(t, slot[leg]) for leg in legs for t in lifts(c, leg, table.STANDS[name])]
        elif kind in some:
            when = [(s["at"], slot[leg]) for leg in some[kind] for s in c.get(leg, [])]
        elif kind == "stroke":
            when = [(i * c["stride"] + .02, SLOT[kind]) for i in range(round(c["seconds"] / c["stride"]))]
        else:
            when = [(m["at"], SLOT[kind]) for m in c.get("moments", []) if m["kind"] == kind]
        if which:
            n = int(which.rstrip("-"))
            when = sorted(when)[n:] if which.endswith("-") else sorted(when)[n:n + 1]
        out += [cue(key, name, t, at) for t, at in when for name in names]
    if key == "gryphon":
        out += wings(key, clip)
    return animals.within(out, c["seconds"], c["loop"])


def lasts(key, name):
    """Seconds of a cue's longest take at its pitch, a little up."""
    row, long = TABLES[key].ROWS[name], 0
    for t in takes(key, name):
        if row.kind == animals.OWN:
            with wave.open(str(own(key)[t])) as w:
                long = max(long, w.getnframes() / w.getframerate())
        else:
            long = max(long, table_seconds(t))
    return math.ceil(long / row.pitch * 20) / 20


def table_seconds(take):
    return {"enemy_vukamama_breath": 1.0}[re.sub(r"_\d+$", "", take)]          # the only voice of theirs that is the game's


def says(key):
    """What its description says of its sounds: `sounds`, and the names other parts ask for."""
    voice = ("answers", "greets", "trusts", "flees", "warns", "blows")
    return {"sounds": {k: {"cue": v, "seconds": lasts(key, v)} if k in voice else v for k, v in TABLES[key].SOUNDS.items()}, "parts": TABLES[key].PARTS}


def write_list():
    lines = ["# The sounds of the Fire Salamander and the Gryphon", "", "Written by `art/sound/heights.py`; change the tables `art/sound/salamander.py` and `art/sound/gryphon.py`, not this. How to read it, and the levels: [SOUNDS.md](SOUNDS.md).", "",
             "Their voices were made for this mod with ElevenLabs' model for sound effects and are in `packs/heights/audio/mounts/salamander/` and `packs/heights/audio/mounts/gryphon/`, each file one stretch of one take. Everything else is",
             "Enshrouded's own, played from the player's game: no file of the game is in this repository or the package.", ""]
    for key, title in (("salamander", "The Fire Salamander"), ("gryphon", "The Gryphon")):
        lines += [f"## {title}", "", "| Cue | When | From | Takes | Volume | Pitch | Far (m) | At once | Played by |", "|---|---|---|---|---|---|---|---|---|"]
        for name, r in TABLES[key].ROWS.items():
            t = takes(key, name)
            what = ", ".join(f"`{f}`" for f in dict.fromkeys(re.sub(r"[_-]?\d+$", "", n) for n in t))
            who = f"{r.who} (`{TABLES[key].NAMED[name]}`)" if name in TABLES[key].NAMED else r.who
            lines.append(f"| `{name}` | {r.when} | {r.where} | {len(t)} × {what} | {r.volume:g} | {r.pitch:g} ± {r.vary:g} | {f'{r.near:g}-{r.far:g}' if r.far else 'everywhere'} | {r.at_once} | {who} |")
        lines.append("")
    (ROOT / "docs").mkdir(exist_ok=True)
    (ROOT / "docs" / "SOUNDS-HEIGHTS.md").write_text("\n".join(lines), encoding="utf-8")


def main():
    out = PACK / "mounts" / "drafts"
    for key in TABLES:
        audio = {"comment": f"The cues of the {key}: steps for the pack's cook.json. Written by art/sound/heights.py; `src` is as seen from assets/.", "guidNamespace": str(NAMESPACE), "steps": steps(key)}
        for what, doc in (("audio", audio), ("sounds", says(key))):
            (out / f"{key}.{what}.json").write_text(json.dumps(doc, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        print(f"{key}: {len(TABLES[key].ROWS)} cues, {len(own(key))} files of its own")
    write_list()


if __name__ == "__main__":
    main()
