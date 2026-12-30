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
    anim("headbutt", 24, [(0, {"stalk": {"rotationZ": 0}, "neck": {"rotationZ": 0}}), (8, {"stalk": {"rotationZ": -16}, "neck": {"rotationZ": -24}}),
                          (14, {"stalk": {"rotationZ": 38}, "neck": {"rotationZ": 46}}), (23, {"stalk": {"rotationZ": 0}, "neck": {"rotationZ": 0}})], "Stop"),
    anim("scream", 30, [(0, {"stalk": {"rotationZ": 0}, "neck": {"rotationZ": 0}}), (8, {"stalk": {"rotationZ": -10, "rotationX": 4}, "neck": {"rotationZ": -30}, "armR": {"rotationX": 60}, "armL": {"rotationX": -60}}),
                        (24, {"stalk": {"rotationZ": -12, "rotationX": -4}, "neck": {"rotationZ": -34}, "armR": {"rotationX": 70}, "armL": {"rotationX": -70}}), (29, {"stalk": {"rotationZ": 0}, "neck": {"rotationZ": 0}})], "Stop"),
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

# ---- 0.12.0: Blue Glirt, Spiny Tiollic, Fwick, Rumpet and Reishin
def spiny_face(im):
    tiollic_face(im)
    for x in range(6, 10, 2): im.putpixel((x, 9), (235, 230, 215, 255)); im.putpixel((x + 1, 14), (235, 230, 215, 255))
    for x in (4, 10): im.putpixel((x, 4), (220, 40, 36, 255)); im.putpixel((x + 1, 4), (220, 40, 36, 255))

def shell(im):
    for y in range(16):
        for x in range(16):
            if (x + (y // 4) * 2) % 5 == 0 or y % 4 == 0: im.putpixel((x, y), (16, 24, 86, 255))

def fwick_face(im):
    for p in [(4, 5), (5, 5), (10, 5), (11, 5)]: im.putpixel(p, (240, 240, 255, 255))
    for p in [(5, 6), (10, 6)]: im.putpixel(p, (12, 12, 30, 255))

def rumpet_face(im):
    d = (44, 20, 8, 255)
    for y in range(4, 7):
        for x in (4, 5, 10, 11): im.putpixel((x, y), d)
    for y in range(9, 14):
        for x in range(6, 10): im.putpixel((x, y), d)

def gills(im):
    for x in range(0, 16, 3):
        for y in range(16): im.putpixel((x, y), (150, 78, 26, 255))

def grain(dark, light, seed):
    def f(im):
        random.seed(seed)
        for _ in range(16):
            x, y, c = random.randrange(16), random.randrange(16), random.choice((dark, light))
            for i in range(9): im.putpixel(((x + i // 4) % 16, (y + i) % 16), c + (255,))
    return f

def reishin_face(base):
    def f(im):
        base(im)
        for x0, slope in ((2, 1), (10, -1)):                             # heavy-lidded eyes
            for x in range(4):
                top = 3 + (x if slope > 0 else 3 - x) // 2
                im.putpixel((x0 + x, top), (24, 12, 16, 255))
                for y in range(top + 1, 6): im.putpixel((x0 + x, y), (238, 232, 226, 255))
            im.putpixel((x0 + 2 if slope > 0 else x0 + 1, 5), (14, 8, 10, 255)); im.putpixel((x0 + 1 if slope > 0 else x0 + 2, 5), (14, 8, 10, 255))
        for y in range(9, 14):
            for x in range(1, 15): im.putpixel((x, y), (26, 22, 26, 255))
        for x in (2, 5, 9, 12): im.putpixel((x, 9), (226, 220, 204, 255)); im.putpixel((x + 1, 13), (226, 220, 204, 255))
    return f

def rings(core, edge):
    def f(im):
        for y in range(16):
            for x in range(16):
                r = math.hypot(x - 7.5, y - 7.5)
                if int(r) % 3 == 0: im.putpixel((x, y), edge + (255,))
                elif r < 3: im.putpixel((x, y), core + (255,))
    return f

tex("glirt-blue-cap", (78, 116, 176), 14, 2, speckle((38, 62, 122), 30, 2))
tex("glirt-blue-body", (92, 132, 170), 12, 3)
tex("glirt-blue-face", (92, 132, 170), 10, 4, glirt_face)
tex("tiollic-spiny-cap", (92, 84, 88), 18, 6, speckle((34, 28, 32), 80, 6))
tex("tiollic-spiny-stalk", (176, 164, 150), 12, 7, speckle((84, 62, 54), 40, 7))
tex("tiollic-spiny-face", (176, 164, 150), 8, 8, spiny_face)
tex("fwick-shell", (34, 58, 190), 14, 61, shell)
tex("fwick-face", (54, 84, 214), 8, 62, fwick_face)
tex("rumpet-skin", (206, 118, 42), 12, 63, grain((170, 88, 30), (228, 148, 66), 63))
tex("rumpet-face", (206, 118, 42), 8, 64, rumpet_face)
tex("rumpet-gill", (222, 146, 66), 8, 65, gills)
for name, base, dark, light in (("reishin", (122, 74, 78), (92, 48, 52), (154, 84, 50)), ("reishin-jelly", (150, 152, 158), (118, 120, 130), (182, 186, 194))):
    tex(name, base, 9, 66, grain(dark, light, 66))
    tex(name + "-face", base, 7, 66, reishin_face(grain(dark, light, 67)))
    tex(name + "-cut", tuple(max(0, c - 34) for c in base), 6, 68, rings(dark, tuple(min(255, c + 22) for c in base)))

# Spiny Tiollic: the same model drawn out to twice the height, covered in fine hairs.
spiny = json.load(open(path("shapes", "entity", "fungal", "tiollic.json")))
def tall(e, k):
    for key in ("from", "to", "rotationOrigin"): e[key][1] = round(e[key][1] * k, 2)
    for c in e.get("children", []): tall(c, 1 if e["name"] == "neck" else k)
tall(spiny["elements"][0], 2)
def rest(e, dy):
    for key in ("from", "to", "rotationOrigin"): e[key][1] += dy
stalk = spiny["elements"][0]
neck = next(c for c in stalk["children"] if c["name"] == "neck")
for c in neck["children"]: rest(c, 4)
random.seed(77)
for i in range(64):
    side, y, a = i % 4, 2 + random.random() * 72, .4 + random.random() * 3
    length = 1.6 + random.random() * 1.8
    frm = {0: [-length, y, a], 1: [4, y, a], 2: [a, y, -length], 3: [a, y, 4]}[side]
    size = [length, .3, .3] if side < 2 else [.3, .3, length]
    if side == 0 and 50 < y < 74: continue                               # keeps the face clear
    hinge = [[length, 0, .15], [0, 0, .15], [.15, 0, length], [.15, 0, 0]][side]
    tilt = {"rotationZ": 24 if side == 0 else -24} if side < 2 else {"rotationX": -24 if side == 2 else 24}
    stalk["children"].append(el(f"hair{i}", frm, [frm[j] + size[j] for j in range(3)], "#tendril", origin=[frm[j] + hinge[j] for j in range(3)], rot=tilt))
spiny["textures"] = {k: "retrotale:entity/fungal/" + v for k, v in {"stalk": "tiollic-spiny-stalk", "face": "tiollic-spiny-face", "cap": "tiollic-spiny-cap", "tendril": "tiollic-tendril"}.items()}
json.dump(spiny, open(path("shapes", "entity", "fungal", "tiollic-spiny.json"), "w"), indent=1)

def center(e, x, y, z):
    e["attachmentpoints"] = [{"code": "Center", "posX": x, "posY": y, "posZ": z, "rotationX": 0, "rotationY": 0, "rotationZ": 0}]
    return e

def box(name, x, y, z, w, h, d, t, **more):
    return el(name, [x, y, z], [x + w, y + h, z + d], t, **more)

# Fwick: a low blue dome on a row of little legs.
fwick = center(box("body", 3.2, 1.6, 3.6, 9.6, 2.6, 8.8, "#shell", children=[
    box("dome", .8, 2.4, .8, 8, 1.9, 7.2, "#shell"), box("top", 2.2, 4.2, 2, 5.2, 1, 4.8, "#shell"),
    box("head", -1.6, -.4, 2, 2.2, 2.4, 4.8, "#shell", front="#face"),
    *[box(f"leg{s}{i}", 1 + i * 2.6, -1.6, z, .8, 2, .8, "#leg", origin=[1.4 + i * 2.6, .2, z + .4]) for s, z in (("R", .3), ("L", 7.7)) for i in range(3)]]), 4.8, 1.5, 4.4)
swing = lambda s: {f"leg{a}{i}": {"rotationZ": s if (i + (a == "L")) % 2 else -s} for a in "RL" for i in range(3)}
save_shape("fwick", {"shell": "fwick-shell", "face": "fwick-face", "leg": "tiollic-tendril"}, [fwick], [
    anim("walk", 10, [(0, swing(34)), (5, swing(-34))]), anim("idle", 60, [(0, {"head": {"rotationY": -8}}), (30, {"head": {"rotationY": 8}})]),
    anim("die", 16, [(0, {"body": {"rotationX": 0}}), (15, {"body": {"rotationX": 178, "offsetY": 1.6}})], "Hold")])

# Rumpet: a chanterelle funnel with a gaping face, on four root legs.
rumpet = center(box("stem", 5.4, 3.2, 5.4, 5.2, 7.4, 5.2, "#skin", front="#face", children=[
    box("cup", -1, 7, -1, 7.2, 2.6, 7.2, "#gill", children=[
        box("rim", -1.8, 2.2, -1.8, 10.8, 1.8, 10.8, "#gill", children=[
            box("lipW", -1.6, 1, 0, 2.4, 1.6, 10.8, "#skin", origin=[0, 1, 5.4], rot={"rotationZ": -18}), box("lipE", 10, 1, 0, 2.4, 1.6, 10.8, "#skin", origin=[10.8, 1, 5.4], rot={"rotationZ": 18}),
            box("lipN", 0, 1, -1.6, 10.8, 1.6, 2.4, "#skin", origin=[5.4, 1, 0], rot={"rotationX": 18}), box("lipS", 0, 1, 10, 10.8, 1.6, 2.4, "#skin", origin=[5.4, 1, 10.8], rot={"rotationX": -18})])]),
    *[box(n, x, -3.2, z, 1.3, 3.8, 1.3, "#skin", origin=[x + .65, .4, z + .65]) for n, x, z in (("legFR", 0, 0), ("legFL", 0, 3.9), ("legBR", 3.9, 0), ("legBL", 3.9, 3.9))]]), 2.6, 4, 2.6)
trot = lambda s: {"legFR": {"rotationZ": s}, "legBL": {"rotationZ": s}, "legFL": {"rotationZ": -s}, "legBR": {"rotationZ": -s}, "stem": {"rotationX": s / 7}}
save_shape("rumpet", {"skin": "rumpet-skin", "face": "rumpet-face", "gill": "rumpet-gill"}, [rumpet], [
    anim("walk", 16, [(0, trot(34)), (8, trot(-34))]), anim("idle", 50, [(0, {"cup": {"rotationX": -3}}), (25, {"cup": {"rotationX": 3}})]),
    anim("attack", 18, [(0, {"stem": {"rotationZ": 0}}), (6, {"stem": {"rotationZ": -20}}), (11, {"stem": {"rotationZ": 46}}), (17, {"stem": {"rotationZ": 0}})], "Stop"),
    anim("die", 20, [(0, {"stem": {"rotationX": 0}}), (19, {"stem": {"rotationX": 90, "offsetY": -1.5}})], "Hold")])

# Reishin: 3 blocks wide and 4 tall. A block of a body on two stumps, a face low on the front, sawn-off antler branches.
def branch(name, x, y, z, w, h, d, rx, rz, kids=()):
    return box(name, x, y, z, w, h, d, "#skin", origin=[x + w / 2, y, z + d / 2], rot={"rotationX": rx, "rotationZ": rz}, children=[
        box(name + "cut", -.4, h - .2, -.4, w + .8, 1, d + .8, "#cut"), *kids])
reishin = center(box("body", -6, 9, -12, 26, 28, 40, "#skin", front="#skin", children=[
    box("visage", -1, 1, 4, 1.4, 23, 32, "#skin", front="#face"),
    box("jaw", -2.2, -1, 7, 5, 4.4, 26, "#skin", origin=[2.8, 2, 13]),
    box("skirt", -2, -3, -2, 30, 6, 44, "#skin"),
    box("shoulder", 2, 26, 3, 22, 7, 34, "#skin"),
    box("legR", 3, -9, 1, 18, 11, 13, "#skin", origin=[12, 2, 7.5]), box("legL", 3, -9, 26, 18, 11, 13, "#skin", origin=[12, 2, 32.5]),
    box("rootR", -1, -7.5, -.5, 7, 4, 15, "#skin"), box("rootL", -1, -7.5, 25.5, 7, 4, 15, "#skin"),
    branch("hornA", 6, 30, 2, 12, 26, 12, -7, 3), branch("hornB", 8, 30, 16, 11, 18, 11, 9, -4, [branch("hornC", 1.5, 8, 6, 8, 15, 8, 34, 0)]),
    branch("hornD", 7, 28, 29, 11, 14, 10, 30, 4), branch("hornE", -3, 22, 15, 7, 8, 8, 8, 34)]), 13, 14, 20)
stamp = lambda s: {"legR": {"rotationZ": s, "offsetY": max(0, s) / 6}, "legL": {"rotationZ": -s, "offsetY": max(0, -s) / 6}, "body": {"rotationX": s / 5}}
save_shape("reishin", {"skin": "reishin", "face": "reishin-face", "cut": "reishin-cut"}, [reishin], [
    anim("walk", 40, [(0, stamp(16)), (20, stamp(-16))]), anim("idle", 80, [(0, {"jaw": {"rotationZ": 0}, "hornB": {"rotationX": 0}}), (40, {"jaw": {"rotationZ": 4}, "hornB": {"rotationX": 2}})]),
    anim("bite", 26, [(0, {"body": {"rotationZ": 0}, "jaw": {"rotationZ": 0}}), (9, {"body": {"rotationZ": -10}, "jaw": {"rotationZ": 26}}), (14, {"body": {"rotationZ": 13, "offsetX": -8}, "jaw": {"rotationZ": 30}}),
                      (17, {"body": {"rotationZ": 12, "offsetX": -7}, "jaw": {"rotationZ": -4}}), (25, {"body": {"rotationZ": 0}, "jaw": {"rotationZ": 0}})], "Stop"),
    anim("stomp", 45, [(0, {"body": {"rotationZ": 0, "offsetY": 0}}), (18, {"body": {"rotationZ": -18, "offsetY": 9}, "legR": {"rotationZ": 24}, "legL": {"rotationZ": 24}}),
                       (26, {"body": {"rotationZ": 6, "offsetY": -1.5}, "legR": {"rotationZ": 0}, "legL": {"rotationZ": 0}}), (44, {"body": {"rotationZ": 0, "offsetY": 0}})], "Stop"),
    anim("gas", 50, [(0, {"body": {"rotationZ": 0}, "jaw": {"rotationZ": 0}}), (12, {"body": {"rotationZ": -8}, "jaw": {"rotationZ": 8}}), (18, {"body": {"rotationZ": 8}, "jaw": {"rotationZ": 34}}),
                     (40, {"body": {"rotationZ": 9}, "jaw": {"rotationZ": 34}}), (49, {"body": {"rotationZ": 0}, "jaw": {"rotationZ": 0}})], "Stop"),
    anim("die", 40, [(0, {"body": {"rotationX": 0, "offsetY": 0}}), (39, {"body": {"rotationX": 88, "offsetY": 6}})], "Hold")])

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

def mob(code, hitbox, eye, hp, tasks, drops, extra_anims=(), sounds=None, weight=20, despawn=True, cls="EntityAgent", diet=(), shape=None,
        size=1, textures=None):
    server_beh = [
        {"code": "repulseagents"},
        {"code": "controlledphysics", "stepHeight": 1.1251},
        {"code": "health", "currenthealth": hp, "maxhealth": hp},
        {"code": "deaddecay", "hoursToDecay": 2},
        {"code": "floatupwhenstuck", "onlyWhenDead": True},
        {"code": "emotionstates", "states": [
            {"code": "aggressiveondamage", "duration": 30, "chance": 1, "slot": 0, "priority": 2, "accumType": "noaccum"},
            {"code": "fleeondamage", "duration": 10, "chance": 1 if code in ("sod", "rumpet") else 0, "slot": 0, "priority": 1, "accumType": "max"}]},
        {"code": "taskai", "aitasks": tasks},
    ]
    if despawn: server_beh.insert(4, {"code": "despawn", "minPlayerDistance": 48, "minSeconds": 120})
    d = {
        "code": code, "class": cls, "canClimb": True, "hitboxSize": {"x": hitbox[0], "y": hitbox[1]},
        "deadHitboxSize": {"x": hitbox[0], "y": 0.3}, "eyeHeight": eye, "weight": weight, "drops": drops,
        "attributes": {"retrotaleFungal": True, **({"retrotaleDiet": list(diet)} if diet else {})},
        "client": {"renderer": "Shape", "size": size, "shape": {"base": "retrotale:entity/fungal/" + (shape or code)},
                   **({"textures": {k: {"base": "retrotale:entity/fungal/" + v} for k, v in textures.items()}} if textures else {}),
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

def melee(targets, damage, tier, animation="attack", priority=2, cooldown=(800, 1600), length=800, at=350, speed=1.4, **more):
    return {"code": "meleeattack", "entityCodes": targets, "priority": priority, "damage": damage, "damageTier": tier, "mincooldown": cooldown[0],
            "maxcooldown": cooldown[1], "attackDurationMs": length, "damagePlayerAtMs": at, "animation": animation, "animationSpeed": speed,
            "sound": "game:creature/drifter-hit", **more}


def seek(targets, speed, reach, priority=1.5, pace=2, **more):
    return {"code": "seekentity", "entityCodes": targets, "priority": priority, "movespeed": speed, "seekingRange": reach, "animation": "walk", "animationSpeed": pace, **more}


def eats(prey, damage, tier, speed, reach=14, animation="attack", pace=2, rest=(45000, 120000)):
    """Hunts now and then rather than all the time, so a cavern keeps its prey."""
    return [melee(prey, damage, tier, animation, 1.45), seek(prey, speed, reach, 1.4, pace, mincooldown=rest[0], maxcooldown=rest[1], initialMinCoolDown=10000, initialMaxCoolDown=60000)]


hit = {"code": "attack", "animation": "attack", "blendMode": "Add", "weight": 10}
extra = lambda *names: [{"code": n, "animation": n, "blendMode": "Average", "weight": 12} for n in names]
GLIRT_PREY = ["sod", "rumpet"]
mob("glirt", (0.7, 1.0), 0.75, 12, [melee(["player"], 3, 1), seek(["player"], .024, 18), *eats(GLIRT_PREY, 3, 1, .022), wander(0.01), idle, look],
    [mush("fieldmushroom", 0.6), mush("chanterelle", 0.3), mush("puffball", 0.3)], [hit], cls="RetroTaleGlirt", diet=GLIRT_PREY)
mob("glirt-blue", (1.05, 1.5), 1.15, 26, [melee(["player"], 6, 2, cooldown=(600, 1200), speed=1.7), seek(["player"], .037, 22, pace=2.8),
                                        *eats(GLIRT_PREY, 5, 2, .034, 18, pace=2.6), wander(0.014), idle, look],
    [mush("fieldmushroom", 1), mush("chanterelle", 0.6), mush("violetwebcap", 0.6)], [hit], cls="RetroTaleGlirt", diet=GLIRT_PREY,
    shape="glirt", size=1.5, weight=45, textures={"body": "glirt-blue-body", "face": "glirt-blue-face", "cap": "glirt-blue-cap", "leg": "glirt-leg"})

TIOLLIC_PREY = ["sod", "fwick", "fwick-baby"]
tiollic_drops = [mush("witchhat", 0.5), mush("violetwebcap", 0.5), mush("blacktrumpet", 0.4), mush("fieldmushroom", 1, 1, 1)]
butt = lambda targets, damage, priority=2: melee(targets, damage, 2, "headbutt", priority, (1200, 2200), 1100, 620, 1, knockbackStrength=1.5)
mob("tiollic", (0.8, 3.5), 3.0, 32, [butt(["player"], 6), seek(["player"], .016, 24, pace=1), butt(["drifter-normal", "drifter-deep"], 6, 1.48),
                                    seek(["drifter-normal", "drifter-deep"], .016, 16, 1.46, 1), *eats(TIOLLIC_PREY, 4, 1, .017, 14, "headbutt", 1.2),
                                    wander(0.008), idle, look],
    tiollic_drops, [hit, *extra("headbutt")], weight=60, diet=TIOLLIC_PREY)
mob("tiollic-spiny", (0.8, 6.9), 6.2, 64, [idle, look], tiollic_drops + [mush("deathcap", 1)], extra("attack", "scream"), weight=110, cls="RetroTaleSpinyTiollic",
    sounds={"hurt": "game:creature/shiver/hurt", "death": "game:creature/shiver/death"})

mob("sod", (0.5, 0.5), 0.35, 4, [
    {"code": "fleeentity", "entityCodes": ["glirt*", "tiollic*", "rumpet", "reishin*"], "priority": 2, "movespeed": 0.03, "seekingRange": 5, "fleeingDistance": 11,
     "animation": "walk", "animationSpeed": 2.5}, wander(0.012), idle, look],
    [mush("greencrackedrussula", 0.35)], cls="RetroTaleSod",
    sounds={"hurt": "game:creature/hare-hurt" , "death": "game:creature/hare-hurt"}, weight=3)

# Fwick: hare habits. Rumpet: hyena habits.
SCARY = ["player", "glirt*", "tiollic*", "rumpet", "reishin*"]
for code, scale, hp in (("fwick", 1, 5), ("fwick-baby", .5, 2)):
    mob(code, (0.6 * scale, 0.45 * scale), .3 * scale, hp, [
        {"code": "fleeentity", "entityCodes": SCARY, "priority": 2, "movespeed": 0.045, "seekingRange": 7, "fleeingDistance": 15, "instafleeOnDamageChance": 1,
         "animation": "walk", "animationSpeed": 3}, {"code": "getoutofwater", "priority": 1.4, "movespeed": .02, "animation": "walk"}, wander(0.01), idle, look],
        [mush("puffball", .4 * scale)], shape="fwick", size=scale, cls="RetroTaleFwick", weight=4 * scale,
        sounds={"hurt": "game:creature/hare-hurt", "death": "game:creature/hare-hurt"})
f = path("entities", "fungal", "fwick-baby.json")
baby = json.load(open(f))
baby["server"]["behaviors"].insert(3, {"code": "grow", "hoursToGrow": 96, "adultEntityCodes": ["retrotale:fwick"]})
json.dump(baby, open(f, "w"), indent=1)

RUMPET_PREY = ["sod", "fwick", "fwick-baby"]
mob("rumpet", (0.7, 1.1), .75, 12, [
    {"code": "fleeentity", "entityCodes": ["player", "reishin*"], "priority": 2.5, "movespeed": .04, "seekingRange": 12, "whenInEmotionState": "fleeondamage",
     "animation": "walk", "animationSpeed": 3, "sound": "game:creature/hyena/laugh"},
    melee(["player"], 5, 1, cooldown=(1500, 1500)), seek(["player"], .036, 10, pace=2.6, sound="game:creature/hyena/growl"), *eats(RUMPET_PREY, 4, 1, .034, 12, pace=2.6),
    {"code": "stayclosetoentity", "entityCode": "rumpet", "priority": 1.35, "movespeed": .02, "maxDistance": 10, "searchRange": 25, "animation": "walk", "animationSpeed": 1.5},
    wander(.008), idle, look], [mush("chanterelle", 1.5)], [hit], weight=30, diet=RUMPET_PREY,
    sounds={"hurt": "game:creature/hyena/hurt", "death": "game:creature/hyena/death", "idle": "game:creature/hyena/laugh"})

# Reishin: eats Glirt, Rumpet and Tiollic, fights rust creatures, above all Eidolons, and runs from Locusts.
REISHIN_PREY = ["glirt", "glirt-blue", "rumpet", "tiollic"]
RUST = ["drifter-*", "shiver-*", "bowtorn-*", "bell-*", "bulk", "tungster"]
def reishin(code, box, eye, hp, power, size, drops, textures=None):
    bite = lambda targets, priority: melee(targets, 9 * power, 3, "bite", priority, (900, 1700), 900, 480, 1.1, minDist=2.2 * size, minVerDist=2)
    stomp = lambda targets, priority: melee(targets, 13 * power, 3, "stomp", priority, (5000, 9000), 1500, 900, 1, minDist=2.6 * size, minVerDist=2, knockbackStrength=2.5)
    mob(code, box, eye, hp, [
        {"code": "fleeentity", "entityCodes": ["locust-*"], "priority": 3, "movespeed": .028, "seekingRange": 12, "fleeingDistance": 22, "animation": "walk", "animationSpeed": 1.6},
        stomp(["eidolon-*"], 2.7), bite(["eidolon-*"], 2.6), seek(["eidolon-*"], .026, 40, 2.5, 1.5),
        stomp(["player"], 2.2), bite(["player"], 2.1), seek(["player"], .021, 20, 1.6, 1.2), stomp(RUST, 1.58), bite(RUST, 1.55), seek(RUST, .021, 24, 1.5, 1.2),
        bite(REISHIN_PREY, 1.45), seek(REISHIN_PREY, .022, 18, 1.4, 1.2, mincooldown=60000, maxcooldown=180000, initialMinCoolDown=15000, initialMaxCoolDown=90000),
        wander(.008), idle, look], drops, extra("bite", "stomp", "gas"), weight=700 * size, cls="RetroTaleReishin", diet=REISHIN_PREY, shape="reishin", size=size, textures=textures,
        sounds={"hurt": "game:creature/bear/hurt", "death": "game:creature/bear/flee"})


reishin("reishin", (2.8, 3.0), 1.9, 90, 1, 1, [mush("elfinsaddle", 3, 1, 1)])
reishin("reishin-jelly", (4.7, 5.1), 3.2, 220, 1.4, 1.7, [mush("elfinsaddle", 6, 1, 2)], {"skin": "reishin-jelly", "face": "reishin-jelly-face", "cut": "reishin-jelly-cut"})

# The hole itself (server logic in FungalHoleEntity).
hole_entity = {
    "code": "fungalhole", "class": "RetroTaleFungalHole", "hitboxSize": {"x": 2, "y": 0.25}, "weight": 1000,
    "client": {"renderer": "Shape", "shape": {"base": "retrotale:entity/fungal/fungalhole"}, "behaviors": [{"code": "interpolateposition"}]},
    "server": {"behaviors": []},
}
json.dump(hole_entity, open(path("entities", "fungal", "fungalhole.json"), "w"), indent=1)

# ---------------------------------------------------------------- creative spawners
for code, icon in [("glirt", "glirt-face"), ("tiollic", "tiollic-face"), ("sod", "sod-cap"), ("fungalhole", "fungalhole"), ("glirt-blue", "glirt-blue-face"),
                   ("tiollic-spiny", "tiollic-spiny-face"), ("fwick", "fwick-shell"), ("rumpet", "rumpet-face"), ("reishin", "reishin-face"), ("reishin-jelly", "reishin-jelly-face")]:
    item = {"code": "creature-" + code, "class": "ItemCreature", "maxstacksize": 64,
            "shape": {"base": "game:item/creature/spawnegg" if False else "game:item/flatitem"},
            "textures": {"layer": {"base": "retrotale:entity/fungal/" + icon}} if False else None,
            "texture": {"base": "retrotale:entity/fungal/" + icon},
            "creativeinventory": {"general": ["*"], "creatures": ["*"], "almostmods": ["*"]}}
    item = {k: v for k, v in item.items() if v is not None}
    item.pop("shape")
    json.dump(item, open(path("itemtypes", "fungal", "creature-" + code + ".json"), "w"), indent=1)
print("fungal assets generated")
