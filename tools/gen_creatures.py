#!/usr/bin/env python3
"""Generates the creatures and creature items added from 0.11.0. Run from the repo root: python3 tools/gen_creatures.py
Descriptions come from docs/DISC_SPECS.md."""
from creature_lib import *

# ================================================================ Losting: Ponder
BARK = [(74, 38, 30), (58, 62, 72), (92, 50, 36), (34, 22, 20)]


def ponder_eye(im, r):
    for y in range(16):
        for x in range(16):
            d = ((x - 7.5) / 6.5) ** 2 + ((y - 7.5) / 8) ** 2
            c = (24, 13, 12) if d > 1 else (120, 14, 16) if d > .72 else (205, 34, 36) if d > .3 else (236, 74, 62)
            if abs(x - 7.5) < 1.6 and abs(y - 7.5) < 5.2: c = (6, 4, 5)
            px(im, [(x, y)], c)
    px(im, [(5, 4), (5, 5)], (255, 190, 176))


def ponder_hollow(im, r):
    for y in range(16):
        for x in range(16):
            d = ((x - 7.5 - (y - 8) * .12) / 6.6) ** 2 + ((y - 7.5) / 7.8) ** 2
            px(im, [(x, y)], (58, 36, 28) if d > 1 else (26, 15, 14) if d > .74 else (4, 3, 5))


tex("ponder-bark", (48, 31, 25), 9, 21, streaks(BARK, 13, 8))
tex("ponder-root", (40, 26, 22), 9, 22, streaks(BARK, 11, 6, 2))
tex("ponder-eye", (24, 13, 12), 0, 23, ponder_eye)
tex("ponder-hollow", (4, 3, 5), 0, 24, ponder_hollow)


def leg(side, z, s):
    return el("leg" + side, [1.6, -46, z], [6, 46, 5.4], "bark", pivot=[3, 46, 2.7], kids=[
        el("shin" + side, [-.8, 2, -.7 if s < 0 else -.4], [7.6, 22, 6.5], "bark", rot=(s * 2, 0, 0)),
        el("flare" + side, [-1.7, 1, -1.5 if s < 0 else -.7], [9.4, 10, 7.6], "root"),
        el("toe" + side, [-3.4, 0, -.6], [4, 3.4, 6.6], "root"),
        el("heel" + side, [5.6, 0, .4], [3.4, 5, 4.6], "root")])


ponder = el("torso", [3.4, 46, 1.6], [9.2, 17, 12.8], "bark", pivot=[4.6, 0, 6.4], kids=[
    leg("R", .7, -1), leg("L", 6.7, 1),
    el("hollow", [-.5, 2, 3], [.6, 12.4, 6.8], "bark", front="hollow"),
    el("rimR", [-.9, 1.4, 1.6], [1.5, 13.6, 1.6], "root", rot=(-4, 0, 0)), el("rimL", [-.9, 1.4, 9.6], [1.5, 13.6, 1.6], "root", rot=(4, 0, 0)),
    el("armR", [1.8, 1, -2.7], [5, 16, 3], "bark", pivot=[2.5, 15, 3], kids=[el("handR", [.8, -5, .5], [3, 6, 2], "root", rot=(5, 0, 0))]),
    el("armL", [1.8, 1, 12.5], [5, 16, 3], "bark", pivot=[2.5, 15, 0], kids=[el("handL", [.8, -5, .5], [3, 6, 2], "root", rot=(-5, 0, 0))]),
    el("shoulder", [.8, 16.4, 1.6], [7.4, 5, 9.6], "root", pivot=[3.7, 0, 4.8], kids=[
        el("neck", [.2, 4, 1.6], [6.6, 26, 6.2], "bark", pivot=[3.3, 0, 3.1], kids=[
            el("eye", [-.45, 6, .9], [.5, 17, 4.4], "bark", front="eye", glow=130),
            el("browR", [-.9, 8, -.5], [2, 14, 1.4], "root", rot=(-3, 0, 0)), el("browL", [-.9, 8, 5.3], [2, 14, 1.4], "root", rot=(3, 0, 0)),
            el("crown", [-.4, 25.4, -.5], [7.4, 4, 7.2], "root", pivot=[3.7, 0, 3.6], kids=[
                el("hornR", [1, 3, .2], [2.6, 9, 2.4], "bark", rot=(-9, 0, 6)),
                el("hornL", [2.4, 3, 4], [2.8, 7, 2.6], "bark", rot=(12, 0, -4)),
                el("twigA", [2.8, 3.4, 2.6], [1, 12.6, 1], "root", rot=(-2, 0, 3)),
                el("twigB", [4.6, 3, 5.4], [.9, 11, .9], "root", rot=(16, 0, -8)),
                el("twigC", [1.2, 3, 5.6], [.8, 9, .8], "root", rot=(27, 0, 5)),
            ])])])])
shape("ponder", {"bark": "ponder-bark", "root": "ponder-root", "eye": "ponder-eye", "hollow": "ponder-hollow"}, ponder, [
    anim("idle", 90, [(0, {"neck": key(rx=-1.5), "crown": key(rx=2)}), (45, {"neck": key(rx=1.5), "crown": key(rx=-2)})]),
    anim("walk", 60, [(0, {"legR": key(rz=11), "legL": key(rz=-11), "torso": key(rx=2.5), "neck": key(rx=-3), "armR": key(rz=-8), "armL": key(rz=8)}),
                      (30, {"legR": key(rz=-11), "legL": key(rz=11), "torso": key(rx=-2.5), "neck": key(rx=3), "armR": key(rz=8), "armL": key(rz=-8)})]),
    anim("slash", 56, [(0, {"torso": key(ry=0), "shoulder": key(ry=0), "armR": key(rx=0), "armL": key(rx=0), "neck": key(rz=0)}),
                       (22, {"torso": key(ry=-24), "shoulder": key(ry=-14), "armR": key(rx=70), "armL": key(rx=-70), "neck": key(rz=-16)}),
                       (36, {"torso": key(ry=-30), "shoulder": key(ry=-18), "armR": key(rx=95), "armL": key(rx=-95), "neck": key(rz=-20)}),
                       (43, {"torso": key(ry=120), "shoulder": key(ry=30), "armR": key(rx=100), "armL": key(rx=-100), "neck": key(rz=38)}),
                       (55, {"torso": key(ry=0), "shoulder": key(ry=0), "armR": key(rx=0), "armL": key(rx=0), "neck": key(rz=0)})], "Stop"),
    anim("inhale", 30, [(0, {"torso": key(rz=-3), "neck": key(rz=-15, rx=-2), "armR": key(rx=42), "armL": key(rx=-42), "hollow": key(ox=-.2)}),
                        (15, {"torso": key(rz=-5), "neck": key(rz=-21, rx=2), "armR": key(rx=54), "armL": key(rx=-54), "hollow": key(ox=-.6)})]),
    anim("die", 50, [(0, {"torso": key(rz=0, oy=0), "neck": key(rz=0)}), (18, {"torso": key(rz=12, oy=-1), "neck": key(rz=-10)}),
                     (49, {"torso": key(rz=88, oy=-40), "neck": key(rz=4)})], "Hold"),
], (4.6, 9, 6.4))
creature("ponder", (.98, 6.95), 5.9, 140, [
    {"code": "eidolonmeleeattack", "entityCodes": ["player"], "priority": 3, "damage": 12, "damageTier": 3, "damageType": "SlashingAttack",
     "knockbackStrength": 3, "mincooldown": 1500, "maxcooldown": 3000, "damagePlayerAtMs": 1250, "attackDurationMs": 1850,
     "attackAngleRangeDeg": 360, "animation": "slash", "animationSpeed": 1, "sound": "game:creature/drifter-hit", "soundStartMs": 400,
     "minDist": 4, "minVerDist": 4},
    {"code": "seekentity", "entityCodes": ["player"], "priority": 1.5, "seekingRange": 26, "movespeed": .009, "maxFollowTime": 120, "animation": "walk"},
    {"code": "wander", "priority": 1, "movespeed": .006, "animation": "walk"}, {"code": "idle", "priority": .9, "minduration": 2000, "maxduration": 6000, "mincooldown": 5000, "maxcooldown": 15000, "animation": "idle"},
    {"code": "lookaround", "priority": .5}],
    [item_drop("retrotale:terror-factor-lower")], "RetroTalePonder", [clip("slash", 12), clip("inhale", 12)], weight=900, decay=36,
    sounds={"hurt": "game:creature/eidolon/hit", "death": "game:creature/eidolon/death"})
spawner("ponder", "retrotale:entity/creature/ponder-eye")

# ================================================================ Losting: giant bat
def bat_face(im, r):
    px(im, [(3, 5), (4, 5), (4, 6), (11, 5), (12, 5), (11, 6)], (226, 160, 44))
    px(im, [(4, 5), (11, 5)], (255, 226, 130))
    px(im, [(x, y) for x in range(6, 10) for y in range(7, 10)], (78, 50, 48))
    px(im, [(6, 8), (9, 8)], (22, 14, 14))
    px(im, [(x, 12) for x in range(4, 12)], (30, 12, 14))
    px(im, [(5, 13), (10, 13), (5, 14), (10, 14)], (232, 226, 210))


def bat_skin(im, r):
    for x in (0, 5, 10, 15):
        px(im, [(x, y) for y in range(16)], (54, 38, 40))


tex("bat-fur", (62, 49, 47), 13, 31, streaks([(84, 66, 60), (44, 34, 34)], 14, 4, 0))
tex("bat-face", (62, 49, 47), 9, 32, bat_face)
tex("bat-skin", (88, 60, 60), 7, 33, bat_skin)
tex("bat-ear", (104, 70, 70), 7, 34)


def wing(side, s):
    z = 7.5 if s > 0 else -20
    hinge = [5, .4, 0 if s > 0 else 20]
    tip_z = 19.5 if s > 0 else -19
    return el("wing" + side, [1, 6, z], [12, .8, 20], "skin", pivot=hinge, kids=[
        el("arm" + side, [-.6, -.2, 0], [1.4, 1.3, 20], "fur"),
        el("tip" + side, [0, .1, tip_z], [9.5, .6, 19.5], "skin", pivot=[4, .3, 0 if s > 0 else 19.5], kids=[
            el("finger" + side, [-.5, -.2, 0], [1.1, 1, 19.5], "fur")])])


bat = el("body", [1, 8, 4.2], [18, 7.6, 7.6], "fur", pivot=[9, 3.8, 3.8], kids=[
    el("ruff", [-2, .2, -.7], [6, 8.2, 9], "fur"),
    wing("R", -1), wing("L", 1),
    el("head", [-8.5, 1.4, -.1], [7.8, 7.4, 7.8], "fur", front="face", pivot=[7.8, 3.7, 3.9], kids=[
        el("snout", [-1.8, .4, 2.2], [2.2, 3, 3.4], "ear"),
        el("earR", [3.6, 6.4, -.6], [1.4, 7, 3.4], "ear", rot=(-14, 0, 0)), el("earL", [3.6, 6.4, 5], [1.4, 7, 3.4], "ear", rot=(14, 0, 0))]),
    el("footR", [16, -3, .8], [1.6, 5, 1.6], "ear", pivot=[.8, 5, .8], rot=(0, 0, 40)), el("footL", [16, -3, 5.2], [1.6, 5, 1.6], "ear", pivot=[.8, 5, .8], rot=(0, 0, 40)),
])
flap = lambda a, b, y: {"wingR": key(rx=-a), "wingL": key(rx=a), "tipR": key(rx=-b), "tipL": key(rx=b), "body": key(oy=y)}
shape("giantbat", {"fur": "bat-fur", "face": "bat-face", "skin": "bat-skin", "ear": "bat-ear"}, bat, [
    anim("idle", 24, [(0, flap(-32, -14, -.6)), (8, flap(4, 14, .4)), (14, flap(30, 26, 1)), (19, flap(0, -30, .2))]),
    anim("walk", 16, [(0, flap(-42, -16, -1)), (5, flap(4, 18, .6)), (9, flap(36, 30, 1.4)), (13, flap(0, -36, .2))]),
    anim("attack", 18, [(0, {"head": key(rz=0), "footR": key(rz=0), "footL": key(rz=0)}), (6, {"head": key(rz=-34), "footR": key(rz=50), "footL": key(rz=50)}),
                        (11, {"head": key(rz=24), "footR": key(rz=-30), "footL": key(rz=-30)}), (17, {"head": key(rz=0), "footR": key(rz=0), "footL": key(rz=0)})], "Stop"),
    anim("die", 20, [(0, {"body": key(rx=0, oy=0), "wingR": key(rx=0), "wingL": key(rx=0)}),
                     (19, {"body": key(rx=172, oy=-7), "wingR": key(rx=8), "wingL": key(rx=-8), "tipR": key(rx=10), "tipL": key(rx=-10)})], "Hold"),
], (9, 3.8, 3.8))
creature("giantbat", (1.1, .95), .75, 16, [], [], "RetroTaleGiantBat", [clip("attack", 10, "Add")], weight=45, tags=("animal", "huntable", "habitat-air"), decay=96,
         extra=[{"code": "harvestable", "drops": [item_drop("retrotale:batmeat-raw", 2, .5), item_drop("game:fat", 1, .25)]}],
         client_extra=[{"code": "harvestable"}],
         sounds={"hurt": "game:creature/raccoon/hurt", "death": "game:creature/raccoon/death"})
spawner("giantbat", "retrotale:entity/creature/bat-face")

# ================================================================ Losting: items
def orb(rim, body, core, swirl):
    def f(im, r):
        for y in range(16):
            for x in range(16):
                d = math.hypot(x - 7.5, y - 7.5)
                if d > 7.4:
                    im.putpixel((x, y), (0, 0, 0, 0))
                    continue
                a = math.atan2(y - 7.5, x - 7.5) + d * .62
                c = rim if d > 6.1 else swirl if math.sin(a * 2) > .55 and d > 1.8 else core if d < 2.2 else body
                n = r.randint(-7, 7)
                px(im, [(x, y)], [max(0, min(255, v + n)) for v in c])
        px(im, [(5, 4), (4, 5)], [min(255, v + 90) for v in body])
    return f


def half(upper, paint):
    def f(im, r):
        paint(im, r)
        for x in range(16):
            cut = 8 + (1 if x % 4 in (1, 2) else 0)
            for y in range(16):
                if (y >= cut) == upper: im.putpixel((x, y), (0, 0, 0, 0))
    return f


TERROR = {"terror": orb((30, 20, 30), (70, 26, 46), (236, 60, 56), (140, 30, 44)), "terrorer": orb((36, 22, 40), (88, 24, 60), (250, 92, 66), (178, 36, 60)),
          "terrorist": orb((44, 22, 46), (108, 20, 66), (255, 140, 80), (214, 44, 70)), "fearmonger": orb((12, 8, 14), (38, 10, 40), (255, 214, 120), (244, 52, 60))}
for name, paint in TERROR.items():
    code = name + "-factor"
    tex(code, (0, 0, 0), 0, 51, paint, kind="item")
    item(code, stack=1, attributes={"hephtechFactor": name, "hephtechFactorText": "retrotale:factor-" + name})
tex("terror-factor-upper", (0, 0, 0), 0, 51, half(True, TERROR["terror"]), kind="item")
tex("terror-factor-lower", (0, 0, 0), 0, 51, half(False, TERROR["terror"]), kind="item")
item("terror-factor-lower")
grid = lambda name, pattern, w, h, ingredients, out, qty=1: dump(
    {"ingredientPattern": pattern, "width": w, "height": h, "shapeless": w * h == 2,
     "ingredients": {k: {"type": "item", "code": v} for k, v in ingredients.items()},
     "output": {"type": "item", "code": out, "quantity": qty}}, "recipes", "grid", name + ".json")
grid("terror-factor", "U,L", 1, 2, {"U": "retrotale:terror-factor-upper", "L": "retrotale:terror-factor-lower"}, "retrotale:terror-factor")
for low, high in (("terror", "terrorer"), ("terrorer", "terrorist"), ("terrorist", "fearmonger")):
    grid(high + "-factor", "FF", 2, 1, {"F": f"retrotale:{low}-factor"}, f"retrotale:{high}-factor")

# Bat meat follows vanilla poultry. The shape and cooked look are the game's own.
meat = {"code": "batmeat", "maxstacksize": 64, "variantgroups": [{"code": "type", "states": ["raw", "cooked"]}],
        "behaviors": [{"name": "GroundStorable", "properties": {"layout": "Quadrants", "collisionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": .125, "z2": 1}}}],
        "attributes": {"foodTags": ["meat"], "displaycaseable": True, "shelvable": True, "nutritionPropsWhenInMeal": {"satiety": 375, "foodcategory": "Protein"},
                       "inFirePitProps": {"transform": {"scale": .85, "origin": {"x": .5, "y": .0625, "z": .5}, "translation": {"x": -.0625, "y": .1875, "z": .0625},
                                                        "rotation": {"x": 0, "y": 53, "z": 90}}, "useFirepitModel": "Spit"}},
        "shape": {"base": "game:item/food/meat/poultry"}, "textures": {"meat": {"base": "game:item/food/meat/{type}"}},
        "creativeinventory": {"general": ["*"], "items": ["*"], "almostmods": ["*"]},
        "nutritionPropsByType": {"*-cooked": {"satiety": 200, "foodcategory": "Protein"}},
        "transitionablePropsByType": {
            "*-raw": [{"type": "Perish", "freshHours": {"avg": 36}, "transitionHours": {"avg": 24}, "transitionedStack": {"type": "item", "code": "game:rot"}, "transitionRatio": 1}],
            "*-cooked": [{"type": "Perish", "freshHours": {"avg": 120}, "transitionHours": {"avg": 36}, "transitionedStack": {"type": "item", "code": "game:rot"}, "transitionRatio": 1}]},
        "materialDensity": 600,
        "guiTransform": {"rotate": False, "translation": {"x": 0, "y": 0, "z": 0}, "rotation": {"x": 171, "y": -122, "z": 33}, "origin": {"x": .5, "y": .04, "z": .53}, "scale": 4.72},
        "tpHandTransform": {"translation": {"x": -.07, "y": -.36, "z": -.14}, "rotation": {"x": 85, "y": 9, "z": 3}, "origin": {"x": .23, "y": 0, "z": .13}, "scale": .75},
        "groundTransform": {"translation": {"x": 0, "y": 0, "z": 0}, "rotation": {"x": 180, "y": 33, "z": -180}, "origin": {"x": .5, "y": 0, "z": .5}, "scale": 5},
        "combustiblePropsByType": {"*-raw": {"meltingPoint": 150, "meltingDuration": 30, "smeltedRatio": 1, "smeltingType": "cook",
                                             "smeltedStack": {"type": "item", "code": "retrotale:batmeat-cooked"}, "requiresContainer": False}}}
dump(meat, "itemtypes", "creature", "batmeat.json")
