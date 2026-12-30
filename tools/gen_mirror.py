#!/usr/bin/env python3
"""Generates the Silver Titanium metal and the Mirror Shield. Run from the repo root: python3 tools/gen_mirror.py"""
import json, math, os, random
from PIL import Image

out = "assets/retrotale/"


def dump(path, data, root=out):
    os.makedirs(os.path.dirname(root + path), exist_ok=True)
    json.dump(data, open(root + path, "w"), indent=1)


def picture(path, size, paint, root=out):
    os.makedirs(os.path.dirname(root + path), exist_ok=True)
    im = Image.new("RGBA", (size, size))
    for x in range(size):
        for y in range(size):
            im.putpixel((x, y), (*(max(0, min(255, int(v))) for v in paint(x, y)), 255))
    im.save(root + path)


r = random.Random(47)
S = 32


def metal(x, y):
    v = r.uniform(-6, 6) + 9 * math.sin((x + y) * math.pi / 8)
    return 186 + v, 196 + v, 212 + v


def frame(x, y):
    v = r.uniform(-8, 8) + (14 if (x + y) % 8 < 2 else 0)
    return 112 + v, 120 + v, 138 + v


def mirror(x, y):
    """A polished sky: light above, a dark horizon below the middle and two slanting glints."""
    cx, cy = (x - 31.5) / 32, (y - 31.5) / 32
    d = math.hypot(cx, cy)
    if cy < .12: base = [150 + 70 * (-cy), 188 + 50 * (-cy), 222 + 26 * (-cy)]
    else: base = [96 + 90 * (cy - .12), 118 + 90 * (cy - .12), 146 + 80 * (cy - .12)]
    slant = cx + cy * .7
    glint = 62 if -.32 < slant < -.12 else 40 if .02 < slant < .08 else 0
    edge = -46 * max(0, d - .46) / .3
    n = r.uniform(-2.5, 2.5)
    return [c + glint + edge + n for c in base]


picture("block/metal/ingot/silvertitanium.png", S, metal, "assets/game/textures/")
picture("textures/item/mirror-frame.png", S, frame)
picture("textures/item/mirror-face.png", 64, mirror)

tab = {"general": ["*"], "items": ["*"], "almostmods": ["*"]}
ingot = "game:block/metal/ingot/silvertitanium"
heat = {"workableTemperature": 800, "requiresAnvilTier": 3}
dump("itemtypes/silvertitanium.json", {
    "code": "ingot", "class": "RetroTaleSilverTitanium", "maxstacksize": 16, "storageFlags": 5,
    "variantgroups": [{"code": "metal", "states": ["silvertitanium"]}],
    "behaviors": [{"name": "GroundStorable", "properties": {
        "layout": "Stacking", "placeRemoveSound": "game:sounds/block/ingot", "stackingModel": "game:block/metal/ingotpile",
        "stackingTextures": {"metal": ingot}, "modelItemsToStackSizeRatio": 1, "upSolid": True, "stackingCapacity": 64, "transferQuantity": 1,
        "bulkTransferQuantity": 4, "collisionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": .125, "z2": 1}, "cbScaleYByLayer": .125}}],
    "attributes": {**heat, "displaycaseable": True, "shelvable": True, "onshelfTransform": {"rotation": {"x": 0, "y": 75, "z": 0}}, "tongOpening": "medium",
                   "onTongTransform": {"translation": {"x": -.48, "y": -.58, "z": -.45}, "rotation": {"x": 0, "y": 0, "z": 76}, "scale": 1.02},
                   "onMetalTongTransform": {"translation": {"x": -1, "y": -.19, "z": -.6}, "rotation": {"x": 0, "y": -1, "z": -10}, "origin": {"x": .5, "y": 0, "z": .5}, "scale": 1}},
    "combustibleProps": {"meltingPoint": 1668, "meltingDuration": 30, "smeltedRatio": 1, "requiresContainer": True,
                         "smeltedStack": {"type": "item", "code": "retrotale:ingot-silvertitanium"}},
    "shape": {"base": "game:item/ingot"}, "textures": {"metal": {"base": ingot}}, "materialDensity": 7500, "creativeinventory": tab})
dump("itemtypes/silvertitanium-work.json", {
    "code": "workitem", "class": "ItemWorkItem", "maxstacksize": 1, "storageFlags": 5, "materialDensity": 7500,
    "variantgroups": [{"code": "metal", "states": ["silvertitanium"]}], "texture": {"base": ingot},
    "combustibleProps": {"meltingPoint": 1668, "meltingDuration": 30, "smeltedRatio": 1},
    "attributes": {**heat, "baseMaterialDomain": "retrotale", "handbook": {"exclude": True},
                   "onTongTransform": {"translation": {"x": -.9, "y": -.74, "z": -.39}, "rotation": {"x": -102, "y": -109, "z": 16}},
                   "onMetalTongTransform": {"translation": {"x": -1.2, "y": -.74, "z": -.59}, "rotation": {"x": -90, "y": -102, "z": -92},
                                            "origin": {"x": .5, "y": .6, "z": .5}, "scale": .93}}})
dump("patches/silvertitanium.json", [{"file": "game:blocktypes/legacy/ingotpile.json", "op": "add", "path": "/textures/silvertitanium", "value": {"base": ingot}}])
dump("recipes/alloy/silvertitanium.json", {
    "ingredients": [{"type": "item", "code": "game:ingot-silver", "minratio": .4, "maxratio": .6},
                    {"type": "item", "code": "game:ingot-titanium", "minratio": .4, "maxratio": .6}],
    "output": {"type": "item", "code": "retrotale:ingot-silvertitanium"}})

plate = ["___####___", "_########_", "_########_", "##########", "##########", "##########", "##########", "_########_", "_########_", "___####___"]
rim = ["___####___", "_##____##_", "_#______#_", "#________#", "#________#", "#________#", "#________#", "_#______#_", "_##____##_", "___####___"]
assert 84 < sum(row.count("#") for row in plate + rim) <= 126
dump("recipes/smithing/mirrorshield.json", {
    "ingredient": {"type": "item", "code": "retrotale:ingot-silvertitanium"}, "pattern": [plate, rim],
    "name": "Mirror Shield", "code": "mirrorshield", "output": {"type": "item", "code": "retrotale:mirrorshield"}})

# ---- The shield. Like the game's round shield it hangs in front of the hand, faces +z and is 11 wide. ----
elements = []


def box(name, a, b, faces):
    """faces: side -> texture. The mirror runs across all of its parts without a seam."""
    size = [b[i] - a[i] for i in range(3)]
    made = {}
    for side, texture in faces.items():
        if texture == "mirror": uv = [(a[0] + 5.5) / 11 * 16, (5.5 - b[1]) / 11 * 16, (b[0] + 5.5) / 11 * 16, (5.5 - a[1]) / 11 * 16]
        else:
            u, v = {"north": (0, 1), "south": (0, 1), "east": (2, 1), "west": (2, 1), "up": (0, 2), "down": (0, 2)}[side]
            uv = [0, 0, min(16, size[u]), min(16, size[v])]
        made[side] = {"texture": "#" + texture, "uv": [round(c, 2) for c in uv]}
    elements.append({"name": name, "from": a, "to": b, "faces": made})


every = ("north", "east", "south", "west", "up", "down")
rows = [(-5, -4.5, 3.5), (-4.5, -3.5, 4.5), (-3.5, 3.5, 5), (3.5, 4.5, 4.5), (4.5, 5, 3.5)]
for i, (low, high, half) in enumerate(rows):
    box(f"face{i}", [-half, low, .05], [half, high, .5], {"north": "frame", "south": "mirror"})
F = dict.fromkeys(every, "frame")
for i, (x0, y0, x1, y1) in enumerate([
        (-3.5, 5, 3.5, 5.6), (-3.5, -5.6, 3.5, -5), (-5.6, -3.5, -5, 3.5), (5, -3.5, 5.6, 3.5),
        (-4.6, 4.4, -3.4, 5.1), (3.4, 4.4, 4.6, 5.1), (-4.6, -5.1, -3.4, -4.4), (3.4, -5.1, 4.6, -4.4),
        (-5.1, 3.4, -4.4, 4.5), (4.4, 3.4, 5.1, 4.5), (-5.1, -4.5, -4.4, -3.4), (4.4, -4.5, 5.1, -3.4)]):
    deep = .02 * (i > 3) + .02 * (i > 7)
    box(f"rim{i}", [x0, y0, -.3 + deep], [x1, y1, 1 - deep], F)
# Four silver clasps hold the mirror in its frame.
for i, (x, y, w, h) in enumerate([(0, 5.1, 1.1, .9), (0, -5.1, 1.1, .9), (-5.1, 0, .9, 1.1), (5.1, 0, .9, 1.1)]):
    box(f"clasp{i}", [x - w, y - h, .3], [x + w, y + h, 1.25], dict.fromkeys(every, "silver"))
box("grip", [-1.5, -.5, -1], [1.5, .5, .05], dict.fromkeys(("north", "east", "west", "up", "down"), "grip"))
textures = {"mirror": "retrotale:item/mirror-face", "frame": "retrotale:item/mirror-frame", "silver": ingot, "grip": "game:block/leather/plain"}
shape = {"textureWidth": 16, "textureHeight": 16, "textures": textures, "elements": [
    {"name": "origin", "stepParentName": "LowerArmL", "from": [1, 0, 3], "to": [1, 0, 3], "rotationOrigin": [1, 0, 3], "faces": {},
     "children": [{"name": "body", "from": [0, 1, 0], "to": [0, 1, 0], "faces": {}, "children": elements}]}]}
dump("shapes/item/mirrorshield.json", shape)
hang = {"translation": {"x": -.07, "y": .45, "z": -.44}, "rotation": {"x": 0, "y": 90, "z": 0}}
dump("itemtypes/mirrorshield.json", {
    "code": "mirrorshield", "class": "RetroTaleMirrorShield", "storageFlags": 257, "maxstacksize": 1, "durability": 900,
    "shape": {"base": "retrotale:item/mirrorshield"},
    "behaviors": [{"name": "GroundStorable", "properties": {
        "layout": "WallHalves", "wallOffY": 1, "ctrlKey": True, "selectionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": .1, "z2": 1},
        "collisionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 0, "y2": 0, "z2": 0}}}],
    "attributes": {
        "shield": {"blockSoundLight": "game:held/shieldblock-metal-light", "blockSoundHeavy": "game:held/shieldblock-metal-heavy",
                   "protectionChance": {"passive-projectile": .2, "active-projectile": 1, "passive": .2, "active": .9},
                   "projectileDamageAbsorption": 12, "damageAbsorption": 5.5},
        "rackable": True, "toolrackTransform": {"translation": {"x": .3, "y": -.62, "z": -.625}, "rotation": {"x": 91, "y": -6, "z": -90}, "scale": 1.5},
        "moldrackable": True, "onmoldrackTransform": {"translation": {"x": .74, "y": .5, "z": -.4}, "rotation": {"x": -90, "y": 82, "z": 90},
                                                      "origin": {"x": .5, "y": 0, "z": .5}, "scale": 1.01},
        "antlerMountable": True, "onAntlerMountTransform": hang,
        "groundStorageTransform": {"translation": {"x": -.42, "y": -.45, "z": -.105}, "rotation": {"x": 21, "y": 179, "z": -90}, "scale": 1},
        "attachableToEntity": {"categoryCode": "shield", "texturePrefixCode": "mirrorshield", "attachedShape": {"base": "retrotale:item/mirrorshield"}}},
    "creativeinventory": {"general": ["*"], "items": ["*"], "tools": ["*"], "almostmods": ["*"]},
    "guiTransform": {"translation": {"x": 0, "y": 0, "z": 0}, "rotation": {"x": 34, "y": 32, "z": -163}, "origin": {"x": .21, "y": -.21, "z": .49}, "scale": 1.8},
    "groundTransform": {"translation": {"x": 0, "y": .37, "z": 0}, "rotation": {"x": -93, "y": 0, "z": 0}, "origin": {"x": .5, "y": 0, "z": .43}, "scale": 5},
    "tpHandTransform": {"translation": {"x": -.98, "y": 0, "z": -.85}, "rotation": {"x": -4, "y": 4, "z": 0}, "origin": {"x": .5, "y": 0, "z": .5}, "scale": 1},
    "tpOffHandTransform": {"translation": {"x": -.13, "y": .01, "z": -.01}, "rotation": {"x": -4, "y": 173, "z": 0}, "origin": {"x": .5, "y": 0, "z": .5}, "scale": 1}})
