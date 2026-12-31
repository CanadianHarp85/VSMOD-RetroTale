#!/usr/bin/env python3
"""Generates Molten Tempest and the Bolt of Lightning. Run from the repo root: python3 tools/gen_tempest.py"""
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


r = random.Random(60)
S = 32
# Storm-blue metal with pale veins that wrap around the edges of the texture.
veins = set()
for _ in range(5):
    x, y = r.randrange(S), r.randrange(S)
    for _ in range(26):
        veins.add((x % S, y % S))
        x += r.choice((1, 1, 0)); y += r.choice((-1, 0, 1))


def tempest(x, y):
    if (x, y) in veins: return (188, 244, 255)
    near = any(((x + a) % S, (y + b) % S) in veins for a in (-1, 0, 1) for b in (-1, 0, 1))
    v = r.uniform(-9, 9) + 10 * math.sin((x + 2 * y) * math.pi / 16)
    return (92 + v, 150 + v, 206 + v) if near else (52 + v, 74 + v, 134 + v)


# The game looks for molten and worked metal in its own texture folder, by the metal's name.
picture("block/metal/ingot/moltentempest.png", S, tempest, "assets/game/textures/")
picture("textures/item/bolt.png", 16, lambda x, y: (lambda v: (214 + v, 240 + v / 2, 255))(r.uniform(-26, 16)))
picture("textures/item/bolt-core.png", 16, lambda x, y: (lambda v: (96 + v, 176 + v, 255))(r.uniform(-24, 24)))
picture("textures/item/bolt-grip.png", 16, lambda x, y: (lambda v: (206 + v, 158 + v, 62 + v))(r.uniform(-12, 12) - (46 if (x + y) % 4 == 0 else 0)))

tab = {"general": ["*"], "items": ["*"], "almostmods": ["*"]}
ingot = "game:block/metal/ingot/moltentempest"
tongs = {"tongOpening": "medium",
         "onTongTransform": {"translation": {"x": -.48, "y": -.58, "z": -.45}, "rotation": {"x": 0, "y": 0, "z": 76}, "scale": 1.02},
         "onMetalTongTransform": {"translation": {"x": -1, "y": -.19, "z": -.6}, "rotation": {"x": 0, "y": -1, "z": -10}, "origin": {"x": .5, "y": 0, "z": .5}, "scale": 1}}
dump("itemtypes/moltentempest.json", {
    "code": "ingot", "class": "RetroTaleMoltenTempest", "maxstacksize": 16, "storageFlags": 5,
    "variantgroups": [{"code": "metal", "states": ["moltentempest"]}],
    "behaviors": [{"name": "GroundStorable", "properties": {
        "layout": "Stacking", "placeRemoveSound": "game:sounds/block/ingot", "stackingModel": "game:block/metal/ingotpile",
        "stackingTextures": {"metal": ingot}, "modelItemsToStackSizeRatio": 1, "upSolid": True, "stackingCapacity": 64, "transferQuantity": 1,
        "bulkTransferQuantity": 4, "collisionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": .125, "z2": 1}, "cbScaleYByLayer": .125}}],
    "attributes": {"workableTemperature": 700, "requiresAnvilTier": 3, "displaycaseable": True, "shelvable": True,
                   "onshelfTransform": {"rotation": {"x": 0, "y": 75, "z": 0}}, **tongs},
    "shape": {"base": "game:item/ingot"}, "textures": {"metal": {"base": ingot}}, "materialDensity": 7200, "creativeinventory": tab})
dump("itemtypes/moltentempest-work.json", {
    "code": "workitem", "class": "ItemWorkItem", "maxstacksize": 1, "storageFlags": 5, "materialDensity": 7200,
    "variantgroups": [{"code": "metal", "states": ["moltentempest"]}],
    "texture": {"base": ingot},
    "attributes": {"workableTemperature": 700, "requiresAnvilTier": 3, "baseMaterialDomain": "retrotale", "handbook": {"exclude": True},
                   "onTongTransform": {"translation": {"x": -.9, "y": -.74, "z": -.39}, "rotation": {"x": -102, "y": -109, "z": 16}},
                   "onMetalTongTransform": {"translation": {"x": -1.2, "y": -.74, "z": -.59}, "rotation": {"x": -90, "y": -102, "z": -92},
                                            "origin": {"x": .5, "y": .6, "z": .5}, "scale": .93}}})
# The metal pile is where the game keeps the texture of every metal that can be worked.
dump("patches/moltentempest.json", [{"file": "game:blocktypes/legacy/ingotpile.json", "op": "add", "path": "/textures/moltentempest", "value": {"base": ingot}}])

base = ["__________####",
        "______######__",
        "____######____",
        "__######______",
        "####__________"]
ridge = ["______________",
         "_______####___",
         "_____####_____",
         "___####_______",
         "______________"]
assert sum(row.count("#") for row in base + ridge) <= 42
dump("recipes/smithing/boltoflightning.json", {
    "ingredient": {"type": "item", "code": "retrotale:ingot-moltentempest"}, "pattern": [base, ridge],
    "name": "Bolt of Lightning", "code": "boltoflightning", "output": {"type": "item", "code": "retrotale:boltoflightning"}})

# ---- The bolt. It lies along x like every spear, with the hand between 6 and 13. ----
elements = []


def bar(name, a, b, width, texture, glow, height=None):
    """A straight piece from point a to point b, both (x, z)."""
    height = height or width
    length = math.dist(a, b)
    f = lambda u, v: {"texture": "#" + texture, "uv": [0, 0, round(min(16, u), 2), round(min(16, v), 2)], **({"glow": glow} if glow else {})}
    elements.append({"name": name, "from": [a[0], .75 - height / 2, a[1] - width / 2], "to": [a[0] + length, .75 + height / 2, a[1] + width / 2],
                     "rotationOrigin": [a[0], .75, a[1]], "rotationY": round(-math.degrees(math.atan2(b[1] - a[1], b[0] - a[0])), 2),
                     "faces": {"north": f(length, height), "south": f(length, height), "east": f(width, height), "west": f(width, height),
                               "up": f(length, width), "down": f(length, width)}})


path = [(-17, 8.4), (-10, 7), (-11.6, 10), (-3, 6.6), (-4.2, 9.2), (3, 8), (15, 8), (21.4, 5.9), (20, 9.6), (27.4, 7), (26.4, 9), (32, 8)]
width = [.5, .8, 1.1, 1.2, 1.4, 1.3, 1.5, 1.5, 1.3, 1, .6]
for i, (a, b) in enumerate(zip(path, path[1:])):
    bar(f"bolt{i}", a, b, width[i], "bolt", 200)
    bar(f"core{i}", a, b, width[i] + .5, "core", 120, width[i] * .5)
bar("grip", (4, 8), (14, 8), 1.8, "grip", 0)
bar("ring0", (3.4, 8), (4.4, 8), 2.3, "grip", 0)
bar("ring1", (13.6, 8), (14.6, 8), 2.3, "grip", 0)
textures = {"bolt": "retrotale:item/bolt", "core": "retrotale:item/bolt-core", "grip": "retrotale:item/bolt-grip"}
dump("shapes/item/boltoflightning.json", {"textureWidth": 16, "textureHeight": 16, "textures": textures, "elements": elements})
mount = {"translation": {"x": -.406, "y": .5, "z": .15}, "rotation": {"x": -90, "y": -90, "z": -90}, "origin": {"x": .5, "y": 0, "z": .5}, "scale": .8}
dump("itemtypes/boltoflightning.json", {
    "code": "boltoflightning", "class": "ItemSpear", "tool": "spear", "maxstacksize": 1, "damagedby": ["attacking"], "durability": 500,
    "tags": ["weapon", "weapon-melee", "weapon-spear"],
    "behaviors": [{"name": "GroundStorable", "properties": {
        "layout": "WallHalves", "wallOffY": 3, "ctrlKey": True, "selectionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": .1, "z2": 1},
        "collisionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 0, "y2": 0, "z2": 0}}}, {"name": "Buffable"}, {"name": "AnimationAuthoritative"}],
    "shape": {"base": "retrotale:item/boltoflightning"}, "lightHsv": [36, 2, 9],
    "heldTpIdleAnimation": "spearidle", "heldRightReadyAnimation": "spearidle", "heldTpHitAnimation": "spearhit", "damageType": "PiercingAttack",
    "attackRange": 3.5, "attackpower": 5,
    "attributes": {"damage": 8, "damageTier": 3, "spearEntityCode": "retrotale:boltoflightning", "heldItemPitchFollow": 1, "rangedWeaponsSpeedMul": .5,
                   "groundStorageTransform": {"translation": {"x": -.39, "y": .78, "z": .2}, "rotation": {"x": 16, "y": 1, "z": 90}, "scale": .85},
                   "toolrackTransform": {"rotation": {"x": 90, "y": 1, "z": -1}, "translation": {"x": .31, "y": .04, "z": .7}, "scale": 1.36},
                   "antlerMountable": True, "onAntlerMountTransform": mount},
    "creativeinventory": {"general": ["*"], "items": ["*"], "tools": ["*"], "almostmods": ["*"]},
    "guiTransform": {"rotation": {"x": 33, "y": 0, "z": -127}, "origin": {"x": 1.39, "y": .05, "z": .52}, "scale": 2.26},
    "tpHandTransform": {"translation": {"x": -1.29, "y": .03, "z": -.57}, "rotation": {"x": -90, "y": 0, "z": 0}, "origin": {"x": .6, "y": 0, "z": .5}, "scale": .8}})
physics = {"code": "passivephysics", "groundDragFactor": 1, "airDragFactor": .25, "gravityFactor": .6}
dump("entities/boltoflightning.json", {
    "code": "boltoflightning", "class": "RetroTaleLightningBolt", "tags": ["inanimate", "projectile"], "hitboxSize": {"x": .125, "y": .125},
    "attributes": {"isProjectile": True},
    "client": {"renderer": "Shape", "shape": {"base": "retrotale:item/boltoflightning", "offsetX": -.8125}, "behaviors": [physics, {"code": "interpolateposition"}]},
    "server": {"behaviors": [physics, {"code": "despawn", "minSeconds": 600}, {"code": "entitystatetags"}]}, "sounds": {}})
