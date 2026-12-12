# Handoff: feature/pipeline-guards-1212 (2026-12-12)

Brief: docs/1015 fixes 2-5 (F2, F3, F4, F5+F7), N3, merge bugfix/repin-inline-1212. Build status table: docs/1015 §8.

## Done (pushed to dev)
- 9b5a49ed7 F3 merge drivers: `.gitattributes`, `tools/merge-driver.ts`, `cleanup.ts gate` sets `merge.keyed-json.driver`.
- af31b6d0c F4/F5/F7: gate-check rows `pushed`, `side`, `also-changed`; `agent-merge.cjs finish` refuses unpushed; ts3-merger.md / ts3-lane-builder.md push after each commit.
- d8b1882b0 merged bugfix/repin-inline-1212 (clean 3-way); dbdbcabbd merged docs/pipeline-gaps-1212 (docs/1015).
- 5049ebb69 F2 retry alone + MARGIN; coordinator item "mutant run overwrites the full stamp" DONE: partial runs write `<tree>.partial.json` (`stampFile`), `waitfor.ts stamp` ignores them. docs/1015 §8, PLAN, fix ledger.

## Mutant records (gate-check --run-mutants, real runs, 0 survived)
merge-driver.ts 5 killed; gate-check.ts 8; agent-merge.cjs 1; selftest-all.ts 9 (blob f95b3895ae). waitfor.ts: one-line edit, inline `--mutants` list.

## Open
- N3 not built (tracked gates.jsonl changes the gated tree; needs F1 carry or refs/notes): docs/1015 §8.
- Full run `TS3_SELFTEST_PRIORITY=1 node tools/selftest-all.ts --timing` on 5049ebb69: pid 6748, log in the previous agent's scratchpad (counts in its report). This handoff commit changes the tree: the next agent needs a fresh or carried (F1, feature/stamp-carry-1212) stamp.
- Then: merge master in (stamp-carry may have landed: conflicts in selftest-all.ts stampResult, 3-way), `gate-check --branch feature/pipeline-guards-1212 --base master --full-timing`, merge to dev master if no game job runs, `node tools/agent-merge.cjs finish feature/pipeline-guards-1212`, push, fast-forward the main checkout. Not the public repo.
