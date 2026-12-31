# Game test queues for untested clouding features (2026-12-31)

Branch `test/release-tests-new-1231` from `merge/clouding-final-1231` @ 69f7842983. Nothing run. Plan source: clouding-off-testplan-1230 (local log folder). Stopped early at the agent context cap.

## Done
- L3: `tools/harness/queues/homewake-matrix-1231-ea.json`, jobs `homewake-matrix-smoke-ea` (est 16 min) and `homewake-matrix-trip-ea` (est 40 min). Save matrix with kUnloadDesimHomeWake on; hollow without a `far-wake-home` line. Run after `homewake-force-1231-ea169`. test-audit: only `unregistered-pin` for the OPEN pins; the other checks exit 0.

## Left to do
### L2 homes at load: written
- `tools/harness/queues/homes-at-load-1231-ea.json` (sv+move-in 14, china 20, france 20, su 22 min est). Repros fixed: switch set + read back, France world, dialogs re-armed (900 s), game 2 born checks, HOLLOW when npcpick forces 0.
- Travel homes are never born (d1adeb1dee), so China, France and SU expect candidates=0 born=0 left=0.
- Limit: §187 second mark (default on) also marks empty homes once the household is known; born homes in game 2 do not by themselves prove the first-mark path. No log line separates it.
- reflect_set before the first load is read by the mark (static, read at run time) [inferred from code]; game 2 read-back proves it survived.
- Merger: pins and build set OPEN; add the native version read-back.

### L6
- Far wake written: `tools/harness/queues/farwake-1231-ea.json` (14 min est). Dropped old RecordSkip-off forbid (ships on now).
- S4 comparison: left out, waits for a PASS of world-liveness-abba-1211.
- Token prune: left out, waits for counter slots.

### L3 note: holding an NPC on purpose
- Existing steps can: `CloudedBornCheck farnpc` / `farnpc-visit` then `recloud-npc` (normal far take, NPC only; farnpc-visit moves a visitor there first). save-matrix.ts does not run them, so the L3 queue would need a matrix hook. Not changed.

### L5 carry save (plan only, no queue until A5 on the Alienware and a full backup)
- Jobs: `clouded-carrysave-a` to `-e-1211` (9 jobs, never run). Run e first (live proof of the post-pick abort), then a (writes the save), then b2, b3, c, d; b1 dropped. Then one save matrix with CarrySaveArmed=1.
- Checks: ini `[Clouded] CarrySaveArmed=1` with its own ini, read back (`SKIP clouded: carry-save ... CarrySaveArmed=0` must be absent); a deferred lot really out at the save (carried>0, else HOLLOW); lot census equal after reload; household untouched (`CarryExempt`); `scriptErrorsMax` 0.
- Conditions: A5 PASS, `node tools/harness/backup-docs.ts --full` first, own queue behind a smoke job that stops the queue, EA L5 about 55 min.

## Audit pass (2026-12-31, nothing run)
Done: homes-at-load npcpick soft, play-flow page-in required; China/France/SU require the travel world's `npc-homes world <W> marked` line, born-deferred count 3 (SV twice + at least one travel mark), and a new `travel-home kept lot=.. why=base-camp|travel-home` line (CbHomeGate); France markworld typo; limits 145/145/195 (naive sum of every until/timeout is about 158 and 192, only reached by a failing run); farwake regex takes `wake-home` (also applied to the 27 copies of the old pattern in repros.json), job labelled forced setup, real wake.

Homewake-matrix setup repro (audit item 7): written, `homewake-held-setup-1231` in repros.json, `--setup-repro` in both jobs; a failed setup ends HOLLOW; timeouts 90/210. farnpc `moved` visitors are refused. Nothing patched: far driver as the package ships it (inferred that the far-on set is in the OPEN package). NPC survival: matrix household compare covers membership; the Sim instance after load is info only. Not run.

Still open (agent stopped at the context cap, not looked at beyond these lines): (a) homes-at-load-1231-ea.json timeoutMin 145/145/195 (lines 557, 636, 715) against summed waits of about 158 and 192; verify China, France, SU sums, set sum plus about 5. (b) `status left` checks: the line is printed by mods/ts3fixes/src/CloudedBorn.cs:3351 (`status left <n> marks ...`); confirm what n must be at each check.

Not verified (code reading only): that the base camp reaches CbHomeGate as cloudable on China and France (inferred from d1adeb1dee, which says China's was born); homes-at-load `status left [1-9]` in game 2 needs born lots left after Play Flow (venues); China `status left 0` after the mark assumes no venue is born there.

L2 older queue: `tools/harness/queues/ea-homes-at-load-1211.json` on origin/preview/far-sim-fs16 (NOT ARMED, 12-11 build); not used. Its forbids are already in ours.
L5 starting point: `clouded-carrysave-a` to `-e-1211.json` (a says NOT RUN; b to e not opened by the auditor).
