#!/usr/bin/env bash
# close.sh NAME: the film's view and the parts the camera is near to, each at full size, in grey -> scorpion2/NAME-*.jpg
cd "$(dirname "$0")"; O=out/mounts/scorpion2; n=$1; shift
d() { python3 look.py $O/work/a.npz $O/$n-$1.jpg "$2" --size 1920 1080 --rays 2 --cols 1 "${@:3}"; }
for v in ${@:-film leg arm hand-far hand-near}; do case $v in
 film) d film film;;
 leg) d leg leg1_2_L@.30:.75,.10,3.1,34;;
 arm) d arm claw_1_L@.75:1.5,-.45,2.7,40 --sun .1 .35 .95;;
 hand-far) d hand-far claw_3_R@.42:1.7,.05,2.9,30;;
 hand-near) d hand-near claw_3_L@.42:.75,-.30,3.1,32;;
esac; done
