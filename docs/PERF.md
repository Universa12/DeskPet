# DeskPet — runtime / CPU notes (v1.0)

## Idle CPU

Measured approach (manual, Task Manager):

1. Start DeskPet, leave overlay visible on idle desktop ~2 minutes.
2. Hide pet (tray → Hide) ~1 minute — `_renderTimer` and `_hitPollTimer` stop.
3. Show again; enter Quiet (fullscreen or DND) — animation stride ×3, lower effective work.

Targets:

| Mode | Expectation |
|------|-------------|
| Visible idle | low single-digit % on modern CPU; render ~11 FPS |
| Hidden | near-zero UI timers |
| Quiet/fullscreen | slower animation stride |

## Memory

No automated 8-hour soak in CI. For a smoke soak:

1. Run overnight with overlay visible.
2. Compare Working Set at start vs end (`Task Manager` or `Get-Process DeskPet.App`).
3. Watch `%AppData%/DeskPet/logs` for hook/save exceptions only (no key content).

Save is atomic JSON; secret ring stays RAM-only.
