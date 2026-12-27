# on the Mac, in $KILN_KEEP: builds the sculpting tool when its source changed; py runs a script with Blender's own Python (numpy)
F=$KILN_KEEP/work/forge; SUM=$(cat src/forge/* | shasum | cut -c1-16)
[ "$(cat work/forge.sum 2>/dev/null)" = "$SUM" ] || { clang++ -std=c++17 -O3 -march=native -ffast-math -w -o "$F" src/forge/main.cpp || exit 3; echo "$SUM" > work/forge.sum; }
BPY=$(ls -d /Applications/Blender.app/Contents/Resources/*/python/bin/python3.* 2>/dev/null | grep -v config | head -1)
py(){ if [ -x "$BPY" ]; then "$BPY" "$@"; else blender -b --factory-startup --python-exit-code 1 --python "$1" -- "${@:2}"; fi; }
forge(){ nice -n 10 "$F" "$@"; }
bl(){ nice -n 10 blender -b --factory-startup --python-exit-code 1 --python "$1" -- "${@:2}" 2>&1 | grep -vE "^(Blender|Read|Info|Fra:|Saved|\s*$)|quit$|Saved: "; return ${PIPESTATUS[0]}; }
