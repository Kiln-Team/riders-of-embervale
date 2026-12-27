#!/bin/bash
# Every effect as a short film and a contact sheet, by day and night, near and at game distance: render_all.sh OUTDIR FILM_COMMAND...
# FILM_COMMAND is film.py with its paths. ONLY='idle|winded' takes just the films whose name fits. Two films at a time, at low priority: people play on this PC.
out=$1; shift; mkdir -p "$out"
near="walk:hoof trot:side canter:side gallop:side stop:side jump:side land:side land_run:side rear:front kick:back death:side winded:nose winded:nose_above idle:nose idle:nose_above rise:side
arrive:fire arrive_late:fire leave:fire downed:spot revive:fire trample:hit kickhit:hit steel:hit"
far="walk:far trot:far canter:far gallop:far30 stop:far jump:far land:far land_run:far rear:far kick:far death:far rise:far
arrive:fire15 arrive_late:far leave:fire15 downed:far revive:fire15 trample:far kickhit:far"
films=(); for f in $near $far; do [[ $f =~ ${ONLY:-.} ]] && films+=("$f" "$f:night"); done
half() { local i; for ((i = $1; i < ${#films[@]}; i += 2)); do echo "${films[i]}"; done; }
one() { mapfile -t mine < <(half "$1"); "${@:2}" "${mine[@]}" --sheet --video --size 768x432 2>&1 | grep -v "^device\|^no game"; }
one 0 "$@" & one 1 "$@" & wait
for f in "${films[@]}"; do n=${f/:/-}; n=${n/:/-}; for e in png mp4; do [ -s "$out/$n.$e" ] || echo "MISSING $n.$e"; done; done
