#!/usr/bin/env python3
"""Generates the Kuleyda model, the right-hand figure in the Losting sketch: a hunched, furry six-eyed insectoid with a
drooping tail on four long thin legs. 4 blocks tall and 1.5 wide. Run from the repo root: python3 tools/gen_kuleyda.py"""
from creature_lib import *


def mouth(im, r):
    px(im, [(x, y) for x in range(16) for y in range(16)], (9, 5, 6))
    px(im, [(x, y) for x in range(4, 12) for y in range(10, 14)], (70, 22, 24))
    for x in (1, 4, 11, 14):
        px(im, [(x, 0), (x, 1), (x, 2)], (222, 214, 190))
        px(im, [(x, 15), (x, 14)], (205, 196, 170))


def eye(im, r):
    px(im, [(x, y) for x in range(16) for y in range(16) if x in (0, 15) or y in (0, 15)], (96, 10, 14))
    px(im, [(x, y) for x in range(3, 7) for y in range(3, 7)], (255, 168, 150))


tex("kuleyda-brown", (100, 84, 58), 9, 41, streaks([(122, 104, 72), (78, 64, 44), (92, 74, 50)], 20, 6, 0), "")
tex("kuleyda-blue", (58, 74, 104), 9, 41, streaks([(78, 98, 132), (42, 54, 80), (52, 66, 98)], 20, 6, 0), "")
tex("kuleyda-leg", (62, 42, 33), 7, 42, streaks([(80, 55, 42), (44, 29, 24)], 14, 8, 0), "")
tex("kuleyda-mouth", (9, 5, 6), 0, 43, mouth, "")
tex("kuleyda-eye", (214, 30, 34), 12, 44, eye, "")


def limb(name, frm, out, back, thigh, upper, lower):
    """Hip pivot at the top. The shin counters the thigh so the point of the leg meets the ground."""
    w = thigh
    return el(name, [frm[0], frm[1] - upper, frm[2]], [w, upper, w * .85], "chitin", pivot=[w / 2, upper, w * .42], rot=(out, 0, back), kids=[
        el(name + "shin", [w * .14, 1.5 - lower, w * .1], [w * .68, lower, w * .62], "chitin", pivot=[w * .34, lower, w * .3], rot=(-out * 1.35, 0, -back * 1.45), kids=[
            el(name + "tip", [w * .16, -4.6, w * .13], [w * .36, 5.4, w * .34], "chitin", pivot=[w * .18, 5.4, w * .17])])])


def eyes(side, z):
    s = 1 if side == "L" else -1
    return [el("eyeA" + side, [-.7, 11.2, z], [1, 2.2, 2.2], "eye", glow=110),
            el("eyeB" + side, [-.7, 13.4, z + s * 2.3], [1, 1.7, 1.7], "eye", glow=110),
            el("eyeC" + side, [-.7, 9, z + s * 2.2], [1, 1.5, 1.5], "eye", glow=110)]


spikes = lambda name, spots, tilt: [el(f"{name}{i}", p, [s, s * 2.1, s], "fur", rot=(0, 0, tilt)) for i, (p, s) in enumerate(spots)]
kuleyda = el("thorax", [-1, 30, 1.5], [15, 17, 13], "fur", pivot=[8, 3, 6.5], kids=[
    limb("leg0R", [2, 5, -.8], 9, -5, 4, 17, 15.2), limb("leg0L", [2, 5, 10.4], -9, -5, 4, 17, 15.2),
    el("ruff", [-1.3, 9, -1.3], [15, 7.5, 15.6], "fur"),
    el("head", [-1.2, 15, .4], [12.6, 16.8, 12.2], "fur", pivot=[7, 1, 6.1], kids=[
        el("browR", [-1.5, 14.6, -.4], [3, 2.6, 7], "fur", rot=(-14, 0, 6)), el("browL", [-1.5, 14.6, 5.6], [3, 2.6, 7], "fur", rot=(14, 0, 6)),
        *eyes("R", 2.7), *eyes("L", 7.3),
        el("maw", [-.6, 2.4, 2.6], [1.2, 5.6, 7], "fur", front="mouth"),
        el("jaw", [-1.7, .2, 2.2], [4, 2.6, 7.8], "fur", pivot=[4, 1, 3.9]),
        el("mandibleR", [-3, 1.4, .8], [3.6, 6.4, 1.9], "chitin", pivot=[3.6, 3, .9], rot=(0, -10, 0)),
        el("mandibleL", [-3, 1.4, 9.5], [3.6, 6.4, 1.9], "chitin", pivot=[3.6, 3, .9], rot=(0, 10, 0)),
        *spikes("crest", [([3, 16, 1.6], 2.2), ([4.4, 16, 8], 2.4), ([7.6, 15.8, 4.6], 2.6)], -24),
        *spikes("nape", [([11, 10.6, 2], 2.4), ([11, 9, 7.6], 2.2), ([11.2, 4.8, 4.8], 2.6)], -48)]),
    el("back", [11, 1.6, .9], [15, 13, 11.2], "fur", pivot=[2, 6.5, 5.6], rot=(0, 0, -16), kids=[
        limb("leg1R", [6.4, 6, -1], 11, 14, 5, 18, 16.1), limb("leg1L", [6.4, 6, 8], -11, 14, 5, 18, 16.1),
        *spikes("mane", [([2.4, 12.2, 2], 2.4), ([5.6, 12.4, 6.6], 2.6), ([10, 12.2, 3], 2.2)], -40),
        el("tail", [12.6, 2, 1.8], [10, 9, 7.6], "fur", pivot=[1, 7, 3.8], rot=(0, 0, -26), kids=[
            el("tailmid", [8.4, 1.6, 1.3], [7, 6, 5], "fur", pivot=[1, 5, 2.5], rot=(0, 0, -22), kids=[
                el("tailtip", [6, 1.4, 1.2], [5, 3, 2.6], "fur", pivot=[0, 2, 1.3], rot=(0, 0, -16))])])]),
])


def stride(s, bob):
    return {"leg0R": key(rz=s), "leg0L": key(rz=-s), "leg1R": key(rz=-s), "leg1L": key(rz=s),
            "leg0Rshin": key(rz=-max(0, s) * .7), "leg0Lshin": key(rz=-max(0, -s) * .7),
            "leg1Rshin": key(rz=-max(0, -s) * .7), "leg1Lshin": key(rz=-max(0, s) * .7),
            "thorax": key(oy=bob), "head": key(rz=s / 9), "tail": key(ry=s / 3)}


def gait(code, frames, swing, bob):
    q = frames // 4
    return anim(code, frames, [(0, stride(swing, 0)), (q, stride(0, bob)), (2 * q, stride(-swing, 0)), (3 * q, stride(0, bob))])


shape("kuleyda", {"fur": "retrotale:entity/kuleyda-brown", "chitin": "retrotale:entity/kuleyda-leg",
                  "eye": "retrotale:entity/kuleyda-eye", "mouth": "retrotale:entity/kuleyda-mouth"}, kuleyda, [
    anim("idle", 60, [(0, {"head": key(rz=1), "tail": key(ry=-5), "mandibleR": key(ry=0), "mandibleL": key(ry=0)}),
                      (30, {"head": key(rz=-3), "tail": key(ry=5), "mandibleR": key(ry=9), "mandibleL": key(ry=-9)})]),
    gait("walk", 32, 17, .5), gait("run", 20, 30, 1.2),
    anim("attack", 20, [(0, {"head": key(rz=0), "thorax": key(rz=0), "jaw": key(rz=0), "mandibleR": key(ry=0), "mandibleL": key(ry=0)}),
                        (7, {"head": key(rz=-20), "thorax": key(rz=-9), "jaw": key(rz=22), "mandibleR": key(ry=32), "mandibleL": key(ry=-32)}),
                        (11, {"head": key(rz=32), "thorax": key(rz=11), "jaw": key(rz=26), "mandibleR": key(ry=36), "mandibleL": key(ry=-36)}),
                        (14, {"head": key(rz=26), "thorax": key(rz=7), "jaw": key(rz=0), "mandibleR": key(ry=-14), "mandibleL": key(ry=14)}),
                        (19, {"head": key(rz=0), "thorax": key(rz=0), "jaw": key(rz=0), "mandibleR": key(ry=0), "mandibleL": key(ry=0)})], "Stop"),
    anim("die", 26, [(0, {"thorax": key(rx=0, oy=0), "head": key(rz=0)}), (10, {"thorax": key(rx=20, oy=-3), "head": key(rz=-14)}),
                     (25, {"thorax": key(rx=90, oy=-25), "head": key(rz=12), "leg0R": key(rz=26), "leg1R": key(rz=-22), "leg0L": key(rz=12), "leg1L": key(rz=-30)})], "Hold"),
], (7, 9, 6.5), "")

for name, fur in (("kuleyda", "brown"), ("kuleyda-nihlium", "blue")):
    file = path("entities", name + ".json")
    entity = json.load(open(file))
    entity["client"]["textures"] = {"fur": {"base": "retrotale:entity/kuleyda-" + fur}, "chitin": {"base": "retrotale:entity/kuleyda-leg"},
                                    "eye": {"base": "retrotale:entity/kuleyda-eye"}, "mouth": {"base": "retrotale:entity/kuleyda-mouth"}}
    with open(file, "w") as f:
        json.dump(entity, f, indent=2)
        f.write("\n")
