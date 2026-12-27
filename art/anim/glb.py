# SPDX-License-Identifier: MIT
"""The kit reads and writes the files (art/kit/glb.py). This name stays for the scripts that ask for it here."""
import sys
from pathlib import Path

if str(Path(__file__).resolve().parents[1]) not in sys.path:
    sys.path.append(str(Path(__file__).resolve().parents[1]))
from kit.glb import *  # noqa: E402,F401,F403
