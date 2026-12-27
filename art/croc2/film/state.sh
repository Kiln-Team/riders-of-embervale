#!/usr/bin/env bash
# state.sh [model.npz]: a kept state of the director's film/ with my paint, model and trial scene in it (for draw.py --film)
O=out/mounts/croc2; W=work; S=$O/state/scenes
mkdir -p $O/state && cp -ru $W/promo/art/promo/film/. $O/state/ && cp $W/kit-scorpion/art/kit/film/beasts_croc.py $S/ && cp ${1:-$O/work/full.npz} $S/croc_new.npz || exit 1
python3 - $S <<'P'
import sys
S = sys.argv[1]; s = open(S + '/l2_swamp.py').read()
def r(a, b):
    global s
    assert s.count(a) == 1, (s.count(a), a)
    s = s.replace(a, b)
r("CLIP = beast_kit.clip('croc', 'CROC')", "CLIP = os.path.dirname(os.path.abspath(__file__)) + '/croc_new.npz'")
r("        import beasts\n", "        import beasts_croc\n")
r("beasts.croc, CLIP", "beasts_croc.croc, CLIP")
r("[x, .895, 2.822], axis=1))] for x in (-.088, .088)]", "[x, .905, 3.222], axis=1))] for x in (-.031, .031)]")
r("    stage.look(eye, to, mm, focus=float(np.linalg.norm(eyes(t)[0] - eye)), fstop=4.)", '''    far = float(np.linalg.norm(eyes(t)[0] - eye))
    q = os.environ.get('NEAR', '').split(',')          # pictures 144, 145, ...: the film's own place with a longer lens on one part: x@y@z@mm of the resting animal
    i = int(round(t * 60)) - 144
    if 0 <= i < len(q) and '@' in q[i]:
        *p, mm = [float(x) for x in q[i].split('@')]
        to = P[np.argmin(np.linalg.norm(beast.P - p, axis=1))]
        far = float(np.linalg.norm(to - eye))
    stage.look(eye, to, mm, focus=far, fstop=4.)''')
r("    SUN['sun'] = (17., math", """    side, high, power, wide = [float(x) for x in os.environ.get('LAMP', '5,32,1.4,25').split(',')]          # a light from our side for the crocodile alone, across its cheek: the one above only grazes it, the trees stay dark
    if power:
        lamp, only = stage.sun(high, math.degrees(math.atan2(-f_[1], -f_[0])) + side, power, (.86, 1., .74), wide), bpy.data.collections.new('croc')
        for _, o in build.beast:
            only.objects.link(o)
        lamp.light_linking.receiver_collection = only          # as in the accepted croc2_a4: do not add a blocker_collection, that changes the look
    SUN['sun'] = (17., math""")
open(S + '/l2_croc.py', 'w').write(s)
P
