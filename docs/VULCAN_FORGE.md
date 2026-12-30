# The Vulcan Forge

One lasting place per world, `retrotale:vulcan_forge`. It is not a disc: it has no link, no timer and no recipe yet.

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

## Changing it by hand
1. `/vulcanforge` goes there and back (needs the controlserver privilege, which a single player world gives you).
2. In creative mode, build whatever you like. The red bloomery, its chimney, the Molten Furnace and the cloud are in the AlmostMods tab.
3. `/vulcanforge export` writes the shelf and the house to `VintagestoryData/RetroTale/vulcanforge.json`. The area is 61 by 57 blocks and runs from 5 blocks under the floor to 30 above it.
4. That file can then be built into the mod.

`/vulcanforge reset confirm` throws the place away, so the next visit builds it fresh. Use it after an update that changes the house.
