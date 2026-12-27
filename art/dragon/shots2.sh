# shots2.sh <a|b|c|d|e|f>: the finished pictures for sheet2.jpg, a few in every job
export SIZE="${SIZE:-1200 800}" SAMPLES=${SAMPLES:-44}; W=(); case $1 in
  a) W=(stand:quarter,side,front,behind,face,profile);; c) W=(stand:eye,chest roar:maw glide:rider);; e) W=(spread:light,foot,quarter);;
  b) W=(stand:quarter,side,front,behind,face,crown); export TONE=2;; d) W=(stand:eye,wrist kindle:maw); export TONE=2;; f) W=(spread:light,quarter); export TONE=2;; esac
. src/s2.sh s2$1 3 "${W[@]}"
