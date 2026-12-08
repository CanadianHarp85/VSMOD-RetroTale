# RetroTale: finish the mod from v0.3.0 (paste everything below into ChatGPT)

You are taking over coding of **RetroTale**, a Vintage Story mod, at github.com/CanadianHarp85/VSMOD-RetroTale. Claude built the working base (main = **0.3.0**). From now on you write the code and push; Claude reviews your pushed commits and diagnoses crash logs. Work one version at a time, in the order below. Do not start the next version until the current one builds, loads cleanly, and its acceptance criteria pass.

Read these first, in the repo:
- `docs/IMPLEMENTATION.md` - the full design contract (every destination, creature, item). It is the source of truth for *what*; this file is the source of truth for *order and how*.
- `assets/retrotale/config/destinations.json` (21 destinations: focus recipes, colours, timers, kind, extra metadata) and `assets/retrotale/config/transplanar.json`.
- `src/` (layout below) and `README.md`.

---

## 1. Conventions (do not break these)

- **Game**: Vintage Story **1.22.7**, **.NET 10** (`net10.0`). Build against the local install (`VintagestoryAPI.dll`, `Mods/VSEssentials.dll`, `Mods/VSSurvivalMod.dll`, `Lib/0Harmony.dll`, `Lib/protobuf-net.dll`); never ship those DLLs.
- **Manifold 0.6.1** is the dimension library. Build with `-p:ManifoldDll=<path to Manifold.dll extracted from the Manifold zip in my Mods folder>` (`C:\Users\NH\AppData\Roaming\VintagestoryData\Mods`). Read the real API from that DLL / its XML docs; do not guess signatures. Docs: https://leonfvt.fr/Manifold/ and https://mods.vintagestory.at/manifold. If Manifold lacks something you need, STOP and say exactly which call is missing.
- **modinfo.json**: modid `retrotale`, author `SniperGecko`, keep the contributors line ("Built in whole or in part by Claude (Anthropic) and/or ChatGPT (OpenAI)") and the existing LICENSE file. Dependencies stay `game 1.22.7` + `manifold 0.6.1` (Stand Resolute stays a *soft* integration: look up its items/entities by code at runtime and degrade gracefully if missing).
- **Version every build.** Bump `modinfo.json` `version` for *every* zip you hand me, even a one-line fix. The csproj names the assembly `RetroTale.$(Version)`; build.ps1 passes the version from modinfo. Reason: I swap zips without quitting the game, and VS refuses to load a second assembly with the same name in one process ("Assembly with same name is already loaded"), so a same-named build silently doesn't load.
- **Zip name**: `RetroTale_m<version>_VS1.22.7.zip` (e.g. `RetroTale_m0.4.0_VS1.22.7.zip`), built by `build.ps1`, containing `modinfo.json`, `LICENSE`, `RetroTale.dll`, `assets/` at the root. Commit each released zip to `releases/` on your branch (the `.gitignore` ignores `*.zip`, so use `git add -f`).
- **Creative tab**: every item/block/creature-spawner goes in creative tab `almostmods` (shared by all my mods).
- **Language**: all player-facing strings go in `assets/retrotale/lang/en.json`.
- **Branches**: create `feature/v<version>` from the latest `main` for each version (e.g. `feature/v0.4.0`). Push the branch; **do not push to main**. Claude reviews and merges. Keep commits few and meaningful. After pushing, tell me the branch, commit hash and a short in-game test checklist.
- **Server authority**: all inventory changes, focus consumption, Matera deductions, link creation and teleports happen server-side and atomically. No duplication paths (scrolls, focus items, lootbags, relic keys).
- **No destructive installs**: build.ps1 never overwrites or deletes files in my Mods folder. Don't ask me to restart my PC (relaunching the game is fine). I test in a creative superflat world at low Y; I keep only the newest RetroTale zip in Mods.

## 2. Current architecture (main = 0.3.0)

| File | What it does |
| --- | --- |
| `src/RetroSystem.cs` | Main ModSystem. Gets Manifold (`sapi.GetManifoldServer(this)`), registers the **static** dimension `retrotale:township` via `Registry.Define(...).WithWorldgen(new Township()).WithFixedSpawn(...).WithGenerationRadius(1).WithRespawnBehavior(RespawnBehavior.Overworld).RegisterStatic()`, pre-generates it with `manifold.GenerateRegion` + `RelightRegion` at RunGame. Tracks visitors (`ReturnVisit` records saved as JSON in SaveGame key `retrotale-visits-v1`), countdown HUD packets, timed expiry, return (Manifold `TryTeleportPlayer` to `manifold:overworld`, landing beside the original DT), death-in-destination return, the **sit-to-travel** tracker (`Controls.FloorSitting` held 3 s on the platform or return pad), and the client stand-up nudge (WatchedAttribute `retrotale-standup`, player must stand before travel re-arms). |
| `src/Platform.cs` | `FocusEntity` block entity: 16 focus channels, repairs, Matera, Sanzu, link state, Apportation Directive use. **The Township destination is hard-coded here** (`FocusEntity.Township`, `FocusCategory`). destinations.json is NOT loaded at runtime yet. |
| `src/DynamicPlatform.cs` | The 2x2 Dynamic Transplanar multiblock (nw/ne/sw/se + `-lit` variants). |
| `src/Core/*.cs` | Pure logic, unit-tested (`tests/RetroTale.Core.Tests`, 26 tests): `TransplanarState` (repairs, Matera, Sanzu, focus `Match`, `LinkState`), `VisitCountdown`, `ReturnVisit`, `MateraInfusion`. Keep these engine-free and keep tests green. |
| `src/Township.cs` | `IWorldgenStrategy` for the Township: flat ground, 4 fixed houses, one chest stocked in the `ColumnGenerated` event. **Identical every time** (to be replaced, see v0.4). |
| `src/TownshipDeath.cs` | Keep-inventory on death inside the Township dimension. |
| `src/Directive.cs` | Scroll of Apportation Directive (inscribe from a matched focus, restore focus later); creative pre-made Township scroll. |
| `src/MateraContainerSystem.cs`, `MateraContainerItem.cs`, `MateraInputs.cs` | Jonas' Matera Container (GUI, category infusion, water 20 units/s). `MateraInputs` is the shared Matera classifier. |
| `src/Fungal.cs` | 0.3.0 Fungal Holes: `EntityFungalHole` (grows vanilla mushrooms, releases Glirt/Tiollic/Sod, closes after 24-72 in-game h), `FungalSystem` spawner near players in dimension 0, config `ModConfig/retrotale-fungal.json`, admin `/fungalhole [close]`. Assets in `assets/retrotale/entities/fungal/`, shapes/textures generated by `tools/gen_fungal.py`. |
| `src/CountdownHud.cs`, `src/ClientAtlasWorkaround.cs` | Visit timer HUD; Harmony workaround for a worker-thread texture-atlas crash (keep it). |

DT activation order (confirmed with me): repairs (2 temporal gears, 5 metal parts, 15 metal scrap) -> Matera (>= 1250 across >= 5 of 7 categories; Jonas' Matera Container refills all 7 to 250, and in creative it also completes repairs) -> Bottled Sanzu Rift (`standresolute:enlightenedbottle-sanzu`) -> 16 focus items -> sit (G) 3 s on the platform.

## 3. Pitfalls already learned (read before coding)

1. **Animation keyframes must key all three rotation axes** (`rotationX`, `rotationY`, `rotationZ`) on every element they touch, or VS throws "Nullable object must have a value" when the entity renders. `tools/gen_fungal.py` shows the pattern.
2. **Worldgen block accessor is staged**: block entities (chests) don't exist until the column commits. Fill containers in Manifold's `ColumnGenerated` event (see `Township.StockChest`).
3. Chests in custom dimensions are broken on VS 1.22.4/1.22.5 (fixed 1.22.6+). We target 1.22.7.
4. **Engine lightning damages and starts fires.** For "lightning" visuals use particles + sound only unless the spec says otherwise.
5. **Avoid protobuf in new code** (`RegisterMessageType<T>` / `SaveGame.GetData<T>` with ProtoContract). Use JSON/plain bytes or WatchedAttributes. Existing protobuf channels in CountdownHud and MateraContainerSystem work; leave them.
6. **Travel gesture is sitting (G / `Controls.FloorSitting`), not sneaking**, both at the DT and the return pad. The old docs say "sneak"; they are outdated on this point.
7. A Manifold dimension is **never deleted while a player is inside**. Return everyone before `Registry.TryRemove`.
8. **Verify every asset code against 1.22.7 assets** (e.g. `game:flaxfibers`, mushroom codes, rock variants). Never guess. Unknown codes must fail loudly at load with a clear log line, not crash later.
9. Teleports: a teleport can commit before `Pos`/`Teleporting` update; RetroSystem already handles retries. Reuse its return path rather than writing a second one.
10. Client vs server: entity/visual code must be safe on both sides; spawn logic server-only.
11. Don't change Stand Resolute or Lost Relics from this repo.

## 4. Procedural vs fixed destinations (decision for this handoff)

Every link already creates a **fresh instance** (design rule). On top of that, destinations are generated from a **per-link seed** so they differ every visit. Loot is always rolled per instance from weighted tables.

| Generation style | Destinations |
| --- | --- |
| **Fully procedural** (layout, terrain, structures and loot all vary per seed) | Forgotten Township, Brigand Spire camp, Chieftain's Hold camp, Silent Archive, Buried Labyrinth, Shattered Depths, Hollow of Rust, Arctic King's Valley, Violet / Veridescent / Cerulean Mycodom, Void Tangle, Voidspires, Void Monarchium, The Deserted Valley (terrain + which 3 ruins), Discus terrain |
| **Fixed landmark, procedural surroundings** (the signature building is the same every time, terrain/props/decoration/loot vary) | Twisted Spire (tower), Discus (central Bulk structure), The Skytedel (concentric terrace plan fixed, houses/gardens vary), Cathedral of Eternity (cathedral fixed), Evergrowth (ziggurat + coliseum fixed, jungle varies), Jonas' Workshop (hand-built rooms, loot varies) |

### Township variation (must ship in v0.4.0)
Seed = stable hash of the link GUID. From the seed choose:
- **Town plan**: one of crossroads, single main street, ring around a central plaza/well, or scattered hamlet. The return pad sits at the plaza/street centre, always on open flat ground.
- **Palette**: one rock type (from the vanilla rock list, used for cobblestone/stone brick) and one wood type (planks/logs) per town; occasional mixed repairs.
- **Buildings**: 4 to 9 buildings from a small grammar: footprint 5x5 to 9x7, 1 or 2 storeys, gable or flat roof, door on the street side, window gaps. Building roles: house, smithy (anvil/forge leftovers), granary (barrels, baskets), chapel (bigger, taller), storehouse. 15 to 35 % are ruined (missing wall chunks, collapsed roof, vines/moss, gravel piles).
- **Props**: well, fences, dead farm plots, hay bales, broken carts, lanterns, signposts; gentle noise terrain around the town with trees and bushes outside the walls.
- **Loot**: 2 to 5 chests, each rolled from a role-specific weighted table (ingots, nails, rope, bread, tools, seeds, linen, a small chance of a Jonas part or temporal gear). Tables live in a JSON asset (`assets/retrotale/config/loot/township.json`), not in code.
- Hand-built pieces may be stored as VS `BlockSchematic` JSON in assets and placed with rotation; procedural placement decides which/where.
- Determinism: same seed = same town (useful for bug reports; log the seed on link creation and provide `/retrotale seed`).

## 5. Ordered task list

### v0.3.1 - verify 0.3.0 in game and fix
Nothing new. 0.3.0 (Fungal Holes and sit-to-travel) has **not been tested in game yet**.
- Load a creative world with Manifold + Stand Resolute + RetroTale; fix every RetroTale error/warning in `client-main.log` / `server-main.log`.
- `/fungalhole` at feet: hole appears, mushrooms sprout within its radius, Glirt/Tiollic/Sod come out; Glirt (1 block) and Tiollic (3.5 blocks) attack, Sod (0.5 x 0.5) is passive and sometimes drops Green Cracked Russula; mobs drop mushrooms only; animations play without exceptions. `/fungalhole close` removes it. Natural holes appear on surface and cave floors over time (temporarily raise `HoleChancePerCheck` to test).
- DT: sit 3 s on the platform travels; arrival standing; sitting again does nothing until the player stands up once; sit 3 s on the return pad returns early.
- **Accept**: clean logs, all of the above observed, core tests pass.

### v0.4.0 - destination framework + procedural Township
1. Load `destinations.json` at runtime into `DestinationDefinition`s (keep `TransplanarState.Match`). Add an `"implemented": true|false` field; unimplemented destinations match but the DT refuses with a clear message ("This destination is not reachable yet"). Remove the hard-coded Township from `Platform.cs`.
2. **Focus category resolver** as data: `assets/retrotale/config/focuscategories.json` maps each semantic category (`cobblestone`, `clay`, `mushrooms`, `rot`, `stone`, `temporal-gear`, ...) to asset code patterns / item classes, verified against 1.22.7. Companion-mod codes (e.g. `resolute-quince`, `jonas-part`) resolve at runtime and simply never match if the mod is absent.
3. **Fresh instance per link**: when a link opens, create a dimension `retrotale:<destId>-<short link id>` at runtime (`Registry.Define(code).WithWorldgen(strategyFactory(seed))...Create()`; choose Persistent vs Ephemeral after reading Manifold's lifecycle docs: the instance must survive server restarts and short empty periods while the link is active). Store dimension code + seed in `LinkState` (already has `DimensionCode`). When the link ends and nobody is inside, `TryRemove` it. On load, remove orphaned RetroTale instances whose link no longer exists.
4. Generalise the per-destination rules (timer from `visitMinutes`, keep-inventory-on-death, respawn to overworld, warning schedule from transplanar.json) so TownshipDeath / Tick logic works for any RetroTale instance, keyed by kind. Place a paired Dynamic Transplanar at the destination arrival point in place of the return pad. Support sitting to travel at either endpoint, including first-time inbound travelers. Give active, unobstructed endpoints a tall link-colored glow and require four clear block layers over the entire 2×2 deck at both ends. See `IMPLEMENTATION.md` for obstruction and extraction behavior.
5. **Untimed links** (`visitMinutes: null`): no timer, no forced extraction. Players leave via the return pad. Proposed closure (Gecko to confirm, see questions): empty-hand right-click the DT while nobody is inside the instance -> "Close link to X?" -> closes link and removes the instance. Admin `/retrotale closelink`.
6. Procedural Township per section 4. Creative Apportation Directive scrolls generated for every `implemented` destination.
7. **Accept**: two consecutive Township links produce visibly different towns (different plan/palette/buildings) and different loot; same seed reproduces the same town; leaving and re-entering during one link returns to the same instance; after expiry the instance is removed (check Manifold `/manifold` listing); restart mid-visit keeps the link and return records; keep-inventory on death still works; logs clean.

### v0.5.0 - the three Mycodoms + fungal mobs inside them
- Violet, Veridescent and Cerulean Mycodom per `IMPLEMENTATION.md` "Mycodom and Tanglewood": fully procedural, damp, water and shallow pools, untimed. Violet: giant mushrooms, violet/black palette, **no** fungal light. Veridescent: giant mushrooms, luminous green/turquoise fungi giving navigation light. Cerulean: **no** giant mushrooms, giant irregular rock pillars, dense blue moss on the ground, blue-green/yellow moss on pillars/walls, dim. Use `lighting` / `fungalPalette` / `giantRockPillars` metadata from destinations.json to drive the generator.
- Giant mushrooms are block-built variants based on vanilla fly agaric (8-14 tall), black trumpet (5-9), Devil's bolete (4-7), chanterelle (3-6). Ordinary small vanilla mushrooms scattered.
- **Glirt, Tiollic and Sod spawn naturally in all three Mycodoms** (reuse the 0.3.0 entities; Sod most common). Use a RetroTale-owned spawner per instance (vanilla runtime spawning may not run in custom dimensions; verify). Spawn weights/caps in `assets/retrotale/config/mycodom-spawns.json`. Optional: Fungal Holes can also appear inside Mycodoms.
- **Placeholder for the big dangerous fungal mob**: Gecko will spec it later. Add an entry in `mycodom-spawns.json` like `{ "code": null, "placeholder": "big-fungal-mob (TBD by SniperGecko)", "weight": 0 }`, skipped when `code` is null. Do **not** invent the creature.
- **Accept**: each Mycodom generates differently per link, the three are clearly distinguishable at a glance, lighting rules hold (Violet dark without torches, Veridescent navigable without torches), fungal mobs spawn and behave as on the overworld, return pad works, untimed link closes only deliberately.

### v0.6.0 - simple overworld destinations
The Deserted Valley (3 ruins chosen from vanilla/compatible structures), Silent Archive (6 min, lore rooms/shelves), Brigand Spire (hostile bandits: use vanilla bandit/drifter-equivalent entities that exist in 1.22.7, verify codes), Chieftain's Hold (camp + boss; boss can be a buffed vanilla humanoid until specced), Arctic King's Valley. **Accept** per destination: generates per seed, timer and warnings correct, extraction at 0 returns everyone, loot rolls, logs clean.

### v0.7.0 - Void family (largest chunk; split into 0.7.x as needed)
Void Tangle, Voidspires, Void Monarchium per IMPLEMENTATION.md (half gravity, permanent night, Chert/Slate with Mantle core, gold/silver ore only, Hovels, no dirt/grass). Creatures: Witness, Heist, Thieflet, Tamper, Crumb. Lootbag (Void-only craft, 24 slots, 10-min overworld tear, chest auto-unload) and Bloatbag (720 slots, 8 Devoid Fuzz). Void fall = the one death that does NOT keep inventory. Tanglewood flora. **Accept**: every rule listed in those sections, Lootbag never deletes items silently, no dupes on chest unload.

### v0.8.0 - dungeons
Buried Labyrinth (220 min, maze, Bulk), Shattered Depths (115 min, crumbling traps), Jonas' Workshop (20 min, fixed rooms). Verify whether "Bulk" exists as a 1.22.7 entity; if not, stop and ask.

### v0.9.0 - Rustworld
Twisted Spire (fixed tower boss), Hollow of Rust (locusts, bells, nightmare mobs, Bulk), Discus (9x9-chunk rounded disc, very dense mobs, central structure with exactly one Bulk). Zero temporal stability.

### v0.10.0 - Resolute destinations (need Stand Resolute)
Cathedral of Eternity (untimed, needs 2 Resolute Quince), Evergrowth (43 min, no rust creatures at all, Seraphs/Valkoyev/Tungster/Archvalkoyev from Stand Resolute, Resolute Quince tree), The Skytedel (56 min, flying terraced city, one fleeing Seraph). Look up SR entities by code at runtime.

### Later (not before 1.0 unless asked)
Lost Relics integrations (rare directive loot, Tongs of Lemnos / Vulcan Forge, Molten Tempest / Bolts of Lightning) - see IMPLEMENTATION.md; they mostly live in Lost Relics.

## 6. Testing each version
- Unit tests: `dotnet test tests/RetroTale.Core.Tests` must pass; add tests for new pure logic (seeded layout choice, loot rolls, focus resolver).
- Real load: build with build.ps1, start the game or a headless server (`dotnet VintagestoryServer.dll --dataPath <testdir>` with Manifold, Stand Resolute and RetroTale in `<testdir>/Mods`), create a creative superflat world, and fix every RetroTale line in the logs before pushing. The server probe mods in `handoff/` (`.cs.txt`) are reusable after fixing reference paths.
- When you push, give me a numbered in-game test checklist (creative tab items, commands, what I should see).
- If something only fails in my game, ask me for `client-main.log` and `server-main.log` from `C:\Users\NH\AppData\Roaming\VintagestoryData\Logs`.

## 7. Open questions for Gecko (don't block on these; use the proposal and note it)
- Untimed link closure gesture (proposal in v0.4 step 5).
- The big dangerous fungal mob (placeholder only until specced).
- Bosses/creatures whose stats are "unspecified" in IMPLEMENTATION.md: pick sensible values, put them in config JSON, and list them in your push message so Gecko can tune them.
