# Clouding switched-off tests: L1 (2026-12-31)

- Branch `test/clouding-off-1231` (from `merge/clouding-final-1231` 8958879b72), worktree with `game-copy` junction. Not pushed.
- Queue `tools/harness/queues/clouding-off-l1-1231-ea.json`, repro `clouded-catchup-generic-all-sv`, pins `clfinal1231c-ea169`. About 16 min (test plan estimate, inferred).
- Checks: preflight 47 ok, test-audit (write) rc 0, dry run rc 0, queue and repro wiring selftests ok, repro-loop and fixes-require self-checks PASS, regexCases 47 + 35 ok.
- Not run: game, gate, selftest-all.
- Unproven: sunflower or tiberium and terrariumdirt can be bought and placed on this install (else hollow); the junk pile cannot with this package (debug-only catalog). `catchupplace` arms its own test alarm, so a PASS does not prove EA's own producer alarm is carried or the exact caps.
- Better producer test ops and unrun repros are on `dev/test/clouded-four-on-1229` (needs a rebuilt package; not used here).
- Next: run the queue (Lenovo). L2 to L6 and A1 to A6 are not started.

## Audit fixes (2026-12-31, stopped at the context cap; DO NOT RUN the queue yet)

Done: cherry-picks of 1339b20b94 (doc hunk dropped, that file is not on this branch) and e700db8ac1 (C# only; its repros.json hunk conflicted and was dropped); `threw=[1-9]` forbid in the queue (item 2, regexCases not yet run). No build, no checks run.

Open, all in repro `clouded-catchup-generic-all-sv` unless named:

- Item 1: sunflower and junkpile place lines now read `armed=ea` (not `True`): update steps 23/24, the producers hollow step and step 44; add `catchupalarms:junkpile` (expect alarms >= 1); queue logRequire `JunkPile\.RollForFillUp:([2-9]|[1-9][0-9])`, without sunflower/tiberium as alternatives. JunkPile rolls daily: add one more `test_env` hour 4 / hour 12 pair after step 41 so that at least 2 days pass.
- Item 3: the catchuppage step (repros.json:522192) to `catchuppage-repick`. Step 36 matches `pick lot=(..)` against `recloud out lot`: make it capture from `page lot=(0x[0-9A-F]{16}) born=True`, or a repick fails it.
- Item 4 (test ops in `CloudedCatchUpCoop.cs`, not written): `catchupend:dishwasher|terrariumdirt`. Dishwasher: after arming, set private `Dishwasher.mRunCycleHandler` to our AlarmHandle; `DishwasherFinishedCallback` resets it to `AlarmHandle.kInvalidHandle` (IL verified), so require running=0 (before: 1). Terrarium: `OnIncreaseDirtiness` does nothing without a pet (IL verified), so the current test cannot show a result: stock it as EA's `DebugImmediateStock` does (`MinorPet.Make(species, true, false)`, then `terrarium.Inventory.TryToAdd`), require pet present and `Cleanable.DirtyLevel < 0`. Require dishwasher and terrarium specifically (clothesline / chocolate have no end read). Not verified: the handle surviving the re-cloud.
- Item 5: arm both test alarms at 8 h instead of 1 h (place plus re-cloud take under 2 sim hours, inferred).
- Then: build ts3fixes (agent unchanged so far), register a set under a new lineage (e.g. `clouding-off-l1`, reuse the other clfinal1231c-ea169 files), pin the queue, preflight, dry run, test-audit.ts, wiring, regexCases.

