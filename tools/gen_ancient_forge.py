#!/usr/bin/env python3
"""Generates The Ancient Forge: the broken fixtures, three ruined versions of the Vulcan Forge's house and the world generation entry.
Run from the repo root: python3 tools/gen_ancient_forge.py. The ruins follow House() in src/VulcanVolcano.cs block for block before they decay.
Coordinates: u runs along the front wall (-9..9), v from the front (-1) to the back (13), y from the bed of the magma (0).
Three levels: the magma under the collapsed middle, the forge in the basement with its floor at y 6, and the ruined house with its floor level with the ground at y 12."""
import base64, json, math, os, random, struct
from PIL import Image

A = "assets/retrotale/"
TEX = A + "textures/block/ancientforge/"
WIDE, DEEP, FLOOR, GROUND, TOP = 8, 12, 6, 12, 25
# Empty ground around the house that belongs to the ruin. The game keeps trees off it.
MARGIN = 3
SIDES = ["north", "east", "south", "west"]
TURN = {"north": 0, "east": 270, "south": 180, "west": 90}


def dump(path, data, indent=1):
    os.makedirs(os.path.dirname(A + path), exist_ok=True)
    with open(A + path, "w") as f:
        json.dump(data, f, indent=indent)
        f.write("\n")


# ---------------------------------------------------------------- textures: the Vulcan Forge's own, gone cold
def cold(source, name, seed, grey, dark, cracks):
    r, im = random.Random(seed), Image.open(A + "textures/block/vulcan/" + source + ".png").convert("RGBA")
    w, h = im.size
    for x in range(w):
        for y in range(h):
            p = im.getpixel((x, y))
            mean = sum(p[:3]) / 3
            im.putpixel((x, y), tuple(max(0, min(255, int((c * (1 - grey) + mean * grey) * dark + r.uniform(-7, 7)))) for c in p[:3]) + (p[3],))
    for _ in range(cracks):
        x, y = r.randrange(w), r.randrange(h)
        for _ in range(r.randrange(w // 3, w)):
            p = im.getpixel((x, y))
            im.putpixel((x, y), tuple(int(c * .45) for c in p[:3]) + (p[3],))
            x, y = (x + r.choice((-1, 0, 1))) % w, (y + 1) % h
    os.makedirs(TEX, exist_ok=True)
    im.save(TEX + name + ".png")


for n, part in enumerate(("base", "chimney", "front", "inside")):
    cold("bloomery-" + part, part, n, .4, .92, 3)
cold("furnace", "furnace", 8, .3, .85, 3)
cold("molten", "slag", 9, .92, .28, 2)
# The stand of the anvil still holds some of its heat, as thin glowing cracks.
cold("furnace", "anvilstand", 10, .3, .6, 2)
stand, r = Image.open(TEX + "anvilstand.png"), random.Random(5)
for _ in range(5):
    x, y = r.randrange(stand.width), r.randrange(stand.height)
    for _ in range(stand.width // 2):
        stand.putpixel((x, y), (255, r.randrange(110, 170), 40, 255))
        x, y = (x + r.choice((-1, 0, 1))) % stand.width, (y + r.choice((0, 1))) % stand.height
stand.save(TEX + "anvilstand.png")


# ---------------------------------------------------------------- shapes
def cube(name, a, b, texture, inner=None, inside=(), glow=0):
    faces = {}
    for face, (i, j) in {"north": (0, 1), "south": (0, 1), "east": (2, 1), "west": (2, 1), "up": (0, 2), "down": (0, 2)}.items():
        # The picture stays where it was on the whole block, so a broken wall still shows its bricks.
        u = (a[i] % 16, 16 - b[j]) if j == 1 else (a[i] % 16, a[j] % 16)
        u = [max(0, min(16 - (b[k] - a[k]), c)) for c, k in zip(u, (i, j))]
        faces[face] = {"texture": "#" + (inner if face in inside else texture), "uv": [u[0], u[1], u[0] + b[i] - a[i], u[1] + b[j] - a[j]], **({"glow": glow} if glow else {})}
    return {"name": name, "from": a, "to": b, "faces": faces}


def shape(name, elements):
    dump(f"shapes/block/ancientforge/{name}.json", {"textureWidth": 16, "textureHeight": 16, "textures": {}, "elements": elements})


def ring(r, low, high, lo=0, hi=16, step=4, gate=True, outer="base", front="front", inner="inside"):
    """A square wall of columns that each broke off at their own height. The gate is the fire hole in the south side."""
    out = []
    for x in range(lo, hi, step):
        for z in range(lo, hi, step):
            edge = [s for s, on in (("west", x == lo), ("east", x == hi - step), ("north", z == lo), ("south", z == hi - step)) if on]
            if not edge:
                continue
            # The back stands higher than the front, as if the wall had been pushed in.
            height = max(1, min(16, round(r.uniform(low, high) + (2 if z == lo else 0), 1)))
            bottom = 4 if gate and z == hi - step and lo < x < hi - step else 0
            if height <= bottom + 1:
                continue
            opposite = {"west": "east", "east": "west", "north": "south", "south": "north"}
            inside = [opposite[s] for s in edge] + ["up"]
            out.append(cube(f"c{x}-{z}", [x, bottom, z], [x + step, height, z + step], front if z == hi - step else outer, inner, inside))
    return out


def rubble(r, count, texture, lo=1, hi=15, high=3):
    out = []
    for i in range(count):
        size = [r.uniform(1.5, 3.5), r.uniform(1, high), r.uniform(1.5, 3.5)]
        x, z = r.uniform(lo, hi - size[0]), r.uniform(lo, hi - size[2])
        e = cube(f"bit{i}", [round(x, 1), 0, round(z, 1)], [round(x + size[0], 1), round(size[1], 1), round(z + size[2], 1)], texture)
        out.append({**e, "rotationOrigin": [round(x, 1), 0, round(z, 1)], "rotationY": r.choice((-22.5, 0, 22.5))})
    return out


r = random.Random(23)
shape("bloomery-cracked", ring(r, 11, 16) + rubble(r, 3, "base", 4, 12))
shape("bloomery-broken", ring(r, 5, 12) + rubble(r, 6, "base", 4, 12))
shape("bloomery-collapsed", ring(r, 1, 5, gate=False) + rubble(r, 11, "base", 0, 16, 4))
shape("chimney-standing", ring(r, 4, 9, 2, 14, 3, False, "chimney", "chimney"))
# The fallen chimney lies on its side, so the same jagged ring runs along z.
fallen = []
for x in range(2, 14, 3):
    for y in range(0, 12, 3):
        if x in (2, 11) or y in (0, 9):
            a, b = round(r.uniform(1, 4), 1), round(r.uniform(9, 14), 1)
            fallen.append(cube(f"c{x}-{y}", [x, y, a], [x + 3, y + 3, b], "chimney"))
shape("chimney-fallen", fallen + rubble(r, 4, "chimney", 0, 16, 2))
furnace = [cube("foot", [0, 0, 0], [16, 2, 16], "stone"), cube("slag", [3, 2, 3], [13, 3.5, 13], "slag")]
furnace += [{**e, "name": "w" + e["name"]} for e in ring(r, 4, 13, gate=False, outer="stone", front="stone", inner="slag") if e["to"][1] > 2]
furnace += [{**cube("rim", [2, 3, 8], [4, 4.5, 20], "iron"), "rotationOrigin": [3, 3, 14], "rotationX": -12, "rotationY": 35}]
furnace += [cube("spill", [5, 0, 15], [11, 1, 20], "slag"), cube("spill2", [6, 1, 15], [10, 2, 18], "slag")]
shape("furnace", furnace)
shape("forge", [{**e, "name": "f" + e["name"]} for e in ring(r, 3, 12, 1, 15, 2, False, "forge", "forge", "coal")] +
      [cube("ash", [3, 0, 3], [13, 2.5, 13], "coal")] + rubble(r, 4, "forge", 3, 13, 4))

# The anvil split behind the waist. Its horn end lies beside the foot.
shape("anvil", [cube("foot", [3, 0, 2], [13, 3, 14], "iron"), cube("waist", [5, 3, 4], [11, 7, 12], "iron"),
                cube("face", [4, 7, 0], [12, 12, 7], "iron"), cube("edge", [4, 7, 7], [9, 12, 9], "iron"), cube("edge2", [4, 7, 9], [7, 10, 11], "iron"),
                {**cube("horn", [10, 3, 8], [15, 7, 16], "iron"), "rotationOrigin": [12, 3, 12], "rotationY": 22.5, "rotationX": 12}])

# ---------------------------------------------------------------- blocks
sounds = {"walk": "game:walk/stone", "place": "game:block/ceramicplace",
          "byTool": {"Pickaxe": {"hit": "game:block/rock-hit-pickaxe", "break": "game:block/rock-break-pickaxe"}}}
own = lambda **names: {k: {"base": ("retrotale:block/ancientforge/" + v) if ":" not in v else v} for k, v in names.items()}
box = lambda height, edge=0: {"x1": edge, "y1": 0, "z1": edge, "x2": 1 - edge, "y2": height, "z2": 1 - edge}


def block(code, shape_, textures, height, edge=0, material="Ceramic", **more):
    dump(f"blocktypes/{code}.json", {"code": code, "blockmaterial": material, **shape_, "textures": textures,
         "creativeinventory": {"general": ["*"], "almostmods": ["*"]}, "replaceable": 400, "resistance": 3, "lightAbsorption": 0, "sounds": sounds,
         "collisionbox": box(height, edge), "selectionbox": box(height, edge), "sideopaque": {"all": False}, "sidesolid": {"all": False},
         "attributes": {"mapColorCode": "settlement"}, **more})


STATES = {"cracked": .9, "broken": .6, "collapsed": .25}
turned = {"behaviors": [{"name": "HorizontalOrientable"}]}
facing = {"code": "side", "loadFromProperties": "game:abstract/horizontalorientation"}
block("brokenvulcanbloomery", {"shapeByType": {f"*-{d}-{s}": {"base": f"retrotale:block/ancientforge/bloomery-{d}", "rotateY": TURN[s]} for d in STATES for s in SIDES}},
      own(base="base", front="front", inside="inside"), .25, creativeinventory={"general": ["*-north"], "almostmods": ["*-north"]},
      variantgroups=[{"code": "damage", "states": list(STATES)}, facing], **turned,
      collisionboxByType={f"*-{d}-*": box(h) for d, h in STATES.items()}, selectionboxByType={f"*-{d}-*": box(h) for d, h in STATES.items()})
block("brokenvulcanchimney", {"shapeByType": {f"*-{d}-{s}": {"base": f"retrotale:block/ancientforge/chimney-{d}", "rotateY": TURN[s]} for d in ("standing", "fallen") for s in SIDES}},
      own(chimney="chimney", inside="inside"), .6, .1, creativeinventory={"general": ["*-north"], "almostmods": ["*-north"]},
      variantgroups=[{"code": "damage", "states": ["standing", "fallen"]}, facing], **turned)
for code, parts, textures, height in (
        ("brokenmoltenfurnace", "retrotale:block/ancientforge/furnace", own(stone="furnace", slag="slag", iron="game:block/metal/tarnished/rusty-iron"), .6),
        ("brokenforge", "retrotale:block/ancientforge/forge", own(forge="game:block/stone/forge/forge", coal="game:block/stone/forge/coal-dust"), .5),
        ("brokenanvil", "retrotale:block/ancientforge/anvil", own(iron="game:block/metal/tarnished/iron"), .75)):
    block(code, {"shapeByType": {f"*-{s}": {"base": parts, "rotateY": TURN[s]} for s in SIDES}}, textures, height, .06, "Stone" if code != "brokenanvil" else "Metal",
          creativeinventory={"general": ["*-north"], "almostmods": ["*-north"]}, variantgroups=[facing], **turned)
dump("blocktypes/ancientforgefill.json", {"code": "ancientforgefill", "blockmaterial": "Ceramic", "variantgroups": [{"code": "type", "states": ["lava", "air"]}],
     "attributes": {"handbook": {"exclude": True}}, "textures": {"all": {"base": "retrotale:block/ancientforge/slag"}},
     # Lava's own light, since block light is worked out before the swap.
     "lightHsvByType": {"*-lava": [2, 5, 8]}, "replaceable": 100, "resistance": 1, "lightAbsorption": 0, "rainPermeable": True, "sounds": sounds, "drops": []})
CHEST = "game:block/wood/chest/aged/"
block("ancientstrongbox", {"shapeByType": {f"*-{s}": {"base": "game:block/wood/chest/collapsed1", "rotateY": TURN[s]} for s in SIDES}},
      own(corners=CHEST + "corners", floor=CHEST + "floor", lid=CHEST + "lid", sides=CHEST + "sides"), .6, .06, "Metal", **{"class": "RetroTaleAncientStrongbox"},
      creativeinventory={"general": ["*-north"], "almostmods": ["*-north"]}, variantgroups=[facing], **turned, resistance=2,
      attributes={"mapColorCode": "settlement", "loot": {
          "metal": [{"code": "game:metalbit-iron", "chance": 1, "min": 6, "max": 14}, {"code": "game:metalbit-copper", "chance": .7, "min": 5, "max": 12},
                    {"code": "game:ingot-steel", "chance": .2, "min": 1, "max": 1}, {"code": "game:ingot-meteoriciron", "chance": .15, "min": 1, "max": 1}],
          # One manual at most. Manuals belong to Hephaestus Technique, so without that mod the box only holds metal.
          "manualChance": .35,
          "manuals": ["hephtech:smithmanual-" + m for m in ("pommel", "curvedblades", "blocking", "minerologist", "spears", "greatsword", "greataxe")]}})

# The stand under the broken anvil is what leads to the Vulcan Forge (src/AncientAnvil.cs), so nobody can break it or take it home.
dump("blocktypes/ancientanvilstand.json", {"code": "ancientanvilstand", "class": "RetroTaleAncientAnvilStand", "entityclass": "RetroTaleAncientAnvilStand", "blockmaterial": "Stone",
     "creativeinventory": {"general": ["*"], "almostmods": ["*"]}, "shape": {"base": "game:block/basic/cube"}, "textures": own(all="anvilstand"),
     "replaceable": 50, "resistance": 9999999, "lightAbsorption": 99, "lightHsv": [4, 5, 6], "sounds": sounds, "drops": [], "attributes": {"mapColorCode": "settlement"}})
# The game's own ladders are wood, which the magma could set on fire.
rung = lambda extra: {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": 1, "z2": .1875, "rotateYByType": {f"*-{s}": TURN[s] for s in SIDES}, **extra}
dump("blocktypes/ancientladder.json", {"code": "ancientladder", "behaviors": [{"name": "Ladder"}], "variantgroups": [{"code": "material", "states": ["iron"]}, facing],
     "shapeByType": {f"*-{s}": {"base": "game:block/wood/ladder-plank", "rotateY": TURN[s]} for s in SIDES}, "textures": own(all="game:block/metal/tarnished/rusty-iron"),
     "attributes": {"ignoreServerReplaceableTest": True, "mapColorCode": "settlement"}, "creativeinventory": {"general": ["*-north"], "almostmods": ["*-north"]},
     "blockmaterial": "Metal", "replaceable": 500, "resistance": 2, "lightAbsorption": 0, "rainPermeable": True, "climbable": True,
     "sidesolid": {"all": False}, "sideopaque": {"all": False}, "sideao": {"all": False}, "collisionbox": rung({}), "selectionbox": rung({}),
     "sounds": {"place": "game:block/chute", "hit": "game:block/chute", "break": "game:block/chute", "walk": "game:walk/stone"}})

# ---------------------------------------------------------------- the ruins
BRICK, CRACK, AGED, CLINK, COBBLE = "stonebricks-basalt", "crackedstonebricks-basalt", "agedstonebricks-basalt", "claybricks-clinkerrough", "cobblestone-basalt"
SLAB, STONES, GRATE, IRON = "cobblestoneslab-basalt-down-free", "loosestones-basalt-free", "refractorybrickgrating-good-tier1", "metalblock-new-riveted-iron"
ROCK, OBSIDIAN, MAGMA, LAVA, FILLER = "rock-basalt", "rock-obsidian", "retrotale:magma", "lava-still-7", "meta-filler"
STAND, LADDER, DOOR = "retrotale:ancientanvilstand", "retrotale:ancientladder-iron-", "trapdoor-plate-rusted-1"
# These two hold the place of the lava and of the air until ponds and trees are done. src/AncientForge.cs then swaps them.
LATER_LAVA, LATER_AIR = "retrotale:ancientforgefill-lava", "retrotale:ancientforgefill-air"
# Nothing here may be partly open, or lava runs out through it.
SOLID = {BRICK, CRACK, AGED, CLINK, COBBLE, ROCK, OBSIDIAN, MAGMA, STAND}


def ruin(seed, flip):
    r = random.Random(seed)
    cells, free = {}, set()
    worn = lambda whole: whole if (k := r.random()) < .3 else CRACK if k < .7 else AGED if whole == BRICK or k < .8 else COBBLE
    wall_stone = lambda post, low: worn(BRICK) if post else worn(COBBLE) if low else CLINK if r.random() < .75 else CRACK
    waves = [(r.uniform(.5, .9), r.uniform(0, 7), r.uniform(.1, .22)) for _ in range(3)]
    pillar = lambda u, v: v % 4 == 0 if abs(u) == WIDE else abs(u) % 4 == 0 and not (v == DEEP and u == 0)

    def pit(u, v):
        """Below 1 is lava, and up to about 1.4 the ground under the basement is hollow."""
        turn = math.atan2(v - 6, u)
        far = 0 if abs(u) <= WIDE - 4 and 4 <= v <= DEEP - 4 else 1.05
        return max(far, math.hypot(u / 3.6, (v - 6) / 2.5) + sum(h * math.sin((i + 2) * turn + p) for i, (_, p, h) in enumerate(waves)) * .8)

    slope = lambda v: min(v + 1, DEEP + 1 - v)
    roofed = lambda u, v: u < -4.5 + 1.3 * math.sin(v * 1.7 + seed) and r.random() > .07
    for u in range(-WIDE, WIDE + 1):
        for v in range(DEEP + 1):
            deep, post = pit(u, v), pillar(u, v)
            for y in range(GROUND + 1, TOP):
                free.add((u, y, v))
            if abs(u) == WIDE or v in (0, DEEP):
                for y in range(3, GROUND + 1):
                    cells[u, y, v] = COBBLE if y < FLOOR else worn(BRICK) if y == GROUND else wall_stone(post, y == FLOOR + 1)
                full = GROUND + 4 + slope(v)
                # The left gable still carries its roof. From there the walls come down towards the right.
                left = full if u < -4 else GROUND + (6.2 - .28 * (u + 4)) + 1.6 * math.sin(u * .9 + v * .7 + seed) + r.uniform(-.8, .8) + (1.5 if post else 0)
                for y in range(GROUND + 1, min(full, int(left)) + 1):
                    h = y - GROUND
                    gap = v == 0 and abs(u) <= 1 and h <= 3 or abs(u) != WIDE and abs(u) == 6 and h in (2, 3) or v == DEEP and abs(u) <= 1 and h in (2, 3, 4) \
                        or abs(u) == WIDE and (v % 4 == 2 and h in (4, 5) or v == DEEP // 2 and h in (8, 9))
                    if not gap:
                        cells[u, y, v] = wall_stone(post, h == 1)
                continue
            # The floor of the house is the ceiling of the basement.
            cells[u, GROUND, v] = worn(COBBLE if abs(u) in (1, 5) or v in (1, 10) else BRICK)
            for y in range(FLOOR + 1, GROUND):
                free.add((u, y, v))
            if u in (-4, 0, 4) and r.random() < .9:
                cells[u, GROUND - 1, v] = IRON
            if deep < 2.1:
                for y in range(0, FLOOR):
                    cells[u, y, v] = OBSIDIAN if r.random() < .25 else MAGMA if r.random() < .3 and deep < 1.45 else ROCK
                cells[u, FLOOR, v] = CRACK if r.random() < .6 else COBBLE
                if deep < 1.4:
                    # Two blocks of room above the magma. Around the hole the floor still hangs over it.
                    free.update({(u, 4, v), (u, 5, v)})
                    del cells[u, 4, v], cells[u, 5, v]
                    if deep < 1:
                        cells[u, 0, v] = cells[u, 1, v] = MAGMA
                        cells[u, 2, v] = cells[u, 3, v] = LAVA
                    if deep < 1.1 or r.random() < .35:
                        del cells[u, FLOOR, v]
                        free.add((u, FLOOR, v))
            else:
                cells[u, FLOOR - 1, v] = COBBLE
                # The grates that lava once ran under.
                cells[u, FLOOR, v] = GRATE if abs(u) == 3 and 3 <= v <= 8 and r.random() < .5 else worn(COBBLE if abs(u) in (1, 5) or v in (1, 10) else BRICK)
    # The anvil stayed on its own pillar in the middle of the magma.
    for y in range(4):
        cells[0, y, 6] = ROCK
    cells[0, 4, 6] = STAND
    cells[0, 5, 6] = "retrotale:brokenanvil-" + r.choice(SIDES)
    # Two blocks wide, the fallen floor makes a way down to the magma and back up.
    for u in (2, 3):
        near = next(v for v in range(6, 0, -1) if pit(u, v) >= 1)
        assert near >= 3
        for step, v in enumerate((near, near - 1)):
            for y in range(4, 6):
                cells.pop((u, y, v), None)
                free.add((u, y, v))
            for y in range(4, 5 + step):
                cells[u, y, v] = COBBLE if r.random() < .6 else CRACK
            cells.pop((u, FLOOR, v), None)
            free.add((u, FLOOR, v))
        cells[u, FLOOR, near - 2] = CRACK

    for u in range(-WIDE - 1, WIDE + 2):
        for v in range(-1, DEEP + 2):
            if roofed(u, v):
                y = GROUND + 5 + slope(v)
                cells[u, y, v] = "slantedroofingridge-slate-we-free" if v == DEEP // 2 else f"slantedroofing-slate-{'south' if v < DEEP // 2 else 'north'}-free"
    for v in range(1, DEEP):
        if (-4, GROUND + 5 + slope(v), v) in cells and GROUND + 5 + slope(v) > GROUND + 6:
            cells[-4, GROUND + 6, v] = IRON
    # One chimney stack still stands, from the forge below up through the roof. The other came down.
    for y in range(FLOOR + 3, GROUND + 12):
        cells[-3, y, DEEP - 1] = worn(BRICK)

    def put(floor, u, v, code):
        if cells.get((u, floor, v)) in SOLID | {GRATE} and (u, floor + 1, v) not in cells:
            cells[u, floor + 1, v] = code
            return True
        return False

    # The metal doors lie on the floor of the house, in the back where the roof is gone. Iron ladders lead down from them.
    hatch = {(5, DEEP - 1): 1, (6, DEEP - 1): -1}
    for u, v in hatch:
        for y in range(FLOOR + 1, GROUND + 1):
            cells[u, y, v] = LADDER + "south"
        cells[u, GROUND + 1, v] = DOOR
    # Nothing lies in front of the chests.
    lids = {(-6, DEEP - 2), (5, 2)}
    by_doors = lambda u, v: 3 < u < 8 and v > DEEP - 4

    states = ["cracked"] * 2 + ["broken"] * 3 + ["collapsed"] * 3
    r.shuffle(states)
    for v in (2, 4, 7, 9):
        for side in (-1, 1):
            state = states.pop()
            if put(FLOOR, 7 * side, v, f"retrotale:brokenvulcanbloomery-{state}-{'east' if side > 0 else 'west'}") and state == "cracked":
                cells[7 * side, FLOOR + 2, v] = "retrotale:brokenvulcanchimney-standing-north"
            elif state == "broken" and (5 * side, v) not in lids:
                put(FLOOR, 5 * side, v, "retrotale:brokenvulcanchimney-fallen-" + r.choice(SIDES))
    put(FLOOR, -3, DEEP - 1, "retrotale:brokenforge-north")
    put(FLOOR, 3, DEEP - 1, "retrotale:brokenforge-south")
    put(FLOOR, 0, DEEP - 1, "retrotale:brokenmoltenfurnace-north")
    # With Lost Relics, src/AncientForge.cs turns both into Ancient Chests.
    put(FLOOR, -6, DEEP - 1, "retrotale:ancientstrongbox-north")
    put(FLOOR, 5, 1, "retrotale:ancientstrongbox-south")
    for floor in (FLOOR, GROUND):
        for u in range(-WIDE + 1, WIDE):
            for v in range(1, DEEP):
                clear = by_doors(u, v) or floor == FLOOR and (u, v) in lids or abs(u) <= 1 and v < 3 or floor == FLOOR and u in (2, 3) and v < 4
                if (floor == GROUND or pit(u, v) > 1.5) and not clear and r.random() < ((.3 if u > -4 else .1) if floor == GROUND else .1):
                    k = r.random()
                    if put(floor, u, v, STONES if k < .4 else SLAB if k < .7 else COBBLE if k < .9 else CLINK) and k >= .7 and r.random() < .3:
                        cells[u, floor + 2, v] = SLAB

    check(cells, seed)
    for at in free:
        cells.setdefault(at, LATER_AIR if at[1] < GROUND + 4 else FILLER)
    cells = {at: LATER_LAVA if code == LAVA else code for at, code in cells.items()}
    # The game measures a turned ruin by its outermost blocks, so the corners of the empty ground need one each. They end up as air, high above it.
    for u in (-WIDE - 1 - MARGIN, WIDE + 1 + MARGIN):
        for v in (-1 - MARGIN, DEEP + 1 + MARGIN):
            cells[u, TOP, v] = FILLER
    extra = {(u, GROUND + 1, v): door(hinge) for (u, v), hinge in hatch.items()}
    if flip:
        # Mirrored along the front wall. Only what faces east or west has to turn.
        swap = {"east": "west", "west": "east"}
        cells = {(-u, y, v): "-".join(swap.get(p, p) for p in code.split("-")) for (u, y, v), code in cells.items()}
        extra = {(-u, GROUND + 1, v): door(-hinge) for (u, v), hinge in hatch.items()}
    # The stand turns wet magma to stone, which it can only do if the game gives it its block entity.
    # It also lets one Sawblade Locust into the house above, unless "guard" is 0.
    extra[0, 4, 6] = saved({"guard": 1})
    return cells, extra


def door(hinge):
    """What the game saves for a closed trapdoor lying on the floor. It opens toward its hinge: 1 is the side of lower u."""
    return saved({"attachedFace": 4, "rotDeg": 90 if hinge > 0 else 270}, struct.pack("<BB", 9, 6) + b"opened\0")


def saved(numbers, more=b""):
    """Block entity data the way the game packs it into a schematic."""
    tree = b"".join(struct.pack("<BB", 1, len(key)) + key.encode() + struct.pack("<i", value) for key, value in {"posx": 0, "posy": 0, "posz": 0, **numbers}.items())
    tree += more + b"\0"
    return base64.a85encode(tree).decode()


def check(cells, seed):
    for (u, y, v), code in cells.items():
        if code == LAVA:
            for at in ((u + 1, y, v), (u - 1, y, v), (u, y, v + 1), (u, y, v - 1), (u, y - 1, v)):
                assert cells.get(at) in SOLID | {LAVA}, f"ruin {seed}: lava at {u},{y},{v} leaks to {at}: {cells.get(at)}"
            assert abs(u) <= WIDE - 4 and 4 <= v <= DEEP - 4, f"ruin {seed}: lava at {u},{v} is too close to the outside"
    # Everything hangs together with the ground.
    near = [(a, b, c) for a in (-1, 0, 1) for b in (-1, 0, 1) for c in (-1, 0, 1) if 0 < abs(a) + abs(b) + abs(c) < 3]
    todo = [at for at in cells if at[1] <= GROUND]
    held = set(todo)
    while todo:
        u, y, v = todo.pop()
        for a, b, c in near:
            at = (u + a, y + b, v + c)
            if at in cells and at not in held:
                held.add(at)
                todo.append(at)
    for at in [at for at in cells if at not in held]:
        del cells[at]
    codes = list(cells.values())
    for part, count in {"ancientstrongbox": 2, "brokenmoltenfurnace": 1, "brokenanvil": 1, "brokenforge": 2, DOOR: 2, LADDER: 2 * (GROUND - FLOOR)}.items():
        assert sum(part in c for c in codes) == count, (seed, part)
    print(f"ruin {seed}: {len(cells)} blocks, {codes.count(LAVA)} lava, {sum('brokenvulcanbloomery' in c for c in codes)} bloomeries")


def schematic(name, ruined):
    cells, extra = ruined
    low = [min(at[i] for at in cells) for i in range(3)]
    size = [max(at[i] for at in cells) - low[i] + 1 for i in range(3)]
    codes = sorted(set(cells.values()))
    ids = {code: n + 1 for n, code in enumerate(codes)}
    index = lambda at: (at[1] - low[1]) << 20 | (at[2] - low[2]) << 10 | (at[0] - low[0])
    items = sorted((index(at), ids[code]) for at, code in cells.items())
    dump(f"worldgen/schematics/surface/ancientforge/{name}.json", {
        "GameVersion": "1.22.8", "SizeX": size[0], "SizeY": size[1], "SizeZ": size[2],
        "BlockCodes": {n: code if ":" in code else "game:" + code for code, n in ids.items()}, "ItemCodes": {},
        "Indices": [i for i, _ in items], "BlockIds": [n for _, n in items], "DecorIndices": [], "DecorIds": [],
        "BlockEntities": {index(at): data for at, data in extra.items()}, "Entities": [], "ReplaceMode": 2, "EntranceRotation": -1}, None)
    assert low[1] == 0 and size == [25, 26, 21], "src/AncientForge.cs knows the ruins by this size"


if __name__ == "__main__":
    for n, (seed, flip) in enumerate(((3, False), (8, True), (14, False))):
        schematic(f"ancientforge{n + 1}", ruin(seed, flip))
    dump("worldgen/structures.json", {"chanceMultiplier": 1, "rocktypeRemapGroups": {}, "schematicYOffsets": {}, "structures": [{
        "code": "ancientforge", "name": "The Ancient Forge", "group": "retrotale-ancientforge",
        # How rare it is: the chance per chunk, before the game's own factor of 0.46 and the search for flat ground, and the blocks between two of them.
        "chance": 0.08, "minGroupDistance": 1000,
        "schematics": ["retrotale:surface/ancientforge/*"], "placement": "surfaceruin",
        # After the ponds, which would otherwise fill the pit and drown the lava.
        "postPass": True, "maxYDiff": 2, "maxBelowSealevel": 0,
        # The floor of the house is level with the ground.
        "offsetY": -GROUND - 1, "suppressTrees": True, "suppressWaterfalls": True, "maxForest": 0.3}]})
