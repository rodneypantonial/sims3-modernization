# Handoff: far-rh L1 completion (feature/far-rh-l1-1210, 2026-12-10)

Branched from dev/feature/far-career-step-1210 (eade06bae) + docs/far-rh-census-1210 merged (24ba28b88; 406 / ledger / index conflicts resolved: §8.8 and §9 both kept, ledger §783-§785 added). Stopped at the context cap; WIP commit.

## Done (built, NOT RUN)
- `mods/ts3fixes/src/FarCareerL1Core.cs` (rules) + `FarCareerL1.cs` (game side), switch `farrhl1` (`kFarRhL1`, default OFF). Reuses the far career step: `FcL1Strip` after its work-day strip in `FcTryDetach`, `FcL1Rearm` after its `OnSetupWorkDayAlarms` in `FcReattach` (and `(…, false)` on the job-gone path), `FcL1Reset` in `FcReset`. Four lines in FarCareer.cs.
- Strip (switch on, same gates + must-be-0 belt via `FcPlayer` / active household): ProSports five game-day alarms, demotion alarm (imminent flag kept), carpools via EA `RemoveCarpool`.
- Re-arm (not switch-gated, restores what was stripped): game days as ProSports.SetLevel (only none armed + Sim), demotion via EA `AddDemotionAlarm` while still imminent, carpool via `ScheduleCarpool(false)` under Career.OnStartup condition, go-to-work one-shot via EA's two-hours-before handler when 0 < h < 2 before a work-day start (switch-gated). Each removes a live handle of its kind first.
- Harness op `Ts3Fixes.Fixes.FarRhL1Check` `state|pick|strip|rearm` (pick prefers a ProSports far worker and sets the step's `sFcPick`, so its `golive` / `back` / `household` ops work).
- Counters 6224-6231 reserved (`fixes-6224`), registry row added. Ledger §789 reserved (`ledger-789`), NOT written.
- Selftest `tools/selftest/farrhl1` (47 rules, shape 14/14, mutants 27/27 killed), added to selftest-all. Package built (`build/ts3fixes.package`, refs-resolve-check 0 unresolved) but NOT registered.

## Left
1. Merge the latest dev/feature/far-career-step-1210 tip again (its worktree had uncommitted FarCareer.cs edits).
2. Rebuild, register: `node tools/builds.ts add build/ts3fixes.package --name ts3fixes.far-rh-l1-1210 --commit <c>`.
3. Repro `farrhl1-sv` in repros.json: copy `farcareer-bp` with SunsetValley world, `patches` + `"farrhl1": true`, step 18 -> `FarRhL1Check pick`, add `strip` after it, skip `age`, `rearm` after `back`, `state` at end; regexCases for every regex. Queue file + dry-run (don't start).
4. docs/406 §9.6 (as built, pre-mortem, static review note), ledger §789 ([inferred]: go-to-work window rule; boo broadcaster not restored = vanilla load state; ProSports game-day reattach between 12:00 and 17:00 misses the early warning that day), PLAN line, index line.
5. `selftest-all --changed`, one full locked run, native selftest; commit, push dev with the personal-token helper.

Risks: ProSports game-day push missed if reattach falls after the hour-before alarm on a game day; demotion re-armed with a full 48 h window (plausible).

## Status 12-10 (final, commit after 8c3d99d92)
Done: farrhl1 ON, demotion time left, ProSports push, repro farrhl1-sv, queue far-rh-l1-1210 (dry-run clean), docs 406 §9.6, ledger §789, PLAN, build ts3fixes.far-rh-l1-1210 registered. Career-step dev tip still eade06bae (nothing to merge). `selftest-all --changed` does not exist on this branch (not merged yet): full run only.
Full selftest-all (923 s): 508 PASS, 3 FAIL, 0 TIMEOUT. Native compile gate ok (578 ok); separate native selftest NOT run.
FAIL lines:
- tools/harness/fix-repro-check.ts: `farcareer` and `farrhl1`: ts3fixes switch missing from the agent's names list (PatchHandlers.cs). MINE TO FIX NEXT: add both names to the agent's PatchHandlers.cs, rebuild the agent package, else the `patches` step with farcareer/farrhl1 cannot set them.
- tools/harness/interaction-sweep-report.ts --self-check, tools/swap-stack-audit.ts --self-check: not touched by this lane (likely pre-existing; check on master).
