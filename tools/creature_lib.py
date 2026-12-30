"""Shared helpers for tools/gen_creatures.py: textures, shapes, animations, entity JSON and a small preview renderer.
Units are pixels (16 = one block). Models stand on y=0, are centred on (8, 8) and face -X like vanilla creatures."""
import json, math, os, random
from PIL import Image

A = "assets/retrotale"


def path(*p):
    f = os.path.join(A, *p)
    os.makedirs(os.path.dirname(f), exist_ok=True)
    return f


def dump(data, *p):
    with open(path(*p), "w") as f:
        json.dump(data, f, indent=1)
        f.write("\n")


# ---------------------------------------------------------------- textures
def tex(name, base, noise=14, seed=1, draw=None, folder="creature", kind="entity"):
    r = random.Random(seed)
    im = Image.new("RGBA", (16, 16))
    for y in range(16):
        for x in range(16):
            n = r.randint(-noise, noise)
            im.putpixel((x, y), tuple(max(0, min(255, c + n)) for c in base) + (255,))
    if draw:
        draw(im, r)
    im.save(path("textures", kind, folder, name + ".png"))


def px(im, points, color):
    for x, y in points:
        if 0 <= x < 16 and 0 <= y < 16:
            im.putpixel((int(x), int(y)), tuple(color) + ((255,) if len(color) == 3 else ()))


def specks(color, count):
    def f(im, r):
        px(im, [(r.randrange(16), r.randrange(16)) for _ in range(count)], color)
    return f


def streaks(colors, count=9, length=7, lean=1):
    """Short runs of colour that climb the grain."""
    def f(im, r):
        for _ in range(count):
            c, x, y = r.choice(colors), r.randrange(16), r.randrange(16)
            for i in range(length):
                j = r.randint(-9, 9)
                px(im, [((x + i * lean // 3) % 16, (y + i) % 16)], [max(0, min(255, k + j)) for k in c])
    return f


# ---------------------------------------------------------------- shapes
def faces(t, size, front=None, glow=0):
    w, h, d = size
    # A 16 px texture tiles by stretching once an element outgrows it, so long limbs keep their pixel width.
    def uv(a, b):
        return [0, 0, min(16, max(.5, a)), min(16, max(.5, b))]
    f = {"north": {"texture": t, "uv": uv(w, h)}, "south": {"texture": t, "uv": uv(w, h)},
         "east": {"texture": t, "uv": uv(d, h)},
         "west": {"texture": front or t, "uv": [0, 0, 16, 16] if front else uv(d, h)},
         "up": {"texture": t, "uv": uv(w, d)}, "down": {"texture": t, "uv": uv(w, d)}}
    if glow:
        for face in ([f["west"]] if front else f.values()):
            face["glow"] = glow
    return f


def el(name, frm, size, t, kids=None, front=None, pivot=None, rot=None, glow=0):
    """frm is relative to the parent's corner. pivot is relative to this element's own corner."""
    pivot = pivot or [size[0] / 2, 0, size[2] / 2]
    e = {"name": name, "from": [round(v, 3) for v in frm], "to": [round(frm[i] + size[i], 3) for i in range(3)],
         "faces": faces("#" + t, size, front and "#" + front, glow),
         "rotationOrigin": [round(frm[i] + pivot[i], 3) for i in range(3)]}
    for axis, value in zip("XYZ", rot or (0, 0, 0)):
        if value:
            e["rotation" + axis] = value
    if kids:
        e["children"] = kids
    return e


GROUPS = (("rotationX", "rotationY", "rotationZ"), ("offsetX", "offsetY", "offsetZ"))


def key(**v):
    """rx/ry/rz are degrees, ox/oy/oz are pixels. The game needs all three axes of a group once one is keyed."""
    names = {"rx": "rotationX", "ry": "rotationY", "rz": "rotationZ", "ox": "offsetX", "oy": "offsetY", "oz": "offsetZ"}
    out = {names[k]: x for k, x in v.items()}
    for group in GROUPS:
        if any(g in out for g in group):
            for g in group:
                out.setdefault(g, 0)
    return out


def anim(code, frames, keys, end="Repeat", stop="EaseOut"):
    return {"name": code, "code": code, "quantityframes": frames, "onActivityStopped": stop, "onAnimationEnd": end,
            "keyframes": [{"frame": f, "elements": e} for f, e in keys]}


def check_joints(e, name, slack=3):
    """A child's coordinates start at its parent's corner. Absolute ones push it far away, so refuse any part that floats free."""
    size = [e["to"][i] - e["from"][i] for i in range(3)]
    for k in e.get("children", []):
        gap = max(max(-k["to"][i], k["from"][i] - size[i]) for i in range(3))
        assert gap <= slack, f"{name}: {k['name']} floats {gap:.1f} px from {e['name']}"
        check_joints(k, name, slack)


def shape(name, textures, root, animations, center=(0, 0, 0), folder="creature"):
    check_joints(root, name)
    root["attachmentpoints"] = [{"code": "Center", "posX": center[0], "posY": center[1], "posZ": center[2],
                                 "rotationX": 0, "rotationY": 0, "rotationZ": 0}]
    names = []

    def collect(e):
        names.append(e["name"])
        for k in e.get("children", []):
            collect(k)
    collect(root)
    assert len(names) == len(set(names)), "duplicate element in " + name
    for a in animations:
        for k in a["keyframes"]:
            missing = set(k["elements"]) - set(names)
            assert not missing, (name, a["code"], missing)
            assert k["frame"] < a["quantityframes"], (name, a["code"], k["frame"])
    dump({"textureWidth": 16, "textureHeight": 16,
          "textures": {k: v if ":" in v else "retrotale:entity/creature/" + v for k, v in textures.items()},
          "elements": [root], "animations": animations}, "shapes", "entity", folder, name + ".json")


# ---------------------------------------------------------------- entities
def clip(code, weight=1, blend="Average", **more):
    return {"code": code, "animation": code, "blendMode": blend, "weight": weight, **more}


BASE_CLIPS = [clip("idle", triggeredBy={"defaultAnim": True}), clip("walk", 2),
              clip("die", 12, triggeredBy={"onControls": ["dead"]})]


def item_drop(code, avg=1, var=0, kind="item"):
    return {"type": kind, "code": code, "quantity": {"avg": avg, "var": var}}


def creature(code, hitbox, eye, hp, tasks, drops=(), cls="EntityAgent", clips=(), weight=60, tags=("habitat-land",),
             size=1, model=None, step=1.1251, decay=12, sounds=None, extra=(), physics=True, textures=None, attributes=None,
             despawn=True, ai=None, client_extra=()):
    move = [{"code": "repulseagents"}] + ([{"code": "controlledphysics", "stepHeight": step}] if physics else [])
    server = move + [{"code": "health", "currenthealth": hp, "maxhealth": hp}, {"code": "deaddecay", "hoursToDecay": decay}]
    if despawn:
        server.append({"code": "despawn", "minPlayerDistance": 64, "minSeconds": 240})
    server += list(extra)
    if tasks:
        server.append({"code": "taskai", "aiCreatureType": ai or "LandCreature", "aitasks": tasks})
    client = {"renderer": "Shape", "size": size, "shape": {"base": "retrotale:entity/creature/" + (model or code)},
              "behaviors": move + [{"code": "interpolateposition"}] + list(client_extra), "animations": BASE_CLIPS + list(clips)}
    if textures:
        client["textures"] = {k: {"base": v} for k, v in textures.items()}
    data = {"code": code, "class": cls, "tags": list(tags), "weight": weight, "hitboxSize": {"x": hitbox[0], "y": hitbox[1]},
            "deadHitboxSize": {"x": hitbox[0], "y": round(min(hitbox[1], .6), 2)}, "eyeHeight": eye, "drops": list(drops),
            "client": client, "server": {"behaviors": server},
            "sounds": sounds or {"hurt": "game:creature/drifter-hurt", "death": "game:creature/drifter-death"}}
    if attributes:
        data["attributes"] = attributes
    dump(data, "entities", "creature", code + ".json")


def spawner(code, texture):
    dump({"code": "creature-" + code, "class": "ItemCreature", "maxstacksize": 64, "texture": {"base": texture},
          "creativeinventory": {"creatures": ["*"], "almostmods": ["*"]}}, "itemtypes", "creature", "creature-" + code + ".json")


def item(code, texture=None, stack=64, **more):
    dump({"code": code, "maxstacksize": stack, "texture": {"base": texture or "retrotale:item/creature/" + code},
          "creativeinventory": {"general": ["*"], "items": ["*"], "almostmods": ["*"]}, **more},
         "itemtypes", "creature", code + ".json")


# ---------------------------------------------------------------- preview
def _mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def _move(x, y, z):
    return [[1, 0, 0, x], [0, 1, 0, y], [0, 0, 1, z], [0, 0, 0, 1]]


def _turn(axis, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return {"X": [[1, 0, 0, 0], [0, c, -s, 0], [0, s, c, 0], [0, 0, 0, 1]],
            "Y": [[c, 0, s, 0], [0, 1, 0, 0], [-s, 0, c, 0], [0, 0, 0, 1]],
            "Z": [[c, -s, 0, 0], [s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]]}[axis]


def preview(name, out, pose=None, yaw=35, scale=4, span=None, textures=None):
    """Draws the model with a z-buffer so proportions and faces can be checked without the game.
    pose is (animation, keyframe index)."""
    d = json.load(open(os.path.join(A, "shapes", "entity", (name if "/" in name else "creature/" + name) + ".json")))
    frame = {}
    if pose:
        frame = next(a for a in d["animations"] if a["code"] == pose[0])["keyframes"][pose[1]]["elements"]
    images = {}

    def image(ref):
        code = (textures or {}).get(ref[1:]) or d.get("textures", {}).get(ref[1:], "game:block/cloth/wool/brown3")
        code = code if ":" in code else "game:" + code
        if code not in images:
            domain, p = code.split(":")
            base = A if domain == "retrotale" else os.path.expanduser("~/vs/assets/survival")
            f = os.path.join(base, "textures", p + ".png")
            if not os.path.exists(f):
                f = os.path.join(os.path.expanduser("~/vs/assets/game"), "textures", p + ".png")
            images[code] = Image.open(f).convert("RGBA")
        return images[code]
    span = span or 130
    w = h = span * scale
    canvas, depth = Image.new("RGB", (w, h), (118, 128, 138)), {}
    a, tilt = math.radians(yaw), math.radians(12)
    lo = [1e9] * 3
    hi = [-1e9] * 3

    def draw(e, m):
        k = frame.get(e["name"], {})
        o = e.get("rotationOrigin", [0, 0, 0])
        m = _mul(m, _move(k.get("offsetX", 0), k.get("offsetY", 0), k.get("offsetZ", 0)))
        m = _mul(m, _move(*o))
        for axis in "XYZ":
            m = _mul(m, _turn(axis, e.get("rotation" + axis, 0) + k.get("rotation" + axis, 0)))
        m = _mul(m, _move(*[-v for v in o]))
        f, t = e["from"], e["to"]
        x0, y0, z0, x1, y1, z1 = *f, *t
        corners = {"west": ((x0, y1, z0), (0, 0, z1 - z0), (0, y0 - y1, 0), .92), "east": ((x1, y1, z1), (0, 0, z0 - z1), (0, y0 - y1, 0), .8),
                   "north": ((x1, y1, z0), (x0 - x1, 0, 0), (0, y0 - y1, 0), .7), "south": ((x0, y1, z1), (x1 - x0, 0, 0), (0, y0 - y1, 0), .7),
                   "up": ((x0, y1, z0), (x1 - x0, 0, 0), (0, 0, z1 - z0), 1), "down": ((x0, y0, z1), (x1 - x0, 0, 0), (0, 0, z0 - z1), .5)}
        for side, (c, u, v, light) in corners.items():
            face = e["faces"].get(side)
            if not face or face.get("enabled") is False:
                continue
            im, uv = image(face["texture"]), face["uv"]
            if face.get("glow"):
                light = 1.15
            nu = max(2, int(math.dist((0, 0, 0), u) * scale * 1.5))
            nv = max(2, int(math.dist((0, 0, 0), v) * scale * 1.5))
            for i in range(nu + 1):
                for j in range(nv + 1):
                    p = [c[n] + u[n] * i / nu + v[n] * j / nv for n in range(3)] + [1]
                    q = [sum(m[r][s] * p[s] for s in range(4)) for r in range(3)]
                    for n in range(3):
                        lo[n], hi[n] = min(lo[n], q[n]), max(hi[n], q[n])
                    x, y, z = q[0] - 8, q[1], q[2] - 8
                    # The camera looks from the front (-X) and turns by yaw.
                    sx, sz = z * math.cos(a) + x * math.sin(a), x * math.cos(a) - z * math.sin(a)
                    sy, sz = y * math.cos(tilt) - sz * math.sin(-tilt), sz * math.cos(tilt) - y * math.sin(tilt)
                    ix, iy = int(w / 2 + sx * scale), int(h - 6 * scale - sy * scale)
                    if not (0 <= ix < w and 0 <= iy < h) or depth.get((ix, iy), 1e9) <= sz:
                        continue
                    tx = min(im.width - 1, int((uv[0] + (uv[2] - uv[0]) * min(.999, i / nu)) * im.width / 16))
                    ty = min(im.height - 1, int((uv[1] + (uv[3] - uv[1]) * min(.999, j / nv)) * im.height / 16))
                    r, g, b, al = im.getpixel((tx, ty))
                    if al < 40:
                        continue
                    depth[ix, iy] = sz
                    canvas.putpixel((ix, iy), tuple(min(255, int(q * light)) for q in (r, g, b)))
        base = _mul(m, _move(*f))
        for kid in e.get("children", []):
            draw(kid, base)
    for e in d["elements"]:
        draw(e, _move(0, 0, 0))
    canvas.save(out)
    return [round((b - c) / 16, 2) for c, b in zip(lo, hi)]
