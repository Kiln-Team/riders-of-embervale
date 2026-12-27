#!/usr/bin/env bash
# gpu.sh <name> <script and its words>: as go.sh, on the graphics chip (one job at a time for everybody: keep it under three minutes)
cd "$(dirname "$0")"; n=$1; shift; exec ./run.sh "$n" gpu "bash -c '. src/env.sh; for f in src/*.py; do py -c \"import ast,sys; ast.parse(open(sys.argv[1]).read(), sys.argv[1])\" \$f || exit 9; done; . src/$*'"
