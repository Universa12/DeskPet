# DeskPet — Privacy

## What we listen to

Global low-level hooks count **clicks** and **key presses** for pet needs and progress.

For secret matching, a short **RAM-only ring** of physical VK codes (A–Z / 0–9) is kept — not layout text, not words as typed.

## What we never write

- No keylogs
- No typed text / layout characters
- No secret ring contents on disk or in Serilog logs

Save file (`%AppData%/DeskPet/save.json`) stores needs, progress ids (discovered secrets / lore / cosmetics), **activity totals** (click/key/word counts by day·month·lifetime — counts only), window bounds, and settings — not input buffers.

## Quiet modes

In Do Not Disturb, auto-quiet fullscreen, scheduled quiet hours, or when **Enable secret matching** is off, secret matching does not run (keys may still accumulate as activity counts per settings).

## Album

Unlocked secret/lore **ids**, display names from content, and discovery timestamps are shown in the album UI. Timestamps come from unlock events, not from reconstructing typed input. The Stats tab shows aggregate click/key/word **counts** only.
