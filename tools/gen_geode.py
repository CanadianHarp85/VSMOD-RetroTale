#!/usr/bin/env python3
"""Generates Rik'stenyta's creatures, items and blocks. Run from the repo root: python3 tools/gen_geode.py
Descriptions come from docs/DISC_SPECS.md."""
from creature_lib import *

MINERALS = ["amethyst", "milkyquartz", "olivine", "rosequartz", "smokyquartz"]
STONE = "game:block/stone/rock/basalt1"
wander = lambda speed, pace=1: {"code": "wander", "priority": 1, "movespeed": speed, "animation": "walk", "animationSpeed": pace}
idle = {"code": "idle", "priority": .9, "minduration": 2000, "maxduration": 5000, "mincooldown": 4000, "maxcooldown": 14000, "animation": "idle"}
look = {"code": "lookaround", "priority": .5}


def melee(targets, damage, tier=0, priority=2, cooldown=(900, 1700), length=800, at=380, animation="attack", **more):
    return {"code": "meleeattack", "entityCodes": targets, "priority": priority, "damage": damage, "damageTier": tier, "mincooldown": cooldown[0],
            "maxcooldown": cooldown[1], "attackDurationMs": length, "damagePlayerAtMs": at, "animation": animation, "animationSpeed": 1,
            "sound": "game:creature/drifter-hit", **more}


def seek(targets, speed, reach, priority=1.5, pace=1.6, **more):
    return {"code": "seekentity", "entityCodes": targets, "priority": priority, "movespeed": speed, "seekingRange": reach, "animation": "walk", "animationSpeed": pace, **more}


def eats(prey, damage, speed, reach=14, pace=1.6):
    """Hunts now and then rather than all the time, so a geode keeps its prey."""
    return [melee(prey, damage, 1, 1.45), seek(prey, speed, reach, 1.4, pace, mincooldown=40000, maxcooldown=110000, initialMinCoolDown=10000, initialMaxCoolDown=60000)]


STONY = {"hurt": "game:block/rock-hit-pickaxe", "death": "game:block/rock-break-pickaxe"}
GLASSY = {"hurt": "game:block/glass", "death": "game:block/glass"}

# ================================================================ glowing crystals
TURNS = {"up": {}, "down": {"rotateX": 180}, "north": {"rotateX": 90, "rotateZ": 180}, "east": {"rotateX": 90, "rotateZ": 270}, "south": {"rotateX": 90}, "west": {"rotateX": 90, "rotateZ": 90}}
hues = {"amethyst": [46, 4, 11], "milkyquartz": [0, 0, 10], "olivine": [18, 5, 10], "rosequartz": [54, 4, 11], "smokyquartz": [5, 4, 9]}
dump({"code": "glowcrystal", "variantgroups": [{"code": "type", "states": MINERALS}, {"code": "position", "states": list(TURNS)}], "behaviors": [{"name": "OmniAttachable", "properties": {"facingCode": "position"}}], "creativeinventory": {"almostmods": ["*-up"]},
      "blockmaterial": "Stone", "drawtype": "JSON", "shapeByType": {"*-" + k: {"base": "game:block/stone/mineral/cluster1", **v} for k, v in TURNS.items()}, "lightAbsorption": 0, "replaceable": 90, "resistance": 2,
      "requiredMiningTier": 2, "sideOpaque": {"all": False}, "sideSolid": {"all": False}, "sideAo": {"all": False}, "vertexFlags": {"glowLevel": 120},
      "collisionSelectionBoxByType": {
          "*-up": {"x1": .125, "y1": 0, "z1": .125, "x2": .875, "y2": .5, "z2": .875}, "*-down": {"x1": .125, "y1": .5, "z1": .125, "x2": .875, "y2": 1, "z2": .875},
          **{"*-" + k: {"x1": .6, "y1": .125, "z1": .125, "x2": 1, "y2": .875, "z2": .875, "rotateY": v} for k, v in (("west", 0), ("north", 270), ("east", 180), ("south", 90))}},
      "drops": [{"type": "block", "code": "glowcrystal-{type}-up"}],
      "sounds": {"walk": "game:walk/stone", "byTool": {"Pickaxe": {"hit": "game:block/rock-hit-pickaxe", "break": "game:block/rock-break-pickaxe"}}},
      "lightHsvByType": {f"*-{m}-*": v for m, v in hues.items()},
      "texturesByType": {f"*-{m}-*": {"material": {"base": "game:block/stone/mineral/" + m}, "material-top": {"base": "game:block/stone/mineral/" + (m if m in ("amethyst", "smokyquartz") else m + "-top")}} for m in MINERALS}},
     "blocktypes", "glowcrystal.json")

# ================================================================ Viore and the Crysomar
def crystal(base, light, dark):
    def f(im, r):
        for y in range(16):
            for x in range(16):
                k = (x * 2 + y) % 11
                c = light if k < 2 else dark if k > 8 else base
                n = r.randint(-6, 6)
                px(im, [(x, y)], [max(0, min(255, v + n)) for v in c])
    return f


tex("viore", (0, 0, 0), 0, 71, crystal((176, 120, 226), (232, 206, 255), (124, 74, 184)))
tex("viore-core", (0, 0, 0), 0, 72, crystal((214, 168, 250), (250, 240, 255), (170, 116, 224)))


def viore_face(im, r):
    crystal((214, 168, 250), (232, 206, 255), (190, 140, 236))(im, r)
    for x in (4, 10):
        px(im, [(x, 7), (x + 1, 7), (x, 8), (x + 1, 8), (x, 9), (x + 1, 9)], (34, 14, 52))
        px(im, [(x, 7)], (255, 255, 255))
    px(im, [(7, 11), (8, 11)], (80, 40, 110))


tex("viore-face", (0, 0, 0), 0, 73, viore_face)
spike = lambda name, x, z, w, h, rx, rz, t="shard", y=.4, kids=None: el(name, [x, y, z], [w, h, w], t, pivot=[w / 2, 0, w / 2], rot=(rx, 0, rz), glow=70, kids=kids)
viore = el("body", [6, 1, 6], [4, 5, 4], "core", front="face", glow=60, kids=[
    el("top", [.6, 5, .6], [2.8, 2.4, 2.8], "core", glow=70, kids=[el("tip", [.7, 2.4, .7], [1.4, 1.6, 1.4], "shard", glow=90)]),
    spike("shardA", 2.8, -.7, 1.6, 5, -22, -14), spike("shardB", 2.8, 3.1, 1.6, 4.2, 24, -12), spike("shardC", .4, 3.4, 1.3, 3, 32, 14), spike("shardD", .4, -.9, 1.3, 3.4, -30, 12),
    el("footR", [1, -1, .3], [1.6, 1.3, 1.2], "shard"), el("footL", [1, -1, 2.5], [1.6, 1.3, 1.2], "shard")])
shape("viore", {"core": "viore-core", "shard": "viore", "face": "viore-face"}, viore, [
    anim("idle", 60, [(0, {"body": key(oy=0, rx=-2)}), (30, {"body": key(oy=.25, rx=2)})]),
    anim("walk", 16, [(0, {"body": key(oy=0, rz=6), "footR": key(ox=-.5), "footL": key(ox=.5)}), (4, {"body": key(oy=1.4, rz=0), "footR": key(ox=0), "footL": key(ox=0)}),
                      (8, {"body": key(oy=0, rz=-6), "footR": key(ox=.5), "footL": key(ox=-.5)}), (12, {"body": key(oy=1.4, rz=0), "footR": key(ox=0), "footL": key(ox=0)})]),
    anim("die", 14, [(0, {"body": key(rz=0, oy=0)}), (13, {"body": key(rz=82, oy=1)})], "Hold")], (2, 2, 2))
creature("viore", (.4, .6), .4, 3, [
    {"code": "fleeentity", "entityCodes": ["gelorid", "orelet-*", "geomonger", "crysomar"], "priority": 2, "movespeed": .022, "seekingRange": 5, "fleeingDistance": 10, "animation": "walk", "animationSpeed": 2},
    wander(.009), idle, look], [item_drop("game:clearquartz")], "RetroTaleViore", weight=4, sounds=GLASSY, decay=2)
spawner("viore", "retrotale:entity/creature/viore-face")
item("viore", "retrotale:entity/creature/viore-face", 16, shape={"base": "retrotale:entity/creature/viore"},
     behaviors=[{"name": "Throwable", "properties": {"damage": 2, "thrownProjectileCode": "retrotale:thrownviore", "damageType": "PiercingAttack", "randomThrowYaw": True}}],
     guiTransform={"translation": {"x": 0, "y": 0, "z": 0}, "rotation": {"x": 160, "y": 62, "z": 0}, "origin": {"x": .5, "y": .3, "z": .5}, "scale": 3},
     fpHandTransform={"translation": {"x": 0, "y": 0, "z": 0}, "scale": 1.6}, tpHandTransform={"translation": {"x": -.6, "y": -.2, "z": -.5}, "rotation": {"x": 0, "y": 0, "z": 0}, "scale": .9},
     groundTransform={"translation": {"x": 0, "y": 0, "z": 0}, "origin": {"x": .5, "y": 0, "z": .5}, "scale": 2.5})
dump({"code": "thrownviore", "class": "RetroTaleThrownViore", "tags": ["inanimate", "projectile"],
      "attributes": {"isProjectile": True, "physics": {"groundDragFactor": 1, "airDragFactor": .25}}, "hitboxSize": {"x": .25, "y": .3},
      "client": {"renderer": "Shape", "shape": {"base": "retrotale:entity/creature/viore"}, "size": 1, "behaviors": [{"code": "passivephysics"}, {"code": "interpolateposition"}]},
      "server": {"behaviors": [{"code": "passivephysics"}, {"code": "despawn", "minSeconds": 60}]}, "sounds": {}}, "entities", "creature", "thrownviore.json")


def crysomar_face(im, r):
    crystal((150, 92, 210), (206, 160, 246), (104, 56, 164))(im, r)
    for i in range(5):
        px(im, [(2 + i, 4 + i // 2), (13 - i, 4 + i // 2)], (30, 8, 46))
    for x in (3, 4, 5, 10, 11, 12):
        px(im, [(x, 7), (x, 8)], (255, 236, 130))
    px(im, [(5, 8), (10, 8)], (255, 120, 60))
    for x in range(4, 12):
        px(im, [(x, 12), (x, 13)], (30, 8, 46))
    px(im, [(x, 12) for x in (5, 7, 9, 11)] + [(x, 13) for x in (4, 6, 8, 10)], (240, 226, 255))


tex("crysomar-face", (0, 0, 0), 0, 74, crysomar_face)
tex("crysomar", (0, 0, 0), 0, 75, crystal((132, 78, 194), (196, 148, 240), (86, 44, 146)))
big = lambda name, x, y, z, w, h, rx, rz, kids=None, t="shard": el(name, [x, y, z], [w, h, w], t, pivot=[w / 2, 0, w / 2], rot=(rx, 0, rz), glow=50, kids=kids)
arm = lambda side, z, s: el("arm" + side, [9, 32, z], [12, 12, 12], "core", pivot=[6, 8, 12 if s < 0 else 0], glow=40, kids=[
    el("fore" + side, [1, -20, 1 + s * 5], [10, 22, 10], "shard", pivot=[5, 21, 5], glow=40, kids=[
        el("fist" + side, [-3, -9, -3], [16, 12, 16], "core", glow=40, kids=[
            big("knuckle" + side + "A", -1, 1, 2, 4, 10, 0, 62), big("knuckle" + side + "B", -1, 1, 9, 4, 10, 0, 58)])]),
    big("pauldron" + side + "A", 2, 9, 3, 6, 18, s * 26, 4), big("pauldron" + side + "B", 7, 8, 5, 4, 12, s * 40, -18)])
crys = el("body", [-7, 16, -7], [30, 40, 30], "core", front="face", pivot=[15, 0, 15], glow=40, kids=[
    el("crown", [4, 39, 4], [22, 12, 22], "core", glow=40, kids=[
        el("peak", [5, 11, 5], [12, 16, 12], "shard", glow=60, kids=[el("tip", [3, 15, 3], [6, 12, 6], "shard", glow=90)]),
        big("spireA", -1, 6, -1, 7, 24, -20, 12), big("spireB", -1, 6, 16, 7, 20, 22, 14), big("spireC", 15, 5, 16, 7, 26, 18, -22), big("spireD", 15, 5, -1, 7, 18, -24, -20)]),
    arm("R", -11, -1), arm("L", 29, 1),
    big("backA", 24, 14, 4, 8, 30, -14, -42), big("backB", 24, 20, 17, 7, 26, 16, -46), big("backC", 24, 4, 11, 7, 22, 0, -58),
    el("legR", [8, -16, 1], [14, 17, 12], "shard", pivot=[7, 17, 6], glow=30, kids=[big("toeR", -4, 0, 3, 6, 8, 0, 24)]),
    el("legL", [8, -16, 17], [14, 17, 12], "shard", pivot=[7, 17, 6], glow=30, kids=[big("toeL", -4, 0, 3, 6, 8, 0, 24)])])
shape("crysomar", {"core": "crysomar", "shard": "viore", "face": "crysomar-face"}, crys, [
    anim("idle", 80, [(0, {"body": key(oy=0), "armR": key(rx=2), "armL": key(rx=-2)}), (40, {"body": key(oy=.8), "armR": key(rx=5), "armL": key(rx=-5)})]),
    anim("walk", 36, [(0, {"legR": key(rz=24), "legL": key(rz=-24), "body": key(rx=4), "armR": key(rz=-20), "armL": key(rz=20)}),
                      (18, {"legR": key(rz=-24), "legL": key(rz=24), "body": key(rx=-4), "armR": key(rz=20), "armL": key(rz=-20)})]),
    anim("attack", 34, [(0, {"armR": key(rz=0), "armL": key(rz=0), "body": key(rz=0)}), (13, {"armR": key(rz=-150), "armL": key(rz=-150), "body": key(rz=-10)}),
                        (19, {"armR": key(rz=-38), "armL": key(rz=-38), "body": key(rz=16)}), (33, {"armR": key(rz=0), "armL": key(rz=0), "body": key(rz=0)})], "Stop"),
    anim("line", 30, [(0, {"armR": key(rz=0), "body": key(ry=0, rz=0)}), (9, {"armR": key(rz=-110), "body": key(ry=14, rz=-6)}),
                      (14, {"armR": key(rz=-50), "body": key(ry=-10, rz=18)}), (29, {"armR": key(rz=0), "body": key(ry=0, rz=0)})], "Stop"),
    anim("die", 40, [(0, {"body": key(rz=0, oy=0)}), (14, {"body": key(rz=-14, oy=-2)}), (39, {"body": key(rz=86, oy=2)})], "Hold")], (15, 20, 15))
creature("crysomar", (2.6, 5.2), 3.4, 350, [
    melee(["player"], 12, 3, 3, (1400, 2600), 1150, 640, minDist=3.2, minVerDist=3, knockbackStrength=2),
    seek(["player"], .028, 60, 2, 1.3, maxFollowTime=600), wander(.014), idle, look],
    [item_drop("retrotale:crystalline-factor")], "RetroTaleCrysomar", [clip("attack", 12), clip("line", 12)], weight=1200, step=2.1, decay=24, sounds=GLASSY, despawn=False)
spawner("crysomar", "retrotale:entity/creature/crysomar-face")

growth = el("root", [6.5, -.5, 6.5], [3, 8, 3], "shard", glow=200, kids=[
    el("spire", [.4, 7.5, .4], [2.2, 6, 2.2], "core", glow=230, kids=[el("tip", [.5, 6, .5], [1.2, 3, 1.2], "core", glow=255)]),
    spike("a", 2, -1.4, 2.4, 9, -24, -18, "shard", .2), spike("b", 2, 2.2, 2.2, 7, 26, -20, "shard", .2), spike("c", -1.6, 2.2, 2.2, 8, 24, 22, "shard", .2), spike("d", -1.4, -1.6, 2, 6, -28, 24, "shard", .2)])
for e in [growth, growth["children"][0], growth["children"][0]["children"][0], *growth["children"][1:]]:
    for face in e["faces"].values():
        face["glow"] = 200
shape("crystalgrowth", {"core": "viore-core", "shard": "viore"}, growth, [
    anim("idle", 200, [(0, {"root": key(oy=-15)}), (5, {"root": key(oy=0)}), (112, {"root": key(oy=0)}), (122, {"root": key(oy=-16)}), (199, {"root": key(oy=-16)})], "Hold")], (1.5, 3, 1.5))
dump({"code": "crystalgrowth", "class": "RetroTaleCrystalGrowth", "tags": ["inanimate"], "hitboxSize": {"x": 1, "y": 1.1},
      "client": {"renderer": "Shape", "shape": {"base": "retrotale:entity/creature/crystalgrowth"}, "size": 1, "behaviors": [], "animations": [clip("idle", triggeredBy={"defaultAnim": True})]},
      "server": {"behaviors": []}, "sounds": {}}, "entities", "creature", "crystalgrowth.json")

# ================================================================ Gelorid
def slime(base, light):
    def f(im, r):
        for _ in range(9):
            x, y = r.randrange(16), r.randrange(16)
            px(im, [(x, y), ((x + 1) % 16, y), (x, (y + 1) % 16)], light)
        for _ in range(16):
            px(im, [(r.randrange(16), r.randrange(16))], [int(v * .72) for v in base])
    return f


tex("gelorid", (84, 158, 62), 9, 81, slime((84, 158, 62), (172, 226, 120)))
tex("gelorid-deep", (52, 116, 48), 8, 82, slime((52, 116, 48), (112, 178, 84)))
gel = el("pool", [0, 0, 1], [16, 1.6, 14], "deep", pivot=[8, 0, 7], kids=[
    el("rimA", [-2, 0, 2], [3, 1.1, 9], "deep"), el("rimB", [15, 0, 3], [3, 1, 8], "deep"), el("rimC", [3, 0, -2.5], [9, 1.2, 3], "deep"), el("rimD", [4, 0, 13.5], [8, 1, 3], "deep"),
    el("dome", [2, 1.4, 2], [11.5, 1.6, 10], "slime", pivot=[5.7, 0, 5], kids=[
        el("hump", [1.4, 1.4, 2], [7, 1.8, 6], "slime", pivot=[3.5, 0, 3]),
        el("blobA", [8.4, 1.2, 1], [2.2, 1.3, 2.2], "slime"), el("blobB", [.6, 1.2, 7.4], [1.6, 1, 1.6], "slime")])])
shape("gelorid", {"slime": "gelorid", "deep": "gelorid-deep"}, gel, [
    anim("idle", 70, [(0, {"dome": key(oy=0), "hump": key(ox=-.5, oy=0)}), (35, {"dome": key(oy=-.5), "hump": key(ox=.8, oy=-.4)})]),
    anim("walk", 40, [(0, {"dome": key(ox=1.4), "hump": key(ox=1.6), "rimA": key(ox=1.4), "rimB": key(ox=-1.4)}), (20, {"dome": key(ox=-1.6), "hump": key(ox=-1.4), "rimA": key(ox=-1.4), "rimB": key(ox=.8)})]),
    anim("attack", 22, [(0, {"dome": key(oy=0, ox=0), "hump": key(oy=0)}), (9, {"dome": key(oy=1, ox=-1.4), "hump": key(oy=1.6)}), (21, {"dome": key(oy=0, ox=0), "hump": key(oy=0)})], "Stop"),
    anim("die", 24, [(0, {"dome": key(oy=0), "hump": key(oy=0)}), (23, {"dome": key(oy=-1.5), "hump": key(oy=-1.7)})], "Hold")], (8, 1, 7))
creature("gelorid", (1, .32), .25, 18, [melee(["player"], 2, 0, 2, (1300, 2200), minVerDist=1), seek(["player"], .011, 11, pace=1.4), *eats(["viore"], 3, .014),
                                         wander(.006), idle, look],
         [item_drop("retrotale:green-ooze")], clips=[clip("attack", 10)], weight=25, step=1.1, sounds={"hurt": "game:player/messycraft", "death": "game:player/messycraft"},
         attributes={"retrotaleDiet": ["viore"]})
spawner("gelorid", "retrotale:entity/creature/gelorid")
item("green-ooze", "retrotale:item/creature/green-ooze")


def blob(base, light, dark):
    def f(im, r):
        for y in range(16):
            for x in range(16):
                d = math.hypot((x - 7.5) / 1.08, (y - 8.8) / .82) + .7 * math.sin(math.atan2(y - 8.8, x - 7.5) * 5)
                if d > 7: im.putpixel((x, y), (0, 0, 0, 0))
                else: px(im, [(x, y)], [max(0, min(255, v + r.randint(-6, 6))) for v in (dark if d > 5.7 else light if (x, y) in ((5, 6), (6, 5), (5, 5)) or r.random() < .06 else base)])
    return f


tex("green-ooze", (0, 0, 0), 0, 83, blob((86, 164, 64), (190, 240, 140), (44, 100, 40)), kind="item")
tex("dirty-slime", (0, 0, 0), 0, 84, blob((74, 84, 44), (156, 190, 96), (30, 34, 24)), kind="item")
item("dirty-slime", attributes={"foodTags": ["retrotale-slime"]}, **{"class": "RetroTaleDirtySlime"},
     nutritionProps={"satiety": 40, "health": -2, "foodcategory": "NoNutrition"})
dump({"ingredientPattern": "GB", "width": 2, "height": 1, "shapeless": True, "ingredients": {"G": {"type": "item", "code": "retrotale:green-ooze"}, "B": {"type": "item", "code": "retrotale:black-ooze"}},
      "output": {"type": "item", "code": "retrotale:dirty-slime", "quantity": 1}}, "recipes", "grid", "dirty-slime.json")

# ================================================================ Orelets
tex("orelet-skin", (196, 120, 84), 11, 91, streaks([(222, 152, 110), (160, 92, 66)], 9, 4, 0))


def orelet_face(im, r):
    streaks([(222, 152, 110), (160, 92, 66)], 6, 4, 0)(im, r)
    px(im, [(6, 11), (7, 12), (8, 12), (9, 11)], (90, 44, 34))


tex("orelet-face", (196, 120, 84), 9, 92, orelet_face)
tex("orelet-eye", (18, 12, 16), 0, 93, lambda im, r: px(im, [(4, 4), (5, 4), (4, 5)], (255, 255, 255)))


def crab_leg(name, x, z, s, ry):
    return el(name, [x, 1.6, z], [1, 1, 3.2], "skin", pivot=[.5, .5, 0 if s > 0 else 3.2], rot=(0, ry, 0), kids=[
        el(name + "tip", [.1, -1.6, 2.6 if s > 0 else -.2], [.8, 2.2, .8], "skin")])


ore = el("body", [4.4, .6, 5], [6.4, 2.6, 6], "skin", front="face", pivot=[3.2, 0, 3], kids=[
    el("shell", [.8, 1.4, -1.4], [8.4, 6, 8.8], "rock", pivot=[4.2, 0, 4.4], rot=(0, 9, -6), kids=[
        el("lump", [1.2, 5.6, 1.4], [5.6, 2.4, 5.4], "rock", rot=(0, 24, 0)), el("spur", [6.4, 1, 1.4], [3, 3.6, 4.4], "rock", rot=(0, -14, 0)), el("knob", [1, 1.2, 7.6], [4, 3.2, 2], "rock")]),
    el("stalkR", [-.4, 2.2, 1.4], [.7, 2, .7], "skin", rot=(0, 0, 14), kids=[el("eyeR", [-.3, 1.8, -.25], [1.2, 1.2, 1.2], "eye")]),
    el("stalkL", [-.4, 2.2, 3.9], [.7, 2, .7], "skin", rot=(0, 0, 14), kids=[el("eyeL", [-.3, 1.8, -.25], [1.2, 1.2, 1.2], "eye")]),
    el("clawR", [-3, .2, -1.2], [3.6, 1.7, 1.7], "skin", pivot=[3.6, .8, .8], rot=(0, -16, 0), kids=[el("pinchR", [-1.6, .9, -.1], [2, .8, 1.2], "skin")]),
    el("clawL", [-3.4, .2, 5.2], [4, 2.1, 2.1], "skin", pivot=[4, 1, 1], rot=(0, 16, 0), kids=[el("pinchL", [-2, 1.1, .1], [2.4, 1, 1.5], "skin")]),
    *[crab_leg(f"leg{n}{i}", 1 + i * 1.7, -3 if s < 0 else 5.8, s, (i - 1) * -14 * s) for n, s in (("R", -1), ("L", 1)) for i in range(3)]])
scuttle = lambda s: {f"leg{n}{i}": key(ry=s * (1 if (i + (n == "L")) % 2 else -1) * 22, rx=0) for n in "RL" for i in range(3)} | {"body": key(rx=s * 2.5)}
shape("orelet", {"skin": "orelet-skin", "face": "orelet-face", "eye": "orelet-eye", "rock": STONE}, ore, [
    anim("idle", 70, [(0, {"stalkR": key(rz=-4), "stalkL": key(rz=5), "clawL": key(rz=0)}), (35, {"stalkR": key(rz=6), "stalkL": key(rz=-4), "clawL": key(rz=-10)})]),
    anim("walk", 10, [(0, scuttle(1)), (5, scuttle(-1))]),
    anim("attack", 18, [(0, {"clawR": key(ry=0), "clawL": key(ry=0)}), (6, {"clawR": key(ry=26), "clawL": key(ry=-26)}), (10, {"clawR": key(ry=-14), "clawL": key(ry=14)}), (17, {"clawR": key(ry=0), "clawL": key(ry=0)})], "Stop"),
    anim("die", 18, [(0, {"body": key(rx=0, oy=0)}), (17, {"body": key(rx=170, oy=6)})], "Hold")], (3, 2, 3))
for m in ("nativecopper", "cassiterite", "bismuthinite", "limonite", "quartz_nativegold", "quartz_nativesilver"):
    code = "orelet-" + m
    creature(code, (.6, .62), .35, 15, [*eats(["viore"], 2, .02), wander(.011), idle, look], [item_drop(f"game:ore-medium-{m}-basalt", .25)],
             "RetroTaleOrelet", [clip("attack", 10)], weight=12, model="orelet", sounds=STONY, attributes={"retrotaleDiet": ["viore"]})
    f = path("entities", "creature", code + ".json")
    d = json.load(open(f))
    d["client"]["textures"] = {"rock": {"base": STONE, "overlays": [f"game:block/stone/ore/{m}1"]}}
    json.dump(d, open(f, "w"), indent=1)
    dump({"code": "creature-" + code, "class": "ItemCreature", "maxstacksize": 64, "texture": {"base": STONE, "overlays": [f"game:block/stone/ore/{m}1"]},
          "creativeinventory": {"creatures": ["*"], "almostmods": ["*"]}}, "itemtypes", "creature", "creature-" + code + ".json")

# ================================================================ Geomonger: 5 wide, 3 deep, 3 tall
def eyes(im, r):
    for x in (3, 4, 11, 12):
        px(im, [(x, 6), (x, 7), (x, 8)], (255, 158, 40))
    px(im, [(4, 7), (11, 7)], (255, 230, 150))
    for x in range(4, 12):
        px(im, [(x, 12), (x, 13 - (x % 3 == 0))], (14, 12, 16))


tex("geomonger", (66, 64, 70), 10, 95, streaks([(88, 84, 90), (48, 46, 54)], 12, 5, 0))
tex("geomonger-face", (66, 64, 70), 8, 96, eyes)
R = random.Random(12)
rock = lambda name, x, y, z, w, h, d, t="stone", tilt=6, kids=None, front=None: el(name, [x, y, z], [w, h, d], t, kids=kids, front=front, glow=0,
                                                                                  rot=(R.uniform(-tilt, tilt), R.uniform(-tilt, tilt), R.uniform(-tilt, tilt)))
geo = el("core", [-10, 3, -24], [34, 36, 64], "stone", pivot=[17, 0, 32], kids=[
    rock("base1", -5, -3, -7, 22, 15, 22, "rock"), rock("base2", 14, -3, -8, 22, 14, 24), rock("base3", -4, -3, 48, 24, 14, 24), rock("base4", 16, -3, 46, 21, 16, 25, "rock"),
    rock("base5", -6, -3, 18, 20, 11, 26, "copper"), rock("base6", 20, -3, 20, 20, 13, 26),
    rock("mid1", -6, 13, -5, 20, 16, 18, "gold"), rock("mid2", -5, 12, 50, 19, 15, 19, "copper"), rock("mid3", 22, 12, 6, 17, 18, 24, "rock"), rock("mid4", 22, 12, 34, 17, 17, 24, "tin"),
    el("face", [-7, 12, 19], [16, 20, 26], "stone", front="face", pivot=[8, 0, 13], kids=[
        rock("brow", -3, 17, 1, 10, 6, 24, "rock", 3), rock("chin", -3, -3, 5, 8, 5, 16, "stone", 3)]),
    rock("top1", 2, 32, 2, 24, 9, 22, "tin"), rock("top2", 0, 31, 40, 26, 10, 21, "rock"), rock("top3", 5, 34, 22, 22, 10, 20, "gold"),
    el("armR", [-4, 14, -11], [22, 16, 14], "stone", pivot=[11, 12, 14], kids=[rock("handR", -5, -11, -2, 18, 14, 14, "rock", 5)]),
    el("armL", [-4, 14, 61], [22, 16, 14], "stone", pivot=[11, 12, 0], kids=[rock("handL", -5, -11, 2, 18, 14, 14, "copper", 5)])])
shape("geomonger", {"stone": "geomonger", "face": "geomonger-face", "rock": STONE, "copper": STONE, "gold": STONE, "tin": STONE}, geo, [
    anim("idle", 100, [(0, {"core": key(rx=-.6), "top3": key(oy=0), "armR": key(rx=0), "armL": key(rx=0)}), (50, {"core": key(rx=.6), "top3": key(oy=.8), "armR": key(rx=3), "armL": key(rx=-3)})]),
    anim("walk", 70, [(0, {"core": key(rx=2.2), "armR": key(rz=9), "armL": key(rz=-9)}), (35, {"core": key(rx=-2.2), "armR": key(rz=-9), "armL": key(rz=9)})]),
    anim("attack", 34, [(0, {"armR": key(rz=0), "armL": key(rz=0), "top3": key(oy=0)}), (22, {"armR": key(rz=-64), "armL": key(rz=-64), "top3": key(oy=3)}),
                        (27, {"armR": key(rz=18), "armL": key(rz=18), "top3": key(oy=0)}), (33, {"armR": key(rz=0), "armL": key(rz=0), "top3": key(oy=0)})], "Stop"),
    anim("heave", 62, [(0, {"armR": key(rz=0), "armL": key(rz=0), "core": key(rz=0), "top3": key(oy=0)}), (46, {"armR": key(rz=-118), "armL": key(rz=-118), "core": key(rz=-7), "top3": key(oy=6)}),
                       (54, {"armR": key(rz=26), "armL": key(rz=26), "core": key(rz=8), "top3": key(oy=0)}), (61, {"armR": key(rz=0), "armL": key(rz=0), "core": key(rz=0), "top3": key(oy=0)})], "Stop"),
    anim("die", 50, [(0, {"core": key(oy=0), "armR": key(rx=0), "armL": key(rx=0), "top1": key(oy=0), "top2": key(oy=0), "top3": key(oy=0)}),
                     (30, {"core": key(oy=-14), "armR": key(rx=-40), "armL": key(rx=40), "top1": key(oy=-6, oz=-12), "top2": key(oy=-6, oz=14), "top3": key(oy=-8, ox=-10)}),
                     (49, {"core": key(oy=-19), "armR": key(rx=-52), "armL": key(rx=52), "top1": key(oy=-10, oz=-18), "top2": key(oy=-10, oz=20), "top3": key(oy=-12, ox=-18)})], "Hold")], (17, 18, 32))
creature("geomonger", (3.6, 3), 1.9, 300, [wander(.003, .8), idle, look],
         [item_drop("game:stone-basalt", 12, 4), item_drop("game:stone-obsidian", 6, 3), item_drop("game:ore-medium-nativecopper-basalt", 4, 2), item_drop("game:ore-medium-cassiterite-basalt", 3, 2),
          item_drop("game:ore-medium-quartz_nativegold-basalt", 1.5, 1)],
         "RetroTaleGeomonger", [clip("attack", 12), clip("heave", 12)], weight=4000, step=1.1, sounds=STONY, attributes={"retrotaleDiet": ["gelorid", "orelet-*"]}, decay=24)
f = path("entities", "creature", "geomonger.json")
d = json.load(open(f))
d["client"]["textures"] = {k: {"base": STONE, "overlays": [f"game:block/stone/ore/{o}1"]} for k, o in (("copper", "nativecopper"), ("gold", "quartz_nativegold"), ("tin", "cassiterite"))}
json.dump(d, open(f, "w"), indent=1)
spawner("geomonger", "retrotale:entity/creature/geomonger-face")
ball = el("boulder", [1, 0, 1], [14, 14, 14], "rock", pivot=[7, 7, 7], kids=[el("a", [-2, 3, 2], [18, 8, 10], "stone", rot=(0, 12, 0)), el("b", [3, -1.6, 2], [8, 17, 10], "stone", rot=(8, 0, 0)), el("c", [2, 3, -2], [10, 8, 18], "rock", rot=(0, -9, 0))])
shape("geoboulder", {"stone": "geomonger", "rock": STONE}, ball, [])
dump({"code": "geoboulder", "class": "EntityThrownStone", "tags": ["inanimate", "projectile"],
      "attributes": {"isProjectile": True, "physics": {"groundDragFactor": 1, "airDragFactor": .2}}, "hitboxSize": {"x": .9, "y": .9},
      "client": {"renderer": "Shape", "shape": {"base": "retrotale:entity/creature/geoboulder"}, "size": 1, "behaviors": [{"code": "passivephysics"}, {"code": "interpolateposition"}]},
      "server": {"behaviors": [{"code": "passivephysics"}, {"code": "despawn", "minSeconds": 60}]}, "sounds": {}}, "entities", "creature", "geoboulder.json")

# ================================================================ Crystalline Factor
def gem(im, r):
    for y in range(16):
        for x in range(16):
            d = abs(x - 7.5) * 1.25 + abs(y - 7.5) * .95
            if d > 7.6: im.putpixel((x, y), (0, 0, 0, 0)); continue
            c = (96, 48, 156) if d > 6.4 else (246, 236, 255) if x == 7 or (x + y) % 7 == 0 and d < 4 else (204, 158, 250) if x < 8 else (152, 96, 214)
            px(im, [(x, y)], [max(0, min(255, v + r.randint(-5, 5))) for v in c])


tex("crystalline-factor", (0, 0, 0), 0, 97, gem, kind="item")
item("crystalline-factor", stack=1, attributes={"hephtechFactor": "crystalline", "hephtechFactorText": "retrotale:factor-crystalline"})
