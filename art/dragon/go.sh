#!/usr/bin/env bash
# go.sh <name> <script and its words>: a sheet on the Mac; first a look whether every script can be read at all
cd "$(dirname "$0")"; n=$1; shift; exec ./run.sh "$n" mac "bash -c '. src/env.sh; for f in src/*.py; do py -c \"import ast,sys; ast.parse(open(sys.argv[1]).read(), sys.argv[1])\" \$f || exit 9; done; . src/$*'"
