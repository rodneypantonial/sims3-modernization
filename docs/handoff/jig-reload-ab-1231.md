# jig-reload-ab-1231: does our load lose the mop Jig?

- rerun5 save `Matrix-NewDowntownWorld-run-1` is gone (not in Saves, D: backups have no copy from after it), so no offline check: queue makes its own save.
- Queue `tools/harness/queues/jig-reload-ab-1231.json`, script `tools/harness/jig-reload.ts`. Not run in game.
- Read: Jig present only with born0 = our load loses it; absent in all = lost at the save side or by EA.
- [inferred] mopping makes a Jig that `list_objects query=jig` lists on the selected Sim's lot; if not, the make job FAILs ("no new Jig"). `add_puddle forward=2` landing on a floor tile is untried.
- Done: test-audit `--at write`, queue dry run, script selftest, repro-wiring self-check, repro-order-check (2 hits, 0 not known).
- Open: `node tools/selftest-all.ts` was stopped unfinished (agent context cap): run it before a fold.
