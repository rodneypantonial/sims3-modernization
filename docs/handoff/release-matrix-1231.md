# release-matrix-1231 (branch test/release-matrix-1231, from f79e9cf892). NOT RUN, not pushed, NOT READY

## Done
- 25c9392317: queue release-1-matrix-ea.json and harness taken from bugfix/trip-pagein-1230 (593b3e6c35): save-matrix.ts (hand-merged, 5 conflicts), queue.ts (clean merge), ea-ini.ts, page-files.ts. Self-checks of those four passed, repro-wiring-selftest 34 cases ok.
- Queue: both jobs require SaveLoad=1, the carry line, `cloudedsaveload: hold lots N`, ids-walk and `recloud in ... state=`; forbid SaveLoad=0. Marked DO NOT RUN.

## Ini differences
Pinned `ts3native.ini.release-queues-1230-ea169` against eaRcIni() of this base: only `[Clouded] StaleRestore` and `OlderPage` (pinned none, shipped 1). Dry-run therefore refuses both jobs until the repin to an ini with them (newest seen in game-copy: ts3native.ini.clfinal1231d-ea169, not compared).

## Open (next agent)
1. No case saves while lots are clouded since a save load. Smallest addition: flag (e.g. `--save-held`, in both jobs' `run.matrix`) in save-matrix.ts `if (values['reload-check'])`, side on, right after the load and before the object compare and 60 s play: check log `cloudedsaveload: hold lots [1-9]`; read `deferred N` (N >= 1) from `reflect_call Ts3Fixes.Fixes.CloudedBornCheck` status op (CloudedBorn.cs:3259-3267); `save('held')` (new name); FAIL HOLLOW if deferred 0 before the save, FAIL if result != 0 or deferred stays > 0 after. Defer list is written at every save (CloudedSaveLoad.cs:586-633), so the ON save should hold lots at its load [inferred].
2. Check that job logRequire sees the reload loads' ts3native.log; the `hold lots` line appears only there (not on the baseline load).
3. J1: SaveQueue (`save-barrier: queued behind the running save` is ShortcutLog only, needs the ds trace; `waited for another save ms=`), SavePageInFirst (`cloudedsaveload: save retry tries=\d+ .* pagein-first paged=[1-9]`, only in builds with feature/proof-lines-1231, ds trace), AlarmCarryAll (`clouded-alarmcarry: out .*global=[1-9]`), RetryRefs (page_files op damage exists, part "copy" now in page-files.ts). None added. Check the ds trace does not change timing and add its read-back.
4. identical-case fix: 7208077b61 is not an ancestor of the base; trip-pagein carries port 74b5f55de6, expected inside the merged save-matrix.ts (not checked by reading).
5. Not run: test-audit.ts, repro-order-check, fixes-require --self-check, queue lint, dry-run after the queue edit.

## Second agent (context cap: step 1 only; cases NOT built)
Done: logRequire saw the matrix load (phaseLogs) and the LAST load (final copy) only; the ON reload log was lost at the OFF restart, so `hold lots` could only pass or fail on another load, and logForbid never saw the ON load. queue.ts now keeps it (`-reload-on-ts3native.log` in phaseLogs); `hold lots` moved out of logRequire into save-matrix.ts `heldAtLoad` (ON reload check, HOLLOW). queue.ts has no self-check case for the copy.
Confirmed by reading: movingType/FIXED_FURNITURE compare is there; the identical-case fix (74b5f55de6) was NOT checked. ON-load FAIL lines are not hidden by reloadFinal (it keeps every side's verdict, drops only ON PENDING lines).

## Design for the two cases (next agent)
- Flags: `--save-held` (both jobs, needs --recloud-first), `--double-save` (smoke job). Case `reload` stores `p.lots = lots` (census before reload-on's cloud) and `extra: ['held','held-check','second-check']`, `held: {load: <on save>}`.
- queue.ts loop (~5300): sides `['on','off', ...pend.extra]`, re-read pending each round, name = `pend[side].load ?? pend[side].save`, extras get `--extra <side>`; missing name = FAIL hollow line. reloadFinal already takes N sides (last must print `reload: PASS`).
- `held` (extra load of the ON save, so existing ON checks stay untouched): HOLLOW unless heldAtLoad passes and `CloudedBornCheck status` shows `deferred N>=1` right before the save; `save('held')` (name Matrix-<world>-held-N: assertSafeName requires Matrix-, keep it); FAIL if result != 0 or deferred stays > 0. Report "page-in at save"; held ids = `clouded: born pagein-native lot=0x.. rc=0` lines of that save's log slice; none = HOLLOW.
- `held-check` (load held save): per id `lotRows(loadIo,id,false)` + `lotObjectCheck(id, p.lots[id], rows, false, clearedOn(logFrom(0),id))`; FAIL missing/not comparable, HOLLOW none compared.
- Double save: ts3agent already has `save_game {name, second}`; `save_result.second` = "queued" is read from the `queued behind the running save` line, so NO ds trace is needed. Wait for TWO `save:` lines, not just save_in_progress=false. HOLLOW if not queued; FAIL unless both result 0; `second-check` loads the second save (held-check loads the first). `waited for another save ms=` may not be logged on the queued path (SbQueueLater/SbWork, DisposeSpread.cs ~281-345): the agent's non-yielding call lists the save without SbWait [inferred]; do not require it before checking.
- Cost [estimate]: 3 extra loads in smoke, 2 in trip, about 25 min in total.
- AlarmCarryAll and the damaged page stay open. DO NOT RUN note and ini pins unchanged.
