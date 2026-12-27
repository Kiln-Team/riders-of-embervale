#!/usr/bin/env python3
"""Cuts the four feathers of the sun feather armour out of its own picture, one file for each: what falls off the horse is what it wears.

    python3 art/vfx/cut_feathers.py models/textures/armour/t6_feathers.png

Plain Python. A particle has one picture, so the kinds are four textures (blocks/armor.vfx.json).
"""
import struct
import sys
import zlib
from pathlib import Path

OUT = Path(__file__).resolve().parents[2] / 'vfx'
KINDS = ('green', 'turquoise', 'coral', 'white')     # as they stand in the picture, from the left


def read(path):
    data, at, packed = Path(path).read_bytes(), 8, b''
    while at < len(data):
        length, kind = struct.unpack('>I4s', data[at:at + 8])
        body = data[at + 8:at + 8 + length]
        if kind == b'IHDR':
            wide, high, *form = struct.unpack('>IIBBBBB', body)
            if form != [8, 6, 0, 0, 0]:
                sys.exit(f'{path}: 8 bits a channel, RGBA and not interlaced, please')
        elif kind == b'IDAT':
            packed += body
        at += 12 + length
    raw, step, rows, before = zlib.decompress(packed), wide * 4, [], bytearray(wide * 4)
    for y in range(high):
        how, line = raw[y * (step + 1)], bytearray(raw[y * (step + 1) + 1:(y + 1) * (step + 1)])
        for i in range(step):
            a, b, c = line[i - 4] if i > 3 else 0, before[i], before[i - 4] if i > 3 else 0
            p = a + b - c
            guess = (0, a, b, (a + b) // 2, min((abs(p - a), 0, a), (abs(p - b), 1, b), (abs(p - c), 2, c))[2])[how]
            line[i] = (line[i] + guess) & 255
        rows.append(bytes(line))
        before = line
    return wide, rows


def write(path, wide, rows):
    def chunk(kind, body):
        return struct.pack('>I', len(body)) + kind + body + struct.pack('>I', zlib.crc32(kind + body))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', wide, len(rows), 8, 6, 0, 0, 0))
                     + chunk(b'IDAT', zlib.compress(b''.join(b'\0' + row for row in rows), 9)) + chunk(b'IEND', b''))


if __name__ == '__main__':
    width, picture = read(sys.argv[1])
    each = width // len(KINDS)
    for number, kind in enumerate(KINDS):
        write(OUT / f'feather-{kind}.png', each, [row[number * each * 4:(number + 1) * each * 4] for row in picture])
