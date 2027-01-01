#!/usr/bin/env python3
"""Generates The Ancient Forge: the broken fixtures, three ruined versions of the Vulcan Forge's house and the world generation entry.
Run from the repo root: python3 tools/gen_ancient_forge.py. The ruins follow House() in src/VulcanVolcano.cs block for block before they decay.
Coordinates: u runs along the front wall (-9..9), v from the front (-1) to the back (13), y from the bed of the pit (0). The floor is at y 4."""
import json, math, os, random
from PIL import Image

A = "assets/retrotale/"
TEX = A + "textures/block/ancientforge/"
WIDE, DEEP, FLOOR, TOP = 8, 12, 4, 17
# Empty ground around the house that belongs to the ruin. The game keeps trees off it, so the lava has nothing to set on fire.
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

# ---------------------------------------------------------------- the ruins
BRICK, CRACK, AGED, CLINK, COBBLE = "stonebricks-basalt", "crackedstonebricks-basalt", "agedstonebricks-basalt", "claybricks-clinkerrough", "cobblestone-basalt"
SLAB, STONES, GRAVEL, GRATE, IRON = "cobblestoneslab-basalt-down-free", "loosestones-basalt-free", "gravel-basalt", "refractorybrickgrating-good-tier1", "metalblock-new-riveted-iron"
ROCK, OBSIDIAN, MAGMA, LAVA, FILLER = "rock-basalt", "rock-obsidian", "retrotale:magma", "lava-still-7", "meta-filler"
# These two hold the place of the lava and of the air in the house until ponds and trees are done. src/AncientForge.cs then swaps them.
LATER_LAVA, LATER_AIR = "retrotale:ancientforgefill-lava", "retrotale:ancientforgefill-air"
# Nothing here may be partly open, or lava runs out through it.
SOLID = {BRICK, CRACK, AGED, CLINK, COBBLE, ROCK, OBSIDIAN, MAGMA}


def ruin(seed, flip):
    r = random.Random(seed)
    cells, free = {}, set()
    worn = lambda whole: whole if (k := r.random()) < .3 else CRACK if k < .7 else AGED if whole == BRICK or k < .8 else COBBLE
    waves = [(r.uniform(.5, .9), r.uniform(0, 7), r.uniform(.1, .22)) for _ in range(3)]

    def pit(u, v):
        """Below 1 is lava, and up to about 1.5 the floor has come down."""
        turn = math.atan2(v - 6, u)
        far = 0 if abs(u) <= WIDE - 4 and 4 <= v <= DEEP - 4 else 1.05
        return max(far, math.hypot(u / 3.6, (v - 6) / 2.5) + sum(h * math.sin((i + 2) * turn + p) for i, (_, p, h) in enumerate(waves)) * .8)

    slope = lambda v: min(v + 1, DEEP + 1 - v)
    roofed = lambda u, v: u < -4.5 + 1.3 * math.sin(v * 1.7 + seed) and r.random() > .07
    for u in range(-WIDE, WIDE + 1):
        for v in range(DEEP + 1):
            deep, wall = pit(u, v), abs(u) == WIDE or v in (0, DEEP)
            for y in range(FLOOR + 1, TOP):
                free.add((u, y, v))
            if wall:
                for y in range(0, FLOOR + 1):
                    cells[u, y, v] = COBBLE if y < FLOOR else worn(BRICK)
                post = v % 4 == 0 if abs(u) == WIDE else abs(u) % 4 == 0 and not (v == DEEP and u == 0)
                full = FLOOR + 4 + slope(v)
                # The left gable still carries its roof. From there the walls come down towards the right.
                left = full if u < -4 else FLOOR + (6.2 - .28 * (u + 4)) + 1.6 * math.sin(u * .9 + v * .7 + seed) + r.uniform(-.8, .8) + (1.5 if post else 0)
                for y in range(FLOOR + 1, min(full, int(left)) + 1):
                    h = y - FLOOR
                    gap = v == 0 and abs(u) <= 1 and h <= 3 or abs(u) != WIDE and abs(u) == 6 and h in (2, 3) or v == DEEP and abs(u) <= 1 and h in (2, 3, 4) \
                        or abs(u) == WIDE and (v % 4 == 2 and h in (4, 5) or v == DEEP // 2 and h in (8, 9))
                    if not gap:
                        cells[u, y, v] = worn(BRICK) if post else worn(COBBLE) if h == 1 else CLINK if r.random() < .75 else CRACK
                continue
            if deep < 1.9:
                for y in range(0, FLOOR):
                    cells[u, y, v] = (OBSIDIAN if r.random() < .25 else MAGMA if r.random() < .3 and deep < 1.45 else ROCK)
                if deep < 1:
                    cells[u, 0, v] = MAGMA
                    cells[u, 1, v] = cells[u, 2, v] = LAVA
                    del cells[u, 3, v]
                    free.update({(u, 3, v), (u, 4, v)})
                elif deep < 1.28:
                    del cells[u, 3, v]
                    free.update({(u, 3, v), (u, 4, v)})
                elif deep < 1.5 and r.random() < .6:
                    free.add((u, 4, v))
                    if r.random() < .6:
                        cells[u, 4, v] = SLAB
                else:
                    cells[u, 4, v] = CRACK if r.random() < .6 else COBBLE
            else:
                cells[u, 3, v] = COBBLE
                # The grates that lava once ran under.
                cells[u, 4, v] = GRATE if abs(u) == 3 and 3 <= v <= 8 and r.random() < .5 else worn(COBBLE if abs(u) in (1, 5) or v in (1, 10) else BRICK)
    # The anvil stayed on its own pillar in the middle of the lava.
    for y in range(4):
        cells[0, y, 6] = ROCK if y < 3 else CRACK
    free.add((0, 4, 6))
    cells[0, 4, 6] = "retrotale:brokenanvil-" + r.choice(SIDES)

    for u in range(-WIDE - 1, WIDE + 2):
        for v in range(-1, DEEP + 2):
            if roofed(u, v):
                y = FLOOR + 5 + slope(v)
                cells[u, y, v] = "slantedroofingridge-slate-we-free" if v == DEEP // 2 else f"slantedroofing-slate-{'south' if v < DEEP // 2 else 'north'}-free"
    for v in range(1, DEEP):
        if (-4, FLOOR + 5 + slope(v), v) in cells and FLOOR + 5 + slope(v) > FLOOR + 6:
            cells[-4, FLOOR + 6, v] = IRON
    # One chimney stack still stands. The other came down with its half of the roof.
    for h in range(3, 12):
        cells[-3, FLOOR + h, DEEP - 1] = worn(BRICK)

    def put(u, v, code):
        if (u, FLOOR, v) in cells and cells[u, FLOOR, v] in SOLID | {GRATE} and (u, FLOOR + 1, v) not in cells:
            cells[u, FLOOR + 1, v] = code
            return True
        return False

    states = ["cracked"] * 2 + ["broken"] * 3 + ["collapsed"] * 3
    r.shuffle(states)
    for v in (2, 4, 7, 9):
        for side in (-1, 1):
            state = states.pop()
            if put(7 * side, v, f"retrotale:brokenvulcanbloomery-{state}-{'east' if side > 0 else 'west'}") and state == "cracked":
                cells[7 * side, FLOOR + 2, v] = "retrotale:brokenvulcanchimney-standing-north"
            elif state == "broken":
                put(5 * side, v, "retrotale:brokenvulcanchimney-fallen-" + r.choice(SIDES))
    put(-3, DEEP - 1, "retrotale:brokenforge-north")
    put(3, DEEP - 1, "retrotale:brokenforge-south")
    put(0, DEEP - 1, "retrotale:brokenmoltenfurnace-north")
    put(r.choice((-6, 6)), DEEP - 1, "retrotale:ancientstrongbox-north")
    for u in range(-WIDE + 1, WIDE):
        for v in range(1, DEEP):
            if pit(u, v) > 1.5 and not (abs(u) <= 1 and v < 3) and r.random() < (.3 if u > -4 else .12):
                k = r.random()
                if put(u, v, STONES if k < .4 else SLAB if k < .7 else COBBLE if k < .9 else CLINK) and k >= .7 and r.random() < .3:
                    cells[u, FLOOR + 2, v] = SLAB

    check(cells, seed)
    for at in free:
        cells.setdefault(at, LATER_AIR if at[1] < FLOOR + 4 else FILLER)
    cells = {at: LATER_LAVA if code == LAVA else code for at, code in cells.items()}
    # The game measures a turned ruin by its outermost blocks, so the corners of the empty ground need one each. They end up as air, high above it.
    for u in (-WIDE - 1 - MARGIN, WIDE + 1 + MARGIN):
        for v in (-1 - MARGIN, DEEP + 1 + MARGIN):
            cells[u, TOP, v] = FILLER
    if flip:
        # Mirrored along the front wall. Only what faces east or west has to turn.
        swap = {"east": "west", "west": "east"}
        cells = {(-u, y, v): "-".join(swap.get(p, p) for p in code.split("-")) for (u, y, v), code in cells.items()}
    return cells


def check(cells, seed):
    for (u, y, v), code in cells.items():
        if code == LAVA:
            for at in ((u + 1, y, v), (u - 1, y, v), (u, y, v + 1), (u, y, v - 1), (u, y - 1, v)):
                assert cells.get(at) in SOLID | {LAVA}, f"ruin {seed}: lava at {u},{y},{v} leaks to {at}: {cells.get(at)}"
            # Lava sets fire to whatever burns within 4 blocks, so grass and trees have to stay farther away.
            assert abs(u) <= WIDE - 4 and 4 <= v <= DEEP - 4, f"ruin {seed}: lava at {u},{v} is too close to the outside"
    # Everything hangs together with the ground.
    near = [(a, b, c) for a in (-1, 0, 1) for b in (-1, 0, 1) for c in (-1, 0, 1) if 0 < abs(a) + abs(b) + abs(c) < 3]
    todo = [at for at in cells if at[1] <= FLOOR]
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
    assert sum("ancientstrongbox" in c for c in codes) == 1 and sum("brokenmoltenfurnace" in c for c in codes) == 1 and sum("brokenanvil" in c for c in codes) == 1, seed
    print(f"ruin {seed}: {len(cells)} blocks, {codes.count(LAVA)} lava, {sum('brokenvulcanbloomery' in c for c in codes)} bloomeries")


def schematic(name, cells):
    low = [min(at[i] for at in cells) for i in range(3)]
    size = [max(at[i] for at in cells) - low[i] + 1 for i in range(3)]
    codes = sorted(set(cells.values()))
    ids = {code: n + 1 for n, code in enumerate(codes)}
    items = sorted((((y - low[1]) << 20 | (v - low[2]) << 10 | (u - low[0])), ids[code]) for (u, y, v), code in cells.items())
    dump(f"worldgen/schematics/surface/ancientforge/{name}.json", {
        "GameVersion": "1.22.8", "SizeX": size[0], "SizeY": size[1], "SizeZ": size[2],
        "BlockCodes": {n: code if ":" in code else "game:" + code for code, n in ids.items()}, "ItemCodes": {},
        "Indices": [i for i, _ in items], "BlockIds": [n for _, n in items], "DecorIndices": [], "DecorIds": [], "BlockEntities": {}, "Entities": [],
        "ReplaceMode": 2, "EntranceRotation": -1}, None)
    assert low[1] == 0 and size == [25, 18, 21], "src/AncientForge.cs knows the ruins by this size"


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
        # The pit reaches four blocks under the floor, and the floor is level with the ground.
        "offsetY": -FLOOR - 1, "suppressTrees": True, "suppressWaterfalls": True, "maxForest": 0.3}]})
