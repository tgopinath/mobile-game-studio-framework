# Third-party licences

Every third-party code library, font, sound or art asset that enters this repository needs:

1. Its full licence text saved here as `LICENSES/<component>-<SPDX-id>.txt`.
2. A row in `LICENSES/THIRD_PARTY.csv`.
3. For art/audio/fonts, a row in the asset registry in `game-studio-assets` (source URL, author, licence, commercial use, attribution, modification, date obtained, games using it).

Rules:
- Check the licence of each individual asset, not the website it came from. Free asset sites mix CC0, CC-BY, CC-BY-NC and custom licences.
- No `NC` (non-commercial) or `ND` (no-derivatives) assets in anything that ships.
- Unity Asset Store content is under the Unity Asset Store EULA: usable inside Unity games, not redistributable as raw files in a public or shared repo.
- Fonts: prefer SIL OFL 1.1; ship the OFL text with the game.

Phase 1 ships no third-party components, so the CSV only has its header.
