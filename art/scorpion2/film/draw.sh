#!/usr/bin/env bash
# draw.sh SCENE TO FRAMES [draw.py's words...]: through the film's line
cd art/promo; s=$1 to=$2 f=$3; shift 3
timeout 1700 python3 draw.py $s --film out/mounts/scorpion2/state --to $to --frames $f --on ${ON:-try} "$@" 2>&1 | tail -14 | cut -c1-260; rc=${PIPESTATUS[0]}; date '+%-I:%M %p'; exit $rc
