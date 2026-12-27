# kit.sh: brings the finished model back: all levels, their pictures, and the three finest levels as tables for shots.py and draw.py
mkdir -p $OUT/low && cp work/low/lod[012]*.npz $OUT/low/ && rm -rf $OUT/models && cp -R work/models $OUT/models && ls -la $OUT/low $OUT/models $OUT/models/textures/dragon
