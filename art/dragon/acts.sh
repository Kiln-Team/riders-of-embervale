# acts.sh [new]: the second set as the game plays it: roar, hit, the stand in the air with and without fire, the death fall; then where it jerks. new: makes these clips again first
if [ "$1" = new ]; then W=work/clips; py src/clips.py $W 'fall*'; for n in roar_air hit_air fall_in; do py src/clips.py $W $n & done; wait; fi
(. src/play.sh acts glide:1 roar_air glide:1.5 hit_air glide:1.5 hover_in hover:3.9 hover_fire_in hover_fire:3.9 hover_fire_out hover:1.95 hover_out launch:1.95 > work/a.txt) &
(. src/play.sh death glide:1 fall_in fall:2.6 > work/b.txt) & (. src/play.sh pass glide:1 fire_in fire:2.6 fire_out glide:1 > work/c.txt) & wait; cat work/[abc].txt; rm -f work/[abc].txt
