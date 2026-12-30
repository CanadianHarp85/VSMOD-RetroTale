#!/usr/bin/env python3
"""Checks every creature model for parts that would float free in the game. Run from the repo root.
1. A child's coordinates start at its parent's corner, not at the world origin.
2. A rotated part without a rotationOrigin turns around its parent's corner."""
import glob, json, sys
bad = []
for f in sorted(glob.glob("assets/retrotale/shapes/entity/**/*.json", recursive=True)):
    def walk(e, parent=None):
        if any(e.get("rotation" + a) for a in "XYZ") and "rotationOrigin" not in e:
            bad.append(f"{f}: {e['name']} has a rotation but no rotationOrigin")
        if parent:
            size = [parent["to"][i] - parent["from"][i] for i in range(3)]
            gap = max(max(-e["to"][i], e["from"][i] - size[i]) for i in range(3))
            if gap > 4.6 and max(size) > 0:
                bad.append(f"{f}: {e['name']} floats {gap:.1f} px from {parent['name']}")
        for c in e.get("children", []):
            walk(c, e)
    for root in json.load(open(f))["elements"]:
        walk(root)
print("\n".join(bad) or "All creature models hold together.")
sys.exit(bool(bad))
