#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# One armor into the mod's files: bash art/gryphon/armour/ship.sh KEY PYTHON [paint|models]   (PYTHON: one with numpy, scipy and Pillow). The models of all four levels, the pictures at their final size.
set -e; cd "$(dirname "$0")/../.."; key=$1 py=$2
if [ "$3" != models ]; then
  t=$(mktemp -d); FINAL=1 nice -n 19 "$py" -B -m gryphon.armour.${key}_paint "$t"
  for f in "$t"/armour_${key}_*.png; do cmp -s "$f" ../packs/heights/models/textures/gryphon/$(basename "$f") || cp "$f" ../packs/heights/models/textures/gryphon/; done; rm -rf "$t"
fi
[ "$3" = paint ] || nice -n 19 "$py" -B -m gryphon.armour.write "$key" ../packs/heights
du -cb ../packs/heights/models/textures/gryphon/armour_${key}_* ../packs/heights/models/mounts/gryphon/armour/${key}* | tail -1
