# clips.sh: every clip, five at a time: first the loops, then what lies between them, then one file
W=work/clips; mkdir -p $W; [ -n "$KEEP" ] || rm -f $W/*.npz; run(){ printf '%s\n' "$@" | nice -n 10 xargs -P 5 -I{} sh -c '"$0" src/clips.py "$1" $2' "$BPY" $W {}; }
run glide_sink glide_sink_left glide_sink_right glide glide_left glide_right glide_rise glide_rise_left glide_rise_right beat_sink beat_sink_left beat_sink_right beat beat_left beat_right beat_rise beat_rise_left beat_rise_right 'launch*' 'dive*' 'dive_fire*' 'fire*' 'look_down*' 'hover*' 'hover_fire*' fall
run beat_in beat_out harder easier dive_fire_in dive_fire_out fire_in fire_out dive_in_left dive_in_right pull_out pull_out_fire roar_air hit_air hover_in hover_out hover_fire_in hover_fire_out fall_in
mkdir -p $OUT; py src/clips.py $W write $OUT/dragon- ${SETS:-first}; ls -la $OUT
