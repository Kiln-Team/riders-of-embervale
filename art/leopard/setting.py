# SPDX-License-Identifier: MIT
"""Changes numbers in the description: python3 art/leopard/setting.py gaits.walk.drop=.05 'gaits.walk.body.loin=[9,[1.2,.05,2]]' ...   (a leg by its key: skeleton.legs.lh.toe; ~ as value takes it out)
The file is written whole and then put in place, so a power cut leaves the old one."""
import json
import os
import re
import sys
from pathlib import Path

FILE = Path(__file__).resolve().parents[2] / "mounts/drafts/leopard.json"


def text(x, pad=0, wide=190):
    one = json.dumps(x, ensure_ascii=False)
    if len(one) + pad <= wide or not isinstance(x, (dict, list)) or not x:
        return one
    ends, rows = ("{}" if isinstance(x, dict) else "[]"), []
    for part in ((json.dumps(k, ensure_ascii=False) + ": ", v) for k, v in x.items()) if isinstance(x, dict) else (("", v) for v in x):
        s = part[0] + text(part[1], pad + 2, wide)
        if rows and "\n" not in s and "\n" not in rows[-1] and pad and len(rows[-1]) + len(s) + pad + 6 <= wide:
            rows[-1] += ", " + s
        else:
            rows.append(s)
    inner = " " * (pad + 2)
    return ends[0] + "\n" + ",\n".join(inner + r for r in rows) + "\n" + " " * pad + ends[1]


def write(path, words):
    new = Path(str(path) + ".new")
    with open(new, "w") as f:
        f.write(words)
        f.flush()
        os.fsync(f.fileno())
    os.replace(new, path)


def put(d, way, value):
    *way, last = way.split(".")
    for k in way:
        d = next(q for q in d if q["key"] == k) if isinstance(d, list) else d.setdefault(k, {})
    if value is None:
        d.pop(last, None)
    else:
        d[last] = value


def value(word):
    """JSON where a number may begin with its point; ~ is nothing."""
    return None if word == "~" else json.loads(re.sub(r"(?<![0-9])\.(?=[0-9])", "0.", word))


def main():
    d = json.loads(FILE.read_text())
    for a in sys.argv[1:]:
        way, word = a.split("=", 1)
        put(d, way, value(word))
    write(FILE, text(d) + "\n")


if __name__ == "__main__":
    main()
