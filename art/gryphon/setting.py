# SPDX-License-Identifier: MIT
"""Changes numbers in the gryphon's description, as art/leopard/setting.py does in the leopard's:

  python3 art/gryphon/setting.py gaits.walk.drop=.05 'gaits.walk.body.loin=[9,[1.2,.05,2]]' ...      (~ as value takes it out)"""
import importlib.util
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FILE = ROOT / "packs/heights" / "mounts/drafts/gryphon.json"
spec = importlib.util.spec_from_file_location("leopard_setting", ROOT / "art/leopard/setting.py")
of = importlib.util.module_from_spec(spec)
spec.loader.exec_module(of)


def change(changes):
    """{"gaits.walk.drop": value, ...}"""
    d = json.loads(FILE.read_text())
    for way, v in changes.items():
        of.put(d, way, v)
    of.write(FILE, of.text(d) + "\n")


if __name__ == "__main__":
    change({w: of.value(v) for w, v in (a.split("=", 1) for a in sys.argv[1:])})
