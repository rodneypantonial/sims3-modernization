# Night 12-03: Atlas rings lane findings (parked)

The rings lane (`atlas-rings-fog-sv`, docs/029 rings build) failed three times on the night of 12-03 (chains night1203-rings, -ringsb, -ringsc). It is parked: no rerun tonight. The two open items below need an Atlas rebuild, which is a morning Opus RE task.

Run: chain night1203-ringsc, queue `tools/harness/queues/atlas-rings-fog-rerun2-1203.json`, job log `probe-out/queue/atlas-rings-fog-rerun2-1203-2026-12-03-atlas-rings-fog-sv.log` and `...-1652-atlas.log` in worktree `.claude/worktrees/night1203-atlas-smoke`. asi `game-copy/atlas-savebool-1203/atlas.asi` (boundless-atlas 66ad76e on cd510c7, sha256 077864364c85), script half pkg 25048ef3. Machine load was fine (other CPU mean 2.1%, clock 179% throughout).

## Misses in rerun2 and what caused each one

| Rule | Result | Class | Evidence |
|---|---|---|---|
| step failed | step 29 `save_game Repro-atlas-rings-refused-1126` | hollow repro (fixed) | `ERROR close the open dialog before saving: The Complete Circuit \| for Marty Keaton \| ... Would you like to accept this opportunity?`. An EA opportunity offer popped up during the first save. Fix: an optional `auto_dialog` step before the refused save (tools/harness/repros.json). |
| `script ready (rings-7) live=15` x2 | 1 line | not reached | The second line comes after the reload (step 39); the run stopped at step 29. |
| `saveguard paged lot=... off` | 0 | not reached | Comes from P1 page-in (step 34). |
| `imp drop` / `imp shown` | 0 / 0 | hollow repro, third time | See "Imposter pager" below. |
| `saveguard allow travel=0 paged=1` | `travel=1` | **Atlas bug, the byte fix did not work** | See "Save guard travel flag" below. |
| summary `refused=1`, block set/cleared, switch-off lines | 0 | not reached | Steps after 29. |

## 1. Save guard travel flag (Atlas bug, needs a rebuild)

A plain agent save (`save_game`, no travel) still logs travel=1 with the asi that contains the 66ad76e byte-read fix (the pinned sha256 077864364c85 was the one installed, see the queue log `extraAsi Bin/atlas.asi (sha256 0778643...)`):

```
atlas:saveguard allow travel=1 paged=1 dirty-held=0 result=0
```

So the 0x742A50 backstop reading the bool flags as DWORDs was not the whole cause, or the travel value comes from somewhere else. Morning RE task: find where `travel` is set for the saveguard allow line in boundless-atlas (rings save bracket: `SaveGame ok, SaveTravel ok, travel start ok` hooks) and check, in the disassembly, which byte EA's normal save path and its travel save path set at that site. Check also that the SaveTravel bracket hook does not fire on a plain save. A wrong travel=1 matters because the guard handles travel saves differently (travel-unrefusable).

## 2. Imposter pager: the D0 lots were never on screen (hollow, third time)

The pager plans work: 15 `atlas:imp veto lot=... why=D0 ring>1` lines at load, `imp set why=ok d0=15 viewers=4`, then d0 7, 0 (map view), 7, 12 with `imp reshow ... why=left-D0` lines. But every summary keeps the counters of the EA-side hook at zero:

```
atlas:rings summary tag=status ... imp d0=12 vetoes=0 drops=0 shown=0 skip-build=0 skip-active=0 set-changes=7
```

Were the out-of-range lots on screen? **No.** The screenshots show steep top-down views of the area right under the camera: `atlas-rings-fog-mid` is a school at about 140 m with no horizon, `atlas-rings-corner-a` is snow and trees seen from above. The vetoed lots are 1000-1250 m from the household (P1 inspect: Sunnyside Strand 1213 m, Recurve Strand 1234 m, Lone Wolff Manor 1244 m). The camera step does not give a far view:

- asked pos (0,600,0) target (1000,0,1000), got pos (511.8,292.9,511.8) target (816,-321.4,816)
- asked pos (200,300,200) target (300,0,300), got target (1551.8,139.7,1551.8): the target read back is stale or clamped

EA's camera clamps height and pitch, and the camera target is itself a viewer point, so a lot more than one 256 m square from the target is behind the clamp's view edge. So this run cannot say whether the draw-call hook fires. It does not prove that it does not fire either.

Morning RE task (Opus):
1. Read in boundless-atlas where vetoes / drops / shown are counted (the per-frame imposter show / build call hook) and check in TS3W.exe that EA calls that site for lots outside the camera frustum or only for visible ones. If EA only calls it for drawn lots, the D0 set (beyond the fog end of 256 m) is never drawn and the pager has nothing to free: then the feature needs a different hook (imposter build / resource keep-alive), not a camera fix.
2. If the hook should fire for D0 lots on screen: make a repro view that really shows them. Options: a test-only `[Rings]` switch that leaves the camera target out of the viewer points (household Sims stay viewer points), or a low-pitch camera at a world edge looking inwards with a ring size that puts the lots on screen inside D0. Prove it with one screenshot that shows far lots before trusting the counters.
3. Only then rerun `atlas-rings-fog-sv` (with the `auto_dialog` step already in repros.json).

## 3. P1 page-in follow-up (from rerun1)

Rerun1's page-in passed, but through the stopgap:

```
p1 in: native 0, tokens read 25550, unresolved 0, by page-out reference 96 (destroyed 96)
p1: RESULT PASS in
p1: RESULT PASS verify objects 2
```

All 96 objects that the page stream handed back by page-out reference were destroyed objects. So paging itself most likely destroys objects that live outside the lot but are referenced from it (a Sim and their inventory, a car, stage kits and similar). The page-out-reference fallback only papers over that. The real fix is to stop the page-out / drop from destroying outside objects: find which of them `p1 drop` (or EA's lot save/unload path it calls) destroys, and keep them alive, or move them off the lot before the drop. Check with a lot that holds a visiting Sim's car or a stage kit, and count destroyed outside objects at drop time. Treat as a P1 correctness task; household Sims and their objects must never be destroyed (P1 already refuses household lots, but a visiting Sim of unknown scope counts as household).

## 4. Pond lane: window restore refused on reload (parked after its 3rd fail)

Chain `night1203-pondc`, queue `atlas-pond-world-rerun2-1203.json` (s3 b4e349cba), job `atlas-pond-window-reentry` FAILED at 01:07 PHT 12-04 in 4.9 min. Atlas asi 8f2246c (branch `bugfix/r9-resman-wr-guid-1203`). Every window-restore rule found 0 lines. Log: `probe-out/queue/atlas-pond-world-rerun2-1203-2026-12-03-atlas-pond-window-reentry-1702-atlas.log` in the worktree `bugfix-atlas-pond-reload-dialog-1203`.

- **Fix 1 (R9ResMan accepts vtable 0xFFE250): works.** The strip pack now registers on both loads: `R-9 strip pack: ...AtlasPondSet.strip.package registered, priority -2000 (adds 1, drops 0, failures 0)` and `(adds 2, drops 1, failures 0)`. R-9 itself never ran (`R-9 counters at world quit: gates 0, ready 0, refused 0, built 0, undone 0`), because no slide happened in this job.
- **Fix 2 (aWrGuid from GetCurrentGameGuid_Impl 0x742B10): works.** Before it, H1 logged `key ... has no window map: plain load` on the reload. Now the plant writes `map saved key f87501f5f5c2ef50 place f87501f5f5c2ef50-9201051c shift (0, -256)` and the reload's load check reads the same place key: `load check key f87501f5f5c2ef50-9201051c: sidecar shift (0, -256)`. The guid was not set at the first world load: that load check used `f87501f5f5c2ef50-811c9dc5`, and 0x811c9dc5 is the FNV-1a offset basis, so the hash of an empty guid (inferred). The guid is there by the first save. This does not matter here, because H1 looks the map up by the world key.
- **What fails instead:** `window restore: RESULT REFUSED wr-old-save-routing; nothing written, plain load`. Then WindowCheck: `DAMAGED window-restore-unbuilt: the save holds window coordinates of a slid window; this build loads base slots` and `hub: RESULT REFUSED damaged`. Counters: `loads 2, restored 0, plain 1, refused 1`.
- **Cause (from the code, the live meaning is not proven):** `rebase-wr.inl:353` refuses when routing world +0x981 is set at H1. Per docs/022 §8.8.18, +0x981 means "R came from the world file, so the save was never slid". The TEST PLANT save (`rebase restoreplant`) is never really slid, so the game may take its routing from the world file, and the refusal fires as designed. The other reading is that +0x981 gets set for every reload of a save made on a generated test world (no saved routing in the .sims3), slid or not. Either way, no planted save can reach RESULT PASS while this check stands. It is unknown whether a really slid save clears +0x981.

Morning RE tasks:
1. In TS3W.exe, find what writes routing world +0x981 (the world-init read at 0xC622D0, pushed at 0xC6D16E) and when. Answer: for a .sims3 whose save holds routing, is it 0 at H1? Is it 1 for AtlasPondRestore.sims3 because its save has no routing data, or because of the plant?
2. Depending on that, either make the plant really slid (save after one real one-way slide instead of `restoreplant`) or narrow the check (refuse only when the save truly has no routing). Keep the refusal for real old saves. Add a check case to `rebase-wr-check.inl` for the new rule.
3. Then rebuild the asi, repin `atlas-pond-world-rerun2-1203.json` and `atlas-rebase-morning-1204.json`, and rerun `atlas-pond-window-reentry` first, then the window-restore pair.

Rebase chain: `atlas-window-restore-load` and `atlas-window-restore-ref` moved out of `atlas-rebase-chain-1203.json` into `atlas-rebase-morning-1204.json` (s3 branch `feature/atlas-rebase-chain-1203`, 8585b82fe). The R-9 jobs stay, because the strip pack registers and they do not reload a save.
