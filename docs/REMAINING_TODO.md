# RetroTale remaining work handoff

This document tracks work that remains after the v0.10.18 and v0.10.19 shrine changes.

## Repository state at handoff

- Vintage Story target: 1.22.7, .NET 10, Manifold 0.6.1.
- `main` is v0.10.18 at commit `4ed64f2`.
- `feature/v0.10.19` is at commit `1ea4ba1`. It adds breakable player-crafted shrine variants with a 24-hour cooldown saved in the dropped item and restored on placement.
- v0.10.19 built with zero warnings or errors. Its 74 core tests passed. A separate runtime probe confirmed both crafted shrine types preserve their cooldown through breaking and replacement and the original world shrines produce no item drops.
- The full graphical client acceptance test has not been completed. Do not report gameplay as fully verified.
- User-facing implementation in this document means implementation, build/package, automated checks, game/server load where possible, and a player-facing test checklist. Merge and release only after the user's review workflow.

## Ordered remaining work

### 1. Review and merge v0.10.19

Review `feature/v0.10.19`, then merge it to `main` through the repository's normal review process. Verify the ZIP at `releases/RetroTale_m0.10.19_VS1.22.7.zip` remains attached to the branch.

Player checks:
1. In Creative, confirm Crafted Divine Altar and Crafted Rotten Shrine are available.
2. Place each, offer its matching gear, and confirm the gift is granted once.
3. Confirm each crafted shrine refuses another offering during its 24-hour cooldown.
4. Break and replace each shrine before cooldown expires. Confirm the remaining cooldown persists.
5. Confirm breaking/exploding the original Cathedral Divine Altar or Hollow of Rust Rotten Shrine does not produce a block drop.
6. Confirm the original shrines remain unbreakable, including by explosion.

### 2. Complete the Lost Relics ritual items

Required source to integrate against is Lost Relics v1.5.12. The uploaded v1.5.12 ZIP contains the compiled assembly and assets only. The RetroTale repo and available Lost Relics source checkout do not contain the matching v1.5.12 source. Obtain that source checkout before modifying Lost Relics. RetroTale can still implement compatible integration by item code and runtime lookups where appropriate.

Implement and verify:

- A Book of Rituals used on a Shrine or Altar becomes a Rotted Book of Rituals or Blessed Book of Rituals matching that structure.
- Rotted Book plus a riveted iron block recreates a breakable Rotten Shrine. Blessed Book plus a riveted gold block recreates a breakable Divine Altar. Preserve the agreed material mapping. Each crafted shrine has a 24-hour cooldown, persists through breaking/replacement, and cannot be converted into the opposite type.
- Rotted Book + Book of Warding + Blessed Book creates a Binding of Binds.
- Binding freezes Rust and Resolute creatures in place for 90 seconds. Frozen targets cannot move, flee, or attack and remain eligible for banishment.
- While sitting, the Binding can banish. Holding right-click on the ground provides the push action while standing. Apply these controls to rituals and shrine/altar creation as specified.
- Warding remains unlimited-use. Ritual book has three uses and regenerates one use at each in-game noon. It breaks when fully used up.
- Keep server-authoritative item consumption, cooldown persistence, creature filtering, and safe behavior for missing optional integrations.
- Validate recipe IDs and item IDs against actual v1.5.12 assets/source. Add automated tests for state and consumption logic. Run a game/server load check, then provide a player test checklist.

### 3. Complete deferred Vulcan Forge work if it remains in scope

The implementation contract describes this as deferred content, not a prerequisite for the ritual branch. Confirm with the project owner whether to schedule it after rituals. The detailed design lives in `docs/IMPLEMENTATION.md` under “Lost Relics optional integration: Tongs of Lemnos and Vulcan Forge.”

Remaining elements include:

- Tongs of Lemnos access, safe return to the saved location/dimension, death and disconnect handling, dropped-tongs recovery, and persistence across restart.
- A fresh forge dimension with permanent local sunset, lighting, no mob spawns, volcano and magma vents, and exactly eight functional non-portable Vulcan Bloomeries, two preheating forges, one always-hot Molten Furnace with a crucible, and one steel anvil.
- Permanent Dynamic Transplanar unlock using the specified focus recipe and two reusable relics. Persist the permanent dimension and player changes on revisits.
- Bloomery processing with 60 Temporal Gears into Molten Tempest, cooling and reheating rules, one smithing output recipe for Bolts of Lightning, and a thrown bolt that calls non-igniting lightning.
- Resolve every explicitly unspecified gameplay value in the implementation contract before final balance acceptance. Verify the actual companion item codes.

### 4. Finish end-to-end Vintage Story acceptance

Run a clean client playtest with the required companion mods and inspect client and server logs for RetroTale errors. Test changes in the target mod versions.

At minimum, cover:

- Dynamic Transplanar dialing, entry from both endpoints, safe return, visit countdowns, expiry, offline visitors, disconnect/restart recovery, obstruction and recovery, and cleanup without reusing stale visitor records.
- Focus matching, consumption and inscription. Matera classification/caps, container infusion and refilling, repair, Sanzu requirements, and failure atomicity.
- Destination generation, loot, creature spawns, behaviors, drop tables, and return paths across all 22 catalog entries.
- Void gravity and Void fall death, rifts, Lootbag/Bloatbag timed loss and chest transfer without duplication or silent item loss.
- Cathedral and Rust shrine offerings, persistent gifts, normal/spike damage multipliers, faction tags, crafted shrine cooldown persistence and item/drop behavior.
- All client visuals, animations, sounds, and HUD feedback.
- Clean logs on a new world and on a world containing saved links/player return records from a previous build.

Keep the Mods folder and running game untouched during automated development work. For a client test, use an isolated test data directory or have the player install the tested ZIP themselves.

## Not part of this handoff

The original `CHATGPT_HANDOFF.md` milestone descriptions for v0.3.1 through v0.10.0 are historical. Those destination features are already in the current destination catalog and code. This statement does not claim all of their acceptance tests have passed.

## Reference documents

- `docs/IMPLEMENTATION.md` is the detailed gameplay contract and source for unresolved specifications.
- `docs/DECISIONS.md` records decisions made for earlier milestones.
- `docs/CHANGELOG.md` records packaged versions.
- `docs/CHATGPT_HANDOFF.md` retains historical milestone order and testing guidance. Use this handoff for the current remaining work list.
