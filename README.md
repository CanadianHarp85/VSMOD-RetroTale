# RetroTale

Development scaffold for Vintage Story 1.22.7 / .NET 10. **Not yet a playable mod.**

Original idea and design: SniperGecko. Built in whole or in part by Claude (Anthropic) and/or ChatGPT (OpenAI).

## Dependencies
Required: Manifold (0.6.1 target), Chart, Stand Resolute (1.2.0 baseline plus the not-yet-implemented Sanzu feature). Optional: Lost Relics, Rustbound Magic, Stability Spikes, Temporal Field Idol. Atlas is development only; Manifold Sample is a reference, not a runtime dependency.

## Build
Set VINTAGE_STORY to the game install and supply the extracted Manifold DLL with `-p:ManifoldDll=...`. Do not distribute third-party game/dependency assemblies. Build and test against actual VS 1.22.7 before distributing. Final release naming: `RetroTale_m<version>_VS1.22.7.zip`.

See docs/IMPLEMENTATION.md for requirements and outstanding integration work. Destination data is under assets/retrotale/config/destinations.json; focus category names are semantic identifiers, not validated game asset codes.

## Status
This is source preparation, not a tested release. Do not install in a production save.

## 0.3.0
- Fungal Holes: ground rifts that open near players (surface and cave floors), sprout vanilla mushrooms, release Glirts (hostile, 1 block), Tiollics (hostile, 3.5 blocks) and Sods (passive, sometimes drop Green Cracked Russula), then close after 24-72 in-game hours. Config: ModConfig/retrotale-fungal.json. Admin command: `/fungalhole` (open at your feet) and `/fungalhole close`.
- Dynamic Transplanar travel now triggers by sitting down (G) on the platform for 3 seconds (was sneaking). You arrive standing, and must stand up before sitting can trigger travel again.
