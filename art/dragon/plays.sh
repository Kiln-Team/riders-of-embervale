# plays.sh: the first set in the orders the game can ask for: every link once, straight and in both circles, both dives; then where they jerk. film.sh and join.sh draw one of them
(. src/play.sh straight glide:1.2 beat_in beat:2.6 harder launch:1.95 easier beat:2.6 beat_out glide+look:8 > work/a.txt) &
(. src/play.sh right glide_right:1.2 beat_in_right beat_right:2.6 harder_right launch_right:1.95 easier_right beat_right:2.6 beat_out_right glide_right+look:8 dive_in_right dive:.5 dive_fire_in dive_fire:.7 dive_fire_out dive:.5 pull_out launch:1.95 > work/b.txt) &
(. src/play.sh left glide_left:1.2 beat_in_left beat_left:2.6 harder_left launch_left:1.95 easier_left beat_left:2.6 beat_out_left glide_left+look:8 > work/c.txt) &
(. src/play.sh fire glide_right:1.2 dive_in_right dive:.5 dive_fire_in dive_fire:.7 pull_out_fire launch:1.95 easier beat:2.6 > work/d.txt) &
wait; cat work/[abcd].txt; rm -f work/[abcd].txt
