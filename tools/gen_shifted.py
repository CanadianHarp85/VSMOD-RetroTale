#!/usr/bin/env python3
"""Generates the Lycuv, the Mutant Factor and Voidbramble for the Shifted disc. Run from the repo root: python3 tools/gen_shifted.py
Descriptions come from docs/DISC_SPECS.md."""
import colorsys
from creature_lib import *

COLORS = {"red": (236, 44, 56), "orange": (255, 138, 24), "yellow": (255, 222, 40), "lime": (142, 236, 44), "teal": (28, 220, 170),
          "sky": (46, 170, 255), "blue": (64, 76, 246), "violet": (164, 62, 250), "pink": (255, 78, 190)}


def tile(c):
    """A flat bright face with a pale upper-left edge and a dark lower-right edge, like a toy block."""
    def f(im, r):
        hi, lo = [min(255, v + 56) for v in c], [int(v * .62) for v in c]
        px(im, [(i, 0) for i in range(16)] + [(0, i) for i in range(16)], hi)
        px(im, [(i, 15) for i in range(16)] + [(15, i) for i in range(16)], lo)
        px(im, [(i, 14) for i in range(2, 15)] + [(14, i) for i in range(2, 15)], [int(v * .82) for v in c])
    return f


for i, (name, c) in enumerate(COLORS.items()):
    tex("lycuv-" + name, c, 5, 300 + i, tile(c))
C, STEP = 3.7, 3.35
names = list(COLORS)


def cube(i, frm, kids, front=None):
    color = names[i % len(names)]
    # Two smaller cubes ride on every link.
    small = [el(f"bit{i}a", [.6 + i % 3 * .5, C - .35, .3 + i % 2 * 1.3], [1.5, 1.5, 1.5], names[(i + 3) % 9], glow=90),
             el(f"bit{i}b", [1 + i % 2 * .6, .5 + i % 3 * .5, C - .4 if i % 2 else -1], [1.4, 1.4, 1.4], names[(i + 5) % 9], glow=90)]
    return el(f"c{i}", frm, [C, C, C], color, small + kids, pivot=[C / 2, C / 2, C / 2], glow=70)


tentacle = None
for k in reversed(range(5)):
    s = 1.7 - k * .2
    tentacle = el(f"t{k}", [-1.35, 1.1 - k * .05, .1] if k else [-1.2, C - .9, 1], [s, s, s], names[(k * 2 + 1) % 9], [tentacle] if tentacle else None,
                  pivot=[s, s / 2, s / 2], rot=(0, 0, -34 if k in (1, 2) else 18 if k else -14), glow=120)
front = [el("eyeR", [-.2, 1.7, .5], [.5, 1, .9], "ink"), el("eyeL", [-.2, 1.7, 2.3], [.5, 1, .9], "ink"), tentacle]
tex("lycuv-ink", (18, 12, 26), 4, 320)
node = None
for i in range(4):
    lift = (1.1, .9, .5, .2)[i]
    kids = front if i == 0 else [node]
    node = cube(i, [-STEP, lift, (-.5, .6, -.4, .3)[i]], kids)
back = None
for i in reversed(range(5, 9)):
    back = cube(i, [STEP, (0, 0, -.1, 0)[i - 5], (.5, -.6, .5, -.3)[i - 5]], [back] if back else [])
root = cube(4, [8 - C / 2, .4, 8 - C / 2], [node, back])

R = random.Random(7)


def slide(reach, turn):
    """Every link slips along its neighbour, so the chain never breaks."""
    k = {f"c{i}": key(oy=round(R.uniform(0, reach) if i in (0, 1, 2, 3) else R.uniform(-.1, reach * .5), 2), oz=round(R.uniform(-reach, reach), 2), ry=round(R.uniform(-turn, turn), 1)) for i in range(9)}
    k["c4"] = key(oy=round(R.uniform(0, reach * .5), 2), oz=0, ry=0)
    k.update({f"bit{i}{s}": key(ox=round(R.uniform(-.8, .8), 2), oy=round(R.uniform(-.3, .3), 2), oz=round(R.uniform(-.6, .6), 2)) for i in range(9) for s in "ab"})
    k.update({f"t{j}": key(rz=round(R.uniform(-turn * 2, turn * 2), 1), ry=round(R.uniform(-turn * 1.5, turn * 1.5), 1)) for j in range(5)})
    return k


def shuffle(code, frames, steps, reach, turn):
    first = slide(reach, turn)
    return anim(code, frames, [(0, first)] + [(frames * s // steps, slide(reach, turn)) for s in range(1, steps)] + [(frames - 1, first)])


def wave(phase):
    return {f"c{i}": key(ry=round(15 * math.sin(phase + i * .9), 1)) for i in (0, 1, 2, 3, 5, 6, 7, 8)}


tail = lambda z, y=0: {f"t{j}": key(rz=z, ry=y) for j in range(5)}
shape("lycuv", {**{n: "lycuv-" + n for n in names}, "ink": "lycuv-ink"}, root, [
    shuffle("idle", 180, 5, .55, 5), shuffle("frenzy", 60, 6, 1.1, 12),
    anim("walk", 40, [(0, wave(0)), (10, wave(math.pi / 2)), (20, wave(math.pi)), (30, wave(math.pi * 1.5)), (39, wave(math.pi * 2))]),
    anim("lash", 27, [(0, tail(0)), (8, tail(-34, 8)), (13, tail(26, -4)), (18, tail(20, 0)), (26, tail(0))], "Stop"),
    anim("die", 30, [(0, {f"c{i}": key(oy=0, rz=0, ry=0) for i in range(9)}), (29, {**{f"c{i}": key(oy=(-.9 if i < 4 else -.2), rz=(-1) ** i * 24, ry=(-1) ** i * 34) for i in range(9) if i != 4}, "c4": key(oy=-.6, rz=0, ry=20)})], "Hold")],
      (C / 2, C / 2, C / 2))
creature("lycuv", (1, .9), .7, 90, [], [item_drop("retrotale:mutant-factor")], "RetroTaleLycuv",
         [clip("frenzy", 4), clip("lash", 14)], weight=300, step=2.1, decay=24, despawn=False,
         sounds={"hurt": "game:block/glass", "death": "game:block/glass"}, tags=("habitat-land",))
spawner("lycuv", "retrotale:entity/creature/lycuv-violet")


# ================================================================ Mutant Factor
def mutant(im, r):
    for y in range(16):
        for x in range(16):
            d = math.hypot(x - 7.5, y - 7.5)
            wobble = 5.9 + 1.2 * math.sin(math.atan2(y - 7.5, x - 7.5) * 5)
            if d > wobble:
                im.putpixel((x, y), (0, 0, 0, 0)); continue
            h = (math.atan2(y - 7.5, x - 7.5) / math.tau + d * .07) % 1
            v = .45 if d > wobble - 1.1 else 1 if d > 2 else .95
            c = colorsys.hsv_to_rgb(round(h * 7) / 7, .2 if d < 2 else .78, v)
            px(im, [(x, y)], [int(q * 255) for q in c])


tex("mutant-factor", (0, 0, 0), 0, 330, mutant, kind="item")
item("mutant-factor", stack=1, **{"class": "RetroTaleMutantFactor"}, attributes={"hephtechFactor": "mutant", "hephtechFactorText": "retrotale:factor-mutant"})


# ================================================================ Voidbramble
def canes(im, r):
    for y in range(16):
        for x in range(16):
            im.putpixel((x, y), (0, 0, 0, 0))
    for _ in range(5):
        x, y, lean = r.uniform(1, 15), 15, r.uniform(-.7, .7)
        while y >= r.randint(-1, 2):
            c = r.choice(((44, 22, 62), (58, 30, 80), (32, 16, 46)))
            px(im, [(int(x) % 16, y)], c)
            px(im, [(int(x + 1) % 16, y)], [int(v * .7) for v in c])
            if r.random() < .3:
                px(im, [((int(x) + r.choice((-1, 2))) % 16, y)], (170, 96, 214))
            x, y = x + lean, y - 1
            lean = max(-1, min(1, lean + r.uniform(-.4, .4)))


for n in (1, 2, 3):
    tex(f"voidbramble{n}", (0, 0, 0), 0, 340 + n, canes, folder="shifted", kind="block")
dump({"code": "voidbramble", "class": "RetroTaleVoidbramble", "creativeinventory": {"general": ["*"], "flora": ["*"], "almostmods": ["*"]},
      "blockmaterial": "Plant", "drawtype": "JSON", "shape": {"base": "retrotale:block/shifted/voidbramble"},
      "textures": {"canes": {"base": "retrotale:block/shifted/voidbramble1", "alternates": [{"base": "retrotale:block/shifted/voidbramble2"}, {"base": "retrotale:block/shifted/voidbramble3"}]}},
      "renderpass": "OpaqueNoCull", "randomizeRotations": True, "randomDrawOffset": True, "sidesolid": {"all": False}, "sideopaque": {"all": False}, "sideao": {"all": False},
      "lightAbsorption": 1, "resistance": 1.6, "replaceable": 900, "collisionbox": None, "walkspeedmultiplier": .45, "rainPermeable": True,
      "combustibleProps": {"burnTemperature": 600, "burnDuration": 12},
      "sounds": {"place": "game:block/plant", "break": "game:block/plant", "hit": "game:block/plant", "inside": "game:walk/inside/leafybush*"},
      "drops": [{"type": "item", "code": "game:stick", "quantity": {"avg": 1, "var": .5}}]}, "blocktypes", "voidbramble.json")


def plane(name, turn, z=8, shift=0, lean=0):
    f = {s: {"texture": "#canes", "uv": u, "windMode": [2, 2, 0, 0]} for s, u in (("north", [16, 0, 0, 16]), ("south", [0, 0, 16, 16]))}
    return {"name": name, "from": [-1 + shift, 0, z], "to": [17 + shift, 17, z], "rotationOrigin": [8, 0, 8], "rotationY": turn, "rotationX": lean, "shade": False, "faces": f}


dump({"textureWidth": 16, "textureHeight": 16, "textures": {"canes": "retrotale:block/shifted/voidbramble1"},
      "elements": [plane("a", 45), plane("b", -45), plane("c", 10, 4, 0, 14), plane("d", 98, 12, 0, -14)]}, "shapes", "block", "shifted", "voidbramble.json")
