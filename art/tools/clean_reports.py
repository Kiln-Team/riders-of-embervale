#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Run after every cook: the cook writes the full paths of this computer into assets/cooked/cook-report*.json, and those files ship.

  python3 art/tools/clean_reports.py

Only the names stay. Kiln compares the checksums in a report, never these paths."""
import json
from pathlib import Path

COOKED = Path(__file__).resolve().parents[2] / "assets" / "cooked"
PATHS = (("recipe",), ("game", "kfc"), ("native", "path"))

for report in sorted(COOKED.glob("cook-report*.json")):
    text = report.read_text(encoding="utf-8")
    doc = json.loads(text)
    for *outer, last in PATHS:
        at = doc
        for key in outer:
            at = at.get(key) or {}
        full = at.get(last)
        if full and full != Path(full).name:
            text = text.replace(json.dumps(full), json.dumps(Path(full).name))
    report.write_text(text, encoding="utf-8")
    print(report.name)
