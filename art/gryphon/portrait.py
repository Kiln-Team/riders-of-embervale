# SPDX-License-Identifier: MIT
"""The head alone with nothing behind it, for the stable's window and the panel in the corner (art/kit/portrait.py makes both of it):

  python3 art/gryphon/portrait.py OUT.png [--materials gryphon.%s.gold] [--model models/mounts/gryphon/gryphon_bare.glb] [--samples 200]"""
import argparse
import os
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
VIEW = "icon:eye=3.35,2.52,3.75:to=.03,2.40,1.375:lens=99"


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("out", type=Path)
    ap.add_argument("--materials", default="gryphon.%s.gold")
    ap.add_argument("--model", type=Path, default=ROOT / "packs/heights" / "models/mounts/gryphon/gryphon_bare.glb")
    ap.add_argument("--samples", default="200")
    a = ap.parse_args()
    with tempfile.TemporaryDirectory(dir="/dev/shm") as at:
        f = Path(at) / "m.npz"
        subprocess.run([sys.executable, HERE / "show.py", f, a.model, "--materials", a.materials], check=True)
        z = dict(np.load(f, allow_pickle=True))
        for k in [k[:-2] for k in z if k.endswith(".P")]:
            z[k + ".F"] = z[k + ".F"][z[k + ".P"][z[k + ".F"]][..., 2].min(1) > (.42 if k != "feather" else 9)]      # head, neck and breast; no wings behind them
        np.savez(f, **{k: v for k, v in z.items() if not k.startswith(("leather.", "cloth.", "metal.", "feather."))})
        p = subprocess.run(["blender", "-b", "-t", "6", "--factory-startup", "--python-exit-code", "1", "--python", HERE / "look.py", "--", f, f"{at}/", VIEW], capture_output=True, text=True,
                           env=os.environ | dict(CLEAR="1", NOGROUND="1", PAINT="1", SIZE="1024x1024", SAMPLES=a.samples))
        if p.returncode:
            sys.exit(p.stdout[-2000:] + p.stderr[-2000:])
        a.out.parent.mkdir(parents=True, exist_ok=True)
        a.out.write_bytes((Path(at) / "icon.png").read_bytes())
    print(a.out)


if __name__ == "__main__":
    main()
