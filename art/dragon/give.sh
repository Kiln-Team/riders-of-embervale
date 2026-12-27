# give.sh <name ...>: hands finished scenes over from the Mac, for pc.sh
for n in "$@"; do mkdir -p $OUT/$n && cp work/film/$n/scene.npz $OUT/$n/; done; du -sh $OUT/*
