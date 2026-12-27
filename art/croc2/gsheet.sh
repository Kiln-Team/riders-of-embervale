#!/bin/zsh
# gsheet.sh NAME OUT : builds NAME and joins the grey sheet
W=out/mounts/croc2/work
[ -n "$ONLY" ] || nice -n 19 taskset -c 5 python3 grow.py $W/$1.npz || exit 1
for g in "3 film near" "4 side quarter front" "5 eye mouth nape" "6 whole"; do ( set -- $1 ${=g}; CORE=$2 python3 sheet.py draw $W/$1.npz ${@:3} >/dev/null ) & done; wait
python3 sheet.py join $2; date '+%I:%M:%S %p'
