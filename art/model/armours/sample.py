"""The pattern for a new armour, and the kit's own test: today's plates and cloth, but made the way tiers 1, 2, 3, 5, 6 and 7 are made: over the tamed horse's body and its tack, in one picture.
Not shipped. Copy it to t<N>.py, throw the shapes out and keep the frame."""
import forge as f
import tack

MANE = 'armoured'          # it has neck plates
FULL = True                # and covers haunch and shoulder
COLOURS = {'': {'AR_Main': dict(kind='metal', albedo='armour/sample_main', normal='armour/sample_main_n', orm='armour/sample_main_orm')}}


def build(T, K, S):
    D = dict(S); D['cloth'] = tack.cloth(T, D)
    for make in (tack.peytral, tack.flanchard, tack.crupper, tack.crinet, tack.chanfron):
        make(T, D)
    # a new armour writes f.Part('breast', 'AR_Main', tack.skin_peytral, mirror=True) at once; today's pieces come in three materials, so they are moved into the one picture here
    old = {k: v for k, v in f.ISLANDS.items()}; f.ISLANDS.clear()
    for (a, n), (w, h, o) in old.items():
        f.ISLANDS[('armour', f'{a}.{n}')] = [w, h, {**o, 'fixed': n == 'cloth'}]
    for q in f.PARTS:
        a = f.ATLAS[q.mat]; q.hard = q.mat in ('WH_Steel', 'WH_Brass'); q.I = [f'{a}.{n}' for n in q.I]; q.mat = 'AR_Main'
    f.PARTS[:] = [q for q in f.PARTS if q.name != 'breast_strap']           # the tack's own girth holds it
