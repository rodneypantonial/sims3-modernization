# Handoff: RC lane C, rc1219-travel-saves (2026-12-17)

Branch `bugfix/rc1219-travel-saves`, worktree `.claude/worktrees/rc1219-travel-saves`, base `dev/integration/clouding-1216-main` a13e7c886f (ts3native 0.36.368-cm1216).
State: investigation only. No code changed, no counters reserved, no build, no queues yet. The first agent stopped at the context cap.

## Where the evidence is
- Chain `clouding-1215-steam` (build ef198c8075): jsonl and job logs under `.claude/worktrees/clouding-1215-steam/probe-out/queue/`.
- Read them with `node tools/harness/log-lines.ts --dir .claude/worktrees/clouding-1215-steam/probe-out/queue --job <job> --match '<js regex, no (?i)>'` (capped at 30 calls an hour) or `node tools/harness/triage-diff.ts clouding-1215-steam --job <job>`.
- `node tools/harness/verdict.ts clouding-1215-steam`: 8 FAIL, 1 MISMATCH, 2 PASS, 1 VOID.

## Task 1, vacation travel never arrives (open, root cause not found yet)
[verified, job logs]
- `china-clouded-sweep-1215`: the first trip of a fresh load fails. The trip is queued at 03:21:05 (lead Nick Alto). ts3native.log shows `ThHooks.FinalBoardingCall` > `ThWait` > the hold task, then `travel-hold: hold travel left=1`, `desimsave ... kind=travel hold`, `save-barrier ... paged=1 kind=travel hold r=4294967294` (= kThDry, the expected dry-run result), `travel-hold: travel try=1 ok=1 left=0`, and `go travel tries=1 ms=1969`. After that nothing: the world never switches, and at 900 s the state is `away=false in_travel=false world=SunsetValley`.
- `travelhome-sv-1215`: trip 1 to Egypt arrives in 59 s. After `main_menu` and the reload, trip 2 (01:55:45) never leaves, with the same symptom.
- `travel-during-pageout-sv-1215`: the trip queued at 02:18:02 right after a recloud `quitstate`, same symptom.
- So the hold says "go" and `BoardOrig` (EA's `TravelUtil.FinalBoardingCall`) runs, but the trip does not start.

Next checks:
1. Grep these logs after `go travel` for `SaveFreeze`/`freeze`, `save-guard`, `refused`, `TravelToVacationWorld`, `SaveTravel`, and any `kind=travel` line without `hold`. Hypothesis [inferred]: `SaveFreeze("travel")` or the save gate refuses EA's real travel save, or `BoardOrig` returns false so `SaveThaw` runs and EA cancels quietly.
2. In `CloudedTravelHold.cs` `BoardHook`, check whether the hold, which runs `SbRunOnce` with `sCarryRedo`, leaves state behind (`sSgSave++`, `SaveGate`, the desimsave placeholders `held 4 made 4`) that makes EA's travel save refuse or no-op.
3. Compare with the trip that worked (travelhome trip 1, 01:50). Does it also have `hold travel`? If it has no hold (ThWork false: nothing out), the bug is in the hold path.

PR #1155 (public, alexvixell35-stack / Dalexlol): it clears a stale `OptionsModel.mSaveInProgress` at world load after an NRaas Traveler async save; the symptom it fixes is `main_menu` refusing in the vacation world. Our failures differ: `save_in_progress` is false, and the harness travels through `SitInCarToTriggerTravel` directly, not Traveler. So it does not explain our 900 s timeout [inferred from the logs above]. It still looks like a valid separate fix: import it with credit as a second commit, after reviewing that `CbWorldLoaded` runs on every world load.

## Tasks 2 to 5 (not started)
- 2 `sv-mbx-guid`: the Steam run (sv-mbx-guid-1215) passed its steps and failed only on 2 never-allowed `lot-limit: queued-take-out lot=0x0 ... ms=~193000 limit-ms=60000 end=refused` lines, the same as in sv-mbx-npchome (AW33). The Lenovo EA rc=-24 "saved scripts are missing" run (12-14) is not read yet: get its log via dev PR #3.
- 3 `sv-workday-resave-on` rc=-21, objects=3 vanilla=2: not read. travelhome also has a `cloudedborn: differs ... rc=-21 objects=18/26` row, so check the two together.
- 4 `bp-vacation-saves-1215`: one ScriptError `ScriptError_LAPTOP-M15__12-15-2026__09-11-52__9D24D586.xml`, not read. `bp-savematrix-1215-steam`: one lot-limit line, likely the same queued-take-out on lot 0.
- 5 Duet item 2 (`OwnWait.Sleep` returns without yielding while a save is pending): check `SleepQueue597b.cs` lines 253-263 (`while (!SyncOrig(...))`) and the OwnWait pending path statically. Fix: yield `Sleep(0)` on the pending path, or one early return per task per save.
- npchome regex: the check wants `npc-digest marked homes [1-9]`, the log prints `npc-digest homes N equal N differs 0`. Fix the queue check and its regexCases. Find the queue file with `grep -rl "npc-digest marked homes" tools/harness/queues`.

## Deliverables still to do
Reserve counters through `tools/registry.ts` before building. Fixes go behind their existing switches (default ON). Then selftests and mutants, a builds.json entry `<kind>.rc1219-travel-saves-1217`, docs and the PLAN line in the same commit, and the queues `rc1219-C-{china,france,su,egypt}-travel`, `rc1219-C-mbx-guid` (EA), `rc1219-C-workday-resave` and `rc1219-C-bp-vacation-saves`, each with a version read-back regex, regexCases and an est. minutes line. Push to dev, no merge, no game runs.
