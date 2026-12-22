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
