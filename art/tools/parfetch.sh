#!/usr/bin/env bash
# parfetch.sh URL OUTFILE TOTAL_BYTES [N] : resume OUTFILE with N parallel range requests, then append in order.
set -euo pipefail
U="$1"; OUT="$2"; T="$3"; N="${4:-20}"
S=$(stat -c %s "$OUT" 2>/dev/null || echo 0)
P="$(dirname "$OUT")/parts"; mkdir -p "$P"; rm -f "$P"/p*
R=$((T-S)); C=$(( (R+N-1)/N ))
echo "have $S of $T, fetching $R in $N parts"
pids=()
for i in $(seq 0 $((N-1))); do
  a=$((S+i*C)); [ $a -ge $T ] && break
  b=$((a+C-1)); [ $b -ge $T ] && b=$((T-1))
  curl -s --fail --retry 8 --retry-all-errors -r $a-$b -o "$P/p$(printf %02d $i)" "$U" & pids+=($!)
done
for p in "${pids[@]}"; do wait $p; done
for f in $(ls "$P"/p* | sort); do cat "$f" >> "$OUT"; done
rm -rf "$P"
echo "final $(stat -c %s "$OUT") of $T"
