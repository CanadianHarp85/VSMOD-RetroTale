#!/usr/bin/env python3
"""Generates the Vulcan Forge fixtures. Run from the repo root: python3 tools/gen_vulcan.py <game folder>
The red bloomery keeps the game's own bloomery model and is recolored from the game's textures."""
import json, os, random, sys
from PIL import Image

game = sys.argv[1] if len(sys.argv) > 1 else os.path.expanduser("~/vs")
out = "assets/retrotale/"
tex = out + "textures/block/vulcan/"
os.makedirs(tex, exist_ok=True)


def dump(path, data):
    os.makedirs(os.path.dirname(out + path), exist_ok=True)
    json.dump(data, open(out + path, "w"), indent=1)


def tint(name):
    im = Image.open(f"{game}/assets/survival/textures/block/clay/bloomery/{name}.png").convert("RGBA")
    for x in range(im.width):
        for y in range(im.height):
            r, g, b, a = im.getpixel((x, y))
            light = (r * 3 + g * 4 + b) / 8 / 255
            light = light ** 1.15
            im.putpixel((x, y), (min(255, int(60 + 215 * light)), int(8 + 74 * light * light), int(8 + 58 * light * light), a))
    im.save(f"{tex}bloomery-{name}.png")


for part in ("base", "chimney", "front", "inside"):
    tint(part)

r = random.Random(7)
im = Image.new("RGBA", (32, 32))
for x in range(32):
    for y in range(32):
        im.putpixel((x, y), (*(min(255, int(v + r.uniform(-6, 6))) for v in (247, 214, 196)), 205))
for _ in range(16):
    cx, cy, size = r.randrange(32), r.randrange(32), r.randrange(3, 7)
    for x in range(-size, size + 1):
        for y in range(-size, size + 1):
            if x * x + y * y <= size * size:
                at = ((cx + x) % 32, (cy + y) % 32)
                c = im.getpixel(at)
                im.putpixel(at, (min(255, c[0] + 3), min(255, c[1] + 6), min(255, c[2] + 6), min(232, c[3] + 5)))
im.save(tex + "cloud.png")

im = Image.new("RGBA", (16, 16))
for x in range(16):
    for y in range(16):
        v = r.uniform(-7, 7) + (-16 if y % 8 == 7 or (x + 4 * (y // 8 % 2)) % 8 == 7 else 0)
        im.putpixel((x, y), (int(58 + v), int(50 + v), int(52 + v), 255))
im.save(tex + "furnace.png")
im = Image.new("RGBA", (16, 16))
for x in range(16):
    for y in range(16):
        hot = r.random()
        im.putpixel((x, y), (255, int(120 + 110 * hot), int(20 + 90 * hot * hot), 255))
im.save(tex + "molten.png")

sides = ["north", "east", "south", "west"]
turn = {"north": 0, "east": 270, "south": 180, "west": 90}
flip = {"north": 180, "east": 90, "west": 270}
box = lambda a, b, turned=True: {**dict(zip(("x1", "y1", "z1"), a)), **dict(zip(("x2", "y2", "z2"), b)),
                                 **({"rotateYByType": {f"*-{s}": v for s, v in flip.items()}} if turned else {})}
sounds = {"walk": "game:walk/stone", "place": "game:block/ceramicplace",
          "byTool": {"Pickaxe": {"hit": "game:block/rock-hit-pickaxe", "break": "game:block/rock-break-pickaxe"}}}
tab = {"general": ["*"], "almostmods": ["*"]}
opposite = {"north": "south", "south": "north", "east": "west", "west": "east"}
dump("blocktypes/vulcanbloomery.json", {
    "code": "vulcanbloomery", "class": "RetroTaleVulcanBloomery", "entityClass": "RetroTaleVulcanBloomery", "blockmaterial": "Ceramic",
    "behaviors": [{"name": "HorizontalOrientable"}],
    "variantgroups": [{"code": "side", "loadFromProperties": "game:abstract/horizontalorientation"}],
    "shapeByType": {f"*-{s}": {"base": "game:block/clay/bloomery/base", "rotateY": turn[s]} for s in sides},
    "textures": {"inside": {"base": "retrotale:block/vulcan/bloomery-inside"}, "base": {"base": "retrotale:block/vulcan/bloomery-base"},
                 "base front": {"base": "retrotale:block/vulcan/bloomery-front"}},
    "creativeinventory": {"general": ["*-north"], "almostmods": ["*-north"]},
    "replaceable": 400, "resistance": 8, "maxstacksize": 1, "lightAbsorption": 3, "sounds": sounds,
    "collisionboxes": [box((0, .25, 0), (1, 1, 1), False), box((0, 0, .25), (1, .25, 1)), box((0, 0, 0), (.375, .25, .25)), box((.625, 0, 0), (1, .25, .25))],
    "selectionbox": box((0, 0, 0), (1, 1, 1), False),
    "sideopaque": {"all": False}, "sidesolid": {"all": False}, "drops": []})
dump("blocktypes/vulcanbloomerychimney.json", {
    "code": "vulcanbloomerychimney", "class": "RetroTaleVulcanChimney", "blockmaterial": "Ceramic",
    "shape": {"base": "game:block/clay/bloomery/chimney"},
    "textures": {"inside": {"base": "retrotale:block/vulcan/bloomery-inside"}, "chimney": {"base": "retrotale:block/vulcan/bloomery-chimney"}},
    "creativeinventory": tab, "replaceable": 400, "resistance": 8, "maxstacksize": 1, "lightAbsorption": 0, "sounds": sounds,
    "collisionbox": box((.0625, 0, .0625), (.9375, .625, .9375), False), "selectionbox": box((.0625, 0, .0625), (.9375, .625, .9375), False),
    "sideopaque": {"all": False}, "sidesolid": {"all": False}, "drops": []})
dump("blocktypes/vulcancloud.json", {
    "code": "vulcancloud", "blockmaterial": "Other", "drawtype": "Cube", "renderpass": "Transparent", "facecullmode": "Collapse",
    "textures": {"all": {"base": "retrotale:block/vulcan/cloud"}},
    "creativeinventory": tab, "replaceable": 5900, "resistance": 0.1, "lightAbsorption": 0, "rainPermeable": True,
    "sideopaque": {"all": False}, "sidesolid": {"all": False}, "sideao": {"all": False}, "collisionbox": None, "selectionBoxes": [], "drops": [],
    "attributes": {"mapColorCode": "glacier"}})


def cube(name, a, b, texture, glow=0):
    size = [q - p for p, q in zip(a, b)]
    dims = {"north": (0, 1), "south": (0, 1), "east": (2, 1), "west": (2, 1), "up": (0, 2), "down": (0, 2)}
    return {"name": name, "from": a, "to": b, "faces": {f: {"texture": "#" + texture, "uv": [0, 0, size[u], size[v]], **({"glow": glow} if glow else {})}
                                                       for f, (u, v) in dims.items()}}


dump("shapes/block/moltenfurnace.json", {"textureWidth": 16, "textureHeight": 16, "textures": {}, "elements": [
    cube("foot", [0, 0, 0], [16, 2, 16], "stone"),
    cube("west", [0, 2, 0], [3, 12, 16], "stone"), cube("east", [13, 2, 0], [16, 12, 16], "stone"),
    cube("north", [3, 2, 0], [13, 12, 3], "stone"), cube("south", [3, 2, 13], [13, 12, 16], "stone"),
    cube("melt", [3, 2, 3], [13, 4, 13], "molten", 255),
    cube("seam-w", [-.2, 5, 3], [0, 8, 13], "molten", 200), cube("seam-e", [16, 5, 3], [16.2, 8, 13], "molten", 200),
    cube("seam-n", [3, 5, -.2], [13, 8, 0], "molten", 200), cube("seam-s", [3, 5, 16], [13, 8, 16.2], "molten", 200),
    *[cube(f"rim{i}", a, b, "iron") for i, (a, b) in enumerate([([0, 12, 0], [16, 13, 2]), ([0, 12, 14], [16, 13, 16]), ([0, 12, 2], [2, 13, 14]), ([14, 12, 2], [16, 13, 14])])]]})
dump("blocktypes/moltenfurnace.json", {
    "code": "moltenfurnace", "class": "RetroTaleMoltenFurnace", "entityClass": "RetroTaleMoltenFurnace", "blockmaterial": "Stone",
    "behaviors": [{"name": "HeatSource"}],
    "shape": {"base": "retrotale:block/moltenfurnace"},
    "textures": {"stone": {"base": "retrotale:block/vulcan/furnace"}, "molten": {"base": "retrotale:block/vulcan/molten"}, "iron": {"base": "game:block/metal/sheet-plain/iron1"}},
    "creativeinventory": tab, "replaceable": 400, "resistance": 8, "maxstacksize": 1, "lightAbsorption": 0, "lightHsv": [5, 7, 14], "sounds": sounds,
    "collisionbox": box((0, 0, 0), (1, .8125, 1), False), "selectionbox": box((0, 0, 0), (1, .8125, 1), False),
    "sideopaque": {"all": False}, "sidesolid": {"all": False}, "drops": [], "attributes": {"mapColorCode": "settlement"}})
