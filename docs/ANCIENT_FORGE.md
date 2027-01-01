# The Ancient Forge

## What the user asked for

- "Add a small structure called The Ancient Forge which has a broken version of the Vulcan Forge and some lava in a collapsed part of the middle" (2027-01-01)
- "The Ancient Forge can be found near the surface just under a metal set of doors. This should have 2 LostRelics chests and if you pour water onto the magma and it solidifies you can then swap out the anvil for a new one and using a hammer on that anvil will transport you to the Vulcan Forge"
- "I like the building you made so let's make a building like that on the surface with the upper forge as a basement and the magma as a sub-basement"
- Any anvil, any hammer, and it works "forever just have to travel here instead of using the tools anywhere". Read as: this way in works only here, and the Tongs of Lemnos stay as they are.

Everything else below was chosen by Claude and is easy to change.

## What it is

- **Where:** on level, dry ground in the normal world, only in chunks that are generated after the update. About one for every 1,600 by 1,600 blocks on average, never two within 1,000 blocks. 
- **Layers:** ruined house on the ground, two rusted plate trapdoors in its floor, iron ladders (wood could burn), the broken forge in the basement, the magma pit below. Three ruins (one mirrored), each turned four ways.
- **Guard:** the user (2027-01-01): "Maybe 1 Sawblade Locust", "put it in the top floor". The anvil stand lets one in on the floor of the house when a player first comes within 48 blocks. It doesn't despawn and doesn't return once killed. To have none, set `Guard` in `src/AncientAnvil.cs` to null.
- **Chests:** two strongboxes that turn into `lostrelics:ancientchest` when Lost Relics is installed. Their contents, the bombs included, are up to Lost Relics. Without it the strongboxes stay: break one for iron, perhaps copper, steel or meteoric iron, and with Hephaestus Technique perhaps a manual.
- **Anvil stand:** can't be broken in survival. Look at it to see what is missing.
- **Water:** the game's own water only lies on top of lava. So the stand's block entity (`AncientAnvilStandEntity`) turns magma to obsidian where water touches it, and then the rest of the surface within about ten seconds. The lower layer stays lava under the stone.
- **Trip:** `src/AncientAnvil.cs`. The game tells the server nothing about a strike on an empty anvil, so the client reports it and the server checks it. The way back is the same as with the Tongs. An anvil with work on it is only an anvil. It doesn't make the Vulcan Forge permanent: that still takes the first trip through the Dynamic Transplanar.
- **Command:** `/ancientforge` (controlserver privilege) builds one in front of you. In a superflat world with too little ground it stands on a hill.

## Changing it

Run `python3 tools/gen_ancient_forge.py` from the repo root. It writes the textures, shapes, blocks, schematics and `worldgen/structures.json`. Rarity is `chance` and `minGroupDistance` near the end, loot is in the `ancientstrongbox` block. Its textures start from the Vulcan Forge's, so run it again after `gen_vulcan.py`.

`src/AncientForge.cs` refuses wet or uneven ground, and once trees and ponds are done it clears leaves and water out of the house. Until then the lava and the air are solid stand-ins (`ancientforgefill`), because the game would otherwise settle ponds in the pit. It knows the ruins by their size, 25 by 26 by 21, so change both together.

## Tested (headless servers, not seen in a client)

Natural ruins with and without Lost Relics, all three ruins in all four directions through `Build`, one bucket of water from eight spots each, refused strikes (broken anvil, hot magma), the trip there and back with a simulated player. The mouse click itself and sitting on the platform to return need a real client.
