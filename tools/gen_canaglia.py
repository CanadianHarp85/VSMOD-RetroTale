#!/usr/bin/env python3
"""Generates Canaglia's Embergloss and magma block. Run from the repo root: python3 tools/gen_canaglia.py
Descriptions come from docs/DISC_SPECS.md."""
from creature_lib import *

RUST = ["drifter-*", "shiver-*", "bowtorn-*", "bell-*", "locust-*", "eidolon*", "bulk", "tungster"]
FOES = ["player", "seraph-survivor", "evergrowth-seraph", "valkoyev*", "archvalkoyev*", "resolute-valkoyev*"] + RUST


def embers(base, cracks, count, hot=(255, 196, 84), warm=(238, 104, 24)):
    """Charred skin split by glowing cracks."""
    def f(im, r):
        for _ in range(26):
            px(im, [(r.randrange(16), r.randrange(16))], [int(v * r.uniform(.5, .8)) for v in base])
        for _ in range(count):
            x, y = r.randrange(16), r.randrange(16)
            for i in range(cracks):
                px(im, [(x % 16, y % 16)], hot if i in (1, 2) else warm)
                x, y = x + r.choice((-1, 0, 1)), y + r.choice((0, 1, 1))
    return f


tex("ember-skin", (40, 34, 34), 8, 201, embers((40, 34, 34), 5, 3))
tex("ember-cloth", (26, 22, 24), 6, 202, embers((26, 22, 24), 4, 2))
tex("ember-hot", (226, 96, 22), 16, 203, specks((255, 214, 110), 40))


def face(im, r):
    embers((40, 34, 34), 4, 2)(im, r)
    for x in (3, 4, 5, 10, 11, 12):
        px(im, [(x, 7), (x, 8)], (255, 140, 24))
    px(im, [(4, 7), (11, 7)], (255, 232, 140))
    px(im, [(x, 5) for x in (3, 4, 5, 6, 9, 10, 11, 12)] + [(6, 6), (9, 6)], (14, 10, 12))
    px(im, [(x, 12) for x in range(5, 11)], (255, 120, 20))
    px(im, [(x, 11) for x in (6, 8, 10)] + [(x, 13) for x in (5, 7, 9)], (14, 10, 12))


tex("ember-face", (40, 34, 34), 8, 204, face)
seam = lambda name, x, y, z, w, h, d: el(name, [x, y, z], [w, h, d], "hot", glow=200)


def arm(side, z, s):
    return el("arm" + side, [1, .5, z], [4, 11.5, 4], "skin", pivot=[2, 10.5, 2], kids=[
        seam("seamArm" + side, -.15, 3, 1.4, .5, 5, .6),
        el("fore" + side, [.2, -10.5, .2], [3.6, 11, 3.6], "skin", pivot=[1.8, 10.6, 1.8], rot=(0, 0, -8), kids=[
            el("hand" + side, [-.1, -2.8, 0], [3.7, 3.2, 3.6], "cloth", kids=[seam("palm" + side, -.2, .4, .8, .5, 1.6, 2)]),
            seam("vein" + side, 1.2, 1.5, -.15 if s < 0 else 3.3, .7, 6, .5)])])


def leg(side, z):
    return el("leg" + side, [.4, -11.5, z], [4.4, 12.4, 4.4], "cloth", pivot=[2.2, 11.6, 2.2], kids=[
        el("shin" + side, [.3, -12, .3], [3.8, 12.4, 3.8], "skin", pivot=[1.9, 12, 1.9], kids=[
            seam("seamLeg" + side, -.15, 4, 1.6, .5, 5.5, .7), el("foot" + side, [-2.4, 0, -.1], [6.4, 2.4, 4], "cloth")])])


body = el("torso", [5.4, 23.6, 3.4], [5.2, 13, 9.2], "skin", pivot=[2.6, 0, 4.6], kids=[
    leg("R", .1), leg("L", 4.7), arm("R", -4.1, -1), arm("L", 9.3, 1),
    seam("chest", -.2, 4.4, 2, .6, 5, .8), seam("rib", -.2, 6.4, 3, .6, .8, 3.6), seam("spine", 4.9, 2, 4.2, .6, 8, .8),
    el("belt", [-.3, -.4, -.3], [5.8, 2.2, 9.8], "cloth"),
    el("neck", [1, 12.6, 3], [3.2, 2.4, 3.2], "skin", pivot=[1.6, 0, 1.6], kids=[
        el("head", [-2.4, 1.6, -2.3], [7.8, 8, 7.8], "skin", front="face", pivot=[3.9, 0, 3.9], kids=[
            el("eyeR", [-.15, 3.7, 1.4], [.4, 1, 1.6], "hot", glow=255), el("eyeL", [-.15, 3.7, 4.8], [.4, 1, 1.6], "hot", glow=255),
            el("flameA", [2, 7.6, 2.4], [2.4, 3.2, 2.4], "hot", glow=200, rot=(6, 0, -10)), el("flameB", [4.6, 7.4, 4.4], [1.8, 2.4, 1.8], "hot", glow=200, rot=(-10, 0, -20)),
            el("char", [1, 7.6, .6], [6, 1.2, 6.6], "cloth")])])])
step = lambda s: {"legR": key(rz=s), "legL": key(rz=-s), "shinR": key(rz=max(0, -s) * .9), "shinL": key(rz=max(0, s) * .9), "armR": key(rz=-s * .8), "armL": key(rz=s * .8), "torso": key(rz=-4, ry=s / 6)}
shape("embergloss", {"skin": "ember-skin", "cloth": "ember-cloth", "hot": "ember-hot", "face": "ember-face"}, body, [
    anim("idle", 80, [(0, {"torso": key(rz=-3), "head": key(ry=-5), "armR": key(rx=4), "armL": key(rx=-4), "flameA": key(rz=-6), "flameB": key(rz=8)}),
                      (40, {"torso": key(rz=-6), "head": key(ry=6), "armR": key(rx=9), "armL": key(rx=-9), "flameA": key(rz=8), "flameB": key(rz=-8)})]),
    anim("walk", 24, [(0, step(32)), (12, step(-32))]),
    anim("attack", 22, [(0, {"armR": key(rz=0), "armL": key(rz=0), "torso": key(ry=0)}), (7, {"armR": key(rz=-150), "armL": key(rz=-40), "torso": key(ry=22)}),
                        (11, {"armR": key(rz=-50), "armL": key(rz=-70), "torso": key(ry=-24)}), (21, {"armR": key(rz=0), "armL": key(rz=0), "torso": key(ry=0)})], "Stop"),
    anim("die", 34, [(0, {"torso": key(rz=0, oy=0)}), (14, {"torso": key(rz=22, oy=-7), "legR": key(rz=-70), "legL": key(rz=-70)}), (33, {"torso": key(rz=86, oy=-20), "legR": key(rz=0), "legL": key(rz=0)})], "Hold")], (2.6, 8, 4.6))
creature("embergloss", (.62, 1.72), 1.5, 34, [
    {"code": "meleeattack", "entityCodes": FOES, "priority": 3, "damage": 6, "damageTier": 3, "mincooldown": 700, "maxcooldown": 1300, "attackDurationMs": 740, "damagePlayerAtMs": 360, "attackRange": 2.4, "minDist": 2.4, "minVerDist": 1.8,
     "animation": "attack", "animationSpeed": 1, "sound": "game:creature/drifter-hit"},
    {"code": "seekentity", "entityCodes": FOES, "priority": 2, "movespeed": .03, "seekingRange": 26, "searchWaitMs": 1500, "animation": "walk", "animationSpeed": 1.5, "maxFollowTime": 90},
    {"code": "wander", "priority": 1, "movespeed": .012, "animation": "walk", "animationSpeed": .8},
    {"code": "idle", "priority": .9, "minduration": 2000, "maxduration": 6000, "mincooldown": 5000, "maxcooldown": 15000, "animation": "idle"}, {"code": "lookaround", "priority": .5}],
    [item_drop("game:ingot-iron", 1.5, .5), item_drop("game:ingot-copper", .35, .35), item_drop("game:ingot-tinbronze", .25, .25), item_drop("game:ingot-silver", .12, .12), item_drop("game:ingot-gold", .08, .08), item_drop("game:ingot-steel", .06, .06)],
    "RetroTaleEmbergloss", [clip("attack", 12)], weight=70, size=.57, tags=("humanoid", "habitat-land"))
spawner("embergloss", "retrotale:entity/creature/ember-face")

# ================================================================ magma
tex("magma", (48, 40, 42), 9, 211, embers((48, 40, 42), 11, 6), folder="canaglia", kind="block")
dump({"code": "magma", "creativeinventory": {"general": ["*"], "terrain": ["*"], "almostmods": ["*"]}, "blockmaterial": "Stone", "drawtype": "Cube", "resistance": 5, "requiredMiningTier": 2, "replaceable": 160,
      "textures": {"all": {"base": "retrotale:block/canaglia/magma"}}, "lightHsv": [4, 7, 6], "vertexFlags": {"glowLevel": 90}, "behaviors": [{"name": "HeatSource", "properties": {"heatStrength": 6}}],
      "drops": [{"type": "item", "code": "game:stone-basalt", "quantity": {"avg": 2.5, "var": .5}}],
      "sounds": {"walk": "game:walk/stone", "byTool": {"Pickaxe": {"hit": "game:block/rock-hit-pickaxe", "break": "game:block/rock-break-pickaxe"}}}}, "blocktypes", "magma.json")
