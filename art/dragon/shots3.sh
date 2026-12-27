# shots3.sh <a|b|c|d|e>: the finished pictures for sheet3.jpg, a few in every job (standing, sitting up and roaring come from shots2.sh and part a)
export SIZE="${SIZE:-1200 800}" SAMPLES=${SAMPLES:-36}; W=(); case $1 in
  a) W=(walk:quarter crouch:quarter lookback:quarter roar:quarter glide:below);; b) W=(dive:side sleep:quarter top:front bottom:front trapped:quarter beaten:climb);;
  c) W=(kindle:side fire_l:quarter beaten:quarter); export TONE=2;; d) W=(beat_00:side beat_14:side beat_29:side beat_44:side);; e) W=(beat_58:side beat_70:side beat_81:side beat_91:side);; esac
. src/s2.sh s3$1 3 "${W[@]}"
