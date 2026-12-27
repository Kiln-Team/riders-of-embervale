# SPDX-License-Identifier: MIT
"""Clips written as keys (art/kit/act.py), with the horse's legs."""
from kit.act import Act, Curve  # noqa: F401
from rig import HORSE

KEYS = tuple(leg["key"] for leg in HORSE["skeleton"]["legs"])
