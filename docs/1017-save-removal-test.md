# docs/1017: mod-removal save test (timers), 2026-12-14

Question: does a save made with our mod lose game timers (alarms by callback name) when it is loaded and played without the mod? That decides v0.3.5 (docs/1016, `docs/handoff/save-removal-1214.md`, `docs/handoff/save-alarms-1214.md`). Switch state: no new switch; this is a test, the agent op `save_census` (read only) and harness scripts.

## Design
- Queue 1 (`save-removal-1-1214-ea|steam`): unmodded reference (make, one game day), the released v0.3.4 files (make, day without the mod = loss expected, day with the mod = control). Stops at the first FAIL.
- Queue 2 (`save-removal-2-1214-ea|steam`): the v0.3.4 save loaded and saved once by the fixed build (`ts3fixes.package.save-alarms-1214-ea169|steam167`, released v0.3.4 asi and ini), then without the mod; a save made by the fixed build, without the mod and with it. Saves it needs from queue 1: `SaveRm-v034` (`savesFromEarlierQueue`). The fix changed after that pin, so queue 2 runs from branch `test/save-removal-2-1214`, repinned to the `v035-saves2-1214-*` packages once they are registered; on this branch its files are parked in `tools/harness/queues/archive/`.
- Verdict: `save-removal-verdict.ts` (names with a count before the save and 0 after the load, minus those the unmodded arm also loses; plant growth steps; plants and pregnancy alarms from the repro gates) and `save-names.ts` per save.

## Pre-mortem: what could make the test prove nothing
1. The setup is a shortcut (cheat-built household, garden, platter, forced pregnancy). It shows what the census sees on that save, not that every player save is safe. Labelled so in the repros.
2. Food: it is not known whether `add_platter` food has a spoil alarm. A census of 0 means food is not covered; the verdict says so and does not pass it.
3. The birth alarm exists for one game minute only; its loss is not covered.
4. Sim resets are counted only in jobs with the mod (`agentArm` needs our mod); the unmodded jobs list them as not covered. `reset_other` is reported, not gated.
5. The unmodded arm may lose names too (EA's own); those are subtracted. A save that never reaches the census (load fails, hollow repro) must FAIL or be N/A, not pass: `stopQueueOnFail` and the repro gates guard this.
6. `Baseline-BP` is assumed to hold none of our names (docs/1016); `save-names.ts` is run on `SaveRm-van` and must find 0 `Ts3Agent` names. That was seen on one old harness save only.
7. The fixed build ran offline suites only so far; if its formatter hooks are refused the run is void: any `savenames: formatter hook refused` line FAILs the job. The "0 lost" check line of `SwapDelegatesCheck` is not part of these queues.
8. Load order: queue 2 needs the saves of queue 1; the end sweep of queue 1 would delete them unless `player-record-saves.json` is refreshed after the start.
9. Machine noise or another process on the game: the game is free at start; no timing is judged, only counts.

## Static review: what was checked
- Queue files: `queue.ts --dry-run` for all four (queue 2 needs the chain for `SaveRm-v034`; the audit rule `input-exists` counts a save an earlier queue of the chain writes); registered builds in `docs/data/builds.json`; version line and refusal rule with `regexCases`.
- `save_census` handler read only; field list in the handoff; gameplay-precondition row added; self-checks for `queue.ts`, `preflight.ts`, `save-names.ts`, `save-removal-verdict.ts` exist and are classified in `tools/selftest-pure.txt`.
- `fix-repro-check.ts` ok; one full `selftest-all` before the last edits was green except `realism.ts` (fixed by its csv row); a full run on the final head is part of the gate.
- Mutants for the changed tools: see the `// mutant:` lines in each file and the records in `probe-out/mutation`.
