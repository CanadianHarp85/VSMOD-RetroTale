# RetroTale changelog

## 0.5.0

- Added the untimed Violet, Veridescent, and Cerulean Mycodoms with seeded pools and caverns, destination-specific lighting and terrain, and paired Transplanars.
- Added creative Mycodom directives and a per-instance Sod, Glirt, and Tiollic spawner with configurable weights and caps.
- Fixed mushroom focus matching for wall-growing varieties and load the destination deck on demand when a player approaches an active link after unloading or restart.

## 0.4.0 (unreleased)

- Load destination recipes from data and generate a seeded Forgotten Township for each new link.
- Pair the Transplanars, check both decks for interference, and support a temporal-gear override.
- All 28 core tests pass. The isolated server verified generation, purge, and recovery of a saved link and modified block after restart. Live traversal, death handling, and the cloche appearance still need client verification.

## 0.3.2

- Added the missing Center attachment to Glirt, Tiollic, and Sod.
- Verified Mushroom Hole growth, closure, underground placement, and mushroom drops. Verified the Township trip and early return on Vintage Story 1.22.7 with Manifold 0.6.1.
- All 26 core tests passed. The game issued weather-region warnings on Township entry.

## 0.3.1

- Updated fungal spawning to use the Vintage Story 1.22.7 position API. Superseded by 0.3.2 after live testing reported missing mob attachment points.
