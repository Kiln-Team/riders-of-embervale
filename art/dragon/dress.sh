# dress.sh: the finished net, laid flat, baked and painted; everything in work/low, the pictures in work/tex. Steps: net flat bake skins build (all, or those named)
L=work/low; X=work/tex; mkdir -p $L $X; T(){ echo "TIME $1 $SECONDS s"; }; S=${*:-net flat bake skins build}; has(){ [[ " $S " == *" $1 "* ]]; }
if has net; then
  SIZES="${LOWSIZES:-base .019 .135 .55 .30}" COARSE=${COARSE:-1.25} py src/make.py $L && forge skin $L/clay.txt $L/raw ${RAW:-.012} 1 && forge remesh $L/clay.txt $L/raw $L/sizes.txt $L/n 8 && T remesh || exit 1
  forge labels $L/clay.txt $L/n.P.npy $L/lab.npy && forge around $L/clay.txt $L/n.P.npy $L/n.N.npy $L/ar.npy .03 .10 .30 -.12 && py src/fields.py $L && cp work/net/seeds.npy $L/seeds.npy && T fields || exit 1
  py src/weights.py $L first && forge warm $L/w $L/w0.npy $L/reach.npy $L/w1.npy 160 && py src/weights.py $L last && py src/dress.py $L && T weights || exit 1
fi
if has flat; then py src/flat.py $L charts && forge flat $L/P.npy $L/F.npy $L/charts.npy $L/slits.npy $L/flat.npy && T flat && bl src/pack.py $L && T pack && forge raise $L/w $L/w $L/clay.txt $L/seeds.npy $L/up.npy && py src/flat.py $L ready && T raise || exit 1; fi
if has bake; then
  O=(); for k in horn tooth claw spine eye; do O+=($L/$k.P.npy $L/$k.F.npy); done; forge around $L/clay.txt $L/w.P.npy $L/w.N.npy $L/war.npy .03 .10 .30 -.12 || exit 1
  for i in 0:head 1:body; do n=${i#*:}; i=${i%:*}; forge shade $L/w $L/w.N.npy $L/b.uv.npy $L/b.bake.npy $i 2048 ${RAYS:-72} 1.3 $L/ao$i.npy "${O[@]}" && forge bake $L/w $L/w $L/clay.txt $L/seeds.npy $L/b.uv.npy $L/b.bake.npy $i ${RES:-4096} $L/b.LN.npy $L/b.T.npy $L/w.paint.npy $L/war.npy $L/ao$i.npy $X/$n && T "bake $n" || exit 1; done
fi
if has skins; then py src/webnet.py $L && py src/webflat.py $L && forge web $L/web.P.npy $L/web.F.npy $L/web.att.npy $L/web.uv.npy ${RES:-4096} $L/veins.npy $L/holes.npy $X/wing && py src/parts.py $L && forge horn $L/horn.rows.npy 2048 $X/horn && T skins || exit 1; fi
if has build; then
  forge skin $L/tongue.txt $L/tongue .010 0 && bl src/thin.py $L lod0:9999999:1300 lod1:36000:420 lod2:11000:120 lod3:3300:24 && py src/build.py $L work/models && bl src/png.py $X work/models/textures/dragon head body wing horn && T build || exit 1
fi
