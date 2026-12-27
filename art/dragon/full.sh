# full.sh: the sculpting net with its scales, then the finished net dressed in small pictures (RES=2048), to see the whole way work
export RES=${RES:-2048} RAYS=${RAYS:-40}
. src/net.sh && . src/dress.sh
