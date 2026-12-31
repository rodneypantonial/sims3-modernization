# release-tests-fix-1231 (test files only)

Branch `bugfix/release-tests-fix-1231` from merge/clouding-final-1231 @ 69f7842983. Nothing run in game, not pushed. Features stay ON.

## Done
- J4 queue: timeoutMin sv-gates 150, ip-water 260, tombs 160, timestatue 245, horsejump-ap 115. ip-water step 19 now needs a born lot out (HOLLOW otherwise). Tombs: save with lots out is not tested (said in notes). DestroyGate/SpawnGate noted as forced probe only.
- J5 queue: dialog re-arm before each menu reload (guards after step 6, masterpush and recskip after step 11), masterpush dialog 900 s, timeoutMin 115/100/80, recskip "mechanism only", hollow step numbers corrected.
- save-queue timeoutMin 125. J3 timeoutMin 245, RtCrossOn read back, proof lines for RouteCross, FarRoute, NpcCancel, TakeoutEndDefer (HOLLOW when absent).
- cloudedrecloudauto off confirmed for J4, J5, save-queue (queue.ts recloudAutoFor) and noted.

Timeouts: single waits were not cut. They are the values used across the repo and no run of these jobs gives measured durations; a failed hard wait ends the job, so the full sum is only reached when every wait is slow but passes.

## Risks
- J3 will likely read HOLLOW: the TakeoutEndDefer line needs a time-limit or frozen-timeout cancel, rare in play (last step).
- RecloudKeep is not proven by J3: no log line of its own.
- RtCrossOn read and the new log_match steps are not run.

## Done, second batch (not run in game)
- A shopstock waits for `recloud out lot=`, iniBase, 45 min. B J6 dialog re-arm x2, split-line continuation for season-skip and dt. D meteor 90 min. E errortrap re-arm. F firedamp wait 5 s.
- C cloud-j6b-ce-ol job cut; its switch read, arrival and ce-catchup checks (HOLLOW) moved into clouded-spawner-ol. The cloud-j6b-ce-ol repro stays, unqueued.
- G grave-save requires the keepkind urnstone line.
- H J3: logReport per switch; TakeoutEndDefer is report only. RouteCross, FarRoute, NpcCancel steps are `soft` HOLLOW steps: each runs even when an earlier one missed; any miss ends the job HOLLOW (FAIL beside a real failure), never PASS. The verdict reason names the first miss; logReport and the SOFT FAIL log lines show the rest. Earlier precondition steps (19-51) stay hard.

## Open
- proof-shopstock dry-run refuses (exit 2): game-copy/ts3fixes.package.proof-shopstock-1231-ea169 is not built or registered. test-audit: grave-save and J3 pending-ledger rows (not from this work).
- repro-order-check: 2 hits in directsim-items-*-bp, reported as known.

## Third pass (no game run)
- J6 count-zero: the cause was the pattern ending at `cache=`, not `parked=`; now ends `cache=hit:`, waiver removed. J2 (`for=[a-z]`, `n=[1-2]$`) fixed the same way. Bad cases added.
- C checked: every checked step of `cloud-j6b-ce-ol` is in `clouded-spawner-ol`; job `cloud-fp-meteor-ol` runs it (fixes package fireparty1231-ea169). `ce-catchup` went from queue FAIL to HOLLOW.
- test-audit --at write, all 1231 proof queues, grave-save, clouding-on-proof: only pending-ledger, repro-sim-wait notes (J3, npccancel) and the shop stock `unregistered-pin`. J2 and J6 rerun after their fix.
- errortrap and firedamp dry runs exit 0. `game-copy` junction and `build/` in the worktree (dated before these dry runs): remove only with cleanup.ts.

## Shop stock package (build with the final release set, not before)
From a checkout at the final release sha, Git Bash, with the EA 1.69 assemblies:

    TS3_REF_DIR=C:/Users/RPantonial/IdeaProjects/sims-3-modernization/game-copy/assemblies-ea169 node tools/setup/build-fixes.ts
    cp build/ts3fixes.package <main>/game-copy/ts3fixes.package.proof-shopstock-1231-ea169
    node tools/builds.ts add <main>/game-copy/ts3fixes.package.proof-shopstock-1231-ea169 --name ts3fixes.package.proof-shopstock-1231-ea169 --commit <final sha>

No `--on` and no `--tag`: the job uses releaseDefaults, so the package is the shipped tuning. `<main>` is the main checkout; replace it literally. Repoint the queue's asi, ini and agent pins (now clfinal1231d-ea169) to the final set, then rerun test-audit. Command form taken from other handoffs and the script header; not executed.
