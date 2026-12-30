#!/usr/bin/env python3
"""Generates the giant flower blocks of Flos. Run from the repo root: python3 tools/gen_flos.py"""
from creature_lib import *

PETALS = {"red": (206, 34, 40), "orange": (246, 126, 28), "yellow": (250, 208, 48), "pink": (246, 142, 184), "magenta": (208, 44, 142),
          "violet": (138, 74, 206), "blue": (74, 110, 224), "white": (240, 238, 228)}

# The closest colors the world map has.
MAP = {"red": "road", "orange": "desert", "yellow": "desert", "pink": "glacier", "magenta": "road", "violet": "devastation", "blue": "lake", "white": "glacier"}


def veins(c, dark=.84, light=1.1):
    """Soft streaks that run along the petal."""
    def f(im, r):
        for x in range(16):
            k = 1 + r.uniform(-.05, .05) + (.05 if x % 5 == 2 else 0)
            for y in range(16):
                q = k * (dark if (x + (y // 5)) % 7 == 0 else light if (x * 3 + y // 7) % 11 == 0 else 1) * r.uniform(.97, 1.03)
                px(im, [(x, y)], [max(0, min(255, int(v * q))) for v in c])
    return f


def block(code, material, texture, resistance, **more):
    dump({"code": code, "creativeinventory": {"general": ["*"], "flora": ["*"], "almostmods": ["*"]}, "blockmaterial": material, "drawtype": "Cube", "resistance": resistance,
          "replaceable": 400, "lightAbsorption": 1, "materialDensity": 300,
          "combustibleProps": {"burnTemperature": 600, "burnDuration": 8},
          "sounds": {"walk": "game:walk/grass", "place": "game:block/plant", "break": "game:block/plant", "hit": "game:block/plant"}, **texture, **more}, "blocktypes", code + ".json")


for i, (name, c) in enumerate(PETALS.items()):
    tex("petal-" + name, c, 4, 400 + i, veins(c), folder="flos", kind="block")
tex("stem", (92, 146, 58), 5, 420, veins((92, 146, 58), .78, 1.14), folder="flos", kind="block")


def leaf(im, r):
    veins((70, 132, 52), .9, 1.06)(im, r)
    px(im, [(7, y) for y in range(16)] + [(8, y) for y in range(16)], (128, 178, 88))
    for y in range(1, 16, 4):
        for d in range(1, 7):
            px(im, [(7 - d, (y - d // 2) % 16), (8 + d, (y - d // 2) % 16)], (104, 160, 72))


tex("leaf", (70, 132, 52), 5, 421, leaf, folder="flos", kind="block")
tex("pollen", (232, 172, 40), 22, 422, specks((255, 232, 120), 46), folder="flos", kind="block")
block("giantpetal", "Leaves", {"variantgroups": [{"code": "color", "states": list(PETALS)}], "textures": {"all": {"base": "retrotale:block/flos/petal-{color}"}},
      "attributesByType": {"*-" + c: {"mapColorCode": m} for c, m in MAP.items()}}, .7)
block("giantstem", "Wood", {"textures": {"all": {"base": "retrotale:block/flos/stem"}}}, 2, climbable=True, attributes={"mapColorCode": "plant"},
      drops=[{"type": "item", "code": "game:drygrass", "quantity": {"avg": 3, "var": 1}}])
block("giantleaf", "Leaves", {"textures": {"all": {"base": "retrotale:block/flos/leaf"}}}, .7, attributes={"mapColorCode": "plant"})
block("giantpollen", "Leaves", {"textures": {"all": {"base": "retrotale:block/flos/pollen"}}}, .8, attributes={"mapColorCode": "desert"}, lightHsv=[8, 4, 7], vertexFlags={"glowLevel": 60})
