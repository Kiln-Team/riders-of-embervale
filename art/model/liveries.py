"""The five liveries: what a player reads, and every colour. Swatches are the item's; everything else is worked out from here."""
LIVERIES = {
    'bay': dict(name='Crimson Bay', step='warhorse',
                cloth=dict(field='#8f1a22', second='#a5262c', thread='#d9a441', ribbon='#4a0f16', pattern='damask'),
                steel='#c2c6cb', brass='#d9a657', leather='#ffffff', hair='#2b2019', coat='bay', hoof='#ffffff'),
    'black': dict(name='Raven Black', step='warhorse_black',
                  cloth=dict(field='#3a2154', second='#22172f', thread='#b9bcc6', ribbon='#1b1424', pattern='lozenge'),
                  steel='#4b4e56', brass='#b9bfca', leather='#8c7f80', hair='#1a191e', coat='black', hoof='#8a8488'),
    'grey': dict(name='Storm Grey', step='warhorse_grey',
                 cloth=dict(field='#214a85', second='#c9c6ba', thread='#dcd6c2', ribbon='#132c55', pattern='paly'),
                 steel='#d3d8dd', brass='#c9ced4', leather='#d8c4b8', hair='#7e8085', coat='grey', hoof='#b8b2ae'),
    'chestnut': dict(name='Autumn Chestnut', step='warhorse_chestnut',
                     cloth=dict(field='#284f2d', second='#b98a35', thread='#dcb458', ribbon='#17301c', pattern='bendy'),
                     steel='#b98f57', brass='#e0bd74', leather='#e6cbb0', hair='#bf9d6b', coat='chestnut', hoof='#d9c6b0'),
    'cream': dict(name='Ivory', step='warhorse_cream',
                  cloth=dict(field='#1b6261', second='#d0b06a', thread='#e4c987', ribbon='#0f3b3f', pattern='lattice'),
                  steel='#e3d0a0', brass='#f0dfae', leather='#f0d2b8', hair='#f1e4cb', coat='cream', hoof='#e6d6c0'),
}
