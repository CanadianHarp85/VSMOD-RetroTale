#!/usr/bin/env python3
"""Generates the colored clay of Terra's clayverns. Run from the repo root: python3 tools/gen_terra.py"""
from creature_lib import *

CLAYS = {"white": (222, 214, 204), "cream": (218, 194, 152), "yellow": (212, 168, 74), "orange": (204, 112, 52), "tan": (176, 136, 98), "pink": (208, 138, 132),
         "violet": (132, 96, 138), "green": (122, 138, 94), "gray": (128, 126, 126), "black": (58, 54, 58)}


def smears(c):
    """Damp clay: long soft smears with a few pits."""
    def f(im, r):
        for y in range(16):
            k = 1 + r.uniform(-.045, .045)
            for x in range(16):
                q = k * (1.05 if (x + y * 5) % 23 < 4 else .95 if (x * 2 + y * 7) % 29 < 4 else 1) * r.uniform(.98, 1.02)
                px(im, [(x, y)], [max(0, min(255, int(v * q))) for v in c])
        for _ in range(5):
            px(im, [(r.randrange(16), r.randrange(16))], [int(v * .84) for v in c])
    return f


for i, (name, c) in enumerate(CLAYS.items()):
    tex(name, c, 3, 500 + i, smears(c), folder="terra", kind="block")
dump({"code": "cavernclay", "variantgroups": [{"code": "color", "states": list(CLAYS)}], "creativeinventory": {"general": ["*"], "construction": ["*"], "almostmods": ["*"]},
      "attributesByType": {"*-black": {"mapColorCode": "devastation"}, "*-white": {"mapColorCode": "glacier"}, "*-cream": {"mapColorCode": "glacier"}, "*-yellow": {"mapColorCode": "desert"},
                           "*-orange": {"mapColorCode": "road"}, "*-green": {"mapColorCode": "plant"}, "*": {"mapColorCode": "settlement"}},
      "blockmaterial": "Soil", "drawtype": "Cube", "resistance": 2, "replaceable": 700, "lightAbsorption": 99, "materialDensity": 1500,
      "textures": {"all": {"base": "retrotale:block/terra/{color}"}},
      "sounds": {"walk": "game:walk/grass", "place": "game:block/dirt", "break": "game:block/dirt", "hit": "game:block/dirt"}}, "blocktypes", "cavernclay.json")
