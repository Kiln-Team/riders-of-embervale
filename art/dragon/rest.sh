# rest.sh <columns> <views> <name of the sheet>: the clay at rest from close by. HEADONLY=1 leaves the body out.
W=work/rest; py src/rest.py work $OUT "$2" || exit 1; . $W/box.sh; S=$(cat $W/clay.txt src/env.sh | shasum)
forge skin $W/clay.txt $W/head ${HEADCELL:-.0065} 1 $HEADBOX && forge skin $W/tongue.txt $W/tongue .006 1 $HEADBOX || exit 1
[ -n "$HEADONLY" ] || forge skin $W/clay.txt $W/body ${CELL:-.015} 1 $BODYBOX || exit 1
forge look $W/look.txt || exit 1
L=(); for v in $VIEWS; do L+=("$OUT/$v.npy|$v"); done; bl src/pics.py $OUT/$3.jpg $1 ${CW:-900} ${CH:-640} "" "${L[@]}"; rm -f "${OUT:?}"/*.npy
