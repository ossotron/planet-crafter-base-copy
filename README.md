# Base Builder — Copy & Move

**A base relocation and duplication tool for The Planet Crafter.** Move an entire settlement away from rising water or duplicate a working base, including its storage contents, without rebuilding every machine by hand.

By **ossotron** · v0.2.2 · Early release

> **Save safety:** Base Builder creates a separate save slot. It never overwrites your original world. The result becomes available after returning to the main menu and loading the new slot; this is not a live-paste mod. Back up your saves before using any mod.

## Features

- Select buildings, machines and other placed objects within a three-dimensional region.
- Move the selection to another location on the current planet, preserving object IDs, inventories and settings.
- Copy instead of move to create a second, independent base with new object and inventory IDs.
- Adjust the destination's height and rotate in 90° steps.
- Preview the destination through a wireframe, floor grid, object bounds and a direction arrow. Red indicates a destination obstructed by another placed object's centre.
- Keep the original world as a straightforward rollback point.

Since v0.2.1, Base Builder also moves physically placed crops associated with supported hydroponic and harvestable-growth machines, instead of leaving them at the original location.

## Compatibility

- The Planet Crafter **PC, game version 2.210** only. Other versions are rejected.
- **BepInEx 5.4.23.6** (Mono) was used for testing.
- Intended for a local single-player world. Do not use with connected multiplayer guests. Cross-planet relocation is not supported.
- The initial interactive build was tested on the Windows game under Proton on Linux. Native Windows and other loader versions have not been independently verified.
- This release includes an English in-game control panel.

## Install

1. Install BepInEx 5 (Mono) for your game, if you do not already use it.
2. Fully exit the game.
3. Open the release ZIP. Copy its `BepInEx` directory into the game installation directory, merging existing folders if prompted. The resulting file should be `BepInEx/plugins/BaseCopy.dll`.
4. Relaunch the game, open your world in single-player, and save using the game's normal save menu.

No additional DLLs or tools are included or required by this plugin beyond the game's own assemblies and BepInEx.

## Use

1. Press **F10** to open Base Builder. Move is the default. To switch to Copy, press **F8** before completing your selection.
2. Aim at a corner of your base and press **F7**. Aim at the opposite diagonal corner of the volume and press **F7** again. Include every floor: selection uses object centres, with 2 metres of extra vertical space below and 6 above the chosen corners. Do not accidentally include adjacent buildings.
3. Aim at the new location. The yellow wireframe is the destination; the cyan outline is the source. You can adjust its orientation and height before locking it.
4. Press **F7** to lock the destination. Check the preview and object counts, then press **F9** to create a new slot.
5. Return to the main menu and load the newly created **BaseMove-…** or **BaseCopy-…** save. Confirm your base, inventories, and machines before continuing play in the new world.

If an autosave occurs mid-operation, Base Builder reloads the updated save data and asks you to choose and confirm the destination again.

### Controls

| Key | Action |
| --- | --- |
| F10 | Open / close Base Builder |
| F7 | Set first corner, opposite corner, or destination |
| Shift + F7 | Use the player's position instead of the aimed point |
| F8 (before destination preview) | Switch Move / Copy |
| F8 (during preview) | Rotate by 90° |
| Ctrl + F8 (during preview) | Switch Move / Copy |
| PgUp / PgDn | Raise / lower destination by 1 m |
| Ctrl + PgUp / PgDn | Raise / lower by 10 m |
| Backspace | Return to the previous selection step |
| F9 (destination locked) | Create the new save slot |

Move translates the selected base in the new world. Copy keeps the original and places a duplicate in the new world. In both modes the original save remains unchanged.

## What is preserved?

The tool operates on placed, dynamic objects on the active planet and their linked inventory records. It preserves ordinary stored items, their ordering and properties, machine settings stored in those records, labels, colours, building panels, growth, and supported secondary and nested inventories. Inventory supply/demand settings and priorities are retained. Move retains existing IDs; Copy remaps them so the two sets do not share inventories.

Terrain, static scene objects, procedurally generated wreck content, players, and player inventories are excluded. Unknown record fields, missing references, cross-planet links and ambiguous external links are rejected rather than silently producing a partial result.

## Limitations & safety

- Save the world first. The mod reads the last on-disk save, not unsaved changes in memory.
- Selection uses object centres, not complete mesh intersection. The preview is an approximate wireframe using available renderer bounds, with up to 96 object envelopes and 220 centre markers; it is not a fully rendered ghost of the base.
- Destination checks look for existing dynamic object centres in the target region. They do not fully test terrain, clipping, future water level, physical stability or construction rules. Choose open, level ground above future water if relocating a flooded base.
- Unloaded geometry falls back to approximate bounds. Unique machines or other mods that store extra data outside supported records are not guaranteed.
- Do not use on a valuable world until you have tested the result in a separate slot. Inspect filled storage, crops, panels, and machine operation after loading.
- If another mod uses the same function keys, disable or reconfigure its conflicting shortcuts.
- To undo, load the original save slot. There is no need to delete either world.

## Uninstall

Exit the game and remove only `BepInEx/plugins/BaseCopy.dll`. Do not delete the entire BepInEx directory if other mods use it. Separate saved worlds remain on disk.

## Build from source

A local installation of The Planet Crafter 2.210 and BepInEx 5, plus the Mono compiler and runtime, are required. On Linux:

```sh
PLANET_CRAFTER_DIR="/path/to/The Planet Crafter" ./build.sh
```

The script compiles the plugin against your local game assemblies, outputs `dist/BaseCopy.dll`, and runs the synthetic-world test suite. It does not launch the game or inspect real saves. Game assemblies are not distributed with the source or binary release.

## Testing status

The underlying copy and move workflows were verified in an actual single-player game. The v0.2.2 build (English UI over the v0.2.1 logic) passed **75 automated checks** against synthetic save fixtures covering ID mapping, nested inventories, metadata, rotation, safe slot creation, overlap checks, displaced crop positions, and rejection of unsupported data. The large-world test exercised 5,000 filled storage objects. This is not proof of compatibility with every machine, mod, or world; please report reproducible issues with the game and plugin versions.

## Credits

Original mod code and distribution: **ossotron**. The Planet Crafter belongs to Miju Games; this is an unofficial, independent community mod. It references the game's assemblies and BepInEx at runtime. No game assets or third-party assemblies are included.

## License

The original source code and accompanying documentation are licensed under the MIT License. See [LICENSE](LICENSE). This license does not apply to The Planet Crafter, BepInEx, or any third-party assemblies.
