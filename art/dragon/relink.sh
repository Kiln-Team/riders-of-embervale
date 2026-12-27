# relink.sh <link ...>: only these links again (every loop is there), then the file and its table
W=work/clips; for n in "$@"; do py src/clips.py $W $n & done; wait; mkdir -p $OUT; py src/clips.py $W write $OUT/dragon- ${SETS:-first}
