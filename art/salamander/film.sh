#!/usr/bin/env bash
# film.sh <clay.npz> <folder> [every]: every shot of film.py drawn (each `every`th picture), a sheet of all of them, and with every=1 the film. Up to eight cores.
set -e
clay=$1 out=$2 every=${3:-1} size=${SIZE:-1280 720}; cd "$(dirname "$0")/../.."
shots=${SHOTS:-walk gallop above wall bite tail shield vent cool}
export OMP_NUM_THREADS=1; mkdir -p "$out"
printf '%s\n' $shots | nice -n 19 taskset -c 0-7 xargs -P 4 -I{} bash -c "mkdir -p '$out/{}' && python3 art/salamander/film.py {} '$clay' '$out/{}.npz'"
for s in $shots; do nice -n 19 taskset -c 0-7 python3 art/kit/film/cpu.py "$out/$s.npz" "$out/$s" --view side --size $size --every $every | tail -1; done
[ "$every" = 1 ] || exit 0
list=$out/list.txt; : > "$list"; font=$(fc-match -f '%{file}' sans:bold)
for s in $shots; do
  case $s in walk) t="walk 1.8 m/s, the horse 2.4";; gallop) t="fastest 9.6 m/s, the horse 12";; above) t="fastest, from above";; wall) t="climb_in, climb, climb_fast, climb_over";; shield) t="shield_in, shield, shield_out";; vent) t="updraft_in, updraft, updraft_out";; cool) t="cool_in, cool_rest, cool_watch, cool_low";; *) t=$s;; esac
  printf '%s' "$t" > "$out/$s.txt"
  nice -n 19 ffmpeg -v error -y -framerate 60 -i "$out/$s/side-%05d.jpg" -vf "drawtext=fontfile=$font:textfile=$out/$s.txt:x=24:y=20:fontsize=22:fontcolor=white:borderw=2:bordercolor=black@0.6" -c:v libx264 -threads 8 -crf 17 -pix_fmt yuv420p "$out/$s.mp4"
  echo "file '$out/$s.mp4'" >> "$list"
done
ffmpeg -v error -y -f concat -safe 0 -i "$list" -c copy -movflags +faststart "$out/film.mp4"
