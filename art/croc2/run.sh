#!/bin/sh
# run.sh NAME VIEWS... : builds and shows. Env: START, SIZE, COLS, MORE
W=out/mounts/croc2/work; n=$1; shift
nice -n 19 taskset -c 5 python3 grow.py $W/$n.npz ${START:+--start $START} || exit 1
i=0; for v in "$@"; do i=$((i+1)); CORE=$((3+i)) python3 look.py $W/$n.npz $W/$n-$i.jpg "$v" --size ${SIZE:-1200 640} --rays 1 --cols 1 $MORE & done; wait; date '+%I:%M:%S %p'
