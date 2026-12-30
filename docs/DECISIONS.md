# RetroTale development decisions

## 0.13.0

- The three Rik'stenyta locations share one destination and one dialing recipe. The link's seed picks among them. The recipe is provisional.
- A geode's outside is hidden under lumpy rock, and one mouth of each of the nearest geodes faces the deck. One crystal in seven glows so an underground geode can be seen without a torch (not in the spec).
- A drifter's thrown stone does 1 damage at every tier in 1.22.8, so the Geomonger's stones do 1 and its boulder 3. It throws one to three stones at a time.
- An Orelet keeps about 3 blocks away: it backs off from a player who comes closer and follows one who walks off.
- Gelorids are weakly hostile. Their health, and the Crysomar's 350 health and 12 damage, are provisional.
- Shattered Viore are counted for the whole world and the count survives restarts. If there is no room for the Crysomar, the next Viore tries again.
- Dirty Slime's ore sight lasts 45 seconds (provisional) and is drawn only for the player who ate it.
- DiscTerrain writes chunk data directly and DiscLight computes sunlight and lamp light for each new column, because Manifold 0.6.1 lights nothing itself.

## 0.11.0

- A held Factor or an ordinary socketed weapon uses half the Huskblade's starting radius (5 blocks), runs for 3 seconds and needs 10 seconds between uses. The designer set the Huskblade at 10 blocks with no cooldown and 2 more blocks per tier.
- A player's Factor does not move other players or bosses. A Ponder's Soulsuck moves players but never another Ponder.
- Each client moves its own player during a Soulsuck, because the server does not control player motion.
- The Ponder lets go of its Soulsuck when a player comes within 3 blocks, then strikes. It has 140 health and waits 9 seconds between breaths (provisional).
- Factor items carry `hephtechFactor` and `hephtechFactorText`, so Hephaestus Technique 0.4.1 can socket them without knowing them.

## 0.10.22

- Count actual health lost to Oozek after its twenty-second delay. Use one damage per second, ten seconds of retreat after escape and a two-damage bite for the grown form. Store the upper half and Black Ooze as RetroTale items pending the other ingredients.

## 0.10.21

- Use an untimed Losting link with eight charcoal, four bones and four rot. Use 28–36 block Black Pines and a 96-hour sapling growth period. Keep the arrival clearing free of weeds and trees.
- Apply one point of piercing damage per second while standing still in Devron's Weed. Use noncombustible wood with no firewood recipe.

## 0.10.8

- Fill the ten unspecified Nihlium channels with six full basalt blocks and four rusty gears. Use a blue-gray link.
- Use the existing temporal rift system for Nihlium's occasional rusted rifts and search for a safe surface location at the sampled column.
- Introduce the adult Kuleyda as a creative spawn while Losting remains in development. Use ground-level fire and lava avoidance for both variants.

## 0.10.7

- Apply the 5% bonus to remaining destination visit time after doubling, compounding on each accepted gear. Entry closes at the earlier cutoff and the destination pad remains available for return until the visit timer ends.
- Right-click either paired pad with a stack of four or more Rusty Gears to force closure without spending gears or charging expiry wear for that closure. Respect existing Temporal Gear interference and destination restrictions. Spend a Temporal Gear only for a successful upgrade. Refuse a fourth gear on a disc whose original timer is 40 minutes or less.

## 0.10.3

- Placing a Stability Spikes spike, beacon, or lantern rolls a 5% Sanzu chance. A successful roll needs a clear site and no Sanzu within 12 blocks of the device. The lightning is audiovisual.
- Occupied Rustworld and Resolute pockets without a loaded Sanzu have a 1-in-12 roll each minute. Natural rifts last three minutes. Inside those pockets, stepping into a Sanzu returns the player beside their original DT.
- On spike placement, strip grass in a four-block radius for basic spikes or six for empowered spikes. Exposed bare soil becomes one of the damaged soils. Respect claims and leave crops and covered blocks alone.
- Generate patches of barren soil, rammed earth, packed dirt, trampled earth, and all vanilla devastated soil coverages in new Rustworld terrain. Vanilla devastated soil retains its mining restrictions.

## 0.10.2

- A Temporal Field placement starts a 3.5-second warning for everyone in the Resolute pocket. The forced return uses each visitor's linked origin and carries no timer-expiry wear.
- Valkoyev look for a clear ascent and dry landing within ten horizontal blocks. If the terrain blocks the recovery route, normal physics still applies.
- Use Stand Resolute 1.2.7 as the dependency floor because it supplies the Bottled Sanzu Rift and Enlightened Glass. Lost Relics stays optional.

## 0.10.0

- Supply Archvalkoyev, Tungster, and Resolute Quince from RetroTale. Prefer Stand Resolute's Valkoyev and accept its future Quince item in the focus recipe. Use non-igniting particles for Archvalkoyev lightning and exempt Archvalkoyev from the installed Temporal Field target filter.
- Harvest two fruit from each ripe Quince leaf block and roll one seed with one-third probability. Saplings mature in four in-game days when the canopy has room.
- Store guard hostility by player UID. The first witnessed chest opening makes nearby witnesses follow for up to ten minutes. A second witnessed opening in that window, damage to one of the guards, or successful Quince planting makes the player hostile to the Resolute guards.
- Use Survival- and explosion-resistant cathedral blocks that remain editable in Creative.

## 0.10.3

- Placing a Stability Spikes spike, beacon, or lantern rolls a 5% Sanzu chance. A successful roll needs a clear site and no Sanzu within 12 blocks of the device. The lightning is audiovisual.
- Occupied Rustworld and Resolute pockets without a loaded Sanzu have a 1-in-12 roll each minute. Natural rifts last three minutes. Inside those pockets, stepping into a Sanzu returns the player beside their original DT.
- On spike placement, strip grass in a four-block radius for basic spikes or six for empowered spikes. Exposed bare soil becomes one of the damaged soils. Respect claims and leave crops and covered blocks alone.
- Generate patches of barren soil, rammed earth, packed dirt, trampled earth, and all vanilla devastated soil coverages in new Rustworld terrain. Vanilla devastated soil retains its mining restrictions.

## 0.10.2

- A Temporal Field placement starts a 3.5-second warning for everyone in the Resolute pocket. The forced return uses each visitor's linked origin and carries no timer-expiry wear.
- Valkoyev look for a clear ascent and dry landing within ten horizontal blocks. If the terrain blocks the recovery route, normal physics still applies.
- Use Stand Resolute 1.2.7 as the dependency floor because it supplies the Bottled Sanzu Rift and Enlightened Glass. Lost Relics stays optional.

## 0.10.0-preview.1

- Keep Skytedel on its 56-minute limit. Use limestone terraces, seeded houses, carrot plots, and harvestable apples. Populate it with Witnesses, Thieflets, and vanilla rust creatures alongside a single unarmored 2 HP survivor.
- Finish Skytedel independently. The installed Stand Resolute 1.2.7 package contains Valkoyev, but no entity definitions for Archvalkoyev or Tungster and no Resolute Quince item. Evergrowth and the Cathedral require the missing companion content or a decision on owning those assets in RetroTale.

## 0.9.0

- Give Twisted Spire an exterior spiral ramp and a rooftop Eidolon. Use winding basalt chambers for Hollow of Rust and a rounded nine-by-nine-chunk footprint for Discus.
- Place Discus's central Bulk separately from the outdoor hostile groups. Block independent vanilla rust spawns in Rustworld pockets.

## 0.8.0

- Craft an Iron Gear by surrounding a rusty gear with four iron plates. Use a seeded room-and-passage maze for Labyrinth and Depths. Trap clusters on the edges of Depths corridors keep an untrapped route through each passage.
- Give Jonas' Workshop a fixed cruciform chamber plan and vary chest loot per link. Use the installed Eidolon encounter entity for its four boss rooms.

## 0.7.7

- Build Bulk as an original RetroTale rust creature with Drifter proportions enlarged at the shoulders, forearms, and jaw. Use 120 HP and a four-block slam radius as initial balance values.

## 0.7.6

- Roll for a natural Voidspires rift around an occupied pocket. Allow up to four loaded rust creatures, within ten blocks of active rifts. Use the existing rift renderer and keep the purple stability tint local to Void players.
- The next milestone requires Bulk. The local Vintage Story 1.22.7 entity assets and the installed companion ZIPs provide no Bulk entity definition. The handoff calls for a decision before starting the dungeon milestone in this case.

## 0.7.5

- Craft a Lootbag with seven cloth and one rope in the Void. Upgrade an empty Lootbag with eight Devoid Fuzz anywhere. Selecting a hotbar stack and then a numbered cell deposits it, and selecting a cell without a hotbar selection withdraws it.
- Show two rows of twelve slots at a time and use the scroll wheel to move through the Bloatbag. Count ten minutes of real time in the true overworld whenever the bag contains items. Emptying a bag restarts its lifetime.

## 0.7.4

- Use 24 HP for Heists and auto-release prey if the route fails, the prey or Heist leaves the dimension, or the 25-second carry limit expires. A Crumb's gloop deals 3 damage and can deal 1 more every two seconds for six seconds. Contact attachment deals 1 damage every two seconds.

## 0.7.3

- Cap loaded Witnesses at three and Tampers at six per pocket. Use 14 HP and 2 screech damage for Witnesses. Roll seeded Thieflet packs once at first generation, and give each Thieflet a small chance to drop gold or silver.

## 0.7.2

- Use Manifold's dark-sky cap and a dedicated dark palette for all three Void destinations. Scale controlled and passive entity gravity in those destinations without changing fall-death handling.
- Grow Tanglewood on clear Void Tangle surfaces beyond the arrival area. Fruiting sites use the vanilla mycelium growth interval of 10–20 in-game days divided by ten, with each timer stored on its substrate.

## 0.7.0

- Split the Void milestone. Start with all three layouts, travel, and ore placement. Use creative Devoid Fuzz to test Monarchium pending Witness drops.
- Roll Void gold and silver deposits per 6×4×6 cell with a 4% combined base rate. Use the available vanilla gold- and silver-bearing variants in chert and slate. The timer multiplier changes deposit frequency and preserves deposit size.

## 0.6.6

- Roll for a Royal Razorback once per occupied Violet pocket each spawn tick at a 1-in-120 chance. Cap the loaded population at one per pocket, separate from the fungal creature cap. Keep adult boar health and harvest yields.

## 0.6.1

- Keep Violet dark under the purple sky by using an invisible ceiling that blocks sunlight. Apply the ceilings, ponds, and plant placements to newly dialed Violet pockets so generated chunks and player edits are preserved.
- Apply one poison damage per second of contact in Violet ponds. Violet Twigfans use the vanilla dense purple fan coral model and drop one to three sticks when broken.

## 0.6.0

- Keep Deserted Valley ruin sites on three separate, slightly jittered plots. Select from compatible surface house schematics by seed. Use sandstone dry-stone for chiseled blocks and omit schematic markers and block entities until full schematic placement is available.
- Adapt vanilla wolf and brown bear combat to Trader animations and player targets. Apply the changes only to RetroTale's encounters. Use an iron Blackguard sword and a wood-and-metal shield for the Chieftain.
- Select temperate or arctic Brigand Spire camps by seed. Use a brown bear fur wrap in temperate camps and alternate polar and black bear fur wraps in arctic camps.
- Use an elevated Manifold block-position override so arrivals settle at the center of a DT tile. Keep the existing safe landing search for forced or manual returns to the overworld.

## 0.5.0

- Use enclosed caverns in a 3×3 chunk area. Solid roofs keep natural daylight out while players can bring their own light.
- Use the paired deck for Mycodom return travel. An empty-hand repeat interaction closes an untimed link only when nobody is inside and all saved returns have cleared.
- Spawn at most 18 loaded fungal creatures per inhabited Mycodom, with a weight ratio of 6 Sod, 3 Glirt, and 1 Tiollic. The null placeholder contributes nothing. Fungal Holes are limited to the overworld.
- Give Veridescent luminous caps and floor fungi. Cerulean gets low-output floor fungi and Violet gets no block light. Manifold 0.6.1 needs the corresponding base map columns loaded before propagating generated block light. Seed Cerulean's generated dim light once if Manifold leaves its sources dark, using the Vintage Story 1.22.7 chunk-light representation.

## 0.4.0

- Carry forward 0.3.2 as the verified replacement for 0.3.1.
- Use Manifold persistent dimensions for links that must survive restarts or empty periods. The local 0.6.1 probe verified server-side execution of `/manifold purge` with `controlserver` privilege. Limit automatic purging to a recorded instance owned by RetroTale after the link closes and visitor returns are safe.
- Use the paired destination-side Dynamic Transplanar in place of the old return pad for new links. Only the originating deck holds and consumes focus and Matera.
- Respect Build or Break claims when checking whether a temporal gear can erase obstructions. A blocked attempt consumes no gear when any obstruction is protected.
- Force activation repairs the path and opens the link before ordinary seated travel. A player who survives the clearance can sit again to travel.
- Treat Iron Gear, Devoid Fuzz, and Resolute Quince focus entries as reserved for their respective later milestones. The installed vanilla assets have no Iron Gear and the current Stand Resolute release has no Resolute Quince.

## 0.14.0

- Canaglia's recipe is the user's (0.15.0): 6 charcoal, 2 basalt, 2 obsidian, 4 iron, 2 meteoric iron. 
- Pillars must stay crossable: the deck, islands and pillars were checked with jumps of at most three empty blocks and one block up.
- The Embergloss's ingot chances are provisional.

## 0.15.0

- Shifted's recipe (8 gravel, 4 ferns, 4 sticks) is provisional.
- The user's text names "the voidbramble" but no such block existed, so it is a new block mixed with the Void Tangle's Tanglewood.
- "Unless you use range" is read as any projectile hit. The Lycuv splits into five, and the last of the five to die drops the Mutant Factor.
- The Mutant Factor never becomes a Terrorist or Fearmonger Factor, since those are the crafted top of the Terror line.

## 0.16.0

- "Vanilla flowers" accepts any flower block from the game. Flos has no creatures or dangers besides the bees, since none were described.
- High fertility soil is the game's soil-compost and terra preta is its soil-high.

## 0.17.0

- Terra's recipe (4 each of bauxite, chalk, limestone and clay) and its unlimited visit are provisional. It has no creatures, since none were described.
- The game only allows tin in hard rock, so Terra's cassiterite sits in knots of granite.
- Clayverns mix the game's four hardened clays with cavernclay in ten more colors. Pockets of blue, fire and red raw clay can be dug for pottery.

## 0.18.0

- Chart reads "chart:scanTopY" from a dimension's metadata and looks for ground from there down. DestinationInstances.MapTop sets it for roofed discs. A new roofed disc needs its own height there, inside the room and under the roof.
- The world map has thirteen colors. A block picks one with the attribute mapColorCode. Blocks that let rain through are skipped, so giant petals no longer do.
- Dungeon maps stay hidden until explored (user, 0.18.2). src/MazeMap.cs patches Chart's TrySamplePixel by name and keeps the explored cells on the client under ModData/RetroTale/explored.

## 0.19.0

- The Vulcan Forge is a place of its own, not a disc. See docs/VULCAN_FORGE.md. The user asked Claude to build it and will touch it up by hand.
- A bloomery counts as full with six fuel and as much ore as that fuel can smelt.
- The Molten Furnace holds 1600 degrees. The two forges get five coal again when somebody arrives and they are out.
- The Tongs of Lemnos are in Lost Relics 1.7.0. The item only exists while RetroTale is installed.

## 0.20.0

- One batch of 60 gears gives one ingot and one ingot gives one Bolt of Lightning. Damage, radius, durability and the smithing pattern are provisional.
- Molten Tempest is retrotale:ingot-moltentempest, not a variant of the game's ingot, so that recipes for any ingot in other mods can't use it.
- The gears are counted by the bloomery, because temporal gears don't stack.

## 0.21.0

- The permanent forge is one place for the whole world, not one per player or per Transplanar. Any Transplanar can be set to it with both relics.
- The red bloomeries, their chimneys and the Molten Furnace can't be broken in survival. They never drop, so a slip would have cost one for good.
- The recipe sits in destinations.json as "vulcan-forge" with implemented false, which keeps it out of the scrolls and the ordinary link code. src/VulcanForge.cs does the travel.

## 0.22.0

- Mirror Shield: chances and shares are the user's (2026-12-30), and so is "the holder still takes the full hit". No older design for it was found in any mod, branch or note. Block values, durability 900, 40 to 60 percent alloy, three ingots and the look are provisional.
- The alloy is retrotale:ingot-silvertitanium. The Molten Furnace went from 1600 to 1700 degrees so that it can melt titanium.

## 0.22.1

- The Mirror Shield only reflects while raised (user, 2026-12-30).
