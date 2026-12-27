"""The plain painter with other names: python3 armours/bold_paint.py <atlas.json> <bake dir> <out dir>."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from plain_paint import main

if __name__ == '__main__':
    main(*sys.argv[1:4], me='bold')
