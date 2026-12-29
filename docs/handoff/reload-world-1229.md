# reload-world-1229 handoff

Branch bugfix/reload-world-1229 (from merge/clouding-final-1229 fedbcae0c). Finding: docs/204 §12.

Done
- Q1: Compaction is off by default (ts3native.ini `[Compaction] Enabled=0`, compaction.cpp default 0). Opt-in players
  could reach the holiday world after trip, return, save (v0.3.7 Compaction.cs:221).
- Compaction fix (de514cc7e). `node tools/selftest/compaction/run.ts` passes; its new checks fail on the old source.
- Q3: ReloadLastWorld has no IL caller.

- Harness: `menuReload` (repro-loop.ts), used by repro.ts and profile-world.ts; wiring selftest fails on the old code.
- Queue `tools/harness/queues/reload-world-1229-ea.json` written, dry-run OK, not run (about 12 min, estimate).

Not done
- Run the queue (also the only live proof of the menu route). Native selftest beyond build.cmd and selftest-all not run.
- Optional, from the earlier plan: in-world reload with `inWorld: true` to reproduce; menu load without ts3native and ts3fixes.

Review and gate prep (2026-12-29, second agent)
- Diff review: no fault found in Compaction or menuReload. The queue mustMatch needed lookaheads (reply keys come in hash order).
- `"inWorld": true` added to 15 reload steps in 10 repros that name the in-world path or test state surviving it.
- Queue: job 1 (menu reload, home must open) and job 2 (control `bp-reload-world-inworld-1229`, passes only when France opens).
  World = travel_state reply; .nhd = "saveload source open" lines in the ts3native.log copy.
- Ready for gate: NO. Next: build ts3native and ts3fixes (EA 1.69 and Steam) from this head, register with lineage
  `clouding-release` (tools/builds.ts, docs/data/builds.json), pin ea169 asi + fixesPackage and the
  clouding-final-1229b agent in the queue (with `"asi": "tested"` the branch code is not run and logRequire is not checked);
  then fix-ledger commit field, pre-mortem and static review in docs/204 §12, `V superseded` queues (`"repin": false`).
- Design doubts: menu leave adds up to 600 s per reload step to the timeoutMin budget; no queue job exercises the
  Compaction menu route live (compaction-verify.json would).
