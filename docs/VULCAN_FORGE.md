# The Vulcan Forge

One lasting place per world, `retrotale:vulcan_forge`. It is not a disc: it has no link and no timer.

- **Getting there:** hold the Tongs of Lemnos (Lost Relics 1.7.0) in the main hand and sneak for 3 seconds. Pain, letting go of sneak or switching items starts it over. The same gesture, or sitting on the platform, leads back to the exact spot where the player left.
- **Safety:** falling below the clouds returns the player. Every death there keeps the whole inventory and ends at the departure point. Dropped Tongs come back to their owner. No creature can spawn.
- **Protection:** survival players can only place and pick up molds. Creative players can change everything.
- **Fixtures:** eight red Vulcan Bloomeries, two forges, one Molten Furnace with a crucible, one steel anvil, no chests. The forges are refilled when somebody arrives and they have burned out.
- **Sunset:** `VulcanSunset` holds the client's calendar at one low sun while the player is inside. World time is not touched.

## Molten Tempest and the Bolt of Lightning (0.20.0)
- Put 60 temporal gears in an empty Vulcan Bloomery (Ctrl adds every gear you carry), then 6 fuel, and stand an ingot mold in front. It lights itself and burns as long as any bloomery, 10 hours of game time.
- The gears become one ingot of Molten Tempest in the mold at 1500 degrees. It can be taken out at 1485. If the mold is gone or full, the metal waits inside.
- Sneaking with an empty hand gives back gears that aren't burning yet. Unfinished work is kept between visits.
- Molten Tempest is heated in a forge like other metal, from 700 degrees, on an iron anvil or better. Its only recipe is the Bolt of Lightning.
- The bolt is thrown like a spear for 8 damage. Lightning then hits everything within 3 blocks for 10, except the thrower. It can be picked up and thrown again, 500 times.
- The lightning is only drawn on the client. The game's own strike is never used, since that one starts fires.

## The Mirror Shield (0.22.0)
- The Molten Furnace holds 1700 degrees since 0.22.0. Titanium melts at 1668, so this is the only place where ilmenite becomes titanium and where the alloy can be made.
- Melt silver and titanium in a crucible, 40 to 60 percent each. Cast it into ingots.
- Heat three ingots to 800 degrees and hammer them into a Mirror Shield on an iron anvil or better.
- It only reflects while it is raised, by sneaking (user, 0.22.1).
- User's numbers: every hit has a 70% chance to hurt the attacker as well, with 90% of lightning and fire damage, 10% of melee damage and 5% of thrown damage. The holder still takes the hit.
- Claude's choices: it works in either hand and against attacks from any side. The share is taken from the attack before armor. Fire or lightning that nobody caused has no attacker to go back to. Thrown fire or lightning counts as fire or lightning. Reflected damage is never reflected again.

## The permanent forge (0.21.0)
- A repaired and supplied Dynamic Transplanar takes sixteen items: bloomery base, bloomery chimney, forge, steel anvil, steel hammer, steel tongs, and two ingots each of copper, any bronze, iron, meteoric iron and steel. Then right-click it with the Tongs of Lemnos and with the Hammer of Hephaestus Successor.
- The first trip uses up the sixteen items and gives both relics back. If the trip fails, everything stays on the Transplanar.
- From then on the forge is permanent for the whole world. Survival players can build and break there, except the red bloomeries, their chimneys and the Molten Furnace, which nothing could replace. The forges are no longer refilled for free.
- The Transplanar stays set to the forge until something else is put on it, or until somebody sneaks and right-clicks it with an empty hand.
- To set it again, right-click it with the Hammer in the main hand and the Tongs in the other hand. Sneaking for 3 seconds with both sets the Transplanar that player last used, from any distance. This only selects the forge and doesn't travel.
- It is the same place that the Tongs of Lemnos lead to, so nothing built or left there is lost.
- /vulcanforge reset confirm also takes the permanence away.

## Changing it by hand
1. `/vulcanforge` goes there and back (needs the controlserver privilege, which a single player world gives you).
2. In creative mode, build whatever you like. The red bloomery, its chimney, the Molten Furnace and the cloud are in the AlmostMods tab.
3. `/vulcanforge export` writes the shelf and the house to `VintagestoryData/RetroTale/vulcanforge.json`. The area is 61 by 57 blocks and runs from 5 blocks under the floor to 30 above it.
4. That file can then be built into the mod.

`/vulcanforge reset confirm` throws the place away, so the next visit builds it fresh. Use it after an update that changes the house.
