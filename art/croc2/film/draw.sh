#!/usr/bin/env bash
# draw.sh TO FRAMES [draw.py's words...]: my trial scene through the film's line
cd art/promo; to=$1 f=$2; shift 2
timeout 1700 python3 draw.py l2_croc --film out/mounts/croc2/state --to $to --frames $f --on ${ON:-try} --fps 60 --size ${SIZE:-1920x1080} --samples ${SAMPLES:-28} --mem 11 --vram 7 --wait 1800 "$@" 2>&1 | tail -14 | cut -c1-260; rc=${PIPESTATUS[0]}; date '+%-I:%M %p'; exit $rc
