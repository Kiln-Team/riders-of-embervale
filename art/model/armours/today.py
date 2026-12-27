"""Today's armour, unchanged to the last triangle: what the five horses of 1.0.0-beta.1 wear. It is built by level.py on the destrier's body; only its colours are said here. No new texture.
Items t4-crimson, t4-violet, t4-azure, t4-forest and t4-gilded wear it. They can't be crafted; the craftable tier 4 is an armour of its own, t4.py."""
TODAY = True


def _of(livery, cloth=None):
    return {'WH_Steel': livery, 'WH_Brass': livery, 'WH_Leather': livery, 'WH_Cloth': cloth or livery}


COLOURS = {'': _of('bay'), 'crimson': _of('bay'), 'violet': _of('black'), 'azure': _of('grey'), 'forest': _of('chestnut'), 'gilded': _of('cream')}
