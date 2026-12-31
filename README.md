# RetroTale

Development scaffold for Vintage Story 1.23.0-rc.1 / .NET 10. **Not yet a playable mod.**

Original idea and design: SniperGecko. Built in whole or in part by Claude (Anthropic) and/or ChatGPT (OpenAI).

## Dependencies
Runtime requires Manifold 0.6.1 and Stand Resolute 1.2.7 for Bottled Sanzu Rifts and Enlightened Glass. Chart is part of the planned playtest setup. Lost Relics, Rustbound Magic, Stability Spikes, and Temporal Field Idol are optional integrations. Atlas and Manifold Sample are development references.

## Build
Set VINTAGE_STORY to the game install and supply the extracted Manifold DLL with `-p:ManifoldDll=...`. Do not distribute third-party game/dependency assemblies. Build and test against actual VS 1.22.7 before distributing. Final release naming: `RetroTale_m<version>_VS1.22.7.zip`.

See docs/IMPLEMENTATION.md for requirements and outstanding integration work. Destination data is under assets/retrotale/config/destinations.json; focus category names are semantic identifiers, not validated game asset codes.

## Status
This is source preparation, not a tested release. Do not install in a production save.

## 0.3.0
- Fungal Holes: ground rifts that open near players (surface and cave floors), sprout vanilla mushrooms, release Glirts (hostile, 1 block), Tiollics (hostile, 3.5 blocks) and Sods (passive, sometimes drop Green Cracked Russula), then close after 24-72 in-game hours. Config: ModConfig/retrotale-fungal.json. Admin command: `/fungalhole` (open at your feet) and `/fungalhole close`.
- Dynamic Transplanar travel now triggers by sitting down (G) on the platform for 3 seconds (was sneaking). You arrive standing, and must stand up before sitting can trigger travel again.
