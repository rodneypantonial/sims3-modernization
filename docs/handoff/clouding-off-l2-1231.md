# Clouding switched-off tests: L2 (2026-12-31), WIP

Branch `test/clouding-off-l2-1231` from 0f5a441107. Worktree has NO `game-copy` junction yet. Not pushed.

## Done
- Test ops in ts3fixes, NOT COMPILED (only the `genericcatchup` selftest ran: PASS):
  - `catchuppick-npc`: picks the lowest-id inhabited NPC home that `RcHomeRefusal` accepts; sets the catch-up pick, so
    `catchuprecloud`, `catchupalarms:`, `catchupend:` work on it. Answers `pick lot=0x.. npc=1 homes=N`.
  - `catchupcontrol:<hh|pick>[:mark]`: read only. `control who=.. lot=0x.. mode=mark|read clouded=.. same=1|0|none
    plants/dishwashers/terrariums=a/b/c running=.. dirty=.. alarms=..`; no object facts while clouded.
  - `catchupplace:<item>` now also accepts the `catchuppick-npc` lot (only that lot; active household, active lot,
    selected Sim and unknown scope still refused). Needed: the NPC arm could place nothing otherwise.
- Pure test `GenericCatchUpCore.NpcHome` with 10 cases.
- No new agent command (ops go through `CloudedBornCheck`), so no gameplay-preconditions row.

## Findings that change the L1 step list [verified in code]
- An inhabited home is never born (`CloudedBorn.cs:874`), so it is not in the born marks: no `catchuppage` for the NPC
  lot. Flow: pick-npc (loaded), place and arm, `catchuprecloud`, advance clock, `recloud-in`.
- Re-clouding an occupied home needs what `RcPickOk` needs (de-sim, D10). If `homes>0` but `lot=none`, set
  `kCloudedUnloadDesim` or whatever `UdOn()` reads in the repro (name not checked).

## Left
1. Compile ts3fixes (find the builder: `tools/build-fixes.ts` does not exist), commit.
2. Repro(s) ON and OFF arm, queue `clouding-off-l2-1231-ea.json`, per the step list in `clouding-off-tests-1231.md` and:
   `run.repro` (not run.profile); `control who=pick .. clouded=True` before `save_game`; lines bound to the lot under test;
   `dialog_expect` 900 s before each load; own save name per job; caps within timeoutMin; refusal retry list from the
   resort repro (`C:\ts3wt\rabbithole-resort-1231`, read only).
   Household proof: `catchupcontrol:hh:mark` after Play, `catchupcontrol:hh` at the end expects `same=1`, and a
   `log_match` `^ts3fixes: clouded-catchup: control who=hh lot=(0x[0-9A-F]{16}) mode=mark(?![\s\S]*clouded-catchup: lot=\1 mechanisms=(?!none))`.
   `sCpMarks` surviving `load_save` is unproven; `same=none` means it did not.
3. Set build (all files from one build, pair number 2), pin, fix-ledger row, then repro-order-check, fixes-require
   --self-check, preflight, queue --dry-run, test-audit --at write and --at start, swap-stack-audit.
