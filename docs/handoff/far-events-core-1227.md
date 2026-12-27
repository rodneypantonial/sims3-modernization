# Far events F0a handoff (2026-12-27)

Branch `feature/far-events-core-1227` (dev remote), stacked on `feature/far-events-design-1227` 56bcd0979a. Design: docs/1064 §5.1,
docs/1067 (branch far-events-rest) §3-§5.

## Done
- Interface for F1-F13 (below). All switches default off. `node tools/selftest/farevents/run.ts` passes (run once).
- Reserved: `doc-1064` (row in the main checkout's live reservation file).

## Open
1. Slots NOT reserved. `tools/registry.ts reserve fixes ... --at` refused both blocks because other worktrees' ts3fixes source mentions
   them: 100 at 9711 (stub copies in other worktrees), 65 at 9389 (also registry.md row 9400-9419, so pick another block for F10-F13:
   F10-F12, F13b-d ten each, F13e five). No free block was chosen. The stub comments and docs/1064 still name 9389-9453: fix after reserving.
2. Package NOT compiled or built (a selftest-all or gate-check was running): `tools/setup/build-fixes.ts` (needs EA assemblies,
   `TS3_REF_DIR` or `game-copy/assemblies`), `builds.json` row, check-docs-code, lane gate. `CheckLiveMap.cs` may need regenerating.
3. F0b: stub bodies in `FarEvent.cs` (`FevClear`, `FevAdd` sets Seed/Key, `FevClaim`/`FevRelease`/`FevHoldLot` into the far ownership
   table, call `PagedIn` and keep Ended records until then; `FevHh` must also ask `HhInvolved`; drop by `Alive`).

## Interface (`FarEvent.cs`)
`FevAdapter`: `Kind`, `Sub`, `Hooks`, `Scan`, `EaObject`, `Alive`, `HhInvolved`, `Reset`, `Rebind`, `PagedIn`, `Table`, `Hold`, `Resume`,
`Pose`, `End`. Calls: `FevOn`, `FevAdd`, `FevDrop`, `FevHolds`, `FevOnView`, `FevHh`, `FevTaking`, `FevMoodlet`, `FevMoodletClear`,
`FevClaim`, `FevRelease`, `FevHoldLot`, `FevCore.Roll/Seed/StateAt/MayHold`.

## Lane files (each lane edits only its own, plus `repros.json`)
| Lane | File (`mods/ts3fixes/src/`) | Switch |
|---|---|---|
| F1-F8 | `FarEventWedding/Festival/NpcParty/PlayerParty/Show/CrowdJobs/School/Misc.cs` | docs/1064 §5.2 |
| F9 | `FarEventRecloud.cs` (also adds the `FevRebind` caller, docs/1064 §1.5) | `farevrecloud` |
| F10, F11, F12 | `FarEventTrouble/Gather/Guests.cs` | `farevtrouble`, `farevgather`, `farevguests` |
| F13b | `FarEventNight.cs` (alien `Sub` 0, unicorn `Sub` 1; moon and werewolf hooks in `Hooks()`) | `farevnight` |
| F13c | `FarEventFuture.cs` | `farevfuture` |
| F13d, F13e | `FarEventHolds.cs`, `FarEventResort.cs` | `farevhold` |

Shared entries named in docs/1064 §5.2 (F2, F3, F9) still apply. F13b moon/werewolf need a call on the far wake path: name it in the lane.
