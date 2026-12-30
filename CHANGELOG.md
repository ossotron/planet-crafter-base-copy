# Changelog

## 0.2.2 — English UI

- Translated the in-game control panel, status messages, placement labels and warnings to English.
- No changes to save handling, movement logic, controls, or safety checks.
- Rebuilt and reran all 75 automated checks.

## 0.2.1 — Crop placement fix

- Fixed physically placed harvestable crops remaining at their old coordinates after relocation or duplication.
- Crop positions and rotations now follow their associated supported growth machine. Ordinary stored items remain unchanged.
- Added regression checks for crop relocation, crop duplication, ID integrity, and ordinary inventory items that contain stale position records.
- 75 automated checks passed.

## 0.2.0 — Move mode and placement preview

- Added Move mode while retaining independent Copy mode.
- Move preserves existing IDs and inventory contents in a new world slot.
- Added a clearer destination wireframe, approximate object envelopes, floor grid, orientation arrow, size and height readouts, and destination occupancy warnings.
- Added move-specific tests, including a large-world case.

## 0.1.0 — Initial copy tool

- Select a region, rotate, adjust height, and copy a base into a new save slot.
- Retains supported object metadata, storage contents, and nested inventories.
- Rejects unsupported or ambiguous save data instead of overwriting the original slot.
