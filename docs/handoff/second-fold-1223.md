# Handoff: second fold (merge/second-fold-1223, 2026-12-23)

Base: master c137df00a5. Not landed, no gate, no TIMING run, nothing run in game.

## In
| Branch | Head |
|---|---|
| bugfix/lostsim-repair-1222 | 340319293a |
| bugfix/save-audit-small-1222 | cad0709975 |
| bugfix/save-audit-fixes-1222 | dad363edfb |
| bugfix/contributor-review-rule-1222 | f98c46c70d |
| bugfix/git-env-guard-1222 | dae6c023fd |

Review record used: the STATUS.md "MERGE LIST after F" line (no separate per-head verdict file found for the first four).

## Resolutions
- CloudedSaveBarrier.cs: both sides (linked direct save plus BuSaveRefuse).
- savewrite.cpp: travel-save source (SwTripSource) plus .part copy and SwRename; "a half copy stays" mutant keeps the .part form.
- ts3native.cpp: version 0.36.373-secfold1223.
- preflight.ts, waitfor.ts, pr-preflight.ts, docs/index.md, PLAN.md: both sides.
- Source pins updated after the merge: cloudedalarmcarry, cloudedsliced, pageincollections (save flush now walks a copy), savecomplete; repros.json sweep block moved back to the end.

## Build
Set secfold1223-steam167 (lineage integration): asi, ini, ts3fixes built; agent = cfold1222f bytes. Only the save-audit-1222, save-small-g25-1222 and save-small-j31-1222 queues are repinned (old-build control arm keeps its pin). No auto repin of other queues. EA 1.69 build not made.

Repro notes for those queues: they skip Edit Town; gen-moved=1 means rerun; read the j31-old reason.

## Selftest
`--base c137df00a5 --defer-timing`: 171 PASS, 5 FAIL; after the pin fixes `--failed`: 176 PASS, 0 FAIL. 72 TIMING checks deferred. Native selftest ok in build.cmd.

## Next leg
1. Merge the Duet branches (heads in STATUS.md; restore 10 CRLF lines in fix-ledger.jsonl for save-merge-tokens; each needs a builds.json row).
2. Rebuild the set, register with auto repin (`builds.ts register <set> --lineage integration`).
3. Triage catalog entries (docs/378 section 6) for every folded branch; not done here.
4. `selftest-trace.ts --stale`, full TIMING selftest, mutants, gate, rule review, land.
5. `agent-merge.cjs finish <branch>` for each folded branch after landing; not run here.
6. Then lostsim-recreate, trip-hold.

## Leg 2 (2026-12-23)

Merged, one merge commit each: cost-lines 7cb6fa551, carry-redo 4e8e4784a, save-merge-tokens 4c1c64f65 (10 CRLF lines restored), token-prune b714d87f6, hh-lint-noise d3651a943, crowdport-elevator-hh 6b35011de. No head had moved. elevskiphh left off; no switch changed. Duet `probe-out/mutation` records were left out of git (pre-commit refuses them).

Resolutions to review:
- CloudedSaveBarrier.SbRunTwice: a redo now needs BOTH guards: native says our carry write broke (carry-redo) and neither backup nor copy step was entered (save-audit fixes). Core tests and source pins follow.
- CloudedBorn.CbWorldQuit: lot-type pending log moved above TkpWorldQuit (token-prune pin needs TkpWorldQuit right before RcWorldQuit).
- tokenprune/run.ts reads sources with LF. PLAN.md, docs/370, docs/1024, docs/index.md: both sides.

Build: secfold1223b-steam167 (0.36.374), asi, ini, ts3fixes, ts3agent rebuilt, refs-resolve-check 0 unresolved, native build ok. EA 1.69 not built: no `game-copy/assemblies-ea169`. Register log: build/secfold1223b/register.log (check its refusals before arming any queue).

Open: ts3fixes row added by hand if missing below; triage catalog: no entries (no folded branch fixes an observed game-check failure); selftest-trace --stale, changed-scope selftest, source-pin review of leg 1's 5 updates, mutant count: see the next section or not done.

### Leg 2 stopped here (context cap)

- ts3fixes row added; all four secfold1223b files pass `builds.ts check`.
- Auto repin REFUSED, no queue written: `atlas-lazyslide-pond-1204.json` and `-rerun1-1204.json` fail dry-run (preflight: the atlas.log require for "Rd registry census" matches no format in the pinned build). No queue pins secfold1223b, the save-audit queues included (still on secfold1223). Fix or archive those two, then `node tools/harness/repin.ts --auto secfold1223b-steam167`.
- NOT done: selftest-trace --stale, changed-scope selftest (`node tools/selftest-all.ts --base c137df00a5 --defer-timing`; only the cloudedcarry, crowdport, tokenprune and costlines selftests ran, all pass after the fixes), triage-diff / triage-pack --self-check, review of leg 1's 5 pin updates (commit be3866a0e8), mutant count and estimate, ts3agent compile is OK but nothing run.
- No background run is left alive.
