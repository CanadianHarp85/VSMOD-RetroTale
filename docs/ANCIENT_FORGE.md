# The Ancient Forge

User (2027-01-01): "Add a small structure called The Ancient Forge which has a broken version of the Vulcan Forge and some lava in a collapsed part of the middle".

Everything else below was chosen by Claude and is easy to change.

- **Where:** on level, dry ground in the normal world, only in chunks that are generated after the update. About one for every 1,600 by 1,600 blocks on average, never two within 1,000 blocks. Hilly land and dense forest have fewer.
- **What:** three ruins (one mirrored), each turned four ways. They follow the house in `src/VulcanVolcano.cs` block by block and then decay. Nobody guards them.
- **Lava:** 56 or 58 blocks, two deep, closed in on every side so it can't run out. The broken anvil stands on a pillar in the middle.
- **Broken fixtures:** decoration only. They can be taken home.
- **Strongbox:** break it for 6 to 14 iron bits, perhaps 5 to 12 copper bits (70%), a steel ingot (20%) or a meteoric iron ingot (15%). With Hephaestus Technique installed there is a 35% chance of one manual: pommel, curved blades, blocking, mineralogist, spears, Great Sword or Great Axe.
- **Command:** `/ancientforge` (controlserver privilege) builds one in front of you. Superflat worlds never generate any, so it is the way to see one there.

## Changing it

Run `python3 tools/gen_ancient_forge.py` from the repo root. It writes the textures, shapes, blocks, schematics and `worldgen/structures.json`. Rarity is `chance` and `minGroupDistance` near the end, loot is in the `ancientstrongbox` block. Its textures start from the Vulcan Forge's, so run it again after `gen_vulcan.py`.

`src/AncientForge.cs` refuses wet or uneven ground, and once trees and ponds are done it clears leaves and water out of the house. Without that, one ruin in twelve could have set a tree on fire and some pits were drowned. It knows the ruins by their size, 25 by 18 by 21, so change both together.

## Tested (1.22.8, headless server)

34 ruins in two worlds after the last change: all lava in place after 15 seconds of updates, none of it able to start a fire, every fixture present. Not seen in a client yet.
