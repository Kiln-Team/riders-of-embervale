"""The wild horses a player can meet: which coat each wears and how it is shaded. One coat texture serves several horses: a tint multiplies it when the game first loads it and costs no download.
name: what the stable's card says. tint: over the coat. hair: mane and tail; fore, hind: the tufts at the fetlocks where they are not like the mane. hoof: hooves. lies: the mane, 'right' or 'left'."""
LOOKS = {
    'bay': dict(name='Bay', coat='bay', tint='#ffffff', hair='#2b2019', hoof='#d8ccc0', lies='right'),
    'bay_stripe': dict(name='Bay with a stripe', coat='bay_stripe', tint='#ffffff', hair='#241b16', hoof='#e6dccf', lies='left', hind='#e2d9cc'),
    'black': dict(name='Black', coat='black', tint='#ffffff', hair='#1a191e', hoof='#8a8488', lies='right'),
    'black_blaze': dict(name='Black with a blaze', coat='black_blaze', tint='#ffffff', hair='#1a191e', hoof='#d9cfc4', lies='left', fore='#e2d9cc', hind='#e2d9cc'),
    'grey': dict(name='Dapple grey', coat='grey', tint='#ffffff', hair='#7e8085', hoof='#b8b2ae', lies='right', fore='#7b7d82', hind='#7b7d82'),
    'white': dict(name='Old grey', coat='white', tint='#ffffff', hair='#d9d5cc', hoof='#b8b2ae', lies='left', fore='#a5a5a6', hind='#a5a5a6'),
    'chestnut': dict(name='Chestnut', coat='chestnut', tint='#ffffff', hair='#bf9d6b', hoof='#d9c6b0', lies='right', fore='#e2d9cc', hind='#e2d9cc'),
    'chestnut_blaze': dict(name='Sorrel with a blaze', coat='chestnut_blaze', tint='#ffffff', hair='#d8b988', hoof='#e6d6c0', lies='left', fore='#e2d9cc', hind='#e2d9cc'),
    'cream': dict(name='Palomino', coat='cream', tint='#ffffff', hair='#f1e4cb', hoof='#e6d6c0', lies='right', fore='#ddcfb6', hind='#ddcfb6'),
    'dun': dict(name='Dun', coat='dun', tint='#ffffff', hair='#2a211b', hoof='#a39a92', lies='right'),
    'roan': dict(name='Blue roan', coat='roan', tint='#ffffff', hair='#1c1b20', hoof='#8a8488', lies='left'),
    'pinto': dict(name='Bay pinto', coat='pinto', tint='#ffffff', hair='#2b2019', hoof='#e6dccf', lies='right', fore='#e2d9cc', hind='#e2d9cc'),
    'pinto_black': dict(name='Black pinto', coat='pinto_black', tint='#ffffff', hair='#1f1d21', hoof='#e6dccf', lies='left', fore='#e2d9cc', hind='#e2d9cc'),
    'spotted': dict(name='Spotted blanket', coat='spotted', tint='#ffffff', hair='#33231b', hoof='#cbbfae', lies='right', fore='#3a2219', hind='#3a2219'),
}
ROUGH = .70                       # a coat nobody brushes: the harnessed horses have .56
EYE = '#8d7d70'                   # with no chanfron round it the eye is seen: a darker brown
