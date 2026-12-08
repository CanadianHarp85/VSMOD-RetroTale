#!/usr/bin/env python3
"""Generates RetroTale's Fungal Hole assets: shapes, textures, entities, spawner items.
Run from the repo root: python3 tools/gen_fungal.py
Sizes (user): Glirt 1 block, Tiollic 3.5 blocks, Sod 0.5 x 0.5 block. Models face -X (west), like vanilla."""
import json, math, os, random
from PIL import Image

A = "assets/retrotale"

def full(v):
    """VS reads all three axes once any rotation/offset axis is keyed."""
    v = dict(v)
    for group in (("rotationX", "rotationY", "rotationZ"), ("offsetX", "offsetY", "offsetZ"), ("stretchX", "stretchY", "stretchZ")):
        if any(g in v for g in group):
            for g in group: v.setdefault(g, 0 if not g.startswith("stretch") else 1)
    return v


def path(*p):
    f = os.path.join(A, *p); os.makedirs(os.path.dirname(f), exist_ok=True); return f

# ---------------------------------------------------------------- textures
def tex(name, base, noise=18, seed=1, draw=None, size=16):
    random.seed(seed)
    im = Image.new("RGBA", (size, size))
    for y in range(size):
        for x in range(size):
            n = random.randint(-noise, noise)
            im.putpixel((x, y), tuple(max(0, min(255, c + n)) for c in base) + (255,))
    if draw: draw(im)
    im.save(path("textures", "entity", "fungal", name + ".png"))

def speckle(dark, count, seed):
    def f(im):
        random.seed(seed)
        for _ in range(count): im.putpixel((random.randrange(16), random.randrange(16)), dark + (255,))
    return f

def glirt_face(im):
    d = (40, 22, 14, 255)
    for x in range(3, 7): im.putpixel((x, 4 + (x - 3) // 2), d)       # angry brows, slanted inward
    for x in range(9, 13): im.putpixel((x, 5 - (x - 9) // 2), d)
    for p in [(4, 7), (5, 7), (10, 7), (11, 7)]: im.putpixel(p, (20, 12, 8, 255))  # eyes
    for x in range(5, 11): im.putpixel((x, 12), d)                    # frown
    im.putpixel((4, 13), d); im.putpixel((11, 13), d)

def tiollic_face(im):
    d = (25, 20, 18, 255)
    for y in range(2, 8):
        for x in (4, 5, 10, 11): im.putpixel((x, y), d)                 # long hollow eyes
    for y in range(9, 15):
        for x in range(6, 10): im.putpixel((x, y), d)                   # gaping mouth

def sod_face(im):
    im.paste((215, 235, 165, 255), (0, 0, 16, 16))
    for p in [(4, 4), (5, 4), (10, 4), (11, 4), (4, 5), (5, 5), (10, 5), (11, 5)]: im.putpixel(p, (130, 160, 60, 255))
    for y in range(8, 12):
        for x in range(5, 11): im.putpixel((x, y), (180, 205, 70, 255))  # open mouth

def sod_cap(im):
    for x in range(0, 16, 4):
        for y in range(16): im.putpixel((x, y), (80, 170, 70, 255))     # ribs

def hole(im):
    random.seed(9)
    for y in range(16):
        for x in range(16):
            r = math.hypot(x - 7.5, y - 7.5)
            c = (20, 12, 22) if r < 5 else (55, 38, 30) if r < 7 else (90, 70, 50)
            im.putpixel((x, y), c + (255,))
    for _ in range(14):
        x, y = random.randrange(16), random.randrange(16)
        if math.hypot(x - 7.5, y - 7.5) < 6: im.putpixel((x, y), (170, 230, 140, 255))

tex("glirt-cap", (165, 160, 150), 14, 2, speckle((110, 105, 100), 30, 2))
tex("glirt-body", (170, 110, 80), 12, 3)
tex("glirt-face", (170, 110, 80), 10, 4, glirt_face)
tex("glirt-leg", (235, 230, 220), 6, 5)
tex("tiollic-cap", (150, 150, 145), 20, 6, speckle((60, 60, 60), 60, 6))
tex("tiollic-stalk", (225, 220, 210), 10, 7, speckle((150, 120, 95), 18, 7))
tex("tiollic-face", (225, 220, 210), 8, 8, tiollic_face)
tex("tiollic-tendril", (45, 40, 38), 8, 9)
tex("sod-cap", (150, 195, 140), 14, 10, sod_cap)
tex("sod-face", (215, 235, 165), 4, 11, sod_face)
tex("sod-leg", (0, 100, 0), 6, 12)
tex("fungalhole", (40, 30, 30), 4, 13, hole)

# ---------------------------------------------------------------- shapes
def faces(t, size, front=None):
    w, h, d = size
    def uv(a, b): return [0, 0, min(16, max(1, a)), min(16, max(1, b))]
    f = {"north": {"texture": t, "uv": uv(w, h)}, "south": {"texture": t, "uv": uv(w, h)},
         "east": {"texture": t, "uv": uv(d, h)}, "west": {"texture": front or t, "uv": [0, 0, 16, 16] if front else uv(d, h)},
         "up": {"texture": t, "uv": uv(w, d)}, "down": {"texture": t, "uv": uv(w, d)}}
    return f

def el(name, frm, to, t, front=None, children=None, origin=None, rot=None):
    size = [to[i] - frm[i] for i in range(3)]
    e = {"name": name, "from": frm, "to": to, "faces": faces(t, size, front),
         "rotationOrigin": origin or [frm[0] + size[0] / 2, frm[1], frm[2] + size[2] / 2]}
    if rot: e.update(rot)
    if children: e["children"] = children
    return e

def anim(code, frames, keys, end="Repeat"):
    return {"name": code, "code": code, "quantityframes": frames, "onActivityStopped": "EaseOut",
            "onAnimationEnd": end, "keyframes": [{"frame": f, "elements": {k: full(v) for k, v in e.items()}} for f, e in keys]}

def walk_anim(legs, swing=30, frames=30, body=None):
    a, b = legs
    def k(s):
        e = {a: {"rotationZ": s}, b: {"rotationZ": -s}}
        if body: e[body] = {"rotationX": s / 6}
        return e
    return anim("walk", frames, [(0, k(swing)), (frames // 2, k(-swing))])

def save_shape(name, textures, elements, animations):
    d = {"textureWidth": 16, "textureHeight": 16,
         "textures": {k: "retrotale:entity/fungal/" + v for k, v in textures.items()},
         "elements": elements, "animations": animations}
    json.dump(d, open(path("shapes", "entity", "fungal", name + ".json"), "w"), indent=1)

# Glirt: 16 px tall. Legs 4, body 8, cap 4 (wide). Little arms.
glirt = el("body", [4.5, 4, 4.5], [11.5, 12, 11.5], "#body", "#face", children=[
    el("cap", [-2, 7.5, -2], [9, 10.5, 9], "#cap"),
    el("capTop", [0.5, 10.5, 0.5], [6.5, 12, 6.5], "#cap"),
    el("armR", [2.5, 2, -1.5], [4.5, 5, 0], "#body", origin=[3.5, 5, -0.75]),
    el("armL", [2.5, 2, 7], [4.5, 5, 8.5], "#body", origin=[3.5, 5, 7.75]),
    el("legR", [2.5, -4, 1], [4.5, 0, 3], "#leg", origin=[3.5, 0, 2]),
    el("legL", [2.5, -4, 4], [4.5, 0, 6], "#leg", origin=[3.5, 0, 5]),
])
glirt["attachmentpoints"] = [{"code": "Center", "posX": 3.5, "posY": 4, "posZ": 3.5, "rotationX": 0, "rotationY": 0, "rotationZ": 0}]
save_shape("glirt", {"body": "glirt-body", "face": "glirt-face", "cap": "glirt-cap", "leg": "glirt-leg"}, [glirt], [
    walk_anim(("legR", "legL"), 35, 20, "body"),
    anim("attack", 16, [(0, {"armR": {"rotationZ": 0}}), (6, {"armR": {"rotationZ": -110}}), (12, {"armR": {"rotationZ": 20}})], "Stop"),
    anim("idle", 60, [(0, {"armL": {"rotationX": 0}}), (30, {"armL": {"rotationX": -8}})]),
    anim("die", 20, [(0, {"body": {"rotationX": 0}}), (19, {"body": {"rotationX": 85, "offsetY": -3}})], "Hold"),
])

# Tiollic: 56 px tall. Roots, long thin stalk with a face, drooping cap with hanging tendrils.
tend = lambda n, x, z, l: el(n, [x, -l, z], [x + 0.6, 0, z + 0.6], "#tendril", origin=[x + 0.3, 0, z + 0.3])
tiollic = el("stalk", [6, 4, 6], [10, 42, 10], "#stalk", children=[
    el("face", [-0.6, 26, 0], [0, 36, 4], "#face", "#face"),
    el("hip", [-1, -4, -1], [5, 0, 5], "#stalk"),
    el("rootA", [-2, -4, 0], [-1, 0, 1], "#tendril"), el("rootB", [5, -4, 3], [6, 0, 4], "#tendril"),
    el("rootC", [1, -4, 5], [2, 0, 6], "#tendril"), el("rootD", [2, -4, -2], [3, 0, -1], "#tendril"),
    el("neck", [0.5, 38, 0.5], [3.5, 42, 3.5], "#stalk", children=[
        el("cap", [-6, 3, -6], [9, 9, 9], "#cap", origin=[1.5, 3, 1.5], rot={"rotationZ": -18}, children=[
            el("capTop", [3, 6, 3], [12, 9, 12], "#cap"),
            tend("t1", 0, 0, 10), tend("t2", 14, 1, 7), tend("t3", 2, 14, 12), tend("t4", 13, 13, 9),
        ]),
    ]),
    el("armR", [1, 20, -1.2], [2.2, 34, 0], "#stalk", origin=[1.6, 34, -0.6]),
    el("armL", [1, 20, 4], [2.2, 34, 5.2], "#stalk", origin=[1.6, 34, 4.6]),
])
tiollic["attachmentpoints"] = [{"code": "Center", "posX": 2, "posY": 24, "posZ": 2, "rotationX": 0, "rotationY": 0, "rotationZ": 0}]
save_shape("tiollic", {"stalk": "tiollic-stalk", "face": "tiollic-face", "cap": "tiollic-cap", "tendril": "tiollic-tendril"}, [tiollic], [
    anim("walk", 40, [(0, {"stalk": {"rotationZ": 4, "rotationX": 3}, "armR": {"rotationZ": 15}, "armL": {"rotationZ": -15}}),
                      (20, {"stalk": {"rotationZ": -4, "rotationX": -3}, "armR": {"rotationZ": -15}, "armL": {"rotationZ": 15}})]),
    anim("attack", 24, [(0, {"armR": {"rotationZ": 0}, "armL": {"rotationZ": 0}}),
                        (10, {"armR": {"rotationZ": -120}, "armL": {"rotationZ": -120}}), (18, {"armR": {"rotationZ": 10}, "armL": {"rotationZ": 10}})], "Stop"),
    anim("idle", 80, [(0, {"cap": {"rotationX": -3}}), (40, {"cap": {"rotationX": 3}})]),
    anim("die", 30, [(0, {"stalk": {"rotationX": 0}}), (29, {"stalk": {"rotationX": 88}})], "Hold"),
])

# Sod: 8 x 8 px. Small face, tall leaning ribbed cap, stick legs.
sod = el("face", [5, 1.5, 5.5], [10, 5, 10.5], "#face", "#face", children=[
    el("capBase", [-1.5, 3.5, -1.5], [6.5, 5.5, 6.5], "#cap"),
    el("capMid", [-0.5, 5.5, -0.5], [5, 7.5, 5], "#cap", origin=[2, 5.5, 2], rot={"rotationZ": -12}),
    el("capTip", [1, 7.3, 0.6], [3.5, 8.5, 3.6], "#cap", origin=[2, 7.3, 2], rot={"rotationZ": -25}),
    el("legR", [2, -1.5, 1], [3, 0, 2], "#leg", origin=[2.5, 0, 1.5]),
    el("legL", [2, -1.5, 3], [3, 0, 4], "#leg", origin=[2.5, 0, 3.5]),
])
sod["attachmentpoints"] = [{"code": "Center", "posX": 2.5, "posY": 2.5, "posZ": 2.5, "rotationX": 0, "rotationY": 0, "rotationZ": 0}]
save_shape("sod", {"face": "sod-face", "cap": "sod-cap", "leg": "sod-leg"}, [sod], [
    walk_anim(("legR", "legL"), 40, 12),
    anim("idle", 60, [(0, {"capTip": {"rotationX": -6}}), (30, {"capTip": {"rotationX": 6}})]),
    anim("die", 16, [(0, {"face": {"rotationX": 0}}), (15, {"face": {"rotationX": 90}})], "Hold"),
])

# Fungal Hole: a flat dark disc on the ground, 2 x 2 blocks.
save_shape("fungalhole", {"hole": "fungalhole"},
           [el("hole", [-8, 0.05, -8], [24, 0.25, 24], "#hole")], [])

# ---------------------------------------------------------------- entities
def anims(extra):
    base = [
        {"code": "idle", "animation": "idle", "blendMode": "Average", "triggeredBy": {"defaultAnim": True}},
        {"code": "walk", "animation": "walk", "blendMode": "Average", "mulWithWalkSpeed": True},
        {"code": "die", "animation": "die", "blendMode": "Average", "weight": 10, "triggeredBy": {"onControls": ["dead"]}},
    ]
    return base + extra

def mob(code, hitbox, eye, hp, tasks, drops, extra_anims=(), sounds=None, weight=20, despawn=True):
    server_beh = [
        {"code": "repulseagents"},
        {"code": "controlledphysics", "stepHeight": 1.1251},
        {"code": "health", "currenthealth": hp, "maxhealth": hp},
        {"code": "deaddecay", "hoursToDecay": 2},
        {"code": "floatupwhenstuck", "onlyWhenDead": True},
        {"code": "emotionstates", "states": [
            {"code": "aggressiveondamage", "duration": 30, "chance": 1, "slot": 0, "priority": 2, "accumType": "noaccum"},
            {"code": "fleeondamage", "duration": 10, "chance": 1 if code == "sod" else 0, "slot": 0, "priority": 1, "accumType": "max"}]},
        {"code": "taskai", "aitasks": tasks},
    ]
    if despawn: server_beh.insert(4, {"code": "despawn", "minPlayerDistance": 48, "minSeconds": 120})
    d = {
        "code": code, "class": "EntityAgent", "canClimb": True, "hitboxSize": {"x": hitbox[0], "y": hitbox[1]},
        "deadHitboxSize": {"x": hitbox[0], "y": 0.3}, "eyeHeight": eye, "weight": weight, "drops": drops,
        "attributes": {"retrotaleFungal": True},
        "client": {"renderer": "Shape", "shape": {"base": "retrotale:entity/fungal/" + code},
                   "behaviors": [{"code": "repulseagents"}, {"code": "controlledphysics", "stepHeight": 1.1251},
                                 {"code": "floatupwhenstuck", "onlyWhenDead": True}, {"code": "interpolateposition"}],
                   "animations": anims(list(extra_anims))},
        "server": {"behaviors": server_beh},
        "sounds": sounds or {"hurt": "game:creature/drifter-hurt", "death": "game:creature/drifter-death"},
    }
    json.dump(d, open(path("entities", "fungal", code + ".json"), "w"), indent=1)

wander = lambda speed: {"code": "wander", "priority": 1.0, "movespeed": speed, "animation": "walk", "animationSpeed": 1, "preferredLightLevel": 5}
idle = {"code": "idle", "priority": 0.9, "minduration": 2000, "maxduration": 5000, "mincooldown": 4000, "maxcooldown": 12000, "animation": "idle"}
look = {"code": "lookaround", "priority": 0.5}
mush = lambda m, chance=1.0, avg=1, var=0: {"type": "block", "code": "game:mushroom-%s-normal" % m, "quantity": {"avg": avg * chance, "var": var}}

mob("glirt", (0.7, 1.0), 0.75, 12, [
    {"code": "meleeattack", "entityCodes": ["player"], "priority": 2, "damage": 3, "damageTier": 1, "mincooldown": 800, "maxcooldown": 1600,
     "attackDurationMs": 800, "damagePlayerAtMs": 350, "animation": "attack", "animationSpeed": 1.4, "sound": "game:creature/drifter-hit"},
    {"code": "seekentity", "entityCodes": ["player"], "priority": 1.5, "movespeed": 0.024, "seekingRange": 18, "animation": "walk", "animationSpeed": 2},
    wander(0.01), idle, look],
    [mush("fieldmushroom", 0.6), mush("chanterelle", 0.3), mush("puffball", 0.3)],
    [{"code": "attack", "animation": "attack", "blendMode": "Add", "weight": 10}])

mob("tiollic", (0.8, 3.5), 3.0, 32, [
    {"code": "meleeattack", "entityCodes": ["player"], "priority": 2, "damage": 6, "damageTier": 2, "mincooldown": 1200, "maxcooldown": 2200,
     "attackDurationMs": 1200, "damagePlayerAtMs": 600, "animation": "attack", "animationSpeed": 1, "sound": "game:creature/drifter-hit"},
    {"code": "seekentity", "entityCodes": ["player"], "priority": 1.5, "movespeed": 0.016, "seekingRange": 24, "animation": "walk", "animationSpeed": 1},
    wander(0.008), idle, look],
    [mush("witchhat", 0.5), mush("violetwebcap", 0.5), mush("blacktrumpet", 0.4), mush("fieldmushroom", 1, 1, 1)],
    [{"code": "attack", "animation": "attack", "blendMode": "Add", "weight": 10}], weight=60)

mob("sod", (0.5, 0.5), 0.35, 4, [
    {"code": "fleeentity", "entityCodes": ["player"], "priority": 2, "movespeed": 0.03, "seekingRange": 6, "fleeingDistance": 12, "animation": "walk", "animationSpeed": 2.5},
    wander(0.012), idle, look],
    [mush("greencrackedrussula", 0.35)],
    sounds={"hurt": "game:creature/hare-hurt" , "death": "game:creature/hare-hurt"}, weight=3)

# The hole itself (server logic in FungalHoleEntity).
hole_entity = {
    "code": "fungalhole", "class": "RetroTaleFungalHole", "hitboxSize": {"x": 2, "y": 0.25}, "weight": 1000,
    "client": {"renderer": "Shape", "shape": {"base": "retrotale:entity/fungal/fungalhole"}, "behaviors": [{"code": "interpolateposition"}]},
    "server": {"behaviors": []},
}
json.dump(hole_entity, open(path("entities", "fungal", "fungalhole.json"), "w"), indent=1)

# ---------------------------------------------------------------- creative spawners
for code, icon in [("glirt", "glirt-face"), ("tiollic", "tiollic-face"), ("sod", "sod-cap"), ("fungalhole", "fungalhole")]:
    item = {"code": "creature-" + code, "class": "ItemCreature", "maxstacksize": 64,
            "shape": {"base": "game:item/creature/spawnegg" if False else "game:item/flatitem"},
            "textures": {"layer": {"base": "retrotale:entity/fungal/" + icon}} if False else None,
            "texture": {"base": "retrotale:entity/fungal/" + icon},
            "creativeinventory": {"general": ["*"], "creatures": ["*"], "almostmods": ["*"]}}
    item = {k: v for k, v in item.items() if v is not None}
    item.pop("shape")
    json.dump(item, open(path("itemtypes", "fungal", "creature-" + code + ".json"), "w"), indent=1)
print("fungal assets generated")
