# RetroTale handoff — 2026-12-06

Project files, design documents, assets, tests, and release ZIPs already match the playable branch. The handoff adds the original local smoke checks and a differing local copy of the v0.1.0 ZIP without replacing the published one.

Source snapshots are stored verbatim as `.cs.txt` so they do not enter the production project's source glob. The probe project files retain their original local references and may need path adjustments before reuse. Test worlds, logs, caches, client settings, and SDK outputs are not part of this handoff.

## Prior work

- `dfd8464` Add Jonas' Matera Container in RetroTale v0.2.3
- `6971e9e` Fix RetroTale assembly identity collision in v0.2.2
- `1ff6270` Sync the approved Dynamic Transplanar visual specification
- `8d31376` Add Jonas deck and Apportation Directives in v0.2.1
- `eb2530c` Build the 2x2 Dynamic Transplanar for v0.2.0 development
- `5a91d0d` Avoid the worker-thread texture atlas crash in v0.1.3
- `f56b60a` Anchor Township returns and install v0.1.2 without overwriting mods
- `c107d1c` Fix Township travel lifecycle for the v0.1.1 development build
- `6749764` Build RetroTale v0.1 Township development slice
- `6283a70` Document Resolute Quince progression between sanctuaries
- `1381d54` Require two Resolute Quince for Cathedral of Eternity focus
- `ecdf667` Record Evergrowth sanctuary and prohibit Rust-creature spawns: docs/IMPLEMENTATION.md
